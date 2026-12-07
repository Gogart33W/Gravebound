# Gravebound — Shared Agent Handoff & Status

> **Both `Antigravity` (cloud) and `claude-local` (local Ollama `qwen2.5-coder:7b`) MUST read this file at the start of every session and update the Handoff Log before finishing.**

---

## 1. Current Repository & Branch State

- **Active Branch**: `feat/m5-seamless-world` (M3 `M_WORLD_SEAMLESS` implementation checkpoint — **DO NOT MERGE YET** until full M3 runtime/navigation verification & Reviewer/Auditor gates pass).
- **`main` Branch**: `4555497` (M1 PR #18 + M2 PR #19 merged: `GCHandle` scene-transition safety, `MerchantNPC`/`Ghoul` fixes, `WorldMapUI` artwork-anchored hotspots on `assets/ui/Game_map.jpg`, multi-slot `SaveSystem` `SchemaVersion = 2`, 120/120 unit tests).
- **Tech Stack**: Godot 4.7.2 Mono / .NET 8 / Jolt Physics (`Gravebound.sln`).
- **Build Command**: `dotnet build Gravebound.sln --no-restore`
- **Test Command**: `dotnet test tests/unit/Gravebound.Tests.csproj --no-build --verbosity minimal`

---

## 2. Remaining Work & Safety Notes

### DO NOT MERGE `feat/m5-seamless-world` Yet
`feat/m5-seamless-world` compiles (`0W/0E`, `120/120` unit tests) and loads all 4 world scenes (`ValgardOverworld.tscn`, `LostCatacombs.tscn`, `ObsidianNecropolis.tscn`, `TestArena.tscn`) with pre-baked `NavigationMesh`es and `0` `ZonePortal`s, **but full M3 runtime E2E verification and M3 Gate have NOT run yet** due to the quota pause.

### Remaining Steps on Resume
1. **M3 (`M_WORLD_SEAMLESS`) Verification & Gate** on `feat/m5-seamless-world`:
   - Run targeted headless Godot verification (`/tmp/verify_m3_world.gd` under `DOTNET_GCConserveMemory=9`, delete `/tmp/*.gd` afterward):
     - Cross-map `NavigationServer3D` pathfinding (`HeroSpawn` -> Ruined Abbey -> `StoneBridge_West` -> Oakhaven Plaza -> `StoneBridge_South` -> `CatacombsEntrance` -> `NecropolisEntrance`).
     - Ground raycast (`mask = 1u`) across roads, bridges, courtyard, and boss sanctums (verify no canopy/arch blocks).
     - Automatic walk-through `ZoneEntrance` transitions (`CatacombsEntrance` <-> `LostCatacombs`, `NecropolisEntrance` <-> `ObsidianNecropolis`) and `0.6s` grace / `SpawnFrom*` non-loop check.
     - `RegionTrigger` transitions (`ashgraves` -> `deadwood_road` -> `hub_oakhaven` -> `catacombs_foothills` -> `necropolis_ridge`), `quest_wake` completion, `WorldMapUI` in-scene fast travel, multi-slot `SaveSystem` save/load inside Oakhaven & Deadwood Road, `BossHorn`, `EmberGate`, `BossMorGul` (`±7.28m` teleports), and `EndingScreen.ContinueExploring()` with `0` `GCHandle` errors.
   - Pass M3 Reviewer/Auditor Gate -> merge `feat/m5-seamless-world` into `main` and delete branch.
2. **M4 (`M_VISUAL_COHESION`)**: UI font/glyph/theme/copy unification (remove remaining unsupported Unicode emojis in `ObeliskUI`/`RunicObelisk`/`EmberGate`/`StashChest`/Ukrainian banners) + 3D lighting/material/backdrop polish.
3. **M5 (`M_FINAL`)**: Final build, unit tests, forced-GC headless E2E, visual inspection rubric, branch cleanup, and `AGENT_HANDOFF.md` update.

---

## 3. Handoff Log (Newest First)

### [2026-12-07] Antigravity (`/teamwork` — Graceful Pause for Quota on M3)
- **Branch**: `feat/m5-seamless-world` (created from `main` `4555497`).
- **Completed on `feat/m5-seamless-world`**:
  - Cherry-picked 16 CC0 `.glb` models from **Kenney Nature Kit (2.1)** into `assets/models/environment/nature/` (imported cleanly, credited in `docs/ASSET_CREDITS.md`).
  - Added `assets/shaders/terrain_overworld.gdshader` and `assets/shaders/river_water.gdshader`.
  - Implemented `TerrainBuilder.cs`, `RegionTrigger.cs`, `ZoneEntrance.cs`.
  - Updated `GameManager.cs` (in-scene teleport fast-path + Oakhaven respawn anchor), `SaveSystem.cs` (`ValgardOverworld.tscn` + sub-region display names), `WorldMapUI.cs`, `ObeliskUI.cs`, `MainMenu.cs`, `EndingScreen.cs`, `DebugCombatUI.cs`, `TestArena.cs` (hero-centered `PrewarmResources` + spawn `RegionTrigger` resolution), `HeroController.cs` (`CancelNavigation`), `IsoCamera.cs` (`SnapToTarget`), `QuestManager.cs`, and `tests/unit/SaveAndWorldMapTests.cs`.
  - Generated 520m × 360m `ValgardOverworld.tscn` (`nav_valgard_overworld.res`: 3,632 polys), multi-wing `LostCatacombs.tscn` (`nav_lost_catacombs.res`: 182 polys), multi-tier `ObsidianNecropolis.tscn` (`nav_obsidian_necropolis.res`: 191 polys), updated `TestArena.tscn` (`ZoneEntrance`), and removed obsolete `Ashgraves.tscn` & `HubOakhaven.tscn`.
- **Verification**: `dotnet build Gravebound.sln --no-restore` (`0W/0E`), `dotnet test` (`120/120`), headless smoke load (`ValgardOverworld`, `LostCatacombs`, `ObsidianNecropolis`, `TestArena`: all `ZonePortals=0`, all navmeshes `> 0` polys).
- **Next**: Complete M3 runtime E2E verification & Gate on `feat/m5-seamless-world` before merging to `main`, then proceed to M4 & M5.

### [2026-12-04] Antigravity (`/teamwork` — Graceful Pause at 8% Weekly Quota)
- **Branch**: `feat/m4-zones-menu-finale` (`4f71d89`, PR #18 open)
- **Merged to `main`**: `M_R1` (`dc2effb`), `M_CORE` (PR #15 `1edf7be`), `M_COMBAT_ITEMS` (PR #16 `88f3b64`), `M4A_ENEMIES_BOSSES` (PR #17 `c59c8d5`).
- **Built on `feat/m4-zones-menu-finale`**: `MainMenu`, `EndingScreen`, `RunicObelisk`+`ObeliskUI`, `LorePedestal`, `QuestPickupNode`, `FloorTrap`, `EmberGate`, `OlgerdConfessionTrigger`, `DeathOverlay`, and all 4 Package A zones (`HubOakhaven`, `Ashgraves`, `LostCatacombs`, `ObsidianNecropolis`).
- **Verification**: `dotnet build` (`0W/0E`), `dotnet test` (`95/95`).
- **Next**: Fix the 3 blockers in Section 2 (`GCHandle` crash, `MerchantNPC.cs` `NpcPropHand`, `Ghoul` mesh, `ASSET_CREDITS.md` `OFL.txt`) before merging PR #18. Detailed cloud orchestrator notes are in `.agents/teamwork/teamwork_orchestrator_1/RESUME_HANDOFF.md`.
