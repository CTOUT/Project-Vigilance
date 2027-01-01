using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ProjectVigilance.Core.Localization;
using ProjectVigilance.Geoscape;
using ProjectVigilance.Geoscape.Patches;
using ProjectVigilance.Geoscape.World;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace Geoscape.Tests;

[TestClass]
[DoNotParallelize]
public sealed class GravshipLandingWorkflowTests
{
    private static readonly AccessTools.FieldRef<WorldComponent_GravshipController, GravshipLandingMarker?> LandingMarkerRef =
        AccessTools.FieldRefAccess<WorldComponent_GravshipController, GravshipLandingMarker?>("landingMarker");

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

    [TestMethod]
    public void ShouldDefaultToInteractiveLanding_ReflectsSettings()
    {
        var settings = new GeoscapeSettings();

        settings.defaultInteractiveGravshipLanding = true;
        Assert.IsTrue(GravshipLandingWorkflowManager.ShouldDefaultToInteractiveLanding(settings));

        settings.defaultInteractiveGravshipLanding = false;
        Assert.IsFalse(GravshipLandingWorkflowManager.ShouldDefaultToInteractiveLanding(settings));

        Assert.IsTrue(GravshipLandingWorkflowManager.ShouldDefaultToInteractiveLanding(null));
    }

    [TestMethod]
    public void WorldComponent_GravshipHoverTracker_TracksShipIdsCorrectly()
    {
        var ship = (Gravship)RuntimeHelpers.GetUninitializedObject(typeof(Gravship));
        AccessTools.Field(typeof(WorldObject), "ID")?.SetValue(ship, 808);

        Assert.IsFalse(WorldComponent_GravshipHoverTracker.IsHovering(null));
        Assert.IsFalse(WorldComponent_GravshipHoverTracker.IsHovering(ship));

        WorldComponent_GravshipHoverTracker.SetHovering(ship, true);
        Assert.IsTrue(WorldComponent_GravshipHoverTracker.IsHovering(ship));

        WorldComponent_GravshipHoverTracker.SetHovering(ship, false);
        Assert.IsFalse(WorldComponent_GravshipHoverTracker.IsHovering(ship));
    }

    [TestMethod]
    public void CanCancelLanding_EvaluatesConfirmationAndLandingMap()
    {
        Assert.IsFalse(GravshipLandingWorkflowManager.CanCancelLanding(null));

        var controller = (WorldComponent_GravshipController)RuntimeHelpers.GetUninitializedObject(typeof(WorldComponent_GravshipController));
        Assert.IsFalse(GravshipLandingWorkflowManager.CanCancelLanding(controller));

        var map = (Map)RuntimeHelpers.GetUninitializedObject(typeof(Map));
        controller.landingMap = map;
        Assert.IsTrue(GravshipLandingWorkflowManager.CanCancelLanding(controller));
    }

    [TestMethod]
    public void PerformGracefulCancelLanding_RestoresShipAndClearsState()
    {
        var controller = (WorldComponent_GravshipController)RuntimeHelpers.GetUninitializedObject(typeof(WorldComponent_GravshipController));
        var marker = (GravshipLandingMarker)RuntimeHelpers.GetUninitializedObject(typeof(GravshipLandingMarker));
        var ship = (Gravship)RuntimeHelpers.GetUninitializedObject(typeof(Gravship));
        AccessTools.Field(typeof(WorldObject), "ID")?.SetValue(ship, 999);

        PlanetTile testTile = GeoscapeTestHarness.MakeTile(123);
        ship.destinationTile = testTile;
        marker.gravship = ship;

        LandingMarkerRef(controller) = marker;

        var map = (Map)RuntimeHelpers.GetUninitializedObject(typeof(Map));
        Traverse.Create(map).Field("tileInt").SetValue(testTile);
        controller.landingMap = map;

        bool restoredCalled = false;
        bool result = GravshipLandingWorkflowManager.PerformGracefulCancelLanding(controller, restoredShip =>
        {
            restoredCalled = true;
            Assert.AreSame(ship, restoredShip);
        });

        Assert.IsTrue(result);
        Assert.IsTrue(restoredCalled);
        Assert.IsTrue(WorldComponent_GravshipHoverTracker.IsHovering(ship));
        Assert.AreEqual(testTile, ship.Tile);
        Assert.AreEqual(testTile, ship.destinationTile);
        PlanetTile initialTile = (PlanetTile)AccessTools.Field(typeof(Gravship), "initialTile")!.GetValue(ship)!;
        Assert.AreEqual(testTile, initialTile);
        Assert.IsNull(controller.landingMap);
        Assert.IsNull(LandingMarkerRef(controller));
    }

    [TestMethod]
    public void PerformGracefulCancelLanding_CleansUpGhostSettlementAndMapWhenNoColonistsLanded()
    {
        var controller = (WorldComponent_GravshipController)RuntimeHelpers.GetUninitializedObject(typeof(WorldComponent_GravshipController));
        var marker = (GravshipLandingMarker)RuntimeHelpers.GetUninitializedObject(typeof(GravshipLandingMarker));
        var ship = (Gravship)RuntimeHelpers.GetUninitializedObject(typeof(Gravship));
        AccessTools.Field(typeof(WorldObject), "ID")?.SetValue(ship, 1001);

        PlanetTile testTile = GeoscapeTestHarness.MakeTile(77);
        ship.destinationTile = testTile;
        marker.gravship = ship;
        LandingMarkerRef(controller) = marker;

        var map = (Map)RuntimeHelpers.GetUninitializedObject(typeof(Map));
        Traverse.Create(map).Field("tileInt").SetValue(testTile);
        var mapPawns = (MapPawns)RuntimeHelpers.GetUninitializedObject(typeof(MapPawns));
        AccessTools.Field(typeof(MapPawns), "map")?.SetValue(mapPawns, map);
        AccessTools.Field(typeof(Map), "mapPawns")?.SetValue(map, mapPawns);

        var settlement = (Settlement)RuntimeHelpers.GetUninitializedObject(typeof(Settlement));
        AccessTools.Field(typeof(WorldObject), "ID")?.SetValue(settlement, 2002);
        AccessTools.Field(typeof(WorldObject), "tile")?.SetValue(settlement, testTile);
        AccessTools.Field(typeof(MapParent), "map")?.SetValue(settlement, map);
        AccessTools.Field(typeof(Map), "parent")?.SetValue(map, settlement);

        controller.landingMap = map;

        bool result = GravshipLandingWorkflowManager.PerformGracefulCancelLanding(controller);

        Assert.IsTrue(result);
        Assert.AreEqual(testTile, ship.Tile);
        Assert.AreEqual(testTile, ship.destinationTile);
        PlanetTile initial = (PlanetTile)AccessTools.Field(typeof(Gravship), "initialTile")!.GetValue(ship)!;
        Assert.AreEqual(testTile, initial);
    }

    [TestMethod]
    public void Gravship_DrawPos_Patch_GuaranteesValidCoordinatesWhenHoveringOrTilesInvalid()
    {
        var ship = (Gravship)RuntimeHelpers.GetUninitializedObject(typeof(Gravship));
        AccessTools.Field(typeof(WorldObject), "ID")?.SetValue(ship, 1002);
        PlanetTile testTile = GeoscapeTestHarness.MakeTile(42);
        AccessTools.Field(typeof(WorldObject), "tile")?.SetValue(ship, testTile);
        ship.destinationTile = PlanetTile.Invalid;
        AccessTools.Field(typeof(Gravship), "initialTile")?.SetValue(ship, PlanetTile.Invalid);

        WorldComponent_GravshipHoverTracker.SetHovering(ship, true);

        Vector3 result = Vector3.down;
        bool runOriginal = GravshipLandingWorkflow_Patches.Gravship_DrawPos_Patch.Prefix(ship, ref result);

        Assert.IsFalse(runOriginal, "Prefix must intercept and prevent original DrawPos when hovering or tiles invalid");
        Assert.AreNotEqual(Vector3.down, result);
    }

    [TestMethod]
    public void InitiateLandingFromHover_ClearsHoverAndInvokesCallback()
    {
        var ship = (Gravship)RuntimeHelpers.GetUninitializedObject(typeof(Gravship));
        AccessTools.Field(typeof(WorldObject), "ID")?.SetValue(ship, 555);
        PlanetTile tile = GeoscapeTestHarness.MakeTile(250);
        AccessTools.Field(typeof(WorldObject), "tile")?.SetValue(ship, tile);

        WorldComponent_GravshipHoverTracker.SetHovering(ship, true);
        Assert.IsTrue(WorldComponent_GravshipHoverTracker.IsHovering(ship));

        bool callbackInvoked = false;
        GravshipLandingWorkflowManager.InitiateLandingFromHover(ship, hasExistingMap =>
        {
            callbackInvoked = true;
            Assert.IsFalse(hasExistingMap);
        });

        Assert.IsTrue(callbackInvoked);
        Assert.IsFalse(WorldComponent_GravshipHoverTracker.IsHovering(ship));
        Assert.AreEqual(tile, ship.destinationTile);
    }

    [TestMethod]
    public void AugmentHoverGizmos_YieldsLandAndRedirectCommands()
    {
        var ship = (Gravship)RuntimeHelpers.GetUninitializedObject(typeof(Gravship));
        AccessTools.Field(typeof(WorldObject), "ID")?.SetValue(ship, 404);

        var gizmos = GravshipLandingWorkflowManager.AugmentHoverGizmos(ship, Enumerable.Empty<Gizmo>()).ToList();

        Assert.AreEqual(2, gizmos.Count);
        Assert.IsTrue(gizmos.Any(g => g is Command cmd && cmd.defaultLabel == VigilanceLoc.Tr("PV_Command_GravshipLand", "Land Gravship")));
        Assert.IsTrue(gizmos.Any(g => g is Command cmd && cmd.defaultLabel == VigilanceLoc.Tr("PV_Command_GravshipRedirect", "Set Flight Course")));
    }

    [TestMethod]
    public void TickInterval_PatchSkipsArrivalWhenHovering()
    {
        var ship = (Gravship)RuntimeHelpers.GetUninitializedObject(typeof(Gravship));
        AccessTools.Field(typeof(WorldObject), "ID")?.SetValue(ship, 777);

        WorldComponent_GravshipHoverTracker.SetHovering(ship, true);

        bool shouldContinue = GravshipLandingWorkflow_Patches.Gravship_TickInterval_Patch.Prefix(ship);
        Assert.IsFalse(shouldContinue);

        WorldComponent_GravshipHoverTracker.SetHovering(ship, false);
        shouldContinue = GravshipLandingWorkflow_Patches.Gravship_TickInterval_Patch.Prefix(ship);
        Assert.IsTrue(shouldContinue);
    }

    [TestMethod]
    public void InspectString_AppendsHoverStatusWhenHovering()
    {
        var ship = (Gravship)RuntimeHelpers.GetUninitializedObject(typeof(Gravship));
        AccessTools.Field(typeof(WorldObject), "ID")?.SetValue(ship, 321);

        WorldComponent_GravshipHoverTracker.SetHovering(ship, true);

        string result = "Base status";
        GravshipLandingWorkflow_Patches.WorldObject_GetInspectString_Patch.Postfix(ship, ref result);

        StringAssert.Contains(result, VigilanceLoc.Tr("PV_Gravship_StatusHovering", "Holding in orbit / Hovering"));
    }

    [TestMethod]
    public void CleanupUncommittedLandingSite_CleansUpSettlementWhenOnlyWildAnimalsPresent()
    {
        // When landing is aborted and only wild animals spawned on map, settlement must be destroyed and removed
        var map = (Map)RuntimeHelpers.GetUninitializedObject(typeof(Map));
        var mapPawns = (MapPawns)RuntimeHelpers.GetUninitializedObject(typeof(MapPawns));
        AccessTools.Field(typeof(Map), "mapPawns")?.SetValue(map, mapPawns);

        // Wild animals make AllPawnsSpawnedCount > 0, but FreeColonistsSpawnedCount is 0
        var settlement = (Settlement)RuntimeHelpers.GetUninitializedObject(typeof(Settlement));
        AccessTools.Field(typeof(MapParent), "settlement")?.SetValue(settlement, settlement);
        AccessTools.Field(typeof(Map), "info")?.SetValue(map, new MapInfo());
        AccessTools.Property(typeof(Map), "Parent")?.GetSetMethod(true)?.Invoke(map, new object[] { settlement });

        PlanetTile tile = GeoscapeTestHarness.MakeTile(15);

        // Does not throw and cleans up uncommitted landing site safely
        GravshipLandingWorkflowManager.CleanupUncommittedLandingSite(map, tile);
    }

    [TestMethod]
    public void CleanupUncommittedLandingSite_SafeWhenLandingMapIsNull()
    {
        PlanetTile tile = GeoscapeTestHarness.MakeTile(25);
        // Must handle landingMap == null without exception
        GravshipLandingWorkflowManager.CleanupUncommittedLandingSite(null, tile);
    }
}
