using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ProjectVigilance.Geoscape;
using ProjectVigilance.Geoscape.Patches;
using RimWorld;
using Verse;

namespace Geoscape.Tests;

[TestClass]
[DoNotParallelize]
public sealed class GravshipFloorPreservationTests
{
    private static TerrainDef? mockSoil;
    private static TerrainDef? mockConcrete;
    private static TerrainDef? mockWoodFloor;
    private static TerrainDef? mockSubstructure;
    private static ColorDef? mockColor;

    [ClassInitialize]
    public static void ClassInit(TestContext context)
    {
        mockSoil = new TerrainDef
        {
            defName = "MockSoil",
            layerable = false,
            passability = Traversability.Standable
        };
        typeof(TerrainDef).GetField("Removable", BindingFlags.Public | BindingFlags.Instance)?.SetValue(mockSoil, false);

        mockConcrete = new TerrainDef
        {
            defName = "MockConcrete",
            layerable = true,
            passability = Traversability.Standable
        };
        typeof(TerrainDef).GetField("Removable", BindingFlags.Public | BindingFlags.Instance)?.SetValue(mockConcrete, true);

        mockWoodFloor = new TerrainDef
        {
            defName = "MockWoodFloor",
            layerable = true,
            passability = Traversability.Standable
        };
        typeof(TerrainDef).GetField("Removable", BindingFlags.Public | BindingFlags.Instance)?.SetValue(mockWoodFloor, true);

        mockSubstructure = new TerrainDef
        {
            defName = "MockSubstructure",
            isFoundation = true,
            layerable = false,
            passability = Traversability.Standable
        };
        typeof(TerrainDef).GetField("Removable", BindingFlags.Public | BindingFlags.Instance)?.SetValue(mockSubstructure, false);

        mockColor = new ColorDef
        {
            defName = "MockBlue"
        };
    }

    [TestInitialize]
    public void Init()
    {
        GeoscapeTestHarness.ResetAllStaticState();
        if (GeoscapeMod.Settings != null)
        {
            GeoscapeMod.Settings.preserveFloorsUnderGravship = true;
        }
    }

    [TestCleanup]
    public void Cleanup()
    {
        GeoscapeTestHarness.ResetAllStaticState();
    }

    private static Map CreateTestMap(int size = 10)
    {
        Map map = (Map)RuntimeHelpers.GetUninitializedObject(typeof(Map));
        map.components = new List<MapComponent>();

        var info = (MapInfo)RuntimeHelpers.GetUninitializedObject(typeof(MapInfo));
        typeof(MapInfo).GetField("sizeInt", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(info, new IntVec3(size, 1, size));
        map.info = info;

        var indices = new CellIndices(size, size);
        typeof(Map).GetField("cellIndices", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)?.SetValue(map, indices);

        TerrainGrid terrainGrid = (TerrainGrid)RuntimeHelpers.GetUninitializedObject(typeof(TerrainGrid));
        int numCells = size * size;
        typeof(TerrainGrid).GetField("map", BindingFlags.NonPublic | BindingFlags.Instance)?.SetValue(terrainGrid, map);
        terrainGrid.topGrid = new TerrainDef[numCells];
        terrainGrid.foundationGrid = new TerrainDef[numCells];
        terrainGrid.colorGrid = new ColorDef[numCells];

        AccessTools.Field(typeof(TerrainGrid), "underGrid")?.SetValue(terrainGrid, new TerrainDef[numCells]);
        AccessTools.Field(typeof(TerrainGrid), "tempGrid")?.SetValue(terrainGrid, new TerrainDef[numCells]);
        AccessTools.Field(typeof(TerrainGrid), "waterCells")?.SetValue(terrainGrid, new HashSet<IntVec3>());

        map.terrainGrid = terrainGrid;
        return map;
    }

    private static void SetCellTerrain(Map map, IntVec3 cell, TerrainDef top, TerrainDef? under = null, ColorDef? color = null, TerrainDef? foundation = null)
    {
        int ind = map.cellIndices.CellToIndex(cell);
        map.terrainGrid.topGrid[ind] = top;
        if (color != null)
        {
            map.terrainGrid.colorGrid[ind] = color;
        }

        TerrainDef[]? underGrid = (TerrainDef[]?)AccessTools.Field(typeof(TerrainGrid), "underGrid")?.GetValue(map.terrainGrid);
        if (underGrid != null && under != null)
        {
            underGrid[ind] = under;
        }

        if (foundation != null)
        {
            map.terrainGrid.foundationGrid[ind] = foundation;
        }
    }

    [TestMethod]
    public void Settings_PreserveFloorsUnderGravship_DefaultsToTrue()
    {
        var settings = new GeoscapeSettings();
        Assert.IsTrue(settings.preserveFloorsUnderGravship);
    }

    [TestMethod]
    public void PreservedFloorRecord_Constructor_AssignsProperties()
    {
        var record = new PreservedFloorRecord(mockConcrete, mockColor, mockSoil);
        Assert.AreEqual(mockConcrete, record.FloorDef);
        Assert.AreEqual(mockColor, record.ColorDef);
        Assert.AreEqual(mockSoil, record.UnderTerrainDef);
    }

    [TestMethod]
    public void IsConstructedFloor_ReturnsFalseForNaturalTerrainOrNull()
    {
        Map map = CreateTestMap();
        IntVec3 cell = new(2, 0, 2);

        Assert.IsFalse(GravshipFloorPreservationUtility.IsConstructedFloor(null, cell));
        Assert.IsFalse(GravshipFloorPreservationUtility.IsConstructedFloor(map, new IntVec3(-1, 0, -1)));

        // Raw soil with no underGrid
        SetCellTerrain(map, cell, mockSoil!);
        Assert.IsFalse(GravshipFloorPreservationUtility.IsConstructedFloor(map, cell));
    }

    [TestMethod]
    public void IsConstructedFloor_ReturnsTrueForConstructedFloorWithUnderGrid()
    {
        Map map = CreateTestMap();
        IntVec3 cell = new(3, 0, 3);

        // Concrete over Soil with layerable true
        SetCellTerrain(map, cell, mockConcrete!, mockSoil!);

        Assert.IsTrue(map.terrainGrid.CanRemoveTopLayerAt(cell));
        Assert.IsTrue(GravshipFloorPreservationUtility.IsConstructedFloor(map, cell));
    }

    [TestMethod]
    public void IsConstructedFloor_ReturnsFalseForSubstructure()
    {
        Map map = CreateTestMap();
        IntVec3 cell = new(3, 0, 3);

        SetCellTerrain(map, cell, mockSoil!, foundation: mockSubstructure!);

        Assert.IsFalse(GravshipFloorPreservationUtility.IsConstructedFloor(map, cell));
    }

    [TestMethod]
    public void MapComponent_RecordAndRestore_PreservesConstructedFloorState()
    {
        Map map = CreateTestMap();
        MapComponent_GravshipFloorPreserver preserver = MapComponent_GravshipFloorPreserver.GetOrCreate(map);

        IntVec3 cell = new(4, 0, 4);
        SetCellTerrain(map, cell, mockConcrete!, mockSoil!, mockColor!);

        Assert.IsTrue(GravshipFloorPreservationUtility.IsConstructedFloor(map, cell));

        // Record floor
        preserver.RecordFloor(
            cell,
            map.terrainGrid.TopTerrainAt(cell),
            map.terrainGrid.ColorAt(cell),
            map.terrainGrid.UnderTerrainAt(cell));

        Assert.AreEqual(1, preserver.PreservedCount);
        Assert.IsTrue(preserver.HasPreservedFloor(cell));

        // Simulate landing wiping floor to substructure over soil
        SetCellTerrain(map, cell, mockSoil!, foundation: mockSubstructure!);

        Assert.AreEqual(mockSoil, map.terrainGrid.TopTerrainAt(cell));
        Assert.AreEqual(mockSubstructure, map.terrainGrid.FoundationAt(cell));

        // Simulate takeoff wiping substructure
        int index = map.cellIndices.CellToIndex(cell);
        map.terrainGrid.topGrid[index] = mockSoil!;
        map.terrainGrid.foundationGrid[index] = null;
        map.terrainGrid.colorGrid[index] = null;

        // Now restore floor
        bool restored = preserver.TryRestoreFloor(cell);
        Assert.IsTrue(restored);
        Assert.AreEqual(0, preserver.PreservedCount);

        // Verify tile is restored to Concrete over Soil with Color
        Assert.AreEqual(mockConcrete, map.terrainGrid.TopTerrainAt(cell));
        Assert.AreEqual(mockSoil, map.terrainGrid.UnderTerrainAt(cell));
        Assert.AreEqual(mockColor, map.terrainGrid.ColorAt(cell));
        Assert.IsNull(map.terrainGrid.FoundationAt(cell));
    }

    [TestMethod]
    public void MapComponent_RecordFloor_IsIdempotentForSameCell()
    {
        Map map = CreateTestMap();
        MapComponent_GravshipFloorPreserver preserver = MapComponent_GravshipFloorPreserver.GetOrCreate(map);

        IntVec3 cell = new(1, 0, 1);
        preserver.RecordFloor(cell, mockConcrete, mockColor, mockSoil);
        preserver.RecordFloor(cell, mockWoodFloor, null, mockSoil);

        Assert.AreEqual(1, preserver.PreservedCount);
        Assert.IsTrue(preserver.TryGetPreservedFloor(cell, out PreservedFloorRecord? record));
        Assert.IsNotNull(record);
        Assert.AreEqual(mockConcrete, record.FloorDef);
        Assert.AreEqual(mockColor, record.ColorDef);
    }

    [TestMethod]
    public void MapComponent_RestoreFloors_RestoresBatchOfCells()
    {
        Map map = CreateTestMap();
        MapComponent_GravshipFloorPreserver preserver = MapComponent_GravshipFloorPreserver.GetOrCreate(map);

        var cells = new List<IntVec3>
        {
            new(2, 0, 2),
            new(2, 0, 3),
            new(3, 0, 2),
            new(3, 0, 3)
        };

        foreach (IntVec3 cell in cells)
        {
            SetCellTerrain(map, cell, mockWoodFloor!, mockSoil!);
            preserver.RecordFloor(cell, mockWoodFloor, null, mockSoil);

            // Simulate landing and takeoff terrain removal
            int index = map.cellIndices.CellToIndex(cell);
            map.terrainGrid.topGrid[index] = mockSoil!;
            map.terrainGrid.foundationGrid[index] = null;
        }

        Assert.AreEqual(4, preserver.PreservedCount);

        int restoredCount = preserver.RestoreFloors(cells);
        Assert.AreEqual(4, restoredCount);
        Assert.AreEqual(0, preserver.PreservedCount);

        foreach (IntVec3 cell in cells)
        {
            Assert.AreEqual(mockWoodFloor, map.terrainGrid.TopTerrainAt(cell));
            Assert.AreEqual(mockSoil, map.terrainGrid.UnderTerrainAt(cell));
        }
    }

    [TestMethod]
    public void SpawnTerrainPatch_OnlyRecordsRemovableConstructedFloors()
    {
        Map map = CreateTestMap();
        IntVec3 floorCell = new(1, 0, 1);
        IntVec3 soilCell = new(2, 0, 2);

        SetCellTerrain(map, floorCell, mockConcrete!, mockSoil!);
        SetCellTerrain(map, soilCell, mockSoil!);

        var foundations = new Dictionary<IntVec3, TerrainDef>
        {
            { floorCell, mockSubstructure! },
            { soilCell, mockSubstructure! }
        };

        // Simulate landing recording
        GravshipPlacementUtility_SpawnTerrain_Patch.RecordFloorsForLanding(map, IntVec3.Zero, foundations);

        MapComponent_GravshipFloorPreserver preserver = MapComponent_GravshipFloorPreserver.GetOrCreate(map);

        // Only the constructed floor tile should be recorded; natural soil is ignored
        Assert.IsTrue(preserver.HasPreservedFloor(floorCell));
        Assert.IsFalse(preserver.HasPreservedFloor(soilCell));
        Assert.AreEqual(1, preserver.PreservedCount);
    }

    [TestMethod]
    [DataRow(true, true, true)]
    [DataRow(true, false, false)]
    [DataRow(false, true, false)]
    [DataRow(false, false, false)]
    public void SpawnTerrainPatch_PolicyGate_RespectsSettingsAndModState(bool odysseyActive, bool settingEnabled, bool expected)
    {
        bool actual = GravshipPlacementUtility_SpawnTerrain_Patch.ShouldPreserveFloors(odysseyActive, settingEnabled);
        Assert.AreEqual(expected, actual);
    }
}
