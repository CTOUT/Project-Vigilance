using System;
using System.Linq;
using System.Reflection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ProjectVigilance.Core.Modules;
using ProjectVigilance.Geoscape;
using ProjectVigilance.Geoscape.Sensory;
using RimWorld.Planet;

namespace Geoscape.Tests;

/// <summary>
/// Verifies oceanic bathymetry scaffolding, depth zones, acoustic propagation modifiers,
/// soft-contract resolution when Vigilance.Aquatics is loaded or unloaded, and modular
/// assembly boundary isolation (Rule 12).
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class OceanicBathymetryTests : GeoscapeTestBase
{
    [TestCleanup]
    public override void Cleanup()
    {
        OceanicBathymetryUtility.ResetTestOverrides();
        VigilanceModuleManager.BathymetryEvaluationHook = null;
        base.Cleanup();
    }

    [TestMethod]
    public void BathymetricTileData_EmptySentinel_HasExpectedProperties()
    {
        BathymetricTileData empty = BathymetricTileData.Empty;

        Assert.AreEqual(-1, empty.TileId);
        Assert.IsFalse(empty.IsWaterCovered);
        Assert.AreEqual(0f, empty.Elevation);
        Assert.AreEqual(0f, empty.DepthMeters);
        Assert.AreEqual(OceanDepthZone.None, empty.Zone);
        Assert.AreEqual(0f, empty.AcousticPropagationModifier);
    }

    [TestMethod]
    public void OceanicBathymetryUtility_LandTile_ReturnsNoneZoneAndZeroDepth()
    {
        var landTile = MakeTile(100);
        OceanicBathymetryUtility.IsTileWaterCoveredOverride = tile => false;
        OceanicBathymetryUtility.GetTileElevationOverride = tile => 250f;

        bool hasDepth = OceanicBathymetryUtility.TryGetWaterDepth(landTile, out float depth);
        OceanDepthZone zone = OceanicBathymetryUtility.GetDepthZone(landTile);
        BathymetricTileData telemetry = OceanicBathymetryUtility.EvaluateBathymetry(landTile);

        Assert.IsFalse(hasDepth);
        Assert.AreEqual(0f, depth);
        Assert.AreEqual(OceanDepthZone.None, zone);
        Assert.IsFalse(telemetry.IsWaterCovered);
        Assert.AreEqual(250f, telemetry.Elevation);
        Assert.AreEqual(0f, telemetry.DepthMeters);
        Assert.AreEqual(OceanDepthZone.None, telemetry.Zone);
        Assert.AreEqual(0f, telemetry.AcousticPropagationModifier);
        Assert.IsFalse(OceanicBathymetryUtility.IsContinentalShelf(landTile));
        Assert.IsFalse(OceanicBathymetryUtility.IsContinentalSlope(landTile));
        Assert.IsFalse(OceanicBathymetryUtility.IsAbyssalTrench(landTile));
    }

    [TestMethod]
    public void OceanicBathymetryUtility_ContinentalShelf_IdentifiesShelfAndBaselinePropagation()
    {
        var shelfTile = MakeTile(101);
        OceanicBathymetryUtility.IsTileWaterCoveredOverride = tile => true;
        OceanicBathymetryUtility.GetTileElevationOverride = tile => -180f; // 180m water depth (<= 500m)

        bool hasDepth = OceanicBathymetryUtility.TryGetWaterDepth(shelfTile, out float depth);
        OceanDepthZone zone = OceanicBathymetryUtility.GetDepthZone(shelfTile);
        BathymetricTileData telemetry = OceanicBathymetryUtility.EvaluateBathymetry(shelfTile);

        Assert.IsTrue(hasDepth);
        Assert.AreEqual(180f, depth);
        Assert.AreEqual(OceanDepthZone.ContinentalShelf, zone);
        Assert.IsTrue(telemetry.IsWaterCovered);
        Assert.AreEqual(-180f, telemetry.Elevation);
        Assert.AreEqual(180f, telemetry.DepthMeters);
        Assert.AreEqual(OceanDepthZone.ContinentalShelf, telemetry.Zone);
        Assert.AreEqual(OceanicBathymetryUtility.PropagationModifierShelf, telemetry.AcousticPropagationModifier);
        Assert.IsTrue(OceanicBathymetryUtility.IsContinentalShelf(shelfTile));
        Assert.IsFalse(OceanicBathymetryUtility.IsContinentalSlope(shelfTile));
        Assert.IsFalse(OceanicBathymetryUtility.IsAbyssalTrench(shelfTile));
    }

    [TestMethod]
    public void OceanicBathymetryUtility_ContinentalSlope_IdentifiesSlopeAndSofarPropagation()
    {
        var slopeTile = MakeTile(102);
        OceanicBathymetryUtility.IsTileWaterCoveredOverride = tile => true;
        OceanicBathymetryUtility.GetTileElevationOverride = tile => -1200f; // 1200m water depth (500m < depth <= 2000m)

        bool hasDepth = OceanicBathymetryUtility.TryGetWaterDepth(slopeTile, out float depth);
        OceanDepthZone zone = OceanicBathymetryUtility.GetDepthZone(slopeTile);
        BathymetricTileData telemetry = OceanicBathymetryUtility.EvaluateBathymetry(slopeTile);

        Assert.IsTrue(hasDepth);
        Assert.AreEqual(1200f, depth);
        Assert.AreEqual(OceanDepthZone.ContinentalSlope, zone);
        Assert.IsTrue(telemetry.IsWaterCovered);
        Assert.AreEqual(-1200f, telemetry.Elevation);
        Assert.AreEqual(1200f, telemetry.DepthMeters);
        Assert.AreEqual(OceanDepthZone.ContinentalSlope, telemetry.Zone);
        Assert.AreEqual(OceanicBathymetryUtility.PropagationModifierSlope, telemetry.AcousticPropagationModifier);
        Assert.IsFalse(OceanicBathymetryUtility.IsContinentalShelf(slopeTile));
        Assert.IsTrue(OceanicBathymetryUtility.IsContinentalSlope(slopeTile));
        Assert.IsFalse(OceanicBathymetryUtility.IsAbyssalTrench(slopeTile));
    }

    [TestMethod]
    public void OceanicBathymetryUtility_AbyssalTrench_IdentifiesTrenchAndScatterPropagation()
    {
        var trenchTile = MakeTile(103);
        OceanicBathymetryUtility.IsTileWaterCoveredOverride = tile => true;
        OceanicBathymetryUtility.GetTileElevationOverride = tile => -4500f; // 4500m water depth (> 2000m)

        bool hasDepth = OceanicBathymetryUtility.TryGetWaterDepth(trenchTile, out float depth);
        OceanDepthZone zone = OceanicBathymetryUtility.GetDepthZone(trenchTile);
        BathymetricTileData telemetry = OceanicBathymetryUtility.EvaluateBathymetry(trenchTile);

        Assert.IsTrue(hasDepth);
        Assert.AreEqual(4500f, depth);
        Assert.AreEqual(OceanDepthZone.AbyssalTrench, zone);
        Assert.IsTrue(telemetry.IsWaterCovered);
        Assert.AreEqual(-4500f, telemetry.Elevation);
        Assert.AreEqual(4500f, telemetry.DepthMeters);
        Assert.AreEqual(OceanDepthZone.AbyssalTrench, telemetry.Zone);
        Assert.AreEqual(OceanicBathymetryUtility.PropagationModifierTrench, telemetry.AcousticPropagationModifier);
        Assert.IsFalse(OceanicBathymetryUtility.IsContinentalShelf(trenchTile));
        Assert.IsFalse(OceanicBathymetryUtility.IsContinentalSlope(trenchTile));
        Assert.IsTrue(OceanicBathymetryUtility.IsAbyssalTrench(trenchTile));
    }

    [TestMethod]
    public void DefaultOceanBathymetryProvider_ImplementsContractAndMatchesUtilityTelemetry()
    {
        IBathymetryProvider provider = DefaultOceanBathymetryProvider.Instance;
        var oceanTile = MakeTile(104);
        OceanicBathymetryUtility.IsTileWaterCoveredOverride = tile => true;
        OceanicBathymetryUtility.GetTileElevationOverride = tile => -850f;

        Assert.IsTrue(provider.TryGetWaterDepth(oceanTile, out float depth));
        Assert.AreEqual(850f, depth);
        Assert.AreEqual(OceanDepthZone.ContinentalSlope, provider.GetDepthZone(oceanTile));
        Assert.IsTrue(provider.IsContinentalSlope(oceanTile));
        Assert.IsFalse(provider.IsContinentalShelf(oceanTile));
        Assert.IsFalse(provider.IsAbyssalTrench(oceanTile));
        Assert.AreEqual(OceanicBathymetryUtility.PropagationModifierSlope, provider.GetAcousticPropagationModifier(oceanTile));

        BathymetricTileData data = provider.EvaluateBathymetry(oceanTile);
        Assert.AreEqual(oceanTile.tileId, data.TileId);
        Assert.AreEqual(850f, data.DepthMeters);
        Assert.AreEqual(OceanDepthZone.ContinentalSlope, data.Zone);
    }

    [TestMethod]
    public void BathymetrySoftContract_WhenAquaticsLoaded_ResolvesExpectedData()
    {
        AquaticsMod.RegisterModuleHooks();

        var oceanTile = MakeTile(105);
        OceanicBathymetryUtility.IsTileWaterCoveredOverride = tile => true;
        OceanicBathymetryUtility.GetTileElevationOverride = tile => -3200f;

        bool evaluated = VigilanceModuleManager.TryEvaluateBathymetry(oceanTile, out bool isWater, out float depthMeters, out int depthZone);
        Assert.IsTrue(evaluated);
        Assert.IsTrue(isWater);
        Assert.AreEqual(3200f, depthMeters);
        Assert.AreEqual((int)OceanDepthZone.AbyssalTrench, depthZone);

        bool hasDepth = VigilanceModuleManager.TryGetOceanDepth(oceanTile, out float resolvedDepth);
        Assert.IsTrue(hasDepth);
        Assert.AreEqual(3200f, resolvedDepth);
    }

    [TestMethod]
    public void BathymetrySoftContract_WhenAquaticsUnloaded_FallsBackGracefullyWithoutThrowing()
    {
        VigilanceModuleManager.BathymetryEvaluationHook = null;

        var oceanTile = MakeTile(106);
        bool evaluated = VigilanceModuleManager.TryEvaluateBathymetry(oceanTile, out bool isWater, out float depthMeters, out int depthZone);

        Assert.IsFalse(evaluated);
        Assert.IsFalse(isWater);
        Assert.AreEqual(0f, depthMeters);
        Assert.AreEqual(0, depthZone);

        bool hasDepth = VigilanceModuleManager.TryGetOceanDepth(oceanTile, out float resolvedDepth);
        Assert.IsFalse(hasDepth);
        Assert.AreEqual(0f, resolvedDepth);
    }

    [TestMethod]
    public void ModularBoundary_NoCircularOrLeakyAssemblyReferences()
    {
        Assembly aquaticsAsm = typeof(AquaticsMod).Assembly;
        Assembly coreAsm = typeof(VigilanceModuleManager).Assembly;
        Assembly geoscapeAsm = typeof(GeoscapeMod).Assembly;

        AssemblyName[] aquaticsRefs = aquaticsAsm.GetReferencedAssemblies();
        AssemblyName[] coreRefs = coreAsm.GetReferencedAssemblies();
        AssemblyName[] geoscapeRefs = geoscapeAsm.GetReferencedAssemblies();

        // Rule 12: Aquatics must not reference Geoscape, 0Harmony, Orbital, or Thermal
        Assert.IsFalse(
            aquaticsRefs.Any(r => string.Equals(r.Name, "Geoscape", StringComparison.OrdinalIgnoreCase)),
            "ProjectVigilance.Aquatics must not reference Geoscape.");
        Assert.IsFalse(
            aquaticsRefs.Any(r => string.Equals(r.Name, "0Harmony", StringComparison.OrdinalIgnoreCase)),
            "ProjectVigilance.Aquatics must not directly reference 0Harmony (inherits Harmony transitively through Core).");
        Assert.IsFalse(
            aquaticsRefs.Any(r => string.Equals(r.Name, "ProjectVigilance.Orbital", StringComparison.OrdinalIgnoreCase)),
            "ProjectVigilance.Aquatics must not reference ProjectVigilance.Orbital.");
        Assert.IsFalse(
            aquaticsRefs.Any(r => string.Equals(r.Name, "ProjectVigilance.Thermal", StringComparison.OrdinalIgnoreCase)),
            "ProjectVigilance.Aquatics must not reference ProjectVigilance.Thermal.");

        // Rule 12: Core must not reference any sub-modules
        Assert.IsFalse(
            coreRefs.Any(r => string.Equals(r.Name, "Geoscape", StringComparison.OrdinalIgnoreCase)),
            "ProjectVigilance.Core must not reference Geoscape.");
        Assert.IsFalse(
            coreRefs.Any(r => string.Equals(r.Name, "ProjectVigilance.Aquatics", StringComparison.OrdinalIgnoreCase)),
            "ProjectVigilance.Core must not reference ProjectVigilance.Aquatics.");
        Assert.IsFalse(
            coreRefs.Any(r => string.Equals(r.Name, "ProjectVigilance.Orbital", StringComparison.OrdinalIgnoreCase)),
            "ProjectVigilance.Core must not reference ProjectVigilance.Orbital.");
        Assert.IsFalse(
            coreRefs.Any(r => string.Equals(r.Name, "ProjectVigilance.Thermal", StringComparison.OrdinalIgnoreCase)),
            "ProjectVigilance.Core must not reference ProjectVigilance.Thermal.");

        // Rule 12: Geoscape must not reference Aquatics, Orbital, or Thermal
        Assert.IsFalse(
            geoscapeRefs.Any(r => string.Equals(r.Name, "ProjectVigilance.Aquatics", StringComparison.OrdinalIgnoreCase)),
            "Geoscape must not reference ProjectVigilance.Aquatics.");
        Assert.IsFalse(
            geoscapeRefs.Any(r => string.Equals(r.Name, "ProjectVigilance.Orbital", StringComparison.OrdinalIgnoreCase)),
            "Geoscape must not reference ProjectVigilance.Orbital.");
        Assert.IsFalse(
            geoscapeRefs.Any(r => string.Equals(r.Name, "ProjectVigilance.Thermal", StringComparison.OrdinalIgnoreCase)),
            "Geoscape must not reference ProjectVigilance.Thermal.");
    }
}
