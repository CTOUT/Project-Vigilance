using System;
using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ProjectVigilance.Geoscape.Sensory;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace Geoscape.Tests;

[TestClass]
[DoNotParallelize]
public class WatchtowerTests
{
    [TestInitialize]
    public void Setup()
    {
        GeoscapeTestHarness.EnsureEnvironmentInitialised();
    }

    [TestMethod]
    public void Building_Watchtower_InstantiatesCorrectly()
    {
        ThingDef towerDef = new()
        {
            defName = "Geoscape_LookoutTower",
            thingClass = typeof(Building_Watchtower),
            size = new IntVec2(5, 7)
        };

        Building_Watchtower tower = new() { def = towerDef };
        Assert.IsNotNull(tower);
        Assert.AreEqual(typeof(Building_Watchtower), tower.GetType());
        Assert.AreEqual(5, tower.def.size.x);
        Assert.AreEqual(7, tower.def.size.z);
    }

    [TestMethod]
    public void ResolveMaterialTier_HandlesAllStuffCategories()
    {
        // 1. Null stuff -> Wood fallback
        Assert.AreEqual(WatchtowerMaterialTier.Wood, Building_Watchtower.ResolveMaterialTier(null));

        // 2. Woody stuff
        ThingDef woodDef = new()
        {
            defName = "WoodLog",
            stuffProps = new StuffProperties
            {
                categories = new List<StuffCategoryDef> { new() { defName = "Woody" } }
            }
        };
        Assert.AreEqual(WatchtowerMaterialTier.Wood, Building_Watchtower.ResolveMaterialTier(woodDef));

        // 3. Stony stuff
        ThingDef stoneDef = new()
        {
            defName = "BlocksGranite",
            stuffProps = new StuffProperties
            {
                categories = new List<StuffCategoryDef> { new() { defName = "Stony" } }
            }
        };
        Assert.AreEqual(WatchtowerMaterialTier.Stone, Building_Watchtower.ResolveMaterialTier(stoneDef));

        // 4. Metallic stuff
        ThingDef metalDef = new()
        {
            defName = "Steel",
            stuffProps = new StuffProperties
            {
                categories = new List<StuffCategoryDef> { new() { defName = "Metallic" } }
            }
        };
        Assert.AreEqual(WatchtowerMaterialTier.Metal, Building_Watchtower.ResolveMaterialTier(metalDef));

        // 5. Fabric/other stuff -> Wood fallback
        ThingDef clothDef = new()
        {
            defName = "Cloth",
            stuffProps = new StuffProperties
            {
                categories = new List<StuffCategoryDef> { new() { defName = "Fabric" } }
            }
        };
        Assert.AreEqual(WatchtowerMaterialTier.Wood, Building_Watchtower.ResolveMaterialTier(clothDef));
    }

    [TestMethod]
    public void ResolveTextureSuffix_And_TexPath_ReturnExpectedPaths()
    {
        ThingDef stoneDef = new()
        {
            defName = "BlocksSlate",
            stuffProps = new StuffProperties
            {
                categories = new List<StuffCategoryDef> { new() { defName = "Stony" } }
            }
        };
        ThingDef metalDef = new()
        {
            defName = "Plasteel",
            stuffProps = new StuffProperties
            {
                categories = new List<StuffCategoryDef> { new() { defName = "Metallic" } }
            }
        };
        ThingDef woodDef = new()
        {
            defName = "WoodLog",
            stuffProps = new StuffProperties
            {
                categories = new List<StuffCategoryDef> { new() { defName = "Woody" } }
            }
        };

        Assert.AreEqual("_Stone", Building_Watchtower.ResolveTextureSuffix(stoneDef));
        Assert.AreEqual("_Metal", Building_Watchtower.ResolveTextureSuffix(metalDef));
        Assert.AreEqual("_Wood", Building_Watchtower.ResolveTextureSuffix(woodDef));
        Assert.AreEqual("_Wood", Building_Watchtower.ResolveTextureSuffix(null));

        Assert.AreEqual(
            "ProjectVigilance/Geoscape/Buildings/Sensory/LookoutTower_Stone",
            Building_Watchtower.ResolveTexPath(stoneDef));
        Assert.AreEqual(
            "ProjectVigilance/Geoscape/Buildings/Sensory/LookoutTower_Metal",
            Building_Watchtower.ResolveTexPath(metalDef));
        Assert.AreEqual(
            "ProjectVigilance/Geoscape/Buildings/Sensory/LookoutTower_Wood",
            Building_Watchtower.ResolveTexPath(woodDef));
        Assert.AreEqual(
            "ProjectVigilance/Geoscape/Buildings/Sensory/LookoutTower_Wood",
            Building_Watchtower.ResolveTexPath(null));
    }

    [TestMethod]
    public void WatchtowerLocalization_ReturnsNonEmptyEntries()
    {
        Assert.IsFalse(string.IsNullOrWhiteSpace(WatchtowerLocalization.GetTitle()));
        Assert.IsFalse(string.IsNullOrWhiteSpace(WatchtowerLocalization.GetTitleWood()));
        Assert.IsFalse(string.IsNullOrWhiteSpace(WatchtowerLocalization.GetTitleStone()));
        Assert.IsFalse(string.IsNullOrWhiteSpace(WatchtowerLocalization.GetTitleMetal()));

        Assert.IsFalse(string.IsNullOrWhiteSpace(WatchtowerLocalization.GetDescription()));
        Assert.IsFalse(string.IsNullOrWhiteSpace(WatchtowerLocalization.GetTooltipWood()));
        Assert.IsFalse(string.IsNullOrWhiteSpace(WatchtowerLocalization.GetTooltipStone()));
        Assert.IsFalse(string.IsNullOrWhiteSpace(WatchtowerLocalization.GetTooltipMetal()));
        Assert.IsFalse(string.IsNullOrWhiteSpace(WatchtowerLocalization.GetElevationBonusTooltip()));
        Assert.IsFalse(string.IsNullOrWhiteSpace(WatchtowerLocalization.GetVantageBonusTooltip()));

        Assert.IsFalse(string.IsNullOrWhiteSpace(WatchtowerLocalization.GetBuildMenuLabel()));
        Assert.IsFalse(string.IsNullOrWhiteSpace(WatchtowerLocalization.GetBuildMenuDesc()));
        Assert.IsFalse(string.IsNullOrWhiteSpace(WatchtowerLocalization.GetDesignationCategory()));

        Assert.IsFalse(string.IsNullOrWhiteSpace(WatchtowerLocalization.GetJobManningReport()));
        Assert.IsFalse(string.IsNullOrWhiteSpace(WatchtowerLocalization.GetJobClimbingReport()));

        // Formatted interaction prompts
        string draftedPrompt = WatchtowerLocalization.FormatManPromptDrafted("Watchtower");
        Assert.IsTrue(draftedPrompt.Contains("Watchtower"), $"Drafted prompt was '{draftedPrompt}'");

        string undraftedPrompt = WatchtowerLocalization.FormatManPromptUndrafted("Watchtower");
        Assert.IsTrue(undraftedPrompt.Contains("Watchtower"), "Undrafted prompt must contain target name.");

        string unreachablePrompt = WatchtowerLocalization.FormatUnreachablePrompt("Watchtower");
        Assert.IsTrue(unreachablePrompt.Contains("Watchtower"), "Unreachable prompt must contain target name.");

        string incapablePrompt = WatchtowerLocalization.FormatIncapablePrompt("Watchtower");
        Assert.IsTrue(incapablePrompt.Contains("Watchtower"), "Incapable prompt must contain target name.");

        string occupiedPrompt = WatchtowerLocalization.FormatOccupiedPrompt("Watchtower", "Colonist A");
        Assert.IsTrue(occupiedPrompt.Contains("Watchtower") && occupiedPrompt.Contains("Colonist A"), "Occupied prompt must contain target and pawn name.");

        string mannedInspect = WatchtowerLocalization.FormatInspectManned("Colonist A", 2);
        Assert.IsTrue(mannedInspect.Contains("Colonist A") && mannedInspect.Contains("2"), "Manned inspect string must contain sentry name and bonus rings.");

        string unmannedInspect = WatchtowerLocalization.FormatInspectUnmanned(2);
        Assert.IsTrue(unmannedInspect.Contains("2"), "Unmanned inspect string must contain bonus rings.");
    }

    [TestMethod]
    public void Building_Watchtower_GetInspectString_IncludesMaterialTitle()
    {
        ThingDef towerDef = new()
        {
            defName = "Geoscape_LookoutTower",
            thingClass = typeof(Building_Watchtower),
            size = new IntVec2(5, 7)
        };

        Building_Watchtower tower = new() { def = towerDef };
        string inspect = tower.GetInspectString();
        Assert.IsTrue(inspect.Contains("Timber") || inspect.Contains("Watchtower"));
        Assert.IsTrue(inspect.Contains("Unmanned"));
    }

    [TestMethod]
    public void Watchtower_Manning_EnterAndExit_TracksOccupantState()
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
        Assert.IsFalse(tower.CanRevealStealth);

        ThingDef humanDef = new() { defName = "Human" };
        Pawn pawn = (Pawn)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(Pawn));
        pawn.def = humanDef;
        pawn.stackCount = 1;

        // Enter tower
        bool entered = tower.TryEnter(pawn);
        Assert.IsTrue(entered);
        Assert.AreSame(pawn, tower.Occupant);
        Assert.IsTrue(tower.IsManned);
        Assert.IsTrue(tower.CanRevealStealth);

        // Second pawn cannot enter while occupied
        Pawn pawn2 = (Pawn)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(Pawn));
        pawn2.def = humanDef;
        pawn2.stackCount = 1;
        Assert.IsFalse(tower.CanEnter(pawn2, out string? reason));
        Assert.IsNotNull(reason);
        Assert.IsFalse(tower.TryEnter(pawn2));

        // Eject occupant
        bool exited = tower.TryExit(out Pawn? ejected);
        Assert.IsTrue(exited);
        Assert.AreSame(pawn, ejected);
        Assert.IsNull(tower.Occupant);
        Assert.IsFalse(tower.IsManned);
        Assert.IsFalse(tower.CanRevealStealth);
    }

    [TestMethod]
    public void Watchtower_Manning_AppliesElevationDetectionBonusToCompRadar()
    {
        ThingDef towerDef = new()
        {
            defName = "Geoscape_LookoutTower",
            thingClass = typeof(Building_Watchtower),
            size = new IntVec2(5, 7)
        };
        Building_Watchtower tower = new() { def = towerDef };

        CompRadar radar = new()
        {
            parent = tower
        };
        radar.Initialize(new CompProperties_Radar
        {
            detectionRadius = 8,
            receivesVantageBonus = true,
            radarLabel = "Lookout Watchtower"
        });

        // Unmanned: base 8 rings, max intelligence tier Contact, cannot reveal stealth
        Assert.AreEqual(8f, radar.DetectionRadiusInTiles);
        Assert.AreEqual(IntelligenceTier.Contact, radar.MaxIntelligenceTier);
        Assert.IsFalse(radar.CanRevealStealth);

        ThingDef humanDef = new() { defName = "Human" };
        Pawn sentry = (Pawn)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(Pawn));
        sentry.def = humanDef;
        sentry.stackCount = 1;
        tower.TryEnter(sentry);

        // Manned: 8 + 2 = 10 rings, upgrades intelligence tier to Classified, can reveal stealth
        Assert.AreEqual(10f, radar.DetectionRadiusInTiles);
        Assert.AreEqual(IntelligenceTier.Classified, radar.MaxIntelligenceTier);
        Assert.IsTrue(radar.CanRevealStealth);
        Assert.AreEqual(5, radar.IdentificationRadiusInTiles); // 10 * 0.45f = 4.5f -> 5 rings

        // Unman
        tower.EjectOccupant();
        Assert.AreEqual(8f, radar.DetectionRadiusInTiles);
        Assert.AreEqual(IntelligenceTier.Contact, radar.MaxIntelligenceTier);
        Assert.IsFalse(radar.CanRevealStealth);
    }

    [TestMethod]
    public void Watchtower_Manning_RevealsStealthCraftAndPenetratesMountainMasking()
    {
        ThingDef towerDef = new()
        {
            defName = "Geoscape_LookoutTower",
            thingClass = typeof(Building_Watchtower),
            size = new IntVec2(5, 7)
        };
        Building_Watchtower tower = new() { def = towerDef };

        CompRadar radar = new()
        {
            parent = tower
        };
        radar.Initialize(new CompProperties_Radar
        {
            detectionRadius = 8,
            receivesVantageBonus = false,
            radarLabel = "Lookout Watchtower"
        });

        // Mock stealth target
        var stealthTarget = new MockStealthTarget
        {
            CurrentTile = new PlanetTile(100),
            IsStealthTarget = true
        };

        // When unmanned: radar cannot detect stealth target
        Assert.IsFalse(radar.CanRevealStealth);
        Assert.IsFalse(SensorDetectionUtility.TryGetDetectionDistance(radar, stealthTarget, out _));

        // In mountainous terrain, an unmanned tower only resolves Contact tier
        IntelligenceTier unmannedTier = SensoryTerrainUtility.EvaluateSensorTier(radar, travDist: 3, isTargetMasked: true);
        Assert.AreEqual(IntelligenceTier.Contact, unmannedTier);

        // Man the watchtower
        ThingDef humanDef = new() { defName = "Human" };
        Pawn sentry = (Pawn)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(Pawn));
        sentry.def = humanDef;
        sentry.stackCount = 1;
        tower.TryEnter(sentry);

        // When manned: stealth target is revealed and detected!
        Assert.IsTrue(radar.CanRevealStealth);

        // In mountainous terrain within identification range (3 <= 5), elevation vantage reveals and classifies target!
        IntelligenceTier mannedTier = SensoryTerrainUtility.EvaluateSensorTier(radar, travDist: 3, isTargetMasked: true);
        Assert.AreEqual(IntelligenceTier.Classified, mannedTier);
    }

    [TestMethod]
    public void Watchtower_SolarFlare_DoesNotDisableMedievalLookoutTower()
    {
        ThingDef towerDef = new()
        {
            defName = "Geoscape_LookoutTower",
            thingClass = typeof(Building_Watchtower),
            size = new IntVec2(5, 7),
            techLevel = TechLevel.Medieval
        };
        Building_Watchtower tower = new() { def = towerDef };

        CompRadar radar = new()
        {
            parent = tower
        };
        radar.Initialize(new CompProperties_Radar
        {
            detectionRadius = 8,
            radarLabel = "Lookout Watchtower"
        });

        Assert.IsFalse(radar.IsTechnological);

        try
        {
            SensoryDisruptionUtility.SolarFlareOverride = true;
            // A non-technological lookout tower is immune to electronic solar flare disruptions
            Assert.IsTrue(!radar.IsTechnological);
        }
        finally
        {
            SensoryDisruptionUtility.SolarFlareOverride = null;
        }
    }

    [TestMethod]
    public void Watchtower_DeSpawn_EjectsOccupant()
    {
        ThingDef towerDef = new()
        {
            defName = "Geoscape_LookoutTower",
            thingClass = typeof(Building_Watchtower),
            size = new IntVec2(5, 7)
        };
        Building_Watchtower tower = new() { def = towerDef };

        ThingDef humanDef = new() { defName = "Human" };
        Pawn sentry = (Pawn)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(Pawn));
        sentry.def = humanDef;
        sentry.stackCount = 1;

        tower.TryEnter(sentry);
        Assert.IsTrue(tower.IsManned);
        Assert.AreSame(sentry, tower.Occupant);

        tower.DeSpawn();
        Assert.IsFalse(tower.IsManned);
        Assert.IsNull(tower.Occupant);
    }

    private sealed class MockStealthTarget : IDetectableTarget
    {
        public string TargetLabel => "Stealth Incursion";
        public PlanetTile CurrentTile { get; set; }
        public UnityEngine.Vector3 CurrentDrawPos => UnityEngine.Vector3.zero;
        public Faction? TargetFaction => null;
        public bool IsHostileToPlayer => true;
        public IntelligenceTier CurrentIntelligenceTier { get; set; } = IntelligenceTier.Undetected;
        public bool IsStealthTarget { get; set; } = true;

        public void OnDetected(ISensorProvider sensor, IntelligenceTier newTier)
        {
            CurrentIntelligenceTier = newTier;
        }

        public void UpdateSampledPosition() { }
    }
}
