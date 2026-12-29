using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.AI.Group;
using ProjectVigilance.Geoscape.Sensory;

namespace ProjectVigilance.Geoscape.World;

public partial class MapComponent_OverlandAmbush
{
    public override void MapComponentTick()
    {
        base.MapComponentTick();

        if (!isActive && !ambushSprung && (engagements == null || engagements.Count == 0) && (allEnemies == null || allEnemies.Count == 0))
        {
            return;
        }

        if (ambushSprung || HasActiveEngagements())
        {
            if (Find.TickManager.TicksGame % 60 == 0)
            {
                // Process each engaged incursion independently
                if (engagements != null)
                {
                    for (int i = 0; i < engagements.Count; i++)
                    {
                        var record = engagements[i];
                        if (record.isDisengaged || record.incursion == null || !record.incursion.Spawned)
                        {
                            continue;
                        }

                        // While the primary ambush remains concealed and un-sprung, let the ambush sweep below handle sourceIncursion
                        if (isActive && !ambushSprung && record.incursion == sourceIncursion)
                        {
                            continue;
                        }

                        // Check if this specific incursion still has conscious mobile combatants on the map
                        bool hasHumanlikesOrMechs = false;
                        bool hasMobileCombatants = false;
                        bool hasNonAnimalMobile = false;
                        bool hasAnyExited = false;
                        for (int pIdx = 0; pIdx < record.trackedPawns.Count; pIdx++)
                        {
                            Pawn? tp = record.trackedPawns[pIdx];
                            if (tp == null) continue;
                            bool isHumanOrMech = tp.RaceProps.Humanlike || tp.RaceProps.IsMechanoid;
                            if (isHumanOrMech)
                            {
                                hasHumanlikesOrMechs = true;
                            }
                            if (tp.Spawned && !tp.Dead && !tp.Downed)
                            {
                                hasMobileCombatants = true;
                                if (isHumanOrMech)
                                {
                                    hasNonAnimalMobile = true;
                                }
                            }
                            else if (!tp.Spawned && !tp.Dead && !tp.Destroyed)
                            {
                                hasAnyExited = true;
                            }
                        }

                        if (hasHumanlikesOrMechs ? hasNonAnimalMobile : hasMobileCombatants)
                        {
                            continue;
                        }

                        // Handle any remaining conscious animals (e.g. pack camels or war beasts) from this incursion
                        scratchTrailingAnimals.Clear();
                        for (int pIdx = 0; pIdx < record.trackedPawns.Count; pIdx++)
                        {
                            Pawn? tp = record.trackedPawns[pIdx];
                            if (tp != null && tp.Spawned && !tp.Dead && !tp.Downed && tp.RaceProps.Animal)
                            {
                                scratchTrailingAnimals.Add(tp);
                            }
                        }

                        if (scratchTrailingAnimals.Count > 0)
                        {
                            if ((record.isTransitOnly && !record.wasEngagedInCombat) || record.escapedPawns.Count > 0 || hasAnyExited)
                            {
                                // Human handlers/combatants exited the map: despawn and pass trailing pack/war animals to WorldPawns so they stay with their group
                                IncursionTacticalRetreatUtility.DespawnAndPassHostilesToWorld(scratchTrailingAnimals);
                            }
                            else
                            {
                                // All human masters were killed/downed: order remaining animals to flee the battlefield
                                for (int aIdx = 0; aIdx < scratchTrailingAnimals.Count; aIdx++)
                                {
                                    Pawn p = scratchTrailingAnimals[aIdx];
                                    if (p.CurJob == null || p.CurJob.def != JobDefOf.Goto)
                                    {
                                        if (RCellFinder.TryFindRandomPawnEntryCell(out IntVec3 exitSpot, map, CellFinder.EdgeRoadChance_Hostile))
                                            {
                                            Job fleeJob = JobMaker.MakeJob(JobDefOf.Goto, exitSpot);
                                            fleeJob.exitMapOnArrival = true;
                                            p.jobs?.ClearQueuedJobs();
                                            p.jobs?.EndCurrentJob(JobCondition.InterruptForced);
                                            p.jobs?.TryTakeOrderedJob(fleeJob, JobTag.Misc);
                                        }
                                    }
                                }
                            }
                        }

                        // No conscious mobile combatants remain for this incursion: resolve survivors
                        for (int pIdx = 0; pIdx < record.trackedPawns.Count; pIdx++)
                        {
                            Pawn? p = record.trackedPawns[pIdx];
                            if (p != null && !p.Spawned && !p.Dead && !p.Destroyed && !record.escapedPawns.Contains(p))
                            {
                                record.escapedPawns.Add(p);
                            }
                        }

                        record.isDisengaged = true;

                        if (record.isTransitOnly && !record.wasEngagedInCombat)
                        {
                            // Clean peaceful transit across the sector without taking casualties or joining battle
                            List<Pawn> survivingPawns;
                            if (record.escapedPawns.Count > 0)
                            {
                                survivingPawns = record.escapedPawns;
                            }
                            else
                            {
                                survivingPawns = new List<Pawn>();
                                for (int pIdx = 0; pIdx < record.trackedPawns.Count; pIdx++)
                                {
                                    Pawn? p = record.trackedPawns[pIdx];
                                    if (p != null && !p.Dead && !p.Destroyed)
                                    {
                                        survivingPawns.Add(p);
                                    }
                                }
                            }
                            record.incursion.SetCommittedPawns(survivingPawns);
                            record.incursion.IsEngagedInTacticalMap = false;
                            record.incursion.AdvancePathTile();
                            Log.Message($"[Project Vigilance] Incursion {record.incursion.TrackingId} ({record.contactLabel}) completed sector transit peacefully with {survivingPawns.Count} pawns. Continuing on Geoscape towards {record.incursion.DestinationTile}.");
                            Messages.Message($"{record.contactLabel} has passed through the sector and resumed their journey on the Geoscape.", record.incursion, MessageTypeDefOf.NeutralEvent);
                        }
                        else if (record.escapedPawns.Count > 0)
                        {
                            // Raiders successfully exited the battlefield and continue their overland march / retreat
                            record.incursion.TransitionToOverlandRetreat(record.escapedPawns, record.capturedColonists, map);

                            Log.Message($"[Project Vigilance] Incursion {record.incursion.TrackingId} ({record.contactLabel}) escaped battlefield with {record.escapedPawns.Count} survivors and {record.capturedColonists.Count} captive(s). Continuing on Geoscape towards {record.incursion.DestinationTile}.");
                            Messages.Message($"Enemy raid {record.contactLabel} has broken off the engagement and is retreating on the Geoscape with {record.escapedPawns.Count} survivor(s)!", record.incursion, MessageTypeDefOf.NeutralEvent);
                        }
                        else
                        {
                            // Incursion completely neutralized
                            record.incursion.Destroy();
                            Log.Message($"[Project Vigilance] Incursion {record.incursion.TrackingId} ({record.contactLabel}) fully neutralized on battlefield. Incursion destroyed.");
                        }
                    }
                }

                // Fallback for legacy single-incursion if engagements was empty
                if ((engagements == null || engagements.Count == 0) && sourceIncursion != null && sourceIncursion.Spawned)
                {
                    bool hasLivingHostiles = false;
                    for (int pIdx = 0; pIdx < allEnemies.Count; pIdx++)
                    {
                        Pawn? p = allEnemies[pIdx];
                        if (p != null && !p.Dead && !p.Downed && p.Spawned)
                        {
                            hasLivingHostiles = true;
                            break;
                        }
                    }
                    if (!hasLivingHostiles)
                    {
                        for (int pIdx = 0; pIdx < allEnemies.Count; pIdx++)
                        {
                            Pawn? p = allEnemies[pIdx];
                            if (p != null && !p.Spawned && !p.Dead && !p.Destroyed && !escapedHostiles.Contains(p))
                            {
                                escapedHostiles.Add(p);
                            }
                        }

                        if (escapedHostiles.Count > 0)
                        {
                            sourceIncursion.TransitionToOverlandRetreat(escapedHostiles, capturedColonists, map);

                            Log.Message($"[Project Vigilance] Incursion {sourceIncursion.TrackingId} escaped battlefield with {escapedHostiles.Count} survivors and {capturedColonists.Count} captive(s). Continuing on Geoscape towards {sourceIncursion.DestinationTile}.");
                        }
                        else
                        {
                            sourceIncursion.Destroy();
                            Log.Message("[Project Vigilance] Incursion fully neutralized on battlefield. Incursion destroyed.");
                        }

                        sourceIncursion = null;
                        ambushSprung = false;
                    }
                }

                // Check if all engagements have disengaged
                bool anyActive = HasActiveEngagements();
                if (!anyActive && engagements != null && engagements.Count > 0 && (!isActive || ambushSprung))
                {
                    ambushSprung = false;
                    sourceIncursion = null;

                    // Release and order any independent guest cohorts to depart safely off map edge
                    DepartGuestCohorts();

                    bool isTacticalEncounter = map.Parent is CaravansBattlefield;
                    if (isTacticalEncounter)
                    {
                        bool anyLivingColonistsOnMap = false;
                        var mapAllPawns = map.mapPawns.AllPawns;
                        for (int pIdx = 0; pIdx < mapAllPawns.Count; pIdx++)
                        {
                            Pawn p = mapAllPawns[pIdx];
                            if (p.Faction == Faction.OfPlayer && p.IsColonist && p.Spawned && !p.Dead)
                            {
                                anyLivingColonistsOnMap = true;
                                break;
                            }
                        }
                        if (!anyLivingColonistsOnMap)
                        {
                            IncursionTacticalRetreatUtility.CleanUpEncounterMap(map);
                        }
                    }
                }
            }

            if (!isActive || ambushSprung)
            {
                return;
            }
        }

        if (!isActive)
        {
            if (Find.TickManager.TicksGame % 120 == 0)
            {
                // Check if any abandoned enemies woke up after column departed
                for (int i = 0; i < allEnemies.Count; i++)
                {
                    Pawn p = allEnemies[i];
                    if (p != null && p.Spawned && !p.Dead && !p.Downed && p.Awake() && p.HostileTo(Faction.OfPlayer))
                    {
                        if (p.CurJob == null || p.CurJob.def != JobDefOf.Goto)
                        {
                            if (RCellFinder.TryFindRandomPawnEntryCell(out IntVec3 exitSpot, map, CellFinder.EdgeRoadChance_Hostile))
                            {
                                Job fleeJob = JobMaker.MakeJob(JobDefOf.Goto, exitSpot);
                                fleeJob.exitMapOnArrival = true;
                                p.jobs?.ClearQueuedJobs();
                                p.jobs?.EndCurrentJob(JobCondition.InterruptForced);
                                p.jobs?.TryTakeOrderedJob(fleeJob, JobTag.Misc);
                            }
                        }
                    }
                }
            }
            return;
        }

        // Run detection sweeps on 30-tick intervals (half-second)
        if (Find.TickManager.TicksGame % 30 != 0)
        {
            return;
        }

        // Clean up dead/destroyed pawns from allEnemies
        allEnemies.RemoveAll(p => p == null || p.Dead || p.Destroyed);

        // Conscious mobile enemies & downed enemies in a single zero-allocation pass
        scratchMobileEnemies.Clear();
        scratchDownedEnemies.Clear();
        bool hasHumanOrMech = false;
        for (int i = 0; i < allEnemies.Count; i++)
        {
            Pawn p = allEnemies[i];
            if (p != null && (p.RaceProps.Humanlike || p.RaceProps.IsMechanoid))
            {
                hasHumanOrMech = true;
                break;
            }
        }

        for (int i = 0; i < allEnemies.Count; i++)
        {
            Pawn p = allEnemies[i];
            if (!p.Spawned) continue;

            if (p.Downed)
            {
                scratchDownedEnemies.Add(p);
            }
            else if (p.Awake() && (!hasHumanOrMech || p.RaceProps.Humanlike || p.RaceProps.IsMechanoid))
            {
                scratchMobileEnemies.Add(p);
            }
        }

        var mobileEnemies = scratchMobileEnemies;
        var downedEnemies = scratchDownedEnemies;

        // Re-track any downed enemies of the primary travelLord who have recovered and stood back up (only if they have no current Lord)
        for (int i = 0; i < mobileEnemies.Count; i++)
        {
            Pawn mobile = mobileEnemies[i];
            if (travelLord != null &&
                mobile.GetLord() == null &&
                mobile.Faction == travelLord.faction &&
                !travelLord.ownedPawns.Contains(mobile) &&
                map.lordManager.lords.Contains(travelLord))
            {
                travelLord.AddPawn(mobile);
            }
        }

        if (mobileEnemies.Count == 0)
        {
            isActive = false;

            scratchTrailingAnimals.Clear();
            scratchExitedPawns.Clear();
            for (int i = 0; i < allEnemies.Count; i++)
            {
                Pawn p = allEnemies[i];
                if (p == null || p.Dead || p.Destroyed) continue;
                if (p.Spawned && !p.Downed && p.RaceProps.Animal)
                {
                    scratchTrailingAnimals.Add(p);
                }
                else if (!p.Spawned)
                {
                    scratchExitedPawns.Add(p);
                }
            }

            if (scratchTrailingAnimals.Count > 0)
            {
                IncursionTacticalRetreatUtility.DespawnAndPassHostilesToWorld(scratchTrailingAnimals);
            }

            var livingEscaped = scratchExitedPawns;

            // Hostile incursion continues overland march with pawns that successfully exited
            if (sourceIncursion != null && sourceIncursion.Spawned)
            {
                IncursionEngagementRecord? record = null;
                if (engagements != null)
                {
                    for (int eIdx = 0; eIdx < engagements.Count; eIdx++)
                    {
                        if (engagements[eIdx].incursion == sourceIncursion)
                        {
                            record = engagements[eIdx];
                            break;
                        }
                    }
                }
                if (record != null)
                {
                    record.isDisengaged = true;
                }

                if (livingEscaped.Count > 0)
                {
                    sourceIncursion.SetCommittedPawns(new List<Pawn>(livingEscaped));
                    sourceIncursion.IsEngagedInTacticalMap = false;
                    sourceIncursion.AdvancePathTile();
                }
                else
                {
                    sourceIncursion.Destroy();
                }
                sourceIncursion = null;
            }

            TaggedString letterTitle;
            TaggedString letterText;

            if (downedEnemies.Count > 0)
            {
                letterTitle = "Sector Clear (Comrades Abandoned): " + contactName;
                letterText = $"The enemy column from {factionName} has traversed your sector and departed without detecting your scouts.\n\n" +
                             $"However, {downedEnemies.Count} incapacitated enemy combatant(s) were abandoned on the field by their comrades:\n" +
                             string.Join("\n", downedEnemies.Select(p => $"• {p.LabelCap}")) + "\n\n" +
                             $"Your squad remains concealed. You may safely approach to capture, tend, or interrogate the fallen enemies before reforming your caravan.\n\n" +
                             $"Select any colonist or use the Reform Caravan button to proceed.";
            }
            else
            {
                letterTitle = "Sector Clear: " + contactName;
                letterText = $"The enemy column from {factionName} has traversed your sector and departed without detecting your scouts.\n\n" +
                             $"Scout observations confirmed {livingEscaped.Count} combatants in the force.\n\n" +
                             $"Your squad remains concealed and can now safely reform the caravan to return to the geoscape.\n\n" +
                             $"Select any colonist or use the Reform Caravan button to proceed.";
            }

            LetterDef def = PV_LetterDefOf.PV_TacticalEncounter_Positive ?? LetterDefOf.PositiveEvent;
            var clearLetter = (ChoiceLetter_TacticalEncounter)LetterMaker.MakeLetter(def);
            clearLetter.label = letterTitle;
            clearLetter.text = letterText;
            clearLetter.battleMap = map;
            clearLetter.targetWorldObject = map.Parent ?? (WorldObject?)sourceIncursion;
            clearLetter.targetTile = map.Tile;
            clearLetter.canReformCaravan = true;
            clearLetter.battleButtonLabel = "Go to Battlescape";
            clearLetter.worldButtonLabel = "Go to cell (Geoscape)";
            clearLetter.lookTargets = downedEnemies.Count > 0
                ? new LookTargets(downedEnemies.Concat(map.mapPawns.FreeColonistsSpawned))
                : new LookTargets(map.mapPawns.FreeColonistsSpawned);

            Find.LetterStack.ReceiveLetter(clearLetter);

            Find.TickManager.CurTimeSpeed = TimeSpeed.Paused;
            return;
        }

        // Check Line of Sight detection against player colonists within 18 cells
        var playerPawns = map.mapPawns?.FreeColonistsSpawned;
        if (playerPawns == null || playerPawns.Count == 0)
        {
            return;
        }

        for (int e = 0; e < mobileEnemies.Count; e++)
        {
            Pawn enemy = mobileEnemies[e];
            for (int c = 0; c < playerPawns.Count; c++)
            {
                Pawn colonist = playerPawns[c];
                if (colonist.Dead || colonist.Downed || !colonist.Spawned)
                {
                    continue;
                }

                float dist = enemy.Position.DistanceTo(colonist.Position);
                if (dist <= 18f && GenSight.LineOfSight(enemy.Position, colonist.Position, map, skipFirstCell: true))
                {
                    SpringAmbush($"{colonist.LabelShort} was spotted by {enemy.LabelShort} at close range ({Mathf.RoundToInt(dist)} cells)!");
                    return;
                }
            }
        }
    }
}
