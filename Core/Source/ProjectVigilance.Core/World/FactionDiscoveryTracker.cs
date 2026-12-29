using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using ProjectVigilance.Core.Localization;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace ProjectVigilance.Geoscape.World;

/// <summary>
/// WorldComponent managing epistemic faction discovery state for the player.
/// Conceals unknown planetary factions from diplomacy, world inspect panes, and comms consoles
/// until first physical contact, intelligence telemetry, or radar classification.
/// </summary>
public class FactionDiscoveryTracker : WorldComponent
{
    private readonly HashSet<int> discoveredFactionLoadIds = new();
    private List<int>? exposedFactionIds;
    private bool pendingLegacyMigration;

    [ThreadStatic]
    private static FactionDiscoveryTracker? testInstance;
    private static FactionDiscoveryTracker? cachedInstance;

    /// <summary>
    /// Soft hook registered by Geoscape to query whether epistemic faction discovery is active.
    /// When null or returning false (e.g. Omniscient mode or setting disabled), all factions evaluate as discovered.
    /// </summary>
    public static Func<bool>? IsEpistemicDiscoveryActiveHook;

    /// <summary>
    /// Optional resolver hook used during headless reference assembly testing where property getters have no method bodies.
    /// </summary>
    public static Func<Faction, string>? FactionNameResolverOverride;

    /// <summary>
    /// Invoked whenever a faction is first discovered by the player.
    /// Parameters: (Faction discoveredFaction, string? discoverySource).
    /// </summary>
    public static event Action<Faction, string?>? OnFactionDiscovered;

    public static FactionDiscoveryTracker? Instance
    {
        get
        {
            if (testInstance != null) return testInstance;
            RimWorld.Planet.World? currentWorld = Find.World;
            if (currentWorld == null) return null;
            if (cachedInstance == null || cachedInstance.world != currentWorld)
            {
                cachedInstance = currentWorld.GetComponent<FactionDiscoveryTracker>();
            }
            return cachedInstance;
        }
        set
        {
            testInstance = value;
            if (value == null)
            {
                cachedInstance = null;
            }
        }
    }

    /// <summary>
    /// Clears test overrides and resets all static caches and event subscriptions.
    /// Used by test fixtures and world reload hooks.
    /// </summary>
    public static void ResetStaticState()
    {
        testInstance = null;
        cachedInstance = null;
        IsEpistemicDiscoveryActiveHook = null;
        FactionNameResolverOverride = null;
        OnFactionDiscovered = null;
    }

    public bool PendingLegacyMigration
    {
        get => pendingLegacyMigration;
        internal set => pendingLegacyMigration = value;
    }

    public int DiscoveredFactionCount => discoveredFactionLoadIds.Count;

    public IReadOnlyCollection<int> DiscoveredFactionLoadIds => discoveredFactionLoadIds;

    public FactionDiscoveryTracker(RimWorld.Planet.World world) : base(world)
    {
    }

    public FactionDiscoveryTracker() : base(null!)
    {
    }

    /// <summary>
    /// Checks if a faction has been discovered by the player.
    /// Player faction, null factions, and hidden engine factions always evaluate as discovered.
    /// </summary>
    public bool IsDiscovered(Faction? faction)
    {
        if (faction == null)
        {
            return true;
        }

        if (faction.def?.isPlayer == true)
        {
            return true;
        }

        if (faction.def?.hidden == true)
        {
            return true;
        }

        if (IsEpistemicDiscoveryActiveHook != null && !IsEpistemicDiscoveryActiveHook())
        {
            return true;
        }

        return discoveredFactionLoadIds.Contains(faction.loadID);
    }

    /// <summary>
    /// Marks a faction as discovered by the player.
    /// Returns true if newly discovered, or false if already known or ineligible.
    /// </summary>
    public bool Discover(Faction? faction, string? source = null)
    {
        if (faction == null || faction.def?.isPlayer == true)
        {
            return false;
        }

        if (discoveredFactionLoadIds.Add(faction.loadID))
        {
            OnFactionDiscovered?.Invoke(faction, source);
            return true;
        }

        return false;
    }

    /// <summary>
    /// Clears discovery status for a specific faction (used for debug and automated testing).
    /// </summary>
    public bool Undiscover(Faction? faction)
    {
        if (faction == null)
        {
            return false;
        }

        return discoveredFactionLoadIds.Remove(faction.loadID);
    }

    /// <summary>
    /// Discovers all non-player visible factions in the provided collection.
    /// </summary>
    public void DiscoverAll(IEnumerable<Faction>? factions)
    {
        if (factions == null)
        {
            return;
        }

        foreach (Faction faction in factions)
        {
            Discover(faction, "bulk_discovery");
        }
    }

    /// <summary>
    /// Resets all tracked discoveries.
    /// </summary>
    public void Reset()
    {
        discoveredFactionLoadIds.Clear();
    }

    /// <summary>
    /// Returns the faction's real name if discovered, or a generic archetype string (e.g. "Unknown Civil Outlander Union")
    /// if currently uncontacted.
    /// </summary>
    public string GetFactionDisplayName(Faction? faction)
    {
        if (faction == null)
        {
            return string.Empty;
        }

        if (IsDiscovered(faction))
        {
            if (FactionNameResolverOverride != null)
            {
                return FactionNameResolverOverride(faction);
            }

            return faction.Name;
        }

        string? archetype = null;
        if (FactionNameResolverOverride != null)
        {
            archetype = faction.def?.label;
        }
        else
        {
            archetype = faction.def?.LabelCap.ToString();
        }

        archetype = !string.IsNullOrEmpty(archetype)
            ? archetype
            : VigilanceLoc.Tr("PV_Faction_DefaultArchetype", "Faction");

        string template = VigilanceLoc.Tr("PV_Faction_Undiscovered_Archetype", "Unknown {0}");
        return string.Format(template, archetype);
    }

    public override void FinalizeInit(bool fromLoad)
    {
        base.FinalizeInit(fromLoad);

        if (fromLoad && pendingLegacyMigration)
        {
            PerformLegacySaveMigration();
            pendingLegacyMigration = false;
        }
    }

    /// <summary>
    /// Performs one-time migration for pre-1.7 legacy saves lacking epistemic faction discovery data.
    /// Discovers all existing non-player, non-hidden visible factions and logs a warning.
    /// </summary>
    public void PerformLegacySaveMigration(FactionManager? factionManager = null)
    {
        factionManager ??= Find.FactionManager;
        if (factionManager == null)
        {
            return;
        }

        try
        {
            Log.Warning("[Project Vigilance] Pre-1.7 legacy save detected lacking epistemic faction discovery data. Automatically discovering all visible factions for backwards compatibility.");
        }
        catch
        {
            // Headless test runners may lack Brutal.Core.Strings
        }

        List<Faction> factions = factionManager.AllFactionsListForReading;
        if (factions == null)
        {
            return;
        }

        for (int i = 0; i < factions.Count; i++)
        {
            Faction f = factions[i];
            if (f != null && f.def?.isPlayer != true && f.def?.hidden != true)
            {
                Discover(f, "legacy_save_migration");
            }
        }
    }

    public override void ExposeData()
    {
        base.ExposeData();

        if (Scribe.mode == LoadSaveMode.Saving)
        {
            exposedFactionIds = discoveredFactionLoadIds.ToList();
        }

        Scribe_Collections.Look(ref exposedFactionIds, "discoveredFactionLoadIds", LookMode.Value);

        if (Scribe.mode == LoadSaveMode.LoadingVars)
        {
            if (exposedFactionIds == null)
            {
                pendingLegacyMigration = true;
            }
        }

        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            discoveredFactionLoadIds.Clear();
            if (exposedFactionIds != null)
            {
                for (int i = 0; i < exposedFactionIds.Count; i++)
                {
                    discoveredFactionLoadIds.Add(exposedFactionIds[i]);
                }
            }
            else
            {
                pendingLegacyMigration = true;
            }
        }
    }
}
