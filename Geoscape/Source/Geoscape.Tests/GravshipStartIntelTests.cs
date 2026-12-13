using System;
using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ProjectVigilance.Geoscape.Rules;
using ProjectVigilance.Geoscape.Sensory;

namespace ProjectVigilance.Geoscape.Tests;

[TestClass]
public class GravshipStartIntelTests
{
    [TestMethod]
    public void ApplyProfile_SetsExpectedGravshipStartIntelDefaults()
    {
        GeoscapeRuleSet rules = new();

        rules.ApplyProfile(CampaignProfile.FogOfWar);
        Assert.AreEqual(GravshipStartIntelMode.PartialFlightPath, rules.GravshipStartIntel.Value);
        Assert.AreEqual(CampaignProfile.FogOfWar, rules.DetectCurrentProfile());

        rules.ApplyProfile(CampaignProfile.HardcoreVigilance);
        Assert.AreEqual(GravshipStartIntelMode.Obscured, rules.GravshipStartIntel.Value);
        Assert.AreEqual(CampaignProfile.HardcoreVigilance, rules.DetectCurrentProfile());
    }

    [TestMethod]
    public void SelectAscentOriginTileId_PrefersOuterAscentBandAndFallsBackCleanly()
    {
        int[] traversable = { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10 };
        // Band for maxRange=10 is [4.0, 8.5]. Tiles 1, 5, 10 are landable -> 5 must win.
        int chosen = GravshipStartIntelUtility.SelectAscentOriginTileId(
            nadirTileId: 0,
            traversableTileIds: traversable,
            isLandable: id => id == 1 || id == 5 || id == 10,
            getDistanceBetweenTiles: (a, b) => Math.Abs(a - b),
            maxRange: 10f,
            pickRandomIndex: _ => 0);

        Assert.AreEqual(5, chosen);

        // If nothing in [4.0, 8.5] is landable, fall back to tile 2.
        int fallback = GravshipStartIntelUtility.SelectAscentOriginTileId(
            nadirTileId: 0,
            traversableTileIds: traversable,
            isLandable: id => id == 2,
            getDistanceBetweenTiles: (a, b) => Math.Abs(a - b),
            maxRange: 10f,
            pickRandomIndex: _ => 0);

        Assert.AreEqual(2, fallback);

        // If no landable tiles exist, returns -1.
        int none = GravshipStartIntelUtility.SelectAscentOriginTileId(
            nadirTileId: 0,
            traversableTileIds: traversable,
            isLandable: _ => false,
            getDistanceBetweenTiles: (a, b) => Math.Abs(a - b),
            maxRange: 10f,
            pickRandomIndex: _ => 0);

        Assert.AreEqual(-1, none);
    }

    [TestMethod]
    public void ComputeFlightPathCorridorTileIds_StaysStrictlyWithinTraversableSet()
    {
        // 4x4 grid: tileId = y * 4 + x. Only x <= 2 (12 tiles) are traversable.
        HashSet<int> traversable = new();
        for (int y = 0; y < 4; y++)
        {
            for (int x = 0; x <= 2; x++)
            {
                traversable.Add(y * 4 + x);
            }
        }

        static void GetNeighbors(int id, List<int> outNeighbors)
        {
            int x = id % 4;
            int y = id / 4;
            if (x > 0) outNeighbors.Add(y * 4 + (x - 1));
            if (x < 3) outNeighbors.Add(y * 4 + (x + 1));
            if (y > 0) outNeighbors.Add((y - 1) * 4 + x);
            if (y < 3) outNeighbors.Add((y + 1) * 4 + x);
        }

        static float Manhattan(int a, int b)
        {
            int ax = a % 4, ay = a / 4;
            int bx = b % 4, by = b / 4;
            return Math.Abs(ax - bx) + Math.Abs(ay - by);
        }

        // Origin at (2, 3) = 14 -> Nadir at (0, 0) = 0
        List<int> corridor = GravshipStartIntelUtility.ComputeFlightPathCorridorTileIds(
            nadirTileId: 0,
            originTileId: 14,
            traversableTileIds: traversable,
            getNeighborIds: GetNeighbors,
            getDistanceBetweenTiles: Manhattan,
            corridorRadius: 1);

        Assert.IsTrue(corridor.Contains(14), "Corridor should include origin.");
        Assert.IsTrue(corridor.Contains(0), "Corridor should include nadir.");
        foreach (int id in corridor)
        {
            Assert.IsTrue(traversable.Contains(id), $"Tile {id} exceeded traversable boundary.");
        }
    }
}
