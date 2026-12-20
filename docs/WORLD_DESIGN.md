# Gravebound — Whole-World Design & Reference Zone Blueprint

> **Status:** Authoritative World Architecture & Level Design Blueprint (`feat/m5-seamless-world`)  
> **Ground Truth:** `assets/ui/Game_map.jpg` • `docs/LORE_AND_STORY.md` • `docs/GAME_DESIGN_DOCUMENT.md` • `docs/ASSET_CREDITS.md` • `.agents/teamwork/concept_art/01..04*.jpg`  
> **Target Bar:** *Titan Quest* / *Grim Dawn* visual cohesion, linear act progression, logical environmental storytelling, and `>= 60 FPS` (`>= 100 FPS` uncapped) on an RTX 2060 laptop GPU.

---

## Executive Summary (Quick Skim)

1. **Shift from one cramped box to a Titan Quest-style world chain:** Replace the single `520×360 m` overworld (`~1.1 min` walk from spawn to hub) with a **5-stage linear chain of connected regional scenes** linked by automatic walk-through `ZoneEntrance` passages and **7 Runic Obelisks**. Total winding path length scales to **`~3,800–4,200 m`** (`2+ hours` core campaign / `5–10 hours` full completion), while keeping each loaded scene fast (`113–177 FPS` verified on RTX 2060).
2. **1:1 Parity with `assets/ui/Game_map.jpg`:** Every region, road, river, bridge, and landmark drawn on the parchment map—including the **Deadwood river-bridge obelisk**, **The Whispering Woods & Cragpass**, and **The Rotmire**—maps directly to playable scenes, `RegionTrigger` volumes, `WorldMapUI` hotspots, and `ObeliskUI` destinations (**7/7 obelisks**).
3. **True Linear Progression & Story Gates:** A Level 1 hero can no longer wander past Oakhaven straight into `The Lost Catacombs`, `Cragpass`, `The Rotmire`, or `Obsidian Ridge`. Five physical, lore-explained gates (`Oakhaven South Postern`, `NW Cragpass River Ward`, `SE Rotmire Swamp Gate`, `NE ObsidianPassGate`, `NecropolisEntrance`) unlock strictly through quests and boss/shard milestones, guided by road signs and lantern sightlines.
4. **Logic, Grounding & Zero Walk-Through Solids:** Every arch, fence, crypt, wrecked cart, and shrine exists for a story reason from `LORE_AND_STORY.md`—no sideways arches in intersections, no floating fences in bare dirt, no agricultural fields, zero floating/buried meshes (`|dy| <= 0.10 m`), and Layer-5 (`Walls`) colliders + `NavigationObstacle3D` carving on every solid prop.
5. **Reference Zone #1 First:** Build and visually verify **`The Ashgraves → Deadwood Road → Oakhaven Approach`** (~950–1,050 m winding route across 10 story beats) with live gameplay-camera walk-throughs, screenshots, and FPS benchmarks before replicating the recipe to Zones 2–5.

---

## 1. World Vision, Scale & Travel Time Budget

### 1.1 Why the Previous Single-Scene Overworld Failed
In the current `ValgardOverworld.tscn` (`scripts/world/TerrainBuilder.cs:10-16`), the entire continent of Valgard was compressed into a `520 × 360 m` grid:
- At `HeroController.MoveSpeed = 5.0 m/s` (`6.0 m/s` under `Skill_OrdersCry`), the main Awakening → Oakhaven road (`333.2 m`) took **`66.6 s` (`1.11 min`)**, Oakhaven → Lost Catacombs (`159.2 m`) took **`31.8 s`**, and Oakhaven → Obsidian Necropolis (`177.6 m`) took **`35.5 s`**.
- Cramming 7 distinct biomes into one `520 × 360 m` rectangle forced landmarks within sight of each other, squeezed out winding exploration routes, and caused a `248.86M`-triangle MultiMesh bottleneck (`~2 FPS` before `M_PERF` fixes).

### 1.2 Titan Quest-Style Connected Regional Architecture
Rather than stretching one giant `2 km × 2 km` terrain scene (which slows down `NavigationMesh` baking, bloats memory, and blurs biome lighting), Valgard is organized as a **seamless chain of regional open-world scenes and multi-wing dungeons**:
- **Zero click-to-teleport zone doors:** Adjacent regions and dungeon mouths connect via automatic walk-through `ZoneEntrance` triggers (`scripts/world/ZoneEntrance.cs`) placed naturally at gates, mountain passes, bridges, and cavern portals.
- **Per-scene bounding & performance safety:** Each open-world region scene covers roughly `550–850 m` along winding switchbacks, valleys, and side glades so every active scene stays within the verified RTX 2060 budget (**`113–140 FPS` overworld / `173–177 FPS` dungeons**).
- **World-map fast travel:** Discovered `RunicObelisk`s allow instant return to Oakhaven Bastion or any unlocked milestone via `ObeliskUI` or `WorldMapUI` (`M`).

### 1.3 Scale, Path Length & Play-Time Budget (`~3,800–4,200 m` Total)

| Stage / Scene | `Game_map.jpg` Regions Covered | Winding Path + Side Loops | Pure Sprint (`5 m/s`) | Core Campaign Playtime | Full Exploration (Side POIs, Bounties, Loot) |
|---|---|---:|---:|---:|---:|
| **Stage 1 (Ref Zone #1):** Act I-A Overworld | `The Ashgraves` → `Deadwood Forest` Edge → `Oakhaven Bastion` | **~950–1,050 m** | ~3.3 min | 25–35 min | 45–60 min |
| **Stage 2:** Act I-B Foothills + Dungeon 1 | `Oakhaven Foothills` + `The Lost Catacombs` (3 wings + Boss) | **~950 m** (`~600 m` + `~350 m`) | ~3.2 min | 35–45 min | 60–90 min |
| **Stage 3:** Act II Highlands | `Deadwood Deep` → `The Whispering Woods & Cragpass` + `Cragpass Tower` | **~1,000 m** | ~3.3 min | 35–45 min | 60–90 min |
| **Stage 4:** Act III Fens | `The Rotmire` (raised boardwalks, islands, `Rotmire Sanctum`) | **~800 m** | ~2.7 min | 30–40 min | 60–90 min |
| **Stage 5:** Finale Ascent + Dungeon 2 | `Obsidian Ridge` + `The Obsidian Necropolis` (courtyard, rift, sanctum) | **~1,000 m** (`~700 m` + `~300 m`) | ~3.3 min | 30–45 min | 60–90 min |
| **TOTAL CAMPAIGN** | **All 7 Map Regions + 2 Major Dungeons** | **~3,800–4,200 m** | **~13–15 min** | **~2.5–3.5 hours** | **~5–7+ hours** *(~8–10 h w/ replay/gear)* |

*(Note: Core campaign time accounts for combat packs, elite mini-bosses, NPC/quest dialogue, inventory/gear upgrades, lore reading, and boss fights; full completion includes optional crypts, hunter camps, bounty hunts, chest caches, and gear farming.)*

---

## 2. 1:1 Parity with `assets/ui/Game_map.jpg` & Obelisk Registry

### 2.1 Visual Geography & Landmark Mapping (`Game_map.jpg`)
Every region, waterway, bridge, and ribbon label on `assets/ui/Game_map.jpg` (`7708×4300`) maps 1:1 to playable space and `WorldMapUI.cs` (`WorldMapHotspotEvaluator.DefaultHotspots`):

```
                    [Western Sea]         [The Obsidian Necropolis] (NE)
                          ~                        /|\  (Volcano & Citadel)
    [The Whispering Woods & Cragpass] (NW)          |
          |  (Arched River Bridge + Tower)    (ObsidianPassGate)
          |                                         |
          +-----> [Roadside Watchtower]             |
                        |                           |
[The Ashgraves] (SW)    v                           |
  (Awakening ->    [Deadwood Forest] ---> [Stone Bridge + obelisk_deadwood] ---> [Oakhaven Bastion] (Hub)
   Fenced Cemetery ->   (Ambush)                                                    |          \
   Ruined Abbey -> Creek Bridge)                                        (South Postern)    (SE Swamp Gate)
                                                                                |                  \
                                                                    [The Lost Catacombs]       [The Rotmire]
                                                                      (South Cliffs)             (SE Fens)
```

| `Game_map.jpg` Ribbon / Landmark | Map Position | `WorldMapUI` `ZoneId` | `WorldMapUI` Hotspot (`L, T, R, B`) | Playable Zone / Landmarks Matching Artwork |
|---|---|---|---|---|
| **The Ashgraves** | Far SW | `ashgraves` | `0.078, 0.572, 0.188, 0.617` | Fenced graveyard compound, dead trees, crooked gravestones, crypts, statue shrine, **Ruined Abbey** NE of cemetery along main road, creek crossing. |
| **Deadwood Forest** | Center-West | `deadwood_forest` *(currently `deadwood_road` in `RegionTrigger`)* | `0.319, 0.635, 0.442, 0.692` | Dense gnarled woodland south & north of road, wrecked merchant caravan, watchtower spur, and the **explicitly drawn stone obelisk pillar at the river bridge west of Oakhaven**. |
| **Oakhaven Bastion** | Center-East | `hub_oakhaven` | `0.595, 0.635, 0.724, 0.683` | Walled stone fortress with corner towers, SW main gate facing river bridge, half-timbered keep/chapel/cottages, blacksmith forge, market stalls, central glowing blue `RunicFountain`. |
| **The Lost Catacombs** | Center-South Cliffs | `lost_catacombs` | `0.458, 0.714, 0.592, 0.760` | Glowing cyan rune cave mouth in southern cliffs below Oakhaven, reached via South River Bridge & Standing Stones foothills (`CatacombsEntrance` → `LostCatacombs.tscn`). |
| **The Whispering Woods & Cragpass** | NW Coast & Crags | `whispering_woods` | `0.182, 0.211, 0.387, 0.258` | Arched stone river bridge north of Deadwood Watchtower, cliff pass, coastal pine/dark woodland, and **Cragpass Tower** (`BossEdrik`). |
| **The Rotmire** | Far SE | `rotmire` | `0.788, 0.876, 0.894, 0.921` | Glowing green/teal fen with ruined Gothic stone arches, teal runestones, bioluminescent mushrooms, gnarled roots, and straight plank bridges (`concept_art/04_swamp_rotmire_bridges.jpg`). |
| **The Obsidian Necropolis** | Far NE Peaks | `obsidian_necropolis` | `0.596, 0.071, 0.757, 0.121` | Dark Gothic citadel beneath volcanic peaks and smoking caldera, reached via winding NE mountain road past vanguard camp huts (`ObsidianPassGate` → `NecropolisEntrance` → `ObsidianNecropolis.tscn`). |

**Required `RegionTrigger` & `ZoneId` Parity Fixes:**
- Split `Region_Ashgraves/Box_0` (which currently spans `z = -180..+180` across the whole western third of the map and swallows NW Cragpass!) into bounded polygons/boxes strictly covering SW Ashgraves (`Z > +25` west of the creek).
- Align `Region_Deadwood` (`ZoneId = "deadwood_forest"`) and `Region_Oakhaven` (`ZoneId = "hub_oakhaven"`) so `RegionTrigger.ZoneId`, `WorldMapUI.ZoneId`, and `RunicObelisk.RegionId` use consistent identifiers.

### 2.2 Master Runic Obelisk Registry (7/7 Map Pins = World Obelisks 1:1)
Currently only 4 obelisks are registered in `WorldMapUI.cs:34-113` and `ObeliskUI.cs:18-24`, leaving `deadwood_forest`, `whispering_woods`, and `rotmire` unlinked (`ObeliskId = ""`, `IsTravelableRegion = false`) even though `Game_map.jpg` clearly draws a stone obelisk pillar at the Deadwood river bridge west of Oakhaven.

All **7 regions** on `Game_map.jpg` MUST have a matching physical `RunicObelisk` in the world, synced 1:1 with `WorldMapUI.cs` and `ObeliskUI.cs`:

| # | `ObeliskId` | `RegionId` / `WorldMapUI.ZoneId` | Display Name | Exact World Placement (Landmark) | Act / Status |
|---:|---|---|---|---|---|
| 1 | `obelisk_ashgraves` | `ashgraves` | **Ashgraves Obelisk** | Awakening road fork at the west entry to The Ashgraves | **Act I-A** (Active; Reference Zone #1) |
| 2 | `obelisk_deadwood` | `deadwood_forest` | **Deadwood Bridge Obelisk** | **East plaza of the Main River Stone Bridge** west of Oakhaven (exact pillar drawn on `Game_map.jpg`) | **Act I-A** (NEW — add to Reference Zone #1, `WorldMapUI`, `ObeliskUI`) |
| 3 | `obelisk_oakhaven` | `oakhaven` (`hub_oakhaven` map hotspot) | **Oakhaven Obelisk** | Central Bastion courtyard beside `RunicFountain` *(fix `RegionId` / `ZoneId` mapping so hotspot highlights reliably)* | **Act I-A** (Active; Reference Zone #1) |
| 4 | `obelisk_catacombs` | `catacombs` (`lost_catacombs`) | **Catacombs Obelisk** | Entry vestibule of `LostCatacombs.tscn` (`(-9, 0, 20)`) | **Act I-B** (Active) |
| 5 | `obelisk_cragpass` | `whispering_woods` | **Cragpass Obelisk** | Northern plaza just across the NW Arched River Bridge before Cragpass switchbacks | **Act II** (Planned — enable hotspot when Act II scene opens) |
| 6 | `obelisk_rotmire` | `rotmire` | **Rotmire Obelisk** | First dry stone ruin terrace past the SE Swamp Gate & entry boardwalk | **Act III** (Planned — enable hotspot when Act III scene opens) |
| 7 | `obelisk_necropolis` | `necropolis` (`obsidian_necropolis`) | **Necropolis Obelisk** | Entry courtyard of `ObsidianNecropolis.tscn` (`(-9, 0, 24)`) | **Finale** (Active) |

*(Update `WorldMapUI.cs:671` and `ObeliskUI.cs:228` so the HUD/map counter reads dynamically from active obelisks—e.g. `Obelisks: X/3` in Reference Zone #1 -> `X/7` full world—and `Chalice Shards: X/N` scales cleanly with active acts per `LORE_AND_STORY.md` §5.)*

---

## 3. Linear Titan Quest Progression & Story/Quest Gates

### 3.1 Strict Act-by-Act Chain (No Sequence Breaking at Level 1)
Following `LORE_AND_STORY.md` §5 and `USER_DIRECTIVES_2026-12-16.md` §3, progression follows an unmistakable linear spine. **A Level 1 hero can only explore Act I-A (`The Ashgraves → Deadwood Edge → Oakhaven Bastion`)** until Elder Olgerd briefs them on the Great Eclipse and the Chalice Shards.

| Step | Region / Dungeon | Recommended Level | Main Quest(s) | Side Quests & Lore | Reward / Unlock |
|---:|---|---|---|---:|---|
| **1** | **Act I-A: The Ashgraves → Deadwood Road → Oakhaven** *(Reference Zone #1)* | Lv 1–3 | `quest_wake` (*Awakening in Ash* — Olgerd) | `lore_1`, `lore_2`, `ashbloom_1..5` (prepares `quest_ashbloom`), Deadwood ambush clues | Unlocks Oakhaven NPCs (`Olgerd`, `Brann`, `Selena`, `Torin`) + **opens `Oakhaven South Postern`** |
| **2** | **Act I-B: Oakhaven Foothills → The Lost Catacombs** | Lv 3–6 | `quest_shard1` (*First Shard* — Olgerd), `quest_steel` (Brann), `quest_obelisks` (Olgerd) | `lore_3`, `lore_4` (*Mor-Gul's Diaries*), `MiniBoss_OssuaryReaver` | Defeat **Boss Horn** → **Chalice Shard #1** → **opens `NW Cragpass River Ward`** (and `ObsidianPassGate` if Package A scope) |
| **3** | **Act II: Whispering Woods & Cragpass** | Lv 6–9 | `quest_edrik` (*Shadow of the Commander* — Olgerd) | `quest_bounty_deadwood` (Torin), `lore_5` (*Edrik's Letter*), `MiniBoss_CragpassSentinel` | Defeat **Commander Edrik the Tainted** → **Chalice Shard #2** + Olgerd twist reveal → **opens `SE Rotmire Swamp Gate`** |
| **4** | **Act III: The Rotmire** | Lv 9–12 | `quest_mercy` (*Mercy* — Selena) | `quest_rotmire_relics` (Selena), `lore_6` (*Healers' Notes*), `MiniBoss_RotmireMatriarch` | Defeat **Mother of Rot** → **Chalice Shard #3** → **opens `NE ObsidianPassGate`** |
| **5** | **Finale: Obsidian Ridge → The Obsidian Necropolis** | Lv 12–15+ | `quest_final` (*Gate of the Necropolis* — Olgerd) | `quest_ridge_vanguard` (Torin), `lore_7` (*Mor-Gul's Final Decree*), Olgerd Confession | Open **`EmberGate`** with Chalice Shards → defeat **Archmage Mor-Gul** → **Ending** |

*(Scope Scaling Rule from `LORE_AND_STORY.md` §5: `RequiredChaliceShards` on `ObsidianPassGate` and `NecropolisEntrance` equals the number of active Shard bosses in the current build—`1` when only Horn is active in Package A, `2` with Edrik, `3` with Mother of Rot—so the story never deadlocks during staged rollout.)*

### 3.2 Physical Gate Registry & Anti-Bypass Geometry
Every gate MUST physically seal the terrain corridor with overlapping flanking cliffs/walls (`>= 2.0 m` overlap with barrier collider, tested by `CharacterBody3D` squeeze checks across all lanes) and display a clear `EmberGate` / `ZoneEntrance` banner explaining **why it is sealed and what unlocks it**:

| Gate Node | Location | Script / Type | Unlock Condition | Locked In-World Feedback (Player Message) |
|---|---|---|---|---|
| **`OakhavenSouthPosternGate`** *(NEW)* | Oakhaven Bastion South Gatehouse (road to South Bridge & Catacombs) | `EmberGate` (`AutoOpenWhenUnlocked = true`) | `quest_wake` completed (turned in to Elder Olgerd) | *"Bastion Ward Sealed — Speak with Elder Olgerd inside Oakhaven Keep first (`quest_wake`)."* |
| **`CragpassWardGate`** *(NEW)* | NW Arched River Bridge north of Deadwood Watchtower | `EmberGate` (`AutoOpenWhenUnlocked = true`) | `BossHorn` defeated (`DefeatedBosses` contains `"horn"`) | *"Cragpass Ward Sealed — Defeat Horn in The Lost Catacombs before crossing north."* |
| **`RotmireSwampGate`** *(NEW)* | Oakhaven SE Postern / Eastern Fen Bridgehead | `EmberGate` (`AutoOpenWhenUnlocked = true`) | Act III unlocked (`BossEdrik` defeated when Act II active; or `BossHorn` + `quest_rotmire_relics` accepted in Package A) | *"Quarantine Gate Sealed — Report to Elder Olgerd and Alchemist Selena after claiming the northern Shard."* |
| **`ObsidianPassGate`** *(Existing)* | Oakhaven NE Mountain Road (`(116, 1.334, -43)`), flanked by `ObsidianPassCliff_N/E` | `EmberGate` (`AutoOpenWhenUnlocked = true`) | `RequiredBossId = "horn"` + `RequiredShards` (`1` / `2` / `3`) | *"Obsidian Ridge Ward — Defeat Horn in The Lost Catacombs and bear the Chalice Shard(s)."* |
| **`NecropolisEntrance`** *(Existing)* | Obsidian Ridge Citadel Forecourt | `ZoneEntrance` | `RequiredDefeatedBossId = "horn"` + `RequiredChaliceShards` | *"Entrance Sealed — Claim the required Chalice Shard(s) before entering Mor-Gul's Citadel."* |
| **`EmberGate`** *(Existing)* | Inner Sanctum threshold inside `ObsidianNecropolis.tscn` | `EmberGate` | `RequiredShards` (`1..3`) | *"Sealed by the Ember Gate — Present the Chalice Shard(s) to confront Mor-Gul."* |

### 3.3 In-World Signposting & Sightlines (Zero "Where Do I Go?" Moments)
1. **Wooden Road Signs at Every Fork:** Place readable `RoadSign` props (`post` + plank plaque with subtle `Label3D` visible within `16 m`, `no_depth_test = false`) at every intersection pointing toward the next story beat (e.g., `"→ Oakhaven Bastion"`, `"↑ Forgotten Crypts"`, `"← The Ashgraves | → River Bridge"`, `"↑ Cragpass [Act II] | → Oakhaven"`).
2. **Warm vs. Cold Lighting Breadcrumbs:** Main progression roads are lined every `28–38 m` with warm orange `LanternPost` / `BrazierFlame` pools (`26 m` distance fade) contrasting against cool blue-grey mist (`concept_art/01_ingame_target_deadwood_road.jpg`). Side detours stay dimmer or glow with distinct accents (burnt embers for Ashbloom, cyan for Runic Obelisks/Catacombs, teal for Rotmire).
3. **Architecture Frames the Path:** Road-straddling gate arches (`AshgravesLanternArch`, `AbbeyArch`, `FortWallGate`), stone bridgeheads, and watchtower silhouettes establish clear sightlines from one beat to the next.
4. **Quest & NPC Guidance:** `Elder Olgerd` stands directly ahead on the keep steps inside Oakhaven Plaza with a golden **`[!]`** / emerald **`[?]`** marker; `Brann`, `Selena`, and `Captain Torin` stand around the central `RunicFountain` courtyard facing inward.

---

## 4. World Logic, Lore & Environmental Storytelling Rules

Every placed prop, ruin, and quest item MUST answer: **"Why is this here in Valgard's history?"** (`docs/LORE_AND_STORY.md`).

### 4.1 Hard World-Building Rules (Non-Negotiable)
1. **No Random "Prop Soup":**
   - **Never** place stone arches sideways at dirt intersections or floating in open terrain (fixing defects like `AbbeyArch_West` 55 m from the Abbey, `AwakeArch_North` wedged in a fence, and lone `CryptsArch`).
   - **Every arch** MUST straddle a road entrance into a walled/fenced enclosure (`AshgravesLanternArch` at the cemetery gate; `AbbeyArch` at the Abbey wall opening) or connect two continuous wall segments.
2. **Coherent Walled / Fenced Compounds:**
   - Cemeteries (`The Ashgraves`) are enclosed compounds (`fence` / `fence_broken` + `RuinedStoneWall` + `fence_pillar` corners), with orderly grave rows, crypts, coffins, and statue shrines inside (`concept_art/03_ashgraves_graveyard.jpg`).
   - Fortresses (`Oakhaven Bastion`) form a complete defensive perimeter with corner towers, straight wall runs, gatehouses, and interior paved courtyard (`concept_art/02_oakhaven_hub.jpg`).
3. **No Agricultural Fields or Empty Stretches:**
   - **Banned:** Wheat/potato/sunflower fields with lone arches or random obelisks (Valgard is an ash-stricken borderland in the Great Eclipse).
   - **No bare terrain stretches:** Along any walkable road, there should never be `> 20 m` of featureless ground without roadside framing (gnarled trees, mossy boulders, roots, fallen logs, bushes, ruins, lanterns, or enemy encounters).
4. **Lore-Grounded Quest & Collectible Placement:**
   - **Every quest pickup (`QuestPickupNode`)** sits inside a story vignette (e.g., `ashbloom_1..5` grow exclusively in **ash-scorched memorial alcoves / burned graveside shrines**; `rotmire_spore_1..3` grow beneath **corrupted teal runestones & giant roots**).
   - **Every `LorePedestal`** sits at an architectural lectern/altar (`lore_1` at the Ashgraves Scribe's Ruined Shrine; `lore_2` beside Oakhaven's `RunicFountain` altar; `lore_3..4` in Catacombs chambers; `lore_5` in Cragpass Tower; `lore_6` in Rotmire Healers' Sanctuary; `lore_7` in Necropolis Gatehouse).
   - **Every `RunicObelisk`** sits at a strategic Order landmark (road crossroad, bridge plaza, Bastion square, or dungeon vestibule).
5. **Zero Floating or Buried Meshes:**
   - Every placed prop and MultiMesh instance MUST sample `TerrainBuilder.SampleHeight(x, z)` across its footprint minimum and seat flush or slightly embedded (`-0.08 m <= dy <= +0.04 m`; hard failure threshold `|dy| > 0.10 m`). Zero buried ferns/mushrooms/walls (`dy < -0.25 m`).
6. **Zero Walk-Through Solids (Layer 5 Collision + NavMesh):**
   - Every solid prop (`WeatheredCrypt`, `GothicStatuePlinth`, `RuinedStoneWall`, `fence`, `AshgravesLanternArch`, `OakhavenKeep`, `OakhavenHouse`, `BlacksmithForge`, `MarketStall`, `WeatheredWatchtower`, `WreckedCart`, `SwampTreeGnarled`, `MossyBoulderCluster`, `ObsidianSpireRock`, `BrazierFlame`, `LanternPost`, `RunicObelisk`, `LorePedestal`) MUST carry a `StaticBody3D` on **Physics Layer 5 (`"Walls"` = bit `16`)**—NOT Layer 1 `"Ground"`, so the isometric camera never triggers false occlusion—AND `NavigationObstacle3D` / `nav_bake_source` baked cleanly into the region's `NavigationMesh`.
7. **Zero Bridge / Ramp Collision Lips:**
   - All bridges (`WoodenStoneBridge14`, `WoodenStoneBridge24`) and boardwalks (`RotmireBoardwalk`) MUST rest on flat `BridgeheadSpec` terrain pads (`TerrainBuilder.cs:61-72`), align straight to road tangents, and pass live `CharacterBody3D` traversal across all lateral lanes with `0` snags (`max_dy <= 0.05 m`).

---

## 5. Performance & CC0 Modular Asset Budget (`M_PERF` Guardrails)

### 5.1 Verified Performance Baseline vs. Target (`RTX 2060`, `1600×900`, Forward+)
Commit `607499c` + `b026989` resolved the catastrophic `248.86M`-triangle MultiMesh bottleneck (`1.59–2.16 FPS` → **`113.59–140.61 FPS`** uncapped across all 5 overworld checkpoints; **`173.07–177.03 FPS`** in dungeons). All new and reworked zones MUST enforce these exact guardrails:

| Metric / Setting | Legacy Bottleneck (Banned) | Mandatory Standard (`607499c+`) |
|---|---|---|
| **MultiMesh Tree / Foliage Mesh** | `259,499` tris/tree (`159.4 MB` `.res`) | **`<= 450 tris`** per MultiMesh tree/shrub (`184–402 tris` KayKit/Kenney); `cull_mode = 0` |
| **Repeated Props (`SwampTree`, Boulders, Spires)** | `140,032` tris/tree, `66,122` tris/boulder | **`< 1,500 tris`** per placed prop (`<= 1,000 tris` target) |
| **Focal Hero Landmarks** (`OakhavenKeep`, `gothic_statue`) | Unbounded raw scans | Max **`<= 2` instances/zone**, never in MultiMeshes |
| **Spatial Chunking & Culling** | Map-wide `MultiMesh` with `vis_end = 0` | **`60 × 60 m` grid chunks** centered at cell origin + `visibility_range_end` (`trees: 80 m`, `boulders/spires: 65–70 m`, `bushes/reeds: 50–55 m`, `weeds/ferns: 35–40 m`), clutter `cast_shadow = 0` |
| **Anti-Aliasing & Shadows (`project.godot`)** | `msaa_3d = 2`, `soft_shadow_filter_quality = 3`, 4 splits @ `85 m` | `msaa_3d = 0`, `screen_space_aa = 1` (FXAA), `soft_shadow_filter_quality = 1`, `directional_shadow_mode = 1` (2 splits, `max_distance = 52.0`) |
| **Post-FX & Lights** | Overworld `ssao_enabled = true` | Overworld `ssao_enabled = false`, `glow_enabled = true`, `tonemap_mode = 4` (AgX); `OmniLight3D` `distance_fade_enabled = true` (`begin = 26 m, length = 8 m`, `shadow_enabled = false`) |
| **Terrain Shader (`terrain_overworld.gdshader`)** | Unconditional multi-layer triplanar fetches | Dynamic `> 0.005` splat layer & slope early-out branches preserved |
| **Enemy Hibernation (`TestArena.cs`, `DummyEnemy.cs`)** | 120 active AI/skinning ticks map-wide | Non-boss enemies hibernate **`> 45 m`** (`wake <= 42 m`, `hide > 55 m`, wake on damage/burn/stun/stagger); **bosses exempt** |
| **Target Frame Rate (RTX 2060)** | `1.59–6.69 FPS` (`150–628 ms`) | **`>= 60 FPS` VSync / `>= 100 FPS` uncapped**, `<= 1,100` draw calls, `<= 1.8M` primitives |

### 5.2 Approved CC0 Modular Asset Kits & PBR Material Pairing
Per `docs/ASSET_CREDITS.md`, pair **clean, lightweight CC0 modular meshes** (`32–1,568 tris`) with **1K PBR textures** (`ambientCG` + `Poly Haven`) so silhouettes stay crisp and materials reach *Titan Quest* / *Grim Dawn* quality at `< 1%` of scanned-mesh cost:

- **Trees & Nature (`Kenney Nature Kit` + `KayKit Halloween` + `Asset Quest Mushrooms`):**
  - **Approved:** `tree_dead_large/medium/small` (`184–256 tris`), `tree_detailed_dark` (`402`), `tree_oak_dark` (`196`), `tree_tall_dark` (`72`), `rock_largeA/B` (`80–85`), `rock_tallA` (`136`), `log` (`200`), `stump_old` (`120`), `plant_bushDetailed` (`104`), `grass_large` (`224`), `cliff_*` (`12–53`), `moss_01/parts/*.res` (`204`), `free_mushroom_pack_assetquest`.
  - **BANNED:** `tree_pineTallA_detailed`, `tree_pineRoundA` (stacked low-poly green triangle cones per user feedback), and raw un-decimated `Poly Haven` `22K–85K` scans (`dead_tree_trunk_02`, `single_root`, `boulder_01`, `rock_moss_set_01/02`, `modular_wooden_pier`, `wooden_barrels_01`).
- **Cemetery & Ruins (`KayKit Halloween Bits` + `Kenney Graveyard Kit`):**
  - `arch_gate` (`868`), `arch` (`436`), `crypt` (`952`), `crypt-large/small` (`626/414`), `fence` / `fence_broken` / `fence_gate` / `fence_pillar` (`94–620`), `iron-fence*` (`256–376`), `gravestone*` (`92–271`), `grave_A/B` (`190–323`), `coffin` (`316`), `altar-stone` (`166`), `pillar-obelisk` (`76`), `post_lantern` (`568`), `shrine` (`94`).
- **Bastion, Town & Dungeons (`Kenney Castle Kit` + `Kenney Fantasy Town Kit` + `KayKit Dungeon Remastered`):**
  - `wall*` / `gate` / `metal-gate` / `tower-square-*` / `bridge-straight` / `stairs-stone` (`28–192 tris`); `cart` (`608`), `fountain-round` (`1,002`), `stall*` (`106–322`), `roof-*` (`72`), `wall-wood*` (`32–172`); `wall_arched` (`724`), `pillar_decorated` (`761`), `torch_lit/mounted` (`270–278`), `chest_gold` (`1,568`), `banner_red` (`97`).
- **Approved 1K PBR Texture Library (30 CC0 sets in `assets/textures/environment/`):**
  - Ground/Roads: `PavingStones141`, `PavingStones139`, `cobblestone_floor_001`, `monastery_stone_floor`, `Ground024`, `Ground037`, `Ground068`, `brown_mud_leaves_01`, `burned_ground_01`, `Moss002`, `ScatteredLeaves009`.
  - Architecture/Props: `Bricks008`, `castle_brick_01`, `castle_brick_broken_06`, `mossy_stone_wall`, `plastered_stone_wall`, `beam_wall_01`, `roof_slates_02`, `grey_roof_tiles_02`, `thatch_roof_angled`, `Planks023A`, `WoodSiding005`, `medieval_wood`, `Bark013`, `bark_brown_02`, `Rock035/059/064`, `Metal053C`, `Fabric061`.

---

## 6. Reference Zone #1 Blueprint: `The Ashgraves → Deadwood Road → Oakhaven Approach`

**Purpose:** Build, visually polish, playtest, and lock down this **one complete Act I-A regional zone** to full *Titan Quest* / *Grim Dawn* quality first before replicating the recipe to Stages 2–5.

### 6.1 Zone Footprint, Mood & Travel Budget
- **Route Length:** **~950–1,050 m** of winding main road + 2 short side loops (NW Forgotten Crypts loop + Deadwood Stalker Glade).
- **Travel Time:** `~3.3 min` unobstructed run (`5.0 m/s`), **`25–35 min`** natural first playthrough (`45–60 min` clearing all crypts, bounties, and lore).
- **Visual Direction:**
  - *West Half (`The Ashgraves`)*: Matches `concept_art/03_ashgraves_graveyard.jpg` — damp grey-brown `Ground068` + `Ground024` dirt paths, cool blue-grey mist (`fog_density ~0.0075`), gnarled dead trees, continuous iron-spiked fences, road-straddling stone lantern arches, broken-roof crypts, warm amber lantern pools.
  - *Center (`Deadwood Edge`)*: Matches `concept_art/01_ingame_target_deadwood_road.jpg` — rutted `cobblestone_floor_001` / `brown_mud_leaves_01` + `Moss002` road, mossy boulders, gnarled roots & shelf mushrooms, wooden lantern posts casting crisp warm orange pools against cool forest mist, strong hero silhouette contrast.
  - *East End (`Oakhaven Bastion`)*: Matches `concept_art/02_oakhaven_hub.jpg` — ascending `PavingStones141` cobble plaza, crenellated `Bricks008` walls & corner towers, half-timbered `OakhavenHouse` / `OakhavenKeep` with `roof_slates_02` and lit amber windows, `BlacksmithForge`, `MarketStall`s with crimson banners, central cyan `RunicFountain`.

### 6.2 Beat-by-Beat Spatial Progression (West → East)

```
[1. Awakening Barrow] --(90m)--> [2. First Obelisk & Fork] --(110m)--> [3. Fenced Cemetery Compound]
                                        |                                         |
                                 (140m NW Loop)                             (110m NE road)
                                        v                                         v
                           [4. NW Forgotten Crypts] ------------------> [5. Ruined Abbey Courtyard]
                                                                                  |
                                                                            (90m East)
                                                                                  v
[10. Oakhaven Bastion] <--(130m climb)-- [9. Main River Bridge + obelisk_deadwood] <--(110m)-- [8. Watchtower] <--(120m)-- [7. Deadwood Ambush] <--(70m)-- [6. Creek Bridge]
     |                                                                                           |
 (South Postern: Sealed until quest_wake turn-in)                              (NW Cragpass Ward: Sealed until BossHorn)
```

| Beat | Zone / RegionTrigger | Distance From Start | Spatial Layout & Architecture (All Grounded + Layer-5 Solid) | Enemies, Quests, Lore & Signposting |
|---:|---|---:|---|---|
| **1** | **Awakening Barrow** (`Region_Ashgraves`) | `0 m` (`HeroSpawn`) | Sunken circular stone ring (`RuinedStoneWall` + `grave_A` open hero grave) framed by 2 `LanternPost`s and gnarled dead trees; clear eastward sightline down the road. | Intro VO / `quest_wake` auto-active; 2 slow `SkeletonWarrior` risers (`1–2/5` kills); **Road Sign #1**: `"→ Oakhaven Bastion (East)"`. |
| **2** | **Ashgraves Crossroads & Scribe Shrine** (`Region_Ashgraves`) | `~90 m` | Paved cobble fork with **`obelisk_ashgraves`** at center; just west/south off the fork sits a **Ruined Scribe Alcove** (`RuinedStoneWall` corner + brazier + **`LorePedestal_1`**) and a **Burned Ashbloom Alcove** (`burned_ground_01` patch + charred stump + **`ashbloom_1`**). | Activate `obelisk_ashgraves` (tutorial respawn/save); collect `lore_1` (*Last Chronicle Entry*); spot `ashbloom_1` story hook; **Road Sign #2**: `"↑ Forgotten Crypts | → Ashgraves Cemetery & Abbey"`. |
| **3** | **Fenced Cemetery Compound** (`Region_Ashgraves`) | `~200 m` | Coherent enclosed graveyard (`concept_art/03_ashgraves_graveyard.jpg`): continuous `fence` / `fence_broken` + `fence_pillar` perimeter on **both sides of the road**; **`AshgravesLanternArch` centered squarely across the road entrance** (and exit arch at the north gate); interior holds orderly rows of `gravestone-*`, `coffin`s, central `GothicStatuePlinth` shrine, `WeatheredCrypt`, and outer burned corner **`ashbloom_2`**. | Pack of `SkeletonWarrior`s + `SkeletonArcher` + `Ghoul` (`quest_wake` 5/5 reached here!); **`MiniBoss_GraveDigger`** guards the central crypt; `CacheDrop` chest inside side mausoleum alcove. |
| **4** | **NW Forgotten Crypts** *(Optional Loop)* (`Region_Ashgraves`) | `+140 m` loop | Winding hillside path north from the Crossroads/Abbey behind stone cliffs; **`CryptsArch` placed squarely across the crypt forecourt threshold** (not 20 m away in open dirt!), 2 `WeatheredCrypt`s, sarcophagi, lantern posts, **`ashbloom_4`**. | Elite `SkeletonGuard` + `Ghoul` ambush; **`CacheDrop_1`** rare gear chest rewarding exploration; loops cleanly back to the Abbey north road. |
| **5** | **Ruined Abbey Courtyard** (`Region_Ashgraves`) | `~340 m` | Stone chapel ruins (`RuinedStoneWall` perimeter + broken nave walls + `altar-stone` + candle clusters); **`AbbeyArch` straddles the courtyard gate wall**; burned cloister alcove holds **`ashbloom_3`**, outer wall alcove holds **`ashbloom_5`**. | **`MiniBoss_AbbeyWarden`** + Skeleton Archers guarding the altar; **Road Sign #3** at east exit: `"→ Deadwood Road & Oakhaven Bastion"`. |
| **6** | **Creek Stone Bridge** (`Ashgraves → Deadwood Edge`) | `~430 m` | Straight aligned `WoodenStoneBridge14` over the Ashgraves creek (`BridgeheadSpec` flat terrain pads on both banks, twin `LanternPost`s, zero height lip). Crossing triggers `Region_DeadwoodRoad` (`"DEADWOOD EDGE"`). | Natural biome transition from pale grey ash dirt to damp mossy `brown_mud_leaves_01` + `Moss002` + gnarled Deadwood canopy (`concept_art/01_ingame_target_deadwood_road.jpg`). |
| **7** | **Deadwood Merchant Ambush & Stalker Glade** (`Region_DeadwoodRoad`) | `~550 m` *(+120 m spur)* | Road bend widens into a cobbled clearing: overturned **`WreckedCart`**, spilled `wooden_crate_02` & `wine_barrel_01`, extinguished `stone_fire_pit`, `wooden_axe_02`, lantern post, and **`CacheDrop_2`**. A faint bloodied wagon track branches north into the **Deadwood Stalker Glade** (gnarled root hollow, ruined shrine). | Road ambush pack (`Ghoul`s + `AshWolf` / Husks); **`MiniBoss_DeadwoodStalker`** + pack in the northern glade (`quest_bounty_deadwood` target from Captain Torin); **Road Sign #4**: `"↑ Hunter's Trail | → Watchtower & Oakhaven"`. |
| **8** | **Roadside Watchtower & Cragpass Fork** (`Region_DeadwoodRoad`) | `~670 m` | Elevated `WeatheredWatchtower` overlooking the river bend (`castle_brick_01` stone tower + timber platform + brazier + supply crates + stone parapet). North road leads down to the locked **`CragpassWardGate`** across the NW river bend (clearly visible but sealed!). | Watchtower undead patrol (`SkeletonArcher`s on tower forecourt + `SkeletonWarrior`s); **Road Sign #5**: `"↑ Whispering Woods & Cragpass [Sealed: Horn] | → Oakhaven Bridge"`. |
| **9** | **Main River Stone Bridge & Bridge Obelisk** (`Deadwood → Oakhaven`) | `~790 m` | Straight `WoodenStoneBridge24` spanning the main Valgard River with stone piers, abutments, and 4 approach lanterns (`BridgeheadSpec` pads, `0` collision lips). Directly on the **eastern bridgehead plaza** stands **`obelisk_deadwood`** (*Deadwood Bridge Obelisk*, matching `Game_map.jpg`!). | Activate `obelisk_deadwood` (2nd fast-travel pin on `WorldMapUI`!); dramatic upward sightline straight toward Oakhaven Bastion's twin gate towers and warm brazier glow. |
| **10** | **Oakhaven Bastion Approach & Hub Courtyard** (`Region_Oakhaven`) | `~920–1,000 m` | Ascending `PavingStones141` cobbled ramp flanked by Order banners and braziers → **`FortWallGate` SW main gate** → full walled courtyard (`concept_art/02_oakhaven_hub.jpg`): central `RunicFountain` + **`obelisk_oakhaven`** + **`LorePedestal_2`** (`lore_2`), **`ElderOlgerd`** on Keep steps (`OakhavenKeep`), **`BlacksmithBrann`** at `BlacksmithForge`, **`AlchemistSelena`** at `MarketStall`, **`CaptainTorin`** near gatehouse, **`StashChest`**, and **`OakhavenSouthPosternGate`** (sealed until `quest_wake` turn-in). | Turn in `quest_wake` to **Elder Olgerd** (`60g, 120 XP`) → unlocks Act I quests (`quest_shard1`, `quest_steel`, `quest_ashbloom`, `quest_obelisks`, `quest_bounty_deadwood`) and **unseals `Oakhaven South Postern`** to begin Stage 2 (`Catacombs Foothills` → `LostCatacombs`). |

### 6.3 Reference Zone #1 Acceptance & Verification Checklist
Before replicating this design to Stages 2–5, a verification agent MUST walk Reference Zone #1 **as the hero with the live gameplay camera** and pass every item below:

1. **Gameplay-Camera Walk-Through & Screenshot Parity:**
   - Walk `HeroController` from `HeroSpawn` (Beat 1) continuously on foot through Beats 2–10 into Oakhaven Plaza.
   - Capture `1600×900` screenshots (windowed, `--audio-driver Dummy`) at Beats 1, 3 (Cemetery Gate), 5 (Ruined Abbey), 6 (Creek Bridge), 7 (Deadwood Ambush), 8 (Watchtower), 9 (River Bridge + `obelisk_deadwood`), and 10 (Oakhaven Plaza), and inspect every screenshot against `concept_art/01..03*.jpg`.
2. **Real GPU Performance (`RTX 2060`, `DISPLAY=:0`, `1600×900`):**
   - Measure FPS (`--audio-driver Dummy --windowed --disable-vsync --print-fps`) at Awakening, Cemetery, Deadwood Road, River Bridge, and Oakhaven Plaza: **must sustain `>= 60 FPS` VSync / `>= 100 FPS` uncapped**, `<= 1,100` draw calls, `0` un-culled MultiMeshes.
3. **Zero Floating / Sunken Props:**
   - Automated height-footprint audit across 100% of placed props and MultiMesh instances: **`0` props with `|dy| > 0.10 m`** relative to `TerrainBuilder.SampleHeight`.
4. **Zero Walk-Through Solids & Zero Camera Occlusion:**
   - Every solid prop/wall/arch/fence/crypt/boulder/tree/cart has a Layer-5 (`16`) `StaticBody3D` collider + `NavigationObstacle3D` baked into `NavigationMesh`; `CharacterBody3D` probe confirms solid walls block movement and `IsoCamera` Layer-1 raycasts record `0` unwanted wall hits.
5. **Bridge & Ramp Smoothness (`CharacterBody3D`):**
   - Multi-lane `CharacterBody3D` walk test across `Creek Stone Bridge`, `Main River Stone Bridge`, and `Oakhaven Approach`: **`0` collisions/snags, `max_dy <= 0.05 m`**.
6. **Obelisk, Map & Gate Linearity:**
   - `obelisk_ashgraves`, `obelisk_deadwood`, and `obelisk_oakhaven` activate in-world, save state, and map 1:1 to `WorldMapUI` hotspots (`Game_map.jpg`) and `ObeliskUI`.
   - At Level 1 (before turning in `quest_wake`), `OakhavenSouthPosternGate`, `CragpassWardGate`, and `ObsidianPassGate` physically block passage with clear in-world messages; turning in `quest_wake` opens `OakhavenSouthPosternGate` smoothly.

---

## 7. Replication Roadmap (After Reference Zone #1 Passes Gate)

1. **Stage 2 (`Oakhaven Foothills` + `The Lost Catacombs`)**: Rework foothills between Oakhaven South Postern and `CatacombsEntrance` using Reference Zone #1 density/prop budgets (~600 m winding ascent + Standing Stones wayshrine + Foothill Crypt), polish `LostCatacombs.tscn` (~350 m 3-wing layout + `BossHorn`), verify `obelisk_catacombs` and Shard #1 unlock of `CragpassWardGate`.
2. **Stage 3 (`Whispering Woods & Cragpass`)**: Build dedicated regional scene (~1,000 m) starting past the NW Arched River Bridge (`CragpassWardGate`), coastal whispering forest, `obelisk_cragpass`, `lore_5`, `Cragpass Tower`, and `BossEdrik` (Chalice Shard #2 + Olgerd twist reveal).
3. **Stage 4 (`The Rotmire`)**: Build dedicated regional scene (~800 m) matching `concept_art/04_swamp_rotmire_bridges.jpg` past `RotmireSwampGate`, `obelisk_rotmire`, straight plank boardwalks with stone steps & ruined arches, `rotmire_spore_1..3`, `lore_6`, and `BossMotherOfRot` (Chalice Shard #3).
4. **Stage 5 (`Obsidian Ridge` + `The Obsidian Necropolis`)**: Rework the volcanic ascent (~700 m) past `ObsidianPassGate` (`quest_ridge_vanguard`, vanguard camp, switchbacks) to `NecropolisEntrance` and polish `ObsidianNecropolis.tscn` (`obelisk_necropolis`, `lore_7`, `EmberGate`, Olgerd confession, `BossMorGul`, canonical Ending).
5. **Final `WorldMapUI` & UI Cohesion Pass**: Enable all 7 `WorldMapUI` hotspots & `ObeliskUI` destinations 1:1, unify dark-fantasy HUD/UI typography, and run final clean-`main` end-to-end verification.
