using System.Collections.Generic;
using Verse;
using Verse.AI;

namespace ProjectVigilance.Geoscape.Sensory;

/// <summary>
/// JobDriver ordering a colonist to approach a 5x7 watchtower's ladder interaction cell,
/// climb up to the elevated platform, and enter sentry duty.
/// </summary>
public class JobDriver_ManWatchtower : JobDriver
{
    public Building_Watchtower? Watchtower => TargetA.Thing as Building_Watchtower;

    public override bool TryMakePreToilReservations(bool errorOnFailed)
    {
        return pawn.Reserve(job.targetA, job, 1, -1, null, errorOnFailed);
    }

    protected override IEnumerable<Toil> MakeNewToils()
    {
        this.FailOnDespawnedNullOrForbidden(TargetIndex.A);
        this.FailOn(() => Watchtower == null || (Watchtower.Occupant != null && Watchtower.Occupant != pawn));

        // 1. Approach the interaction cell at the south ladder base
        yield return Toils_Goto.GotoCell(TargetIndex.A, PathEndMode.InteractionCell);

        // 2. Climb ladder and enter sentry post
        Toil enterToil = ToilMaker.MakeToil("ClimbAndEnterWatchtower");
        enterToil.initAction = () =>
        {
            Building_Watchtower? tower = Watchtower;
            if (tower == null || !tower.TryEnter(pawn))
            {
                EndJobWith(JobCondition.Incompletable);
            }
        };
        enterToil.defaultCompleteMode = ToilCompleteMode.Instant;
        yield return enterToil;
    }

    public override string GetReport()
    {
        if (Watchtower != null && pawn.Position == Watchtower.InteractionCell)
        {
            return WatchtowerLocalization.GetJobClimbingReport();
        }

        return WatchtowerLocalization.GetJobManningReport();
    }
}
