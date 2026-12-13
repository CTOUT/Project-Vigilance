using System;
using System.Collections.Generic;
using HarmonyLib;
using ProjectVigilance.Core.Localization;
using ProjectVigilance.Geoscape.Sensory;
using RimWorld;
using RimWorld.Planet;
using Verse;
using Verse.Sound;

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

    private static ActiveLaunchContext? activeTargetingSession;

    internal static bool IsTileWithinActiveGravshipRange(PlanetTile tile, out bool hasActiveGravshipTargeting)
    {
        ActiveLaunchContext? ctx = activeTargetingSession;
        if (ctx == null || Find.TilePicker?.Active != true)
        {
            activeTargetingSession = null;
            hasActiveGravshipTargeting = false;
            return true;
        }

        hasActiveGravshipTargeting = true;
        return IsWithinGravshipFuelAndRange(ctx.Engine, ctx.OriginTile, tile);
    }

    [HarmonyPatch(typeof(CompPilotConsole), nameof(CompPilotConsole.StartChoosingDestination_NewTemp))]
    public static class CompPilotConsole_StartChoosingDestination_Patch
    {
        [HarmonyPrefix]
        public static bool Prefix(CompPilotConsole? __instance, bool launching)
        {
            if (__instance?.engine == null || __instance.parent?.Map == null)
            {
                activeContext = null;
                return true;
            }

            Map map = __instance.parent.Map;
            if (launching &&
                GeoscapeRules.VisibilityMode == VisibilityMode.FogOfWar &&
                OdysseyGravshipTakeoff_Patch.IsTemporaryOrbitalRelayMap(map) &&
                SensoryManager.Instance != null)
            {
                if (!SensoryManager.Instance.HasAnyExploredTiles)
                {
                    GravshipStartIntelUtility.TrySeedOrbitalRelayStartIntel(SensoryManager.Instance);
                }

                if (!SensoryManager.Instance.HasAnyExploredTiles)
                {
                    activeContext = null;
                    activeTargetingSession = null;
                    TryInitiateEmergencyOrbitalLaunch(__instance, __instance.engine);
                    return false;
                }
            }

            activeContext = new ActiveLaunchContext(
                __instance,
                __instance.engine,
                map.Tile,
                launching);
            return true;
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
            ref Action<PlanetTile>? tileChosen,
            ref Action? noTileChosen)
        {
            ActiveLaunchContext? ctx = activeContext;
            if (ctx == null || !ctx.Launching || validator == null || tileChosen == null)
            {
                return;
            }

            activeTargetingSession = ctx;

            Func<PlanetTile, bool> origValidator = validator;
            Action<PlanetTile> origTileChosen = tileChosen;
            Action? origNoTileChosen = noTileChosen;

            noTileChosen = () =>
            {
                activeTargetingSession = null;
                origNoTileChosen?.Invoke();
            };

            validator = tile =>
            {
                if (ShouldUseBlindDiversionForTile(tile))
                {
                    if (IsWithinGravshipFuelAndRange(ctx.Engine, ctx.OriginTile, tile) &&
                        PassesSameTileRule(ctx.Console, ctx.OriginTile, tile))
                    {
                        return true;
                    }
                }

                return origValidator(tile);
            };

            tileChosen = tile =>
            {
                activeTargetingSession = null;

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
                            IsWithinGravshipFuelAndRange(ctx.Engine, ctx.OriginTile, candidate),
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

    internal static bool IsWithinGravshipFuelAndRange(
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

    internal static int GetMaxLaunchDistanceForLayer(Building_GravEngine engine, PlanetLayer? layer)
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

    internal static bool IsTileLandableForGravship(PlanetTile tile)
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

    private static void TryInitiateEmergencyOrbitalLaunch(CompPilotConsole console, Building_GravEngine engine)
    {
        Map? map = engine.Map;
        if (map == null || !map.Tile.Valid)
        {
            return;
        }

        PlanetTile chosen = PickRandomViableLandingTileInRange(console, engine, map.Tile);
        if (!chosen.Valid)
        {
            Messages.Message(
                VigilanceLoc.Tr("PV_Flight_BlindJumpNoTarget", "No viable landing site found within gravship fuel range."),
                MessageTypeDefOf.RejectInput,
                historical: false);
            return;
        }

        WorldComponent_GravshipController.DestroyTreesAroundSubstructure(map, engine.ValidSubstructure);
        engine.ConsumeFuel(chosen);
        Find.GravshipController?.InitiateTakeoff(engine, chosen);
        SoundDefOf.Gravship_Launch?.PlayOneShotOnCamera();
    }

    internal static bool TryCollectTraversableSurfaceTiles(
        SurfaceLayer surface,
        Building_GravEngine engine,
        PlanetTile originTile,
        out PlanetTile surfaceNadir,
        out int maxLaunchDist,
        List<PlanetTile> outTiles)
    {
        outTiles.Clear();
        maxLaunchDist = GetMaxLaunchDistanceForLayer(engine, surface);
        surfaceNadir = originTile.Layer == surface
            ? originTile
            : surface.GetClosestTile_NewTemp(originTile);
        if (!surfaceNadir.Valid)
        {
            return false;
        }

        List<PlanetTile> neighbors = new(8);
        Queue<(PlanetTile tile, int dist)> queue = new();
        HashSet<int> visited = new() { surfaceNadir.tileId };
        queue.Enqueue((surfaceNadir, 0));

        while (queue.Count > 0)
        {
            var (current, dist) = queue.Dequeue();
            if (IsWithinGravshipFuelAndRange(engine, originTile, current))
            {
                outTiles.Add(current);
            }

            if (dist >= maxLaunchDist)
            {
                continue;
            }

            neighbors.Clear();
            surface.GetTileNeighbors(current, neighbors);
            for (int i = 0; i < neighbors.Count; i++)
            {
                PlanetTile next = neighbors[i];
                if (next.Valid && visited.Add(next.tileId))
                {
                    queue.Enqueue((next, dist + 1));
                }
            }
        }

        return outTiles.Count > 0;
    }

    private static PlanetTile PickRandomViableLandingTileInRange(
        CompPilotConsole console,
        Building_GravEngine engine,
        PlanetTile originTile)
    {
        SurfaceLayer? surface = Find.WorldGrid?.Surface;
        if (surface == null)
        {
            return PlanetTile.Invalid;
        }

        List<PlanetTile> traversable = new();
        if (!TryCollectTraversableSurfaceTiles(surface, engine, originTile, out PlanetTile surfaceNadir, out _, traversable))
        {
            return PlanetTile.Invalid;
        }

        IReadOnlyCollection<string>? excluded = GeoscapeMod.Settings?.blindLandingExcludedBiomes;
        bool useBiomeFilter = excluded != null &&
                              excluded.Count > 0 &&
                              !StartingSiteFeedbackUtility.AreAllSettleableBiomesExcluded(excluded);
        HashSet<string>? excludedSet = useBiomeFilter
            ? new HashSet<string>(excluded!, StringComparer.OrdinalIgnoreCase)
            : null;

        PlanetTile chosenFiltered = PlanetTile.Invalid;
        int filteredMatches = 0;
        PlanetTile chosenAny = PlanetTile.Invalid;
        int anyMatches = 0;

        for (int i = 0; i < traversable.Count; i++)
        {
            PlanetTile current = traversable[i];
            if (current == surfaceNadir ||
                !PassesSameTileRule(console, originTile, current) ||
                !TileFinder.IsValidTileForNewSettlement(current, null, false))
            {
                continue;
            }

            anyMatches++;
            if (Rand.Range(0, anyMatches) == 0)
            {
                chosenAny = current;
            }

            string? biomeDefName = surface[current.tileId]?.PrimaryBiome?.defName;
            if (excludedSet == null || string.IsNullOrEmpty(biomeDefName) || !excludedSet.Contains(biomeDefName))
            {
                filteredMatches++;
                if (Rand.Range(0, filteredMatches) == 0)
                {
                    chosenFiltered = current;
                }
            }
        }

        return chosenFiltered.Valid ? chosenFiltered : chosenAny;
    }
}
