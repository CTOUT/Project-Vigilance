using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace ProjectVigilance.Geoscape.World;

public class GuestCohortRecord : IExposable
{
    public string groupLabel = string.Empty;
    public string GroupLabel => !string.IsNullOrEmpty(groupLabel) ? groupLabel : (faction != null ? $"{faction.Name} Cohort" : "Visiting Group");
    public Faction? faction;
    public List<Pawn> pawns = new();
    public bool hasDeparted;

    public GuestCohortRecord() { }

    public GuestCohortRecord(string label, Faction? f, IEnumerable<Pawn> cohortPawns)
    {
        groupLabel = label;
        faction = f;
        pawns = cohortPawns != null ? cohortPawns.Where(p => p != null).Distinct().ToList() : new List<Pawn>();
        hasDeparted = false;
    }

    public void ExposeData()
    {
        if (Scribe.mode == LoadSaveMode.Saving)
        {
            WorldPawnIntegrityUtility.PruneInvalidPawnReferences(pawns, removeDeadOrDestroyed: false);
        }

        Scribe_Values.Look(ref groupLabel, "groupLabel", string.Empty);
        Scribe_References.Look(ref faction, "faction");
        Scribe_Collections.Look(ref pawns, "pawns", LookMode.Reference);
        Scribe_Values.Look(ref hasDeparted, "hasDeparted", false);

        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            pawns ??= new List<Pawn>();
            pawns.RemoveAll(p => p == null || p.Discarded);
        }
    }
}
