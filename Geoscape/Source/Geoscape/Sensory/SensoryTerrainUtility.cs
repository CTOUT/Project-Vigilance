using RimWorld.Planet;
using Verse;

namespace ProjectVigilance.Geoscape.Sensory;

/// <summary>
/// Utility methods for evaluating planetary terrain elevation, hilliness, vantage bonuses,
/// and tactical terrain masking under Model B+ ("Vantage &amp; Masking").
/// </summary>
public static class SensoryTerrainUtility
{
    /// <summary>
    /// Optional override for target masking evaluation in tests / benchmarks without world grid.
    /// </summary>
    public static System.Func<PlanetTile, bool>? TargetMaskedOverride { get; set; }

    /// <summary>
    /// Optional override for vantage bonus evaluation in tests / benchmarks without world grid.
    /// </summary>
    public static System.Func<PlanetTile, int>? VantageBonusOverride { get; set; }

    /// <summary>
    /// Optional override for tile elevation evaluation in tests / benchmarks without world grid.
    /// </summary>
    public static System.Func<PlanetTile, float>? TileElevationOverride { get; set; }

    /// <summary>
    /// Evaluation models for comparing optical vantage scaling across topography and elevation.
    /// </summary>
    public enum VantageModel
    {
        /// <summary>Current locked Model B+ baseline: vantage determined solely by Hilliness enum.</summary>
        HillinessOnly = 0,

        /// <summary>Altitude threshold model: topography bonus gated by an altitude cutoff (default 500m).</summary>
        AltitudeThreshold = 1,

        /// <summary>Dual-factor plateau-aware model: dampens low hills and awards high plateaus (> 1500m).</summary>
        PlateauAware = 2,

        /// <summary>Stepped altitude tier model with local relief modifier.</summary>
        SteppedTier = 3
    }

    /// <summary>
    /// Active vantage evaluation model. Defaults to HillinessOnly for 100% backward compatibility.
    /// </summary>
    public static VantageModel ActiveVantageModel { get; set; } = VantageModel.HillinessOnly;

    /// <summary>
    /// Attempts to safely retrieve planetary elevation in meters for a tile.
    /// Returns 0f and false if tile or world grid is uninitialized.
    /// </summary>
    public static bool TryGetElevation(PlanetTile tile, out float elevation)
    {
        if (TileElevationOverride != null)
        {
            elevation = TileElevationOverride(tile);
            return true;
        }

        if (!tile.Valid || Find.World?.grid == null)
        {
            elevation = 0f;
            return false;
        }

        try
        {
            Tile tileData = tile.Tile;
            if (tileData != null)
            {
                elevation = tileData.elevation;
                return true;
            }
        }
        catch
        {
            // Defensive guard for mock/test environments
        }

        elevation = 0f;
        return false;
    }

    /// <summary>
    /// Evaluates vantage bonus using strictly the current Hilliness-only baseline model.
    /// Flat: +0, SmallHills: +1, LargeHills: +2, Mountainous / Impassable: +3.
    /// </summary>
    public static int GetVantageBonusHillinessOnly(Hilliness hilliness)
    {
        return hilliness switch
        {
            Hilliness.SmallHills => 1,
            Hilliness.LargeHills => 2,
            Hilliness.Mountainous => 3,
            Hilliness.Impassable => 3,
            _ => 0
        };
    }

    /// <summary>
    /// Evaluates vantage bonus using an altitude threshold (default 500m).
    /// Low-elevation relief below threshold receives reduced vantage (+0 for small hills, +1 for large hills, +2 for mountains).
    /// Terrain at or above the altitude threshold receives full topography bonus.
    /// Sub-sea level terrain (elevation &lt; 0m) receives zero vantage.
    /// </summary>
    public static int GetVantageBonusAltitudeThreshold(Hilliness hilliness, float elevation, float altitudeThreshold = 500f)
    {
        if (elevation < 0f)
        {
            return 0;
        }

        if (elevation < altitudeThreshold)
        {
            return hilliness switch
            {
                Hilliness.SmallHills => 0,
                Hilliness.LargeHills => 1,
                Hilliness.Mountainous => 2,
                Hilliness.Impassable => 2,
                _ => 0
            };
        }

        return hilliness switch
        {
            Hilliness.SmallHills => 1,
            Hilliness.LargeHills => 2,
            Hilliness.Mountainous => 3,
            Hilliness.Impassable => 3,
            _ => 0
        };
    }

    /// <summary>
    /// Evaluates vantage bonus with dual altitude gating:
    /// 1. Lowland hills (&lt; 500m) are damped (SmallHills: 0, LargeHills: 1, Mountainous: 2).
    /// 2. Expansive high-altitude plateaus (Flat but elevation &gt;= 1500m) receive +1 ring optical horizon.
    /// 3. Standard and high alpine peaks receive full or elevated vantage, capped at +3 rings.
    /// </summary>
    public static int GetVantageBonusPlateauAware(
        Hilliness hilliness,
        float elevation,
        float altitudeThreshold = 500f,
        float plateauThreshold = 1500f,
        bool capAtModelBMax = true)
    {
        if (elevation < 0f)
        {
            return 0;
        }

        // High plateau edge case: Flat ground at extreme elevation (> 1500m) provides expansive panoramic visual horizon
        if (hilliness == Hilliness.Flat)
        {
            return elevation >= plateauThreshold ? 1 : 0;
        }

        // Low-elevation hills edge case: Coastal hills near sea level lack long-range vantage
        if (elevation < altitudeThreshold)
        {
            return hilliness switch
            {
                Hilliness.SmallHills => 0,
                Hilliness.LargeHills => 1,
                Hilliness.Mountainous => 2,
                Hilliness.Impassable => 2,
                _ => 0
            };
        }

        int bonus = hilliness switch
        {
            Hilliness.SmallHills => elevation >= plateauThreshold ? 2 : 1,
            Hilliness.LargeHills => elevation >= plateauThreshold ? 3 : 2,
            Hilliness.Mountainous => elevation >= 2000f ? 4 : 3,
            Hilliness.Impassable => elevation >= 2000f ? 4 : 3,
            _ => 0
        };

        return capAtModelBMax ? System.Math.Min(3, bonus) : bonus;
    }

    /// <summary>
    /// Evaluates vantage bonus using stepped elevation tiers combined with local relief:
    /// Tier 0 (&lt; 500m): +0 base
    /// Tier 1 (500m - 1200m): +1 base
    /// Tier 2 (1200m - 2000m): +2 base
    /// Tier 3 (&gt;= 2000m): +3 base
    /// Local relief adds +1 for LargeHills / Mountainous, capped at 3 rings.
    /// </summary>
    public static int GetVantageBonusSteppedTier(Hilliness hilliness, float elevation)
    {
        if (elevation < 0f)
        {
            return 0;
        }

        int tier = elevation switch
        {
            >= 2000f => 3,
            >= 1200f => 2,
            >= 500f => 1,
            _ => 0
        };

        int relief = hilliness switch
        {
            Hilliness.LargeHills => 1,
            Hilliness.Mountainous => 1,
            Hilliness.Impassable => 1,
            _ => 0
        };

        return System.Math.Min(3, tier + relief);
    }

    /// <summary>
    /// Calculates the radial traversal-ring vantage bonus granted to optical or forward sensors
    /// stationed on elevated topography.
    /// Flat: +0 rings (baseline).
    /// SmallHills: +1 ring.
    /// LargeHills: +2 rings.
    /// Mountainous / Impassable: +3 rings.
    /// </summary>
    public static int GetVantageBonus(PlanetTile tile)
    {
        if (VantageBonusOverride != null)
        {
            return VantageBonusOverride(tile);
        }

        if (!tile.Valid || Find.World?.grid == null)
        {
            return 0;
        }

        Tile tileData = tile.Tile;
        if (tileData == null)
        {
            return 0;
        }

        if (ActiveVantageModel == VantageModel.HillinessOnly)
        {
            return GetVantageBonusHillinessOnly(tileData.hilliness);
        }

        float elevation = TileElevationOverride?.Invoke(tile) ?? tileData.elevation;

        return ActiveVantageModel switch
        {
            VantageModel.AltitudeThreshold => GetVantageBonusAltitudeThreshold(tileData.hilliness, elevation, 500f),
            VantageModel.PlateauAware => GetVantageBonusPlateauAware(tileData.hilliness, elevation, 500f, 1500f, true),
            VantageModel.SteppedTier => GetVantageBonusSteppedTier(tileData.hilliness, elevation),
            _ => GetVantageBonusHillinessOnly(tileData.hilliness)
        };
    }

    /// <summary>
    /// Calculates the radial traversal-ring identification vantage bonus granted to sensors
    /// stationed on elevated topography.
    /// Flat: +0 rings (baseline).
    /// SmallHills / LargeHills: +1 ring.
    /// Mountainous / Impassable: +2 rings.
    /// </summary>
    public static int GetIdentificationVantageBonus(int vantageBonus)
    {
        return vantageBonus switch
        {
            >= 3 => 2,
            >= 1 => 1,
            _ => 0
        };
    }

    /// <summary>
    /// Evaluates whether a target tile provides tactical terrain masking against identification.
    /// Incursions travelling through rugged Mountainous or Impassable terrain navigate deep valleys
    /// and canyons, delaying full optical/electronic classification until they exit into foothills or plains,
    /// or unless scanned by an installation with terrain penetration capabilities (Spacer Phased Array + SIGINT).
    /// </summary>
    public static bool IsTargetMasked(PlanetTile tile)
    {
        if (TargetMaskedOverride != null)
        {
            return TargetMaskedOverride(tile);
        }

        if (!tile.Valid || Find.World?.grid == null)
        {
            return false;
        }

        Tile tileData = tile.Tile;
        if (tileData == null)
        {
            return false;
        }

        return tileData.hilliness == Hilliness.Mountainous || tileData.hilliness == Hilliness.Impassable;
    }

    /// <summary>
    /// Evaluates the resulting intelligence tier granted by a sensor against a target
    /// at a given traversal ring distance, accounting for identification radius,
    /// tactical terrain masking, and penetration capabilities.
    /// </summary>
    public static IntelligenceTier EvaluateSensorTier(ISensorProvider sensor, int travDist, bool isTargetMasked)
    {
        int idSteps = sensor.IdentificationRadiusInTiles;
        if (idSteps > 0 && travDist <= idSteps)
        {
            int sigintRadius = sensor.SigintPenetrationRadiusInTiles;
            bool penetratesMasking = sensor.PenetratesTerrainMasking && (sigintRadius <= 0 || travDist <= sigintRadius);

            // Close-range sightlines (travDist <= 1, immediate hex and adjacent) cannot be concealed by mountain masking.
            // Distant rugged valleys (travDist > 1) delay classification until entering open ground or penetrated by SIGINT.
            if (isTargetMasked && !penetratesMasking && travDist > 1)
            {
                return (sensor.MaxIntelligenceTier >= IntelligenceTier.Contact)
                    ? IntelligenceTier.Contact
                    : sensor.MaxIntelligenceTier;
            }

            // If the sensor relies on SIGINT correlator bandwidth for Analysed tier, but the target lies beyond
            // that correlator radius (e.g. distance 15 with a 10-ring SIGINT radius), fall back to Classified tier.
            if (sensor.MaxIntelligenceTier == IntelligenceTier.Analysed && sigintRadius > 0 && travDist > sigintRadius)
            {
                return IntelligenceTier.Classified;
            }

            return sensor.MaxIntelligenceTier;
        }

        return (sensor.MaxIntelligenceTier >= IntelligenceTier.Contact)
            ? IntelligenceTier.Contact
            : IntelligenceTier.Suspected;
    }
}

