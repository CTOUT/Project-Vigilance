using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using ProjectVigilance.Core.Localization;
using ProjectVigilance.Geoscape.Landing;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace ProjectVigilance.Geoscape.World;

/// <summary>
/// Domain manager coordinating gravship landing workflows: interactive placement defaults,
/// graceful cancellation to orbit/hover, and re-entry or flight course redirection.
/// </summary>
public static class GravshipLandingWorkflowManager
{
    private static readonly AccessTools.FieldRef<WorldComponent_GravshipController, GravshipLandingMarker?> LandingMarkerRef =
        AccessTools.FieldRefAccess<WorldComponent_GravshipController, GravshipLandingMarker?>("landingMarker");

    private static readonly AccessTools.FieldRef<WorldComponent_GravshipController, Designator_MoveGravship?> MoveDesignatorRef =
        AccessTools.FieldRefAccess<WorldComponent_GravshipController, Designator_MoveGravship?>("moveDesignator");

    private static readonly AccessTools.FieldRef<Gravship, float> TraveledPctRef =
        AccessTools.FieldRefAccess<Gravship, float>("traveledPct");

    private static readonly AccessTools.FieldRef<Gravship, PlanetTile> InitialTileRef =
        AccessTools.FieldRefAccess<Gravship, PlanetTile>("initialTile");

    public static bool ShouldDefaultToInteractiveLanding(GeoscapeSettings? settings = null)
    {
        return (settings ?? GeoscapeMod.Settings)?.defaultInteractiveGravshipLanding != false;
    }

    public static bool CanCancelLanding(WorldComponent_GravshipController? controller)
    {
        if (controller == null)
        {
            return false;
        }

        return controller.LandingAreaConfirmationInProgress || controller.landingMap != null;
    }

    public static Gravship? GetGravshipFromController(WorldComponent_GravshipController? controller)
    {
        if (controller == null)
        {
            return null;
        }

        GravshipLandingMarker? marker = LandingMarkerRef(controller);
        if (marker?.gravship != null)
        {
            return marker.gravship;
        }

        return Current.Game?.Gravship ?? Find.WorldObjects?.AllWorldObjects.OfType<Gravship>().FirstOrDefault();
    }

    public static bool PerformGracefulCancelLanding(
        WorldComponent_GravshipController? controller,
        Action<Gravship>? onShipRestored = null)
    {
        if (controller == null)
        {
            return false;
        }

        Gravship? gravship = GetGravshipFromController(controller);
        GravshipLandingMarker? marker = LandingMarkerRef(controller);

        if (marker != null)
        {
            if (marker.Spawned)
            {
                marker.Destroy();
            }

            LandingMarkerRef(controller) = null;
        }

        try
        {
            if (Find.DesignatorManager?.SelectedDesignator is Designator_MoveGravship)
            {
                Find.DesignatorManager.Deselect();
            }
        }
        catch (NullReferenceException)
        {
        }

        PlanetTile landingTile = PlanetTile.Invalid;
        try
        {
            landingTile = controller.landingMap?.Tile ?? gravship?.destinationTile ?? PlanetTile.Invalid;
        }
        catch (NullReferenceException)
        {
            landingTile = gravship?.destinationTile ?? PlanetTile.Invalid;
        }
        Map? landingMap = controller.landingMap;
        controller.landingMap = null;
        MoveDesignatorRef(controller) = null;

        CleanupUncommittedLandingSite(landingMap, landingTile);

        if (gravship != null)
        {
            if (landingTile.Valid)
            {
                try
                {
                    gravship.Tile = landingTile;
                }
                catch (NullReferenceException)
                {
                    AccessTools.Field(typeof(WorldObject), "tile")?.SetValue(gravship, landingTile);
                }
            }

            gravship.destinationTile = landingTile;
            InitialTileRef(gravship) = landingTile;
            TraveledPctRef(gravship) = 1f;

            try
            {
                if (Find.WorldObjects != null && !gravship.Spawned)
                {
                    Find.WorldObjects.Add(gravship);
                }
            }
            catch (NullReferenceException)
            {
            }

            WorldComponent_GravshipHoverTracker.SetHovering(gravship, true);

            try
            {
                if (Find.WorldSelector != null)
                {
                    Find.WorldSelector.ClearSelection();
                    Find.WorldSelector.Select(gravship);
                }
            }
            catch (NullReferenceException)
            {
            }

            try
            {
                CameraJumper.TryJump(gravship);
            }
            catch
            {
                // Safe for headless test runners
            }

            try
            {
                string shipLabel = "Gravship";
                try
                {
                    shipLabel = gravship?.LabelShortCap ?? gravship?.Label ?? "Gravship";
                }
                catch
                {
                }

                Messages.Message(
                    VigilanceLoc.Tr(
                        "PV_Gravship_LandingCancelled",
                        "Landing sequence cancelled. {0} is holding in orbit above the sector.",
                        shipLabel),
                    MessageTypeDefOf.NeutralEvent,
                    historical: false);
            }
            catch
            {
                // Safe for headless test runners
            }

            onShipRestored?.Invoke(gravship!);
            return true;
        }

        return false;
    }

    internal static void CleanupUncommittedLandingSite(Map? landingMap, PlanetTile landingTile)
    {
        try
        {
            bool hasLandedColonists = false;
            try
            {
                if (landingMap?.mapPawns != null)
                {
                    hasLandedColonists = landingMap.mapPawns.FreeColonistsSpawnedCount > 0 ||
                        (Faction.OfPlayer != null && landingMap.mapPawns.SpawnedPawnsInFaction(Faction.OfPlayer)?.Count > 0);
                }
            }
            catch
            {
                hasLandedColonists = false;
            }

            if (!hasLandedColonists)
            {
                Settlement? settlement = landingMap?.Parent as Settlement;
                if (settlement == null && Find.WorldObjects != null && landingTile.Valid)
                {
                    try
                    {
                        settlement = Find.WorldObjects.SettlementAt(landingTile);
                    }
                    catch
                    {
                    }
                }

                if (settlement != null && (settlement.Faction == null || settlement.Faction.IsPlayer))
                {
                    try
                    {
                        Find.WorldObjects?.Remove(settlement);
                    }
                    catch
                    {
                    }

                    try
                    {
                        settlement.Destroy();
                    }
                    catch
                    {
                    }
                }

                if (landingMap != null)
                {
                    try
                    {
                        Current.Game?.DeinitAndRemoveMap(landingMap, false);
                    }
                    catch
                    {
                    }
                }
            }
        }
        catch
        {
        }
    }

    public static void InitiateLandingFromHover(Gravship ship, Action<bool>? landingActionOverride = null)
    {
        if (ship == null)
        {
            return;
        }

        WorldComponent_GravshipHoverTracker.SetHovering(ship, false);
        ship.destinationTile = ship.Tile;

        bool hasExistingMap = false;
        try
        {
            hasExistingMap = Find.WorldObjects?.MapParentAt(ship.Tile)?.Map != null;
        }
        catch (NullReferenceException)
        {
        }
        if (landingActionOverride != null)
        {
            landingActionOverride(hasExistingMap);
            return;
        }

        if (hasExistingMap)
        {
            GravshipUtility.ArriveExistingMap(ship);
        }
        else
        {
            LongEventHandler.QueueLongEvent(
                () => GravshipUtility.ArriveNewMap(ship),
                "GeneratingMap",
                doAsynchronously: false,
                GameAndMapInitExceptionHandlers.ErrorWhileGeneratingMap);
        }
    }

    public static void StartChoosingDestinationFromHover(Gravship ship, Action<PlanetTile>? onChosen = null)
    {
        if (ship == null)
        {
            return;
        }

        if (onChosen != null)
        {
            onChosen(ship.Tile);
            return;
        }

        if (Find.TilePicker == null)
        {
            return;
        }

        CameraJumper.TryJump(ship);
        Find.WorldSelector?.ClearSelection();

        PlanetTile originTile = ship.Tile;
        Building_GravEngine? engine = ship.Engine;

        Find.TilePicker.StartTargeting_NewTemp(
            validator: tile =>
            {
                if (!tile.Valid || tile == originTile)
                {
                    return false;
                }

                if (engine != null)
                {
                    if (!GravshipUtility.TryGetPathFuelCost(
                            originTile,
                            tile,
                            out float cost,
                            out int dist,
                            10f,
                            engine.FuelUseageFactor) &&
                        !DebugSettings.ignoreGravshipRange)
                    {
                        return false;
                    }

                    if (cost > engine.TotalFuel && !DebugSettings.ignoreGravshipRange)
                    {
                        return false;
                    }
                }

                return true;
            },
            tileChosen: tile =>
            {
                WorldComponent_GravshipHoverTracker.SetHovering(ship, false);
                GravshipUtility.TravelTo(ship, ship.Tile, tile);
                Messages.Message(
                    VigilanceLoc.Tr("PV_Gravship_FlightRedirected", "{0} en route to new sector.", ship.Label),
                    MessageTypeDefOf.NeutralEvent,
                    historical: false);
            });
    }

    public static IEnumerable<Gizmo> AugmentHoverGizmos(Gravship ship, IEnumerable<Gizmo>? existingGizmos)
    {
        var list = new List<Gizmo>();
        if (existingGizmos != null)
        {
            list.AddRange(existingGizmos);
        }

        Command_Action landGizmo = new Command_Action
        {
            defaultLabel = VigilanceLoc.Tr("PV_Command_GravshipLand", "Land Gravship"),
            defaultDesc = VigilanceLoc.Tr("PV_Command_GravshipLandDesc", "Initiate landing sequence on the sector below."),
            icon = ContentFinder<Texture2D>.Get("UI/Commands/Gravship_Land", reportFailure: false) ?? TexCommand.Install,
            action = () => InitiateLandingFromHover(ship)
        };
        list.Add(landGizmo);

        Command_Action redirectGizmo = new Command_Action
        {
            defaultLabel = VigilanceLoc.Tr("PV_Command_GravshipRedirect", "Set Flight Course"),
            defaultDesc = VigilanceLoc.Tr("PV_Command_GravshipRedirectDesc", "Order the hovering gravship to leave orbit and fly to a different world sector."),
            icon = ContentFinder<Texture2D>.Get("UI/Commands/LaunchReport", reportFailure: false) ?? TexCommand.Install,
            action = () => StartChoosingDestinationFromHover(ship)
        };
        list.Add(redirectGizmo);

        return list;
    }

    public static void DrawEnhancedLandingConfirmationGUI(WorldComponent_GravshipController controller)
    {
        if (controller == null)
        {
            return;
        }

        bool hasLandingMap = controller.landingMap != null;
        float btnWidth = hasLandingMap ? 170f : 190f;
        float spacing = 10f;
        int buttonCount = hasLandingMap ? 4 : 3;
        float totalWidth = (buttonCount * btnWidth) + ((buttonCount + 1) * spacing);

        Rect windowRect = new Rect(
            ((float)UI.screenWidth - totalWidth) / 2f,
            (float)UI.screenHeight - 150f - 70f,
            totalWidth,
            70f);

        Widgets.DrawWindowBackground(windowRect);

        Event ev = Event.current;
        if (ev != null && ev.type == EventType.KeyDown)
        {
            if (ev.keyCode == KeyCode.Return || ev.keyCode == KeyCode.KeypadEnter || ev.keyCode == KeyCode.Space)
            {
                GravshipLandingMarker? marker = LandingMarkerRef(controller);
                if (marker != null && marker.Spawned && Find.DesignatorManager?.SelectedDesignator == null)
                {
                    Map? landingMap = marker.Map ?? controller.landingMap ?? Find.CurrentMap;
                    if (GravshipTargetingCursorController.FinalizeLanding(
                        controller,
                        marker,
                        marker.Position,
                        marker.GravshipRotation,
                        landingMap))
                    {
                        ev.Use();
                        return;
                    }
                }
            }
            else if (ev.keyCode == KeyCode.Escape && Find.DesignatorManager?.SelectedDesignator == null)
            {
                GravshipTargetingCursorController.CancelTargeting(controller);
                ev.Use();
                return;
            }
        }

        Rect curBtn = new Rect(windowRect.xMin + spacing, windowRect.yMin + 10f, btnWidth, 50f);

        // 1. Cancel Landing
        if (Widgets.ButtonText(curBtn, VigilanceLoc.Tr("PV_Gravship_CancelLanding", "Cancel Landing")))
        {
            if (Find.WindowStack != null)
            {
                Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
                    VigilanceLoc.Tr(
                        "PV_Gravship_CancelLandingConfirm",
                        "Cancel landing sequence and return gravship to orbit in hover mode?"),
                    () => PerformGracefulCancelLanding(controller)));
            }
            else
            {
                PerformGracefulCancelLanding(controller);
            }
        }

        TooltipHandler.TipRegion(
            curBtn,
            VigilanceLoc.Tr(
                "PV_Gravship_CancelLandingDesc",
                "Cancel landing sequence and return the gravship to a holding hover pattern in orbit above this sector."));
        curBtn.x += btnWidth + spacing;

        // 2. Move Landing Zone
        Designator_MoveGravship moveDes = controller.MoveDesignator();
        if (Widgets.ButtonText(curBtn, "DesignatorMoveGravship".Translate()))
        {
            Find.DesignatorManager?.Select(moveDes);
        }

        TooltipHandler.TipRegion(curBtn, "DesignatorMoveGravshipDesc".Translate());
        curBtn.x += btnWidth + spacing;

        // 3. Confirm Landing
        if (Widgets.ButtonText(curBtn, "ConfirmLandGravship".Translate()))
        {
            GravshipLandingMarker? marker = LandingMarkerRef(controller);
            if (marker != null && marker.Spawned && Find.DesignatorManager?.SelectedDesignator != moveDes)
            {
                Map? landingMap = marker.Map ?? controller.landingMap ?? Find.CurrentMap;
                GravshipTargetingCursorController.FinalizeLanding(
                    controller,
                    marker,
                    marker.Position,
                    marker.GravshipRotation,
                    landingMap);
            }
            else if (Find.DesignatorManager?.SelectedDesignator == moveDes)
            {
                Map? landingMap = controller.landingMap ?? Find.CurrentMap;
                IntVec3 targetCell = GravshipTargetingCursorController.TargetCell.IsValid
                    ? GravshipTargetingCursorController.TargetCell
                    : GravshipTargetingCursorController.RaycastMouseToCell(landingMap);
                Rot4 rot = GravshipTargetingCursorController.TargetRotation;
                if (!GravshipTargetingCursorController.FinalizeLanding(controller, marker, targetCell, rot, landingMap))
                {
                    Messages.Message("GravshipLandingMarkerNotPlaced".Translate(), MessageTypeDefOf.RejectInput);
                }
            }
            else
            {
                Messages.Message("GravshipLandingMarkerNotPlaced".Translate(), MessageTypeDefOf.RejectInput);
            }
        }

        TooltipHandler.TipRegion(curBtn, "ConfirmLandGravshipDesc".Translate());
        curBtn.x += btnWidth + spacing;

        // 4. Emergency Abort Crash Landing (if landingMap != null)
        if (hasLandingMap)
        {
            if (Widgets.ButtonText(curBtn, "AbortLandGravship".Translate()))
            {
                Find.WindowStack?.Add(Dialog_MessageBox.CreateConfirmation(
                    "AbortLandConfirmation".Translate(),
                    () =>
                    {
                        MethodInfo? abortMethod = AccessTools.Method(
                            typeof(WorldComponent_GravshipController),
                            "AbortLanding");
                        abortMethod?.Invoke(controller, null);
                    }));
            }

            TooltipHandler.TipRegion(curBtn, "AbortLandGravshipDesc".Translate());
        }
    }
}
