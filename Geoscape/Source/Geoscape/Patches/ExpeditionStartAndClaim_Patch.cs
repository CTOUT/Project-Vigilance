using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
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
            if (map == null || startingItems == null || GeoscapeRules.IsTutorialBypassActive)
            {
                return;
            }

            WorldComponent_OrbitalReserve? reserveComp = WorldComponent_OrbitalReserve.Instance;
            if (reserveComp == null)
            {
                return;
            }

            ExpeditionStartMode mode = GeoscapeRules.ExpeditionStart;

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
                bool isEssential = thing is Pawn ||
                                   (thing?.def != null &&
                                    (thing.def.IsMedicine ||
                                     thing.def.IsWeapon ||
                                     thing.def.IsApparel ||
                                     thing.def.IsNutritionGivingIngestible));
                entries.Add(new ExpeditionCargoSplitter.CargoEntry(
                    i,
                    thing?.def?.defName ?? string.Empty,
                    unitMass,
                    thing?.stackCount ?? 0,
                    isEssential));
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

        [HarmonyTranspiler]
        public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            MethodInfo dropMethod = AccessTools.Method(
                typeof(DropPodUtility),
                nameof(DropPodUtility.DropThingGroupsNear));
            MethodInfo shouldForbidMethod = AccessTools.Method(
                typeof(ExpeditionStartingSuppliesUtility),
                nameof(ExpeditionStartingSuppliesUtility.ShouldForbidStartingDropPods));

            List<CodeInstruction> list = new(instructions);
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].Calls(dropMethod))
                {
                    // The 'forbid' argument is 4 instructions before the call (arg 7 of DropThingGroupsNear).
                    int forbidIndex = i - 4;
                    if (forbidIndex >= 0 && list[forbidIndex].opcode == OpCodes.Ldc_I4_1)
                    {
                        list[forbidIndex] = new CodeInstruction(OpCodes.Call, shouldForbidMethod);
                    }
                    break;
                }
            }

            return list;
        }

        [HarmonyPostfix]
        public static void Postfix(Map? map, List<Thing>? startingItems)
        {
            ExpeditionStartingSuppliesUtility.UnforbidStartingSupplies(map, startingItems);
        }
    }

    [HarmonyPatch(typeof(ScenPart_PlayerPawnsArriveMethod), "DoGravship")]
    public static class ScenPart_PlayerPawnsArriveMethod_DoGravship_Patch
    {
        [HarmonyPostfix]
        public static void Postfix(Map? map, List<Thing>? startingItems)
        {
            ExpeditionStartingSuppliesUtility.UnforbidStartingSupplies(map, startingItems);
        }
    }

    [HarmonyPatch(typeof(GenStep_ScatterThings), "ScatterAt")]
    public static class GenStep_ScatterThings_ScatterAt_Patch
    {
        [HarmonyTranspiler]
        public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            MethodInfo forbidMethod = AccessTools.Method(
                typeof(ForbidUtility),
                nameof(ForbidUtility.SetForbidden),
                new[] { typeof(Thing), typeof(bool), typeof(bool) });
            MethodInfo shouldForbidMethod = AccessTools.Method(
                typeof(ExpeditionStartingSuppliesUtility),
                nameof(ExpeditionStartingSuppliesUtility.ShouldForbidScatteredThing));

            List<CodeInstruction> list = new(instructions);
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].Calls(forbidMethod))
                {
                    // In ScatterAt: ldloc.1, ldc.i4.1, ldc.i4.0, call SetForbidden
                    // Index i - 2 is ldc.i4.1 (the 'value' parameter).
                    int forbidIndex = i - 2;
                    if (forbidIndex >= 0 && list[forbidIndex].opcode == OpCodes.Ldc_I4_1)
                    {
                        list[forbidIndex] = new CodeInstruction(OpCodes.Ldarg_0);
                        list.Insert(forbidIndex + 1, new CodeInstruction(OpCodes.Call, shouldForbidMethod));
                    }
                    break;
                }
            }

            return list;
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

            if (map.Parent is Settlement provisionalSettlement)
            {
                provisionalSettlement.Name = VigilanceLoc.Tr("PV_Expedition_LandingSiteName", "Landing Site");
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

            ConfigureSettleAsStakeClaimCommand(
                __result,
                reserve,
                hasClaimItem: reserve.TryFindClaimItemInCaravan(caravan, out _),
                requireItemKey: "PV_Expedition_ClaimRequiresItem",
                requireItemFallback: "Requires {0} in caravan inventory.");
        }
    }

    /// <summary>
    /// Exempts the provisional landing camp from RimWorld's player colony cap while the
    /// Planetary Expedition Phase is active, so players with MaxNumberOfColonies = 1 can
    /// stake their permanent claim on another tile without manually abandoning the camp first.
    /// </summary>
    [HarmonyPatch(typeof(SettleUtility), nameof(SettleUtility.PlayerSettlementsCountLimitReached), MethodType.Getter)]
    public static class SettleUtility_PlayerSettlementsCountLimitReached_Patch
    {
        [HarmonyPostfix]
        public static void Postfix(ref bool __result)
        {
            if (!__result)
            {
                return;
            }

            WorldComponent_OrbitalReserve? reserve = WorldComponent_OrbitalReserve.Instance;
            if (reserve == null || !reserve.IsExpeditionActive || Find.WorldObjects?.Settlements == null)
            {
                return;
            }

            int totalPlayerSettlements = 0;
            bool hasProvisional = false;
            List<Settlement> settlements = Find.WorldObjects.Settlements;
            for (int i = 0; i < settlements.Count; i++)
            {
                Settlement s = settlements[i];
                if (s != null && !s.Destroyed && s.Faction == Faction.OfPlayerSilentFail)
                {
                    totalPlayerSettlements++;
                    if (reserve.IsProvisionalSettlement(s))
                    {
                        hasProvisional = true;
                    }
                }
            }

            __result = ExpeditionEligibility.IsSettlementLimitReachedExcludingProvisional(
                totalPlayerSettlements,
                hasProvisional,
                Prefs.MaxNumberOfPlayerSettlements);
        }
    }

    /// <summary>
    /// Exempts the provisional Landing Site from vanilla's 1-tile settlement adjacency block
    /// while the expedition is active, since staking a claim automatically abandons the Landing Site.
    /// </summary>
    [HarmonyPatch(typeof(WorldObjectsHolder), nameof(WorldObjectsHolder.AnySettlementBaseAtOrAdjacent), new[] { typeof(PlanetTile) })]
    public static class WorldObjectsHolder_AnySettlementBaseAtOrAdjacent_Patch
    {
        [HarmonyPostfix]
        public static void Postfix(PlanetTile tile, ref bool __result)
        {
            if (__result && ShouldExemptProvisionalAdjacency(tile))
            {
                __result = false;
            }
        }
    }

    [HarmonyPatch(typeof(WorldObjectsHolder), nameof(WorldObjectsHolder.AnySettlementBaseAtOrAdjacent), new[] { typeof(PlanetTile), typeof(WorldObject) }, new[] { ArgumentType.Normal, ArgumentType.Out })]
    public static class WorldObjectsHolder_AnySettlementBaseAtOrAdjacent_Out_Patch
    {
        [HarmonyPostfix]
        public static void Postfix(PlanetTile tile, ref WorldObject? wo, ref bool __result)
        {
            if (__result && ShouldExemptProvisionalAdjacency(tile))
            {
                __result = false;
                wo = null;
            }
        }
    }

    private static bool ShouldExemptProvisionalAdjacency(PlanetTile tile)
    {
        if (!tile.Valid)
        {
            return false;
        }

        WorldComponent_OrbitalReserve? reserve = WorldComponent_OrbitalReserve.Instance;
        if (reserve == null || !reserve.IsExpeditionActive || Find.WorldObjects?.Settlements == null || Find.WorldGrid == null)
        {
            return false;
        }

        List<Settlement> settlements = Find.WorldObjects.Settlements;
        bool foundProvisionalAdjacent = false;
        for (int i = 0; i < settlements.Count; i++)
        {
            Settlement s = settlements[i];
            if (s == null || s.Destroyed || !s.Tile.Valid)
            {
                continue;
            }

            if (s.Tile == tile)
            {
                return false;
            }

            if (Find.WorldGrid.IsNeighbor(tile, s.Tile))
            {
                if (reserve.IsProvisionalSettlement(s))
                {
                    foundProvisionalAdjacent = true;
                }
                else
                {
                    return false;
                }
            }
        }

        return foundProvisionalAdjacent;
    }

    [HarmonyPatch(typeof(SettleInExistingMapUtility), nameof(SettleInExistingMapUtility.SettleCommand))]
    public static class SettleInExistingMapUtility_SettleCommand_Patch
    {
        [HarmonyPostfix]
        public static void Postfix(Map? map, Command? __result)
        {
            WorldComponent_OrbitalReserve? reserve = WorldComponent_OrbitalReserve.Instance;
            if (map == null || __result == null || reserve == null || !reserve.IsExpeditionActive)
            {
                return;
            }

            if (map.Parent is Settlement s && reserve.IsProvisionalSettlement(s))
            {
                return;
            }

            ConfigureSettleAsStakeClaimCommand(
                __result,
                reserve,
                hasClaimItem: reserve.TryFindClaimItemOnMap(map, out _),
                requireItemKey: "PV_Expedition_ClaimRequiresItemOnMap",
                requireItemFallback: "Requires {0} on this map.");
        }
    }

    [HarmonyPatch(typeof(SettleInExistingMapUtility), nameof(SettleInExistingMapUtility.Settle))]
    public static class SettleInExistingMapUtility_Settle_Patch
    {
        [HarmonyPostfix]
        public static void Postfix(Map? map)
        {
            WorldComponent_OrbitalReserve? reserve = WorldComponent_OrbitalReserve.Instance;
            if (map == null || reserve == null || !reserve.IsExpeditionActive)
            {
                return;
            }

            if (!map.Tile.Valid || map.Tile.tileId == reserve.ProvisionalTileId)
            {
                return;
            }

            CompleteRemoteColonyClaim(
                map,
                reserve,
                dropSpot: map.mapPawns?.FreeColonistsSpawnedCount > 0
                    ? map.mapPawns.FreeColonistsSpawned[0].Position
                    : map.Center,
                checkArrivingCaravans: false);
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
            CompleteRemoteColonyClaim(
                map,
                reserve,
                dropSpot: MapGenerator.PlayerStartSpot.IsValid ? MapGenerator.PlayerStartSpot : map.Center,
                checkArrivingCaravans: true);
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

            Command_Action stakeCmd = CreateStakeClaimHereCommand(__instance.Map, reserve);
            if (yieldedLabels.Add(stakeCmd.defaultLabel))
            {
                yield return stakeCmd;
            }

            if (!reserve.AnyClaimItemExists())
            {
                Command_Action? replaceCmd = BuildReplacementGizmo(
                    reserve,
                    deliverAction: replacement =>
                    {
                        Map map = __instance.Map;
                        IntVec3 spot = map.mapPawns?.FreeColonistsSpawnedCount > 0
                            ? map.mapPawns.FreeColonistsSpawned[0].Position
                            : map.Center;
                        if (DropCellFinder.TryFindDropSpotNear(spot, map, out IntVec3 safeSpot, allowFogged: false, canRoofPunch: false, allowIndoors: false))
                        {
                            spot = safeSpot;
                        }
                        DropPodUtility.DropThingsNear(spot, map, new[] { replacement }, allowFogged: false, canRoofPunch: false, forbid: false);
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

            if (reserve.AnyClaimItemExists())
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

    /// <summary>
    /// Exposes "Stake Claim Here" directly on a colonist carrying the expedition claim item
    /// in their inventory while on the provisional landing camp map.
    /// </summary>
    [HarmonyPatch(typeof(Pawn), nameof(Pawn.GetGizmos))]
    public static class Pawn_GetGizmos_Patch
    {
        [HarmonyPostfix]
        public static IEnumerable<Gizmo> Postfix(IEnumerable<Gizmo> __result, Pawn? __instance)
        {
            HashSet<string>? yieldedLabels = null;
            WorldComponent_OrbitalReserve? reserve = WorldComponent_OrbitalReserve.Instance;
            bool eligible = __instance != null &&
                            reserve != null &&
                            reserve.IsExpeditionActive &&
                            __instance.Spawned &&
                            __instance.IsColonistPlayerControlled &&
                            __instance.Map != null &&
                            __instance.Map.Tile.Valid &&
                            __instance.Map.Tile.tileId == reserve.ProvisionalTileId &&
                            reserve.TryFindClaimItemInPawnInventory(__instance, out _);

            foreach (Gizmo gizmo in __result)
            {
                if (eligible && gizmo is Command cmd && !string.IsNullOrEmpty(cmd.defaultLabel))
                {
                    yieldedLabels ??= new HashSet<string>(StringComparer.Ordinal);
                    yieldedLabels.Add(cmd.defaultLabel);
                }
                yield return gizmo;
            }

            if (!eligible || __instance == null || reserve == null)
            {
                yield break;
            }

            Command_Action stakeCmd = CreateStakeClaimHereCommand(__instance.Map, reserve, __instance.Position);
            if (yieldedLabels == null || yieldedLabels.Add(stakeCmd.defaultLabel))
            {
                yield return stakeCmd;
            }
        }
    }

    internal static Command_Action CreateStakeClaimHereCommand(
        Map? map,
        WorldComponent_OrbitalReserve reserve,
        IntVec3? preferredAnchor = null) => new()
    {
        defaultLabel = VigilanceLoc.Tr("PV_Expedition_StakeHereLabel", "Stake Claim Here"),
        defaultDesc = VigilanceLoc.Tr(
            "PV_Expedition_StakeHereDesc",
            "Make this provisional landing camp your permanent colony and deliver all staged landing reserves immediately."),
        icon = SettleUtility.SettleCommandTex,
        action = () => StakeClaimOnProvisionalMap(map, reserve, preferredAnchor)
    };

    private static void ConfigureSettleAsStakeClaimCommand(
        Command command,
        WorldComponent_OrbitalReserve reserve,
        bool hasClaimItem,
        string requireItemKey,
        string requireItemFallback)
    {
        command.defaultLabel = VigilanceLoc.Tr("PV_Expedition_StakeClaimLabel", "Stake Colony Claim");
        command.defaultDesc = VigilanceLoc.Tr(
            "PV_Expedition_StakeClaimDesc",
            "Deploy your claim item to establish a permanent colony on this tile and call down all staged landing reserves.");

        if (!command.Disabled && !hasClaimItem)
        {
            string claimName = DefDatabase<ThingDef>.GetNamedSilentFail(reserve.ClaimItemDefName)?.label ?? "colony beacon";
            command.Disable(VigilanceLoc.Tr(requireItemKey, requireItemFallback, claimName));
        }
    }

    private static void CompleteRemoteColonyClaim(
        Map map,
        WorldComponent_OrbitalReserve reserve,
        IntVec3 dropSpot,
        bool checkArrivingCaravans)
    {
        if (reserve.TryFindClaimItemOnMap(map, out Thing? claimItem) && claimItem != null && !claimItem.Destroyed)
        {
            claimItem.Destroy(DestroyMode.Vanish);
        }
        else if (checkArrivingCaravans && Find.WorldObjects?.Caravans != null)
        {
            List<Caravan> caravans = Find.WorldObjects.Caravans;
            for (int i = 0; i < caravans.Count; i++)
            {
                Caravan c = caravans[i];
                if (c != null && c.Tile == map.Tile && reserve.TryFindClaimItemInCaravan(c, out Thing? caravanClaim) && caravanClaim != null && !caravanClaim.Destroyed)
                {
                    caravanClaim.Destroy(DestroyMode.Vanish);
                    break;
                }
            }
        }

        ExpeditionTheme activeTheme = reserve.Theme;
        int delivered = reserve.DeliverReserveToMap(map, dropSpot, out LookTargets? focusTarget);
        SendClaimedLetter(map.Tile, delivered, activeTheme, focusTarget);
    }

    internal static void StakeClaimOnProvisionalMap(
        Map? map,
        WorldComponent_OrbitalReserve? reserve,
        IntVec3? preferredAnchor = null)
    {
        if (map == null || reserve == null || !reserve.IsExpeditionActive)
        {
            return;
        }

        IntVec3 dropSpot = preferredAnchor.HasValue && preferredAnchor.Value.IsValid
            ? preferredAnchor.Value
            : map.Center;

        if (reserve.TryFindClaimItemOnMap(map, out Thing? claimItem) && claimItem != null && !claimItem.Destroyed)
        {
            if (!preferredAnchor.HasValue && claimItem.Spawned && claimItem.Position.IsValid)
            {
                dropSpot = claimItem.Position;
            }
            claimItem.Destroy(DestroyMode.Vanish);
        }
        else if (!preferredAnchor.HasValue && map.mapPawns?.FreeColonistsSpawnedCount > 0)
        {
            dropSpot = map.mapPawns.FreeColonistsSpawned[0].Position;
        }

        if (map.Parent is Settlement claimedSettlement)
        {
            string landingSiteName = VigilanceLoc.Tr("PV_Expedition_LandingSiteName", "Landing Site");
            if (string.Equals(claimedSettlement.Name, landingSiteName, StringComparison.OrdinalIgnoreCase))
            {
                claimedSettlement.Name = VigilanceLoc.Tr("PV_Expedition_ColonyName", "Colony");
            }
        }

        ExpeditionTheme activeTheme = reserve.Theme;
        int delivered = reserve.DeliverReserveToMap(map, dropSpot, out LookTargets? focusTarget);
        SendClaimedLetter(map.Tile, delivered, activeTheme, focusTarget);
    }

    private static void SendClaimedLetter(PlanetTile tile, int deliveredCount, ExpeditionTheme theme, LookTargets? focusTarget = null)
    {
        string title = VigilanceLoc.Tr("PV_Expedition_ClaimedTitle", "Colony Claim Staked");
        string body = deliveredCount > 0
            ? theme == ExpeditionTheme.Tribal
                ? VigilanceLoc.Tr(
                    "PV_Expedition_ClaimedBodyTribal",
                    "Your permanent homeland has been consecrated. Tribal pack-animal supply bearers are arriving with your {0} cached cargo stack(s).",
                    deliveredCount.ToString())
                : VigilanceLoc.Tr(
                    "PV_Expedition_ClaimedBodyWithCargo",
                    "Your permanent colony claim has been established and {0} staged cargo stack(s) are inbound to the drop zone.",
                    deliveredCount.ToString())
            : VigilanceLoc.Tr(
                "PV_Expedition_ClaimedBodyNoCargo",
                "Your permanent colony claim has been established.");

        LookTargets targets = focusTarget ?? new LookTargets(new GlobalTargetInfo(tile));
        Find.LetterStack?.ReceiveLetter(title, body, LetterDefOf.PositiveEvent, targets);
    }
}
