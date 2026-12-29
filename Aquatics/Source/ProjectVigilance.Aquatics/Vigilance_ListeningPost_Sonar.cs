using ProjectVigilance.Core.Modules;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace ProjectVigilance.Geoscape.Sensory;

/// <summary>
/// Dedicated coastal hydrophone and acoustic telemetry installation deployed adjacent to a body of water.
/// Projects directional V-shaped sonar arrays across connected ocean and sea tiles up to 18 traversal rings.
/// </summary>
public class Vigilance_ListeningPost_Sonar : WorldObject, ISensorProvider
{
    public WorldObject? Source => this;

    public string SensorLabel => string.IsNullOrEmpty(LabelCap) ? "Automated Sonar Station" : LabelCap;

    public PlanetTile SensorTile => Tile;

    public float DetectionRadiusInTiles => 18f;

    public int IdentificationRadiusInTiles => 8;

    public IntelligenceTier MaxIntelligenceTier => IntelligenceTier.Classified;

    public bool IsStationary => true;

    public bool IsTechnological => true;

    public bool PenetratesTerrainMasking => false;

    public bool IsOceanicSonar => true;

    public SensorDomainFlags SensorDomain => SensorDomainFlags.Sonar;

    public bool IsSensorActive =>
        Spawned &&
        Faction == Faction.OfPlayer &&
        (!SonarTraversalUtility.CanEvaluateWorldGrid() || SonarTraversalUtility.HasCoastalAccess(Tile));

    public override void SpawnSetup()
    {
        base.SpawnSetup();
        VigilanceModuleManager.RegisterDynamicSensorHook?.Invoke(this);
        VigilanceModuleManager.PerformSensorySweepHook?.Invoke();
    }

    public override void PostRemove()
    {
        VigilanceModuleManager.DeregisterDynamicSensorHook?.Invoke(this);
        VigilanceModuleManager.PerformSensorySweepHook?.Invoke();
        base.PostRemove();
    }

    public override string GetInspectString()
    {
        string inspect = base.GetInspectString();
        if (!IsSensorActive && SonarTraversalUtility.CanEvaluateWorldGrid() && !SonarTraversalUtility.HasCoastalAccess(Tile))
        {
            string offlineMsg = "PV_Aquatics_SonarOfflineNoCoast".Translate();
            inspect = string.IsNullOrEmpty(inspect) ? offlineMsg : $"{inspect}\n{offlineMsg}";
        }
        else if (IsSensorActive)
        {
            string status = "PV_Aquatics_SonarActivePost".Translate(18, 8);
            inspect = string.IsNullOrEmpty(inspect) ? status : $"{inspect}\n{status}";
        }

        return inspect;
    }
}
