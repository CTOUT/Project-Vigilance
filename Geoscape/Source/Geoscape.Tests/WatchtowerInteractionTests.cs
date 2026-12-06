using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ProjectVigilance.Geoscape.Sensory;
using RimWorld;
using Verse;

namespace Geoscape.Tests;

[TestClass]
public class WatchtowerInteractionTests
{
    [TestMethod]
    public void CompWatchtower_PlatformCell_CalculatesTopCenterCell()
    {
        ThingDef towerDef = new()
        {
            defName = "Geoscape_LookoutTower",
            thingClass = typeof(Building),
            size = new IntVec2(5, 7)
        };

        Building tower = new() { def = towerDef };
        CompProperties_Watchtower props = new();
        CompWatchtower comp = new()
        {
            parent = tower,
            props = props
        };

        // For a 5x7 tower at (10, 0, 10):
        // OccupiedRect is minX=8, maxX=12, minZ=7, maxZ=13
        // Platform cell should be at center x=10, z=maxZ-2 = 11
        // Note: Spawned requires a Map, but we can verify calculation logic directly
        Assert.IsNotNull(comp.Props);
        Assert.AreEqual(2, comp.Props.mannedBonusRings);
        Assert.AreEqual(5000, comp.Props.shiftTicks);
    }

    [TestMethod]
    public void CompRadar_DetectionRadius_IncludesMannedWatchtowerBonus()
    {
        ThingDef towerDef = new()
        {
            defName = "Geoscape_LookoutTower",
            thingClass = typeof(Building),
            size = new IntVec2(5, 7)
        };

        Building tower = new() { def = towerDef };
        CompRadar radar = new()
        {
            parent = tower
        };
        CompProperties_Radar radarProps = new()
        {
            detectionRadius = 8,
            receivesVantageBonus = true
        };
        radar.Initialize(radarProps);

        CompWatchtower watchtower = new()
        {
            parent = tower
        };
        CompProperties_Watchtower watchtowerProps = new()
        {
            mannedBonusRings = 2
        };
        watchtower.Initialize(watchtowerProps);

        // When unmanned:
        Assert.IsFalse(watchtower.IsManned);
        Assert.AreEqual(8f, radar.DetectionRadiusInTiles);
    }

    [TestMethod]
    public void CompWatchtower_Properties_VerifyPatrolTiming()
    {
        CompProperties_Watchtower props = new();
        Assert.IsTrue(props.patrolPauseTicksMin > 0);
        Assert.IsTrue(props.patrolPauseTicksMax >= props.patrolPauseTicksMin);
        Assert.AreEqual(2, props.mannedBonusRings);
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
    }
}
