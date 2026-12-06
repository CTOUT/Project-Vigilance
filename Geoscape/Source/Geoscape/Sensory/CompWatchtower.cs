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

    public CompProperties_Watchtower()
    {
        compClass = typeof(CompWatchtower);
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
