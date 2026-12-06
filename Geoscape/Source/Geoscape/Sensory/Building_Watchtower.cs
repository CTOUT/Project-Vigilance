using System;
using RimWorld;
using UnityEngine;
using Verse;

namespace ProjectVigilance.Geoscape.Sensory;

/// <summary>
/// Specialized Building class for the Lookout Watchtower.
/// Dynamically selects the visual graphic based on construction material (Stuff):
/// - Woody -> Timber Stilt Lookout Tower
/// - Stony -> Dressed Stone Fortress Tower
/// - Metallic -> Industrial Steel Scaffolding Tower
/// </summary>
public class Building_Watchtower : Building
{
    private Graphic? cachedWatchtowerGraphic;

    public override Graphic Graphic
    {
        get
        {
            if (cachedWatchtowerGraphic != null)
            {
                return cachedWatchtowerGraphic;
            }

            cachedWatchtowerGraphic = ResolveWatchtowerGraphic();
            return cachedWatchtowerGraphic ?? base.Graphic;
        }
    }

    private Graphic? ResolveWatchtowerGraphic()
    {
        if (def?.graphicData == null)
        {
            return null;
        }

        string basePath = "ProjectVigilance/Geoscape/Buildings/Sensory/LookoutTower";
        string suffix = "_Wood";

        if (Stuff?.stuffProps?.categories != null)
        {
            if (Stuff.stuffProps.categories.Contains(StuffCategoryDefOf.Stony))
            {
                suffix = "_Stone";
            }
            else if (Stuff.stuffProps.categories.Contains(StuffCategoryDefOf.Metallic))
            {
                suffix = "_Metal";
            }
            else if (Stuff.stuffProps.categories.Contains(StuffCategoryDefOf.Woody))
            {
                suffix = "_Wood";
            }
        }

        GraphicData data = new();
        data.CopyFrom(def.graphicData);
        data.texPath = basePath + suffix;

        return data.GraphicColoredFor(this);
    }
}
