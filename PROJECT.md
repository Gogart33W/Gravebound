# Project: Gravebound — World, Visuals & Playable Quality Overhaul

## Architecture
- **Engine & Renderer:** Godot 4.7.2 Mono / .NET 8 / Jolt Physics (`Forward+`, `1920x1080`, `canvas_items` / `expand`, `msaa_3d = 0`, FXAA `1`, `soft_shadow_filter_quality = 1`, `tonemap_mode = 4` AgX).
- **World Topology (5 Connected Scenes):**
  1. `res://scenes/world/ValgardOverworld.tscn` (`780x501 m` at `GridStep = 1.5f`, `TerrainBuilder.cs`): Act I-A Reference Zone #1 (`The Ashgraves` -> `Deadwood Forest` -> `Oakhaven Bastion`), Southern Foothills (`OakhavenSouthPosternGate` -> `CatacombsEntrance`), NE Obsidian Ridge (`ObsidianPassGate` -> `NecropolisEntrance`), and gated Act II/III stub exits (`CragpassWardGate` -> `ZoneEntrance_Cragpass`, `RotmireSwampGate` -> `ZoneEntrance_Rotmire`).
  2. `res://scenes/world/LostCatacombs.tscn` (`lost_catacombs`): Multi-wing subterranean crypts, flooded canals, ossuary niches, central obelisk courtyard, `BossHorn`, Chalice Shard #1.
  3. `res://scenes/world/Act2_Cragpass.tscn` (`whispering_woods`): Coastal cliffs, NW arched river bridge, cliff watchtower, winding switchbacks, `obelisk_cragpass`, `lore_5`, `BossEdrik`, Chalice Shard #2.
  4. `res://scenes/world/Act3_Rotmire.tscn` (`rotmire`): Raised plank boardwalks, ruined Gothic arches, glowing teal runestones & mushrooms, `rotmire_spore_1..3`, `obelisk_rotmire`, `lore_6`, `BossMotherOfRot`, Chalice Shard #3.
  5. `res://scenes/world/ObsidianNecropolis.tscn` (`obsidian_necropolis`): Volcanic obsidian citadel over magma fissures, orange rune gates, `obelisk_necropolis`, `lore_7`, `EmberGate`, Olgerd confession, `BossMorGul`, canonical Ending.
- **Core Runtime & UI Layer:**
  - `scripts/world/TerrainBuilder.cs`, `TestArena.cs`, `EmberGate.cs`, `ZoneEntrance.cs`, `RegionTrigger.cs`, `RunicObelisk.cs`
  - `scripts/core/GameManager.cs`, `SaveSystem.cs`, `IsoCamera.cs`
  - `scripts/quests/QuestManager.cs`
  - `scenes/actors/*.tscn` + `scripts/actors/HeroController.cs`, `DummyEnemy.cs`
  - `scenes/ui/*.tscn`, `scripts/ui/*.cs`, `assets/ui/gravebound_theme.tres`
- **Performance & Visual Guardrails:** `>= 60 FPS` VSync (`>= 100 FPS` uncapped) on RTX 2060 at `1920x1080`, `<= 1,100` draw calls, `<= 1.8M` primitives, `< 1,500 tris` per repeated prop, `<= 450 tris` per MultiMesh tree/shrub (`60x60 m` chunks with `visibility_range_end`), zero high-poly Poly Haven scans, zero `colormap.png` / Minecraft-cube foliage leaks, Layer 5 (`"Walls"` = bit `16`) solid colliders on all obstacles, `|dy| <= 0.10 m` grounding.

## Feature Inventory
| # | Feature | Description | Milestone | Source |
|---|---------|-------------|-----------|--------|
| 1 | Repo `.import` & `/tmp/*.gd` Cleanup | Resolve 55-56 GPU VRAM `.import` diffs cleanly and remove 8 leftover `/tmp/*.gd` scripts | M1_RefZone1 | Survey 1, 3 |
| 2 | Terrain Shader & Ground Palette Fix | Rebind `Ground024` / `burned_ground_01` / `Ground068` + `Moss002` (remove lime-green `Ground037` salad tint), separate center mud ruts from weathered flagstones, add circular sunken Awakening Cairn pad (`(-340, 170)`) | M1_RefZone1 | Survey 2 |
| 3 | Atmospheric Lighting, Fog, Glow & Camera | Set cool overcast dusk lighting (`ambient 0.28`, `fog_density 0.015`, AgX `glow_hdr_threshold 1.05`, warm lantern emission `2.6` & `WarmLight 3.8`, `HeroKeyLight 1.25`, `Camera3D.fov 52 deg`) | M1_RefZone1 | Survey 2 |
| 4 | Heavy Prop & Brick-Cube Replacement | Remove `AwakeRingWall_0..4`; replace `GothicStatuePlinth` (`28,029 tris` -> `< 900 tris`); reskin `RuinedStoneWall` from red brick to mossy Gothic stone; fix duplicate `unique_id=1811579101` & `ObsidianPassGate` `"1/0"` -> `"{1}/{0}"` | M1_RefZone1 | Survey 1, 2 |
| 5 | Beats 1-5 Ashgraves Architectural Rebuild | Sunken Awakening Cairn & chokepoint, move `AwakeLantern_N` & `RoadSign_1..3` off roads (`>= 3.8m`), Crossroads Scribe/Ashbloom alcoves, flat `Y=0.40m` rectangular walled+iron-fenced Cemetery (`mat_dark_iron`), NW Crypts courtyard, true Ruined Gothic Stone Abbey + Creek Bridge | M1_RefZone1 | Survey 2 |
| 6 | Beats 6-10 Deadwood & Oakhaven Rebuild | Replace cube-trees with gnarled/dark-fantasy forest walls framing Deadwood road, multi-cart Convoy Ambush, Stalker Glade, elevated Watchtower Overlook + stairs, paved West-Bank `obelisk_deadwood` plaza + Main Bridge, ascending Oakhaven Approach, elevated Citadel Keep + organized Bazaar/Forge/Sanctuary/Plaza + navmesh rebake (`0` edge errors) | M1_RefZone1 | Survey 1, 2 |
| 7 | Ref Zone #1 Walkthrough, 1920x1080 Shots & FPS Gate | Live gameplay-camera `HeroController` walkthrough, 1920x1080 before/after comparison vs concept art, `>= 60 FPS` RTX 2060 verification, grounding/collision/bridge checks | M1_RefZone1 | Survey 1, 2 |
| 8 | Overworld Foothills/Ridge Polish & Stranded Node Cleanup | Dress Southern Foothills & Obsidian Ridge with cliffs/signs/foliage, remove closed `gate.glb` doors blocking dungeon portals, relocate stranded Act 2/3 entities (`LorePedestal_5/6`, `RotmireSpore_1..3`, `RotmireBoardwalk`, `RotmireMatriarch`, `Region_Rotmire`) out of `ValgardOverworld.tscn` | M2_Stages2to5 | Survey 3 |
| 9 | Lost Catacombs Overhaul (`(4).jpeg`) | Add sunken water canals, skull ossuary niches, stepped obelisk plinth, cobwebs, iron portcullis gates, green mist boss crypt; strip banned Poly Haven scans (`wine_barrel_01`, `wooden_crate_01`, `rock_face`, `single_root`); unify `RegionId = "lost_catacombs"` | M2_Stages2to5 | Survey 1, 3 |
| 10 | Act II: Cragpass Scene (`Act2_Cragpass.tscn`) | Build dedicated Act II scene matching `(5).jpeg`: coastal cliffs, NW arched bridge, watchtower, winding switchbacks, `obelisk_cragpass`, `lore_5`, `BossEdrik`, `quest_edrik`, Chalice Shard #2 | M2_Stages2to5 | Survey 3 |
| 11 | Act III: Rotmire Scene (`Act3_Rotmire.tscn`) | Build dedicated Act III scene matching `04_swamp_rotmire_bridges.jpg`: straight plank boardwalks, stone steps, ruined Gothic arches, glowing teal runestones & mushrooms, `rotmire_spore_1..3`, `obelisk_rotmire`, `lore_6`, `BossMotherOfRot`, `quest_mercy`, Chalice Shard #3 | M2_Stages2to5 | Survey 3 |
| 12 | Obsidian Necropolis Overhaul (`(6).jpeg`) | Replace flat pink-lit slabs with volcanic obsidian architecture over glowing lava fissure chasm, orange rune gates, stepped obelisk courtyard; strip `colormap.png` / `wooden_crate_01`; unify `RegionId = "obsidian_necropolis"` | M2_Stages2to5 | Survey 3 |
| 13 | Enemy & Boss Visual Distinction | Migrate skeletal enemies to distinct KayKit skeleton rigs (`Skeleton_Warrior/Mage/Rogue/Minion.glb`), differentiate `BossHorn`, `BossEdrik`, `BossMotherOfRot`, `BossMorGul`, add subtle non-metal fresnel/target readability | M3_Actors_UI | Survey 3 |
| 14 | Dark-Fantasy UI/HUD Unification (`1920x1080`) | Remove all emoji/unsupported glyphs across UI & 3D interactables, unify consistent UI language, expand `gravebound_theme.tres`, fix `TopRightBar`/`PausePanel`/`WorldMapUI` layout & dynamic `/7` obelisks + `/3` shards + `/7` lore, add atmospheric backdrops/frames to `MainMenu`/`EndingScreen`, remove `"Training Arena"` fallback | M3_Actors_UI | Survey 1, 3 |
| 15 | Asset Credits & Hygiene Sync | Document `Game_map.jpg`, `assets/ui/icons/*.svg`, `portraits/*.svg`, shaders, and KayKit/CC0 packs in `docs/ASSET_CREDITS.md` | M3_Actors_UI | Survey 3 |
| 16 | Lean Opaque-Box E2E Verification Suite | Requirement-driven E2E suite (Tiers 1-4) covering full campaign flow, gates, obelisks, save/load, grounding/collision/FPS at `1920x1080`, publishing `TEST_READY.md` | E2E_Track | Survey 1, 3 |
| 17 | Final E2E Pass, Tier 5 Hardening & Clean `main` Merge | Pass 100% E2E suite, run Tier 5 adversarial check, update `AGENT_HANDOFF.md`, merge verified PR into `main`, delete branch, final clean-`main` build/test/E2E verification | M4_Final_Merge | Survey 1, 3 |

## Milestones
| # | Name | Scope | Dependencies | Status |
|---|------|-------|--------------|--------|
| 1 | `M1_RefZone1` | Features 1-7 + Systemic Audit (`user_audit_7`): Reference Zone #1 structural cleanup, automated Scene Validator, top-down sector grid audit, laggy SkeletonWarrior fix, `1920x1080` screenshots, `>= 60 FPS` RTX 2060 gate | none | IN_PROGRESS (Systemic Audit Remediation) |
| 2 | `E2E_Track` | Feature 16: Lean, requirement-driven opaque-box E2E verification suite (Tiers 1-4) + `TEST_READY.md` | none | DONE (published `TEST_READY.md`; Tiers 1-4 active) |
| 3 | `M2_Stages2to5` | Features 8-12: Scale reference quality + Automated Scene Validator to Foothills/Ridge, `LostCatacombs.tscn`, `Act2_Cragpass.tscn`, `Act3_Rotmire.tscn`, `ObsidianNecropolis.tscn` | `M1_RefZone1` | PLANNED |
| 4 | `M3_Actors_UI` | Features 13-15: Enemy/boss visual rigs & readability, complete dark-fantasy UI/HUD unification at `1920x1080`, `docs/ASSET_CREDITS.md` sync | `M1_RefZone1` | PLANNED |
| 5 | `M4_Final_Merge` | Feature 17: Final E2E pass + Tier 5 adversarial hardening, `AGENT_HANDOFF.md`, clean merge to `main`, delete merged branch, final clean-`main` verification | `M2_Stages2to5`, `M3_Actors_UI`, `E2E_Track` | PLANNED |

## Interface Contracts
### `TerrainBuilder.cs` <-> `ValgardOverworld.tscn` & `terrain_overworld.gdshader`
- `TerrainBuilder.cs` generates `terrain_valgard_overworld.res` (`780x501 m`, `GridStep = 1.5f`) and `terrain_shape_valgard.res` with flat `PlateauSpec` pads (`(-340, 170)` Awakening `Y=0.15m`, `(-190, 160)` Cemetery `r=22/31m Y=0.40m`, `(-156, 96)` Abbey `Y=0.50m`, `(32, 22)` Watchtower `Y=1.60m`, `(185, -30)` Citadel `Y=2.40m`) and `BridgeheadSpec` pads.
- `terrain_overworld.gdshader` consumes `ash_soil_*` (`Ground024`), `dirt_*` (`burned_ground_01` / `brown_mud_leaves_01`), `moss_*` (`Ground068` / `Moss002`), `cobble_*` (`cobblestone_floor_001` / `PavingStones141`), `rock_*` (`Rock059`).

### `ValgardOverworld.tscn` <-> Stage 2-5 Scenes (`ZoneEntrance`, `EmberGate`, `ObeliskUI`, `WorldMapUI`)
- Canonical `ZoneId` / `RegionId`: `"ashgraves"`, `"deadwood_forest"`, `"hub_oakhaven"`, `"lost_catacombs"`, `"whispering_woods"`, `"rotmire"`, `"obsidian_necropolis"`.
- `ZoneEntrance` targets: `CatacombsEntrance` -> `res://scenes/world/LostCatacombs.tscn`; `ZoneEntrance_Cragpass` -> `res://scenes/world/Act2_Cragpass.tscn`; `ZoneEntrance_Rotmire` -> `res://scenes/world/Act3_Rotmire.tscn`; `NecropolisEntrance` -> `res://scenes/world/ObsidianNecropolis.tscn`.
- Dynamic counters: `ObeliskUI` and `WorldMapUI` query active travelable destinations (`5` during M1 -> `7` after M2) and active Chalice Shards (`1` -> `3`).

### Solid Prop & Gate Physics Contract
- Every static solid prop carries a `StaticBody3D` on Physics Layer 5 (`"Walls"` = bit `16`), NOT Layer 1 `"Ground"`, and belongs to `nav_bake_source` (`StaticColliders`).
- Dynamic `EmberGate` barriers stay out of static navmesh bake and use `NavigationObstacle3D` (`avoidance_enabled = true`) toggled with `IsOpened`.

## Code Layout
- `scripts/core/` — `GameManager.cs`, `SaveSystem.cs`, `IsoCamera.cs`
- `scripts/world/` — `TerrainBuilder.cs`, `TestArena.cs`, `EmberGate.cs`, `ZoneEntrance.cs`, `RegionTrigger.cs`, `RunicObelisk.cs`, `LorePedestal.cs`, `QuestPickupNode.cs`
- `scripts/actors/` — `HeroController.cs`, `DummyEnemy.cs`, `MerchantNPC.cs`
- `scripts/quests/` — `QuestManager.cs`
- `scripts/ui/` — `DebugCombatUI.cs`, `MainMenu.cs`, `EndingScreen.cs`, `WorldMapUI.cs`, `ObeliskUI.cs`, `InventoryUI.cs`, `QuestJournalUI.cs`, `NpcDialogUI.cs`, `StashUI.cs`
- `scenes/world/` — `ValgardOverworld.tscn`, `LostCatacombs.tscn`, `Act2_Cragpass.tscn`, `Act3_Rotmire.tscn`, `ObsidianNecropolis.tscn`, `props/*.tscn`, `mm_*.res`, `nav_*.res`
- `scenes/actors/` — `Hero.tscn`, enemy & boss `.tscn` scenes
- `scenes/ui/` — UI `.tscn` scenes
- `assets/shaders/`, `assets/materials/`, `assets/models/environment/`, `assets/textures/environment/`, `assets/ui/`
- `docs/` — `WORLD_DESIGN.md`, `ASSET_CREDITS.md`, `LORE_AND_STORY.md`, `GAME_DESIGN_DOCUMENT.md`, `SYSTEMS_AND_ROADMAP.md`
- `tests/unit/` — `Gravebound.Tests.csproj` (existing unit suite)
