namespace ProjectVigilance.Geoscape.World;

public static class OverlandAmbushStateEvaluator
{
    public static bool IsCombatOrAmbushState(bool ambushSprung, bool hasNonTransitOrCombatEngagement) =>
        ambushSprung || hasNonTransitOrCombatEngagement;

    public static bool IsOverlandEncounterState(
        bool isActive,
        bool ambushSprung,
        bool hasSourceIncursion,
        int engagementCount,
        int guestCohortCount,
        bool hasTrackedEnemyForce,
        int capturedColonistCount)
    {
        return isActive ||
               ambushSprung ||
               hasSourceIncursion ||
               engagementCount > 0 ||
               guestCohortCount > 0 ||
               hasTrackedEnemyForce ||
               capturedColonistCount > 0;
    }
}
