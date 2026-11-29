using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ProjectVigilance.Geoscape;
using ProjectVigilance.Geoscape.Expedition;
using ProjectVigilance.Geoscape.Patches;
using ProjectVigilance.Geoscape.Rules;
using RimWorld;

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
    }

    [TestCleanup]
    public void Cleanup()
    {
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

        GeoscapeMod.Settings.ResetToDefaults();

        Assert.AreEqual(ExpeditionStartMode.Disabled, GeoscapeMod.Settings.expeditionStartMode);
        Assert.AreEqual(0.60f, GeoscapeMod.Settings.expeditionKitCarryFraction, 0.001f);
        Assert.AreEqual(3, GeoscapeMod.Settings.expeditionBeaconCooldownDays);
    }
}
