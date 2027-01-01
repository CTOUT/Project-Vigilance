using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ProjectVigilance.Geoscape.Patches;
using ProjectVigilance.Geoscape.World;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace Geoscape.Tests;

[TestClass]
[DoNotParallelize]
public sealed class FactionDiscoveryTrackerTests : GeoscapeTestBase
{
    private FactionDiscoveryTracker tracker = null!;
    private static readonly Dictionary<int, string> testFactionNames = new();

    private static Faction MakeTestFaction(int loadId, bool isPlayer = false, bool hidden = false, string? name = null, string? defLabel = null)
    {
        Faction f = (Faction)RuntimeHelpers.GetUninitializedObject(typeof(Faction));
        FactionDef def = (FactionDef)RuntimeHelpers.GetUninitializedObject(typeof(FactionDef));
        def.isPlayer = isPlayer;
        def.hidden = hidden;
        def.label = defLabel ?? (isPlayer ? "colony" : "pirates");
        f.def = def;
        f.loadID = loadId;
        string factionName = name ?? (isPlayer ? "Player Colony" : $"Test Faction {loadId}");
        testFactionNames[loadId] = factionName;
        AccessTools.Field(typeof(Faction), "name")?.SetValue(f, factionName);
        return f;
    }

    [TestInitialize]
    public override void Setup()
    {
        var prefsField = typeof(Prefs).GetField("data", BindingFlags.Static | BindingFlags.NonPublic);
        if (prefsField != null && prefsField.GetValue(null) == null)
        {
            var prefsDataType = typeof(Prefs).Assembly.GetType("Verse.PrefsData");
            if (prefsDataType != null)
            {
                prefsField.SetValue(null, Activator.CreateInstance(prefsDataType));
            }
        }

        if (LanguageDatabase.activeLanguage == null)
        {
            var lang = (LoadedLanguage)RuntimeHelpers.GetUninitializedObject(typeof(LoadedLanguage));
            AccessTools.Field(typeof(LoadedLanguage), "folderName")?.SetValue(lang, "English");
            AccessTools.Field(typeof(LoadedLanguage), "dataIsLoaded")?.SetValue(lang, true);
            var dictField = AccessTools.Field(typeof(LoadedLanguage), "keyedReplacements");
            if (dictField != null)
            {
                dictField.SetValue(lang, Activator.CreateInstance(dictField.FieldType));
            }

            var infoField = typeof(LoadedLanguage).GetField("info");
            if (infoField != null)
            {
                infoField.SetValue(lang, Activator.CreateInstance(infoField.FieldType));
            }

            LanguageDatabase.activeLanguage = lang;
        }

        tracker = (FactionDiscoveryTracker)RuntimeHelpers.GetUninitializedObject(typeof(FactionDiscoveryTracker));
        AccessTools.Field(typeof(FactionDiscoveryTracker), "discoveredFactionLoadIds")?.SetValue(tracker, new HashSet<int>());
        FactionDiscoveryTracker.Instance = tracker;
        FactionDiscoveryTracker.IsEpistemicDiscoveryActiveHook = () => true;
        FactionDiscoveryTracker.FactionNameResolverOverride = f => testFactionNames.TryGetValue(f.loadID, out string? n) ? n : "Test Faction";
    }

    [TestCleanup]
    public override void Cleanup()
    {
        FactionDiscoveryTracker.ResetStaticState();
        testFactionNames.Clear();
    }

    [TestMethod]
    public void InitialState_PlayerFaction_AlwaysDiscovered()
    {
        Faction playerFaction = MakeTestFaction(1, isPlayer: true, name: "Player Settlement");

        Assert.IsTrue(tracker.IsDiscovered(playerFaction), "Player faction must always be discovered by default.");
    }

    [TestMethod]
    public void InitialState_NullOrHiddenFaction_EvaluatesAsDiscovered()
    {
        Assert.IsTrue(tracker.IsDiscovered(null), "Null faction must evaluate safely as discovered.");

        Faction hiddenFaction = MakeTestFaction(2, hidden: true, name: "Insect Hive");

        Assert.IsTrue(tracker.IsDiscovered(hiddenFaction), "Hidden engine factions (Insects, Mechanoids) must evaluate as discovered.");
    }

    [TestMethod]
    public void InitialState_NpcFaction_UndiscoveredByDefault()
    {
        Faction npc = MakeTestFaction(42, name: "The Red Corsairs");

        Assert.IsFalse(tracker.IsDiscovered(npc), "Uncontacted NPC faction must not be discovered initially.");
        Assert.AreEqual(0, tracker.DiscoveredFactionCount);
    }

    [TestMethod]
    public void Discover_NpcFaction_MarksAsDiscoveredAndFiresEvent()
    {
        Faction npc = MakeTestFaction(101, name: "New Haven Coalition", defLabel: "civil outlander");

        Faction? eventFaction = null;
        string? eventSource = null;
        Action<Faction, string?> handler = (f, src) =>
        {
            eventFaction = f;
            eventSource = src;
        };

        FactionDiscoveryTracker.OnFactionDiscovered += handler;
        try
        {
            bool newlyDiscovered = tracker.Discover(npc, "radio_contact");

            Assert.IsTrue(newlyDiscovered, "First discovery of an uncontacted faction must return true.");
            Assert.IsTrue(tracker.IsDiscovered(npc), "Faction must now evaluate as discovered.");
            Assert.AreEqual(1, tracker.DiscoveredFactionCount);
            Assert.AreSame(npc, eventFaction, "OnFactionDiscovered must pass the discovered faction.");
            Assert.AreEqual("radio_contact", eventSource, "OnFactionDiscovered must pass the source reason.");
        }
        finally
        {
            FactionDiscoveryTracker.OnFactionDiscovered -= handler;
        }
    }

    [TestMethod]
    public void Discover_DuplicateCall_ReturnsFalseAndDoesNotReinvokeEvent()
    {
        Faction npc = MakeTestFaction(55, name: "Corsairs");

        int eventCount = 0;
        Action<Faction, string?> handler = (_, _) => eventCount++;
        FactionDiscoveryTracker.OnFactionDiscovered += handler;

        try
        {
            Assert.IsTrue(tracker.Discover(npc, "first_contact"));
            Assert.AreEqual(1, eventCount);

            bool secondResult = tracker.Discover(npc, "second_contact");
            Assert.IsFalse(secondResult, "Discovering an already-known faction must return false.");
            Assert.AreEqual(1, eventCount, "Event must not be re-invoked for already-discovered factions.");
        }
        finally
        {
            FactionDiscoveryTracker.OnFactionDiscovered -= handler;
        }
    }

    [TestMethod]
    public void Undiscover_RemovesFactionFromDiscoveredSet()
    {
        Faction npc = MakeTestFaction(77, name: "Wild Oak Tribe");

        tracker.Discover(npc);
        Assert.IsTrue(tracker.IsDiscovered(npc));

        bool removed = tracker.Undiscover(npc);
        Assert.IsTrue(removed, "Undiscover must return true for previously discovered factions.");
        Assert.IsFalse(tracker.IsDiscovered(npc), "Faction must no longer be discovered.");
        Assert.AreEqual(0, tracker.DiscoveredFactionCount);
    }

    [TestMethod]
    public void DiscoverAll_DiscoversMultipleFactions()
    {
        Faction f1 = MakeTestFaction(10, name: "Bandits A");
        Faction f2 = MakeTestFaction(20, name: "Town B");

        tracker.DiscoverAll(new[] { f1, f2 });

        Assert.IsTrue(tracker.IsDiscovered(f1));
        Assert.IsTrue(tracker.IsDiscovered(f2));
        Assert.AreEqual(2, tracker.DiscoveredFactionCount);
    }

    [TestMethod]
    public void Reset_ClearsAllTrackedDiscoveries()
    {
        Faction f1 = MakeTestFaction(10, name: "Bandits A");

        tracker.Discover(f1);
        Assert.AreEqual(1, tracker.DiscoveredFactionCount);

        tracker.Reset();
        Assert.AreEqual(0, tracker.DiscoveredFactionCount);
        Assert.IsFalse(tracker.IsDiscovered(f1));
    }

    [TestMethod]
    public void SoftHook_WhenDisabled_AllFactionsEvaluateAsDiscovered()
    {
        Faction npc = MakeTestFaction(99, name: "Ghost Raiders");

        Assert.IsFalse(tracker.IsDiscovered(npc), "Must be undiscovered when hook returns true.");

        FactionDiscoveryTracker.IsEpistemicDiscoveryActiveHook = () => false;

        Assert.IsTrue(tracker.IsDiscovered(npc), "When epistemic discovery is disabled, all factions must evaluate as discovered.");
    }

    [TestMethod]
    public void GetFactionDisplayName_WhenUndiscovered_ReturnsGenericArchetype()
    {
        Faction npc = MakeTestFaction(12, name: "The Obsidian Fleet", defLabel: "pirates");

        string label = tracker.GetFactionDisplayName(npc);

        Assert.IsFalse(label.Contains("The Obsidian Fleet"), "Undiscovered faction display name must not reveal true name.");
        Assert.IsTrue(label.Contains("pirates") || label.Contains("Unknown"), $"Label should contain archetype or 'Unknown': {label}");
    }

    [TestMethod]
    public void GetFactionDisplayName_WhenDiscovered_ReturnsRealFactionName()
    {
        Faction npc = MakeTestFaction(12, name: "The Obsidian Fleet");

        tracker.Discover(npc);

        string label = tracker.GetFactionDisplayName(npc);
        Assert.AreEqual("The Obsidian Fleet", label, "Discovered faction display name must return the real faction name.");
    }

    [TestMethod]
    public void FactionManager_AllFactionsVisibleInViewOrder_Patch_FiltersUndiscoveredFactions()
    {
        Faction player = MakeTestFaction(1, isPlayer: true, name: "Player");
        Faction discoveredNpc = MakeTestFaction(2, name: "Allied Town");
        tracker.Discover(discoveredNpc);

        Faction hiddenNpc = MakeTestFaction(3, name: "Secret Pirates");

        IEnumerable<Faction> rawList = new List<Faction> { player, discoveredNpc, hiddenNpc };

        FactionEpistemicDiscoveryPatches.FactionManager_AllFactionsVisibleInViewOrder_Patch
            .Postfix(ref rawList);

        var filtered = rawList.ToList();

        Assert.AreEqual(2, filtered.Count, "Undiscovered faction must be filtered from view order.");
        Assert.IsTrue(filtered.Contains(player), "Player faction must remain in view order.");
        Assert.IsTrue(filtered.Contains(discoveredNpc), "Discovered faction must remain in view order.");
        Assert.IsFalse(filtered.Contains(hiddenNpc), "Undiscovered faction must NOT be in view order.");
    }

    [TestMethod]
    public void Building_CommsConsole_GetCommTargets_Patch_FiltersUndiscoveredFactions()
    {
        Faction discoveredNpc = MakeTestFaction(10, name: "Known Colony");
        tracker.Discover(discoveredNpc);

        Faction hiddenNpc = MakeTestFaction(20, name: "Unknown Pirates");

        List<ICommunicable> rawTargets = new() { discoveredNpc, hiddenNpc };

        var filtered = FactionEpistemicDiscoveryPatches.Building_CommsConsole_GetCommTargets_Patch
            .Postfix(rawTargets)
            .ToList();

        Assert.AreEqual(1, filtered.Count);
        Assert.IsTrue(filtered.Contains(discoveredNpc));
        Assert.IsFalse(filtered.Contains(hiddenNpc));
    }

    [TestMethod]
    public void LegacySaveMigration_WhenMissingDiscoveredTag_FlagSetsAndMigratesVisibleFactions()
    {
        Faction npc1 = MakeTestFaction(101, name: "Legacy Allied Outlanders");
        Faction npc2 = MakeTestFaction(102, name: "Legacy Hostile Pirates");
        Faction player = MakeTestFaction(1, isPlayer: true, name: "Player Colony");
        Faction hidden = MakeTestFaction(2, hidden: true, name: "Mechanoids");

        FactionManager factionManager = (FactionManager)RuntimeHelpers.GetUninitializedObject(typeof(FactionManager));
        AccessTools.Field(typeof(FactionManager), "allFactions")?.SetValue(factionManager, new List<Faction> { player, npc1, npc2, hidden });

        // Simulate Scribe load where <discoveredFactionLoadIds> tag was missing (exposedFactionIds == null)
        tracker.PendingLegacyMigration = true;

        Assert.IsFalse(tracker.IsDiscovered(npc1), "Should not be discovered prior to migration.");
        Assert.IsFalse(tracker.IsDiscovered(npc2), "Should not be discovered prior to migration.");

        tracker.PerformLegacySaveMigration(factionManager);

        Assert.IsTrue(tracker.IsDiscovered(npc1), "Visible non-player faction 1 must be discovered by migration.");
        Assert.IsTrue(tracker.IsDiscovered(npc2), "Visible non-player faction 2 must be discovered by migration.");
        Assert.AreEqual(2, tracker.DiscoveredFactionCount);
    }

    [TestMethod]
    public void Settlement_GetInspectString_Patch_MasksUndiscoveredFactionName()
    {
        Faction npc = MakeTestFaction(42, name: "The Iron Claw", defLabel: "pirates");
        Settlement settlement;
        try
        {
            settlement = (Settlement)RuntimeHelpers.GetUninitializedObject(typeof(Settlement));
            AccessTools.Field(typeof(WorldObject), "factionInt")?.SetValue(settlement, npc);
        }
        catch (Exception ex) when (ex is TargetInvocationException || ex is TypeInitializationException)
        {
            Assert.Inconclusive("WorldObject initialization requires Brutal.Core.Strings runtime dependency: " + ex.Message);
            return;
        }

        string inspectString = "Faction: The Iron Claw\nRelationship: Hostile (-100)";
        FactionEpistemicDiscoveryPatches.Settlement_GetInspectString_Patch.Postfix(settlement, ref inspectString);

        Assert.IsFalse(inspectString.Contains("The Iron Claw"), "Undiscovered faction name must be masked in inspect string.");
        Assert.IsTrue(inspectString.Contains("Unknown pirates"), "Inspect string must contain masked archetype.");

        tracker.Discover(npc);
        string discoveredInspectString = "Faction: The Iron Claw\nRelationship: Hostile (-100)";
        FactionEpistemicDiscoveryPatches.Settlement_GetInspectString_Patch.Postfix(settlement, ref discoveredInspectString);

        Assert.IsTrue(discoveredInspectString.Contains("The Iron Claw"), "Discovered faction name must remain in inspect string.");
    }

    [TestMethod]
    public void Settlement_Label_Patch_MasksUndiscoveredFactionName()
    {
        Faction npc = MakeTestFaction(42, name: "The Iron Claw", defLabel: "pirates");
        Settlement settlement;
        try
        {
            settlement = (Settlement)RuntimeHelpers.GetUninitializedObject(typeof(Settlement));
            AccessTools.Field(typeof(WorldObject), "factionInt")?.SetValue(settlement, npc);
        }
        catch (Exception ex) when (ex is TargetInvocationException || ex is TypeInitializationException)
        {
            Assert.Inconclusive("WorldObject initialization requires Brutal.Core.Strings runtime dependency: " + ex.Message);
            return;
        }

        string label = "The Iron Claw Outpost";
        FactionEpistemicDiscoveryPatches.Settlement_Label_Patch.Postfix(settlement, ref label);

        Assert.IsFalse(label.Contains("The Iron Claw"), "Undiscovered faction name must be masked in settlement label.");
        Assert.IsTrue(label.Contains("Unknown pirates"), "Settlement label must contain masked archetype.");

        tracker.Discover(npc);
        string discoveredLabel = "The Iron Claw Outpost";
        FactionEpistemicDiscoveryPatches.Settlement_Label_Patch.Postfix(settlement, ref discoveredLabel);

        Assert.AreEqual("The Iron Claw Outpost", discoveredLabel, "Discovered settlement label must remain unchanged.");
    }

    [TestMethod]
    public void Faction_TryOpenComms_Patch_DiscoversNpcFaction()
    {
        Faction npc = MakeTestFaction(88, name: "Deep Space Miners");

        Assert.IsFalse(tracker.IsDiscovered(npc));

        FactionEpistemicDiscoveryPatches.Faction_TryOpenComms_Patch.Postfix(npc);

        Assert.IsTrue(tracker.IsDiscovered(npc), "Opening comms must mark faction as discovered.");
    }

    [TestMethod]
    public void CaravanArrivalAction_VisitSettlement_Arrived_Patch_DiscoversSettlementFaction()
    {
        Faction playerFaction = MakeTestFaction(1, isPlayer: true, name: "Player");
        Faction npc = MakeTestFaction(33, name: "Sun Valley Union");

        Settlement settlement;
        Caravan playerCaravan;
        try
        {
            settlement = (Settlement)RuntimeHelpers.GetUninitializedObject(typeof(Settlement));
            AccessTools.Field(typeof(WorldObject), "factionInt")?.SetValue(settlement, npc);

            playerCaravan = (Caravan)RuntimeHelpers.GetUninitializedObject(typeof(Caravan));
            AccessTools.Field(typeof(WorldObject), "factionInt")?.SetValue(playerCaravan, playerFaction);
        }
        catch (Exception ex) when (ex is TargetInvocationException || ex is TypeInitializationException)
        {
            Assert.Inconclusive("WorldObject initialization requires Brutal.Core.Strings runtime dependency: " + ex.Message);
            return;
        }

        Assert.IsFalse(tracker.IsDiscovered(npc));

        FactionEpistemicDiscoveryPatches.CaravanArrivalAction_VisitSettlement_Arrived_Patch.Postfix(settlement, playerCaravan);

        Assert.IsTrue(tracker.IsDiscovered(npc), "Caravan visiting settlement must discover settlement's faction.");
    }

    [TestMethod]
    public void CaravanArrivalAction_AttackSettlement_Arrived_Patch_DiscoversSettlementFaction()
    {
        Faction playerFaction = MakeTestFaction(1, isPlayer: true, name: "Player");
        Faction npc = MakeTestFaction(44, name: "Blood Raiders");

        Settlement settlement;
        Caravan playerCaravan;
        try
        {
            settlement = (Settlement)RuntimeHelpers.GetUninitializedObject(typeof(Settlement));
            AccessTools.Field(typeof(WorldObject), "factionInt")?.SetValue(settlement, npc);

            playerCaravan = (Caravan)RuntimeHelpers.GetUninitializedObject(typeof(Caravan));
            AccessTools.Field(typeof(WorldObject), "factionInt")?.SetValue(playerCaravan, playerFaction);
        }
        catch (Exception ex) when (ex is TargetInvocationException || ex is TypeInitializationException)
        {
            Assert.Inconclusive("WorldObject initialization requires Brutal.Core.Strings runtime dependency: " + ex.Message);
            return;
        }

        Assert.IsFalse(tracker.IsDiscovered(npc));

        FactionEpistemicDiscoveryPatches.CaravanArrivalAction_AttackSettlement_Arrived_Patch.Postfix(settlement, playerCaravan);

        Assert.IsTrue(tracker.IsDiscovered(npc), "Caravan attacking settlement must discover settlement's faction.");
    }

    [TestMethod]
    public void CaravanArrivalAction_OfferGiftsAndTrade_DiscoverSettlementFaction()
    {
        Faction playerFaction = MakeTestFaction(1, isPlayer: true, name: "Player");
        Faction giftNpc = MakeTestFaction(55, name: "Rough Pig Union");
        Faction tradeNpc = MakeTestFaction(56, name: "Outlander Traders");

        Settlement giftSettlement;
        Settlement tradeSettlement;
        Caravan playerCaravan;
        try
        {
            giftSettlement = (Settlement)RuntimeHelpers.GetUninitializedObject(typeof(Settlement));
            AccessTools.Field(typeof(WorldObject), "factionInt")?.SetValue(giftSettlement, giftNpc);

            tradeSettlement = (Settlement)RuntimeHelpers.GetUninitializedObject(typeof(Settlement));
            AccessTools.Field(typeof(WorldObject), "factionInt")?.SetValue(tradeSettlement, tradeNpc);

            playerCaravan = (Caravan)RuntimeHelpers.GetUninitializedObject(typeof(Caravan));
            AccessTools.Field(typeof(WorldObject), "factionInt")?.SetValue(playerCaravan, playerFaction);
        }
        catch (Exception ex) when (ex is TargetInvocationException || ex is TypeInitializationException)
        {
            Assert.Inconclusive("WorldObject initialization requires Brutal.Core.Strings runtime dependency: " + ex.Message);
            return;
        }

        Assert.IsFalse(tracker.IsDiscovered(giftNpc));
        FactionEpistemicDiscoveryPatches.CaravanArrivalAction_OfferGifts_Arrived_Patch.Postfix(giftSettlement, playerCaravan);
        Assert.IsTrue(tracker.IsDiscovered(giftNpc), "Offering gifts to a settlement must discover its faction.");

        Assert.IsFalse(tracker.IsDiscovered(tradeNpc));
        FactionEpistemicDiscoveryPatches.CaravanArrivalAction_Trade_Arrived_Patch.Postfix(tradeSettlement, playerCaravan);
        Assert.IsTrue(tracker.IsDiscovered(tradeNpc), "Trading with a settlement must discover its faction.");
    }

    [TestMethod]
    public void IncidentWorker_Raid_TryExecuteWorker_Patch_DiscoversAttackingFactionOnSuccess()
    {
        Faction npc = MakeTestFaction(77, name: "Hostile Raider Clan");
        IncidentParms parms = new() { faction = npc };

        Assert.IsFalse(tracker.IsDiscovered(npc));

        // When raid does not execute (__result = false), faction should not be discovered
        FactionEpistemicDiscoveryPatches.IncidentWorker_Raid_TryExecuteWorker_Patch.Postfix(false, parms);
        Assert.IsFalse(tracker.IsDiscovered(npc), "Unexecuted raid must not trigger discovery.");

        // When raid succeeds (__result = true), faction must be discovered
        FactionEpistemicDiscoveryPatches.IncidentWorker_Raid_TryExecuteWorker_Patch.Postfix(true, parms);
        Assert.IsTrue(tracker.IsDiscovered(npc), "Executed raid must trigger discovery.");
    }

    [TestMethod]
    public void FactionManager_AllFactionsInViewOrder_FiltersOnlyInsideFactionUI()
    {
        Faction player = MakeTestFaction(1, isPlayer: true, name: "Player");
        Faction known = MakeTestFaction(20, name: "Known Union");
        Faction unknown = MakeTestFaction(21, name: "Hidden Syndicate");
        tracker.Discover(known, "test");

        List<Faction> all = new() { player, known, unknown };

        // Outside Factions tab: unfiltered (preserves dev tools & techprint queries)
        IEnumerable<Faction> outside = all;
        FactionEpistemicDiscoveryPatches.FactionManager_AllFactionsInViewOrder_Patch.Postfix(ref outside);
        Assert.AreEqual(3, outside.Count(), "AllFactionsInViewOrder must not filter outside FactionUIUtility.DoWindowContents.");

        // Inside Factions tab: undiscovered faction removed
        FactionEpistemicDiscoveryPatches.FactionUIUtility_DoWindowContents_Patch.Prefix(out bool prevState);
        try
        {
            IEnumerable<Faction> inside = all;
            FactionEpistemicDiscoveryPatches.FactionManager_AllFactionsInViewOrder_Patch.Postfix(ref inside);
            List<Faction> result = inside.ToList();
            Assert.AreEqual(2, result.Count, "AllFactionsInViewOrder must hide undiscovered factions inside FactionUIUtility.");
            CollectionAssert.Contains(result, player);
            CollectionAssert.Contains(result, known);
            CollectionAssert.DoesNotContain(result, unknown);
        }
        finally
        {
            FactionEpistemicDiscoveryPatches.FactionUIUtility_DoWindowContents_Patch.Finalizer(prevState);
        }

        // Restored after Finalizer
        IEnumerable<Faction> after = all;
        FactionEpistemicDiscoveryPatches.FactionManager_AllFactionsInViewOrder_Patch.Postfix(ref after);
        Assert.AreEqual(3, after.Count(), "Filter scope must reset cleanly after Finalizer.");
    }

    [TestMethod]
    public void CountEnemyFactions_SeparatesKnownAndUnknownRivals()
    {
        Faction player = MakeTestFaction(1, isPlayer: true, name: "Player");
        Faction subject = MakeTestFaction(10, name: "Gentle Tribe");
        Faction knownEnemy = MakeTestFaction(11, name: "Known Pirates");
        Faction unknownEnemyA = MakeTestFaction(12, name: "Unknown Raider A");
        Faction unknownEnemyB = MakeTestFaction(13, name: "Unknown Raider B");
        Faction hiddenEnemy = MakeTestFaction(14, hidden: true, name: "Mechanoids");

        tracker.Discover(subject, "test");
        tracker.Discover(knownEnemy, "test");

        // Populate relations list so HostileTo returns true without full world init
        AddHostileRelation(subject, knownEnemy);
        AddHostileRelation(subject, unknownEnemyA);
        AddHostileRelation(subject, unknownEnemyB);
        AddHostileRelation(subject, hiddenEnemy);

        List<Faction> all = new() { player, subject, knownEnemy, unknownEnemyA, unknownEnemyB, hiddenEnemy };
        FactionEpistemicDiscoveryPatches.CountEnemyFactions(subject, all, tracker, out int known, out int unknown);

        Assert.AreEqual(1, known, "Should count 1 discovered enemy.");
        Assert.AreEqual(2, unknown, "Should count 2 undiscovered visible enemies (excluding player and hidden factions).");
    }

    [TestMethod]
    public void IncursionEncounter_DiscoversFactionViaLifecycleEvent()
    {
        Faction npc = MakeTestFaction(88, name: "Waster Corsairs");
        WorldObject_Incursion incursion;
        try
        {
            incursion = (WorldObject_Incursion)RuntimeHelpers.GetUninitializedObject(typeof(WorldObject_Incursion));
            AccessTools.Field(typeof(WorldObject), "factionInt")?.SetValue(incursion, npc);
        }
        catch (Exception ex) when (ex is TargetInvocationException || ex is TypeInitializationException)
        {
            Assert.Inconclusive("WorldObject initialization requires Brutal.Core.Strings runtime dependency: " + ex.Message);
            return;
        }

        ProjectVigilance.Geoscape.GeoscapeMod.RegisterModuleHooks();
        Assert.IsFalse(tracker.IsDiscovered(npc));

        IncursionInterceptionUtility.Notify_AmbushSprung(incursion, null);
        Assert.IsTrue(tracker.IsDiscovered(npc), "Springing an ambush on an incursion must discover its faction.");
    }

    private static void AddHostileRelation(Faction a, Faction b)
    {
        FieldInfo? relField = AccessTools.Field(typeof(Faction), "relations");
        if (relField == null)
        {
            return;
        }

        if (relField.GetValue(a) is not List<FactionRelation> listA)
        {
            listA = new List<FactionRelation>();
            relField.SetValue(a, listA);
        }

        if (relField.GetValue(b) is not List<FactionRelation> listB)
        {
            listB = new List<FactionRelation>();
            relField.SetValue(b, listB);
        }

        listA.Add(new FactionRelation { other = b, kind = FactionRelationKind.Hostile, baseGoodwill = -80 });
        listB.Add(new FactionRelation { other = a, kind = FactionRelationKind.Hostile, baseGoodwill = -80 });
    }
}
