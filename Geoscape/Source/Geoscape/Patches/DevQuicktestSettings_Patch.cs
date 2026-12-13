using HarmonyLib;
using ProjectVigilance.Geoscape.Rules;
using ProjectVigilance.Geoscape.Sensory;
using RimWorld.Planet;
using Verse;

namespace ProjectVigilance.Geoscape.Patches;

/// <summary>
/// Developer-only convenience patch applying active Project Vigilance campaign defaults
/// (Visibility, Planetary Expedition Phase, and Drop-Zone Biome Filter) to RimWorld's
/// "Dev quicktest" launch path when enabled in Diagnostics settings.
/// </summary>
public static class DevQuicktestSettings_Patch
{
    public static bool ShouldApplyToDevQuicktest(bool devModeActive, bool settingEnabled) =>
        devModeActive && settingEnabled;

    [HarmonyPatch(typeof(Root_Play), nameof(Root_Play.SetupForQuickTestPlay))]
    public static class Root_Play_SetupForQuickTestPlay_Patch
    {
        [HarmonyPostfix]
        public static void Postfix()
        {
            if (!ShouldApplyToDevQuicktest(Prefs.DevMode, GeoscapeMod.Settings?.applySettingsToDevQuicktest == true))
            {
                GeoscapeCampaignRules? quicktestRules = GeoscapeCampaignRules.Active;
                if (quicktestRules != null)
                {
                    quicktestRules.Rules.ApplyProfile(CampaignProfile.Omniscient);
                    quicktestRules.Rules.ExpeditionStart.Value = ExpeditionStartMode.Disabled;
                }
                return;
            }

            if (GeoscapeRules.IsTutorialBypassActive || GeoscapeMod.Settings == null)
            {
                return;
            }

            GeoscapeCampaignRules? campaignRules = GeoscapeCampaignRules.Active;
            campaignRules?.Rules.CopyFromDefaults(GeoscapeMod.Settings);

            if (Find.GameInitData != null && Find.World != null)
            {
                PlanetTile filteredTile = StartingSiteFeedbackUtility.PickBlindLandingStartingTile();
                if (filteredTile.Valid)
                {
                    Find.GameInitData.startingTile = filteredTile;
                }
            }

            Log.Message(
                $"[Project Vigilance] Applied Vigilance settings to Dev Quicktest " +
                $"(tile={Find.GameInitData?.startingTile}, visibility={GeoscapeRules.VisibilityMode}, expedition={GeoscapeRules.ExpeditionStart}).");
        }
    }
}
