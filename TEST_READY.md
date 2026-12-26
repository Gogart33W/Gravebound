# Gravebound — E2E Test Readiness Report (`TEST_READY.md`)

**Baseline commit**: `f769950` (branch `feat/m5-seamless-world`)  
**Godot runtime**: `Godot Engine v4.7.2.stable.mono.official.ed1daf0bf` (`Jolt Physics`, `Forward+`, `NVIDIA GeForce RTX 2060`)  
**Test methodology**: See `/home/gogart/FastStorage/Projects/gravebound/TEST_INFRA.md`

---

## 1. Latest Verification Runs & Summary

| Suite | Command | Result |
|---|---|---|
| C# Build & Unit Tests | `dotnet build Gravebound.sln --no-restore && dotnet test tests/unit/Gravebound.Tests.csproj --no-build --verbosity minimal` | **144 / 144 PASSED** (0 warnings, 0 errors) |
| Headless E2E Suite (Tiers 1–4) | `godot --headless --audio-driver Dummy --path . --script tests/e2e/run_e2e.gd -- --tier=all` | **23 PASSED, 3 PENDING, 4 FAILED** (Total 30; GPU perf test is `PENDING` under headless) |
| Windowed GPU E2E Suite (Tier 4, `1920x1080`) | `DISPLAY=:0 godot --windowed --position 20,20 --audio-driver Dummy --path . --script tests/e2e/run_e2e.gd -- --tier=4 --require-gpu` | **2 PASSED, 2 PENDING, 0 FAILED** (Total 4; exit code `0`) |

Combining the headless logic/boundary/integration run with the windowed RTX 2060 GPU run on commit `f769950`:
- **24 tests currently PASSING** (13/13 Tier 1, 4/7 Tier 2, 5/6 Tier 3, 2/4 Tier 4 including GPU FPS & draw-call gate)
- **4 tests currently FAILING on genuine implementation defects** (`T2_GATE_02`, `T2_GROUND_01`, `T2_STRANDED_01`, `T3_GLYPH_01`)
- **2 tests currently PENDING awaiting unbuilt Act II & Act III scenes** (`T4_ACT2_CRAGPASS_01`, `T4_ACT3_ROTMIRE_01`)

---

## 2. Currently Passing Tests (24)

### Tier 1 — Feature Coverage (13 / 13 PASSING)
- **`T1_BOOT_01`**: `1920x1080` viewport, `Jolt Physics`, `Forward+`, Layer 5 (`Walls`), and all core scenes (`MainMenu`, `ValgardOverworld`, `LostCatacombs`, `ObsidianNecropolis`, `EndingScreen`) load cleanly.
- **`T1_SPAWN_01`**: Fresh New Game spawns in `ValgardOverworld` at `HeroSpawn` (`ashgraves`) with `quest_wake` auto-accepted.
- **`T1_MOVE_01`**: Click-to-move navigates `Hero` smoothly along ground with `Jog_Fwd` and stops cleanly in `Idle_Shield`.
- **`T1_COMBAT_01`**: `LMB` strike, `RMB` Whirlwind (`20 MP`), `Q` Dash (`15 MP` + damage-blocking i-frames), `W` FlameStrike + burn DoT, `E` Order's Cry buff, MP regeneration, and kill `WorldItem` loot drop.
- **`T1_QUEST_01`**: Accept, progress, completion, consumption, and rewards for `quest_wake`, `quest_bounty_deadwood`, `quest_ashbloom`, `quest_steel`, `quest_obelisks`, and `quest_shard1` (unlocking `quest_final`).
- **`T1_SHOP_01`**: Buying and selling via `NpcDialogUI` updates gold and inventory slots correctly.
- **`T1_STASH_01`**: Depositing and withdrawing via `StashUI` synchronizes `GameManager` stash persistence and inventory.
- **`T1_SAVE_01`**: Multi-slot `SaveSystem` (`CreateNewSlotId`, `SaveGame`, `LoadSlot`, `DeleteSlot`) isolates separate slots and restores stats, gold, bags, equipment, stash, lore, obelisks, and gates.
- **`T1_OBELISK_01`**: `RunicObelisk` activation and `ObeliskUI` fast travel move Hero between regions.
- **`T1_MAP_01`**: `WorldMapUI` anchors all 7 hotspots over `Game_map.jpg` cleanly without opaque backing boxes and fast-travels on click.
- **`T1_BOSS_HORN_01`**: `BossHorn` transitions Phase 1 -> Phase 2 at `<= 50%` HP, summons skeleton adds, marks `horn` defeated, and grants `chalice_shard_1`.
- **`T1_BOSS_MORGUL_01`**: `BossMorGul` enters Phase 2 at `<= 50%` HP, activates the shrinking fire ring, and transitions to `EndingScreen.tscn` on defeat.
- **`T1_ENDING_01`**: `EndingScreen` advances across all 3 narrative beats, displays campaign stats, and `ContinueExploring()` returns cleanly to Oakhaven Hub.

### Tier 2 — Boundary & Corner Cases (4 / 7 PASSING)
- **`T2_GATE_01`**: All 6 overworld/dungeon gates (`OakhavenSouthPosternGate`, `CragpassWardGate`, `RotmireSwampGate`, `ObsidianPassGate`, `NecropolisEntrance`, `EmberGate`) reject Level 1 unlock attempts and physically block `CharacterBody3D` walk-through and flank bypasses.
- **`T2_BRIDGE_01`**: Smooth `CharacterBody3D` step-up traversal forward and backward across `-1.2m / 0.0m / +1.2m` lateral lanes on all 4 overworld bridges (`CreekBridge_AshgravesFord`, `MainRiverBridge_West`, `SWFoothillsCrossing_South`, `OakhavenSEBridge_East`).
- **`T2_SHOP_01`**: Merchant rejects 0-gold purchases, rejects buys when 40-slot bag is full, and blocks selling quest items.
- **`T2_SAVE_01`**: Missing/invalid slot loads return `false` gracefully, and corrupt JSON saves abort safely without altering live game state.

### Tier 3 — Cross-Feature Combinations (5 / 6 PASSING)
- **`T3_WAKE_GATE_01`**: Turning in `quest_wake` auto-opens `OakhavenSouthPosternGate`, disables its `BarrierCollision`, and lets Hero walk physically south onto the Catacombs road.
- **`T3_SAVE_MID_01`**: Saving mid-overworld (`deadwood_forest`) and loading both in-scene (`LoadSlot(slot, false)`) and via full reload (`LoadSlot(slot, true)`) restores exact Hero position, snaps `IsoCameraRig`, and refreshes `RegionTrigger`.
- **`T3_GC_TRANSITION_01`**: Repeated scene transitions (`Overworld -> Catacombs -> Overworld -> Necropolis -> EndingScreen -> ContinueExploring()`) under C# `Resource` churn complete cleanly.
- **`T3_REGION_GAP_01`**: Stepping across all 10 major overworld landmarks (`Awakening Cairn` through `Necropolis Entrance`) resolves valid `RegionTrigger` zone IDs with zero dead gaps.
- **`T3_COMBAT_HUD_01`**: Combat + equipment + potion consumption + stash + save/load round-trip keeps HUD bars, stats, and bags synchronized.

### Tier 4 — Campaign & GPU Performance (2 / 4 PASSING)
- **`T4_CAMPAIGN_01`**: Full New Game progression loop (`Awakening -> Oakhaven -> Catacombs/Horn -> Necropolis/Mor-Gul -> Ending -> Hub`) executes end-to-end.
- **`T4_PERF_FPS_01`** *(windowed GPU run on RTX 2060 at `1920x1080`, VSync disabled to measure uncapped headroom; note that default project VSync caps display pace near ~60 Hz)*:
  - `AwakeningCairn`: **193.2 FPS** | `draw_calls=251` (<= 1,100) | `primitives=1,159,511` (<= 1,800,000)
  - `DeadwoodBridge`: **152.4 FPS** | `draw_calls=429` (<= 1,100) | `primitives=1,240,981` (<= 1,800,000)
  - `OakhavenPlaza`: **151.2 FPS** | `draw_calls=583` (<= 1,100) | `primitives=1,262,058` (<= 1,800,000)

---

## 3. Currently Failing Tests — Genuine Bugs Found on `f769950` (4)

These 4 tests deliberately stay `FAIL` until their corresponding implementation fixes land:

1. **`T2_GATE_02`** — *Gate formatting placeholders & AND conditions*
   - `ObsidianPassGate` `Label3D` displays literal `"1/0"` (`"Бар'єр Хребта [Потрібен Хорн / 1/0 Уламок Чаші]"`) instead of interpolated `{1}/{0}`.
   - `ObsidianPassGate` `LockedBannerFormat` uses literal `"(1/0)"` instead of `"{1}/{0}"`.
2. **`T2_GROUND_01`** — *Overworld prop grounding & Layer-5 solid colliders*
   - Legacy `AwakeRingWall_0..4` nodes still exist in `ValgardOverworld.tscn`.
   - `ElderOlgerd` (`185, 1.10, -24`) and `StashChest` (`178, 1.10, -22`) sit at `y = 1.10m` inside `TerrainBuilder`'s raised Oakhaven Citadel Terrace (`2.40m` at `(185, -30)`, `dy = -1.30m`), leaving them sunken below the terrain heightmap.
   - `Hero` probing `OakhavenKeep` at `(185, 1.1, -25) -> (185, 1.1, -32)` tunnels under `OakhavenKeep` (`y = 1.10m` vs `2.40m` terrace height).
3. **`T2_STRANDED_01`** — *Scene hygiene, unique IDs, stranded Act 2/3 entities, banned assets*
   - `ValgardOverworld.tscn` contains a duplicate `unique_id=1811579101`.
   - `ValgardOverworld.tscn` still contains 7 stranded Act II/III entities: `LorePedestal_5`, `LorePedestal_6`, `RotmireSpore_1`, `RotmireSpore_2`, `RotmireSpore_3`, `RegionTriggers/Region_Rotmire`, `MiniBoss_RotmireMatriarch`.
   - `LostCatacombs.tscn` still references banned asset `wine_barrel_01`.
4. **`T3_GLYPH_01`** — *Zero emoji / unsupported glyph leakage*
   - Found **91** forbidden emoji/glyph occurrences across UI panels (`NpcDialogUI`, `StashUI`, `ObeliskUI`, `QuestJournalUI`, e.g., `📜`) and 3D world prompts.

---

## 4. Escalated Runtime Observations (Investigate & Fix)

1. **Intermittent C# `GCHandle` lifecycle error (`System.InvalidOperationException: Handle is not initialized`)**:
   - Observed in two earlier headless suite runs right around `ValgardOverworld` scene unload / rapid quest + autoload activity (`SwapGCHandleForType` at `ScriptManagerBridge.cs:1284` and `SetGodotObjectPtr` at `ScriptManagerBridge.cs:288`), though it did not reproduce on the latest headless or Tier 4 runs. `E2EHarness` automatically fails any test whenever this exception fires; root cause in C# signal subscriptions / disposed Godot node references still needs auditing during the final cleanup & merge pass.
2. **Hub Autosave Overwriting Active Manual Save Slot**:
   - `GameManager.OnZoneEntered("hub_oakhaven")` and `GameManager.OnObeliskActivated(...)` invoke `SaveSystem.SaveGame()` with `slotId = null`, which overwrites whatever `SaveSystem.ActiveSlotId` was last loaded or saved. Players who manually save outside Oakhaven and then walk into Oakhaven or touch an obelisk will have their manual slot silently overwritten unless autosaves target a dedicated autosave slot or prompt behavior is updated.
3. **NavMesh Synchronization Warning in `ValgardOverworld.tscn`**:
   - Every `ValgardOverworld` load emits `WARNING: Navigation region synchronization had 2 edge error(s)` (`_build_step_find_edge_connection_pairs`). Rebaking `nav_valgard_overworld.res` after upcoming terrain/world geometry edits should eliminate this warning.

---

## 5. Pending Tests — Awaiting Unbuilt Scenes (2)

- **`T4_ACT2_CRAGPASS_01`**: `PENDING` — awaiting `res://scenes/world/Act2_Cragpass.tscn` (`whispering_woods`, `obelisk_cragpass`, `LorePedestal_5`, `BossEdrik`, baked `NavigationMesh`).
- **`T4_ACT3_ROTMIRE_01`**: `PENDING` — awaiting `res://scenes/world/Act3_Rotmire.tscn` (`rotmire`, `obelisk_rotmire`, `LorePedestal_6`, `RotmireSpore_*`, `BossMotherOfRot`, baked `NavigationMesh`).
