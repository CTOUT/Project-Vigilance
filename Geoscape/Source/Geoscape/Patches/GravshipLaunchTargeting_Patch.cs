using System;
using System.Collections.Generic;
using HarmonyLib;
using ProjectVigilance.Core.Localization;
using ProjectVigilance.Geoscape.Sensory;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace ProjectVigilance.Geoscape.Patches;

/// <summary>
/// Allows Odyssey gravships launching under Fog of War to target shrouded Surface hexes within
/// fuel and launch range without leaking ocean/mountain rejection on click. At commit time, if
/// the targeted shrouded hex is unlandable, diverts via BlindFlightDiversionUtility to the closest
/// viable landing tile still within fuel range (or aborts cleanly before spending fuel if none exists).
/// </summary>
public static class GravshipLaunchTargeting_Patch
{
    private sealed class ActiveLaunchContext
    {
        public CompPilotConsole Console { get; }
        public Building_GravEngine Engine { get; }
        public PlanetTile OriginTile { get; }
        public bool Launching { get; }

        public ActiveLaunchContext(
            CompPilotConsole console,
            Building_GravEngine engine,
            PlanetTile originTile,
            bool launching)
        {
            Console = console;
            Engine = engine;
            OriginTile = originTile;
            Launching = launching;
        }
    }

    [ThreadStatic]
    private static ActiveLaunchContext? activeContext;

    [HarmonyPatch(typeof(CompPilotConsole), nameof(CompPilotConsole.StartChoosingDestination_NewTemp))]
    public static class CompPilotConsole_StartChoosingDestination_Patch
    {
        [HarmonyPrefix]
        public static void Prefix(CompPilotConsole? __instance, bool launching)
        {
            if (__instance?.engine == null || __instance.parent?.Map == null)
            {
                activeContext = null;
                return;
            }

            activeContext = new ActiveLaunchContext(
                __instance,
                __instance.engine,
                __instance.parent.Map.Tile,
                launching);
        }

        [HarmonyFinalizer]
        public static void Finalizer()
        {
            activeContext = null;
        }
    }

    [HarmonyPatch(typeof(TilePicker), nameof(TilePicker.StartTargeting_NewTemp))]
    public static class TilePicker_StartTargeting_Patch
    {
        [HarmonyPrefix]
        public static void Prefix(
            ref Func<PlanetTile, bool>? validator,
            ref Action<PlanetTile>? tileChosen)
        {
            ActiveLaunchContext? ctx = activeContext;
            if (ctx == null || !ctx.Launching || validator == null || tileChosen == null)
            {
                return;
            }

            Func<PlanetTile, bool> origValidator = validator;
            Action<PlanetTile> origTileChosen = tileChosen;

            validator = tile =>
            {
                if (ShouldUseBlindDiversionForTile(tile))
                {
                    if (IsWithinGravshipFuelAndRange(ctx.Console, ctx.Engine, ctx.OriginTile, tile) &&
                        PassesSameTileRule(ctx.Console, ctx.OriginTile, tile))
                    {
                        return true;
                    }
                }

                return origValidator(tile);
            };

            tileChosen = tile =>
            {
                if (ShouldUseBlindDiversionForTile(tile) && !IsTileLandableForGravship(tile))
                {
                    int searchRadius = Math.Max(
                        BlindFlightDiversionUtility.DefaultMaxSearchRadius,
                        GetMaxLaunchDistanceForLayer(ctx.Engine, tile.Layer));

                    PlanetTile diverted = BlindFlightDiversionUtility.ResolveNearestViableLandingTile(
                        tile,
                        candidate =>
                            IsTileLandableForGravship(candidate) &&
                            PassesSameTileRule(ctx.Console, ctx.OriginTile, candidate) &&
                            IsWithinGravshipFuelAndRange(ctx.Console, ctx.Engine, ctx.OriginTile, candidate),
                        (t, outNeighbors) =>
                        {
                            PlanetLayer? layer = t.Layer ?? Find.WorldGrid?.Surface;
                            layer?.GetTileNeighbors(t, outNeighbors);
                        },
                        maxSearchRadius: Math.Min(searchRadius, 40),
                        out bool wasDiverted);

                    if (diverted.Valid)
                    {
                        if (wasDiverted)
                        {
                            Messages.Message(
                                VigilanceLoc.Tr(
                                    "PV_Flight_BlindDivert",
                                    "Target sector unviable — pilot diverted to nearest safe landing zone within fuel range."),
                                MessageTypeDefOf.NeutralEvent,
                                historical: false);
                        }

                        origTileChosen(diverted);
                        return;
                    }

                    Messages.Message(
                        VigilanceLoc.Tr(
                            "PV_Flight_NoViableLandingInRange",
                            "No viable landing terrain found within fuel range of the selected sector."),
                        MessageTypeDefOf.RejectInput,
                        historical: false);
                    return;
                }

                origTileChosen(tile);
            };
        }
    }

    private static bool ShouldUseBlindDiversionForTile(PlanetTile tile)
    {
        if (GeoscapeRules.VisibilityMode != VisibilityMode.FogOfWar ||
            GeoscapeMod.Settings == null ||
            !GeoscapeMod.Settings.enableBlindFlightDiversion)
        {
            return false;
        }

        if (!SensoryManager.IsSurfaceTile(tile))
        {
            return false;
        }

        SensoryManager? sensory = SensoryManager.Instance;
        return sensory != null && !sensory.IsTileIdExplored(tile.tileId);
    }

    private static bool IsWithinGravshipFuelAndRange(
        CompPilotConsole console,
        Building_GravEngine engine,
        PlanetTile originTile,
        PlanetTile targetTile)
    {
        if (!originTile.Valid || !targetTile.Valid)
        {
            return false;
        }

        if (!GravshipUtility.TryGetPathFuelCost(
                originTile,
                targetTile,
                out float cost,
                out int distance,
                engine.FuelPerTile,
                engine.FuelUseageFactor))
        {
            return DebugSettings.ignoreGravshipRange;
        }

        if (DebugSettings.ignoreGravshipRange)
        {
            return true;
        }

        if (cost > engine.TotalFuel + 0.001f)
        {
            return false;
        }

        int maxLaunchDistance = GetMaxLaunchDistanceForLayer(engine, targetTile.Layer);
        return distance <= maxLaunchDistance;
    }

    private static int GetMaxLaunchDistanceForLayer(Building_GravEngine engine, PlanetLayer? layer)
    {
        float factor = layer?.Def?.rangeDistanceFactor ?? 1f;
        if (factor <= 0f)
        {
            factor = 1f;
        }

        return Math.Max(1, (int)(engine.MaxLaunchDistance / factor));
    }

    private static bool PassesSameTileRule(
        CompPilotConsole console,
        PlanetTile originTile,
        PlanetTile targetTile)
    {
        if (targetTile != originTile)
        {
            return true;
        }

        return console.parent?.Map?.listerThings?.AnyThingWithDef(ThingDefOf.GravAnchor) == true;
    }

    private static bool IsTileLandableForGravship(PlanetTile tile)
    {
        if (!tile.Valid)
        {
            return false;
        }

        if (Find.WorldObjects != null)
        {
            MapParent? existing = Find.WorldObjects.MapParentAt(tile);
            if (existing != null && existing.HasMap)
            {
                return true;
            }
        }

        return TileFinder.IsValidTileForNewSettlement(tile, null, false);
    }
}
