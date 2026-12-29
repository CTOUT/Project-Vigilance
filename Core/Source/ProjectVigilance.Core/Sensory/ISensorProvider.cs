using System;
using System.Collections.Generic;
using ProjectVigilance.Core.Modules;
using RimWorld.Planet;
using UnityEngine;

namespace ProjectVigilance.Geoscape.Sensory;

/// <summary>
/// Discrete surveillance domains capable of covering Geoscape tiles and detecting contacts.
/// </summary>
[Flags]
public enum SensorDomainFlags
{
    /// <summary>
    /// No sensory coverage domain assigned.
    /// </summary>
    None = 0,

    /// <summary>
    /// Optical and line-of-sight visual surveillance (lookouts, watchtowers, caravans).
    /// </summary>
    Visual = 1 << 0,

    /// <summary>
    /// Terrestrial radio detection and ranging (radar dishes, phased arrays, early warning receivers).
    /// </summary>
    Radar = 1 << 1,

    /// <summary>
    /// Oceanic acoustic surveillance and hydrophone systems (coastal sonar arrays, automated sonar stations).
    /// </summary>
    Sonar = 1 << 2
}

/// <summary>
/// Telemetry data model describing the result of an <see cref="ISensorProvider"/> coverage evaluation.
/// </summary>
/// <param name="IsCovered">Whether the tile or target falls within active detection range.</param>
/// <param name="IsIdentified">Whether the tile or target falls within classification or identification range.</param>
/// <param name="DistanceInTiles">Discrete traversal step or hex distance from the sensor origin (-1 if unreachable).</param>
/// <param name="Domain">The primary surveillance domain used for this detection evaluation.</param>
/// <param name="ResolvedTier">The intelligence tier resolved by the sensor for this target or tile.</param>
public readonly record struct SensorCoverageResult(
    bool IsCovered,
    bool IsIdentified,
    int DistanceInTiles,
    SensorDomainFlags Domain,
    IntelligenceTier ResolvedTier)
{
    /// <summary>
    /// Empty or failed coverage result.
    /// </summary>
    public static readonly SensorCoverageResult None = new(
        IsCovered: false,
        IsIdentified: false,
        DistanceInTiles: -1,
        Domain: SensorDomainFlags.None,
        ResolvedTier: IntelligenceTier.Undetected);
}

/// <summary>
/// Immutable snapshot model capturing an <see cref="ISensorProvider"/>'s spatial geometry and telemetry state.
/// </summary>
/// <param name="CenterTile">Planetary tile where the sensor is positioned.</param>
/// <param name="DetectionRadiusInTiles">Maximum detection radius in WorldGrid hex tiles.</param>
/// <param name="IdentificationRadiusInTiles">Maximum identification radius in WorldGrid hex tiles.</param>
/// <param name="SigintPenetrationRadiusInTiles">Radius within which terrain masking is penetrated.</param>
/// <param name="Domain">Surveillance domain flags provided by this sensor.</param>
/// <param name="MaxTier">Highest intelligence tier resolvable by this sensor.</param>
/// <param name="IsActive">Whether the sensor is currently operational.</param>
/// <param name="IsStationary">Whether the sensor is fixed in place or mobile.</param>
/// <param name="PenetratesTerrainMasking">Whether the sensor ignores terrain elevation shadows.</param>
public readonly record struct SensorCoverageSnapshot(
    PlanetTile CenterTile,
    float DetectionRadiusInTiles,
    int IdentificationRadiusInTiles,
    int SigintPenetrationRadiusInTiles,
    SensorDomainFlags Domain,
    IntelligenceTier MaxTier,
    bool IsActive,
    bool IsStationary,
    bool PenetratesTerrainMasking)
{
    /// <summary>
    /// Creates a coverage snapshot from the specified sensor provider.
    /// </summary>
    /// <param name="provider">The source sensor provider.</param>
    /// <returns>A new <see cref="SensorCoverageSnapshot"/> reflecting the provider's current state.</returns>
    public static SensorCoverageSnapshot FromProvider(ISensorProvider provider)
    {
        if (provider == null)
        {
            return default;
        }

        return new SensorCoverageSnapshot(
            CenterTile: provider.SensorTile,
            DetectionRadiusInTiles: provider.DetectionRadiusInTiles,
            IdentificationRadiusInTiles: provider.IdentificationRadiusInTiles,
            SigintPenetrationRadiusInTiles: provider.SigintPenetrationRadiusInTiles,
            Domain: provider.SensorDomain,
            MaxTier: provider.MaxIntelligenceTier,
            IsActive: provider.IsSensorActive,
            IsStationary: provider.IsStationary,
            PenetratesTerrainMasking: provider.PenetratesTerrainMasking);
    }
}

/// <summary>
/// Contract implemented by any sensor source (colonies, caravans, listening posts, radar dishes, hydrophone arrays, satellites).
/// Provides standard query methods and data models for radar, visual, and sonar coverage without forcing callers to take
/// direct compile-time dependencies on domain implementations.
/// </summary>
public interface ISensorProvider
{
    /// <summary>
    /// The backing world object providing this sensor (e.g. Colony settlement, Caravan, or Radar facility), if any.
    /// </summary>
    WorldObject? Source { get; }

    /// <summary>
    /// Display label of the sensor installation or scouting unit.
    /// </summary>
    string SensorLabel { get; }

    /// <summary>
    /// Planetary tile where the sensor is positioned.
    /// </summary>
    PlanetTile SensorTile { get; }

    /// <summary>
    /// Maximum detection radius in WorldGrid hex tiles.
    /// </summary>
    float DetectionRadiusInTiles { get; }

    /// <summary>
    /// Maximum optical/electronic classification and identification radius in WorldGrid hex tiles.
    /// Within this inner horizon, targets are identified up to MaxIntelligenceTier.
    /// Returns 0 for sensors that cannot classify contacts (MaxIntelligenceTier &lt; Classified).
    /// </summary>
    int IdentificationRadiusInTiles => MaxIntelligenceTier >= IntelligenceTier.Classified && DetectionRadiusInTiles > 0f
        ? Mathf.Max(1, Mathf.RoundToInt(DetectionRadiusInTiles * 0.45f))
        : 0;

    /// <summary>
    /// The highest intelligence tier this sensor can resolve (e.g. basic lookouts can only provide Contact/Classified, whereas radar decoders can provide Analysed).
    /// </summary>
    IntelligenceTier MaxIntelligenceTier { get; }

    /// <summary>
    /// Whether the sensor is actively operational (e.g., powered, manned, not destroyed).
    /// </summary>
    bool IsSensorActive { get; }

    /// <summary>
    /// Whether this sensor is fixed in place (e.g. colony, listening post) or mobile (e.g. caravan, aerial scout).
    /// Used by sensory caching to skip redundant tile flood-filling.
    /// </summary>
    bool IsStationary { get; }

    /// <summary>
    /// Indicates whether this sensor represents an electronic, radar, or satellite system
    /// rather than biological lookouts, watchtowers, or field scouts.
    /// </summary>
    bool IsTechnological => false;

    /// <summary>
    /// Indicates whether this sensor can penetrate terrain masking (e.g. mountain shadows or deep canyons).
    /// </summary>
    bool PenetratesTerrainMasking => false;

    /// <summary>
    /// Maximum traversal ring distance within which this sensor can penetrate terrain masking.
    /// For phased radar arrays with SIGINT, this scales with the number of operational dishes wired to the mainframe.
    /// </summary>
    int SigintPenetrationRadiusInTiles => PenetratesTerrainMasking ? IdentificationRadiusInTiles : 0;

    /// <summary>
    /// Indicates whether this sensor is an oceanic sonar or hydrophone system.
    /// </summary>
    bool IsOceanicSonar => false;

    /// <summary>
    /// Indicates whether this sensor can detect and reveal stealth craft, camouflaged units, or hidden threats.
    /// Manned watchtowers with elevated sentries possess optical vantage to spot stealth approaches.
    /// </summary>
    bool CanRevealStealth => false;

    /// <summary>
    /// Primary surveillance domain (Visual, Radar, Sonar) represented by this provider.
    /// </summary>
    SensorDomainFlags SensorDomain => IsOceanicSonar
        ? SensorDomainFlags.Sonar
        : (IsTechnological ? SensorDomainFlags.Radar : SensorDomainFlags.Visual);

    /// <summary>
    /// Evaluates the traversal distance in planetary tiles from this sensor to the destination tile.
    /// Standard radar and visual sensors use WorldGrid distance, while oceanic sonar sensors route through
    /// connected water bodies.
    /// </summary>
    /// <param name="targetTile">The destination planetary tile to evaluate.</param>
    /// <param name="distance">When this method returns, contains the step or hex distance to the tile if within range; otherwise, -1.</param>
    /// <returns><see langword="true"/> if the tile was reached within detection range; otherwise, <see langword="false"/>.</returns>
    bool TryGetDistance(PlanetTile targetTile, out int distance) =>
        SensorDetectionUtility.TryGetDistance(this, targetTile, out distance);

    /// <summary>
    /// Evaluates whether this sensor provides active detection coverage for the specified planetary tile.
    /// </summary>
    /// <param name="targetTile">The destination planetary tile to evaluate.</param>
    /// <returns><see langword="true"/> if the tile is within active detection coverage; otherwise, <see langword="false"/>.</returns>
    bool CoversTile(PlanetTile targetTile)
    {
        if (!IsSensorActive || !targetTile.Valid)
        {
            return false;
        }

        return TryGetDistance(targetTile, out int dist) && dist <= Mathf.RoundToInt(DetectionRadiusInTiles);
    }

    /// <summary>
    /// Evaluates whether this sensor provides identification coverage (intelligence tier Classified or higher)
    /// for the specified planetary tile.
    /// </summary>
    /// <param name="targetTile">The destination planetary tile to evaluate.</param>
    /// <returns><see langword="true"/> if the tile is within active identification range; otherwise, <see langword="false"/>.</returns>
    bool IdentifiesTile(PlanetTile targetTile)
    {
        if (!IsSensorActive || !targetTile.Valid || MaxIntelligenceTier < IntelligenceTier.Classified)
        {
            return false;
        }

        int idRadius = IdentificationRadiusInTiles;
        if (idRadius <= 0)
        {
            return false;
        }

        return TryGetDistance(targetTile, out int dist) && dist <= idRadius;
    }

    /// <summary>
    /// Populates custom domain coverage for this sensor into the target collections.
    /// Standard sensors return <see langword="false"/> to delegate to default WorldGrid BFS traversal.
    /// Aquatic sonar providers implement specialized directional water-sector propagation without forcing direct dependencies on callers.
    /// </summary>
    /// <param name="outCoveredTileIds">Destination set to receive all planetary tile IDs within detection range.</param>
    /// <param name="outIdentifiedTileIds">Optional destination set to receive planetary tile IDs within identification range.</param>
    /// <returns><see langword="true"/> if specialized coverage was populated; otherwise, <see langword="false"/>.</returns>
    bool TryPopulateCoverage(HashSet<int> outCoveredTileIds, HashSet<int>? outIdentifiedTileIds)
    {
        if (!IsSensorActive || !SensorTile.Valid)
        {
            return false;
        }

        if (IsOceanicSonar)
        {
            int radiusSteps = Mathf.Max(1, Mathf.RoundToInt(DetectionRadiusInTiles));
            int idRadiusSteps = MaxIntelligenceTier >= IntelligenceTier.Classified ? IdentificationRadiusInTiles : 0;

            if (VigilanceModuleManager.SonarCoverageHook != null)
            {
                VigilanceModuleManager.SonarCoverageHook(SensorTile, radiusSteps, idRadiusSteps, outCoveredTileIds, outIdentifiedTileIds);
                return true;
            }

            if (SonarTraversalUtility.CanEvaluateWorldGrid())
            {
                SonarTraversalUtility.PopulateSonarCoverage(SensorTile, radiusSteps, idRadiusSteps, outCoveredTileIds, outIdentifiedTileIds);
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Evaluates complete coverage telemetry for the specified planetary tile.
    /// </summary>
    /// <param name="targetTile">The destination planetary tile to evaluate.</param>
    /// <returns>A <see cref="SensorCoverageResult"/> describing coverage status, identification, distance, and domain.</returns>
    SensorCoverageResult EvaluateCoverage(PlanetTile targetTile)
    {
        if (!IsSensorActive || !targetTile.Valid || !TryGetDistance(targetTile, out int dist))
        {
            return SensorCoverageResult.None;
        }

        int maxDetection = Mathf.RoundToInt(DetectionRadiusInTiles);
        if (dist > maxDetection)
        {
            return SensorCoverageResult.None;
        }

        int idRadius = IdentificationRadiusInTiles;
        bool isIdentified = MaxIntelligenceTier >= IntelligenceTier.Classified && idRadius > 0 && dist <= idRadius;
        IntelligenceTier tier = isIdentified
            ? MaxIntelligenceTier
            : (MaxIntelligenceTier >= IntelligenceTier.Contact ? IntelligenceTier.Contact : IntelligenceTier.Undetected);

        return new SensorCoverageResult(
            IsCovered: true,
            IsIdentified: isIdentified,
            DistanceInTiles: dist,
            Domain: SensorDomain,
            ResolvedTier: tier);
    }

    /// <summary>
    /// Evaluates complete coverage telemetry for the specified detectable target.
    /// </summary>
    /// <param name="target">The planetary target entity to evaluate.</param>
    /// <returns>A <see cref="SensorCoverageResult"/> describing coverage status, identification, distance, and domain.</returns>
    SensorCoverageResult EvaluateCoverage(IDetectableTarget target)
    {
        if (target == null || !target.CurrentTile.Valid)
        {
            return SensorCoverageResult.None;
        }

        return EvaluateCoverage(target.CurrentTile);
    }

    /// <summary>
    /// Captures an immutable snapshot of this sensor's current spatial geometry and telemetry.
    /// </summary>
    /// <returns>A <see cref="SensorCoverageSnapshot"/> reflecting current telemetry.</returns>
    SensorCoverageSnapshot GetCoverageSnapshot() => SensorCoverageSnapshot.FromProvider(this);

    /// <summary>
    /// Evaluates whether this sensor can detect the specified target, and returns the traversal distance if detected.
    /// Eliminates redundant TraversalDistanceBetween calculations during sensory sweeps.
    /// </summary>
    /// <param name="target">The detectable target to evaluate.</param>
    /// <param name="distance">When this method returns, contains the traversal distance if detected; otherwise, -1.</param>
    /// <returns><see langword="true"/> if the target is detected; otherwise, <see langword="false"/>.</returns>
    bool TryGetDetectionDistance(IDetectableTarget target, out int distance) =>
        SensorDetectionUtility.TryGetDetectionDistance(this, target, out distance);

    /// <summary>
    /// Evaluates whether this sensor can detect the specified target.
    /// </summary>
    /// <param name="target">The detectable target to evaluate.</param>
    /// <returns><see langword="true"/> if detected; otherwise, <see langword="false"/>.</returns>
    bool CanDetect(IDetectableTarget target) => TryGetDetectionDistance(target, out _);
}
