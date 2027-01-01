namespace ProjectVigilance.Geoscape.Sensory;

/// <summary>
/// Represents discrete bathymetric depth tiers for oceanic planetary tiles.
/// </summary>
public enum OceanDepthZone
{
    /// <summary>
    /// Terrestrial or non-ocean land tile.
    /// </summary>
    None = 0,

    /// <summary>
    /// Shallow coastal waters and continental shelf (elevation -1m to -500m).
    /// Standard acoustic propagation; sound bounces off shallow seabed.
    /// </summary>
    ContinentalShelf = 1,

    /// <summary>
    /// Deep ocean waters and continental slope (elevation -501m to -2000m).
    /// Favorable acoustic SOFAR (Sound Fixing and Ranging) channel propagation.
    /// </summary>
    ContinentalSlope = 2,

    /// <summary>
    /// Abyssal rifts, trenches, and hadal zones (elevation below -2000m).
    /// Submersibles and USOs dive into abyssal trenches to break radar and surface sensor contact.
    /// </summary>
    AbyssalTrench = 3
}
