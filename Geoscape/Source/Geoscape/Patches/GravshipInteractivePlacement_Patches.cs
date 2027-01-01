using System;
using HarmonyLib;
using ProjectVigilance.Geoscape.Landing;
using ProjectVigilance.Geoscape.World;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace ProjectVigilance.Geoscape.Patches;

/// <summary>
/// Harmony patches connecting Designator_MoveGravship to GravshipTargetingCursorController for mouse/camera
/// raycasting, enhanced visual clearance feedback, and left-click/hotkey confirmation to finalize landing coordinates.
/// </summary>
public static class GravshipInteractivePlacement_Patches
{
    private static readonly AccessTools.FieldRef<Designator_MoveGravship, GravshipLandingMarker?> MarkerRef =
        AccessTools.FieldRefAccess<Designator_MoveGravship, GravshipLandingMarker?>("marker");

    private static readonly AccessTools.FieldRef<Designator_MoveGravship, Map?> MapRef =
        AccessTools.FieldRefAccess<Designator_MoveGravship, Map?>("map");

    internal static WorldComponent_GravshipController? TestGravshipControllerOverride { get; set; }

    private static WorldComponent_GravshipController? GetGravshipController()
    {
        if (TestGravshipControllerOverride != null)
        {
            return TestGravshipControllerOverride;
        }

        try
        {
            return Find.GravshipController;
        }
        catch (NullReferenceException)
        {
            return null;
        }
    }

    private static bool IsOdysseyActive()
    {
        try
        {
            return ModsConfig.OdysseyActive;
        }
        catch (Exception)
        {
            return true;
        }
    }

    private static bool IsTargetingActive(WorldComponent_GravshipController? controller)
    {
        if (GravshipRelocationManager.RelocationInProgress)
        {
            return true;
        }

        return controller != null && (controller.LandingAreaConfirmationInProgress || controller.landingMap != null);
    }

    [HarmonyPatch(typeof(Designator_MoveGravship), nameof(Designator_MoveGravship.SelectedUpdate))]
    public static class Designator_MoveGravship_SelectedUpdate_Patch
    {
        [HarmonyPostfix]
        public static void Postfix(Designator_MoveGravship __instance)
        {
            if (!IsOdysseyActive())
            {
                return;
            }

            WorldComponent_GravshipController? controller = GetGravshipController();
            if (!IsTargetingActive(controller))
            {
                return;
            }

            Map? map = MapRef(__instance) ?? Find.CurrentMap;
            if (map == null)
            {
                return;
            }

            GravshipLandingMarker? marker = MarkerRef(__instance);
            Rot4 rot = Rot4.North;
            try
            {
                rot = marker?.GravshipRotation ?? Rot4.North;
            }
            catch (Exception)
            {
            }

            IntVec3 adjusted;
            try
            {
                adjusted = __instance.AdjustedMouseCell;
            }
            catch (Exception)
            {
                adjusted = GravshipTargetingCursorController.RaycastMouseToCell(map);
            }

            Gravship? gravship = marker?.gravship;
            IntVec2 dims = gravship?.Bounds.Size ?? new IntVec2(5, 5);
            if (dims.x <= 0 || dims.z <= 0)
            {
                dims = new IntVec2(5, 5);
            }
            IntVec3 cell = PrefabUtility.GetRoot(adjusted, dims, rot);

            GravshipFootprintClearanceReport report = GravshipTargetingCursorController.UpdateTargeting(
                map,
                cell,
                rot,
                marker,
                gravship);

            // Native Odyssey Designator_MoveGravship.SelectedUpdate already renders the blueprint
            // footprint (white/red stripes), thruster clearance corridors (orange), and door ghosts.
            // Do not call RenderVisualPreview to avoid duplicate / offset silhouettes.
        }
    }

    [HarmonyPatch(typeof(Designator_MoveGravship), nameof(Designator_MoveGravship.SelectedProcessInput))]
    public static class Designator_MoveGravship_SelectedProcessInput_Patch
    {
        [HarmonyPostfix]
        public static void Postfix(Designator_MoveGravship __instance, Event ev)
        {
            if (!IsOdysseyActive() || ev == null)
            {
                return;
            }

            WorldComponent_GravshipController? controller = GetGravshipController();
            if (!IsTargetingActive(controller))
            {
                return;
            }

            if (ev.type != EventType.KeyDown)
            {
                return;
            }

            Map? map = MapRef(__instance) ?? Find.CurrentMap;
            GravshipLandingMarker? marker = MarkerRef(__instance);

            // 1. Confirmation Hotkeys: Space, Return, Keypad Enter
            if (ev.keyCode == KeyCode.Return || ev.keyCode == KeyCode.KeypadEnter || ev.keyCode == KeyCode.Space)
            {
                if (GravshipRelocationManager.RelocationInProgress)
                {
                    if (GravshipRelocationManager.ConfirmRelocation())
                    {
                        ev.Use();
                    }
                    return;
                }

                IntVec3 cell = GravshipTargetingCursorController.TargetCell.IsValid
                    ? GravshipTargetingCursorController.TargetCell
                    : GravshipTargetingCursorController.RaycastMouseToCell(map);

                Rot4 rot = GravshipTargetingCursorController.TargetRotation;
                try
                {
                    if (marker != null)
                    {
                        rot = marker.GravshipRotation;
                    }
                }
                catch (Exception)
                {
                }

                if (GravshipTargetingCursorController.FinalizeLanding(controller, marker, cell, rot, map))
                {
                    ev.Use();
                }
                return;
            }

            // 2. Cancellation Hotkey: Escape
            if (ev.keyCode == KeyCode.Escape)
            {
                if (GravshipRelocationManager.RelocationInProgress)
                {
                    GravshipRelocationManager.CancelRelocation();
                    ev.Use();
                    return;
                }

                GravshipTargetingCursorController.CancelTargeting(controller);
                ev.Use();
            }
        }
    }

    [HarmonyPatch(typeof(Designator_MoveGravship), nameof(Designator_MoveGravship.DesignateSingleCell))]
    public static class Designator_MoveGravship_DesignateSingleCell_Patch
    {
        [HarmonyPostfix]
        public static void Postfix(Designator_MoveGravship __instance, IntVec3 c)
        {
            if (!IsOdysseyActive())
            {
                return;
            }

            WorldComponent_GravshipController? controller = GetGravshipController();
            if (!IsTargetingActive(controller))
            {
                return;
            }

            if (!GravshipLandingWorkflowManager.ShouldDefaultToInteractiveLanding() && !GravshipRelocationManager.RelocationInProgress)
            {
                return;
            }

            Map? map = MapRef(__instance) ?? Find.CurrentMap;
            GravshipLandingMarker? marker = MarkerRef(__instance);
            if (marker != null)
            {
                IntVec3 placedCell = marker.Position;
                Rot4 rot = marker.GravshipRotation;
                GravshipTargetingCursorController.UpdateTargeting(map ?? marker.Map, placedCell, rot, marker, marker.gravship);
            }
            // Do NOT call FinalizeLanding here. Native Odyssey DesignateSingleCell positions and spawns
            // the landing marker and deselects the designator. Landing requires explicit confirmation via
            // the "Confirm landing zone" GUI button or Space/Enter hotkey.
        }
    }

    [HarmonyPatch(typeof(Designator_MoveGravship), nameof(Designator_MoveGravship.DrawMouseAttachments))]
    public static class Designator_MoveGravship_DrawMouseAttachments_Patch
    {
        [HarmonyPostfix]
        public static void Postfix(Designator_MoveGravship __instance)
        {
            if (!IsOdysseyActive())
            {
                return;
            }

            WorldComponent_GravshipController? controller = GetGravshipController();
            if (!IsTargetingActive(controller))
            {
                return;
            }

            GravshipTargetingCursorController.DrawTargetingMouseAttachments(GravshipTargetingCursorController.CurrentReport);
        }
    }
}
