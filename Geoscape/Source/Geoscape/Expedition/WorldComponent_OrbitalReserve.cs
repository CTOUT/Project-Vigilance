using System;
using System.Collections.Generic;
using ProjectVigilance.Geoscape.Patches;
using ProjectVigilance.Geoscape.Rules;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace ProjectVigilance.Geoscape.Expedition;

/// <summary>
/// WorldComponent storing staged orbital/cached landing cargo during the Planetary Expedition Phase
/// until the player stakes a permanent colony claim.
/// </summary>
public sealed class WorldComponent_OrbitalReserve : WorldComponent, IThingHolder
{
    public static event Action<int, int, ExpeditionTheme>? OnExpeditionLanded;
    public static event Action<int, ExpeditionTheme>? OnColonyClaimed;
    public static event Action<int, int, ExpeditionTheme>? OnReserveDelivered;

    private ThingOwner<Thing> reserve;
    private int provisionalTileId = -1;
    private bool expeditionActive;
    private ExpeditionTheme theme = ExpeditionTheme.Spacer;
    private int beaconCooldownUntilTick = -1;

    public WorldComponent_OrbitalReserve(RimWorld.Planet.World world) : base(world)
    {
        reserve = new ThingOwner<Thing>(this);
    }

    public static WorldComponent_OrbitalReserve? Instance => Find.World?.GetComponent<WorldComponent_OrbitalReserve>();

    public bool IsExpeditionActive => expeditionActive;
    public bool HasReserveItems => reserve != null && reserve.Count > 0;
    public int ReserveItemCount => reserve?.Count ?? 0;
    public int ProvisionalTileId => provisionalTileId;
    public ExpeditionTheme Theme => theme;
    public string ClaimItemDefName => ExpeditionEligibility.GetClaimItemDefName(theme);

    public bool IsProvisionalSettlement(Settlement? settlement) =>
        expeditionActive &&
        settlement != null &&
        settlement.Tile.Valid &&
        settlement.Tile.tileId == provisionalTileId;

    public void BeginExpedition(int landingTileId, ExpeditionTheme activeTheme, IEnumerable<Thing> reserveThings)
    {
        reserve ??= new ThingOwner<Thing>(this);
        reserve.ClearAndDestroyContents();

        provisionalTileId = landingTileId;
        theme = activeTheme;
        expeditionActive = true;
        beaconCooldownUntilTick = -1;

        if (reserveThings != null)
        {
            foreach (Thing thing in reserveThings)
            {
                if (thing != null && !thing.Destroyed)
                {
                    reserve.TryAddOrTransfer(thing, canMergeWithExistingStacks: false);
                }
            }
        }

        OnExpeditionLanded?.Invoke(provisionalTileId, reserve.Count, theme);
    }

    public int AddReserveThings(IEnumerable<Thing> reserveThings)
    {
        if (!expeditionActive || reserveThings == null)
        {
            return 0;
        }

        reserve ??= new ThingOwner<Thing>(this);
        int added = 0;
        foreach (Thing thing in reserveThings)
        {
            if (thing != null && !thing.Destroyed && reserve.TryAddOrTransfer(thing, canMergeWithExistingStacks: false))
            {
                added++;
            }
        }

        return added;
    }

    public bool AnyClaimItemExists()
    {
        List<Map>? maps = Find.Maps;
        if (maps != null)
        {
            for (int i = 0; i < maps.Count; i++)
            {
                if (TryFindClaimItemOnMap(maps[i], out _))
                {
                    return true;
                }
            }
        }

        List<Caravan>? caravans = Find.WorldObjects?.Caravans;
        if (caravans != null)
        {
            for (int i = 0; i < caravans.Count; i++)
            {
                Caravan c = caravans[i];
                if (c != null && c.IsPlayerControlled && TryFindClaimItemInCaravan(c, out _))
                {
                    return true;
                }
            }
        }

        return false;
    }

    public bool TryFindClaimItemInCaravan(Caravan? caravan, out Thing? claimItem)
    {
        claimItem = null;
        if (caravan == null)
        {
            return false;
        }

        string targetDef = ClaimItemDefName;
        List<Thing> allThings = CaravanInventoryUtility.AllInventoryItems(caravan);
        for (int i = 0; i < allThings.Count; i++)
        {
            Thing thing = allThings[i];
            if (thing != null && !thing.Destroyed && string.Equals(thing.def?.defName, targetDef, StringComparison.OrdinalIgnoreCase))
            {
                claimItem = thing;
                return true;
            }
        }

        return false;
    }

    public bool TryFindClaimItemOnMap(Map? map, out Thing? claimItem)
    {
        claimItem = null;
        if (map == null)
        {
            return false;
        }

        string targetDef = ClaimItemDefName;
        ThingDef? def = DefDatabase<ThingDef>.GetNamedSilentFail(targetDef);
        if (def != null && map.listerThings != null)
        {
            List<Thing> spawned = map.listerThings.ThingsOfDef(def);
            for (int i = 0; i < spawned.Count; i++)
            {
                if (spawned[i] != null && !spawned[i].Destroyed)
                {
                    claimItem = spawned[i];
                    return true;
                }
            }
        }

        if (map.mapPawns?.FreeColonistsSpawned != null)
        {
            List<Pawn> colonists = map.mapPawns.FreeColonistsSpawned;
            for (int i = 0; i < colonists.Count; i++)
            {
                if (TryFindClaimItemInPawnInventory(colonists[i], out claimItem))
                {
                    return true;
                }
            }
        }

        return false;
    }

    public bool TryFindClaimItemInPawnInventory(Pawn? pawn, out Thing? claimItem)
    {
        claimItem = null;
        ThingOwner<Thing>? inv = pawn?.inventory?.innerContainer;
        if (inv == null || inv.Count == 0)
        {
            return false;
        }

        string targetDef = ClaimItemDefName;
        for (int i = 0; i < inv.Count; i++)
        {
            Thing thing = inv[i];
            if (thing != null && !thing.Destroyed && string.Equals(thing.def?.defName, targetDef, StringComparison.OrdinalIgnoreCase))
            {
                claimItem = thing;
                return true;
            }
        }

        return false;
    }

    public bool CanRequestReplacementBeacon(int currentTick, out int ticksRemaining)
    {
        if (beaconCooldownUntilTick < 0 || currentTick >= beaconCooldownUntilTick)
        {
            ticksRemaining = 0;
            return true;
        }

        ticksRemaining = beaconCooldownUntilTick - currentTick;
        return false;
    }

    public Thing? CreateReplacementBeacon(int currentTick, int cooldownDays)
    {
        if (!CanRequestReplacementBeacon(currentTick, out _))
        {
            return null;
        }

        ThingDef? def = DefDatabase<ThingDef>.GetNamedSilentFail(ClaimItemDefName);
        if (def == null)
        {
            return null;
        }

        int clampedDays = Math.Clamp(cooldownDays, 1, 10);
        beaconCooldownUntilTick = currentTick + clampedDays * GenDate.TicksPerDay;
        return ThingMaker.MakeThing(def);
    }

    public int DeliverReserveToMap(Map map, IntVec3 dropSpot) =>
        DeliverReserveToMap(map, dropSpot, out _);

    internal int DeliverReserveToMap(Map map, IntVec3 dropSpot, out LookTargets? focusTarget)
    {
        focusTarget = null;
        if (map == null)
        {
            return 0;
        }

        int claimedTileId = map.Tile.Valid ? map.Tile.tileId : -1;
        int deliveredCount = 0;
        List<Thing> payload = new();

        if (reserve != null && reserve.Count > 0)
        {
            for (int i = reserve.Count - 1; i >= 0; i--)
            {
                Thing thing = reserve[i];
                if (thing != null && !thing.Destroyed)
                {
                    reserve.Remove(thing);
                    payload.Add(thing);
                }
            }
        }

        if (payload.Count > 0)
        {
            IntVec3 anchor = dropSpot.IsValid && dropSpot.InBounds(map) ? dropSpot : map.Center;
            IntVec3 targetCell = ResolveSafeDropSpot(map, anchor);
            if (theme == ExpeditionTheme.Tribal)
            {
                deliveredCount = TribalSupplyDeliveryUtility.DispatchPackAnimalDelivery(map, targetCell, payload, out Pawn? leadBearer);
                focusTarget = leadBearer != null ? new LookTargets(leadBearer) : new LookTargets(targetCell, map);
            }
            else
            {
                DropPodUtility.DropThingsNear(
                    targetCell,
                    map,
                    payload,
                    openDelay: 110,
                    canInstaDropDuringInit: false,
                    leaveSlag: false,
                    canRoofPunch: false,
                    forbid: false,
                    allowFogged: false,
                    faction: Faction.OfPlayerSilentFail);
                deliveredCount = payload.Count;
                focusTarget = new LookTargets(targetCell, map);
            }
        }

        int previousProvisionalTile = provisionalTileId;
        expeditionActive = false;
        provisionalTileId = -1;

        OnColonyClaimed?.Invoke(claimedTileId, theme);
        if (deliveredCount > 0)
        {
            OnReserveDelivered?.Invoke(claimedTileId, deliveredCount, theme);
        }

        if (previousProvisionalTile >= 0 && previousProvisionalTile != claimedTileId)
        {
            TryAbandonEmptyProvisionalCamp(previousProvisionalTile);
        }

        return deliveredCount;
    }

    private static IntVec3 ResolveSafeDropSpot(Map map, IntVec3 anchor)
    {
        if (CellFinder.TryFindRandomCellNear(
                anchor,
                map,
                18,
                cell => IsSafeOutdoorDropCell(cell, map, minPawnClearanceSq: 16),
                out IntVec3 clearOutdoor))
        {
            return clearOutdoor;
        }

        if (DropCellFinder.TryFindDropSpotNear(
                anchor,
                map,
                out IntVec3 safeNear,
                allowFogged: false,
                canRoofPunch: false,
                allowIndoors: false))
        {
            return safeNear;
        }

        IntVec3 tradeSpot = DropCellFinder.TradeDropSpot(map);
        return tradeSpot.IsValid ? tradeSpot : anchor;
    }

    private static bool IsSafeOutdoorDropCell(IntVec3 cell, Map map, int minPawnClearanceSq)
    {
        if (!cell.InBounds(map) || cell.Fogged(map) || cell.Roofed(map) || !cell.Standable(map))
        {
            return false;
        }

        if (cell.GetFirstBuilding(map) != null)
        {
            return false;
        }

        if (!DropCellFinder.IsGoodDropSpot(cell, map, allowFogged: false, canRoofPunch: false, allowIndoors: false))
        {
            return false;
        }

        IReadOnlyList<Pawn>? pawns = map.mapPawns?.AllPawnsSpawned;
        if (pawns != null)
        {
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn pawn = pawns[i];
                if (pawn != null && !pawn.Dead && pawn.Faction == Faction.OfPlayerSilentFail &&
                    pawn.Position.DistanceToSquared(cell) < minPawnClearanceSq)
                {
                    return false;
                }
            }
        }

        return true;
    }

    private static void TryAbandonEmptyProvisionalCamp(int tileId)
    {
        if (Find.WorldObjects?.Settlements == null)
        {
            return;
        }

        List<Settlement> settlements = Find.WorldObjects.Settlements;
        for (int i = settlements.Count - 1; i >= 0; i--)
        {
            Settlement s = settlements[i];
            if (s == null || s.Destroyed || s.Faction != Faction.OfPlayerSilentFail)
            {
                continue;
            }

            if (!s.Tile.Valid || s.Tile.tileId != tileId)
            {
                continue;
            }

            if (s.HasMap && s.Map?.mapPawns?.FreeColonistsSpawnedCount > 0)
            {
                return;
            }

            // Leave a timed AbandonedSettlement remnant (30-day default cooldown) so the
            // Landing Site cannot be immediately re-farmed after staking a claim elsewhere.
            s.Abandon(wasGravshipLaunch: false);
            return;
        }
    }

    public IThingHolder? ParentHolder => null;

    public void GetChildHolders(List<IThingHolder> outChildren)
    {
        ThingOwnerUtility.AppendThingHoldersFromThings(outChildren, GetDirectlyHeldThings());
    }

    public ThingOwner GetDirectlyHeldThings()
    {
        reserve ??= new ThingOwner<Thing>(this);
        return reserve;
    }

    public override void FinalizeInit(bool fromLoad)
    {
        base.FinalizeInit(fromLoad);

        // Defensive cleanup: Clear stale tribal pack bearer IDs that may have survived save/load cycles.
        // Active bearers are transient within a single delivery event and should never persist across sessions.
        TribalSupplyDeliveryUtility.ResetStaticState();
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Deep.Look(ref reserve, "reserve", this);
        reserve ??= new ThingOwner<Thing>(this);
        Scribe_Values.Look(ref provisionalTileId, "provisionalTileId", -1);
        Scribe_Values.Look(ref expeditionActive, "expeditionActive", false);
        Scribe_Values.Look(ref theme, "theme", ExpeditionTheme.Spacer);
        Scribe_Values.Look(ref beaconCooldownUntilTick, "beaconCooldownUntilTick", -1);
    }
}
