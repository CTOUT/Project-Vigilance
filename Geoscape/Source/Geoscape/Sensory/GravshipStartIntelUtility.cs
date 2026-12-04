using System;
using System.Collections.Generic;
using ProjectVigilance.Geoscape.Patches;
using ProjectVigilance.Geoscape.Rules;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace ProjectVigilance.Geoscape.Sensory;

/// <summary>
/// Seeds initial Explored Haze on the planetary surface when starting an Odyssey Orbital Relay
/// gravship campaign under Fog of War, bounded strictly by the gravship's traversable fuel and
/// launch range.
/// </summary>
public static class GravshipStartIntelUtility
{
    public const int DefaultCorridorRadius = 1;

    /// <summary>
    /// Selects a viable surface origin tile ID within <paramref name="traversableTileIds"/>,
    /// preferring tiles in the outer ascent band (40%–85% of <paramref name="maxRange"/>)
    /// to represent the gravship's diagonal climb to the orbital relay.
    /// </summary>
    public static int SelectAscentOriginTileId(
        int nadirTileId,
        IReadOnlyList<int> traversableTileIds,
        Func<int, bool> isLandable,
        Func<int, int, float> getDistanceBetweenTiles,
        float maxRange,
        Func<int, int> pickRandomIndex)
    {
        if (traversableTileIds == null || traversableTileIds.Count == 0 || isLandable == null || getDistanceBetweenTiles == null)
        {
            return -1;
        }

        float minPreferredDist = maxRange * 0.40f;
        float maxPreferredDist = maxRange * 0.85f;
        List<int> preferredCandidates = new();
        List<int> fallbackCandidates = new();

        for (int i = 0; i < traversableTileIds.Count; i++)
        {
            int tileId = traversableTileIds[i];
            if (tileId < 0 || !isLandable(tileId))
            {
                continue;
            }

            fallbackCandidates.Add(tileId);
            float dist = getDistanceBetweenTiles(nadirTileId, tileId);
            if (dist >= minPreferredDist && dist <= maxPreferredDist)
            {
                preferredCandidates.Add(tileId);
            }
        }

        List<int> pool = preferredCandidates.Count > 0 ? preferredCandidates : fallbackCandidates;
        if (pool.Count == 0)
        {
            return -1;
        }

        int idx = pickRandomIndex != null ? pickRandomIndex(pool.Count) : 0;
        if (idx < 0 || idx >= pool.Count)
        {
            idx = 0;
        }

        return pool[idx];
    }

    /// <summary>
    /// Computes a Haze-only ascent corridor from <paramref name="originTileId"/> to
    /// <paramref name="nadirTileId"/>, expanded by <paramref name="corridorRadius"/> steps and
    /// clamped strictly within <paramref name="traversableTileIds"/>.
    /// </summary>
    public static List<int> ComputeFlightPathCorridorTileIds(
        int nadirTileId,
        int originTileId,
        IReadOnlyCollection<int> traversableTileIds,
        Action<int, List<int>> getNeighborIds,
        Func<int, int, float> getDistanceBetweenTiles,
        int corridorRadius = DefaultCorridorRadius)
    {
        List<int> result = new();
        if (traversableTileIds == null || traversableTileIds.Count == 0 || getNeighborIds == null || getDistanceBetweenTiles == null)
        {
            return result;
        }

        HashSet<int> allowed = traversableTileIds as HashSet<int> ?? new HashSet<int>(traversableTileIds);
        if (!allowed.Contains(originTileId))
        {
            return result;
        }

        // Greedy-best-first / shortest-hop path from originTileId to nadirTileId within allowed tiles.
        List<int> path = new() { originTileId };
        HashSet<int> visited = new() { originTileId };
        List<int> neighbors = new(8);

        int current = originTileId;
        int maxSteps = Math.Max(4, allowed.Count);
        for (int step = 0; step < maxSteps && current != nadirTileId; step++)
        {
            neighbors.Clear();
            getNeighborIds(current, neighbors);

            int bestNext = -1;
            float bestDist = float.MaxValue;
            for (int i = 0; i < neighbors.Count; i++)
            {
                int nextId = neighbors[i];
                if (!allowed.Contains(nextId) || visited.Contains(nextId))
                {
                    continue;
                }

                float d = getDistanceBetweenTiles(nextId, nadirTileId);
                if (d < bestDist)
                {
                    bestDist = d;
                    bestNext = nextId;
                }
            }

            if (bestNext < 0)
            {
                break;
            }

            visited.Add(bestNext);
            path.Add(bestNext);
            current = bestNext;
        }

        HashSet<int> corridorSet = new(path);
        if (corridorRadius > 0)
        {
            Queue<(int tileId, int depth)> expandQueue = new();
            for (int i = 0; i < path.Count; i++)
            {
                expandQueue.Enqueue((path[i], 0));
            }

            while (expandQueue.Count > 0)
            {
                var (tileId, depth) = expandQueue.Dequeue();
                if (depth >= corridorRadius)
                {
                    continue;
                }

                neighbors.Clear();
                getNeighborIds(tileId, neighbors);
                int nextDepth = depth + 1;
                for (int i = 0; i < neighbors.Count; i++)
                {
                    int neighborId = neighbors[i];
                    if (allowed.Contains(neighborId) && corridorSet.Add(neighborId))
                    {
                        expandQueue.Enqueue((neighborId, nextDepth));
                    }
                }
            }
        }

        result.AddRange(corridorSet);
        return result;
    }

    internal static bool TrySeedOrbitalRelayStartIntel(SensoryManager sensory)
    {
        if (sensory == null ||
            !ModsConfig.OdysseyActive ||
            GeoscapeRules.VisibilityMode != VisibilityMode.FogOfWar ||
            GeoscapeRules.GravshipStartIntel == GravshipStartIntelMode.Obscured ||
            sensory.HasAnyExploredTile())
        {
            return false;
        }

        if (!TryFindStartingOrbitalRelayEngine(out Map? relayMap, out Building_GravEngine? engine) ||
            relayMap == null ||
            engine == null)
        {
            return false;
        }

        WorldGrid? grid = Find.WorldGrid;
        SurfaceLayer? surface = grid?.Surface;
        if (grid == null || surface == null)
        {
            return false;
        }

        PlanetTile originTile = relayMap.Tile;
        PlanetTile surfaceNadir = originTile.Layer == surface
            ? originTile
            : surface.GetClosestTile_NewTemp(originTile);
        if (!surfaceNadir.Valid)
        {
            return false;
        }

        int maxDist = GravshipLaunchTargeting_Patch.GetMaxLaunchDistanceForLayer(engine, surface);
        List<int> traversableTileIds = CollectTraversableSurfaceTileIds(surface, engine, originTile, surfaceNadir, maxDist);
        if (traversableTileIds.Count == 0)
        {
            return false;
        }

        GravshipStartIntelMode mode = GeoscapeRules.GravshipStartIntel;
        if (mode == GravshipStartIntelMode.FullRange)
        {
            return sensory.MarkTileIdsExploredAsHaze(traversableTileIds) > 0;
        }

        int ascentOriginTileId = SelectAscentOriginTileId(
            surfaceNadir.tileId,
            traversableTileIds,
            tileId => GravshipLaunchTargeting_Patch.IsTileLandableForGravship(new PlanetTile(tileId, surface)),
            (a, b) => grid.ApproxDistanceInTiles(new PlanetTile(a, surface), new PlanetTile(b, surface)),
            maxDist,
            count => Rand.Range(0, count));

        if (ascentOriginTileId < 0)
        {
            return false;
        }

        List<PlanetTile> tmpNeighbors = new(8);
        List<int> corridorTileIds = ComputeFlightPathCorridorTileIds(
            surfaceNadir.tileId,
            ascentOriginTileId,
            traversableTileIds,
            (tileId, outNeighbors) =>
            {
                tmpNeighbors.Clear();
                surface.GetTileNeighbors(new PlanetTile(tileId, surface), tmpNeighbors);
                for (int i = 0; i < tmpNeighbors.Count; i++)
                {
                    if (tmpNeighbors[i].Valid)
                    {
                        outNeighbors.Add(tmpNeighbors[i].tileId);
                    }
                }
            },
            (a, b) => grid.ApproxDistanceInTiles(new PlanetTile(a, surface), new PlanetTile(b, surface)),
            DefaultCorridorRadius);

        return corridorTileIds.Count > 0 && sensory.MarkTileIdsExploredAsHaze(corridorTileIds) > 0;
    }

    private static bool TryFindStartingOrbitalRelayEngine(out Map? relayMap, out Building_GravEngine? engine)
    {
        relayMap = null;
        engine = null;

        List<Map>? maps = Find.Maps;
        if (maps == null)
        {
            return false;
        }

        for (int i = 0; i < maps.Count; i++)
        {
            Map map = maps[i];
            if (!OdysseyGravshipTakeoff_Patch.IsTemporaryOrbitalRelayMap(map) || map.listerBuildings == null)
            {
                continue;
            }

            List<Building> buildings = map.listerBuildings.allBuildingsColonist;
            for (int j = 0; j < buildings.Count; j++)
            {
                if (buildings[j] is Building_GravEngine gravEngine && gravEngine.Spawned)
                {
                    relayMap = map;
                    engine = gravEngine;
                    return true;
                }
            }
        }

        return false;
    }

    private static List<int> CollectTraversableSurfaceTileIds(
        SurfaceLayer surface,
        Building_GravEngine engine,
        PlanetTile originTile,
        PlanetTile surfaceNadir,
        int maxDist)
    {
        List<int> result = new();
        List<PlanetTile> neighbors = new(8);
        Queue<(PlanetTile tile, int dist)> queue = new();
        HashSet<int> visited = new() { surfaceNadir.tileId };
        queue.Enqueue((surfaceNadir, 0));

        while (queue.Count > 0)
        {
            var (current, dist) = queue.Dequeue();
            if (GravshipLaunchTargeting_Patch.IsWithinGravshipFuelAndRange(engine, originTile, current))
            {
                result.Add(current.tileId);
            }

            if (dist >= maxDist)
            {
                continue;
            }

            neighbors.Clear();
            surface.GetTileNeighbors(current, neighbors);
            for (int i = 0; i < neighbors.Count; i++)
            {
                PlanetTile next = neighbors[i];
                if (next.Valid && visited.Add(next.tileId))
                {
                    queue.Enqueue((next, dist + 1));
                }
            }
        }

        return result;
    }
}
