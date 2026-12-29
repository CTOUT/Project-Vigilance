using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ProjectVigilance.Core.Modules;
using ProjectVigilance.Geoscape.Sensory;
using RimWorld.Planet;
using UnityEngine;

namespace Geoscape.Tests;

/// <summary>
/// Verifies the ISensorProvider contract abstractions, query methods, data models,
/// and soft hook decoupling for radar and sonar coverage.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class SensorProviderContractTests : GeoscapeTestBase
{
    private sealed class TestSensorProvider : ISensorProvider
    {
        public WorldObject? Source { get; set; }
        public string SensorLabel { get; set; } = "Test Sensor";
        public PlanetTile SensorTile { get; set; }
        public float DetectionRadiusInTiles { get; set; } = 20f;
        public int IdentificationRadiusInTiles { get; set; } = 10;
        public IntelligenceTier MaxIntelligenceTier { get; set; } = IntelligenceTier.Classified;
        public bool IsSensorActive { get; set; } = true;
        public bool IsStationary { get; set; } = true;
        public bool IsTechnological { get; set; } = true;
        public bool PenetratesTerrainMasking { get; set; } = false;
        public bool IsOceanicSonar { get; set; } = false;
    }

    private sealed class TestDetectableTarget : IDetectableTarget
    {
        public string TargetLabel { get; set; } = "Test Target";
        public PlanetTile CurrentTile { get; set; }
        public Vector3 CurrentDrawPos => Vector3.zero;
        public RimWorld.Faction? TargetFaction => null;
        public bool IsHostileToPlayer => true;
        public IntelligenceTier CurrentIntelligenceTier { get; set; } = IntelligenceTier.Undetected;
        public void OnDetected(ISensorProvider sensor, IntelligenceTier newTier) => CurrentIntelligenceTier = newTier;
        public void UpdateSampledPosition() { }
    }

    [TestCleanup]
    public override void Cleanup()
    {
        VigilanceModuleManager.SonarDistanceHook = null;
        VigilanceModuleManager.SonarCoverageHook = null;
        VigilanceModuleManager.DistanceCalculationOverrideHook = null;
        base.Cleanup();
    }

    [TestMethod]
    public void SensorDomainFlags_ResolvesExpectedDefaults()
    {
        ISensorProvider radar = new TestSensorProvider { IsTechnological = true, IsOceanicSonar = false };
        Assert.AreEqual(SensorDomainFlags.Radar, radar.SensorDomain);

        ISensorProvider visual = new TestSensorProvider { IsTechnological = false, IsOceanicSonar = false };
        Assert.AreEqual(SensorDomainFlags.Visual, visual.SensorDomain);

        ISensorProvider sonar = new TestSensorProvider { IsTechnological = true, IsOceanicSonar = true };
        Assert.AreEqual(SensorDomainFlags.Sonar, sonar.SensorDomain);
    }

    [TestMethod]
    public void SensorCoverageSnapshot_CapturesProviderTelemetry()
    {
        var tile = MakeTile(42);
        ISensorProvider provider = new TestSensorProvider
        {
            SensorTile = tile,
            DetectionRadiusInTiles = 30f,
            IdentificationRadiusInTiles = 12,
            MaxIntelligenceTier = IntelligenceTier.Analysed,
            IsSensorActive = true,
            IsStationary = true,
            IsTechnological = true,
            PenetratesTerrainMasking = true
        };

        var snapshot = provider.GetCoverageSnapshot();

        Assert.AreEqual(tile, snapshot.CenterTile);
        Assert.AreEqual(30f, snapshot.DetectionRadiusInTiles);
        Assert.AreEqual(12, snapshot.IdentificationRadiusInTiles);
        Assert.AreEqual(12, snapshot.SigintPenetrationRadiusInTiles);
        Assert.AreEqual(SensorDomainFlags.Radar, snapshot.Domain);
        Assert.AreEqual(IntelligenceTier.Analysed, snapshot.MaxTier);
        Assert.IsTrue(snapshot.IsActive);
        Assert.IsTrue(snapshot.IsStationary);
        Assert.IsTrue(snapshot.PenetratesTerrainMasking);
    }

    [TestMethod]
    public void CoversTile_WithinRadius_ReturnsTrue()
    {
        var center = MakeTile(100);
        var inRange = MakeTile(110);
        var outOfRange = MakeTile(150);

        ISensorProvider provider = new TestSensorProvider
        {
            SensorTile = center,
            DetectionRadiusInTiles = 15f
        };

        VigilanceModuleManager.DistanceCalculationOverrideHook = (from, to, max) =>
            to.tileId == inRange.tileId ? 10 : 25;

        Assert.IsTrue(provider.CoversTile(inRange));
        Assert.IsFalse(provider.CoversTile(outOfRange));
    }

    [TestMethod]
    public void IdentifiesTile_ClassifiedTier_WithinIdRadius_ReturnsTrue()
    {
        var center = MakeTile(100);
        var identifiedTile = MakeTile(105);
        var detectedOnlyTile = MakeTile(112);

        ISensorProvider provider = new TestSensorProvider
        {
            SensorTile = center,
            DetectionRadiusInTiles = 20f,
            IdentificationRadiusInTiles = 8,
            MaxIntelligenceTier = IntelligenceTier.Classified
        };

        VigilanceModuleManager.DistanceCalculationOverrideHook = (from, to, max) =>
            to.tileId == identifiedTile.tileId ? 5 : 12;

        Assert.IsTrue(provider.IdentifiesTile(identifiedTile));
        Assert.IsFalse(provider.IdentifiesTile(detectedOnlyTile));
    }

    [TestMethod]
    public void IdentifiesTile_ContactTierOnly_ReturnsFalse()
    {
        var center = MakeTile(100);
        var targetTile = MakeTile(102);

        ISensorProvider provider = new TestSensorProvider
        {
            SensorTile = center,
            DetectionRadiusInTiles = 20f,
            IdentificationRadiusInTiles = 8,
            MaxIntelligenceTier = IntelligenceTier.Contact
        };

        VigilanceModuleManager.DistanceCalculationOverrideHook = (from, to, max) => 2;

        Assert.IsFalse(provider.IdentifiesTile(targetTile));
    }

    [TestMethod]
    public void EvaluateCoverage_EvaluatesTierAndTelemetryAccurately()
    {
        var center = MakeTile(10);
        var idTile = MakeTile(14);
        var detectTile = MakeTile(25);
        var distantTile = MakeTile(80);

        ISensorProvider provider = new TestSensorProvider
        {
            SensorTile = center,
            DetectionRadiusInTiles = 20f,
            IdentificationRadiusInTiles = 8,
            MaxIntelligenceTier = IntelligenceTier.Analysed
        };

        VigilanceModuleManager.DistanceCalculationOverrideHook = (from, to, max) =>
        {
            if (to.tileId == idTile.tileId) return 4;
            if (to.tileId == detectTile.tileId) return 15;
            return 70;
        };

        var idResult = provider.EvaluateCoverage(idTile);
        Assert.IsTrue(idResult.IsCovered);
        Assert.IsTrue(idResult.IsIdentified);
        Assert.AreEqual(4, idResult.DistanceInTiles);
        Assert.AreEqual(IntelligenceTier.Analysed, idResult.ResolvedTier);
        Assert.AreEqual(SensorDomainFlags.Radar, idResult.Domain);

        var detectResult = provider.EvaluateCoverage(detectTile);
        Assert.IsTrue(detectResult.IsCovered);
        Assert.IsFalse(detectResult.IsIdentified);
        Assert.AreEqual(15, detectResult.DistanceInTiles);
        Assert.AreEqual(IntelligenceTier.Contact, detectResult.ResolvedTier);

        var outResult = provider.EvaluateCoverage(distantTile);
        Assert.IsFalse(outResult.IsCovered);
        Assert.AreEqual(SensorCoverageResult.None, outResult);

        var target = new TestDetectableTarget { CurrentTile = idTile };
        var targetResult = provider.EvaluateCoverage(target);
        Assert.AreEqual(idResult, targetResult);
    }

    [TestMethod]
    public void OceanicSonar_RoutesThroughModuleHooksWithoutDirectAquaticsDependency()
    {
        var sonarOrigin = MakeTile(200);
        var oceanicTarget = MakeTile(208);

        ISensorProvider sonarProvider = new TestSensorProvider
        {
            SensorTile = sonarOrigin,
            DetectionRadiusInTiles = 15f,
            IdentificationRadiusInTiles = 6,
            IsOceanicSonar = true,
            MaxIntelligenceTier = IntelligenceTier.Classified
        };

        bool hookInvoked = false;
        VigilanceModuleManager.SonarDistanceHook = (from, to, maxSteps) =>
        {
            hookInvoked = true;
            Assert.AreEqual(sonarOrigin.tileId, from.tileId);
            Assert.AreEqual(oceanicTarget.tileId, to.tileId);
            return (inRange: true, distance: 8);
        };

        bool inDistance = sonarProvider.TryGetDistance(oceanicTarget, out int dist);
        Assert.IsTrue(hookInvoked);
        Assert.IsTrue(inDistance);
        Assert.AreEqual(8, dist);

        bool coverageHookInvoked = false;
        VigilanceModuleManager.SonarCoverageHook = (origin, radius, idRadius, covered, identified) =>
        {
            coverageHookInvoked = true;
            covered.Add(201);
            covered.Add(202);
            identified?.Add(201);
        };

        var coveredSet = new HashSet<int>();
        var identifiedSet = new HashSet<int>();
        bool populated = sonarProvider.TryPopulateCoverage(coveredSet, identifiedSet);

        Assert.IsTrue(coverageHookInvoked);
        Assert.IsTrue(populated);
        Assert.IsTrue(coveredSet.Contains(201));
        Assert.IsTrue(coveredSet.Contains(202));
        Assert.IsTrue(identifiedSet.Contains(201));
    }

    [TestMethod]
    public void SensoryManager_HasTileInDetectionAndIdentificationRange_RoutesThroughISensorProvider()
    {
        var sensory = new SensoryManager(null!);
        SensoryManager.Instance = sensory;

        var center = MakeTile(300);
        var targetTile = MakeTile(305);

        var provider = new TestSensorProvider
        {
            SensorTile = center,
            DetectionRadiusInTiles = 10f,
            IdentificationRadiusInTiles = 6,
            MaxIntelligenceTier = IntelligenceTier.Classified,
            IsSensorActive = true
        };

        sensory.RegisterSensor(provider);

        VigilanceModuleManager.DistanceCalculationOverrideHook = (from, to, max) =>
            to.tileId == targetTile.tileId ? 4 : 20;

        Assert.IsTrue(sensory.HasTileInDetectionRange(targetTile));
        Assert.IsTrue(sensory.HasTileInIdentificationRange(targetTile));

        var outOfRange = MakeTile(320);
        Assert.IsFalse(sensory.HasTileInDetectionRange(outOfRange));
        Assert.IsFalse(sensory.HasTileInIdentificationRange(outOfRange));

        SensoryManager.Instance = null;
    }

    [TestMethod]
    public void SensoryManager_GetActiveSensorDomains_RoutesThroughISensorProvider()
    {
        var sensory = new SensoryManager(null!);
        SensoryManager.Instance = sensory;

        var radarOrigin = MakeTile(10);
        var sonarOrigin = MakeTile(20);
        var sharedTarget = MakeTile(15);

        var radarSensor = new TestSensorProvider
        {
            SensorTile = radarOrigin,
            DetectionRadiusInTiles = 10f,
            IsTechnological = true,
            IsOceanicSonar = false
        };

        var sonarSensor = new TestSensorProvider
        {
            SensorTile = sonarOrigin,
            DetectionRadiusInTiles = 10f,
            IsTechnological = true,
            IsOceanicSonar = true
        };

        sensory.RegisterSensor(radarSensor);
        sensory.RegisterSensor(sonarSensor);

        VigilanceModuleManager.DistanceCalculationOverrideHook = (from, to, max) => 5;
        VigilanceModuleManager.SonarDistanceHook = (from, to, max) => (true, 5);

        SensorDomainFlags domains = sensory.GetActiveSensorDomains(sharedTarget);
        Assert.IsTrue((domains & SensorDomainFlags.Radar) != 0, "Should include Radar domain");
        Assert.IsTrue((domains & SensorDomainFlags.Sonar) != 0, "Should include Sonar domain");

        SensoryManager.Instance = null;
    }
}
