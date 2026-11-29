using ProjectVigilance.Core.Localization;
using ProjectVigilance.Core.UI;
using ProjectVigilance.Geoscape.Sensory;
using UnityEngine;
using Verse;

namespace ProjectVigilance.Geoscape.Rules;

/// <summary>
/// Reusable layout panel rendering campaign rule sections across Mod Settings and World-Gen dialogs.
/// </summary>
public static class CampaignRulesPanel
{
    public static void DrawSensoryVisibilitySection(
        Listing_Standard listing,
        GeoscapeRuleSet rules,
        GeoscapeCampaignRules? campaign,
        RuleEditContext ctx,
        bool showLockPreview = false)
    {
        Text.Font = GameFont.Medium;
        listing.Label("Sensory & Planetary Visibility");
        Text.Font = GameFont.Small;
        listing.GapLine();

        CampaignRuleWidgets.DrawVisibilityRadio(
            listing,
            VisibilityMode.FogOfWar,
            "Fog of War",
            "The planet is uncharted. Unexplored tiles are shrouded in darkness, explored unmonitored tiles show a translucent veil, and active sensors reveal live movement.",
            rules.Visibility,
            campaign,
            ctx,
            showLockPreview);

        CampaignRuleWidgets.DrawVisibilityRadio(
            listing,
            VisibilityMode.PlanetarySurveillance,
            "Planetary Surveillance (Classic X-COM)",
            "Orbital survey mapping is available. Continents and static bases are known. Moving hostile incursions are hidden unless within active scout or radar range.",
            rules.Visibility,
            campaign,
            ctx,
            showLockPreview);

        CampaignRuleWidgets.DrawVisibilityRadio(
            listing,
            VisibilityMode.Omniscient,
            "Omniscient (Spectator / Living Map)",
            "No fog of war. All worldwide movement is visible at all times across the globe without scout or radar requirements.",
            rules.Visibility,
            campaign,
            ctx,
            showLockPreview);

        listing.Gap();
    }

    public static void DrawStartingSiteSelectionSection(
        Listing_Standard listing,
        GeoscapeRuleSet rules,
        GeoscapeCampaignRules? campaign,
        RuleEditContext ctx,
        bool showLockPreview = false)
    {
        Text.Font = GameFont.Medium;
        listing.Label("Landing Site Selection");
        Text.Font = GameFont.Small;
        listing.GapLine();

        CampaignRuleWidgets.DrawStartingSiteSelectionRadio(
            listing,
            StartingSiteSelectionMode.AutomatedLandfall,
            "Automated Landfall (Recommended for Fog of War)",
            "World generation automatically selects a viable, habitable landing site and advances directly to Ideology/Colonist setup. Eliminates purposeless clicking on an uncharted dark globe.",
            rules.StartingSiteSelection,
            campaign,
            ctx,
            showLockPreview);

        CampaignRuleWidgets.DrawStartingSiteSelectionRadio(
            listing,
            StartingSiteSelectionMode.ManualTargeting,
            "Manual Globe Targeting",
            "Presents the planetary globe during campaign setup. Recommended when playing with Planetary Surveillance, or for players intentionally aiming for specific polar or equatorial latitudes under Fog of War.",
            rules.StartingSiteSelection,
            campaign,
            ctx,
            showLockPreview);

        if (rules.StartingSiteSelection.Value == StartingSiteSelectionMode.AutomatedLandfall ||
            rules.Visibility.Value == VisibilityMode.FogOfWar)
        {
            listing.Gap(4f);
            bool canEditFilter = campaign == null && GeoscapeMod.Settings != null;
            int excludedCount = GeoscapeMod.Settings?.blindLandingExcludedBiomes?.Count ?? 0;
            bool allExcluded = StartingSiteFeedbackUtility.AreAllSettleableBiomesExcluded(
                GeoscapeMod.Settings?.blindLandingExcludedBiomes);
            string buttonLabel = allExcluded
                ? VigilanceLoc.Tr("PV_BiomeFilter_ButtonAllExcluded", "Drop-Zone Biome Filter: None enabled (fallback: All)")
                : excludedCount == 0
                    ? VigilanceLoc.Tr("PV_BiomeFilter_ButtonAll", "Drop-Zone Biome Filter: All Biomes")
                    : VigilanceLoc.Tr("PV_BiomeFilter_ButtonExcluded", "Drop-Zone Biome Filter: {0} excluded", excludedCount.ToString());
            string tooltip = VigilanceLoc.Tr(
                "PV_BiomeFilter_ButtonTooltip",
                "Optionally exclude harsh biomes (such as Sea Ice or Ice Sheet) from automated blind landfall without revealing coordinates, neighbours, or map previews.");

            Rect buttonRect = listing.GetRect(28f);
            using (new VigilanceUiWidgets.ImguiStateScope())
            {
                if (!canEditFilter)
                {
                    GUI.color = VigilanceUiWidgets.DisabledTextColor;
                }
                else if (allExcluded)
                {
                    GUI.color = new Color(1f, 0.80f, 0.36f);
                }

                if (Widgets.ButtonText(buttonRect, buttonLabel, active: canEditFilter) && canEditFilter)
                {
                    Find.WindowStack?.Add(new Dialog_BlindLandingBiomeFilter(GeoscapeMod.Settings!));
                }

                TooltipHandler.TipRegion(buttonRect, tooltip);
            }
        }

        listing.Gap(6f);
        Text.Font = GameFont.Medium;
        listing.Label(VigilanceLoc.Tr("PV_Expedition_SectionHeader", "Planetary Expedition Phase"));
        Text.Font = GameFont.Small;
        listing.GapLine();

        CampaignRuleWidgets.DrawExpeditionStartRadio(
            listing,
            ExpeditionStartMode.Disabled,
            VigilanceLoc.Tr("PV_Expedition_Mode_Disabled", "Disabled (Standard Drop)"),
            VigilanceLoc.Tr("PV_Expedition_Mode_Disabled_Desc", "Standard RimWorld landfall: colonists and all starting cargo arrive immediately on the initial map."),
            rules.ExpeditionStart,
            campaign,
            ctx);

        CampaignRuleWidgets.DrawExpeditionStartRadio(
            listing,
            ExpeditionStartMode.ScenarioDefault,
            VigilanceLoc.Tr("PV_Expedition_Mode_ScenarioDefault", "Scenario Default (Drop-Pod Starts)"),
            VigilanceLoc.Tr("PV_Expedition_Mode_ScenarioDefault_Desc", "Eligible drop-pod starts land with a light survey kit and indestructible Colony Beacon while heavy cargo waits in orbital reserve until you stake a permanent claim. Gravship, orbital, and tribal starts bypass automatically."),
            rules.ExpeditionStart,
            campaign,
            ctx);

        CampaignRuleWidgets.DrawExpeditionStartRadio(
            listing,
            ExpeditionStartMode.ForceExpedition,
            VigilanceLoc.Tr("PV_Expedition_Mode_Force", "Force Expedition (All Planetary Starts)"),
            VigilanceLoc.Tr("PV_Expedition_Mode_Force_Desc", "Enables provisional survey landfall for both drop-pod and standing planetary starts (using tech-appropriate claim items and walk-in supply bearers for low-tech tribes). Gravship, orbital, Tutorial, and Anomaly starts still bypass."),
            rules.ExpeditionStart,
            campaign,
            ctx);

        listing.Gap();
    }

    public static void DrawLookoutScoutingSection(
        Listing_Standard listing,
        GeoscapeRuleSet rules,
        GeoscapeCampaignRules? campaign,
        RuleEditContext ctx,
        bool showLockPreview = false)
    {
        bool applicable = rules.Visibility.Value != VisibilityMode.Omniscient;

        VigilanceUiWidgets.DrawSectionHeader(listing, "Lookout & Scouting Horizons", applicable ? null : VigilanceUiWidgets.DisabledTextColor);

        static float ClampIdHorizon(
            CampaignRule<float> scoutRule,
            CampaignRule<float> idRule,
            GeoscapeCampaignRules? activeCampaign)
        {
            float maxId = GeoscapeRuleSet.GetMaxIdentificationRadius(scoutRule.Value);
            float clamped = GeoscapeRuleSet.ClampIdentificationRadius(idRule.Value, scoutRule.Value);
            if (Mathf.Abs(clamped - idRule.Value) > 0.01f)
            {
                if (activeCampaign == null)
                {
                    idRule.Value = clamped;
                }
                else if (!activeCampaign.TryApply(idRule, clamped, out _))
                {
                    activeCampaign.ForceApplyUnsafe(idRule, clamped);
                }
            }
            return maxId;
        }

        CampaignRuleWidgets.DrawFloat(
            listing,
            rules.ColonyScoutRadius,
            1.0f,
            15.0f,
            campaign,
            ctx,
            showLockPreview,
            enabled: applicable);

        float maxColonyId = ClampIdHorizon(rules.ColonyScoutRadius, rules.ColonyIdentificationRadius, campaign);
        string colonyIdCapTip = VigilanceLoc.Tr(
            "PV_Rules_ColonyIdCapTooltip",
            $"Capped at {maxColonyId:0} hex(es) (Colony scout horizon - 1). Increase Colony scout horizon to unlock higher identification range.",
            maxColonyId.ToString("0"));
        CampaignRuleWidgets.DrawFloat(
            listing,
            rules.ColonyIdentificationRadius,
            0.0f,
            14.0f,
            campaign,
            ctx,
            showLockPreview,
            enabled: applicable && maxColonyId > 0.0f,
            effectiveMax: maxColonyId,
            effectiveMaxTooltip: colonyIdCapTip);

        CampaignRuleWidgets.DrawFloat(
            listing,
            rules.CaravanScoutRadius,
            1.0f,
            10.0f,
            campaign,
            ctx,
            showLockPreview,
            enabled: applicable);

        float maxCaravanId = ClampIdHorizon(rules.CaravanScoutRadius, rules.CaravanIdentificationRadius, campaign);
        string caravanIdCapTip = VigilanceLoc.Tr(
            "PV_Rules_CaravanIdCapTooltip",
            $"Capped at {maxCaravanId:0} hex(es) (Caravan scout horizon - 1). Increase Caravan scout horizon to unlock higher identification range.",
            maxCaravanId.ToString("0"));
        CampaignRuleWidgets.DrawFloat(
            listing,
            rules.CaravanIdentificationRadius,
            0.0f,
            9.0f,
            campaign,
            ctx,
            showLockPreview,
            enabled: applicable && maxCaravanId > 0.0f,
            effectiveMax: maxCaravanId,
            effectiveMaxTooltip: caravanIdCapTip);

        CampaignRuleWidgets.DrawBool(
            listing,
            rules.NighttimeSensoryReduction,
            campaign,
            ctx,
            showLockPreview,
            enabled: applicable);

        listing.Gap();
    }

    public static void DrawIncursionsSection(
        Listing_Standard listing,
        GeoscapeRuleSet rules,
        GeoscapeCampaignRules? campaign,
        RuleEditContext ctx,
        bool showLockPreview = false)
    {
        Text.Font = GameFont.Medium;
        listing.Label("Incursion Movement & Storyteller Rules");
        Text.Font = GameFont.Small;
        listing.GapLine();

        CampaignRuleWidgets.DrawBool(
            listing,
            rules.SynchronizeMultiVectorRaids,
            campaign,
            ctx,
            showLockPreview);

        listing.Gap();

        CampaignRuleWidgets.DrawBool(
            listing,
            rules.IncursionsRestAtNight,
            campaign,
            ctx,
            showLockPreview);

        listing.Gap();

        CampaignRuleWidgets.DrawBool(
            listing,
            rules.TacticalIngressFlanking,
            campaign,
            ctx,
            showLockPreview);

        listing.Gap();

        CampaignRuleWidgets.DrawBool(
            listing,
            rules.ResetThreatCooldownOnArrival,
            campaign,
            ctx,
            showLockPreview);

        listing.Gap();
    }

    public static void DrawNotificationsSection(
        Listing_Standard listing,
        GeoscapeRuleSet rules,
        GeoscapeCampaignRules? campaign,
        RuleEditContext ctx,
        bool showLockPreview = false)
    {
        Text.Font = GameFont.Medium;
        listing.Label("Early Warning & Notifications");
        Text.Font = GameFont.Small;
        listing.GapLine();

        CampaignRuleWidgets.DrawBool(
            listing,
            rules.EarlyWarningLetters,
            campaign,
            ctx,
            showLockPreview);

        listing.Gap();
    }

    public static void DrawAllSections(
        Listing_Standard listing,
        GeoscapeRuleSet rules,
        GeoscapeCampaignRules? campaign,
        RuleEditContext ctx,
        bool showLockPreview = false)
    {
        DrawSensoryVisibilitySection(listing, rules, campaign, ctx, showLockPreview);
        DrawStartingSiteSelectionSection(listing, rules, campaign, ctx, showLockPreview);
        DrawLookoutScoutingSection(listing, rules, campaign, ctx, showLockPreview);
        DrawIncursionsSection(listing, rules, campaign, ctx, showLockPreview);
        DrawNotificationsSection(listing, rules, campaign, ctx, showLockPreview);
    }
}
