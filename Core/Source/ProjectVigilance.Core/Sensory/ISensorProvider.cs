using System;
using RimWorld.Planet;
using UnityEngine;

namespace ProjectVigilance.Geoscape.Sensory;

/// <summary>
/// Discrete surveillance domains capable of covering Geoscape tiles and detecting contacts.
/// </summary>
[Flags]
public enum SensorDomainFlags
{
    None = 0,
    Visual = 1 << 0,
    Radar = 1 << 1,
    Sonar = 1 << 2
}

/// <summary>
/// Contract implemented by any sensor source (colonies, caravans, listening posts, radar dishes).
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
    /// Evaluates whether this sensor can detect the specified target, and returns the traversal distance if detected.
    /// Eliminates redundant TraversalDistanceBetween calculations during sensory sweeps.
    /// </summary>
    bool TryGetDetectionDistance(IDetectableTarget target, out int distance) =>
        SensorDetectionUtility.TryGetDetectionDistance(this, target, out distance);

    /// <summary>
    /// Evaluates whether this sensor can detect the specified target.
    /// </summary>
    bool CanDetect(IDetectableTarget target) => TryGetDetectionDistance(target, out _);
}
