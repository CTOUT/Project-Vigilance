using System;
using ProjectVigilance.Core.Modules;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace ProjectVigilance.Geoscape.Sensory;

/// <summary>
/// Provides unified distance evaluation and target detection logic across all sensor providers.
/// Eliminates code duplication across ISensorProvider default implementations, CompRadar,
/// ScoutHorizonSensor, and WorldObject_ListeningPost.
/// </summary>
public static class SensorDetectionUtility
{
    /// <summary>
    /// Evaluates the distance in planetary tiles from a sensor to the specified target tile.
    /// Supports radar, visual, and oceanic sonar sensors without forcing direct caller dependencies on aquatic modules.
    /// </summary>
    /// <param name="sensor">The active sensor provider performing the detection check.</param>
    /// <param name="targetTile">The destination planetary tile to evaluate.</param>
    /// <param name="distance">When this method returns, contains the step or hex distance to the tile if within range; otherwise, -1.</param>
    /// <returns><see langword="true"/> if the target tile was reached within detection range; otherwise, <see langword="false"/>.</returns>
    public static bool TryGetDistance(ISensorProvider sensor, PlanetTile targetTile, out int distance, int? maxStepsOverride = null)
    {
        distance = -1;
        if (sensor == null || !sensor.IsSensorActive || !sensor.SensorTile.Valid || !targetTile.Valid)
        {
            return false;
        }

        if (Find.World?.grid != null && sensor.SensorTile.Layer != targetTile.Layer)
        {
            return false;
        }

        if (sensor.IsOceanicSonar)
        {
            int sonarMaxSteps = maxStepsOverride ?? Mathf.Max(1, Mathf.RoundToInt(sensor.DetectionRadiusInTiles));
            if (VigilanceModuleManager.SonarDistanceHook != null)
            {
                var (inRange, dist) = VigilanceModuleManager.SonarDistanceHook(sensor.SensorTile, targetTile, sonarMaxSteps);
                if (inRange)
                {
                    distance = dist;
                    return true;
                }
                return false;
            }

            if (!SonarTraversalUtility.IsTileWaterCovered(targetTile))
            {
                return false;
            }

            if (SonarTraversalUtility.TryGetSonarDetectionDistance(sensor.SensorTile, targetTile, sonarMaxSteps, out int sonarDist))
            {
                distance = sonarDist;
                return true;
            }

            return false;
        }

        int maxSteps = maxStepsOverride ?? Mathf.Max(1, Mathf.RoundToInt(sensor.DetectionRadiusInTiles));
        int d;
        if (VigilanceModuleManager.DistanceCalculationOverrideHook != null)
        {
            d = VigilanceModuleManager.DistanceCalculationOverrideHook(sensor.SensorTile, targetTile, maxSteps);
        }
        else if (Find.World?.grid != null)
        {
            // Fast spherical reject avoids costly BFS flood-fill when target is well beyond sensor horizon
            if (Find.World.grid.ApproxDistanceInTiles(sensor.SensorTile, targetTile) > maxSteps + 2f)
            {
                return false;
            }
            d = Find.World.grid.TraversalDistanceBetween(sensor.SensorTile, targetTile, passImpassable: true, maxDist: maxSteps);
        }
        else
        {
            d = Math.Abs(sensor.SensorTile.tileId - targetTile.tileId);
        }

        if (d <= maxSteps)
        {
            distance = d;
            return true;
        }

        return false;
    }

    /// <summary>
    /// Evaluates whether the sensor can detect the specified target and returns the traversal distance if detected.
    /// </summary>
    /// <param name="sensor">The active sensor provider performing the detection check.</param>
    /// <param name="target">The planetary target entity to evaluate.</param>
    /// <param name="distance">When this method returns, contains the traversal distance if detected; otherwise, -1.</param>
    /// <returns><see langword="true"/> if detected within sensor range; otherwise, <see langword="false"/>.</returns>
    public static bool TryGetDetectionDistance(ISensorProvider sensor, IDetectableTarget target, out int distance)
    {
        distance = -1;
        if (sensor == null || target == null || !target.CurrentTile.Valid)
        {
            return false;
        }

        if (target.IsStealthTarget && !sensor.CanRevealStealth)
        {
            return false;
        }

        int maxSteps = Mathf.Max(1, Mathf.RoundToInt(sensor.DetectionRadiusInTiles));
        if (!sensor.CanRevealStealth && target is RimWorld.Planet.WorldObject woTarget && woTarget.def != null)
        {
            float sigMult = woTarget.def.GetModExtension<DefModExtension_Detectable>()?.radarSignatureMultiplier ?? 1.0f;
            if (sigMult < 1.0f)
            {
                maxSteps = Mathf.Max(1, Mathf.RoundToInt(maxSteps * sigMult));
            }
        }

        return TryGetDistance(sensor, target.CurrentTile, out distance, maxSteps);
    }
}
