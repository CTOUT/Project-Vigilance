using System;
using HarmonyLib;
using RimWorld.Planet;
using Verse;

namespace ProjectVigilance.Geoscape.Patches;

/// <summary>
/// Shared, exception-safe scoped guard that prevents permanent world-tile abandonment scars
/// (GravshipLaunch, AbandonedSettlement) from being added to Find.WorldObjects during
/// non-destructive Odyssey gravcore takeoffs and provisional expedition camp handoffs.
/// </summary>
public static class TileScarGuard
{
    private static int suppressionDepth;

    public static bool IsSuppressingTileScars
    {
        get => suppressionDepth > 0;
        internal set => suppressionDepth = value ? Math.Max(1, suppressionDepth) : 0;
    }

    public static void PushSuppression() => suppressionDepth++;

    public static void PopSuppression()
    {
        if (suppressionDepth > 0)
        {
            suppressionDepth--;
        }
    }

    public static void RunWithSuppressedScars(Action action)
    {
        if (action == null)
        {
            return;
        }

        PushSuppression();
        try
        {
            action();
        }
        finally
        {
            PopSuppression();
        }
    }

    public static bool ShouldSuppressTileScarWorldObject(string? worldObjectDefName)
    {
        if (string.IsNullOrEmpty(worldObjectDefName))
        {
            return false;
        }

        return string.Equals(worldObjectDefName, "GravshipLaunch", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(worldObjectDefName, "AbandonedSettlement", StringComparison.OrdinalIgnoreCase);
    }

    [HarmonyPatch(typeof(WorldObjectsHolder), nameof(WorldObjectsHolder.Add))]
    public static class WorldObjectsHolder_Add_Patch
    {
        [HarmonyPrefix]
        public static bool Prefix(WorldObject? o)
        {
            if (suppressionDepth <= 0)
            {
                return true;
            }

            if (o != null && ShouldSuppressTileScarWorldObject(o.def?.defName))
            {
                Log.Message($"[Project Vigilance] TileScarGuard suppressed permanent world tile scar ({o.def?.defName}) at tile {o.Tile}.");
                return false;
            }

            return true;
        }
    }
}
