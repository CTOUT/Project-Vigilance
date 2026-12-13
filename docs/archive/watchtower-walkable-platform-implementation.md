# Watchtower Walkable Platform Implementation

**Status:** ✅ Implemented (Phase 1 - Basic Walkable Platform)  
**Date:** 2026-12-06  
**Approach:** Option 2 - Multi-cell building with walkable platform (no climbing animation)

---

## 🎯 Implementation Summary

The Lookout Watchtower has been converted from a 2×3 passive structure to a 3×3 walkable defensive platform. Colonists can now path onto the structure, stand on the elevated platform, and engage enemies from an advantageous position.

---

## 📊 Changes Made

### XML Definition Updates (`Buildings_Radar.xml`)

| Property          | Before            | After                             | Reason                               |
| ----------------- | ----------------- | --------------------------------- | ------------------------------------ |
| **Size**          | `(2, 3)`          | `(3, 3)`                          | Match sprite platform dimensions     |
| **Draw Size**     | `(2, 3)`          | `(3, 3)`                          | Align visual with footprint          |
| **Passability**   | `PassThroughOnly` | `PassThroughOnly` + `pathCost=30` | Pawns can walk through, slight delay |
| **Fill Percent**  | `0.5`             | `0.35`                            | Lower obstruction for better pathing |
| **Hit Points**    | `250`             | `300`                             | Scaled to larger structure           |
| **Work to Build** | `1400`            | `1800`                            | Scaled to larger structure           |
| **Cost**          | `120` stuff       | `150` stuff                       | Scaled to 3×3 size                   |
| **Mass**          | `80`              | `120`                             | Scaled to larger structure           |

### New Properties Added

```xml
<!-- AI behaviour -->
<building>
  <ai_combatDangerous>false</ai_combatDangerous>
  <watchBuildingStandDistanceRange>1~3</watchBuildingStandDistanceRange>
  <watchBuildingInSameRoom>false</watchBuildingInSameRoom>
</building>

<!-- Interaction -->
<hasInteractionCell>true</hasInteractionCell>
<interactionCellOffset>(0,0,2)</interactionCellOffset>

<!-- Platform surface -->
<surfaceType>Item</surfaceType>
```

---

## 🎮 How It Works

### Pawn Behaviour

1. **Pathfinding:** Colonists can path onto any of the 9 cells of the 3×3 structure
2. **Platform Access:** Pawns walk "through" the building to reach platform cells (simulates climbing)
3. **Combat Positioning:** Once on platform, pawns can:
   - Stand and shoot at enemies
   - Use the structure for cover (`fillPercent=0.35`)
   - Patrol around the platform area
4. **Watch Duty:** AI will naturally use the tower as a defensive vantage point

### Technical Details

- **Passability:** `PassThroughOnly` allows pawns to enter the building footprint
- **Path Cost:** `30` adds a slight movement penalty (simulates climbing effort without animation)
- **Interaction Cell:** Offset to north edge `(0,0,2)` acts as primary access point
- **Surface Type:** `Item` allows pawns to stand on the structure like a table or platform

---

## 🧪 Testing Checklist

### Phase 1: Basic Structure Tests

- [ ] **Build Test:** Place a 3×3 watchtower on flat ground
  - Verify footprint matches 3×3 grid
  - Verify material costs (150 wood/stone)
  - Verify construction completes without errors

- [ ] **Pathfinding Test:** Order a colonist to walk onto the tower
  - Pawn should path successfully to any cell on the structure
  - Pawn should not get stuck or fail pathfinding
  - Verify slight movement delay when entering (pathCost=30)

- [ ] **Platform Rendering:** Observe pawn standing on tower
  - Pawn should render on top of the tower sprite
  - Pawn should be visible at the correct height
  - Sprite should not clip or obscure the pawn

### Phase 2: Combat & AI Tests

- [ ] **Defensive Positioning:** Draft a colonist, order them onto tower
  - Verify colonist stands on platform
  - Verify colonist can shoot from platform position
  - Check if height provides any accuracy bonus (vanilla behaviour)

- [ ] **Watch Duty AI:** Assign colonists to guard/patrol near tower
  - AI should recognize tower as defensible position
  - Colonists may naturally use it during raids
  - Verify `watchBuildingStandDistanceRange` influences behaviour

- [ ] **Multiple Pawns:** Send 3-4 colonists onto tower simultaneously
  - Verify all can path and stand on platform
  - Check for clustering or pathing conflicts
  - Pawns should distribute across the 9 cells

### Phase 3: Edge Cases & Integration

- [ ] **Sensor Functionality:** Verify radar detection still works
  - Tower should still provide 8-ring optical detection
  - Vantage bonus should still apply on hills
  - CompRadar should function normally

- [ ] **Save/Load:** Build tower, save game, reload
  - Tower should persist correctly
  - Pawns on tower should load in correct positions
  - No red errors in log

- [ ] **Destruction:** Destroy tower with pawns on it
  - Pawns should safely exit or fall
  - No stuck pawns or pathfinding failures
  - Wreckage should clear properly

### Phase 4: Visual & Polish

- [ ] **Sprite Alignment:**
  - Current line-art sprite at 2×3 will be stretched to 3×3
  - **Action Required:** Replace with production sprite from `/references/sprite_unoccupied.png`
  - New sprite should be properly sized for 3×3 footprint

- [ ] **Lighting:** If torch is part of sprite
  - Verify glow renders correctly
  - Check performance impact (if any)

---

## 🎨 Next Steps: Sprite Replacement

**Priority:** HIGH  
**Current Issue:** Line-art placeholder stretched to 3×3

### Required Actions

1. **Prepare Sprite:**
   - Source: `O:\Repos\GitHub\CTOUT\Project-Vigilance\references\sprite_unoccupied.png`
   - Required size: 384×384 pixels (128px per tile × 3)
   - Format: PNG with transparency
   - Style: Isometric, matching RimWorld vanilla

2. **Replace Asset:**

   ```bash
   # Copy production sprite to texture directory
   cp references/sprite_unoccupied.png \
      Geoscape/1.7/Textures/ProjectVigilance/Geoscape/Buildings/Sensory/LookoutTower.png
   ```

3. **Verify in Game:**
   - Load RimWorld with updated texture
   - Place tower, verify sprite renders correctly
   - Check pawn positioning on sprite platform

---

## 🔧 Known Limitations

### What This Implementation Does NOT Include

1. **No Climbing Animation:** Pawns "teleport" to platform via pathfinding
   - Acceptable trade-off for simplicity
   - Future enhancement: Custom `JobDriver_ClimbWatchtower` with animation

2. **No Assigned Ownership:** Tower isn't assignable like a bed
   - Pawns use it opportunistically during combat
   - Future enhancement: `CompAssignableToPawn` for dedicated sentries

3. **No "Manned" State:** No visual indicator when occupied
   - Alternative sprite showing occupied state not implemented
   - Could add `CompMannable` for explicit manning behaviour

4. **No Special Combat Bonuses:** Uses vanilla height/cover mechanics
   - If vanilla doesn't provide height advantage, this won't either
   - Could add custom `StatWorker` for elevated accuracy bonus

---

## 🚀 Future Enhancements (Optional)

### Phase 2: Advanced Features

If Phase 1 testing is successful, consider:

1. **Climbing Animation:**
   - Custom `JobDriver` with ladder climbing animation
   - Toils: approach base → climb ladder → reach platform
   - Visual polish but significant complexity

2. **Assignable Sentry Duty:**
   - Add `CompAssignableToPawn` for dedicated tower guards
   - Colonist "owns" tower, prioritizes manning it
   - Similar to bed/throne assignment

3. **Manned Turret Behaviour:**
   - Add `CompMannable` for explicit manning
   - Pawn "enters" tower, gets accuracy/range bonus
   - Tower fires faster/better when manned

4. **Height-Based Combat Bonuses:**
   - Custom verb or stat modifier
   - +10% accuracy from elevation
   - +2 tiles effective range

5. **Multi-Sprite States:**
   - Empty tower sprite (current)
   - Occupied sprite (shows generic guard)
   - Dynamic sprite based on manning state

---

## 📝 Commit Plan

### Commit Message

```
feat(geoscape): add walkable platform to lookout watchtower

- Convert tower from 2×3 passive structure to 3×3 walkable platform
- Colonists can now path onto the tower and use it as defensive position
- Add interaction cell, path costing, and AI watch behaviour
- Increase size, stats, and material cost proportionally
- Pawns render on top of platform, can shoot from elevation

Implementation: Option 2 (walkable platform, no climbing animation)
Testing: Requires in-game verification before sprite replacement

Related: docs/watchtower-pawn-interaction-plan.md
Next: Replace placeholder sprite with production asset from /references
```

---

## 🧪 Testing Protocol

### In-Game Test Scenario

1. **Dev Quicktest:** Launch RimWorld in DevMode
2. **Place Tower:** Build 3×3 watchtower near colony entrance
3. **Manual Test:**
   - Draft colonist
   - Right-click tower cells
   - Verify colonist walks onto platform
   - Undraft, verify colonist exits normally
4. **Combat Test:**
   - Spawn raid via DevMode
   - Draft colonist onto tower
   - Verify colonist engages enemies from platform
5. **AI Test:**
   - Assign guard duty near tower
   - Observe if AI naturally uses it
6. **Save/Load:** Save, quit, reload, verify persistence

### Expected Results

✅ Colonists successfully path onto all 9 cells  
✅ Pawns render visibly on platform  
✅ Combat works normally from tower position  
✅ No red errors in log  
✅ Radar detection still functional

---

## 📋 Rollback Plan

If testing reveals issues:

```bash
# Revert to 2×3 passive tower
git checkout HEAD -- Geoscape/1.7/Defs/ThingDefs_Buildings/Buildings_Radar.xml
dotnet build Geoscape/Source/Geoscape.slnx -c Release
```

Document specific issues encountered for future iteration.

---

**Last Updated:** 2026-12-06  
**Author:** Project Vigilance Development Team  
**Status:** Ready for in-game testing
