using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using ProjectVigilance.Core.Localization;
using ProjectVigilance.Geoscape.World;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace ProjectVigilance.Geoscape.Patches;

/// <summary>
/// Harmony patches gating diplomacy screens, Comms Console contacts, and world settlement inspect panes
/// until a planetary faction has been discovered through physical contact, comms, or intelligence classification.
/// </summary>
public static class FactionEpistemicDiscoveryPatches
{
    [ThreadStatic]
    private static bool insideFactionUI;

    private static readonly FieldInfo? FactionUIShowAllField =
        AccessTools.Field(typeof(FactionUIUtility), "showAll");

    internal static void FilterDiscoveredFactions(ref IEnumerable<Faction> result)
    {
        if (result == null)
        {
            return;
        }

        FactionDiscoveryTracker? tracker = FactionDiscoveryTracker.Instance;
        if (tracker == null)
        {
            return;
        }

        if (FactionDiscoveryTracker.IsEpistemicDiscoveryActiveHook != null &&
            !FactionDiscoveryTracker.IsEpistemicDiscoveryActiveHook())
        {
            return;
        }

        List<Faction> filtered = new();
        HashSet<int> yieldedIds = new();
        foreach (Faction f in result)
        {
            if (f != null && tracker.IsDiscovered(f) && yieldedIds.Add(f.loadID))
            {
                filtered.Add(f);
            }
        }

        result = filtered;
    }

    /// <summary>
    /// Scopes <see cref="FactionManager_AllFactionsInViewOrder_Patch"/> to the Factions tab so
    /// uncontacted factions and their "Enemy of:" icons are masked without affecting dev tools
    /// or research techprint queries.
    /// </summary>
    [HarmonyPatch(typeof(FactionUIUtility), nameof(FactionUIUtility.DoWindowContents))]
    public static class FactionUIUtility_DoWindowContents_Patch
    {
        [HarmonyPrefix]
        public static void Prefix(out bool __state)
        {
            __state = insideFactionUI;
            bool devShowAll = Prefs.DevMode && FactionUIShowAllField?.GetValue(null) is true;
            insideFactionUI = !devShowAll;
        }

        [HarmonyFinalizer]
        public static void Finalizer(bool __state)
        {
            insideFactionUI = __state;
        }
    }

    /// <summary>
    /// Gating postfix for FactionUIUtility.DoWindowContents and DrawFactionRow (which read
    /// <see cref="FactionManager.AllFactionsInViewOrder"/> rather than AllFactionsVisibleInViewOrder).
    /// </summary>
    [HarmonyPatch(typeof(FactionManager), nameof(FactionManager.AllFactionsInViewOrder), MethodType.Getter)]
    public static class FactionManager_AllFactionsInViewOrder_Patch
    {
        [HarmonyPostfix]
        public static void Postfix(ref IEnumerable<Faction> __result)
        {
            if (!insideFactionUI || __result == null)
            {
                return;
            }

            FilterDiscoveredFactions(ref __result);
        }
    }

    /// <summary>
    /// Gating postfix for callers reading AllFactionsVisibleInViewOrder:
    /// Filters undiscovered factions out of the view-order sequence.
    /// </summary>
    [HarmonyPatch(typeof(FactionManager), nameof(FactionManager.AllFactionsVisibleInViewOrder), MethodType.Getter)]
    public static class FactionManager_AllFactionsVisibleInViewOrder_Patch
    {
        [HarmonyPostfix]
        public static void Postfix(ref IEnumerable<Faction> __result)
        {
            FilterDiscoveredFactions(ref __result);
        }
    }

    /// <summary>
    /// Gating postfix for Comms Console contact list:
    /// Prevents calling uncontacted factions whose radio frequencies and existence are unknown.
    /// </summary>
    [HarmonyPatch(typeof(Building_CommsConsole), nameof(Building_CommsConsole.GetCommTargets))]
    public static class Building_CommsConsole_GetCommTargets_Patch
    {
        [HarmonyPostfix]
        public static IEnumerable<ICommunicable> Postfix(IEnumerable<ICommunicable> __result)
        {
            if (__result == null)
            {
                yield break;
            }

            FactionDiscoveryTracker? tracker = FactionDiscoveryTracker.Instance;
            HashSet<ICommunicable> yielded = new();

            foreach (ICommunicable target in __result)
            {
                if (target is Faction faction)
                {
                    if (tracker != null && !tracker.IsDiscovered(faction))
                    {
                        continue;
                    }
                }

                if (yielded.Add(target))
                {
                    yield return target;
                }
            }
        }
    }

    /// <summary>
    /// Draws a muted "+N unknown" indicator after discovered enemy icons in the Factions tab
    /// so players know a discovered faction has uncontacted rivals without leaking names or defs.
    /// Aligns with RimWorld's EnemyOf column (x = 614) and wraps to the next icon row if needed.
    /// </summary>
    [HarmonyPatch(typeof(FactionUIUtility), "DrawFactionRow")]
    public static class FactionUIUtility_DrawFactionRow_Patch
    {
        private const float EnemyColBaseX = 90f + 300f + 40f + 60f + 70f + 54f; // 614f (matches DoWindowContents EnemyOf header)
        private const float EnemyRightMargin = 16f;
        private const float EnemyIconStride = 27f;
        private const float EnemyRowOffsetY = 29f;
        private const float EnemyRowHeight = 22f;

        [HarmonyPostfix]
        public static void Postfix(Faction? faction, float rowY, Rect fillRect)
        {
            if (!insideFactionUI || faction == null || Find.FactionManager == null)
            {
                return;
            }

            FactionDiscoveryTracker? tracker = FactionDiscoveryTracker.Instance;
            if (tracker == null ||
                (FactionDiscoveryTracker.IsEpistemicDiscoveryActiveHook != null &&
                 !FactionDiscoveryTracker.IsEpistemicDiscoveryActiveHook()))
            {
                return;
            }

            CountEnemyFactions(faction, Find.FactionManager.AllFactionsListForReading, tracker, out int knownEnemies, out int unknownEnemies);
            if (unknownEnemies <= 0)
            {
                return;
            }

            float colStartX = fillRect.x + EnemyColBaseX;
            float colMaxX = fillRect.xMax - EnemyRightMargin;
            if (colStartX >= colMaxX)
            {
                return;
            }

            float colWidth = Mathf.Max(EnemyIconStride, colMaxX - colStartX);
            int iconsPerRow = Mathf.Max(1, Mathf.FloorToInt(colWidth / EnemyIconStride));
            int iconCol = knownEnemies % iconsPerRow;
            int iconRow = knownEnemies / iconsPerRow;

            string text = string.Format(VigilanceLoc.Tr("PV_Faction_UnknownEnemies", "+{0} unknown"), unknownEnemies);

            TextAnchor prevAnchor = Text.Anchor;
            GameFont prevFont = Text.Font;
            Color prevColor = GUI.color;
            Rect labelRect;
            try
            {
                Text.Font = GameFont.Tiny;
                float neededWidth = Text.CalcSize(text).x + 6f;
                float labelX = colStartX + (iconCol * EnemyIconStride);
                float labelY = rowY + EnemyRowOffsetY + (iconRow * EnemyIconStride);

                // Wrap to next row if the label would clip past the right edge
                if (labelX + neededWidth > colMaxX && iconCol > 0)
                {
                    labelX = colStartX;
                    labelY += EnemyIconStride;
                }

                float labelWidth = Mathf.Max(40f, colMaxX - labelX);
                labelRect = new Rect(labelX, labelY, labelWidth, EnemyRowHeight);

                Text.Anchor = TextAnchor.MiddleLeft;
                GUI.color = new Color(0.75f, 0.75f, 0.75f, 0.9f);
                Widgets.Label(labelRect, text);
            }
            finally
            {
                Text.Anchor = prevAnchor;
                Text.Font = prevFont;
                GUI.color = prevColor;
            }

            string tip = string.Format(
                VigilanceLoc.Tr("PV_Faction_UnknownEnemies_Tooltip", "This faction is hostile toward {0} uncontacted faction(s)."),
                unknownEnemies);
            TooltipHandler.TipRegion(labelRect, tip);
        }
    }

    internal static void CountEnemyFactions(
        Faction faction,
        IReadOnlyList<Faction>? allFactions,
        FactionDiscoveryTracker tracker,
        out int knownEnemies,
        out int unknownEnemies)
    {
        knownEnemies = 0;
        unknownEnemies = 0;
        if (faction == null || allFactions == null)
        {
            return;
        }

        for (int i = 0; i < allFactions.Count; i++)
        {
            Faction other = allFactions[i];
            if (other == null || other == faction || other.def?.isPlayer == true || other.def?.hidden == true)
            {
                continue;
            }

            if (!other.HostileTo(faction))
            {
                continue;
            }

            if (tracker.IsDiscovered(other))
            {
                knownEnemies++;
            }
            else
            {
                unknownEnemies++;
            }
        }
    }

    /// <summary>
    /// Hides the "Show what will buy" gizmo on uncontacted settlements so trade preferences
    /// are not leaked prior to first contact.
    /// </summary>
    [HarmonyPatch(typeof(Settlement), nameof(Settlement.GetGizmos))]
    public static class Settlement_GetGizmos_Patch
    {
        [HarmonyPostfix]
        public static IEnumerable<Gizmo> Postfix(IEnumerable<Gizmo> __result, Settlement? __instance)
        {
            if (__result == null)
            {
                yield break;
            }

            FactionDiscoveryTracker? tracker = FactionDiscoveryTracker.Instance;
            bool hideTradeGizmo = __instance?.Faction != null &&
                                  tracker != null &&
                                  !tracker.IsDiscovered(__instance.Faction);

            string? showSellableLabel = null;
            if (hideTradeGizmo)
            {
                showSellableLabel = TryTranslateSafe("CommandShowSellableItems");
            }

            HashSet<Gizmo> yielded = new();
            foreach (Gizmo gizmo in __result)
            {
                if (gizmo == null || !yielded.Add(gizmo))
                {
                    continue;
                }

                if (hideTradeGizmo && gizmo is Command cmd &&
                    !string.IsNullOrEmpty(showSellableLabel) &&
                    string.Equals(cmd.defaultLabel, showSellableLabel, StringComparison.Ordinal))
                {
                    continue;
                }

                yield return gizmo;
            }
        }

        private static string? TryTranslateSafe(string key)
        {
            try
            {
                return key.Translate();
            }
            catch
            {
                return null;
            }
        }
    }

    /// <summary>
    /// Masks faction name and relation stance/goodwill in world settlement inspect panes
    /// if the settlement belongs to an uncontacted faction.
    /// </summary>
    [HarmonyPatch(typeof(Settlement), nameof(Settlement.GetInspectString))]
    public static class Settlement_GetInspectString_Patch
    {
        [HarmonyPostfix]
        public static void Postfix(Settlement? __instance, ref string __result)
        {
            if (__instance?.Faction == null || string.IsNullOrEmpty(__result))
            {
                return;
            }

            FactionDiscoveryTracker? tracker = FactionDiscoveryTracker.Instance;
            if (tracker == null || tracker.IsDiscovered(__instance.Faction))
            {
                return;
            }

            __result = MaskSettlementInspectString(__result, __instance.Faction, tracker);
        }

        internal static string MaskSettlementInspectString(string inspectString, Faction faction, FactionDiscoveryTracker tracker)
        {
            string result = inspectString;
            string realName = faction.Name;
            if (!string.IsNullOrEmpty(realName) && result.Contains(realName))
            {
                string masked = tracker.GetFactionDisplayName(faction);
                result = result.Replace(realName, masked);
            }

            string? relationLabel = TryGetRelationLabel(faction);
            if (!string.IsNullOrEmpty(relationLabel))
            {
                string[] lines = result.Split('\n');
                bool changed = false;
                string unknownRelations = VigilanceLoc.Tr("PV_Faction_Relations_Unknown", "Relations: Unknown");
                for (int i = 0; i < lines.Length; i++)
                {
                    string trimmed = lines[i].Trim();
                    if (string.Equals(trimmed, relationLabel, StringComparison.Ordinal) ||
                        trimmed.StartsWith(relationLabel + " (", StringComparison.Ordinal))
                    {
                        lines[i] = unknownRelations;
                        changed = true;
                    }
                }

                if (changed)
                {
                    result = string.Join("\n", lines);
                }
            }

            return result;
        }

        private static string? TryGetRelationLabel(Faction faction)
        {
            try
            {
                return faction.PlayerRelationKind.GetLabelCap();
            }
            catch
            {
                return null;
            }
        }
    }

    /// <summary>
    /// Masks faction name in world settlement label if the settlement belongs to an uncontacted faction.
    /// Note: Label is declared on Settlement (overriding WorldObject.Label), while LabelCap is declared on
    /// WorldObject and dynamically delegates to this.Label.
    /// </summary>
    [HarmonyPatch(typeof(Settlement), nameof(Settlement.Label), MethodType.Getter)]
    public static class Settlement_Label_Patch
    {
        [HarmonyPostfix]
        public static void Postfix(Settlement? __instance, ref string __result)
        {
            if (__instance?.Faction == null || string.IsNullOrEmpty(__result))
            {
                return;
            }

            FactionDiscoveryTracker? tracker = FactionDiscoveryTracker.Instance;
            if (tracker == null || tracker.IsDiscovered(__instance.Faction))
            {
                return;
            }

            string realName = __instance.Faction.Name;
            if (!string.IsNullOrEmpty(realName) && __result.Contains(realName))
            {
                string masked = tracker.GetFactionDisplayName(__instance.Faction);
                __result = __result.Replace(realName, masked);
            }
        }
    }

    /// <summary>
    /// Marks a faction as discovered after comms dialogue is opened with them.
    /// Note: RimWorld's Faction.TryOpenComms(Pawn) returns void, so a Postfix avoids marking
    /// discovery if the method throws before completing.
    /// </summary>
    [HarmonyPatch(typeof(Faction), nameof(Faction.TryOpenComms))]
    public static class Faction_TryOpenComms_Patch
    {
        [HarmonyPostfix]
        public static void Postfix(Faction? __instance)
        {
            if (__instance != null && __instance.def?.isPlayer != true)
            {
                FactionDiscoveryTracker.Instance?.Discover(__instance, "comms_opened");
            }
        }
    }

    /// <summary>
    /// Marks a settlement's faction as discovered when a player caravan arrives to visit the settlement.
    /// </summary>
    [HarmonyPatch(typeof(CaravanArrivalAction_VisitSettlement), nameof(CaravanArrivalAction_VisitSettlement.Arrived))]
    public static class CaravanArrivalAction_VisitSettlement_Arrived_Patch
    {
        [HarmonyPostfix]
        public static void Postfix(Settlement? ___settlement, Caravan? caravan)
        {
            if (___settlement?.Faction != null && caravan?.Faction?.IsPlayer == true)
            {
                FactionDiscoveryTracker.Instance?.Discover(___settlement.Faction, "settlement_arrival");
            }
        }
    }

    /// <summary>
    /// Marks a settlement's faction as discovered when a player caravan arrives to attack the settlement.
    /// </summary>
    [HarmonyPatch(typeof(CaravanArrivalAction_AttackSettlement), nameof(CaravanArrivalAction_AttackSettlement.Arrived))]
    public static class CaravanArrivalAction_AttackSettlement_Arrived_Patch
    {
        [HarmonyPostfix]
        public static void Postfix(Settlement? ___settlement, Caravan? caravan)
        {
            if (___settlement?.Faction != null && caravan?.Faction?.IsPlayer == true)
            {
                FactionDiscoveryTracker.Instance?.Discover(___settlement.Faction, "settlement_attack");
            }
        }
    }

    /// <summary>
    /// Marks a settlement's faction as discovered when a player caravan arrives to offer gifts.
    /// </summary>
    [HarmonyPatch(typeof(CaravanArrivalAction_OfferGifts), nameof(CaravanArrivalAction_OfferGifts.Arrived))]
    public static class CaravanArrivalAction_OfferGifts_Arrived_Patch
    {
        [HarmonyPostfix]
        public static void Postfix(Settlement? ___settlement, Caravan? caravan)
        {
            if (___settlement?.Faction != null && caravan?.Faction?.IsPlayer == true)
            {
                FactionDiscoveryTracker.Instance?.Discover(___settlement.Faction, "settlement_gift");
            }
        }
    }

    /// <summary>
    /// Marks a settlement's faction as discovered when a player caravan arrives to trade.
    /// </summary>
    [HarmonyPatch(typeof(CaravanArrivalAction_Trade), nameof(CaravanArrivalAction_Trade.Arrived))]
    public static class CaravanArrivalAction_Trade_Arrived_Patch
    {
        [HarmonyPostfix]
        public static void Postfix(Settlement? ___settlement, Caravan? caravan)
        {
            if (___settlement?.Faction != null && caravan?.Faction?.IsPlayer == true)
            {
                FactionDiscoveryTracker.Instance?.Discover(___settlement.Faction, "settlement_trade");
            }
        }
    }

    /// <summary>
    /// Marks an attacking faction as discovered when a direct raid executes against a player map.
    /// </summary>
    [HarmonyPatch(typeof(IncidentWorker_Raid), "TryExecuteWorker")]
    public static class IncidentWorker_Raid_TryExecuteWorker_Patch
    {
        [HarmonyPostfix]
        public static void Postfix(bool __result, IncidentParms? parms)
        {
            if (__result && parms?.faction != null && parms.faction.def?.isPlayer != true)
            {
                FactionDiscoveryTracker.Instance?.Discover(parms.faction, "raid_executed");
            }
        }
    }
}
