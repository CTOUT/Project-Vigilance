using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ProjectVigilance.Geoscape;
using ProjectVigilance.Geoscape.Expedition;
using ProjectVigilance.Geoscape.Patches;
using ProjectVigilance.Geoscape.Rules;
using RimWorld;
using Verse;

namespace Geoscape.Tests;

[TestClass]
[DoNotParallelize]
public sealed class ExpeditionStartTests
{
    [TestInitialize]
    public void Init()
    {
        GeoscapeTestHarness.ResetAllStaticState();
        TileScarGuard.IsSuppressingTileScars = false;
        TribalSupplyDeliveryUtility.ResetStaticState();
        GeoscapeRules.TutorialModeOverrideForTesting = null;
    }

    [TestCleanup]
    public void Cleanup()
    {
        GeoscapeRules.TutorialModeOverrideForTesting = null;
        TribalSupplyDeliveryUtility.ResetStaticState();
        TileScarGuard.IsSuppressingTileScars = false;
        GeoscapeTestHarness.ResetAllStaticState();
    }

    [TestMethod]
    [DataRow(ExpeditionStartMode.Disabled, true, PlayerPawnsArriveMethod.DropPods, true, false, false, false)]
    [DataRow(ExpeditionStartMode.ScenarioDefault, true, PlayerPawnsArriveMethod.DropPods, true, false, false, true)]
    [DataRow(ExpeditionStartMode.ScenarioDefault, true, PlayerPawnsArriveMethod.Standing, true, false, false, false)]
    [DataRow(ExpeditionStartMode.ForceExpedition, true, PlayerPawnsArriveMethod.DropPods, true, false, false, true)]
    [DataRow(ExpeditionStartMode.ForceExpedition, true, PlayerPawnsArriveMethod.Standing, true, false, false, true)]
    [DataRow(ExpeditionStartMode.ForceExpedition, false, PlayerPawnsArriveMethod.DropPods, true, false, false, false)]
    [DataRow(ExpeditionStartMode.ForceExpedition, true, PlayerPawnsArriveMethod.DropPods, false, false, false, false)]
    [DataRow(ExpeditionStartMode.ForceExpedition, true, PlayerPawnsArriveMethod.DropPods, true, true, false, false)]
    [DataRow(ExpeditionStartMode.ForceExpedition, true, PlayerPawnsArriveMethod.DropPods, true, false, true, false)]
    public void ShouldUseExpeditionStart_EvaluatesEligibilityMatrix(
        ExpeditionStartMode mode,
        bool scenarioEligible,
        PlayerPawnsArriveMethod method,
        bool startTileIsSurface,
        bool odysseyGravshipStart,
        bool hasOrbitalOrForcedMapParts,
        bool expected)
    {
        bool actual = ExpeditionEligibility.ShouldUseExpeditionStart(
            mode,
            scenarioEligible,
            method,
            startTileIsSurface,
            odysseyGravshipStart,
            hasOrbitalOrForcedMapParts);

        Assert.AreEqual(expected, actual);
    }

    [TestMethod]
    public void ResolveTheme_AndClaimItemDefName_MatchTechTiers()
    {
        Assert.AreEqual(ExpeditionTheme.Spacer, ExpeditionEligibility.ResolveTheme(null, PlayerPawnsArriveMethod.DropPods));
        Assert.AreEqual(ExpeditionTheme.Tribal, ExpeditionEligibility.ResolveTheme(null, PlayerPawnsArriveMethod.Standing));
        Assert.AreEqual(ExpeditionTheme.Industrial, ExpeditionEligibility.ResolveTheme(ExpeditionTheme.Industrial, PlayerPawnsArriveMethod.DropPods));

        Assert.AreEqual(ExpeditionEligibility.ColonyBeaconDefName, ExpeditionEligibility.GetClaimItemDefName(ExpeditionTheme.Spacer));
        Assert.AreEqual(ExpeditionEligibility.ClaimMarkerDefName, ExpeditionEligibility.GetClaimItemDefName(ExpeditionTheme.Industrial));
        Assert.AreEqual(ExpeditionEligibility.ClaimStandardDefName, ExpeditionEligibility.GetClaimItemDefName(ExpeditionTheme.Tribal));
    }

    [TestMethod]
    public void IsOrbitalOrForcedMapPartTypeName_AllowsScenarioBasePlanetLayer_BypassesOrbitalStarts()
    {
        Assert.IsFalse(ExpeditionEligibility.IsOrbitalOrForcedMapPartTypeName("ScenPart_PlanetLayer"));
        Assert.IsFalse(ExpeditionEligibility.IsOrbitalOrForcedMapPartTypeName("ScenPart_StartingThing_Defined"));
        Assert.IsFalse(ExpeditionEligibility.IsOrbitalOrForcedMapPartTypeName(null));

        Assert.IsTrue(ExpeditionEligibility.IsOrbitalOrForcedMapPartTypeName("ScenPart_ForcedMap"));
        Assert.IsTrue(ExpeditionEligibility.IsOrbitalOrForcedMapPartTypeName("ScenPart_GravshipStart"));
        Assert.IsTrue(ExpeditionEligibility.IsOrbitalOrForcedMapPartTypeName("SaveOurShip2_OrbitalStart"));
        Assert.IsTrue(ExpeditionEligibility.IsOrbitalOrForcedMapPartTypeName("SOS2_ShipStart"));
    }

    [TestMethod]
    public void IsSettlementLimitReachedExcludingProvisional_ExemptsProvisionalCamp()
    {
        Assert.IsFalse(ExpeditionEligibility.IsSettlementLimitReachedExcludingProvisional(
            totalPlayerSettlements: 1,
            hasActiveProvisionalSettlement: true,
            maxColonies: 1));

        Assert.IsTrue(ExpeditionEligibility.IsSettlementLimitReachedExcludingProvisional(
            totalPlayerSettlements: 1,
            hasActiveProvisionalSettlement: false,
            maxColonies: 1));

        Assert.IsTrue(ExpeditionEligibility.IsSettlementLimitReachedExcludingProvisional(
            totalPlayerSettlements: 2,
            hasActiveProvisionalSettlement: true,
            maxColonies: 1));
    }

    [TestMethod]
    public void SplitByMass_UnderBudget_KeepsAllItemsInKit()
    {
        List<ExpeditionCargoSplitter.CargoEntry> entries = new()
        {
            new(0, "MealSurvivalPack", 0.3f, 20), // 6 kg
            new(1, "MedicineIndustrial", 0.5f, 10) // 5 kg
        };

        ExpeditionCargoSplitter.CargoSplitResult split = ExpeditionCargoSplitter.SplitByMass(
            entries,
            partyCarryCapacityKg: 100f,
            carryFraction: 0.60f);

        Assert.AreEqual(2, split.KitIndices.Count);
        Assert.AreEqual(0, split.ReserveIndices.Count);
        Assert.AreEqual(11f, split.KitMass, 0.01f);
        Assert.AreEqual(0f, split.ReserveMass, 0.01f);
    }

    [TestMethod]
    public void SplitByMass_OverBudget_MovesHeaviestStacksFirstToReserve()
    {
        List<ExpeditionCargoSplitter.CargoEntry> entries = new()
        {
            new(0, "Silver", 0.008f, 800),         // 6.4 kg
            new(1, "Steel", 0.5f, 450),            // 225 kg (heaviest)
            new(2, "ComponentIndustrial", 0.6f, 30), // 18 kg
            new(3, "MealSurvivalPack", 0.3f, 40),  // 12 kg
            new(4, "WoodLog", 0.4f, 300)           // 120 kg (second heaviest)
        };

        // Party capacity 105 kg * 0.60 = 63 kg budget. Total = 381.4 kg.
        // Removing Steel (225) -> 156.4 kg; removing WoodLog (120) -> 36.4 kg <= 63 kg.
        ExpeditionCargoSplitter.CargoSplitResult split = ExpeditionCargoSplitter.SplitByMass(
            entries,
            partyCarryCapacityKg: 105f,
            carryFraction: 0.60f);

        CollectionAssert.AreEquivalent(new[] { 1, 4 }, split.ReserveIndices);
        CollectionAssert.AreEquivalent(new[] { 0, 2, 3 }, split.KitIndices);
        Assert.IsTrue(split.KitMass <= 63.01f, $"Expected kit mass <= 63 kg, got {split.KitMass:F2} kg.");
    }

    [TestMethod]
    public void SplitByMass_ZeroCarryCapacity_KeepsZeroMassItemsAndMovesHeavyStacks()
    {
        List<ExpeditionCargoSplitter.CargoEntry> entries = new()
        {
            new(0, "WeightlessToken", 0f, 1),
            new(1, "Steel", 0.5f, 100)
        };

        ExpeditionCargoSplitter.CargoSplitResult split = ExpeditionCargoSplitter.SplitByMass(
            entries,
            partyCarryCapacityKg: 0f,
            carryFraction: 0.60f);

        CollectionAssert.AreEquivalent(new[] { 0 }, split.KitIndices);
        CollectionAssert.AreEquivalent(new[] { 1 }, split.ReserveIndices);
    }

    [TestMethod]
    public void WorldComponent_OrbitalReserve_DefaultStateIsInactiveForOlderSaves()
    {
        WorldComponent_OrbitalReserve comp =
            (WorldComponent_OrbitalReserve)RuntimeHelpers.GetUninitializedObject(typeof(WorldComponent_OrbitalReserve));

        Assert.IsFalse(comp.IsExpeditionActive);
        Assert.IsFalse(comp.HasReserveItems);
        Assert.AreEqual(0, comp.ReserveItemCount);
        Assert.IsTrue(comp.CanRequestReplacementBeacon(currentTick: 1000, out int remaining));
        Assert.AreEqual(0, remaining);
    }

    [TestMethod]
    public void TileScarGuard_NestedPushPop_MaintainsDepthSafety()
    {
        Assert.IsFalse(TileScarGuard.IsSuppressingTileScars);

        TileScarGuard.RunWithSuppressedScars(() =>
        {
            Assert.IsTrue(TileScarGuard.IsSuppressingTileScars);
            TileScarGuard.RunWithSuppressedScars(() =>
            {
                Assert.IsTrue(TileScarGuard.IsSuppressingTileScars);
            });
            Assert.IsTrue(TileScarGuard.IsSuppressingTileScars, "Inner scope exit must preserve outer suppression.");
        });

        Assert.IsFalse(TileScarGuard.IsSuppressingTileScars);
    }

    [TestMethod]
    public void GeoscapeSettings_ResetToDefaults_RestoresExpeditionDefaults()
    {
        GeoscapeMod.Settings.expeditionStartMode = ExpeditionStartMode.ForceExpedition;
        GeoscapeMod.Settings.expeditionKitCarryFraction = 0.85f;
        GeoscapeMod.Settings.expeditionBeaconCooldownDays = 7;
        GeoscapeMod.Settings.applySettingsToDevQuicktest = true;
        GeoscapeMod.Settings.enableBlindFlightDiversion = false;

        GeoscapeMod.Settings.ResetToDefaults();

        Assert.AreEqual(ExpeditionStartMode.Disabled, GeoscapeMod.Settings.expeditionStartMode);
        Assert.AreEqual(0.60f, GeoscapeMod.Settings.expeditionKitCarryFraction, 0.001f);
        Assert.AreEqual(3, GeoscapeMod.Settings.expeditionBeaconCooldownDays);
        Assert.IsFalse(GeoscapeMod.Settings.applySettingsToDevQuicktest);
        Assert.IsTrue(GeoscapeMod.Settings.enableBlindFlightDiversion);
    }

    [TestMethod]
    public void BlindFlightDiversionUtility_DirectlyViableTarget_ReturnsUnchangedWithoutDivert()
    {
        RimWorld.Planet.PlanetTile target = new(100);
        RimWorld.Planet.PlanetTile resolved = ProjectVigilance.Geoscape.Sensory.BlindFlightDiversionUtility.ResolveNearestViableLandingTile(
            target,
            isViableAndWithinFuelRange: t => t.tileId == 100,
            getNeighbors: (_, _) => { },
            maxSearchRadius: 10,
            out bool wasDiverted);

        Assert.AreEqual(100, resolved.tileId);
        Assert.IsFalse(wasDiverted);
    }

    [TestMethod]
    public void BlindFlightDiversionUtility_UnviableTarget_DivertsToClosestViableInFuelRange()
    {
        // Linear chain: 10 (ocean) -> 11 (ocean) -> 12 (land, in fuel) -> 13 (land, out of fuel)
        Dictionary<int, int[]> graph = new()
        {
            [10] = new[] { 11, 20 },
            [11] = new[] { 10, 12 },
            [12] = new[] { 11, 13 },
            [20] = new[] { 10, 21 }, // 20 is land, but outside fuel range!
            [21] = new[] { 20 }
        };

        RimWorld.Planet.PlanetTile resolved = ProjectVigilance.Geoscape.Sensory.BlindFlightDiversionUtility.ResolveNearestViableLandingTile(
            new RimWorld.Planet.PlanetTile(10),
            isViableAndWithinFuelRange: t => t.tileId == 12,
            getNeighbors: (t, list) =>
            {
                if (graph.TryGetValue(t.tileId, out int[]? next))
                {
                    for (int i = 0; i < next.Length; i++)
                    {
                        list.Add(new RimWorld.Planet.PlanetTile(next[i]));
                    }
                }
            },
            maxSearchRadius: 5,
            out bool wasDiverted);

        Assert.AreEqual(12, resolved.tileId);
        Assert.IsTrue(wasDiverted);
    }

    [TestMethod]
    public void BlindFlightDiversionUtility_NoViableTileWithinFuelRange_ReturnsInvalid()
    {
        RimWorld.Planet.PlanetTile resolved = ProjectVigilance.Geoscape.Sensory.BlindFlightDiversionUtility.ResolveNearestViableLandingTile(
            new RimWorld.Planet.PlanetTile(10),
            isViableAndWithinFuelRange: _ => false,
            getNeighbors: (t, list) =>
            {
                if (t.tileId < 15)
                {
                    list.Add(new RimWorld.Planet.PlanetTile(t.tileId + 1));
                }
            },
            maxSearchRadius: 5,
            out bool wasDiverted);

        Assert.IsFalse(resolved.Valid);
        Assert.IsFalse(wasDiverted);
    }

    [TestMethod]
    public void WorldDrawLayer_RadarCoverage_ShouldFinalizeSubMesh_RejectsEmptySubMeshes()
    {
        Assert.IsFalse(ProjectVigilance.Geoscape.Sensory.WorldDrawLayer_RadarCoverage.ShouldFinalizeSubMesh(0, 0));
        Assert.IsFalse(ProjectVigilance.Geoscape.Sensory.WorldDrawLayer_RadarCoverage.ShouldFinalizeSubMesh(3, 0));
        Assert.IsFalse(ProjectVigilance.Geoscape.Sensory.WorldDrawLayer_RadarCoverage.ShouldFinalizeSubMesh(0, 3));
        Assert.IsTrue(ProjectVigilance.Geoscape.Sensory.WorldDrawLayer_RadarCoverage.ShouldFinalizeSubMesh(3, 3));
    }

    [TestMethod]
    public void SensoryManager_LayerGuards_RejectInvalidTileAndAcceptHeadlessSurfaceTile()
    {
        Assert.IsFalse(ProjectVigilance.Geoscape.Sensory.SensoryManager.IsSurfaceTile(RimWorld.Planet.PlanetTile.Invalid));
        Assert.IsFalse(ProjectVigilance.Geoscape.Sensory.SensoryManager.IsSpaceTile(RimWorld.Planet.PlanetTile.Invalid));
        Assert.IsTrue(ProjectVigilance.Geoscape.Sensory.SensoryManager.IsSurfaceTile(new RimWorld.Planet.PlanetTile(42)));
        Assert.IsFalse(ProjectVigilance.Geoscape.Sensory.SensoryManager.IsSpaceTile(new RimWorld.Planet.PlanetTile(42)));
    }

    [TestMethod]
    public void DevQuicktestSettings_ShouldApply_RequiresBothDevModeAndOptIn()
    {
        Assert.IsFalse(DevQuicktestSettings_Patch.ShouldApplyToDevQuicktest(devModeActive: false, settingEnabled: false));
        Assert.IsFalse(DevQuicktestSettings_Patch.ShouldApplyToDevQuicktest(devModeActive: false, settingEnabled: true));
        Assert.IsFalse(DevQuicktestSettings_Patch.ShouldApplyToDevQuicktest(devModeActive: true, settingEnabled: false));
        Assert.IsTrue(DevQuicktestSettings_Patch.ShouldApplyToDevQuicktest(devModeActive: true, settingEnabled: true));
    }

    [TestMethod]
    public void TribalSupplyDeliveryUtility_ComputeBearerCount_ScalesWithMassAndClampsToRange()
    {
        Assert.AreEqual(0, TribalSupplyDeliveryUtility.ComputeBearerCount(stackCount: 0, totalMassKg: 0f));
        Assert.AreEqual(1, TribalSupplyDeliveryUtility.ComputeBearerCount(stackCount: 1, totalMassKg: 500f));
        Assert.AreEqual(1, TribalSupplyDeliveryUtility.ComputeBearerCount(stackCount: 5, totalMassKg: 80f));
        Assert.AreEqual(2, TribalSupplyDeliveryUtility.ComputeBearerCount(stackCount: 5, totalMassKg: 200f));
        Assert.AreEqual(3, TribalSupplyDeliveryUtility.ComputeBearerCount(stackCount: 10, totalMassKg: 900f));
    }

    [TestMethod]
    public void TribalSupplyDeliveryUtility_ProtectionRegistry_TracksAndClearsBearers()
    {
        Verse.Pawn fakeBearer = (Verse.Pawn)RuntimeHelpers.GetUninitializedObject(typeof(Verse.Pawn));
        fakeBearer.thingIDNumber = 424242;

        Assert.IsFalse(TribalSupplyDeliveryUtility.HasActiveBearers);
        Assert.IsFalse(TribalSupplyDeliveryUtility.IsProtectedSupplyBearer(fakeBearer));

        TribalSupplyDeliveryUtility.RegisterBearer(fakeBearer);
        Assert.IsTrue(TribalSupplyDeliveryUtility.HasActiveBearers);
        Assert.IsTrue(TribalSupplyDeliveryUtility.IsProtectedSupplyBearer(fakeBearer));

        TribalSupplyDeliveryUtility.UnregisterBearer(fakeBearer);
        Assert.IsFalse(TribalSupplyDeliveryUtility.HasActiveBearers);
        Assert.IsFalse(TribalSupplyDeliveryUtility.IsProtectedSupplyBearer(fakeBearer));
    }

    [TestMethod]
    public void GeoscapeRules_TutorialBypass_ForcesOmniscientManualTargetingAndDisablesExpedition()
    {
        GeoscapeMod.Settings.visibilityMode = ProjectVigilance.Geoscape.Sensory.VisibilityMode.FogOfWar;
        GeoscapeMod.Settings.startingSiteSelection = StartingSiteSelectionMode.AutomatedLandfall;
        GeoscapeMod.Settings.expeditionStartMode = ExpeditionStartMode.ForceExpedition;

        GeoscapeRules.TutorialModeOverrideForTesting = true;
        Assert.IsTrue(GeoscapeRules.IsTutorialBypassActive);
        Assert.AreEqual(ProjectVigilance.Geoscape.Sensory.VisibilityMode.Omniscient, GeoscapeRules.VisibilityMode);
        Assert.AreEqual(StartingSiteSelectionMode.ManualTargeting, GeoscapeRules.StartingSiteSelection);
        Assert.AreEqual(ExpeditionStartMode.Disabled, GeoscapeRules.ExpeditionStart);

        GeoscapeRules.TutorialModeOverrideForTesting = false;
        Assert.IsFalse(GeoscapeRules.IsTutorialBypassActive);
        Assert.AreEqual(ProjectVigilance.Geoscape.Sensory.VisibilityMode.FogOfWar, GeoscapeRules.VisibilityMode);
        Assert.AreEqual(StartingSiteSelectionMode.AutomatedLandfall, GeoscapeRules.StartingSiteSelection);
        Assert.AreEqual(ExpeditionStartMode.ForceExpedition, GeoscapeRules.ExpeditionStart);
    }

    [TestMethod]
    public void SplitByMass_KeepsEssentialItemsInKitAndMovesBulkToReserve()
    {
        var entries = new[]
        {
            new ExpeditionCargoSplitter.CargoEntry(0, "MealSurvivalPack", 0.3f, 50, IsEssential: true),
            new ExpeditionCargoSplitter.CargoEntry(1, "MedicineIndustrial", 0.5f, 30, IsEssential: true),
            new ExpeditionCargoSplitter.CargoEntry(2, "Steel", 0.5f, 200, IsEssential: false),
            new ExpeditionCargoSplitter.CargoEntry(3, "WoodLog", 0.4f, 100, IsEssential: false),
            new ExpeditionCargoSplitter.CargoEntry(4, "Dog", 25f, 1, IsEssential: true)
        };

        ExpeditionCargoSplitter.CargoSplitResult split = ExpeditionCargoSplitter.SplitByMass(entries, partyCarryCapacityKg: 100f, carryFraction: 0.40f);

        CollectionAssert.Contains(split.KitIndices, 0);
        CollectionAssert.Contains(split.KitIndices, 1);
        CollectionAssert.Contains(split.KitIndices, 4);
        CollectionAssert.Contains(split.ReserveIndices, 2);
        CollectionAssert.Contains(split.ReserveIndices, 3);
    }

    [TestMethod]
    public void ExpeditionStartingSuppliesUtility_ShouldForbidStartingDropPods_FollowsSettings()
    {
        GeoscapeMod.Settings.allowStartingSuppliesByDefault = true;
        Assert.IsFalse(ExpeditionStartingSuppliesUtility.ShouldForbidStartingDropPods());

        GeoscapeMod.Settings.allowStartingSuppliesByDefault = false;
        Assert.IsTrue(ExpeditionStartingSuppliesUtility.ShouldForbidStartingDropPods());

        GeoscapeMod.Settings.allowStartingSuppliesByDefault = true;
    }

    [TestMethod]
    public void ExpeditionStartingSuppliesUtility_ShouldForbidScatteredThing_OnlyAllowsNearPlayerStart()
    {
        GenStep_ScatterThings nearStep = (GenStep_ScatterThings)RuntimeHelpers.GetUninitializedObject(typeof(GenStep_ScatterThings));
        nearStep.nearPlayerStart = true;

        GenStep_ScatterThings ruinsStep = (GenStep_ScatterThings)RuntimeHelpers.GetUninitializedObject(typeof(GenStep_ScatterThings));
        ruinsStep.nearPlayerStart = false;

        GeoscapeMod.Settings.allowStartingSuppliesByDefault = true;
        Assert.IsFalse(ExpeditionStartingSuppliesUtility.ShouldForbidScatteredThing(nearStep), "Starting scatter near player start should be allowed.");
        Assert.IsTrue(ExpeditionStartingSuppliesUtility.ShouldForbidScatteredThing(ruinsStep), "Ruins, shrines, and ambient scatter must remain forbidden.");
        Assert.IsTrue(ExpeditionStartingSuppliesUtility.ShouldForbidScatteredThing(null), "Null step should remain forbidden by default.");

        GeoscapeMod.Settings.allowStartingSuppliesByDefault = false;
        Assert.IsTrue(ExpeditionStartingSuppliesUtility.ShouldForbidScatteredThing(nearStep), "When setting disabled, nearPlayerStart items should remain forbidden.");
        Assert.IsTrue(ExpeditionStartingSuppliesUtility.ShouldForbidScatteredThing(ruinsStep));

        GeoscapeMod.Settings.allowStartingSuppliesByDefault = true;
    }

    [TestMethod]
    public void ExpeditionStartingSuppliesUtility_UnforbidStartingSupplies_ClearsForbiddenOnAllItems()
    {
        ThingWithComps item1 = (ThingWithComps)RuntimeHelpers.GetUninitializedObject(typeof(ThingWithComps));
        CompForbiddable comp1 = (CompForbiddable)RuntimeHelpers.GetUninitializedObject(typeof(CompForbiddable));
        comp1.parent = item1;
        HarmonyLib.AccessTools.Field(typeof(ThingWithComps), "comps")?.SetValue(item1, new List<ThingComp> { comp1 });
        item1.SetForbidden(true, false);

        ThingWithComps item2 = (ThingWithComps)RuntimeHelpers.GetUninitializedObject(typeof(ThingWithComps));
        CompForbiddable comp2 = (CompForbiddable)RuntimeHelpers.GetUninitializedObject(typeof(CompForbiddable));
        comp2.parent = item2;
        HarmonyLib.AccessTools.Field(typeof(ThingWithComps), "comps")?.SetValue(item2, new List<ThingComp> { comp2 });
        item2.SetForbidden(true, false);

        Assert.IsTrue(comp1.Forbidden);
        Assert.IsTrue(comp2.Forbidden);

        List<Thing> startingItems = new() { item1, item2 };
        ExpeditionStartingSuppliesUtility.UnforbidStartingSupplies(null, startingItems);

        Assert.IsFalse(comp1.Forbidden, "Item 1 should be unforbidden.");
        Assert.IsFalse(comp2.Forbidden, "Item 2 should be unforbidden.");
    }

    [TestMethod]
    public void ExpeditionStartingSuppliesUtility_UnforbidStartingSupplies_DisabledSetting_PreservesForbidden()
    {
        ThingWithComps item = (ThingWithComps)RuntimeHelpers.GetUninitializedObject(typeof(ThingWithComps));
        CompForbiddable comp = (CompForbiddable)RuntimeHelpers.GetUninitializedObject(typeof(CompForbiddable));
        comp.parent = item;
        HarmonyLib.AccessTools.Field(typeof(ThingWithComps), "comps")?.SetValue(item, new List<ThingComp> { comp });
        item.SetForbidden(true, false);

        GeoscapeMod.Settings.allowStartingSuppliesByDefault = false;

        List<Thing> startingItems = new() { item };
        ExpeditionStartingSuppliesUtility.UnforbidStartingSupplies(null, startingItems);

        Assert.IsTrue(comp.Forbidden, "Item should remain forbidden when allowStartingSuppliesByDefault is false.");

        GeoscapeMod.Settings.allowStartingSuppliesByDefault = true;
    }

    [TestMethod]
    public void ExpeditionStartingSuppliesUtility_Transpilers_SuccessfullyModifyBytecode()
    {
        var dropPodsMethod = typeof(ScenPart_PlayerPawnsArriveMethod).GetMethod("DoDropPods", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        Assert.IsNotNull(dropPodsMethod);
        var origDropPods = HarmonyLib.PatchProcessor.GetOriginalInstructions(dropPodsMethod);
        var transpiledDropPods = new List<HarmonyLib.CodeInstruction>(
            ExpeditionStartAndClaim_Patch.ScenPart_PlayerPawnsArriveMethod_DoDropPods_Patch.Transpiler(origDropPods));

        System.Reflection.MethodInfo shouldForbidDropPods = HarmonyLib.AccessTools.Method(
            typeof(ExpeditionStartingSuppliesUtility),
            nameof(ExpeditionStartingSuppliesUtility.ShouldForbidStartingDropPods));

        bool foundDropPodsCall = transpiledDropPods.Exists(i => (i.operand as System.Reflection.MethodInfo) == shouldForbidDropPods);
        Assert.IsTrue(foundDropPodsCall, "DoDropPods transpiler must inject call to ShouldForbidStartingDropPods.");

        var scatterAtMethod = typeof(GenStep_ScatterThings).GetMethod("ScatterAt", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        Assert.IsNotNull(scatterAtMethod);
        var origScatterAt = HarmonyLib.PatchProcessor.GetOriginalInstructions(scatterAtMethod);
        var transpiledScatterAt = new List<HarmonyLib.CodeInstruction>(
            ExpeditionStartAndClaim_Patch.GenStep_ScatterThings_ScatterAt_Patch.Transpiler(origScatterAt));

        System.Reflection.MethodInfo shouldForbidScatteredThing = HarmonyLib.AccessTools.Method(
            typeof(ExpeditionStartingSuppliesUtility),
            nameof(ExpeditionStartingSuppliesUtility.ShouldForbidScatteredThing));

        bool foundScatterAtCall = transpiledScatterAt.Exists(i => (i.operand as System.Reflection.MethodInfo) == shouldForbidScatteredThing);
        Assert.IsTrue(foundScatterAtCall, "ScatterAt transpiler must inject call to ShouldForbidScatteredThing.");
    }
}
