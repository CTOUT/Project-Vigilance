using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace ProjectVigilance.Geoscape.World;

public class IncursionEngagementRecord : IExposable
{
    public WorldObject_Incursion? incursion;
    public int trackingId;
    public Faction? faction;
    public string contactLabel = string.Empty;
    public string ContactLabel => incursion?.LabelCap ?? (!string.IsNullOrEmpty(contactLabel) ? contactLabel : "Contact");
    public List<Pawn> trackedPawns = new();
    public List<Pawn> escapedPawns = new();
    public List<Pawn> capturedColonists = new();
    public bool isDisengaged;
    public bool isTransitOnly;
    public bool wasEngagedInCombat;

    public IncursionEngagementRecord() { }

    public IncursionEngagementRecord(WorldObject_Incursion inc, IEnumerable<Pawn>? pawns)
    {
        incursion = inc;
        trackingId = inc.TrackingId;
        faction = inc.Faction;
        contactLabel = inc.LabelCap;
        trackedPawns = pawns != null ? pawns.Where(p => p != null).Distinct().ToList() : new List<Pawn>();
        isDisengaged = false;
    }

    public void ExposeData()
    {
        if (Scribe.mode == LoadSaveMode.Saving)
        {
            WorldPawnIntegrityUtility.PruneInvalidPawnReferences(trackedPawns, removeDeadOrDestroyed: false);
            WorldPawnIntegrityUtility.PruneInvalidPawnReferences(escapedPawns, removeDeadOrDestroyed: false);
            WorldPawnIntegrityUtility.PruneInvalidPawnReferences(capturedColonists, removeDeadOrDestroyed: false);
        }

        Scribe_References.Look(ref incursion, "incursion");
        Scribe_Values.Look(ref trackingId, "trackingId", 0);
        Scribe_References.Look(ref faction, "faction");
        Scribe_Values.Look(ref contactLabel, "contactLabel", string.Empty);
        Scribe_Collections.Look(ref trackedPawns, "trackedPawns", LookMode.Reference);
        Scribe_Collections.Look(ref escapedPawns, "escapedPawns", LookMode.Reference);
        Scribe_Collections.Look(ref capturedColonists, "capturedColonists", LookMode.Reference);
        Scribe_Values.Look(ref isDisengaged, "isDisengaged", false);
        Scribe_Values.Look(ref isTransitOnly, "isTransitOnly", false);
        Scribe_Values.Look(ref wasEngagedInCombat, "wasEngagedInCombat", false);

        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            trackedPawns ??= new List<Pawn>();
            escapedPawns ??= new List<Pawn>();
            capturedColonists ??= new List<Pawn>();
            trackedPawns.RemoveAll(p => p == null || p.Discarded);
            escapedPawns.RemoveAll(p => p == null || p.Discarded);
            capturedColonists.RemoveAll(p => p == null || p.Discarded);
        }
    }
}
