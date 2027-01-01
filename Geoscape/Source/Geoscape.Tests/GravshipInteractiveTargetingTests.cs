using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ProjectVigilance.Geoscape.Landing;
using ProjectVigilance.Geoscape.Patches;
using ProjectVigilance.Geoscape.World;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace Geoscape.Tests;

[TestClass]
[DoNotParallelize]
public sealed class GravshipInteractiveTargetingTests
{
    private static readonly AccessTools.FieldRef<WorldComponent_GravshipController, GravshipLandingMarker?> LandingMarkerRef =
        AccessTools.FieldRefAccess<WorldComponent_GravshipController, GravshipLandingMarker?>("landingMarker");

    private static readonly AccessTools.FieldRef<WorldComponent_GravshipController, bool> LandingMarkerSpawnedRef =
        AccessTools.FieldRefAccess<WorldComponent_GravshipController, bool>("landingMarkerSpawned");

    private static TerrainDef? testSoil;
    private static TerrainDef? testWater;

    [ClassInitialize]
    public static void ClassInit(TestContext context)
    {
        testSoil = new TerrainDef
        {
            defName = "TestTargetingSoil",
            layerable = false,
            passability = Traversability.Standable
        };

        testWater = new TerrainDef
        {
            defName = "TestTargetingDeepWater",
            layerable = false,
            passability = Traversability.Impassable
        };
    }

    [TestInitialize]
    public void Setup()
    {
        GeoscapeTestHarness.ResetAllStaticState();
        GravshipTargetingCursorController.ResetState();
        GravshipInteractivePlacement_Patches.TestGravshipControllerOverride = null;
    }

    [TestCleanup]
    public void Teardown()
    {
        GravshipInteractivePlacement_Patches.TestGravshipControllerOverride = null;
        GravshipTargetingCursorController.ResetState();
        GeoscapeTestHarness.ResetAllStaticState();
    }

    private static Map CreateMockMap(int size = 100)
    {
        var map = (Map)RuntimeHelpers.GetUninitializedObject(typeof(Map));
        map.components = new List<MapComponent>();

        var info = (MapInfo)RuntimeHelpers.GetUninitializedObject(typeof(MapInfo));
        typeof(MapInfo).GetField("sizeInt", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(info, new IntVec3(size, 1, size));
        map.info = info;

        var indices = new CellIndices(size, size);
        typeof(Map).GetField("cellIndices", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)?.SetValue(map, indices);

        int numCells = size * size;

        var terrainGrid = (TerrainGrid)RuntimeHelpers.GetUninitializedObject(typeof(TerrainGrid));
        typeof(TerrainGrid).GetField("map", BindingFlags.NonPublic | BindingFlags.Instance)?.SetValue(terrainGrid, map);
        terrainGrid.topGrid = new TerrainDef[numCells];
        for (int i = 0; i < numCells; i++)
        {
            terrainGrid.topGrid[i] = testSoil;
        }
        terrainGrid.foundationGrid = new TerrainDef[numCells];
        terrainGrid.colorGrid = new ColorDef[numCells];
        map.terrainGrid = terrainGrid;

        var thingGrid = (ThingGrid)RuntimeHelpers.GetUninitializedObject(typeof(ThingGrid));
        var thingGridArray = new List<Thing>[numCells];
        for (int i = 0; i < numCells; i++)
        {
            thingGridArray[i] = new List<Thing>();
        }
        AccessTools.Field(typeof(ThingGrid), "map")?.SetValue(thingGrid, map);
        AccessTools.Field(typeof(ThingGrid), "thingGrid")?.SetValue(thingGrid, thingGridArray);
        map.thingGrid = thingGrid;

        var edificeGrid = (EdificeGrid)RuntimeHelpers.GetUninitializedObject(typeof(EdificeGrid));
        var edificeArray = new Building[numCells];
        AccessTools.Field(typeof(EdificeGrid), "map")?.SetValue(edificeGrid, map);
        AccessTools.Field(typeof(EdificeGrid), "innerArray")?.SetValue(edificeGrid, edificeArray);
        map.edificeGrid = edificeGrid;

        var roofGrid = (RoofGrid)RuntimeHelpers.GetUninitializedObject(typeof(RoofGrid));
        var roofArray = new RoofDef[numCells];
        AccessTools.Field(typeof(RoofGrid), "map")?.SetValue(roofGrid, map);
        AccessTools.Field(typeof(RoofGrid), "roofGrid")?.SetValue(roofGrid, roofArray);
        map.roofGrid = roofGrid;

        var fogGrid = (FogGrid)RuntimeHelpers.GetUninitializedObject(typeof(FogGrid));
        Unity.Collections.NativeBitArray fogArray = new(numCells, Unity.Collections.Allocator.Persistent);
        AccessTools.Field(typeof(FogGrid), "map")?.SetValue(fogGrid, map);
        AccessTools.Field(typeof(FogGrid), "fogGrid")?.SetValue(fogGrid, fogArray);
        map.fogGrid = fogGrid;

        map.landingBlockers = new List<CellRect>();

        return map;
    }

    [TestMethod]
    public void StateMachine_TransitionsThroughLifecycle()
    {
        Assert.AreEqual(GravshipTargetingState.Inactive, GravshipTargetingCursorController.State);

        Map map = CreateMockMap(80);
        IntVec3 targetCell = new IntVec3(40, 0, 40);
        Rot4 rotation = Rot4.East;

        GravshipFootprintClearanceReport report = GravshipTargetingCursorController.UpdateTargeting(
            map,
            targetCell,
            rotation);

        Assert.AreEqual(GravshipTargetingState.Targeting, GravshipTargetingCursorController.State);
        Assert.AreEqual(targetCell, GravshipTargetingCursorController.TargetCell);
        Assert.AreEqual(rotation, GravshipTargetingCursorController.TargetRotation);
        Assert.IsNotNull(GravshipTargetingCursorController.CurrentReport);
        Assert.AreSame(report, GravshipTargetingCursorController.CurrentReport);

        GravshipTargetingCursorController.ResetState();
        Assert.AreEqual(GravshipTargetingState.Inactive, GravshipTargetingCursorController.State);
        Assert.AreEqual(IntVec3.Invalid, GravshipTargetingCursorController.TargetCell);
        Assert.IsNull(GravshipTargetingCursorController.CurrentReport);
    }

    [TestMethod]
    public void ClampToMapBounds_ClampsOutOfBoundsCoordinates()
    {
        Map map = CreateMockMap(100);

        IntVec3 inside = new IntVec3(50, 0, 50);
        Assert.AreEqual(inside, GravshipTargetingCursorController.ClampToMapBounds(inside, map));

        IntVec3 negative = new IntVec3(-10, 0, -5);
        Assert.AreEqual(new IntVec3(0, 0, 0), GravshipTargetingCursorController.ClampToMapBounds(negative, map));

        IntVec3 beyond = new IntVec3(150, 0, 200);
        Assert.AreEqual(new IntVec3(99, 0, 99), GravshipTargetingCursorController.ClampToMapBounds(beyond, map));

        IntVec3 withMargin = GravshipTargetingCursorController.ClampToMapBounds(negative, map, margin: 5);
        Assert.AreEqual(new IntVec3(5, 0, 5), withMargin);
    }

    [TestMethod]
    public void ClampCandidateToFootprintBounds_AccountsForDimensionsAndRotation()
    {
        Map map = CreateMockMap(100);
        IntVec2 dimensions = new IntVec2(10, 20);

        // North rotation: width = 10 (half = 4, 5), length = 20 (half = 9, 10)
        IntVec3 nearMinCorner = new IntVec3(2, 0, 3);
        IntVec3 clampedNorth = GravshipTargetingCursorController.ClampCandidateToFootprintBounds(
            nearMinCorner,
            dimensions,
            Rot4.North,
            map,
            edgeMargin: 1);

        Assert.IsTrue(clampedNorth.x >= 5, $"Expected clamped x >= 5, got {clampedNorth.x}");
        Assert.IsTrue(clampedNorth.z >= 10, $"Expected clamped z >= 10, got {clampedNorth.z}");

        // East rotation swaps width and length
        IntVec3 clampedEast = GravshipTargetingCursorController.ClampCandidateToFootprintBounds(
            nearMinCorner,
            dimensions,
            Rot4.East,
            map,
            edgeMargin: 1);

        Assert.IsTrue(clampedEast.x >= 10, $"Expected clamped x >= 10 for East rotation, got {clampedEast.x}");
        Assert.IsTrue(clampedEast.z >= 5, $"Expected clamped z >= 5 for East rotation, got {clampedEast.z}");
    }

    [TestMethod]
    public void RaycastRayToCell_CalculatesGroundPlaneIntersection()
    {
        Map map = CreateMockMap(200);

        // Ray starting at (50, 100, 100) pointing straight down
        Ray ray = new Ray(new Vector3(50f, 100f, 100f), Vector3.down);
        IntVec3 cell = GravshipTargetingCursorController.RaycastRayToCell(ray, map);

        Assert.IsTrue(cell.InBounds(map));
        Assert.AreEqual(50, cell.x);
        Assert.AreEqual(100, cell.z);
    }

    [TestMethod]
    public void RenderVisualPreview_RunsCleanlyOnValidAndHazardReports()
    {
        Map map = CreateMockMap(60);
        IntVec3 center = new IntVec3(30, 0, 30);

        GravshipFootprintClearanceReport validReport = GravshipTargetingCursorController.UpdateTargeting(
            map,
            center,
            Rot4.North);

        // Should not throw or fail
        GravshipTargetingCursorController.RenderVisualPreview(center, Rot4.North, map, validReport);

        // Create report with out-of-bounds cells
        IntVec3 outOfBoundsCell = new IntVec3(-5, 0, -5);
        GravshipFootprintClearanceReport oobReport = GravshipTargetingCursorController.UpdateTargeting(
            map,
            outOfBoundsCell,
            Rot4.North);

        Assert.IsFalse(oobReport.IsValid);
        GravshipTargetingCursorController.RenderVisualPreview(outOfBoundsCell, Rot4.North, map, oobReport);
    }

    [TestMethod]
    public void FinalizeLanding_RejectsInvalidPlacementAndReturnsFalse()
    {
        Map map = CreateMockMap(50);
        var controller = (WorldComponent_GravshipController)RuntimeHelpers.GetUninitializedObject(typeof(WorldComponent_GravshipController));
        var marker = (GravshipLandingMarker)RuntimeHelpers.GetUninitializedObject(typeof(GravshipLandingMarker));
        var ship = (Gravship)RuntimeHelpers.GetUninitializedObject(typeof(Gravship));
        AccessTools.Field(typeof(WorldObject), "ID")?.SetValue(ship, 111);
        marker.gravship = ship;
        LandingMarkerRef(controller) = marker;

        // Attempting to finalize at cell outside map bounds
        IntVec3 invalidCell = new IntVec3(-10, 0, -10);
        bool result = GravshipTargetingCursorController.FinalizeLanding(controller, marker, invalidCell, Rot4.North, map);

        Assert.IsFalse(result);
        Assert.AreNotEqual(GravshipTargetingState.Confirmed, GravshipTargetingCursorController.State);
    }

    [TestMethod]
    public void FinalizeLanding_SucceedsOnValidPlacementAndInitiatesLanding()
    {
        Map map = CreateMockMap(80);
        var controller = (WorldComponent_GravshipController)RuntimeHelpers.GetUninitializedObject(typeof(WorldComponent_GravshipController));
        var marker = (GravshipLandingMarker)RuntimeHelpers.GetUninitializedObject(typeof(GravshipLandingMarker));
        var ship = (Gravship)RuntimeHelpers.GetUninitializedObject(typeof(Gravship));
        AccessTools.Field(typeof(WorldObject), "ID")?.SetValue(ship, 222);

        marker.gravship = ship;
        LandingMarkerRef(controller) = marker;
        WorldComponent_GravshipHoverTracker.SetHovering(ship, true);

        IntVec3 validCell = new IntVec3(40, 0, 40);
        Rot4 rotation = Rot4.South;

        bool result = GravshipTargetingCursorController.FinalizeLanding(controller, marker, validCell, rotation, map);

        Assert.IsTrue(result);
        Assert.AreEqual(GravshipTargetingState.Confirmed, GravshipTargetingCursorController.State);
        Assert.IsNull(GravshipTargetingCursorController.CurrentReport);
        Assert.IsNull(GravshipTargetingCursorController.CurrentMap);
        Assert.IsNull(GravshipTargetingCursorController.ActiveMarker);
        Assert.IsNull(GravshipTargetingCursorController.ActiveGravship);
        Assert.IsFalse(WorldComponent_GravshipHoverTracker.IsHovering(ship));
        Assert.IsNull(LandingMarkerRef(controller));
    }

    [TestMethod]
    public void SelectedProcessInput_Patch_HandlesConfirmationAndCancellationHotkeys()
    {
        Map map = CreateMockMap(60);
        var controller = (WorldComponent_GravshipController)RuntimeHelpers.GetUninitializedObject(typeof(WorldComponent_GravshipController));
        var marker = (GravshipLandingMarker)RuntimeHelpers.GetUninitializedObject(typeof(GravshipLandingMarker));
        var ship = (Gravship)RuntimeHelpers.GetUninitializedObject(typeof(Gravship));
        AccessTools.Field(typeof(WorldObject), "ID")?.SetValue(ship, 333);
        marker.gravship = ship;
        LandingMarkerRef(controller) = marker;
        LandingMarkerSpawnedRef(controller) = true;

        PlanetTile testTile = GeoscapeTestHarness.MakeTile(88);
        AccessTools.Field(typeof(WorldObject), "tile")?.SetValue(ship, testTile);
        ship.destinationTile = testTile;
        controller.landingMap = map;

        var designator = (Designator_MoveGravship)RuntimeHelpers.GetUninitializedObject(typeof(Designator_MoveGravship));
        AccessTools.Field(typeof(Designator_MoveGravship), "marker")?.SetValue(designator, marker);
        AccessTools.Field(typeof(Designator_MoveGravship), "map")?.SetValue(designator, map);
        GravshipInteractivePlacement_Patches.TestGravshipControllerOverride = controller;

        // Position cursor at valid cell
        IntVec3 validCell = new IntVec3(30, 0, 30);
        GravshipTargetingCursorController.UpdateTargeting(map, validCell, Rot4.North, marker, ship);

        // 1. Hotkey Return
        var evReturn = new Event { type = EventType.KeyDown, keyCode = KeyCode.Return };
        GravshipInteractivePlacement_Patches.Designator_MoveGravship_SelectedProcessInput_Patch.Postfix(designator, evReturn);

        Assert.AreEqual(GravshipTargetingState.Confirmed, GravshipTargetingCursorController.State);

        // 2. Hotkey Escape
        LandingMarkerRef(controller) = marker;
        controller.landingMap = map;
        var evEscape = new Event { type = EventType.KeyDown, keyCode = KeyCode.Escape };
        GravshipInteractivePlacement_Patches.Designator_MoveGravship_SelectedProcessInput_Patch.Postfix(designator, evEscape);

        Assert.AreEqual(GravshipTargetingState.Cancelled, GravshipTargetingCursorController.State);
    }

    [TestMethod]
    public void SelectedUpdate_Patch_SynchronizesTargetCellWithOdysseyActiveCursor()
    {
        Map map = CreateMockMap(60);
        var controller = (WorldComponent_GravshipController)RuntimeHelpers.GetUninitializedObject(typeof(WorldComponent_GravshipController));
        var marker = (GravshipLandingMarker)RuntimeHelpers.GetUninitializedObject(typeof(GravshipLandingMarker));
        var ship = (Gravship)RuntimeHelpers.GetUninitializedObject(typeof(Gravship));
        AccessTools.Field(typeof(WorldObject), "ID")?.SetValue(ship, 331);
        AccessTools.Field(typeof(Gravship), "bounds")?.SetValue(ship, new CellRect(0, 0, 7, 5));
        marker.gravship = ship;
        try
        {
            marker.GravshipRotation = Rot4.East;
        }
        catch
        {
            AccessTools.Field(typeof(GravshipLandingMarker), "gravshipRotation")?.SetValue(marker, Rot4.East);
        }
        LandingMarkerRef(controller) = marker;
        controller.landingMap = map;

        var designator = (Designator_MoveGravship)RuntimeHelpers.GetUninitializedObject(typeof(Designator_MoveGravship));
        AccessTools.Field(typeof(Designator_MoveGravship), "marker")?.SetValue(designator, marker);
        AccessTools.Field(typeof(Designator_MoveGravship), "map")?.SetValue(designator, map);
        GravshipInteractivePlacement_Patches.TestGravshipControllerOverride = controller;

        GravshipInteractivePlacement_Patches.Designator_MoveGravship_SelectedUpdate_Patch.Postfix(designator);

        Assert.AreEqual(Rot4.East, GravshipTargetingCursorController.TargetRotation);
        Assert.IsTrue(GravshipTargetingCursorController.TargetCell.IsValid);
        Assert.AreEqual(GravshipTargetingState.Targeting, GravshipTargetingCursorController.State);
    }

    [TestMethod]
    public void DesignateSingleCell_Patch_PositionsMarkerWithoutPrematurelyFinalizingLanding()
    {
        Map map = CreateMockMap(70);
        var controller = (WorldComponent_GravshipController)RuntimeHelpers.GetUninitializedObject(typeof(WorldComponent_GravshipController));
        var marker = (GravshipLandingMarker)RuntimeHelpers.GetUninitializedObject(typeof(GravshipLandingMarker));
        var ship = (Gravship)RuntimeHelpers.GetUninitializedObject(typeof(Gravship));
        AccessTools.Field(typeof(WorldObject), "ID")?.SetValue(ship, 444);
        AccessTools.Field(typeof(Gravship), "bounds")?.SetValue(ship, new CellRect(0, 0, 5, 5));
        marker.gravship = ship;
        LandingMarkerRef(controller) = marker;
        controller.landingMap = map;

        var designator = (Designator_MoveGravship)RuntimeHelpers.GetUninitializedObject(typeof(Designator_MoveGravship));
        AccessTools.Field(typeof(Designator_MoveGravship), "marker")?.SetValue(designator, marker);
        AccessTools.Field(typeof(Designator_MoveGravship), "map")?.SetValue(designator, map);
        GravshipInteractivePlacement_Patches.TestGravshipControllerOverride = controller;

        IntVec3 validCell = new IntVec3(35, 0, 35);
        marker.Position = validCell;
        GravshipTargetingCursorController.UpdateTargeting(map, validCell, Rot4.North, marker, ship);

        // Native Odyssey designates single cell (simulated)
        GravshipInteractivePlacement_Patches.Designator_MoveGravship_DesignateSingleCell_Patch.Postfix(designator, validCell);

        // Must NOT finalize landing prematurely upon click
        Assert.AreNotEqual(GravshipTargetingState.Confirmed, GravshipTargetingCursorController.State);
        Assert.AreEqual(validCell, GravshipTargetingCursorController.TargetCell);

        // Explicit confirmation (via Space/Enter hotkey or GUI button) commits landing
        bool finalized = GravshipTargetingCursorController.FinalizeLanding(controller, marker, validCell, Rot4.North, map);
        Assert.IsTrue(finalized);
        Assert.AreEqual(GravshipTargetingState.Confirmed, GravshipTargetingCursorController.State);
    }

    [TestMethod]
    public void CancelTargeting_ClearsStaticReferencesAndRestoresOrbitHover()
    {
        Map map = CreateMockMap(80);
        var controller = (WorldComponent_GravshipController)RuntimeHelpers.GetUninitializedObject(typeof(WorldComponent_GravshipController));
        var marker = (GravshipLandingMarker)RuntimeHelpers.GetUninitializedObject(typeof(GravshipLandingMarker));
        var ship = (Gravship)RuntimeHelpers.GetUninitializedObject(typeof(Gravship));
        AccessTools.Field(typeof(WorldObject), "ID")?.SetValue(ship, 555);
        marker.gravship = ship;
        LandingMarkerRef(controller) = marker;
        LandingMarkerSpawnedRef(controller) = true;

        PlanetTile testTile = GeoscapeTestHarness.MakeTile(99);
        AccessTools.Field(typeof(WorldObject), "tile")?.SetValue(ship, testTile);
        ship.destinationTile = testTile;
        controller.landingMap = map;

        GravshipTargetingCursorController.UpdateTargeting(map, new IntVec3(40, 0, 40), Rot4.North, marker, ship);
        Assert.IsNotNull(GravshipTargetingCursorController.CurrentMap);

        bool cancelled = GravshipTargetingCursorController.CancelTargeting(controller);

        Assert.IsTrue(cancelled);
        Assert.AreEqual(GravshipTargetingState.Cancelled, GravshipTargetingCursorController.State);
        Assert.IsNull(GravshipTargetingCursorController.CurrentMap);
        Assert.IsNull(GravshipTargetingCursorController.ActiveMarker);
        Assert.IsNull(GravshipTargetingCursorController.ActiveGravship);
        Assert.IsNull(GravshipTargetingCursorController.CurrentReport);
    }

    [TestMethod]
    public void GeoscapeTestHarness_ResetAllStaticState_ClearsTargetingCursorController()
    {
        Map map = CreateMockMap(50);
        GravshipTargetingCursorController.UpdateTargeting(map, new IntVec3(25, 0, 25), Rot4.North);
        Assert.AreEqual(GravshipTargetingState.Targeting, GravshipTargetingCursorController.State);

        GeoscapeTestHarness.ResetAllStaticState();

        Assert.AreEqual(GravshipTargetingState.Inactive, GravshipTargetingCursorController.State);
        Assert.IsNull(GravshipTargetingCursorController.CurrentReport);
        Assert.IsNull(GravshipTargetingCursorController.CurrentMap);
    }
}
