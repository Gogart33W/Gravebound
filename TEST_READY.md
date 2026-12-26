# Gravebound — E2E Test Readiness Report (`TEST_READY.md`)

**Latest verified branch**: `feat/m5-seamless-world` (`Reference Zone #1 Iteration 2`)  
**Godot runtime**: `Godot Engine v4.7.2.stable.mono.official.ed1daf0bf` (`Jolt Physics`, `Forward+`, `NVIDIA GeForce RTX 2060`)  
**Test methodology**: See `/home/gogart/FastStorage/Projects/gravebound/TEST_INFRA.md`

---

## 1. Latest Verification Runs & Summary

| Suite | Command | Result |
|---|---|---|
| C# Build & Unit Tests | `dotnet build Gravebound.sln --no-restore && dotnet test tests/unit/Gravebound.Tests.csproj --no-build --verbosity minimal` | **144 / 144 PASSED** (0 warnings, 0 errors) |
| Headless E2E Suite (Tiers 1–4) | `godot --headless --audio-driver Dummy --path . --script tests/e2e/run_e2e.gd -- --tier=all` | **26 PASSED, 3 PENDING, 1 FAILED** (Total 30; **13/13 Tier 1**, **6/7 Tier 2**, **6/6 Tier 3**, `T4_CAMPAIGN_01` PASS; GPU perf test is `PENDING` under headless) |
| Windowed GPU E2E Suite (Tier 4, `1920x1080`) | `DISPLAY=:0 godot --windowed --position 20,20 --audio-driver Dummy --disable-vsync --path . --script tests/e2e/run_e2e.gd -- --tier=4 --feature=PERF --require-gpu` | **1 PASSED, 0 FAILED** (`217.9 / 184.5 / 158.3 FPS`, `225–612` draw calls, `1.21M–1.26M` prims) |

Combining the headless suite with the windowed RTX 2060 GPU run on `feat/m5-seamless-world`:
- **27 tests currently PASSING** (**13/13 Tier 1** incl. `T1_SAVE_01` & `T1_ENDING_01` with **0 `GCHandle` errors**, **6/7 Tier 2** incl. `T2_GATE_02` & `T2_GROUND_01` & `T2_SAVE_01`, **6/6 Tier 3** incl. `T3_GLYPH_01` **0 violations**, **2/4 Tier 4** incl. `T4_PERF_FPS_01`)
- **1 test still FAILING outside Ref Zone #1 scope** (`T2_STRANDED_01`: duplicate `unique_id` in `ValgardOverworld.tscn` is now `0`, leaving only Feature 8 Act 2/3 stranded nodes `LorePedestal_5/6`, `RotmireSpore_1..3`, `Region_Rotmire`, `MiniBoss_RotmireMatriarch`, and `LostCatacombs.tscn` `wine_barrel_01`)
- **2 tests currently PENDING awaiting unbuilt Act II & Act III scenes** (`T4_ACT2_CRAGPASS_01`, `T4_ACT3_ROTMIRE_01`)

---

## 2. Currently Passing Tests (27)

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
- **`T1_ENDING_01`**: `EndingScreen` advances across all 3 narrative beats, displays campaign stats, and `ContinueExploring()` returns cleanly to Oakhaven Hub with `0` `GCHandle` errors.

### Tier 2 — Boundary & Corner Cases (6 / 7 PASSING)
- **`T2_GATE_01`**: All 6 overworld/dungeon gates reject Level 1 unlock attempts and physically block `CharacterBody3D` walk-through and flank bypasses.
- **`T2_GATE_02`**: `ObsidianPassGate` `Label3D` & `LockedBannerFormat` format placeholders (`{1}/{0}`) & `RequireAllConditions` AND logic pass.
- **`T2_BRIDGE_01`**: Smooth `CharacterBody3D` step-up traversal forward and backward across `-1.2m / 0.0m / +1.2m` lateral lanes on all 4 overworld bridges.
- **`T2_GROUND_01`**: Overworld prop grounding, Layer-5 solid colliders, road sign/lantern clearance, and `OakhavenKeep` terrace probe (`y=2.4m`) pass.
- **`T2_SHOP_01`**: Merchant rejects 0-gold purchases, rejects buys when 40-slot bag is full, and blocks selling quest items.
- **`T2_SAVE_01`**: Missing/invalid slot loads return `false` gracefully, and corrupt JSON saves abort safely without altering live game state.

### Tier 3 — Cross-Feature Combinations (6 / 6 PASSING)
- **`T3_WAKE_GATE_01`**: Turning in `quest_wake` auto-opens `OakhavenSouthPosternGate`, disables its `BarrierCollision`, and lets Hero walk physically south onto the Catacombs road.
- **`T3_SAVE_MID_01`**: Saving mid-overworld (`deadwood_forest`) and loading both in-scene and via full reload restores exact Hero position, snaps `IsoCameraRig`, and refreshes `RegionTrigger`.
- **`T3_GC_TRANSITION_01`**: Repeated scene transitions under C# `Resource` churn complete with `0` `GCHandle` errors.
- **`T3_GLYPH_01`**: **0** emoji / unsupported glyph violations across all UI panels and 3D world prompts.
- **`T3_REGION_GAP_01`**: Stepping across all overworld landmarks resolves valid `RegionTrigger` zone IDs with zero dead gaps.
- **`T3_COMBAT_HUD_01`**: Combat + equipment + potion consumption + stash + save/load round-trip keeps HUD bars, stats, and bags synchronized.

### Tier 4 — Campaign & GPU Performance (2 / 4 PASSING)
- **`T4_CAMPAIGN_01`**: Full New Game progression loop (`Awakening -> Oakhaven -> Catacombs/Horn -> Necropolis/Mor-Gul -> Ending -> Hub`) executes end-to-end.
- **`T4_PERF_FPS_01`** *(windowed GPU run on RTX 2060 at `1920x1080`, `--disable-vsync`; VSync also >= 59–60 FPS steady)*:
  - `AwakeningCairn`: **217.9 FPS** | `draw_calls=225` (<= 1,100) | `primitives=1,211,322` (<= 1,800,000)
  - `DeadwoodBridge`: **184.5 FPS** | `draw_calls=279` (<= 1,100) | `primitives=1,219,813` (<= 1,800,000)
  - `OakhavenPlaza`: **158.3 FPS** | `draw_calls=612` (<= 1,100) | `primitives=1,264,229` (<= 1,800,000)

---

## 3. Remaining Failing Test — Outside Reference Zone #1 Scope (1)

1. **`T2_STRANDED_01`** *(Feature 8 Act II/III extraction & `LostCatacombs.tscn` cleanup pending)*:
   - `ValgardOverworld.tscn` duplicate `unique_id` is **fixed** (`0` duplicates).
   - Remaining items belong to pending Feature 8 (`LorePedestal_5/6`, `RotmireSpore_1..3`, `Region_Rotmire`, `MiniBoss_RotmireMatriarch`) and `LostCatacombs.tscn` (`wine_barrel_01`).

---

## 4. Pending Tests — Awaiting Unbuilt Scenes (2)

- **`T4_ACT2_CRAGPASS_01`**: `PENDING` — awaiting `res://scenes/world/Act2_Cragpass.tscn`.
- **`T4_ACT3_ROTMIRE_01`**: `PENDING` — awaiting `res://scenes/world/Act3_Rotmire.tscn`.
