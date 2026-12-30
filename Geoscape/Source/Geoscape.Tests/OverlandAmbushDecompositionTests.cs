using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ProjectVigilance.Geoscape.World;
using RimWorld;
using Verse;

namespace Geoscape.Tests;

[TestClass]
public sealed class OverlandAmbushDecompositionTests
{
    [TestMethod]
    public void OverlandAmbushStateEvaluator_IsCombatOrAmbushState_EvaluatesCorrectly()
    {
        Assert.IsFalse(OverlandAmbushStateEvaluator.IsCombatOrAmbushState(false, false));
        Assert.IsTrue(OverlandAmbushStateEvaluator.IsCombatOrAmbushState(true, false));
        Assert.IsTrue(OverlandAmbushStateEvaluator.IsCombatOrAmbushState(false, true));
        Assert.IsTrue(OverlandAmbushStateEvaluator.IsCombatOrAmbushState(true, true));

        // Ensure MapComponent_OverlandAmbush contract matches evaluator
        Assert.IsFalse(MapComponent_OverlandAmbush.IsCombatOrAmbushState(false, false));
        Assert.IsTrue(MapComponent_OverlandAmbush.IsCombatOrAmbushState(true, false));
        Assert.IsTrue(MapComponent_OverlandAmbush.IsCombatOrAmbushState(false, true));
    }

    [TestMethod]
    public void OverlandAmbushStateEvaluator_IsOverlandEncounterState_EvaluatesSignals()
    {
        Assert.IsFalse(OverlandAmbushStateEvaluator.IsOverlandEncounterState(
            false, false, false, 0, 0, false, 0));

        Assert.IsTrue(OverlandAmbushStateEvaluator.IsOverlandEncounterState(
            true, false, false, 0, 0, false, 0));
        Assert.IsTrue(OverlandAmbushStateEvaluator.IsOverlandEncounterState(
            false, true, false, 0, 0, false, 0));
        Assert.IsTrue(OverlandAmbushStateEvaluator.IsOverlandEncounterState(
            false, false, true, 0, 0, false, 0));
        Assert.IsTrue(OverlandAmbushStateEvaluator.IsOverlandEncounterState(
            false, false, false, 1, 0, false, 0));
        Assert.IsTrue(OverlandAmbushStateEvaluator.IsOverlandEncounterState(
            false, false, false, 0, 1, false, 0));
        Assert.IsTrue(OverlandAmbushStateEvaluator.IsOverlandEncounterState(
            false, false, false, 0, 0, true, 0));
        Assert.IsTrue(OverlandAmbushStateEvaluator.IsOverlandEncounterState(
            false, false, false, 0, 0, false, 1));
    }

    [TestMethod]
    public void IncursionEngagementRecord_InitializationAndContactLabel_BehaveCorrectly()
    {
        var defaultRecord = new IncursionEngagementRecord();
        Assert.IsNotNull(defaultRecord.trackedPawns);
        Assert.IsNotNull(defaultRecord.escapedPawns);
        Assert.IsNotNull(defaultRecord.capturedColonists);
        Assert.AreEqual("Contact", defaultRecord.ContactLabel);

        defaultRecord.contactLabel = "Pirate Incursion";
        Assert.AreEqual("Pirate Incursion", defaultRecord.ContactLabel);
    }

    [TestMethod]
    public void GuestCohortRecord_InitializationAndGroupLabel_BehaveCorrectly()
    {
        var defaultCohort = new GuestCohortRecord();
        Assert.IsNotNull(defaultCohort.pawns);
        Assert.AreEqual("Visiting Group", defaultCohort.GroupLabel);

        defaultCohort.groupLabel = "Outlander Caravan";
        Assert.AreEqual("Outlander Caravan", defaultCohort.GroupLabel);

        var customCohort = new GuestCohortRecord("Allied Trade Unit", null, new List<Pawn>());
        Assert.AreEqual("Allied Trade Unit", customCohort.GroupLabel);
        Assert.IsFalse(customCohort.hasDeparted);
    }
}
