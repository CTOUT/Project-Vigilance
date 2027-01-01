using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using ProjectVigilance.Core.Localization;
using ProjectVigilance.Geoscape.Landing;
using RimWorld;
using UnityEngine;
using Verse;

namespace ProjectVigilance.Geoscape.Patches;

/// <summary>
/// Harmony patches enabling landed gravships and shuttles to perform tactical intra-map relocation,
/// preserving underlying constructed floor tiles, and suppressing camera shake when configured.
/// </summary>
public static class GravshipRelocation_Patches
{
    private static bool IsOdysseyActive()
    {
        try
        {
            return ModsConfig.OdysseyActive;
        }
        catch (Exception)
        {
            return true;
        }
    }

    [HarmonyPatch(typeof(Building_GravEngine), nameof(Building_GravEngine.GetGizmos))]
    public static class Building_GravEngine_GetGizmos_Patch
    {
        [HarmonyPostfix]
        public static void Postfix(Building_GravEngine __instance, ref IEnumerable<Gizmo> __result)
        {
            if (!IsOdysseyActive() || __instance == null || !__instance.Spawned)
            {
                return;
            }

            string label = VigilanceLoc.Tr("PV_Gravship_Relocate", "Relocate Craft");
            var list = new List<Gizmo>();
            if (__result != null)
            {
                foreach (Gizmo g in __result)
                {
                    if (g is Command_Action ca && ca.defaultLabel == label)
                    {
                        return; // Guarantee deduplication
                    }
                    list.Add(g);
                }
            }

            Command_Action relocateCmd = CreateRelocateGizmo(__instance, label);
            list.Add(relocateCmd);
            __result = list;
        }
    }

    [HarmonyPatch(typeof(Building_GravEngine), nameof(Building_GravEngine.GetInspectString))]
    public static class Building_GravEngine_GetInspectString_Patch
    {
        [HarmonyPostfix]
        public static void Postfix(Building_GravEngine __instance, ref string __result)
        {
            if (!IsOdysseyActive() || __instance == null || !__instance.Spawned)
            {
                return;
            }

            if (GravshipRelocationManager.RelocationInProgress && GravshipRelocationManager.ActiveCraft == __instance)
            {
                string relocatingStr = VigilanceLoc.Tr(
                    "PV_Gravship_Relocate_InspectRelocating",
                    "Tactical Relocation: Positioning landing zone...");
                __result = string.IsNullOrEmpty(__result) ? relocatingStr : $"{__result}\n{relocatingStr}";
            }
            else
            {
                float cost = GravshipRelocationManager.GetTacticalFuelCost();
                string costText = cost <= 0f ? "0" : cost.ToString("F0");
                string readyStr = VigilanceLoc.Tr(
                    "PV_Gravship_Relocate_InspectReady",
                    "Tactical Hop: Ready ({0} fuel)",
                    costText.Named("FUEL"));
                __result = string.IsNullOrEmpty(__result) ? readyStr : $"{__result}\n{readyStr}";
            }
        }
    }

    [HarmonyPatch(typeof(CompPilotConsole), nameof(CompPilotConsole.CompGetGizmosExtra))]
    public static class CompPilotConsole_CompGetGizmosExtra_Patch
    {
        [HarmonyPostfix]
        public static void Postfix(CompPilotConsole __instance, ref IEnumerable<Gizmo> __result)
        {
            if (!IsOdysseyActive() || __instance?.parent == null || !__instance.parent.Spawned)
            {
                return;
            }

            Building_GravEngine? engine = __instance.engine;
            if (engine == null || !engine.Spawned)
            {
                return;
            }

            string label = VigilanceLoc.Tr("PV_Gravship_Relocate", "Relocate Craft");
            var list = new List<Gizmo>();
            if (__result != null)
            {
                foreach (Gizmo g in __result)
                {
                    if (g is Command_Action ca && ca.defaultLabel == label)
                    {
                        return; // Guarantee deduplication
                    }
                    list.Add(g);
                }
            }

            Command_Action relocateCmd = CreateRelocateGizmo(engine, label);
            list.Add(relocateCmd);
            __result = list;
        }
    }

    [HarmonyPatch(typeof(Building_PassengerShuttle), nameof(Building_PassengerShuttle.GetGizmos))]
    public static class Building_PassengerShuttle_GetGizmos_Patch
    {
        [HarmonyPostfix]
        public static void Postfix(Building_PassengerShuttle __instance, ref IEnumerable<Gizmo> __result)
        {
            if (__instance == null || !__instance.Spawned)
            {
                return;
            }

            string label = VigilanceLoc.Tr("PV_Gravship_Relocate", "Relocate Craft");
            var list = new List<Gizmo>();
            if (__result != null)
            {
                foreach (Gizmo g in __result)
                {
                    if (g is Command_Action ca && ca.defaultLabel == label)
                    {
                        return; // Guarantee deduplication
                    }
                    list.Add(g);
                }
            }

            Command_Action relocateCmd = CreateRelocateGizmo(__instance, label);
            list.Add(relocateCmd);
            __result = list;
        }
    }

    [HarmonyPatch(typeof(CompShuttle), nameof(CompShuttle.CompGetGizmosExtra))]
    public static class CompShuttle_CompGetGizmosExtra_Patch
    {
        [HarmonyPostfix]
        public static void Postfix(CompShuttle __instance, ref IEnumerable<Gizmo> __result)
        {
            Thing? parent = __instance?.parent;
            if (parent == null || !parent.Spawned)
            {
                return;
            }

            string label = VigilanceLoc.Tr("PV_Gravship_Relocate", "Relocate Craft");
            var list = new List<Gizmo>();
            if (__result != null)
            {
                foreach (Gizmo g in __result)
                {
                    if (g is Command_Action ca && ca.defaultLabel == label)
                    {
                        return; // Guarantee deduplication
                    }
                    list.Add(g);
                }
            }

            Command_Action relocateCmd = CreateRelocateGizmo(parent, label);
            list.Add(relocateCmd);
            __result = list;
        }
    }

    private static Command_Action CreateRelocateGizmo(Thing craft, string label)
    {
        Texture2D? icon = ContentFinder<Texture2D>.Get("UI/Commands/LaunchShip", reportFailure: false)
            ?? ContentFinder<Texture2D>.Get("UI/Commands/Gravship_Relocate", reportFailure: false)
            ?? ContentFinder<Texture2D>.Get("UI/Commands/LaunchReport", reportFailure: false)
            ?? TexCommand.Install;

        Command_Action cmd = new Command_Action
        {
            defaultLabel = label,
            defaultDesc = VigilanceLoc.Tr(
                "PV_Gravship_RelocateDesc",
                "Initiate a tactical short-hop relocation to reposition this craft elsewhere on the active map."),
            icon = icon,
            action = () => GravshipRelocationManager.StartRelocation(craft)
        };

        if (!GravshipRelocationManager.CanRelocate(craft, out TaggedString disabledReason))
        {
            cmd.Disabled = true;
            cmd.disabledReason = disabledReason.ToString();
        }

        return cmd;
    }

    private static bool IsCutsceneInProgressSafe()
    {
        try
        {
            return WorldComponent_GravshipController.CutsceneInProgress;
        }
        catch (Exception)
        {
            return false;
        }
    }

    [HarmonyPatch(typeof(CameraShaker), nameof(CameraShaker.DoShake), typeof(float))]
    public static class CameraShaker_DoShake_Float_Patch
    {
        [HarmonyPrefix]
        public static bool Prefix(ref float mag)
        {
            if (GeoscapeMod.Settings != null &&
                (GeoscapeMod.Settings.suppressGravshipScreenShake || GeoscapeMod.Settings.reduceShroudMotion) &&
                (GravshipRelocationManager.RelocationInProgress || IsCutsceneInProgressSafe()))
            {
                return false;
            }

            return true;
        }
    }

    [HarmonyPatch(typeof(CameraShaker), nameof(CameraShaker.DoShake), typeof(float), typeof(int))]
    public static class CameraShaker_DoShake_FloatInt_Patch
    {
        [HarmonyPrefix]
        public static bool Prefix(ref float mag, ref int durationTicks)
        {
            if (GeoscapeMod.Settings != null &&
                (GeoscapeMod.Settings.suppressGravshipScreenShake || GeoscapeMod.Settings.reduceShroudMotion) &&
                (GravshipRelocationManager.RelocationInProgress || IsCutsceneInProgressSafe()))
            {
                return false;
            }

            return true;
        }
    }

    [HarmonyPatch(typeof(TerrainGrid), nameof(TerrainGrid.RemoveTopLayer))]
    public static class TerrainGrid_RemoveTopLayer_FloorPreservation_Patch
    {
        [HarmonyPrefix]
        public static void Prefix(TerrainGrid __instance, IntVec3 c, Map ___map)
        {
            if (___map == null || GeoscapeMod.Settings == null || !GeoscapeMod.Settings.preserveFloorTilesBeneathGravship)
            {
                return;
            }

            if (!GravshipPlacementUtility.placingGravship && !GravshipRelocationManager.RelocationInProgress)
            {
                return;
            }

            try
            {
                if (__instance.CanRemoveTopLayerAt(c))
                {
                    TerrainDef top = __instance.topGrid[___map.cellIndices.CellToIndex(c)];
                    if (top != null && (top.IsFloor || top.Removable))
                    {
                        GravshipRelocationManager.RecordPreservedFloor(___map, c, top);
                    }
                }
            }
            catch
            {
            }
        }
    }

    [HarmonyPatch(typeof(TerrainGrid), nameof(TerrainGrid.RemoveGravshipTerrainUnsafe))]
    public static class TerrainGrid_RemoveGravshipTerrainUnsafe_FloorRestoration_Patch
    {
        [HarmonyPostfix]
        public static void Postfix(TerrainGrid __instance, IntVec3 cell, int index, Map ___map)
        {
            if (___map == null || GeoscapeMod.Settings == null || !GeoscapeMod.Settings.preserveFloorTilesBeneathGravship)
            {
                return;
            }

            try
            {
                if (GravshipRelocationManager.TryRestorePreservedFloor(___map, cell))
                {
                    ___map.mapDrawer?.MapMeshDirty(cell, MapMeshFlagDefOf.Terrain);
                }
            }
            catch
            {
            }
        }
    }
}
