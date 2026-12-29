using System;
using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ProjectVigilance.Geoscape.Sensory;
using RimWorld;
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
    }
}
