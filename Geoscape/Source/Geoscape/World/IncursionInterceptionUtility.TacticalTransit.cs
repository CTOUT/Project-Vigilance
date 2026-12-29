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
    public static void ExecuteCampOrSettlementAssault(Map map, WorldObject_Incursion incursion)
    {
        if (map == null || incursion == null || !incursion.Spawned || incursion.IsRetreating)
        {
            return;
        }

        Log.Message($"[Project Vigilance] Incursion {incursion.TrackingId} ({incursion.Label}) assaulted player map at tile {incursion.Tile}. MapIsPlayerHome={map.IsPlayerHome}");

        // If it's a permanent home colony and is a native ThreatBig raid without pre-existing tactical pawns, attempt vanilla storyteller arrival first
        bool hasPreExistingPawns = (incursion.CommittedPawns != null && incursion.CommittedPawns.Count > 0) ||
                                   (incursion.RetreatingPawns != null && incursion.RetreatingPawns.Count > 0);
        if (!IncursionArrivalManager.IsExecutingArrival &&
            map.IsPlayerHome &&
            !hasPreExistingPawns &&
            incursion.IncidentDef != null &&
            incursion.IncidentDef.category == IncidentCategoryDefOf.ThreatBig &&
            incursion.IncidentParms != null)
        {
            incursion.DestinationTile = incursion.Tile;
            incursion.IncidentParms.target = map;
            if (IncursionArrivalManager.ExecuteArrival(incursion))
            {
                return;
            }
        }

        // Tactical Camp Assault / Fallback: Spawn hostile combatants directly at the map edge with LordJob_AssaultColony
        List<Pawn> enemies = GetOrGenerateIncursionPawns(incursion, map);

        if (enemies.Count == 0)
        {
            Log.Warning("[Project Vigilance] Camp/Settlement assault generated 0 enemies. Disbanding incursion.");
            incursion.Destroy();
            return;
        }

        // Find entry cell on the edge of the map
        if (!RCellFinder.TryFindRandomPawnEntryCell(out IntVec3 spawnCenter, map, CellFinder.EdgeRoadChance_Hostile))
        {
            if (!CellFinder.TryFindRandomEdgeCellWith(c => c.Walkable(map) && !c.Fogged(map), map, CellFinder.EdgeRoadChance_Hostile, out spawnCenter))
            {
                CellFinder.TryFindRandomCellNear(map.Center, map, Mathf.Min(map.Size.x, map.Size.z) / 2, c => c.Walkable(map) && !c.Fogged(map), out spawnCenter);
            }
        }
        if (!spawnCenter.IsValid)
        {
            spawnCenter = map.Center;
        }

        for (int i = 0; i < enemies.Count; i++)
        {
            Pawn enemy = enemies[i];
            if (enemy == null) continue;
            if (incursion.Faction != null && !incursion.Faction.HostileTo(Faction.OfPlayer) && incursion.IsUnderlyingTradeCaravan)
            {
                IncursionTrackingHelper.EnsureTraderComponents(enemy, incursion);
            }
            if (enemy.Spawned) continue;
            CellFinder.TryFindRandomCellNear(spawnCenter, map, 4, c => c.Walkable(map) && !c.Fogged(map), out IntVec3 pCell);
            GenSpawn.Spawn(enemy, pCell.IsValid ? pCell : spawnCenter, map, Rot4.Random);
        }

        // Assign Assault Colony lord so enemies actively engage
        StripExistingLords(enemies);
        Faction? enemyFaction = incursion.Faction ?? enemies[0].Faction;
        if (enemyFaction != null)
        {
            bool canHumanlikeSteal = enemyFaction.def?.humanlikeFaction ?? enemies.Any(p => p != null && p.RaceProps.Humanlike);
            LordJob lordJob = new LordJob_AssaultColony(
                enemyFaction,
                canKidnap: true,
                canTimeoutOrFlee: true,
                sappers: false,
                useAvoidGridSmart: false,
                canSteal: canHumanlikeSteal);
            LordMaker.MakeNewLord(enemyFaction, lordJob, map, enemies);
        }

        Find.TickManager.Notify_GeneratedPotentiallyHostileMap();

        // Spawn any carried kidnapped colonists
        if (incursion.KidnappedColonists != null && incursion.KidnappedColonists.Count > 0)
        {
            foreach (var captive in incursion.KidnappedColonists)
            {
                if (captive != null && !captive.Spawned)
                {
                    CellFinder.TryFindRandomCellNear(spawnCenter, map, 5, c => c.Walkable(map) && !c.Fogged(map), out IntVec3 cCell);
                    GenSpawn.Spawn(captive, cCell.IsValid ? cCell : spawnCenter, map, Rot4.Random);
                }
            }
        }

        string contactName = incursion.LabelCap;
        string factionName = incursion.Faction?.Name ?? "enemy forces";
        string targetDesc = map.IsPlayerHome ? "settlement" : "camp";

        incursion.IsEngagedInTacticalMap = true;
        incursion.SetCommittedPawns(enemies);

        var ambushComp = map.GetComponent<MapComponent_OverlandAmbush>();
        ambushComp?.RegisterIncursion(incursion, enemies);

        bool isOngoingBattle = map.Parent is CaravansBattlefield || (ambushComp != null && ambushComp.AmbushSprung && ambushComp.Engagements.Count > 1);

        TaggedString letterLabel;
        TaggedString letterText;

        if (isOngoingBattle)
        {
            letterLabel = $"Overland Raid (Reinforcements): {contactName}";
            letterText = $"Hostile reinforcements from {factionName} ({contactName}) have entered the sector at tile {incursion.Tile}!\n\n" +
                         $"Additional hostile raiders have breached your perimeter and are joining the ongoing assault. Prepare your defenders!";
        }
        else
        {
            letterLabel = $"Overland Raid: {contactName}";
            letterText = $"Hostile forces from {factionName} ({contactName}) have marched directly into your {targetDesc} at tile {incursion.Tile}!\n\n" +
                         $"Hostile raiders have breached your perimeter and are launching an immediate assault. Prepare your defenders!";
        }

        // Auto-transition camera to the assaulted map
        CameraJumper.TryJump(spawnCenter, map);

        LetterDef raidDef = PV_LetterDefOf.PV_TacticalEncounter_Threat ?? LetterDefOf.ThreatBig;
        var raidLetter = (ChoiceLetter_TacticalEncounter)LetterMaker.MakeLetter(raidDef);
        raidLetter.label = letterLabel;
        raidLetter.text = letterText;
        raidLetter.battleMap = map;
        raidLetter.targetWorldObject = map.Parent ?? (WorldObject)incursion;
        raidLetter.targetTile = incursion.Tile;
        raidLetter.battleButtonLabel = "Go inside (Defenders)";
        raidLetter.worldButtonLabel = "Go to cell (Geoscape)";
        raidLetter.lookTargets = new LookTargets(enemies);

        Find.LetterStack.ReceiveLetter(raidLetter);
        Find.TickManager.CurTimeSpeed = TimeSpeed.Paused;
    }

    public static void ExecuteFriendlyCampOrSettlementVisit(Map map, WorldObject_Incursion incursion)
    {
        if (map == null || incursion == null || !incursion.Spawned)
        {
            return;
        }

        if (map.IsPlayerHome && incursion.IncidentDef != null && incursion.IncidentParms != null)
        {
            incursion.DestinationTile = incursion.Tile;
            incursion.IncidentParms.target = map;
            if (IncursionArrivalManager.ExecuteArrival(incursion))
            {
                return;
            }
        }

        string groupDesc = incursion.GetIdentifiedGroupLabel();
        string factionName = incursion.Faction?.Name ?? "peaceful travellers";
        bool isTrader = incursion.GroupKind == IncursionGroupKind.TradeCaravan;
        string targetDesc = map.IsPlayerHome ? "settlement" : "camp";

        DiaNode root = new DiaNode(
            $"The {groupDesc} from {factionName} has arrived at your {targetDesc} at tile {incursion.Tile}.\n\n" +
            (isTrader
                ? "Their pack animals are laden with goods and their trade representative hails your camp, offering to trade goods."
                : "They hail your camp peacefully with friendly greetings and road information."));

        if (isTrader && incursion.CanTradeNow && incursion.TraderKind != null)
        {
            DiaOption tradeOption = new DiaOption("Trade with visitors")
            {
                action = () =>
                {
                    Pawn? negotiator = map.mapPawns?.FreeColonistsSpawned?
                        .Where(p => !p.Dead && !p.Downed && p.health.capacities.CapableOf(PawnCapacityDefOf.Talking))
                        .OrderByDescending(p => p.skills?.GetSkill(SkillDefOf.Social)?.Level ?? 0)
                        .FirstOrDefault();

                    if (negotiator != null)
                    {
                        Find.WindowStack.Add(new Dialog_Trade(negotiator, incursion));
                        string meetMsg = $"Initiated camp trading with {groupDesc} from {factionName}.";
                        Messages.Message(meetMsg, new GlobalTargetInfo(incursion.Tile), MessageTypeDefOf.PositiveEvent, historical: true);
                    }
                    else
                    {
                        Messages.Message("No capable negotiator found in camp.", new GlobalTargetInfo(incursion.Tile), MessageTypeDefOf.RejectInput, historical: false);
                    }
                },
                resolveTree = true
            };
            root.options.Add(tradeOption);
        }

        DiaOption leaveOption = new DiaOption("Permit them to pass")
        {
            resolveTree = true
        };
        root.options.Add(leaveOption);

        Find.WindowStack.Add(new Dialog_NodeTree(root, delayInteractivity: true, radioMode: true, title: $"{groupDesc} Visited {targetDesc.CapitalizeFirst()}"));
    }

    public static void ExecuteBattlescapeTransit(Map map, WorldObject_Incursion incursion)
    {
        if (map == null || incursion == null || !incursion.Spawned)
        {
            return;
        }

        Log.Message($"[Project Vigilance] Incursion {incursion.TrackingId} ({incursion.Label}) started Battlescape transit across map at tile {incursion.Tile}.");

        // 1. Determine directional vector from Geoscape
        ResolveTransitDirections(incursion, out Rot4 entryDir, out Rot4 exitDir);

        // 2. Find entry and exit cells on map edges
        if (!CellFinder.TryFindRandomEdgeCellWith(c => c.Walkable(map) && !c.Fogged(map), map, entryDir, CellFinder.EdgeRoadChance_Friendly, out IntVec3 entryCell))
        {
            if (!CellFinder.TryFindRandomEdgeCellWith(c => c.Walkable(map) && !c.Fogged(map), map, CellFinder.EdgeRoadChance_Friendly, out entryCell))
            {
                entryCell = map.Center;
            }
        }

        if (!CellFinder.TryFindRandomEdgeCellWith(c => c.Walkable(map) && !c.Fogged(map), map, exitDir, CellFinder.EdgeRoadChance_Friendly, out IntVec3 exitCell))
        {
            if (!CellFinder.TryFindRandomEdgeCellWith(c => c.Walkable(map) && !c.Fogged(map) && c.DistanceToSquared(entryCell) > 100f, map, CellFinder.EdgeRoadChance_Friendly, out exitCell))
            {
                exitCell = CellFinder.RandomEdgeCell(map);
            }
        }

        // 3. Generate or retrieve pawns
        List<Pawn> pawns = GetOrGenerateIncursionPawns(incursion, map);

        if (pawns.Count == 0)
        {
            Log.Warning("[Project Vigilance] Battlescape transit generated 0 pawns. Destroying incursion.");
            incursion.Destroy();
            return;
        }

        bool isHostile = incursion.Faction?.HostileTo(Faction.OfPlayer) ?? true;

        // 4. Spawn pawns at entry edge
        for (int i = 0; i < pawns.Count; i++)
        {
            Pawn p = pawns[i];
            if (p != null)
            {
                if (!isHostile && incursion.IsUnderlyingTradeCaravan)
                {
                    IncursionTrackingHelper.EnsureTraderComponents(p, incursion);
                }

                if (!p.Spawned)
                {
                    CellFinder.TryFindRandomCellNear(entryCell, map, 4, c => c.Walkable(map) && !c.Fogged(map), out IntVec3 pCell);
                    GenSpawn.Spawn(p, pCell.IsValid ? pCell : entryCell, map, Rot4.Random);
                }
            }
        }

        // Spawn carried kidnapped colonists if any
        if (incursion.KidnappedColonists != null)
        {
            foreach (var captive in incursion.KidnappedColonists)
            {
                if (captive != null && !captive.Spawned)
                {
                    CellFinder.TryFindRandomCellNear(entryCell, map, 5, c => c.Walkable(map) && !c.Fogged(map), out IntVec3 cCell);
                    GenSpawn.Spawn(captive, cCell.IsValid ? cCell : entryCell, map, Rot4.Random);
                }
            }
        }

        // 5. Create Lord and assign LordJob_IncursionTransit
        StripExistingLords(pawns);
        Faction lordFaction = incursion.Faction ?? pawns[0].Faction;

        LordJob_IncursionTransit transitJob = new LordJob_IncursionTransit(incursion, lordFaction, exitCell, isHostile);
        LordMaker.MakeNewLord(lordFaction, transitJob, map, pawns);

        // Pack any carried trade stock onto pack animals/carriers for transiting trade caravans
        if (incursion.IsUnderlyingTradeCaravan)
        {
            incursion.SyncCargoFromTradeStockToPawns(pawns);
        }

        // Enable roadside trading for neutral traders while transiting peaceful sectors
        if (!isHostile && incursion.IsUnderlyingTradeCaravan)
        {
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn p = pawns[i];
                if (p != null)
                {
                    IncursionTrackingHelper.EnsureTraderComponents(p, incursion);
                }
            }
        }

        // 6. Register into MapComponent_OverlandAmbush with isTransitOnly = true
        incursion.MarkMapMet(map.Parent?.ID ?? map.uniqueID);
        incursion.IsEngagedInTacticalMap = true;
        var ambushComp = map.GetComponent<MapComponent_OverlandAmbush>();
        if (ambushComp != null)
        {
            ambushComp.RegisterIncursion(incursion, pawns, markAmbushSprung: false);
            var record = ambushComp.Engagements.FirstOrDefault(e => e.incursion == incursion);
            if (record != null)
            {
                record.isTransitOnly = true;
                record.wasEngagedInCombat = false;
            }
        }

        // 7. Tactical Notification / Letter
        string contactName = incursion.LabelCap;
        string factionName = incursion.Faction?.Name ?? "unknown forces";
        string dirName = entryDir.ToString();

        if (isHostile)
        {
            Messages.Message(
                $"Unaware Hostile Patrol: A {contactName} from {factionName} has entered the sector from the {dirName} edge and is transiting the area. If you remain concealed, they may pass without noticing your squad.",
                new TargetInfo(entryCell, map),
                MessageTypeDefOf.ThreatSmall);
        }
        else
        {
            string groupDesc = incursion.GetIdentifiedGroupLabel();
            Messages.Message(
                $"Passing Travelers: {groupDesc} from {factionName} has entered the sector from the {dirName} edge, peacefully traversing the area.",
                new TargetInfo(entryCell, map),
                MessageTypeDefOf.NeutralEvent);
        }
    }

    private static void ResolveTransitDirections(WorldObject_Incursion incursion, out Rot4 entryDir, out Rot4 exitDir)
    {
        PlanetTile currentTile = incursion.Tile;
        PlanetTile destTile = incursion.DestinationTile;

        Vector2 currentLatLong = Find.WorldGrid.LongLatOf(currentTile);
        Vector2 destLatLong = Find.WorldGrid.LongLatOf(destTile);
        Vector2 delta = destLatLong - currentLatLong;

        if (Mathf.Abs(delta.y) >= Mathf.Abs(delta.x))
        {
            if (delta.y >= 0f)
            {
                // Moving North: entered from South, exiting North
                entryDir = Rot4.South;
                exitDir = Rot4.North;
            }
            else
            {
                // Moving South: entered from North, exiting South
                entryDir = Rot4.North;
                exitDir = Rot4.South;
            }
        }
        else
        {
            if (delta.x >= 0f)
            {
                // Moving East: entered from West, exiting East
                entryDir = Rot4.West;
                exitDir = Rot4.East;
            }
            else
            {
                // Moving West: entered from East, exiting West
                entryDir = Rot4.East;
                exitDir = Rot4.West;
            }
        }
    }

    private static void StripExistingLords(IReadOnlyList<Pawn> pawns)
    {
        if (pawns == null)
        {
            return;
        }

        for (int i = 0; i < pawns.Count; i++)
        {
            Pawn p = pawns[i];
            if (p == null)
            {
                continue;
            }

            Lord? currentLord = p.GetLord();
            if (currentLord != null)
            {
                Map? lordMap = currentLord.Map ?? p.Map;
                currentLord.RemovePawn(p);
                if (currentLord.ownedPawns.Count == 0 && lordMap?.lordManager != null && lordMap.lordManager.lords.Contains(currentLord))
                {
                    lordMap.lordManager.RemoveLord(currentLord);
                }
            }
        }
    }

    private static void EnsureEnemyGroupSeparatedFromPlayer(Map map, List<Pawn> enemies, List<Pawn> colonists, IntVec3 playerCenter)
    {
        if (enemies == null || enemies.Count == 0 || colonists == null || colonists.Count == 0)
        {
            return;
        }

        bool tooClose = false;
        for (int i = 0; i < enemies.Count && !tooClose; i++)
        {
            Pawn e = enemies[i];
            if (e == null || !e.Spawned) continue;
            for (int j = 0; j < colonists.Count; j++)
            {
                Pawn c = colonists[j];
                if (c != null && c.Spawned && e.Position.InHorDistOf(c.Position, 35f))
                {
                    tooClose = true;
                    break;
                }
            }
        }

        if (!tooClose)
        {
            return;
        }

        if (CellFinder.TryFindRandomEdgeCellWith(
            c => c.Walkable(map) && !c.Fogged(map) && c.DistanceTo(playerCenter) >= 65f,
            map,
            CellFinder.EdgeRoadChance_Hostile,
            out IntVec3 newGroupCenter))
        {
            for (int i = 0; i < enemies.Count; i++)
            {
                Pawn e = enemies[i];
                if (e != null && e.Spawned)
                {
                    CellFinder.TryFindRandomCellNear(newGroupCenter, map, 6, c => c.Walkable(map) && !c.Fogged(map), out IntVec3 dest);
                    e.Position = dest.IsValid ? dest : newGroupCenter;
                    e.Notify_Teleported(endCurrentJob: true, resetTweenedPos: true);
                }
            }
        }
    }

    private static IntVec3 FindAmbushTransitExitSpot(Map map, IntVec3 enemySpawn, IntVec3 playerCenter)
    {
        float minMarchDist = Mathf.Max(50f, map.Size.x * 0.45f);
        TraverseParms traverseParms = TraverseParms.For(TraverseMode.NoPassClosedDoors);

        bool IsValidExit(IntVec3 c, float minPlayerDist, float minPathClearance)
        {
            if (!c.InBounds(map) || !c.Walkable(map) || c.Fogged(map))
            {
                return false;
            }
            if (c.DistanceTo(enemySpawn) < minMarchDist)
            {
                return false;
            }
            if (c.DistanceTo(playerCenter) < minPlayerDist)
            {
                return false;
            }
            if (DistancePointToSegment(playerCenter, enemySpawn, c) < minPathClearance)
            {
                return false;
            }
            return map.reachability.CanReach(enemySpawn, c, PathEndMode.OnCell, traverseParms);
        }

        if (CellFinder.TryFindRandomEdgeCellWith(c => IsValidExit(c, 45f, 35f), map, CellFinder.EdgeRoadChance_Friendly, out IntVec3 exitSpot))
        {
            return exitSpot;
        }

        if (CellFinder.TryFindRandomEdgeCellWith(c => IsValidExit(c, 35f, 25f), map, CellFinder.EdgeRoadChance_Friendly, out exitSpot))
        {
            return exitSpot;
        }

        if (CellFinder.TryFindRandomEdgeCellWith(
            c => c.Walkable(map) && !c.Fogged(map) && c.DistanceTo(enemySpawn) >= 40f && c.DistanceTo(playerCenter) >= 30f && map.reachability.CanReach(enemySpawn, c, PathEndMode.OnCell, traverseParms),
            map,
            CellFinder.EdgeRoadChance_Friendly,
            out exitSpot))
        {
            return exitSpot;
        }

        if (RCellFinder.TryFindRandomPawnEntryCell(out exitSpot, map, CellFinder.EdgeRoadChance_Friendly))
        {
            return exitSpot;
        }

        return CellFinder.RandomEdgeCell(map);
    }

    private static float DistancePointToSegment(IntVec3 p, IntVec3 a, IntVec3 b)
    {
        Vector2 pv = new Vector2(p.x, p.z);
        Vector2 av = new Vector2(a.x, a.z);
        Vector2 bv = new Vector2(b.x, b.z);
        Vector2 ab = bv - av;
        float lenSq = ab.sqrMagnitude;
        if (lenSq < 0.001f)
        {
            return Vector2.Distance(pv, av);
        }
        float t = Mathf.Clamp01(Vector2.Dot(pv - av, ab) / lenSq);
        Vector2 proj = av + t * ab;
        return Vector2.Distance(pv, proj);
    }
}
