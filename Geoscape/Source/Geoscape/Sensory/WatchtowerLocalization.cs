using ProjectVigilance.Core.Localization;

namespace ProjectVigilance.Geoscape.Sensory;

/// <summary>
/// Provides strongly-typed keyed localization lookup for the 5x7 Lookout Watchtower,
/// including titles, tooltips, build menus, and interaction prompts.
/// </summary>
public static class WatchtowerLocalization
{
    // Titles
    public const string KeyTitle = "PV_Watchtower_Title";
    public const string KeyTitleWood = "PV_Watchtower_Wood_Title";
    public const string KeyTitleStone = "PV_Watchtower_Stone_Title";
    public const string KeyTitleMetal = "PV_Watchtower_Metal_Title";

    // Tooltips & Descriptions
    public const string KeyDescription = "PV_Watchtower_Description";
    public const string KeyTooltipWood = "PV_Watchtower_Wood_Tooltip";
    public const string KeyTooltipStone = "PV_Watchtower_Stone_Tooltip";
    public const string KeyTooltipMetal = "PV_Watchtower_Metal_Tooltip";
    public const string KeyElevationBonusTooltip = "PV_Watchtower_ElevationBonus_Tooltip";
    public const string KeyVantageBonusTooltip = "PV_Watchtower_VantageBonus_Tooltip";

    // Build Menus
    public const string KeyBuildMenuLabel = "PV_Watchtower_BuildMenu_Label";
    public const string KeyBuildMenuDesc = "PV_Watchtower_BuildMenu_Desc";
    public const string KeyDesignationCategory = "PV_Watchtower_DesignationCategory";

    // Interaction Prompts & Float Menus
    public const string KeyPromptManDrafted = "PV_Watchtower_Prompt_ManDrafted";
    public const string KeyPromptManUndrafted = "PV_Watchtower_Prompt_ManUndrafted";
    public const string KeyPromptUnreachable = "PV_Watchtower_Prompt_Unreachable";
    public const string KeyPromptIncapableOfViolence = "PV_Watchtower_Prompt_IncapableOfViolence";
    public const string KeyPromptOccupied = "PV_Watchtower_Prompt_Occupied";

    // Inspect Strings
    public const string KeyInspectManned = "PV_Watchtower_Inspect_Manned";
    public const string KeyInspectUnmanned = "PV_Watchtower_Inspect_Unmanned";

    // Job Reports
    public const string KeyJobManningReport = "PV_Watchtower_Job_ManningReport";
    public const string KeyJobClimbingReport = "PV_Watchtower_Job_ClimbingReport";

    // Gizmos
    public const string KeyGizmoEjectLabel = "PV_Watchtower_Gizmo_Eject_Label";
    public const string KeyGizmoEjectDesc = "PV_Watchtower_Gizmo_Eject_Desc";

    // Accessors
    public static string GetTitle() => VigilanceLoc.Tr("PV_Watchtower_Title", "Lookout Watchtower");
    public static string GetTitleWood() => VigilanceLoc.Tr("PV_Watchtower_Wood_Title", "Timber Lookout Watchtower");
    public static string GetTitleStone() => VigilanceLoc.Tr("PV_Watchtower_Stone_Title", "Stone Fortress Watchtower");
    public static string GetTitleMetal() => VigilanceLoc.Tr("PV_Watchtower_Metal_Title", "Scaffold Lookout Watchtower");

    public static string GetDescription() => VigilanceLoc.Tr(
        "PV_Watchtower_Description",
        "An elevated 5×7 observation watchtower constructed from timber stilts, dressed stone masonry, or industrial steel scaffolding. Colonists can be ordered to man the tower (drafted or undrafted), climbing the central ladder to the platform to patrol the ramparts and engage threats from an advantageous elevated position. Manning the tower grants an active optical detection range bonus on the planetary Geoscape.");

    public static string GetTooltipWood() => VigilanceLoc.Tr(
        "PV_Watchtower_Wood_Tooltip",
        "Lightweight timber watchtower suitable for early colony defence and frontier observation. Fast to erect but susceptible to fire.");

    public static string GetTooltipStone() => VigilanceLoc.Tr(
        "PV_Watchtower_Stone_Tooltip",
        "Heavy dressed stone fortress tower. Extremely durable and non-flammable, ideal for permanent frontier fortifications.");

    public static string GetTooltipMetal() => VigilanceLoc.Tr(
        "PV_Watchtower_Metal_Tooltip",
        "Industrial steel scaffolding tower with reinforced girder framing and high structural stability.");

    public static string GetElevationBonusTooltip() => VigilanceLoc.Tr(
        "PV_Watchtower_ElevationBonus_Tooltip",
        "Elevated vantage point expands optical observation range across planetary sectors.");

    public static string GetVantageBonusTooltip() => VigilanceLoc.Tr(
        "PV_Watchtower_VantageBonus_Tooltip",
        "Topographical vantage grants up to +3 traversal rings in mountainous terrain.");

    public static string GetBuildMenuLabel() => VigilanceLoc.Tr("PV_Watchtower_BuildMenu_Label", "Lookout Watchtower");
    public static string GetBuildMenuDesc() => VigilanceLoc.Tr(
        "PV_Watchtower_BuildMenu_Desc",
        "Construct an elevated 5×7 lookout watchtower for defensive observation and perimeter security.");
    public static string GetDesignationCategory() => VigilanceLoc.Tr("PV_Watchtower_DesignationCategory", "Security");

    public static string FormatManPromptDrafted(string buildingLabel) =>
        VigilanceLoc.Tr("PV_Watchtower_Prompt_ManDrafted", "Man {0}", buildingLabel);

    public static string FormatManPromptUndrafted(string buildingLabel) =>
        VigilanceLoc.Tr("PV_Watchtower_Prompt_ManUndrafted", "Prioritize manning {0}", buildingLabel);

    public static string FormatUnreachablePrompt(string buildingLabel) =>
        VigilanceLoc.Tr("PV_Watchtower_Prompt_Unreachable", "Cannot man {0}: Unreachable", buildingLabel);

    public static string FormatIncapablePrompt(string buildingLabel) =>
        VigilanceLoc.Tr("PV_Watchtower_Prompt_IncapableOfViolence", "Cannot man {0}: Incapable of violence", buildingLabel);

    public static string FormatOccupiedPrompt(string buildingLabel, string pawnName) =>
        VigilanceLoc.Tr("PV_Watchtower_Prompt_Occupied", "Cannot man {0}: Occupied by {1}", buildingLabel, pawnName);

    public static string FormatInspectManned(string pawnName, int bonusRings) =>
        VigilanceLoc.Tr("PV_Watchtower_Inspect_Manned", "Sentry: {0} (+{1} optical detection rings)", pawnName, bonusRings);

    public static string FormatInspectUnmanned(int bonusRings) =>
        VigilanceLoc.Tr("PV_Watchtower_Inspect_Unmanned", "Sentry: Unmanned (order a colonist to man for +{0} detection rings)", bonusRings);

    public static string GetJobManningReport() =>
        VigilanceLoc.Tr("PV_Watchtower_Job_ManningReport", "manning lookout watchtower.");

    public static string GetJobClimbingReport() =>
        VigilanceLoc.Tr("PV_Watchtower_Job_ClimbingReport", "climbing lookout watchtower.");

    public static string GetGizmoEjectLabel() =>
        VigilanceLoc.Tr("PV_Watchtower_Gizmo_Eject_Label", "Leave watchtower");

    public static string GetGizmoEjectDesc() =>
        VigilanceLoc.Tr("PV_Watchtower_Gizmo_Eject_Desc", "Order the sentry to climb down from the watchtower.");
}
