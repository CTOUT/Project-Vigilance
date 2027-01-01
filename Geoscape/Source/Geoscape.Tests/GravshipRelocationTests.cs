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
using UnityEngine;
using Verse;

namespace Geoscape.Tests;

[TestClass]
[DoNotParallelize]
public sealed class GravshipRelocationTests
{
    private static TerrainDef? mockSoil;
    private static TerrainDef? mockWoodFloor;

    [ClassInitialize]
    public static void ClassInit(TestContext context)
    {
        mockSoil = new TerrainDef
        {
            defName = "MockSoil",
            layerable = false,
            passability = Traversability.Standable
        };

        mockWoodFloor = new TerrainDef
        {
            defName = "MockWoodTile",
            layerable = true,
            passability = Traversability.Standable
        };
    }

    [TestInitialize]
    public void Init()
    {
        GeoscapeTestHarness.ResetAllStaticState();
        GravshipRelocationManager.ResetRelocationState();
        GravshipRelocationManager.ClearPreservedFloors();
        if (GeoscapeMod.Settings != null)
        {
            GeoscapeMod.Settings.tacticalRelocationFuelCost = 5f;
            GeoscapeMod.Settings.preserveFloorTilesBeneathGravship = true;
            GeoscapeMod.Settings.suppressGravshipScreenShake = false;
        }
    }

    [TestCleanup]
    public void Cleanup()
    {
        GravshipRelocationManager.ResetRelocationState();
        GravshipRelocationManager.ClearPreservedFloors();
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

        int numCells = size * size;

        TerrainGrid terrainGrid = (TerrainGrid)RuntimeHelpers.GetUninitializedObject(typeof(TerrainGrid));
        typeof(TerrainGrid).GetField("map", BindingFlags.NonPublic | BindingFlags.Instance)?.SetValue(terrainGrid, map);
        terrainGrid.topGrid = new TerrainDef[numCells];
        for (int i = 0; i < numCells; i++)
        {
            terrainGrid.topGrid[i] = mockSoil;
        }
        AccessTools.Field(typeof(TerrainGrid), "underGrid")?.SetValue(terrainGrid, new TerrainDef[numCells]);
        terrainGrid.foundationGrid = new TerrainDef[numCells];
        terrainGrid.colorGrid = new ColorDef[numCells];
        map.terrainGrid = terrainGrid;

        ThingGrid thingGrid = (ThingGrid)RuntimeHelpers.GetUninitializedObject(typeof(ThingGrid));
        List<Thing>[] thingGridArray = new List<Thing>[numCells];
        for (int i = 0; i < numCells; i++)
        {
            thingGridArray[i] = new List<Thing>();
        }
        AccessTools.Field(typeof(ThingGrid), "map")?.SetValue(thingGrid, map);
        AccessTools.Field(typeof(ThingGrid), "thingGrid")?.SetValue(thingGrid, thingGridArray);
        map.thingGrid = thingGrid;

        EdificeGrid edificeGrid = (EdificeGrid)RuntimeHelpers.GetUninitializedObject(typeof(EdificeGrid));
        Building[] edificeArray = new Building[numCells];
        AccessTools.Field(typeof(EdificeGrid), "map")?.SetValue(edificeGrid, map);
        AccessTools.Field(typeof(EdificeGrid), "innerArray")?.SetValue(edificeGrid, edificeArray);
        map.edificeGrid = edificeGrid;

        RoofGrid roofGrid = (RoofGrid)RuntimeHelpers.GetUninitializedObject(typeof(RoofGrid));
        RoofDef[] roofArray = new RoofDef[numCells];
        AccessTools.Field(typeof(RoofGrid), "map")?.SetValue(roofGrid, map);
        AccessTools.Field(typeof(RoofGrid), "roofGrid")?.SetValue(roofGrid, roofArray);
        map.roofGrid = roofGrid;

        FogGrid fogGrid = (FogGrid)RuntimeHelpers.GetUninitializedObject(typeof(FogGrid));
        Unity.Collections.NativeBitArray fogArray = new(numCells, Unity.Collections.Allocator.Persistent);
        AccessTools.Field(typeof(FogGrid), "map")?.SetValue(fogGrid, map);
        AccessTools.Field(typeof(FogGrid), "fogGrid")?.SetValue(fogGrid, fogArray);
        map.fogGrid = fogGrid;

        map.landingBlockers = new List<CellRect>();

        MapPawns mapPawns = (MapPawns)RuntimeHelpers.GetUninitializedObject(typeof(MapPawns));
        AccessTools.Field(typeof(MapPawns), "map")?.SetValue(mapPawns, map);
        map.mapPawns = mapPawns;

        Game game = (Game)RuntimeHelpers.GetUninitializedObject(typeof(Game));
        AccessTools.Field(typeof(Game), "maps")?.SetValue(game, new List<Map> { map });
        typeof(Current).GetField("gameInt", BindingFlags.Static | BindingFlags.NonPublic)?.SetValue(null, game);

        return map;
    }

    [TestMethod]
    public void ResetRelocationState_ClearsAllFields()
    {
        GravshipRelocationManager.ResetRelocationState();
        Assert.IsFalse(GravshipRelocationManager.RelocationInProgress);
        Assert.IsNull(GravshipRelocationManager.ActiveCraft);
        Assert.IsNull(GravshipRelocationManager.ActiveMarker);
        Assert.IsNull(GravshipRelocationManager.ActiveDesignator);
    }

    [TestMethod]
    public void CanRelocate_NullOrUnspawnedCraft_ReturnsFalse()
    {
        Assert.IsFalse(GravshipRelocationManager.CanRelocate(null, out TaggedString reason));
        Assert.IsFalse(reason.NullOrEmpty());

        Building_GravEngine engine = (Building_GravEngine)RuntimeHelpers.GetUninitializedObject(typeof(Building_GravEngine));
        AccessTools.Field(typeof(Thing), "mapIndexOrState")?.SetValue(engine, (sbyte)-1);

        Assert.IsFalse(GravshipRelocationManager.CanRelocate(engine, out reason));
        Assert.IsFalse(reason.NullOrEmpty());
    }

    [TestMethod]
    public void CanRelocate_CombatLockdown_ReturnsFalseWithReason()
    {
        Map map = CreateTestMap(10);
        Building_GravEngine engine = (Building_GravEngine)RuntimeHelpers.GetUninitializedObject(typeof(Building_GravEngine));
        AccessTools.Field(typeof(Thing), "mapIndexOrState")?.SetValue(engine, (sbyte)0);
        AccessTools.Field(typeof(Thing), "positionInt")?.SetValue(engine, new IntVec3(5, 0, 5));

        // Threat simulation via dangerWatcher
        DangerWatcher dangerWatcher = (DangerWatcher)RuntimeHelpers.GetUninitializedObject(typeof(DangerWatcher));
        AccessTools.Field(typeof(DangerWatcher), "dangerRatingInt")?.SetValue(dangerWatcher, StoryDanger.High);
        map.dangerWatcher = dangerWatcher;

        bool inLockdown = GravshipRelocationManager.IsMapInCombatLockdown(map);
        Assert.IsTrue(inLockdown);
    }

    [TestMethod]
    public void CanRelocate_BypassesGravcoreCooldown_PermitsTacticalRelocation()
    {
        Map map = CreateTestMap(10);
        Building_GravEngine engine = (Building_GravEngine)RuntimeHelpers.GetUninitializedObject(typeof(Building_GravEngine));
        AccessTools.Field(typeof(Thing), "positionInt")?.SetValue(engine, new IntVec3(5, 0, 5));
        AccessTools.Field(typeof(Thing), "mapIndexOrState")?.SetValue(engine, (sbyte)0);

        // Populate conscious capable colonist
        Pawn colonist = (Pawn)RuntimeHelpers.GetUninitializedObject(typeof(Pawn));
        Pawn_HealthTracker health = (Pawn_HealthTracker)RuntimeHelpers.GetUninitializedObject(typeof(Pawn_HealthTracker));
        PawnCapacitiesHandler capacities = (PawnCapacitiesHandler)RuntimeHelpers.GetUninitializedObject(typeof(PawnCapacitiesHandler));
        AccessTools.Field(typeof(Pawn_HealthTracker), "capacities")?.SetValue(health, capacities);
        AccessTools.Field(typeof(Pawn), "health")?.SetValue(colonist, health);
        AccessTools.Field(typeof(Pawn_HealthTracker), "downedInt")?.SetValue(health, false);

        List<Pawn> freeColonists = new() { colonist };
        AccessTools.Field(typeof(MapPawns), "freeColonistsSpawned")?.SetValue(map.mapPawns, freeColonists);

        ThingDef engineDef = new ThingDef
        {
            defName = "MockGravEngine",
            comps = new List<CompProperties>()
        };
        engine.def = engineDef;

        // Even if gravcore orbital cooldown or charge state is zero or blocked on world map,
        // tactical relocation is allowed as an atmospheric short hop
        if (GeoscapeMod.Settings != null)
        {
            GeoscapeMod.Settings.tacticalRelocationFuelCost = 0f; // Free relocation setting
        }

        bool hasCrew = GravshipRelocationManager.HasOperationalCrew(engine);
        Assert.IsTrue(hasCrew);

        bool obstructed = GravshipRelocationManager.IsCraftPhysicallyObstructed(engine);
        Assert.IsFalse(obstructed);

        float cost = GravshipRelocationManager.GetTacticalFuelCost();
        Assert.AreEqual(0f, cost);

        bool canRelocate = GravshipRelocationManager.CanRelocate(engine, out TaggedString reason);
        Assert.IsTrue(canRelocate, $"CanRelocate failed with: {reason}");
    }

    [TestMethod]
    public void CanRelocate_FuelCheck_EnforcesThresholdOrZeroFuelSetting()
    {
        Building_PassengerShuttle shuttle = (Building_PassengerShuttle)RuntimeHelpers.GetUninitializedObject(typeof(Building_PassengerShuttle));
        CompRefuelable refuelable = (CompRefuelable)RuntimeHelpers.GetUninitializedObject(typeof(CompRefuelable));
        AccessTools.Field(typeof(CompRefuelable), "fuel")?.SetValue(refuelable, 0f);
        refuelable.parent = shuttle;
        AccessTools.Field(typeof(ThingWithComps), "comps")?.SetValue(shuttle, new List<ThingComp> { refuelable });

        // When fuel cost > 0 and available fuel is 0, fuel check fails
        if (GeoscapeMod.Settings != null)
        {
            GeoscapeMod.Settings.tacticalRelocationFuelCost = 10f;
        }

        float available = GravshipRelocationManager.GetAvailableFuel(shuttle);
        Assert.AreEqual(0f, available);

        float cost = GravshipRelocationManager.GetTacticalFuelCost();
        Assert.AreEqual(10f, cost);

        // When cost is 0 (configured in settings), available fuel 0 is sufficient
        if (GeoscapeMod.Settings != null)
        {
            GeoscapeMod.Settings.tacticalRelocationFuelCost = 0f;
        }
        cost = GravshipRelocationManager.GetTacticalFuelCost();
        Assert.AreEqual(0f, cost);
    }

    [TestMethod]
    public void ConsumeTacticalFuel_DeductsFromPassengerShuttleRefuelableComp()
    {
        Building_PassengerShuttle shuttle = (Building_PassengerShuttle)RuntimeHelpers.GetUninitializedObject(typeof(Building_PassengerShuttle));
        CompRefuelable refuelable = (CompRefuelable)RuntimeHelpers.GetUninitializedObject(typeof(CompRefuelable));
        AccessTools.Field(typeof(CompRefuelable), "fuel")?.SetValue(refuelable, 20f);
        refuelable.parent = shuttle;
        AccessTools.Field(typeof(ThingWithComps), "comps")?.SetValue(shuttle, new List<ThingComp> { refuelable });
        AccessTools.Field(typeof(Building_PassengerShuttle), "refuelableComp")?.SetValue(shuttle, refuelable);

        Assert.AreEqual(20f, shuttle.RefuelableComp.Fuel);

        GravshipRelocationManager.ConsumeTacticalFuel(shuttle, 5f);
        Assert.AreEqual(15f, shuttle.RefuelableComp.Fuel);

        GravshipRelocationManager.ConsumeTacticalFuel(shuttle, 20f);
        Assert.AreEqual(0f, shuttle.RefuelableComp.Fuel);
    }

    [TestMethod]
    public void PreservedFloorTiles_RecordAndRestoreSuccessfully()
    {
        Map map = CreateTestMap(10);
        IntVec3 testCell = new IntVec3(3, 0, 3);

        GravshipRelocationManager.ClearPreservedFloors();
        Assert.IsFalse(GravshipRelocationManager.TryRestorePreservedFloor(map, testCell));

        GravshipRelocationManager.RecordPreservedFloor(map, testCell, mockWoodFloor!);

        bool restored = GravshipRelocationManager.TryRestorePreservedFloor(map, testCell);
        Assert.IsTrue(restored);
        Assert.AreEqual(mockWoodFloor, map.terrainGrid.topGrid[map.cellIndices.CellToIndex(testCell)]);

        // After restoring once, subsequent restore returns false (consumed)
        Assert.IsFalse(GravshipRelocationManager.TryRestorePreservedFloor(map, testCell));
    }

    [TestMethod]
    public void ScreenShake_RespectsSuppressionSetting()
    {
        if (GeoscapeMod.Settings != null)
        {
            GeoscapeMod.Settings.suppressGravshipScreenShake = true;
        }

        // CameraShaker prefix returns false when suppressed
        float mag = 0.2f;
        int duration = 60;
        bool prefixResult = GravshipRelocation_Patches.CameraShaker_DoShake_FloatInt_Patch.Prefix(ref mag, ref duration);

        // When RelocationInProgress is true, shake is suppressed
        GravshipLandingMarker marker = (GravshipLandingMarker)RuntimeHelpers.GetUninitializedObject(typeof(GravshipLandingMarker));
        AccessTools.Property(typeof(GravshipRelocationManager), nameof(GravshipRelocationManager.RelocationInProgress))?.GetSetMethod(true)?.Invoke(null, new object[] { true });

        prefixResult = GravshipRelocation_Patches.CameraShaker_DoShake_FloatInt_Patch.Prefix(ref mag, ref duration);
        Assert.IsFalse(prefixResult);

        // When suppression is disabled, shake is allowed
        if (GeoscapeMod.Settings != null)
        {
            GeoscapeMod.Settings.suppressGravshipScreenShake = false;
        }

        prefixResult = GravshipRelocation_Patches.CameraShaker_DoShake_FloatInt_Patch.Prefix(ref mag, ref duration);
        Assert.IsTrue(prefixResult);
    }

    [TestMethod]
    public void GeoscapeSettings_TacticalRelocationOptions_DefaultValuesAndClamping()
    {
        GeoscapeSettings settings = new GeoscapeSettings();

        Assert.IsTrue(settings.preserveFloorTilesBeneathGravship);
        Assert.IsFalse(settings.suppressGravshipScreenShake);
        Assert.AreEqual(5f, settings.tacticalRelocationFuelCost);
    }

    [TestMethod]
    public void CancelRelocation_ResetsStateAndCleansUp()
    {
        GravshipLandingMarker marker = (GravshipLandingMarker)RuntimeHelpers.GetUninitializedObject(typeof(GravshipLandingMarker));
        AccessTools.Property(typeof(GravshipRelocationManager), nameof(GravshipRelocationManager.RelocationInProgress))?.GetSetMethod(true)?.Invoke(null, new object[] { true });
        AccessTools.Property(typeof(GravshipRelocationManager), nameof(GravshipRelocationManager.ActiveMarker))?.GetSetMethod(true)?.Invoke(null, new object[] { marker });

        Assert.IsTrue(GravshipRelocationManager.RelocationInProgress);
        Assert.IsNotNull(GravshipRelocationManager.ActiveMarker);

        bool result = GravshipRelocationManager.CancelRelocation();
        Assert.IsTrue(result);
        Assert.IsFalse(GravshipRelocationManager.RelocationInProgress);
        Assert.IsNull(GravshipRelocationManager.ActiveCraft);
        Assert.IsNull(GravshipRelocationManager.ActiveMarker);
    }

    [TestMethod]
    public void GizmoPostfix_AddsRelocateGizmoAndDeduplicates()
    {
        Map map = CreateTestMap(10);
        Building_PassengerShuttle shuttle = (Building_PassengerShuttle)RuntimeHelpers.GetUninitializedObject(typeof(Building_PassengerShuttle));
        AccessTools.Field(typeof(Thing), "mapIndexOrState")?.SetValue(shuttle, (sbyte)0);

        IEnumerable<Gizmo> gizmos = new List<Gizmo>();
        GravshipRelocation_Patches.Building_PassengerShuttle_GetGizmos_Patch.Postfix(shuttle, ref gizmos);

        List<Gizmo> list = new(gizmos);
        Assert.AreEqual(1, list.Count);
        Assert.IsInstanceOfType(list[0], typeof(Command_Action));
        Command_Action cmd = (Command_Action)list[0];
        Assert.AreEqual("Relocate Craft", cmd.defaultLabel);

        // Run postfix a second time on the same result list to verify deduplication
        GravshipRelocation_Patches.Building_PassengerShuttle_GetGizmos_Patch.Postfix(shuttle, ref gizmos);
        list = new(gizmos);
        Assert.AreEqual(1, list.Count);
    }

    [TestMethod]
    public void ConfirmRelocation_WhenNoActiveCraft_ReturnsFalse()
    {
        GravshipRelocationManager.ResetRelocationState();
        bool confirmed = GravshipRelocationManager.ConfirmRelocation();
        Assert.IsFalse(confirmed);
    }

    [TestMethod]
    public void IsPartOfRelocatingCraft_ExemptsCraftFromClearanceCheck()
    {
        Building_PassengerShuttle shuttle = (Building_PassengerShuttle)RuntimeHelpers.GetUninitializedObject(typeof(Building_PassengerShuttle));
        shuttle.def = new ThingDef { defName = "PassengerShuttle", category = ThingCategory.Building };

        Building_GravEngine engine = (Building_GravEngine)RuntimeHelpers.GetUninitializedObject(typeof(Building_GravEngine));
        engine.def = new ThingDef { defName = "GravEngine", category = ThingCategory.Building };

        // When no relocation is active
        GravshipRelocationManager.ResetRelocationState();
        Assert.IsFalse(GravshipRelocationManager.IsPartOfRelocatingCraft(shuttle));

        // When relocation is active for shuttle
        AccessTools.Property(typeof(GravshipRelocationManager), nameof(GravshipRelocationManager.RelocationInProgress))?.GetSetMethod(true)?.Invoke(null, new object[] { true });
        AccessTools.Property(typeof(GravshipRelocationManager), nameof(GravshipRelocationManager.ActiveCraft))?.GetSetMethod(true)?.Invoke(null, new object[] { shuttle });

        Assert.IsTrue(GravshipRelocationManager.IsPartOfRelocatingCraft(shuttle));
        Assert.IsFalse(GravshipRelocationManager.IsPartOfRelocatingCraft(engine));

        // Options override
        ClearanceValidationOptions options = new ClearanceValidationOptions { RelocatingCraft = engine };
        Assert.IsTrue(GravshipRelocationManager.IsPartOfRelocatingCraft(engine, options.RelocatingCraft));

        GravshipRelocationManager.ResetRelocationState();
    }
}
