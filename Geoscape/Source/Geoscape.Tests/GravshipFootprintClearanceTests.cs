using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ProjectVigilance.Geoscape;
using ProjectVigilance.Geoscape.Landing;
using ProjectVigilance.Geoscape.Patches;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace Geoscape.Tests;

[TestClass]
[DoNotParallelize]
public sealed class GravshipFootprintClearanceTests
{
    private static TerrainDef? mockSoil;
    private static TerrainDef? mockDeepWater;
    private static TerrainDef? mockShallowWater;
    private static TerrainDef? mockSpaceVoid;
    private static TerrainDef? mockLava;
    private static TerrainDef? mockCliffTerrain;
    private static RoofDef? mockRoof;

    private static ThingDef? mockNaturalRockDef;
    private static ThingDef? mockWallDef;
    private static ThingDef? mockBeaconDef;
    private static ThingDef? mockGeyserDef;
    private static ThingDef? mockMineableSteelDef;

    [ClassInitialize]
    public static void ClassInit(TestContext context)
    {
        mockSoil = new TerrainDef
        {
            defName = "MockSoil",
            layerable = false,
            passability = Traversability.Standable
        };

        var bridgeAffordance = new TerrainAffordanceDef { defName = "Bridgeable" };
        mockShallowWater = new TerrainDef
        {
            defName = "MockWaterShallow",
            layerable = false,
            passability = Traversability.Standable,
            affordances = new List<TerrainAffordanceDef> { bridgeAffordance }
        };

        mockDeepWater = new TerrainDef
        {
            defName = "MockWaterOceanDeep",
            layerable = false,
            passability = Traversability.Impassable,
            affordances = new List<TerrainAffordanceDef>()
        };

        mockSpaceVoid = new TerrainDef
        {
            defName = "Space",
            layerable = false,
            passability = Traversability.Impassable
        };

        mockLava = new TerrainDef
        {
            defName = "MockLava",
            dangerous = true,
            passability = Traversability.Impassable
        };

        mockCliffTerrain = new TerrainDef
        {
            defName = "MockRockyCliff",
            passability = Traversability.Impassable
        };

        mockRoof = new RoofDef
        {
            defName = "MockRockRoof"
        };

        mockNaturalRockDef = new ThingDef
        {
            defName = "MockGraniteRock",
            category = ThingCategory.Building,
            building = new BuildingProperties { isNaturalRock = true }
        };

        mockWallDef = new ThingDef
        {
            defName = "MockSteelWall",
            category = ThingCategory.Building,
            building = new BuildingProperties { isNaturalRock = false, canLandGravshipOn = false }
        };

        mockBeaconDef = new ThingDef
        {
            defName = "MockLandingBeacon",
            category = ThingCategory.Building,
            building = new BuildingProperties { isNaturalRock = false, canLandGravshipOn = true }
        };

        mockGeyserDef = new ThingDef
        {
            defName = "SteamGeyser",
            category = ThingCategory.Building,
            building = new BuildingProperties { isNaturalRock = false }
        };

        mockMineableSteelDef = new ThingDef
        {
            defName = "MineableSteel",
            category = ThingCategory.Building,
            mineable = true,
            building = new BuildingProperties { isNaturalRock = false }
        };
    }

    [TestInitialize]
    public void Init()
    {
        GeoscapeTestHarness.ResetAllStaticState();
    }

    [TestCleanup]
    public void Cleanup()
    {
        GeoscapeTestHarness.ResetAllStaticState();
    }

    private static Map CreateTestMap(int size = 20)
    {
        Map map = (Map)RuntimeHelpers.GetUninitializedObject(typeof(Map));
        map.components = new List<MapComponent>();

        var info = (MapInfo)RuntimeHelpers.GetUninitializedObject(typeof(MapInfo));
        typeof(MapInfo).GetField("sizeInt", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(info, new IntVec3(size, 1, size));
        map.info = info;

        var indices = new CellIndices(size, size);
        typeof(Map).GetField("cellIndices", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)?.SetValue(map, indices);

        int numCells = size * size;

        // TerrainGrid
        TerrainGrid terrainGrid = (TerrainGrid)RuntimeHelpers.GetUninitializedObject(typeof(TerrainGrid));
        typeof(TerrainGrid).GetField("map", BindingFlags.NonPublic | BindingFlags.Instance)?.SetValue(terrainGrid, map);
        terrainGrid.topGrid = new TerrainDef[numCells];
        for (int i = 0; i < numCells; i++)
        {
            terrainGrid.topGrid[i] = mockSoil;
        }
        terrainGrid.foundationGrid = new TerrainDef[numCells];
        terrainGrid.colorGrid = new ColorDef[numCells];
        map.terrainGrid = terrainGrid;

        // ThingGrid
        ThingGrid thingGrid = (ThingGrid)RuntimeHelpers.GetUninitializedObject(typeof(ThingGrid));
        List<Thing>[] thingGridArray = new List<Thing>[numCells];
        for (int i = 0; i < numCells; i++)
        {
            thingGridArray[i] = new List<Thing>();
        }
        AccessTools.Field(typeof(ThingGrid), "map")?.SetValue(thingGrid, map);
        AccessTools.Field(typeof(ThingGrid), "thingGrid")?.SetValue(thingGrid, thingGridArray);
        map.thingGrid = thingGrid;

        // EdificeGrid
        EdificeGrid edificeGrid = (EdificeGrid)RuntimeHelpers.GetUninitializedObject(typeof(EdificeGrid));
        Building[] edificeArray = new Building[numCells];
        AccessTools.Field(typeof(EdificeGrid), "map")?.SetValue(edificeGrid, map);
        AccessTools.Field(typeof(EdificeGrid), "innerArray")?.SetValue(edificeGrid, edificeArray);
        map.edificeGrid = edificeGrid;

        // RoofGrid
        RoofGrid roofGrid = (RoofGrid)RuntimeHelpers.GetUninitializedObject(typeof(RoofGrid));
        RoofDef[] roofArray = new RoofDef[numCells];
        AccessTools.Field(typeof(RoofGrid), "map")?.SetValue(roofGrid, map);
        AccessTools.Field(typeof(RoofGrid), "roofGrid")?.SetValue(roofGrid, roofArray);
        map.roofGrid = roofGrid;

        // FogGrid
        FogGrid fogGrid = (FogGrid)RuntimeHelpers.GetUninitializedObject(typeof(FogGrid));
        Unity.Collections.NativeBitArray fogArray = new(numCells, Unity.Collections.Allocator.Persistent);
        AccessTools.Field(typeof(FogGrid), "map")?.SetValue(fogGrid, map);
        AccessTools.Field(typeof(FogGrid), "fogGrid")?.SetValue(fogGrid, fogArray);
        map.fogGrid = fogGrid;

        map.landingBlockers = new List<CellRect>();

        return map;
    }

    private static void SetCellTerrain(Map map, IntVec3 cell, TerrainDef terrain)
    {
        int index = map.cellIndices.CellToIndex(cell);
        map.terrainGrid.topGrid[index] = terrain;
    }

    private static void SetCellRoof(Map map, IntVec3 cell, RoofDef roof)
    {
        int index = map.cellIndices.CellToIndex(cell);
        RoofDef[]? arr = (RoofDef[]?)AccessTools.Field(typeof(RoofGrid), "roofGrid")?.GetValue(map.roofGrid);
        if (arr != null)
        {
            arr[index] = roof;
        }
    }

    private static void SetCellFogged(Map map, IntVec3 cell, bool fogged)
    {
        int index = map.cellIndices.CellToIndex(cell);
        var field = AccessTools.Field(typeof(FogGrid), "fogGrid");
        if (field?.GetValue(map.fogGrid) is Unity.Collections.NativeBitArray arr)
        {
            arr.Set(index, fogged);
        }
    }

    private static void AddThingToCell(Map map, IntVec3 cell, Thing thing)
    {
        int index = map.cellIndices.CellToIndex(cell);
        List<Thing>[]? arr = (List<Thing>[]?)AccessTools.Field(typeof(ThingGrid), "thingGrid")?.GetValue(map.thingGrid);
        arr?[index].Add(thing);

        if (thing is Building b)
        {
            Building[]? edifices = (Building[]?)AccessTools.Field(typeof(EdificeGrid), "innerArray")?.GetValue(map.edificeGrid);
            if (edifices != null)
            {
                edifices[index] = b;
            }
        }
    }

    [TestMethod]
    public void GetFootprintCells_Dimensions_CentersFootprintCorrectly()
    {
        IntVec3 center = new(10, 0, 10);
        IntVec2 dimensions = new(3, 5);

        List<IntVec3> cells = GravshipFootprintValidator.GetFootprintCells(center, dimensions, Rot4.North);

        Assert.AreEqual(15, cells.Count);
        Assert.IsTrue(cells.Contains(center));
        Assert.IsTrue(cells.Contains(new IntVec3(9, 0, 8)));
        Assert.IsTrue(cells.Contains(new IntVec3(11, 0, 12)));
    }

    [TestMethod]
    public void GetFootprintCells_Rotation_SwapsWidthAndLengthWhenHorizontal()
    {
        IntVec3 center = new(10, 0, 10);
        IntVec2 dimensions = new(3, 7); // Width 3, Length 7

        List<IntVec3> northCells = GravshipFootprintValidator.GetFootprintCells(center, dimensions, Rot4.North);
        List<IntVec3> eastCells = GravshipFootprintValidator.GetFootprintCells(center, dimensions, Rot4.East);

        Assert.AreEqual(21, northCells.Count);
        Assert.AreEqual(21, eastCells.Count);

        // North: X range should be 3 (-1..+1), Z range 7 (-3..+3)
        int northXSpan = 0;
        int northZSpan = 0;
        foreach (IntVec3 c in northCells)
        {
            northXSpan = Math.Max(northXSpan, Math.Abs(c.x - center.x));
            northZSpan = Math.Max(northZSpan, Math.Abs(c.z - center.z));
        }
        Assert.AreEqual(1, northXSpan);
        Assert.AreEqual(3, northZSpan);

        // East: X range should be 7 (-3..+3), Z range 3 (-1..+1)
        int eastXSpan = 0;
        int eastZSpan = 0;
        foreach (IntVec3 c in eastCells)
        {
            eastXSpan = Math.Max(eastXSpan, Math.Abs(c.x - center.x));
            eastZSpan = Math.Max(eastZSpan, Math.Abs(c.z - center.z));
        }
        Assert.AreEqual(3, eastXSpan);
        Assert.AreEqual(1, eastZSpan);
    }

    [TestMethod]
    public void GetFootprintCells_FromLocalOffsets_RotatesAccurately()
    {
        IntVec3 root = new(5, 0, 5);
        var offsets = new List<IntVec3>
        {
            new(0, 0, 0),
            new(1, 0, 0), // 1 cell East of root
            new(0, 0, 2)  // 2 cells North of root
        };

        // North rotation
        List<IntVec3> north = GravshipFootprintValidator.GetFootprintCells(root, Rot4.North, offsets);
        Assert.AreEqual(new IntVec3(5, 0, 5), north[0]);
        Assert.AreEqual(new IntVec3(6, 0, 5), north[1]);
        Assert.AreEqual(new IntVec3(5, 0, 7), north[2]);

        // East rotation: (1, 0, 0) rotated East becomes (0, 0, -1); (0, 0, 2) rotated East becomes (2, 0, 0)
        List<IntVec3> east = GravshipFootprintValidator.GetFootprintCells(root, Rot4.East, offsets);
        Assert.AreEqual(new IntVec3(5, 0, 5), east[0]);
        Assert.AreEqual(new IntVec3(5, 0, 4), east[1]);
        Assert.AreEqual(new IntVec3(7, 0, 5), east[2]);
    }

    [TestMethod]
    public void ValidateCell_OutOfBounds_IdentifiesOutOfBoundsStatus()
    {
        Map map = CreateTestMap(20);

        GravshipCellHazardRecord recNegative = GravshipFootprintValidator.ValidateCell(map, new IntVec3(-1, 0, 10));
        Assert.IsFalse(recNegative.IsValid);
        Assert.AreEqual(GravshipClearanceStatus.OutOfBounds, recNegative.Status);
        Assert.AreEqual(GravshipHazardType.OutOfBounds, recNegative.Hazards);

        GravshipCellHazardRecord recPastLimit = GravshipFootprintValidator.ValidateCell(map, new IntVec3(25, 0, 10));
        Assert.AreEqual(GravshipClearanceStatus.OutOfBounds, recPastLimit.Status);
    }

    [TestMethod]
    public void ValidateCell_InNoBuildEdgeArea_IdentifiesNoBuildZoneStatus()
    {
        Map map = CreateTestMap(20);

        // Edge coordinate at x = 0
        GravshipCellHazardRecord rec = GravshipFootprintValidator.ValidateCell(map, new IntVec3(0, 0, 10));
        Assert.IsFalse(rec.IsValid);
        Assert.AreEqual(GravshipClearanceStatus.NoBuildZone, rec.Status);
        Assert.AreEqual(GravshipHazardType.NoBuildZone, rec.Hazards);
    }

    [TestMethod]
    public void ValidateCell_Roofed_IdentifiesRoofHazard()
    {
        Map map = CreateTestMap(20);
        IntVec3 cell = new(10, 0, 10);
        SetCellRoof(map, cell, mockRoof!);

        GravshipCellHazardRecord rec = GravshipFootprintValidator.ValidateCell(map, cell);
        Assert.IsFalse(rec.IsValid);
        Assert.AreEqual(GravshipClearanceStatus.Roofed, rec.Status);
        Assert.AreEqual(GravshipHazardType.Roofed, rec.Hazards);
        Assert.AreEqual(mockRoof, rec.Roof);

        // If options allow roofs, it should validate as clear
        var options = new ClearanceValidationOptions { AllowRoofs = true };
        GravshipCellHazardRecord recAllowed = GravshipFootprintValidator.ValidateCell(map, cell, options);
        Assert.IsTrue(recAllowed.IsValid);
    }

    [TestMethod]
    public void ValidateCell_Fogged_IdentifiesFogOfWarHazard()
    {
        Map map = CreateTestMap(20);
        IntVec3 cell = new(10, 0, 10);
        SetCellFogged(map, cell, true);

        GravshipCellHazardRecord rec = GravshipFootprintValidator.ValidateCell(map, cell);
        Assert.IsFalse(rec.IsValid);
        Assert.AreEqual(GravshipClearanceStatus.Fogged, rec.Status);
        Assert.AreEqual(GravshipHazardType.Fogged, rec.Hazards);

        // If options permit fogged landing, it passes
        var options = new ClearanceValidationOptions { AllowFoggedCells = true };
        GravshipCellHazardRecord recAllowed = GravshipFootprintValidator.ValidateCell(map, cell, options);
        Assert.IsTrue(recAllowed.IsValid);
    }

    [TestMethod]
    public void ValidateCell_WaterOrVoid_IdentifiesSpaceDeepWaterAndLavaHazards()
    {
        Map map = CreateTestMap(20);
        IntVec3 spaceCell = new(5, 0, 5);
        IntVec3 deepWaterCell = new(6, 0, 6);
        IntVec3 lavaCell = new(7, 0, 7);
        IntVec3 shallowWaterCell = new(8, 0, 8);

        SetCellTerrain(map, spaceCell, mockSpaceVoid!);
        SetCellTerrain(map, deepWaterCell, mockDeepWater!);
        SetCellTerrain(map, lavaCell, mockLava!);
        SetCellTerrain(map, shallowWaterCell, mockShallowWater!);

        // Space vacuum
        GravshipCellHazardRecord recSpace = GravshipFootprintValidator.ValidateCell(map, spaceCell);
        Assert.IsFalse(recSpace.IsValid);
        Assert.AreEqual(GravshipClearanceStatus.WaterOrVoid, recSpace.Status);
        Assert.AreEqual(GravshipHazardType.WaterOrVoid, recSpace.Hazards);

        // Deep ocean water is permitted for anti-gravity gravships
        GravshipCellHazardRecord recWater = GravshipFootprintValidator.ValidateCell(map, deepWaterCell);
        Assert.IsTrue(recWater.IsValid);

        // Lava dangerous terrain
        GravshipCellHazardRecord recLava = GravshipFootprintValidator.ValidateCell(map, lavaCell);
        Assert.IsFalse(recLava.IsValid);
        Assert.AreEqual(GravshipClearanceStatus.WaterOrVoid, recLava.Status);

        // Shallow water is permitted for landing
        GravshipCellHazardRecord recShallow = GravshipFootprintValidator.ValidateCell(map, shallowWaterCell);
        Assert.IsTrue(recShallow.IsValid);
    }

    [TestMethod]
    public void ValidateCell_TerrainSlope_IdentifiesNaturalRockEdificesAndCliffs()
    {
        Map map = CreateTestMap(20);
        IntVec3 rockCell = new(10, 0, 10);
        IntVec3 cliffCell = new(12, 0, 12);

        // Mountain natural rock edifice
        var rockEdifice = (Building)RuntimeHelpers.GetUninitializedObject(typeof(Building));
        rockEdifice.def = mockNaturalRockDef!;
        AddThingToCell(map, rockCell, rockEdifice);

        GravshipCellHazardRecord recRock = GravshipFootprintValidator.ValidateCell(map, rockCell);
        Assert.IsFalse(recRock.IsValid);
        Assert.AreEqual(GravshipClearanceStatus.TerrainSlope, recRock.Status);
        Assert.AreEqual(GravshipHazardType.TerrainSlope, recRock.Hazards);
        Assert.AreEqual(rockEdifice, recRock.BlockingThing);

        // Impassable rocky cliff terrain
        SetCellTerrain(map, cliffCell, mockCliffTerrain!);
        GravshipCellHazardRecord recCliff = GravshipFootprintValidator.ValidateCell(map, cliffCell);
        Assert.IsFalse(recCliff.IsValid);
        Assert.AreEqual(GravshipClearanceStatus.TerrainSlope, recCliff.Status);
    }

    [TestMethod]
    public void ValidateCell_StaticObstacle_IdentifiesSteamGeysersAndMineables()
    {
        Map map = CreateTestMap(20);
        IntVec3 geyserCell = new(10, 0, 10);
        IntVec3 mineableCell = new(11, 0, 11);

        // Steam Geyser
        var geyser = (Building)RuntimeHelpers.GetUninitializedObject(typeof(Building));
        geyser.def = mockGeyserDef!;
        AddThingToCell(map, geyserCell, geyser);

        GravshipCellHazardRecord recGeyser = GravshipFootprintValidator.ValidateCell(map, geyserCell);
        Assert.IsFalse(recGeyser.IsValid);
        Assert.AreEqual(GravshipClearanceStatus.StaticObstacle, recGeyser.Status);
        Assert.AreEqual(GravshipHazardType.StaticObstacle, recGeyser.Hazards);
        Assert.AreEqual(geyser, recGeyser.BlockingThing);

        // Mineable mineral vein
        var mineable = (Mineable)RuntimeHelpers.GetUninitializedObject(typeof(Mineable));
        mineable.def = mockMineableSteelDef!;
        AddThingToCell(map, mineableCell, mineable);

        GravshipCellHazardRecord recMineable = GravshipFootprintValidator.ValidateCell(map, mineableCell);
        Assert.IsFalse(recMineable.IsValid);
        Assert.AreEqual(GravshipClearanceStatus.StaticObstacle, recMineable.Status);
    }

    [TestMethod]
    public void ValidateCell_Structure_IdentifiesConstructedWallsAndAllowsBeacons()
    {
        Map map = CreateTestMap(20);
        IntVec3 wallCell = new(10, 0, 10);
        IntVec3 beaconCell = new(12, 0, 12);

        // Steel Wall
        var wall = (Building)RuntimeHelpers.GetUninitializedObject(typeof(Building));
        wall.def = mockWallDef!;
        AddThingToCell(map, wallCell, wall);

        GravshipCellHazardRecord recWall = GravshipFootprintValidator.ValidateCell(map, wallCell);
        Assert.IsFalse(recWall.IsValid);
        Assert.AreEqual(GravshipClearanceStatus.Structure, recWall.Status);
        Assert.AreEqual(GravshipHazardType.Structure, recWall.Hazards);
        Assert.AreEqual(wall, recWall.BlockingThing);

        // Landing beacon (canLandGravshipOn == true) is permitted
        var beacon = (Building)RuntimeHelpers.GetUninitializedObject(typeof(Building));
        beacon.def = mockBeaconDef!;
        AddThingToCell(map, beaconCell, beacon);

        GravshipCellHazardRecord recBeacon = GravshipFootprintValidator.ValidateCell(map, beaconCell);
        Assert.IsTrue(recBeacon.IsValid);
    }

    [TestMethod]
    public void ValidateCell_Entity_IdentifiesLivingPawnsWithinFootprint()
    {
        Map map = CreateTestMap(20);
        IntVec3 colonistCell = new(10, 0, 10);

        var pawn = (Pawn)RuntimeHelpers.GetUninitializedObject(typeof(Pawn));
        pawn.def = new ThingDef { defName = "Human" };
        AddThingToCell(map, colonistCell, pawn);

        GravshipCellHazardRecord rec = GravshipFootprintValidator.ValidateCell(map, colonistCell);
        Assert.IsFalse(rec.IsValid);
        Assert.AreEqual(GravshipClearanceStatus.Entity, rec.Status);
        Assert.AreEqual(GravshipHazardType.Entity, rec.Hazards);
        Assert.AreEqual(pawn, rec.BlockingThing);

        // If AllowEntities is true, it does not hard-block cell validity
        var options = new ClearanceValidationOptions { AllowEntities = true };
        GravshipCellHazardRecord recAllowed = GravshipFootprintValidator.ValidateCell(map, colonistCell, options);
        Assert.IsTrue(recAllowed.IsValid);
    }

    [TestMethod]
    public void ValidateCell_MapLandingBlocker_IdentifiesRestrictedZones()
    {
        Map map = CreateTestMap(20);
        IntVec3 cell = new(10, 0, 10);
        map.landingBlockers.Add(new CellRect(8, 8, 5, 5));

        GravshipCellHazardRecord rec = GravshipFootprintValidator.ValidateCell(map, cell);
        Assert.IsFalse(rec.IsValid);
        Assert.AreEqual(GravshipClearanceStatus.BlockedByLandingBlocker, rec.Status);
        Assert.AreEqual(GravshipHazardType.LandingBlocker, rec.Hazards);
    }

    [TestMethod]
    public void ValidateCandidateLocation_ClearFootprint_ReturnsFullyValidReport()
    {
        Map map = CreateTestMap(20);
        IntVec3 center = new(10, 0, 10);
        IntVec2 dimensions = new(3, 3); // 9 cells

        GravshipFootprintClearanceReport report = GravshipFootprintValidator.ValidateCandidateLocation(
            map, center, Rot4.North, dimensions);

        Assert.IsTrue(report.IsValid);
        Assert.AreEqual(GravshipClearanceStatus.Valid, report.PrimaryStatus);
        Assert.AreEqual(GravshipHazardType.None, report.AggregatedHazards);
        Assert.AreEqual(9, report.TotalFootprintCells);
        Assert.AreEqual(9, report.ValidCellCount);
        Assert.AreEqual(0, report.InvalidCellCount);
        Assert.AreEqual(1f, report.ClearanceRatio);
        Assert.IsTrue(report.ToAcceptanceReport().Accepted);
    }

    [TestMethod]
    public void ValidateCandidateLocation_MixedHazards_AggregatesReportAccurately()
    {
        Map map = CreateTestMap(20);
        IntVec3 center = new(10, 0, 10);
        IntVec2 dimensions = new(3, 3); // 9 cells centered on (10, 0, 10)

        // Add a wall at (9, 0, 9)
        var wall = (Building)RuntimeHelpers.GetUninitializedObject(typeof(Building));
        wall.def = mockWallDef!;
        AddThingToCell(map, new IntVec3(9, 0, 9), wall);

        // Add a colonist at (10, 0, 9)
        var pawn = (Pawn)RuntimeHelpers.GetUninitializedObject(typeof(Pawn));
        pawn.def = new ThingDef { defName = "Human" };
        AddThingToCell(map, new IntVec3(10, 0, 9), pawn);

        // Add space void at (11, 0, 9)
        SetCellTerrain(map, new IntVec3(11, 0, 9), mockSpaceVoid!);

        GravshipFootprintClearanceReport report = GravshipFootprintValidator.ValidateCandidateLocation(
            map, center, Rot4.North, dimensions);

        Assert.IsFalse(report.IsValid);
        Assert.AreEqual(9, report.TotalFootprintCells);
        Assert.AreEqual(6, report.ValidCellCount);
        Assert.AreEqual(3, report.InvalidCellCount);
        Assert.AreEqual(6f / 9f, report.ClearanceRatio, 0.001f);

        // Verify aggregated flags
        Assert.IsTrue(report.HasHazard(GravshipHazardType.Structure));
        Assert.IsTrue(report.HasHazard(GravshipHazardType.Entity));
        Assert.IsTrue(report.HasHazard(GravshipHazardType.WaterOrVoid));

        // Verify collections
        Assert.AreEqual(1, report.BlockingStructures.Count);
        Assert.AreEqual(1, report.BlockingPawns.Count);
        Assert.AreEqual(2, report.BlockingThings.Count); // wall + pawn

        // Verify AcceptanceReport is rejected with reason
        AcceptanceReport rep = report.ToAcceptanceReport();
        Assert.IsFalse(rep.Accepted);
        Assert.IsFalse(string.IsNullOrEmpty(rep.Reason));
    }

    [TestMethod]
    public void ValidateCandidateLocation_PermitsLandingEntirelyOnWater()
    {
        Map map = CreateTestMap(20);
        IntVec3 center = new(10, 0, 10);
        IntVec2 dimensions = new(3, 3);

        // Set all cells in the map to deep water
        for (int x = 0; x < 20; x++)
        {
            for (int z = 0; z < 20; z++)
            {
                SetCellTerrain(map, new IntVec3(x, 0, z), mockDeepWater!);
            }
        }

        GravshipFootprintClearanceReport report = GravshipFootprintValidator.ValidateCandidateLocation(
            map, center, Rot4.North, dimensions);

        Assert.IsTrue(report.IsValid);
        Assert.IsFalse(report.HasHazard(GravshipHazardType.NoGroundConnection));
    }

    [TestMethod]
    public void GetPreviewColor_ReturnsDifferentiatedChromaticColors()
    {
        var recValid = new GravshipCellHazardRecord(IntVec3.Zero, GravshipClearanceStatus.Valid);
        var recWall = new GravshipCellHazardRecord(IntVec3.Zero, GravshipClearanceStatus.Structure);
        var recWater = new GravshipCellHazardRecord(IntVec3.Zero, GravshipClearanceStatus.WaterOrVoid);
        var recSlope = new GravshipCellHazardRecord(IntVec3.Zero, GravshipClearanceStatus.TerrainSlope);
        var recPawn = new GravshipCellHazardRecord(IntVec3.Zero, GravshipClearanceStatus.Entity);

        Color cValid = recValid.GetPreviewColor();
        Color cWall = recWall.GetPreviewColor();
        Color cWater = recWater.GetPreviewColor();
        Color cSlope = recSlope.GetPreviewColor();
        Color cPawn = recPawn.GetPreviewColor();

        // Green for valid
        Assert.IsTrue(cValid.g > cValid.r && cValid.g > cValid.b);

        // Red for structure
        Assert.IsTrue(cWall.r > cWall.g && cWall.r > cWall.b);

        // Blue for water/void
        Assert.IsTrue(cWater.b > cWater.r && cWater.b > cWater.g);

        // Yellow/Amber for slope
        Assert.IsTrue(cSlope.r > 0.5f && cSlope.g > 0.5f && cSlope.b < 0.3f);

        // Magenta/Purple for entity
        Assert.IsTrue(cPawn.r > 0.5f && cPawn.b > 0.5f && cPawn.g < 0.4f);
    }

    [TestMethod]
    public void DesignatorMoveGravship_IsValidCell_Patch_IntegratesCleanly()
    {
        Map map = CreateTestMap(20);
        IntVec3 wallCell = new(10, 0, 10);

        var wall = (Building)RuntimeHelpers.GetUninitializedObject(typeof(Building));
        wall.def = mockWallDef!;
        AddThingToCell(map, wallCell, wall);

        AcceptanceReport result = AcceptanceReport.WasAccepted;
        Designator_MoveGravship_IsValidCell_Patch.Postfix(wallCell, map, ref result);

        Assert.IsFalse(result.Accepted);
        Assert.IsTrue(result.Reason.IndexOf("structure", StringComparison.OrdinalIgnoreCase) >= 0 ||
                      result.Reason.IndexOf("PV_Gravship", StringComparison.OrdinalIgnoreCase) >= 0);
    }

    [TestMethod]
    public void DesignatorMoveGravship_IsValidCell_Patch_OutOfBounds_ExitsCleanlyWithoutException()
    {
        Map map = CreateTestMap(20);
        IntVec3[] oobCells =
        {
            new(-1, 0, 10),
            new(20, 0, 10),
            new(25, 0, 25),
            new(10, 0, -5),
            new(10, 0, 100)
        };

        foreach (IntVec3 cell in oobCells)
        {
            AcceptanceReport result = new AcceptanceReport("OutOfBounds");
            // Must exit early without throwing IndexOutOfRangeException when querying map.terrainGrid
            Designator_MoveGravship_IsValidCell_Patch.Postfix(cell, map, ref result);
            Assert.IsFalse(result.Accepted);
        }
    }

    [TestMethod]
    public void ValidateCell_SacredFloraAndObjects_BlockPlacementByDefault_AndPermitWhenSettingEnabled()
    {
        Map map = CreateTestMap(20);
        IntVec3 cell = new(10, 0, 10);

        string[] sacredDefNames =
        {
            "Plant_TreeAnima",
            "Plant_TreeGauranlen",
            "Plant_TreePolux",
            "AnimaStone",
            "NatureShrine",
            "VoidMonolith"
        };

        foreach (string defName in sacredDefNames)
        {
            var thing = (Thing)RuntimeHelpers.GetUninitializedObject(typeof(Thing));
            thing.def = new ThingDef
            {
                defName = defName,
                category = defName.StartsWith("Plant") ? ThingCategory.Plant : ThingCategory.Building
            };

            Assert.IsTrue(GravshipFootprintValidator.IsSacredObject(thing), $"{defName} must be recognized as a sacred object.");
            Assert.IsTrue(GravshipFootprintValidator.IsStaticObstacleHazard(thing), $"{defName} must be recognized as a static obstacle hazard.");

            AddThingToCell(map, cell, thing);

            // Default: strict, cannot land on sacred objects
            GeoscapeMod.Settings.allowLandingOnSacredObjects = false;
            GravshipCellHazardRecord recDefault = GravshipFootprintValidator.ValidateCell(map, cell);
            Assert.IsFalse(recDefault.IsValid, $"{defName} must block landing when allowLandingOnSacredObjects is false.");
            Assert.AreEqual(GravshipClearanceStatus.StaticObstacle, recDefault.Status);
            Assert.IsTrue(
                recDefault.GetReasonText().ToString().IndexOf("sacred entity", StringComparison.OrdinalIgnoreCase) >= 0 ||
                recDefault.GetReasonText().ToString().IndexOf("PV_Gravship_Reason_SacredObject", StringComparison.OrdinalIgnoreCase) >= 0,
                $"{defName} reason text must reference sacred entity.");

            // Setting enabled: relaxed, allows landing on sacred objects
            GeoscapeMod.Settings.allowLandingOnSacredObjects = true;
            GravshipCellHazardRecord recAllowed = GravshipFootprintValidator.ValidateCell(map, cell);
            Assert.IsTrue(recAllowed.IsValid, $"{defName} must permit landing when allowLandingOnSacredObjects is true.");

            // Explicit options override
            var strictOptions = new ClearanceValidationOptions { AllowSacredObjects = false };
            GravshipCellHazardRecord recStrict = GravshipFootprintValidator.ValidateCell(map, cell, strictOptions);
            Assert.IsFalse(recStrict.IsValid);

            // Cleanup for next iteration
            map.thingGrid.ThingsListAt(cell).Clear();
            GeoscapeMod.Settings.allowLandingOnSacredObjects = false;
        }
    }

    [TestMethod]
    public void ValidateCell_CreatureClearanceToggle_BehavesAccordingToModSettings()
    {
        Map map = CreateTestMap(20);
        IntVec3 cell = new(10, 0, 10);

        var pawn = (Pawn)RuntimeHelpers.GetUninitializedObject(typeof(Pawn));
        pawn.def = new ThingDef { defName = "Human" };
        AddThingToCell(map, cell, pawn);

        // Default: strict, cannot land on living creatures
        GeoscapeMod.Settings.allowLandingOnCreatures = false;
        GravshipCellHazardRecord recStrict = GravshipFootprintValidator.ValidateCell(map, cell);
        Assert.IsFalse(recStrict.IsValid, "Pawn must block landing by default.");
        Assert.AreEqual(GravshipClearanceStatus.Entity, recStrict.Status);

        // Setting enabled: relaxed, allows landing on creatures
        GeoscapeMod.Settings.allowLandingOnCreatures = true;
        GravshipCellHazardRecord recPermissive = GravshipFootprintValidator.ValidateCell(map, cell);
        Assert.IsTrue(recPermissive.IsValid, "Pawn must not block landing when allowLandingOnCreatures is true.");

        // Reset
        GeoscapeMod.Settings.allowLandingOnCreatures = false;
    }

    [TestMethod]
    public void TriggerThrusterFleeReaction_ScattersPawnsInBlastRadius()
    {
        Map map = CreateTestMap(20);
        IntVec3 root = new(10, 0, 10);

        // North facing thruster exhaust default corridor is to the South (root + South, root + South * 2)
        IntVec3 blastCell = root + Rot4.North.Opposite.FacingCell;
        IntVec3 adjacentCell = blastCell + GenAdj.AdjacentCells[0];

        var pawnInBlast = (Pawn)RuntimeHelpers.GetUninitializedObject(typeof(Pawn));
        pawnInBlast.def = new ThingDef { defName = "Muffalo" };
        AddThingToCell(map, blastCell, pawnInBlast);

        var pawnAdjacent = (Pawn)RuntimeHelpers.GetUninitializedObject(typeof(Pawn));
        pawnAdjacent.def = new ThingDef { defName = "WildBoar" };
        AddThingToCell(map, adjacentCell, pawnAdjacent);

        var pawnFar = (Pawn)RuntimeHelpers.GetUninitializedObject(typeof(Pawn));
        pawnFar.def = new ThingDef { defName = "Deer" };
        AddThingToCell(map, new IntVec3(2, 0, 2), pawnFar);

        List<Pawn> scattered = GravshipFootprintValidator.TriggerThrusterFleeReaction(map, root, Rot4.North, null);

        Assert.IsTrue(scattered.Contains(pawnInBlast), "Pawn inside thruster blast corridor must flee.");
        Assert.IsTrue(scattered.Contains(pawnAdjacent), "Pawn adjacent to thruster blast corridor must flee.");
        Assert.IsFalse(scattered.Contains(pawnFar), "Pawn far from thruster blast corridor must not be affected.");
    }
}
