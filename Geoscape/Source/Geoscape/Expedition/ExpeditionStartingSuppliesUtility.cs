using System.Collections.Generic;
using RimWorld;
using Verse;

namespace ProjectVigilance.Geoscape.Expedition;

/// <summary>
/// Domain helper governing default allowance (unforbidding) of starting supplies and equipment
/// arriving with colonists upon planetary expedition landfall and scenario start.
/// Ensures player starting resources, light survey kits, and colonist inventory are immediately
/// accessible, while strictly preserving forbidden states on ruins, ancient shrines, ambient
/// world-gen scatter, and hostile caches.
/// </summary>
public static class ExpeditionStartingSuppliesUtility
{
    /// <summary>
    /// Determines whether starting drop pods should forbid their contents on arrival.
    /// Defaults to false (allowing player starting gear), but respects user settings if disabled.
    /// </summary>
    public static bool ShouldForbidStartingDropPods()
    {
        if (GeoscapeMod.Settings != null && !GeoscapeMod.Settings.allowStartingSuppliesByDefault)
        {
            return true;
        }

        return false;
    }

    /// <summary>
    /// Determines whether an item spawned by <see cref="GenStep_ScatterThings"/> should be forbidden.
    /// ScenPart_ScatterThingsNearPlayerStart sets nearPlayerStart=true, representing player starting
    /// materials (e.g. initial steel, wood, meals). All other scatterers (ruins, shrines, ambient)
    /// pass nearPlayerStart=false and remain forbidden.
    /// </summary>
    public static bool ShouldForbidScatteredThing(GenStep_ScatterThings? step)
    {
        if (step != null && step.nearPlayerStart)
        {
            if (GeoscapeMod.Settings != null && !GeoscapeMod.Settings.allowStartingSuppliesByDefault)
            {
                return true;
            }

            return false;
        }

        return true;
    }

    /// <summary>
    /// Ensures all starting items deployed with pawns on landfall (and in colonist inventory)
    /// are set to allowed (unforbidden).
    /// </summary>
    public static void UnforbidStartingSupplies(Map? map, List<Thing>? startingItems)
    {
        if (GeoscapeMod.Settings != null && !GeoscapeMod.Settings.allowStartingSuppliesByDefault)
        {
            return;
        }

        if (startingItems != null)
        {
            for (int i = 0; i < startingItems.Count; i++)
            {
                Thing? item = startingItems[i];
                item?.SetForbidden(false, warnOnFail: false);
            }
        }

        UnforbidStartingPawnInventory();
    }

    /// <summary>
    /// Ensures any items residing in the starting pawns' inventories are set to allowed.
    /// </summary>
    public static void UnforbidStartingPawnInventory()
    {
        if (GeoscapeMod.Settings != null && !GeoscapeMod.Settings.allowStartingSuppliesByDefault)
        {
            return;
        }

        List<Pawn>? pawns = Find.GameInitData?.startingAndOptionalPawns;
        if (pawns == null)
        {
            return;
        }

        for (int i = 0; i < pawns.Count; i++)
        {
            Pawn? pawn = pawns[i];
            if (pawn?.inventory?.innerContainer != null)
            {
                foreach (Thing item in pawn.inventory.innerContainer)
                {
                    item?.SetForbidden(false, warnOnFail: false);
                }
            }
        }
    }
}
