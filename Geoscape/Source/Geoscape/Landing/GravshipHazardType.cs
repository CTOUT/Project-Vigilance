using System;

namespace ProjectVigilance.Geoscape.Landing;

/// <summary>
/// Bitwise hazard classification flags identifying specific obstruction types within a landing footprint.
/// </summary>
[Flags]
public enum GravshipHazardType
{
    None = 0,
    TerrainSlope = 1 << 0,
    StaticObstacle = 1 << 1,
    Structure = 1 << 2,
    WaterOrVoid = 1 << 3,
    Entity = 1 << 4,
    Roofed = 1 << 5,
    Fogged = 1 << 6,
    NoBuildZone = 1 << 7,
    OutOfBounds = 1 << 8,
    LandingBlocker = 1 << 9,
    NoGroundConnection = 1 << 10,
    ThrusterHazard = 1 << 11
}
