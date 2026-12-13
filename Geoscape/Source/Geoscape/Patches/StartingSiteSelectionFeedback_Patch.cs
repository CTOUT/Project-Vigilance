using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using Verse;
using ProjectVigilance.Geoscape.Rules;
using ProjectVigilance.Geoscape.Sensory;

namespace ProjectVigilance.Geoscape.Patches;

/// <summary>
/// Harmony patches intercepting starting site selection feedback and confirmation dialogs
/// for uncharted worlds under Fog of War.
/// </summary>
[StaticConstructorOnStartup]
public static class StartingSiteSelectionFeedback_Patch
{
    /// <summary>
    /// Enforces tile exclusivity on outpost-occupied tiles when founding a new settlement or colony.
    /// Runs at high priority so occupied outpost tiles reject before unexplored-terrain masking runs.
    /// </summary>
    [HarmonyPatch(typeof(TileFinder), nameof(TileFinder.IsValidTileForNewSettlement), typeof(PlanetTile), typeof(StringBuilder), typeof(bool))]
    public static class TileFinder_IsValidTileForNewSettlement_OutpostExclusivity_Patch
    {
        [HarmonyPostfix]
        [HarmonyPriority(Priority.High)]
        public static void Postfix(PlanetTile tile, StringBuilder? reason, ref bool __result)
        {
            if (__result &&
                OutpostTileOccupancyUtility.TryGetListeningPostAt(tile, out WorldObject_ListeningPost? post) &&
                post != null)
            {
                __result = false;
                if (reason != null)
                {
                    reason.Clear();
                    reason.Append(OutpostTileOccupancyUtility.GetSettleOrCampBlockedByOutpostMessage(post));
                }
            }
        }
    }

    /// <summary>
    /// Prevents creating a temporary camp or map on a tile occupied by an outpost.
    /// </summary>
    [HarmonyPatch(typeof(SettleInEmptyTileUtility), nameof(SettleInEmptyTileUtility.CanCreateMapAt), typeof(PlanetTile), typeof(bool))]
    public static class SettleInEmptyTileUtility_CanCreateMapAt_Patch
    {
        [HarmonyPostfix]
        public static void Postfix(PlanetTile tile, ref bool __result)
        {
            if (__result && OutpostTileOccupancyUtility.TryGetListeningPostAt(tile, out _))
            {
                __result = false;
            }
        }
    }

    /// <summary>
    /// Updates the caravan "Make Camp" command with an explicit explanation when blocked by an outpost.
    /// </summary>
    [HarmonyPatch(typeof(SettleInEmptyTileUtility), nameof(SettleInEmptyTileUtility.SetupCamp), typeof(Caravan))]
    public static class SettleInEmptyTileUtility_SetupCamp_Patch
    {
        [HarmonyPostfix]
        public static void Postfix(Caravan? caravan, Command? __result)
        {
            if (caravan != null &&
                __result != null &&
                OutpostTileOccupancyUtility.TryGetListeningPostAt(caravan.Tile, out WorldObject_ListeningPost? post) &&
                post != null)
            {
                __result.Disable(OutpostTileOccupancyUtility.GetSettleOrCampBlockedByOutpostMessage(post));
            }
        }
    }

    /// <summary>
    /// Intercepts settlement validity checks. Under Fog of War, if an unexplored tile cannot support
    /// a colony (e.g. ocean, impassable mountains), replaces explicit terrain rejection reasons
    /// with an ambiguous telemetry error to prevent sonar-probing the shroud.
    /// </summary>
    [HarmonyPatch(typeof(TileFinder), nameof(TileFinder.IsValidTileForNewSettlement), typeof(PlanetTile), typeof(StringBuilder), typeof(bool))]
    public static class TileFinder_IsValidTileForNewSettlement_Patch
    {
        [HarmonyPostfix]
        public static void Postfix(PlanetTile tile, StringBuilder? reason, bool __result)
        {
            if (!__result && reason != null)
            {
                if (StartingSiteFeedbackUtility.ShouldMaskRejectionReason(tile))
                {
                    reason.Clear();
                    reason.Append(StartingSiteFeedbackUtility.AmbiguousLandingRejectionMessage);
                }
            }
        }
    }

    private static bool ShouldSuppressProximityConfirmation(PlanetTile tile)
    {
        if (StartingSiteFeedbackUtility.ShouldSuppressHazardConfirmation(tile))
        {
            return true;
        }

        if (!tile.Valid || GeoscapeRules.VisibilityMode != VisibilityMode.FogOfWar || Find.World == null)
        {
            return false;
        }

        List<Settlement>? settlements = Find.WorldObjects?.Settlements;
        WorldGrid? grid = Find.WorldGrid;
        if (settlements == null || grid == null)
        {
            return false;
        }

        SensoryManager? sensory = SensoryManager.Instance;
        for (int i = 0; i < settlements.Count; i++)
        {
            Settlement s = settlements[i];
            if (s == null || s.Destroyed || !s.Tile.Valid || s.Faction == Faction.OfPlayerSilentFail)
            {
                continue;
            }

            if (grid.ApproxDistanceInTiles(tile, s.Tile) <= 4f &&
                (sensory == null || !sensory.IsTileIdIdentified(s.Tile.tileId)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Intercepts settlement confirmation checks. Under Fog of War, if the selected tile is unexplored
    /// or lies within proximity-warning range of an unidentified (?) faction settlement, suppresses
    /// warning confirmation dialogs so faction identities and blind-drop intel are not leaked.
    /// </summary>
    [HarmonyPatch(typeof(SettlementProximityGoodwillUtility), nameof(SettlementProximityGoodwillUtility.CheckConfirmSettle))]
    public static class SettlementProximityGoodwillUtility_CheckConfirmSettle_Patch
    {
        [HarmonyPrefix]
        public static bool Prefix(PlanetTile tile, Action settleAction)
        {
            if (ShouldSuppressProximityConfirmation(tile))
            {
                settleAction?.Invoke();
                return false;
            }

            return true;
        }
    }

    /// <summary>
    /// Suppresses confirmation descriptions for unexplored tiles or unidentified neighbouring
    /// faction settlements under Fog of War.
    /// </summary>
    [HarmonyPatch(typeof(SettlementProximityGoodwillUtility), "GetConfirmationDescriptions")]
    public static class SettlementProximityGoodwillUtility_GetConfirmationDescriptions_Patch
    {
        [HarmonyPostfix]
        public static void Postfix(PlanetTile tile, ref IEnumerable<TaggedString> __result)
        {
            if (ShouldSuppressProximityConfirmation(tile))
            {
                __result = Enumerable.Empty<TaggedString>();
            }
        }
    }

    /// <summary>
    /// Suppresses confirmation goodwill effects for unexplored tiles or unidentified neighbouring
    /// faction settlements under Fog of War, preventing diplomatic penalties from leaking hidden bases.
    /// </summary>
    [HarmonyPatch(typeof(SettlementProximityGoodwillUtility), "GetConfirmationEffects")]
    public static class SettlementProximityGoodwillUtility_GetConfirmationEffects_Patch
    {
        [HarmonyPostfix]
        public static void Postfix(PlanetTile tile, ref IEnumerable<string> __result)
        {
            if (ShouldSuppressProximityConfirmation(tile))
            {
                __result = Enumerable.Empty<string>();
            }
        }
    }

    /// <summary>
    /// Filters out unidentified (?) settlements from proximity goodwill offsets under Fog of War
    /// so neither periodic reputation penalties nor diplomatic letters leak hidden neighbours.
    /// </summary>
    [HarmonyPatch(typeof(SettlementProximityGoodwillUtility), nameof(SettlementProximityGoodwillUtility.AppendProximityGoodwillOffsets))]
    public static class SettlementProximityGoodwillUtility_AppendProximityGoodwillOffsets_Patch
    {
        [HarmonyPostfix]
        public static void Postfix(List<Pair<Settlement, int>>? outOffsets)
        {
            if (outOffsets == null || outOffsets.Count == 0 || GeoscapeRules.VisibilityMode != VisibilityMode.FogOfWar)
            {
                return;
            }

            SensoryManager? sensory = SensoryManager.Instance;
            for (int i = outOffsets.Count - 1; i >= 0; i--)
            {
                Settlement? s = outOffsets[i].First;
                if (s != null && s.Tile.Valid && (sensory == null || !sensory.IsTileIdIdentified(s.Tile.tileId)))
                {
                    outOffsets.RemoveAt(i);
                }
            }
        }
    }

    /// <summary>
    /// Intercepts Page_SelectStartingSite.CanDoNext(). Under Fog of War, if the player opted into manual targeting
    /// but advances without manually selecting a tile, automatically designates a viable random landing site
    /// instead of presenting the vanilla rejection error.
    /// </summary>
    [HarmonyPatch(typeof(Page_SelectStartingSite), "CanDoNext")]
    public static class Page_SelectStartingSite_CanDoNext_Patch
    {
        [HarmonyPrefix]
        public static void Prefix()
        {
            if ((GeoscapeRules.StartingSiteSelection == StartingSiteSelectionMode.AutomatedLandfall ||
                 GeoscapeRules.VisibilityMode == VisibilityMode.FogOfWar) &&
                Find.WorldInterface != null &&
                !Find.WorldInterface.SelectedTile.Valid)
            {
                PlanetTile candidate = StartingSiteFeedbackUtility.PickBlindLandingStartingTile();
                if (candidate.Valid)
                {
                    Find.WorldInterface.SelectedTile = candidate;
                    Messages.Message("Random landing site automatically designated.", MessageTypeDefOf.SilentInput, false);
                }
            }
        }
    }
}
