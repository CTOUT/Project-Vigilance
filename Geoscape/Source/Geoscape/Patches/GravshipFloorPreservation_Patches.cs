using System;
using System.Collections.Generic;
using HarmonyLib;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace ProjectVigilance.Geoscape.Patches;

/// <summary>
/// Scribe-serializable snapshot of a player-constructed floor tile (and its underlying terrain)
/// preserved beneath a landed gravship's substructure footprint.
/// </summary>
public sealed class PreservedFloorRecord : IExposable
{
    public TerrainDef? FloorDef;
    public ColorDef? ColorDef;
    public TerrainDef? UnderTerrainDef;

    public PreservedFloorRecord()
    {
    }

    public PreservedFloorRecord(TerrainDef? floorDef, ColorDef? colorDef, TerrainDef? underTerrainDef)
    {
        FloorDef = floorDef;
        ColorDef = colorDef;
        UnderTerrainDef = underTerrainDef;
    }

    public void ExposeData()
    {
        Scribe_Defs.Look(ref FloorDef, "floorDef");
        Scribe_Defs.Look(ref ColorDef, "colorDef");
        Scribe_Defs.Look(ref UnderTerrainDef, "underTerrainDef");
    }
}

/// <summary>
/// Domain utility for discerning player-constructed floor tiles from natural planetary terrain.
/// </summary>
public static class GravshipFloorPreservationUtility
{
    /// <summary>
    /// Determines whether the specified map cell contains a constructed, removable floor tile
    /// with underlying base terrain, rather than raw natural ground or ship substructure.
    /// </summary>
    public static bool IsConstructedFloor(Map? map, IntVec3 cell)
    {
        if (map?.terrainGrid == null || !cell.InBounds(map))
        {
            return false;
        }

        if (!map.terrainGrid.CanRemoveTopLayerAt(cell))
        {
            return false;
        }

        TerrainDef top = map.terrainGrid.TopTerrainAt(cell);
        if (top == null || top.isFoundation)
        {
            return false;
        }

        return top.Removable || top.IsFloor;
    }
}

/// <summary>
/// Map component that durable stores constructed floor tiles displaced by gravship substructure
/// foundations upon landing, restoring them automatically upon takeoff or foundation deconstruction.
/// </summary>
public class MapComponent_GravshipFloorPreserver : MapComponent
{
    private Dictionary<IntVec3, PreservedFloorRecord> preservedFloors = new();
    private List<IntVec3>? workingKeys;
    private List<PreservedFloorRecord>? workingValues;

    public MapComponent_GravshipFloorPreserver(Map map) : base(map)
    {
    }

    public static MapComponent_GravshipFloorPreserver GetOrCreate(Map map)
    {
        MapComponent_GravshipFloorPreserver? comp = map.GetComponent<MapComponent_GravshipFloorPreserver>();
        if (comp != null)
        {
            return comp;
        }

        comp = new MapComponent_GravshipFloorPreserver(map);
        map.components ??= new List<MapComponent>();
        map.components.Add(comp);
        return comp;
    }

    public int PreservedCount => preservedFloors.Count;

    public bool HasPreservedFloor(IntVec3 cell) => preservedFloors.ContainsKey(cell);

    public bool TryGetPreservedFloor(IntVec3 cell, out PreservedFloorRecord? record) =>
        preservedFloors.TryGetValue(cell, out record);

    public void RecordFloor(IntVec3 cell, TerrainDef? floor, ColorDef? color, TerrainDef? under)
    {
        if (floor == null)
        {
            return;
        }

        // Retain the earliest floor record if multiple landings occur at the same coordinate
        if (!preservedFloors.ContainsKey(cell))
        {
            preservedFloors[cell] = new PreservedFloorRecord(floor, color, under);
        }
    }

    public bool TryRestoreFloor(IntVec3 cell)
    {
        if (!preservedFloors.TryGetValue(cell, out PreservedFloorRecord? record) || record?.FloorDef == null)
        {
            return false;
        }

        if (map?.terrainGrid == null || !cell.InBounds(map))
        {
            return false;
        }

        preservedFloors.Remove(cell);
        RestoreCellFloor(map, cell, record);
        return true;
    }

    public int RestoreFloors(IEnumerable<IntVec3>? cells)
    {
        if (cells == null || map?.terrainGrid == null)
        {
            return 0;
        }

        int restored = 0;
        foreach (IntVec3 cell in cells)
        {
            if (TryRestoreFloor(cell))
            {
                restored++;
            }
        }

        return restored;
    }

    public void ClearPreservedFloors()
    {
        preservedFloors.Clear();
    }

    private static void RestoreCellFloor(Map map, IntVec3 cell, PreservedFloorRecord record)
    {
        TerrainDef floor = record.FloorDef!;
        if (map.mapDrawer != null)
        {
            map.terrainGrid.SetTerrain(cell, floor);

            if (record.ColorDef != null)
            {
                map.terrainGrid.SetTerrainColor(cell, record.ColorDef);
            }

            if (record.UnderTerrainDef != null && map.terrainGrid.UnderTerrainAt(cell) != record.UnderTerrainDef)
            {
                map.terrainGrid.SetUnderTerrain(cell, record.UnderTerrainDef);
            }
        }
        else
        {
            // Headless / test-safe fallback when Map sub-managers are uninitialized (Rule 5)
            int ind = map.cellIndices.CellToIndex(cell);
            if (map.terrainGrid.topGrid != null)
            {
                map.terrainGrid.topGrid[ind] = floor;
            }

            if (record.ColorDef != null && map.terrainGrid.colorGrid != null)
            {
                map.terrainGrid.colorGrid[ind] = record.ColorDef;
            }

            if (record.UnderTerrainDef != null)
            {
                TerrainDef[]? underGrid = (TerrainDef[]?)AccessTools.Field(typeof(TerrainGrid), "underGrid")?.GetValue(map.terrainGrid);
                if (underGrid != null)
                {
                    underGrid[ind] = record.UnderTerrainDef;
                }
            }

            if (map.terrainGrid.foundationGrid != null)
            {
                map.terrainGrid.foundationGrid[ind] = null;
            }
        }
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Collections.Look(
            ref preservedFloors,
            "preservedFloors",
            LookMode.Value,
            LookMode.Deep,
            ref workingKeys,
            ref workingValues);

        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            preservedFloors ??= new Dictionary<IntVec3, PreservedFloorRecord>();
        }
    }
}

/// <summary>
/// Harmony prefix intercepting GravshipPlacementUtility.SpawnTerrain to record existing
/// constructed floor tiles prior to foundation placement and floor removal.
/// </summary>
[HarmonyPatch(typeof(GravshipPlacementUtility), "SpawnTerrain", typeof(Map), typeof(IntVec3), typeof(Dictionary<IntVec3, TerrainDef>), typeof(bool))]
public static class GravshipPlacementUtility_SpawnTerrain_Patch
{
    public static bool ShouldPreserveFloors(bool odysseyActive, bool settingEnabled) =>
        odysseyActive && settingEnabled;

    public static void RecordFloorsForLanding(Map map, IntVec3 root, Dictionary<IntVec3, TerrainDef> data)
    {
        MapComponent_GravshipFloorPreserver preserver = MapComponent_GravshipFloorPreserver.GetOrCreate(map);

        foreach (KeyValuePair<IntVec3, TerrainDef> kvp in data)
        {
            TerrainDef foundationDef = kvp.Value;
            if (foundationDef == null || !foundationDef.isFoundation)
            {
                continue;
            }

            IntVec3 cell = root + kvp.Key;
            if (!cell.InBounds(map))
            {
                continue;
            }

            if (GravshipFloorPreservationUtility.IsConstructedFloor(map, cell))
            {
                TerrainDef top = map.terrainGrid.TopTerrainAt(cell);
                ColorDef? color = map.terrainGrid.ColorAt(cell);
                TerrainDef? under = map.terrainGrid.UnderTerrainAt(cell);
                preserver.RecordFloor(cell, top, color, under);
            }
        }
    }

    [HarmonyPrefix]
    public static void Prefix(Map? map, IntVec3 root, Dictionary<IntVec3, TerrainDef>? data, bool clear)
    {
        if (!ModsConfig.OdysseyActive || map == null || data == null || !clear)
        {
            return;
        }

        GeoscapeSettings? settings = GeoscapeMod.Settings;
        if (settings == null || !settings.preserveFloorsUnderGravship)
        {
            return;
        }

        RecordFloorsForLanding(map, root, data);
    }
}

/// <summary>
/// Harmony postfix restoring preserved constructed floor tiles when a substructure foundation
/// is deconstructed or removed from the map.
/// </summary>
[HarmonyPatch(typeof(TerrainGrid), nameof(TerrainGrid.RemoveFoundation))]
public static class TerrainGrid_RemoveFoundation_Patch
{
    [HarmonyPostfix]
    public static void Postfix(TerrainGrid __instance, IntVec3 c, Map? ___map)
    {
        if (!ModsConfig.OdysseyActive || ___map == null)
        {
            return;
        }

        if (GeoscapeMod.Settings?.preserveFloorsUnderGravship == false)
        {
            return;
        }

        ___map.GetComponent<MapComponent_GravshipFloorPreserver>()?.TryRestoreFloor(c);
    }
}

/// <summary>
/// Harmony postfix restoring preserved floor tiles immediately after TerrainGrid.RemoveGravshipTerrainUnsafe
/// wipes the ship's substructure on takeoff.
/// </summary>
[HarmonyPatch(typeof(TerrainGrid), nameof(TerrainGrid.RemoveGravshipTerrainUnsafe))]
public static class TerrainGrid_RemoveGravshipTerrainUnsafe_Patch
{
    [HarmonyPostfix]
    public static void Postfix(TerrainGrid __instance, IntVec3 cell, Map? ___map)
    {
        if (!ModsConfig.OdysseyActive || ___map == null)
        {
            return;
        }

        if (GeoscapeMod.Settings?.preserveFloorsUnderGravship == false)
        {
            return;
        }

        ___map.GetComponent<MapComponent_GravshipFloorPreserver>()?.TryRestoreFloor(cell);
    }
}

/// <summary>
/// Harmony patch wrapping GravshipUtility.GenerateGravship to ensure all valid substructure cells
/// have their preserved floors restored during ship departure.
/// </summary>
[HarmonyPatch(typeof(GravshipUtility), nameof(GravshipUtility.GenerateGravship))]
public static class GravshipUtility_GenerateGravship_Patch
{
    public struct TakeoffState
    {
        public Map? Map;
        public HashSet<IntVec3>? SubstructureCells;
    }

    [HarmonyPrefix]
    public static void Prefix(Building_GravEngine? engine, out TakeoffState __state)
    {
        Map? map = engine?.Map;
        HashSet<IntVec3>? substructure = null;

        if (engine?.ValidSubstructure != null)
        {
            substructure = new HashSet<IntVec3>(engine.ValidSubstructure);
        }

        __state = new TakeoffState
        {
            Map = map,
            SubstructureCells = substructure
        };
    }

    [HarmonyPostfix]
    public static void Postfix(TakeoffState __state)
    {
        if (!ModsConfig.OdysseyActive || __state.Map == null || __state.SubstructureCells == null)
        {
            return;
        }

        if (GeoscapeMod.Settings?.preserveFloorsUnderGravship == false)
        {
            return;
        }

        MapComponent_GravshipFloorPreserver? preserver = __state.Map.GetComponent<MapComponent_GravshipFloorPreserver>();
        if (preserver != null)
        {
            preserver.RestoreFloors(__state.SubstructureCells);
        }
    }
}
