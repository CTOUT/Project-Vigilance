using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using Verse;
using Verse.AI;
using Verse.AI.Group;
using ProjectVigilance.Geoscape.Sensory;

namespace ProjectVigilance.Geoscape.World;

public partial class MapComponent_OverlandAmbush
{
    public void Notify_TransitLordsGunfire(IntVec3 pos, float radius = 45f)
    {
        if (map?.lordManager?.lords == null) return;
        for (int i = 0; i < map.lordManager.lords.Count; i++)
        {
            Lord lord = map.lordManager.lords[i];
            if (lord.LordJob is LordJob_IncursionTransit transitJob)
            {
                transitJob.Notify_GunfireHeard(pos, radius);
            }
        }
    }

    public void Notify_DamageTaken(Pawn victim, DamageInfo dinfo)
    {
        if (victim != null && dinfo.Instigator != null)
        {
            lastCombatNoiseTick = Find.TickManager.TicksGame;
            lastCombatNoisePos = victim.Position;
            Notify_TransitLordsGunfire(victim.Position, 30f);
        }

        if (!isActive || ambushSprung)
        {
            return;
        }

        // Only player-caused damage breaks concealment
        if (!IsPlayerCausedDamage(dinfo))
        {
            return;
        }

        string instigatorName = dinfo.Instigator?.LabelShort ?? "your forces";
        string victimName = victim?.LabelShort ?? "a target";
        string damageLabel = dinfo.Def?.label ?? "attack";
        SpringAmbush($"{victimName} was struck by {instigatorName} ({damageLabel})!");
    }

    public void Notify_WeaponDischarged(Pawn caster)
    {
        lastCombatNoiseTick = Find.TickManager.TicksGame;
        if (caster != null)
        {
            lastCombatNoisePos = caster.Position;
            Notify_TransitLordsGunfire(caster.Position, 45f);
        }

        if (!isActive || ambushSprung)
        {
            return;
        }

        if (caster != null && (caster.Faction == Faction.OfPlayer || caster.IsColonist))
        {
            SpringAmbush($"{caster.LabelShort} opened fire, breaking concealment!");
        }
    }

    private static bool IsPlayerCausedDamage(DamageInfo dinfo)
    {
        if (dinfo.Instigator == null)
        {
            return false;
        }

        // Player faction direct attribution (colonist, tamed animal, player mechanoid)
        if (dinfo.Instigator.Faction == Faction.OfPlayer)
        {
            return true;
        }

        // Colonist or guest pawn instigator
        if (dinfo.Instigator is Pawn pawn && (pawn.Faction == Faction.OfPlayer || pawn.HostFaction == Faction.OfPlayer || pawn.IsColonist))
        {
            return true;
        }

        // Player-owned defense, trap, or turret
        if (dinfo.Instigator is Building building && building.Faction == Faction.OfPlayer)
        {
            return true;
        }

        return false;
    }

    public void SprungAmbush(string reason) => SpringAmbush(reason);

    public void SpringAmbush(string reason)
    {
        if (!isActive || ambushSprung)
        {
            return;
        }

        ambushSprung = true;
        isActive = false;

        if (sourceIncursion != null)
        {
            IncursionInterceptionUtility.Notify_AmbushSprung(sourceIncursion, null);
        }

        Log.Message($"[Project Vigilance] Ambush sprung on map {map.uniqueID}. Reason: {reason}");

        // Keep world incursion marked as engaged in tactical map
        if (sourceIncursion != null && sourceIncursion.Spawned)
        {
            sourceIncursion.IsEngagedInTacticalMap = true;
            var record = engagements.FirstOrDefault(e => e.incursion == sourceIncursion);
            if (record != null)
            {
                record.isTransitOnly = false;
                record.wasEngagedInCombat = true;
            }
        }

        // Re-enable FireAtWill for drafted player colonists now that concealment is broken
        var spawnedColonists = map.mapPawns?.FreeColonistsSpawned;
        if (spawnedColonists != null)
        {
            for (int i = 0; i < spawnedColonists.Count; i++)
            {
                Pawn col = spawnedColonists[i];
                if (col?.drafter != null && col.drafter.Drafted)
                {
                    col.drafter.FireAtWill = true;
                }
            }
        }

        // Transition remaining active enemies of the ambushed faction to AssaultColony combat LordJob
        var activeEnemies = trackedEnemies
            .Where(p => p != null && !p.Dead && !p.Downed && p.Spawned && (enemyFaction == null || p.Faction == enemyFaction))
            .ToList();
        if (activeEnemies.Count > 0 && enemyFaction != null)
        {
            // Detach all active enemies from any existing lords (travelLord, trade lord, or prior combat lord)
            for (int i = 0; i < activeEnemies.Count; i++)
            {
                Pawn enemy = activeEnemies[i];
                Lord existingLord = enemy.GetLord();
                if (existingLord != null)
                {
                    existingLord.RemovePawn(enemy);
                    if (existingLord.ownedPawns.Count == 0 && map.lordManager.lords.Contains(existingLord))
                    {
                        map.lordManager.RemoveLord(existingLord);
                    }
                }
            }

            if (travelLord != null && map.lordManager.lords.Contains(travelLord))
            {
                map.lordManager.RemoveLord(travelLord);
            }

            bool canHumanlikeSteal = enemyFaction.def?.humanlikeFaction ?? activeEnemies.Any(p => p != null && p.RaceProps.Humanlike);
            LordJob combatJob = new LordJob_AssaultColony(
                enemyFaction,
                canKidnap: true,
                canTimeoutOrFlee: true,
                sappers: false,
                useAvoidGridSmart: false,
                canSteal: canHumanlikeSteal);
            LordMaker.MakeNewLord(enemyFaction, combatJob, map, activeEnemies);
        }

        Find.TickManager.Notify_GeneratedPotentiallyHostileMap();

        TaggedString label = "Ambush Sprung: " + contactName;
        TaggedString text = $"Your strike team's ambush against {contactName} from {factionName} has been sprung!\n\n" +
                            $"Trigger: {reason}\n\n" +
                            $"The enemy column has broken travel formation and is scrambling into combat positions to counterattack. Prepare your forces!\n\n" +
                            $"Tip: Select any colonist to use Attempt Retreat or Reform Caravan at any time.";

        LetterDef def = PV_LetterDefOf.PV_TacticalEncounter_Threat ?? LetterDefOf.ThreatBig;
        var ambushLetter = (ChoiceLetter_TacticalEncounter)LetterMaker.MakeLetter(def);
        ambushLetter.label = label;
        ambushLetter.text = text;
        ambushLetter.battleMap = map;
        ambushLetter.targetWorldObject = map.Parent ?? (WorldObject?)sourceIncursion;
        ambushLetter.targetTile = map.Tile;
        ambushLetter.battleButtonLabel = "Go to Battlescape";
        ambushLetter.worldButtonLabel = "Go to cell (Geoscape)";
        ambushLetter.lookTargets = new LookTargets(activeEnemies.Concat(map.mapPawns?.FreeColonistsSpawned ?? Enumerable.Empty<Pawn>()));

        Find.LetterStack.ReceiveLetter(ambushLetter);
        Find.TickManager.CurTimeSpeed = TimeSpeed.Paused;
    }

    public void Notify_PawnExitedMap(Pawn raider, Pawn? captive)
    {
        if (raider != null && !escapedHostiles.Contains(raider))
        {
            escapedHostiles.Add(raider);
        }

        var record = raider != null ? engagements.FirstOrDefault(e => !e.isDisengaged && e.trackedPawns.Contains(raider)) : null;
        if (record != null)
        {
            if (raider != null && !record.escapedPawns.Contains(raider))
            {
                record.escapedPawns.Add(raider);
            }

            if (captive != null && !record.capturedColonists.Contains(captive))
            {
                record.capturedColonists.Add(captive);
                if (record.faction?.kidnapped != null && record.faction.kidnapped.KidnappedPawnsListForReading.Contains(captive))
                {
                    record.faction.kidnapped.RemoveKidnappedPawn(captive);
                }
                if (record.incursion != null)
                {
                    record.incursion.AddKidnappedColonist(captive);
                }
                Log.Message($"[Project Vigilance] Colonist {captive.LabelShort} abducted by escaping {raider?.LabelShort} from incursion {record.contactLabel}. Retained for overland pursuit.");
            }
        }
        else if (sourceIncursion != null)
        {
            if (captive != null && !capturedColonists.Contains(captive))
            {
                if (enemyFaction?.kidnapped != null && enemyFaction.kidnapped.KidnappedPawnsListForReading.Contains(captive))
                {
                    enemyFaction.kidnapped.RemoveKidnappedPawn(captive);
                }
                sourceIncursion.AddKidnappedColonist(captive);
            }
        }

        if (captive != null && !capturedColonists.Contains(captive))
        {
            capturedColonists.Add(captive);
        }
    }

    public void DepartGuestCohorts()
    {
        if (guestCohorts == null || guestCohorts.Count == 0) return;

        for (int i = 0; i < guestCohorts.Count; i++)
        {
            var cohort = guestCohorts[i];
            if (cohort.hasDeparted) continue;

            var livingPawns = cohort.pawns.Where(p => p != null && p.Spawned && !p.Dead && !p.Downed).ToList();
            if (livingPawns.Count > 0)
            {
                Faction cohortFaction = cohort.faction ?? livingPawns[0].Faction;
                for (int p = 0; p < livingPawns.Count; p++)
                {
                    Lord? existingLord = livingPawns[p].GetLord();
                    if (existingLord != null)
                    {
                        existingLord.RemovePawn(livingPawns[p]);
                        if (existingLord.ownedPawns.Count == 0 && map.lordManager.lords.Contains(existingLord))
                        {
                            map.lordManager.RemoveLord(existingLord);
                        }
                    }
                }

                LordJob exitJob = new LordJob_ExitMapBest(LocomotionUrgency.Walk, canDig: true, canDefendSelf: true);
                LordMaker.MakeNewLord(cohortFaction, exitJob, map, livingPawns);

                Log.Message($"[Project Vigilance] Guest cohort '{cohort.groupLabel}' ordered to depart overland encounter map cleanly.");
                Messages.Message($"{cohort.groupLabel} has gathered their survivors and is departing the area.", new GlobalTargetInfo(livingPawns[0].Position, map), MessageTypeDefOf.NeutralEvent);
            }
            cohort.hasDeparted = true;
        }
    }

    public void Notify_MapAboutToBeDeinited()
    {
        Log.Message($"[Project Vigilance] Map {map.Index} ({map.Parent?.LabelCap ?? "Encounter Map"}) about to be deinited. Evacuating tracked incursion and guest pawns...");

        // 1. Evacuate Engagements
        if (engagements != null && engagements.Count > 0)
        {
            for (int i = 0; i < engagements.Count; i++)
            {
                var record = engagements[i];
                if (record.incursion == null || !record.incursion.Spawned) continue;

                var livingPawns = record.trackedPawns
                    .Concat(record.escapedPawns)
                    .Where(p => p != null && !p.Dead && !p.Destroyed)
                    .Distinct()
                    .ToList();

                for (int pIdx = 0; pIdx < livingPawns.Count; pIdx++)
                {
                    Pawn p = livingPawns[pIdx];
                    Lord? lord = p.GetLord();
                    if (lord != null)
                    {
                        lord.RemovePawn(p);
                    }

                    if (p.Spawned)
                    {
                        p.DeSpawn(DestroyMode.Vanish);
                    }

                    if (Find.WorldPawns != null)
                    {
                        if (!Find.WorldPawns.Contains(p))
                        {
                            Find.WorldPawns.PassToWorld(p, PawnDiscardDecideMode.KeepForever);
                        }
                        Find.WorldPawns.ForcefullyKeptPawns.Add(p);
                    }

                    if (IncursionTrackingHelper.TryGetTraderIncursionFor(p, out var guestIncursion) && guestIncursion != null)
                    {
                        IncursionTrackingHelper.EnsureTraderComponents(p, guestIncursion);
                    }
                }

                List<Pawn> survivors;
                if (record.isTransitOnly && !record.wasEngagedInCombat)
                {
                    survivors = livingPawns;
                    record.incursion.SetCommittedPawns(survivors);
                    record.incursion.IsEngagedInTacticalMap = false;

                    if (record.incursion.IsUnderlyingTradeCaravan && !record.incursion.IsTradeMissionAborted)
                    {
                        if (record.incursion.TraderPawn == null || record.incursion.TraderPawn.Dead || record.incursion.TraderPawn.Destroyed || !survivors.Contains(record.incursion.TraderPawn))
                        {
                            record.incursion.AbortTradeMission("caravan master lost on battlefield");
                        }
                    }

                    if (!record.incursion.IsRetreating && !record.incursion.IsTurningBack)
                    {
                        record.incursion.AdvancePathTile();
                    }
                    Log.Message($"[Project Vigilance] Incursion {record.incursion.TrackingId} ({record.contactLabel}) safely evacuated upon map deinit (peaceful transit). Survivors: {survivors.Count}. Continuing to tile {record.incursion.DestinationTile}.");
                }
                else
                {
                    var escapedLiving = record.escapedPawns.Where(p => p != null && !p.Dead && !p.Destroyed).ToList();
                    survivors = escapedLiving.Count > 0 ? escapedLiving : livingPawns.Where(p => !p.Downed).ToList();

                    if (survivors.Count > 0)
                    {
                        record.incursion.TransitionToOverlandRetreat(survivors, record.capturedColonists, map);
                        Log.Message($"[Project Vigilance] Incursion {record.incursion.TrackingId} ({record.contactLabel}) evacuated upon map deinit with {survivors.Count} survivors.");
                    }
                    else
                    {
                        record.incursion.Destroy();
                        Log.Message($"[Project Vigilance] Incursion {record.incursion.TrackingId} ({record.contactLabel}) had 0 survivors upon map deinit. Destroyed.");
                    }
                }

                record.isDisengaged = true;
            }
        }
        else if (sourceIncursion != null && sourceIncursion.Spawned)
        {
            var livingPawns = allEnemies
                .Concat(escapedHostiles)
                .Where(p => p != null && !p.Dead && !p.Destroyed)
                .Distinct()
                .ToList();

            for (int pIdx = 0; pIdx < livingPawns.Count; pIdx++)
            {
                Pawn p = livingPawns[pIdx];
                Lord? lord = p.GetLord();
                if (lord != null) lord.RemovePawn(p);
                if (p.Spawned) p.DeSpawn(DestroyMode.Vanish);
                if (Find.WorldPawns != null)
                {
                    if (!Find.WorldPawns.Contains(p))
                    {
                        Find.WorldPawns.PassToWorld(p, PawnDiscardDecideMode.KeepForever);
                    }
                    Find.WorldPawns.ForcefullyKeptPawns.Add(p);
                }
            }

            var survivors = escapedHostiles.Where(p => p != null && !p.Dead && !p.Destroyed).ToList();
            if (survivors.Count == 0)
            {
                survivors = livingPawns.Where(p => !p.Downed).ToList();
            }

            if (survivors.Count > 0)
            {
                sourceIncursion.TransitionToOverlandRetreat(survivors, capturedColonists, map);
            }
            else
            {
                sourceIncursion.Destroy();
            }
        }

        // 2. Evacuate Guest Cohorts
        if (guestCohorts != null && guestCohorts.Count > 0)
        {
            for (int i = 0; i < guestCohorts.Count; i++)
            {
                var cohort = guestCohorts[i];
                var livingGuests = cohort.pawns.Where(p => p != null && !p.Dead && !p.Destroyed).ToList();
                for (int pIdx = 0; pIdx < livingGuests.Count; pIdx++)
                {
                    Pawn p = livingGuests[pIdx];
                    Lord? lord = p.GetLord();
                    if (lord != null) lord.RemovePawn(p);
                    if (p.Spawned) p.DeSpawn(DestroyMode.Vanish);
                    if (Find.WorldPawns != null)
                    {
                        if (!Find.WorldPawns.Contains(p))
                        {
                            Find.WorldPawns.PassToWorld(p, PawnDiscardDecideMode.KeepForever);
                        }
                        Find.WorldPawns.ForcefullyKeptPawns.Add(p);
                    }

                    if (IncursionTrackingHelper.TryGetTraderIncursionFor(p, out var guestIncursion) && guestIncursion != null)
                    {
                        IncursionTrackingHelper.EnsureTraderComponents(p, guestIncursion);
                    }
                }
                cohort.hasDeparted = true;
            }
        }
    }
}
