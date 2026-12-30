using System;
using System.Xml;
using ProjectVigilance.Geoscape.Sensory;
using Verse;

namespace ProjectVigilance.Geoscape.Migration;

/// <summary>
/// Intercepts historical watchtower ThingDefs, JobDefs, and C# class names in existing savegames,
/// cleanly redirecting them into 5x7 Building_Watchtower and PV_ManWatchtower instances.
/// </summary>
public class BackCompatibilityConverter_Watchtower : BackCompatibilityConverter
{
    public const string CanonicalTowerDefName = "Geoscape_LookoutTower";
    public static readonly string CanonicalJobDefName = nameof(JobDefOf_Watchtower.PV_ManWatchtower);

    public override bool AppliesToVersion(int majorVer, int minorVer) => true;

    public override string BackCompatibleDefName(Type defType, string defName, bool forDefInjections, XmlNode node)
    {
        return ConvertDefName(defType, defName, forDefInjections, node)!;
    }

    public static string? ConvertDefName(Type defType, string defName, bool forDefInjections, XmlNode? node)
    {
        if (string.IsNullOrEmpty(defName))
        {
            return null;
        }

        if (defType == typeof(ThingDef) || typeof(BuildableDef).IsAssignableFrom(defType))
        {
            if (defName == "Geoscape_Watchtower" ||
                defName == "Geoscape_LookoutTower_Wood" ||
                defName == "Geoscape_LookoutTower_Stone" ||
                defName == "Geoscape_LookoutTower_Metal" ||
                defName == "Geoscape_Watchtower_Wood" ||
                defName == "Geoscape_Watchtower_Stone" ||
                defName == "Geoscape_Watchtower_Metal" ||
                defName == "Vigilance_LookoutTower" ||
                defName == "Vigilance_Watchtower")
            {
                return CanonicalTowerDefName;
            }

            if (defName.StartsWith("Geoscape_Watchtower_", StringComparison.Ordinal) ||
                defName.StartsWith("Vigilance_Watchtower_", StringComparison.Ordinal))
            {
                if (defName.EndsWith("_Blueprint", StringComparison.Ordinal))
                {
                    return "Geoscape_LookoutTower_Blueprint";
                }
                if (defName.EndsWith("_Frame", StringComparison.Ordinal))
                {
                    return "Geoscape_LookoutTower_Frame";
                }
                return CanonicalTowerDefName;
            }
        }

        if (defType == typeof(JobDef))
        {
            if (defName == "Geoscape_ManWatchtower" ||
                defName == "Geoscape_Watchtower_Man" ||
                defName == "Vigilance_ManWatchtower")
            {
                return CanonicalJobDefName;
            }
        }

        return null;
    }

    public override Type GetBackCompatibleType(Type baseType, string providedClassName, XmlNode node)
    {
        return ConvertType(baseType, providedClassName, node)!;
    }

    public static Type? ConvertType(Type baseType, string providedClassName, XmlNode? node)
    {
        if (string.IsNullOrEmpty(providedClassName))
        {
            return null;
        }

        if (typeof(Thing).IsAssignableFrom(baseType))
        {
            string? defText = node?["def"]?.InnerText;
            if (IsWatchtowerDefName(defText))
            {
                if (providedClassName == "Building" ||
                    providedClassName == "Verse.Building" ||
                    providedClassName == "Building_Bed" ||
                    providedClassName == "RimWorld.Building_Bed" ||
                    providedClassName == "ProjectVigilance.Geoscape.Sensory.Building_LookoutTower" ||
                    providedClassName == "Building_LookoutTower" ||
                    providedClassName == "ProjectVigilance.Geoscape.Sensory.Building_Watchtower" ||
                    providedClassName == "Building_Watchtower")
                {
                    return typeof(Building_Watchtower);
                }
            }
        }

        if (typeof(ThingComp).IsAssignableFrom(baseType))
        {
            if (providedClassName == "ProjectVigilance.Geoscape.Sensory.CompWatchtower" ||
                providedClassName == "CompWatchtower" ||
                providedClassName == "ProjectVigilance.Geoscape.Sensory.CompWatchtowerMigrationStub")
            {
                return typeof(CompWatchtowerMigrationStub);
            }
        }

        return null;
    }

    public static bool IsWatchtowerDefName(string? defName)
    {
        if (string.IsNullOrEmpty(defName))
        {
            return false;
        }

        return defName == CanonicalTowerDefName ||
               defName == "Geoscape_Watchtower" ||
               defName == "Geoscape_LookoutTower_Wood" ||
               defName == "Geoscape_LookoutTower_Stone" ||
               defName == "Geoscape_LookoutTower_Metal" ||
               defName == "Geoscape_Watchtower_Wood" ||
               defName == "Geoscape_Watchtower_Stone" ||
               defName == "Geoscape_Watchtower_Metal" ||
               defName == "Vigilance_LookoutTower" ||
               defName == "Vigilance_Watchtower";
    }

    public override void PostExposeData(object obj)
    {
        HandlePostExposeData(obj);
    }

    public static void HandlePostExposeData(object obj)
    {
        if (obj is Building_Watchtower tower && Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            if (tower.Stuff == null)
            {
                ThingDef? defaultStuff = WatchtowerSaveMigrationUtility.ResolveDefaultStuffForTier(WatchtowerMaterialTier.Wood);
                if (defaultStuff != null)
                {
                    tower.SetStuffDirectSafe(defaultStuff);
                }
            }
        }
    }
}
