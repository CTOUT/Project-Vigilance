using System;
using RimWorld.Planet;
using Verse;

namespace ProjectVigilance.Geoscape.Sensory;

/// <summary>
/// Utility providing elevation queries, bathymetric zone classifications, and acoustic propagation modeling
/// for oceanic WorldGrid tiles.
/// </summary>
public static class OceanicBathymetryUtility
{
    /// <summary>
    /// Depth limit in meters separating shallow continental shelf from deep continental slope (500 meters).
    /// </summary>
    public const float ContinentalShelfDepthLimit = 500f;

    /// <summary>
    /// Depth limit in meters separating continental slope from abyssal trenches (2000 meters).
    /// </summary>
    public const float ContinentalSlopeDepthLimit = 2000f;

    /// <summary>
    /// Baseline acoustic propagation multiplier in shallow continental shelf waters.
    /// </summary>
    public const float PropagationModifierShelf = 1.0f;

    /// <summary>
    /// Enhanced acoustic propagation multiplier in deep ocean waters via the deep sound channel (SOFAR).
    /// </summary>
    public const float PropagationModifierSlope = 1.25f;

    /// <summary>
    /// Acoustic propagation multiplier in abyssal rifts where reverberation and trench walls scatter sound waves.
    /// </summary>
    public const float PropagationModifierTrench = 0.75f;

    /// <summary>
    /// Optional delegate override for tile elevation in headless tests.
    /// </summary>
    public static Func<PlanetTile, float>? GetTileElevationOverride;

    /// <summary>
    /// Optional delegate override for tile water coverage in headless tests.
    /// </summary>
    public static Func<PlanetTile, bool>? IsTileWaterCoveredOverride;

    public static void ResetTestOverrides()
    {
        GetTileElevationOverride = null;
        IsTileWaterCoveredOverride = null;
    }

    public static bool IsTileWaterCovered(PlanetTile tile)
    {
        if (!tile.Valid)
        {
            return false;
        }

        if (IsTileWaterCoveredOverride != null)
        {
            return IsTileWaterCoveredOverride(tile);
        }

        return SonarTraversalUtility.IsTileWaterCovered(tile);
    }

    public static bool TryGetElevation(PlanetTile tile, out float elevation)
    {
        if (!tile.Valid)
        {
            elevation = 0f;
            return false;
        }

        if (GetTileElevationOverride != null)
        {
            elevation = GetTileElevationOverride(tile);
            return true;
        }

        if (Current.Game == null || Find.World == null || Find.WorldGrid == null)
        {
            elevation = 0f;
            return false;
        }

        try
        {
            Tile worldTile = Find.WorldGrid[tile];
            if (worldTile != null)
            {
                elevation = worldTile.elevation;
                return true;
            }
        }
        catch
        {
            // Headless test safe fallback
        }

        elevation = 0f;
        return false;
    }

    public static bool TryGetWaterDepth(PlanetTile tile, out float depthMeters)
    {
        if (!tile.Valid || !IsTileWaterCovered(tile))
        {
            depthMeters = 0f;
            return false;
        }

        if (TryGetElevation(tile, out float elevation))
        {
            depthMeters = elevation < 0f ? -elevation : 0f;
            return true;
        }

        depthMeters = 0f;
        return false;
    }

    public static OceanDepthZone GetDepthZoneFromElevation(float elevation, bool isWaterCovered)
    {
        if (!isWaterCovered || elevation >= 0f)
        {
            return OceanDepthZone.None;
        }

        float depth = -elevation;
        if (depth <= ContinentalShelfDepthLimit)
        {
            return OceanDepthZone.ContinentalShelf;
        }

        if (depth <= ContinentalSlopeDepthLimit)
        {
            return OceanDepthZone.ContinentalSlope;
        }

        return OceanDepthZone.AbyssalTrench;
    }

    public static OceanDepthZone GetDepthZone(PlanetTile tile)
    {
        if (!tile.Valid || !IsTileWaterCovered(tile))
        {
            return OceanDepthZone.None;
        }

        if (TryGetElevation(tile, out float elevation))
        {
            return GetDepthZoneFromElevation(elevation, isWaterCovered: true);
        }

        return OceanDepthZone.None;
    }

    public static float GetAcousticPropagationModifier(OceanDepthZone zone)
    {
        return zone switch
        {
            OceanDepthZone.ContinentalShelf => PropagationModifierShelf,
            OceanDepthZone.ContinentalSlope => PropagationModifierSlope,
            OceanDepthZone.AbyssalTrench => PropagationModifierTrench,
            _ => 0f
        };
    }

    public static float GetAcousticPropagationModifier(PlanetTile tile)
    {
        return GetAcousticPropagationModifier(GetDepthZone(tile));
    }

    public static bool IsContinentalShelf(PlanetTile tile) =>
        GetDepthZone(tile) == OceanDepthZone.ContinentalShelf;

    public static bool IsContinentalSlope(PlanetTile tile) =>
        GetDepthZone(tile) == OceanDepthZone.ContinentalSlope;

    public static bool IsAbyssalTrench(PlanetTile tile) =>
        GetDepthZone(tile) == OceanDepthZone.AbyssalTrench;

    public static BathymetricTileData EvaluateBathymetry(PlanetTile tile)
    {
        if (!tile.Valid)
        {
            return BathymetricTileData.Empty;
        }

        bool isWater = IsTileWaterCovered(tile);
        float elevation = 0f;
        TryGetElevation(tile, out elevation);

        float depth = (isWater && elevation < 0f) ? -elevation : 0f;
        OceanDepthZone zone = GetDepthZoneFromElevation(elevation, isWater);
        float propMod = GetAcousticPropagationModifier(zone);

        return new BathymetricTileData(
            TileId: tile.tileId,
            IsWaterCovered: isWater,
            Elevation: elevation,
            DepthMeters: depth,
            Zone: zone,
            AcousticPropagationModifier: propMod);
    }
}
