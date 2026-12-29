namespace ProjectVigilance.Geoscape.Landing;

/// <summary>
/// Status codes indicating the validity or specific hazard obstructing a gravship landing cell.
/// </summary>
public enum GravshipClearanceStatus
{
    /// <summary>
    /// Candidate cell is clear and structurally stable for gravship landing.
    /// </summary>
    Valid = 0,

    /// <summary>
    /// Cell lies beyond the map boundaries.
    /// </summary>
    OutOfBounds,

    /// <summary>
    /// Cell lies within the map edge restricted no-build zone.
    /// </summary>
    NoBuildZone,

    /// <summary>
    /// Overhead mountain or constructed roof obstructs descent.
    /// </summary>
    Roofed,

    /// <summary>
    /// Cell is shrouded by unexplored fog of war.
    /// </summary>
    Fogged,

    /// <summary>
    /// Cell lies within a map-defined landing blocker zone.
    /// </summary>
    BlockedByLandingBlocker,

    /// <summary>
    /// Natural steep rock slope, mountain face, or cliff gradient prevents foundation anchoring.
    /// </summary>
    TerrainSlope,

    /// <summary>
    /// Static natural or ancient obstacle (steam geyser, ancient shrine, boulder, monolith) blocks the cell.
    /// </summary>
    StaticObstacle,

    /// <summary>
    /// Constructed building, wall, door, turret, or power structure blocks the cell.
    /// </summary>
    Structure,

    /// <summary>
    /// Deep water, non-bridgeable ocean, marsh, lava, or vacuum/space void hazard.
    /// </summary>
    WaterOrVoid,

    /// <summary>
    /// Colonist, visitor, hostile pawn, animal, or mechanoid entity occupies the cell.
    /// </summary>
    Entity,

    /// <summary>
    /// The gravship lacks sufficient solid ground connection and cannot anchor entirely in open water/void.
    /// </summary>
    NoGroundConnection,

    /// <summary>
    /// Cell lies within an active thruster exhaust hazard exclusion zone.
    /// </summary>
    ThrusterHazard
}
