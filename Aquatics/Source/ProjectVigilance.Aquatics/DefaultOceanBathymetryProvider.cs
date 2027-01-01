using RimWorld.Planet;

namespace ProjectVigilance.Geoscape.Sensory;

/// <summary>
/// Default bathymetry provider operating over WorldGrid tiles via <see cref="OceanicBathymetryUtility"/>.
/// </summary>
public sealed class DefaultOceanBathymetryProvider : IBathymetryProvider
{
    public static readonly DefaultOceanBathymetryProvider Instance = new();

    public bool TryGetWaterDepth(PlanetTile tile, out float depthMeters) =>
        OceanicBathymetryUtility.TryGetWaterDepth(tile, out depthMeters);

    public OceanDepthZone GetDepthZone(PlanetTile tile) =>
        OceanicBathymetryUtility.GetDepthZone(tile);

    public BathymetricTileData EvaluateBathymetry(PlanetTile tile) =>
        OceanicBathymetryUtility.EvaluateBathymetry(tile);

    public bool IsContinentalShelf(PlanetTile tile) =>
        OceanicBathymetryUtility.IsContinentalShelf(tile);

    public bool IsContinentalSlope(PlanetTile tile) =>
        OceanicBathymetryUtility.IsContinentalSlope(tile);

    public bool IsAbyssalTrench(PlanetTile tile) =>
        OceanicBathymetryUtility.IsAbyssalTrench(tile);

    public float GetAcousticPropagationModifier(PlanetTile tile) =>
        OceanicBathymetryUtility.GetAcousticPropagationModifier(tile);
}
