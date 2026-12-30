using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using Verse;
using Verse.AI.Group;
using ProjectVigilance.Geoscape.Sensory;

namespace ProjectVigilance.Geoscape.World;

public partial class MapComponent_OverlandAmbush : MapComponent
{
    private bool isActive;
    private bool ambushSprung;
    private Faction? enemyFaction;
    private string contactName = string.Empty;
    private string factionName = string.Empty;
    private List<Pawn> trackedEnemies = new();
    private List<Pawn> allEnemies = new();
    private Lord? travelLord;
    private WorldObject_Incursion? sourceIncursion;
    private List<Pawn> escapedHostiles = new();
    private List<Pawn> capturedColonists = new();
    private List<IncursionEngagementRecord> engagements = new();
    private List<GuestCohortRecord> guestCohorts = new();
    private int lastCombatNoiseTick = -99999;
    private IntVec3 lastCombatNoisePos = IntVec3.Invalid;

    // Reusable per-tick / per-GUI scratch state to avoid hot-path LINQ allocations
    private readonly List<Pawn> scratchMobileEnemies = new();
    private readonly List<Pawn> scratchDownedEnemies = new();
    private readonly List<Pawn> scratchTrailingAnimals = new();
    private readonly List<Pawn> scratchExitedPawns = new();
    private int cachedColonistScanTick = -1;
    private bool cachedHasAnyColonist;
    private bool cachedHasMobileColonist;
    private bool cachedHasDownedColonist;

    public int LastCombatNoiseTick => lastCombatNoiseTick;
    public IntVec3 LastCombatNoisePos => lastCombatNoisePos;

    public MapComponent_OverlandAmbush(Map map) : base(map)
    {
    }

    public bool IsActive => isActive;
    public bool AmbushSprung => ambushSprung;
    public List<IncursionEngagementRecord> Engagements => engagements;
    public List<GuestCohortRecord> GuestCohorts => guestCohorts;
    public WorldObject_Incursion? SourceIncursion => engagements.FirstOrDefault(e => !e.isDisengaged)?.incursion ?? sourceIncursion;
    public string ContactName => SourceIncursion?.LabelCap ?? (!string.IsNullOrEmpty(contactName) ? contactName : "Approaching Force");
    public string FactionName => SourceIncursion?.Faction?.Name ?? enemyFaction?.Name ?? (!string.IsNullOrEmpty(factionName) ? factionName : "unknown forces");
    public List<Pawn> GetLivingEnemies() => allEnemies.Where(p => p != null && !p.Dead && !p.Destroyed).ToList();
    public List<Pawn> EscapedHostiles => escapedHostiles;
    public List<Pawn> CapturedColonists => capturedColonists;

    /// <summary>
    /// Returns true only when this component holds active or historical overland encounter,
    /// incursion, or guest-cohort tracking state rather than merely being default-attached by RimWorld.
    /// </summary>
    public bool HasEncounterState => OverlandAmbushStateEvaluator.IsOverlandEncounterState(
        isActive,
        ambushSprung,
        sourceIncursion != null,
        engagements.Count,
        guestCohorts.Count,
        enemyFaction != null && allEnemies.Count > 0,
        capturedColonists.Count);

    public bool HasCombatOrAmbushState => OverlandAmbushStateEvaluator.IsCombatOrAmbushState(
        ambushSprung,
        engagements.Any(e => e.wasEngagedInCombat || !e.isTransitOnly));

    internal static bool IsCombatOrAmbushState(bool ambushSprung, bool hasNonTransitOrCombatEngagement) =>
        OverlandAmbushStateEvaluator.IsCombatOrAmbushState(ambushSprung, hasNonTransitOrCombatEngagement);

    internal static bool IsOverlandEncounterState(
        bool isActive,
        bool ambushSprung,
        bool hasSourceIncursion,
        int engagementCount,
        int guestCohortCount,
        bool hasTrackedEnemyForce,
        int capturedColonistCount) =>
        OverlandAmbushStateEvaluator.IsOverlandEncounterState(
            isActive,
            ambushSprung,
            hasSourceIncursion,
            engagementCount,
            guestCohortCount,
            hasTrackedEnemyForce,
            capturedColonistCount);

    /// <summary>
    /// Yields all active incursions associated with this tactical encounter,
    /// whether tracked via multi-incursion Engagements or legacy SourceIncursion.
    /// Provides tracked living enemies, captured colonists, and contact labels in a single unified view.
    /// </summary>
    public IEnumerable<(WorldObject_Incursion incursion, List<Pawn> trackedHostiles, List<Pawn>? capturedPawns, string contactLabel)> GetActiveIncursionSummaries()
    {
        if (engagements != null && engagements.Count > 0)
        {
            for (int i = 0; i < engagements.Count; i++)
            {
                var record = engagements[i];
                if (record.incursion != null && record.incursion.Spawned)
                {
                    var living = record.trackedPawns
                        .Concat(record.escapedPawns ?? Enumerable.Empty<Pawn>())
                        .Where(p => p != null && !p.Dead && !p.Destroyed)
                        .Distinct()
                        .ToList();
                    yield return (record.incursion, living, record.capturedColonists, record.ContactLabel);
                }
            }
        }
        else if (sourceIncursion != null && sourceIncursion.Spawned)
        {
            var living = GetLivingEnemies();
            yield return (sourceIncursion, living, null, ContactName);
        }
    }

    public void RegisterGuestCohort(string label, Faction? f, IEnumerable<Pawn> cohortPawns)
    {
        if (cohortPawns == null) return;
        var list = cohortPawns.Where(p => p != null).Distinct().ToList();
        if (list.Count == 0) return;
        var cohort = new GuestCohortRecord(label, f, list);
        guestCohorts.Add(cohort);
        Log.Message($"[Project Vigilance] Registered independent guest cohort '{cohort.GroupLabel}' ({list.Count} pawns, Faction: {f?.Name ?? "Neutral"}) to overland map.");
    }

    public bool HasTrackedIncursionFor(Pawn raider)
    {
        if (raider == null) return false;
        return engagements.Any(e => e.trackedPawns.Contains(raider) || e.escapedPawns.Contains(raider)) ||
               (sourceIncursion != null && allEnemies.Contains(raider)) ||
               guestCohorts.Any(g => g.pawns.Contains(raider));
    }

    public bool HasTrackedIncursion(WorldObject_Incursion inc)
    {
        if (inc == null) return false;
        return engagements.Any(e => !e.isDisengaged && e.incursion == inc) ||
               (sourceIncursion == inc && !engagements.Any(e => e.incursion == inc && e.isDisengaged));
    }

    public void RegisterIncursion(WorldObject_Incursion inc, IEnumerable<Pawn>? enemies, bool markAmbushSprung = true)
    {
        if (inc == null) return;

        inc.IsEngagedInTacticalMap = true;

        var existingRecord = engagements.FirstOrDefault(e => e.incursion == inc);
        if (existingRecord != null)
        {
            if (enemies != null)
            {
                foreach (var p in enemies)
                {
                    if (p != null && !existingRecord.trackedPawns.Contains(p))
                    {
                        existingRecord.trackedPawns.Add(p);
                    }
                }
            }
            existingRecord.isDisengaged = false;
        }
        else
        {
            var record = new IncursionEngagementRecord(inc, enemies);
            engagements.Add(record);
        }

        bool isPrimaryIncursion = sourceIncursion == null || sourceIncursion == inc;
        if (sourceIncursion == null)
        {
            sourceIncursion = inc;
        }

        if (isPrimaryIncursion)
        {
            if (enemies != null)
            {
                foreach (var p in enemies)
                {
                    if (p != null)
                    {
                        if (!allEnemies.Contains(p)) allEnemies.Add(p);
                        if (!trackedEnemies.Contains(p)) trackedEnemies.Add(p);
                    }
                }
            }

            if (enemyFaction == null && inc.Faction != null)
            {
                enemyFaction = inc.Faction;
            }

            contactName = inc.LabelCap;
            factionName = inc.Faction?.Name ?? factionName;
        }

        if (markAmbushSprung)
        {
            ambushSprung = true;
        }
    }

    public void InitializeAmbush(
        Faction faction,
        List<Pawn> enemies,
        Lord? lord,
        string contact,
        string factionLabel,
        WorldObject_Incursion? incursion)
    {
        isActive = true;
        ambushSprung = false;
        enemyFaction = faction;
        travelLord = lord;
        allEnemies = enemies != null ? new List<Pawn>(enemies) : new List<Pawn>();
        trackedEnemies = new List<Pawn>(allEnemies);
        contactName = contact;
        factionName = factionLabel;
        sourceIncursion = incursion;

        if (sourceIncursion != null && sourceIncursion.Spawned)
        {
            RegisterIncursion(sourceIncursion, enemies, markAmbushSprung: false);
            var record = engagements.FirstOrDefault(e => e.incursion == sourceIncursion);
            if (record != null)
            {
                record.isTransitOnly = true;
                record.wasEngagedInCombat = false;
            }
            ambushSprung = false; // Ambush not sprung yet
        }
    }

    public void InitializeActiveCombat(
        Faction faction,
        List<Pawn> enemies,
        string contact,
        string factionLabel,
        WorldObject_Incursion? incursion)
    {
        isActive = false;
        ambushSprung = true;
        enemyFaction = faction;
        travelLord = null;
        allEnemies = enemies != null ? new List<Pawn>(enemies) : new List<Pawn>();
        trackedEnemies = new List<Pawn>(allEnemies);
        contactName = contact;
        factionName = factionLabel;
        sourceIncursion = incursion;

        if (sourceIncursion != null && sourceIncursion.Spawned)
        {
            RegisterIncursion(sourceIncursion, enemies);
        }
    }

    private bool HasActiveEngagements()
    {
        if (engagements == null) return false;
        for (int i = 0; i < engagements.Count; i++)
        {
            if (!engagements[i].isDisengaged)
            {
                return true;
            }
        }
        return false;
    }

    public bool ContainsTrackedPawn(Pawn? pawn)
    {
        if (pawn == null)
        {
            return false;
        }

        if (WorldPawnIntegrityUtility.ListContainsPawn(trackedEnemies, pawn) ||
            WorldPawnIntegrityUtility.ListContainsPawn(allEnemies, pawn) ||
            WorldPawnIntegrityUtility.ListContainsPawn(escapedHostiles, pawn) ||
            WorldPawnIntegrityUtility.ListContainsPawn(capturedColonists, pawn))
        {
            return true;
        }

        if (engagements != null)
        {
            for (int i = 0; i < engagements.Count; i++)
            {
                var record = engagements[i];
                if (WorldPawnIntegrityUtility.ListContainsPawn(record.trackedPawns, pawn) ||
                    WorldPawnIntegrityUtility.ListContainsPawn(record.escapedPawns, pawn) ||
                    WorldPawnIntegrityUtility.ListContainsPawn(record.capturedColonists, pawn))
                {
                    return true;
                }
            }
        }

        if (guestCohorts != null)
        {
            for (int i = 0; i < guestCohorts.Count; i++)
            {
                if (WorldPawnIntegrityUtility.ListContainsPawn(guestCohorts[i].pawns, pawn))
                {
                    return true;
                }
            }
        }

        return false;
    }

    internal void EnsureDespawnedTrackedPawnsInWorld()
    {
        WorldPawnIntegrityUtility.EnsureListInWorldPawns(escapedHostiles, isCaptiveColonist: false);
        WorldPawnIntegrityUtility.EnsureListInWorldPawns(capturedColonists, isCaptiveColonist: true);

        if (engagements != null)
        {
            for (int i = 0; i < engagements.Count; i++)
            {
                WorldPawnIntegrityUtility.EnsureListInWorldPawns(engagements[i].escapedPawns, isCaptiveColonist: false);
                WorldPawnIntegrityUtility.EnsureListInWorldPawns(engagements[i].capturedColonists, isCaptiveColonist: true);
            }
        }

        if (guestCohorts != null)
        {
            for (int i = 0; i < guestCohorts.Count; i++)
            {
                if (guestCohorts[i].hasDeparted)
                {
                    WorldPawnIntegrityUtility.EnsureListInWorldPawns(guestCohorts[i].pawns, isCaptiveColonist: false);
                }
            }
        }
    }

    public override void ExposeData()
    {
        base.ExposeData();
        if (Scribe.mode == LoadSaveMode.Saving)
        {
            EnsureDespawnedTrackedPawnsInWorld();
            WorldPawnIntegrityUtility.PruneInvalidPawnReferences(trackedEnemies, removeDeadOrDestroyed: false);
            WorldPawnIntegrityUtility.PruneInvalidPawnReferences(allEnemies, removeDeadOrDestroyed: false);
            WorldPawnIntegrityUtility.PruneInvalidPawnReferences(escapedHostiles, removeDeadOrDestroyed: false);
            WorldPawnIntegrityUtility.PruneInvalidPawnReferences(capturedColonists, removeDeadOrDestroyed: false);
        }

        Scribe_Values.Look(ref isActive, "isActive", false);
        Scribe_Values.Look(ref ambushSprung, "ambushSprung", false);
        Scribe_References.Look(ref enemyFaction, "enemyFaction");
        Scribe_Values.Look(ref contactName, "contactName", string.Empty);
        Scribe_Values.Look(ref factionName, "factionName", string.Empty);
        Scribe_Collections.Look(ref trackedEnemies, "trackedEnemies", LookMode.Reference);
        Scribe_Collections.Look(ref allEnemies, "allEnemies", LookMode.Reference);
        Scribe_References.Look(ref travelLord, "travelLord");
        Scribe_References.Look(ref sourceIncursion, "sourceIncursion");
        Scribe_Collections.Look(ref escapedHostiles, "escapedHostiles", LookMode.Reference);
        Scribe_Collections.Look(ref capturedColonists, "capturedColonists", LookMode.Reference);
        Scribe_Collections.Look(ref engagements, "engagements", LookMode.Deep);
        Scribe_Collections.Look(ref guestCohorts, "guestCohorts", LookMode.Deep);
        Scribe_Values.Look(ref lastCombatNoiseTick, "lastCombatNoiseTick", -99999);
        Scribe_Values.Look(ref lastCombatNoisePos, "lastCombatNoisePos", IntVec3.Invalid);

        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            trackedEnemies ??= new List<Pawn>();
            allEnemies ??= new List<Pawn>();
            escapedHostiles ??= new List<Pawn>();
            capturedColonists ??= new List<Pawn>();
            trackedEnemies.RemoveAll(p => p == null || p.Discarded);
            allEnemies.RemoveAll(p => p == null || p.Discarded);
            escapedHostiles.RemoveAll(p => p == null || p.Discarded);
            capturedColonists.RemoveAll(p => p == null || p.Discarded);
            engagements ??= new List<IncursionEngagementRecord>();
            guestCohorts ??= new List<GuestCohortRecord>();

            // Backward compatibility migration for saves with sourceIncursion
            if (engagements.Count == 0 && sourceIncursion != null)
            {
                engagements.Add(new IncursionEngagementRecord(sourceIncursion, allEnemies)
                {
                    escapedPawns = new List<Pawn>(escapedHostiles ?? new List<Pawn>()),
                    capturedColonists = new List<Pawn>(capturedColonists ?? new List<Pawn>()),
                    isDisengaged = !ambushSprung && !isActive
                });
            }
        }
    }
}
