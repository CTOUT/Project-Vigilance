namespace ProjectVigilance.Geoscape.Sensory;

/// <summary>
/// Immutable telemetry reading capturing the bathymetric profile of a planetary tile.
/// </summary>
/// <param name="TileId">Integer ID of the planetary tile.</param>
/// <param name="IsWaterCovered">Whether the tile represents a water-covered oceanic body.</param>
/// <param name="Elevation">Raw WorldGrid elevation in meters.</param>
/// <param name="DepthMeters">Positive depth in meters below sea level (0 for land tiles).</param>
/// <param name="Zone">Categorized bathymetric depth zone.</param>
/// <param name="AcousticPropagationModifier">Acoustic speed/attenuation coefficient for sonar propagation.</param>
public readonly record struct BathymetricTileData(
    int TileId,
    bool IsWaterCovered,
    float Elevation,
    float DepthMeters,
    OceanDepthZone Zone,
    float AcousticPropagationModifier)
{
    /// <summary>
    /// Sentinel indicating an invalid or unevaluated bathymetric reading.
    /// </summary>
    public static readonly BathymetricTileData Empty = new(
        TileId: -1,
        IsWaterCovered: false,
        Elevation: 0f,
        DepthMeters: 0f,
        Zone: OceanDepthZone.None,
        AcousticPropagationModifier: 0f);
}
