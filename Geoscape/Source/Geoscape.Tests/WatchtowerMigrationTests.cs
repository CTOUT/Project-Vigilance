using System;
using System.Collections.Generic;
using System.Xml;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ProjectVigilance.Core.Modules;
using ProjectVigilance.Geoscape;
using ProjectVigilance.Geoscape.Migration;
using ProjectVigilance.Geoscape.Sensory;
using RimWorld;
using UnityEngine;
using Verse;

namespace Geoscape.Tests;

[TestClass]
[DoNotParallelize]
public class WatchtowerMigrationTests
{
    [TestInitialize]
    public void Setup()
    {
        GeoscapeTestHarness.EnsureEnvironmentInitialised();
    }

    [TestMethod]
    public void BackCompatibilityConverter_RedirectsLegacyThingDefs()
    {
        var converter = new BackCompatibilityConverter_Watchtower();

        string[] legacyTowerDefs =
        [
            "Geoscape_Watchtower",
            "Geoscape_LookoutTower_Wood",
            "Geoscape_LookoutTower_Stone",
            "Geoscape_LookoutTower_Metal",
            "Geoscape_Watchtower_Wood",
            "Geoscape_Watchtower_Stone",
            "Geoscape_Watchtower_Metal",
            "Vigilance_LookoutTower",
            "Vigilance_Watchtower"
        ];

        foreach (string legacyDef in legacyTowerDefs)
        {
            string? result = converter.BackCompatibleDefName(typeof(ThingDef), legacyDef, false, null!);
            Assert.AreEqual(BackCompatibilityConverter_Watchtower.CanonicalTowerDefName, result,
                $"Legacy def '{legacyDef}' must be redirected to '{BackCompatibilityConverter_Watchtower.CanonicalTowerDefName}'.");
        }

        Assert.AreEqual("Geoscape_LookoutTower_Blueprint",
            converter.BackCompatibleDefName(typeof(ThingDef), "Geoscape_Watchtower_Blueprint", false, null!));
        Assert.AreEqual("Geoscape_LookoutTower_Frame",
            converter.BackCompatibleDefName(typeof(ThingDef), "Geoscape_Watchtower_Frame", false, null!));
    }

    [TestMethod]
    public void BackCompatibilityConverter_RedirectsLegacyJobDefs()
    {
        var converter = new BackCompatibilityConverter_Watchtower();

        Assert.AreEqual("PV_ManWatchtower",
            converter.BackCompatibleDefName(typeof(JobDef), "Geoscape_ManWatchtower", false, null!));
        Assert.AreEqual("PV_ManWatchtower",
            converter.BackCompatibleDefName(typeof(JobDef), "Geoscape_Watchtower_Man", false, null!));
        Assert.AreEqual("PV_ManWatchtower",
            converter.BackCompatibleDefName(typeof(JobDef), "Vigilance_ManWatchtower", false, null!));
    }

    [TestMethod]
    public void BackCompatibilityConverter_RedirectsLegacyClasses()
    {
        var converter = new BackCompatibilityConverter_Watchtower();

        var xml = new XmlDocument();
        xml.LoadXml("<thing><def>Geoscape_LookoutTower</def></thing>");

        Type? buildingType = converter.GetBackCompatibleType(typeof(Thing), "Building", xml.DocumentElement!);
        Assert.AreEqual(typeof(Building_Watchtower), buildingType);

        Type? verseBuildingType = converter.GetBackCompatibleType(typeof(Thing), "Verse.Building", xml.DocumentElement!);
        Assert.AreEqual(typeof(Building_Watchtower), verseBuildingType);

        Type? bedType = converter.GetBackCompatibleType(typeof(Thing), "Building_Bed", xml.DocumentElement!);
        Assert.AreEqual(typeof(Building_Watchtower), bedType);

        Type? compType = converter.GetBackCompatibleType(typeof(ThingComp), "ProjectVigilance.Geoscape.Sensory.CompWatchtower", null!);
        Assert.AreEqual(typeof(CompWatchtowerMigrationStub), compType);

        Type? compShortType = converter.GetBackCompatibleType(typeof(ThingComp), "CompWatchtower", null!);
        Assert.AreEqual(typeof(CompWatchtowerMigrationStub), compShortType);
    }

    [TestMethod]
    public void CoreBackCompatibilityConverter_DelegatesToWatchtowerConverterViaSoftHooks()
    {
        GeoscapeMod.RegisterModuleHooks();

        string? redirectedDef = VigilanceModuleManager.BackCompatibleDefNameHook?.Invoke(
            typeof(ThingDef), "Geoscape_Watchtower", false, null);
        Assert.AreEqual("Geoscape_LookoutTower", redirectedDef);

        string? redirectedJob = VigilanceModuleManager.BackCompatibleDefNameHook?.Invoke(
            typeof(JobDef), "Geoscape_ManWatchtower", false, null);
        Assert.AreEqual("PV_ManWatchtower", redirectedJob);

        var xml = new XmlDocument();
        xml.LoadXml("<thing><def>Geoscape_LookoutTower</def></thing>");
        Type? redirectedType = VigilanceModuleManager.GetBackCompatibleTypeHook?.Invoke(
            typeof(Thing), "Building_Bed", xml.DocumentElement);
        Assert.AreEqual(typeof(Building_Watchtower), redirectedType);
    }

    [TestMethod]
    public void HealthPercentagePreservation_ScalesProportionately()
    {
        ThingDef towerDef = new()
        {
            defName = "Geoscape_LookoutTower",
            thingClass = typeof(Building_Watchtower),
            size = new IntVec2(5, 7),
            statBases = [new StatModifier { stat = StatDefOf.MaxHitPoints, value = 400f }]
        };

        Building_Watchtower tower = new() { def = towerDef };

        // 1. Full health (300/300) -> scales to 400/400 (100%)
        tower.MigrateLegacyHealthPercentage(300, 300);
        Assert.AreEqual(400, tower.HitPoints);

        // 2. Half health (150/300 = 50%) -> scales to 200/400 (50%)
        tower.MigrateLegacyHealthPercentage(150, 300);
        Assert.AreEqual(200, tower.HitPoints);

        // 3. 75% health (225/300) -> scales to 300/400 (75%)
        tower.MigrateLegacyHealthPercentage(225, 300);
        Assert.AreEqual(300, tower.HitPoints);

        // 4. Critically low health (1 HP out of 300) -> must not drop to 0 or kill tower
        tower.MigrateLegacyHealthPercentage(1, 300);
        Assert.IsTrue(tower.HitPoints >= 1, "Migrated health must be at least 1 HP.");

        // 5. Overflow / damaged above base max clamps cleanly
        tower.MigrateLegacyHealthPercentage(350, 300);
        Assert.AreEqual(400, tower.HitPoints);
    }

    [TestMethod]
    public void HealthPercentagePreservation_AccountsForStuffModifier()
    {
        ThingDef woodDef = new()
        {
            defName = "WoodLog",
            stuffProps = new StuffProperties
            {
                categories = [new StuffCategoryDef { defName = "Woody" }],
                statFactors = [new StatModifier { stat = StatDefOf.MaxHitPoints, value = 0.65f }]
            }
        };

        ThingDef towerDef = new()
        {
            defName = "Geoscape_LookoutTower",
            thingClass = typeof(Building_Watchtower),
            size = new IntVec2(5, 7),
            statBases = [new StatModifier { stat = StatDefOf.MaxHitPoints, value = 400f }]
        };

        Building_Watchtower tower = new() { def = towerDef };
        tower.SetStuffDirectSafe(woodDef);

        // Legacy max for wood was 300 * 0.65 = 195. Current max is 400 * 0.65 = 260.
        // Full health (195 HP) -> scales to 260 HP (100%)
        tower.MigrateLegacyHealthPercentage(195, 300);
        Assert.AreEqual(260, tower.HitPoints);

        // Approx 50% health (98 HP out of 195) -> scales to ~131 HP out of 260
        tower.MigrateLegacyHealthPercentage(98, 300);
        float percentage = (float)tower.HitPoints / 260f;
        Assert.IsTrue(Mathf.Abs(percentage - (98f / 195f)) < 0.01f,
            $"Expected ~50% health, got {percentage:P1} ({tower.HitPoints}/260).");
    }

    [TestMethod]
    public void OccupantPreservation_TransfersPawnToInnerContainer()
    {
        ThingDef towerDef = new()
        {
            defName = "Geoscape_LookoutTower",
            thingClass = typeof(Building_Watchtower),
            size = new IntVec2(5, 7)
        };

        Building_Watchtower tower = new() { def = towerDef };
        Assert.IsNull(tower.Occupant);
        Assert.IsFalse(tower.IsManned);

        Pawn sentry = (Pawn)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(Pawn));
        sentry.def = new ThingDef { defName = "Human" };

        tower.MigrateLegacyOccupant(sentry);

        Assert.IsNotNull(tower.Occupant);
        Assert.AreSame(sentry, tower.Occupant);
        Assert.IsTrue(tower.IsManned);
    }

    [TestMethod]
    public void QueueDataPreservation_StoresSecondaryAssignedSentry()
    {
        ThingDef towerDef = new()
        {
            defName = "Geoscape_LookoutTower",
            thingClass = typeof(Building_Watchtower),
            size = new IntVec2(5, 7)
        };

        Building_Watchtower tower = new() { def = towerDef };

        Pawn sentry1 = (Pawn)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(Pawn));
        sentry1.def = new ThingDef { defName = "Human" };

        Pawn sentry2 = (Pawn)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(Pawn));
        sentry2.def = new ThingDef { defName = "Human" };

        tower.MigrateLegacyOccupant(sentry1);
        tower.MigrateLegacyQueue(sentry2);

        Assert.AreSame(sentry1, tower.Occupant);
        Assert.AreSame(sentry2, tower.QueuedSentry);
    }

    [TestMethod]
    public void CompWatchtowerMigrationStub_CapturesAndTransfersLegacyPawn()
    {
        ThingDef towerDef = new()
        {
            defName = "Geoscape_LookoutTower",
            thingClass = typeof(Building_Watchtower),
            size = new IntVec2(5, 7)
        };

        Building_Watchtower tower = new() { def = towerDef };
        CompWatchtower comp = new() { parent = tower };

        Pawn sentry = (Pawn)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(Pawn));
        sentry.def = new ThingDef { defName = "Human" };

        HarmonyLib.AccessTools.Field(typeof(CompWatchtowerMigrationStub), "currentManningPawn")?.SetValue(comp, sentry);
        Assert.AreSame(sentry, comp.LegacyManningPawn);

        // Migrate occupant via stub reference
        tower.MigrateLegacyOccupant(comp.LegacyManningPawn);
        Assert.AreSame(sentry, tower.Occupant);
        Assert.IsTrue(tower.IsManned);
    }

    [TestMethod]
    public void WatchtowerSaveMigrationUtility_ResolvesStuffByDefName()
    {
        ThingDef woodStuff = WatchtowerSaveMigrationUtility.ResolveDefaultStuff("Geoscape_LookoutTower_Wood");
        Assert.AreEqual("WoodLog", woodStuff.defName);

        ThingDef stoneStuff = WatchtowerSaveMigrationUtility.ResolveDefaultStuff("Geoscape_Watchtower_Stone");
        Assert.IsTrue(stoneStuff.defName.Contains("Granite") || stoneStuff.defName.Contains("Sandstone") || stoneStuff.defName == "WoodLog");

        ThingDef metalStuff = WatchtowerSaveMigrationUtility.ResolveDefaultStuff("Geoscape_LookoutTower_Metal");
        Assert.IsTrue(metalStuff.defName.Contains("Steel") || metalStuff.defName == "WoodLog");

        ThingDef defaultStuff = WatchtowerSaveMigrationUtility.ResolveDefaultStuff("Geoscape_LookoutTower");
        Assert.AreEqual("WoodLog", defaultStuff.defName);
    }

    [TestMethod]
    public void WatchtowerSaveMigrationUtility_MigrateBuilding_UpgradesPlainBuilding()
    {
        ThingDef woodDef = new()
        {
            defName = "WoodLog",
            stuffProps = new StuffProperties
            {
                categories = [new StuffCategoryDef { defName = "Woody" }],
                statFactors = [new StatModifier { stat = StatDefOf.MaxHitPoints, value = 1.0f }]
            }
        };

        ThingDef legacyTowerDef = new()
        {
            defName = "Geoscape_LookoutTower",
            thingClass = typeof(Building),
            size = new IntVec2(3, 3),
            statBases = [new StatModifier { stat = StatDefOf.MaxHitPoints, value = 300f }]
        };

        Building legacyBuilding = new()
        {
            def = legacyTowerDef,
            HitPoints = 150
        };

        Building_Watchtower? migrated = WatchtowerSaveMigrationUtility.MigrateBuilding(legacyBuilding);

        Assert.IsNotNull(migrated);
        Assert.AreEqual(typeof(Building_Watchtower), migrated.GetType());
        Assert.AreEqual(WatchtowerMaterialTier.Wood, migrated.MaterialTier);
        // 150 / 300 = 50% health. With base 400, expected HP is 200.
        Assert.AreEqual(200, migrated.HitPoints);
    }
}
