using System.Collections.Generic;
using Verse;

namespace ProjectVigilance.Geoscape.Landing;

/// <summary>
/// Comprehensive clearance and hazard validation report for a candidate gravship landing footprint.
/// </summary>
public sealed class GravshipFootprintClearanceReport
{
    public bool IsValid { get; }
    public IntVec3 CandidateCell { get; }
    public Rot4 Rotation { get; }
    public IntVec2 Dimensions { get; }
    public GravshipClearanceStatus PrimaryStatus { get; }
    public GravshipHazardType AggregatedHazards { get; }
    public TaggedString Reason { get; }

    public List<IntVec3> ValidCells { get; }
    public List<IntVec3> InvalidCells { get; }
    public List<IntVec3> ThrusterHazardCells { get; }
    public Dictionary<IntVec3, GravshipCellHazardRecord> CellRecords { get; }

    public List<Thing> BlockingThings { get; }
    public List<Pawn> BlockingPawns { get; }
    public List<Building> BlockingStructures { get; }
    public List<Thing> BlockingObstacles { get; }

    public int TotalFootprintCells => ValidCells.Count + InvalidCells.Count;
    public int ValidCellCount => ValidCells.Count;
    public int InvalidCellCount => InvalidCells.Count;
    public float ClearanceRatio => TotalFootprintCells > 0 ? (float)ValidCellCount / TotalFootprintCells : 0f;

    public GravshipFootprintClearanceReport(
        bool isValid,
        IntVec3 candidateCell,
        Rot4 rotation,
        IntVec2 dimensions,
        GravshipClearanceStatus primaryStatus,
        GravshipHazardType aggregatedHazards,
        TaggedString reason,
        List<IntVec3> validCells,
        List<IntVec3> invalidCells,
        List<IntVec3> thrusterHazardCells,
        Dictionary<IntVec3, GravshipCellHazardRecord> cellRecords,
        List<Thing> blockingThings,
        List<Pawn> blockingPawns,
        List<Building> blockingStructures,
        List<Thing> blockingObstacles)
    {
        IsValid = isValid;
        CandidateCell = candidateCell;
        Rotation = rotation;
        Dimensions = dimensions;
        PrimaryStatus = primaryStatus;
        AggregatedHazards = aggregatedHazards;
        Reason = reason;
        ValidCells = validCells;
        InvalidCells = invalidCells;
        ThrusterHazardCells = thrusterHazardCells;
        CellRecords = cellRecords;
        BlockingThings = blockingThings;
        BlockingPawns = blockingPawns;
        BlockingStructures = blockingStructures;
        BlockingObstacles = blockingObstacles;
    }

    /// <summary>
    /// Converts this report into a native RimWorld AcceptanceReport for designator and UI gating.
    /// </summary>
    public AcceptanceReport ToAcceptanceReport()
    {
        return IsValid ? AcceptanceReport.WasAccepted : new AcceptanceReport(Reason);
    }

    public bool HasHazard(GravshipHazardType hazard) => (AggregatedHazards & hazard) != 0;

    public bool IsCellValid(IntVec3 cell)
    {
        return CellRecords.TryGetValue(cell, out GravshipCellHazardRecord? record) && record.IsValid;
    }

    public GravshipClearanceStatus GetCellStatus(IntVec3 cell)
    {
        return CellRecords.TryGetValue(cell, out GravshipCellHazardRecord? record)
            ? record.Status
            : GravshipClearanceStatus.OutOfBounds;
    }

    public GravshipCellHazardRecord? GetCellRecord(IntVec3 cell)
    {
        CellRecords.TryGetValue(cell, out GravshipCellHazardRecord? record);
        return record;
    }
}
