# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added

- **Modular Separation — Aquatic Operations Extraction (`Vigilance.Aquatics`):**
  - Extracted coastal sonar infrastructure (`Geoscape_SonarArray`, `Vigilance_ListeningPost_Sonar`, `PlaceWorker_CoastalSonar`) from `ProjectVigilance.Geoscape` into standalone `ProjectVigilance.Aquatics` assembly with dedicated XML Defs and keyed localisation (`Aquatics_UI.xml`).
  - Implemented the shared `ISensorProvider` contract in `ProjectVigilance.Core` (`ISensorProvider.cs`, `SensorCoverageResult`, `SensorCoverageSnapshot`, `SensorDomainFlags`) and decoupled `SensoryManager` callers using soft contract queries and `VigilanceModuleManager` hook delegates (`SonarDistanceHook`, `SonarCoverageHook`, `DeploySonarOutpostHook`, `BathymetryEvaluationHook`).
  - Established oceanic bathymetry foundation (`IBathymetryProvider`, `OceanDepthZone`, `BathymetricTileData`, `OceanicBathymetryUtility`, `DefaultOceanBathymetryProvider`) supporting depth queries, acoustic propagation modifiers (Shelf 1.0×, Slope 1.25×, Abyssal Trench 0.75×), and headless test overrides.
  - Added unit test suites (`SensorProviderContractTests.cs`, `OceanicBathymetryTests.cs`) validating contract queries, soft hook resolution, graceful fallback when Aquatics is unloaded, and Rule 12 zero circular or leaky assembly references across Core, Geoscape, Aquatics, Orbital, and Thermal, expanding passing unit tests to 623.

- **Epistemic Faction Discovery & Contact Tracking (`FactionDiscoveryTracker`, `FactionEpistemicDiscoveryPatches`):**
  - Added epistemic boundary concealment: uncontacted non-player factions remain hidden from the planetary Factions diplomacy tab (`AllFactionsInViewOrder` scoped to `FactionUIUtility.DoWindowContents`, plus `AllFactionsVisibleInViewOrder`) and Comms Console target lists (`Building_CommsConsole.GetCommTargets`), while respecting the `DEV: Show all` override.
  - Added muted `+{N} unknown` rival indicator in the Factions tab `Enemy of:` column (`x = 614f` with row wrapping) when undiscovered factions are hostile to a visible faction.
  - Added settlement inspection pane, relation line (`Relations: Unknown`), and world map label masking: uncontacted faction bases show generic archetype placeholders (e.g. `"Unknown pirates"`, `"Unknown Civil Outlander Union"`) instead of omniscient faction names.
  - Added gizmo suppression: hides the `Show what will buy` trade inquiry button on settlements belonging to undiscovered factions (`Settlement_GetGizmos_Patch`).
  - Added comprehensive multi-path discovery triggers: factions are unmasked when comms dialogue is initiated (`Faction.TryOpenComms`), when a player caravan arrives to visit, trade with, gift, or assault a settlement (`CaravanArrivalAction_*`), when an overland incursion is intercepted or an ambush is sprung (`OnIncursionIntercepted`, `OnAmbushSprung`), or when a hostile raid executes against the player (`IncidentWorker_Raid.TryExecuteWorker`).
  - Added Scribe-safe loadID tracking (`LookMode.Value`) with automatic backward-compatible legacy save migration (`pendingLegacyMigration`) uncovering all pre-existing factions on pre-1.7 saves.
  - Added user-configurable toggle in Geoscape Mod Settings and developer debug actions in `DebugActionsVigilance.cs` (`Discover All Factions`, `Undiscover All Non-Player Factions`).
  - Added 24 automated headless unit tests (`FactionDiscoveryTrackerTests.cs`) expanding the verified test suite to 606 tests.

## [0.6.0] - 2026-12-13

### Milestone 1.6: Planetary Expedition, Odyssey Synergy & World Integrity

### Added

- **Planetary Expedition Phase & Staged Reserves (`WorldComponent_OrbitalReserve`, `ExpeditionStartAndClaim_Patch`, `CompExpeditionClaimItem`):**
  - Added pre-settlement survey phase (`ExpeditionStartMode`: `Disabled`, `ScenarioDefault`, `ForceExpedition`) naming the provisional camp `Landing Site` until claimed, exempting it from `MaxNumberOfPlayerSettlements` and 1-tile settlement adjacency, and supporting `Stake Colony Claim` from both caravans and scout `Camp` maps.
  - Added orbital drop-pod reserve delivery with roof/colonist-safe drop resolution (`>= 4`-cell clearance) for Spacer/Industrial starts, and protected walk-in tribal pack animals (`TribalSupplyDeliveryUtility`) with walking companion pets for `LostTribe` starts.
  - Added `Tutorial` bypass, `NakedBrutality` expedition bypass, and DevMode `Apply Vigilance settings to Dev Quicktest` toggle (`DevQuicktestSettings_Patch`).
- **Odyssey DLC Synergy & Gravship Start Intel (`OdysseyGravshipTakeoff_Patch`, `GravshipLaunchTargeting_Patch`, `GravshipStartIntelUtility`):**
  - Added non-destructive gravcore takeoff: suppresses permanent `GravshipLaunch` tile scars, auto-closes evacuated starting `OrbitalRelay` platforms, auto-preserves unanchored settlements with remaining colonists, and prompts `Abandon Site` vs `Keep Settlement Active` when all pawns board.
  - Added timed `AbandonedSettlement` cooldown (default `30` days, configurable `1`–`60` days) via `AbandonedSettlementTimeoutPatch.xml`.
  - Added `BlindFlightDiversionUtility` for shrouded gravship targeting within fuel range and `GravshipStartIntelMode` (`PartialFlightPath` default, `FullRange`, `Obscured` default for `HardcoreVigilance`) bounded strictly within gravship fuel and launch range.
- **Native 1.7 GPU Shroud Shader & Blind Landing Biome Filter:**
  - Replaced CPU shroud nebula updates with native RimWorld 1.7 GLSL `#version 450` fragment shader (`PV_ShroudShell.frag.glsl`) with continuous `Shroud Atmosphere Intensity` slider and Fresnel limb anti-aliasing.
  - Added `Drop-Zone Biome Filter` dialog for blind `FogOfWar` landings with `Allow All` / `Exclude Extreme` / `Exclude All` presets.
- **Deterministic Git Build Provenance & Per-Module Versioning (`Directory.Build.targets`):**
  - Replaced wall-clock timestamps with commit-deterministic `v<Version>.<BuildNumber>+<CommitHash>` metadata scoped per module and surfaced in the `Diagnostics` tab.

### Changed

- **Canonical `FogOfWar` Terminology & Wave 4 Decomposition:**
  - Replaced `ClassicHazeOfWar` / `ClassicHaze` references with canonical `FogOfWar` while preserving `[Obsolete]` Scribe savegame backwards compatibility.
  - Completed `partial class` monolith decomposition and wired all `PV_*` localisation keys across all 5 packages (`0` orphans, `582/582` Release unit tests passing).

### Fixed

- **Trade Caravan Stock, Silver & Trader Persistence (Issue #10) (`PawnGroupMakerUtility_GeneratePawns_Patch`, `WorldObject_Incursion.TradingAndPhysiology`):**
  - Synced `tradeStock` back onto surviving carriers and enforced `EnsureTraderComponents` on colony arrival so overland trade caravans retain full wares, updated silver, and an active trader pawn across Geoscape ↔ Battlescape transitions.
  - Added `ShouldGenerateFallbackTradeStock` so incidental pocket items on fallback/peaceful caravan pawns no longer suppress `ThingSetMakerDefOf.TraderStock` generation.

## [0.5.0] - 2026-11-28

### Milestone 1.5: Modular Suite Architecture, Accessibility & Performance

### Added

- **Modular 5-Package Architecture & Unified Mod Options (`ProjectVigilance.Core`, `Geoscape`, `Orbital`, `Aquatics`, `Thermal`):**
  - Separated suite into 5 decoupled packages sharing a single `Project Vigilance` Mod Options entry (`Dialog_Options_ModFilter_Patch`) while retaining per-mod links in `Page_ModsConfig`, with `Diagnostics` pinned as the final tab.
  - Added savegame backwards-compatibility stubs (`BackCompatibilityConverter_VigilanceModular`) and interactive migration dialog (`Dialog_VigilanceModuleMigration`) with Steam Workshop links and one-click orphan retirement.
  - Added `VigilanceLoc.Tr` keyed localisation helper and zero-allocation `VigilanceUiWidgets.ImguiStateScope` IMGUI state guard in `Core`.
- **Seamless Geoscape / Battlescape Camera Zoom (`SeamlessCameraZoomUtility`, `GeoscapeSettings`):**
  - Zooming out past maximum map zoom transitions to the planetary Geoscape centred on `Find.CurrentMap.Tile` at `1.06× MinAltitude`.
  - Zooming in past minimum globe altitude transitions into an active loaded map (`Find.Maps`) within 2 tiles (`CursorFirst` with screen-centre fallback, or `ScreenCenter` only; tie-breaking on `WorldSelector.SingleSelectedObject`), landing at `92%` maximum map zoom-out.
  - Guarded by configurable over-scroll notches (`1`–`5`, default `2`, clamped to `<= 1` notch per IMGUI scroll event), `0.65 s` over-scroll decay, `0.45 s` post-transition cooldown, `Reduce Shroud Motion` compliance, and UI/window scroll blocking checks.
- **Unified Renderer & Shroud Diagnostics (`DebugActionsRendererDiagnostics`):**
  - Consolidated legacy `S1a`–`S4` shroud spike actions into a single read-only `Dump World Renderer & Shroud Diagnostics` DevMode tool.
- **Comprehensive Audit & QA Suite (`docs/audits/2026-11-26-comprehensive-audit.md`, `docs/milestone_1_5_test_plan.md`):**
  - Completed Waves 0–3 security, performance, accessibility, and DRY/YAGNI/KISS fixes with `511/511` passing Release unit tests (`0` warnings under `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>`).

### Changed

- **WCAG 2.2 AA Accessibility & Colourblind Support (`SensoryTheme`, `GeoscapeSettings`, `WorldDrawLayer_RadarCoverage`):**
  - Upgraded all `32/32` curated sensory palette swatches across all 8 themes and warning/disabled UI colours to meet `>= 4.5:1` contrast against dark RimWorld panels (`#21252B`).
  - Automatically disables `Use Player Faction Colour` when selecting `Protanopia / Deuteranopia`, `Tritanopia`, or `High Contrast` presets; wired `EffectiveSonarColor` and `EffectiveScoutColor` directly into globe perimeter rendering.
  - Replaced dynamic identification horizon slider min/max bounds with a greyed-out capped upper range and explanatory tooltip on `Sensory & Visibility`; compacted `Radar & Visuals` to remove its vertical scrollbar.
- **Performance, Rule 14 & Build Hygiene (`Directory.Build.{props,targets}`, `SonarTraversalUtility`, `SensoryManager`, `WorldObject_Incursion`, `MapComponent_OverlandAmbush`, `HazeReconnaissanceManager`):**
  - Migrated all production `HashSet<PlanetTile>` / `Dictionary<PlanetTile, T>` collections to `int tileId`, eliminated hot-path LINQ/reflection/yielding-iterator allocations, and added `O(1)` quest-index and per-tick colonist caches.
  - Centralised MSBuild configuration (`net10.0`, `LangVersion 13.0`, deterministic builds, `PathMap`, native `<Delete>`/`<Move>` rotation) and stripped `.pdb` debug symbols from Release assemblies and `dist/` packages.
  - Consolidated caravan and colony outpost float-menu builders into `OutpostFloatMenuHelper` and `WorldObject_ListeningPost.SpawnNewOutpost`.

### Fixed

- **GPU Material Leak & Slider Frame Stalls (`WorldObject_Incursion`, `WorldDrawLayer_RadarCoverage`):** Replaced per-frame `MaterialPool.MatFrom` allocations with a shared white base material + `MaterialPropertyBlock`; switched radar slider refreshes to `SetDirty()` and decoupled cloud opacity from radar mesh rebuilds.
- **Hierarchical Shroud Chunk Rebuild (`WorldDrawLayer_ShroudShell`):** Passed `MeshParts.Verts | MeshParts.Colors | MeshParts.Tris` in `RebuildChunkTriangles` so `LayerSubMesh.FinalizeMesh`'s internal `mesh.Clear()` never erases vertices when a shell chunk transitions from coarse to fine.
- **Planetary Surveillance Ocean Seam (`WorldDrawLayer_RadarCoverage`):** Tinted RimWorld's outer un-generated ocean material in lockstep with `surveillanceDimming` (restored cleanly on mode change) to eliminate the contrast seam along partial-coverage (`30%`/`50%`) ocean edges.
- **Security, Rule 16 & Gating (`VigilanceModuleManager`, `RuleLedgerSigner`, `SensoryManager`, `WorldSelector_HandleWorldClicks_Patch`):** Enforced `VisibilityMode.Omniscient` on unhooked orbital detection fallback, enforced `SonarGatingUtility` across all expedition menus, honoured `reduceShroudMotion` on incursion/outpost pulses, added Scribe bounds & v3 length-prefixed ledger signing (with legacy v2 fallback), rich-text tag sanitisation, and static cache resets on save load.

## [0.4.2] - 2026-11-19

### Hotfix: Orbital Performance, Runaway Spawn Deduplication & Fog of War Optimisations

#### Fixed

- **Save-Load Orbital Spawn Duplication & Cross-Reference Deferral (`GameComponent_OrbitalLifecycle`, `OrbitalManager`):** Deferred save-load orbital deduplication and infrastructure checks from `World.FinalizeInit(true)` (which runs before `ScribeLoader.FinalizeLoading()` resolves `Faction` cross-references) to `GameComponent_OrbitalLifecycle.LoadedGame()`, preventing every save reload from misclassifying loaded stations and settlements and spawning duplicate orbital constellations.
- **Orbital Faction Assignment & Spawn Resilience (`OrbitalVisibilityUtility`, `WorldObject_OrbitalStation`, `WorldObject_Satellite`, `Satellite_Trade`):** Corrected reflection fallback field from `"faction"` to RimWorld's `WorldObject.factionInt`, moved `OrbitalManager` registration ahead of `SetTileSafe`, wrapped `Satellite_Trade.GenerateInitialGoods` in exception guards, tightened `IsOrbitalFaction` to exclude temporary, defeated, and pre-industrial zero-settlement factions, capped auto-spawned NPC stations at 6 (`MaxAutoSpawnedNpcStations`), and widened the periodic audit cadence to 15,000 ticks.
- **Automatic Legacy Save Deduplication (`OrbitalManager.PruneDuplicateNpcOrbitalEntities`, `DebugActionsVigilance`):** Added load-time deduplication and a DevMode action (`Orbital: Deduplicate NPC Stations & Satellites`) pruning inflated legacy saves down to at most 1 hub and 1 satellite per NPC faction/role while preserving all player assets and Odyssey `SpaceSettlement`s; emits a one-time `Log.Warning` whenever duplicates are removed and stays silent on clean saves.
- **Windows Clean Staging Build Target (`Geoscape.csproj`):** Fixed MSBuild `<Exec>` command parsing in `RotateLockedAssembly` and `StageCleanDistribution` when staging into a clean `dist/` directory on Windows.

#### Changed

- **Orbital Visibility Caching (`OrbitalVisibilityUtility`):** Cached player orbital sensor snapshots (comms consoles, ground radar ranges, and player recon/military satellites) on a 30-tick (~0.5 s) window alongside a zero-allocation `ReferenceEqualityComparer` detection cache invalidated on `SweepRevision` and visibility-mode changes, eliminating repeated per-frame colony building scans (`AllBuildingsColonistOfDef`) across large satellite counts.
- **Fog of War & Geoscape Rendering Optimisations (`WorldDrawLayer_HazeOfWar`, `WorldDrawLayer_RadarCoverage`, `WorldObject_Visibility_Patch`, `SensoryManager`):** Eliminated double-globe dimming under `ClassicHazeOfWar`, added tile/revision-keyed visibility and shroud mask caches, zero-allocation pooled landmark filtering, stationary vs. mobile vision sweep splitting, and cached 3 ms corner-only dimming fans.

## [0.4.1] - 2026-11-18

### Milestone 1.4: Tooling, Visual Assets & Structural Materials

#### Added

- **Public Reference Assembly Stubs & Zero-Warning CI Pipeline (`lib/ref/`, `.github/workflows/dotnet-ci.yml`, `scripts/generate-reference-assemblies.ps1`):**
  - Generated stripped public API reference assemblies via `refasmer` for core game assemblies (`Assembly-CSharp.dll`, `RimWorld.dll`, `UnityStubs.dll`, `Waylith.UnityCompat.dll`, `0Harmony.dll`) in `lib/ref/`.
  - Configured automated GitHub Actions workflow enforcing zero warnings (`/p:TreatWarningsAsErrors=true`) on pull requests and commits without requiring game installs.
- **Custom Visual Asset Pipeline & Faction Livery Masks (`Textures/ProjectVigilance/Geoscape/`):**
  - Authored custom 128×128 `RGBA32` functional placeholder sprites with neutral grayscale palette masks for clean runtime `Faction.Color` multiplication.
  - Dedicated world markers for Orbital Logistics Hub (`OrbitalHub.png`), specialized satellites (Recon, Trade, Nav, Comms, Military), and lightweight outpost markers (`Outpost_Radar.png`, `Outpost_Beacon.png`, `Outpost_Sonar.png`, `EncounterAftermath.png`).
  - Battlescape sensory infrastructure orthographic graphics: Lookout Watchtower (`LookoutTower.png`), Early-Warning Radar Dome (`RadarDomeSmall.png`), Spacer Phased Array (`PhasedArrayLarge_*.png`), SIGINT Decryption Console (`SigintConsole_*.png`), and Coastal Hydrophone Station (`SonarStation.png`).
- **Programmatic Thermal Integrity Post-Def Engine (`ThermalIntegrityPostDefProcessor`):**
  - Executed at startup (`[StaticConstructorOnStartup]`) to programmatically enforce non-combustible properties across core, DLC, and mod defs without fragile manual XML patches.
  - Eliminated oxygen combustion on structural and precious metals (`Steel`, `Plasteel`, `Gold`, `Silver`, `Uranium` raw item stat and Stuff factor set to `0`).
  - Automated all-metal machinery audit setting fixed-recipe metal/stone structures (`ElectricSmelter`, `ElectricSmithy`, `TableMachining`, `FabricationBench`, `PowerSwitch`, `AutocannonTurret`, `Hopper`, `SignalJammer`, sensory radar buildings) to `0` flammability while preserving chemical battery flammability (thermal runaway).
  - Aligned bridge flammability: Core wooden `Bridge` to 100% flammability (`1.0`), heavy steel and ancient bridges (`HeavyBridge`, `AncientHeavyBridge`, `Substructure`) to `0`.
  - Calibrated Odyssey Gravship Hull base flammability to `1.0` so material Stuff properties govern (Bioferrite hulls burn at 75%, metal hulls remain 0% immune).
- **Orbital Debug Tooling & Deep-Orbit Targeting (`DebugActionsVigilance`, `OrbitalFlightModel`):**
  - Added `Orbital: Spawn Orbital Logistics Hub Overhead` (`ToolWorld`) and `Orbital: Clear All Orbital Hubs` DevMode debug actions.
  - Added `OrbitalFlightModel.TryProjectRayToPlanetDirection` and `FindClosestSurfaceTile` so DevMode world placement clicks in deep `Orbit` view project cleanly onto the planetary Surface tile beneath the cursor instead of falling back to selection.

#### Changed

- **Keplerian Orbital Flight Optimization & Orbit-Layer Decluttering:**
  - Hoisted invariant target tile normal in `PredictNextPassTick`, saving 1,200 repeated spherical normalizations per overpass calculation.
  - Replaced BFS traversal distance checks with $O(1)$ native `Find.WorldGrid.ApproxDistanceInTiles` in `OrbitalVisibilityUtility`.
  - Added `WorldObject_Visibility_Patch.IsSurfaceAnchorVisibleFromOrbit` so only strategic `MapParent` colonies stay visible in `Orbit` view while tactical ground foot/animal `Caravan`s and `WorldObject_ListeningPost` outposts remain restricted to the `Surface` layer.
  - Added $O(1)$ fast-bail paths in `WorldObject_DrawPos_Patch` and pooled `StringBuilder` allocations in `SpaceObject_InspectString_Patch`.
- **Diagnostics & Documentation Standardization:**
  - Synchronised the Module 2 version indicator in `GeoscapeSettings` (`Diagnostics` tab) dynamically with `BuildInfo.Version`.
  - Consolidated pre-Milestone 1.4 architectural blueprints and mockups into `docs/archive/`.

#### Fixed

- Restored orbital altitude and classification telemetry on Odyssey space stations and asteroids in `SpaceObject_InspectString_Patch` and radial shell stratification in `WorldObject_DrawPos_Patch` (previously excluded when `MapParent`/`Site` subclasses were skipped early).

## [0.4.0] - 2026-11-16

### Milestone 1.3: Radar Infrastructure, Advanced Early Warning & Inter-Faction Encounters

#### Added

- **Campaign Rules, Mutability Framework & First-Class Campaign Creation Wizard (`GeoscapeCampaignRules`, `GeoscapeRuleSet`, `Page_GeoscapeRules`, `Dialog_GeoscapeCampaignRules`, `Dialog_GeoscapeModAdoption`):**
  - **Core Epistemic Principles:** Elevated twin foundational design principles: _"You don't know what you don't know"_ and _"Information must be earned, not guessed"_. Established **Fog of War as the recommended default visibility mode**, transforming the procedural rimworld into an uncharted celestial body where knowledge must be earned through active field reconnaissance.
  - **Native Campaign Creation Wizard Page (`Page_GeoscapeRules`):** First-class campaign wizard page stitched between Storyteller selection and World Parameters via `PageUtility_StitchedPages_Patch`, displaying $2 \times 2$ profile cards (**Fog of War**, **Planetary Surveillance**, **Hardcore Vigilance**, **Omniscient**) and launching a dedicated Anomaly-style modal dialog (`Dialog_GeoscapeCampaignRules`) for granular rule customisation without UI card clipping.
  - **First-Time Mod Adoption Lifecycle (`Dialog_GeoscapeModAdoption`):** Modal dialog presented when loading pre-existing vanilla saves offering non-destructive Planetary Surveillance default, 1-day grace period, or Fog of War blackout challenge.
  - **Two-Axis Mutability Framework (`ProjectVigilance.Geoscape.Rules`):** Decoupled lifecycle constraints (`Mutable`, `Escalatable`, `Immutable`) from transition side-effects (`RebuildWorldLayers`, `RescanSensors`, `ReleaseConcealedSites`, `RepathPlayerCaravans`).
  - **Authoritative Save Persistence:** Persists `GeoscapeRuleSet` in `.rws` save data via `GeoscapeCampaignRules` (`WorldComponent`), ensuring gameplay rules remain immutable to cross-save contamination.
  - **High-Performance Facade (`GeoscapeRules`):** Routes all production queries to save data with zero heap allocations, safely falling back to defaults in tests and at the main menu.
  - **Forensic Audit Ledger (`RuleChangeRecord`) & Cryptographic Savegame Integrity (`RuleLedgerSigner`, `GeoscapeCampaignRules.ReconcileLedgerOnLoad`):** Tracks escalations, mod adoption provenance (`ModAdoption`), legacy migrations, and dev overrides up to 100 entries, including an immutable Day-0 rule snapshot (`CampaignCreated`). Chained HMAC-SHA256 record hashing and load-time replay reconciliation detect unrecorded direct XML edits or schema downgrades non-destructively.
  - **DevMode-Gated Session Override:** `allowUnsafeRuleTransitions` requires active `Prefs.DevMode`, resets on exit, and turns off automatically if DevMode is disabled.
- **Starting Site Selection Feedback & Blind Touchdown (`StartingSiteFeedbackUtility`, `StartingSiteSelectionFeedback_Patch`):**
  - **Ambiguous Rejection on Physically Impossible Sites:** Replaces explicit ocean and impassable mountain errors on unexplored hexes under Fog of War with `"Unviable landing coordinates: Selected sector cannot support a colony drop."`, eliminating sonar-probing of the black shroud prior to touchdown. Standard explicit messages remain active under Planetary Surveillance and Omniscient.
  - **Blind Touchdown on Environmental Hazard Sectors:** Suppresses confirmation dialog prompts for Biotech toxic pollution, extreme climates, and harsh biomes under Fog of War so players land blind and discover conditions upon touchdown.
  - **Faction Proximity Intelligence Masking:** Silences proximity diplomatic penalty warnings (`GetConfirmationDescriptions` and `GetConfirmationEffects`) near hidden faction bases in the shroud.
  - **Classified Inspect Shroud:** Masks detailed geology, fertility, elevation, and biome survey readouts on unexplored hexes during starting site selection.
- **Dual-Layer Orbital Rendering & Dynamic Faction Livery Tinting (`WorldObject_OrbitalStation`, `WorldObject_Satellite`):**
  - Satellites and stations render seamlessly across both Surface and Odyssey Orbit layers (`<fullyExpandedInSpace>`), adhering strictly to sensor shroud masking outside active radar envelopes.
  - Dynamic faction livery colour tinting applied to 2D expanding icons and 3D mesh quads (`Faction.Color`, e.g. Voidborn pink, Pirate crimson, Player emerald green).
- **Orbital Faction Hubs, Persistent Stations & Drifting Satellite Logistics Network (`WorldObject_OrbitalStation`, `WorldObject_Satellite`, `Satellite_Trade`, `OrbitalFlightModel`, `OrbitalManager`):**
  - **Drifting Keplerian Mechanics Engine:** Analytical closed-form flight model ($O(1)$, zero heap allocations) incorporating $J_2$ planetary oblateness nodal precession ($\dot{\Omega}$) and incommensurate periods ($T_{\text{orbit}} \nmid 60{,}000$), ensuring satellite ground tracks continuously drift across longitudes without repeating on rigid timers.
  - **Persistent Orbital Stations:** Permanent faction operational centres for orbital factions (such as `TradersGuild` / _Merchant's Bazaar_). Manages constellation telemetry, automated replacement queues, and a $35^\circ$ angular service corridor where satellites enter for maintenance and trade restock.
  - **Five Specialized Satellite Roles:**
    - _Trade Satellites:_ Implements `ICommunicable`, `ITrader`, and `IThingHolder`. Connects to `Building_CommsConsole` during colony overpasses, allowing direct trade negotiations and drop pod deliveries.
    - _Reconnaissance Satellites:_ High-inclination polar sweeps ($88^\circ$), implements `ISensorProvider` (`IsTechnological`, `PenetratesTerrainMasking`, `MaxIntelligenceTier = Analysed`), clearing Haze/Fog of War.
    - _Military Satellites:_ High-inclination tactical platforms providing fire control and instant incursion analysis in contested sectors.
    - _Navigation Satellites:_ Medium orbit ($12{,}000\text{ km}$), projecting positioning telemetry beams accelerating surface caravan travel speed by 15%.
    - _Communication Satellites:_ High-apogee relays ($35{,}786\text{ km}$) linking remote unmanned listening posts to the colony network across mountains and oceans.
  - **Extensibility Interface (`IOrbitalEntity`):** Decoupled contract allowing future orbital vessels (gravships, shuttles, interceptors, UFOs) to navigate between stations and orbits.
- **Detection-Layer Site Masking, Anomalous Landmarks & Optimistic Exploration (`SensoryManager`, `LandmarkSensoryUtility`, `OptimisticPathingUtility`, `WorldPathing_FindPath_Patch`, `Dialog_FormCaravan_Patches`):**
  - **Detection-Layer Site Masking:** Non-player settlements, camps, and sites in the outer Detection ring ($R_{detect}$) are masked as "Unidentified site" contacts with gold question-mark mystery icons and hidden faction/type details until entering the identification horizon ($R_{id}$).
  - **Anomalous Landmark Exploration (`LandmarkSensoryUtility`, `WorldSearchVisibilityUtility`, `TileHighlightVisibilityUtility`):** Anomalous sites, ancient structures, monoliths, and insectoid mega-hives in $R_{detect}$ render distinct cyan `'!'` discovery blips instead of threat markers, while world search entries and single-tile hover/selection highlights remain gated by exploration state under `ClassicHazeOfWar`.
  - **Optimistic Fog-of-War Travel Routing & Autonomous Obstacle Circumvention:** Caravan directives assume unexplored black hexes are traversable until actively uncovered, evaluating discovered barriers via `UnitTraversalCapability` (`LandCaravan`, `NavalUnit`, `Aircraft`) and `ExpeditionDetourState` break-even budgets (`MaxDetourMultiplier = 2.0f`). Viable detours emit an advisory notification (`"Caravan has encountered an obstacle and is searching for an alternative route."`), while non-viable routes trigger a 4-option high-priority hard-stop prompt (`Select a new destination`, `Authorise a wider search radius`, `Cancel the expedition`, `Continue manual exploration`).
  - **Camera-Aligned World Outpost & Sensor Icons:** Fixed rotated outpost and sensor markers when zoomed in, ensuring upright orientation across all zoom levels and latitudes.
- **Coastal Sonar Traversal, Automated Sonar Station & Placement Validation (`SonarTraversalUtility`, `PlaceWorker_CoastalSonar`, `WorldObject_ListeningPost`, `Vigilance_ListeningPost_Sonar`, `SensoryManager`):**
  - **Standalone Automated Sonar Station (`ListeningPostKind.AutomatedSonar` / `Vigilance_ListeningPost_Sonar`):** Deployable coastal acoustic outpost (120 Steel + 4 Components; repair 30 Steel + 1 Component; salvage 90 Steel + 3 Components) providing 18 detection rings and 8 identification rings.
  - **Coastal Placement Validation (`SonarTraversalUtility.HasCoastalAccess`, `PlaceWorker_CoastalSonar`):** Restricts both settlement `Geoscape_SonarArray` facilities and standalone Automated Sonar Stations to tiles with at least one adjacent `WaterCovered` hex.
  - **Directional Connected-Water Propagation & Cache Isolation:** Sonar originates from adjacent `WaterCovered` tiles and projects outward in directional V-shaped sectors (`DirectionalSectorCosThreshold = 0.45f`) strictly through connected `WaterCovered` tiles so land acts as an acoustic barrier. Stationary caches in `SensoryManager` use `(tileId, isSonar)` keys so Radar and Sonar envelopes overlap cleanly on water tiles without conflict.
- **Sensory Model Refinements & Environmental Disruption (`WorldObject_ListeningPost`, `SensoryTerrainUtility`, `SensoryDisruptionUtility`):**
  - **Signal Beacon 0 Identification Radius:** Unmanned timber and stone signal beacons provide perimeter detection (Contact Tier) across 6 rings, but feature strictly 0 identification range.
  - **Terrain Masking Vision Horizon Alignment:** Corrected `SensoryManager.PopulateActiveVisionTiles` so masked mountainous hexes are not erroneously painted into the yellow identification horizon when viewed by non-penetrating sensors. Proximity sightline logic preserves direct optical observation for immediately adjacent hexes ($\le 1$ tile).
  - **Actionable Masking Telemetry:** Added clear contextual feedback to incursion inspect panes explaining when heraldry and weapon details are obscured by mountain terrain masking.
  - **Environmental Sensory Disruption (`SensoryDisruptionUtility`):** Split environmental disruption by power and sensor tier: `IsSolarFlareActive` (`SolarFlare`, `EMIField`) disrupts grid-powered colony `CompRadar` installations, `WorldObject_Satellite` orbital satellites, and electronic outposts (`AutomatedRelay`, `AutomatedSonar`), whereas `IsEclipseOrProlongedDarknessActive` (`Eclipse`, `VolcanicWinter`, `UnnaturalDarkness`, `SunBlocker`) specifically takes solar-powered `AutomatedRelay` and `AutomatedSonar` outposts `Offline` without interrupting grid-powered colony `CompRadar` installations or satellites; primitive optical `SignalBeacon` bonfires remain operational throughout.
- **5-Tab Mod Settings UI, Live CRT Scope Preview & Mountain Radar Shadows (`GeoscapeSettings`, `RadarScopePreview`, `RadarTerrainShadowStyle`):**
  - Reorganised Mod Settings into five latched tabs (`Sensory`, `Radar`, `Incursions`, `Geoscape`, `Diagnostics`).
  - Added a live $180\times180\text{ px}$ CRT `RadarScopePreview` widget inside the Radar tab and configurable Mountain Radar Shadow visualisation styles (`None`, `DashedContours`, `CellHatching`, `Both`).
- **Cross-Platform Linux / CachyOS Deployment Pipeline (`scripts/deploy-geoscape.sh`, `scripts/deploy-geoscape.ps1`, `Geoscape.csproj`):**
  - Added native Bash deployment automation script [`scripts/deploy-geoscape.sh`](scripts/deploy-geoscape.sh) targeting Linux distributions (including CachyOS and Ubuntu/Zorin) with native Steam, Snap, and Flatpak Steam path auto-detection, Flatpak sandbox permission checks and automatic read-only overrides (`flatpak override --user`), symlink and copy modes, assembly lock rotation for running game instances, build bypass (`--skip-build`), and rebuild flags.
  - Updated [`scripts/deploy-geoscape.ps1`](scripts/deploy-geoscape.ps1) with cross-platform environment detection (`$IsLinux`, `$IsMacOS`), automatically choosing `SymbolicLink` on Unix systems and preserving NTFS `Junction` on Windows.
  - Added MSBuild platform conditioning in `Geoscape.csproj` and `Geoscape.Tests.csproj` to resolve Linux Steam and Workshop paths automatically when building on non-Windows hosts.
  - Added `deploy:geoscape:linux` shortcut script in `package.json`.
- **4X Context Dispatch, Staging & Queued Outpost Construction (`CaravanExpeditionUtility`, `OutpostAssemblySpeedUtility`, `CaravanArrivalAction_ConstructOutpost`, `CaravanArrivalAction_HoldPosition`, `WorldSelector_HandleWorldClicks_Patch`, `WorldSelector_SelectFirstOrNextFrom_Patch`):**
  - **Colony & Source-Agnostic Contextual Dispatch:** Selecting a player colony or right-clicking any globe hex without pre-selecting a source surfaces proximity-sorted options across active player caravans and colonies (`Form caravan to Tile {tile}`, `Move caravan ...`, `Send caravan from ...`, and outpost construction/dismantling expeditions).
  - **Civilization-Style Settlement Staging (`CaravanArrivalAction_HoldPosition`):** Directs player caravans to march to settlement tiles and hold position outside (`"Move to hex (Hold position outside ...)"`) without entering or merging into the settlement map.
  - **Overlapping Entity Disambiguation (`WorldSelector_SelectFirstOrNextFrom_Patch`, `WorldSelector_SelectUnderMouse_Patch`):** Intercepts clicks on co-located world entities, settlements, and caravans with an X-COM style contact disambiguation menu.
  - **Automated Supply Pre-allocation & Builder-Scaled Assembly (`OutpostAssemblySpeedUtility`):** Pre-allocates exact construction materials (`100 Steel + 4 Components` for Automated Listening Posts, `120 Steel + 4 Components` for Automated Sonar Stations, `150 Wood/Stone` for Signal Beacons) and scales on-site assembly duration by lead builder speed (100%) plus assistants (50% each), clamped between `2,500` and `40,000` ticks with circadian shift awareness.
  - **Unified Outpost Labels & Arrival Execution:** Standardised outpost labels via `CaravanExpeditionUtility.GetListeningPostKindLabel` (`"Automated Listening Post"`, `"Automated Sonar Station"`, `"Signal Beacon"`) and automated construction upon arrival via `CaravanArrivalAction_ConstructOutpost`.
- **Grounded Storyteller Caravan Ambushes, Post-Retreat Pursuit & Encounter Dialogue (`IncidentWorker_Ambush_Patch`, `GroundedCaravanMeetingHelper`, `IncursionTacticalRetreatUtility`, `Pawn_ExitMap_Patch`, `WorldObject_Incursion`):**
  - Grounds storyteller enemy faction ambushes (`IncidentWorker_Ambush_EnemyFaction`) via `GroundedCaravanMeetingHelper.TryInterceptAmbush` into persistent `WorldObject_Incursion` entities on the Geoscape while leaving manhunter packs to vanilla behaviour.
  - **Post-Retreat Hostile Pursuit (`IncursionTacticalRetreatUtility.ResumeIncursionAfterCaravanRetreat`):** Evaluates surviving forces when a player caravan flees a tactical encounter map; able-bodied hostile warbands ($\ge 50\%$ fit survivors, `PursuitMinimumFitFraction = 0.5f`) actively give chase on the Geoscape (`SetPursuitTarget`), while battered or non-hostile forces resume their route or return home.
  - Guaranteed robust non-null faction assignment and explicit group kind synchronisation (`incursion.SetExplicitGroupKind(groupKind)`) for grounded storyteller caravan encounters, resolving null-faction errors and contradictory encounter dialogues.
- **Waylith Native `DeepProfiler` Instrumentation & Telemetry (`SensoryManager`, `InterFactionEncounterManager`):**
  - Native RimWorld / Waylith `Verse.DeepProfiler.Start` and `Verse.DeepProfiler.End` instrumentation blocks wrapping all core geoscape sensory passes:
    - `ProjectVigilance.PerformSensorySweep`: complete 250-tick sensory sweep execution.
    - `ProjectVigilance.SensorySweep.VisionUpdates`: active vision transitions, haze vertex updates, and dirty color flushing.
    - `ProjectVigilance.SensorySweep.TargetEvaluations`: per-contact detection and classification loop against active sensors.
    - `ProjectVigilance.InterFactionCollisions`: $O(M)$ tile-bucketed collision scans across all active incursions.
    - `ProjectVigilance.SkirmishResolution`: algebraic overland background skirmish resolution, casualty calculation, and aftermath site generation.
- **Zero-Allocation Policy & Pre-allocated Pooling:**
  - Audited and optimized hot paths on `TickRare` (250 ticks) ensuring exactly **0 bytes** allocated per steady-state sweep (`GC.GetAllocatedBytesForCurrentThread()` delta == 0).
  - Pre-allocated and recycled dictionary buckets (`tileBuckets` capacity 256), incursion list pools (`listPool` capacity 256 with 64 pre-allocated instances), sensor state tracking dictionaries, and cached static predicates (`StaleTargetPredicate`).
- **Measurable Benchmark & Automated Verification Suite (`Geoscape.Tests`, `PerformanceAndStressTests.cs`):**
  - Expanded the `Geoscape.Tests` automated MSTest suite to **406 unit tests** covering campaign rules, HMAC ledger integrity, coastal sonar traversal, optimistic navigation, outpost assembly, orbital logistics, grounded encounters, and sensory masking.
  - Simulated high-load planetary stress scenarios with **20 active radar installations** and **100 concurrent world incursions**.
  - Verified that steady-state sweep execution latency strictly satisfies the **$\le 1.0\text{ ms}$ budget** using `Stopwatch.GetTimestamp()`.
  - Verified that steady-state sweeps strictly generate **0 bytes of GC allocation** across both sensory passes and tile-bucketed collision sweeps.
  - Verified zero memory growth across 50 consecutive steady-state tick cycles.
- **Living World Inter-Faction Encounters (`InterFactionEncounterManager`, `WorldObject_EncounterAftermath`):**
  - **Tile-Bucketed Incursion Collisions ($O(M)$):** Evaluates collisions on `TickRare` (250 ticks) using pre-allocated tile buckets, completely eliminating $O(M^2)$ pairwise scans and triggering background skirmishes strictly when hostile or rival forces occupy identical tiles.
  - **Algebraic Background Skirmishes:** Pure algebraic resolution factoring in combat points, tech level multipliers (Animal 0.5x, Neolithic 0.8x, Medieval 1.0x, Industrial 1.25x, Spacer 1.5x, Ultra 1.75x, Archotech 2.0x), and tactical variance without spawning a tactical map.
  - **Persistent Encounter Aftermath Sites:** Clashes spawn salvageable wreckage sites on the world map containing trade loot and live casualty pawns harvested directly from the defeated force.
  - **Grounded Storyteller Caravan Encounters (`GroundedCaravanMeetingHelper`):** Harmony patches on `IncidentWorker_CaravanMeeting` and `IncidentWorker_CaravanDemand` grounding abstract storyteller caravan events into physical, travelling `WorldObject_Incursion` entities with persistent pawn rosters, cargo, and travel routes.
- **Two-Stage Early Warning Dispatcher & Non-Peeking Escalation (`EarlyWarningDispatcher`):**
  - Stage 1 (Outer Boundary Alert): Dispatches `LetterDefOf.ThreatSmall` upon crossing $R_{detect}$, rendering an amber pulsing blip with masked faction, threat points, and hidden path overlays.
  - Stage 2 (Identification Threshold): Gated by $R_{id}$ and target terrain masking; escalates hostiles to `LetterDefOf.ThreatBig` (red blip with faction crest, pawn count, weaponry, and ETA) and friendly merchants to `LetterDefOf.PositiveEvent`.
- **Dynamic Haze Reconnaissance & Camp Concealment (`HazeReconnaissanceManager`, `BreadcrumbRumourUtility`):**
  - Conceals dynamic quest and bandit camps spawned in unmonitored Haze sectors, suppressing instant global announcement letters until uncovered by radar sweeps, scout caravans, or rumours.
  - Suspends quest expiration timers (`TimeoutComp`) while sites remain concealed in the Haze so quests do not expire invisibly.
  - Breadcrumb rumour intelligence: Visiting trade caravans and travellers share reconnaissance on unmapped camps with 8-cardinal compass bearings.
  - Robust site despawn and removal lifecycle (`WorldObject.PostRemove` & `CheckUncoveredSites`): Intercepts dynamic sites cancelled, expired, or destroyed while concealed in the Haze, purging them from memory and preventing save-game bloat and missing cross-reference serialization errors.
- **Lightweight Geoscape Outposts (`WorldObject_ListeningPost`, `FloatMenuMakerWorld`):**
  - Lightweight, 100% unmanned, zero-TPS planetary outposts (`AutomatedRelay`, `AutomatedSonar`, and `SignalBeacon`) deployed directly onto world hexes without creating tactical maps or storing colonists in `WorldPawns`.
  - Streamlined world context actions: Right-click hex to construct outposts from carried caravan inventory (`100 Steel + 4 Components` for Automated Listening Posts, `120 Steel + 4 Components` for Automated Sonar Stations, `150 Wood/Stone` for Signal Beacons), dismantle for 75% material recovery, or repair sabotaged stations (`25 Steel + 1 Component`, `30 Steel + 1 Component`, or `30 Wood/Stone`).
  - Material tracking and stack-limit partitioning: Tracks specific consumed construction materials (`stuffDef`) on Signal Beacons (Wood vs Stone blocks), dynamically updating labels and inspect panes. Dismantling refunds 75% of the exact material type (112 items for beacons, 75 Steel + 3 Components for relays, 90 Steel + 3 Components for sonar stations), cleanly partitioned into valid item stacks respecting `stackLimit` (e.g. 75 + 37 items) to eliminate infinite wood transmutation and engine stack-overflow glitches.
- **Colony Technological Radar Infrastructure & Dual-Ring Interferometry (`CompRadar`, `CompProperties_Radar`):**
  - Explicit integer traversal rings across 5 sensory building tiers (Lookout Watchtower, Small Radar Dome, Phased Radar Array, SIGINT Decryption Console, Coastal Sonar Station).
  - Multi-dish interferometry: Fixed $R_{detect} = 24\text{ rings}$, synthetic aperture expanding $R_{id} = 10 \rightarrow 17 \rightarrow 22\text{ rings}$ at a locked 250-tick sweep cadence, and providing fail-safe redundancy.
  - Dynamic standby vs active power scaling (350W/750W, 800W/1,800W, 700W/1,400W).
  - Single-pass traversal optimization: Unified `ISensorProvider.TryGetDetectionDistance(target, out int distance)` evaluates planetary reach and step distance in a single BFS pass, eliminating redundant graph queries per sensor/target pair on the sweep hot path.
  - Model B+ "Vantage & Masking": High ground grants origin vantage bonuses (+1 to +3 rings); Mountainous terrain delays target classification until exiting into plains or decrypted by Spacer Phased Array + SIGINT.
- **Tactical Radar Coverage & Perimeter Outlines (`WorldDrawLayer_RadarCoverage`):**
  - GPU-instanced 3D mesh rendering dual-ring holographic perimeters and hexagonal honeycomb grid over active sensor envelopes with 5 tactical color palettes and background dimming.

#### Fixed

- **Pre-Entry Impassable Tile Safeguards & Unexplored Road Discount Masking (`WorldPathing_FindPath_Patch`, `OptimisticPathingUtility`):**
  - Added pre-entry impassability guards in `Caravan_PathFollower_SetupMoveIntoNextTile_Patch` and `Caravan_PathFollower_TryEnterNextPathTile_Patch` using `OptimisticPathingUtility.IsTileActuallyImpassable`, uncovering only the single blocked tile (`MarkSurroundingTilesExplored(tile, 0f)` with `maxSteps = 0`), invoking `NotifyCaravanVisionUpdated`, and halting via `StopDead()` when recovery does not replace the path—preventing caravans from stepping onto impassable tiles even after authorising a wider search radius.
  - Added `WorldGrid_GetRoadMovementDifficultyMultiplier_Patch` masking road movement discounts (`1.0f`) on unexplored tiles during optimistic routing and route planning so plotted paths cannot trace undiscovered roads in the shroud.
- **Caravan Route Visibility Masking (`WorldObject_Incursion.DrawVisibilityClippedSegment`, `GroundedCaravanMeetingHelper.GetTileDestinationLabel`):**
  - Clipped incursion path segments at active vision perimeters in `ClassicHazeOfWar` (midpoint clipping at vision boundaries) and masked unexplored destination settlement names in approaching-contact alerts as `"an uncharted destination"`.
- **Random Caravan Trade Loop Fix (`IncursionInterceptionUtility.ConsumeInterceptOrder`, `WorldObject_Incursion`, `CaravanArrivalAction_InterceptIncursion`):**
  - Consumed pending `CaravanArrivalAction_InterceptIncursion` arrival orders on interception (`StopDead()`) and enforced encounter cooldown timers (`IsCaravanOnCooldown`) on `1a` interception checks and arrival handling, while clearing any stale cooldown (`ResetCaravanCooldown`) when manually selecting `"Hail & Trade"`.
- **Outpost Kind Label Standardisation (`CaravanExpeditionUtility.GetListeningPostKindLabel`):**
  - Unified outpost kind labels (`"Automated Listening Post"`, `"Automated Sonar Station"`, `"Signal Beacon"`) across `WorldObject_ListeningPost`, `Dialog_FormCaravan_Patches`, and `OutpostAssemblySpeedUtility`.
- **WorldGrid Distance & Sensor Footprint Mathematical Alignment (`OrbitalFlightModel`):**
  - Fixed `IsTileWithinFootprint` which previously estimated hex distances using an arbitrary constant approximation (`1.8f`), causing mathematical footprints to diverge radically from visual overlays.
  - Replaced with RimWorld's native `Find.WorldGrid.ApproxDistanceInTiles(angularDistanceRadians)`, aligning mathematical sensor and speed boost calculations 1:1 with `GenDraw.DrawWorldRadiusRing` flood-fill geometry.
- **Comms Console Overhead Trade Deduplication & Operational Guards (`Building_CommsConsole_GetCommTargets_Patch`):**
  - Added a local `HashSet<string>` deduplication guard across yielded orbital comms options, preventing duplicate entries for overhead satellites.
  - Added an explicit `sat.CanTradeNow` operational check before yielding trade contacts, ensuring satellites only appear in the comms menu when active, powered, and in range.
- **Orbital Sprite Presentation & Icon Cleanup (`WorldObjects_Orbital.xml`):**
  - Replaced placeholder watchtower sprites (`Sites/Outpost`) with dedicated satellite icons (`World/WorldObjects/Expanding/Satellite`) and settlement platform markers.
- **Debug Tooling & Save State Hygiene (`DebugActionsVigilance`):**
  - Appended unique suffix identifiers (tick timestamp) to spawned orbital entities and merchant callsigns to prevent entity collisions.
  - Added paired cleanup debug actions: `Orbital: Clear All Satellites` and `Orbital: Despawn Overhead Satellites` for pristine testing hygiene.
- **Milestone Scope Gating & Experimental Content Guarding (`Buildings_Radar.xml`, `DebugActionsVigilance`):**
  - Gated experimental coastal sonar arrays (`Geoscape_SonarArray`, `Vigilance_ListeningPost_Sonar`) and non-standard satellite roles (Recon, Nav, Comms, Military) behind `Prefs.DevMode` and debug actions, stabilizing Milestone 1.3 around fully polished core features.
- **Headless Unit Test Safe Lifecycle (`WorldObject_Satellite`):**
  - Guarded against uninitialized `Find.WorldObjects` and `Find.FactionManager` singletons in `SetFactionSafe` and sensor status checks, allowing headless test runners to execute without mocking entire engine singletons.
- **Automated Test Suite Expansion (`Geoscape.Tests`):**
  - Expanded automated MSTest test coverage to **424 passing unit tests** across all campaign rules, orbital logistics, distance calculations, and sensory systems.

## [0.3.0] - 2026-10-26

### Added

- **Empty & Abandoned Settlement Hostile Incursion Tactical Hierarchy (`IncursionArrivalManager`, `WorldObject_Incursion`):**
  - Hostile incursions reaching an evacuated active player colony (zero conscious colonists present) or an abandoned settlement tile no longer abruptly disperse and vanish into thin air. Instead, they execute a 3-tier tactical decision hierarchy:
    - **Tier 1 (Probabilistic Caravan Tracking & Hot Pursuit):** Raiders actively scour the vacant site for signs of recent evacuation. If player caravans are within tracking radius ($\le 8$ hexes), raiders roll a tactical tracking chance based on technology level (Neolithic: 85%, Medieval: 65%, Industrial: 50%, Spacer: 45%, Archotech: 35%, Mechanoid: 30%), raid type (sapper penalty: -15%, hound/beast scent bonus: +15%), trail distance decay (-5%/hex), and active rainfall (-20%). On success, the incursion locks onto the fleeing caravan, transitions to hot pursuit (`[Pursuit]`), dynamically updates its intercept vector every 250 ticks as the caravan moves, and ambushes it upon reaching the same hex (`ExecuteHostileInterception(isAmbush: true)`).
    - **Tier 2 (Opportunistic Secondary Outpost Retargeting):** If tracking rolls fail or no caravans are in range, raiders evaluate reachable player colonies, camps, or listening outposts within striking distance ($\le 10$ hexes). If located, the incursion diverts course (`SetRetargetRoute`) and notifies the player via threat letter (`"Hostile Force Diverting"`) as it advances on the secondary target.
    - **Tier 3 (Fallback Ransack & Return Home March):** If no tracks are discovered and no secondary outposts are within range, the warband ransacks the vacant site and reverses course (`incursion.ReverseCourse`). The force physically marches across the Geoscape back to its origin base or friendly stronghold, remaining visible on sensors until safely exiting the map into home territory (`ReturnedHomeSafely`).

- **Central Contact Registry & Database Architecture (`ContactRegistry`):** Added a persistent `WorldComponent` tracking all active, engaged, retreating, and resolved planetary contacts indexed by unique `TrackingId`:
  - **Fast Query Service:** Provides global queries (`TryGetContact`, `GetContact`, `HostileContacts`, `RetreatingContacts`, `EngagedContacts`) and high-fidelity breakdown extraction (`ContactRosterBreakdown`) for human combatants, pack animals, mechanoids, health conditions, weapons, and provisions.
  - **Historical Operations Archive (`ContactArchiveRecord`):** Preserves an operations ledger for up to 150 resolved incursions (neutralized, departed, arrived at colony, or returned to base), recording departure/resolution ticks, initial vs final headcounts, member names, captives taken, and final outcome reasons.
- **Eager Deterministic Force Materialization (`WorldObject_Incursion.SetupIncursion`):** Incursions now pre-materialize their full deterministic force makeup (pawns, pack animals, mechanoids, weapons, armour, carried provisions, and merchant trade cargo) upon departure from their origin base rather than lazily on contact, placing them immediately into `WorldPawns` with GC protection (`KeepForever` and `ForcefullyKeptPawns`) and enabling continuous overland physiological simulation throughout their journey.
- **Night Owl & Schedule-Aware Caravan Rest (`Caravan_NightResting_Patch` & `ScoutHorizonSensor`):** Replaced vanilla RimWorld's hardcoded 22:00–06:00 player caravan rest lock with trait-aware (`NightOwl`) and `Pawn_TimetableTracker` (`Schedule` tab) rest and watch evaluation:
  - **Nocturnal / Night Owl Squads:** Colonists with the `NightOwl` trait on untouched default or all-`Anything` schedules automatically rest during daytime (**11:00–18:00** local time) and march through the night (**18:00–11:00**). Awake Night Owls negate the 50% nighttime darkness penalty on `ScoutHorizonSensor`, granting full 100% scout visibility through the night (while collapsing to `1.0` hex during their 11:00–18:00 daytime sleep window if no Daywalkers are present).
  - **Mixed Squad Majority Shift & 24/7 Watch:** Mixed caravans follow the majority circadian shift of conscious colonists for movement (defaulting to standard **22:00–06:00** rest on an exact 50/50 tie), while the opposite shift remains awake on camp watch—giving mixed parties uninterrupted **100% "day" visibility 24/7**.
  - **Schedule-Tab Override & Force-Marching:** Explicit `Sleep` or `Work`/`Recreation`/`Meditate` timetable assignments override default circadian windows, allowing custom caravan sleep shifts or force-marching through rest hours.
  - **Dynamic Rest Countdown (`CaravanNightRestUtility_LeftRestTicksAt_Patch`):** Accurately calculates remaining rest ticks when a player caravan camps outside standard 22:00–06:00 hours.
- **Threat-Aware Tactical Retreat Pathfinding (`IncursionTacticalRetreatUtility`):** Upgraded tactical retreat so fleeing colonists evaluate known/visible threats (hostile raiders, mechanoids, insectoids, and active turrets) across all four map borders and verify actual `PawnPath` trajectory exposure instead of blindly running to the nearest border into enemy fire.
- **Trader Loss & Trade Mission Abort Lifecycle (`WorldObject_Incursion.AbortTradeMission`, `Trigger_TraderLost`):**
  - If a trade caravan's designated merchant (e.g. Sandra) is killed or downed by third-party threats (wildlife, mechanoids, natural hazards, or crossfire), the expedition recognizes the mission cannot continue.
  - On tactical maps: `Trigger_TraderLost` transitions the caravan to an evasive exit (`LordToil_ExitMap(LocomotionUrgency.Jog)`), while surviving guards escort their pack animals and cargo toward safety.
  - On the Geoscape: The trade caravan cancels the rest of its itinerary, updates its contact classification to `"returning caravan (aborted mission)"`, and plots a retreat route back to their nearest faction stronghold or origin outpost via `IncursionOriginResolver.TryResolveRetreatRoute`.
  - Full arrival handling: returning survivors notify the player and cleanly disband into their home stronghold upon safe return.
- **Home Settlement Emergency Retreat:** Enabled retreating from besieged player settlements (`map.IsPlayerHome`) to form or join a player caravan on the Geoscape without vanishing into `WorldPawns`.
- **Humanlike Combat Break & Looting:** Restored opportunistic looting (`canSteal: true`) and casualty retreat transitions (`Trigger_FractionPawnsLost` / `LordToil_StealCover`) for humanlike hostile factions in field encounters and ambushes.

### Fixed

- **Idle Map Component Tick Performance Optimization (`MapComponent_OverlandAmbush`):**
  - Added an $O(1)$ fast-exit guard in `MapComponentTick` when the map has no active overland ambush, engaged incursion records, or tracked hostiles (`!isActive && !ambushSprung && engagements.Count == 0 && allEnemies.Count == 0`).
  - Replaced per-tick LINQ delegate closure allocations (`engagements.Any(e => !e.isDisengaged)`) with index-based loop `HasActiveEngagements()`.
  - Drops idle map component tick execution time from 0.250 ms to ~0.000 ms, eliminating CPU overhead on peaceful colony maps.
- **Headless Test WorldGrid Safe Lifecycle (`WorldObject_DrawPos_Patch`):**
  - Guarded `Find.World != null` before evaluating orbital space object stratification offsets, preventing headless unit test runners from encountering `NullReferenceException` in unmocked environments.
- **Hardcoded Settlement & Stronghold Name Removal (`IncursionRetreatManager`, `IncursionArrivalManager`, `WorldObject_Incursion`, `MapComponent_OverlandAmbush`, `SettlementUtility_Attack_Patch`):**
  - Eliminated hardcoded fallback strings (e.g. `"the colony"`, `"their stronghold"`, `"Colony territory"`, `"Hostile Warband"`, `"enemy forces"`, and `"the settlement"`) across letters, inspect panes, and tactical encounter records.
  - Dynamically queries world objects (`Find.WorldObjects.SettlementAt`, `MapParentAt`) to accurately reflect custom player colony names, multiple settlements, enemy strongholds (e.g. "Norwich Outpost" instead of generic "their stronghold"), and specific tile coordinates.
- **Save-Time Dangling Map Reference Elimination in Fleeing Raider Batches (`IncursionRetreatManager.RetreatBatch`):**
  - Resolved a save-time error where `IncursionRetreatManager.RetreatBatch` held a strong reference to `Map` via `Scribe_References.Look(ref map, "map")`. If raiders fled a temporary encounter map or `CaravansBattlefield` that was deinited before the 25-second batch timeout expired, saving the game triggered red errors from RimWorld's `DebugLoadIDsSavingErrorsChecker`.
  - Replaced `Map map` with `PlanetTile originTile` and `string settlementName`, completely eliminating dangling Map pointers and sanitizing dead or destroyed pawns prior to saving.
- **Stale WorldComponent Binding Leak Across World Loads (`ExternalFogCompatibility`, `SensoryManager`):**
  - Resolved an issue where returning to the main menu and loading a new game or different save left `ExternalFogCompatibility` bound to delegates and collections from the previous world.
  - Replaced one-shot `Initialize()` calls in `SensoryManager` with `ExternalFogCompatibility.ResetAndRescan()` during `FinalizeInit()`, ensuring fresh component discovery on each world load.
- **Destroyed Medicine Reuse in Overland Physiology Simulation (`WorldObject_Incursion.SimulatePawnsPhysiology`):**
  - Resolved an edge case where multiple wounded pawns tended in sequence could pass a destroyed medicine reference to `TendUtility.DoTend` after the first tend depleted the carried stack.
  - Added real-time destroyed/depletion validation and refreshed medicine lookups between successive tends.
- **Dead Captive Entity Spawning Guard in Stronghold Assaults (`SettlementUtility_Attack_Patch`):**
  - Added `!captive.Dead && !captive.Destroyed` guards before spawning incarcerated colonists during base assaults, preventing deceased captives from attempting to spawn as live pawns.
- **GitHub Actions Least-Privilege Permissions (`.github/workflows/*.yml`):**
  - Added explicit top-level `permissions: contents: read` across `format.yml`, `gitleaks.yml`, `ps-analyzer.yml`, and `spellcheck.yml` to prevent unintended privilege escalation from default repository tokens.
- **DRY Multi-Incursion Iteration Consolidation (`MapComponent_OverlandAmbush`, `IncursionTacticalRetreatUtility`, `Pawn_ExitMap_Patch`):**
  - Consolidated duplicate multi-incursion vs. single-source loops across `ExecuteStealthDisengage`, `ExecuteRetreat`, `CleanUpEncounterMap`, and `Pawn_ExitMap_Patch` by introducing `MapComponent_OverlandAmbush.GetActiveIncursionSummaries()`.
  - Removed over 120 lines of redundant boilerplate code while guaranteeing consistent handling across all retreat and disengage scenarios.
- **DRY Assembly Lock Rotation Script Modularisation (`scripts/lib/ModDeployHelper.ps1`):**
  - Extracted duplicated file-lock detection and rotation routines from `deploy-geoscape.ps1` and `package-release.ps1` into a shared, reusable PowerShell helper module.
- **Hot-Path Zero-Allocation Collision Loop Optimization (`WorldObject_Incursion.CheckInterceptionsAndPursuits`):**
  - Eliminated per-tick LINQ closure and list allocations in caravan interception and direct-tile collision checks, replacing them with index-based loops and lazy list initialization.

- **Dangling Deinited Map Reference in Tactical Encounter Letters (`ChoiceLetter_TacticalEncounter`):**
  - Resolved a save-time warning and future load error: `"Object with load ID Map_X is referenced (xml node name: battleMap) but is not deep-saved. This will cause errors during loading."` when saving after reforming a caravan from a tactical encounter map.
  - Root cause: When a player reformed a caravan from a `CaravansBattlefield` map, the temporary map was deinited and removed from `Find.Maps`. However, the tactical encounter letter (`ChoiceLetter_TacticalEncounter`) remaining in the letter stack/archive retained an unmanaged `Scribe_References.Look` to the deinited `battleMap`. Because deinited maps are not deep-saved, RimWorld's `DebugLoadIDsSavingErrorsChecker` flagged the dangling reference on save.
  - Pre-Save Reference Sanitization: Added pre-save validation in `ChoiceLetter_TacticalEncounter.ExposeData` to nullify references to deinited maps (`!Find.Maps.Contains(battleMap)`) and destroyed world objects before writing XML.
  - Auto-Dismissal on Map Deinitialisation: Implemented `CanShowInLetterStack` override to auto-dismiss obsolete tactical encounter and caravan reforming letters once the underlying battle map is deinited.
- **Tactical Ambush Disengagement & Battlefield Re-entry Loop (`WorldObject_Incursion`, `IncursionInterceptionUtility`, `MapComponent_OverlandAmbush`):**
  - Resolved an issue where evading an unaware overland raid or ambush by hiding until raiders exited the map immediately pulled the player's force back into a second duplicate encounter.
  - Root cause: When raiders reached the map perimeter and stepped off the map, `MapComponent_OverlandAmbush` marked the incursion disengaged and unflagged `IsEngagedInTacticalMap = false`, placing the force in retreat on the Geoscape. However, the incursion remained on the exact world tile where the tactical `CaravansBattlefield` map was still active. On the next tick, `WorldObject_Incursion.CheckInterceptionsAndPursuits` detected an active non-home map with conscious player pawns, failed to recognize the battlefield had already been engaged due to map IDs being pruned from `metCaravanIds`, and lacked retreat guards on battlefield transit. Consequently, it invoked `ExecuteBattlescapeTransit`, instantly respawning the exited raiders at the map edge to march across the map a second time.
  - Dedicated Map Encounter Tracking: Introduced persistent `metMapIds` tracking on `WorldObject_Incursion` to record visited and engaged map IDs independently from caravan IDs, preventing accidental pruning.
  - Tactical Map Re-entry Lockout: Guarded map collisions with `alreadyHandledByMap` and verified `ambushComp.Engagements`, ensuring an incursion that has engaged or transited across a map can never re-enter it.
  - Retreating & Turning-Back Ambush Suppression: Prevented retreating or turning-back hostile incursions from triggering battlefield transits or initiating surprise ambushes on caravans occupying their tile.
  - Encounter Cooldown Synchronization: Automatically applied a 15,000-tick (6 game hour) encounter cooldown to all player caravans on the battlefield upon disengagement or encounter initiation.
- **Empty Settlement Evacuated Caravan Interception & Mid-March Arrival Guards (`IncursionArrivalManager`, `WorldObject_Incursion`):**
  - Resolved an issue where hostile warbands arriving at an evacuated settlement while player colonists were formed in a caravan on the settlement hex (`0.0 hexes`) succeeded on their tracking roll but failed to pursue or engage, instead reporting that they ransacked vacant structures and reversed course.
  - Root cause: `IncursionOriginResolver.TryBuildPath(arrivalTile, targetCaravan.Tile)` explicitly returned `false` when `start == dest`. Because pathfinding failed for co-located caravans, the warband bypassed pursuit and fell through to Tier 3 ransack and reverse-course. On the subsequent tick, standing on the settlement hex re-triggered arrival logic, which lacked a destination distance check (`reachedDest`), immediately declaring `"returned home safely"` and destroying the incursion on tick 1 at the colony.
  - Direct Hex Interception Precedence: Reordered `WorldObject_Incursion.CheckInterceptionsAndPursuits` so world caravan collision checks take priority over settlement inspection. When player pawns are formed in a caravan on the same hex or gate distance (`dist < 0.25f`), raiders engage the mobile force immediately via `IncursionInterceptionUtility.ExecuteInterception(targetCaravan, incursion, isAmbush: true)`.
  - Robust Pursuit Pathfinding & Neighbour Fallback: Added direct neighbour fallback `{ currentIncursionTile, targetCaravan.Tile }` when pathfinding between adjacent tiles, ensuring overland pursuit reliably locks onto moving caravans.
  - Destination Verification on Return & Retreat: Guarded `ExecuteArrival` for turning back and retreating forces with `reachedDest`, verifying that the force has actually arrived at the terminus of its multi-tile return route before declaring safe arrival or deregistering the contact.
- **Empty Settlement Peaceful Incursion Return March & Accurate Outcome Logging (`IncursionArrivalManager`, `WorldObject_Incursion`):**
  - Resolved an issue where peaceful trade caravans and visitor groups reaching an empty/evacuated settlement displayed a message stating they "returned home", but were immediately destroyed in place and logged in `ContactRegistry` as `"Neutralized"`, causing their contacts to vanish from the Geoscape.
  - Peaceful visitors and traders finding no colonists present now physically turn back (`ReverseCourse`), remaining active on the Geoscape as visible contacts with updated inspect status (`Status: Returning home`) as they march back to their home territory.
  - Upon reaching their home base, they safely disband with outcome `"ReturnedHomeSafely"`.
  - Fixed false `"Neutralized"` outcome logging in `ContactRegistry` across all incursion arrival, visit, trade, and dispersal paths (properly logging `"TradedAtColony"`, `"VisitedColony"`, `"AssaultedColony"`, `"DispersedNoDefenders"`, and `"ReturnedHomeSafely"`).
  - Fixed an `ArgumentOutOfRangeException` risk in `WorldObject_Incursion.ReverseCourse` when reversing completed destination paths.
- **Dangling World Pawn Relation Sanitization on Save (`WorldObject_Incursion`):**
  - Resolved harmless but noisy load-time warnings: `"Could not resolve reference to object with loadID Thing_Human... curParent=RimWorld.DirectPawnRelation"` and `"Pawn [Name] has relation 'ExLover' with null pawn after loading. This means that we forgot to serialize pawns somewhere..."`.
  - Root cause: When RimWorld generates background pawns for an incursion, procedural relation generators occasionally roll non-essential relationships (e.g., ex-lovers) pointing to ephemeral world pawns that RimWorld's `WorldPawnGC` immediately discards. Because the incursion pawn is kept in `WorldPawns`, its relationship tracker saved a reference to the discarded pawn's ID, which failed to resolve upon loading before being auto-pruned by vanilla `Pawn_RelationsTracker`.
  - Added pre-save relationship sanitization (`SanitizeDanglingRelations`) in `WorldObject_Incursion.ExposeData` to clean up references to discarded or non-serialized world pawns before saving, eliminating cross-reference warnings on game load.
- **Trade Caravan Loot Persistence & Pack Animal Cargo Transportation (`WorldObject_Incursion`, `IncursionInterceptionUtility`):**
  - Resolved an issue where trade caravans in hostile or repeated encounters dropped their entire inventory of trade goods in a pile on the floor at their spawn position rather than acting as a functioning caravan.
  - Root cause: `IncursionInterceptionUtility.ExecuteHostileInterception` previously called `GenPlace.TryPlaceThing` on every item in `incursion.TradeStock`, littering the battlefield with trade goods and emptying the caravan's stock.
  - Replaced floor-dumping with bidirectional cargo lifecycle synchronization (`SyncCargoFromTradeStockToPawns` and `SyncCargoFromPawnsToTradeStock`):
    - When transitioning to a tactical encounter or battlescape transit map, `incursion.TradeStock` is loaded directly into the `pawn.inventory.innerContainer` of the caravan's carrier pack animals (dromedaries, muffalos, etc., falling back to humanoids if animals are absent).
    - Caravans physically carry their goods across the map during combat, transit, and evasive retreats. If a pack animal is killed or downed in combat, vanilla RimWorld drops that animal's cargo on the spot for looting.
    - When surviving caravan pawns exit or retreat from the map, their carried items are gathered back into `incursion.TradeStock`, preserving surviving trade cargo seamlessly across subsequent Geoscape interactions and sector encounters without cargo loss or duplication.
- **False Log Warning in Haze of War Color Uploads (`WorldDrawLayer_HazeOfWar`):**
  - Resolved periodic log warnings: `"Finalizing mesh which is already finalized. Did you forget to call Clear()?"` during caravan movement in Classic Haze of War.
  - Root cause: RimWorld's `LayerSubMesh.FinalizeMesh` warns if `finalized == true`. Because `WorldDrawLayer_HazeOfWar.ApplyDirtyColors()` updates vertex colors in-place without re-clearing static 3D geometry, `finalized` remained `true` from the prior frame.
  - Reset `subMeshes[subIdx].finalized = false;` immediately before calling `FinalizeMesh(MeshParts.Colors)`, silencing the false warning while keeping in-place GPU color uploads fast and allocation-free.
- **Trade Caravan Persistence & Trader Status Preservation Across Map Transitions (`WorldObject_Incursion`, `PawnComponentsUtility_AddAndRemoveDynamicComponents_Patch`, `IncursionTrackingHelper`):**
  - Resolved an issue where transiting merchant traders (e.g. bulk goods traders like Sandra) lost their trader status, trade bubble icon, and `TraderKindDef` upon transiting between maps or after reforming caravans on the Geoscape.
  - Root cause: vanilla RimWorld's `WorldPawns.PassToWorld` triggers `Notify_PassedToWorld` -> `Pawn_MindState.Reset()`, which resets `wantsToTradeWithColony = false`. When the pawn was spawned into the next sector, `PawnComponentsUtility.AddAndRemoveDynamicComponents` saw `wantsToTradeWithColony == false` and wiped `pawn.trader = null`, permanently destroying the pawn's `TraderKindDef`.
  - Added Harmony patches on `PawnComponentsUtility.AddAndRemoveDynamicComponents` and `WorldPawns.PassToWorld` to safeguard trader pawns of active trade incursions, ensuring `wantsToTradeWithColony = true` and `traderKind` are preserved and re-linked before and after spawn/despawn cycles.
  - Explicitly tracked `TraderPawn` and `explicitTraderKind` on `WorldObject_Incursion` with full Scribe save/load persistence so merchant roles persist indefinitely across multiple visited sectors.
- **Neutral Caravan False Alarm & Roadside Trading in Tactical Transit (`LordJob_IncursionTransit` & `IncursionInterceptionUtility`):**
  - Resolved an issue where friendly or neutral trade caravans transiting a tactical map falsely treated approaching player colonists as hostile ambushers within 18 cells, triggering panicked evasion and broadcasting `"Gunfire ahead! [Travellers] have detected danger..."` when no gunfire had occurred.
  - Neutral and friendly transiting incursions now ignore player colonists and only enter evasion if they hear actual combat gunfire, suffer damage, or spot true hostiles (enemies to their faction or aggressive manhunter animals).
  - Added situational threat messaging distinguishing between actual gunfire sounds heard and visual hostiles spotted.
  - Enabled roadside trading during peaceful map crossings by setting `wantsToTradeWithColony = true` on spawned merchant traders in `ExecuteBattlescapeTransit`.
- **Asymmetric Fog-of-War Hex Uncovering & Corner Clipping:** Switched fog exploration, active vision perimeters, and sensor ranges from continuous spherical geodesic distance (`ApproxDistanceInTiles`) to discrete **Topological Hex Steps** (`FloodFillTopological` & `TraversalDistanceBetween`):
  - Fixed settlement and caravan vision boundaries clipping corner tiles (e.g. bottom-left and top-right) and protruding teeth (upper-left) caused by RimWorld's Goldberg icosahedron distortion.
  - Guaranteed 100% geometric symmetry: outer active vision boundaries and fog reveals now form a clean, regular hexagonal polygon with identical hex step lengths in all directions (_Civilization_ style).
  - Aligned contact detection and optical identification thresholds directly with the visible outer cyan and inner orange boundary rings.
- **Geoscape Fog-of-War Movement Lag & Mesh Re-Triangulation Hitching:** Completely eliminated the 100–250ms freeze when moving caravans uncover new tiles in Classic Haze of War mode:
  - **Dynamic In-Place Vertex Colors:** Replaced full-globe mesh re-triangulation in `WorldDrawLayer_HazeOfWar` with pre-computed static 3D hex geometry and in-place vertex color modification (`LayerSubMesh.FinalizeMesh(MeshParts.Colors)`), dropping frame latency per reveal from ~200ms to < 0.1ms (~2,000× speedup).
  - **Selective World Layer Invalidation:** Eliminated global re-render churn by replacing blind `SetDirty()` calls on `WorldObjects_Expandable`, `WorldObjects_NonExpandable`, and `WorldDrawLayer_Landmarks` with targeted discovery checks that only invalidate layers when an actual shrouded object, settlement, or landmark feature center is uncovered.
  - **Time-Sliced Geometry Initialization:** Time-sliced the initial globe mesh construction across an incremental coroutine yielding every 3ms (`Stopwatch`), preventing game startup or world generation freezes.
  - **High-Frequency 5-Tick Caravan Movement Polling:** Added 5-tick caravan coordinate sampling in `SensoryManager` so fog uncovers smoothly and instantaneously as a caravan crosses hex borders without waiting for the 250-tick pulse.
- Fixed concealed overland ambushes immediately alerting enemy columns or routing their transit path through the player's deployment zone.
- Fixed multi-caravan tactical encounters throwing `Tried to add pawn to lord ... already a member of lord` errors when secondary transiting incursions shared a battle map.
- Fixed `Lord owns a free world pawn` error when despawning hostile raiders during a player settlement evacuation.
- Fixed formerly-neutral trade caravans that turned hostile en route displaying a false "found no defenders and dispersed" message upon arriving to assault a player settlement.

## [0.2.0] - 2026-10-19

### Added

- Comprehensive Community FAQ ([`docs/faq.md`](docs/faq.md)) addressing modded faction compatibility (Vanilla Factions Expanded, Medieval Overhaul), tactical combat overhauls (Combat Extended, CAI 5000), Rim War architectural comparisons, and 1.6 backport evaluations.
- Steam Workshop Collection badges and cross-links across project documentation.
- Architectural specifications for 3-tier visibility modes (Planetary Surveillance, Classic Haze of War, Omniscient) and 5-tier contact intelligence progression in [`docs/modules/geoscape-and-radar.md`](docs/modules/geoscape-and-radar.md).
- Decoupled internal namespace design rules (`World`, `Sensory`, `Tactical`) in [`docs/architecture/modular-system.md`](docs/architecture/modular-system.md) to guarantee clean future standalone extraction.
- Dynamic sensory tracking fidelity distinction: discrete 250-tick sweep jumps for radar/sonar blips vs smooth 60 FPS spherical interpolation (`Vector3.Slerp`) for direct optical vision in [`docs/modules/geoscape-and-radar.md`](docs/modules/geoscape-and-radar.md).
- Planetary simulation lifecycle optimisations: complete off-world render skipping (`WorldRendererUtility.WorldRenderedNow == false`), peacetime sweep early-exit when zero incursions are active, stationary sensor caching, and Omniscient bypass.
- Baseline Scout Horizon lookout system providing line-of-sight early warning for colonies (~5 hexes) and caravans (~3 hexes).
- Two-Stage Early Warning Escalation: Removed internal faction cheat so all incoming forces (hostile raids, trade caravans, visitors) generate an **Unidentified Contact** alert (`ThreatSmall`) and amber blip at the outer 5-hex perimeter, escalating to a **Classified Confirmation** (`ThreatBig` for raids, `PositiveEvent` for friendly caravans) once within close visual range (~2.2 hexes) or field reconnaissance.
- **Tactical Ingress Diversification & Anti-Funnel Pathing:** Implemented off-road approach waypoints (~4–7 hexes outside the target colony) and spherical compass quadrants (`Left`, `Right`, `Rear`) in `IncursionOriginResolver` to eliminate highway magnetism and prevent raiders from funnelling down predictable road corridors.
- **Faction Movement Doctrines:** Differentiated pathing doctrines across factions—friendly trade caravans stick to highways (0% flank), Mechanoids march in direct geodesic lines (0%), Outlanders/Pirates flank occasionally (50%), and Neolithic Tribal Warbands prioritise wilderness cover and flanking vectors (80%).
- **Multi-Vector Compass Pincers:** Enforced distinct compass approach quadrants for multi-column assaults to execute coordinated pincer strikes around the settlement.
- **Calm Tactical Amber Pulse:** Replaced high-frequency 5Hz triangle strobe with a smooth 2.5s sinusoidal breathing beacon for Unidentified Contacts across both world mesh rendering and expanding icons.
- **Native Planetary Haze of War Mesh (`WorldDrawLayer_HazeOfWar`):** Implemented native 3D mesh overlay on the RimWorld 1.7 multi-layer planetary grid (`PlanetLayer.WorldDrawLayers`) for Classic Haze mode. Triangulates sector fan geometry over altitude `0.042f` with `WorldMaterials.VertexColorTransparent`, drawing 100% opaque obsidian shroud over unexplored sectors, translucent slate-grey haze (~55% opacity) over unmonitored sectors, and crystal-clear cutouts for active sensory perimeters. Features zero-allocation submesh reuse and instant single-pass mesh finalisation.
- **WorldObject Fog Occlusion & Information Security:** Added Harmony patches (`WorldObject_Visibility_Patch`) across `ExpandableWorldObjectsUtility.HiddenByRules`, `WorldObject.SelectableNow`, `WorldObjectSelectionUtility.VisibleToCameraNow`, and `GenWorldUI.WorldObjectsUnderMouse`. Non-player outposts, cities, settlements, quest sites, and ruins in unexplored shrouded sectors have their 2D expanding icons hidden, mouse hover tooltips suppressed, and selection blocked. Explored static settlements remain visible through the translucent haze veil.
- **Instant World Load & Zero-Flicker Initialization:** Eagerly initialized the exploration bitmask and executed an initial sensory sweep during `SensoryManager.FinalizeInit(bool fromLoad)` before the globe renders. Defaulted unallocated bitset queries to shrouded (`false`), eliminating the initial flash where all sectors briefly appeared grey before turning black.
- **Soft Compatibility with Community Fog Mods:** Implemented `ExternalFogCompatibility` soft reflection bridge detecting external planetary fog mods (such as D4egon's _World Fog of War_ `#3765828104`, _Rimworld Exploration Mode_, and VEF-compatible fog grids) without hard assembly dependencies on `VanillaExpandedFramework.dll`. Bi-directionally reads external revealed tile state and propagates scout/radar reveals into external grids.
- **Dynamic Incursion Classification & Information Security:** Differentiated planetary contacts into tactical groups (`HostileWarband`, `TradeCaravan`, `Visitors`, `Travelers`, `TributeCollector`, `Pilgrims`, `Beggars`, `AlliedReinforcements`). Concealed underlying entity types and def descriptions when at `Contact` intelligence tier, presenting a neutral label ("Unidentified Contact") and atmospheric reconnaissance text on inspect and Info cards, while unlocking tailored labels upon classification.
- **Empty Settlement Arrival Notifications:** Handled friendly visitors and caravans arriving at an evacuated or unoccupied colony (zero conscious colonists present). Instead of silently vanishing due to vanilla visitor job-giver failures, a historical notification informs the player that the travellers arrived, found no colonists present, and departed safely.
- **Tech-Level-Aware Sensory Narrative & Vocabulary Adaptation:** Implemented `SensoryNarrativeUtility` dynamically altering world map labels, inspect telemetry, and early warning letters based on the player colony's technology tier (`TechLevel`) and the detecting sensor's nature (`IsTechnological`). Tribal and Medieval colonies receive immersive low-tech vocabulary ("Approaching Strangers", settlement watchers/spotters, horizon dust, and warrior battle preparations) rather than sci-fi techno-babble ("radar telemetry", "long-range sensors"). Industrial and Spacer factions continue to receive modern tactical alerts.
- **Click & Marquee Selection Lockout for Shrouded & Undetected Objects:** Sealed selection exploits by patching `WorldSelector.Select` and `WorldObjectSelectionUtility.MultiSelectableWorldObjectsInScreenRectDistinct` as well as overriding `WorldObject_Incursion.NeverMultiSelect`, preventing players from clicking or drag-selecting unrevealed world objects or undetected incursions.
- **Nighttime Visual Horizon & Alertness Simulation:** Naked-eye optical lookouts on colonies and caravans suffer a 50% detection radius penalty during planetary darkness (`GenCelestial.CurCelestialSunGlow < 0.35f`). If 100% of conscious colonists on the map are asleep in bed, vision collapses to an unattended 1.0-hex perimeter. Dynamic sensor labels update to "Night Watchers", "Sleeping Lookouts", or "Asleep in Camp".
- **Biological Incursion Night Resting & Campfires:** Living mortal factions (Tribals, Outlanders, Pirates, Empire, neutral traders, visitors) halt overland movement and make camp between 22:00 and 06:00 local solar time using `CaravanNightRestUtility.RestingNowAt(Tile)`. Mechanoids and anomaly horrors march relentlessly 24/7. Contacts camped for the night display stationary status, dawn resumption countdowns, and campfire observations.
- **Watertight Shroud & Info Card Button Suppression:** Patched `WorldInspectPane.DoInspectPaneButtons` to suppress the Info Card ('i') button when clicking unexplored shroud tiles in Classic Haze of War, preventing biome, rock type, and terrain leakages.
- **Cell Inspector Shrouding & Loss-of-Contact Deselection:** Patched `CellInspectorDrawer.DrawWorldInspector` to block Left Alt inspection on unexplored shroud hexes, and implemented instant auto-deselection and travel-line overlay suppression when contacts move outside sensor range.
- **X-COM Style Persistent Tracking IDs:** Implemented monotonic sequential tracking IDs allocated on first detection (`Contact-1`, `Contact-2` for Industrial/Spacer; `Strangers #1`, `Strangers #2` for Tribal/Medieval). Target IDs persist across the incursion's entire lifespan, preserving continuity through radar dead zones, night rest, and classification escalations (`Hostile Warband [Contact-1]`), serialized into `SensoryManager` and `WorldObject_Incursion` save data.

### Changed

- Scoped CI spellcheck workflow (`.github/workflows/spellcheck.yml`) and `cspell.json` to target documentation and prevent false positives on C# engine symbols and scripts.

## [0.1.0] - 2026-10-18

### Added

- **Physical Incursion Engine:** Replaced instantaneous map-edge pawn materialisation with real-time planetary transit across the `WorldGrid` for walk-in enemy raids (`IncidentWorker_RaidEnemy`) and friendly trade caravans (`IncidentWorker_TraderCaravanArrival`).
- **Dynamic Origin Resolution:** Added `IncursionOriginResolver` to locate nearest faction settlements or establish procedural wilderness staging sites based on terrain accessibility.
- **Realistic Transit Simulation:** Implemented `IncursionMovementHandler` computing tile-by-tile pathing, biome travel costs, and live ETAs (hours to days depending on terrain).
- **Tactical Map Rendering:** Added composite dual-layer world rendering in `WorldObject_Incursion`:
  - Quad alignment fixed to point naturally toward planetary North at all camera zoom levels.
  - Distinct IFF colouring: Alert Crimson Red for hostile raids and Cool Cyan for friendly/neutral caravans.
  - Caravan marching silhouette underlay combined with an upright, prominent faction crest overlay.
- **Interactive Incursion Telemetry:** Added custom world inspect strings displaying originating faction, remaining distance, live ETA, and combat threat rating.
- **Storyteller & Cooldown Integration:** Added `IncursionArrivalManager` to trigger incidents upon physical hex arrival, with configurable options to reset `lastThreatBigTick` to prevent storyteller threat stacking.
- **Save/Load State Resilience:** Built full Scribe serialization (`Scribe_Values`, `Scribe_References`, `Scribe_Deep`) so ongoing incursions persist across game save cycles.
- **In-Game Settings Dialogue:** Added `GeoscapeMod` and `GeoscapeSettings` allowing players to configure threat cooldown resets and transit speed multipliers.
- **Architectural Specifications & Master Vision:** Comprehensive technical documentation for Geoscape & Radar, Interception, Containment & Biology, Invasion Campaign, Aquatic Operations (TftD), and DLC integrations.

[Unreleased]: https://github.com/CTOUT/Project-Vigilance/compare/v0.5.0...HEAD
[0.5.0]: https://github.com/CTOUT/Project-Vigilance/compare/v0.4.2...v0.5.0
[0.4.2]: https://github.com/CTOUT/Project-Vigilance/compare/v0.4.1...v0.4.2
[0.4.1]: https://github.com/CTOUT/Project-Vigilance/compare/v0.4.0...v0.4.1
[0.4.0]: https://github.com/CTOUT/Project-Vigilance/compare/v0.3.0...v0.4.0
[0.3.0]: https://github.com/CTOUT/Project-Vigilance/compare/v0.2.0...v0.3.0
[0.2.0]: https://github.com/CTOUT/Project-Vigilance/compare/v0.1.0...v0.2.0
[0.1.0]: https://github.com/CTOUT/Project-Vigilance/releases/tag/v0.1.0
