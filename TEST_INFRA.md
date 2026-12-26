# Gravebound — E2E Test Infrastructure (`TEST_INFRA.md`)

## 1. Methodology: Opaque-Box, Requirement-Driven 4-Tier Verification

Our E2E suite verifies Gravebound as a player experiences it—loading real `.tscn` scenes (`MainMenu.tscn`, `ValgardOverworld.tscn`, `LostCatacombs.tscn`, `ObsidianNecropolis.tscn`, `EndingScreen.tscn`, and upcoming `Act2_Cragpass.tscn` / `Act3_Rotmire.tscn`), driving real autoloads (`GameManager`, `QuestManager`, `SaveSystem`, `EventBus`, `AudioManager`), physics (`Jolt Physics` Layer 5 `"Walls"` + `CharacterBody3D`), navigation (`NavigationRegion3D`), and UI layers (`DebugCombatUI`, `InventoryUI`, `QuestJournalUI`, `NpcDialogUI`, `StashUI`, `ObeliskUI`, `WorldMapUI`).

Every test assertion is derived from documented requirements in `PROJECT.md`, `docs/WORLD_DESIGN.md`, and `docs/GAME_DESIGN_DOCUMENT.md`—never tuned to pass around broken behavior.

### Outcome Semantics
- **`PASS`**: All behavioral, spatial, physics, UI, and runtime error assertions satisfied.
- **`FAIL`**: Requirement violated, regression detected, or unexpected Godot/C#/shader/`GCHandle` error emitted. Exits with status code `1`.
- **`PENDING`**: Verification depends on a planned scene not yet created (`Act2_Cragpass.tscn`, `Act3_Rotmire.tscn`) or GPU rendering when invoked under `--headless`. Does not mask real failures; clearly surfaces readiness gaps.

### Safety & Isolation Guarantees
- **Audio Muted Always**: Every Godot invocation passes `--audio-driver Dummy`.
- **Non-Intrusive Display**: Logic/traversal/save tiers run `--headless`. GPU FPS & viewport verification uses `--windowed --position 20,20` (never fullscreen).
- **Save Isolation**: `E2EHarness` backs up `user://saves` before executing and restores the user's original save directory on shutdown.
- **No `/tmp/*.gd` Clutter**: All test code lives cleanly under `tests/e2e/`.

---

## 2. Commands

```bash
# 1. C# Build & Unit Tests
dotnet build Gravebound.sln --no-restore
dotnet test tests/unit/Gravebound.Tests.csproj --no-build --verbosity minimal

# 2. Full Headless E2E Suite (Tiers 1-4; GPU FPS marked PENDING in headless)
godot --headless --audio-driver Dummy --path . --script tests/e2e/run_e2e.gd -- --tier=all

# 3. Run Single Tier or Feature
godot --headless --audio-driver Dummy --path . --script tests/e2e/run_e2e.gd -- --tier=2
godot --headless --audio-driver Dummy --path . --script tests/e2e/run_e2e.gd -- --tier=1 --feature=SAVE

# 4. 1920x1080 Windowed GPU FPS & Draw/Primitive Budget Gate (Tier 4)
DISPLAY=:0 godot --windowed --position 20,20 --audio-driver Dummy --path . --script tests/e2e/run_e2e.gd -- --tier=4 --require-gpu
```

---

## 3. Suite Layout (`tests/e2e/`)

| File | Responsibility |
|---|---|
| `tests/e2e/run_e2e.gd` | CLI entrypoint (`--tier=1\|2\|3\|4\|all`, `--feature=...`, `--require-gpu`, `--shots`, `--verbose`), summary printer, exit code (`0` if `FAILED == 0`, else `1`) |
| `tests/e2e/e2e_harness.gd` | Runtime error/`GCHandle` logger, `PASS`/`PENDING`/`FAIL` bookkeeping, `user://saves` backup & restore, scene lifecycle, `CharacterBody3D` movement & input helpers, grounding/collider/glyph inspectors |
| `tests/e2e/test_tier1_features.gd` | **Tier 1 (Feature Coverage)** — core gameplay loops, quests, economy, saves, fast travel, bosses, ending |
| `tests/e2e/test_tier2_boundaries.gd` | **Tier 2 (Boundary & Corner Cases)** — locked gates, bridge step-ups, prop grounding & Layer-5 colliders, 0-gold/corrupt-save rejections, stranded/banned asset audits |
| `tests/e2e/test_tier3_combinations.gd` | **Tier 3 (Cross-Feature Combinations)** — quest-triggered gate auto-open, mid-overworld save/load camera & region sync, forced GC transitions, zero emoji/glyph leakage, region continuity |
| `tests/e2e/test_tier4_scenarios.gd` | **Tier 4 (Campaign & Performance)** — full Package A progression loop, `Act2_Cragpass.tscn` & `Act3_Rotmire.tscn` readiness, `1920x1080` GPU FPS (`>= 60 FPS`) & draw-call check |

---

## 4. Feature Matrix (`PROJECT.md § Feature Inventory`)

| Feature # | Feature (`PROJECT.md`) | Tier 1 | Tier 2 | Tier 3 | Tier 4 |
|---:|---|---|---|---|---|
| **1** | Repo `.import` & `/tmp/*.gd` Cleanup / Boot Config | `T1_BOOT_01` | — | — | `T4_CAMPAIGN_01` |
| **2** | Terrain Shader & Ground Palette Fix | `T1_SPAWN_01` | `T2_GROUND_01` | — | `T4_PERF_FPS_01` |
| **3** | Atmospheric Lighting, Fog, Glow & Camera | `T1_SPAWN_01` | — | `T3_SAVE_MID_01` | `T4_PERF_FPS_01` |
| **4** | Heavy Prop & Brick-Cube Replacement / Gate Format / Unique IDs | — | `T2_GATE_02`, `T2_STRANDED_01` | — | — |
| **5** | Beats 1–5 Ashgraves Architectural Rebuild | `T1_SPAWN_01`, `T1_QUEST_01`, `T1_OBELISK_01` | `T2_GATE_01`, `T2_GROUND_01` | `T3_WAKE_GATE_01`, `T3_REGION_GAP_01` | `T4_CAMPAIGN_01` |
| **6** | Beats 6–10 Deadwood & Oakhaven Rebuild | `T1_MOVE_01`, `T1_QUEST_01`, `T1_OBELISK_01` | `T2_GATE_01`, `T2_BRIDGE_01`, `T2_GROUND_01` | `T3_WAKE_GATE_01`, `T3_SAVE_MID_01`, `T3_REGION_GAP_01` | `T4_CAMPAIGN_01` |
| **7** | Ref Zone #1 Walkthrough, 1920x1080 Shots & FPS Gate | `T1_BOOT_01`, `T1_MOVE_01` | `T2_BRIDGE_01`, `T2_GROUND_01` | — | `T4_PERF_FPS_01` |
| **8** | Overworld Foothills/Ridge Polish & Stranded Node Cleanup | `T1_QUEST_01` | `T2_GATE_01`, `T2_GATE_02`, `T2_STRANDED_01` | `T3_WAKE_GATE_01`, `T3_REGION_GAP_01` | `T4_CAMPAIGN_01` |
| **9** | Lost Catacombs Overhaul | `T1_BOSS_HORN_01` | `T2_STRANDED_01` | `T3_GC_TRANSITION_01` | `T4_CAMPAIGN_01`, `T4_PERF_FPS_01` |
| **10** | Act II: Cragpass Scene (`Act2_Cragpass.tscn`) | — | — | — | `T4_ACT2_CRAGPASS_01` |
| **11** | Act III: Rotmire Scene (`Act3_Rotmire.tscn`) | — | — | — | `T4_ACT3_ROTMIRE_01` |
| **12** | Obsidian Necropolis Overhaul | `T1_BOSS_MORGUL_01` | `T2_GATE_01`, `T2_STRANDED_01` | `T3_GC_TRANSITION_01` | `T4_CAMPAIGN_01`, `T4_PERF_FPS_01` |
| **13** | Enemy & Boss Visual Distinction & Combat | `T1_COMBAT_01`, `T1_BOSS_HORN_01`, `T1_BOSS_MORGUL_01` | — | `T3_COMBAT_HUD_01` | `T4_CAMPAIGN_01` |
| **14** | Dark-Fantasy UI/HUD Unification (`1920x1080`) | `T1_SHOP_01`, `T1_STASH_01`, `T1_SAVE_01`, `T1_OBELISK_01`, `T1_MAP_01`, `T1_ENDING_01` | `T2_SHOP_01`, `T2_SAVE_01` | `T3_GLYPH_01`, `T3_COMBAT_HUD_01` | `T4_CAMPAIGN_01` |
| **15** | Asset Credits & Hygiene Sync | `T1_BOOT_01` | `T2_STRANDED_01` | — | — |
| **16** | Lean Opaque-Box E2E Verification Suite | All Tier 1 | All Tier 2 | All Tier 3 | All Tier 4 |
| **17** | Final E2E Pass & Clean `main` Merge | All Tier 1 | All Tier 2 | `T3_GC_TRANSITION_01` | All Tier 4 |
