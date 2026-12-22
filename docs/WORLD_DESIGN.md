# Gravebound — Whole-World Design & Reference Zone Blueprint

> **Status:** Authoritative World Architecture & Level Design Blueprint (`feat/m5-seamless-world`)  
> **Ground Truth:** `assets/ui/Game_map.jpg` • `docs/LORE_AND_STORY.md` • `docs/GAME_DESIGN_DOCUMENT.md` • `docs/ASSET_CREDITS.md` • `.agents/teamwork/concept_art/01..04*.jpg`  
> **Target Bar:** *Titan Quest* / *Grim Dawn* visual cohesion, linear act progression, logical environmental storytelling, and `>= 60 FPS` (`>= 100 FPS` uncapped) on an RTX 2060 laptop GPU.

---

## Executive Summary (Quick Skim)

1. **Shift from one cramped box to an expanded overworld + connected regional stages:** Expand the central Act I & Gateway scene **`res://scenes/world/ValgardOverworld.tscn`** (`TerrainBuilder.cs`, `SaveSerializationHelper.DefaultStartZonePath`) from `520×360 m` (`~1.1 min` walk from spawn to hub) to **`~780×500 m` nominal** (`780×501 m` exact at `GridStep = 1.5f`, `QuadsZ = 334`), and link it via automatic walk-through `ZoneEntrance` passages to dedicated Stage 2–5 scenes (**`LostCatacombs.tscn`**, **`Act2_Cragpass.tscn`**, **`Act3_Rotmire.tscn`**, **`ObsidianNecropolis.tscn`**). Total winding path length scales to **`~3,900–4,300 m` core traversal (`~4,800 m` across all 5 stages including optional loops/spurs;** `2.5–3.5 hours` core campaign / `5–7+ hours` full completion), while keeping each loaded scene fast (`113–177 FPS` verified on RTX 2060).
2. **1:1 Parity with `assets/ui/Game_map.jpg`:** Every region, road, river branch, bridge, and landmark drawn on the parchment map—including **`obelisk_deadwood` on the west river bank NW of the Main River Stone Bridge**, **Oakhaven's SE Stone Bridge**, **`The Lost Catacombs`** cave west/SW of the main river branch, **The Whispering Woods & Cragpass**, and **The Rotmire**—maps directly to playable space, `RegionTrigger` volumes, `WorldMapUI` hotspots, and `ObeliskUI` destinations (**7/7 obelisks**).
3. **True Linear Progression & Story Gates:** A Level 1 hero can no longer wander past Oakhaven straight into `The Lost Catacombs`, `Cragpass`, `The Rotmire`, or `Obsidian Ridge`. Physical, anti-bypass gates (`OakhavenSouthPosternGate`, `CragpassWardGate`, `RotmireSwampGate`, `ObsidianPassGate`, `NecropolisEntrance`, `EmberGate`) unlock strictly through quests and boss/shard milestones, backed by explicit C# extensions in `EmberGate.cs`, `ZoneEntrance.cs`, `GameManager.cs`, and `QuestManager.cs`.
4. **Logic, Grounding & Zero Walk-Through Solids:** Every arch, fence, crypt, wrecked cart, and shrine exists for a story reason from `LORE_AND_STORY.md`—no sideways arches in intersections, no floating fences in bare dirt, no agricultural fields, zero floating/buried meshes (`|dy| <= 0.10 m`), zero high-poly Poly Haven scans (`rock_moss_set_02`, `wooden_barrels_01`, `dead_tree_trunk_02`), and Layer-5 (`Walls`) colliders + `StaticColliders` NavMesh bake (with `NavigationObstacle3D` on dynamic gate barriers).
5. **Reference Zone #1 First:** Build and visually verify **`The Ashgraves → Deadwood Road → Oakhaven Approach`** (~`1,045–1,085 m` total winding spine + side loops across 10 story beats with explicit `(X, Z)` coordinates) inside `ValgardOverworld.tscn` via live gameplay-camera walk-throughs, screenshots, and FPS benchmarks before replicating the recipe to Stages 2–5.

---

## 1. World Vision, Scale & Travel Time Budget

### 1.1 Why the Previous Single-Scene Overworld Failed
In the pre-rework `ValgardOverworld.tscn` (`scripts/world/TerrainBuilder.cs:10-16`), the entire continent of Valgard was compressed into a `520 × 360 m` grid (`GridStep = 1.25f`, `QuadsX = 416`, `QuadsZ = 288`):
- At `HeroController.MoveSpeed = 5.0 m/s` (`6.0 m/s` under `Skill_OrdersCry`), the main Awakening → Oakhaven road (`333.2 m`) took **`66.6 s` (`1.11 min`)**, Oakhaven → Lost Catacombs (`159.2 m`) took **`31.8 s`**, and Oakhaven → Obsidian Necropolis (`177.6 m`) took **`35.5 s`**.
- Cramming 7 distinct biomes into one `520 × 360 m` rectangle forced landmarks within sight of each other, squeezed out winding exploration routes, and caused a `248.86M`-triangle MultiMesh bottleneck (`~2 FPS` before `M_PERF` fixes).

### 1.2 Concrete Scene Topology (`ValgardOverworld.tscn` + Dedicated Stage 2–5 Scenes)
Rather than stretching one giant `2 km × 2 km` terrain scene (which slows down `NavigationMesh` baking and blurs biome lighting) or splitting Oakhaven out of `ValgardOverworld.tscn` (which would break `SaveSerializationHelper.DefaultStartZonePath`, `MainMenu`, and Oakhaven hub returns), Valgard uses a **concrete 5-scene connected architecture**:

| Stage | Target `.tscn` Scene Path | Role & `Game_map.jpg` Coverage | Transition / Entry Mechanism |
|---|---|---|---|
| **Stage 1 (Ref Zone #1 + Hub + Gated Exits)** | **`res://scenes/world/ValgardOverworld.tscn`** (`TerrainBuilder.cs`: **`~780 × 500 m` nominal**, exact `780 × 501 m` grid with `HalfWidth = 390`, `HalfDepth = 250.5f`, `GridStep = 1.5f`, `QuadsX = 520`, `QuadsZ = 334`) | **Act I-A Overworld & Central Hub:** `The Ashgraves` → `Deadwood Forest` → `Oakhaven Bastion`, plus **Stage 2** `Oakhaven Foothills` (`CatacombsEntrance`), **Stage 5** `Obsidian Ridge` (`ObsidianPassGate` → `NecropolisEntrance`), and gated stub exits for Stages 3–4 (`CragpassWardGate` → `ZoneEntrance_Cragpass`, `RotmireSwampGate` → `ZoneEntrance_Rotmire`). | `SaveSerializationHelper.DefaultStartZonePath`; continuous on-foot traversal across Act I-A (`0` click-to-teleport doors). |
| **Stage 2 (Dungeon 1)** | **`res://scenes/world/LostCatacombs.tscn`** *(Existing, polished)* | **The Lost Catacombs:** 3-wing subterranean crypts + `BossHorn` (*Horn, Keeper of Graves*) + Chalice Shard #1. | Automatic walk-through **`CatacombsEntrance`** (`ZoneEntrance`) in southern cliffs of `ValgardOverworld.tscn` (`(72, 174)`). |
| **Stage 3 (Act II Highlands)** | **`res://scenes/world/Act2_Cragpass.tscn`** *(New dedicated regional scene; `ZoneId = "whispering_woods"`)* | **The Whispering Woods & Cragpass:** NW coastal forest, cliff switchbacks, `obelisk_cragpass`, `lore_5`, `Cragpass Tower` + `BossEdrik` *(Planned Stage 3)*. | Automatic walk-through **`ZoneEntrance_Cragpass`** immediately behind **`CragpassWardGate`** (`(14, -90)` in `ValgardOverworld.tscn`). |
| **Stage 4 (Act III Fens)** | **`res://scenes/world/Act3_Rotmire.tscn`** *(New dedicated regional scene; `ZoneId = "rotmire"`)* | **The Rotmire:** Raised straight plank boardwalks, ruined Gothic arches, teal runestones, bioluminescent mushrooms, `obelisk_rotmire`, `lore_6`, `Rotmire Sanctum` + `BossMotherOfRot` *(Planned Stage 4)*. | Automatic walk-through **`ZoneEntrance_Rotmire`** immediately behind **`RotmireSwampGate`** past Oakhaven's SE Stone Bridge (`(242, 74)` in `ValgardOverworld.tscn`). |
| **Stage 5 (Dungeon 2 / Finale)** | **`res://scenes/world/ObsidianNecropolis.tscn`** *(Existing, polished)* | **The Obsidian Necropolis:** Citadel courtyard, `obelisk_necropolis`, `lore_7`, inner `EmberGate`, Olgerd confession, `BossMorGul`, canonical Ending. | Automatic walk-through **`NecropolisEntrance`** (`ZoneEntrance`) at top of Obsidian Ridge (`(344, -158)` in `ValgardOverworld.tscn`). |

- **Why `Oakhaven Bastion` stays in `ValgardOverworld.tscn`:** `SaveSerializationHelper.DefaultStartZonePath` (`scripts/core/SaveSystem.cs:90`), `MainMenu`, `GameManager` respawn anchors (`scripts/core/GameManager.cs:965-968`), and `ObeliskUI` hub returns all work seamlessly without breaking existing saves or multi-slot tests, while pre-rework placeholder Cragpass/Rotmire corners in `ValgardOverworld.tscn` become clean gated exit corridors into dedicated full-scale Stage 3–4 scenes.
- **Per-scene bounding & performance safety:** `780 × 501 m` (`QuadsX = 520`, `QuadsZ = 334` at `GridStep = 1.5f`) yields `173,680` terrain quads (comparable to the current `119,808` quads at `1.25f`), keeping `NavigationMesh` baking fast and every active scene within the verified RTX 2060 budget (**`113–140 FPS` overworld / `173–177 FPS` dungeons**).

### 1.3 Scale, Path Length & Play-Time Budget (`~3,900–4,300 m` Core / `~4,800 m` w/ Optional Loops)

| Stage / Scene | `Game_map.jpg` Regions Covered | Winding Path + Side Loops | Pure Sprint (`5 m/s`) | Core Campaign Playtime | Full Exploration (Side POIs, Bounties, Loot) |
|---|---|---:|---:|---:|---:|
| **Stage 1 (Ref Zone #1):** `ValgardOverworld.tscn` (West/Center) | `The Ashgraves` → `Deadwood Forest` Edge → `Oakhaven Bastion` | **~1,050 m** (`616 m` main spine + `430 m` loops/spurs) | ~3.5 min | 25–35 min | 45–60 min |
| **Stage 2:** `ValgardOverworld.tscn` (South Foothills) + `LostCatacombs.tscn` | `Oakhaven Foothills` (`~212 m` main + `~388 m` optional loops = `~600 m`) + `The Lost Catacombs` (`~350 m`) | **~950 m** | ~3.2 min | 35–45 min | 60–90 min |
| **Stage 3:** `Act2_Cragpass.tscn` | `Deadwood Deep` → `The Whispering Woods & Cragpass` + `Cragpass Tower` | **~1,000 m** | ~3.3 min | 35–45 min | 60–90 min |
| **Stage 4:** `Act3_Rotmire.tscn` | `The Rotmire` (raised boardwalks, islands, `Rotmire Sanctum`) | **~800 m** | ~2.7 min | 30–40 min | 60–90 min |
| **Stage 5:** `ValgardOverworld.tscn` (NE Ridge) + `ObsidianNecropolis.tscn` | `Obsidian Ridge` (`~700 m` w/ ridge camp & switchbacks) + `The Obsidian Necropolis` (`~300 m`) | **~1,000 m** | ~3.3 min | 30–45 min | 60–90 min |
| **TOTAL CAMPAIGN** | **All 7 Map Regions + 2 Major Dungeons** | **~3,900–4,300 m** core *(**~4,800 m** sum across all 5 stages incl. all optional loops/spurs)* | **~13–16 min** | **~2.5–3.5 hours** | **~5–7+ hours** *(~8–10 h w/ replay/gear)* |

*(Note: Core campaign time accounts for combat packs, elite mini-bosses, NPC/quest dialogue, inventory/gear upgrades, lore reading, and boss fights; full completion includes optional crypts, hunter camps, bounty hunts, chest caches, and gear farming.)*

---

## 2. 1:1 Parity with `assets/ui/Game_map.jpg` & Obelisk Registry

### 2.1 Visual Geography, River Topology & Landmark Mapping (`Game_map.jpg`)
Inspecting `assets/ui/Game_map.jpg` (`7708×4300`) directly establishes exact waterway and bridge topology:
1. **Main River (West Branch):** Flows NNW → SSE from the northern coastal inlet past Cragpass and the Watchtower hill, passes under the **Main River Stone Bridge** just west of Oakhaven, then curves **SE along Oakhaven's southern/southwestern flank** before merging with the Eastern River Branch SE of Oakhaven.
2. **`obelisk_deadwood` Placement:** Drawn explicitly on `Game_map.jpg` on the **west bank of the Main River** (Deadwood Forest side, immediately NW of the Main River Stone Bridge), NOT on Oakhaven's east bank.
3. **Oakhaven's Two Bridges & River Confluence:**
   - **West Bridge (Main River Stone Bridge):** Connects Deadwood Forest (`obelisk_deadwood` on west bridgehead) to Oakhaven's SW Main Gate.
   - **SE Stone Bridge:** Directly above the right edge of the `Oakhaven Bastion` ribbon on `Game_map.jpg`, an **Eastern River Branch** flows from the far-east mountain cave SW past Oakhaven's SE corner to merge with the Main River. Oakhaven's SE exit crosses this **SE Stone Bridge** (guarded by **`RotmireSwampGate`**) toward `The Rotmire` (SE) and the eastern foothills.
4. **`The Lost Catacombs` Cave Placement:** Sits in the southern cliffs **west/southwest of the Main River branch** (`0.458..0.592, 0.714..0.760`). Players exit `OakhavenSouthPosternGate` (unlocked after `quest_wake`), descend Oakhaven's southern terrace to a **Southern Foothills SW Crossing** (low timber/stone foot-crossing over the western river bend below the Main Bridge), and follow the Standing Stones foothills trail SW to `CatacombsEntrance`.

```
                    [Western Sea]                  [The Obsidian Necropolis] (NE)
                          ~                               /|\  (Volcano & Citadel)
    [The Whispering Woods & Cragpass] (NW)                 |  (ObsidianPassGate -> NecropolisEntrance)
          |  (CragpassWardGate -> ZoneEntrance_Cragpass)   |
          |                                           [Oakhaven Bastion] (Hub, River Confluence)
          +-----> [Roadside Watchtower]                /        |          \
                        |                             /   (South Postern)  (SE Stone Bridge + RotmireSwampGate)
[The Ashgraves] (SW)    v                            v          |                    \
  (Awakening ->    [Deadwood Forest] ---> [obelisk_deadwood   [SW Crossing]      [ZoneEntrance_Rotmire]
   Fenced Cemetery ->   (Ambush)          on West Bank +         |                     \
   Ruined Abbey -> Creek Bridge)          Main River Bridge]     v                      v
                                                        [The Lost Catacombs]      [The Rotmire]
                                                         (SW Cliffs, West of       (SE Fens ->
                                                          Main River Branch)        Act3_Rotmire.tscn)
```

| `Game_map.jpg` Ribbon / Landmark | Map Position | Canonical `ZoneId` | `WorldMapUI` Hotspot (`L, T, R, B`) | Playable Zone / Landmarks Matching Artwork |
|---|---|---|---|---|
| **The Ashgraves** | Far SW | `ashgraves` | `0.078, 0.572, 0.188, 0.617` | Fenced graveyard compound, dead trees, crooked gravestones, crypts, statue shrine, **Ruined Abbey** NE of cemetery along main road, creek crossing. |
| **Deadwood Forest** | Center-West | `deadwood_forest` *(currently `deadwood_road` in `RegionTrigger`, `SaveSystem`, `TestArena`)* | `0.319, 0.635, 0.442, 0.692` | Dense gnarled woodland south & north of road, wrecked merchant caravan, watchtower spur, and **`obelisk_deadwood` on the west river bank immediately NW of the Main River Stone Bridge**. |
| **Oakhaven Bastion** | Center-East | `hub_oakhaven` | `0.595, 0.635, 0.724, 0.683` | Walled stone fortress on the river-confluence plateau with corner towers, SW main gate facing West Bridge, South Postern, **SE Stone Bridge**, half-timbered keep/chapel/cottages, forge, stalls, central cyan `RunicFountain`. |
| **The Lost Catacombs** | Center-South Cliffs | `lost_catacombs` | `0.458, 0.714, 0.592, 0.760` | Glowing cyan rune cave mouth in southern cliffs **west/SW of the main river branch**, reached from `OakhavenSouthPosternGate` via the SW Foothills Crossing & Standing Stones (`CatacombsEntrance` → `LostCatacombs.tscn`). |
| **The Whispering Woods & Cragpass** | NW Coast & Crags | `whispering_woods` | `0.182, 0.211, 0.387, 0.258` | Gated NW dry cliff-pass spur past `CragpassWardGate` (`(14, -74)`, `31.5 m` west of `MainRiverPoints`) → `ZoneEntrance_Cragpass` → `Act2_Cragpass.tscn` (featuring the NW Arched River Bridge across the river, `Cragpass Tower`, `BossEdrik`). |
| **The Rotmire** | Far SE | `rotmire` | `0.788, 0.876, 0.894, 0.921` | Gated SE spur past Oakhaven's **SE Stone Bridge** & `RotmireSwampGate` → `ZoneEntrance_Rotmire` → `Act3_Rotmire.tscn` (`concept_art/04_swamp_rotmire_bridges.jpg`). |
| **The Obsidian Necropolis** | Far NE Peaks | `obsidian_necropolis` | `0.596, 0.071, 0.757, 0.121` | Dark Gothic citadel beneath volcanic peaks, reached via winding NE Obsidian Ridge past vanguard camp (`ObsidianPassGate` → `NecropolisEntrance` → `ObsidianNecropolis.tscn`). |

**Required `RegionTrigger` Bounds Fix:**
- Split `Region_Ashgraves/Box_0` (`ValgardOverworld.tscn:3204-3205, 9265-9276`, currently `size = Vector3(168, 36, 360)` covering `z = -180..+180` across the entire western third of the map) into bounded boxes strictly covering SW Ashgraves (`X < -105, Z > +35` west of the creek) so NW Cragpass & Deadwood spurs are never misclassified as `ashgraves`, and ensure `Region_DeadwoodRoad` (`ZoneId = "deadwood_forest"`) covers the `X ∈ [-105, -100]` approach band west of Creek Bridge `(-100, 106)` so there is `0` region-trigger gap.

### 2.2 Master Runic Obelisk Registry (7/7 Map Pins = World Obelisks 1:1)
Currently only 4 obelisks are registered in `WorldMapUI.cs:34-113` and `ObeliskUI.cs:18-24`, leaving `deadwood_forest`, `whispering_woods`, and `rotmire` unlinked (`ObeliskId = ""`, `IsTravelableRegion = false`) even though `Game_map.jpg` clearly draws a stone obelisk pillar on the west bank of the Deadwood river bridge.

All **7 regions** on `Game_map.jpg` MUST have a matching physical `RunicObelisk` in the world, synced 1:1 with `WorldMapUI.cs` and `ObeliskUI.cs`:

| # | `ObeliskId` | Canonical `RegionId` / `ZoneId` | Display Name | Exact World Placement (Landmark) | Act / Status |
|---:|---|---|---|---|---|
| 1 | `obelisk_ashgraves` | `ashgraves` | **Ashgraves Obelisk** | Ashgraves Crossroads `(-260, 130)` (`ValgardOverworld.tscn`) | **Act I-A** (Active; Ref Zone #1) |
| 2 | `obelisk_deadwood` | `deadwood_forest` | **Deadwood Bridge Obelisk** | **West bank plaza of Main River Stone Bridge** `(82, 34)` (`ValgardOverworld.tscn`, exact pillar drawn on `Game_map.jpg`) | **Act I-A** (**NEW** — add to Ref Zone #1, `WorldMapUI`, `ObeliskUI`) |
| 3 | `obelisk_oakhaven` | `hub_oakhaven` *(replaces `"oakhaven"`)* | **Oakhaven Obelisk** | Central Bastion courtyard beside `RunicFountain` `(174, -10)` (`ValgardOverworld.tscn`) | **Act I-A** (Active; Ref Zone #1) |
| 4 | `obelisk_catacombs` | `lost_catacombs` *(map/save canonical; `catacombs` alias if preserved)* | **Catacombs Obelisk** | Entry vestibule of `LostCatacombs.tscn` (`(-9, 0, 20)`) | **Act I-B** (Active) |
| 5 | `obelisk_cragpass` | `whispering_woods` | **Cragpass Obelisk** | Northern arrival plaza inside `Act2_Cragpass.tscn` across NW Arched River Bridge | **Act II** (Stage 3 — enable hotspot when `Act2_Cragpass.tscn` opens) |
| 6 | `obelisk_rotmire` | `rotmire` | **Rotmire Obelisk** | First dry stone ruin terrace inside `Act3_Rotmire.tscn` past entry boardwalk | **Act III** (Stage 4 — enable hotspot when `Act3_Rotmire.tscn` opens) |
| 7 | `obelisk_necropolis` | `obsidian_necropolis` *(map/save canonical; `necropolis` alias if preserved)* | **Necropolis Obelisk** | Entry courtyard of `ObsidianNecropolis.tscn` (`(-9, 0, 24)`) | **Finale** (Active) |

### 2.3 Canonical `ZoneId` / `RegionId` Contract & Dynamic Counters
All 5 systems (`RegionTrigger` in `.tscn`, `WorldMapUI.cs`, `ObeliskUI.cs`, `SaveSystem.cs`, `TestArena.cs`) MUST use the exact canonical identifiers below so map highlighting, music, save metadata, and `quest_obelisks` region counting never diverge:

| Canonical ID | `RegionTrigger.ZoneId` (`ValgardOverworld.tscn` / stage scenes) | `WorldMapUI.cs` (`34-113`) | `ObeliskUI.cs` (`18-24`) & `RunicObelisk.RegionId` | `SaveSystem.cs` (`314-326`) | `TestArena.cs` (`34-45, 220-228`) |
|---|---|---|---|---|---|
| **`"ashgraves"`** | `Region_Ashgraves` (`9265`) | `"ashgraves"` (`37`) | `"ashgraves"` (`21`) | `"ashgraves"` (`317`) | `"ashgraves"` (`38, 223`) |
| **`"deadwood_forest"`** | **Update `Region_DeadwoodRoad` (`9283`)** from `"deadwood_road"` → **`"deadwood_forest"`** | `"deadwood_forest"` (`92`) + link `obelisk_deadwood`, `ScenePath = "res://scenes/world/ValgardOverworld.tscn"`, `IsTravelableRegion = true` | **Add `obelisk_deadwood`** with `RegionId = "deadwood_forest"` | **Update line `318`** (`"deadwood_road"` → **`"deadwood_forest"`**, keep fallback `"deadwood_road"` for legacy saves) | **Update line `223`** (`"deadwood_road"` → **`"deadwood_forest"`**) |
| **`"hub_oakhaven"`** | `Region_Oakhaven` (`9302`) | `"hub_oakhaven"` (`48`) | **Update `ObeliskUI.cs:20` & `RunicObelisk.cs:12` / `obelisk_oakhaven` (`ValgardOverworld.tscn:9607-9612`)** from `"oakhaven"` → **`"hub_oakhaven"`** | `"hub_oakhaven"` (`316`) | `"hub_oakhaven"` (`39, 222`) |
| **`"lost_catacombs"`** | `LostCatacombs.tscn` | `"lost_catacombs"` (`59`) | Unify `ObeliskUI.cs:22` & `LostCatacombs.tscn:3004` (`"catacombs"` → `"lost_catacombs"`, or normalize in `SaveSystem`/`WorldMapUI`) | `"lost_catacombs"` (`322`) | `"lost_catacombs"` (`42, 225`) |
| **`"whispering_woods"`** | `Act2_Cragpass.tscn` (`ZoneId = "whispering_woods"`) | `"whispering_woods"` (`81`) | Add `"whispering_woods"` when Stage 3 ships | Add `"whispering_woods"` → `"The Whispering Woods & Cragpass"` | Add `"whispering_woods"` → `"mus_ashgraves"` (or Act II track) |
| **`"rotmire"`** | `Act3_Rotmire.tscn` (`ZoneId = "rotmire"`) | `"rotmire"` (`103`) | Add `"rotmire"` when Stage 4 ships | `"rotmire"` (`320`) | `"rotmire"` (`223`) |
| **`"obsidian_necropolis"`** | `ObsidianNecropolis.tscn` | `"obsidian_necropolis"` (`70`) | Unify `ObeliskUI.cs:23` & `ObsidianNecropolis.tscn:3161` (`"necropolis"` → `"obsidian_necropolis"`, or normalize) | `"obsidian_necropolis"` (`323`) | `"obsidian_necropolis"` (`43, 226`) |

- **Dynamic UI Counters (`WorldMapUI.cs:671`, `ObeliskUI.cs:228`):**
  - Replace hardcoded `/4` and `/1` with **`ActiveObelisksInCurrentScope`** (`Destinations.Length` / count of travelable hotspots whose `ScenePath` exists via `ResourceLoader.Exists`): **`X/5`** during Reference Zone #1 (`ashgraves`, `deadwood_forest`, `hub_oakhaven`, `lost_catacombs`, `obsidian_necropolis`) → **`X/7`** once `Act2_Cragpass.tscn` and `Act3_Rotmire.tscn` exist.
  - Replace hardcoded `/1` Chalice Shard counter with **`ActiveShardsInCurrentScope`** (`1` in Package A when only Horn is active, `2` with Edrik, `3` with Mother of Rot).

---

## 3. Linear Titan Quest Progression, Gates & Required C# Contracts

### 3.1 Strict Act-by-Act Chain (No Sequence Breaking at Level 1)
Following `LORE_AND_STORY.md` §5 and `USER_DIRECTIVES_2026-12-16.md` §3, progression follows an unmistakable linear spine. **A Level 1 hero can only explore Act I-A (`The Ashgraves → Deadwood Edge → Oakhaven Bastion`)** until Elder Olgerd briefs them on the Great Eclipse and the Chalice Shards.

| Step | Region / Dungeon | Recommended Level | Main Quest(s) | Side Quests & Lore | Reward / Unlock |
|---:|---|---|---|---:|---|
| **1** | **Act I-A: The Ashgraves → Deadwood Road → Oakhaven** *(Reference Zone #1)* | Lv 1–3 | `quest_wake` (*Awakening in Ash* — Olgerd) | `quest_bounty_deadwood` *(Torin, unlocked on `quest_wake` turn-in at `QuestManager.cs:107`)*, `lore_1`, `lore_2`, `ashbloom_1..5` (prepares `quest_ashbloom`), Deadwood ambush clues | Unlocks Oakhaven NPCs (`Olgerd`, `Brann`, `Selena`, `Torin`) + **opens `OakhavenSouthPosternGate`** |
| **2** | **Act I-B: Oakhaven Foothills → The Lost Catacombs** | Lv 3–6 | `quest_shard1` (*First Shard* — Olgerd), `quest_steel` (Brann), `quest_obelisks` (Olgerd, `target = 3` regions) | `lore_3`, `lore_4` (*Mor-Gul's Diaries*), `MiniBoss_OssuaryReaver` | Defeat **Boss Horn** → **Chalice Shard #1** → **opens `CragpassWardGate`** (and `ObsidianPassGate` when `ActiveShards == 1`) |
| **3** | **Act II: Whispering Woods & Cragpass** (`Act2_Cragpass.tscn`) | Lv 6–9 | `quest_edrik` (*Shadow of the Commander* — Olgerd) *(Planned Stage 3 — not yet in `QuestManager.cs`)* | `lore_5` (*Edrik's Letter*), `MiniBoss_CragpassSentinel` | Defeat **Commander Edrik the Tainted** *(Planned Stage 3)* → **Chalice Shard #2** + Olgerd twist reveal → **opens `RotmireSwampGate`** |
| **4** | **Act III: The Rotmire** (`Act3_Rotmire.tscn`) | Lv 9–12 | `quest_mercy` (*Mercy* — Selena) *(Planned Stage 4 — not yet in `QuestManager.cs`)* | `quest_rotmire_relics` (Selena — gate behind Act II/III unlock), `lore_6` (*Healers' Notes*), `MiniBoss_RotmireMatriarch` | Defeat **Mother of Rot** *(Planned Stage 4)* → **Chalice Shard #3** → **opens `ObsidianPassGate`** |
| **5** | **Finale: Obsidian Ridge → The Obsidian Necropolis** (`ObsidianNecropolis.tscn`) | Lv 12–15+ | `quest_final` (*Gate of the Necropolis* — Olgerd, gated behind `ActiveShards`) | `quest_ridge_vanguard` (Torin), `lore_7` (*Mor-Gul's Final Decree*, in `QuestManager.cs:395`), Olgerd Confession | Open **`EmberGate`** with Chalice Shards → defeat **Archmage Mor-Gul** → **Ending** |

*(Scope Scaling Rule from `LORE_AND_STORY.md` §5: `RequiredChaliceShards` on `ObsidianPassGate` and `NecropolisEntrance` equals `ActiveShards` in the current build—`1` when only Horn is active in Package A, `2` with Edrik, `3` with Mother of Rot—so the story never deadlocks during staged rollout. Also note `quest_obelisks` (`QuestManager.cs:193`, `target = 3` regions): because Reference Zone #1 spans 3 canonical regions—`ashgraves`, `deadwood_forest`, `hub_oakhaven`—players can naturally complete `quest_obelisks` by lighting all 3 overworld obelisks or combining with `obelisk_catacombs` in Stage 2.)*

### 3.2 Physical Gate Registry, Anti-Bypass Geometry & Biome Variants
Every gate MUST physically seal its corridor (`>= 2.0 m` overlap between `GateBarrier/BarrierCollision` and flanking walls/cliffs, verified by `CharacterBody3D` squeeze probes), carry a runtime **`NavigationObstacle3D`** (`affect_navigation_mesh = false`, `avoidance_enabled = true`) rather than static navmesh carving so opening the gate does not leave a severed navmesh, and apply biome-appropriate stone/timber overrides instead of raw volcanic `mat_pbr_obsidian.tres`:

| Gate Node | Location & Flanking Anti-Bypass Seal | Paired `ZoneEntrance` / Biome Variant | Unlock Condition (`RequireAllConditions = true` when multi-field) | Locked In-World Feedback (Player Message) |
|---|---|---|---|---|
| **`OakhavenSouthPosternGate`** *(NEW)* | Oakhaven South Gatehouse `(176, 26)` — closes current `15.2 m` `FortWall_5_0..5_1` gap (`ValgardOverworld.tscn:4982-4995`) with overlapping `FortWallStraight` wings AND seals Oakhaven's W/S plateau rim down to the riverbanks so Level 1 cannot skirt around outside. | Oakhaven courtyard → SW Foothills Crossing → `CatacombsEntrance`; **`Bricks008` / `castle_brick_01` masonry override** + Order blue-cyan ward seal. | `RequiredCompletedQuestId = "quest_wake"` (turned in to Elder Olgerd; `AutoOpenWhenUnlocked = true`). | *"Bastion Ward Sealed — Speak with Elder Olgerd inside Oakhaven Keep first (`quest_wake`)."* |
| **`CragpassWardGate`** *(NEW)* | NW Dry Cliff Pass `(14, -74)` (`31.5 m` west of `MainRiverPoints`, with the NW Arched River Bridge inside Stage 3 `Act2_Cragpass.tscn`) — flanking steep cliff walls + Layer-5 cliff colliders seal both pass flanks (`>= 2.0 m` overlap) so players cannot bypass around the gate. | Paired immediately behind barrier with **`ZoneEntrance_Cragpass`** `(14, -90)` → `res://scenes/world/Act2_Cragpass.tscn`; **`mossy_stone_wall` / `Bricks008` override** + Order blue ward seal. | `RequiredBossId = "horn"` (`AutoOpenWhenUnlocked = true`). | *"Cragpass Ward Sealed — Defeat Horn in The Lost Catacombs before crossing north."* |
| **`RotmireSwampGate`** *(NEW)* | Oakhaven SE Stone Bridge `(232, 66)` over Eastern River Branch — riverbank cliffs + Layer-5 colliders seal east/west flanks (`>= 2.0 m` overlap). | Paired immediately behind barrier with **`ZoneEntrance_Rotmire`** `(242, 74)` → `res://scenes/world/Act3_Rotmire.tscn`; **`mossy_stone_wall` override** + teal/ward seal. | `RequiredBossId = "edrik"` *(Stage 3+)* OR `RequiredBossId = "horn"` + `RequiredAcceptedQuestId = "quest_rotmire_relics"` *(Package A; `AutoOpenWhenUnlocked = true`)*. | *"Quarantine Gate Sealed — Claim the northern Shard and consult Elder Olgerd and Alchemist Selena."* |
| **`ObsidianPassGate`** *(Existing)* | Oakhaven NE Obsidian Ridge road `(226, -42)`, flanked by overlapping `ObsidianPassCliff_N/E` (`>= 2.0 m` overlap). | Leads to Obsidian Ridge switchbacks → `NecropolisEntrance`; **volcanic `mat_pbr_obsidian.tres` + orange ember seal**. | `RequiredBossId = "horn"`, `RequiredShards = ActiveShards` (`1..3`), `RequireAllConditions = true`, `AutoOpenWhenUnlocked = true`. | *"Obsidian Ridge Ward — Defeat Horn and bear the required Chalice Shard(s)."* |
| **`NecropolisEntrance`** *(Existing)* | Obsidian Ridge Citadel Forecourt `(344, -158)`. | `ZoneEntrance` → `res://scenes/world/ObsidianNecropolis.tscn`. | `RequiredDefeatedBossId = "horn"`, `RequiredChaliceShards = ActiveShards` (`1..3`), `RequireAllConditions = true`. | *"Entrance Sealed — Claim the required Chalice Shard(s) before entering Mor-Gul's Citadel."* |
| **`EmberGate`** *(Existing)* | Inner Sanctum threshold inside `ObsidianNecropolis.tscn`. | Volcanic obsidian arch + orange ember seal; set **`distance_fade_enabled = true` (`begin = 26, length = 8`)** on `EmberGate.tscn/SealLight`. | `RequiredShards = ActiveShards` (`1..3`). | *"Sealed by the Ember Gate — Present the Chalice Shard(s) to confront Mor-Gul."* |

### 3.3 In-World Signposting & Sightlines (Zero "Where Do I Go?" Moments)
1. **Wooden Road Signs (`RoadSign.tscn`) at Every Fork:** Place readable `RoadSign` props (`halloween/post.gltf` + plank signboard + `mat_pbr_planks_dark.tres`, `< 300 tris`, Layer-5 post collider, `Label3D` with `no_depth_test = false` culled globally at `22 m` by `TestArena.cs:90`) at every intersection pointing toward the next story beat (e.g., `"→ Oakhaven Bastion"`, `"↑ Forgotten Crypts"`, `"← The Ashgraves | → River Bridge"`, `"↑ Cragpass [Act II] | → Oakhaven"`).
2. **Warm vs. Cold Lighting Breadcrumbs:** Main progression roads are lined every `28–38 m` with warm orange `LanternPost` / `BrazierFlame` pools (`distance_fade_enabled = true`, `begin = 26 m, length = 8 m`) contrasting against cool blue-grey mist (`concept_art/01_ingame_target_deadwood_road.jpg`). Side detours stay dimmer or glow with distinct accents (burnt embers for Ashbloom, cyan for Runic Obelisks/Catacombs, teal for Rotmire).
3. **Architecture Frames the Path:** Road-straddling gate arches (`AshgravesLanternArch`, `AbbeyArch`, `FortWallGate`), stone bridgeheads, and watchtower silhouettes establish clear sightlines from one beat to the next.
4. **Quest & NPC Guidance:** `Elder Olgerd` stands directly ahead on the keep steps inside Oakhaven Plaza with a golden **`[!]`** / emerald **`[?]`** marker; `Brann`, `Selena`, and `Captain Torin` stand around the central `RunicFountain` courtyard facing inward.

### 3.4 Required C# Prerequisites for Reference Zone #1 (Implement Before Scene Assembly)
Before instantiating Reference Zone #1's new gates, obelisk, and region triggers, complete these exact C# updates:
1. **`scripts/world/EmberGate.cs`:**
   - Add `[Export] public string RequiredCompletedQuestId { get; set; } = "";`, `[Export] public string RequiredAcceptedQuestId { get; set; } = "";`, and `[Export] public string ClosedInteractPrompt { get; set; } = "Брама Попелу";` (used by `InteractPrompt` at line `25` instead of a hardcoded string).
   - Fix `IsUnlockRequirementMet()` (`lines 70-86`): evaluate `hasShards`, `hasBoss`, `hasCompletedQuest` (`QuestManager.Instance?.IsQuestCompleted`), and `hasAcceptedQuest` (`QuestManager.Instance?.IsQuestAccepted`), enforcing strict `AND` across all active non-empty requirements when `RequireAllConditions == true` (set `RequireAllConditions = true` on `ObsidianPassGate` and multi-condition gates).
   - Support non-shard locked formatting in `ShowLockedBannerWithCooldown()` (`line 213`) and `UpdateLockedLabel()` (`line 224`) when `RequiredShards <= 0` or format strings omit `{0}/{1}` placeholders.
   - Subscribe/unsubscribe to `QuestManager.Instance.QuestsUpdated` (`QuestManager.cs:796`) in `_Ready` / `_ExitTree` (with `IsInstanceValid` safety) so `OakhavenSouthPosternGate` (`AutoOpenWhenUnlocked = true`) opens **immediately** when the player turns in `quest_wake` to Elder Olgerd inside Oakhaven Keep.
2. **`scripts/world/ZoneEntrance.cs`:**
   - Add `[Export] public bool RequireAllConditions { get; set; } = false;` and update `IsUnlocked()` (`lines 68-71`) so when `RequireAllConditions == true` and both `RequiredDefeatedBossId` and `RequiredChaliceShards > 0` are set, it returns `bossDefeated && hasShards` (set `RequireAllConditions = true` on `NecropolisEntrance`).
3. **`scripts/core/GameManager.cs`:**
   - Remove the `< 1` shard cap at `lines 930-933` (`OnItemPickedUp`) and `lines 1019-1022` (`OnBossDefeated`): track granted shard sources idempotently (e.g., `HashSet<string>` of collected shard IDs / shard-granting bosses) so `OwnedChaliceShards` increments cleanly up to `ActiveShards` (`1..3`) without capping at `1` or double-counting.
4. **`scripts/quests/QuestManager.cs`:**
   - Line `107`: Remove `"quest_rotmire_relics"` from `quest_wake.UnlocksQuestIds` until Act II/III unlocks (or gate behind Act III progression).
   - Line `210`: Gate `"quest_final"` unlock behind `OwnedChaliceShards >= ActiveShards` rather than unlocking unconditionally on `quest_shard1` in multi-act builds.
   - Keep `quest_bounty_deadwood` in `quest_wake.UnlocksQuestIds` (`line 107`) matching Act I-A Beat 7, keep `quest_obelisks` at `target = 3` regions (`line 193`), and treat `quest_edrik` / `quest_mercy` as planned Stage 3–4 additions.
5. **`scripts/ui/ObeliskUI.cs`, `scripts/ui/WorldMapUI.cs`, `scripts/core/SaveSystem.cs`, `scripts/world/TestArena.cs`:**
   - Apply the canonical `ZoneId` / `RegionId` contract (`"deadwood_forest"`, `"hub_oakhaven"`), register `obelisk_deadwood` in `ObeliskUI.Destinations` (`ObeliskUI.cs:18-24`) & `WorldMapHotspotEvaluator.DefaultHotspots` (`WorldMapUI.cs:92-101`), and compute dynamic obelisk/shard totals (`WorldMapUI.cs:671`, `ObeliskUI.cs:228`).

---

## 4. World Logic, Lore & Environmental Storytelling Rules

Every placed prop, ruin, and quest item MUST answer: **"Why is this here in Valgard's history?"** (`docs/LORE_AND_STORY.md`).

### 4.1 Hard World-Building Rules (Non-Negotiable)
1. **No Random "Prop Soup":**
   - **Never** place stone arches sideways at dirt intersections or floating in open terrain (fixing defects like `AbbeyArch_West` 55.2 m from the Abbey, misnamed `AwakeArch_North` sitting inside a `7.77 m` SE Cemetery west fence gap with an off-center `2.15 m` arch mesh, and lone `CryptsArch` 17.8 m from the crypts).
   - **Every arch** MUST straddle a road entrance into a walled/fenced enclosure (`AshgravesLanternArch` at the cemetery gate; `AbbeyArch` at the Abbey wall opening) or connect two continuous wall segments.
2. **Coherent Walled / Fenced Compounds:**
   - Cemeteries (`The Ashgraves`) are enclosed compounds (`fence` / `fence_broken` + `RuinedStoneWall` + `fence_pillar` corners), with orderly grave rows, crypts, coffins, and statue shrines inside (`concept_art/03_ashgraves_graveyard.jpg`).
   - Fortresses (`Oakhaven Bastion`) form a complete defensive perimeter with corner towers, straight wall runs, gatehouses, and interior paved courtyard (`concept_art/02_oakhaven_hub.jpg`).
3. **No Agricultural Fields or Empty Stretches:**
   - **Banned:** Wheat/potato/sunflower fields with lone arches or random obelisks (Valgard is an ash-stricken borderland in the Great Eclipse).
   - **No bare terrain stretches:** Along any walkable road, there should never be `> 20 m` of featureless ground without roadside framing (gnarled trees, mossy boulders, roots, fallen logs, bushes, ruins, lanterns, or enemy encounters).
4. **Lore-Grounded Quest & Collectible Placement:**
   - **Every quest pickup (`QuestPickupNode`)** sits inside a story vignette (e.g., `ashbloom_1..5` grow exclusively in **ash-scorched memorial alcoves / burned graveside shrines**; `rotmire_spore_1..3` grow beneath **corrupted teal runestones & giant roots**).
   - **Every `LorePedestal`** sits at an architectural lectern/altar (`lore_1` at the Ashgraves Scribe's Ruined Shrine; `lore_2` beside Oakhaven's `RunicFountain` altar; `lore_3..4` in Catacombs chambers; `lore_5` in Cragpass Tower; `lore_6` in Rotmire Healers' Sanctuary; `lore_7` in Necropolis Gatehouse — noting `lore_7` is already implemented in `QuestManager.cs:395` & `ObsidianNecropolis.tscn:3424`, extending `docs/LORE_AND_STORY.md` §7's `lore_1..lore_6` list).
   - **Every `RunicObelisk`** sits at a strategic Order landmark (road crossroad, bridge plaza, Bastion square, or dungeon vestibule).
5. **Zero Floating or Buried Meshes:**
   - Every placed prop and MultiMesh instance MUST sample `TerrainBuilder.SampleHeight(x, z)` across its footprint minimum and seat flush or slightly embedded (`-0.08 m <= dy <= +0.04 m`; hard failure threshold `|dy| > 0.10 m`). Zero buried ferns/mushrooms/walls (`dy < -0.25 m`).
6. **Zero Walk-Through Solids (Layer 5 Collision + NavMesh Strategy):**
   - Every solid prop (`WeatheredCrypt`, `GothicStatuePlinth`, `RuinedStoneWall`, `fence`, `AshgravesLanternArch`, `OakhavenKeep`, `OakhavenHouse`, `BlacksmithForge`, `MarketStall`, `WeatheredWatchtower`, `WreckedCart`, `RoadSign`, `SwampTreeGnarled`, `MossyBoulderCluster`, `ObsidianSpireRock`, `BrazierFlame`, `LanternPost`, `RunicObelisk`, `LorePedestal`) MUST carry a `StaticBody3D` on **Physics Layer 5 (`"Walls"` = bit `16`)**—NOT Layer 1 `"Ground"`, so `HeroController.CombatRaycastMask = 13u` (`Layers 1|3|4`, `HeroController.cs:47`) never triggers false wall hits—and be included in `TestArena.cs:62`'s **`StaticColliders`** (`nav_bake_source`) bake for the region's `NavigationMesh`.
   - **Dynamic Gates Exception:** Dynamic `EmberGate` barriers MUST NOT be baked permanently closed into the static `NavigationMesh`; instead keep `BarrierCollision` disabled during navmesh bake (or out of `nav_bake_source`) and attach a runtime **`NavigationObstacle3D`** (`avoidance_enabled = true`, toggled with `IsOpened`) so AI/pathing routes cleanly once the gate opens.
7. **Zero Bridge / Ramp Collision Lips:**
   - All bridges (`WoodenStoneBridge14`, `WoodenStoneBridge24`, SW Foothills Crossing) and boardwalks (`RotmireBoardwalk`) MUST rest on flat `BridgeheadSpec` terrain pads (`TerrainBuilder.cs:61-72`), align straight to road tangents, and pass live `CharacterBody3D` traversal across all lateral lanes with `0` snags (`max_dy <= 0.05 m`).

---

## 5. Performance & CC0 Modular Asset Budget (`M_PERF` Guardrails)

### 5.1 Verified Performance Baseline vs. Target (`RTX 2060`, `1600×900`, Forward+)
Commit `607499c` + `b026989` resolved the catastrophic `248.86M`-triangle MultiMesh bottleneck (`1.59–2.16 FPS` → **`113.59–140.61 FPS`** uncapped across all 5 overworld checkpoints; **`173.07–177.03 FPS`** in dungeons). All new and reworked zones MUST enforce these exact guardrails:

| Metric / Setting | Legacy Bottleneck (Banned) | Mandatory Standard (`607499c+`) |
|---|---|---|
| **MultiMesh Tree / Foliage Mesh** | `259,499` tris/tree (`159.4 MB` `.res`) | **`<= 450 tris`** per MultiMesh tree/shrub (`104–402 tris` KayKit/Kenney); `cull_mode = 0` |
| **Repeated Props (`SwampTree`, Boulders, Spires)** | `140,032` tris/tree, `66,122` tris/boulder | **`< 1,500 tris`** per placed prop (`<= 1,000 tris` target; `chest_gold` at `1,568 tris` allowed only as rare unique reward chest) |
| **Focal Hero Landmarks** (`OakhavenKeep`, `gothic_statue`) | Unbounded raw scans | Max **`<= 2` instances/zone**, never in MultiMeshes |
| **Spatial Chunking & Culling** | Map-wide `MultiMesh` with `vis_end = 0` | **`60 × 60 m` grid chunks** centered at cell origin + `visibility_range_end` (`trees: 80 m`, `boulders/spires: 65–70 m`, `bushes/reeds: 50–55 m`, `weeds/ferns: 35–50 m` — `50 m` current in `ValgardOverworld.tscn:9196`), clutter `cast_shadow = 0` |
| **Anti-Aliasing & Shadows (`project.godot` & `DirectionalLight3D`)** | `msaa_3d = 2`, `soft_shadow_filter_quality = 3`, 4 splits @ `85 m` | `msaa_3d = 0`, `screen_space_aa = 1` (FXAA), `soft_shadow_filter_quality = 1` (`project.godot`); `directional_shadow_mode = 1` (2 splits), `directional_shadow_max_distance = 52.0` (`ValgardOverworld.tscn:4408,4410`) |
| **Post-FX & Lights** | Overworld `ssao_enabled = true` | Overworld `ssao_enabled = false`, `glow_enabled = true`, `tonemap_mode = 4` (AgX); `OmniLight3D` `distance_fade_enabled = true` (`begin = 26 m, length = 8 m`, `shadow_enabled = false`) |
| **Terrain Shader (`terrain_overworld.gdshader`)** | Unconditional multi-layer triplanar fetches | Dynamic `> 0.005` splat layer & slope early-out branches preserved |
| **Enemy Hibernation (`TestArena.cs`, `DummyEnemy.cs`)** | 120 active AI/skinning ticks map-wide | Non-boss enemies hibernate **`> 45 m`** (`wake <= 42 m`, `hide > 55 m`, wake on damage/burn/stun/stagger); **bosses exempt** |
| **Target Frame Rate (RTX 2060)** | `1.59–6.69 FPS` (`150–628 ms`) | **`>= 60 FPS` VSync / `>= 100 FPS` uncapped**, `<= 1,100` draw calls, `<= 1.8M` primitives |

### 5.2 Approved CC0 Modular Asset Kits, Dark-Fantasy Foliage Recipe & Pre-Rework Scan Cleanup
Per `docs/ASSET_CREDITS.md`, pair **clean, lightweight CC0 modular meshes** (`16–1,568 tris`) with **1K PBR textures** (`ambientCG` + `Poly Haven`) so silhouettes stay crisp and materials reach *Titan Quest* / *Grim Dawn* quality at `< 1%` of scanned-mesh cost:

- **Trees, Nature & Dark-Fantasy Foliage Recipe (`Kenney Nature Kit` + `KayKit Halloween` + `Asset Quest Mushrooms`):**
  - **Approved:** `tree_dead_large/medium/small` (`184–256 tris`), `tree_detailed_dark` (`402`), `rock_largeA/B` (`80–85`), `rock_tallA` (`136`), `log` (`200`), `stump_old` (`120`), `plant_bushDetailed` (`104`), `grass_large` (`224`), `cliff_*` (`12–53`), `moss_01/parts/*.res` (`204 tris` across 12 parts, `6–24 tris/part`), `assets/models/environment/mushrooms/Meshes/` (`free_mushroom_pack_assetquest`, `182–666 tris`; `182–412 tris` excluding `Group_2`).
  - **Visual Gap Fix (`perf_deadwood.png` vs `concept_art/01_ingame_target_deadwood_road.jpg`):** Post-`607499c` screenshots (`perf_deadwood.png`) show `tree_oak_dark` (`196 tris`) and `tree_tall_dark` (`72 tris`) reading as blocky geometric icosahedron blobs on bare grass. **Do NOT use bare `tree_oak_dark` / `tree_tall_dark` spheres along visible roadsides** (restrict them at most to far background canopy edges, or omit entirely). Instead, build Deadwood & Ashgraves road edges from clustered **`tree_detailed_dark` (`402 tris`)** + **`tree_dead_large/medium/small` (`184–256 tris`)** + **`SwampTreeGnarled` (`1,044 tris` hero roadside trees with `log` roots & `Artists_Conk_Group_1` shelf fungi)** + dense ground-hugging **`plant_bushDetailed` (`104 tris`)**, **`grass_large` (`224 tris`)**, and **`moss_01/parts`** tinted in muted olive/charcoal tones (`roughness 0.88–0.94`) against cool blue-grey mist and warm-amber lantern pools.
  - **BANNED:** `tree_pineTallA_detailed`, `tree_pineRoundA` (stacked low-poly green triangle cones per user feedback), and raw un-decimated `Poly Haven` scans (`dead_tree_trunk_02` `83,128 tris`, `single_root`, `boulder_01` `66,122 tris`, `rock_moss_set_01/02`, `modular_wooden_pier`, `wooden_barrels_01`, `wine_barrel_01` `10,820 tris`, `wooden_crate_02` `5,176 tris`, `stone_fire_pit` `3,887 tris`, `wooden_axe_02` `2,218 tris`).
- **Pre-Rework Poly Haven Scan & Legacy MultiMesh Cleanup Targets (Strip/Replace During Reference Zone #1):**
  - `rock_moss_set_02_rock08.res` (`8,000 tris`): currently embedded in `WeatheredCrypt.tscn:11,71`, `RuinedStoneWall.tscn:4,35,39`, `GothicStatuePlinth.tscn:7,50`, `OakhavenKeep.tscn:18,249`, `RotmireRunestone.tscn:7`, and `ValgardOverworld.tscn:577` → replace with `nature/rock_largeA/B` (`80–85 tris`) or `castle/rocks-large.glb` with `mat_pbr_mossy_rock.tres`.
  - `wooden_barrels_01_barrel01.res` (`11,184 tris`) & `wooden_barrels_01_piece01.res` (`4,160 tris`): currently embedded in `WreckedCart.tscn:5-6,82,86`, `WeatheredWatchtower.tscn:7,43`, `OakhavenKeep.tscn:15,239`, `OakhavenHouse.tscn:12,177`, `MarketStall.tscn:7,96`, `BlacksmithForge.tscn:15,115` — plus 26 direct scene placements & prop embeddings of `wine_barrel_01_1k.gltf` (`10,820 tris`: `ValgardOverworld.tscn:112` — 15x; `LostCatacombs.tscn:61` — 1x), `stone_fire_pit_1k.gltf` (`3,887 tris`: `ValgardOverworld.tscn:115` — 6x), `wooden_crate_02_1k.gltf` (`5,176 tris`: `ValgardOverworld.tscn:570` — 3x, plus `WreckedCart.tscn:7`, `WeatheredWatchtower.tscn:6`, `OakhavenKeep.tscn:16`, `OakhavenHouse.tscn:13`, `MarketStall.tscn:8`, `BlacksmithForge.tscn:16`), and `wooden_axe_02_1k.gltf` (`2,218 tris`: `ValgardOverworld.tscn:572` — 1x, plus `WreckedCart.tscn:8`) → replace with lightweight CC0/decimated `< 600 tris` barrels, crates, fire rings, and tools (`< 1,000 tris` per prop).
  - `dead_tree_trunk_02_1k.gltf` (`83,128 tris`): placed at `FallenLog_Ash_Ford` (`ValgardOverworld.tscn:12131-12134`) + `FallenLog_DW1..3`, `FallenLog_Rot1..2`, `FallenLog_Ash1` (`ValgardOverworld.tscn:569, 5329-5357`, 7 total instances) → replace with `nature/log.glb` (`200 tris`) + `mat_pbr_planks_dark.tres` (or author `mat_pbr_bark.tres` from `Bark013`/`bark_brown_02`) / `moss_01`.
  - **4 legacy `cull_mode = 2` MultiMeshes in `ValgardOverworld.tscn`:** `MM_Bushes` (`1,978 tris`), `MM_RiverReeds` (`1,664 tris`), `MM_GlobalFerns` (`816 tris`), `MM_GlobalBushes_Dense` (`816 tris`), plus `MM_RoadsideWeedsMoss` (`24 tris`, `cull_mode = 2`) → replace with `cull_mode = 0` lightweight meshes (`<= 250 tris`).
  - **`modular_fort_01` Verified Triangle Budgets:** Headless Godot check measured `modular_fort_01_wall_thin_gate_01.res` at **`1,368 tris`** (within `< 1,500`, used in `EmberGate.tscn:4`, `AshgravesLanternArch.tscn:3`, and `FortWallGate.tscn:3`), `modular_fort_01_tower_round.res` at **`4,772 tris`** (`FortTowerRound.tscn`, `WeatheredWatchtower.tscn`), and `modular_fort_01_wall_thick_straight_02.res` at **`5,996 tris`**. Decimate `tower_round` & `wall_thick_straight_02` `< 1,500 tris` (or use `castle/wall*.glb` `16–500 tris` + `castle/tower-square-*.glb` `28–148 tris` with `Bricks008`/`castle_brick_01` PBR for repeated Oakhaven walls and reserve `tower_round` solely for hero gatehouse/watchtower focal points `<= 2` per zone).
- **Cemetery, Ruins & Road Signposting (`KayKit Halloween Bits` + `Kenney Graveyard Kit` + New Prefab):**
  - `arch_gate` (`868`), `arch` (`436`), `crypt` (`952`), `crypt-large/small` (`626/414`), `fence` / `fence_broken` / `fence_gate` / `fence_pillar` (`94–620`), `iron-fence*` (`256–376`), `gravestone*` (`92–271`), `grave_A/B` (`190–323`), `coffin` (`316`), `altar-stone` (`166`), `pillar-obelisk` (`76`), `post_lantern` (`568`), `shrine` (`94`).
  - **NEW `res://scenes/world/props/RoadSign.tscn` (`< 300 tris`):** `halloween/post.gltf` + plank signboard (`BoxMesh` / `Planks023A` + `mat_pbr_planks_dark.tres`) + Layer-5 (`16`) `StaticBody3D` post collider + `Label3D` (`no_depth_test = false`, culled at `22 m` by `TestArena.cs:90`).
- **Bastion, Town & Dungeons (`Kenney Castle Kit` + `Kenney Fantasy Town Kit` + `KayKit Dungeon Remastered`):**
  - `wall*` / `gate` / `metal-gate` / `tower-square-*` / `bridge-straight` / `stairs-stone` (`16–500 tris`: `wall-stud` `16`, `wall` `178`, `wall-doorway` `500`); `cart` (`608`), `fountain-round` (`1,002`), `stall*` (`106–322`), `roof-*` (`72`), `wall-wood*` (`32–172`); `wall_arched` (`724`), `pillar_decorated` (`761`), `torch_lit/mounted` (`270–278`), `chest_gold` (`1,568` — rare unique chest exception), `banner_red` (`97`).
- **Approved 1K PBR Texture Library (30 CC0 sets in `assets/textures/environment/`):**
  - Ground/Roads: `PavingStones141`, `PavingStones139`, `cobblestone_floor_001`, `monastery_stone_floor`, `Ground024`, `Ground037`, `Ground068`, `brown_mud_leaves_01`, `burned_ground_01`, `Moss002`, `ScatteredLeaves009`.
  - Architecture/Props: `Bricks008`, `castle_brick_01`, `castle_brick_broken_06`, `mossy_stone_wall`, `plastered_stone_wall`, `beam_wall_01`, `roof_slates_02`, `grey_roof_tiles_02`, `thatch_roof_angled`, `Planks023A`, `WoodSiding005`, `medieval_wood`, `Bark013`, `bark_brown_02`, `Rock035/059/064`, `Metal053C`, `Fabric061`.

---

## 6. Reference Zone #1 Blueprint: `The Ashgraves → Deadwood Road → Oakhaven Approach`

**Purpose:** Build, visually polish, playtest, and lock down this **one complete Act I-A regional zone** inside `ValgardOverworld.tscn` to full *Titan Quest* / *Grim Dawn* quality first before replicating the recipe to Stages 2–5.

### 6.1 Zone Bounds, Mood, Polyline Blueprint & Travel Budget
- **Scene & Terrain Bounds (`TerrainBuilder.cs`):** `ValgardOverworld.tscn` expanded to **`~780 × 500 m` nominal** (`780 × 501 m` exact grid: `HalfWidth = 390`, `HalfDepth = 250.5f`, `GridStep = 1.5f`, `QuadsX = 520`, `QuadsZ = 334`; playable polyline bounds `X ∈ [-390, +390]`, `Z ∈ [-250, +250]`).
- **Route Length:** **`615.7 m` main spine** (Awakening → Oakhaven Fountain) + **`184.7 m` NW Forgotten Crypts loop** + **`166.5 m` Deadwood Stalker Glade round-trip** + **`~100 m` Cragpass Fork & Oakhaven courtyard exploration** = **`~1,045–1,085 m` total Reference Zone #1 traversal**.
- **Travel Time:** `~3.5 min` unobstructed run (`5.0 m/s`), **`25–35 min`** natural first playthrough (`45–60 min` clearing all crypts, bounties, and lore).
- **Waterway & Road Polyline Waypoints `(X, Z)` (`TerrainBuilder.cs` Blueprint):**
  - **Ashgraves Creek (`CreekPoints`):** `(-116, 42) → (-100, 106) → (-84, 178) → (-72, 250)` (crossed by `WoodenStoneBridge14` at `(-100, 106)`).
  - **Main River West Branch (`MainRiverPoints`):** `(-18, -250) → (6, -160) → (38, -96) → (72, -32) → (102, 34) → (138, 78) → (212, 108) → (310, 250)` (crossed by `WoodenStoneBridge24` at `(102, 34)` with **`obelisk_deadwood` on the west bank at `(82, 34)`**, then curving SE along Oakhaven's southern flank).
  - **Eastern River Branch (`EastRiverPoints`):** `(385, -18) → (310, 18) → (262, 42) → (228, 62) → (212, 108)` (flows from far-east gorge SW under **Oakhaven SE Stone Bridge** `(228, 62)` to merge with Main River at `(212, 108)`).
  - **Main Spine Road (`Beat 1 → 10`):** `(-340, 170) → (-300, 152) → (-260, 130) → (-226, 148) → (-190, 160) → (-172, 132) → (-156, 96) → (-128, 102) → (-100, 106) → (-64, 88) → (-26, 70) → (4, 52) → (32, 32) → (56, 44) → (82, 34) → (102, 34) → (122, 34) → (144, 18) → (158, 10) → (185, -4)` (**`615.7 m`**).
  - **Beat 4 NW Forgotten Crypts Loop:** `(-260, 130) → (-276, 94) → (-248, 60) → (-202, 66) → (-156, 96)` (**`184.7 m`**).
  - **Beat 7 Deadwood Stalker Glade Spur:** `(-26, 70) → (-42, 34) → (-60, -6)` (**`83.3 m` one-way / `166.5 m` round-trip**).
  - **Beat 8 Cragpass Gate Spur:** `(32, 32) → (22, -22) → (14, -74) [CragpassWardGate] → (14, -90) [ZoneEntrance_Cragpass]` (**`123.5 m` one-way**).
  - **Stage 2 / 4 / 5 Gated Outbound Corridors (inside `ValgardOverworld.tscn`):**
    - *Stage 2 Foothills:* `(176, 26) [OakhavenSouthPosternGate] → (170, 50) → (148, 72) → (132, 82) [SW Crossing] → (96, 108) → (54, 134) → (72, 174) [CatacombsEntrance]` (`212.4 m`).
    - *Stage 4 SE Bridge Stub:* `(198, 12) → (228, 62) [SE Stone Bridge] → (232, 66) [RotmireSwampGate] → (242, 74) [ZoneEntrance_Rotmire]` (`76.7 m`).
    - *Stage 5 NE Ridge:* `(204, -22) → (226, -42) [ObsidianPassGate] → (254, -64) → (284, -92) → (314, -122) → (344, -158) [NecropolisEntrance]` (`195.7 m` base + Stage 5 ridge camp/switchbacks).
- **Visual Direction:**
  - *West Half (`The Ashgraves`)*: Matches `concept_art/03_ashgraves_graveyard.jpg` — damp grey-brown `Ground068` + `Ground024` dirt paths, cool blue-grey mist (`fog_density ~0.0075`), gnarled dead trees, continuous iron-spiked fences, road-straddling stone lantern arches, broken-roof crypts, warm amber lantern pools.
  - *Center (`Deadwood Edge`)*: Matches `concept_art/01_ingame_target_deadwood_road.jpg` — rutted `cobblestone_floor_001` / `brown_mud_leaves_01` + `Moss002` road, mossy boulders, gnarled `SwampTreeGnarled` roots & shelf mushrooms (`tree_detailed_dark` + `tree_dead_*`, NO bare icosahedron `tree_oak_dark` spheres), wooden lantern posts casting crisp warm orange pools against cool forest mist, strong hero silhouette contrast.
  - *East End (`Oakhaven Bastion`)*: Matches `concept_art/02_oakhaven_hub.jpg` — ascending `PavingStones141` cobble plaza, crenellated `Bricks008` walls & corner towers, half-timbered `OakhavenHouse` / `OakhavenKeep` with `roof_slates_02` and lit amber windows, `BlacksmithForge`, `MarketStall`s with crimson banners, central cyan `RunicFountain`.

### 6.2 Beat-by-Beat Spatial Progression (West → East, Exact Distances Reconciled)

```
[1. Awakening Barrow] --(90m)--> [2. First Obelisk & Fork] --(76m)--> [3. Fenced Cemetery Compound]
   (-340, 170)                       (-260, 130)                           (-190, 160)
                                          |                                     |
                                   (83m NW path)                         (73m N-NW road)
                                          v                                     v
                           [4. NW Forgotten Crypts] --(101m)--> [5. Ruined Abbey Courtyard]
                                 (-248, 60)                           (-156, 96)
                                                                          |
                                                                     (57m East)
                                                                          v
[10. Oakhaven Bastion] <--(114m)-- [9. obelisk_deadwood + Main Bridge] <--(55m)-- [8. Watchtower] <--(69m)-- [7. Deadwood Ambush] <--(82m)-- [6. Creek Bridge]
     (185, -4)                     (82, 34) West Bank / (102, 34)              (32, 32)                     (-26, 70)                    (-100, 106)
     |      \                                                                       |                              |
(South Postern:  (SE Bridge + RotmireSwampGate:                        (108m N: CragpassWardGate       (83m N spur: Stalker Glade
 quest_wake)      Act II/III -> ZoneEntrance_Rotmire)                   -> ZoneEntrance_Cragpass)         (-60, -6) round-trip 167m)
```

| Beat | Zone / `RegionTrigger` | Target `(X, Z)` & Dist. From Start | Spatial Layout & Architecture (All Grounded + Layer-5 Solid) | Enemies, Quests, Lore & Signposting |
|---:|---|---:|---|---|
| **1** | **Awakening Barrow** (`Region_Ashgraves`) | **`(-340, 170)`** (`0 m`, `HeroSpawn`) | Sunken circular stone ring (`RuinedStoneWall` + `grave_A` open hero grave) framed by 2 `LanternPost`s and `tree_dead_*`; clear eastward sightline down the road. | Intro VO / `quest_wake` auto-active; 2 slow `SkeletonWarrior` risers (`1–2/5` kills); **`RoadSign_1`**: `"→ Oakhaven Bastion (East)"`. |
| **2** | **Ashgraves Crossroads & Scribe Shrine** (`Region_Ashgraves`) | **`(-260, 130)`** (`89.6 m`) | Paved cobble fork with **`obelisk_ashgraves`** at center `(-260, 130)`; west/south off the fork sits a **Ruined Scribe Alcove** (`(-276, 138)`, `RuinedStoneWall` + brazier + **`LorePedestal_1`**) and a **Burned Ashbloom Alcove** (`(-254, 146)`, `burned_ground_01` + `stump_old` + **`ashbloom_1`**). | Activate `obelisk_ashgraves` (tutorial respawn/save); collect `lore_1` (*Last Chronicle Entry*); spot `ashbloom_1` story hook; **`RoadSign_2`**: `"↑ Forgotten Crypts | → Ashgraves Cemetery & Abbey"`. |
| **3** | **Fenced Cemetery Compound** (`Region_Ashgraves`) | **`(-190, 160)`** (`166.0 m`, `+76.4 m`) | Coherent enclosed graveyard (`concept_art/03_ashgraves_graveyard.jpg`): continuous `fence` / `fence_broken` + `fence_pillar` perimeter on **both sides of the road**; **`AshgravesLanternArch`** centered squarely across west road entrance `(-214, 154)` and north exit `(-172, 132)`; interior holds orderly rows of `gravestone-*`, `coffin`s, central `GothicStatuePlinth` shrine, `WeatheredCrypt`, and outer burned corner **`ashbloom_2`**. | Pack of `SkeletonWarrior`s + `SkeletonArcher` + `Ghoul` (`quest_wake` 5/5 reached here!); **`MiniBoss_GraveDigger`** guards the central crypt; **`CacheDrop_Cemetery`** (`WorldItem.tscn` or rare `chest_gold`) inside side mausoleum alcove. |
| **4** | **NW Forgotten Crypts** *(Optional Loop)* (`Region_Ashgraves`) | **`(-248, 60)`** (`184.7 m` total loop) | Winding hillside path north from Crossroads behind stone cliffs; **`CryptsArch` placed squarely across the crypt forecourt threshold** `(-236, 70)`, 2 `WeatheredCrypt`s, sarcophagi, lantern posts, **`ashbloom_4`**. | Elite **`SkeletonGuardian`** + `Ghoul` ambush; **`CacheDrop_AshgravesCrypts`** (`WorldItem.tscn` / rare `chest_gold`) rewarding exploration; loops cleanly via `(-202, 66)` to Beat 5 Abbey. |
| **5** | **Ruined Abbey Courtyard** (`Region_Ashgraves`) | **`(-156, 96)`** (`238.7 m`, `+72.7 m` from Beat 3) | Stone chapel ruins (`RuinedStoneWall` perimeter + broken nave walls + `altar-stone` + candle clusters); **`AbbeyArch` straddles the courtyard gate wall** `(-164, 112)`; burned cloister alcove holds **`ashbloom_3`**, outer wall alcove holds **`ashbloom_5`**. | **`MiniBoss_AbbeyWarden`** + `SkeletonArcher`s guarding the altar; **`RoadSign_3`** at east exit `(-138, 100)`: `"→ Deadwood Forest & Oakhaven Bastion"`. |
| **6** | **Creek Stone Bridge** (`Ashgraves → Deadwood`) | **`(-100, 106)`** (`295.6 m`, `+56.9 m`) | Straight aligned `WoodenStoneBridge14` over the Ashgraves Creek (`BridgeheadSpec` flat terrain pads on both banks, twin `LanternPost`s, zero height lip). Crossing triggers `Region_DeadwoodRoad` (`ZoneId = "deadwood_forest"`, `"DEADWOOD EDGE"`). | Natural biome transition from pale grey ash dirt to damp mossy `brown_mud_leaves_01` + `Moss002` + gnarled Deadwood canopy (`tree_detailed_dark` + `SwampTreeGnarled`, `concept_art/01_ingame_target_deadwood_road.jpg`). |
| **7** | **Deadwood Merchant Ambush & Stalker Glade** (`Region_DeadwoodRoad`, `"deadwood_forest"`) | **`(-26, 70)`** (`377.8 m`, `+82.2 m`; Glade **`(-60, -6)`** `+83.3 m` spur) | Road bend widens into a cobbled clearing: overturned **`WreckedCart`**, lightweight CC0 crates/barrels/camp ring (`< 1,000 tris`), lantern post, and **`CacheDrop_DeadwoodAmbush`** (`WorldItem.tscn`). Faint bloodied wagon track branches north to **Deadwood Stalker Glade** `(-60, -6)` (gnarled root hollow, ruined shrine, **`CacheDrop_DeadwoodGlade`**). | Road ambush pack (`Ghoul`s + `UndeadWarrior`s + `SkeletonArcher`s — existing actors in `scenes/actors/`; *`AshWolf`/`Husk` deferred to Stage 3+ if new models added*); **`MiniBoss_DeadwoodStalker`** + `Ghoul` pack in northern glade (`quest_bounty_deadwood` target from Torin); **`RoadSign_4`**: `"↑ Hunter's Trail | → Watchtower & Oakhaven"`. |
| **8** | **Roadside Watchtower & Cragpass Fork** (`"deadwood_forest"`) | **`(32, 32)`** (`447.2 m`, `+69.4 m`; Gate **`(14, -74)`**) | Elevated `WeatheredWatchtower` overlooking the river bend (`Bricks008` stone tower + timber platform + brazier + supply crates + stone parapet). North road leads down to **`CragpassWardGate`** `(14, -74)` sealing the dry cliff pass (`31.5 m` west of `MainRiverPoints`) + **`ZoneEntrance_Cragpass`** `(14, -90)` leading into Stage 3 `Act2_Cragpass.tscn` (which features the NW Arched River Bridge across the river). | Watchtower undead patrol (`SkeletonArcher`s + `SkeletonWarrior`s + `EliteSkeleton`); **`RoadSign_5`**: `"↑ Whispering Woods & Cragpass [Sealed: Horn] | → Oakhaven Bridge"`. |
| **9** | **West-Bank Obelisk & Main River Stone Bridge** (`"deadwood_forest"` → `"hub_oakhaven"`) | **`(82, 34)`** obelisk (`501.9 m`, `+54.7 m`); Bridge **`(102, 34)`** (`521.9 m`) | Directly on the **west bank plaza (`(82, 34)`, NW of the bridgehead — matching `Game_map.jpg` 1:1!)** stands **`obelisk_deadwood`** (*Deadwood Bridge Obelisk*), framed by `LanternPost`s and `RuinedStoneWall` piers. Eastward, straight `WoodenStoneBridge24` `(102, 34)` spans the Main River (`BridgeheadSpec` pads, `0` collision lips). | Activate `obelisk_deadwood` (`WorldMapUI` & `ObeliskUI` fast-travel pin!); dramatic eastward sightline up the cobbled switchback toward Oakhaven Bastion's twin gate towers and warm brazier glow. |
| **10** | **Oakhaven Bastion Approach & Hub Courtyard** (`Region_Oakhaven`, `"hub_oakhaven"`) | **Gate `(158, 10)`** (`585.2 m`); **Fountain `(185, -4)`** (`615.6 m`) | Ascending `PavingStones141` cobbled switchback flanked by Order banners and braziers → **`FortWallGate` SW main gate** `(158, 10)` → full walled courtyard (`concept_art/02_oakhaven_hub.jpg`): central `RunicFountain` `(185, -4)` + **`obelisk_oakhaven`** `(174, -10)` + **`LorePedestal_2`** `(194, 4)` (`lore_2`), **`ElderOlgerd`** on Keep steps `(185, -24)` (`OakhavenKeep` `(185, -30)`), **`BlacksmithBrann`** at `BlacksmithForge` `(164, -16)`, **`AlchemistSelena`** at `MarketStall` `(206, 6)`, **`CaptainTorin`** `(168, 12)`, **`StashChest`** `(178, -22)`, **`OakhavenSouthPosternGate`** `(176, 26)` (sealed until `quest_wake` turn-in), and **Oakhaven SE Stone Bridge** `(228, 62)` with **`RotmireSwampGate`** `(232, 66)`. | Turn in `quest_wake` to **Elder Olgerd** (`60g, 120 XP`) → unlocks Act I quests (`quest_shard1`, `quest_steel`, `quest_ashbloom`, `quest_obelisks`, `quest_bounty_deadwood`) and **immediately auto-opens `OakhavenSouthPosternGate`** (via `QuestManager.QuestsUpdated`) to begin Stage 2 (`SW Foothills Crossing` → `CatacombsEntrance` → `LostCatacombs.tscn`). |

### 6.3 Reference Zone #1 Acceptance & Verification Checklist
Before replicating this design to Stages 2–5, a verification agent MUST walk Reference Zone #1 **as the hero with the live gameplay camera** and pass every item below:

1. **Gameplay-Camera Walk-Through & Screenshot Parity:**
   - Walk `HeroController` from `HeroSpawn` (`(-340, 170)`) continuously on foot through Beats 2–10 into Oakhaven Plaza.
   - Capture `1600×900` screenshots (windowed, `--audio-driver Dummy`) at Beats 1, 3 (Cemetery Gate), 5 (Ruined Abbey), 6 (Creek Bridge), 7 (Deadwood Ambush), 8 (Watchtower), 9 (West-Bank `obelisk_deadwood` + Main River Bridge), and 10 (Oakhaven Plaza), and inspect every screenshot against `concept_art/01..03*.jpg`.
2. **Real GPU Performance (`RTX 2060`, `DISPLAY=:0`, `1600×900`):**
   - Measure FPS (`--audio-driver Dummy --windowed --disable-vsync --print-fps`) at Awakening, Cemetery, Deadwood Road, River Bridge, and Oakhaven Plaza: **must sustain `>= 60 FPS` VSync / `>= 100 FPS` uncapped**, `<= 1,100` draw calls, `0` un-culled MultiMeshes, `0` banned Poly Haven scans.
3. **Zero Floating / Sunken Props:**
   - Automated height-footprint audit across 100% of placed props and MultiMesh instances: **`0` props with `|dy| > 0.10 m`** relative to `TerrainBuilder.SampleHeight`.
4. **Zero Walk-Through Solids & Zero Click/Raycast Occlusion:**
   - Every solid prop/wall/arch/fence/crypt/boulder/tree/cart/road-sign has a Layer-5 (`16`) `StaticBody3D` collider baked via `StaticColliders` (`nav_bake_source`) into `NavigationMesh` (dynamic `EmberGate` barriers use runtime `NavigationObstacle3D`); `CharacterBody3D` probe confirms solid walls block movement and `HeroController.CombatRaycastMask = 13u` (`Layers 1|3|4`, excluding Layer 5 `"Walls"`) records `0` unwanted wall hits.
5. **Bridge & Ramp Smoothness (`CharacterBody3D`):**
   - Multi-lane `CharacterBody3D` walk test across `Creek Stone Bridge`, `Main River Stone Bridge`, and `Oakhaven Approach`: **`0` collisions/snags, `max_dy <= 0.05 m`**.
6. **Obelisk, Map & Gate Linearity:**
   - `obelisk_ashgraves`, `obelisk_deadwood` (west river bank `(82, 34)`), and `obelisk_oakhaven` (`"hub_oakhaven"`) activate in-world, save state, and map 1:1 to `WorldMapUI` hotspots (`Game_map.jpg`) and `ObeliskUI` (`X/5` active scope counter).
   - At Level 1 (before turning in `quest_wake`), `OakhavenSouthPosternGate` (plus Oakhaven plateau flanks), `CragpassWardGate`, `RotmireSwampGate`, and `ObsidianPassGate` physically block passage with clear in-world messages; turning in `quest_wake` auto-opens `OakhavenSouthPosternGate` immediately via `QuestManager.QuestsUpdated`.

---

## 7. Replication Roadmap (After Reference Zone #1 Passes Gate)

1. **Stage 2 (`Oakhaven Foothills` in `ValgardOverworld.tscn` + `res://scenes/world/LostCatacombs.tscn`)**: Rework the southern foothills between `OakhavenSouthPosternGate` `(176, 26)` → SW Foothills Crossing `(132, 82)` → `CatacombsEntrance` `(72, 174)` using Reference Zone #1 density/prop budgets (~600 m w/ Standing Stones wayshrine + Foothill Crypt), polish `LostCatacombs.tscn` (~350 m 3-wing layout + `BossHorn`), verify `obelisk_catacombs` and Shard #1 unlock of `CragpassWardGate`.
2. **Stage 3 (`res://scenes/world/Act2_Cragpass.tscn`)**: Build dedicated Act II regional scene (~1,000 m, `ZoneId = "whispering_woods"`) entered via `ZoneEntrance_Cragpass` `(14, -90)` behind `CragpassWardGate`: NW Arched River Bridge, coastal whispering forest, `obelisk_cragpass`, `lore_5`, `Cragpass Tower`, and `BossEdrik` + `quest_edrik` (Chalice Shard #2 + Olgerd twist reveal).
3. **Stage 4 (`res://scenes/world/Act3_Rotmire.tscn`)**: Build dedicated Act III regional scene (~800 m, `ZoneId = "rotmire"`) entered via `ZoneEntrance_Rotmire` `(242, 74)` past Oakhaven's SE Stone Bridge & `RotmireSwampGate`, matching `concept_art/04_swamp_rotmire_bridges.jpg`: `obelisk_rotmire`, straight plank boardwalks with stone steps & ruined arches, `rotmire_spore_1..3`, `lore_6`, and `BossMotherOfRot` + `quest_mercy` (Chalice Shard #3).
4. **Stage 5 (`Obsidian Ridge` in `ValgardOverworld.tscn` + `res://scenes/world/ObsidianNecropolis.tscn`)**: Rework the volcanic NE ascent (`(226, -42)` `ObsidianPassGate` → `(344, -158)` `NecropolisEntrance`, ~700 m w/ `quest_ridge_vanguard` vanguard camp & switchbacks) and polish `ObsidianNecropolis.tscn` (`obelisk_necropolis`, `lore_7` matching `QuestManager.cs:395`, inner `EmberGate`, Olgerd confession, `BossMorGul`, canonical Ending).
5. **Final `WorldMapUI` & UI Cohesion Pass**: Enable all 7 `WorldMapUI` hotspots & `ObeliskUI` destinations (`7/7`, `Chalice Shards: X/ActiveShards`), unify dark-fantasy HUD/UI typography, and run final clean-`main` end-to-end verification.
