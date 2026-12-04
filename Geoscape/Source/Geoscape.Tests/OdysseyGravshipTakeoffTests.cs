using System.Runtime.CompilerServices;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ProjectVigilance.Geoscape;
using ProjectVigilance.Geoscape.Patches;
using RimWorld;
using RimWorld.Planet;

namespace Geoscape.Tests;

[TestClass]
[DoNotParallelize]
public sealed class OdysseyGravshipTakeoffTests
{
    [TestInitialize]
    public void Init()
    {
        GeoscapeTestHarness.ResetAllStaticState();
        OdysseyGravshipTakeoff_Patch.SuppressGravshipTileScars = false;
    }

    [TestCleanup]
    public void Cleanup()
    {
        OdysseyGravshipTakeoff_Patch.SuppressGravshipTileScars = false;
        GeoscapeTestHarness.ResetAllStaticState();
    }

    [TestMethod]
    [DataRow(true, true, true, false, false, true)]
    [DataRow(false, false, true, false, false, true)]
    [DataRow(true, true, false, true, false, true)]
    [DataRow(true, true, false, false, true, true)]
    [DataRow(true, true, false, false, false, false)]
    [DataRow(true, false, false, true, true, false)]
    [DataRow(false, true, false, true, true, false)]
    public void ShouldPreserveMapOnGravshipTakeoff_EvaluatesPolicyMatrix(
        bool nonDestructiveEnabled,
        bool preserveColoniesEnabled,
        bool mapHasGravAnchor,
        bool isPlayerHome,
        bool hasRemainingPlayerPawns,
        bool expected)
    {
        bool actual = OdysseyGravshipTakeoff_Patch.ShouldPreserveMapOnGravshipTakeoff(
            nonDestructiveEnabled,
            preserveColoniesEnabled,
            mapHasGravAnchor,
            isPlayerHome,
            hasRemainingPlayerPawns);

        Assert.AreEqual(expected, actual);
    }

    [TestMethod]
    public void ShouldPreserveMapOnGravshipTakeoff_EmptyOrbitalRelayClosesCleanly()
    {
        Assert.IsFalse(OdysseyGravshipTakeoff_Patch.ShouldPreserveMapOnGravshipTakeoff(
            nonDestructiveEnabled: true,
            preserveColoniesEnabled: true,
            mapHasGravAnchor: false,
            isPlayerHome: true,
            hasRemainingPlayerPawns: false,
            isTemporaryOrbitalRelay: true));

        Assert.IsTrue(OdysseyGravshipTakeoff_Patch.ShouldPreserveMapOnGravshipTakeoff(
            nonDestructiveEnabled: true,
            preserveColoniesEnabled: true,
            mapHasGravAnchor: false,
            isPlayerHome: true,
            hasRemainingPlayerPawns: true,
            isTemporaryOrbitalRelay: true));

        Assert.IsTrue(OdysseyGravshipTakeoff_Patch.ShouldPreserveMapOnGravshipTakeoff(
            nonDestructiveEnabled: true,
            preserveColoniesEnabled: true,
            mapHasGravAnchor: true,
            isPlayerHome: true,
            hasRemainingPlayerPawns: false,
            isTemporaryOrbitalRelay: true));
    }

    [TestMethod]
    public void ShouldPromptAbandonEmptyUnanchoredSettlement_OnlyPromptsForEmptySurfaceSettlement()
    {
        Assert.IsTrue(OdysseyGravshipTakeoff_Patch.ShouldPromptAbandonEmptyUnanchoredSettlement(
            nonDestructiveEnabled: true,
            preserveColoniesEnabled: true,
            mapHasGravAnchor: false,
            isPlayerHome: true,
            hasRemainingPlayerPawns: false,
            isTemporaryOrbitalRelay: false));

        Assert.IsFalse(OdysseyGravshipTakeoff_Patch.ShouldPromptAbandonEmptyUnanchoredSettlement(
            nonDestructiveEnabled: true,
            preserveColoniesEnabled: true,
            mapHasGravAnchor: false,
            isPlayerHome: true,
            hasRemainingPlayerPawns: true,
            isTemporaryOrbitalRelay: false));

        Assert.IsFalse(OdysseyGravshipTakeoff_Patch.ShouldPromptAbandonEmptyUnanchoredSettlement(
            nonDestructiveEnabled: true,
            preserveColoniesEnabled: true,
            mapHasGravAnchor: true,
            isPlayerHome: true,
            hasRemainingPlayerPawns: false,
            isTemporaryOrbitalRelay: false));

        Assert.IsFalse(OdysseyGravshipTakeoff_Patch.ShouldPromptAbandonEmptyUnanchoredSettlement(
            nonDestructiveEnabled: true,
            preserveColoniesEnabled: true,
            mapHasGravAnchor: false,
            isPlayerHome: true,
            hasRemainingPlayerPawns: false,
            isTemporaryOrbitalRelay: true));
    }

    [TestMethod]
    public void PendingAbandonChoice_ConsumesOncePerMap()
    {
        OdysseyGravshipTakeoff_Patch.ClearPendingAbandonChoice();
        OdysseyGravshipTakeoff_Patch.SetPendingAbandonChoice(mapUniqueId: 42, abandonSite: true);

        Assert.IsFalse(OdysseyGravshipTakeoff_Patch.TryConsumePendingAbandonChoice(99, out _));
        Assert.IsTrue(OdysseyGravshipTakeoff_Patch.TryConsumePendingAbandonChoice(42, out bool abandon));
        Assert.IsTrue(abandon);
        Assert.IsFalse(OdysseyGravshipTakeoff_Patch.TryConsumePendingAbandonChoice(42, out _));
    }

    [TestMethod]
    public void ShouldShowPreserveLaunchConfirmation_OnlyWhenUnanchoredColonyHasRemainingPawns()
    {
        Assert.IsTrue(OdysseyGravshipTakeoff_Patch.ShouldShowPreserveLaunchConfirmation(
            nonDestructiveEnabled: true,
            preserveColoniesEnabled: true,
            mapHasGravAnchor: false,
            isPlayerHome: true,
            hasRemainingPlayerPawns: true));

        Assert.IsFalse(OdysseyGravshipTakeoff_Patch.ShouldShowPreserveLaunchConfirmation(
            nonDestructiveEnabled: true,
            preserveColoniesEnabled: true,
            mapHasGravAnchor: false,
            isPlayerHome: true,
            hasRemainingPlayerPawns: false));

        Assert.IsFalse(OdysseyGravshipTakeoff_Patch.ShouldShowPreserveLaunchConfirmation(
            nonDestructiveEnabled: true,
            preserveColoniesEnabled: true,
            mapHasGravAnchor: true,
            isPlayerHome: true,
            hasRemainingPlayerPawns: true));
    }

    [TestMethod]
    public void TileHighlightVisibility_AllowsShroudedHighlightDuringActiveTilePicker()
    {
        PlanetTile tile = new(42);
        Assert.IsFalse(ProjectVigilance.Geoscape.Sensory.TileHighlightVisibilityUtility.ShouldRenderSingleTileHighlight(
            tile,
            ProjectVigilance.Geoscape.Sensory.VisibilityMode.FogOfWar,
            isPlaying: true,
            isExplored: false,
            isTilePickerActive: false));

        Assert.IsTrue(ProjectVigilance.Geoscape.Sensory.TileHighlightVisibilityUtility.ShouldRenderSingleTileHighlight(
            tile,
            ProjectVigilance.Geoscape.Sensory.VisibilityMode.FogOfWar,
            isPlaying: true,
            isExplored: false,
            isTilePickerActive: true,
            isTileWithinLaunchRange: true));

        Assert.IsFalse(ProjectVigilance.Geoscape.Sensory.TileHighlightVisibilityUtility.ShouldRenderSingleTileHighlight(
            tile,
            ProjectVigilance.Geoscape.Sensory.VisibilityMode.FogOfWar,
            isPlaying: true,
            isExplored: false,
            isTilePickerActive: true,
            isTileWithinLaunchRange: false));
    }

    [TestMethod]
    [DataRow("GravshipLaunch", true)]
    [DataRow("gravshiplaunch", true)]
    [DataRow("AbandonedSettlement", true)]
    [DataRow("Settlement", false)]
    [DataRow("Site", false)]
    [DataRow("", false)]
    [DataRow(null, false)]
    public void ShouldSuppressTileScarWorldObject_MatchesOnlyScarDefs(string? defName, bool expected)
    {
        Assert.AreEqual(expected, OdysseyGravshipTakeoff_Patch.ShouldSuppressTileScarWorldObject(defName));
    }

    [TestMethod]
    public void WorldObjectsHolder_Add_Patch_SuppressesScarsOnlyWhileScopedFlagActive()
    {
        WorldObject scar = (WorldObject)RuntimeHelpers.GetUninitializedObject(typeof(WorldObject));
        scar.def = new WorldObjectDef { defName = "GravshipLaunch" };

        WorldObject settlement = (WorldObject)RuntimeHelpers.GetUninitializedObject(typeof(WorldObject));
        settlement.def = new WorldObjectDef { defName = "Settlement" };

        Assert.IsTrue(
            OdysseyGravshipTakeoff_Patch.WorldObjectsHolder_Add_Patch.Prefix(scar),
            "Outside gravship AbandonMap scope, WorldObjectsHolder.Add must not suppress objects.");

        OdysseyGravshipTakeoff_Patch.SuppressGravshipTileScars = true;

        Assert.IsFalse(
            OdysseyGravshipTakeoff_Patch.WorldObjectsHolder_Add_Patch.Prefix(scar),
            "Inside gravship AbandonMap scope, GravshipLaunch scar must be suppressed.");
        Assert.IsTrue(
            OdysseyGravshipTakeoff_Patch.WorldObjectsHolder_Add_Patch.Prefix(settlement),
            "Non-scar WorldObjects must never be suppressed.");
    }

    [TestMethod]
    public void GeoscapeSettings_ResetToDefaults_RestoresOdysseyTakeoffDefaults()
    {
        GeoscapeMod.Settings.nonDestructiveGravcoreTakeoff = false;
        GeoscapeMod.Settings.preserveUnanchoredColoniesOnTakeoff = false;

        GeoscapeMod.Settings.ResetToDefaults();

        Assert.IsTrue(GeoscapeMod.Settings.nonDestructiveGravcoreTakeoff);
        Assert.IsTrue(GeoscapeMod.Settings.preserveUnanchoredColoniesOnTakeoff);
    }
}
