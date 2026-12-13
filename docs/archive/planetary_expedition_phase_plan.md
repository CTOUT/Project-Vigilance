# Planetary Expedition Phase & Orbital Landing Reserves

## Goal Description

Under Fog of War the player currently picks (or is dropped on) a permanent home tile blind, with the entire starting loadout (steel, components, food, weapons) on the map from tick 0. The Milestone 1.6 roadmap item replaces that with the **Civilization Settler Paradigm**:

$$\text{Landfall} \rightarrow \text{Survey Party} \rightarrow \text{Stake Colony Claim} \rightarrow \text{Orbital Cargo Drop}$$

- Colonists land with a **light expedition kit** only.
- Heavy scenario cargo is held in an off-map **Orbital Landing Reserve**.
- A deployable **Colony Beacon** converts a surveyed tile into the permanent colony and calls down the reserve by drop pod.
- Opt-in via `ExpeditionStartMode` (`Disabled` / `ScenarioDefault` / `ForceExpedition`), automatically bypassing orbital / gravship / SOS2 starts.

Target module: **Geoscape** (owns start flow, settlement lifecycle and Mod Settings; must work without `Orbital`).

## Key Research Finding — Engine Constraint

IL inspection of RimWorld 1.7 `Assembly-CSharp.dll`:

- `Game.InitNewGame()` **logs an error and aborts** unless a player `Settlement` exists, then calls `MapGenerator.GenerateMap` for `GameInitData.startingTile`, `FinalizeInit`, and jumps the camera to `PlayerStartSpot`. A true "no map at tick 0" start would need a transpiler over `InitNewGame` plus null-safe handling of `Find.CurrentMap` across the UI.
- `ScenPart_PlayerPawnsArriveMethod.GenerateIntoMap` gathers every `ScenPart.PlayerStartingThings()` plus per-pawn `startingPossessions` into one list, then calls `DoGravship` (Odyssey) or `DoDropPods`. This is the clean seam for splitting cargo.
- `SettleInEmptyTileUtility.Settle(Caravan)` calls `SettleUtility.AddNewHome` then queues `GeneratingMap` / `SpawningColonists` long events. This is the clean seam for the claim and cargo drop.
- `MapParent.Abandon(bool)` already exists and is the same path we neutralised for gravship scars.

> [!IMPORTANT]
> Because a map must exist at tick 0, the design uses a **Provisional Landing Camp**: the engine-required start map is generated as usual but is flagged provisional and stripped of heavy cargo. The survey happens by caravan from that camp. No transpiler, no vanilla overrides.

## User Review Required

> [!IMPORTANT]
> **Design decision:** Provisional Landing Camp (recommended, low risk) vs. true no-map start via an `InitNewGame` transpiler (high risk, brittle across RimWorld updates, not recommended).

> [!WARNING]
> The provisional camp is still a normal generated map, so its immediate surroundings are visible (same as any start today). The shift is that the _permanent_ site is chosen after survey, not that the first map is hidden.

## Open Questions

> [!IMPORTANT]
>
> 1. **Architecture:** Approve the Provisional Landing Camp approach?
> 2. **Default mode:** Ship `ExpeditionStartMode` default as `Disabled` (opt-in, zero behaviour change) or `ScenarioDefault`? Recommend `Disabled` for v0.6, flip after playtests.
> 3. **Stake Claim Here:** Allow claiming the landing camp itself (no survey) via a gizmo, or force relocation? Recommend allow, so impatient players are never forced to travel.
> 4. **Beacon:** Claim consumes the beacon (matches roadmap). Replacement is requested from orbit on a cooldown (default 3 days). OK?
> 5. **Cargo split rule:** Reserve chosen by mass, not item category (keeps every scenario and modded start working). Kit carry fraction default 60% of party carry capacity. OK, or prefer a fixed category list?
> 6. **Eligible arrival methods:** `ScenarioDefault` = `DropPods` only; `ForceExpedition` = `DropPods` + `Standing`. Gravship and non-Surface starts always bypass. OK?
> 7. **Tribal / low-tech starts:** Use themed delivery (see below) under `ForceExpedition`, and leave them untouched under `ScenarioDefault`. OK?

## Tech-Level Themed Delivery

Drop pods and a "beacon" are spacer fiction and break immersion for `LostTribe` and other `Standing` starts. The mechanic is identical; only the presentation and delivery vehicle adapt to the scenario's tech level (same principle as the existing tech-adaptive sensory narrative).

| Tier                  | Scenario example           | Claim item                               | Reserve called    | Delivery                                                                              |
| :-------------------- | :------------------------- | :--------------------------------------- | :---------------- | :------------------------------------------------------------------------------------ |
| Neolithic             | Lost Tribe                 | **Claim Standard** (carved totem banner) | "Cached stores"   | Bearers walk in from the nearest map edge, drop the stores near the claim, then leave |
| Medieval / Industrial | Modded starts              | **Claim Marker**                         | "Supply wagons"   | Walk-in supply party, same code path as bearers                                       |
| Spacer                | Crashlanded, Rich Explorer | **Colony Beacon**                        | "Orbital reserve" | Drop pods                                                                             |

- One data-driven `ExpeditionTheme` (`Tribal`, `Industrial`, `Spacer`) selected from the scenario's `DefModExtension_ExpeditionStart` (`<theme>`), defaulting from the arrive method (`Standing` → `Tribal`, `DropPods` → `Spacer`). Labels, letters and item defs come from keyed XML, so modders can add themes without C#.
- The indestructible, non-tradeable rules apply to all three claim items (`Geoscape_ClaimStandard`, `Geoscape_ClaimMarker`, `Geoscape_ColonyBeacon`).
- Because the split is mass-based, a tribe with a light loadout simply produces a small (or empty) reserve. With an empty reserve the expedition still works as "choose your site after survey" and skips the delivery step.
- Under `ScenarioDefault`, `Standing` starts are never changed, so tribal players see no difference unless they force it.

## Vanilla Scenario Compatibility Matrix

Enumerated from the installed Core and DLC `ScenarioDef` XML (arrive method and special parts):

| Scenario          | Source  | Arrive method        | Special parts                                | Expedition behaviour                                                                                                                                                                        |
| :---------------- | :------ | :------------------- | :------------------------------------------- | :------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------ |
| Crashlanded       | Core    | DropPods             | none                                         | Eligible, Spacer theme                                                                                                                                                                      |
| The Rich Explorer | Core    | DropPods             | none                                         | Eligible, Spacer theme (silver is near-weightless, so a small reserve)                                                                                                                      |
| Naked Brutality   | Core    | DropPods             | none                                         | Eligible, but almost no cargo: reserve empty, delivery step skipped                                                                                                                         |
| Lost Tribe        | Core    | Standing             | none                                         | `ForceExpedition` only, Tribal theme                                                                                                                                                        |
| Tutorial          | Core    | inherits Crashlanded | scripted tutorial                            | **Always bypass** (scripted learning helper expects the start map)                                                                                                                          |
| Mechanitor        | Biotech | DropPods             | `ScenPart_StartingMech`                      | Eligible; starting mechs join the survey caravan. Verify mech caravan and recharge behaviour in `TC-10`                                                                                     |
| Sanguophage       | Biotech | DropPods             | xenotype-locked pawns                        | Eligible, Spacer theme                                                                                                                                                                      |
| The Anomaly       | Anomaly | DropPods             | mutant pawns                                 | **Recommend bypass**: the Anomaly storyline anchors to the starting map, and relocating could strand it. The monolith's generation point is unverified and is checked during implementation |
| The Gravship      | Odyssey | Gravship             | `ScenPart_PlanetLayer`, `ScenPart_ForcedMap` | **Always bypass**                                                                                                                                                                           |

The default theme and eligibility come from the arrive method, and a `DefModExtension_ExpeditionStart` on the `ScenarioDef` overrides them. The bypass entries above ship as vanilla XML patches setting `<eligible>false</eligible>`, so no hard-coded scenario names appear in C#.

## Proposed Changes

### Rules & Settings

#### [MODIFY] CampaignProfile.cs

```csharp
public enum ExpeditionStartMode { Disabled, ScenarioDefault, ForceExpedition }
```

#### [MODIFY] GeoscapeRuleSet.cs

Add immutable `CampaignRule<ExpeditionStartMode> ExpeditionStart` following the exact `StartingSiteSelection` pattern (hard default `Disabled`, selector/writer, `CopyFromDefaults`, `WriteToDefaults`, formatter, preset hooks). Immutable after campaign start because it is a causality rule.

#### [MODIFY] GeoscapeSettings.cs

`expeditionStartMode` (new-campaign default), `expeditionKitCarryFraction` (0.25–1.0, default 0.60), `expeditionBeaconCooldownDays` (1–10, default 3). Scribe, `ResetToDefaults()`, tab UI in the existing `UI/Tabs` partials.

#### [MODIFY] CampaignRulesPanel.cs / CampaignRuleWidgets.cs

"Expedition Start" radio group under Landing Site Selection (disabled with tooltip for bypass scenarios or an active campaign).

#### [NEW] DefModExtension_ExpeditionStart.cs

XML extension on `ScenarioDef` (`<eligible>`), so modded scenarios opt in/out without C# (Rule 10).

---

### Core Logic

#### [NEW] ExpeditionEligibility.cs

Pure helper, headless-testable:

```csharp
public static bool ShouldUseExpeditionStart(
    ExpeditionStartMode mode, bool scenarioOptsIn,
    PlayerPawnsArriveMethod method, bool startTileIsSurface, bool odysseyGravshipStart)
```

False for `Disabled`, gravship, non-Surface tile, SOS2, `ScenPart_PlanetLayer` or `ScenPart_ForcedMap` scenarios.

#### [NEW] ExpeditionCargoSplitter.cs

Pure helper over `(defName, unitMass, count)` entries and a mass budget; returns `(kit, reserve)`. Greedy by total stack mass descending into the reserve until the kit is within `carryFraction × party capacity`. No RimWorld types, so unit-testable without mocking the world.

#### [NEW] WorldComponent_OrbitalReserve.cs

`WorldComponent, IThingHolder` with a deep-scribed `ThingOwner<Thing>`, `provisionalTile` (int tile ID, never `PlanetTile` as a key, Rule 14), `claimed`, `beaconCooldownUntilTick`. Absent from older saves means `claimed = true` (no migration). Public static events (Rule 10): `OnExpeditionLanded`, `OnColonyClaimed`, `OnReserveDelivered`.

---

### Harmony Patches

#### [NEW] ExpeditionStart_Patch.cs

- Prefix on `DoDropPods` / `DoStanding` in `ScenPart_PlayerPawnsArriveMethod` (**signatures verified by IL scan as the first implementation step**): when eligible, split cargo, push reserve into `WorldComponent_OrbitalReserve`, inject one `Geoscape_ColonyBeacon` into the first colonist, flag the Settlement provisional.
- Postfix `PostMapGenerate`: letter "Landing party deployed, survey for a permanent site".

#### [NEW] ExpeditionClaim_Patch.cs

- Postfix `SettleInEmptyTileUtility.SettleCommand`: relabel to "Stake Colony Claim" while the reserve is unclaimed; `Gizmo.Disable(reason)` without a beacon.
- Postfix on settle completion: consume beacon, `DropPodUtility.DropThingsNear` the reserve at the player start spot, mark claimed, fire events.
- Gizmo on the provisional Settlement: **Stake Claim Here** (Open Question 3).
- Provisional camp auto-abandons via `MapParent.Abandon` when the last colonist leaves, reusing the gravship scar-suppression idea via a shared `TileScarGuard` helper (DRY, no `AbandonedSettlement` scar).

#### [NEW] ExpeditionFailSafe.cs

- Beacon lost or camp abandoned with no beacon: **Request Replacement Beacon** gizmo (cooldown from settings).
- All colonists dead: reserve untouched, no exceptions.

---

### Defs & Localisation

#### [NEW] Things_Expedition.xml

`Geoscape_ColonyBeacon` (1 kg, non-flammable, non-tradeable, **indestructible**): no `MaxHitPoints` stat or deterioration (`useHitPoints` false, `deteriorateFromEnvironmentalEffects` false, no `Flammability`), so it cannot be damaged, burnt, rotted or destroyed. It is also excluded from raider loot and trade. The only way to lose it is the claim consuming it or the colonist carrying it dying, which the replacement-beacon fail-safe covers.

#### [NEW] Geoscape_Expedition.xml (Keyed)

All `PV_Expedition_*` keys with `{0}` tokens, each wired in C# (Rules 8 and 19).

---

### Tests & Docs

#### [NEW] ExpeditionStartTests.cs (`[DoNotParallelize]`)

- Eligibility matrix (mode × arrive method × layer × odyssey).
- Splitter: under budget keeps all; over budget moves heaviest first; zero capacity; single colonist; oversized stack.
- Rule default `Disabled`; `ResetToDefaults`; reserve scribe round-trip; older save treated as claimed.

#### [MODIFY] milestone_1_6_test_plan.md, TODO.md

Add `TC-10`, tick the roadmap item after an in-game pass, and copy this plan into `docs/` (Rule 6).

## Sequence

```mermaid
sequenceDiagram
    actor Player
    participant Start as ScenPart arrive method
    participant Reserve as OrbitalReserve
    participant Camp as Provisional Camp map
    participant Party as Survey caravan
    participant Colony as Permanent colony map

    Player->>Start: New game (ExpeditionStart active)
    Start->>Reserve: Divert heavy cargo (mass split)
    Start->>Camp: Pods drop colonists + light kit + Colony Beacon
    Player->>Party: Form caravan, survey regions
    Party->>Colony: Stake Colony Claim (consumes beacon)
    Colony->>Reserve: Request cargo
    Reserve-->>Colony: Drop pods deliver reserve
    Camp-->>Camp: Auto-abandon, no tile scar
```

## Risks

| Risk                                               | Mitigation                                                                                                     |
| :------------------------------------------------- | :------------------------------------------------------------------------------------------------------------- |
| Private `DoDropPods` signature differs in 1.7      | IL scan first; fall back to a `GenerateIntoMap` prefix mutating `startingPossessions` / `PlayerStartingThings` |
| Modded scenarios put critical items in the reserve | `eligible=false` extension plus mass-only rule                                                                 |
| Save made mid-expedition then mod removed          | Reserve deep-scribed; stub registered in `BackCompatibilityConverter_VigilanceModular`                         |
| Player never claims                                | Stake Claim Here gizmo; reserve survives and shows in the inspect string                                       |
| Static-state test interference                     | `[DoNotParallelize]` on all new fixtures                                                                       |

## Verification Plan

### Automated Tests

```powershell
dotnet test Geoscape/Source/Geoscape.slnx -c Release --verbosity minimal
npx prettier --check "."
npm run spellcheck
```

Expect 0 warnings, `HygieneAndLocalizationGuardTests` green (0 orphan keys, 0 missing keys, files under 1,200 lines).

### Manual Verification (`TC-10`)

1. New campaign, Expedition Start = Force, Fog of War: light kit plus Colony Beacon only; no steel or components on the map.
2. Landing Settlement inspect shows "Orbital reserve: N items held".
3. Caravan to a new tile, **Stake Colony Claim**: map generates, drop pods deliver the full reserve, beacon consumed.
4. Repeat without a beacon: claim disabled with a reason; **Request Replacement Beacon** delivers after the cooldown.
5. Gravship / Odyssey scenario: expedition bypassed, vanilla start unchanged.
6. Disabled mode: identical to current behaviour.
