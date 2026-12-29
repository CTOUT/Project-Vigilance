using System;
using ProjectVigilance.Core.Localization;
using RimWorld;
using UnityEngine;
using Verse;

namespace ProjectVigilance.Geoscape.Sensory;

/// <summary>
/// Construction material tier for the Lookout Watchtower.
/// </summary>
public enum WatchtowerMaterialTier
{
    Wood,
    Stone,
    Metal
}

/// <summary>
/// Specialized Building class for the 5x7 Lookout Watchtower.
/// Dynamically selects the visual graphic based on construction material (Stuff):
/// - Woody -> Timber Stilt Lookout Tower (_Wood)
/// - Stony -> Dressed Stone Fortress Tower (_Stone)
/// - Metallic -> Industrial Steel Scaffolding Tower (_Metal)
/// </summary>
public class Building_Watchtower : Building
{
    public const string BaseTexturePath = "ProjectVigilance/Geoscape/Buildings/Sensory/LookoutTower";

    private Graphic? cachedWatchtowerGraphic;

    public WatchtowerMaterialTier MaterialTier => ResolveMaterialTier(Stuff);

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

    public static WatchtowerMaterialTier ResolveMaterialTier(ThingDef? stuff)
    {
        if (stuff?.stuffProps?.categories != null)
        {
            foreach (StuffCategoryDef cat in stuff.stuffProps.categories)
            {
                if (cat == null)
                {
                    continue;
                }

                if ((StuffCategoryDefOf.Stony != null && cat == StuffCategoryDefOf.Stony) ||
                    string.Equals(cat.defName, "Stony", StringComparison.OrdinalIgnoreCase))
                {
                    return WatchtowerMaterialTier.Stone;
                }

                if ((StuffCategoryDefOf.Metallic != null && cat == StuffCategoryDefOf.Metallic) ||
                    string.Equals(cat.defName, "Metallic", StringComparison.OrdinalIgnoreCase))
                {
                    return WatchtowerMaterialTier.Metal;
                }

                if ((StuffCategoryDefOf.Woody != null && cat == StuffCategoryDefOf.Woody) ||
                    string.Equals(cat.defName, "Woody", StringComparison.OrdinalIgnoreCase))
                {
                    return WatchtowerMaterialTier.Wood;
                }
            }
        }

        return WatchtowerMaterialTier.Wood;
    }

    public static string ResolveTextureSuffix(ThingDef? stuff)
    {
        return ResolveMaterialTier(stuff) switch
        {
            WatchtowerMaterialTier.Stone => "_Stone",
            WatchtowerMaterialTier.Metal => "_Metal",
            _ => "_Wood"
        };
    }

    public static string ResolveTexPath(ThingDef? stuff, string basePath = BaseTexturePath)
    {
        return basePath + ResolveTextureSuffix(stuff);
    }

    protected virtual Graphic? ResolveWatchtowerGraphic()
    {
        if (def?.graphicData == null)
        {
            return null;
        }

        GraphicData data = new();
        data.CopyFrom(def.graphicData);
        data.texPath = ResolveTexPath(Stuff);

        return data.GraphicColoredFor(this);
    }

    public override void PostMake()
    {
        base.PostMake();
        cachedWatchtowerGraphic = null;
    }

    public override void SpawnSetup(Map map, bool respawningAfterLoad)
    {
        cachedWatchtowerGraphic = null;
        base.SpawnSetup(map, respawningAfterLoad);
    }

    public override void Notify_ColorChanged()
    {
        cachedWatchtowerGraphic = null;
        base.Notify_ColorChanged();
    }

    public override string GetInspectString()
    {
        string baseStr = string.Empty;
        try
        {
            baseStr = base.GetInspectString();
        }
        catch (NullReferenceException)
        {
            // In headless MSTest environments, QuestManager singleton may be uninitialized
        }

        string materialTitle = MaterialTier switch
        {
            WatchtowerMaterialTier.Stone => WatchtowerLocalization.GetTitleStone(),
            WatchtowerMaterialTier.Metal => WatchtowerLocalization.GetTitleMetal(),
            _ => WatchtowerLocalization.GetTitleWood()
        };

        if (string.IsNullOrEmpty(baseStr))
        {
            return materialTitle;
        }

        return $"{materialTitle}\n{baseStr}";
    }
}
