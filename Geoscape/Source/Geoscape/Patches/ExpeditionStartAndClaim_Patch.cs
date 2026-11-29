using System;
using System.Collections.Generic;
using HarmonyLib;
using ProjectVigilance.Core.Localization;
using ProjectVigilance.Geoscape.Expedition;
using ProjectVigilance.Geoscape.Rules;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace ProjectVigilance.Geoscape.Patches;

/// <summary>
/// Harmony patches wiring the Planetary Expedition Phase:
/// 1. Splits heavy starting cargo into WorldComponent_OrbitalReserve during drop-pod / standing arrival.
/// 2. Injects the indestructible tech-themed claim item (Colony Beacon / Claim Marker / Claim Standard).
/// 3. Relabels caravan settle gizmos to "Stake Colony Claim" and gates settling on carrying the claim item.
/// 4. Delivers staged reserves upon settling a new tile or clicking "Stake Claim Here" on the provisional camp.
/// 5. Provides a cooldown-gated replacement claim item fail-safe if the original item is lost.
/// </summary>
public static class ExpeditionStartAndClaim_Patch
{
    private const float FallbackPawnCarryCapacityKg = 35f;

    [HarmonyPatch(typeof(ScenPart_PlayerPawnsArriveMethod), "DoDropPods")]
    public static class ScenPart_PlayerPawnsArriveMethod_DoDropPods_Patch
    {
        [HarmonyPrefix]
        public static void Prefix(
            Map? map,
            List<Thing>? startingItems,
            PlayerPawnsArriveMethod ___method)
        {
            if (map == null || startingItems == null)
            {
                return;
            }

            WorldComponent_OrbitalReserve? reserveComp = WorldComponent_OrbitalReserve.Instance;
            if (reserveComp == null)
            {
                return;
            }

            ExpeditionStartMode mode = GeoscapeCampaignRules.Active?.Rules.ExpeditionStart.Value
                ?? GeoscapeMod.Settings?.expeditionStartMode
                ?? ExpeditionStartMode.Disabled;

            Scenario? scenario = Find.Scenario;
            DefModExtension_ExpeditionStart? ext = ExpeditionEligibility.TryResolveScenarioExtension(scenario);
            bool scenarioEligible = ext?.eligible ?? true;
            bool startTileIsSurface = map.Tile.Valid && map.Tile.LayerDef == PlanetLayerDefOf.Surface;
            bool hasBypassParts = ExpeditionEligibility.HasOrbitalOrForcedMapParts(scenario);

            if (!ExpeditionEligibility.ShouldUseExpeditionStart(
                    mode,
                    scenarioEligible,
                    ___method,
                    startTileIsSurface,
                    odysseyGravshipStart: false,
                    hasOrbitalOrForcedMapParts: hasBypassParts))
            {
                return;
            }

            ExpeditionTheme theme = ExpeditionEligibility.ResolveTheme(ext?.theme, ___method);

            float partyCarryCapacity = ComputePartyCarryCapacityKg();
            float carryFraction = GeoscapeMod.Settings?.expeditionKitCarryFraction ?? 0.60f;

            List<ExpeditionCargoSplitter.CargoEntry> entries = new(startingItems.Count);
            for (int i = 0; i < startingItems.Count; i++)
            {
                Thing thing = startingItems[i];
                float unitMass = thing?.def != null ? thing.GetStatValue(StatDefOf.Mass) : 0f;
                entries.Add(new ExpeditionCargoSplitter.CargoEntry(
                    i,
                    thing?.def?.defName ?? string.Empty,
                    unitMass,
                    thing?.stackCount ?? 0));
            }

            ExpeditionCargoSplitter.CargoSplitResult split = ExpeditionCargoSplitter.SplitByMass(
                entries,
                partyCarryCapacity,
                carryFraction);

            HashSet<int> reserveSet = new(split.ReserveIndices);
            List<Thing> kitThings = new(split.KitIndices.Count + 1);
            List<Thing> reserveThings = new(split.ReserveIndices.Count);

            for (int i = 0; i < startingItems.Count; i++)
            {
                if (reserveSet.Contains(i))
                {
                    reserveThings.Add(startingItems[i]);
                }
                else
                {
                    kitThings.Add(startingItems[i]);
                }
            }

            ThingDef? claimDef = DefDatabase<ThingDef>.GetNamedSilentFail(ExpeditionEligibility.GetClaimItemDefName(theme));
            if (claimDef != null)
            {
                kitThings.Add(ThingMaker.MakeThing(claimDef));
            }

            startingItems.Clear();
            startingItems.AddRange(kitThings);

            reserveComp.BeginExpedition(map.Tile.tileId, theme, reserveThings);
            Log.Message($"[Project Vigilance] Planetary Expedition Phase started (theme={theme}): {kitThings.Count} kit stack(s) deployed, {reserveThings.Count} reserve stack(s) staged.");
        }

        private static float ComputePartyCarryCapacityKg()
        {
            List<Pawn>? pawns = Find.GameInitData?.startingAndOptionalPawns;
            if (pawns == null || pawns.Count == 0)
            {
                return FallbackPawnCarryCapacityKg * 3f;
            }

            float total = 0f;
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn pawn = pawns[i];
                if (pawn != null && !pawn.Dead)
                {
                    float cap = MassUtility.Capacity(pawn);
                    total += cap > 0f ? cap : FallbackPawnCarryCapacityKg;
                }
            }

            return total > 0f ? total : FallbackPawnCarryCapacityKg;
        }
    }

    /// <summary>
    /// Stages bulk starting resources from ScenPart_ScatterThingsNearPlayerStart (e.g. 450 Steel, 300 Wood)
    /// into WorldComponent_OrbitalReserve during an active Planetary Expedition Phase rather than scattering
    /// them onto the provisional survey camp.
    /// </summary>
    [HarmonyPatch(typeof(ScenPart_ScatterThings), nameof(ScenPart_ScatterThings.GenerateIntoMap))]
    public static class ScenPart_ScatterThings_GenerateIntoMap_Patch
    {
        [HarmonyPrefix]
        public static bool Prefix(
            ScenPart_ScatterThings? __instance,
            Map? map,
            ThingDef? ___thingDef,
            ThingDef? ___stuff,
            int ___count,
            QualityCategory? ___quality)
        {
            if (__instance is not ScenPart_ScatterThingsNearPlayerStart || map == null || ___thingDef == null || ___count <= 0)
            {
                return true;
            }

            WorldComponent_OrbitalReserve? reserve = WorldComponent_OrbitalReserve.Instance;
            if (reserve == null || !reserve.IsExpeditionActive || !map.Tile.Valid || map.Tile.tileId != reserve.ProvisionalTileId)
            {
                return true;
            }

            List<Thing> staged = new();
            int remaining = ___count;
            int stackLimit = Math.Max(1, ___thingDef.stackLimit);
            ThingDef? resolvedStuff = ___stuff ?? (___thingDef.MadeFromStuff ? GenStuff.DefaultStuffFor(___thingDef) : null);

            while (remaining > 0)
            {
                int batch = Math.Min(remaining, stackLimit);
                Thing thing = ThingMaker.MakeThing(___thingDef, resolvedStuff);
                thing.stackCount = batch;
                if (___quality.HasValue && thing.TryGetComp<CompQuality>() is CompQuality compQuality)
                {
                    compQuality.SetQuality(___quality.Value, ArtGenerationContext.Outsider);
                }

                staged.Add(thing);
                remaining -= batch;
            }

            int added = reserve.AddReserveThings(staged);
            if (added > 0)
            {
                Log.Message($"[Project Vigilance] Staged {___count}x {___thingDef.defName} ({added} stack(s)) from near-start scatter into orbital reserve.");
            }

            return false;
        }
    }

    [HarmonyPatch(typeof(ScenPart_PlayerPawnsArriveMethod), nameof(ScenPart_PlayerPawnsArriveMethod.PostMapGenerate))]
    public static class ScenPart_PlayerPawnsArriveMethod_PostMapGenerate_Patch
    {
        [HarmonyPostfix]
        public static void Postfix(Map? map)
        {
            WorldComponent_OrbitalReserve? reserve = WorldComponent_OrbitalReserve.Instance;
            if (map == null || reserve == null || !reserve.IsExpeditionActive)
            {
                return;
            }

            if (!map.Tile.Valid || map.Tile.tileId != reserve.ProvisionalTileId)
            {
                return;
            }

            string claimName = DefDatabase<ThingDef>.GetNamedSilentFail(reserve.ClaimItemDefName)?.label ?? "colony beacon";
            string title = VigilanceLoc.Tr("PV_Expedition_LandedTitle", "Planetary Expedition Deployed");
            string body = VigilanceLoc.Tr(
                "PV_Expedition_LandedBody",
                "Your landing party has established a provisional survey camp with a light expedition kit and an indestructible {0}. Heavy scenario supplies ({1} stack(s)) are held in staging reserve.\n\nForm a caravan to survey the surrounding region and use 'Stake Colony Claim' on your chosen tile, or click 'Stake Claim Here' on the camp to make this site permanent and call down your staged supplies.",
                claimName,
                reserve.ReserveItemCount.ToString());

            Find.LetterStack?.ReceiveLetter(title, body, LetterDefOf.NeutralEvent, new GlobalTargetInfo(map.Tile));
        }
    }

    [HarmonyPatch(typeof(SettleInEmptyTileUtility), nameof(SettleInEmptyTileUtility.SettleCommand))]
    public static class SettleInEmptyTileUtility_SettleCommand_Patch
    {
        [HarmonyPostfix]
        public static void Postfix(Caravan? caravan, Command? __result)
        {
            WorldComponent_OrbitalReserve? reserve = WorldComponent_OrbitalReserve.Instance;
            if (caravan == null || __result == null || reserve == null || !reserve.IsExpeditionActive)
            {
                return;
            }

            __result.defaultLabel = VigilanceLoc.Tr("PV_Expedition_StakeClaimLabel", "Stake Colony Claim");
            __result.defaultDesc = VigilanceLoc.Tr(
                "PV_Expedition_StakeClaimDesc",
                "Deploy your claim item to establish a permanent colony on this tile and call down all staged landing reserves.");

            if (!__result.Disabled && !reserve.TryFindClaimItemInCaravan(caravan, out _))
            {
                string claimName = DefDatabase<ThingDef>.GetNamedSilentFail(reserve.ClaimItemDefName)?.label ?? "colony beacon";
                __result.Disable(VigilanceLoc.Tr(
                    "PV_Expedition_ClaimRequiresItem",
                    "Requires {0} in caravan inventory.",
                    claimName));
            }
        }
    }

    [HarmonyPatch(typeof(Settlement), nameof(Settlement.PostMapGenerate))]
    public static class Settlement_PostMapGenerate_Patch
    {
        [HarmonyPostfix]
        public static void Postfix(Settlement? __instance)
        {
            WorldComponent_OrbitalReserve? reserve = WorldComponent_OrbitalReserve.Instance;
            if (__instance == null || reserve == null || !reserve.IsExpeditionActive)
            {
                return;
            }

            if (__instance.Faction != Faction.OfPlayerSilentFail || !__instance.HasMap)
            {
                return;
            }

            if (!__instance.Tile.Valid || __instance.Tile.tileId == reserve.ProvisionalTileId)
            {
                return;
            }

            Map map = __instance.Map;
            if (reserve.TryFindClaimItemOnMap(map, out Thing? claimItem) && claimItem != null && !claimItem.Destroyed)
            {
                claimItem.Destroy(DestroyMode.Vanish);
            }

            IntVec3 dropSpot = MapGenerator.PlayerStartSpot.IsValid ? MapGenerator.PlayerStartSpot : map.Center;
            int delivered = reserve.DeliverReserveToMap(map, dropSpot);
            SendClaimedLetter(__instance.Tile, delivered);
        }
    }

    [HarmonyPatch(typeof(Settlement), nameof(Settlement.GetGizmos))]
    public static class Settlement_GetGizmos_Patch
    {
        [HarmonyPostfix]
        public static IEnumerable<Gizmo> Postfix(IEnumerable<Gizmo> __result, Settlement? __instance)
        {
            HashSet<string> yieldedLabels = new(StringComparer.Ordinal);
            foreach (Gizmo gizmo in __result)
            {
                if (gizmo is Command cmd && !string.IsNullOrEmpty(cmd.defaultLabel))
                {
                    yieldedLabels.Add(cmd.defaultLabel);
                }
                yield return gizmo;
            }

            WorldComponent_OrbitalReserve? reserve = WorldComponent_OrbitalReserve.Instance;
            if (__instance == null || reserve == null || !reserve.IsProvisionalSettlement(__instance) || !__instance.HasMap)
            {
                yield break;
            }

            string stakeLabel = VigilanceLoc.Tr("PV_Expedition_StakeHereLabel", "Stake Claim Here");
            if (yieldedLabels.Add(stakeLabel))
            {
                yield return new Command_Action
                {
                    defaultLabel = stakeLabel,
                    defaultDesc = VigilanceLoc.Tr(
                        "PV_Expedition_StakeHereDesc",
                        "Make this provisional landing camp your permanent colony and deliver all staged landing reserves immediately."),
                    icon = SettleUtility.SettleCommandTex,
                    action = () =>
                    {
                        Map map = __instance.Map;
                        if (reserve.TryFindClaimItemOnMap(map, out Thing? claimItem) && claimItem != null && !claimItem.Destroyed)
                        {
                            claimItem.Destroy(DestroyMode.Vanish);
                        }

                        IntVec3 dropSpot = map.Center;
                        if (map.mapPawns?.FreeColonistsSpawnedCount > 0)
                        {
                            dropSpot = map.mapPawns.FreeColonistsSpawned[0].Position;
                        }

                        int delivered = reserve.DeliverReserveToMap(map, dropSpot);
                        SendClaimedLetter(__instance.Tile, delivered);
                    }
                };
            }

            if (!reserve.TryFindClaimItemOnMap(__instance.Map, out _))
            {
                Command_Action? replaceCmd = BuildReplacementGizmo(
                    reserve,
                    deliverAction: replacement =>
                    {
                        Map map = __instance.Map;
                        IntVec3 spot = map.mapPawns?.FreeColonistsSpawnedCount > 0
                            ? map.mapPawns.FreeColonistsSpawned[0].Position
                            : map.Center;
                        DropPodUtility.DropThingsNear(spot, map, new[] { replacement }, allowFogged: false, canRoofPunch: true, forbid: false);
                    });

                if (replaceCmd != null && yieldedLabels.Add(replaceCmd.defaultLabel))
                {
                    yield return replaceCmd;
                }
            }
        }
    }

    [HarmonyPatch(typeof(Caravan), nameof(Caravan.GetGizmos))]
    public static class Caravan_GetGizmos_Patch
    {
        [HarmonyPostfix]
        public static IEnumerable<Gizmo> Postfix(IEnumerable<Gizmo> __result, Caravan? __instance)
        {
            HashSet<string> yieldedLabels = new(StringComparer.Ordinal);
            foreach (Gizmo gizmo in __result)
            {
                if (gizmo is Command cmd && !string.IsNullOrEmpty(cmd.defaultLabel))
                {
                    yieldedLabels.Add(cmd.defaultLabel);
                }
                yield return gizmo;
            }

            WorldComponent_OrbitalReserve? reserve = WorldComponent_OrbitalReserve.Instance;
            if (__instance == null || !__instance.IsPlayerControlled || reserve == null || !reserve.IsExpeditionActive)
            {
                yield break;
            }

            if (reserve.TryFindClaimItemInCaravan(__instance, out _))
            {
                yield break;
            }

            Command_Action? replaceCmd = BuildReplacementGizmo(
                reserve,
                deliverAction: replacement =>
                {
                    Pawn? carrier = CaravanInventoryUtility.FindPawnToMoveInventoryTo(replacement, __instance.PawnsListForReading, null);
                    if (carrier != null && carrier.inventory?.innerContainer != null)
                    {
                        carrier.inventory.innerContainer.TryAdd(replacement);
                    }
                });

            if (replaceCmd != null && yieldedLabels.Add(replaceCmd.defaultLabel))
            {
                yield return replaceCmd;
            }
        }
    }

    [HarmonyPatch(typeof(Settlement), nameof(Settlement.GetInspectString))]
    public static class Settlement_GetInspectString_Patch
    {
        [HarmonyPostfix]
        public static void Postfix(Settlement? __instance, ref string __result)
        {
            WorldComponent_OrbitalReserve? reserve = WorldComponent_OrbitalReserve.Instance;
            if (__instance == null || reserve == null || !reserve.IsProvisionalSettlement(__instance))
            {
                return;
            }

            string line = VigilanceLoc.Tr(
                "PV_Expedition_ProvisionalInspect",
                "Provisional Landing Camp — {0} staged cargo stack(s) awaiting colony claim",
                reserve.ReserveItemCount.ToString());

            __result = string.IsNullOrEmpty(__result) ? line : $"{__result}\n{line}";
        }
    }

    private static Command_Action? BuildReplacementGizmo(
        WorldComponent_OrbitalReserve reserve,
        Action<Thing> deliverAction)
    {
        string claimName = DefDatabase<ThingDef>.GetNamedSilentFail(reserve.ClaimItemDefName)?.label ?? "colony beacon";
        Command_Action cmd = new()
        {
            defaultLabel = VigilanceLoc.Tr("PV_Expedition_ReplaceBeaconLabel", "Request Replacement {0}", claimName.CapitalizeFirst()),
            defaultDesc = VigilanceLoc.Tr(
                "PV_Expedition_ReplaceBeaconDesc",
                "Request a replacement {0} if the original was lost during the expedition.",
                claimName),
            icon = SettleUtility.SettleCommandTex,
            action = () =>
            {
                int now = Find.TickManager?.TicksGame ?? 0;
                int cooldownDays = GeoscapeMod.Settings?.expeditionBeaconCooldownDays ?? 3;
                Thing? replacement = reserve.CreateReplacementBeacon(now, cooldownDays);
                if (replacement != null)
                {
                    deliverAction(replacement);
                    Messages.Message(
                        VigilanceLoc.Tr("PV_Expedition_ReplaceDelivered", "Replacement {0} delivered.", claimName),
                        MessageTypeDefOf.PositiveEvent,
                        historical: false);
                }
            }
        };

        int currentTick = Find.TickManager?.TicksGame ?? 0;
        if (!reserve.CanRequestReplacementBeacon(currentTick, out int ticksRemaining))
        {
            float days = Mathf.Max(0.1f, ticksRemaining / (float)GenDate.TicksPerDay);
            cmd.Disable(VigilanceLoc.Tr(
                "PV_Expedition_ReplaceCooldown",
                "Replacement request on cooldown ({0} day(s) remaining).",
                days.ToString("0.0")));
        }

        return cmd;
    }

    private static void SendClaimedLetter(PlanetTile tile, int deliveredCount)
    {
        string title = VigilanceLoc.Tr("PV_Expedition_ClaimedTitle", "Colony Claim Staked");
        string body = deliveredCount > 0
            ? VigilanceLoc.Tr(
                "PV_Expedition_ClaimedBodyWithCargo",
                "Your permanent colony claim has been established and {0} staged cargo stack(s) are inbound to the drop zone.",
                deliveredCount.ToString())
            : VigilanceLoc.Tr(
                "PV_Expedition_ClaimedBodyNoCargo",
                "Your permanent colony claim has been established.");

        Find.LetterStack?.ReceiveLetter(title, body, LetterDefOf.PositiveEvent, new GlobalTargetInfo(tile));
    }
}
