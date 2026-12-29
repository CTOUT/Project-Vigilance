using RimWorld;
using Verse;

namespace ProjectVigilance.Geoscape.Sensory;

/// <summary>
/// DefOf constants for watchtower manning jobs.
/// </summary>
[DefOf]
public static class JobDefOf_Watchtower
{
    public static JobDef PV_ManWatchtower = null!;

    static JobDefOf_Watchtower()
    {
        DefOfHelper.EnsureInitializedInCtor(typeof(JobDefOf_Watchtower));
    }
}
