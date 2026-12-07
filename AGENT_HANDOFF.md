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

### [2026-12-07] Antigravity (`o4_worker_m3b_pass2` — M3B Pass 2 on `feat/m5-seamless-world`)
- **Branch**: `feat/m5-seamless-world` (M3B Pass 2 visual overhaul complete; ready for M3 Gate, NOT merged to `main`).
- **Completed**:
  - Created 12 reusable PBR prop/building scenes in `scenes/world/props/` (`RunicFountain`, `OakhavenKeep`, `OakhavenHouse`, `BlacksmithForge`, `MarketStall`, `WoodenStoneBridge14`, `WoodenStoneBridge24`, `AshgravesLanternArch`, `RotmireMushroomCluster`, `RotmireRunestone`, `WeatheredCrypt`, `GothicStatuePlinth`).
  - Overhauled **Oakhaven Bastion Hub** (full `PavingStones141` cobblestone courtyard via `TerrainBuilder.cs` + `terrain_overworld.gdshader`, `mat_pbr_bricks_dark` perimeter walls/towers/wall torches, `OakhavenKeep` half-timbered keep with dark slate roof & lit amber windows, `BlacksmithForge`, `MarketStall`s, `OakhavenHouse`s, crimson banners, cyan `RunicFountain`), **The Ashgraves** (iron-spike fences, `AshgravesLanternArch`s, `WeatheredCrypt`s, `GothicStatuePlinth`s, coffins, gravestones, wrecked carts, dead trees), **Bridges/Foothills/Rotmire** (straight aligned plank/stone bridges with piers/abutments & approach lanterns replacing all flat cream slabs, gnarled roots, ruined arches, glowing teal mushrooms & runestones, mossy mud mounds/boardwalk), **Obsidian Ridge** (`mat_pbr_obsidian` spires, flanking gate towers, volcanic boulders, braziers), and **`LostCatacombs.tscn` & `ObsidianNecropolis.tscn`** (wired `stone_arena_floor.gdshader` to `PavingStones141`/`Bricks008` PBR maps, dark PBR pillars/towers, northern sanctum vault arches, balanced warm/cool lighting).
  - Re-baked `nav_valgard_overworld.res` (`3,757` polys), `nav_lost_catacombs.res` (`186` polys), `nav_obsidian_necropolis.res` (`203` polys) and `terrain_valgard_overworld.res`.
- **Verification**: `dotnet build Gravebound.sln --no-restore` (`0W/0E`), `dotnet test` (`120/120`), headless M3B verification (`TOTAL_FAILURES=0`: continuous `NavigationServer3D` paths, `0` Layer-1 camera occlusion hits, `0` `RegionTrigger` gaps across 22 landmarks, `ZoneEntrance` transitions & `0` `ZonePortal`s), and 7 `1600x900` rendered AFTER screenshots inspected via `view_file`.

### [2026-12-07] Antigravity (`o3_worker_m3_visual_base` — M3A + M3B Pass 1 on `feat/m5-seamless-world`)
- **Branch**: `feat/m5-seamless-world` (Pass 1 visual & functional checkpoint; NOT merged to `main`).
- **Completed (M3A Functional & Spatial Fixes)**:
  - `IsoCamera.cs` & `SaveSystem.cs`: `_snapPhysicsTicksRemaining = 2` direct-position snap window across `_PhysicsProcess` + `_Ready()` `SnapToTarget()`, and `changeScene == false` load path cancelling navigation, snapping camera, and resolving `RegionTrigger` silently (`0.000m` XZ lag across Test 2E, Test 2F, and `LoadSlot(..., false)`).
  - `TestArena.tscn` & `ZoneEntrance.cs`: moved `PortalToOakhaven` to `(0, 0, 13)` (`8.5m` clearance), added post-grace `TryTriggerFromOverlappingBodies()` with initial spawn-overlap suppression (`_elapsedSinceReady <= 0.05f || _physicsTicksSinceReady <= 2`, cleared on `BodyExited`).
  - `WorldItem.cs` & `ValgardOverworld.tscn`: added `PersistentPickupId` persisted via `GameManager.CollectedWorldPickups` across the 4 `CacheDrop_*` nodes.
  - `ValgardOverworld.tscn` & `TerrainBuilder.cs`: split `Region_CatacombsFoothills` (`Box_0/1/2`) & raised region Y ceilings (`0` gaps across 22 landmarks/hillside/postern), relocated `CliffBaseCol_2`/`CliffFace_2` (`(148, -61)`) and `AbbeyWallW`/`AbbeyMeshW` (`(-143, 68.5)`), added bridge ramp-tip waypoints `(-81.0, 96.4)` & `(26.8, 22.0)` with widened `GetEndpointBaseHeight`, tapered `CreekPoints[0]` headwater, and regenerated `.res` terrain/shape/water/navmesh (`3,676` polys).
- **Completed (M3B CC0 Assets, Shaders, Lighting & Deadwood Edge Overhaul)**:
  - Downloaded verified CC0 1K PBR sets (`ambientCG`: `PavingStones141`, `Ground024`, `Ground068`, `Moss002`, `Rock064`, `Bricks008`, `Planks023A`), cherry-picked `KayKit-Halloween-Bits-1.0` glTFs, and 10 `Poly Haven` 1K glTF props; all credited with exact URLs & `CC0 1.0` in `docs/ASSET_CREDITS.md`.
  - Upgraded `terrain_overworld.gdshader` to world-space tiled PBR with mid-value albedo & normal maps, `river_water.gdshader` to murky olive-teal with shoreline fade/Fresnel, `WorldEnvironment` to cool blue-grey dusk mist, `BrazierFlame.tscn` + `LanternPost.tscn` with warm orange `OmniLight3D` pools, eliminated all neon cyan-teal `FoliageMultiMeshes` (replaced with `KayKit` dead trees, `fern_02`, darkened pines/reeds, `Rock064` boulders, all Y-snapped), and overhauled Deadwood Edge & Watchtower (`WeatheredWatchtower.tscn`, `RuinedStoneWall.tscn`, `WreckedCart.tscn`, lanterns, fences, gravestones, boulders, barrels, crates, logs).
- **Verification**: `dotnet build` (`0W/0E`), `dotnet test` (`120/120`), headless M3A+M3B checks passed, non-headless `1600x900` screenshot inspected (`pass1_deadwood_road.png`).
- **Next**: M3B Region-by-region visual polish for Oakhaven Hub (`02_oakhaven_hub.jpg`), Ashgraves (`03_ashgraves_graveyard.jpg`), and Bridges/Foothills/Rotmire/Dungeons (`04_swamp_rotmire_bridges.jpg`) before M3 Gate.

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
