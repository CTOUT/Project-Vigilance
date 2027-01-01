using System.Collections.Generic;
using HarmonyLib;
using ProjectVigilance.Core.Localization;
using ProjectVigilance.Geoscape.Landing;
using ProjectVigilance.Geoscape.World;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace ProjectVigilance.Geoscape.Patches;

/// <summary>
/// Harmony patches enabling Odyssey gravships to default to interactive landing placement upon arrival,
/// and supporting graceful cancellation back into orbit/hover mode with re-entry and redirection controls.
/// </summary>
public static class GravshipLandingWorkflow_Patches
{
    [HarmonyPatch(typeof(GravshipUtility), nameof(GravshipUtility.ArriveNewMap))]
    public static class GravshipUtility_ArriveNewMap_Patch
    {
        [HarmonyPostfix]
        public static void Postfix(Gravship gravship)
        {
            if (!ModsConfig.OdysseyActive || gravship == null)
            {
                return;
            }

            Map? newMap = Find.WorldObjects?.MapParentAt(gravship.destinationTile)?.Map;
            if (newMap != null && Find.GravshipController != null)
            {
                Find.GravshipController.landingMap = newMap;
            }

            if (GravshipLandingWorkflowManager.ShouldDefaultToInteractiveLanding())
            {
                LongEventHandler.ExecuteWhenFinished(() =>
                {
                    WorldComponent_GravshipController? controller = Find.GravshipController;
                    if (controller?.LandingAreaConfirmationInProgress == true)
                    {
                        Designator_MoveGravship moveDes = controller.MoveDesignator();
                        if (moveDes != null && Find.DesignatorManager != null)
                        {
                            Find.DesignatorManager.Select(moveDes);
                        }
                    }
                });
            }
        }
    }

    [HarmonyPatch(typeof(WorldComponent_GravshipController), nameof(WorldComponent_GravshipController.WorldComponentOnGUI))]
    public static class WorldComponent_GravshipController_WorldComponentOnGUI_Patch
    {
        [HarmonyPrefix]
        public static bool Prefix(WorldComponent_GravshipController __instance)
        {
            if (!ModsConfig.OdysseyActive)
            {
                return true;
            }

            if (GravshipRelocationManager.RelocationInProgress)
            {
                GravshipRelocationManager.DrawRelocationConfirmationGUI(__instance);
                return false;
            }

            if (!__instance.LandingAreaConfirmationInProgress ||
                Find.ScreenshotModeHandler?.Active == true ||
                !WorldRendererUtility.DrawingMap)
            {
                return false;
            }

            GravshipLandingWorkflowManager.DrawEnhancedLandingConfirmationGUI(__instance);
            return false;
        }
    }

    private static bool IsOdysseyActive()
    {
        try
        {
            return ModsConfig.OdysseyActive;
        }
        catch (TypeInitializationException)
        {
            return true;
        }
    }

    [HarmonyPatch(typeof(Gravship), "TickInterval")]
    public static class Gravship_TickInterval_Patch
    {
        [HarmonyPrefix]
        public static bool Prefix(Gravship __instance)
        {
            if (!IsOdysseyActive())
            {
                return true;
            }

            if (WorldComponent_GravshipHoverTracker.IsHovering(__instance))
            {
                return false;
            }

            return true;
        }
    }

    [HarmonyPatch(typeof(WorldObject), nameof(WorldObject.GetGizmos))]
    public static class WorldObject_GetGizmos_Patch
    {
        [HarmonyPostfix]
        public static void Postfix(WorldObject __instance, ref IEnumerable<Gizmo> __result)
        {
            if (!IsOdysseyActive())
            {
                return;
            }

            if (__instance is Gravship gravship && WorldComponent_GravshipHoverTracker.IsHovering(gravship))
            {
                __result = GravshipLandingWorkflowManager.AugmentHoverGizmos(gravship, __result);
            }
        }
    }

    [HarmonyPatch(typeof(WorldObject), nameof(WorldObject.GetInspectString))]
    public static class WorldObject_GetInspectString_Patch
    {
        [HarmonyPostfix]
        public static void Postfix(WorldObject __instance, ref string __result)
        {
            if (!IsOdysseyActive())
            {
                return;
            }

            if (__instance is Gravship gravship && WorldComponent_GravshipHoverTracker.IsHovering(gravship))
            {
                string status = VigilanceLoc.Tr("PV_Gravship_StatusHovering", "Holding in orbit / Hovering");
                __result = string.IsNullOrEmpty(__result) ? status : $"{__result}\n{status}";
            }
        }
    }

    private static readonly AccessTools.FieldRef<Gravship, PlanetTile> InitialTileRef =
        AccessTools.FieldRefAccess<Gravship, PlanetTile>("initialTile");

    [HarmonyPatch(typeof(Gravship), nameof(Gravship.DrawPos), MethodType.Getter)]
    public static class Gravship_DrawPos_Patch
    {
        [HarmonyPrefix]
        public static bool Prefix(Gravship __instance, ref Vector3 __result)
        {
            if (!IsOdysseyActive() || __instance == null)
            {
                return true;
            }

            PlanetTile initialTile = PlanetTile.Invalid;
            try
            {
                initialTile = InitialTileRef(__instance);
            }
            catch
            {
            }

            // When hovering in orbit or if destination/initial tiles are invalid, guarantee valid coordinates
            if (WorldComponent_GravshipHoverTracker.IsHovering(__instance) ||
                !__instance.destinationTile.Valid ||
                !initialTile.Valid)
            {
                PlanetTile tile = __instance.Tile.Valid
                    ? __instance.Tile
                    : (__instance.destinationTile.Valid ? __instance.destinationTile : initialTile);

                WorldGrid? worldGrid = null;
                try
                {
                    worldGrid = Find.WorldGrid;
                }
                catch (NullReferenceException)
                {
                }

                if (tile.Valid && worldGrid != null)
                {
                    try
                    {
                        __result = worldGrid.GetTileCenter(tile);
                        return false;
                    }
                    catch (Exception)
                    {
                        __result = Vector3.zero;
                        return false;
                    }
                }

                __result = Vector3.zero;
                return false;
            }

            return true;
        }
    }
}
