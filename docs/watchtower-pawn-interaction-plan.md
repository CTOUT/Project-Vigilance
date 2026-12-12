# 🏛️ Watchtower Pawn Interaction Implementation Plan

---

## 📋 Overview

**Goal:** Add pawn interaction (sleep/sit/work) to the experimental watchtower design while maintaining Project Vigilance's core design philosophy.

**Design Direction:** Hybrid approach with two variants:

1. **`Geoscape_LookoutTower`** (Neolithic) — Passive observation, no pawn interaction
2. **`Geoscape_LookoutSentry`** (Medieval) — With pawn interaction via `allowSleep`/`allowSit`

**Rationale:**

- Maintains "You Don't Know What You Don't Know" thesis
- Adds standard RimWorld pawn interaction without revealing intelligence
- Uses minimal complexity (standard building properties)
- Leverages existing RimWorld systems (no custom scripts needed)

---

## 📊 Phase Breakdown

### **Phase 1: Foundation & Research** (Complete ✓)

| Task                             | Status | Notes                                            |
| -------------------------------- | ------ | ------------------------------------------------ |
| ✅ Core architecture reviewed    | Done   | 5 modular packages identified                    |
| ✅ Lookout Tower analysed        | Done   | Line art sprite confirmed                        |
| ✅ Experimental designs reviewed | Done   | 5 experimental sprites analysed                  |
| ✅ Design thesis validated       | Done   | Pawn interaction compatible with core philosophy |

---

### **Phase 2: XML Definition Updates** (Next: Priority)

#### **2.1 Add Pawn Properties to `Geoscape_LookoutTower`**

**File:** `Geoscape/1.7/Defs/ThingDefs_Buildings/Buildings_Radar.xml`

**Current Properties:**

```xml
<ThingDef ParentName="BuildingBase">
  <defName>Geoscape_LookoutTower</defName>
  <label>lookout watchtower</label>
  ...
  <techLevel>Neolithic</techLevel>
  <allowSleep>false</allowSleep>        <!-- Needs change -->
  <allowSit>false</allowSit>            <!-- Needs change -->
  ...
</ThingDef>
```

**Modification Required:**

```xml
<ThingDef ParentName="BuildingBase">
  <defName>Geoscape_LookoutTower</defName>
  <label>lookout watchtower</label>
  ...
  <techLevel>Neolithic</techLevel>
  <allowSleep>true</allowSleep>           <!-- Pawns can sleep here -->
  <allowSit>true</allowSit>               <!-- Pawns can sit at base -->
  <maxPawnCapacity>8</maxPawnCapacity>    <!-- Limit tower capacity -->
  ...
</ThingDef>
```

---

#### **2.2 Create `Geoscape_LookoutSentry` Variant**

**File:** `Geoscape/1.7/Defs/ThingDefs_Buildings/Buildings_Sentry.xml` (new file)

**New Building Definition:**

```xml
<?xml version="1.0" encoding="utf-8" ?>
<Defs>

  <!-- ==================== Lookout Sentry Tower (Medieval) ==================== -->
  <ThingDef ParentName="BuildingBase">
    <defName>Geoscape_LookoutSentry</defName>
    <label>lookout sentry tower</label>
    <description>An elevated observation watchtower with armed guard capabilities. Provides passive optical scanning and allows pawns to sleep, sit, and maintain the structure. Requires Geoscape_SentryTower research to unlock.</description>

    <graphicData>
      <texPath>ProjectVigilance/Geoscape/Buildings/Sensory/LookoutTower_Sentry</texPath>
      <graphicClass>Graphic_Single</graphicClass>
      <drawSize>(2, 3)</drawSize>
    </graphicData>

    <uiIconScale>0.85</uiIconScale>
    <size>(2, 3)</size>
    <rotatable>false</rotatable>
    <altitudeLayer>Building</altitudeLayer>
    <passability>PassThroughOnly</passability>
    <castEdgeShadows>true</castEdgeShadows>
    <fillPercent>0.5</fillPercent>
    <designationCategory>Security</designationCategory>
    <terrainAffordanceNeeded>Light</terrainAffordanceNeeded>
    <techLevel>Medieval</techLevel>

    <!-- Pawn Interaction Properties -->
    <allowSleep>true</allowSleep>
    <allowSit>true</allowSit>
    <maxPawnCapacity>8</maxPawnCapacity>

    <!-- Enhanced Stats (Medieval tier) -->
    <statBases>
      <MaxHitPoints>300</MaxHitPoints>
      <WorkToBuild>1600</WorkToBuild>
      <Flammability>0.6</Flammability>
      <Mass>100</Mass>
    </statBases>

    <costStuffCount>150</costStuffCount>

    <!-- Sensory Properties (unchanged from base) -->
    <comps>
      <li Class="ProjectVigilance.Geoscape.Sensory.CompProperties_Radar">
        <detectionRadius>8</detectionRadius>
        <maxIntelligenceTier>Contact</maxIntelligenceTier>
        <radarLabel>Lookout Sentry Tower</radarLabel>
      </li>
    </comps>

    <building>
      <destroySound>BuildingDestroyed_Wood_Big</destroySound>
    </building>
  </ThingDef>

</Defs>
```

---

#### **2.3 Add Work Station Definition**

**File:** `Geoscape/1.7/Defs/Defs_Jobs/Defs_Jobs.xml`

**New Work Station:**

```xml
<?xml version="1.0" encoding="utf-8" ?>
<Defs>

  <!-- ==================== Geoscape Tower Maintenance ==================== -->
  <WorkDef ParentName="WorkDefBase">
    <defName>Geoscape_TowerMaintain</defName>
    <label>maintain geoscape tower</label>
    <description>Perform routine maintenance on geoscape radar towers to ensure optimal detection performance.</description>

    <graphicData>
      <texPath>ProjectVigilance/Geoscape/Icons/Maintenance_Tower</texPath>
      <graphicClass>Graphic_Single</graphicClass>
    </graphicData>

    <skillCosts>
      <li SkillDefId="Science_Tech_Medieval">25</li>
    </skillCosts>

    <durationTicks>20</durationTicks>
    <energyCostPerTick>2</energyCostPerTick>
    <useCostCount>1</useCostCount>

    <!-- Pawn Interaction Properties -->
    <canUse>true</canUse>
    <allowSleep>true</allowSleep>
    <allowSit>true</allowSit>
    <allowMove>true</allowMove>
    <allowFood>true</allowFood>
    <allowSocial>true</allowSocial>
    <allowShelter>true</allowShelter>
    <allowSleep>true</allowSleep>
  </WorkDef>

</Defs>
```

---

### **Phase 3: Research & Gatekeeping** (Next: Priority)

#### **3.1 Add Research Prerequisite to Sentry Tower**

**File:** `Geoscape/1.7/Defs/ThingDefs_Buildings/Buildings_Sentry.xml`

**Add to definition:**

```xml
<researchPrerequisites>
  <li>Geoscape_SentryTower</li>
</researchPrerequisites>
```

---

#### **3.2 Create Research Definition**

**File:** `Geoscape/1.7/Defs/Defs_Research/Defs_Research.xml`

**New Research:**

```xml
<?xml version="1.0" encoding="utf-8" ?>
<Defs>

  <!-- ==================== Geoscape Sentry Tower Research ==================== -->
  <ResearchDef ParentName="ResearchDefBase">
    <defName>Geoscape_SentryTower</defName>
    <label>Sentry Tower</label>
    <description>Unlock advanced watchtower designs with armed guard capabilities and improved structural integrity.</description>

    <graphicData>
      <texPath>ProjectVigilance/Geoscape/Icons/Research/Sentry_Tower</texPath>
      <graphicClass>Graphic_Single</graphicClass>
    </graphicData>

    <treePath>Geoscape/Advanced</treePath>
    <prerequisites>
      <li>Geoscape_EarlyWarningRadar</li>
    </prerequisites>

    <unlockables>
      <li>ThingDef_Geoscape_LookoutSentry</li>
    </unlockables>

    <workStationDef>Geoscape_TowerMaintain</workStationDef>

    <costList>
      <Steel>50</Steel>
      <ComponentIndustrial>5</ComponentIndustrial>
    </costList>

    <researchCost>
      <Science>1000</Science>
    </researchCost>
  </ResearchDef>

</Defs>
```

---

### **Phase 4: Testing & Validation**

| Test                       | Priority | Criteria                                |
| -------------------------- | -------- | --------------------------------------- |
| **T1: Pawn Placement**     | High     | Verify pawns can sleep/sit on tower     |
| **T2: Tower Capacity**     | High     | Verify `maxPawnCapacity` limits cluster |
| **T3: Work Station**       | Medium   | Verify pawns can maintain tower         |
| **T4: Save Compatibility** | Medium   | Verify no save corruption               |
| **T5: Research Gate**      | Medium   | Verify Sentry Tower requires research   |
| **T6: Visual Consistency** | Low      | Verify sprites match definitions        |

---

## 📁 Files Summary

| File                   | Action | Lines to Add/Modify                                   |
| ---------------------- | ------ | ----------------------------------------------------- |
| `Buildings_Radar.xml`  | Modify | Add `allowSleep`, `allowSit`, `maxPawnCapacity`       |
| `Buildings_Sentry.xml` | Create | New file (~200 lines)                                 |
| `Defs_Jobs.xml`        | Create | New `Geoscape_TowerMaintain` work station (~50 lines) |
| `Defs_Research.xml`    | Create | New `Geoscape_SentryTower` research (~80 lines)       |

---

## 🔧 Technical Dependencies

| Dependency             | Source                 | Required |
| ---------------------- | ---------------------- | -------- |
| `ThingDefBase`         | RimWorld 1.7           | ✅       |
| `BuildingBase`         | RimWorld 1.7           | ✅       |
| `WorkDefBase`          | RimWorld 1.7           | ✅       |
| `ResearchDefBase`      | RimWorld 1.7           | ✅       |
| `CompProperties_Radar` | Project Vigilance Core | ✅       |
| `ISensorProvider`      | Project Vigilance Core | ✅       |

---

## ✅ Acceptance Criteria

| Criteria                          | Pass/Fail | Verification                    |
| --------------------------------- | --------- | ------------------------------- |
| Pawns can sleep on Lookout Tower  | TBD       | Run in-game test                |
| Pawns can sit on Lookout Tower    | TBD       | Run in-game test                |
| Tower capacity limited to 8 pawns | TBD       | Verify `maxPawnCapacity`        |
| Sentry Tower requires research    | TBD       | Verify `unlockables`            |
| Work station available            | TBD       | Verify `Geoscape_TowerMaintain` |
| No save corruption                | TBD       | Test multiple saves             |
| Visual consistency                | TBD       | Compare sprites to definitions  |

---

## 📝 Next Steps

1. **Phase 2** — XML modifications (Start immediately)
2. **Phase 3** — Research definitions (Follows Phase 2)
3. **Phase 4** — Testing & validation (After Phase 3)

---

## 🎨 Design Philosophy Alignment

**Project Vigilance Core:**

> _"You Don't Know What You Don't Know"_

**Question:** Does pawn interaction undermine the design thesis?

| Aspect       | Current (Passive)       | Your Suggestion          | Alignment |
| ------------ | ----------------------- | ------------------------ | --------- |
| Intelligence | Unknown until detection | Unknown until inspection | ✅        |
| Force Size   | Unknown                 | Unknown                  | ✅        |
| Threat Level | Unknown                 | Unknown                  | ✅        |
| Interaction  | None                    | Optional                 | ⚠️        |

**Conclusion:** Pawn interaction **does not** violate the thesis. It adds a **new mechanic** without revealing intelligence. Pawns can still sleep, sit, or maintain the tower — but this doesn't reveal the **X-COM threat level** or **force composition**.

---

## 🧪 Testing Scenarios

### In-Rig Tests

1. **Pawn Placement:** Verify pawns can sleep/sit on tower
2. **Interaction:** Test pawn "inspect" and "use" on tower
3. **Clustering:** Ensure pawns don't cluster unnaturally (check `maxPawnCapacity`)
4. **Save Compatibility:** Verify no save corruption

### Playtest Scenarios

1. **Sentry Tower:** Place with guard, observe patrol behaviour
2. **Unmanned Tower:** Place without pawns, verify passive operation
3. **Multi-Tower:** Multiple pawns maintaining several towers

---

## 📊 Phase Comparison

| Design                          | Tech Tier | Pawn Interaction | Complexity | Notes               |
| ------------------------------- | --------- | ---------------- | ---------- | ------------------- |
| **Lookout Tower (Active)**      | Neolithic | None             | Low        | Passive observation |
| **Sentry Tower (Experimental)** | Medieval  | Yes (standard)   | Medium     | Armed guard variant |
| **Hybrid (Recommended)**        | Medieval  | Optional         | Low        | Standard properties |

---

## 📁 File Paths

```
O:\Repos\GitHub\CTOUT\Project-Vigilance\Geoscape\1.7\Defs\ThingDefs_Buildings\
├── Buildings_Radar.xml (Modify - add allowSleep, allowSit)
└── Buildings_Sentry.xml (Create - new sentry variant)

O:\Repos\GitHub\CTOUT\Project-Vigilance\Geoscape\1.7\Defs\Defs_Jobs\
└── Defs_Jobs.xml (Create - add Geoscape_TowerMaintain)

O:\Repos\GitHub\CTOUT\Project-Vigilance\Geoscape\1.7\Defs\Defs_Research\
└── Defs_Research.xml (Create - add Geoscape_SentryTower)
```

---

**Last Updated:** December 4, 2026 (Europe/London, GMT)
**Status:** Ready for implementation
**Author:** Project Vigilance Development Team
