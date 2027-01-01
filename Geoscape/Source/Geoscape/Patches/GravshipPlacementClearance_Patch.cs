using HarmonyLib;
using ProjectVigilance.Geoscape.Landing;
using RimWorld;
using Verse;

namespace ProjectVigilance.Geoscape.Patches;

/// <summary>
/// Harmony postfix intercepting Designator_MoveGravship.IsValidCell to apply comprehensive
/// footprint clearance verification (terrain slope, static obstacles, structures, water/void hazards,
/// and occupying entities) when positioning gravships during interactive landing.
/// </summary>
[HarmonyPatch(typeof(Designator_MoveGravship), "IsValidCell", typeof(IntVec3), typeof(Map))]
public static class Designator_MoveGravship_IsValidCell_Patch
{
    [HarmonyPostfix]
    public static void Postfix(IntVec3 cell, Map? map, ref AcceptanceReport __result)
    {
        bool odysseyActive;
        try
        {
            odysseyActive = ModsConfig.OdysseyActive;
        }
        catch (Exception)
        {
            odysseyActive = true;
        }

        if (!odysseyActive || map == null)
        {
            return;
        }

        if (!cell.InBounds(map))
        {
            return;
        }

        TerrainDef? terrain = map.terrainGrid != null ? map.terrainGrid.TopTerrainAt(cell) : cell.GetTerrain(map);
        bool isWaterTerrain = terrain != null && (terrain.IsWater ||
            terrain.defName.IndexOf("Water", StringComparison.OrdinalIgnoreCase) >= 0 ||
            terrain.defName.IndexOf("Ocean", StringComparison.OrdinalIgnoreCase) >= 0 ||
            terrain.defName.IndexOf("Marsh", StringComparison.OrdinalIgnoreCase) >= 0);

        // Gravships possess anti-gravity hover propulsion and can safely land/hover over water.
        // If vanilla rejected the cell solely due to Substructure buildability on water, unblock it.
        if (!__result.Accepted && isWaterTerrain && !GravshipFootprintValidator.IsWaterOrVoidHazard(terrain))
        {
            bool hardBlocked = false;
            try
            {
                if (!cell.InBounds(map) || cell.Roofed(map) || cell.Fogged(map))
                {
                    hardBlocked = true;
                }
            }
            catch
            {
            }

            if (!hardBlocked)
            {
                __result = AcceptanceReport.WasAccepted;
            }
        }

        // If vanilla already identified a blocking condition (bounds, roof, etc.), retain it
        if (!__result.Accepted)
        {
            return;
        }

        // Run comprehensive clearance and hazard validation
        GravshipCellHazardRecord record = GravshipFootprintValidator.ValidateCell(map, cell);
        if (!record.IsValid)
        {
            __result = new AcceptanceReport(record.GetReasonText());
        }
    }
}
