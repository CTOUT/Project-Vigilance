using System;
using System.Collections.Generic;
using ProjectVigilance.Geoscape.Sensory;
using RimWorld;
using UnityEngine;
using Verse;

namespace ProjectVigilance.Geoscape.Migration;

/// <summary>
/// Provides post-load audit and transformation routines that scan colony maps for legacy watchtowers
/// and seamlessly upgrade them into modern 5x7 Wood/Stone/Metal instances.
/// Preserves coordinates, rotation, faction, stuff, health percentage, and occupants.
/// </summary>
public static class WatchtowerSaveMigrationUtility
{
    public const string TargetDefName = "Geoscape_LookoutTower";

    /// <summary>
    /// Resolves canonical stuff ThingDef for a material tier with safe headless fallbacks.
    /// </summary>
    public static ThingDef ResolveDefaultStuffForTier(WatchtowerMaterialTier tier)
    {
        switch (tier)
        {
            case WatchtowerMaterialTier.Stone:
                return DefDatabase<ThingDef>.GetNamedSilentFail("BlocksGranite") ??
                       DefDatabase<ThingDef>.GetNamedSilentFail("BlocksSandstone") ??
                       ThingDefOf.WoodLog ??
                       new ThingDef { defName = "BlocksGranite" };

            case WatchtowerMaterialTier.Metal:
                return ThingDefOf.Steel ??
                       DefDatabase<ThingDef>.GetNamedSilentFail("Steel") ??
                       ThingDefOf.WoodLog ??
                       new ThingDef { defName = "Steel" };

            case WatchtowerMaterialTier.Wood:
            default:
                return ThingDefOf.WoodLog ??
                       DefDatabase<ThingDef>.GetNamedSilentFail("WoodLog") ??
                       new ThingDef { defName = "WoodLog" };
        }
    }

    /// <summary>
    /// Infers stuff from defName suffix (e.g. _Wood, _Stone, _Metal).
    /// </summary>
    public static ThingDef ResolveDefaultStuff(string? defName)
    {
        if (!string.IsNullOrEmpty(defName))
        {
            if (defName.EndsWith("_Stone", StringComparison.OrdinalIgnoreCase) ||
                defName.IndexOf("Stone", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return ResolveDefaultStuffForTier(WatchtowerMaterialTier.Stone);
            }

            if (defName.EndsWith("_Metal", StringComparison.OrdinalIgnoreCase) ||
                defName.IndexOf("Metal", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return ResolveDefaultStuffForTier(WatchtowerMaterialTier.Metal);
            }
        }

        return ResolveDefaultStuffForTier(WatchtowerMaterialTier.Wood);
    }

    /// <summary>
    /// Safely resolves MaxHitPoints with defensive fallback for headless test environments where StatDefOf may be uninitialized.
    /// </summary>
    public static int GetSafeMaxHitPoints(Thing? thing, int fallback = 400)
    {
        if (thing == null)
        {
            return fallback;
        }

        try
        {
            int max = thing.MaxHitPoints;
            if (max > 0)
            {
                return max;
            }
        }
        catch (NullReferenceException)
        {
            // Headless DefOf nullity
        }

        float baseHp = 0f;
        if (thing.def?.statBases != null)
        {
            for (int i = 0; i < thing.def.statBases.Count; i++)
            {
                StatModifier sm = thing.def.statBases[i];
                if (sm.stat == StatDefOf.MaxHitPoints || string.Equals(sm.stat?.defName, "MaxHitPoints", StringComparison.OrdinalIgnoreCase))
                {
                    baseHp = sm.value;
                    break;
                }
            }
        }

        if (baseHp <= 0f)
        {
            baseHp = fallback;
        }

        float stuffFactor = 1f;
        if (thing.Stuff?.stuffProps?.statFactors != null)
        {
            for (int i = 0; i < thing.Stuff.stuffProps.statFactors.Count; i++)
            {
                StatModifier sm = thing.Stuff.stuffProps.statFactors[i];
                if (sm.stat == StatDefOf.MaxHitPoints || string.Equals(sm.stat?.defName, "MaxHitPoints", StringComparison.OrdinalIgnoreCase))
                {
                    stuffFactor = sm.value;
                    break;
                }
            }
        }

        return Mathf.Max(1, Mathf.RoundToInt(baseHp * stuffFactor));
    }

    /// <summary>
    /// Migrates a legacy building instance into a fully-configured 5x7 Building_Watchtower.
    /// </summary>
    /// <param name="building">The existing building instance to inspect and migrate.</param>
    /// <param name="map">The map hosting the building, or null to read from building.Map.</param>
    /// <returns>The migrated Building_Watchtower instance.</returns>
    public static Building_Watchtower? MigrateBuilding(Building? building, Map? map = null)
    {
        if (building == null)
        {
            return null;
        }

        Map? targetMap = map ?? building.Map;

        // If already a modern Building_Watchtower, verify stuff and health hygiene
        if (building is Building_Watchtower existingTower)
        {
            if (existingTower.Stuff == null)
            {
                existingTower.SetStuffDirectSafe(ResolveDefaultStuff(existingTower.def?.defName));
            }

            int existingMaxHp = GetSafeMaxHitPoints(existingTower, 400);
            if (existingTower.HitPoints <= 0 && existingMaxHp > 0)
            {
                existingTower.HitPoints = existingMaxHp;
            }

            return existingTower;
        }

        // Check if building corresponds to any watchtower definition
        string? defName = building.def?.defName;
        if (!BackCompatibilityConverter_Watchtower.IsWatchtowerDefName(defName))
        {
            return null;
        }

        IntVec3 position = building.Position;
        Rot4 rotation = building.Rotation;
        Faction faction = building.Faction;
        ThingDef stuff = building.Stuff ?? ResolveDefaultStuff(defName);

        int oldHitPoints = building.HitPoints;
        int oldMaxHitPoints = GetSafeMaxHitPoints(building, 300);

        float healthPercentage = Mathf.Clamp01((float)oldHitPoints / oldMaxHitPoints);

        // Extract any legacy occupant from Building_Bed or CompWatchtower
        Pawn? legacyOccupant = null;
        if (building is Building_Bed bed)
        {
            var owners = bed.OwnersForReading;
            if (owners != null && owners.Count > 0)
            {
                legacyOccupant = owners[0];
            }
        }

        if (legacyOccupant == null && building.AllComps != null)
        {
            for (int i = 0; i < building.AllComps.Count; i++)
            {
                if (building.AllComps[i] is CompWatchtowerMigrationStub stub && stub.LegacyManningPawn != null)
                {
                    legacyOccupant = stub.LegacyManningPawn;
                    break;
                }
            }
        }

        // Despawn legacy building if currently on map
        bool wasSpawned = building.Spawned;
        if (wasSpawned && targetMap != null)
        {
            building.DeSpawn(DestroyMode.Vanish);
        }

        ThingDef? towerDef = DefDatabase<ThingDef>.GetNamedSilentFail(TargetDefName);
        if (towerDef == null)
        {
            towerDef = new ThingDef
            {
                defName = TargetDefName,
                thingClass = typeof(Building_Watchtower),
                size = new IntVec2(5, 7),
                statBases = [new StatModifier { stat = StatDefOf.MaxHitPoints, value = 400f }]
            };
        }
        Building_Watchtower newTower;
        try
        {
            newTower = (Building_Watchtower)ThingMaker.MakeThing(towerDef, stuff);
        }
        catch (Exception)
        {
            newTower = new Building_Watchtower { def = towerDef };
            newTower.SetStuffDirectSafe(stuff);
        }

        if (faction != null)
        {
            newTower.SetFaction(faction);
        }

        if (wasSpawned && targetMap != null)
        {
            GenSpawn.Spawn(newTower, position, targetMap, rotation, WipeMode.Vanish, respawningAfterLoad: true);
        }

        // Preserve health percentage
        int newMaxHp = GetSafeMaxHitPoints(newTower, 400);
        newTower.HitPoints = Mathf.Clamp(Mathf.RoundToInt(newMaxHp * healthPercentage), 1, newMaxHp);

        // Transfer occupant
        if (legacyOccupant != null)
        {
            newTower.MigrateLegacyOccupant(legacyOccupant);
        }

        return newTower;
    }

    /// <summary>
    /// Scans a colony map and migrates all historical watchtower entities to 5x7 Building_Watchtower instances.
    /// </summary>
    public static int MigrateAllWatchtowersOnMap(Map? map)
    {
        if (map == null)
        {
            return 0;
        }

        int migratedCount = 0;
        List<Building>? buildings = map.listerBuildings?.allBuildingsColonist;
        if (buildings == null)
        {
            return 0;
        }

        // Copy list to avoid mutation during iteration
        var snapshot = new List<Building>(buildings);
        for (int i = 0; i < snapshot.Count; i++)
        {
            Building b = snapshot[i];
            if (b == null)
            {
                continue;
            }

            if (BackCompatibilityConverter_Watchtower.IsWatchtowerDefName(b.def?.defName) && b is not Building_Watchtower)
            {
                Building_Watchtower? upgraded = MigrateBuilding(b, map);
                if (upgraded != null)
                {
                    migratedCount++;
                }
            }
            else if (b is Building_Watchtower tower && tower.Stuff == null)
            {
                tower.SetStuffDirectSafe(ResolveDefaultStuff(tower.def?.defName));
                migratedCount++;
            }
        }

        return migratedCount;
    }

    /// <summary>
    /// Iterates all active game maps and migrates any remaining legacy watchtowers.
    /// </summary>
    public static int MigrateAllWatchtowersWorld()
    {
        if (Find.Maps == null)
        {
            return 0;
        }

        int totalMigrated = 0;
        try
        {
            for (int i = 0; i < Find.Maps.Count; i++)
            {
                Map m = Find.Maps[i];
                if (m != null)
                {
                    totalMigrated += MigrateAllWatchtowersOnMap(m);
                }
            }
        }
        catch (Exception ex)
        {
            Log.Warning($"[Project Vigilance] Exception during watchtower world migration: {ex.Message}");
        }

        if (totalMigrated > 0)
        {
            Log.Message($"[Project Vigilance] Watchtower savegame migration: Successfully validated and upgraded {totalMigrated} watchtower instance(s) to 5x7 specifications.");
        }

        return totalMigrated;
    }
}
