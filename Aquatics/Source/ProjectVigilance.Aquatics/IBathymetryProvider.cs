using RimWorld.Planet;

namespace ProjectVigilance.Geoscape.Sensory;

/// <summary>
/// Contract for querying oceanic depth, bathymetric profile tiers, and acoustic propagation characteristics across planetary tiles.
/// </summary>
public interface IBathymetryProvider
{
    /// <summary>
    /// Attempts to evaluate water depth in meters for the specified planetary tile.
    /// </summary>
    /// <param name="tile">Target planetary tile.</param>
    /// <param name="depthMeters">When this method returns, contains the positive water depth in meters if water-covered; otherwise, 0.</param>
    /// <returns><see langword="true"/> if the tile is an oceanic water body; otherwise, <see langword="false"/>.</returns>
    bool TryGetWaterDepth(PlanetTile tile, out float depthMeters);

    /// <summary>
    /// Returns the bathymetric depth tier for the specified planetary tile.
    /// </summary>
    OceanDepthZone GetDepthZone(PlanetTile tile);

    /// <summary>
    /// Evaluates complete bathymetric telemetry for the specified planetary tile.
    /// </summary>
    BathymetricTileData EvaluateBathymetry(PlanetTile tile);

    /// <summary>
    /// Returns whether the specified tile is in the continental shelf / shallows zone.
    /// </summary>
    bool IsContinentalShelf(PlanetTile tile);

    /// <summary>
    /// Returns whether the specified tile is in the continental slope / deep ocean zone.
    /// </summary>
    bool IsContinentalSlope(PlanetTile tile);

    /// <summary>
    /// Returns whether the specified tile is in an abyssal rift or deep trench.
    /// </summary>
    bool IsAbyssalTrench(PlanetTile tile);

    /// <summary>
    /// Returns the acoustic sonar propagation coefficient for the specified tile.
    /// </summary>
    float GetAcousticPropagationModifier(PlanetTile tile);
}
