using System;
using System.Collections.Generic;
using ProjectVigilance.Core.Localization;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace ProjectVigilance.Geoscape.Landing;

/// <summary>
/// Domain validator computing landing footprint clearance, hazard detection, and validity reports
/// for Odyssey gravships based on physical dimensions, rotation, terrain topography, and map entities.
/// </summary>
public static class GravshipFootprintValidator
{
    /// <summary>
    /// Computes candidate map cells covered by a gravship with specified dimensions centered on a target cell.
    /// </summary>
    public static List<IntVec3> GetFootprintCells(IntVec3 candidateCell, IntVec2 dimensions, Rot4 rotation)
    {
        int width = rotation.IsHorizontal ? dimensions.z : dimensions.x;
        int length = rotation.IsHorizontal ? dimensions.x : dimensions.z;
        CellRect rect = CellRect.CenteredOn(candidateCell, width, length);

        var cells = new List<IntVec3>(rect.Area);
        foreach (IntVec3 c in rect)
        {
            cells.Add(c);
        }
        return cells;
    }

    /// <summary>
    /// Computes candidate map cells from a local relative offset collection rooted at a target cell.
    /// </summary>
    public static List<IntVec3> GetFootprintCells(IntVec3 root, Rot4 rotation, IEnumerable<IntVec3> localOffsets)
    {
        var cells = new List<IntVec3>();
        if (localOffsets == null)
        {
            return cells;
        }

        foreach (IntVec3 offset in localOffsets)
        {
            IntVec3 rotated = offset.RotatedBy(rotation);
            cells.Add(root + rotated);
        }
        return cells;
    }

    /// <summary>
    /// Computes the actual substructure footprint cells of an Odyssey gravship rooted at candidate coordinates.
    /// </summary>
    public static List<IntVec3> GetGravshipFootprintCells(Gravship gravship, IntVec3 root, Rot4? rotationOverride = null)
    {
        if (gravship == null)
        {
            return new List<IntVec3> { root };
        }

        Rot4 rot = rotationOverride ?? gravship.Rotation;
        try
        {
            if (gravship.Foundations != null && gravship.Foundations.Count > 0)
            {
                return GetFootprintCells(root, rot, gravship.Foundations.Keys);
            }
        }
        catch (NullReferenceException)
        {
        }

        CellRect bounds = default;
        try
        {
            bounds = gravship.Bounds;
        }
        catch (NullReferenceException)
        {
        }

        IntVec2 size = bounds.Size;
        if (size.x <= 0 || size.z <= 0)
        {
            size = new IntVec2(5, 5);
        }

        return GetFootprintCells(root, size, rot);
    }

    /// <summary>
    /// Extracts thruster exhaust exclusion zone cells for a gravship at the target landing position.
    /// </summary>
    public static List<IntVec3> GetThrusterExclusionCells(Gravship gravship, IntVec3 root, Rot4? rotationOverride = null)
    {
        var result = new List<IntVec3>();
        try
        {
            if (gravship?.ThrusterPlacements == null)
            {
                return result;
            }
        }
        catch (NullReferenceException)
        {
            return result;
        }

        Rot4 shipRot = rotationOverride ?? gravship.Rotation;
        var tmpZone = new List<IntVec3>();

        foreach (KeyValuePair<Thing, PositionData.Data> kvp in gravship.ThrusterPlacements)
        {
            Thing thing = kvp.Key;
            PositionData.Data data = kvp.Value;
            CompProperties_GravshipThruster? comp = thing?.def?.GetCompProperties<CompProperties_GravshipThruster>();
            if (comp == null)
            {
                continue;
            }

            tmpZone.Clear();
            Rot4 thrusterRot = new Rot4((data.rotation.AsInt + shipRot.AsInt) % 4);
            IntVec3 localPos = data.local.RotatedBy(shipRot);
            comp.GetExclusionZone(localPos, thrusterRot, ref tmpZone);

            for (int i = 0; i < tmpZone.Count; i++)
            {
                result.Add(root + tmpZone[i]);
            }
        }

        return result;
    }

    /// <summary>
    /// Validates a single candidate map cell against terrain slope, obstacles, structures, water/void hazards, and entities.
    /// </summary>
    public static GravshipCellHazardRecord ValidateCell(Map? map, IntVec3 cell, ClearanceValidationOptions? options = null)
    {
        options ??= ClearanceValidationOptions.Default;

        // 1. Map bounds
        if (map == null || !cell.InBounds(map))
        {
            return new GravshipCellHazardRecord(cell, GravshipClearanceStatus.OutOfBounds);
        }

        // 2. Map edge no-build zone
        bool inNoBuildArea;
        try
        {
            inNoBuildArea = cell.InNoBuildEdgeArea(map);
        }
        catch (NullReferenceException)
        {
            int edgeMargin = Math.Min(10, Math.Max(1, Math.Min(map.Size.x, map.Size.z) / 10));
            inNoBuildArea = !cell.InBounds(map, edgeMargin);
        }

        if (inNoBuildArea || (options.MinEdgeDistance > 1 && !cell.InBounds(map, options.MinEdgeDistance)))
        {
            return new GravshipCellHazardRecord(cell, GravshipClearanceStatus.NoBuildZone);
        }

        // 3. Map landing blockers
        if (map.landingBlockers != null)
        {
            for (int i = 0; i < map.landingBlockers.Count; i++)
            {
                if (map.landingBlockers[i].Contains(cell))
                {
                    return new GravshipCellHazardRecord(cell, GravshipClearanceStatus.BlockedByLandingBlocker);
                }
            }
        }

        // 4. Roof obstruction (overhead mountain or constructed roof)
        if (!options.AllowRoofs && cell.Roofed(map))
        {
            RoofDef? roof = cell.GetRoof(map);
            return new GravshipCellHazardRecord(cell, GravshipClearanceStatus.Roofed)
            {
                Roof = roof
            };
        }

        // 5. Fog of War obstruction
        if (!options.AllowFoggedCells && cell.Fogged(map))
        {
            return new GravshipCellHazardRecord(cell, GravshipClearanceStatus.Fogged);
        }

        // 6. Water or Void hazards
        TerrainDef? terrain = map.terrainGrid != null ? map.terrainGrid.TopTerrainAt(cell) : cell.GetTerrain(map);
        if (IsWaterOrVoidHazard(terrain))
        {
            return new GravshipCellHazardRecord(cell, GravshipClearanceStatus.WaterOrVoid)
            {
                Terrain = terrain
            };
        }

        // 7. Terrain slope & natural cliffs
        Building? edifice = cell.GetEdifice(map);
        if (IsTerrainSlopeHazard(map, cell, terrain, edifice))
        {
            return new GravshipCellHazardRecord(cell, GravshipClearanceStatus.TerrainSlope)
            {
                Terrain = terrain,
                BlockingThing = edifice
            };
        }

        // 8. Entities, static obstacles, and structures
        List<Thing>? thingList = cell.GetThingList(map);
        if (thingList != null && thingList.Count > 0)
        {
            // (a) Entities within landing footprint (pawns, animals, mechanoids)
            if (!options.AllowEntities)
            {
                for (int i = 0; i < thingList.Count; i++)
                {
                    Thing t = thingList[i];
                    if (t is Pawn pawn)
                    {
                        bool isDead = false;
                        try
                        {
                            isDead = pawn.Dead;
                        }
                        catch
                        {
                            isDead = false;
                        }

                        if (!isDead)
                        {
                            return new GravshipCellHazardRecord(cell, GravshipClearanceStatus.Entity)
                            {
                                Terrain = terrain,
                                BlockingThing = pawn
                            };
                        }
                    }
                }
            }

            // (b) Static natural/ancient obstacles (steam geysers, ruins, monoliths, mineables)
            for (int i = 0; i < thingList.Count; i++)
            {
                Thing t = thingList[i];
                if (IsStaticObstacleHazard(t))
                {
                    return new GravshipCellHazardRecord(cell, GravshipClearanceStatus.StaticObstacle)
                    {
                        Terrain = terrain,
                        BlockingThing = t
                    };
                }
            }

            // (c) Constructed buildings, walls, turrets, and player structures
            for (int i = 0; i < thingList.Count; i++)
            {
                Thing t = thingList[i];
                if (IsStructureHazard(t))
                {
                    return new GravshipCellHazardRecord(cell, GravshipClearanceStatus.Structure)
                    {
                        Terrain = terrain,
                        BlockingThing = t
                    };
                }
            }
        }

        // 9. Terrain substructure buildability check
        if (TerrainDefOf.Substructure != null)
        {
            if (!GenConstruct.CanBuildOnTerrain(TerrainDefOf.Substructure, cell, map, Rot4.North))
            {
                if (terrain != null && (terrain.IsWater || terrain.defName.Contains("Space")))
                {
                    return new GravshipCellHazardRecord(cell, GravshipClearanceStatus.WaterOrVoid)
                    {
                        Terrain = terrain
                    };
                }

                return new GravshipCellHazardRecord(cell, GravshipClearanceStatus.TerrainSlope)
                {
                    Terrain = terrain
                };
            }
        }

        // Cell is completely clear
        return new GravshipCellHazardRecord(cell, GravshipClearanceStatus.Valid)
        {
            Terrain = terrain
        };
    }

    /// <summary>
    /// Validates an entire candidate landing footprint based on rectangular gravship dimensions.
    /// </summary>
    public static GravshipFootprintClearanceReport ValidateCandidateLocation(
        Map map,
        IntVec3 candidateCell,
        Rot4 rotation,
        IntVec2 dimensions,
        ClearanceValidationOptions? options = null)
    {
        List<IntVec3> footprintCells = GetFootprintCells(candidateCell, dimensions, rotation);
        return ValidateCellsInternal(map, candidateCell, rotation, dimensions, footprintCells, null, options);
    }

    /// <summary>
    /// Validates an entire candidate landing footprint from explicit local cell offsets.
    /// </summary>
    public static GravshipFootprintClearanceReport ValidateCandidateLocation(
        Map map,
        IntVec3 candidateCell,
        Rot4 rotation,
        IEnumerable<IntVec3> localOffsets,
        ClearanceValidationOptions? options = null)
    {
        List<IntVec3> footprintCells = GetFootprintCells(candidateCell, rotation, localOffsets);
        CellRect bounds = CellRect.FromLimits(
            MinX(footprintCells, candidateCell.x),
            MinZ(footprintCells, candidateCell.z),
            MaxX(footprintCells, candidateCell.x),
            MaxZ(footprintCells, candidateCell.z));

        return ValidateCellsInternal(map, candidateCell, rotation, bounds.Size, footprintCells, null, options);
    }

    /// <summary>
    /// Validates an entire candidate landing footprint for a concrete Gravship instance.
    /// </summary>
    public static GravshipFootprintClearanceReport ValidateGravshipLanding(
        Map? map,
        IntVec3 candidateCell,
        Gravship? gravship,
        Rot4? rotationOverride = null,
        ClearanceValidationOptions? options = null)
    {
        options ??= ClearanceValidationOptions.Default;
        Rot4 rot = rotationOverride ?? gravship?.Rotation ?? Rot4.North;
        List<IntVec3> footprintCells = gravship != null
            ? GetGravshipFootprintCells(gravship, candidateCell, rot)
            : new List<IntVec3> { candidateCell };
        List<IntVec3>? thrusterCells = options.CheckThrusters && gravship != null
            ? GetThrusterExclusionCells(gravship, candidateCell, rot)
            : null;

        IntVec2 dimensions = gravship?.Bounds.Size ?? new IntVec2(5, 5);
        return ValidateCellsInternal(map, candidateCell, rot, dimensions, footprintCells, thrusterCells, options);
    }

    /// <summary>
    /// Validates an entire candidate landing footprint for an active GravshipLandingMarker.
    /// </summary>
    public static GravshipFootprintClearanceReport ValidateLandingMarker(
        GravshipLandingMarker? marker,
        IntVec3 candidateCell,
        Rot4? rotationOverride = null,
        ClearanceValidationOptions? options = null)
    {
        if (marker?.Map == null)
        {
            return new GravshipFootprintClearanceReport(
                false,
                candidateCell,
                Rot4.North,
                new IntVec2(5, 5),
                GravshipClearanceStatus.OutOfBounds,
                GravshipHazardType.OutOfBounds,
                VigilanceLoc.Tr("PV_Gravship_Reason_OutOfBounds", "Landing footprint extends outside the map boundaries."),
                new List<IntVec3>(),
                new List<IntVec3> { candidateCell },
                new List<IntVec3>(),
                new Dictionary<IntVec3, GravshipCellHazardRecord> { [candidateCell] = new(candidateCell, GravshipClearanceStatus.OutOfBounds) },
                new List<Thing>(),
                new List<Pawn>(),
                new List<Building>(),
                new List<Thing>());
        }

        if (marker.gravship == null)
        {
            return ValidateCandidateLocation(marker.Map, candidateCell, Rot4.North, new IntVec2(5, 5), options);
        }

        return ValidateGravshipLanding(marker.Map, candidateCell, marker.gravship, rotationOverride ?? marker.GravshipRotation, options);
    }

    private static GravshipFootprintClearanceReport ValidateCellsInternal(
        Map? map,
        IntVec3 candidateCell,
        Rot4 rotation,
        IntVec2 dimensions,
        List<IntVec3> footprintCells,
        List<IntVec3>? thrusterCells,
        ClearanceValidationOptions? options)
    {
        options ??= ClearanceValidationOptions.Default;

        var validCells = new List<IntVec3>();
        var invalidCells = new List<IntVec3>();
        var thrusterHazardCells = new List<IntVec3>();
        var cellRecords = new Dictionary<IntVec3, GravshipCellHazardRecord>(footprintCells.Count);

        var blockingThings = new List<Thing>();
        var blockingPawns = new List<Pawn>();
        var blockingStructures = new List<Building>();
        var blockingObstacles = new List<Thing>();

        GravshipHazardType aggregatedHazards = GravshipHazardType.None;
        GravshipClearanceStatus primaryStatus = GravshipClearanceStatus.Valid;
        TaggedString primaryReason = VigilanceLoc.Tr("PV_Gravship_Reason_Valid", "Candidate landing zone is clear and structurally stable.");

        int solidLandCount = 0;

        for (int i = 0; i < footprintCells.Count; i++)
        {
            IntVec3 cell = footprintCells[i];
            GravshipCellHazardRecord record = ValidateCell(map, cell, options);
            cellRecords[cell] = record;

            if (IsSolidLandTerrain(record.Terrain))
            {
                solidLandCount++;
            }

            if (record.IsValid)
            {
                validCells.Add(cell);
            }
            else
            {
                invalidCells.Add(cell);
                aggregatedHazards |= record.Hazards;

                if (primaryStatus == GravshipClearanceStatus.Valid)
                {
                    primaryStatus = record.Status;
                    primaryReason = record.GetReasonText();
                }

                if (record.BlockingThing != null)
                {
                    blockingThings.Add(record.BlockingThing);
                    if (record.BlockingThing is Pawn p)
                    {
                        blockingPawns.Add(p);
                    }
                    else if (record.BlockingThing is Building b && b.def?.building?.isNaturalRock != true)
                    {
                        blockingStructures.Add(b);
                    }
                    else
                    {
                        blockingObstacles.Add(record.BlockingThing);
                    }
                }
            }
        }

        // Ground anchor connection check
        if (options.RequireGroundConnection && footprintCells.Count > 0)
        {
            float landRatio = (float)solidLandCount / footprintCells.Count;
            if (solidLandCount == 0 || landRatio < options.MinGroundConnectionRatio)
            {
                if (primaryStatus == GravshipClearanceStatus.Valid)
                {
                    primaryStatus = GravshipClearanceStatus.NoGroundConnection;
                    primaryReason = VigilanceLoc.Tr("PV_Gravship_Reason_NoGroundConnection", "Gravship must be anchored to solid land; cannot land entirely suspended over open water or void.");
                }
                aggregatedHazards |= GravshipHazardType.NoGroundConnection;
            }
        }

        // Thruster exhaust clearance check
        if (options.CheckThrusters && thrusterCells != null && thrusterCells.Count > 0)
        {
            for (int i = 0; i < thrusterCells.Count; i++)
            {
                IntVec3 thrusterCell = thrusterCells[i];
                if (map == null || !thrusterCell.InBounds(map))
                {
                    continue;
                }

                List<Thing>? things = thrusterCell.GetThingList(map);
                if (things == null)
                {
                    continue;
                }

                for (int t = 0; t < things.Count; t++)
                {
                    Thing thing = things[t];
                    if (thing is Pawn || IsStructureHazard(thing) || IsStaticObstacleHazard(thing))
                    {
                        thrusterHazardCells.Add(thrusterCell);
                        aggregatedHazards |= GravshipHazardType.ThrusterHazard;

                        if (primaryStatus == GravshipClearanceStatus.Valid)
                        {
                            primaryStatus = GravshipClearanceStatus.ThrusterHazard;
                            string label = thing.LabelShortCap ?? "Obstruction";
                            primaryReason = VigilanceLoc.Tr("PV_Gravship_Reason_ThrusterHazard", $"Thruster exhaust clearance zone obstructed by {label} at {thrusterCell}.", label.Named("THING"), thrusterCell.ToString().Named("CELL"));
                        }
                        break;
                    }
                }
            }
        }

        bool isValid = invalidCells.Count == 0 &&
                       !aggregatedHazards.HasFlag(GravshipHazardType.NoGroundConnection) &&
                       thrusterHazardCells.Count == 0;

        return new GravshipFootprintClearanceReport(
            isValid,
            candidateCell,
            rotation,
            dimensions,
            primaryStatus,
            aggregatedHazards,
            primaryReason,
            validCells,
            invalidCells,
            thrusterHazardCells,
            cellRecords,
            blockingThings,
            blockingPawns,
            blockingStructures,
            blockingObstacles);
    }

    /// <summary>
    /// Determines whether the terrain represents a non-solid hazard (space void, deep water, chasm, lava).
    /// </summary>
    public static bool IsWaterOrVoidHazard(TerrainDef? terrain)
    {
        if (terrain == null)
        {
            return false;
        }

        // Vacuum / Space / Abyss
        if (terrain == TerrainDefOf.Space ||
            terrain.defName.Equals("Space", StringComparison.OrdinalIgnoreCase) ||
            terrain.defName.IndexOf("Void", StringComparison.OrdinalIgnoreCase) >= 0 ||
            terrain.defName.IndexOf("Chasm", StringComparison.OrdinalIgnoreCase) >= 0 ||
            terrain.defName.IndexOf("Abyss", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return true;
        }

        // Dangerous fluid terrain (lava, toxic fluid)
        if (terrain.dangerous)
        {
            return true;
        }

        // Deep water / non-bridgeable ocean
        if (terrain.IsWater || terrain.defName.IndexOf("Water", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            if (terrain.defName.IndexOf("Deep", StringComparison.OrdinalIgnoreCase) >= 0 ||
                terrain.defName.IndexOf("Ocean", StringComparison.OrdinalIgnoreCase) >= 0 ||
                !IsBridgeable(terrain) ||
                terrain.passability == Traversability.Impassable)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Determines whether a cell is obstructed by steep natural rock slope, cliffs, or mountain faces.
    /// </summary>
    public static bool IsTerrainSlopeHazard(Map map, IntVec3 cell, TerrainDef? terrain, Building? edifice)
    {
        // Mountain natural rock wall
        if (edifice?.def?.building?.isNaturalRock == true)
        {
            return true;
        }

        // Impassable natural rock terrain or cliffs
        if (terrain != null)
        {
            if (terrain.passability == Traversability.Impassable &&
                !terrain.IsWater &&
                terrain.defName.IndexOf("Water", StringComparison.OrdinalIgnoreCase) < 0 &&
                !terrain.defName.Contains("Space"))
            {
                return true;
            }

            if (terrain.defName.IndexOf("Cliff", StringComparison.OrdinalIgnoreCase) >= 0 ||
                terrain.defName.IndexOf("RockSlope", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Determines whether a thing represents a natural or ancient static obstacle.
    /// </summary>
    public static bool IsStaticObstacleHazard(Thing? thing)
    {
        if (thing?.def == null)
        {
            return false;
        }

        // Steam geysers
        if (thing.def.defName.Equals("SteamGeyser", StringComparison.OrdinalIgnoreCase) ||
            thing is Building_SteamGeyser)
        {
            return true;
        }

        // Ancient cryptosleep caskets and shrines
        if (thing.def.defName.IndexOf("CryptosleepCasket", StringComparison.OrdinalIgnoreCase) >= 0 ||
            (thing.def.defName.IndexOf("Ancient", StringComparison.OrdinalIgnoreCase) >= 0 && thing.def.category == ThingCategory.Building))
        {
            return true;
        }

        // Mineable mineral veins (compacted machinery, steel, plasteel, uranium, gold)
        if (thing is Mineable mineable && mineable.def.mineable && mineable.def.building?.isNaturalRock != true)
        {
            return true;
        }

        // Objects explicitly designated as blocking gravship landing
        if (thing.def.preventGravshipLandingOn && thing.def.building?.isNaturalRock != true)
        {
            return true;
        }

        return false;
    }

    /// <summary>
    /// Determines whether a thing represents a player-constructed or faction architectural structure.
    /// </summary>
    public static bool IsStructureHazard(Thing? thing)
    {
        if (thing?.def == null)
        {
            return false;
        }

        if (thing.def.category == ThingCategory.Building || thing is Building)
        {
            // Natural rock is classified under TerrainSlope
            if (thing.def.building?.isNaturalRock == true)
            {
                return false;
            }

            // Geysers are classified under StaticObstacle
            if (thing.def.defName.Equals("SteamGeyser", StringComparison.OrdinalIgnoreCase) ||
                thing is Building_SteamGeyser)
            {
                return false;
            }

            // Buildings explicitly supporting gravship landing (e.g. beacons or pads)
            if (thing.def.building?.canLandGravshipOn == true)
            {
                return false;
            }

            return true;
        }

        return false;
    }

    /// <summary>
    /// Determines whether a terrain is stable, non-hazardous solid ground.
    /// </summary>
    public static bool IsSolidLandTerrain(TerrainDef? terrain)
    {
        if (terrain == null)
        {
            return false;
        }

        if (IsWaterOrVoidHazard(terrain))
        {
            return false;
        }

        if (terrain.IsWater || terrain.defName.IndexOf("Water", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return false;
        }

        return true;
    }

    /// <summary>
    /// Checks whether the terrain can support lightweight or heavy bridges.
    /// </summary>
    public static bool IsBridgeable(TerrainDef? terrain)
    {
        if (terrain?.affordances == null)
        {
            return false;
        }

        for (int i = 0; i < terrain.affordances.Count; i++)
        {
            TerrainAffordanceDef? aff = terrain.affordances[i];
            if (aff != null && string.Equals(aff.defName, "Bridgeable", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static int MinX(List<IntVec3> cells, int fallback)
    {
        if (cells.Count == 0) return fallback;
        int min = cells[0].x;
        for (int i = 1; i < cells.Count; i++) if (cells[i].x < min) min = cells[i].x;
        return min;
    }

    private static int MinZ(List<IntVec3> cells, int fallback)
    {
        if (cells.Count == 0) return fallback;
        int min = cells[0].z;
        for (int i = 1; i < cells.Count; i++) if (cells[i].z < min) min = cells[i].z;
        return min;
    }

    private static int MaxX(List<IntVec3> cells, int fallback)
    {
        if (cells.Count == 0) return fallback;
        int max = cells[0].x;
        for (int i = 1; i < cells.Count; i++) if (cells[i].x > max) max = cells[i].x;
        return max;
    }

    private static int MaxZ(List<IntVec3> cells, int fallback)
    {
        if (cells.Count == 0) return fallback;
        int max = cells[0].z;
        for (int i = 1; i < cells.Count; i++) if (cells[i].z > max) max = cells[i].z;
        return max;
    }
}
