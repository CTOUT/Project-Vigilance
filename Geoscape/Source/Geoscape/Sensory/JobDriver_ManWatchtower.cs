using System;
using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace ProjectVigilance.Geoscape.Sensory;

/// <summary>
/// Drives pawn behavior when manning the Lookout Watchtower.
/// Pawn approaches the ladder base (interaction cell), climbs up to the platform,
/// and stands watch scanning the perimeter. When drafted, holds position indefinitely
/// as a sniper / sentry post and engages threats within range.
/// </summary>
public class JobDriver_ManWatchtower : JobDriver
{
    private const TargetIndex TowerIndex = TargetIndex.A;
    private int ticksOnPlatform;

    private Building? Tower => TargetThingA as Building;
    private CompWatchtower? TowerComp => Tower?.TryGetComp<CompWatchtower>();

    public override bool TryMakePreToilReservations(bool errorOnFailed)
    {
        return pawn.Reserve(job.targetA, job, 1, -1, null, errorOnFailed);
    }

    protected override IEnumerable<Toil> MakeNewToils()
    {
        this.FailOnDespawnedNullOrForbidden(TowerIndex);
        this.FailOnBurningImmobile(TowerIndex);

        // Step 1: Walk to the ladder base (Interaction Cell)
        yield return Toils_Goto.GotoThing(TowerIndex, PathEndMode.InteractionCell);

        // Step 2: Climb up from ladder to the elevated platform
        Toil climbToPlatform = ToilMaker.MakeToil("ClimbToPlatform");
        climbToPlatform.initAction = () =>
        {
            if (TowerComp != null)
            {
                IntVec3 targetCell = TowerComp.PlatformCell;
                if (targetCell.IsValid && targetCell.InBounds(pawn.Map))
                {
                    pawn.pather.StartPath(targetCell, PathEndMode.OnCell);
                }
            }
        };
        climbToPlatform.defaultCompleteMode = ToilCompleteMode.PatherArrival;
        yield return climbToPlatform;

        // Step 3: Stand watch on the elevated platform
        Toil sentryDuty = ToilMaker.MakeToil("SentryDuty");
        sentryDuty.initAction = () =>
        {
            ticksOnPlatform = 0;
            pawn.rotationTracker.FaceCell(pawn.Position + IntVec3.South);
        };

        sentryDuty.tickAction = () =>
        {
            ticksOnPlatform++;
            TowerComp?.Notify_MannedTick(pawn);

            // Periodic perimeter scanning: rotate direction every 300 ticks (~5 seconds)
            if (ticksOnPlatform % 300 == 0)
            {
                int rotIndex = (ticksOnPlatform / 300) % 3;
                IntVec3 lookDir = rotIndex switch
                {
                    0 => IntVec3.South,
                    1 => new IntVec3(-1, 0, -1), // South-West
                    _ => new IntVec3(1, 0, -1)   // South-East
                };
                pawn.rotationTracker.FaceCell(pawn.Position + lookDir);
            }

            // Gain slight recreation / observation joy if undrafted
            if (!pawn.Drafted && pawn.needs?.joy != null && ticksOnPlatform % 150 == 0)
            {
                pawn.needs.joy.GainJoy(0.005f, JoyKindDefOf.Meditative);
            }

            // Interrupt conditions for undrafted pawns
            if (!pawn.Drafted)
            {
                // Shift complete
                int maxShift = TowerComp?.Props.shiftTicks ?? 5000;
                if (ticksOnPlatform >= maxShift)
                {
                    ReadyForNextToil();
                    return;
                }

                // Need break if starving or exhausted
                if (pawn.needs?.food?.Starving == true || (pawn.needs?.rest?.CurLevelPercentage ?? 1f) < 0.15f)
                {
                    ReadyForNextToil();
                    return;
                }
            }
        };

        // Drafted pawns stay forever until player undrafts or moves them
        sentryDuty.defaultCompleteMode = ToilCompleteMode.Never;
        sentryDuty.AddFinishAction(() =>
        {
            TowerComp?.Notify_LeftTower(pawn);
        });

        yield return sentryDuty;
    }
}
