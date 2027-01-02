# Gravebound — Whole-World Macro-Design & Technical Blueprint

> **Status:** Authoritative World Architecture & Macro-Level Design Blueprint (`feat/m5-seamless-world`)  
> **Consolidated From:** 4-Agent Map Design Council (`o20_council_1_lead_designer`, `o20_council_2_cartographer`, `o20_council_3_trails_poi`, `o20_council_4_critic_playtester`) + `docs/ARPG_LEVEL_DESIGN_NOTES.md`  
> **Ground Truth:** `assets/ui/Game_map.jpg` • `docs/LORE_AND_STORY.md` • `docs/GAME_DESIGN_DOCUMENT.md` • `docs/ASSET_CREDITS.md` • `.agents/teamwork/STORY_BIBLE_ACT1.md` • `.agents/teamwork/PROLOGUE_FEEDBACK_2026-12-30.md` • `.agents/teamwork/concept_art/01..04*.jpg`  
> **Target Bar:** *Titan Quest* / *Grim Dawn* scale, pacing, environmental logic, and visual cohesion; `50–80 min` per region (`Act I >= 2–2.5 hours`); zero invisible walls, zero orphaned POIs, zero empty plateau voids; **`>= 60 FPS`** VSync (`>= 100 FPS` uncapped) at `1920×1080` on RTX 2060.

---

## Executive Summary (Quick Skim)

1. **`1,080 × 720 m` (2.0× Area) Chunked Overworld + Connected Regional Stages:** Expand `res://scenes/world/ValgardOverworld.tscn` (`TerrainBuilder.cs`, `SaveSerializationHelper.DefaultStartZonePath`) from `780 × 501 m` (`0.391 km²`) to **`1,080 × 720 m` (`0.778 km²`, `2.0×` surface area)** using **`24` frustum-culled `180×180 m` terrain mesh tiles** and **`6` chunked `360×360 m` `NavigationRegion3D`s** (`filter_baking_aabb` + `border_size = 4.0 m`), linked via automatic walk-through `ZoneEntrance` passages to dedicated regional stages (**`HighlandBarrow.tscn`**, 3-wing **`LostCatacombs.tscn`**, **`Act2_Cragpass.tscn`**, **`Act3_Rotmire.tscn`**, **`ObsidianNecropolis.tscn`**). Act I scales to **`~4,100–4,450 m`** of encounter-dense loops (`~2.5–3.5 hours`, hitting `50–80 min` per region) and **`~8,600 m`** across the full campaign (`~6.0–7.5+ hours`).
2. **Activate the Dead Northern/Central Plateau as 3-Tier Valgard Highlands ("Високогір'я"):** Eliminate the empty northern bowl by sculpting three elevation tiers (`Y = 0.5 m → 5.5 m → 12.0 m`) featuring the **Highland Tarn headwaters**, **Cascade & Timber Ford** feeding `CreekPoints`, **West & East Highland Closed Loops**, **Highland Gorge Bridge** positioned **south** of `CragpassWardGate` (preserving strict Act II gating), **SE/NE Vista Overlooks**, and **`HighlandBarrow.tscn`** side cave + western Ash-Pine Ravine return loop.
3. **Ban Circular Craters & Clay Worm Ridges:** Replace all 29 radial `PlateauSpec` discs and 21 narrow `RidgeDelta` berms with open-fronted **`TerraceShelfSpec`** hillside shelves, OBB **`CompoundPadSpec`** compound pads, and camera-safe stepped macro-terraces aligned to `IsoCamera.YawDegrees = 45°`.
4. **3-Tier Trail Network (`RoadTier` + `v_splat.r`) & 100% Connected Slot-Logic POIs:** Differentiate **Plazas (`0.78–1.00`)**, **Tier 1 `MainRoad` (`0.62–0.76`)**, **Tier 2 `SecondaryTrail` (`0.40–0.58`)**, and **Tier 3 Cobble-Free Patchy `Footpath` (`0.18–0.34`)** in `terrain_overworld.gdshader` with zero extra texture samplers. Connect **100% of POIs**, `Ashbloom_1..5`, `LorePedestal_*`, `obelisk_deadwood` at `(82, 34)`, and all **4 `STORY_BIBLE_ACT1.md` POIs** (*Martin's Cabin*, *Abandoned Convoy + Garret*, *Order Field Hospital + `lore_side_1`*, *Deserters' Gallows*) while removing all `1–5` prop micro-pockets.
5. **Zero Invisible Walls & 16-Item Critic Gate (`DEF-*`):** Remove `South/North/West/EastRimObstacle` and flat-bank `RiverWaterColliders`; seal boundaries with `58°–75°` terraced rock scarps, deep riverbeds, and dense Layer-5 forest thickets. Frame `Awakening` with **Prologue Tower-in-Cliff exit ruins** behind the hero (`PROLOGUE_FEEDBACK_2026-12-30.md`) and enforce all **16 Critic Acceptance Criteria (`DEF-*`)** before cluster population.

---

## 1. World Vision, Scale, Chunking & Time Budget

### 1.1 Root Causes of Prior Scale & Density Failures
1. **Dead Northern/Central Bowl (`media_1798847941244_8d991da8.jpg`):** In the `780 × 501 m` overworld, 8 of 10 `RoadPolylines` sat south of `Z = -6`, leaving `~105,600–130,000 m²` in the north/center (`75.0%` of `30×30 m` grid cells) devoid of roads, POIs, and combat.
2. **Crater Bowls & Worm Ridges:** 29 radial `PlateauSpec` discs carved 360° circular pits into slopes (`NW Forgotten Crypts`, `Stalker Glade`), while 21 narrow `RidgeDelta` segments (`4.5–6.0 m` falloff) extruded clay-like walls around roads and plunged valleys into black shadow.
3. **Orphaned POIs, Micro-Pads & Dead-End Backtracks:** 10+ POIs (`POI01, 02, 04, 05, 06, 10, 11, 12, 13`, `Vista_Rot`) and `Ashbloom_1..5` sat `8–75 m` off-road with no footpaths; 5 of 6 side routes were dead-end spokes forcing empty backtracking; `14/29` plateaus were `<= 27 m` wide (`< 5.4 s` traversal).

### 1.2 `1,080 × 720 m` Overworld Chunking & Connected Stage Architecture
To double overworld area (`2.0×`) while sustaining **`>= 60 FPS` VSync (`>= 100 FPS` uncapped)** on RTX 2060 (`1920×1080`) and sub-second navmesh bakes, `ValgardOverworld.tscn` adopts a **chunked overworld + dedicated sub-scene topology**:

| Parameter / Component | Legacy (`780 × 501 m`) | Unified Macro-Plan (`1,080 × 720 m`) | Performance & NavMesh Impact |
|---|---|---|---|
| **World Footprint** | `780 × 501 m` (`X ∈ [-390,390], Z ∈ [-250.5,250.5]`) | **`1,080 × 720 m`** (`X ∈ [-540,540], Z ∈ [-360,360]`) | `1.385× (X) × 1.437× (Z)` linear = **`2.0×` playable area** |
| **Grid Resolution** | `GridStep = 1.5f` (`520 × 334` quads) | **`GridStep = 1.5f`** (`720 × 480 = 345,600` quads) | Preserves `1.5 m` road/rut crispness |
| **Terrain Mesh Chunks** | 1 monolithic `MeshInstance3D` (`347k` tris) | **`6 × 4 = 24` frustum-culled tiles (`180 × 180 m`)** (`120 × 120` quads = `28.8k` tris/tile, shared edge normals) | Only `4–6` tiles (`115k–173k` tris) in frustum; **`<=` legacy GPU load** |
| **Physics Terrain Collision** | 1 `ConcavePolygonShape3D` (`12.5 MB`) | **`6` `StaticBody3D` collision chunks (`360 × 360 m`)** (`HeightMapShape3D` or `ConcavePolygonShape3D`) | Fast Jolt broadphase spatial culling |
| **Chunked `NavigationRegion3D`** | 1 monolithic `NavigationRegion3D` (`800 KB`) | **`3 × 2 = 6` `NavigationRegion3D` chunks (`360 × 360 m`)** with **`filter_baking_aabb` + `border_size = 4.0 m`**, `cell_size = 0.5 m`, `cell_height = 0.25 m`, `agent_max_slope = 45°`, `StaticColliders` (`GROUPS_WITH_CHILDREN`) | Each chunk bakes `< 1 s`; `NavigationServer3D` stitches edges with `0` gaps (`TestArena.cs` updated to iterate `NavigationRegions/*`) |
| **Foliage & Enemy Budgets** | `60×60 m` `mm_c_*` chunks; hibernation `> 45 m` | **`18 × 12` grid of `60 × 60 m` chunks** (`visibility_range_end = 110–135 m`) + **hibernation `> 45–50 m`** | Sustains **`>= 60 FPS` VSync / `>= 100 FPS` uncapped** on RTX 2060 |
| **Vista Fog Horizon** | `fog_depth_end = 92.0 m` | **`fog_depth_end = 125–145 m`** (`fog_depth_begin = 18.0 m`) | Allows Highland Vistas (`Y = 12.5 m`) to frame Oakhaven & Obsidian peaks without washing out |

> **Coordinate Convention Note:** Sections 2, 3, and 7 retain the **canonical baseline `(X, Z)` reference coordinates** (`780 × 501 m` anchor grid—e.g. `HeroSpawn (-340, 170)`, `obelisk_deadwood (82, 34)`, `Oakhaven (185, -4)`, `CragpassWardGate (14, -74)`, `CatacombsEntrance (72, 174)`, `ObsidianPassGate (226, -42)`, `NecropolisEntrance (344, -158)`) so existing C# references and design tables remain unambiguous. When `TerrainBuilder` regenerates the `1,080 × 720 m` mesh and splines, baseline coordinates map proportionally (`X' ≈ X × 1.385`, `Z' ≈ Z × 1.437`, with compound/road radii preserved or expanded to satisfy `[DEF-SCALE-01]`) while keeping exact topological relationships (e.g., `obelisk_deadwood` stays on the west bank plaza immediately NW of Main River Stone Bridge).

### 1.3 Connected Scene Roster & Play-Time Budget (`50–80 min` / Region; `Act I >= 2.5–3.5 h`)

| # | Region / Stage | Scene(s) | Core Path + Closed Loops | Sprint (`5 m/s`) | Target Playtime | Progression Tier |
|---|---|---|---|---:|---:|---|
| **0** | **Prologue: Tower Escape** | `PrologueTower.tscn` (`intro_curse.ogv` → `intro_fade.ogv`) | ~250 m (3 vertical floors: *Crypt of the Shard → Collapsed Galleries → Shattered Tower Gate*) | ~0.8 min | **10–15 min** | Intro |
| **1** | **The Ashgraves** | `ValgardOverworld.tscn` (SW) | ~1,150 m (Main Spine + Loop A NW Crypts + Loop B Millstone/Gallows) | ~3.8 min | **50–65 min** | Act I-A (Lv 1–3) |
| **2** | **Deadwood Forest & Високогір'я (The Highlands)** | `ValgardOverworld.tscn` (Center + North Plateau) + **`HighlandBarrow.tscn`** *(NEW side cave)* | ~1,550 m (Deadwood Spine + Martin's Cabin + Loop C West Highlands + Loop D East Highlands Circuit + ~350 m Highland Barrow) | ~5.2 min | **60–80 min** | Act I-A / I-B (Lv 3–5) |
| **3** | **Oakhaven Bastion, Foothills & Lost Catacombs** | `ValgardOverworld.tscn` (Hub + South) + `LostCatacombs.tscn` (3-wing rework) | ~1,450 m (Asymmetric Hub + Loop F 2-Branch Foothills w/ 3 Story Camps + 3-Wing Catacombs) | ~4.8 min | **75–90 min** | Act I-B Finale (Lv 5–7; `BossHorn` → Shard #1) |
| **—** | **ACT I TOTAL** | **Prologue + Regions 1–3** | **~4,100–4,450 m** | **~14–15 min** | **~2.5–3.5 hours** | **Exceeds `>= 2–2.5 h` target** |
| **4** | **Act II: Whispering Woods & Cragpass** | `Act2_Cragpass.tscn` *(New stage behind `CragpassWardGate`)* | ~1,500 m (NW Arched River Bridge, Forest Loops, Cragpass Tower, `BossEdrik`) | ~5.0 min | **55–75 min** | Act II (Lv 7–10; Shard #2) |
| **5** | **Act III: The Rotmire** | `Act3_Rotmire.tscn` *(New stage behind `RotmireSwampGate`)* | ~1,400 m (Plank Boardwalks, Sunken Islands, Sanctum, `BossMotherOfRot`) | ~4.7 min | **55–75 min** | Act III (Lv 10–13; Shard #3) |
| **6** | **Finale: Obsidian Ridge & Necropolis** | `ValgardOverworld.tscn` (NE Ridge) + `ObsidianNecropolis.tscn` | ~1,300 m (Ridge Switchbacks + Loop G Ritual Loop + Expanded Necropolis + `EmberGate` + `BossMorGul`) | ~4.3 min | **55–75 min** | Finale (Lv 13–16+) |
| **—** | **FULL CAMPAIGN TOTAL** | **All 7 `Game_map.jpg` Regions + 4 Dungeons** | **~8,600 m** | **~28–29 min** | **~6.0–7.5+ hours** | **Full ARPG Campaign** |

- **Why `Oakhaven Bastion` stays in `ValgardOverworld.tscn`:** `SaveSerializationHelper.DefaultStartZonePath` (`scripts/core/SaveSystem.cs:90`), `MainMenu`, `GameManager` respawn anchors (`scripts/core/GameManager.cs:965-968`), and `ObeliskUI` hub returns all work seamlessly without breaking existing saves or multi-slot tests, while Stages 3–4 (`Act2_Cragpass.tscn`, `Act3_Rotmire.tscn`) and side cave `HighlandBarrow.tscn` load as dedicated sub-scenes via `ZoneEntrance`.

---

## 2. 1:1 Parity with `assets/ui/Game_map.jpg` & Canonical ID Contracts

### 2.1 Visual Geography, River Unification & Macro-Map Schematics (`Game_map.jpg`)
Inspecting `assets/ui/Game_map.jpg` (`7708×4300`) establishes exact waterway, Highland, and bridge topology—now unified so **no waterway ends abruptly in dry terrain (`[DEF-WALL-02]`)**:
1. **Unified Highland Brook → Ashgraves Creek (`CreekPoints`):** Originates visibly at the **Highland Tarn** (`Y = 11.5–12.0 m`, `R ≈ 28 m`) beneath the northern granite escarpment, plunges down the **Highland Cascade (`Y = 11.5 → 5.5 m`)**, passes under the **Highland Brook Timber Ford (`Y = 5.5 m`)**, and flows south into **Ashgraves Creek** (`WoodenStoneBridge14` at `(-100, 106)` and downstream **Drowned Watermill `POI05`**) before exiting south.
2. **Main River (West Branch):** Enters from a deep northern inflow canyon, carves a `10–14 m` gorge separating **West Highlands** from **East Highlands** (crossed *south* of `CragpassWardGate` by the **Highland Gorge Bridge** at `~(54, -46)`), passes under the **Main River Stone Bridge (`(102, 34)`)** with **`obelisk_deadwood` on the west bank plaza at `(82, 34)`**, then curves SE past Oakhaven's southern flank (`SW Foothills Crossing`) to merge with the Eastern River Branch.
3. **Eastern River Branch (`EastRiverPoints`):** Originates from a visible **eastern mountain spring/cliff waterfall** (eliminating the clipped wall termination at `(388, -12)`), flows SW under **Oakhaven SE Stone Bridge** (guarded by `RotmireSwampGate`), and merges with the Main River SE of Oakhaven.
4. **`The Lost Catacombs` Cave Placement:** Sits in the southern cliffs **west/southwest of the Main River branch** (`0.458..0.592, 0.714..0.760`). Players exit `OakhavenSouthPosternGate` (`quest_wake`), cross the **SW Foothills Crossing**, traverse the **2-loop Foothills (`3 Story Camps`)**, and enter `CatacombsEntrance`.

#### ASCII Overworld & Campaign Macro-Map

```text
   [WESTERN SEA]     ======= ACT II (Gate 2: Horn) =======           ==== FINALE (Gate 4 & 5: Horn + Shard) ====
        ~           [Act2_Cragpass.tscn: Whispering Woods]          /^\       [ObsidianNecropolis.tscn]
        ~           |  NW Arched Bridge -> Cragpass Tower |          |         (EmberGate -> BossMorGul)
        ~           |  obelisk_cragpass + BossEdrik       |          |                    ^
        ~           +----------------^--------------------+          |          [NecropolisEntrance]
        ~                            |                               |                    ^
        ~                   [CragpassWardGate] (14,-74)              |           [Obsidian Ritual Loop G]
   +----+----------------------------+-------------------------------+--------------------+-------------------+
   | VALGARD OVERWORLD (1,080 x 720m)|   "ВИСОКОГІР'Я" (3-TIER HIGHLANDS — ACTIVATED CENTRAL/NORTH PLATEAU)   |
   |  (58-75 deg Granite Rim, 0 Air Walls)       (Highland Tarn Y=12m)                                        |
   |                                                /        \                                                |
   |   [HighlandBarrow.tscn] <--- [H3/H4 Watch & Vista]     [Northern Timber Camp] <--- [Ash-Crowned Shrine]  |
   |    (Side Cave Mini-Boss)          ^   (Y=12m)                 |                    (Highland Mini-Boss) |
   |            |                      |                           v                             ^            |
   |            v                      |                    [Upper Gorge] ---> [H6 Beacon Vista (Y=12.5m)]    |
   |   [H2 Timber Camp / Quarry] -> [Highland Brook Ford]          |             (Sights Oakhaven & Volcano)  |
   |            ^                     (Y=5.5m)    \                v                     ^                    |
   |            |                      |           +---> [Watchtower (43,18)] <== [Highland Gorge Bridge]     |
   |   [H1 Hermit Chapel]              v                       |                 (54,-46, S of CragpassGate)  |
   |            ^               [Stalker Glade (-60,-6)]       |                         |                    |
   |            |                      ^                       |                 [H5 Quarry & Cistern / Stead]|
   |   [NW Crypts (-248,54)]           |                       v                                              |
   |     ^            \         [Martin's Cabin (-92,42)]  [obelisk_deadwood (82,34)]                         |
   |     | (Loop A)    v               ^                       |                                              |
   |  [POI02 Cairn] [Ruined Abbey] => [Creek Bridge] => [Abandoned Convoy] => [Main Bridge] => [Oakhaven Hub] |
   |     ^             ^     (-100,106)   |             (-26,70, Garret)      (102,34)        (185,-4, Tiers) |
   |     |             |                  v                                                       |        \  |
   | [Crossroads] -> [Fenced Cemetery]  [Drowned Mill POI05]                              [Gate 1: South] [Gate 3]
   | (obelisk_ash)     |   (Non-Bisected)   (-104,162)                                    (quest_wake)   (Rotmire)|
   |     ^             | (Loop B)                                                                 |            \
   |     |             v                                                                 [SW Crossing]  [RotmireSwampGate]
   | [Awakening]     [Deserters' Gallows (-128,128)]                                              |            \
   | (-340,170)                                                                           [Order Field]        v
   |  ^ (Tower-in-Cliff Ruins behind Hero)                                                [Hospital + lore] [Act3_Rotmire.tscn]
   |  | (intro_fade.ogv)                                                                   /          \     (Boardwalks,
   | [PrologueTower.tscn]                                                     (Loop F-W) [Standing    [Barrow  MotherOfRot)
   |  (3-Floor Escape +                                                                   Stones]     Hill]
   |   intro_curse.ogv)                                                                      |          |
   |                                                                                    [Sunken    [Ruined Sanctum]
   |                                                                                     Barrow]        |
   |                                                                                         \          v
   |                                                                                        [CatacombsEntrance (72,174)]
   +----------------------------------------------------------------------------------------------------+
                                                                                                        v
                                                                                    [LostCatacombs.tscn (3 Wings)]
                                                                                     (Center + Ossuary + Chapel + BossHorn)
```

#### Mermaid Progression & Closed-Loop Topology

```mermaid
flowchart LR
    PRO["PrologueTower.tscn\n(3 Floors, 10-15m)"] -->|intro_fade.ogv| ASH_SPAWN["Awakening Barrow (-340,170)\nTower-in-Cliff Ruins Behind"]
    ASH_SPAWN --> ASH_X["Ashgraves Crossroads\nobelisk_ashgraves (-260,130)"]

    %% Region 1 Loops (Ashgraves)
    ASH_X -->|"Loop A (Tier 2/3)"| CRYPT_NW["POI02 Cairn -> NW Crypts\n-> Ashbloom_4"]
    ASH_X -->|"Golden Path (Tier 1)"| CEM["Fenced Cemetery (-190,160)\n(Non-Bisected; MiniBoss GraveDigger)"]
    CEM -->|"Loop B (Tier 3)"| GALLOWS["Drowned Mill (-104,162)\n& Deserters' Gallows (-128,128)"]
    CEM --> ABBEY["Ruined Abbey (-156,96)"]
    CRYPT_NW --> ABBEY
    GALLOWS --> ABBEY

    %% Region 2 (Deadwood + 3-Tier Highlands)
    ABBEY -->|"Creek Bridge (-100,106)"| DW_AMB["Abandoned Convoy (-26,70)\n(Garret) & Martin's Cabin (-92,42)"]
    DW_AMB -->|"Loop C (Tier 2/3)"| STALK["Deadwood Stalker Glade (-60,-6)"]
    CRYPT_NW -->|"Tier 2 Climb"| WHIGH["West Highlands (Y=5.5->12m)\nH1 Chapel -> H2 Logging Camp -> H3 Watch/Vista"]
    STALK <-->|"Loop C Return"| WHIGH
    WHIGH <-->|"Side Cave (Y=12m)"| BARROW["HighlandBarrow.tscn\n(Thane of the Grey Stone + Shortcut)"]
    WHIGH --> WT["Watchtower Garrison (43,18)"]
    DW_AMB -->|"Golden Path (Tier 1)"| WT

    WT -->|"Loop D (East Highlands)"| HBRIDGE["Highland Gorge Bridge (54,-46)\n(South of CragpassWardGate)"]
    HBRIDGE --> EHIGH["East Highlands Circuit\nStead -> H5 Quarry -> H6 Beacon Vista\n-> Ash-Crowned Shrine -> Timber Camp"]
    EHIGH --> HBRIDGE

    WT -->|"Loop E (Tier 2)"| INN["Deadwood Burned Stop (64,78)"]
    WT -->|"Golden Path (Tier 1)"| OB_DW["obelisk_deadwood (82,34)\n& Contested Main Bridge (102,34)"]
    INN --> OB_DW
    OB_DW --> HUB["Oakhaven Bastion (HUB, 185,-4)\nAsymmetric Tiers, obelisk_oakhaven"]

    %% Gate 1 -> Region 3 (Foothills + Catacombs)
    HUB -->|"Gate 1: OakhavenSouthPosternGate\n(quest_wake)"| FOOTHILLS["SW Crossing (158,62)"]
    FOOTHILLS -->|"Loop F-W (Tier 2)"| STONES["Standing Stones -> Foo3 Crypt\n-> Sunken Barrow (11,163)"]
    FOOTHILLS -->|"Loop F-E (Tier 2)"| HOSP["Field Hospital (126,114, lore_side_1)\n-> Sanctum (116,138) -> Barrow Hill (142,164)"]
    STONES --> CAT_ENT["CatacombsEntrance (72,174)"]
    HOSP --> CAT_ENT
    CAT_ENT --> CAT["LostCatacombs.tscn (3 Wings)\n(lore_3, Ossuary quest_steel, Chapel lore_4, BossHorn -> Shard #1)"]

    %% Post-Horn Gates
    WT -->|"Gate 2: CragpassWardGate (14,-74)\n(BossHorn)"| ACT2["Act2_Cragpass.tscn\n(Act II: BossEdrik -> Shard #2)"]
    HUB -->|"Gate 3: RotmireSwampGate (232,66)\n(BossHorn + Quest / Edrik)"| ACT3["Act3_Rotmire.tscn\n(Act III: BossMotherOfRot -> Shard #3)"]
    HUB -->|"Gate 4: ObsidianPassGate (226,-42)\n(BossHorn + Shards)"| RIDGE["Obsidian Ridge\n(Vanguard -> WarBastion -> Loop G Rituals -> Ash Shrine)"]
    RIDGE -->|"Gate 5: NecropolisEntrance (344,-158)"| NEC["ObsidianNecropolis.tscn\n(EmberGate -> BossMorGul -> Ending)"]
```

| `Game_map.jpg` Ribbon / Landmark | Map Position | Canonical `ZoneId` | `WorldMapUI` Hotspot (`L, T, R, B`) | Playable Zone / Landmarks Matching Artwork |
|---|---|---|---|---|
| **The Ashgraves** | Far SW | `ashgraves` | `0.078, 0.572, 0.188, 0.617` | Multi-stage Awakening Barrow Grounds w/ cliff-embedded Prologue Tower ruins behind spawn, enclosed non-bisected cemetery (`>= 65×55 m`), NW crypts, ruined abbey (`>= 45×40 m`), creek watermill, Deserters' Gallows. |
| **Deadwood Forest** *(+ Valgard Highlands)* | Center-West & North Plateau | `deadwood_forest` *(sub-region `valgard_highlands` on northern plateau)* | `0.319, 0.635, 0.442, 0.692` | Gnarled woodland, Abandoned Convoy (Garret), Martin's Cabin, Stalker Glade, Watchtower Garrison (`>= 45 m`), **`obelisk_deadwood` at `(82, 34)`**, plus 3-tier **Valgard Highlands** (`H1–H6`, Tarn, Timber Ford, `HighlandBarrow.tscn`). |
| **Oakhaven Bastion** | Center-East | `hub_oakhaven` | `0.595, 0.635, 0.724, 0.683` | Asymmetric, terraced stone fortress (`>= 85 m`) on river-confluence plateau: curved outer walls, market quarter, forge yard, upper keep terrace, central cyan `RunicFountain`, South Postern, SE Stone Bridge. |
| **The Lost Catacombs** | Center-South Cliffs | `lost_catacombs` | `0.458, 0.714, 0.592, 0.760` | Glowing cyan cave mouth in southern cliffs **west/SW of Main River branch**, reached via `OakhavenSouthPosternGate` & 2-loop Foothills (`Order Field Hospital`, `Standing Stones`, `Sunken Barrow`, `Barrow Hill`) → `CatacombsEntrance` → 3-wing `LostCatacombs.tscn`. |
| **The Whispering Woods & Cragpass** | NW Coast & Crags | `whispering_woods` | `0.182, 0.211, 0.387, 0.258` | Gated NW dry cliff-pass spur past `CragpassWardGate` (`(14, -74)`) → `ZoneEntrance_Cragpass` → `Act2_Cragpass.tscn` (NW Arched River Bridge, `Cragpass Tower`, `BossEdrik`). |
| **The Rotmire** | Far SE | `rotmire` | `0.788, 0.876, 0.894, 0.921` | Gated SE spur past Oakhaven's **SE Stone Bridge** & `RotmireSwampGate` → boardwalk vista (`(242, 74) → (280, 80)`) → `ZoneEntrance_Rotmire` → `Act3_Rotmire.tscn` (`concept_art/04_swamp_rotmire_bridges.jpg`). |
| **The Obsidian Necropolis** | Far NE Peaks | `obsidian_necropolis` | `0.596, 0.071, 0.757, 0.121` | Dark Gothic citadel beneath volcanic peaks, reached via Obsidian Ridge switchbacks & Loop G (`ObsidianPassGate` → `NecropolisEntrance` → `ObsidianNecropolis.tscn`). |

**Required `RegionTrigger` Bounds Fix:**
- Bound `Region_Ashgraves` strictly to SW Ashgraves (`X < -105, Z > +35` west of the creek) so NW Highlands & Deadwood spurs are never misclassified as `ashgraves`.
- Ensure `Region_DeadwoodRoad` (`ZoneId = "deadwood_forest"`) covers the `X ∈ [-105, -100]` approach band west of Creek Bridge (`0` trigger gap) and remove the erroneous NW box at `(-246, -105.75)`.
- Add `Region_ValgardHighlands` (`ZoneId = "valgard_highlands"` or mapped cleanly to `"deadwood_forest"` audio/banner until dedicated highland music exists) over the activated central/northern plateau (`Z < -20`), and fix `Region_CatacombsFoothills/Box_0` (`(254, 44)`) so Foothills triggers cover only the southern foothills (`Z > +35` south of Oakhaven, west of `EastRiver`), never overlapping `MainRiverBridge` (`X = 102`) or east Oakhaven.

### 2.2 Master Runic Obelisk Registry (7/7 Map Pins = World Obelisks 1:1)
All **7 regions** on `Game_map.jpg` have a matching physical `RunicObelisk`, synced 1:1 with `WorldMapUI.cs` and `ObeliskUI.cs`:

| # | `ObeliskId` | Canonical `RegionId` / `ZoneId` | Display Name | Exact World Placement (Baseline Landmark) | Act / Status |
|---:|---|---|---|---|---|
| 1 | `obelisk_ashgraves` | `ashgraves` | **Ashgraves Obelisk** | Ashgraves Crossroads `(-260, 130)` (`ValgardOverworld.tscn`) | **Act I-A** (Active) |
| 2 | `obelisk_deadwood` | `deadwood_forest` | **Deadwood Bridge Obelisk** | **West bank plaza of Main River Stone Bridge `(82, 34)`** (`ValgardOverworld.tscn`, exact pillar on `Game_map.jpg` — relocated from `(16, 36)`) | **Act I-A** (Active; `WorldMapUI` + `ObeliskUI`) |
| 3 | `obelisk_oakhaven` | `hub_oakhaven` *(replaces `"oakhaven"`)* | **Oakhaven Obelisk** | Central Bastion courtyard beside `RunicFountain` `(174, -10)` (`ValgardOverworld.tscn`) | **Act I-A** (Active) |
| 4 | `obelisk_catacombs` | `lost_catacombs` | **Catacombs Obelisk** | Entry vestibule of `LostCatacombs.tscn` (`(-9, 0, 20)`) | **Act I-B** (Active) |
| 5 | `obelisk_cragpass` | `whispering_woods` | **Cragpass Obelisk** | Northern arrival plaza inside `Act2_Cragpass.tscn` across NW Arched River Bridge | **Act II** (Stage 3) |
| 6 | `obelisk_rotmire` | `rotmire` | **Rotmire Obelisk** | First dry stone ruin terrace inside `Act3_Rotmire.tscn` past entry boardwalk | **Act III** (Stage 4) |
| 7 | `obelisk_necropolis` | `obsidian_necropolis` | **Necropolis Obelisk** | Entry courtyard of `ObsidianNecropolis.tscn` (`(-9, 0, 24)`) | **Finale** (Active) |

### 2.3 Canonical `ZoneId` / `RegionId` Contract & Dynamic Counters
All 5 systems (`RegionTrigger` in `.tscn`, `WorldMapUI.cs`, `ObeliskUI.cs`, `SaveSystem.cs`, `TestArena.cs`) MUST use these exact canonical identifiers:

| Canonical ID | `RegionTrigger.ZoneId` | `WorldMapUI.cs` (`34-113`) | `ObeliskUI.cs` (`18-24`) & `RunicObelisk.RegionId` | `SaveSystem.cs` (`314-326`) | `TestArena.cs` (`34-45, 220-228`) |
|---|---|---|---|---|---|
| **`"ashgraves"`** | `Region_Ashgraves` | `"ashgraves"` | `"ashgraves"` | `"ashgraves"` | `"ashgraves"` |
| **`"deadwood_forest"`** | Update `Region_DeadwoodRoad` from `"deadwood_road"` → **`"deadwood_forest"`** | `"deadwood_forest"` + link `obelisk_deadwood`, `IsTravelableRegion = true` | Register `obelisk_deadwood` with `RegionId = "deadwood_forest"` | Update `"deadwood_road"` → **`"deadwood_forest"`** (keep legacy save fallback) | Update `"deadwood_road"` → **`"deadwood_forest"`** |
| **`"hub_oakhaven"`** | `Region_Oakhaven` | `"hub_oakhaven"` | Update `"oakhaven"` → **`"hub_oakhaven"`** | `"hub_oakhaven"` | `"hub_oakhaven"` |
| **`"lost_catacombs"`** | `LostCatacombs.tscn` | `"lost_catacombs"` | Unify `"catacombs"` → `"lost_catacombs"` (or normalize) | `"lost_catacombs"` | `"lost_catacombs"` |
| **`"whispering_woods"`** | `Act2_Cragpass.tscn` | `"whispering_woods"` | Add when Stage 3 ships | `"The Whispering Woods & Cragpass"` | Add music mapping |
| **`"rotmire"`** | `Act3_Rotmire.tscn` | `"rotmire"` | Add when Stage 4 ships | `"rotmire"` | `"rotmire"` |
| **`"obsidian_necropolis"`** | `ObsidianNecropolis.tscn` | `"obsidian_necropolis"` | Unify `"necropolis"` → `"obsidian_necropolis"` (or normalize) | `"obsidian_necropolis"` | `"obsidian_necropolis"` |

- **Dynamic UI Counters (`WorldMapUI.cs:671`, `ObeliskUI.cs:228`):** Replace hardcoded `/4` and `/1` with **`ActiveObelisksInCurrentScope`** (`X/5` in Package A → `X/7` once Stages 3–4 ship) and **`ActiveShardsInCurrentScope`** (`1` in Package A, `2` with Edrik, `3` with Mother of Rot).

---

## 3. Linear Progression, Physical Gates & C# Contracts

### 3.1 Strict Act-by-Act Chain (No Sequence Breaking at Level 1)
A Level 1 hero can only explore Act I-A (`The Ashgraves → Deadwood Forest & Valgard Highlands → Oakhaven Bastion`) until Elder Olgerd briefs them on the Great Eclipse and opens `OakhavenSouthPosternGate`:

| Step | Region / Dungeon | Recommended Level | Main Quest(s) | Side Quests & Lore | Reward / Unlock |
|---:|---|---|---|---:|---|
| **1** | **Act I-A: The Ashgraves → Deadwood & Highlands → Oakhaven** | Lv 1–4 | `quest_wake` (*Awakening in Ash* — Olgerd) | `quest_bounty_deadwood` *(Torin)*, `lore_1`, `lore_2`, `ashbloom_1..5`, *Martin's Cabin* («Останній обід»), *Abandoned Convoy* (Garret), *HighlandBarrow.tscn* | Unlocks Oakhaven NPCs (`Olgerd`, `Brann`, `Selena`, `Torin`) + **opens `OakhavenSouthPosternGate`** |
| **2** | **Act I-B: Oakhaven Foothills → The Lost Catacombs** | Lv 4–7 | `quest_shard1` (*First Shard* — Olgerd), `quest_steel` (Brann), `quest_obelisks` (Olgerd, `target = 3`) | `lore_side_1` (*Order Field Hospital*), *Deserters' Gallows*, `lore_3`, `lore_4` (*Mor-Gul's Diaries*), `MiniBoss_OssuaryReaver` | Defeat **Boss Horn** → **Chalice Shard #1** → **opens `CragpassWardGate`** (and `ObsidianPassGate` when `ActiveShards == 1`) |
| **3** | **Act II: Whispering Woods & Cragpass** (`Act2_Cragpass.tscn`) | Lv 7–10 | `quest_edrik` *(Planned Stage 3)* | `lore_5` (*Edrik's Letter*), `MiniBoss_CragpassSentinel` | Defeat **Commander Edrik** → **Chalice Shard #2** + Olgerd reveal → **opens `RotmireSwampGate`** |
| **4** | **Act III: The Rotmire** (`Act3_Rotmire.tscn`) | Lv 10–13 | `quest_mercy` *(Planned Stage 4)* | `quest_rotmire_relics`, `lore_6` (*Healers' Notes*), `MiniBoss_RotmireMatriarch` | Defeat **Mother of Rot** → **Chalice Shard #3** → **opens `ObsidianPassGate`** |
| **5** | **Finale: Obsidian Ridge → Obsidian Necropolis** (`ObsidianNecropolis.tscn`) | Lv 13–16+ | `quest_final` (*Gate of the Necropolis* — Olgerd) | `quest_ridge_vanguard` (Torin), `lore_7` (*Mor-Gul's Final Decree*), Olgerd Confession | Open **`EmberGate`** → defeat **Archmage Mor-Gul** → **Canonical Ending** |

### 3.2 Physical Gate Registry & Anti-Bypass Geometry
Every gate physically seals its gorge (`>= 2.0 m` overlap between `GateBarrier/BarrierCollision` and flanking `58°–75°` Layer-5 cliffs/walls, verified by `CharacterBody3D` squeeze probes), uses a runtime **`NavigationObstacle3D`** (`affect_navigation_mesh = false`, `avoidance_enabled = true`) so opening never severs baked navmeshes, and uses biome-authentic stone/oak/iron portcullises:

| Gate Node | Location & Flanking Anti-Bypass Seal | Paired `ZoneEntrance` / Biome Variant | Unlock Condition (`RequireAllConditions = true` when multi-field) | Locked In-World Feedback |
|---|---|---|---|---|
| **`OakhavenSouthPosternGate`** | Oakhaven South Gatehouse `(176, 26)` — seals `FortWall` wings & W/S plateau rim down to `MainRiver` & `EastRiver` gorges. | Oakhaven → SW Foothills Crossing → `CatacombsEntrance`; `Bricks008` masonry + blue-cyan Order ward. | `RequiredCompletedQuestId = "quest_wake"` (`AutoOpenWhenUnlocked = true`). | *"Bastion Ward Sealed — Speak with Elder Olgerd inside Oakhaven Keep first (`quest_wake`)."* |
| **`CragpassWardGate`** | NW Dry Cliff Pass `(14, -74)` — flanked by `58°–75°` granite scarps (`X ≈ -5..+5`) & `MainRiver` gorge (`Highland Gorge Bridge` sits **south** at `Z ≈ -46` so Highlands never bypasses this gate!). | Paired behind barrier with `ZoneEntrance_Cragpass` `(14, -90)` → `Act2_Cragpass.tscn`; `mossy_stone_wall` / `Bricks008`. | `RequiredBossId = "horn"` (`AutoOpenWhenUnlocked = true`). | *"Cragpass Ward Sealed — Defeat Horn in The Lost Catacombs before crossing north."* |
| **`RotmireSwampGate`** | Oakhaven SE Stone Bridge `(232, 66)` over Eastern River Branch — riverbank cliffs seal east/west flanks (`>= 2.0 m` overlap). | Paired behind barrier with `ZoneEntrance_Rotmire` `(242, 74)` (or end of Fen Overlook boardwalk `(280, 80)`) → `Act3_Rotmire.tscn`. | `RequiredBossId = "edrik"` *(Stage 3+)* OR `RequiredBossId = "horn"` + `RequiredAcceptedQuestId = "quest_rotmire_relics"` *(Package A)*. | *"Quarantine Gate Sealed — Claim the northern Shard and consult Elder Olgerd and Alchemist Selena."* |
| **`ObsidianPassGate`** | NE Obsidian Ridge pass `(226, -42)` — sheer volcanic escarpments along `X ≈ 210..258` separate East Highlands & Oakhaven from Obsidian Ridge. | Leads to Obsidian Ridge switchbacks & Loop G → `NecropolisEntrance`; volcanic `mat_pbr_obsidian.tres` + ember seal. | `RequiredBossId = "horn"`, `RequiredShards = ActiveShards` (`1..3`), `RequireAllConditions = true`, `AutoOpenWhenUnlocked = true`. | *"Obsidian Ridge Ward — Defeat Horn and bear the required Chalice Shard(s)."* |
| **`NecropolisEntrance`** | Obsidian Ridge Citadel Forecourt `(344, -158)` inside volcanic crater walls. | `ZoneEntrance` → `ObsidianNecropolis.tscn`. | `RequiredDefeatedBossId = "horn"`, `RequiredChaliceShards = ActiveShards` (`1..3`), `RequireAllConditions = true`. | *"Entrance Sealed — Claim the required Chalice Shard(s) before entering Mor-Gul's Citadel."* |
| **`EmberGate`** | Inner Sanctum threshold inside `ObsidianNecropolis.tscn`. | Volcanic obsidian arch + ember seal (`distance_fade_enabled = true`, `begin = 26, length = 8`). | `RequiredShards = ActiveShards` (`1..3`). | *"Sealed by the Ember Gate — Present the Chalice Shard(s) to confront Mor-Gul."* |

### 3.3 Required C# Contracts (Preserve & Complete)
1. **`scripts/world/EmberGate.cs`:** Export `RequiredCompletedQuestId`, `RequiredAcceptedQuestId`, and `ClosedInteractPrompt`; enforce strict `AND` in `IsUnlockRequirementMet()` when `RequireAllConditions == true`; support non-shard locked formatting; subscribe/unsubscribe `QuestManager.Instance.QuestsUpdated` so `OakhavenSouthPosternGate` opens immediately on `quest_wake` turn-in.
2. **`scripts/world/ZoneEntrance.cs`:** Export `RequireAllConditions` and evaluate `bossDefeated && hasShards` when both are specified (`NecropolisEntrance`).
3. **`scripts/core/GameManager.cs`:** Track granted Chalice Shard IDs idempotently (`HashSet<string>`) so `OwnedChaliceShards` scales `1..3` without capping at `1` or double-counting.
4. **`scripts/quests/QuestManager.cs`:** Keep `"quest_rotmire_relics"` gated behind Act II/III progression; gate `"quest_final"` behind `OwnedChaliceShards >= ActiveShards`; implement Act I Story Bible choices/notes (`Martin` / delayed `Boss_MadFather`, `Garret`, `lore_side_1`) alongside existing `quest_wake`, `quest_shard1`, `quest_steel`, `quest_ashbloom`, `quest_obelisks`, `quest_bounty_deadwood`.
5. **`scripts/ui/ObeliskUI.cs`, `scripts/ui/WorldMapUI.cs`, `scripts/core/SaveSystem.cs`, `scripts/world/TestArena.cs`:** Enforce canonical `ZoneId`/`RegionId` strings, register `obelisk_deadwood`, use dynamic `X/5` → `X/7` counters, and update `TestArena.cs` (`501-518`) to iterate/verify all `6` chunked `NavigationRegion3D` nodes under `NavigationRegions/*`.

---

## 4. Terrain Architecture, Zero Invisible Walls & Highlands Activation

### 4.1 Eliminating Circular Craters & Clay Worm Ridges (`TerrainBuilder.cs` Refactor)
Replace all 29 radial `PlateauSpec` crater discs and 21 narrow `RidgeDelta` clay walls (`TerrainBuilder.cs:390-426, 886-913`) with three geological primitives:

1. **`TerraceShelfSpec` (Open-Fronted Hillside Shelf — Zero Circular Craters):**
   - Stores `Center`, `FrontDir` (downhill toward approach trail), `HalfWidth`, `FrontLength`, `BackLength`, `SkirtFront = 12..22 m` (`<= 15°` smooth road blend), `SkirtBack = 5..9 m` (`35°–55°` steep uphill scarp clad in `Rock064` + `cliff_large_rock` / `cliff_half_rock`), and `Elevation`. Edges are domain-warped by `FbmSigned(x * 0.045, z * 0.045, 2) * 2.5f`.
2. **`CompoundPadSpec` (OBB Architectural Pads):**
   - Signed distance to an Oriented Bounding Box matching real compound walls (`Ashgraves Cemetery`, `Ruined Abbey`, `Oakhaven Bastion`), corner-warped by `FbmSigned * 1.8m`, with `10..16 m` outer skirts (removing duplicate circular discs overlapping `cemBoxDist`).
3. **Stepped Geological Macro-Terraces & Camera-Safe Asymmetry (`IsoCamera.YawDegrees = 45°`):**
   - Apply `Terrace(h, stepHeight: 3.5f, sharpness: 0.45f)` in off-road slopes (`offRoadMask * (1 - poiSuppress)`) with broad domain-warped valley spurs (`falloffWidth = 14–28 m`).
   - Because `IsoCamera` sits **SE (`+X, +Z`) looking NW (`-X, -Z`)**, tall cliff scarps (`+10..25 m`) frame the **NW/N/W (`-X, -Z`)** side of terraces and roads, while **SE (`+X, +Z`)** borders step down gently or use low stone parapets (`<= 0.8–1.2 m`), eliminating camera boom pull-in and pitch-black canyon shadows (`[DEF-LIGHT-01]`).

### 4.2 Activating 3-Tier Valgard Highlands ("Високогір'я")
Transform the dead northern/central expanse into a playable 3-tier upland (`Y = 0.5 m` valley floor → `Y = 5.5 m` Lower Highland Shelf → `Y = 12.0 m` Upper Highland Plateau):
- **Unified Hydrology:** `Highland Tarn` (`Y = 11.5–12.0 m`, `R ≈ 28 m`) feeds the `Highland Cascade` (`Y = 11.5 → 5.5 m`) and `Highland Brook` (crossed by **Timber Highland Ford** at `Y = 5.5 m`), flowing south directly into `CreekPoints` (`0` dry-ground river starts). `MainRiver` carves a `10–14 m` gorge dividing West and East Highlands.
- **West Highlands Loop (Loop C):** Climbs via `12°–15°` switchback from **NW Forgotten Crypts (`(-248, 54)`)** through **H1 Highland Hermit Chapel & Old Order Quarry (`(-265, -35)`)** → **H2 Highland Timber Logging Camp (`(-205, -105)`)** → **H3 Northern Cliff Watchtower & Wind-Carved Vista (`(-130, -145)`)** → **H4 Upper Plateau & `HighlandBarrow.tscn` Side Cave** (Mini-Boss *Thane of the Grey Stone* + shortcut door) → splits into a **12°–15° West Ash-Pine Ravine return loop** back to NW Crypts/Abbey AND an eastern descent via **Timber Highland Ford (`Y = 5.5 m`)** to **Deadwood Stalker Glade (`(-60, -6)`)** & **Watchtower Garrison (`(43, 18)`)**.
- **East Highlands Circuit (Loop D):** Crosses `MainRiver` **south** of `CragpassWardGate` via **Highland Gorge Bridge (`(54, -46)`)** (sealed from `CragpassWardGate` by `58°–75°` cliffs along `X ≈ -5..+5` and sealed from `Obsidian Ridge` by volcanic scarps along `X ≈ 210..226`), climbing past **Outrider Shelf (`Y = 5.5 m`)** → **Shepherd's Burned Stead (`(95, -75)`)** → **H5 Old Imperial Quarry & Order Cistern (`(135, -120)`)** → **H6 Highland Beacon / Necropolis Horizon Vista (`(165, -95)` / `(175, -165)`, framing Oakhaven & Obsidian volcano)** → **Ash-Crowned Shrine (`(170, -165)`, Mini-Boss: *Warden of the Fallen Watch*)** → **Northern Timber Camp (`(105, -175)`)** → **Upper Gorge Descent (`(72, -115)`)** → loops cleanly back to **Highland Gorge Bridge**.

### 4.3 Zero Invisible Walls — Natural Boundary Matrix
Remove `SouthRimObstacle`, `NorthRimObstacle`, `WestRimObstacle`, `EastRimObstacle` (`NavigationObstacle3D` strips) and flat-bank `RiverWaterColliders` (`ValgardOverworld.tscn:6153-6670`). Every border is physically enforced by terrain + visible Layer-5 (`16`) solid geometry:

| Boundary / Sector | Natural Barrier Design | Slope / Physics Spec | Visual Dressing |
|---|---|---|---|
| **North Perimeter (`Z ≈ -360..-310`)** | Continuous **Granite Mountain Escarpment** (`+28..+48 m`), notched only at `MainRiver` inflow canyon | Terrain slope **`58°–75°`** (`> Hero floor_max_angle 48°`; `NavigationMesh.AgentMaxSlope = 45°`) | Overlapping `cliff_large_rock` / `cliff_half_rock` (Layer 5 `16`) + `Rock064` triplanar shader |
| **West Perimeter (`X ≈ -540..-490`)** | **Coastal Sea Cliffs & Deadwood Thicket** matching `Game_map.jpg` Western Sea | **`58°–72°`** ridge/drop to coastal fog/water plane | `cliff_block_rock`, dense `tree_detailed_dark` + `tree_dead_large` w/ `SolidTreeAndBoulderColliders` |
| **South Perimeter (`Z ≈ +310..+360`)** | **Southern Foothill Cliffs** (`+24..+40 m`) flanking `CatacombsEntrance` + deep outflow gorges | **`56°–74°`** slopes; deep riverbeds (`water_y = -0.45 m`, bed `-1.55 m`) | `cliff_large_rock`, boulders, `SwampTreeGnarled` thickets |
| **East Perimeter (`X ≈ +490..+540`)** | **Volcanic Obsidian Massif** (`+30..+52 m`) flanking `NecropolisEntrance` + `EastRiver` spring canyon | **`58°–78°`** slopes | `ObsidianSpireRock`, `cliff_large_rock`, burned basalt outcrops |
| **Waterways & Riverbanks** | **Steep Rocky Riverbanks** (`0` flat air-walls) | Riverbeds `-1.55 m` deep with `52°+` rock-lined banks + `Rock064` boulders along edges | `mossy boulders`, `reeds`, moored boats at bridges, `river_water.gdshader` foam/wake |
| **4 Progression Gate Flanks** | **Narrowed Gorge Passes** tied directly into riverbanks & `58°+` mountain shoulders | Gate wing walls overlap flanking `cliff_large_rock` Layer-5 colliders by **`>= 2.0 m`** | Fortified stone wing walls + rock faces + braziers (`0` floating air-boxes) |

---

## 5. 3-Tier Trail Network, Pacing & Complete Slot-Logic POI Map

### 5.1 `RoadTier` & `v_splat.r` Shader Specification (`TerrainBuilder.cs` + `terrain_overworld.gdshader`)
Replace flat `Vector2[][] RoadPolylines` with typed `RoadPolylineSpec[]` carrying `RoadTier`. Zero extra texture samplers are added in `terrain_overworld.gdshader`:

| Tier | `RoadTier` Enum | Core / Skirt Width | `v_splat.r` Range (Peak) | Shader Mix & Terrain Grading | Signposting & Moss Suppression |
|---|---|---:|---|---|---|
| **Plazas / Courtyards** | Compound OBB | Compound footprint | **`0.78 – 1.00`** (`is_plaza`) | Full `PavingStones` / `cobble_patch` (`0.66–0.92`) w/ mossy wall-skirt breakup; flush `|dy| <= 0.05 m` | Central shrines/fountains/obelisks; `100%` moss suppression in core |
| **Tier 1: Main Road** | `RoadTier.MainRoad` | `innerW = 1.90 m` (`3.8 m` core), `outerW = 5.40 m` | **`0.62 – 0.76`** (`0.72`) | Cobble wheel-tracks (`0.38–0.78`) + packed dirt shoulders; `-0.08 m` rut + `+0.06 m` shoulder | `LanternPost` every `28–35 m`, `RoadSign` at forks; `85%` moss suppression |
| **Tier 2: Secondary Trail** | `RoadTier.SecondaryTrail` | `innerW = 1.20 m` (`2.4 m` core), `outerW = 3.40 m` | **`0.40 – 0.58`** (`0.50`) | Packed dirt/gravel (`cobble_patch <= 0.08–0.10`), warped edges; `65%` slope blend, `-0.04 m` rut | Stone cairns, mileposts, or low torches every `40–55 m`; `75%` moss suppression |
| **Tier 3: Worn Footpath** | `RoadTier.Footpath` | `innerW = 0.70 m` (`1.4 m` core), `outerW = 1.95 m` | **`0.18 – 0.34`** (`0.28` fbm) | **Cobble-free (`cobble_patch = 0.0`)** patchy damp trampled earth letting grass/moss peek through; `0 m` trenching | Environmental breadcrumbs (`15–30 m`: blood trails, broken wheels, cairns, stakes); `45–60%` moss suppression |

### 5.2 Pacing Rhythm, Closed Loops & Frame-1 Awakening Framing
- **15–30s Node-Corridor-Node Cadence:** Alternate `45–75 m` funneling corridors (`15–20 s` w/ 1 ambush pack) and `20–40 m+` node arenas (`20–35 s` w/ elite, lore, or vista). Max empty travel gap **`<= 15–20 s`**; zero `> 20 m` bare road stretches; zero `40–65 m` enemy-free gate walks (`[DEF-PACE-01]`).
- **7 Closed Return Loops (`[DEF-LOOP-01]`):**
  - **Loop A (Ashgraves North):** `Crossroads (-260, 130)` → `POI02 Shattered Cairn (-288, 118)` → `NW Forgotten Crypts (-248, 54)` → `Ruined Abbey (-156, 96)`.
  - **Loop B (Ashgraves South):** `Fenced Cemetery (-190, 160)` → `Drowned Watermill POI05 (-104, 162)` → `Deserters' Gallows (-128, 128)` → `Creek Bridge (-100, 106)`.
  - **Loop C (Deadwood & West Highlands):** `Abandoned Convoy (-26, 70)` ↔ `Martin's Cabin (-92, 42)` ↔ `Stalker Glade (-60, -6)` ↔ `West Highlands (H1–H4 + HighlandBarrow.tscn)` ↔ `Watchtower Garrison (43, 18)` (plus NW Crypts climb & Ash-Pine Ravine return).
  - **Loop D (East Highlands Circuit):** `Highland Gorge Bridge (54, -46)` → `Shepherd's Stead (95, -75)` → `H5 Quarry (135, -120)` → `H6 Beacon Vista (165, -95)` → `Ash-Crowned Shrine (170, -165)` → `Northern Timber Camp (105, -175)` → returns to `Highland Gorge Bridge`.
  - **Loop E (Deadwood South Stop):** `Watchtower Garrison (43, 18)` → `Deadwood Burned Coaching Stop (64, 78)` → `obelisk_deadwood (82, 34)` & `Main River Bridge (102, 34)`.
  - **Loop F (Oakhaven Foothills — West & East Branches):** `SW Crossing (158, 62)` splits into **West Loop** (`Standing Stones (96, 108)` → `Foo3 Crypt (46, 127)` → `Sunken Barrow POI10 (11, 163)` → `CatacombsEntrance (72, 174)`) and **East Loop** (`Order Field Hospital (126, 114)` → `Ruined Sanctum POI11 (116, 138)` → `Barrow Hill POI12 (142, 164)` → `CatacombsEntrance (72, 174)`).
  - **Loop G (Obsidian Ridge Ritual Loop):** `Vanguard (255, -65)` → `WarBastion (282, -90)` → `Obsidian Ritual Circle POI14 (262, -125)` → switchback rejoining `(314, -122)` & `Ash Shrine Rid3 (307, -128)` → `NecropolisEntrance (344, -158)`.
- **Awakening & Prologue Tower-in-Cliff Framing (`PROLOGUE_FEEDBACK_2026-12-30.md` + `[DEF-SIGHT-01]`):**
  - `PrologueTower.tscn` runs 3 vertical dungeon floors (*Crypt of the Shard → Collapsed Galleries → Shattered Tower Gate*) exiting via `CutscenePlayer` (`intro_fade.ogv`, smoothed fade-in/fade-out + brief silence beat) onto the **Awakening Barrow landing (`(-340, 170)`)**.
  - **Directly into the NW/W hillside behind the hero's back (`(-355, 178)`)**, embed the **ruined cliffside Tower Exit Gate & collapsed tower masonry** (shattered oak-and-iron doors, fallen lintel, smoke/embers, rockfall rubble) so Frame 1 shows *where the hero escaped*.
  - At `52°` isometric camera angle, Frame 1 frames: (1) the ruined barrow arch on the NE road, (2) warm lantern light pools, (3) `RoadSign_1` cleanly inside viewport (not top-clipped), and (4) distant Abbey / Highlands ridge silhouettes.

### 5.3 Master Slot-Logic POI Registry (Zero Orphaned POIs, Zero 1–5 Prop Micro-Pockets)
Every POI, `Ashbloom_1..5`, `LorePedestal_1..2`, `RunicObelisk`, and all **4 `STORY_BIBLE_ACT1.md` POIs** sits directly on a Tier 1/2/3 path (`nearest_road_dist <= 8 m`), occupies a substantial footprint (`>= 20–34 m` minor POIs; `>= 45–85 m` marquee compounds), and fills a logical terrain slot:

#### A. Region 1: The Ashgraves (`X < -100, Z > +35`)
| POI / Beat | Coords `(X, Z)` | Footprint / Scale | Terrain Slot ("Why Here?") | Trail Connection | Environmental Story & Gameplay |
|---|---:|---|---|---|---|
| **1. Awakening Barrow & Tower-in-Cliff** | `(-340, 170)` | `>= 60 m` valley grounds | Sunken western barrow below Prologue cliff | **Tier 1** (`R1` origin) | Cliff-embedded Prologue Tower exit ruins behind hero, open grave, twin lanterns, unclipped `RoadSign_1`, 2 `SkeletonWarrior` risers |
| **2. Ashgraves Crossroads & Scribe Shrine** | `(-260, 130)` / `(-278, 148)` | `34 × 32 m` | Major 3-way valley fork | **Tier 1** (`R1`) + **Tier 3** spurs to `LorePedestal_1` & `Ashbloom_1` | **`obelisk_ashgraves`** at visual focal triangle, ruined waystation, `lore_1` lectern, `RoadSign_2` |
| **3. Fenced Cemetery Compound** | `(-190, 160)` | **`>= 65 × 55 m`** (organic irregular perimeter) | Multi-terrace graveyard **beside** main road (**NOT** bisected down the middle!) | **Tier 1** (`R1` skirts/enters via aligned gatehouse) + **Tier 3** alcove to `Ashbloom_2` | Continuous iron fences, `AshgravesLanternArch`, orderly grave rows, statue shrine, crypt, `MiniBoss_GraveDigger`, `CacheDrop_Cemetery` |
| **4. Shattered Barrow Cairn (`POI02` expanded)** | `(-288, 118)` | `22 × 20 m` (`15+` props) | Western spur overlooking Crossroads | **Tier 3** (`~24 m` path off `Loop A`) | Standing cross gravestone, broken stone ring, fire basket, ghouls + cache |
| **5. NW Forgotten Crypts (`CryptNW` + merged `POI04`)** | `(-248, 54)` | `38 × 34 m` (remove pit wall!) | Sheltered northern hillside terrace (`TerraceShelfSpec`) | **Tier 2** (`Loop A`) + **Tier 3** spur to `Ashbloom_4` `(-264, 60)` | `CryptNW_Gate` arch, 2 mausoleums, `MiniBoss_Bonewarden`, links north to **West Highlands `H1`** |
| **6. Ruined Abbey Courtyard** | `(-156, 96)` | **`>= 45 × 40 m`** | Broad monastery terrace before Creek Gorge | **Tier 1** (`R1`) + **Tier 3** cloister paths to `Ashbloom_3` & `Ashbloom_5` | Monastery nave, cloister garden, `AbbeyArch` straddling gate wall, `MiniBoss_AbbeyWarden`, `RoadSign_3` |
| **7. Deserters' Gallows (`S4` / promoted `POI06`)** | `(-128, 128)` | `24 × 22 m` | Execution bluff overlooking Abbey & Creek Bridge | **Tier 3** (`~28 m` guard footpath off `(-128, 102)`) | **STORY BIBLE `S4`:** 3 timber gallows frames, 3 shrouded corpses, martial-law edict plaque, brazier, guards |
| **8. Creek Tollhouse & Drowned Mill (`CreekBH` + relocated `POI05`)** | `(-100, 106)` & `(-104, 162)` | `24 × 20 m` + `22 × 20 m` | Ashgraves Creek bridgehead & downstream bend | **Tier 1** (`WoodenStoneBridge14`) + **Tier 3** creekside trail south to `(-104, 162)` | Toll barricade & watch-brazier; downstream broken waterwheel, millstone, drowned cart & ghoul pack |

#### B. Region 2: Deadwood Forest & Main Bridge (`X ∈ [-100, +105], Z ∈ [-35, +100]`)
| POI / Beat | Coords `(X, Z)` | Footprint / Scale | Terrain Slot ("Why Here?") | Trail Connection | Environmental Story & Gameplay |
|---|---:|---|---|---|---|
| **9. Abandoned Convoy (`S2` / reworked `DWRaider`)** | `(-26, 70)` | `34 × 28 m` | Tight wooded road bend chokepoint | **Tier 1** (`R1`) | **STORY BIBLE `S2`:** 3 overturned `WreckedCart`s, wounded deserter **Garret** (potion vs. loot choice), raiders/ghouls, `RoadSign_4` |
| **10. Martin's Cabin («Останній обід», `S1`)** | `(-92, 42)` | `26 × 24 m` | Secluded woodcutter clearing beside brook | **Tier 3** (`~58 m` worn footpath loop from `(-42, 34)` to `(-81, 96)`) | **STORY BIBLE `S1`:** Timber cottage, woodpile, shrouded family inside, **Martin** NPC (Resilience Medallion vs. delayed **«Божевільний батько»**) |
| **11. Deadwood Stalker Glade (`DWLodge`)** | `(-60, -6)` | `30 × 26 m` | Root hollow at northern forest edge | **Tier 2** (`Loop C` — no longer dead-end!) | Gnarled `SwampTreeGnarled` canopy, hunter lodge, runestone, `MiniBoss_DeadwoodStalker`, continues NW into Highlands |
| **12. Deadwood Burned Coaching Stop (replaces `DWSouthInn`)** | `(64, 78)` | `24 × 22 m` | Southern forest river-bend clearing | **Tier 2** (`Loop E`) | Illogical castle `FortTowerRound` removed; burned timber stable, wrecked carriage, campfire, undead travelers |
| **13. Watchtower Garrison (`WT` consolidated)** | `(43, 18)` | **`>= 45 m` stepped compound** | Elevated river-bend garrison overlook | **Tier 1/2** switchback ramp off `(32, 32)` | Consolidated hilltop garrison fort (`MiniBoss_CragScout`, `RoadSign_5`), links north to `CragpassWardGate` & `Highland Gorge Bridge` |
| **14. Cragpass Border Guardhouse** | `(16, -24)` | `26 × 22 m` | Narrow dry cliff-pass mouth | **Tier 2** (`Cragpass Spur`) | Palisade checkpoint, broken cart, guards sealing **`CragpassWardGate` `(14, -74)`** |
| **15. West-Bank Obelisk Plaza & Contested Main Bridge** | `(82, 34)` & `(102, 34)` | `24 × 22 m` + bridgehead | River bridgehead (`Game_map.jpg` 1:1!) & east-bank customs | **Tier 1** (`WoodenStoneBridge24`) | **`obelisk_deadwood` at `(82, 34)`**, moored skiff, reeds/boulders, overturned cart barricade & **active bridge ambush** (`[DEF-PACE-01]`); East-bank Customs Gatehouse replaces `OakWestBarb` |

#### C. Region 3: Valgard Highlands ("Високогір'я", Activated North/Central Plateau)
| POI / Beat | Coords `(X, Z)` | Footprint / Scale | Terrain Slot ("Why Here?") | Trail Connection | Environmental Story & Gameplay |
|---|---:|---|---|---|---|
| **H1. Highland Hermit Chapel & Old Order Quarry** | `(-265, -35)` | `32 × 28 m` | Tier-1/2 upland shelf (`Y = 5.5 m`) overlooking Ashgraves & Sea | **Tier 2** (`Loop C` climb from `CryptNW`) | Broken stone chapel nave, quarry stone blocks explaining Ashgraves/Oakhaven masonry, hermit shrine |
| **H2. Highland Timber Logging Camp (`POI01` promoted)** | `(-205, -105)` | `32 × 28 m` | Upland pine clearing below northern ridge | **Tier 2** (`Loop C`) + **Tier 3** skid-trail to `DWLodge` | Felled log stacks, saw-pit, 3 field tents, palisade, burned timber wagons |
| **H3. Northern Cliff Watchtower & Wind-Carved Vista** | `(-130, -145)` | `28 × 24 m` | High rocky promontory (`Y = 12.0 m`) | **Tier 2** (`Loop C` ridge trail) | Round stone watchtower, signal brazier, panoramic S/SE vista over Deadwood & Oakhaven, archer captain |
| **H4. Highland Tarn & Sunken Highland Barrow (`HighlandBarrow.tscn`)** | `(-65, -125)` / `(-120, -210)` | `30 × 28 m` + cave | Alpine tarn headwaters & cliff hollow (`Y = 12.0 m`) | **Tier 2/3** (`Loop C` + western Ash-Pine Ravine return) | Mountain tarn feeding `CreekPoints`, carved cave mouth → **`HighlandBarrow.tscn`** (Mini-Boss *Thane of the Grey Stone* + shortcut door) |
| **H5. Highland Gorge Bridge, Outrider Shelf & Old Quarry Cistern** | `(54, -46)` / `(135, -120)` | `34 × 30 m` | River gorge crossing **south** of `CragpassWardGate` & upland cistern | **Tier 2** (`Loop D` East Highlands Circuit) | Stone/timber gorge bridge (`Z ≈ -46`), Lower Outrider Camp (`Y = 5.5 m`), Shepherd's Burned Stead, flooded Order cistern & stone guardians |
| **H6. Highland Beacon Vista & Ash-Crowned Shrine** | `(165, -95)` / `(170, -165)` | `28 × 26 m` | High northern bluff (`Y = 12.5 m`) facing Oakhaven & Obsidian volcano | **Tier 2/3** (`Loop D` circuit back to Gorge Bridge) | Low `0.8 m` parapet vista overlooking Oakhaven & `Obsidian Necropolis`, Northern Timber Camp, Highland Mini-Boss (*Warden of the Fallen Watch*) |

#### D. Region 4: Asymmetric Oakhaven Bastion, Foothills & Obsidian Ridge
| POI / Beat | Coords `(X, Z)` | Footprint / Scale | Terrain Slot ("Why Here?") | Trail Connection | Environmental Story & Gameplay |
|---|---:|---|---|---|---|
| **16. Oakhaven Bastion (HUB)** | `(185, -4)` | **`>= 85 m` asymmetric tiered town** | River-confluence plateau (`CompoundPadSpec`) | **Tier 1** (`Plaza 0.78–1.00`) | Asymmetric outer walls (`concept_art/02`), market quarter, forge yard, upper keep terrace (`ElderOlgerd`), **`obelisk_oakhaven`** (`(174, -10)`), `LorePedestal_2` (`lore_2`), `Brann`, `Selena`, `Torin`, `StashChest` |
| **17. SW Crossing Guard Camp (`SWCross` expanded)** | `(157.6, 61.7)` | `22 × 20 m` | Terrace above SW river crossing | **Tier 1** (`Foothills`) | Guard tower, palisade, supply crates, `RoadSign_6` |
| **18. Order Field Hospital (`S3` + `lore_side_1`)** | `(126, 114)` | `30 × 26 m` | Fresh riverbank triage meadow south of SW Crossing | **Tier 2** (`Loop F-E` supply branch off `R5`) | **STORY BIBLE `S3`:** 3 large `FieldTent`s, medical cots/tables, bloody crates, brazier, **`lore_side_1`**, infected ghouls |
| **19. Standing Stones (`StStones`) & Foothill Crypt (`Foo3` expanded)** | `(96, 108)` & `(45.8, 127)` | `28 × 26 m` + `22 × 20 m` | Megalithic crossroads & roadside ridge alcove | **Tier 1/2** (`Loop F-W`) + **Tier 3** spur to `Foo3` | 6 standing spires (`RoadSign_7`); `Foo3` expanded from 2 props to `18+` props |
| **20. Ruined Sanctum (`POI11`) & Barrow Hill Watch-Fort (`POI12`)** | `(116, 138)` & `(142, 164)` | `26 × 24 m` + `28 × 26 m` | SE foothills river terrace & southern confluence hill | **Tier 2** (`Loop F-E` loop connecting Field Hospital → Sanctum → Barrow Hill → Catacombs) | Pillared cloister + statue altar (`POI11`); watchtower, crypt & fen vista overlooking Rotmire (`POI12`) |
| **21. Sunken Barrow (`POI10`) & Catacombs Forecourt** | `(11, 163)` & `(72, 174)` | `26 × 24 m` + `28 × 24 m` | Western foothills valley floor & cliffside siege camp | **Tier 2** (`Loop F-W`) | Mausoleum + `MiniBoss_BarrowReaver` (`POI10`); `CatSiege` + glowing cyan `CatacombsEntrance` → 3-wing `LostCatacombs.tscn` |
| **22. Rotmire Bank Shrine (`POI13`) & Fen Boardwalk (`Vista`)** | `(190, 87)` / `(242, 74)→(280, 80)` | `22 × 20 m` + `28 × 24 m` | Contaminated river bend / SE boardwalk past `RotmireSwampGate` | **Tier 3** path from `(170, 50)` for `(190, 87)`; **Tier 2** plank boardwalk behind gate | Teal runestones, bioluminescent mushrooms, straight plank boardwalk (`concept_art/04`) leading to `ZoneEntrance_Rotmire` |
| **23. Obsidian Ridge (`Vanguard`, `WarBastion`, `POI14`, `Rid3`, `Citadel`)** | `(255,-65)`, `(282,-90)`, `(262,-125)`, `(307,-128)`, `(344,-158)` | `20–32 m` each | Volcanic mountain switchbacks & ritual loop | **Tier 1** (`R7`) + **Loop G** (`POI14` Tier-3 volcanic loop rejoining `(314, -122)`) + **Tier 3** spur to `Rid3` | Merge `CampVanguard` into `Vanguard`; merge `Rid2` into `WarBastion`; expand `Rid3` (`1` altar → `20 m` ash shrine w/ `16+` props); `NecropolisEntrance` → `ObsidianNecropolis.tscn` |

---

## 6. Performance & CC0 Modular Asset Budget (`M_PERF` Guardrails)

### 6.1 Verified Performance Baseline vs. Target (`RTX 2060`, `1920×1080`, Forward+)
All new and reworked zones MUST enforce these guardrails to keep the **`1,080 × 720 m`** overworld at **`>= 60 FPS` VSync / `>= 100 FPS` uncapped**:

| Metric / Setting | Legacy Bottleneck (Banned) | Mandatory Standard |
|---|---|---|
| **Terrain Mesh & NavMesh Chunking** | Monolithic `TerrainMesh` + monolithic `NavigationRegion3D` | **`24 × 180×180 m`** frustum-culled terrain tiles + **`6 × 360×360 m`** `NavigationRegion3D` (`filter_baking_aabb`, `border_size = 4.0 m`) |
| **MultiMesh Tree / Foliage Mesh** | `259,499` tris/tree (`159.4 MB` `.res`) | **`<= 450 tris`** per MultiMesh tree/shrub (`104–402 tris` KayKit/Kenney); `cull_mode = 0` |
| **Repeated Props (`SwampTree`, Boulders, Spires)** | `140,032` tris/tree, `66,122` tris/boulder | **`< 1,500 tris`** per placed prop (`<= 1,000 tris` target; `chest_gold` at `1,568 tris` rare unique chest exception) |
| **Focal Hero Landmarks** (`OakhavenKeep`, `gothic_statue`) | Unbounded raw scans | Max **`<= 2` instances/zone**, never in MultiMeshes |
| **Spatial Chunking & Culling** | Map-wide `MultiMesh` with `vis_end = 0` | **`60 × 60 m` grid chunks** (`18 × 12`) + `visibility_range_end` (`trees: 110–135 m`, `boulders/spires: 65–70 m`, `bushes/reeds: 50–55 m`, `weeds/ferns: 35–50 m`), clutter `cast_shadow = 0` |
| **Anti-Aliasing & Shadows** | `msaa_3d = 2`, `soft_shadow_filter_quality = 3`, 4 splits @ `85 m` | `msaa_3d = 0`, `screen_space_aa = 1` (FXAA), `soft_shadow_filter_quality = 1`; `directional_shadow_mode = 1` (2 splits), `directional_shadow_max_distance = 52.0` |
| **Post-FX, Fog & Lights** | Overworld `ssao_enabled = true`; tight `92 m` fog | Overworld `ssao_enabled = false`, `glow_enabled = true`, `tonemap_mode = 4` (AgX), `fog_depth_end = 125–145 m`; `OmniLight3D` `distance_fade_enabled = true` (`begin = 26 m, length = 8 m`, `shadow_enabled = false`) |
| **Enemy Hibernation** | 120 active AI/skinning ticks map-wide | Non-boss enemies hibernate **`> 45–50 m`** (`wake <= 42 m`, `hide > 55 m`, wake on damage/burn/stun/stagger); **bosses exempt** |
| **Target Frame Rate (RTX 2060)** | `1.59–6.69 FPS` | **`>= 60 FPS` VSync / `>= 100 FPS` uncapped**, `<= 1,100` draw calls, `<= 1.8M` primitives |

### 6.2 Approved CC0 Modular Asset Kits, Layer-5 Collision & Grounding
- **Approved Kits (`docs/ASSET_CREDITS.md`):** `Kenney Nature Kit` (`tree_dead_large/medium/small`, `tree_detailed_dark`, `rock_largeA/B`, `rock_tallA`, `log`, `stump_old`, `plant_bushDetailed`, `grass_large`, `cliff_*`), `KayKit Halloween Bits`, `Kenney Graveyard Kit`, `Kenney Castle Kit`, `Kenney Fantasy Town Kit`, `KayKit Dungeon Remastered`, `Asset Quest Mushrooms` (`182–412 tris`), `moss_01/parts`, and 30 `ambientCG` / `Poly Haven` 1K PBR texture sets.
- **Banned Assets:** `tree_pineTallA_detailed`, `tree_pineRoundA`, bare `tree_oak_dark` / `tree_tall_dark` along visible roadsides, raw un-decimated Poly Haven scans (`rock_moss_set_01/02`, `wooden_barrels_01`, `wine_barrel_01`, `wooden_crate_02`, `stone_fire_pit`, `wooden_axe_02`, `dead_tree_trunk_02`, `boulder_01`), and `cull_mode = 2` legacy foliage MultiMeshes.
- **Grounding & Layer-5 Collision Invariants:**
  - Every prop and MultiMesh instance samples `TerrainBuilder.SampleHeight(x, z)` across its footprint (`-0.08 m <= dy <= +0.04 m`; failure threshold `|dy| > 0.10 m`).
  - Every solid prop carries a `StaticBody3D` on **Physics Layer 5 (`"Walls"` = bit `16`)**—NOT Layer 1 `"Ground"`, so `HeroController.CombatRaycastMask = 13u` (`Layers 1|3|4`) never hits false walls—and bakes into `NavigationMesh` via `StaticColliders` (`GROUPS_WITH_CHILDREN`).
  - All bridges (`WoodenStoneBridge14`, `WoodenStoneBridge24`, `Highland Gorge Bridge`, `SW Foothills Crossing`) and boardwalks pass live `CharacterBody3D` multi-lane traversal with `0` snags (`max_dy <= 0.05 m`).
- **New `RoadSign.tscn` (`< 300 tris`):** `halloween/post.gltf` + plank signboard (`Planks023A`) + Layer-5 (`16`) collider + `Label3D` (`no_depth_test = false`, culled at `22 m`).

---

## 7. Critic Acceptance Checklist (16 `DEF-*` Items — Mandatory Before Cluster Pass)

Every item below from the Critic-Playtester audit (`o20_council_4_critic_playtester`) MUST pass verification before cluster decoration begins:

### A. Dead Voids & Empty Plateaus
- **[DEF-VOID-01] Northern/Central Dead Plateau:** Eliminate the empty northern/central basin by building the **3-Tier Valgard Highlands ("Високогір'я")** (`H1–H6`, Highland Tarn, Gorge Bridge, Vistas, `HighlandBarrow.tscn`) with looped trails linking NW Crypts, Deadwood North, Watchtower Garrison, and East Highlands.
- **[DEF-VOID-02] Central Divide Empty Bowls:** Remove artificial `RidgeDelta` donut walls around `(-95, 15)` & `(-200, 115)`; convert into traversable wooded hollows and natural stepped spurs with side paths.
- **[DEF-VOID-03] Southern Strip & SE Corner Voids:** Fold southern (`Z > 185`) and SE fringes (`X > 180, Z > 80`) into looped foothills/riverbank POIs (`Drowned Mill POI05`, `Sunken Barrow POI10`, `Barrow Hill POI12`) or pull playable rims cleanly inward to `58°–75°` cliffs.
- **[DEF-VOID-04] Overall Density Gate:** Reduce empty `30×30 m` grid cells from `75.0%` to **`< 15%`** (and `< 10%` empty `12×12 m` cells on open playable routes per `WORLD_DENSITY_DIRECTIVE.md`), excluding impassable outer cliffs/deep water.

### B. Off-Road Camps, POI Logic & Terrain Bowls
- **[DEF-PATH-01] Zero Orphaned POIs:** Connect **100%** of camps, ruins, shrines (`POI01, 02, 04, 05, 06, 10, 11, 12, 13`, `Vista_Rot`, `Watchtower`, `Obelisks`, `LorePedestal_*`, `Ashbloom_1..5`, and all 4 `STORY_BIBLE_ACT1.md` POIs) to the 3-tier road network (`nearest_road_dist <= 8 m`, target `<= 5 m`) with visible breadcrumbs.
- **[DEF-LOGIC-01] Fix Illogical POI Placement & Naming:** Move `POI05_DrownedMillstone` to the Ashgraves Creek bank (`(-104, 162)`) with a waterwheel; promote `POI06` to *Deserters' Gallows* (`(-128, 128)`) on a road-facing bluff; replace `DWSouthInn`'s forest castle tower with a Burned Coaching Stop; replace redundant `OakWestBarb` with a Bridgehead Customs Gate; give every camp a distinct environmental story (no cloned tent+palisade rectangles).
- **[DEF-TERRAIN-01] Ban Circular "Crater Bowls":** Delete all 29 radial `PlateauSpec` crater cutouts (`CryptNW`, `Stalker Glade`, `CragGuard`) in favor of `TerraceShelfSpec` and `CompoundPadSpec` (`slope <= 15°` road-side blending).

### C. Pacing Gaps & Closed Return Loops
- **[DEF-PACE-01] Max Empty Travel Gap `<= 15–20 s` (`15–30 s` Node-Corridor-Node):** Turn **Main River Bridge (`(102, 34)`)** into a contested *Titan Quest*-style bridgehead (cart barricade, moored boat, boulders/reeds, active ambush); eliminate all `38–65 m` enemy-free stretches along `Cragpass`, `Rotmire`, and `Obsidian Ridge`.
- **[DEF-LOOP-01] Eliminate Dead-End Spokes via Closed Loops:** Connect `Deadwood Stalker Glade`, `Highlands`, `Catacombs Foothills`, and `Obsidian Ritual Circle` into **Closed Loops A–G** (plus `HighlandBarrow.tscn` shortcut door), eliminating `> 40 m` unlooped backtracks.

### D. Invisible Walls & Waterway Integrity
- **[DEF-WALL-01] Remove `South/North/West/EastRimObstacle` Nav-Blocks:** Delete all `16.5–18 m` inward `NavigationObstacle3D` strips (`ValgardOverworld.tscn:6625-6651`) and seal edges with `58°–75°` cliffs, deep water, and dense Layer-5 tree/rock massifs.
- **[DEF-WALL-02] Fix `RiverWaterColliders` & Abrupt River Dead-Ends:** Replace flat-bank `RiverWaterColliders` air-walls (`Y = 20.0`) with steep rock-lined riverbanks; connect `CreekPoints[0]` to the **Highland Tarn** headwaters and `EastRiverPoints[0]` to a visible **eastern mountain spring/waterfall**.

### E. Scale & Compound Authenticity ("No Small Locations")
- **[DEF-SCALE-01] Expand All `<= 25 m` Micro-Plateaus & Symmetrical Boxes:**
  - Expand `Awakening` into `>= 60 m` **Ashgraves Barrow Grounds**;
  - Remove the highway bisecting `Ashgraves Cemetery` and build a **`>= 65 × 55 m`** organic multi-terrace fenced cemetery-yard;
  - Expand `Ruined Abbey` to **`>= 45 × 40 m`** (nave + courtyard + cloister);
  - Replace the `10 m` Watchtower pad with a **`>= 45 m` Watchtower Garrison Fort**;
  - Break `Oakhaven Bastion` out of its rigid `81 m` octagon into an **asymmetric, tiered fortified town (`>= 85 m`)** with market, forge, upper keep, and lived-in clutter; eliminate all `1–5` prop micro-pockets (`Rid2`, `Rid3`, `Foo2`, `Foo3`, `CampVanguard`).

### F. Sightlines, Lighting & Player Orientation
- **[DEF-SIGHT-01] `HeroSpawn` Awakening Framing:** Embed **Prologue Tower-in-Cliff exit ruins** into the NW/W cliff behind the hero; Frame 1 (`52°` pitch) cleanly shows the NE barrow arch, warm lantern pools, unclipped `RoadSign_1`, and distant Abbey/Highland silhouettes.
- **[DEF-SIGHT-02] Crossroads & Fork Readability:** Place `RunicObelisk`s (`obelisk_ashgraves`, `obelisk_deadwood` at `(82, 34)`, `obelisk_oakhaven`) and `RoadSign`s at visual focal triangles (never clipped on viewport edges) with biome-coded light accents.
- **[DEF-SIGHT-03] Highlands & Citadel Horizon Visibility:** Lower/remove inner `RidgeDelta` walls blocking north/NE sightlines; step elevation up toward the Highlands & Obsidian Ridge and set `fog_depth_end = 125–145 m` so distant spires read clearly.
- **[DEF-LIGHT-01] Fix Pitch-Black Canyon & Entrance Shadows:** Lift valley shadow fill/ambient light and place warm/cyan architectural rim lights at `CatacombsEntrance`, `Abbey`, and `Obsidian Ridge` so cave mouths and enemy silhouettes never vanish into black polygons.

---

## 8. Phased Implementation & Verification Protocol

1. **Step 1 — Macro-Plan & Terrain/Trail Foundation (`TerrainBuilder.cs`, `terrain_overworld.gdshader`, `TestArena.cs`):**
   - Implement `1,080 × 720 m` chunked terrain (`24 × 180×180 m` tiles) & `6 × 360×360 m` `NavigationRegion3D`s (`filter_baking_aabb`, `border_size = 4.0 m`), `TerraceShelfSpec`, `CompoundPadSpec`, stepped macro-terraces, `RoadTier` (`v_splat.r` bands), Highland Tarn/Cascade/Brook & EastRiver springs, and `58°–75°` perimeter cliffs (`0` `RimObstacle` or `RiverWaterColliders`).
2. **Step 2 — POI Relocation, Story Bible Act I & Prologue Tower-in-Cliff (`ValgardOverworld.tscn`, `QuestManager.cs`, `EmberGate.cs`, `ZoneEntrance.cs`, `GameManager.cs`):**
   - Relocate `obelisk_deadwood` to `(82, 34)`, build Highlands `H1–H6` + `HighlandBarrow.tscn` mouth, place all 4 `STORY_BIBLE_ACT1.md` POIs, merge/expand all micro-POIs, enforce all 5 overworld gates + `RegionTrigger` bounds, and build Awakening Tower-in-Cliff framing.
3. **Step 3 — Cluster Decoration, Art-Director Review & Replication:**
   - Apply the 40–60 vignette cluster library (`< 10%` empty `12×12 m` cells on open ground, `< 15%` empty `30×30 m` map-wide), verify **all 16 `DEF-*` items**, run offscreen `1920×1080` captures (`--headless` / `--audio-driver Dummy`, zero visible windows), verify **`>= 60 FPS` VSync / `>= 100 FPS` uncapped** on RTX 2060, `0` floaters (`|dy| <= 0.10 m`), `0` bridge snags (`max_dy <= 0.05 m`), and `0` gate bypasses before replicating to `LostCatacombs.tscn`, `Act2_Cragpass.tscn`, `Act3_Rotmire.tscn`, and `ObsidianNecropolis.tscn`.
