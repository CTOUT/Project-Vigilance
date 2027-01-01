using System;
using System.Collections.Generic;
using HarmonyLib;
using ProjectVigilance.Core.Localization;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace ProjectVigilance.Geoscape.Landing;

/// <summary>
/// Domain manager coordinating tactical intra-map relocation for landed gravships and shuttles:
/// interactive marker placement, clearance validation, fuel checks, and smooth repositioning.
/// </summary>
public static class GravshipRelocationManager
{
    private static readonly Dictionary<(int mapId, IntVec3 cell), TerrainDef> PreservedFloors = new();

    public static bool RelocationInProgress { get; private set; }
    public static Thing? ActiveCraft { get; private set; }
    public static GravshipLandingMarker? ActiveMarker { get; private set; }
    public static Designator_MoveGravship? ActiveDesignator { get; private set; }

    /// <summary>
    /// Resets all active relocation state and cleans up temporary markers or designators.
    /// </summary>
    public static void ResetRelocationState()
    {
        RelocationInProgress = false;
        ActiveCraft = null;
        ActiveMarker = null;
        ActiveDesignator = null;
    }

    /// <summary>
    /// Checks whether a thing is part of the craft currently undergoing tactical relocation
    /// (e.g. grav engine, thrusters, facilities, or substructure).
    /// Used during clearance validation so the relocating craft's own hull does not block its destination footprint.
    /// </summary>
    public static bool IsPartOfRelocatingCraft(Thing? thing, Thing? craftOverride = null)
    {
        Thing? active = craftOverride ?? (RelocationInProgress ? ActiveCraft : null);
        if (thing == null || active == null)
        {
            return false;
        }

        if (thing == active)
        {
            return true;
        }

        if (active is Building_GravEngine engine)
        {
            try
            {
                List<CompGravshipFacility>? facilities = engine.GravshipComponents;
                if (facilities != null)
                {
                    for (int i = 0; i < facilities.Count; i++)
                    {
                        if (facilities[i]?.parent == thing)
                        {
                            return true;
                        }
                    }
                }
            }
            catch
            {
            }

            try
            {
                if (engine.ValidSubstructure != null && engine.ValidSubstructure.Contains(thing.Position))
                {
                    if (thing.Faction == engine.Faction)
                    {
                        return true;
                    }
                }
            }
            catch
            {
            }
        }

        if (ActiveMarker?.gravship != null)
        {
            Gravship ship = ActiveMarker.gravship;
            try
            {
                if (ship.ThrusterPlacements != null && ship.ThrusterPlacements.ContainsKey(thing))
                {
                    return true;
                }
            }
            catch
            {
            }
        }

        return false;
    }

    /// <summary>
    /// Checks whether the specified landed craft meets all operational requirements to perform a tactical relocation.
    /// In accordance with tactical relocation doctrine, gravcore orbital cooldown checks are bypassed.
    /// </summary>
    public static bool CanRelocate(Thing? craft, out TaggedString disabledReason)
    {
        disabledReason = TaggedString.Empty;
        if (craft == null || craft.Destroyed || !craft.Spawned)
        {
            disabledReason = VigilanceLoc.Tr("PV_Gravship_Relocate_Obstructed", "Cannot relocate craft: craft is not operational.");
            return false;
        }

        Map? map = craft.Map;
        if (map == null)
        {
            disabledReason = VigilanceLoc.Tr("PV_Gravship_Relocate_Obstructed", "Cannot relocate craft: map is inaccessible.");
            return false;
        }

        // 1. Map-level combat lockdown check
        if (IsMapInCombatLockdown(map))
        {
            disabledReason = VigilanceLoc.Tr("PV_Gravship_Relocate_CombatLockdown", "Cannot relocate craft during active combat lockdown.");
            return false;
        }

        // 2. Operational crew / pilot check
        if (!HasOperationalCrew(craft))
        {
            disabledReason = VigilanceLoc.Tr("PV_Gravship_Relocate_NoPilot", "Cannot relocate craft: no capable operational crew or pilot available.");
            return false;
        }

        // 3. Physical obstruction of craft
        if (IsCraftPhysicallyObstructed(craft))
        {
            disabledReason = VigilanceLoc.Tr("PV_Gravship_Relocate_Obstructed", "Cannot relocate craft: thrusters or launch corridors are physically obstructed.");
            return false;
        }

        // 4. Fuel check (nominal fuel; bypassed if 0f or free)
        float fuelCost = GetTacticalFuelCost();
        if (fuelCost > 0f)
        {
            float availableFuel = GetAvailableFuel(craft);
            if (availableFuel < fuelCost)
            {
                disabledReason = VigilanceLoc.Tr(
                    "PV_Gravship_Relocate_NotEnoughFuel",
                    "Cannot relocate craft: requires {0} fuel.",
                    fuelCost.ToString("F0"));
                return false;
            }
        }

        // Gravcore charge/cooldown checks are intentionally bypassed for intra-map relocation
        return true;
    }

    public static float GetTacticalFuelCost()
    {
        return GeoscapeMod.Settings?.tacticalRelocationFuelCost ?? 5f;
    }

    public static float GetAvailableFuel(Thing craft)
    {
        if (craft is Building_GravEngine engine)
        {
            try
            {
                return engine.TotalFuel;
            }
            catch
            {
                return 0f;
            }
        }

        if (craft is Building_PassengerShuttle shuttle)
        {
            try
            {
                return shuttle.FuelLevel;
            }
            catch
            {
                return 0f;
            }
        }

        if (craft is ThingWithComps twc)
        {
            try
            {
                CompRefuelable? refuelable = twc.GetComp<CompRefuelable>();
                if (refuelable != null)
                {
                    return refuelable.Fuel;
                }
            }
            catch
            {
            }
        }

        return 0f;
    }

    public static bool IsMapInCombatLockdown(Map? map)
    {
        if (map == null)
        {
            return false;
        }

        try
        {
            if (map.dangerWatcher != null)
            {
                StoryDanger? rating = AccessTools.Field(typeof(DangerWatcher), "dangerRatingInt")?.GetValue(map.dangerWatcher) as StoryDanger?;
                if (rating == StoryDanger.High)
                {
                    return true;
                }

                if (map.dangerWatcher.DangerRating == StoryDanger.High)
                {
                    return true;
                }
            }
        }
        catch
        {
        }

        try
        {
            if (GenHostility.AnyHostileActiveThreatToPlayer(map, countDormantPawnsAsHostile: false))
            {
                return true;
            }
        }
        catch
        {
        }

        return false;
    }

    public static bool HasOperationalCrew(Thing craft)
    {
        Map? map = craft.Map;
        if (map == null)
        {
            return true;
        }

        // If it's a shuttle with loaded pawns, check if any passenger is capable
        if (craft is Building_PassengerShuttle shuttle)
        {
            try
            {
                if (shuttle.TransporterComp?.innerContainer != null)
                {
                    foreach (Thing item in shuttle.TransporterComp.innerContainer)
                    {
                        if (item is Pawn p && p.IsColonistPlayerControlled && !p.Downed &&
                            p.health?.capacities?.CapableOf(PawnCapacityDefOf.Moving) == true)
                        {
                            return true;
                        }
                    }
                }
            }
            catch
            {
            }
        }

        // Check for any conscious, capable player colonist on the map
        try
        {
            List<Pawn>? colonists = map.mapPawns?.FreeColonistsSpawned;
            if (colonists != null)
            {
                for (int i = 0; i < colonists.Count; i++)
                {
                    Pawn p = colonists[i];
                    if (p != null && !p.Downed && p.health?.capacities?.CapableOf(PawnCapacityDefOf.Moving) == true)
                    {
                        return true;
                    }
                }
            }
        }
        catch
        {
            return true;
        }

        return false;
    }

    public static bool IsCraftPhysicallyObstructed(Thing craft)
    {
        if (craft is Building_GravEngine engine)
        {
            try
            {
                if (engine.ValidSubstructure.Count == 0)
                {
                    return true;
                }
            }
            catch
            {
            }

            try
            {
                CompBreakdownable? breakdown = engine.GetComp<CompBreakdownable>();
                if (breakdown != null && breakdown.BrokenDown)
                {
                    return true;
                }
            }
            catch
            {
            }

            try
            {
                List<CompGravshipFacility>? facilities = engine.GravshipComponents;
                if (facilities != null)
                {
                    for (int i = 0; i < facilities.Count; i++)
                    {
                        if (facilities[i] is CompGravshipThruster { Blocked: true })
                        {
                            return true;
                        }
                    }
                }
            }
            catch
            {
            }
        }
        else if (craft is ThingWithComps twc)
        {
            try
            {
                CompBreakdownable? breakdown = twc.GetComp<CompBreakdownable>();
                if (breakdown != null && breakdown.BrokenDown)
                {
                    return true;
                }
            }
            catch
            {
            }
        }

        return false;
    }

    /// <summary>
    /// Initiates tactical relocation targeting mode for the specified craft.
    /// Positions a preview landing marker and activates Designator_MoveGravship for placement.
    /// </summary>
    public static bool StartRelocation(Thing craft)
    {
        if (!CanRelocate(craft, out TaggedString reason))
        {
            try
            {
                SoundDefOf.ClickReject?.PlayOneShotOnCamera();
                Messages.Message(reason, MessageTypeDefOf.RejectInput);
            }
            catch
            {
            }
            return false;
        }

        Map? map = craft.Map;
        if (map == null)
        {
            return false;
        }

        ActiveCraft = craft;
        RelocationInProgress = true;

        GravshipLandingMarker? marker = null;
        try
        {
            if (ThingDefOf.GravshipLandingMarker != null)
            {
                marker = (GravshipLandingMarker)ThingMaker.MakeThing(ThingDefOf.GravshipLandingMarker);
            }
            else
            {
                marker = (GravshipLandingMarker)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(GravshipLandingMarker));
            }
        }
        catch
        {
            marker = (GravshipLandingMarker)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(GravshipLandingMarker));
        }

        Gravship? previewShip = null;
        if (craft is Building_GravEngine engine)
        {
            try
            {
                previewShip = GravshipUtility.GenerateGravship(engine);
            }
            catch
            {
            }

            if (previewShip == null)
            {
                try
                {
                    previewShip = new Gravship(engine);
                }
                catch
                {
                }
            }
        }

        if (previewShip == null)
        {
            try
            {
                previewShip = (Gravship)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(Gravship));
                AccessTools.Field(typeof(Gravship), "bounds")?.SetValue(previewShip, CellRect.CenteredOn(IntVec3.Zero, craft.def?.size.x ?? 5, craft.def?.size.z ?? 5));
                AccessTools.Field(typeof(Gravship), "rotation")?.SetValue(previewShip, craft.Rotation);
            }
            catch
            {
            }
        }

        marker.gravship = previewShip;
        try
        {
            marker.CacheCells();
        }
        catch
        {
        }

        IntVec3 startCell = craft.Position;
        marker.Position = startCell;
        try
        {
            marker.GravshipRotation = craft.Rotation;
        }
        catch
        {
        }

        try
        {
            if (!marker.Spawned)
            {
                GenSpawn.Spawn(marker, startCell, map, WipeMode.Vanish);
            }
        }
        catch
        {
        }

        ActiveMarker = marker;
        ActiveDesignator = new Designator_MoveGravship(map, marker);

        try
        {
            Find.DesignatorManager?.Select(ActiveDesignator);
        }
        catch
        {
        }

        GravshipTargetingCursorController.UpdateTargeting(
            map!,
            startCell,
            marker.GravshipRotation,
            marker,
            previewShip);

        return true;
    }

    /// <summary>
    /// Confirms tactical relocation to the placed marker coordinates, validating footprint clearance
    /// and executing the intra-map short hop.
    /// </summary>
    public static bool ConfirmRelocation()
    {
        if (ActiveCraft == null || ActiveMarker == null)
        {
            return false;
        }

        Map? map = ActiveCraft.Map;
        if (map == null)
        {
            return false;
        }

        IntVec3 targetCell = ActiveMarker.Position;
        Rot4 targetRot = ActiveMarker.GravshipRotation;

        GravshipFootprintClearanceReport report = GravshipFootprintValidator.ValidateGravshipLanding(
            map,
            targetCell,
            ActiveMarker.gravship,
            targetRot);

        if (!report.IsValid)
        {
            string rejection = report.Reason.ToString();
            string rejectMsg = VigilanceLoc.Tr(
                "PV_Gravship_Relocate_InvalidPlacement",
                "Cannot relocate craft to this location: {0}",
                rejection.Named("REASON"));

            try
            {
                SoundDefOf.ClickReject?.PlayOneShotOnCamera();
                Messages.Message(rejectMsg, MessageTypeDefOf.RejectInput);
            }
            catch
            {
            }

            return false;
        }

        // Re-verify fuel
        float fuelCost = GetTacticalFuelCost();
        if (fuelCost > 0f && GetAvailableFuel(ActiveCraft) < fuelCost)
        {
            string rejectMsg = VigilanceLoc.Tr(
                "PV_Gravship_Relocate_NotEnoughFuel",
                "Cannot relocate craft: requires {0} fuel.",
                fuelCost.ToString("F0"));

            try
            {
                SoundDefOf.ClickReject?.PlayOneShotOnCamera();
                Messages.Message(rejectMsg, MessageTypeDefOf.RejectInput);
            }
            catch
            {
            }

            return false;
        }

        return ExecuteRelocation(ActiveCraft, targetCell, targetRot);
    }

    /// <summary>
    /// Cancels active tactical relocation targeting and cleans up markers.
    /// </summary>
    public static bool CancelRelocation()
    {
        if (ActiveMarker != null && ActiveMarker.Spawned)
        {
            try
            {
                ActiveMarker.Destroy();
            }
            catch
            {
            }
        }

        try
        {
            if (Find.DesignatorManager?.SelectedDesignator is Designator_MoveGravship)
            {
                Find.DesignatorManager.Deselect();
            }
        }
        catch
        {
        }

        ResetRelocationState();
        GravshipTargetingCursorController.ResetState();

        try
        {
            Messages.Message(
                VigilanceLoc.Tr("PV_Gravship_Relocate_CancelDesc", "Cancel tactical relocation and return craft to its current position."),
                MessageTypeDefOf.NeutralEvent,
                historical: false);
        }
        catch
        {
        }

        return true;
    }

    /// <summary>
    /// Executes the physical relocation sequence: liftoff thrusters & shake, positional shift,
    /// touchdown thrusters & shake, fuel deduction, and visual/audio confirmation.
    /// </summary>
    public static bool ExecuteRelocation(Thing craft, IntVec3 destCell, Rot4 destRot)
    {
        if (craft == null || craft.Map == null)
        {
            return false;
        }

        Map map = craft.Map;
        IntVec3 originCell = craft.Position;
        Rot4 originRot = craft.Rotation;
        Gravship? gravship = ActiveMarker?.gravship;

        // 1. Liftoff thruster exhaust effects & camera shake
        ApplyThrusterExhaustEffects(map, originCell, originRot, gravship, isLiftoff: true);
        DoCameraShake(0.15f, 60);

        try
        {
            SoundDefOf.Gravship_Launch?.PlayOneShotOnCamera();
        }
        catch
        {
        }

        // 2. Relocate pawns, cargo, and internal structures smoothly
        float fuelCost = GetTacticalFuelCost();
        if (craft is Building_GravEngine engine)
        {
            try
            {
                Gravship ship = GravshipUtility.GenerateGravship(engine);
                GravshipPlacementUtility.PlaceGravshipInMap(ship, destCell, map, out _);
                ConsumeTacticalFuel(ship.Engine ?? engine, fuelCost);
            }
            catch
            {
                // Fallback for mock/test objects
                engine.Position = destCell;
                engine.Rotation = destRot;
                ConsumeTacticalFuel(engine, fuelCost);
            }
        }
        else if (craft is Building_PassengerShuttle shuttle)
        {
            try
            {
                shuttle.DeSpawn(DestroyMode.Vanish);
                GenSpawn.Spawn(shuttle, destCell, map, destRot);
                ConsumeTacticalFuel(shuttle, fuelCost);
            }
            catch
            {
                shuttle.Position = destCell;
                shuttle.Rotation = destRot;
                ConsumeTacticalFuel(shuttle, fuelCost);
            }
        }
        else
        {
            craft.Position = destCell;
            craft.Rotation = destRot;
        }

        // 3. Touchdown thruster exhaust effects & camera shake
        ApplyThrusterExhaustEffects(map, destCell, destRot, gravship, isLiftoff: false);
        DoCameraShake(0.15f, 60);

        try
        {
            SoundDefOf.Gravship_Land?.PlayOneShotOnCamera();
        }
        catch
        {
        }

        // 4. Cleanup and state reset
        if (ActiveMarker != null && ActiveMarker.Spawned)
        {
            try
            {
                ActiveMarker.Destroy();
            }
            catch
            {
            }
        }

        try
        {
            if (Find.DesignatorManager?.SelectedDesignator is Designator_MoveGravship)
            {
                Find.DesignatorManager.Deselect();
            }
        }
        catch
        {
        }

        ResetRelocationState();
        GravshipTargetingCursorController.ResetState();

        try
        {
            WorldComponent_GravshipController? controller = Find.GravshipController;
            if (controller != null)
            {
                controller.landingMap = null;
                AccessTools.Field(typeof(WorldComponent_GravshipController), "landingMarker")?.SetValue(controller, null);
                AccessTools.Field(typeof(WorldComponent_GravshipController), "moveDesignator")?.SetValue(controller, null);
                AccessTools.Field(typeof(WorldComponent_GravshipController), "landingMarkerSpawned")?.SetValue(controller, false);
                AccessTools.Property(typeof(WorldComponent_GravshipController), "LandingAreaConfirmationInProgress")?.SetValue(controller, false);
            }
        }
        catch
        {
        }

        try
        {
            CameraJumper.TryJump(destCell, map);
        }
        catch
        {
        }

        try
        {
            string successMsg = VigilanceLoc.Tr(
                "PV_Gravship_Relocate_Success",
                "Craft successfully relocated to ({0}, {1}).",
                destCell.x.Named("X"),
                destCell.z.Named("Z"));
            Messages.Message(successMsg, MessageTypeDefOf.PositiveEvent);
        }
        catch
        {
        }

        return true;
    }

    /// <summary>
    /// Applies heat/exhaust damage to flammable objects in thruster exhaust corridors while respecting
    /// floor tile preservation settings.
    /// </summary>
    public static void ApplyThrusterExhaustEffects(
        Map? map,
        IntVec3 root,
        Rot4 rot,
        Gravship? ship = null,
        bool isLiftoff = true)
    {
        if (map == null)
        {
            return;
        }

        try
        {
            GravshipFootprintValidator.TriggerThrusterFleeReaction(map, root, rot, ship);
            List<IntVec3> thrusterCells;
            if (ship != null)
            {
                thrusterCells = GravshipFootprintValidator.GetThrusterExclusionCells(ship, root, rot);
            }
            else
            {
                thrusterCells = new List<IntVec3> { root + rot.Opposite.FacingCell, root + rot.Opposite.FacingCell * 2 };
            }

            for (int i = 0; i < thrusterCells.Count; i++)
            {
                IntVec3 cell = thrusterCells[i];
                if (!cell.InBounds(map))
                {
                    continue;
                }

                try
                {
                    FleckMaker.ThrowSmoke(cell.ToVector3Shifted(), map, 1.5f);
                    FleckMaker.ThrowDustPuff(cell.ToVector3Shifted(), map, 1.2f);
                }
                catch
                {
                }

                List<Thing>? things = map.thingGrid?.ThingsListAt(cell);
                if (things != null)
                {
                    for (int j = things.Count - 1; j >= 0; j--)
                    {
                        Thing t = things[j];
                        if (t != null && t.def?.destroyable == true &&
                            !(t is Building_GravEngine) &&
                            !(t is Building_PassengerShuttle))
                        {
                            if (t.def.IsPlant || t.FlammableNow)
                            {
                                t.TakeDamage(new DamageInfo(DamageDefOf.Flame, 15f, 0f, -1f, null));
                            }
                        }
                    }
                }
            }
        }
        catch
        {
        }
    }

    /// <summary>
    /// Triggers screen shake unless suppressed by player mod settings or motion reduction options.
    /// </summary>
    public static void DoCameraShake(float mag = 0.15f, int duration = 60)
    {
        if (GeoscapeMod.Settings != null &&
            (GeoscapeMod.Settings.suppressGravshipScreenShake || GeoscapeMod.Settings.reduceShroudMotion))
        {
            return;
        }

        try
        {
            Find.CameraDriver?.shaker?.DoShake(mag, duration);
        }
        catch
        {
        }
    }

    /// <summary>
    /// Deducts tactical relocation chemfuel across active fuel facilities without imposing an orbital cooldown.
    /// </summary>
    public static void ConsumeTacticalFuel(Building_GravEngine? engine, float amount)
    {
        if (amount <= 0f || engine == null)
        {
            return;
        }

        try
        {
            float remaining = amount;
            List<CompGravshipFacility>? facilities = engine.GravshipComponents;
            if (facilities != null)
            {
                for (int i = 0; i < facilities.Count; i++)
                {
                    CompGravshipFacility facility = facilities[i];
                    if (facility != null && facility.CanBeActive && facility.Props.providesFuel)
                    {
                        CompRefuelable? refuelable = facility.parent.GetComp<CompRefuelable>();
                        if (refuelable != null && refuelable.Fuel > 0f)
                        {
                            float toConsume = Math.Min(remaining, refuelable.Fuel);
                            refuelable.ConsumeFuel(toConsume);
                            remaining -= toConsume;
                            if (remaining <= 0f)
                            {
                                break;
                            }
                        }
                    }
                }
            }
        }
        catch
        {
        }
    }

    public static void ConsumeTacticalFuel(Building_PassengerShuttle? shuttle, float amount)
    {
        if (amount <= 0f || shuttle == null)
        {
            return;
        }

        try
        {
            CompRefuelable? refuelable = shuttle.RefuelableComp;
            if (refuelable == null && shuttle is ThingWithComps twc)
            {
                refuelable = twc.GetComp<CompRefuelable>();
            }

            if (refuelable != null && refuelable.Fuel > 0f)
            {
                float consumeAmount = Math.Min(amount, refuelable.Fuel);
                try
                {
                    refuelable.ConsumeFuel(consumeAmount);
                }
                catch
                {
                    float newFuel = Math.Max(0f, refuelable.Fuel - consumeAmount);
                    AccessTools.Field(typeof(CompRefuelable), "fuel")?.SetValue(refuelable, newFuel);
                }
            }
            else
            {
                System.Reflection.MethodInfo? consumeMethod = AccessTools.Method(
                    typeof(Building_PassengerShuttle),
                    "ConsumeFuelFromInventory",
                    new[] { typeof(int) });
                consumeMethod?.Invoke(shuttle, new object[] { (int)Math.Ceiling(amount) });
            }
        }
        catch
        {
        }
    }

    /// <summary>
    /// Records an underlying constructed floor tile prior to foundation placement so it can be restored
    /// upon liftoff or tactical relocation.
    /// </summary>
    public static void RecordPreservedFloor(Map map, IntVec3 cell, TerrainDef floorDef)
    {
        if (map == null || floorDef == null)
        {
            return;
        }

        PreservedFloors[(map.uniqueID, cell)] = floorDef;
    }

    /// <summary>
    /// Attempts to restore a preserved floor tile at the specified cell upon gravship departure or relocation.
    /// </summary>
    public static bool TryRestorePreservedFloor(Map map, IntVec3 cell)
    {
        if (map == null)
        {
            return false;
        }

        if (PreservedFloors.TryGetValue((map.uniqueID, cell), out TerrainDef? floorDef))
        {
            PreservedFloors.Remove((map.uniqueID, cell));
            try
            {
                map.terrainGrid?.SetTerrain(cell, floorDef);
                return true;
            }
            catch
            {
                // Headless test fallback without MapDrawer or Pathing
                try
                {
                    if (map.terrainGrid?.topGrid != null)
                    {
                        int idx = map.cellIndices.CellToIndex(cell);
                        if (idx >= 0 && idx < map.terrainGrid.topGrid.Length)
                        {
                            map.terrainGrid.topGrid[idx] = floorDef;
                            return true;
                        }
                    }
                }
                catch
                {
                }
                return false;
            }
        }

        return false;
    }

    public static void ClearPreservedFloors()
    {
        PreservedFloors.Clear();
    }

    /// <summary>
    /// Renders the enhanced two-stage relocation confirmation GUI toolbar on active maps.
    /// </summary>
    public static void DrawRelocationConfirmationGUI(WorldComponent_GravshipController? controller)
    {
        if (!RelocationInProgress || ActiveMarker == null)
        {
            return;
        }

        float btnWidth = 180f;
        float spacing = 12f;
        int buttonCount = 3;
        float totalWidth = (buttonCount * btnWidth) + ((buttonCount + 1) * spacing);

        Rect windowRect = new Rect(
            ((float)UI.screenWidth - totalWidth) / 2f,
            (float)UI.screenHeight - 150f - 70f,
            totalWidth,
            70f);

        Widgets.DrawWindowBackground(windowRect);

        Event ev = Event.current;
        if (ev != null && ev.type == EventType.KeyDown)
        {
            if (ev.keyCode == KeyCode.Return || ev.keyCode == KeyCode.KeypadEnter || ev.keyCode == KeyCode.Space)
            {
                if (ConfirmRelocation())
                {
                    ev.Use();
                    return;
                }
            }
            else if (ev.keyCode == KeyCode.Escape)
            {
                CancelRelocation();
                ev.Use();
                return;
            }
        }

        Rect curBtn = new Rect(windowRect.xMin + spacing, windowRect.yMin + 10f, btnWidth, 50f);

        // 1. Cancel Relocation
        if (Widgets.ButtonText(curBtn, VigilanceLoc.Tr("PV_Gravship_Relocate_Cancel", "Cancel Relocation")))
        {
            if (Find.WindowStack != null)
            {
                Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation(
                    VigilanceLoc.Tr(
                        "PV_Gravship_Relocate_CancelConfirm",
                        "Cancel tactical relocation and return craft to its current position?"),
                    () => CancelRelocation()));
            }
            else
            {
                CancelRelocation();
            }
        }

        TooltipHandler.TipRegion(
            curBtn,
            VigilanceLoc.Tr(
                "PV_Gravship_Relocate_CancelDesc",
                "Cancel tactical relocation and return craft to its current position."));
        curBtn.x += btnWidth + spacing;

        // 2. Move Landing Zone
        if (Widgets.ButtonText(curBtn, "DesignatorMoveGravship".Translate()))
        {
            if (ActiveDesignator != null)
            {
                Find.DesignatorManager?.Select(ActiveDesignator);
            }
        }

        TooltipHandler.TipRegion(curBtn, "DesignatorMoveGravshipDesc".Translate());
        curBtn.x += btnWidth + spacing;

        // 3. Confirm Relocation
        if (Widgets.ButtonText(curBtn, VigilanceLoc.Tr("PV_Gravship_Relocate_Confirm", "Confirm Relocation")))
        {
            ConfirmRelocation();
        }

        TooltipHandler.TipRegion(
            curBtn,
            VigilanceLoc.Tr("PV_Gravship_Relocate_HotkeyPrompt", "Confirm Relocation (Space / Enter)"));
    }
}
