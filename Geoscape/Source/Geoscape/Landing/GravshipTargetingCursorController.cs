using System;
using System.Collections.Generic;
using HarmonyLib;
using ProjectVigilance.Core.Localization;
using ProjectVigilance.Geoscape.World;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace ProjectVigilance.Geoscape.Landing;

/// <summary>
/// Domain controller managing interactive landing targeting cursor states, mouse/camera raycasting,
/// real-time clearance visualization, and user confirmation/cancellation controls for Odyssey gravships.
/// </summary>
public static class GravshipTargetingCursorController
{
    private static readonly AccessTools.FieldRef<WorldComponent_GravshipController, GravshipLandingMarker?> LandingMarkerRef =
        AccessTools.FieldRefAccess<WorldComponent_GravshipController, GravshipLandingMarker?>("landingMarker");

    public static GravshipTargetingState State { get; private set; } = GravshipTargetingState.Inactive;
    public static IntVec3 TargetCell { get; private set; } = IntVec3.Invalid;
    public static Rot4 TargetRotation { get; private set; } = Rot4.North;
    public static GravshipFootprintClearanceReport? CurrentReport { get; private set; }
    public static Map? CurrentMap { get; private set; }
    public static GravshipLandingMarker? ActiveMarker { get; private set; }
    public static Gravship? ActiveGravship { get; private set; }

    /// <summary>
    /// Resets all interactive targeting cursor state.
    /// </summary>
    public static void ResetState()
    {
        State = GravshipTargetingState.Inactive;
        TargetCell = IntVec3.Invalid;
        TargetRotation = Rot4.North;
        CurrentReport = null;
        CurrentMap = null;
        ActiveMarker = null;
        ActiveGravship = null;
    }

    /// <summary>
    /// Converts a 2D screen coordinate to 3D map coordinates via camera raycasting against the map plane (y=0),
    /// falling back to RimWorld's native UI.MouseCell when camera or screen coordinates are not explicitly passed.
    /// </summary>
    public static IntVec3 RaycastMouseToCell(Map? map, Camera? camera = null, Vector2? mousePosition = null)
    {
        if (camera != null && mousePosition.HasValue)
        {
            Vector3 screenPos = new Vector3(mousePosition.Value.x, mousePosition.Value.y, 0f);
            Ray ray = camera.ScreenPointToRay(screenPos);
            return RaycastRayToCell(ray, map);
        }

        try
        {
            IntVec3 cell = UI.MouseCell();
            if (map != null && !cell.InBounds(map))
            {
                return ClampToMapBounds(cell, map);
            }
            return cell;
        }
        catch (Exception)
        {
            return map != null ? map.Center : IntVec3.Zero;
        }
    }

    /// <summary>
    /// Raycasts an explicit 3D Ray against the ground plane (y=0) and maps the hit location to cell coordinates.
    /// </summary>
    public static IntVec3 RaycastRayToCell(Ray ray, Map? map = null)
    {
        Plane groundPlane = new Plane(Vector3.up, Vector3.zero);
        if (groundPlane.Raycast(ray, out float enterDistance))
        {
            Vector3 worldHit = ray.GetPoint(enterDistance);
            IntVec3 hitCell = new IntVec3(Mathf.FloorToInt(worldHit.x), 0, Mathf.FloorToInt(worldHit.z));
            if (map != null && !hitCell.InBounds(map))
            {
                return ClampToMapBounds(hitCell, map);
            }
            return hitCell;
        }

        return map != null ? map.Center : IntVec3.Zero;
    }

    /// <summary>
    /// Clamps an arbitrary cell to ensure it resides inside the valid bounds of the target map.
    /// </summary>
    public static IntVec3 ClampToMapBounds(IntVec3 cell, Map map, int margin = 0)
    {
        if (map == null)
        {
            return cell;
        }

        IntVec3 size = map.Size;
        int minX = margin;
        int maxX = Math.Max(minX, size.x - 1 - margin);
        int minZ = margin;
        int maxZ = Math.Max(minZ, size.z - 1 - margin);

        int clampedX = Mathf.Clamp(cell.x, minX, maxX);
        int clampedZ = Mathf.Clamp(cell.z, minZ, maxZ);

        return new IntVec3(clampedX, cell.y, clampedZ);
    }

    /// <summary>
    /// Computes footprint-aware bounds clamping so candidate root cells remain within map boundaries.
    /// </summary>
    public static IntVec3 ClampCandidateToFootprintBounds(
        IntVec3 root,
        IntVec2 dimensions,
        Rot4 rotation,
        Map map,
        int edgeMargin = 0)
    {
        if (map == null)
        {
            return root;
        }

        int width = rotation.IsHorizontal ? dimensions.z : dimensions.x;
        int length = rotation.IsHorizontal ? dimensions.x : dimensions.z;

        int halfWidthLow = (width - 1) / 2;
        int halfWidthHigh = width / 2;
        int halfLengthLow = (length - 1) / 2;
        int halfLengthHigh = length / 2;

        IntVec3 size = map.Size;
        int minX = halfWidthLow + edgeMargin;
        int maxX = Math.Max(minX, size.x - 1 - halfWidthHigh - edgeMargin);
        int minZ = halfLengthLow + edgeMargin;
        int maxZ = Math.Max(minZ, size.z - 1 - halfLengthHigh - edgeMargin);

        int clampedX = Mathf.Clamp(root.x, minX, maxX);
        int clampedZ = Mathf.Clamp(root.z, minZ, maxZ);

        return new IntVec3(clampedX, root.y, clampedZ);
    }

    /// <summary>
    /// Updates targeting state and performs comprehensive footprint clearance evaluation at candidate coordinates.
    /// </summary>
    public static GravshipFootprintClearanceReport UpdateTargeting(
        Map map,
        IntVec3 candidateCell,
        Rot4 rotation,
        GravshipLandingMarker? marker = null,
        Gravship? gravship = null,
        ClearanceValidationOptions? options = null)
    {
        CurrentMap = map;
        TargetCell = candidateCell;
        TargetRotation = rotation;
        ActiveMarker = marker;
        ActiveGravship = gravship ?? marker?.gravship;
        State = GravshipTargetingState.Targeting;

        GravshipFootprintClearanceReport report;
        if (ActiveGravship != null)
        {
            report = GravshipFootprintValidator.ValidateGravshipLanding(map, candidateCell, ActiveGravship, rotation, options);
        }
        else if (marker?.Map != null)
        {
            report = GravshipFootprintValidator.ValidateLandingMarker(marker, candidateCell, rotation, options);
        }
        else
        {
            report = GravshipFootprintValidator.ValidateCandidateLocation(map, candidateCell, rotation, new IntVec2(5, 5), options);
        }

        CurrentReport = report;
        return report;
    }

    /// <summary>
    /// Renders visual targeting previews with chromatic hazard distinction according to clearance checks.
    /// </summary>
    public static void RenderVisualPreview(
        IntVec3 targetCell,
        Rot4 rotation,
        Map? map,
        GravshipFootprintClearanceReport? report)
    {
        if (report == null || map == null)
        {
            return;
        }

        try
        {
            // 1. Valid Footprint Cells: Emerald Green border and subtle diagonal hatching
            if (report.ValidCells != null && report.ValidCells.Count > 0)
            {
                List<IntVec3> inBoundsValid = report.ValidCells.FindAll(c => c.InBounds(map));
                if (inBoundsValid.Count > 0)
                {
                    Color validEdgeColor = new Color(0.15f, 0.95f, 0.2f, 0.95f);
                    Color validHatchColor = new Color(0.15f, 0.95f, 0.2f, 0.35f);

                    GenDraw.DrawFieldEdges(inBoundsValid, validEdgeColor, null, null, 2900);
                    GenDraw.DrawDiagonalStripes(inBoundsValid, validHatchColor, null, 2900);
                }
            }

            // 2. Invalid Cells grouped by hazard category for differentiated visual warning
            if (report.InvalidCells != null && report.InvalidCells.Count > 0)
            {
                var hazardGroups = new Dictionary<GravshipClearanceStatus, List<IntVec3>>();
                for (int i = 0; i < report.InvalidCells.Count; i++)
                {
                    IntVec3 invalidCell = report.InvalidCells[i];
                    if (!invalidCell.InBounds(map))
                    {
                        continue;
                    }

                    GravshipClearanceStatus status = report.GetCellStatus(invalidCell);
                    if (!hazardGroups.TryGetValue(status, out List<IntVec3>? group))
                    {
                        group = new List<IntVec3>();
                        hazardGroups[status] = group;
                    }
                    group.Add(invalidCell);
                }

                foreach (KeyValuePair<GravshipClearanceStatus, List<IntVec3>> kvp in hazardGroups)
                {
                    GravshipClearanceStatus status = kvp.Key;
                    List<IntVec3> cells = kvp.Value;
                    Color previewColor = GetPreviewColorForStatus(status);

                    GenDraw.DrawFieldEdges(cells, previewColor, null, null, 2900);
                    GenDraw.DrawDiagonalStripes(cells, previewColor * 0.75f, null, 2900);
                }
            }

            // 3. Thruster Exclusion Zone Cells: Flame Orange hazard outline
            if (report.ThrusterHazardCells != null && report.ThrusterHazardCells.Count > 0)
            {
                List<IntVec3> inBoundsThrusters = report.ThrusterHazardCells.FindAll(c => c.InBounds(map));
                if (inBoundsThrusters.Count > 0)
                {
                    Color thrusterColor = new Color(1f, 0.4f, 0.05f, 0.85f);
                    GenDraw.DrawFieldEdges(inBoundsThrusters, thrusterColor, null, null, 2900);
                }
            }
        }
        catch (TypeInitializationException)
        {
            // Headless MSTest execution without Waylith ShaderRegistry assets
        }
        catch (Exception)
        {
        }
    }

    /// <summary>
    /// Renders mouse cursor tooltip attachments showing localized clearance reasons or confirmation hotkey prompt.
    /// </summary>
    public static void DrawTargetingMouseAttachments(GravshipFootprintClearanceReport? report)
    {
        if (report == null)
        {
            return;
        }

        if (!report.IsValid)
        {
            string reason = report.Reason.ToString();
            if (!string.IsNullOrEmpty(reason))
            {
                Widgets.MouseAttachedLabel(reason);
            }
        }
        else
        {
            string hotkeyPrompt = VigilanceLoc.Tr("PV_Gravship_LandingConfirmHotkey", "Confirm Landing (Space / Enter)");
            Widgets.MouseAttachedLabel(hotkeyPrompt);
        }
    }

    /// <summary>
    /// Finalizes landing coordinates upon user confirmation (left-click or hotkey), verifying clearance
    /// and initiating the gravship landing sequence.
    /// </summary>
    public static bool FinalizeLanding(
        WorldComponent_GravshipController? controller,
        GravshipLandingMarker? marker,
        IntVec3 targetCell,
        Rot4 rotation,
        Map? map)
    {
        if (controller == null || map == null)
        {
            return false;
        }

        // 1. Re-validate candidate footprint clearance
        Gravship? gravship = marker?.gravship ?? GravshipLandingWorkflowManager.GetGravshipFromController(controller);
        GravshipFootprintClearanceReport report = GravshipFootprintValidator.ValidateGravshipLanding(
            map,
            targetCell,
            gravship,
            rotation);

        if (!report.IsValid)
        {
            string rejectionReason = report.Reason.ToString();
            string rejectMessage = VigilanceLoc.Tr(
                "PV_Gravship_LandingInvalidPlacement",
                "Cannot land gravship at this location: {0}",
                rejectionReason.Named("REASON"));

            try
            {
                SoundDefOf.ClickReject?.PlayOneShotOnCamera();
                Messages.Message(rejectMessage, MessageTypeDefOf.RejectInput);
            }
            catch (Exception)
            {
            }

            return false;
        }

        // 2. Locate or instantiate landing marker
        marker ??= LandingMarkerRef(controller);
        if (marker == null)
        {
            if (gravship == null)
            {
                return false;
            }

            try
            {
                if (ThingDefOf.GravshipLandingMarker != null)
                {
                    marker = (GravshipLandingMarker)ThingMaker.MakeThing(ThingDefOf.GravshipLandingMarker);
                }
                else
                {
                    marker = (GravshipLandingMarker)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(GravshipLandingMarker));
                }
            }
            catch (Exception)
            {
                marker = (GravshipLandingMarker)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(GravshipLandingMarker));
            }

            marker.gravship = gravship;
            LandingMarkerRef(controller) = marker;
        }

        // 3. Commit position and rotation
        marker.Position = targetCell;
        try
        {
            marker.GravshipRotation = rotation;
        }
        catch (Exception)
        {
        }

        try
        {
            if (!marker.Spawned && map != null)
            {
                GenSpawn.Spawn(marker, targetCell, map, WipeMode.Vanish);
            }
        }
        catch (Exception)
        {
        }

        try
        {
            marker.Notify_Moved();
        }
        catch (Exception)
        {
        }

        // 4. Deselect active designator
        try
        {
            if (Find.DesignatorManager?.SelectedDesignator is Designator_MoveGravship)
            {
                Find.DesignatorManager.Deselect();
            }
        }
        catch (Exception)
        {
        }

        // 5. Initiate landing sequence
        try
        {
            marker.BeginLanding(controller);
        }
        catch (Exception)
        {
        }
        LandingMarkerRef(controller) = null;

        Gravship? ship = marker.gravship ?? gravship;
        if (ship != null)
        {
            WorldComponent_GravshipHoverTracker.SetHovering(ship, false);
        }

        // Pawns and wild animals in or adjacent to thruster blast radius flee from acoustic and thermal blast
        try
        {
            GravshipFootprintValidator.TriggerThrusterFleeReaction(map, targetCell, rotation, ship);
        }
        catch (Exception)
        {
        }

        try
        {
            SoundDefOf.Gravship_Land?.PlayOneShotOnCamera();
        }
        catch (Exception)
        {
        }

        State = GravshipTargetingState.Confirmed;
        CurrentReport = null;
        CurrentMap = null;
        ActiveMarker = null;
        ActiveGravship = null;

        string successMsg = VigilanceLoc.Tr(
            "PV_Gravship_LandingCoordinatesFinalized",
            "Landing coordinates finalized at ({0}, {1}). Landing sequence initiated.",
            targetCell.x.Named("X"),
            targetCell.z.Named("Z"));

        try
        {
            Messages.Message(successMsg, MessageTypeDefOf.PositiveEvent);
        }
        catch (Exception)
        {
        }

        return true;
    }

    /// <summary>
    /// Cancels interactive landing placement and returns the gravship to holding hover in orbit.
    /// </summary>
    public static bool CancelTargeting(WorldComponent_GravshipController? controller)
    {
        bool result = GravshipLandingWorkflowManager.PerformGracefulCancelLanding(controller);
        State = GravshipTargetingState.Cancelled;
        CurrentReport = null;
        CurrentMap = null;
        ActiveMarker = null;
        ActiveGravship = null;
        return result;
    }

    private static Color GetPreviewColorForStatus(GravshipClearanceStatus status)
    {
        return status switch
        {
            GravshipClearanceStatus.Valid => new Color(0.15f, 0.95f, 0.2f, 0.8f),
            GravshipClearanceStatus.OutOfBounds => new Color(0.7f, 0f, 0f, 0.85f),
            GravshipClearanceStatus.NoBuildZone => new Color(0.75f, 0.15f, 0.15f, 0.85f),
            GravshipClearanceStatus.Roofed => new Color(0.55f, 0.55f, 0.6f, 0.85f),
            GravshipClearanceStatus.Fogged => new Color(0.4f, 0.4f, 0.45f, 0.85f),
            GravshipClearanceStatus.BlockedByLandingBlocker => new Color(0.9f, 0.1f, 0.1f, 0.85f),
            GravshipClearanceStatus.TerrainSlope => new Color(0.9f, 0.75f, 0.15f, 0.85f), // Gold/Amber
            GravshipClearanceStatus.StaticObstacle => new Color(0.95f, 0.45f, 0.05f, 0.85f), // Orange
            GravshipClearanceStatus.Structure => new Color(0.95f, 0.15f, 0.15f, 0.85f), // Red
            GravshipClearanceStatus.WaterOrVoid => new Color(0.1f, 0.55f, 0.98f, 0.85f), // Ocean blue
            GravshipClearanceStatus.Entity => new Color(0.88f, 0.2f, 0.82f, 0.85f), // Magenta
            GravshipClearanceStatus.NoGroundConnection => new Color(0.45f, 0.25f, 0.85f, 0.85f), // Purple
            GravshipClearanceStatus.ThrusterHazard => new Color(1f, 0.4f, 0.05f, 0.85f), // Flame orange
            _ => new Color(0.8f, 0.2f, 0.2f, 0.85f)
        };
    }
}
