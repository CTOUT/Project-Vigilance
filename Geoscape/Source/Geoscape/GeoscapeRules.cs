using System;
using ProjectVigilance.Geoscape.Rules;
using ProjectVigilance.Geoscape.Sensory;
using RimWorld;
using Verse;

namespace ProjectVigilance.Geoscape;

/// <summary>
/// High-performance, zero-allocation static facade providing access to effective campaign rules.
/// Reads from the authoritative GeoscapeCampaignRules WorldComponent when a campaign is active,
/// safely falling back to GeoscapeMod.Settings defaults at the main menu or in headless unit tests.
/// Automatically yields hands-off defaults (Omniscient, ManualTargeting, Expedition Disabled) while
/// RimWorld's built-in Tutorial is active.
/// </summary>
public static class GeoscapeRules
{
    [ThreadStatic]
    internal static bool? TutorialModeOverrideForTesting;

    public static bool IsTutorialBypassActive
    {
        get
        {
            if (TutorialModeOverrideForTesting.HasValue)
            {
                return TutorialModeOverrideForTesting.Value;
            }

            return Find.Tutor != null && TutorSystem.TutorialMode;
        }
    }

    public static VisibilityMode VisibilityMode =>
        IsTutorialBypassActive
            ? VisibilityMode.Omniscient
            : GeoscapeCampaignRules.Active?.Rules.Visibility.Value ?? GeoscapeMod.Settings.visibilityMode;

    public static float ColonyScoutRadius =>
        GeoscapeCampaignRules.Active?.Rules.ColonyScoutRadius.Value ?? GeoscapeMod.Settings.colonyScoutRadius;

    public static float ColonyIdentificationRadius =>
        GeoscapeCampaignRules.Active?.Rules.ColonyIdentificationRadius.Value ?? GeoscapeMod.Settings.colonyIdentificationRadius;

    public static float CaravanScoutRadius =>
        GeoscapeCampaignRules.Active?.Rules.CaravanScoutRadius.Value ?? GeoscapeMod.Settings.caravanScoutRadius;

    public static float CaravanIdentificationRadius =>
        GeoscapeCampaignRules.Active?.Rules.CaravanIdentificationRadius.Value ?? GeoscapeMod.Settings.caravanIdentificationRadius;

    public static bool NighttimeSensoryReduction =>
        GeoscapeCampaignRules.Active?.Rules.NighttimeSensoryReduction.Value ?? GeoscapeMod.Settings.enableNighttimeSensoryReduction;

    public static bool IncursionsRestAtNight =>
        GeoscapeCampaignRules.Active?.Rules.IncursionsRestAtNight.Value ?? GeoscapeMod.Settings.incursionsRestAtNight;

    public static bool SynchronizeMultiVectorRaids =>
        GeoscapeCampaignRules.Active?.Rules.SynchronizeMultiVectorRaids.Value ?? GeoscapeMod.Settings.synchronizeMultiVectorRaids;

    public static bool TacticalIngressFlanking =>
        GeoscapeCampaignRules.Active?.Rules.TacticalIngressFlanking.Value ?? GeoscapeMod.Settings.enableTacticalIngressFlanking;

    public static bool ResetThreatCooldownOnArrival =>
        GeoscapeCampaignRules.Active?.Rules.ResetThreatCooldownOnArrival.Value ?? GeoscapeMod.Settings.resetThreatCooldownOnArrival;

    public static bool EarlyWarningLetters =>
        GeoscapeCampaignRules.Active?.Rules.EarlyWarningLetters.Value ?? GeoscapeMod.Settings.enableEarlyWarningLetters;

    public static StartingSiteSelectionMode StartingSiteSelection =>
        IsTutorialBypassActive
            ? StartingSiteSelectionMode.ManualTargeting
            : GeoscapeCampaignRules.Active?.Rules.StartingSiteSelection.Value ?? GeoscapeMod.Settings.startingSiteSelection;

    public static ExpeditionStartMode ExpeditionStart =>
        IsTutorialBypassActive
            ? ExpeditionStartMode.Disabled
            : GeoscapeCampaignRules.Active?.Rules.ExpeditionStart.Value ?? GeoscapeMod.Settings.expeditionStartMode;

    public static GravshipStartIntelMode GravshipStartIntel =>
        GeoscapeCampaignRules.Active?.Rules.GravshipStartIntel.Value ?? GeoscapeMod.Settings.gravshipStartIntelMode;
}
