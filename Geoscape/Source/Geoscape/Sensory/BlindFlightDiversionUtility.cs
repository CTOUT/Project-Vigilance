using System;
using System.Collections.Generic;
using RimWorld.Planet;

namespace ProjectVigilance.Geoscape.Sensory;

/// <summary>
/// Craft-agnostic nearest-viable landing tile resolver for blind launches into shrouded (Fog of War)
/// surface tiles. Performs bounded BFS outward from the player's chosen tile (keyed by int tileId
/// per Rule 14) and selects the closest landable tile that stays strictly within the vessel's fuel
/// and launch range.
/// </summary>
public static class BlindFlightDiversionUtility
{
    public const int DefaultMaxSearchRadius = 24;

    public static PlanetTile ResolveNearestViableLandingTile(
        PlanetTile targetTile,
        Func<PlanetTile, bool> isViableAndWithinFuelRange,
        Action<PlanetTile, List<PlanetTile>> getNeighbors,
        int maxSearchRadius,
        out bool wasDiverted)
    {
        wasDiverted = false;
        if (!targetTile.Valid || isViableAndWithinFuelRange == null)
        {
            return PlanetTile.Invalid;
        }

        if (isViableAndWithinFuelRange(targetTile))
        {
            return targetTile;
        }

        if (getNeighbors == null || maxSearchRadius <= 0)
        {
            return PlanetTile.Invalid;
        }

        HashSet<int> visitedTileIds = new() { targetTile.tileId };
        Queue<(PlanetTile Tile, int Distance)> frontier = new();
        frontier.Enqueue((targetTile, 0));
        List<PlanetTile> neighbors = new(8);

        while (frontier.Count > 0)
        {
            (PlanetTile current, int dist) = frontier.Dequeue();
            if (dist >= maxSearchRadius)
            {
                continue;
            }

            neighbors.Clear();
            getNeighbors(current, neighbors);
            int nextDist = dist + 1;

            for (int i = 0; i < neighbors.Count; i++)
            {
                PlanetTile neighbor = neighbors[i];
                if (!neighbor.Valid || !visitedTileIds.Add(neighbor.tileId))
                {
                    continue;
                }

                if (isViableAndWithinFuelRange(neighbor))
                {
                    wasDiverted = true;
                    return neighbor;
                }

                if (nextDist < maxSearchRadius)
                {
                    frontier.Enqueue((neighbor, nextDist));
                }
            }
        }

        return PlanetTile.Invalid;
    }
}
