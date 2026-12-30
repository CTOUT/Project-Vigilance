using System;
using System.Reflection;
using HarmonyLib;
using ProjectVigilance.Core.Modules;
using ProjectVigilance.Geoscape.Migration;
using ProjectVigilance.Geoscape.Rules;
using ProjectVigilance.Geoscape.Sensory;
using ProjectVigilance.Geoscape.Settings;
using ProjectVigilance.Geoscape.World;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace ProjectVigilance.Geoscape;

public class GeoscapeMod : Mod
{
    public const string PackageId = "ProjectVigilance.Geoscape";
    private static GeoscapeSettings? settings;
    public static GeoscapeSettings Settings
    {
        get => settings ??= new GeoscapeSettings();
        set => settings = value;
    }

    public GeoscapeMod(ModContentPack content) : base(content)
    {
        Settings = GetSettings<GeoscapeSettings>();
        Settings.EnsureBuiltinTabsRegistered();
        VigilanceSettingsRegistry.OnWriteAllSettings += WriteSettings;
        RegisterModuleHooks();

        try
        {
            var harmony = new Harmony(PackageId);
            harmony.PatchAll(Assembly.GetExecutingAssembly());
            Log.Message($"[Project Vigilance] Initialized Module 1: Geoscape & Radar Grid ({FormatBuildDetails()}). Harmony patches applied.");
        }
        catch (Exception ex)
        {
            Log.Error($"[Project Vigilance] Failed to apply Geoscape Harmony patches: {ex}");
        }
    }

    public static string FormatBuildDetails()
    {
        string dirtySuffix = BuildInfo.IsDirty ? "-dirty" : string.Empty;
        string hashPart = !string.IsNullOrEmpty(BuildInfo.CommitHash) && BuildInfo.CommitHash != "unknown"
            ? $"+{BuildInfo.CommitHash}{dirtySuffix}"
            : dirtySuffix;

        string buildTag = $"v{BuildInfo.Version}.{BuildInfo.BuildNumber}{hashPart}";
        return $"{buildTag} | {BuildInfo.Configuration} | {BuildInfo.CommitDate}";
    }

    private static bool compatibilityRegistered;

    public static void RegisterBackCompatibilityConverter()
    {
        if (compatibilityRegistered)
        {
            return;
        }
        compatibilityRegistered = true;

        try
        {
            FieldInfo? chainField = AccessTools.Field(typeof(BackCompatibility), "conversionChain");
            if (chainField?.GetValue(null) is List<BackCompatibilityConverter> chain)
            {
                bool exists = false;
                for (int i = 0; i < chain.Count; i++)
                {
                    if (chain[i] is BackCompatibilityConverter_Watchtower)
                    {
                        exists = true;
                        break;
                    }
                }
                if (!exists)
                {
                    chain.Insert(0, new BackCompatibilityConverter_Watchtower());
                }
            }
        }
        catch (Exception ex)
        {
            Log.Warning($"[Project Vigilance] Could not register watchtower BackCompatibilityConverter: {ex.Message}");
        }
    }

    public static void RegisterModuleHooks()
    {
        VigilanceModuleManager.RegisterActiveModule(VigilanceModuleId.Geoscape);
        VigilanceModuleManager.DoUnifiedSettingsWindowContentsHook = static rect => Settings.DoWindowContents(rect);
        VigilanceModuleManager.GetVisibilityModeHook = static () => GeoscapeRules.VisibilityMode;
        VigilanceModuleManager.HasGroundRadarCoveringTileHook = HasGroundRadarCoveringTile;
        VigilanceModuleManager.GetSensorySweepRevisionHook = static () => SensoryManager.Instance?.SweepRevision ?? 0;
        VigilanceModuleManager.GetMaxGroundRadarRangeHook = GetMaxGroundRadarRange;
        VigilanceModuleManager.RegisterDynamicSensorHook = SensoryManager.RegisterDynamicSensor;
        VigilanceModuleManager.DeregisterDynamicSensorHook = SensoryManager.UnregisterDynamicSensor;
        VigilanceModuleManager.PerformSensorySweepHook = static () => SensoryManager.Instance?.PerformSensorySweep();
        VigilanceModuleManager.DeploySonarOutpostHook ??= DeploySonarOutpost;
        VigilanceModuleManager.HasPriorGeoscapeSaveDataHook = static () =>
            (SensoryManager.Instance?.LoadedFromSave == true) ||
            (ContactRegistry.Instance?.LoadedFromSave == true) ||
            (HazeReconnaissanceManager.Instance?.LoadedFromSave == true);
        VigilanceModuleManager.RecordModuleMigrationHook = static note =>
            GeoscapeCampaignRules.Active?.Record(RuleChangeKind.ModuleMigration, note: note);

        VigilanceModuleManager.BackCompatibleDefNameHook = BackCompatibilityConverter_Watchtower.ConvertDefName;
        VigilanceModuleManager.GetBackCompatibleTypeHook = BackCompatibilityConverter_Watchtower.ConvertType;
        VigilanceModuleManager.PostExposeDataHook = BackCompatibilityConverter_Watchtower.HandlePostExposeData;
        RegisterBackCompatibilityConverter();

        FactionDiscoveryTracker.IsEpistemicDiscoveryActiveHook = static () =>
            Settings.enableEpistemicFactionDiscovery &&
            GeoscapeRules.VisibilityMode != VisibilityMode.Omniscient;

        IncursionInterceptionUtility.OnIncursionIntercepted -= HandleIncursionIntercepted;
        IncursionInterceptionUtility.OnIncursionIntercepted += HandleIncursionIntercepted;
        IncursionInterceptionUtility.OnAmbushSprung -= HandleAmbushSprung;
        IncursionInterceptionUtility.OnAmbushSprung += HandleAmbushSprung;
    }

    private static void HandleIncursionIntercepted(WorldObject_Incursion incursion, Caravan caravan)
    {
        if (incursion?.Faction != null && incursion.Faction.def?.isPlayer != true)
        {
            FactionDiscoveryTracker.Instance?.Discover(incursion.Faction, "incursion_intercepted");
        }
    }

    private static void HandleAmbushSprung(WorldObject_Incursion incursion, Caravan? caravan)
    {
        if (incursion?.Faction != null && incursion.Faction.def?.isPlayer != true)
        {
            FactionDiscoveryTracker.Instance?.Discover(incursion.Faction, "ambush_sprung");
        }
    }

    private static float GetMaxGroundRadarRange(Map map)
    {
        if (map == null || !map.Tile.Valid)
        {
            return 0f;
        }

        SensoryManager? sensory = SensoryManager.Instance;
        if (sensory != null)
        {
            return sensory.GetMaxGroundRadarRangeForMap(map);
        }

        if (map.listerBuildings?.allBuildingsColonist == null)
        {
            return 0f;
        }

        float maxRange = 0f;
        var buildings = map.listerBuildings.allBuildingsColonist;
        for (int i = 0; i < buildings.Count; i++)
        {
            Building b = buildings[i];
            if (b == null || b.Destroyed)
            {
                continue;
            }

            ISensorProvider? radar = (b as ISensorProvider) ?? b.GetComp<CompRadar>();
            if (radar is { IsSensorActive: true, IsTechnological: true, IsOceanicSonar: false })
            {
                float range = radar.DetectionRadiusInTiles;
                if (range > maxRange)
                {
                    maxRange = range;
                }
            }
        }

        return maxRange;
    }

    private static bool HasGroundRadarCoveringTile(Map map, PlanetTile targetTile)
    {
        if (map == null || !map.Tile.Valid || !targetTile.Valid)
        {
            return false;
        }

        if (Find.World?.grid != null && map.Tile.Layer != targetTile.Layer)
        {
            return false;
        }

        float maxRange = GetMaxGroundRadarRange(map);
        if (maxRange <= 0f)
        {
            return false;
        }

        int maxSteps = Mathf.Max(1, Mathf.RoundToInt(maxRange));
        if (VigilanceModuleManager.DistanceCalculationOverrideHook != null)
        {
            return VigilanceModuleManager.DistanceCalculationOverrideHook(map.Tile, targetTile, maxSteps) <= maxSteps;
        }

        if (Find.World?.grid != null)
        {
            return Find.World.grid.ApproxDistanceInTiles(map.Tile, targetTile) <= maxRange;
        }

        return Math.Abs(map.Tile.tileId - targetTile.tileId) <= maxSteps;
    }

    private static void DeploySonarOutpost(PlanetTile targetTile)
    {
        var def = DefDatabase<WorldObjectDef>.GetNamedSilentFail("Vigilance_ListeningPost_Sonar")
            ?? DefDatabase<WorldObjectDef>.GetNamed("Vigilance_ListeningPost_Automated");

        var wo = WorldObjectMaker.MakeWorldObject(def);
        wo.Tile = targetTile;
        wo.SetFaction(Faction.OfPlayer);
        if (wo is WorldObject_ListeningPost post)
        {
            post.Kind = ListeningPostKind.AutomatedSonar;
        }
        Find.WorldObjects.Add(wo);
        SensoryManager.Instance?.PerformSensorySweep();
        WorldDrawLayer_RadarCoverage.Instance?.SetDirty();

        Messages.Message($"Deployed operational Sonar Station at tile {targetTile}.", MessageTypeDefOf.PositiveEvent, false);
    }

    public override void DoSettingsWindowContents(Rect inRect)
    {
        ProjectVigilance.Core.VigilanceCoreMod.DrawUnifiedOptionsWindowForModule(PackageId, "Sensory", inRect);
    }

    public override void WriteSettings()
    {
        base.WriteSettings();
        VigilanceSettingsRegistry.NotifyWriteAllSettings();
    }

    public override string SettingsCategory() => "Project Vigilance — Geoscape";
}

[StaticConstructorOnStartup]
internal static class GeoscapeStartup
{
    static GeoscapeStartup()
    {
        GeoscapeMod.RegisterModuleHooks();
    }
}

