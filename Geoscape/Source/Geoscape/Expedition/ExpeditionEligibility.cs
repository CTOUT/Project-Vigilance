using System;
using System.Collections.Generic;
using ProjectVigilance.Geoscape.Rules;
using RimWorld;
using Verse;

namespace ProjectVigilance.Geoscape.Expedition;

/// <summary>
/// Pure, headlessly testable eligibility and theming rules for the Planetary Expedition Phase.
/// </summary>
public static class ExpeditionEligibility
{
    public const string ColonyBeaconDefName = "Geoscape_ColonyBeacon";
    public const string ClaimMarkerDefName = "Geoscape_ClaimMarker";
    public const string ClaimStandardDefName = "Geoscape_ClaimStandard";

    public static bool ShouldUseExpeditionStart(
        ExpeditionStartMode mode,
        bool scenarioEligible,
        PlayerPawnsArriveMethod method,
        bool startTileIsSurface,
        bool odysseyGravshipStart,
        bool hasOrbitalOrForcedMapParts = false)
    {
        if (mode == ExpeditionStartMode.Disabled)
        {
            return false;
        }

        if (!scenarioEligible || !startTileIsSurface || odysseyGravshipStart || hasOrbitalOrForcedMapParts)
        {
            return false;
        }

        return mode switch
        {
            ExpeditionStartMode.ScenarioDefault => method == PlayerPawnsArriveMethod.DropPods,
            ExpeditionStartMode.ForceExpedition => method is PlayerPawnsArriveMethod.DropPods or PlayerPawnsArriveMethod.Standing,
            _ => false
        };
    }

    public static ExpeditionTheme ResolveTheme(ExpeditionTheme? explicitTheme, PlayerPawnsArriveMethod method)
    {
        if (explicitTheme.HasValue)
        {
            return explicitTheme.Value;
        }

        return method == PlayerPawnsArriveMethod.Standing
            ? ExpeditionTheme.Tribal
            : ExpeditionTheme.Spacer;
    }

    public static string GetClaimItemDefName(ExpeditionTheme theme) => theme switch
    {
        ExpeditionTheme.Tribal => ClaimStandardDefName,
        ExpeditionTheme.Industrial => ClaimMarkerDefName,
        _ => ColonyBeaconDefName
    };

    public static DefModExtension_ExpeditionStart? TryResolveScenarioExtension(Scenario? scenario)
    {
        if (scenario == null)
        {
            return null;
        }

        List<ScenarioDef>? defs = DefDatabase<ScenarioDef>.AllDefsListForReading;
        if (defs == null)
        {
            return null;
        }

        for (int i = 0; i < defs.Count; i++)
        {
            ScenarioDef def = defs[i];
            if (def?.scenario != null &&
                (ReferenceEquals(def.scenario, scenario) ||
                 string.Equals(def.scenario.name, scenario.name, StringComparison.OrdinalIgnoreCase)))
            {
                return def.GetModExtension<DefModExtension_ExpeditionStart>();
            }
        }

        return null;
    }

    public static bool IsSettlementLimitReachedExcludingProvisional(
        int totalPlayerSettlements,
        bool hasActiveProvisionalSettlement,
        int maxColonies)
    {
        int counted = hasActiveProvisionalSettlement
            ? Math.Max(0, totalPlayerSettlements - 1)
            : Math.Max(0, totalPlayerSettlements);
        return counted >= Math.Max(1, maxColonies);
    }

    public static bool IsOrbitalOrForcedMapPartTypeName(string? typeName)
    {
        if (string.IsNullOrEmpty(typeName))
        {
            return false;
        }

        // Note: ScenPart_PlanetLayer is inherited by ScenarioBase on all standard RimWorld 1.7 + Odyssey
        // scenarios simply to register the Orbit planet layer; actual orbital starts are identified by
        // ScenPart_ForcedMap, Gravship arrival, non-surface start tile, or DefModExtension_ExpeditionStart.
        return typeName.Contains("ForcedMap", StringComparison.OrdinalIgnoreCase) ||
               typeName.Contains("Gravship", StringComparison.OrdinalIgnoreCase) ||
               typeName.Contains("SaveOurShip", StringComparison.OrdinalIgnoreCase) ||
               typeName.Contains("SOS2", StringComparison.OrdinalIgnoreCase);
    }

    public static bool HasOrbitalOrForcedMapParts(Scenario? scenario)
    {
        if (scenario == null)
        {
            return false;
        }

        foreach (ScenPart part in scenario.AllParts)
        {
            if (part == null)
            {
                continue;
            }

            if (IsOrbitalOrForcedMapPartTypeName(part.GetType().Name))
            {
                return true;
            }
        }

        return false;
    }
}
