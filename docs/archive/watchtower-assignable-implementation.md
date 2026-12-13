# Watchtower Assignable Guard Post Implementation

**Status:** ✅ Implemented (Assignable Guard Tower Approach)  
**Date:** 2026-12-06  
**Approach:** Building_Bed with CompAssignableToPawn (like Sanguophage bedrest chamber)

---

## 🎯 Final Implementation Summary

After testing, we pivoted from the "walkable platform" approach to an **assignable guard post** system. The watchtower now works like a bed or throne:

1. **Right-click to assign** a specific colonist to guard duty
2. **Assigned pawn goes there automatically** when idle/scheduled
3. **Interaction cell at ladder base** (south side) for entry/exit
4. **5×5 footprint with transparent edges** so only the tower structure is visible

---

## 📊 Key Changes (Final Configuration)

### Core Mechanics

| Property                 | Value                  | Purpose                                                |
| ------------------------ | ---------------------- | ------------------------------------------------------ |
| **Thing Class**          | `Building_Bed`         | Enables assignment system                              |
| **Assignable Component** | `CompAssignableToPawn` | Allows right-click assignment                          |
| **Max Assigned**         | 1 colonist             | Single sentry per tower                                |
| **Footprint**            | 5×5 (25 cells)         | Large enough to avoid cramping, transparent edges      |
| **Passability**          | `Impassable`           | Tower is a solid structure, entry via interaction cell |
| **Interaction Cell**     | `(0,0,-2)`             | South side, at ladder base                             |
| **Fill Percent**         | 0.15                   | Very open, transparent background                      |

### Visual & Stats

| Property          | Value           | Reason                                      |
| ----------------- | --------------- | ------------------------------------------- |
| **Draw Size**     | (5, 5)          | Matches 5×5 footprint, prevents cramping    |
| **Shadow Volume** | (2.4, 3.8, 2.4) | Narrower than footprint (transparent edges) |
| **HP**            | 400             | Substantial defensive structure             |
| **Build Time**    | 2800 work       | Reflects complexity of elevated platform    |
| **Cost**          | 220 wood/stone  | Scaled to 5×5                               |
| **Comfort**       | 0.50            | Slight comfort for long guard shifts        |

---

## 🎮 How It Works

### Player Workflow

1. **Build Tower:** Place 5×5 watchtower via architect menu (Security category)
2. **Assign Guard:** Right-click tower → "Assign" → select colonist
3. **Automatic Duty:** Assigned colonist will:
   - Go to tower when idle or on schedule
   - Stand at the interaction cell (ladder base) or on platform
   - Automatically engage enemies from elevated position
   - Return to tower after tasks/breaks

### Technical Behaviour

**Assignment System:**

- Uses RimWorld's native `CompAssignableToPawn` (same as beds)
- Right-click menu shows "Assign" with colonist list
- UI shows assigned colonist's name on the tower
- Colonist "owns" the tower like owning a bed

**Entry/Exit:**

- Interaction cell at south side (ladder base)
- Pawn walks to `(0,0,-2)` relative to tower center
- Building_Bed handles rest/guard behaviour
- Pawn "uses" the tower like resting in bed (but stays alert)

**Combat:**

- Assigned pawn is positioned for combat while "guarding"
- Height advantage (if RimWorld vanilla supports it)
- Engages threats automatically
- Sensor detection continues passively

---

## 🔧 Key XML Properties Explained

### Building_Bed Configuration

```xml
<thingClass>Building_Bed</thingClass>
<building>
  <bed_humanlike>true</bed_humanlike>
  <bed_maxBodySize>100</bed_maxBodySize>
  <bed_caravansCanUse>false</bed_caravansCanUse>
  <bed_healing>0</bed_healing>
</building>
```

**Why Building_Bed?**

- Provides assignment UI out-of-the-box
- Handles pawn scheduling (rest/work cycle)
- Persistent ownership across saves
- Native RimWorld behaviour, no custom code needed

**Bed Properties:**

- `bed_humanlike`: Allows colonist assignment (not animals)
- `bed_maxBodySize=100`: Accepts any humanoid pawn
- `bed_caravansCanUse=false`: Only home colony pawns
- `bed_healing=0`: No medical benefits (pure guard post)

### Assignment Component

```xml
<li Class="CompProperties_AssignableToPawn">
  <drawAssignmentOverlay>false</drawAssignmentOverlay>
  <maxAssignedPawnsCount>1</maxAssignedPawnsCount>
</li>
```

**Configuration:**

- `drawAssignmentOverlay=false`: No floor circle (tower itself is obvious)
- `maxAssignedPawnsCount=1`: Single sentry only (not a barracks)

---

## 🎨 Sprite & Visual Design

### Transparent Background Requirement

**Current:** 256×384px sprite with solid background  
**Needed:** 640×640px (128px per tile × 5) with **transparent edges**

**Why 5×5 with transparency?**

- Tower structure occupies ~3×3 visual space
- 5×5 footprint prevents pawn cramping
- Transparent outer ring avoids "filled floor" look
- Pawn can stand at base without clipping

### Sprite Preparation (Future)

```
Current: sprite_unoccupied.png (256×384, solid background)
  ↓
Resize to 640×640 canvas
  ↓
Center tower structure
  ↓
Make outer edges transparent
  ↓
Export as LookoutTower.png
```

**Visual effect:**

- Tower appears to "float" with transparent surround
- Only the actual structure is visible
- Ladder clearly visible on south side
- Platform and supports render naturally

---

## 🧪 Testing Checklist

### Phase 1: Assignment System

- [ ] **Build Tower:** Place 5×5 watchtower
- [ ] **Right-Click Menu:** Verify "Assign" option appears
- [ ] **Assign Colonist:** Select a colonist from the list
- [ ] **UI Display:** Verify colonist name shows on tower
- [ ] **Pawn Behaviour:** Assigned colonist goes to tower when idle

### Phase 2: Interaction & Positioning

- [ ] **Interaction Cell:** Verify colonist stands at south side (ladder base)
- [ ] **Entry/Exit:** Watch pawn walk to/from tower smoothly
- [ ] **Combat Readiness:** Draft colonist, verify they remain at tower
- [ ] **Target Engagement:** Spawn raid, verify assigned pawn shoots from tower

### Phase 3: Persistence & Edge Cases

- [ ] **Save/Load:** Save game with assigned tower, reload, verify assignment persists
- [ ] **Reassignment:** Unassign colonist, assign different one
- [ ] **Pawn Death:** Kill assigned colonist, verify tower becomes unassigned
- [ ] **Destruction:** Destroy tower, verify colonist loses assignment cleanly

### Phase 4: Sensor Integration

- [ ] **Radar Detection:** Verify 8-ring detection still works
- [ ] **Vantage Bonus:** Build on hills, verify bonus applies
- [ ] **Geoscape Integration:** Check world map shows tower sensor coverage

---

## 📋 Known Behaviors

### Expected RimWorld Behaviour

✅ **Works Like Beds:**

- Colonist will return to tower during "guard shift" in schedule
- If schedule says "Anything," they go when idle
- Other colonists cannot use assigned tower

✅ **Assignment Persistence:**

- Assignment survives save/load
- Assignment survives pawn going on caravan (they return to it after)
- Tower can be reassigned if colonist dies

⚠️ **Not a True "Guard Post" Job:**

- No explicit "guard tower" work type
- Colonist "rests" at tower (stays alert like beds allow)
- For true guard behaviour, may need custom WorkGiver (future enhancement)

---

## 🚀 Future Enhancements (Optional)

If the basic assignable system works well, consider:

### Phase 2: Custom Guard Job

Add `WorkGiver_GuardTower` for explicit guard behaviour:

- Colonist actively patrols around tower
- Higher priority than "rest at tower"
- Shows "Guarding tower" in pawn's activity
- Can add accuracy/sight bonuses when "on duty"

### Phase 3: Multiple Guards

Increase `maxAssignedPawnsCount` to 2-3:

- Multiple sentries share the tower
- Rotate shifts automatically
- Need larger platform sprite (or multiple standing positions)

### Phase 4: Specialized Actions

Add gizmos when colonist is assigned:

- "Ring bell" (alert all colonists)
- "Light signal fire" (increases detection range temporarily)
- "Take aim" (manual targeting bonus)

---

## 🐛 Troubleshooting

### "No right-click options"

- **Cause:** Tower not using Building_Bed class
- **Fix:** Verify `<thingClass>Building_Bed</thingClass>` in XML

### "Interaction cell in wrong place"

- **Cause:** Offset calculation incorrect
- **Current:** `(0,0,-2)` = 2 tiles south
- **Adjust:** Change offset to `(0,0,-3)` if ladder is farther south

### "Pawn won't go to tower"

- **Cause:** Assignment not saved, or schedule doesn't allow
- **Fix:** Check colonist's schedule has "Anything" or "Sleep" time

### "Tower fills entire 5×5 floor"

- **Cause:** Sprite has solid background, no transparency
- **Fix:** Edit sprite to have transparent outer edges

---

## 📝 Commit Summary

```
feat(geoscape): convert watchtower to assignable guard post

- Change from walkable platform to Building_Bed assignment system
- Add CompAssignableToPawn for right-click colonist assignment
- Upgrade to 5×5 footprint with interaction cell at ladder base (south)
- Passability: Impassable (solid structure, entry via interaction cell)
- Works like bed assignment: assign colonist, they go there when idle
- Single guard per tower, persistent across save/load

Technical changes:
- thingClass: BuildingBase → Building_Bed
- Size: 4×4 → 5×5 (transparent edges needed for sprite)
- Passability: PassThroughOnly → Impassable
- Interaction: (0,0,3) → (0,0,-2) (south side, ladder base)
- Added bed properties: bed_humanlike, bed_maxBodySize, bed_healing=0
- Added CompProperties_AssignableToPawn: maxAssignedPawnsCount=1

Next: Test assignment in-game, adjust sprite to 5×5 with transparency
```

---

**Last Updated:** 2026-12-06  
**Status:** Ready for in-game testing  
**Next Step:** Restart RimWorld, build tower, test assignment system
