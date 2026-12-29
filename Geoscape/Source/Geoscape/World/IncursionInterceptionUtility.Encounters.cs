using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Verse.AI;
using Verse.AI.Group;

namespace ProjectVigilance.Geoscape.World;

public static partial class IncursionInterceptionUtility
{
    public static void ExecuteHostileInterception(Caravan caravan, WorldObject_Incursion incursion, bool isAmbush = false)
    {
        Log.Message($"[Project Vigilance] Interception initiated: {caravan.LabelCap} intercepted {incursion.Label} at tile {incursion.Tile}. IsAmbush={isAmbush}");

        // Determine enemy combatants (preserving full caravan/pack animal/visitor composition)
        List<Pawn> enemies = GetOrGenerateIncursionPawns(incursion);

        if (enemies.Count == 0)
        {
            Log.Warning("[Project Vigilance] Intercepted incursion generated 0 combatants. Disbanding incursion.");
            incursion.Destroy();
            return;
        }

        bool isNightAmbush = incursion.IsRestingAtNight;
        string contactName = incursion.LabelCap;
        string factionName = incursion.Faction?.Name ?? "enemy forces";
        var kidnappedColonists = incursion.KidnappedColonists != null
            ? incursion.KidnappedColonists.Where(p => !p.Dead).ToList()
            : new List<Pawn>();

        if (incursion.Faction != null && !incursion.Faction.HostileTo(Faction.OfPlayer) && incursion.IsUnderlyingTradeCaravan)
        {
            for (int i = 0; i < enemies.Count; i++)
            {
                Pawn p = enemies[i];
                if (p != null)
                {
                    IncursionTrackingHelper.EnsureTraderComponents(p, incursion);
                }
            }
        }

        // Setup the local tactical battle map using RimWorld's caravan incident architecture
        Map battleMap = CaravanIncidentUtility.SetupCaravanAttackMap(caravan, enemies, sendLetterIfRelatedPawns: true);

        // Immediately lock incursion to tactical engagement so world ticks do not trigger duplicate transit
        incursion.MarkCaravanMet(caravan.ID);
        incursion.SetCaravanCooldown(caravan.ID, Find.TickManager.TicksGame + 15000);
        incursion.IsEngagedInTacticalMap = true;
        if (battleMap != null)
        {
            incursion.MarkMapMet(battleMap.Parent?.ID ?? battleMap.uniqueID);
            var ambushComp = battleMap.GetComponent<MapComponent_OverlandAmbush>();
            ambushComp?.RegisterIncursion(incursion, enemies, markAmbushSprung: false);
        }

        // Hostile overland encounters (ambushes, night camp raids, and field interceptions) start concealed
        // so enemies only engage once they detect player pawns within visual range (LOS) or hear gunfire / take damage.
        bool isUnawareAmbush = isAmbush || isNightAmbush || !incursion.IsUnderlyingTradeCaravan;

        if (battleMap != null && enemies.Count > 0)
        {
            // Strip any existing or stale Lord memberships from combatants before creating new encounter Lord
            for (int i = 0; i < enemies.Count; i++)
            {
                Pawn p = enemies[i];
                if (p != null)
                {
                    Lord? currentLord = p.GetLord();
                    if (currentLord != null)
                    {
                        currentLord.RemovePawn(p);
                    }
                }
            }

            Faction? enemyFaction = incursion.Faction ?? enemies[0].Faction;
            if (enemyFaction != null)
            {
                if (isUnawareAmbush)
                {
                    // Draft player colonists in place and set Hold Fire so they remain concealed until ordered or spotted
                    var spawnedColonists = battleMap.mapPawns.FreeColonistsSpawned;
                    IntVec3 playerCenter = battleMap.Center;
                    if (spawnedColonists.Count > 0)
                    {
                        int sumX = 0, sumZ = 0;
                        for (int p = 0; p < spawnedColonists.Count; p++)
                        {
                            Pawn col = spawnedColonists[p];
                            sumX += col.Position.x;
                            sumZ += col.Position.z;
                            if (col.drafter != null)
                            {
                                col.drafter.Drafted = true;
                                col.drafter.FireAtWill = false;
                            }
                        }
                        playerCenter = new IntVec3(sumX / spawnedColonists.Count, 0, sumZ / spawnedColonists.Count);
                    }

                    // Ensure enemy group did not spawn within immediate visual detection range of player colonists
                    EnsureEnemyGroupSeparatedFromPlayer(battleMap, enemies, spawnedColonists, playerCenter);

                    // Enemies are in transit marching across the map along a route that does not walk straight into player's spawn position
                    IntVec3 enemySpawn = enemies[0].Position;
                    IntVec3 exitSpot = FindAmbushTransitExitSpot(battleMap, enemySpawn, playerCenter);

                    LordJob travelJob = new LordJob_TravelAndExit(exitSpot);
                    Lord travelLord = LordMaker.MakeNewLord(enemyFaction, travelJob, battleMap, enemies);

                    incursion.IsEngagedInTacticalMap = true;
                    var ambushComp = battleMap.GetComponent<MapComponent_OverlandAmbush>();
                    ambushComp?.InitializeAmbush(enemyFaction, enemies, travelLord, contactName, factionName, incursion);
                }
                else
                {
                    // Active Skirmish (Field Interception) or Night Camp Ambush: aggressive combat
                    bool canHumanlikeSteal = enemyFaction.def?.humanlikeFaction ?? enemies.Any(p => p != null && p.RaceProps.Humanlike);
                    LordJob lordJob = new LordJob_AssaultColony(
                        enemyFaction,
                        canKidnap: true,
                        canTimeoutOrFlee: true,
                        sappers: false,
                        useAvoidGridSmart: false,
                        canSteal: canHumanlikeSteal);
                    LordMaker.MakeNewLord(enemyFaction, lordJob, battleMap, enemies);
                    Find.TickManager.Notify_GeneratedPotentiallyHostileMap();

                    // Maintain world incursion reference so retreat or casualties persist
                    incursion.IsEngagedInTacticalMap = true;
                    var ambushComp = battleMap.GetComponent<MapComponent_OverlandAmbush>();
                    ambushComp?.InitializeActiveCombat(enemyFaction, enemies, contactName, factionName, incursion);
                }
            }
        }

        // Onboard any other friendly/visitor caravans present on this world tile cleanly as independent cohorts
        if (battleMap != null)
        {
            // Only consider non-player visiting/allied caravans as guest cohorts (never treat player caravans as guests)
            var otherCaravans = Find.WorldObjects?.Caravans?
                .Where(c => c != null && c.Spawned && c.Tile == incursion.Tile && c != caravan && c.Faction != Faction.OfPlayer)
                .ToList();

            if (otherCaravans != null && otherCaravans.Count > 0)
            {
                var ambushComp = battleMap.GetComponent<MapComponent_OverlandAmbush>();
                IntVec3 playerGroupCenter = battleMap.mapPawns.FreeColonistsSpawned.FirstOrDefault()?.Position ?? battleMap.Center;

                for (int oc = 0; oc < otherCaravans.Count; oc++)
                {
                    Caravan other = otherCaravans[oc];
                    string otherLabel = other.LabelCap;
                    Faction otherFaction = other.Faction;

                    // Snapshot pawns to transfer (ignoring any player pawns that might have been carried)
                    var cohortPawns = other.PawnsListForReading.Where(p => p != null && p.Faction != Faction.OfPlayer).ToList();
                    if (cohortPawns.Count == 0)
                    {
                        other.Destroy();
                        continue;
                    }

                    // Remove pawns from world caravan container cleanly before spawning
                    for (int cp = 0; cp < cohortPawns.Count; cp++)
                    {
                        other.RemovePawn(cohortPawns[cp]);
                    }

                    // Destroy/clean empty world caravan so CheckAnyNonWorldPawns doesn't run on it
                    if (other.Spawned)
                    {
                        other.Destroy();
                    }

                    // Spawn cohort pawns separated from player group so they are not caught in crossfire
                    List<Pawn> spawnedCohort = new();
                    CellFinder.TryFindRandomCellNear(playerGroupCenter, battleMap, 15, c => c.Walkable(battleMap) && !c.Fogged(battleMap), out IntVec3 cohortCenter);
                    if (!cohortCenter.IsValid) cohortCenter = playerGroupCenter;

                    for (int cp = 0; cp < cohortPawns.Count; cp++)
                    {
                        Pawn p = cohortPawns[cp];
                        if (p != null && !p.Spawned)
                        {
                            CellFinder.TryFindRandomCellNear(cohortCenter, battleMap, 6, c => c.Walkable(battleMap) && !c.Fogged(battleMap), out IntVec3 spawnSpot);
                            GenSpawn.Spawn(p, spawnSpot.IsValid ? spawnSpot : cohortCenter, battleMap, Rot4.Random);
                            spawnedCohort.Add(p);
                        }
                    }

                    if (spawnedCohort.Count > 0)
                    {
                        StripExistingLords(spawnedCohort);

                        // Assign independent AI Lord: defend themselves / assist in battle
                        LordJob assistJob = new LordJob_DefendBase(otherFaction, cohortCenter, delayBeforeAssault: 0, attackWhenPlayerBecameEnemy: false);
                        LordMaker.MakeNewLord(otherFaction, assistJob, battleMap, spawnedCohort);

                        // Register cohort into overland ambush tracker
                        ambushComp?.RegisterGuestCohort(otherLabel, otherFaction, spawnedCohort);
                        Log.Message($"[Project Vigilance] Onboarded allied/visitor party '{otherLabel}' ({spawnedCohort.Count} pawns) into tactical encounter map as an independent cohort.");
                    }
                }
            }
        }

        // Spawn any carried kidnapped colonists on the battle map near the enemy force
        if (kidnappedColonists.Count > 0 && battleMap != null)
        {
            IntVec3 enemyCenter = enemies.Count > 0 ? enemies[0].Position : battleMap.Center;
            foreach (var captive in kidnappedColonists)
            {
                if (captive != null && !captive.Spawned)
                {
                    CellFinder.TryFindRandomCellNear(enemyCenter, battleMap, 6, c => c.Walkable(battleMap) && !c.Fogged(battleMap), out IntVec3 spawnCell);
                    GenSpawn.Spawn(captive, spawnCell.IsValid ? spawnCell : enemyCenter, battleMap, Rot4.Random);
                }
            }
        }

        // Pack any carried trade stock onto pack animals/carriers if this was a trade caravan
        if (incursion.IsUnderlyingTradeCaravan)
        {
            incursion.SyncCargoFromTradeStockToPawns(enemies);

            // Fallback: If no pawns were capable of carrying items (e.g. all dead or no inventory), place on ground
            if (incursion.TradeStock != null && incursion.TradeStock.Count > 0 && battleMap != null)
            {
                IntVec3 enemyPos = enemies.Count > 0 ? enemies[0].Position : battleMap.Center;
                var stockList = incursion.TradeStock.ToList();
                for (int s = 0; s < stockList.Count; s++)
                {
                    Thing item = stockList[s];
                    incursion.TradeStock.Remove(item);
                    GenPlace.TryPlaceThing(item, enemyPos, battleMap, ThingPlaceMode.Near);
                }
            }
        }

        // Night Ambush dynamics: sleeping enemies and night-owl strike team advantages
        bool hasNightOwl = caravan.PawnsListForReading.Any(p => p.story?.traits?.HasTrait(DefDatabase<TraitDef>.GetNamedSilentFail("NightOwl")) == true);

        // Dispatch tactical battle alert letter
        TaggedString letterLabel;
        TaggedString letterText;
        LetterDef letterDef = LetterDefOf.ThreatBig;

        if (isUnawareAmbush)
        {
            string captivesNote = (kidnappedColonists.Count > 0)
                ? $"\n\nRESCUE MISSION: Captured colonist(s) ({string.Join(", ", kidnappedColonists.Select(c => c.LabelShort))}) are in the enemy marching column! You have the element of surprise to free them before they are taken away."
                : string.Empty;

            letterLabel = kidnappedColonists.Count > 0
                ? ProjectVigilance.Core.Localization.VigilanceLoc.Tr("PV_Letter_RescueAmbush_Label", $"Rescue Ambush: {contactName}", contactName)
                : ProjectVigilance.Core.Localization.VigilanceLoc.Tr("PV_Letter_AmbushPosition_Label", $"Ambush Position: {contactName}", contactName);
            letterText = $"{caravan.LabelCap} was stationed in concealment at tile {caravan.Tile} when {contactName} from {factionName} entered your sector!\n\n" +
                         $"TACTICAL ADVANTAGE (SURPRISE):\n" +
                         $"The approaching enemy column is currently unaware of your presence and is marching through the area.\n\n" +
                         $"• Your forces have the element of surprise: choose your firing lines, set up crossfires, and open fire when ready.\n" +
                         $"• Your squad's Fire-at-Will has been set to Hold Fire so you can position in stealth without prematurely alerting enemies.\n" +
                         $"• The ambush will be sprung if an enemy gets clear line of sight to a colonist within 18 cells, or if your forces open fire or inflict damage.\n" +
                         $"• If outmatched, you can hold fire in concealment and allow the enemy column to pass through without engaging." +
                         captivesNote +
                         $"\n\nTip: Once hostile forces are defeated or pass through, switch to the World view to reform your caravan.";
            letterDef = LetterDefOf.PositiveEvent;
        }
        else if (kidnappedColonists.Count > 0)
        {
            string captivesList = string.Join(", ", kidnappedColonists.Select(c => c.LabelShort));
            letterLabel = "Rescue Operation: " + contactName;
            letterText = $"{caravan.LabelCap} has intercepted {contactName} from {factionName}!\n\n" +
                         $"RESCUE MISSION: Captured colonist(s) ({captivesList}) are on the battlefield!\n\n" +
                         $"Defeat the hostile captors and recover your people before they can escape or cause further harm.\n\n" +
                         $"Tip: Once the hostiles are defeated, switch to the World view and select this encounter site to reform your caravan.";
        }
        else if (isNightAmbush)
        {
            letterLabel = ProjectVigilance.Core.Localization.VigilanceLoc.Tr("PV_Letter_TacticalAmbush_Label", $"Tactical Ambush: {contactName}", contactName);
            letterText = $"{caravan.LabelCap} has intercepted {contactName} from {factionName} while they were camped overnight!\n\n" +
                         $"The enemy forces were caught resting with no sentries prepared. Your combatants have the tactical advantage of surprise.";
            if (hasNightOwl)
            {
                letterText += "\n\nNight-Owl combatants in your strike team lead the dark operation with elevated focus and stealth.";
            }
            letterText += "\n\nTip: Once hostile forces are defeated, switch to the World view and select this encounter site to reform your caravan.";
        }
        else if (incursion.IsUnderlyingTradeCaravan)
        {
            letterLabel = "Caravan Assault: " + contactName;
            letterText = $"{caravan.LabelCap} has initiated a combat assault against the trade caravan from {factionName}!\n\n" +
                         $"Their traders and guards are defending their pack animals and cargo. Defeat their forces to seize their caravan stock.\n\n" +
                         $"Tip: Once hostile forces are defeated, switch to the World view to reform your caravan and claim any seized cargo.";
        }
        else
        {
            letterLabel = "Field Interception: " + contactName;
            letterText = $"{caravan.LabelCap} has intercepted {contactName} from {factionName} on the overland march!\n\n" +
                         $"Prepare your forces for a field engagement.\n\n" +
                         $"Tip: Once hostile forces are defeated, switch to the World view and select this encounter site to reform your caravan.";
        }

        var playerPawns = battleMap?.mapPawns?.FreeColonistsSpawned?.ToList() ?? new List<Pawn>();
        Pawn? leadPawn = playerPawns.FirstOrDefault();

        // Seamless camera transition into battlescape
        if (leadPawn != null)
        {
            CameraJumper.TryJumpAndSelect(leadPawn);
        }
        else if (battleMap != null)
        {
            CameraJumper.TryJump(battleMap.Center, battleMap);
        }

        LetterDef def = (isUnawareAmbush || letterDef == LetterDefOf.PositiveEvent)
            ? (PV_LetterDefOf.PV_TacticalEncounter_Positive ?? LetterDefOf.PositiveEvent)
            : (PV_LetterDefOf.PV_TacticalEncounter_Threat ?? LetterDefOf.ThreatBig);

        var encounterLetter = (ChoiceLetter_TacticalEncounter)LetterMaker.MakeLetter(def);
        encounterLetter.label = letterLabel;
        encounterLetter.text = letterText;
        encounterLetter.battleMap = battleMap;
        encounterLetter.targetWorldObject = (WorldObject?)battleMap?.Parent ?? incursion;
        encounterLetter.targetTile = battleMap?.Tile ?? incursion.Tile;
        encounterLetter.battleButtonLabel = "Go to Battlescape";
        encounterLetter.worldButtonLabel = "Go to cell (Geoscape)";
        encounterLetter.lookTargets = new LookTargets(playerPawns);

        Find.LetterStack.ReceiveLetter(encounterLetter);
        Find.TickManager.CurTimeSpeed = TimeSpeed.Paused;
    }

    public static void ExecuteHostileInterception(List<Caravan> caravans, WorldObject_Incursion incursion, bool isAmbush = false)
    {
        if (caravans == null || caravans.Count == 0 || incursion == null || !incursion.Spawned)
        {
            return;
        }

        if (caravans.Count == 1)
        {
            ExecuteHostileInterception(caravans[0], incursion, isAmbush);
            return;
        }

        if (!isAmbush)
        {
            Caravan bestCombatCaravan = caravans
                .OrderByDescending(c => c.PawnsListForReading.Count(p => p.IsColonist && !p.Downed))
                .First();

            for (int i = 0; i < caravans.Count; i++)
            {
                incursion.MarkCaravanMet(caravans[i].ID);
            }

            ExecuteHostileInterception(bestCombatCaravan, incursion, isAmbush: false);
            return;
        }

        string contactName = incursion.LabelCap;
        string factionName = incursion.Faction?.Name ?? "enemy forces";

        DiaNode root = new DiaNode(
            $"TACTICAL AMBUSH OPPORTUNITY\n\n" +
            $"{contactName} from {factionName} is traversing tile {incursion.Tile} unaware of your forces!\n\n" +
            $"Multiple player squads are stationed in this sector. Choose which squad will spring the ambush while other squads remain concealed:");

        for (int i = 0; i < caravans.Count; i++)
        {
            Caravan c = caravans[i];
            int fighters = c.PawnsListForReading.Count(p => p.IsColonist && !p.Downed);
            int animals = c.PawnsListForReading.Count(p => !p.IsColonist);
            string squadDesc = $"{c.LabelCap} ({fighters} combatant{(fighters == 1 ? "" : "s")}" +
                               (animals > 0 ? $", {animals} animal{(animals == 1 ? "" : "s")}" : "") + ")";

            DiaOption ambushOption = new DiaOption($"Deploy {squadDesc}")
            {
                action = () =>
                {
                    for (int j = 0; j < caravans.Count; j++)
                    {
                        incursion.MarkCaravanMet(caravans[j].ID);
                    }
                    ExecuteHostileInterception(c, incursion, isAmbush: true);
                },
                resolveTree = true
            };
            root.options.Add(ambushOption);
        }

        DiaOption holdFireAll = new DiaOption("Hold fire and stay concealed (All squads let them pass)")
        {
            action = () =>
            {
                int cd = Find.TickManager.TicksGame + 15000;
                for (int j = 0; j < caravans.Count; j++)
                {
                    incursion.MarkCaravanMet(caravans[j].ID);
                    incursion.SetCaravanCooldown(caravans[j].ID, cd);
                }
                Messages.Message($"All player squads held fire in concealment as {contactName} passed through sector {incursion.Tile}.", new GlobalTargetInfo(incursion.Tile), MessageTypeDefOf.NeutralEvent);
            },
            resolveTree = true
        };
        root.options.Add(holdFireAll);

        DiaOption examineSectorAmbush = new DiaOption($"Examine sector on Geoscape (Tile {incursion.Tile})")
        {
            action = () =>
            {
                if (incursion.Spawned)
                {
                    CameraJumper.TryJumpAndSelect(incursion);
                }
                else
                {
                    CameraJumper.TryJump(incursion.Tile);
                }
            },
            resolveTree = false
        };
        root.options.Add(examineSectorAmbush);

        Find.WindowStack.Add(new Dialog_NodeTree(root, delayInteractivity: true, radioMode: false, title: "Ambush Opportunity: " + contactName));
    }

    public static void ExecuteFriendlyInterception(List<Caravan> caravans, WorldObject_Incursion incursion)
    {
        if (caravans == null || caravans.Count == 0 || incursion == null || !incursion.Spawned)
        {
            return;
        }

        if (caravans.Count == 1)
        {
            ExecuteFriendlyInterception(caravans[0], incursion);
            return;
        }

        string groupDesc = incursion.GetIdentifiedGroupLabel();
        string factionName = incursion.Faction?.Name ?? "peaceful travellers";
        bool isTrader = incursion.GroupKind == IncursionGroupKind.TradeCaravan;

        DiaNode root = new DiaNode(
            $"The {groupDesc} from {factionName} has crossed paths with your forces at tile {incursion.Tile}.\n\n" +
            $"Multiple player expeditions are currently stationed in this sector. Choose which caravan should respond to their hail:\n\n" +
            (isTrader
                ? "Their trade representative awaits negotiation with your chosen party."
                : "Their scouts offer friendly greetings to your chosen party."));

        for (int i = 0; i < caravans.Count; i++)
        {
            Caravan c = caravans[i];
            Pawn? negotiator = BestCaravanPawnUtility.FindBestNegotiator(c);
            int social = negotiator?.skills?.GetSkill(SkillDefOf.Social)?.Level ?? 0;
            int colonistCount = c.PawnsListForReading.Count(p => p.IsColonist);
            int animalCount = c.PawnsListForReading.Count(p => !p.IsColonist);

            string partyDesc = $"{c.LabelCap} ({colonistCount} colonist{(colonistCount == 1 ? "" : "s")}" +
                               (animalCount > 0 ? $", {animalCount} animal{(animalCount == 1 ? "" : "s")}" : "") +
                               $" | Negotiator: {negotiator?.LabelShort ?? "None"} [Social {social}])";

            DiaOption option = new DiaOption($"Meet with {partyDesc}")
            {
                action = () =>
                {
                    ConsumeInterceptOrder(c, incursion);
                    int cd = Find.TickManager.TicksGame + 15000;
                    for (int j = 0; j < caravans.Count; j++)
                    {
                        incursion.MarkCaravanMet(caravans[j].ID);
                        incursion.SetCaravanCooldown(caravans[j].ID, cd);
                    }
                    ExecuteFriendlyInterception(c, incursion);
                },
                resolveTree = true
            };
            root.options.Add(option);
        }

        DiaOption partWaysAll = new DiaOption("Part ways peacefully (All caravans continue)")
        {
            action = () =>
            {
                int cd = Find.TickManager.TicksGame + 15000;
                for (int j = 0; j < caravans.Count; j++)
                {
                    if (caravans[j].pather != null && caravans[j].pather.Paused)
                    {
                        caravans[j].pather.Paused = false;
                    }
                    incursion.MarkCaravanMet(caravans[j].ID);
                    incursion.SetCaravanCooldown(caravans[j].ID, cd);
                }
                string meetMsg = $"Your caravans and the {groupDesc} from {factionName} greeted each other and continued on their journey.";
                Messages.Message(meetMsg, new GlobalTargetInfo(incursion.Tile), MessageTypeDefOf.NeutralEvent, historical: true);
            },
            resolveTree = true
        };
        root.options.Add(partWaysAll);

        DiaOption examineSectorFriendlyAll = new DiaOption($"Examine sector on Geoscape (Tile {incursion.Tile})")
        {
            action = () =>
            {
                if (incursion.Spawned)
                {
                    CameraJumper.TryJumpAndSelect(incursion);
                }
                else
                {
                    CameraJumper.TryJump(incursion.Tile);
                }
            },
            resolveTree = false
        };
        root.options.Add(examineSectorFriendlyAll);

        Find.WindowStack.Add(new Dialog_NodeTree(root, delayInteractivity: true, radioMode: false, title: "Encounter: " + groupDesc));
    }

    public static void ExecuteFriendlyInterception(Caravan caravan, WorldObject_Incursion incursion)
    {
        incursion.MarkCaravanMet(caravan.ID);

        // Caravan halts while negotiating if moving
        if (caravan.pather != null && caravan.pather.Moving)
        {
            caravan.pather.Paused = true;
        }

        string groupDesc = incursion.GetIdentifiedGroupLabel();
        string factionName = incursion.Faction?.Name ?? "peaceful travellers";
        bool isTrader = incursion.GroupKind == IncursionGroupKind.TradeCaravan;

        DiaNode root = new DiaNode(
            $"{caravan.LabelCap} has crossed paths with the {groupDesc} from {factionName} at tile {caravan.Tile}.\n\n" +
            (isTrader
                ? "Their pack animals are laden with goods and their trade representative hails your caravan, inviting you to trade or share the road."
                : "They hail your caravan peacefully with friendly greetings and road information."));

        if (isTrader && incursion.CanTradeNow && incursion.TraderKind != null)
        {
            DiaOption tradeOption = new DiaOption("Trade with caravan")
            {
                action = () =>
                {
                    ConsumeInterceptOrder(caravan, incursion);
                    if (caravan.pather != null && caravan.pather.Paused)
                    {
                        caravan.pather.Paused = false;
                    }
                    incursion.SetCaravanCooldown(caravan.ID, Find.TickManager.TicksGame + 15000);
                    Pawn? negotiator = BestCaravanPawnUtility.FindBestNegotiator(caravan);
                    if (negotiator != null)
                    {
                        Find.WindowStack.Add(new Dialog_Trade(negotiator, incursion));
                        string meetMsg = $"{caravan.LabelCap} initiated roadside trading with {groupDesc} from {factionName}.";
                        Messages.Message(meetMsg, new GlobalTargetInfo(caravan.Tile), MessageTypeDefOf.PositiveEvent, historical: true);
                    }
                    else
                    {
                        Messages.Message("No capable negotiator found in caravan.", caravan, MessageTypeDefOf.RejectInput, historical: false);
                    }
                },
                resolveTree = true
            };
            root.options.Add(tradeOption);
        }

        // Hostile action option: Attack Caravan (with confirmation link)
        DiaNode confirmAttackNode = new DiaNode(
            $"Are you sure you want to attack the {groupDesc}? Attacking this peaceful caravan will immediately declare war with {factionName} (-100 goodwill)!");

        DiaOption confirmYes = new DiaOption("Confirm Attack (Declare War)")
        {
            action = () =>
            {
                if (caravan.pather != null && caravan.pather.Paused)
                {
                    caravan.pather.Paused = false;
                }
                if (incursion.Faction != null)
                {
                    Faction.OfPlayer.TryAffectGoodwillWith(
                        incursion.Faction,
                        -100,
                        canSendMessage: true,
                        canSendHostilityLetter: true,
                        HistoryEventDefOf.AttackedCaravan);
                }
                ExecuteHostileInterception(caravan, incursion, isAmbush: false);
            },
            resolveTree = true
        };

        DiaOption confirmNo = new DiaOption("Back")
        {
            link = root
        };

        confirmAttackNode.options.Add(confirmYes);
        confirmAttackNode.options.Add(confirmNo);

        DiaOption attackOption = new DiaOption("Attack caravan (Declare War)")
        {
            link = confirmAttackNode
        };
        root.options.Add(attackOption);

        // Peaceful pass option
        DiaOption moveOnOption = new DiaOption("Move on / Part ways")
        {
            action = () =>
            {
                if (caravan.pather != null && caravan.pather.Paused)
                {
                    caravan.pather.Paused = false;
                }
                incursion.SetCaravanCooldown(caravan.ID, Find.TickManager.TicksGame + 15000);
                string meetMsg = $"{caravan.LabelCap} greeted the {groupDesc} from {factionName} and both continued peacefully.";
                Messages.Message(meetMsg, new GlobalTargetInfo(caravan.Tile), MessageTypeDefOf.NeutralEvent, historical: true);
            },
            resolveTree = true
        };
        root.options.Add(moveOnOption);

        DiaOption examineSectorFriendlySingle = new DiaOption($"Examine sector on Geoscape (Tile {caravan.Tile})")
        {
            action = () =>
            {
                if (incursion.Spawned)
                {
                    CameraJumper.TryJumpAndSelect(incursion);
                }
                else
                {
                    CameraJumper.TryJump(caravan.Tile);
                }
            },
            resolveTree = false
        };
        root.options.Add(examineSectorFriendlySingle);

        var dialog = new Dialog_NodeTree(root, delayInteractivity: true, radioMode: false, title: "Encounter: " + groupDesc)
        {
            closeAction = () =>
            {
                if (caravan.pather != null && caravan.pather.Paused)
                {
                    caravan.pather.Paused = false;
                }
                incursion.SetCaravanCooldown(caravan.ID, Find.TickManager.TicksGame + 15000);
            }
        };

        Find.WindowStack.Add(dialog);
    }

    public static void ExecuteHostileDemand(Caravan caravan, WorldObject_Incursion incursion)
    {
        if (caravan == null || !caravan.Spawned || incursion == null || !incursion.Spawned)
        {
            return;
        }

        incursion.MarkCaravanMet(caravan.ID);

        if (caravan.pather != null && caravan.pather.Moving)
        {
            caravan.pather.Paused = true;
        }

        string incursionName = incursion.LabelCap;
        string factionName = incursion.Faction?.Name ?? "hostile forces";

        // Identify candidate goods from caravan inventory to demand
        List<Thing> allItems = CaravanInventoryUtility.AllInventoryItems(caravan);
        List<(Thing item, int count)> plannedDemands = new();
        float totalDemandValue = 0f;
        float targetValue = Mathf.Clamp(StorytellerUtility.DefaultThreatPointsNow(caravan) * 0.45f, 200f, 600f);

        // 1. Demand silver if available
        for (int i = 0; i < allItems.Count && totalDemandValue < targetValue; i++)
        {
            Thing t = allItems[i];
            if (t.def == ThingDefOf.Silver && t.stackCount > 0)
            {
                int countToTake = Mathf.Min(t.stackCount, (int)(targetValue / Mathf.Max(0.1f, t.MarketValue)));
                if (countToTake > 0)
                {
                    plannedDemands.Add((t, countToTake));
                    totalDemandValue += countToTake * t.MarketValue;
                }
            }
        }

        // 2. If demand value not met, demand packaged meals, medicine, or valuables
        if (totalDemandValue < targetValue)
        {
            for (int i = 0; i < allItems.Count && totalDemandValue < targetValue; i++)
            {
                Thing t = allItems[i];
                if (t != null && !t.Destroyed && t.stackCount > 0 &&
                    t.def != ThingDefOf.Silver &&
                    (t.def.IsNutritionGivingIngestible || t is Medicine || t.MarketValue > 20f))
                {
                    int countToTake = Mathf.Min(t.stackCount, Mathf.CeilToInt((targetValue - totalDemandValue) / Mathf.Max(1f, t.MarketValue)));
                    if (countToTake > 0)
                    {
                        plannedDemands.Add((t, countToTake));
                        totalDemandValue += countToTake * t.MarketValue;
                    }
                }
            }
        }

        // If caravan possesses no tribute, hostiles immediately ambush
        if (plannedDemands.Count == 0)
        {
            if (caravan.pather != null && caravan.pather.Paused)
            {
                caravan.pather.Paused = false;
            }
            Messages.Message($"{caravan.LabelCap} had no valuable supplies to satisfy {incursionName}; the raiders attack!", new GlobalTargetInfo(caravan.Tile), MessageTypeDefOf.ThreatSmall);
            ExecuteHostileInterception(caravan, incursion, isAmbush: true);
            return;
        }

        string demandSummary = string.Join(", ", plannedDemands.Select(d => $"{d.count}x {d.item.LabelNoCount}"));

        DiaNode root = new DiaNode(
            $"CARAVAN EXTORTION DEMAND\n\n" +
            $"{caravan.LabelCap} has been intercepted on the overland route by {incursionName} from {factionName} at sector {caravan.Tile}!\n\n" +
            $"Their commanders surround your caravan and demand tribute in exchange for safe passage:\n\n" +
            $"Demanded tribute: {demandSummary}\n\n" +
            $"Surrendering the tribute will satisfy them; they will take the spoils and depart along their route. If you refuse, they will engage your caravan immediately in tactical battle!");

        DiaOption payDemand = new DiaOption($"Surrender demanded tribute ({demandSummary})")
        {
            action = () =>
            {
                if (caravan.pather != null && caravan.pather.Paused)
                {
                    caravan.pather.Paused = false;
                }

                var stock = incursion.GetOrCreateTradeStock();
                for (int i = 0; i < plannedDemands.Count; i++)
                {
                    var (t, count) = plannedDemands[i];
                    if (t != null && !t.Destroyed && t.stackCount > 0)
                    {
                        int actualCount = Mathf.Min(t.stackCount, count);
                        Thing split = t.SplitOff(actualCount);
                        stock.TryAdd(split, canMergeWithExistingStacks: true);
                    }
                }

                incursion.SetCaravanCooldown(caravan.ID, Find.TickManager.TicksGame + 30000);
                incursion.ReverseCourse("satisfied with extorted caravan tribute");

                Messages.Message(
                    $"{caravan.LabelCap} surrendered {demandSummary} to {incursionName}. The hostiles departed along their route with the extorted plunder.",
                    new GlobalTargetInfo(caravan.Tile),
                    MessageTypeDefOf.NeutralEvent);
            },
            resolveTree = true
        };
        root.options.Add(payDemand);

        DiaOption fightOption = new DiaOption("Refuse demands and fight (Deploy to tactical battle)")
        {
            action = () =>
            {
                if (caravan.pather != null && caravan.pather.Paused)
                {
                    caravan.pather.Paused = false;
                }

                ExecuteHostileInterception(caravan, incursion, isAmbush: false);
            },
            resolveTree = true
        };
        root.options.Add(fightOption);

        DiaOption evadeOption = new DiaOption("Attempt to evade and flee across the sector")
        {
            action = () =>
            {
                if (caravan.pather != null && caravan.pather.Paused)
                {
                    caravan.pather.Paused = false;
                }

                bool success = Rand.Value < 0.40f;
                if (success)
                {
                    incursion.SetCaravanCooldown(caravan.ID, Find.TickManager.TicksGame + 15000);
                    Messages.Message(
                        $"{caravan.LabelCap} successfully slipped past the blockade and outran {incursionName}!",
                        new GlobalTargetInfo(caravan.Tile),
                        MessageTypeDefOf.PositiveEvent);
                }
                else
                {
                    Messages.Message(
                        $"{caravan.LabelCap} failed to evade {incursionName}; the hostiles open fire!",
                        new GlobalTargetInfo(caravan.Tile),
                        MessageTypeDefOf.ThreatSmall);
                    ExecuteHostileInterception(caravan, incursion, isAmbush: false);
                }
            },
            resolveTree = true
        };
        root.options.Add(evadeOption);

        var dialog = new Dialog_NodeTree(root, delayInteractivity: true, radioMode: false, title: "Demand: " + incursionName)
        {
            closeAction = () =>
            {
                if (caravan.pather != null && caravan.pather.Paused)
                {
                    caravan.pather.Paused = false;
                }
            }
        };

        Find.WindowStack.Add(dialog);
    }

}
