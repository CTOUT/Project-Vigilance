using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace ProjectVigilance.Geoscape.Patches;

/// <summary>
/// Harmony patches for RimWorld: Odyssey gravship launches.
/// Preserves planetary tile integrity by suppressing permanent GravshipLaunch tile scars
/// and optionally keeping unanchored player settlements intact during orbital deployments.
/// </summary>
public static class OdysseyGravshipTakeoff_Patch
{
    internal static bool SuppressGravshipTileScars
    {
        get => TileScarGuard.IsSuppressingTileScars;
        set => TileScarGuard.IsSuppressingTileScars = value;
    }

    /// <summary>
    /// Pure policy helper determining whether a map should be preserved (treated as anchored)
    /// during gravship takeoff instead of being abandoned.
    /// </summary>
    public static bool ShouldPreserveMapOnGravshipTakeoff(
        bool nonDestructiveEnabled,
        bool preserveColoniesEnabled,
        bool mapHasGravAnchor,
        bool isPlayerHome,
        bool hasRemainingPlayerPawns,
        bool isTemporaryOrbitalRelay = false)
    {
        if (mapHasGravAnchor)
        {
            return true;
        }

        if (!nonDestructiveEnabled || !preserveColoniesEnabled)
        {
            return false;
        }

        if (isTemporaryOrbitalRelay && !hasRemainingPlayerPawns)
        {
            return false;
        }

        return isPlayerHome || hasRemainingPlayerPawns;
    }

    internal static bool IsTemporaryOrbitalRelayMap(Map? map) =>
        map != null &&
        string.Equals(map.generatorDef?.defName, "OrbitalRelay", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Returns true if the world object defName represents a permanent tile-destroying
    /// abandonment scar created during gravship takeoff.
    /// </summary>
    public static bool ShouldSuppressTileScarWorldObject(string? worldObjectDefName) =>
        TileScarGuard.ShouldSuppressTileScarWorldObject(worldObjectDefName);

    /// <summary>
    /// Checks whether any spawned player colonists or colony prisoners on the map are outside
    /// the launching gravship's connected substructure footprint.
    /// </summary>
    internal static bool HasUnboardedPlayerPawns(Map? map, Building_GravEngine? engine)
    {
        if (map?.mapPawns == null || engine == null)
        {
            return false;
        }

        List<Pawn>? freeColonists = map.mapPawns.FreeColonistsSpawned;
        if (freeColonists != null)
        {
            for (int i = 0; i < freeColonists.Count; i++)
            {
                Pawn pawn = freeColonists[i];
                if (pawn != null && !pawn.Dead && !engine.ValidSubstructureAt(pawn.PositionHeld))
                {
                    return true;
                }
            }
        }

        List<Pawn>? prisoners = map.mapPawns.PrisonersOfColonySpawned;
        if (prisoners != null)
        {
            for (int i = 0; i < prisoners.Count; i++)
            {
                Pawn pawn = prisoners[i];
                if (pawn != null && !pawn.Dead && !engine.ValidSubstructureAt(pawn.PositionHeld))
                {
                    return true;
                }
            }
        }

        return false;
    }

    [HarmonyPatch(typeof(WorldComponent_GravshipController), nameof(WorldComponent_GravshipController.InitiateTakeoff))]
    public static class WorldComponent_GravshipController_InitiateTakeoff_Patch
    {
        [HarmonyPostfix]
        public static void Postfix(
            Building_GravEngine? engine,
            Map? ___map,
            ref bool ___mapHasGravAnchor)
        {
            if (!ModsConfig.OdysseyActive || ___mapHasGravAnchor || ___map == null)
            {
                return;
            }

            GeoscapeSettings? settings = GeoscapeMod.Settings;
            if (settings == null || !settings.nonDestructiveGravcoreTakeoff || !settings.preserveUnanchoredColoniesOnTakeoff)
            {
                return;
            }

            bool isPlayerHome = ___map.IsPlayerHome ||
                                (___map.Parent is Settlement settlement && settlement.Faction == Faction.OfPlayerSilentFail);
            bool hasRemainingPawns = HasUnboardedPlayerPawns(___map, engine);
            bool isOrbitalRelay = IsTemporaryOrbitalRelayMap(___map);

            if (ShouldPreserveMapOnGravshipTakeoff(
                    settings.nonDestructiveGravcoreTakeoff,
                    settings.preserveUnanchoredColoniesOnTakeoff,
                    ___mapHasGravAnchor,
                    isPlayerHome,
                    hasRemainingPawns,
                    isOrbitalRelay))
            {
                ___mapHasGravAnchor = true;
                Log.Message($"[Project Vigilance] Non-destructive gravcore takeoff: preserving map at tile {___map.Tile} without Grav Anchor.");
            }
        }
    }

    [HarmonyPatch(typeof(GravshipUtility), nameof(GravshipUtility.AbandonMap))]
    public static class GravshipUtility_AbandonMap_Patch
    {
        [HarmonyPrefix]
        public static void Prefix(out bool __state)
        {
            __state = ModsConfig.OdysseyActive && GeoscapeMod.Settings?.nonDestructiveGravcoreTakeoff == true;
            if (__state)
            {
                TileScarGuard.PushSuppression();
            }
        }

        [HarmonyFinalizer]
        public static void Finalizer(bool __state)
        {
            if (__state)
            {
                TileScarGuard.PopSuppression();
            }
        }
    }

    public static class WorldObjectsHolder_Add_Patch
    {
        public static bool Prefix(WorldObject? o) => TileScarGuard.WorldObjectsHolder_Add_Patch.Prefix(o);
    }
}
