using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace ProjectVigilance.Geoscape.Sensory;

public class CompProperties_Watchtower : CompProperties
{
    public int mannedBonusRings = 2;
    public int shiftTicks = 5000;
    public int patrolPauseTicksMin = 180; // ~3 seconds
    public int patrolPauseTicksMax = 360; // ~6 seconds

    public CompProperties_Watchtower()
    {
        compClass = typeof(CompWatchtower);
    }
}

public readonly struct WatchtowerVantagePoint
{
    public readonly IntVec3 Cell;
    public readonly Rot4 Facing;
    public readonly string Name;

    public WatchtowerVantagePoint(IntVec3 cell, Rot4 facing, string name)
    {
        Cell = cell;
        Facing = facing;
        Name = name;
    }
}

/// <summary>
/// Allows pawns to man the Lookout Watchtower via right-click (drafted or undrafted),
/// physically moving to the elevated platform to scan the horizon and engage approaching threats.
/// When manned, grants an active optical detection range bonus on the planetary Geoscape.
/// </summary>
public class CompWatchtower : ThingComp
{
    private Pawn? currentManningPawn;
    private int lastMannedTick = -1;

    public CompProperties_Watchtower Props => (CompProperties_Watchtower)props;

    public bool IsManned =>
        currentManningPawn != null &&
        !currentManningPawn.Dead &&
        currentManningPawn.Spawned &&
        (Find.TickManager.TicksGame - lastMannedTick <= 45);

    public Pawn? ManningPawn => IsManned ? currentManningPawn : null;

    public void Notify_MannedTick(Pawn pawn)
    {
        currentManningPawn = pawn;
        lastMannedTick = Find.TickManager.TicksGame;
    }

    public void Notify_LeftTower(Pawn pawn)
    {
        if (currentManningPawn == pawn)
        {
            currentManningPawn = null;
            lastMannedTick = -1;
        }
    }

    public IntVec3 PlatformCell
    {
        get
        {
            if (parent == null || !parent.Spawned)
            {
                return IntVec3.Invalid;
            }

            CellRect rect = parent.OccupiedRect();
            // In a 5x7 footprint, center is rect.CenterCell.x, platform is near the upper-middle (maxZ - 2)
            int targetZ = Math.Max(rect.minZ, rect.maxZ - 2);
            return new IntVec3(rect.CenterCell.x, parent.Position.y, targetZ);
        }
    }

    /// <summary>
    /// Returns 4 distinct vantage points around the watchtower's elevated platform:
    /// South (front lookout), West (left flank), East (right flank), and North (rear).
    /// </summary>
    public List<WatchtowerVantagePoint> GetPlatformVantagePoints()
    {
        var points = new List<WatchtowerVantagePoint>(4);
        if (parent == null || !parent.Spawned)
        {
            return points;
        }

        CellRect rect = parent.OccupiedRect();
        int cx = rect.CenterCell.x;
        int py = parent.Position.y;
        int baseZ = Math.Max(rect.minZ, rect.maxZ - 2);

        // 1. South (front edge overlooking approaches)
        points.Add(new WatchtowerVantagePoint(new IntVec3(cx, py, baseZ), Rot4.South, "South Lookout"));

        // 2. West (left observation railing)
        int westX = Math.Max(rect.minX + 1, cx - 1);
        points.Add(new WatchtowerVantagePoint(new IntVec3(westX, py, baseZ), Rot4.West, "West Lookout"));

        // 3. East (right observation railing)
        int eastX = Math.Min(rect.maxX - 1, cx + 1);
        points.Add(new WatchtowerVantagePoint(new IntVec3(eastX, py, baseZ), Rot4.East, "East Lookout"));

        // 4. North (rear platform overlooking settlement interior)
        int northZ = Math.Min(rect.maxZ - 1, baseZ + 1);
        points.Add(new WatchtowerVantagePoint(new IntVec3(cx, py, northZ), Rot4.North, "North Lookout"));

        return points;
    }

    public override IEnumerable<FloatMenuOption> CompFloatMenuOptions(Pawn selPawn)
    {
        if (selPawn == null || !selPawn.Spawned || selPawn.Dead || parent == null || !parent.Spawned)
        {
            yield break;
        }

        string buildingLabel = parent.LabelCap;

        // Check reachability
        if (!selPawn.CanReach(parent, PathEndMode.InteractionCell, Danger.Deadly))
        {
            yield return new FloatMenuOption($"Cannot man {buildingLabel}: Unreachable", null);
            yield break;
        }

        // Check if incapable of violence (can still watch, but warn if violent job)
        if (selPawn.WorkTagIsDisabled(WorkTags.Violent) && selPawn.Drafted)
        {
            yield return new FloatMenuOption($"Cannot man {buildingLabel}: Incapable of violence", null);
            yield break;
        }

        // Check if already manned by someone else
        if (IsManned && ManningPawn != null && ManningPawn != selPawn)
        {
            yield return new FloatMenuOption($"Cannot man {buildingLabel}: Occupied by {ManningPawn.LabelShort}", null);
            yield break;
        }

        // Action when ordered
        string optionText = selPawn.Drafted
            ? $"Man {buildingLabel}"
            : $"Prioritize manning {buildingLabel}";

        Action orderAction = () =>
        {
            JobDef? jobDef = DefDatabase<JobDef>.GetNamedSilentFail("Geoscape_ManWatchtower");
            if (jobDef == null)
            {
                Messages.Message("Geoscape_ManWatchtower JobDef not found.", MessageTypeDefOf.RejectInput, false);
                return;
            }

            Job job = JobMaker.MakeJob(jobDef, parent);
            selPawn.jobs?.TryTakeOrderedJob(job, JobTag.Misc);
        };

        yield return FloatMenuUtility.DecoratePrioritizedTask(
            new FloatMenuOption(optionText, orderAction, MenuOptionPriority.Default),
            selPawn,
            parent);
    }

    public override string CompInspectStringExtra()
    {
        if (IsManned && ManningPawn != null)
        {
            return $"Sentry: {ManningPawn.LabelShort} (+{Props.mannedBonusRings} optical detection rings)";
        }

        return "Sentry: Unmanned (order a colonist to man for +2 detection rings)";
    }

    public override void PostExposeData()
    {
        base.PostExposeData();
        Scribe_References.Look(ref currentManningPawn, "currentManningPawn");
        Scribe_Values.Look(ref lastMannedTick, "lastMannedTick", -1);
    }
}
