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
    private int currentVantageIndex;
    private int vantagePauseTicks;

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

        // Step 3: Active patrol on the elevated platform (wander, pause, scan North/South/East/West)
        Toil sentryDuty = ToilMaker.MakeToil("SentryDuty");
        sentryDuty.initAction = () =>
        {
            ticksOnPlatform = 0;
            currentVantageIndex = 0;
            vantagePauseTicks = Rand.RangeInclusive(180, 300);
            pawn.rotationTracker.FaceCell(pawn.Position + IntVec3.South);
        };

        sentryDuty.tickAction = () =>
        {
            ticksOnPlatform++;
            TowerComp?.Notify_MannedTick(pawn);

            var vantagePoints = TowerComp?.GetPlatformVantagePoints();
            if (vantagePoints != null && vantagePoints.Count > 0)
            {
                // Ensure index in bounds
                if (currentVantageIndex >= vantagePoints.Count)
                {
                    currentVantageIndex = 0;
                }

                WatchtowerVantagePoint currentVantage = vantagePoints[currentVantageIndex];

                // If pawn is currently walking to the next vantage point, let the pather advance
                if (pawn.pather.Moving)
                {
                    // Moving along platform deck
                }
                else
                {
                    // Pawn is stationed at or near the current vantage point
                    pawn.rotationTracker.FaceCell(pawn.Position + currentVantage.Facing.FacingCell);

                    vantagePauseTicks--;
                    if (vantagePauseTicks <= 0)
                    {
                        // Select next vantage point around the platform
                        int step = Rand.RangeInclusive(1, Math.Max(1, vantagePoints.Count - 1));
                        currentVantageIndex = (currentVantageIndex + step) % vantagePoints.Count;
                        WatchtowerVantagePoint nextVantage = vantagePoints[currentVantageIndex];

                        int minPause = TowerComp?.Props.patrolPauseTicksMin ?? 180;
                        int maxPause = TowerComp?.Props.patrolPauseTicksMax ?? 360;
                        vantagePauseTicks = Rand.RangeInclusive(minPause, maxPause);

                        if (nextVantage.Cell.IsValid && nextVantage.Cell.InBounds(pawn.Map) && nextVantage.Cell != pawn.Position)
                        {
                            pawn.pather.StartPath(nextVantage.Cell, PathEndMode.OnCell);
                        }
                    }
                }
            }
            else
            {
                // Fallback stationary glance
                if (ticksOnPlatform % 300 == 0)
                {
                    pawn.rotationTracker.FaceCell(pawn.Position + IntVec3.South);
                }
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
