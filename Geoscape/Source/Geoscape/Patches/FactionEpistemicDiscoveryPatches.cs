using System.Collections.Generic;
using HarmonyLib;
using ProjectVigilance.Geoscape.World;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace ProjectVigilance.Geoscape.Patches;

/// <summary>
/// Harmony patches gating diplomacy screens, Comms Console contacts, and world settlement inspect panes
/// until a planetary faction has been discovered through physical contact, comms, or intelligence classification.
/// </summary>
public static class FactionEpistemicDiscoveryPatches
{
    /// <summary>
    /// Gating postfix for FactionUIUtility and MainTabWindow_Factions:
    /// Filters undiscovered factions out of the view-order sequence rendered on the diplomacy tab.
    /// </summary>
    [HarmonyPatch(typeof(FactionManager), nameof(FactionManager.AllFactionsVisibleInViewOrder), MethodType.Getter)]
    public static class FactionManager_AllFactionsVisibleInViewOrder_Patch
    {
        [HarmonyPostfix]
        public static void Postfix(ref IEnumerable<Faction> __result)
        {
            if (__result == null)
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
            foreach (Faction f in __result)
            {
                if (f != null && tracker.IsDiscovered(f) && yieldedIds.Add(f.loadID))
                {
                    filtered.Add(f);
                }
            }

            __result = filtered;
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
    /// Masks faction name in world settlement inspect panes if the settlement belongs to an uncontacted faction.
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

            string realName = __instance.Faction.Name;
            if (!string.IsNullOrEmpty(realName) && __result.Contains(realName))
            {
                string masked = tracker.GetFactionDisplayName(__instance.Faction);
                __result = __result.Replace(realName, masked);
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
