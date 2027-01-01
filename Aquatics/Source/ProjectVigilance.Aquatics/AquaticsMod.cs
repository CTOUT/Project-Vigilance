using ProjectVigilance.Core;
using ProjectVigilance.Core.Modules;
using ProjectVigilance.Geoscape.Settings;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace ProjectVigilance.Geoscape.Sensory;

/// <summary>
/// RimWorld Mod entry point for Project Vigilance - Aquatic Operations &amp; Sonar.
/// </summary>
public class AquaticsMod : Mod
{
    public const string PackageId = "ProjectVigilance.Aquatics";

    public AquaticsMod(ModContentPack content) : base(content)
    {
        RegisterModuleHooks();
        Log.Message("[Project Vigilance] Initialized Module: Aquatic Operations & Sonar.");
    }

    public static void RegisterModuleHooks()
    {
        VigilanceModuleManager.RegisterActiveModule(VigilanceModuleId.Aquatics);

        VigilanceModuleManager.SonarDistanceHook = (from, to, maxSteps) =>
        {
            if (!SonarTraversalUtility.IsTileWaterCovered(to))
            {
                return (false, -1);
            }

            if (SonarTraversalUtility.TryGetSonarDetectionDistance(from, to, maxSteps, out int dist))
            {
                return (true, dist);
            }

            return (false, -1);
        };

        VigilanceModuleManager.SonarCoverageHook = (origin, radius, idRadius, covered, identified) =>
        {
            SonarTraversalUtility.PopulateSonarCoverage(origin, radius, idRadius, covered, identified);
        };

        VigilanceModuleManager.BathymetryEvaluationHook = tile =>
        {
            BathymetricTileData data = OceanicBathymetryUtility.EvaluateBathymetry(tile);
            return (data.IsWaterCovered, data.DepthMeters, (int)data.Zone);
        };

        VigilanceModuleManager.DeploySonarOutpostHook = tile =>
        {
            WorldObjectDef? def = DefDatabase<WorldObjectDef>.GetNamedSilentFail("Vigilance_ListeningPost_Sonar");
            if (def == null)
            {
                return;
            }

            var wo = WorldObjectMaker.MakeWorldObject(def);
            wo.Tile = tile;
            wo.SetFaction(Faction.OfPlayer);
            Find.WorldObjects?.Add(wo);
        };
    }

    public override void DoSettingsWindowContents(Rect inRect)
    {
        VigilanceCoreMod.DrawUnifiedOptionsWindowForModule(PackageId, "Radar", inRect);
    }

    public override void WriteSettings()
    {
        base.WriteSettings();
        VigilanceSettingsRegistry.NotifyWriteAllSettings();
    }

    public override string SettingsCategory() => "Project Vigilance — Aquatics";
}

[StaticConstructorOnStartup]
internal static class AquaticsStartup
{
    static AquaticsStartup()
    {
        AquaticsMod.RegisterModuleHooks();
    }
}
