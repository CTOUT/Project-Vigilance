using ProjectVigilance.Core.Modules;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace ProjectVigilance.Geoscape.Sensory;

/// <summary>
/// Industrial coastal hydrophone station building.
/// Implements ISensorProvider to project acoustic detection coverage across adjacent connected water bodies.
/// </summary>
public class Geoscape_SonarArray : Building, ISensorProvider
{
    private CompPowerTrader? cachedPowerTrader;
    private CompFlickable? cachedFlickable;
    private CompBreakdownable? cachedBreakdownable;

    public CompPowerTrader? PowerTrader => cachedPowerTrader ??= GetComp<CompPowerTrader>();
    public CompFlickable? Flickable => cachedFlickable ??= GetComp<CompFlickable>();
    public CompBreakdownable? Breakdownable => cachedBreakdownable ??= GetComp<CompBreakdownable>();

    public WorldObject? Source => Map?.Parent;

    public string SensorLabel => def?.label?.CapitalizeFirst() ?? "Coastal Sonar Station";

    public PlanetTile SensorTile => Map != null ? Map.Tile : PlanetTile.Invalid;

    public float DetectionRadiusInTiles =>
        def?.GetModExtension<DefModExtension_Sensor>()?.detectionRadius ?? 18f;

    public int IdentificationRadiusInTiles =>
        Mathf.RoundToInt(def?.GetModExtension<DefModExtension_Sensor>()?.identificationRadius ?? 0f);

    public IntelligenceTier MaxIntelligenceTier =>
        def?.GetModExtension<DefModExtension_Sensor>()?.maxIntelligenceTier ?? IntelligenceTier.Contact;

    public bool IsSensorActive
    {
        get
        {
            if (!Spawned || Destroyed)
            {
                return false;
            }

            if (PowerTrader != null && !PowerTrader.PowerOn)
            {
                return false;
            }

            if (Flickable != null && !Flickable.SwitchIsOn)
            {
                return false;
            }

            if (Breakdownable != null && Breakdownable.BrokenDown)
            {
                return false;
            }

            if (!SensorTile.Valid)
            {
                return false;
            }

            return !SonarTraversalUtility.CanEvaluateWorldGrid() || SonarTraversalUtility.HasCoastalAccess(SensorTile);
        }
    }

    public bool IsStationary => true;

    public bool IsTechnological => true;

    public bool PenetratesTerrainMasking => false;

    public bool IsOceanicSonar => true;

    public SensorDomainFlags SensorDomain => SensorDomainFlags.Sonar;

    public override void SpawnSetup(Map map, bool respawningAfterLoad)
    {
        base.SpawnSetup(map, respawningAfterLoad);
        VigilanceModuleManager.RegisterDynamicSensorHook?.Invoke(this);
        VigilanceModuleManager.PerformSensorySweepHook?.Invoke();
    }

    public override void DeSpawn(DestroyMode mode = DestroyMode.Vanish)
    {
        VigilanceModuleManager.DeregisterDynamicSensorHook?.Invoke(this);
        VigilanceModuleManager.PerformSensorySweepHook?.Invoke();
        base.DeSpawn(mode);
    }

    public override string GetInspectString()
    {
        string inspect = base.GetInspectString();
        if (!IsSensorActive && SensorTile.Valid && SonarTraversalUtility.CanEvaluateWorldGrid() && !SonarTraversalUtility.HasCoastalAccess(SensorTile))
        {
            string noCoastMsg = "PV_Aquatics_SonarOfflineNoCoast".Translate();
            inspect = string.IsNullOrEmpty(inspect) ? noCoastMsg : $"{inspect}\n{noCoastMsg}";
        }
        else if (IsSensorActive)
        {
            string status = "PV_Aquatics_SonarActiveStation".Translate();
            inspect = string.IsNullOrEmpty(inspect) ? status : $"{inspect}\n{status}";
        }

        return inspect;
    }
}
