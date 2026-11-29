using System;
using System.Collections.Generic;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace ProjectVigilance.Geoscape.Sensory;

/// <summary>
/// Utility methods managing starting site feedback, telemetry masking, hazard warning suppression,
/// and blind-landing biome filtering for uncharted worlds under Fog of War.
/// </summary>
public static class StartingSiteFeedbackUtility
{
    /// <summary>
    /// Maximum candidate tiles sampled from RimWorld's default starting-tile finder before falling
    /// back to a direct planetary surface scan for allowed biomes.
    /// </summary>
    public const int DefaultBiomeFilterMaxAttempts = 40;

    /// <summary>
    /// Canonical extreme biome defNames excluded by the "Exclude Extreme" quick preset.
    /// </summary>
    public static readonly string[] ExtremeBiomeDefNames =
    {
        "SeaIce",
        "IceSheet",
        "ExtremeDesert"
    };
    /// <summary>
    /// Ambiguous telemetry rejection displayed when a player attempts to embark on an unexplored/fogged tile
    /// that cannot physically support a colony (e.g. ocean, impassable mountains).
    /// Prevents 'sonar probing' coastlines and mountain chains prior to touchdown.
    /// </summary>
    public const string AmbiguousLandingRejectionMessage = "Unviable landing coordinates: Selected sector cannot support a colony drop.";

    /// <summary>
    /// Evaluates whether the specified planetary tile is explored under the active campaign rules.
    /// In FogOfWar mode, unexplored tiles return false. In PlanetarySurveillance and Omniscient modes, returns true.
    /// </summary>
    public static bool IsTileExplored(PlanetTile tile)
    {
        if (SensoryManager.IsExploredOverride != null)
        {
            return SensoryManager.IsExploredOverride(tile);
        }

        if (GeoscapeRules.VisibilityMode != VisibilityMode.FogOfWar)
        {
            return true;
        }

        if (!tile.Valid)
        {
            return false;
        }

        if (SensoryManager.Instance != null)
        {
            return SensoryManager.Instance.IsTileIdExplored(tile.tileId);
        }

        return false;
    }

    /// <summary>
    /// Determines whether explicit terrain rejection reasons (such as "Cannot land on ocean" or
    /// "Cannot land on impassable mountains") should be masked with ambiguous telemetry feedback.
    /// </summary>
    public static bool ShouldMaskRejectionReason(PlanetTile tile)
    {
        if (!tile.Valid || GeoscapeRules.VisibilityMode != VisibilityMode.FogOfWar)
        {
            return false;
        }

        return !IsTileExplored(tile);
    }

    /// <summary>
    /// Determines whether settlement confirmation dialogs (warning about extreme temperatures, toxic pollution,
    /// or harsh biomes) should be suppressed so the landing proceeds blind into the unknown sector.
    /// </summary>
    public static bool ShouldSuppressHazardConfirmation(PlanetTile tile)
    {
        if (!tile.Valid || GeoscapeRules.VisibilityMode != VisibilityMode.FogOfWar)
        {
            return false;
        }

        return !IsTileExplored(tile);
    }

    /// <summary>
    /// Returns all naturally generating, settleable biomes sorted by display label.
    /// </summary>
    public static List<BiomeDef> GetSettleableBiomes()
    {
        List<BiomeDef> result = new();
        List<BiomeDef>? allBiomes = DefDatabase<BiomeDef>.AllDefsListForReading;
        if (allBiomes == null)
        {
            return result;
        }

        for (int i = 0; i < allBiomes.Count; i++)
        {
            BiomeDef biome = allBiomes[i];
            if (biome != null && biome.canBuildBase && biome.generatesNaturally && !biome.impassable)
            {
                result.Add(biome);
            }
        }

        result.Sort((a, b) => string.Compare(
            a.LabelCap.ToString(),
            b.LabelCap.ToString(),
            StringComparison.OrdinalIgnoreCase));
        return result;
    }

    /// <summary>
    /// Returns true if the given biome defName is excluded from blind-landing selection.
    /// </summary>
    public static bool IsBiomeExcludedForBlindLanding(
        string? biomeDefName,
        IReadOnlyCollection<string>? excludedBiomes = null)
    {
        if (string.IsNullOrEmpty(biomeDefName))
        {
            return false;
        }

        IReadOnlyCollection<string>? excluded = excludedBiomes ?? GeoscapeMod.Settings?.blindLandingExcludedBiomes;
        if (excluded == null || excluded.Count == 0)
        {
            return false;
        }

        foreach (string entry in excluded)
        {
            if (string.Equals(entry, biomeDefName, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Returns true if every settleable biome in the provided list (or loaded DefDatabase) is excluded.
    /// When no settleable biomes are loaded (e.g., headless unit tests), returns false.
    /// </summary>
    public static bool AreAllSettleableBiomesExcluded(
        IReadOnlyCollection<string>? excludedBiomes = null,
        IReadOnlyList<string>? settleableBiomeDefNames = null)
    {
        IReadOnlyCollection<string>? excluded = excludedBiomes ?? GeoscapeMod.Settings?.blindLandingExcludedBiomes;
        if (excluded == null || excluded.Count == 0)
        {
            return false;
        }

        if (settleableBiomeDefNames != null)
        {
            if (settleableBiomeDefNames.Count == 0)
            {
                return false;
            }

            for (int i = 0; i < settleableBiomeDefNames.Count; i++)
            {
                if (!IsBiomeExcludedForBlindLanding(settleableBiomeDefNames[i], excluded))
                {
                    return false;
                }
            }

            return true;
        }

        List<BiomeDef> settleable = GetSettleableBiomes();
        if (settleable.Count == 0)
        {
            return false;
        }

        for (int i = 0; i < settleable.Count; i++)
        {
            if (!IsBiomeExcludedForBlindLanding(settleable[i].defName, excluded))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Selects a viable random starting tile while respecting the player's blind-landing biome filter.
    /// Keeps coordinates, neighbouring tiles, and map previews strictly hidden.
    /// If all settleable biomes are excluded, treats all biomes as enabled. If RimWorld's temperate-biased
    /// RandomStartingTile() yields no allowed biome, scans the surface grid directly so rare, harsh,
    /// or modded biomes remain selectable.
    /// </summary>
    public static PlanetTile PickBlindLandingStartingTile(
        int maxAttempts = DefaultBiomeFilterMaxAttempts,
        Func<PlanetTile>? candidateProvider = null,
        Func<PlanetTile, string?>? biomeDefNameResolver = null,
        IReadOnlyCollection<string>? excludedBiomes = null,
        Func<HashSet<string>, PlanetTile>? worldScanProvider = null,
        IReadOnlyList<string>? settleableBiomeDefNames = null)
    {
        Func<PlanetTile> nextCandidate = candidateProvider ?? (() => TileFinder.RandomStartingTile());
        IReadOnlyCollection<string>? excluded = excludedBiomes ?? GeoscapeMod.Settings?.blindLandingExcludedBiomes;
        if (excluded == null || excluded.Count == 0)
        {
            return nextCandidate();
        }

        if (AreAllSettleableBiomesExcluded(excluded, settleableBiomeDefNames))
        {
            Log.Warning("[Project Vigilance] All settleable biomes are excluded in Drop-Zone Biome Filter; treating all biomes as enabled.");
            return nextCandidate();
        }

        HashSet<string> excludedSet = new(excluded, StringComparer.OrdinalIgnoreCase);
        Func<PlanetTile, string?> resolveBiome = biomeDefNameResolver ?? ResolveTileBiomeDefName;
        int attempts = Math.Max(1, maxAttempts);
        PlanetTile fallback = PlanetTile.Invalid;

        for (int i = 0; i < attempts; i++)
        {
            PlanetTile candidate = nextCandidate();
            if (!candidate.Valid)
            {
                continue;
            }

            if (!fallback.Valid)
            {
                fallback = candidate;
            }

            string? biomeDefName = resolveBiome(candidate);
            if (string.IsNullOrEmpty(biomeDefName) || !excludedSet.Contains(biomeDefName))
            {
                return candidate;
            }
        }

        // RimWorld's TileFinder.RandomStartingTile() strongly favours temperate biomes and will never
        // return harsh, cold, arid, or exotic biomes. Scan the planet surface directly for valid allowed tiles.
        Func<HashSet<string>, PlanetTile> scanWorld = worldScanProvider ?? FindAllowedStartingTileOnSurface;
        PlanetTile scannedTile = scanWorld(excludedSet);
        if (scannedTile.Valid)
        {
            return scannedTile;
        }

        if (fallback.Valid)
        {
            Log.Warning($"[Project Vigilance] Blind landing biome filter found no unexcluded biome on this planet; falling back to valid tile {fallback}.");
        }

        return fallback;
    }

    private static PlanetTile FindAllowedStartingTileOnSurface(HashSet<string> excludedSet)
    {
        SurfaceLayer? surface = Find.WorldGrid?.Surface;
        if (surface == null)
        {
            return PlanetTile.Invalid;
        }

        int tilesCount = surface.TilesCount;
        PlanetTile chosen = PlanetTile.Invalid;
        int matchCount = 0;

        for (int i = 0; i < tilesCount; i++)
        {
            Tile? worldTile = surface[i];
            BiomeDef? biome = worldTile?.PrimaryBiome;
            if (biome == null || !biome.canBuildBase || biome.impassable)
            {
                continue;
            }

            if (excludedSet.Contains(biome.defName))
            {
                continue;
            }

            PlanetTile candidate = new(i, surface);
            if (!TileFinder.IsValidTileForNewSettlement(candidate, null, false))
            {
                continue;
            }

            matchCount++;
            if (Rand.Range(0, matchCount) == 0)
            {
                chosen = candidate;
            }
        }

        return chosen;
    }

    private static string? ResolveTileBiomeDefName(PlanetTile tile)
    {
        if (!tile.Valid || Find.WorldGrid == null)
        {
            return null;
        }

        Tile? worldTile = Find.WorldGrid[tile];
        return worldTile?.PrimaryBiome?.defName;
    }
}
