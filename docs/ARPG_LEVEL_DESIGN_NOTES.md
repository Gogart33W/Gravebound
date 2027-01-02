# ARPG Level-Design Research Digest (`docs/ARPG_LEVEL_DESIGN_NOTES.md`)

> **Status:** Authoritative Level-Design Reference for `ValgardOverworld.tscn` & Regional Stages  
> **Synthesized From:** 4-Agent Map Design Council (`o20_council_1_lead_designer`, `o20_council_2_cartographer`, `o20_council_3_trails_poi`, `o20_council_4_critic_playtester`)  
> **Reference Benchmarks:** *Titan Quest* (Iron Lore), *Grim Dawn* (Crate Entertainment), *Diablo* / *Diablo IV* (Blizzard), *Elden Ring* (FromSoftware), and Godot 4 Isometric Navigation Best Practices  
> **Target Bar:** 50–80 minutes per region (`Act I >= 2–2.5 hours`), zero empty voids, zero orphaned POIs, zero invisible walls, `>= 60 FPS` on RTX 2060 (`1920×1080`).

---

## 1. Purpose of This Document

Before placing prop clusters or polishing textures, every region in Gravebound must be engineered around proven isometric ARPG spatial principles. Random prop scattering on heightmap noise creates the "empty bowl with disconnected islands" failure mode; handcrafted geography organized into hubs, corridors, loops, stepped terraces, and legible path tiers creates an authentic *Titan Quest* / *Grim Dawn* world.

This digest records the shared methodology applied in `docs/WORLD_DESIGN.md`.

---

## 2. Core ARPG Spatial Patterns

### 2.1 Hub and Spoke (Macro-World Rhythm)
- **Principle:** A fortified safe haven (`Oakhaven Bastion`) anchors quests, merchants, stash, and fast-travel obelisks at the center of the world's river confluence. Distinct thematic spokes radiate outward (*West:* Ashgraves & Deadwood; *North:* Valgard Highlands & Cragpass; *South:* Oakhaven Foothills & Lost Catacombs; *SE:* The Rotmire; *NE:* Obsidian Ridge & Necropolis).
- **Why It Works:** Players push outward along a spoke, clear a major dungeon/boss milestone, and return via closed loops or obelisk fast-travel to sell loot, upgrade gear, turn in quests, and unlock the next spoke—breaking linear hallway fatigue while keeping macro-navigation intuitive.

### 2.2 The Golden Path (Critical Narrative Spine)
- **Principle:** Every region has an unmistakable primary road/river/bridge axis driving the critical quest forward (`Awakening Barrow → Crossroads → Cemetery → Ruined Abbey → Creek Bridge → Deadwood Convoy → Watchtower → Main River Stone Bridge → Oakhaven Bastion → Foothills → Lost Catacombs`).
- **Natural Corraling:** Rather than boxy arena walls or invisible blockers, the Golden Path is framed by believable geography: cliff escarpments, river gorges, dense deadwood thickets, and fortified gatehouses.

### 2.3 Breadcrumbing (Subconscious Visual & Narrative Guidance)
- **Lighting Contrast:** Warm amber `LanternPost` / `BrazierFlame` pools spaced every `28–38 m` cut through cool blue-grey atmospheric mist (`concept_art/01_ingame_target_deadwood_road.jpg`), guiding the eye along the Golden Path without HUD arrows.
- **Color-Coded Detours:** Distinct secondary light hues silently identify optional content:
  - **Cyan runes:** Order `RunicObelisk`s, `LorePedestal`s, and `Lost Catacombs` approaches.
  - **Charred ember / ash glow:** `Ashbloom` burned alcoves and `Obsidian Ridge`.
  - **Bioluminescent teal:** `Rotmire` corruption spurs.
- **Narrative Hooks & Minimap Painting:** A dying NPC, overturned convoy wagon, or ruined roadside shrine just off the road pulls the player onto an optional branch, while fog-of-war perimeter shapes reward completing the loop back to the spine.
- **Architectural Signposting:** Readable `RoadSign.tscn` signposts stand at every 3-way fork (never blocking the road center), and gate arches straddle compound thresholds cleanly within the isometric viewport.

### 2.4 The Rule of Three (Choice & Structural Escalation)
- **Three-Beat Regional Arc:** Every region and dungeon follows a 3-stage escalation:
  1. *Approach / Skirmish* (establish biome & enemy archetype),
  2. *Escalation / Fork* (introduce elevation, optional loop, or story dilemma),
  3. *Climax / Boss or Gate* (landmark battle, shard/quest milestone, or vista reveal).
- **Maximum Three-Way Forks:** At major intersections (`Ashgraves Crossroads`, `Watchtower Junction`, `SW Foothills Crossing`), present at most **three clear choices**:
  1. *Golden Path Forward*,
  2. *Elevated/Forest Exploration Loop*,
  3. *Side Dungeon / High-Risk Shrine*.
- **Triad Quest Clustering:** Story beats group naturally in threes (3 Story Bible camps along the Foothills route; 3 wings inside `LostCatacombs.tscn`; 3 Chalice Shards across the campaign).

### 2.5 Pacing: 15–30s Node-Corridor-Node Cadence
- **Compression & Expansion (*Grim Dawn* / *Elden Ring*):** Alternate **Corridors** (`45–75 m` / `~15–20 s` of narrow, funneling travel with 1 ambush pack between cliff or tree walls—ideal for isometric click-to-move and AoE combat) with **Nodes** (`20–40 m+` / `20–35 s` combat arenas, walled compounds, camps, bridges, or vistas).
- **Anti-Bloat Threshold:** At `HeroController.MoveSpeed = 5.0 m/s`, players must encounter a meaningful combat beat, environmental vignette, or landmark **every 15–30 seconds** (`<= 75–100 m` max gap between major beats, zero `> 20 m` featureless road stretches, and zero `> 38–65 m` enemy-free dead walks).
- **Focal Reveal on Exit:** Emerging from a tight ravine or forest corridor must immediately frame a high-contrast **Focal Point** (bridgehead obelisk, fortified gate, watchtower beacon) or **Vista Overlook**.

### 2.6 Closed Return Loops (Zero "Empty Walk of Shame")
- **Principle:** *Titan Quest* and *Grim Dawn* draw their harshest playtest criticism when side spokes terminate in long dead-ends forcing players to walk backward through cleared ground.
- **Gravebound Rule:** Every optional branch (`> 40 m`) MUST either:
  - **Loop back** into the Golden Path further ahead (e.g., *NW Crypts Loop*, *Ashgraves South Millstone/Gallows Loop*, *West & East Highland Circuits*, *Foothills East/West Loops*, *Obsidian Ritual Loop*), OR
  - Terminate in a **compact side dungeon with an internal shortcut back to the entrance** (`HighlandBarrow.tscn`) or a **discovered `RunicObelisk`**.

---

## 3. Terrain, Camera & Navigation Architecture

### 3.1 Stepped Plateaus, Cliff Seams & Zero Circular Craters
- **Why Radial `PlateauSpec` Fails:** Flattening an unwarped circle (`Distance(p, center) < R`) inside rising hillsides carves artificial 360° "cookie-cutter" craters (`ov_04_nw_crypts`, `ov_07_stalker_glade`), while narrow `4.5–6.0 m` `RidgeDelta` berms read as extruded clay sausages (`media_1798847941244_8d991da8.jpg`).
- **Solution — Three Geological Primitives:**
  1. **`TerraceShelfSpec` (Open-Fronted Hillside Shelf):** Projects coordinates onto `(FrontDir, RightDir)` with domain-warped edges. Blends smoothly downslope (`SkirtFront = 12–22 m`, `<= 15°`) into the approach road while rising steeply behind (`SkirtBack = 5–9 m`, `35°–55°`) clad in `Rock064` triplanar cliffs + `cliff_large_rock` / `cliff_half_rock` meshes.
  2. **`CompoundPadSpec` (OBB Architectural Pad):** Signed-distance oriented box matching walled compounds (`Cemetery`, `Ruined Abbey`, `Oakhaven Bastion`) with domain-warped corners and wide `10–16 m` skirts.
  3. **Stepped Geological Macro-Terraces:** Soft quantized tiering (`stepHeight = 3.5 m`) on off-road slopes creates *Grim Dawn*-style flat ledges separated by `28°–42°` rocky risers (`Rock064` auto-trigger below `v_world_normal.y < 0.88`).

### 3.2 Camera-Safe Asymmetry & Vistas (`IsoCamera.YawDegrees = 45°`)
- **Camera Geometry:** `IsoCamera` sits **SE (`+X, +Z`) looking NW (`-X, -Z`)** at `20°–52°` pitch with collision boom pull-in against Layer 1 (Ground) and Layer 5 (Walls).
- **Asymmetric Cliff Rule:** Tall `+10..25 m` mountain scarps, fortress walls, and cave mouths belong on the **NW / N / W (`-X, -Z`)** backdrop; SE (`+X, +Z`) edges must step down or use low parapets (`<= 0.8–1.2 m`) and riverbanks so the camera never collides behind the hero or hides combat in black walls.
- **Vista Framing:** Elevated Highland overlooks (`Y = 12.0–12.5 m`) face S/SE toward `Oakhaven Bastion` and `Main River`, or NE toward the volcanic `Obsidian Necropolis`, with `fog_depth_end` raised to `125–145 m` so distant landmarks read clearly.

### 3.3 Natural Boundaries (Zero Invisible Walls)
- **Slope Physics Lock:** `Hero.tscn` (`floor_max_angle = 48°`), `EnemyAI`, `BossController`, and `NavigationMesh.AgentMaxSlope = 45°` naturally stop climbing above `48°`.
- **Perimeter & Gate Seals:** Enforce **`58°–75°` terraced rock scarps** clad in Layer-5 (`16`) `cliff_large_rock` meshes (`>= 2.0 m` overlap at gate flanks), dense `SolidTreeAndBoulderColliders` thickets, and deep impassable riverbeds (`water_y = -0.45 m`, bed `-1.55 m` with steep rocky banks).
- **Banned Legacy Blockers:** Delete inward `NavigationObstacle3D` strips (`South/North/West/EastRimObstacle`) and flat-bank `RiverWaterColliders` air-walls.

### 3.4 Scale & Godot 4 Chunked Navigation (`1,080 × 720 m` at `>= 60 FPS`)
- **Overworld Footprint:** Expanding `ValgardOverworld.tscn` from `780 × 501 m` to **`1,080 × 720 m` (`2.0×` surface area)** with activated **Valgard Highlands** and dedicated regional stages (`HighlandBarrow.tscn`, 3-wing `LostCatacombs.tscn`, `Act2_Cragpass.tscn`, `Act3_Rotmire.tscn`, `ObsidianNecropolis.tscn`) yields **`~4,100–4,450 m` Act I traversal (`2.5–3.5 hours`)** and **`~6.0–7.5+ hours` full campaign**.
- **Godot 4 Chunking Rules:**
  - Split `TerrainMesh` into **`6 × 4 = 24` frustum-culled `180 × 180 m` tiles** (`GridStep = 1.5 m`), keeping visible terrain triangles (`~115k–173k`) at or below single-mesh cost.
  - Split `NavigationRegion3D` into **`3 × 2 = 6` `360 × 360 m` chunks** configured with **`filter_baking_aabb`**, **`border_size = 4.0 m`** (multiple of `cell_size = 0.5 m`), and `ParsedGeometryType.StaticColliders` (`GROUPS_WITH_CHILDREN`), baking `< 1 s` per chunk with seamless cross-chunk pathing.
  - Preserve `60 × 60 m` MultiMesh foliage chunks (`visibility_range_end = 110–135 m`) and enemy hibernation (`> 45–50 m`).

---

## 4. 3-Tier Path Hierarchy & Slot-Logic POIs

### 4.1 Three Visually Distinct Trail Tiers (`RoadTier` + `v_splat.r`)
A single uniform grey road shader destroys spatial hierarchy. Encode four cleanly separated `v_splat.r` bands in `terrain_overworld.gdshader` (requiring **zero extra texture samplers**):

| Tier | `v_splat.r` Range | Core / Skirt Width | Surface & Trenching | Guiding Props & Rhythm |
|---|---|---:|---|---|
| **Plazas / Courtyards** | `0.78 – 1.00` | Compound OBB | Full `PavingStones` / `cobble_patch` (`0.66–0.92`) with mossy wall-skirt breakup; flush `|dy| <= 0.05 m` | Central fountains, obelisks, banners, market stalls |
| **Tier 1: `MainRoad`** | `0.62 – 0.76` | `3.8 m` core / `5.4 m` skirt | Cobble wheel-tracks (`0.38–0.78`) + packed dirt shoulders; subtle `-0.08 m` crown/rut; `85%` moss suppression | `LanternPost` every `28–35 m`, `RoadSign` at forks, stone bridges |
| **Tier 2: `SecondaryTrail`** | `0.40 – 0.58` | `2.4 m` core / `3.4 m` skirt | Packed dirt & fine gravel (`cobble_patch <= 0.08–0.10`), warped edges, `-0.04 m` cart rut; `75%` moss suppression | Stone cairns, mileposts, or single low torches every `40–55 m` |
| **Tier 3: `Footpath`** | `0.18 – 0.34` | `1.4 m` core / `1.95 m` skirt | **Cobble-free (`cobble_patch = 0.0`)** patchy trampled earth letting grass/moss peek through (`45–60%` moss suppression); `0 m` trenching | Environmental breadcrumbs (`15–30 m` sightline): blood trails, broken wheels, skull stakes, toppled stones |

### 4.2 Terrain-Slot Logic ("Why Here?") & Environmental Storytelling
Every POI, ruin, shrine, and quest pickup must satisfy two invariants:
1. **Why Here? (Terrain & Historical Slot):**
   - *River Ford / Confluence* → Stone bridgehead tollhouse, moored skiff, customs gatehouse, or downstream watermill (`POI05` moved from dry hill to Ashgraves Creek bank).
   - *Tight Wooded Bend* → Wrecked merchant/military convoy ambush (`DWRaider` → *Abandoned Convoy + Garret*).
   - *Elevated Spur / Promontory* → Garrison watchtower, signal beacon, or execution bluff (*Deserters' Gallows* overlooking Abbey & Creek Bridge).
   - *Alpine Tarn / Cliff Scarp* → Quarry supplying stone for Oakhaven/Cemetery, spring-fed cascade, or sunken barrow cave (`HighlandBarrow.tscn`).
   - *Riverbank Meadow Behind Hub* → Military triage camp near fresh water (*Order Field Hospital + `lore_side_1`*).
   - *Ash-Scorched Alcove / Root Hollow* → `Ashbloom_1..5` shrines, *Martin's Cabin* (`(-92, 42)`), or `Deadwood Stalker Glade`.
2. **How to Reach It? (Zero Orphaned POIs):**
   - Every camp, crypt, shrine, `LorePedestal`, and `Ashbloom` node MUST sit directly on a Tier 1, Tier 2, or Tier 3 path (`nearest_road_dist <= 8 m`, target `<= 5 m` inside a connected terrace pad) and maintain a substantial footprint (`>= 18–28 m` minor POIs; `>= 35–65 m` major compounds; **zero** `1–5` prop micro-pockets).

---

## 5. Playtest Reference Benchmarks (*Titan Quest*, *Grim Dawn*, *Diablo*)

| Benchmark Dimension | *Titan Quest* / *Grim Dawn* / *Diablo* Standard | Gravebound Target Metric |
|---|---|---|
| **Playfield Utilization** | No empty flat bowls; every highland/valley holds patrols, ruins, vistas, or caves | Empty `30×30 m` cells **`< 15%`**; empty `12×12 m` open cells **`< 10%`** |
| **Landmark Scale & Authenticity** | Asymmetric, multi-tier villages (`Helos`), enclosed cemeteries, contested bridges (`tq_ref_1..4`) | Asymmetric tiered `Oakhaven` (`>= 85 m`), non-bisected `Cemetery` (`>= 65×55 m`), `Abbey` (`>= 45×40 m`), `Watchtower Garrison` (`>= 45 m`), contested `Main River Bridge` |
| **Pacing & Encounter Rhythm** | `15–30 s` between beats; zero `> 40 s` empty walks | Max empty gap `<= 15–20 s`; `0` enemy-free `40–65 m` gate approaches |
| **Backtracking Elimination** | Closed loops, valley switchbacks, dungeon exit doors, riftgates | Loops **A–G** across overworld + `HighlandBarrow` shortcut + 7/7 `RunicObelisk`s |
| **Start & Horizon Sightlines** | Immediate story context behind spawn + iconic horizon ahead | Cliff-embedded Prologue Tower ruins behind `Awakening` + unclipped `RoadSign_1` + Abbey/Highland silhouettes ahead |
| **Boundary Integrity** | Cliffs, deep water, dense woods — zero air-walls | `0` `RimObstacle` strips, `0` shoreline `RiverWaterColliders`, `0` abrupt river clip ends |
