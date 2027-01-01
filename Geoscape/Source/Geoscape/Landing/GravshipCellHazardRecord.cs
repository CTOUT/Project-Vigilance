using ProjectVigilance.Core.Localization;
using UnityEngine;
using Verse;

namespace ProjectVigilance.Geoscape.Landing;

/// <summary>
/// Individual hazard and clearance evaluation record for a single candidate map cell.
/// </summary>
public sealed class GravshipCellHazardRecord
{
    public IntVec3 Cell { get; }
    public GravshipClearanceStatus Status { get; set; }
    public GravshipHazardType Hazards { get; set; }
    public Thing? BlockingThing { get; set; }
    public TerrainDef? Terrain { get; set; }
    public RoofDef? Roof { get; set; }
    public string? CustomReason { get; set; }

    public bool IsValid => Status == GravshipClearanceStatus.Valid;

    public GravshipCellHazardRecord(IntVec3 cell, GravshipClearanceStatus status = GravshipClearanceStatus.Valid)
    {
        Cell = cell;
        Status = status;
        Hazards = status == GravshipClearanceStatus.Valid ? GravshipHazardType.None : GetHazardTypeForStatus(status);
    }

    /// <summary>
    /// Gets the localized short status label for this cell.
    /// </summary>
    public string GetStatusLabel()
    {
        return Status switch
        {
            GravshipClearanceStatus.Valid => VigilanceLoc.Tr("PV_Gravship_Status_Valid", "Clear for landing"),
            GravshipClearanceStatus.OutOfBounds => VigilanceLoc.Tr("PV_Gravship_Status_OutOfBounds", "Out of bounds"),
            GravshipClearanceStatus.NoBuildZone => VigilanceLoc.Tr("PV_Gravship_Status_NoBuildZone", "Map edge restriction"),
            GravshipClearanceStatus.Roofed => VigilanceLoc.Tr("PV_Gravship_Status_Roofed", "Overhead obstruction"),
            GravshipClearanceStatus.Fogged => VigilanceLoc.Tr("PV_Gravship_Status_Fogged", "Unexplored area"),
            GravshipClearanceStatus.BlockedByLandingBlocker => VigilanceLoc.Tr("PV_Gravship_Status_BlockedByLandingBlocker", "Restricted landing zone"),
            GravshipClearanceStatus.TerrainSlope => VigilanceLoc.Tr("PV_Gravship_Status_TerrainSlope", "Steep terrain slope"),
            GravshipClearanceStatus.StaticObstacle => VigilanceLoc.Tr("PV_Gravship_Status_StaticObstacle", "Static obstacle"),
            GravshipClearanceStatus.Structure => VigilanceLoc.Tr("PV_Gravship_Status_Structure", "Existing structure"),
            GravshipClearanceStatus.WaterOrVoid => VigilanceLoc.Tr("PV_Gravship_Status_WaterOrVoid", "Water or void hazard"),
            GravshipClearanceStatus.Entity => VigilanceLoc.Tr("PV_Gravship_Status_Entity", "Occupied by entities"),
            GravshipClearanceStatus.NoGroundConnection => VigilanceLoc.Tr("PV_Gravship_Status_NoGroundConnection", "No ground anchor"),
            GravshipClearanceStatus.ThrusterHazard => VigilanceLoc.Tr("PV_Gravship_Status_ThrusterHazard", "Thruster exhaust hazard"),
            _ => VigilanceLoc.Tr("PV_Gravship_Status_Valid", "Clear for landing")
        };
    }

    /// <summary>
    /// Formats a comprehensive localized explanation of why this cell is valid or obstructed.
    /// </summary>
    public TaggedString GetReasonText()
    {
        if (!string.IsNullOrEmpty(CustomReason))
        {
            return CustomReason;
        }

        string cellCoord = Cell.ToString();
        string thingLabel = "Obstacle";
        if (BlockingThing != null)
        {
            try
            {
                thingLabel = BlockingThing.LabelShortCap;
            }
            catch
            {
                thingLabel = BlockingThing.def?.label?.CapitalizeFirst() ?? BlockingThing.def?.defName ?? "Obstacle";
            }
        }

        string terrainLabel = "Hazardous Terrain";
        if (Terrain != null)
        {
            try
            {
                terrainLabel = Terrain.LabelCap;
            }
            catch
            {
                terrainLabel = Terrain.label?.CapitalizeFirst() ?? Terrain.defName ?? "Hazardous Terrain";
            }
        }

        return Status switch
        {
            GravshipClearanceStatus.Valid =>
                VigilanceLoc.Tr("PV_Gravship_Reason_Valid", "Candidate landing zone is clear and structurally stable."),
            GravshipClearanceStatus.OutOfBounds =>
                VigilanceLoc.Tr("PV_Gravship_Reason_OutOfBounds", "Landing footprint extends outside the map boundaries."),
            GravshipClearanceStatus.NoBuildZone =>
                VigilanceLoc.Tr("PV_Gravship_Reason_NoBuildZone", "Landing footprint encroaches on the map edge no-build zone."),
            GravshipClearanceStatus.Roofed =>
                VigilanceLoc.Tr("PV_Gravship_Reason_Roofed", $"Landing footprint is blocked by an overhead roof or mountain at {cellCoord}.", cellCoord.Named("CELL")),
            GravshipClearanceStatus.Fogged =>
                VigilanceLoc.Tr("PV_Gravship_Reason_Fogged", $"Candidate landing zone is obscured by fog of war at {cellCoord}.", cellCoord.Named("CELL")),
            GravshipClearanceStatus.BlockedByLandingBlocker =>
                VigilanceLoc.Tr("PV_Gravship_Reason_LandingBlocker", $"Landing footprint overlaps a restricted map area at {cellCoord}.", cellCoord.Named("CELL")),
            GravshipClearanceStatus.TerrainSlope =>
                VigilanceLoc.Tr("PV_Gravship_Reason_BlockedByTerrainSlope", $"Landing footprint obstructed by steep terrain slope or mountain cliff at {cellCoord}.", cellCoord.Named("CELL")),
            GravshipClearanceStatus.StaticObstacle =>
                GravshipFootprintValidator.IsSacredObject(BlockingThing)
                    ? VigilanceLoc.Tr("PV_Gravship_Reason_SacredObject", $"Landing footprint obstructed by sacred entity ({thingLabel}) at {cellCoord}.", thingLabel.Named("THING"), cellCoord.Named("CELL"))
                    : VigilanceLoc.Tr("PV_Gravship_Reason_BlockedByStaticObstacle", $"Landing footprint blocked by static obstacle ({thingLabel}) at {cellCoord}.", thingLabel.Named("THING"), cellCoord.Named("CELL")),
            GravshipClearanceStatus.Structure =>
                VigilanceLoc.Tr("PV_Gravship_Reason_BlockedByStructure", $"Landing footprint obstructed by structure ({thingLabel}) at {cellCoord}.", thingLabel.Named("THING"), cellCoord.Named("CELL")),
            GravshipClearanceStatus.WaterOrVoid =>
                VigilanceLoc.Tr("PV_Gravship_Reason_BlockedByWaterOrVoid", $"Landing footprint encroaches on hazardous water or void terrain ({terrainLabel}) at {cellCoord}.", terrainLabel.Named("TERRAIN"), cellCoord.Named("CELL")),
            GravshipClearanceStatus.Entity =>
                VigilanceLoc.Tr("PV_Gravship_Reason_BlockedByEntity", $"Landing footprint occupied by entity ({thingLabel}) at {cellCoord}.", thingLabel.Named("THING"), cellCoord.Named("CELL")),
            GravshipClearanceStatus.NoGroundConnection =>
                VigilanceLoc.Tr("PV_Gravship_Reason_NoGroundConnection", "Gravship must be anchored to solid land; cannot land entirely suspended over open water or void."),
            GravshipClearanceStatus.ThrusterHazard =>
                VigilanceLoc.Tr("PV_Gravship_Reason_ThrusterHazard", $"Thruster exhaust clearance zone obstructed by {thingLabel} at {cellCoord}.", thingLabel.Named("THING"), cellCoord.Named("CELL")),
            _ => VigilanceLoc.Tr("PV_Gravship_Reason_Valid", "Candidate landing zone is clear and structurally stable.")
        };
    }

    /// <summary>
    /// Color representation of the cell hazard for targeting previews and UI overlays.
    /// Follows WCAG AA contrast guidelines with differentiated chromatic hues.
    /// </summary>
    public Color GetPreviewColor()
    {
        return Status switch
        {
            GravshipClearanceStatus.Valid => new Color(0.15f, 0.95f, 0.2f, 0.45f), // Emerald green
            GravshipClearanceStatus.OutOfBounds => new Color(0.6f, 0f, 0f, 0.55f), // Dark red
            GravshipClearanceStatus.NoBuildZone => new Color(0.7f, 0.15f, 0.15f, 0.5f), // Crimson red
            GravshipClearanceStatus.Roofed => new Color(0.5f, 0.5f, 0.55f, 0.5f), // Slate grey
            GravshipClearanceStatus.Fogged => new Color(0.35f, 0.35f, 0.4f, 0.5f), // Charcoal grey
            GravshipClearanceStatus.BlockedByLandingBlocker => new Color(0.85f, 0.1f, 0.1f, 0.5f), // Bright red
            GravshipClearanceStatus.TerrainSlope => new Color(0.88f, 0.72f, 0.12f, 0.55f), // Gold/Amber
            GravshipClearanceStatus.StaticObstacle => new Color(0.95f, 0.45f, 0.05f, 0.55f), // Deep orange
            GravshipClearanceStatus.Structure => new Color(0.95f, 0.15f, 0.15f, 0.55f), // Hazard red
            GravshipClearanceStatus.WaterOrVoid => new Color(0.1f, 0.55f, 0.98f, 0.55f), // Ocean blue
            GravshipClearanceStatus.Entity => new Color(0.88f, 0.2f, 0.82f, 0.55f), // Magenta / Fuchsia
            GravshipClearanceStatus.NoGroundConnection => new Color(0.4f, 0.2f, 0.8f, 0.5f), // Purple
            GravshipClearanceStatus.ThrusterHazard => new Color(1f, 0.35f, 0f, 0.6f), // Flame orange
            _ => new Color(0.2f, 0.8f, 0.2f, 0.4f)
        };
    }

    public static GravshipHazardType GetHazardTypeForStatus(GravshipClearanceStatus status)
    {
        return status switch
        {
            GravshipClearanceStatus.Valid => GravshipHazardType.None,
            GravshipClearanceStatus.OutOfBounds => GravshipHazardType.OutOfBounds,
            GravshipClearanceStatus.NoBuildZone => GravshipHazardType.NoBuildZone,
            GravshipClearanceStatus.Roofed => GravshipHazardType.Roofed,
            GravshipClearanceStatus.Fogged => GravshipHazardType.Fogged,
            GravshipClearanceStatus.BlockedByLandingBlocker => GravshipHazardType.LandingBlocker,
            GravshipClearanceStatus.TerrainSlope => GravshipHazardType.TerrainSlope,
            GravshipClearanceStatus.StaticObstacle => GravshipHazardType.StaticObstacle,
            GravshipClearanceStatus.Structure => GravshipHazardType.Structure,
            GravshipClearanceStatus.WaterOrVoid => GravshipHazardType.WaterOrVoid,
            GravshipClearanceStatus.Entity => GravshipHazardType.Entity,
            GravshipClearanceStatus.NoGroundConnection => GravshipHazardType.NoGroundConnection,
            GravshipClearanceStatus.ThrusterHazard => GravshipHazardType.ThrusterHazard,
            _ => GravshipHazardType.None
        };
    }
}
