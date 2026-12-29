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

public static partial class IncursionInterceptionUtility
{
    private static readonly HashSet<int> notifiedContactLostCaravans = new();
    private static readonly Dictionary<int, int> contactLostDebounceTicks = new();

    /// <summary>
    /// Invoked whenever an incursion is intercepted overland by a player caravan.
    /// </summary>
    public static event Action<WorldObject_Incursion, Caravan>? OnIncursionIntercepted;

    /// <summary>
    /// Invoked whenever a concealed tactical ambush is sprung against an incursion.
    /// </summary>
    public static event Action<WorldObject_Incursion, Caravan?>? OnAmbushSprung;

    internal static void Notify_AmbushSprung(WorldObject_Incursion incursion, Caravan? caravan)
    {
        if (incursion != null)
        {
            OnAmbushSprung?.Invoke(incursion, caravan);
        }
    }

    public static void ConsumeInterceptOrder(Caravan caravan, WorldObject_Incursion incursion)
    {
        if (caravan?.pather?.ArrivalAction is CaravanArrivalAction_InterceptIncursion intercept && intercept.TargetIncursion == incursion)
        {
            caravan.pather.StopDead();
        }
    }

    public static void ExecuteInterception(Caravan caravan, WorldObject_Incursion incursion, bool isAmbush = false)
    {
        if (caravan == null || !caravan.Spawned || incursion == null || !incursion.Spawned)
        {
            return;
        }

        ConsumeInterceptOrder(caravan, incursion);
        OnIncursionIntercepted?.Invoke(incursion, caravan);

        bool isHostile = incursion.Faction?.HostileTo(Faction.OfPlayer) ?? true;

        if (isHostile)
        {
            ExecuteHostileInterception(caravan, incursion, isAmbush);
        }
        else
        {
            ExecuteFriendlyInterception(caravan, incursion);
        }
    }

    public static List<Pawn> GetOrGenerateIncursionPawns(WorldObject_Incursion incursion, Map? targetMap = null)
    {
        if (incursion.RetreatingPawns != null && incursion.RetreatingPawns.Count > 0)
        {
            var retreating = incursion.RetreatingPawns.Where(p => p != null && !p.Dead && !p.Destroyed).ToList();
            if (retreating.Count > 0)
            {
                return retreating;
            }
        }

        if (incursion.CommittedPawns != null && incursion.CommittedPawns.Count > 0)
        {
            var committed = incursion.CommittedPawns.Where(p => p != null && !p.Dead && !p.Destroyed).ToList();
            if (committed.Count > 0)
            {
                return committed;
            }
        }

        bool isTrader = incursion.IsUnderlyingTradeCaravan;
        bool isVisitorOrTraveler = incursion.IsUnderlyingVisitorOrTraveler;

        IIncidentTarget incidentTarget = (IIncidentTarget?)targetMap ?? Find.AnyPlayerHomeMap ?? (IIncidentTarget)Find.World;
        IncidentParms baseParms = incursion.IncidentParms != null
            ? incursion.IncidentParms.ShallowCopy()
            : new IncidentParms
            {
                target = incidentTarget,
                faction = incursion.Faction
            };

        if (baseParms.target == null)
        {
            baseParms.target = incidentTarget;
        }
        if (baseParms.faction == null)
        {
            baseParms.faction = incursion.Faction ?? (isTrader || isVisitorOrTraveler
                ? Find.FactionManager?.AllFactions?.FirstOrDefault(f => !f.HostileTo(Faction.OfPlayer) && !f.IsPlayer && !f.def.hidden)
                : Find.FactionManager?.AllFactions?.FirstOrDefault(f => f.HostileTo(Faction.OfPlayer) && !f.def.hidden));
            if (incursion.Faction == null && baseParms.faction != null)
            {
                incursion.SetFaction(baseParms.faction);
            }
        }

        PawnGroupKindDef groupKind = isTrader
            ? (DefDatabase<PawnGroupKindDef>.GetNamedSilentFail("Trader") ?? PawnGroupKindDefOf.Trader ?? PawnGroupKindDefOf.Combat)
            : (isVisitorOrTraveler
                ? (DefDatabase<PawnGroupKindDef>.GetNamedSilentFail("Peaceful") ?? PawnGroupKindDefOf.Combat)
                : PawnGroupKindDefOf.Combat);

        if (isTrader)
        {
            if (baseParms.points <= 0f)
            {
                baseParms.points = Mathf.Max(650f, StorytellerUtility.DefaultThreatPointsNow(incidentTarget));
            }
            if (baseParms.traderKind == null)
            {
                baseParms.traderKind = incursion.TraderKind ?? incursion.Faction?.def?.caravanTraderKinds?.FirstOrDefault();
            }
        }
        else if (isVisitorOrTraveler)
        {
            if (baseParms.points <= 0f)
            {
                baseParms.points = Mathf.Max(250f, StorytellerUtility.DefaultThreatPointsNow(incidentTarget) * 0.5f);
            }
        }
        else
        {
            if (baseParms.points <= 0f)
            {
                baseParms.points = Mathf.Max(350f, StorytellerUtility.DefaultThreatPointsNow(incidentTarget));
            }
        }

        var groupParms = IncidentParmsUtility.GetDefaultPawnGroupMakerParms(groupKind, baseParms, ensureCanGenerateAtLeastOnePawn: true);
        if (isTrader)
        {
            groupParms.generateFightersOnly = false;
            if (groupParms.traderKind == null)
            {
                groupParms.traderKind = baseParms.traderKind;
            }
        }
        else if (!isVisitorOrTraveler && groupKind == PawnGroupKindDefOf.Combat)
        {
            groupParms.generateFightersOnly = true;
        }

        bool hasMatchingGroupMaker = groupParms.faction?.def?.pawnGroupMakers != null &&
                                     groupParms.faction.def.pawnGroupMakers.Any(pgm => pgm.kindDef == groupKind);

        if (!hasMatchingGroupMaker && isTrader && groupParms.faction?.def?.pawnGroupMakers != null &&
            groupParms.faction.def.pawnGroupMakers.Any(pgm => pgm.kindDef == PawnGroupKindDefOf.Peaceful))
        {
            groupParms.groupKind = PawnGroupKindDefOf.Peaceful;
            hasMatchingGroupMaker = true;
        }

        List<Pawn> generated = new();
        if (hasMatchingGroupMaker)
        {
            generated = PawnGroupMakerUtility.GeneratePawns(groupParms, warnOnZeroResults: false).ToList();
        }

        // Fallback for solo visitors / low-point neutral groups or factions without group makers
        // so an overland incursion never generates 0 pawns
        if (generated.Count == 0 && (isVisitorOrTraveler || isTrader) && incursion.Faction != null)
        {
            PawnKindDef kindDef = incursion.Faction.RandomPawnKind() ?? PawnKindDefOf.Villager;
            Pawn fallbackPawn = PawnGenerator.GeneratePawn(new PawnGenerationRequest(
                kindDef,
                incursion.Faction,
                PawnGenerationContext.NonPlayer,
                tile: incursion.Tile));
            if (fallbackPawn != null)
            {
                generated.Add(fallbackPawn);
            }
        }

        if (generated.Count > 0)
        {
            incursion.SetCommittedPawns(generated);
        }

        return generated;
    }


    public static void WarnAway(WorldObject_Incursion incursion, Caravan? warningCaravan = null)
    {
        if (incursion == null || !incursion.Spawned)
        {
            return;
        }

        if (incursion.HasBeenWarnedAway || incursion.IsTurningBack || !incursion.HasImminentThreatNearby())
        {
            return;
        }

        string groupDesc = incursion.GetIdentifiedGroupLabel();
        string factionName = incursion.Faction?.Name ?? "peaceful travellers";
        Settlement? originSettlement = Find.WorldObjects?.SettlementAt(incursion.OriginTile);
        string originDesc = originSettlement != null
            ? originSettlement.LabelCap
            : (incursion.OriginTile.Valid ? $"their origin at tile {incursion.OriginTile.tileId}" : "their home territory");

        incursion.MarkWarnedAway();
        incursion.ReverseCourse("warned of danger by player");

        // Faction goodwill improvement for saving them from danger (awarded once)
        if (incursion.Faction != null && !incursion.Faction.HostileTo(Faction.OfPlayer))
        {
            incursion.Faction.TryAffectGoodwillWith(Faction.OfPlayer, 5, canSendMessage: true, canSendHostilityLetter: false);
        }

        string title = "Caravan Warned Away";
        string text = $"You have warned the {groupDesc} from {factionName} of imminent danger in the region.\n\n" +
                      $"Thankful for the advance notice, their leaders have ordered the group to turn back and return towards {originDesc}.";

        Find.LetterStack.ReceiveLetter(title, text, LetterDefOf.PositiveEvent, new GlobalTargetInfo(incursion.Tile));
        Log.Message($"[Project Vigilance] Player warned away {incursion.Label}. Incursion is reversing course.");
    }

    public static void CheckContactLost(Caravan caravan, WorldObject_Incursion incursion)
    {
        if (caravan == null || incursion == null)
        {
            return;
        }

        int caravanId = caravan.ID;
        var sensoryManager = Find.World?.GetComponent<SensoryManager>();
        bool hasVision = sensoryManager != null && sensoryManager.HasActiveVision(incursion.Tile);
        bool isDetected = GeoscapeRules.VisibilityMode == VisibilityMode.Omniscient ||
                          incursion.CurrentIntelligenceTier >= IntelligenceTier.Contact ||
                          hasVision;

        if (!isDetected)
        {
            if (!notifiedContactLostCaravans.Contains(caravanId))
            {
                if (contactLostDebounceTicks.TryGetValue(caravanId, out int debounce) && Find.TickManager.TicksGame < debounce)
                {
                    return;
                }

                notifiedContactLostCaravans.Add(caravanId);
                contactLostDebounceTicks[caravanId] = Find.TickManager.TicksGame + 2500;
                PromptContactLost(caravan, incursion);
            }
        }
        else
        {
            // Reset state if contact is re-acquired
            notifiedContactLostCaravans.Remove(caravanId);
        }
    }

    private static void PromptContactLost(Caravan caravan, WorldObject_Incursion incursion)
    {
        // Pause the caravan so the player can deliberate if moving
        if (caravan.pather != null && caravan.pather.Moving)
        {
            caravan.pather.Paused = true;
        }

        string contactName = incursion.LabelCap;
        PlanetTile lastTile = incursion.Tile;

        // Calculate food / provision safety telemetry
        float daysOfFood = DaysWorthOfFoodCalculator.ApproxDaysWorthOfFood(caravan);

        string foodText = daysOfFood > 0f
            ? $"Current caravan rations: {daysOfFood:F1} days."
            : "Warning: Caravan is low on or out of rations!";

        DiaNode root = new DiaNode(
            $"Sensors have lost contact with {contactName}! The target has slipped into an unmonitored sector.\n\n" +
            $"{foodText}\n\n" +
            $"Should {caravan.LabelCap} proceed to the Last Known Position at tile {lastTile}, or cancel the pursuit and return home?");

        DiaOption proceedOption = new DiaOption("Proceed to Last Known Position")
        {
            action = () =>
            {
                if (caravan.pather != null && caravan.pather.Paused)
                {
                    caravan.pather.Paused = false;
                }
                Messages.Message($"{caravan.LabelCap} is continuing pursuit toward Last Known Position (Tile {lastTile}).", caravan, MessageTypeDefOf.NeutralEvent);
            },
            resolveTree = true
        };

        DiaOption returnOption = new DiaOption("Return Home")
        {
            action = () =>
            {
                if (caravan.pather != null)
                {
                    if (caravan.pather.Paused)
                    {
                        caravan.pather.Paused = false;
                    }
                    caravan.pather.StopDead();

                    // Find nearest player settlement
                    Settlement? nearestHome = Find.WorldObjects.Settlements
                        .Where(s => s.Faction == Faction.OfPlayer)
                        .OrderBy(s => Find.WorldGrid.ApproxDistanceInTiles(caravan.Tile, s.Tile))
                        .FirstOrDefault();

                    if (nearestHome != null)
                    {
                        caravan.pather.StartPath(nearestHome.Tile, null, true);
                        Messages.Message($"{caravan.LabelCap} is returning to {nearestHome.LabelCap}.", caravan, MessageTypeDefOf.NeutralEvent);
                    }
                }
            },
            resolveTree = true
        };

        root.options.Add(proceedOption);
        root.options.Add(returnOption);

        DiaOption examineLkp = new DiaOption($"Examine Last Known Position on Geoscape (Tile {lastTile})")
        {
            action = () =>
            {
                CameraJumper.TryJump(lastTile);
            },
            resolveTree = false
        };
        root.options.Add(examineLkp);

        Find.WindowStack.Add(new Dialog_NodeTree(root, true, false, "Contact Lost: " + contactName));
    }

}
