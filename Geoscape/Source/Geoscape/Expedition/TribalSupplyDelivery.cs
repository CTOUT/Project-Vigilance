using System;
using System.Collections.Generic;
using HarmonyLib;
using ProjectVigilance.Core.Localization;
using RimWorld;
using Verse;
using Verse.AI;
using Verse.AI.Group;

namespace ProjectVigilance.Geoscape.Expedition;

/// <summary>
/// Manages in-theme walk-in pack-animal supply bearers for Tribal Planetary Expedition reserve delivery.
/// Active bearers are tracked in an O(1) registry and protected from targeting, damage, taming, and death
/// so they cannot be exploited for early-game meat, wool, or taming.
/// </summary>
public static class TribalSupplyDeliveryUtility
{
    private const float KgPerPackAnimal = 120f;
    private const int MinBearers = 1;
    private const int MaxBearers = 3;

    private static readonly string[] PreferredPackAnimalKindDefs =
    {
        "Muffalo",
        "Dromedary",
        "Yak",
        "Donkey",
        "Alpaca"
    };

    private static readonly HashSet<int> ProtectedBearerIds = new();

    public static bool HasActiveBearers => ProtectedBearerIds.Count > 0;

    public static bool IsProtectedSupplyBearer(Pawn? pawn) =>
        ProtectedBearerIds.Count > 0 && pawn != null && ProtectedBearerIds.Contains(pawn.thingIDNumber);

    public static bool IsProtectedBearerId(int thingIdNumber) =>
        ProtectedBearerIds.Count > 0 && ProtectedBearerIds.Contains(thingIdNumber);

    public static void RegisterBearer(Pawn? pawn)
    {
        if (pawn != null)
        {
            ProtectedBearerIds.Add(pawn.thingIDNumber);
        }
    }

    public static void UnregisterBearer(Pawn? pawn)
    {
        if (pawn != null)
        {
            ProtectedBearerIds.Remove(pawn.thingIDNumber);
        }
    }

    public static void ResetStaticState()
    {
        ProtectedBearerIds.Clear();
    }

    public static int ComputeBearerCount(int stackCount, float totalMassKg)
    {
        if (stackCount <= 0)
        {
            return 0;
        }

        int byMass = Math.Max(MinBearers, (int)Math.Ceiling(Math.Max(0f, totalMassKg) / KgPerPackAnimal));
        return Math.Clamp(Math.Min(byMass, stackCount), MinBearers, MaxBearers);
    }

    /// <summary>
    /// Spawns protected tribal pack animals at the map edge carrying the reserve payload,
    /// walks them to <paramref name="dropSpot"/>, unloads all supplies, and walks them off the map.
    /// Falls back to direct safe placement near <paramref name="dropSpot"/> if no edge entry exists.
    /// </summary>
    public static int DispatchPackAnimalDelivery(Map map, IntVec3 dropSpot, List<Thing> payload) =>
        DispatchPackAnimalDelivery(map, dropSpot, payload, out _);

    public static int DispatchPackAnimalDelivery(Map map, IntVec3 dropSpot, List<Thing> payload, out Pawn? leadBearer)
    {
        leadBearer = null;
        if (map == null || payload == null || payload.Count == 0)
        {
            return 0;
        }

        PawnKindDef? packKind = ResolvePackAnimalKindDef();
        Faction? neutralFaction = Faction.OfAncients;

        if (packKind == null ||
            neutralFaction == null ||
            !RCellFinder.TryFindRandomPawnEntryCell(out IntVec3 entryCell, map, CellFinder.EdgeRoadChance_Friendly, allowFogged: false))
        {
            PlacePayloadDirectly(map, dropSpot, payload);
            return payload.Count;
        }

        List<Pawn> walkingPets = new();
        List<Thing> cargoItems = new(payload.Count);
        for (int i = 0; i < payload.Count; i++)
        {
            Thing thing = payload[i];
            if (thing == null || thing.Destroyed)
            {
                continue;
            }

            if (thing is Pawn pet)
            {
                walkingPets.Add(pet);
            }
            else
            {
                cargoItems.Add(thing);
            }
        }

        int walkedInPets = 0;
        for (int i = 0; i < walkingPets.Count; i++)
        {
            Pawn pet = walkingPets[i];
            IntVec3 petSpawnCell = CellFinder.RandomClosewalkCellNear(entryCell, map, 4);
            GenSpawn.Spawn(pet, petSpawnCell, map, Rot4.Random);
            if (pet.Faction == null && Faction.OfPlayerSilentFail != null)
            {
                pet.SetFaction(Faction.OfPlayerSilentFail);
            }

            if (pet.jobs != null && dropSpot.IsValid && dropSpot.InBounds(map))
            {
                pet.jobs.TryTakeOrderedJob(JobMaker.MakeJob(JobDefOf.Goto, dropSpot), JobTag.Misc);
            }

            walkedInPets++;
        }

        if (cargoItems.Count == 0)
        {
            return walkedInPets;
        }

        float totalMass = 0f;
        for (int i = 0; i < cargoItems.Count; i++)
        {
            Thing thing = cargoItems[i];
            totalMass += thing.GetStatValue(StatDefOf.Mass) * thing.stackCount;
        }

        int bearerCount = ComputeBearerCount(cargoItems.Count, totalMass);
        List<Pawn> bearers = new(bearerCount);

        for (int i = 0; i < bearerCount; i++)
        {
            PawnGenerationRequest request = new(
                packKind,
                neutralFaction,
                PawnGenerationContext.NonPlayer,
                tile: map.Tile,
                forceGenerateNewPawn: true,
                allowDead: false,
                allowDowned: false,
                canGeneratePawnRelations: false,
                fixedGender: Gender.Male);

            Pawn animal = PawnGenerator.GeneratePawn(request);
            IntVec3 spawnCell = CellFinder.RandomClosewalkCellNear(entryCell, map, 4);
            GenSpawn.Spawn(animal, spawnCell, map, Rot4.Random);
            RegisterBearer(animal);
            bearers.Add(animal);
        }

        if (bearers.Count == 0)
        {
            PlacePayloadDirectly(map, dropSpot, cargoItems);
            return walkedInPets + cargoItems.Count;
        }

        int loaded = 0;
        for (int i = 0; i < cargoItems.Count; i++)
        {
            Thing thing = cargoItems[i];
            Pawn carrier = bearers[i % bearers.Count];
            if (carrier.inventory?.innerContainer != null &&
                carrier.inventory.innerContainer.TryAddOrTransfer(thing, canMergeWithExistingStacks: false))
            {
                loaded++;
            }
            else
            {
                GenPlace.TryPlaceThing(thing, dropSpot, map, ThingPlaceMode.Near);
                loaded++;
            }
        }

        LordMaker.MakeNewLord(
            neutralFaction,
            new LordJob_TribalSupplyDelivery(dropSpot),
            map,
            bearers);

        Log.Message($"[Project Vigilance] Dispatched {bearers.Count} tribal supply bearer(s) ({packKind.defName}) carrying {loaded} reserve stack(s) and {walkedInPets} companion pet(s) to {dropSpot}.");
        leadBearer = bearers[0];
        return loaded + walkedInPets;
    }

    private static PawnKindDef? ResolvePackAnimalKindDef()
    {
        for (int i = 0; i < PreferredPackAnimalKindDefs.Length; i++)
        {
            PawnKindDef? kind = DefDatabase<PawnKindDef>.GetNamedSilentFail(PreferredPackAnimalKindDefs[i]);
            if (kind?.race?.race?.packAnimal == true)
            {
                return kind;
            }
        }

        List<PawnKindDef>? allKinds = DefDatabase<PawnKindDef>.AllDefsListForReading;
        if (allKinds != null)
        {
            for (int i = 0; i < allKinds.Count; i++)
            {
                PawnKindDef kind = allKinds[i];
                if (kind?.race?.race?.packAnimal == true)
                {
                    return kind;
                }
            }
        }

        return null;
    }

    internal static void PlacePayloadDirectly(Map map, IntVec3 dropSpot, List<Thing> payload)
    {
        for (int i = 0; i < payload.Count; i++)
        {
            Thing thing = payload[i];
            if (thing != null && !thing.Destroyed)
            {
                GenPlace.TryPlaceThing(thing, dropSpot, map, ThingPlaceMode.Near);
                thing.SetForbidden(false, warnOnFail: false);
            }
        }
    }
}

/// <summary>
/// LordJob guiding tribal pack-animal supply bearers to the claimed camp drop spot,
/// unloading their cached cargo, and departing cleanly off the map edge.
/// </summary>
public sealed class LordJob_TribalSupplyDelivery : LordJob
{
    private IntVec3 dropSpot;
    private bool hasDelivered;

    public LordJob_TribalSupplyDelivery()
    {
    }

    public LordJob_TribalSupplyDelivery(IntVec3 dropSpot)
    {
        this.dropSpot = dropSpot;
    }

    public override StateGraph CreateGraph()
    {
        StateGraph graph = new();

        LordToil_Travel travelToil = new(dropSpot);
        graph.AddToil(travelToil);
        graph.StartingToil = travelToil;

        LordToil_ExitMap exitToil = new(LocomotionUrgency.Walk, canDig: false, interruptCurrentJob: true);
        graph.AddToil(exitToil);

        Transition deliverTransition = new(travelToil, exitToil);
        deliverTransition.AddTrigger(new Trigger_Memo("TravelArrived"));
        deliverTransition.AddTrigger(new Trigger_TicksPassed(GenDate.TicksPerHour * 10));
        deliverTransition.AddPreAction(new TransitionAction_Custom(UnloadAllBearers));
        graph.AddTransition(deliverTransition);

        return graph;
    }

    private void UnloadAllBearers()
    {
        if (hasDelivered || lord?.ownedPawns == null)
        {
            return;
        }

        hasDelivered = true;
        bool droppedAny = false;
        List<Pawn> pawns = lord.ownedPawns;
        for (int i = 0; i < pawns.Count; i++)
        {
            Pawn pawn = pawns[i];
            if (pawn?.inventory?.innerContainer != null && pawn.inventory.innerContainer.Count > 0)
            {
                IntVec3 pos = pawn.Spawned ? pawn.Position : dropSpot;
                pawn.inventory.DropAllNearPawn(pos, forbid: false, unforbid: true);
                droppedAny = true;
            }
        }

        if (droppedAny && Map != null)
        {
            Messages.Message(
                VigilanceLoc.Tr(
                    "PV_Expedition_TribalBearersUnloaded",
                    "Tribal supply bearers have unloaded your cached stores and are departing."),
                new TargetInfo(dropSpot, Map),
                MessageTypeDefOf.PositiveEvent,
                historical: false);
        }
    }

    public override void Notify_PawnLost(Pawn p, PawnLostCondition condition)
    {
        base.Notify_PawnLost(p, condition);
        if (!hasDelivered && p?.inventory?.innerContainer != null && p.inventory.innerContainer.Count > 0 && Map != null)
        {
            p.inventory.DropAllNearPawn(dropSpot, forbid: false, unforbid: true);
        }
        TribalSupplyDeliveryUtility.UnregisterBearer(p);
    }

    public override void Cleanup()
    {
        base.Cleanup();
        if (lord?.ownedPawns != null)
        {
            for (int i = 0; i < lord.ownedPawns.Count; i++)
            {
                TribalSupplyDeliveryUtility.UnregisterBearer(lord.ownedPawns[i]);
            }
        }
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref dropSpot, "dropSpot", IntVec3.Invalid);
        Scribe_Values.Look(ref hasDelivered, "hasDelivered", false);

        if (Scribe.mode == LoadSaveMode.PostLoadInit && lord?.ownedPawns != null)
        {
            for (int i = 0; i < lord.ownedPawns.Count; i++)
            {
                TribalSupplyDeliveryUtility.RegisterBearer(lord.ownedPawns[i]);
            }
        }
    }
}

/// <summary>
/// O(1) fast-bail Harmony guards making active tribal supply bearers untargetable,
/// unattackable, ignored by hostile AI/turrets, and unkillable until they leave the map.
/// </summary>
public static class TribalSupplyBearerProtection_Patch
{
    [HarmonyPatch(typeof(TargetingParameters), nameof(TargetingParameters.CanTarget))]
    public static class TargetingParameters_CanTarget_Patch
    {
        [HarmonyPostfix]
        public static void Postfix(TargetInfo targ, ref bool __result)
        {
            if (__result &&
                TribalSupplyDeliveryUtility.HasActiveBearers &&
                targ.Thing is Pawn pawn &&
                TribalSupplyDeliveryUtility.IsProtectedSupplyBearer(pawn))
            {
                __result = false;
            }
        }
    }

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.ThreatDisabled))]
    public static class Pawn_ThreatDisabled_Patch
    {
        [HarmonyPostfix]
        public static void Postfix(Pawn? __instance, ref bool __result)
        {
            if (!__result &&
                TribalSupplyDeliveryUtility.HasActiveBearers &&
                TribalSupplyDeliveryUtility.IsProtectedSupplyBearer(__instance))
            {
                __result = true;
            }
        }
    }

    [HarmonyPatch(typeof(Thing), nameof(Thing.PreApplyDamage))]
    public static class Thing_PreApplyDamage_Patch
    {
        [HarmonyPrefix]
        public static bool Prefix(Thing? __instance, ref bool absorbed)
        {
            if (TribalSupplyDeliveryUtility.HasActiveBearers &&
                __instance is Pawn pawn &&
                TribalSupplyDeliveryUtility.IsProtectedSupplyBearer(pawn))
            {
                absorbed = true;
                return false;
            }

            return true;
        }
    }

    [HarmonyPatch(typeof(Pawn), nameof(Pawn.Kill))]
    public static class Pawn_Kill_Patch
    {
        [HarmonyPrefix]
        public static bool Prefix(Pawn? __instance)
        {
            if (TribalSupplyDeliveryUtility.HasActiveBearers &&
                TribalSupplyDeliveryUtility.IsProtectedSupplyBearer(__instance))
            {
                return false;
            }

            return true;
        }
    }
}
