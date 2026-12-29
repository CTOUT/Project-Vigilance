using ProjectVigilance.Geoscape.Sensory;
using Verse;

namespace ProjectVigilance.Geoscape.Sensory;

/// <summary>
/// Backward-compatible ThingComp stub for legacy CompWatchtower records saved in pre-1.7 savegames.
/// Captures and transfers the historical currentManningPawn reference into Building_Watchtower.Occupant
/// without throwing missing-type Scribe errors.
/// </summary>
public class CompWatchtowerMigrationStub : ThingComp
{
    private Pawn? currentManningPawn;
    private int lastMannedTick = -1;

    public Pawn? LegacyManningPawn => currentManningPawn;

    public int LastMannedTick => lastMannedTick;

    public override void PostExposeData()
    {
        base.PostExposeData();
        Scribe_References.Look(ref currentManningPawn, "currentManningPawn");
        Scribe_Values.Look(ref lastMannedTick, "lastMannedTick", -1);

        if (Scribe.mode == LoadSaveMode.ResolvingCrossRefs && currentManningPawn != null)
        {
            if (parent is Building_Watchtower tower && tower.Occupant == null)
            {
                tower.MigrateLegacyOccupant(currentManningPawn);
            }
        }
    }
}

/// <summary>
/// Retained type alias matching the exact CLR name from Milestone 1.6 saves to guarantee clean deserialization.
/// </summary>
public class CompWatchtower : CompWatchtowerMigrationStub
{
}
