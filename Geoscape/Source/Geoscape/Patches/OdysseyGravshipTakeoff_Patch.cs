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
/// Harmony patches for RimWorld: Odyssey gravship launches.
/// Preserves planetary tile integrity by suppressing permanent GravshipLaunch tile scars,
/// optionally keeping unanchored player settlements intact during orbital deployments, and
/// prompting the player to keep or abandon an unanchored settlement when all pawns board the ship.
/// </summary>
public static class OdysseyGravshipTakeoff_Patch
{
    public const int AbandonedCampCooldownDays = 10;

    private static int pendingAbandonMapId = -1;
    private static bool pendingAbandonRequested;

    internal static bool SuppressGravshipTileScars
    {
        get => TileScarGuard.IsSuppressingTileScars;
        set => TileScarGuard.IsSuppressingTileScars = value;
    }

    internal static void SetPendingAbandonChoice(int mapUniqueId, bool abandonSite)
    {
        pendingAbandonMapId = mapUniqueId;
        pendingAbandonRequested = abandonSite;
    }

    internal static bool TryConsumePendingAbandonChoice(int mapUniqueId, out bool abandonSite)
    {
        if (pendingAbandonMapId == mapUniqueId && mapUniqueId >= 0)
        {
            abandonSite = pendingAbandonRequested;
            pendingAbandonMapId = -1;
            pendingAbandonRequested = false;
            return true;
        }

        abandonSite = false;
        return false;
    }

    internal static void ClearPendingAbandonChoice()
    {
        pendingAbandonMapId = -1;
        pendingAbandonRequested = false;
    }

    /// <summary>
    /// Returns true when launching from an unanchored player settlement with zero remaining
    /// colonists or prisoners, where the player should be offered a choice to abandon or keep the site.
    /// </summary>
    public static bool ShouldShowPreserveLaunchConfirmation(
        bool nonDestructiveEnabled,
        bool preserveColoniesEnabled,
        bool mapHasGravAnchor,
        bool isPlayerHome,
        bool hasRemainingPlayerPawns)
    {
        return nonDestructiveEnabled &&
               preserveColoniesEnabled &&
               !mapHasGravAnchor &&
               isPlayerHome &&
               hasRemainingPlayerPawns;
    }

    public static bool ShouldPromptAbandonEmptyUnanchoredSettlement(
        bool nonDestructiveEnabled,
        bool preserveColoniesEnabled,
        bool mapHasGravAnchor,
        bool isPlayerHome,
        bool hasRemainingPlayerPawns,
        bool isTemporaryOrbitalRelay)
    {
        return nonDestructiveEnabled &&
               preserveColoniesEnabled &&
               !mapHasGravAnchor &&
               isPlayerHome &&
               !hasRemainingPlayerPawns &&
               !isTemporaryOrbitalRelay;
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

    [HarmonyPatch(typeof(GravshipUtility), nameof(GravshipUtility.PreLaunchConfirmation))]
    public static class GravshipUtility_PreLaunchConfirmation_Patch
    {
        [HarmonyPrefix]
        public static bool Prefix(Building_GravEngine? engine, Action? launchAction)
        {
            if (!ModsConfig.OdysseyActive || engine?.Map == null || launchAction == null)
            {
                return true;
            }

            GeoscapeSettings? settings = GeoscapeMod.Settings;
            if (settings == null || !settings.nonDestructiveGravcoreTakeoff || !settings.preserveUnanchoredColoniesOnTakeoff)
            {
                return true;
            }

            Map map = engine.Map;
            bool mapHasGravAnchor = map.listerThings?.AnyThingWithDef(ThingDefOf.GravAnchor) == true;
            bool isPlayerHome = map.IsPlayerHome ||
                                (map.Parent is Settlement settlement && settlement.Faction == Faction.OfPlayerSilentFail);
            bool hasRemainingPawns = HasUnboardedPlayerPawns(map, engine);
            bool isOrbitalRelay = IsTemporaryOrbitalRelayMap(map);

            if (ShouldShowPreserveLaunchConfirmation(
                    settings.nonDestructiveGravcoreTakeoff,
                    settings.preserveUnanchoredColoniesOnTakeoff,
                    mapHasGravAnchor,
                    isPlayerHome,
                    hasRemainingPawns))
            {
                string preserveSiteLabel = map.Parent?.LabelCap.ToString() ?? "this settlement";
                Dialog_MessageBox preserveDialog = new(
                    text: VigilanceLoc.Tr(
                        "PV_Odyssey_PreserveLaunchBody",
                        "Launch gravship from {0}? Remaining colonists will keep this settlement active without requiring a Grav Anchor.",
                        preserveSiteLabel),
                    buttonAText: VigilanceLoc.Tr("PV_Odyssey_PreserveLaunchAccept", "Launch"),
                    buttonAAction: launchAction,
                    buttonBText: VigilanceLoc.Tr("PV_Odyssey_PreserveLaunchCancel", "Cancel"),
                    buttonBAction: null,
                    title: VigilanceLoc.Tr("PV_Odyssey_PreserveLaunchTitle", "Confirm Gravship Launch"))
                {
                    doCloseX = true
                };

                Find.WindowStack?.Add(preserveDialog);
                return false;
            }

            if (!ShouldPromptAbandonEmptyUnanchoredSettlement(
                    settings.nonDestructiveGravcoreTakeoff,
                    settings.preserveUnanchoredColoniesOnTakeoff,
                    mapHasGravAnchor,
                    isPlayerHome,
                    hasRemainingPawns,
                    isOrbitalRelay))
            {
                // On OrbitalRelay or empty temporary sites with non-destructive takeoff enabled,
                // skip vanilla's misleading "destroyed without grav anchor" prompt and launch directly.
                if (isOrbitalRelay || (!isPlayerHome && !hasRemainingPawns))
                {
                    launchAction();
                    return false;
                }

                return true;
            }

            int mapUniqueId = map.uniqueID;
            string siteLabel = map.Parent?.LabelCap.ToString() ?? "this settlement";

            Dialog_MessageBox dialog = new(
                text: VigilanceLoc.Tr(
                    "PV_Odyssey_EvacuateSiteBody",
                    "No colonists or prisoners remain at {0}. Would you like to abandon this site upon takeoff, or keep the settlement active?",
                    siteLabel),
                buttonAText: VigilanceLoc.Tr("PV_Odyssey_EvacuateAbandon", "Abandon Site"),
                buttonAAction: () =>
                {
                    SetPendingAbandonChoice(mapUniqueId, abandonSite: true);
                    launchAction();
                },
                buttonBText: VigilanceLoc.Tr("PV_Odyssey_EvacuateKeep", "Keep Settlement Active"),
                buttonBAction: () =>
                {
                    SetPendingAbandonChoice(mapUniqueId, abandonSite: false);
                    launchAction();
                },
                title: VigilanceLoc.Tr("PV_Odyssey_EvacuateSiteTitle", "Unanchored Settlement Evacuation"))
            {
                doCloseX = true
            };

            Find.WindowStack?.Add(dialog);
            return false;
        }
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

            if (TryConsumePendingAbandonChoice(___map.uniqueID, out bool abandonSite) && abandonSite)
            {
                Log.Message($"[Project Vigilance] Player elected to abandon unanchored settlement at tile {___map.Tile} upon gravship takeoff.");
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
        public struct AbandonState
        {
            public bool SuppressedScars;
            public PlanetTile AbandonedSurfaceSettlementTile;
        }

        [HarmonyPrefix]
        public static void Prefix(Map? map, out AbandonState __state)
        {
            bool suppress = ModsConfig.OdysseyActive && GeoscapeMod.Settings?.nonDestructiveGravcoreTakeoff == true;
            PlanetTile abandonedSettlementTile = PlanetTile.Invalid;

            if (suppress &&
                map != null &&
                map.Parent is Settlement &&
                !IsTemporaryOrbitalRelayMap(map) &&
                SensoryManager.IsSurfaceTile(map.Tile))
            {
                abandonedSettlementTile = map.Tile;
            }

            __state = new AbandonState
            {
                SuppressedScars = suppress,
                AbandonedSurfaceSettlementTile = abandonedSettlementTile
            };

            if (suppress)
            {
                TileScarGuard.PushSuppression();
            }
        }

        [HarmonyFinalizer]
        public static void Finalizer(AbandonState __state)
        {
            if (__state.SuppressedScars)
            {
                TileScarGuard.PopSuppression();
            }

            PlanetTile tile = __state.AbandonedSurfaceSettlementTile;
            if (tile.Valid &&
                Find.WorldObjects != null &&
                !Find.WorldObjects.AnyWorldObjectAt(tile) &&
                WorldObjectDefOf.AbandonedSettlement != null)
            {
                WorldObject abandoned = WorldObjectMaker.MakeWorldObject(WorldObjectDefOf.AbandonedSettlement);
                abandoned.Tile = tile;
                Find.WorldObjects.Add(abandoned);
            }
        }
    }

    /// <summary>
    /// Applies the configurable expiration timeout to any newly added AbandonedSettlement
    /// (whether abandoned via caravan, manual abandon, or gravship takeoff) so tiles prevent
    /// immediate resource re-farming without remaining permanently blocked.
    /// </summary>
    [HarmonyPatch(typeof(WorldObjectsHolder), nameof(WorldObjectsHolder.Add))]
    public static class WorldObjectsHolder_Add_AbandonedSettlementTimeout_Patch
    {
        [HarmonyPostfix]
        public static void Postfix(WorldObject? o)
        {
            if (o == null ||
                o.Destroyed ||
                o.def != WorldObjectDefOf.AbandonedSettlement ||
                GeoscapeMod.Settings == null ||
                !GeoscapeMod.Settings.temporaryAbandonedSettlementCooldown)
            {
                return;
            }

            TimeoutComp? timeout = o.GetComponent<TimeoutComp>();
            if (timeout != null && !timeout.Active)
            {
                int days = Math.Clamp(GeoscapeMod.Settings.abandonedSettlementCooldownDays, 1, 60);
                timeout.StartTimeout(days * GenDate.TicksPerDay);
            }
        }
    }

    public static class WorldObjectsHolder_Add_Patch
    {
        public static bool Prefix(WorldObject? o) => TileScarGuard.WorldObjectsHolder_Add_Patch.Prefix(o);
    }
}
