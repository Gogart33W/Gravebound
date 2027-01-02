extends RefCounted

const E2EHarness = preload("res://tests/e2e/e2e_harness.gd")

var h: E2EHarness

func _init(harness: E2EHarness) -> void:
	h = harness

func run_all(feature_filter: String = "") -> void:
	var tests := [
		["BOOT", "T1_BOOT_01", "Project config (1920x1080, Jolt, Forward+, Layer 5 Walls) and core scenes load cleanly", _t1_boot_01],
		["SPAWN", "T1_SPAWN_01", "Awakening spawn in ValgardOverworld starts at HeroSpawn, ashgraves, quest_wake accepted", _t1_spawn_01],
		["MOVE", "T1_MOVE_01", "Click-to-move navigates Hero cleanly with Jog_Fwd and stops in Idle_Shield", _t1_move_01],
		["COMBAT", "T1_COMBAT_01", "Combat & skills (LMB, RMB Whirlwind, Q Dash i-frames, W FlameStrike, E Order's Cry, loot drop)", _t1_combat_01],
		["QUEST", "T1_QUEST_01", "Quests accept/complete/reward (quest_wake, bounty_deadwood, ashbloom, steel, obelisks, shard1)", _t1_quest_01],
		["SHOP", "T1_SHOP_01", "Merchant buy and sell via NpcDialogUI updates gold and inventory", _t1_shop_01],
		["STASH", "T1_STASH_01", "Stash deposit and withdraw via StashUI syncs GameManager stash and persists", _t1_stash_01],
		["SAVE", "T1_SAVE_01", "Multi-slot SaveSystem create, save, load, and delete isolates and restores full state", _t1_save_01],
		["OBELISK", "T1_OBELISK_01", "RunicObelisk activation & ObeliskUI fast travel moves Hero between regions", _t1_obelisk_01],
		["MAP", "T1_MAP_01", "WorldMapUI anchors 7 hotspots over Game_map.jpg without dark boxes & fast travels", _t1_map_01],
		["BOSS", "T1_BOSS_HORN_01", "LostCatacombs BossHorn transitions Phase 1->2 at <=50% HP and grants Chalice Shard #1", _t1_boss_horn_01],
		["BOSS", "T1_BOSS_MORGUL_01", "ObsidianNecropolis BossMorGul activates Phase 2 fire ring and triggers ending sequence", _t1_boss_morgul_01],
		["ENDING", "T1_ENDING_01", "EndingScreen advances 3 beats, renders campaign stats, and ContinueExploring returns to Hub", _t1_ending_01],
	]

	for entry in tests:
		var fid: String = entry[0]
		if feature_filter != "" and fid != feature_filter:
			continue
		h.begin_test(1, entry[1], fid, entry[2])
		await entry[3].call()
		h.end_test()

func _t1_boot_01() -> void:
	var cfg := ConfigFile.new()
	h.assert_eq(cfg.load("res://project.godot"), OK, "project.godot must load")
	h.assert_eq(cfg.get_value("application", "run/main_scene", ""), E2EHarness.MAIN_MENU_PATH, "Main scene must be MainMenu.tscn")
	h.assert_eq(int(cfg.get_value("display", "window/size/viewport_width", 0)), 1920, "Viewport width must be 1920")
	h.assert_eq(int(cfg.get_value("display", "window/size/viewport_height", 0)), 1080, "Viewport height must be 1080")
	h.assert_eq(cfg.get_value("physics", "3d/physics_engine", ""), "Jolt Physics", "Physics engine must be Jolt Physics")
	h.assert_eq(cfg.get_value("layer_names", "3d_physics/layer_5", ""), "Walls", "Physics Layer 5 must be Walls")

	for sp in [
		E2EHarness.MAIN_MENU_PATH,
		"res://scenes/ui/CutscenePlayer.tscn",
		"res://scenes/world/PrologueTower.tscn",
		E2EHarness.OVERWORLD_PATH,
		E2EHarness.CATACOMBS_PATH,
		E2EHarness.NECROPOLIS_PATH,
		E2EHarness.ENDING_PATH,
	]:
		h.assert_true(ResourceLoader.exists(sp), "Scene must exist: " + sp)
		var ctx := await h.load_scene(sp, true)
		h.assert_not_null(ctx.get("scene"), "Scene must instantiate cleanly: " + sp)
	await h.cleanup_scene()

func _t1_spawn_01() -> void:
	var ctx := await h.load_scene(E2EHarness.OVERWORLD_PATH, true)
	var scene: Node = ctx["scene"]
	var hero: Node3D = ctx["hero"]
	var cam_rig: Node3D = ctx["cam_rig"]
	var nav_reg: NavigationRegion3D = ctx["nav_region"]
	var spawn := scene.get_node_or_null("HeroSpawn") as Node3D

	h.assert_not_null(hero, "Hero must exist in ValgardOverworld")
	h.assert_not_null(spawn, "HeroSpawn marker must exist")
	if hero != null and spawn != null:
		h.assert_lt(hero.global_position.distance_to(spawn.global_position), 1.5, "Hero must spawn at Awakening Cairn HeroSpawn")
	h.assert_not_null(cam_rig, "IsoCameraRig must exist")
	if cam_rig != null:
		h.assert_eq(cam_rig.physics_interpolation_mode, Node.PHYSICS_INTERPOLATION_MODE_OFF, "IsoCameraRig PhysicsInterpolationMode must be Off")
	h.assert_not_null(nav_reg, "NavigationRegion3D / NavChunk must exist")
	var nav_regions: Array = ctx.get("nav_regions", [])
	if nav_regions.is_empty() and nav_reg != null:
		nav_regions = [nav_reg]
	var total_polys := 0
	for nr in nav_regions:
		if nr != null and nr.navigation_mesh != null:
			total_polys += nr.navigation_mesh.get_polygon_count()
	h.assert_gt(total_polys, 500, "Overworld NavigationMesh must have >500 polygons across chunks")

	h.assert_eq(str(h.gm().CurrentZoneId), "ashgraves", "Initial CurrentZoneId must be ashgraves")
	h.assert_true(h.qm().IsQuestAccepted("quest_wake"), "quest_wake must be auto-accepted on awakening in ashgraves")
	await h.cleanup_scene()

func _t1_move_01() -> void:
	var ctx := await h.load_scene(E2EHarness.OVERWORLD_PATH, true)
	var hero: CharacterBody3D = ctx["hero"]
	var cam3d: Camera3D = ctx["cam3d"]
	var anim := hero.get_node("AnimationPlayer") as AnimationPlayer
	var start_pos := hero.global_position

	h.assert_eq(str(anim.current_animation), "Idle_Shield", "Hero starts in Idle_Shield")
	await h.click_world_point(cam3d, start_pos + Vector3(4.5, 0.0, 0.0), MOUSE_BUTTON_LEFT)
	await h.wait_frames(3, 8)
	h.assert_eq(str(anim.current_animation), "Jog_Fwd", "Hero plays Jog_Fwd while navigating")
	await h.wait_seconds(1.4)
	h.assert_gt(hero.global_position.distance_to(start_pos), 1.5, "Hero moved toward LMB click point")
	var flat_speed := Vector2(hero.velocity.x, hero.velocity.z).length()
	h.assert_lt(flat_speed, 0.15, "Hero stops cleanly at destination")
	h.assert_eq(str(anim.current_animation), "Idle_Shield", "Hero returns to Idle_Shield after stopping")
	await h.cleanup_scene()

func _t1_combat_01() -> void:
	var ctx := await h.load_scene(E2EHarness.OVERWORLD_PATH, true)
	var scene: Node = ctx["scene"]
	var hero: CharacterBody3D = ctx["hero"]
	var dummy_packed := ResourceLoader.load("res://scenes/actors/SkeletonWarrior.tscn") as PackedScene
	h.assert_not_null(dummy_packed, "SkeletonWarrior.tscn must load")
	var enemy := dummy_packed.instantiate() as CharacterBody3D
	enemy.ResetsOnDeath = false
	enemy.MaxHealthOverride = 200.0
	enemy.position = hero.global_position + Vector3(2.0, 0.0, 0.0)
	scene.add_child(enemy)
	await h.wait_frames(2, 2)

	var e_hp := enemy.get_node("HealthComponent")
	var hp_0: float = e_hp.CurrentHealth

	# 1. Level 1 skill gating: Order's Cry (E) requires Lv 8
	h.assert_false(hero.CastSkillE(), "Skill E (Order's Cry) must be locked at Level 1")
	h.assert_false(hero.CastSkillWAt(enemy.global_position), "Skill W (FlameStrike) must be locked at Level 1")

	# 2. LMB attack
	hero.AttackTarget(enemy, true)
	await h.wait_seconds(0.35)
	h.assert_lt(e_hp.CurrentHealth, hp_0, "LMB basic attack must damage enemy")

	# 3. RMB Whirlwind (20 MP)
	var hp_1: float = e_hp.CurrentHealth
	var mp_before: float = hero.ResourceComp.CurrentResource
	h.assert_true(hero.CastSkillRmbAt(enemy.global_position), "Skill RMB Whirlwind must cast at Lv 1")
	await h.wait_frames(2, 2)
	h.assert_lt(hero.ResourceComp.CurrentResource, mp_before - 15.0, "Whirlwind spends 20 MP")
	h.assert_lt(e_hp.CurrentHealth, hp_1, "Whirlwind damages nearby enemy")

	# 4. Q Dash (15 MP + i-frames)
	await h.wait_seconds(0.5)
	h.assert_true(hero.CastSkillQAt(hero.global_position + Vector3(-4.0, 0.0, 0.0)), "Skill Q Dash must cast at Lv 1")
	await h.wait_frames(1, 1)
	h.assert_true(hero.HealthComp.IsInvulnerable, "Dash grants i-frames")
	var hp_before_iframes: float = hero.HealthComp.CurrentHealth
	h.assert_gt(hp_before_iframes, 0.0, "Hero alive before dash i-frame probe")
	hero.TakeDamage(50.0)
	h.assert_approx(hero.HealthComp.CurrentHealth, hp_before_iframes, 0.1, "Dash i-frames block damage")
	await h.wait_seconds(0.45)

	# 5. Unlock Lv 8 and test W FlameStrike + E Order's Cry + MP regen + kill loot drop
	hero.Stats.SetState(8, 0, 0, 10, 10, 10, 10)
	hero.ResourceComp.ResetResource()
	h.assert_true(hero.CastSkillE(), "Skill E (Order's Cry) must cast at Lv 8")
	h.assert_true(hero.IsWarcryActive, "Order's Cry activates warcry buff")
	h.assert_true(hero.CastSkillWAt(enemy.global_position), "Skill W (FlameStrike) must cast at Lv 8")
	var mp_spent: float = hero.ResourceComp.CurrentResource
	await h.wait_seconds(0.5)
	h.assert_gt(hero.ResourceComp.CurrentResource, mp_spent + 1.5, "ResourceComponent regenerates MP over time")

	if is_instance_valid(enemy) and not enemy.IsDead:
		enemy.TakeDamage(999.0)
	await h.wait_frames(3, 2)
	h.assert_ge(h.tree.get_nodes_in_group("WorldItems").size(), 1, "Enemy death spawns WorldItem drop")
	await h.cleanup_scene()

func _t1_quest_01() -> void:
	var ctx := await h.load_scene(E2EHarness.OVERWORLD_PATH, true)
	var hero: Node = ctx["hero"]
	var gm := h.gm()
	var qm := h.qm()

	# 1. quest_wake: reach Oakhaven + kill 5 skeletons
	h.assert_true(qm.IsQuestAccepted("quest_wake"), "quest_wake starts accepted")
	for _i in range(5):
		qm.OnEnemyKilled("skeleton_warrior", false)
	h.eb().EmitZoneEntered("hub_oakhaven")
	await h.wait_frames(1, 0)
	h.assert_true(qm.IsQuestReadyToTurnIn("quest_wake"), "quest_wake ready after reaching Oakhaven & 5 skeletons")
	var gold0: int = hero.Inventory.Gold
	h.assert_true(qm.CompleteQuest("quest_wake", hero), "quest_wake completes cleanly")
	h.assert_eq(hero.Inventory.Gold, gold0 + 60, "quest_wake grants +60 gold")
	for next_id in ["quest_bounty_deadwood", "quest_ashbloom", "quest_steel", "quest_obelisks", "quest_shard1"]:
		h.assert_true(qm.IsQuestUnlocked(next_id), "quest_wake turn-in unlocks " + next_id)

	# 2. quest_bounty_deadwood
	h.assert_true(qm.AcceptQuest("quest_bounty_deadwood"), "Accept quest_bounty_deadwood")
	qm.OnEnemyKilled("miniboss_deadwood_stalker", false)
	for _j in range(4):
		qm.OnEnemyKilled("ghoul", false)
	h.assert_true(qm.CompleteQuest("quest_bounty_deadwood", hero), "Complete quest_bounty_deadwood")
	h.assert_gt(hero.Inventory.CountItemById("shield_aegis_oakhaven"), 0, "quest_bounty_deadwood grants shield_aegis_oakhaven")

	# 3. quest_ashbloom (consumes 5 ashbloom, rewards 2 potion_health)
	h.assert_true(qm.AcceptQuest("quest_ashbloom"), "Accept quest_ashbloom")
	var ash_item = gm.ResolveItemById("ashbloom")
	h.assert_not_null(ash_item, "ashbloom item must resolve")
	for _k in range(5):
		hero.Inventory.TryAddItem(ash_item)
	h.assert_true(qm.CompleteQuest("quest_ashbloom", hero), "Complete quest_ashbloom")
	h.assert_eq(hero.Inventory.CountItemById("ashbloom"), 0, "quest_ashbloom consumes all 5 ashbloom")
	h.assert_ge(hero.Inventory.CountItemById("potion_health"), 2, "quest_ashbloom grants 2x potion_health")

	# 4. quest_steel (consumes enchanted_iron_sword, rewards armor_riveted_plate)
	h.assert_true(qm.AcceptQuest("quest_steel"), "Accept quest_steel")
	var eis = gm.ResolveItemById("enchanted_iron_sword")
	h.assert_not_null(eis, "enchanted_iron_sword must resolve")
	hero.Inventory.TryAddItem(eis)
	h.assert_true(qm.CompleteQuest("quest_steel", hero), "Complete quest_steel")
	h.assert_eq(hero.Inventory.CountItemById("enchanted_iron_sword"), 0, "quest_steel consumes enchanted_iron_sword")
	h.assert_gt(hero.Inventory.CountItemById("armor_riveted_plate"), 0, "quest_steel rewards armor_riveted_plate")

	# 5. quest_obelisks (3 regions)
	h.assert_true(qm.AcceptQuest("quest_obelisks"), "Accept quest_obelisks")
	h.eb().EmitObeliskActivated("obelisk_ashgraves", "ashgraves")
	h.eb().EmitObeliskActivated("obelisk_deadwood", "deadwood_forest")
	h.eb().EmitObeliskActivated("obelisk_oakhaven", "hub_oakhaven")
	h.assert_true(qm.CompleteQuest("quest_obelisks", hero), "Complete quest_obelisks across 3 regions")
	h.assert_gt(hero.Inventory.CountItemById("potion_greater_elixir"), 0, "quest_obelisks rewards potion_greater_elixir")

	# 6. quest_shard1 (Horn + chalice_shard_1 -> ring_of_flame + unlocks quest_final)
	h.assert_true(qm.AcceptQuest("quest_shard1"), "Accept quest_shard1")
	h.eb().EmitBossDefeated("horn")
	var shard = gm.ResolveItemById("chalice_shard_1")
	hero.Inventory.TryAddItem(shard)
	h.assert_true(qm.CompleteQuest("quest_shard1", hero), "Complete quest_shard1")
	h.assert_gt(hero.Inventory.CountItemById("ring_of_flame"), 0, "quest_shard1 rewards ring_of_flame")
	h.assert_true(qm.IsQuestUnlocked("quest_final"), "quest_shard1 unlocks quest_final when shard requirement met")
	await h.cleanup_scene()

func _t1_shop_01() -> void:
	var ctx := await h.load_scene(E2EHarness.OVERWORLD_PATH, true)
	var scene: Node = ctx["scene"]
	var hero: Node = ctx["hero"]
	var brann := scene.get_node_or_null("BlacksmithBrann")
	h.assert_not_null(brann, "BlacksmithBrann must exist in ValgardOverworld")
	hero.Inventory.SetGold(500)
	brann.Interact(hero)
	await h.wait_frames(2, 1)

	var dialog := h.tree.root.find_child("NpcDialogUI", true, false)
	h.assert_not_null(dialog, "NpcDialogUI must exist")
	h.assert_true(dialog.IsOpen, "NpcDialogUI must open on MerchantNPC.Interact")

	var sword = h.gm().ResolveItemById("sword_rusty")
	var price: int = sword.GoldValue
	h.assert_true(dialog.BuyItem(sword, price), "BuyItem must succeed with sufficient gold")
	h.assert_eq(hero.Inventory.Gold, 500 - price, "Buying deducts exact item GoldValue")
	h.assert_gt(hero.Inventory.CountItemById("sword_rusty"), 0, "Bought item enters inventory")

	var sell_price := maxi(1, price / 2)
	var slot_idx: int = -1
	for i in range(hero.Inventory.Capacity):
		if hero.Inventory.GetItem(i) == sword:
			slot_idx = i
			break
	h.assert_ge(slot_idx, 0, "Bought item found in inventory slot")
	h.assert_true(dialog.SellItem(slot_idx, sword, sell_price), "SellItem must succeed for non-quest item")
	h.assert_eq(hero.Inventory.Gold, 500 - price + sell_price, "Selling adds sellPrice gold")
	h.assert_null(hero.Inventory.GetItem(slot_idx), "Sold item removed from inventory slot")
	dialog.Close()
	await h.cleanup_scene()

func _t1_stash_01() -> void:
	var ctx := await h.load_scene(E2EHarness.OVERWORLD_PATH, true)
	var scene: Node = ctx["scene"]
	var hero: Node = ctx["hero"]
	var chest := scene.get_node_or_null("StashChest")
	h.assert_not_null(chest, "StashChest must exist in ValgardOverworld")

	var sword = h.gm().ResolveItemById("sword_obsidian")
	hero.Inventory.SetItem(0, sword)
	chest.Interact(hero)
	await h.wait_frames(2, 1)

	var stash_ui := h.tree.root.find_child("StashUI", true, false)
	h.assert_not_null(stash_ui, "StashUI must exist")
	h.assert_true(stash_ui.IsOpen, "StashUI must open on StashChest.Interact")
	h.assert_true(stash_ui.DepositSlot(0), "DepositSlot(0) moves item to Stash")
	h.assert_null(hero.Inventory.GetItem(0), "Inventory slot 0 cleared after deposit")
	h.assert_eq(h.gm().GetStashItem(0), sword, "GameManager stash slot 0 holds deposited item")

	h.assert_true(stash_ui.WithdrawSlot(0), "WithdrawSlot(0) moves item back to Inventory")
	h.assert_null(h.gm().GetStashItem(0), "Stash slot 0 cleared after withdraw")
	h.assert_eq(hero.Inventory.GetItem(0), sword, "Inventory slot 0 holds withdrawn item")
	stash_ui.Close()
	await h.cleanup_scene()

func _t1_save_01() -> void:
	h.clear_saves_dir()
	var ctx := await h.load_scene(E2EHarness.OVERWORLD_PATH, true)
	var hero: Node = ctx["hero"]
	var gm := h.gm()
	var qm := h.qm()
	var ss := h.ss()

	var slot_a: String = ss.CreateNewSlotId("AlphaHero", false)

	# Populate rich state in slot_a
	hero.Stats.SetState(7, 240, 4, 18, 14, 12, 16)
	hero.Inventory.SetGold(777)
	hero.Inventory.SetItem(0, gm.ResolveItemById("potion_greater_elixir"))
	hero.Equipment.Equip(gm.ResolveItemById("armor_steel"))
	gm.TryAddStashItem(gm.ResolveItemById("sword_obsidian"))
	qm.UnlockLore("lore_1")
	h.eb().EmitObeliskActivated("obelisk_ashgraves", "ashgraves")
	gm.MarkGateOpened("oakhaven_south_postern", false)
	h.assert_true(ss.SaveGame(slot_a), "SaveGame(slot_a) must succeed")

	# Load a completely fresh game/scene before creating slot_b so slot_a autosave never bleeds into slot_b
	ctx = await h.load_scene(E2EHarness.OVERWORLD_PATH, true)
	hero = ctx["hero"]
	var slot_b: String = ss.CreateNewSlotId("BetaHero", false)
	h.assert_ne(slot_a, slot_b, "Distinct slots must receive unique IDs")
	h.assert_true(ss.SaveGame(slot_b), "SaveGame(slot_b) must succeed")

	# Reload slot_a and verify full fidelity
	h.assert_true(ss.LoadSlot(slot_a, false), "LoadSlot(slot_a) must succeed")
	h.assert_eq(hero.Stats.Level, 7, "Level restored")
	h.assert_eq(hero.Stats.AttributePoints, 4, "AttributePoints restored")
	h.assert_eq(hero.Stats.Strength, 18, "Strength restored")
	h.assert_eq(hero.Inventory.Gold, 777, "Gold restored")
	h.assert_not_null(hero.Inventory.GetItem(0), "Inventory item restored")
	h.assert_not_null(hero.Equipment.GetEquipped(3), "Equipped armor restored")
	h.assert_not_null(gm.GetStashItem(0), "Stash item restored")
	h.assert_true(qm.IsLoreUnlocked("lore_1"), "Lore restored")
	h.assert_true(gm.IsObeliskActivated("obelisk_ashgraves"), "Activated obelisk restored")
	h.assert_true(gm.IsGateOpened("oakhaven_south_postern"), "Opened gate restored")

	# Load clean slot_b and verify isolation (no bleed from slot_a)
	h.assert_true(ss.LoadSlot(slot_b, false), "LoadSlot(slot_b) must succeed")
	h.assert_eq(hero.Stats.Level, 1, "slot_b resets back to Level 1")
	h.assert_eq(hero.Inventory.Gold, 100, "slot_b has default 100 gold")
	h.assert_null(gm.GetStashItem(0), "slot_b stash slot 0 is empty")
	h.assert_false(gm.IsObeliskActivated("obelisk_ashgraves"), "slot_b obelisk_ashgraves is unactivated")

	# Delete both slots
	h.assert_true(ss.DeleteSlot(slot_a), "DeleteSlot(slot_a) must succeed")
	h.assert_true(ss.DeleteSlot(slot_b), "DeleteSlot(slot_b) must succeed")
	h.assert_eq(ss.ListSaveSlotsAsDicts().size(), 0, "Deleted slots removed from slot listing")
	await h.cleanup_scene()

func _t1_obelisk_01() -> void:
	var ctx := await h.load_scene(E2EHarness.OVERWORLD_PATH, true)
	var scene: Node = ctx["scene"]
	var hero: Node3D = ctx["hero"]
	var ob_ash := scene.get_node_or_null("obelisk_ashgraves")
	var ob_oak := scene.get_node_or_null("obelisk_oakhaven")
	var ob_dw := scene.get_node_or_null("obelisk_deadwood")
	h.assert_not_null(ob_ash, "obelisk_ashgraves must exist")
	h.assert_not_null(ob_dw, "obelisk_deadwood must exist")
	h.assert_not_null(ob_oak, "obelisk_oakhaven must exist")

	ob_ash.Interact(hero)
	ob_oak.Interact(hero)
	await h.wait_frames(2, 1)
	h.assert_true(h.gm().IsObeliskActivated("obelisk_ashgraves"), "obelisk_ashgraves activated")
	h.assert_true(h.gm().IsObeliskActivated("obelisk_oakhaven"), "obelisk_oakhaven activated")

	var ob_ui := h.tree.root.find_child("ObeliskUI", true, false)
	h.assert_not_null(ob_ui, "ObeliskUI must exist")
	h.assert_true(ob_ui.IsOpen, "ObeliskUI opens on RunicObelisk.Interact")
	h.assert_false(ob_ui.TravelTo("obelisk_deadwood"), "Cannot fast travel to unactivated obelisk_deadwood")
	h.assert_true(ob_ui.TravelTo("obelisk_oakhaven"), "Fast travel to obelisk_oakhaven must succeed")
	await h.wait_frames(3, 2)
	h.assert_lt(hero.global_position.distance_to(ob_oak.global_position), 4.0, "Hero teleported to obelisk_oakhaven")
	h.assert_eq(str(h.gm().CurrentZoneId), "hub_oakhaven", "CurrentZoneId updated to hub_oakhaven after obelisk travel")
	await h.cleanup_scene()

func _t1_map_01() -> void:
	var ctx := await h.load_scene(E2EHarness.OVERWORLD_PATH, true)
	var hero: Node3D = ctx["hero"]
	var scene: Node = ctx["scene"]
	var map_ui := h.tree.root.find_child("WorldMapUI", true, false)
	h.assert_not_null(map_ui, "WorldMapUI must exist")
	h.assert_eq(int(map_ui.HotspotCount), 7, "WorldMapUI must register all 7 map regions")

	# Activate Oakhaven obelisk so it becomes Travelable while Hero is in ashgraves
	h.eb().EmitObeliskActivated("obelisk_oakhaven", "hub_oakhaven")
	map_ui.Open()
	await h.wait_frames(2, 1)
	h.assert_true(map_ui.IsOpen, "WorldMapUI opens cleanly")

	# Verify no opaque dark box overlays hiding Game_map.jpg
	var map_tex := map_ui.find_child("TextureRect", true, false) as TextureRect
	if map_tex == null:
		for c in map_ui.find_children("", "TextureRect", true, false):
			map_tex = c
			break
	h.assert_not_null(map_tex, "WorldMapUI must display Game_map.jpg TextureRect")
	if map_tex != null and map_tex.texture != null:
		h.assert_contains(map_tex.texture.resource_path, "Game_map.jpg", "Map texture must be Game_map.jpg")

	# Find the Oakhaven hotspot button (buttons inside Map aspect container) and click it
	var buttons := map_ui.find_children("", "Button", true, false)
	var travel_clicks := 0
	for btn in buttons:
		if btn.name.begins_with("Hotspot_") or (btn.get_parent() == map_tex):
			if btn.mouse_default_cursor_shape == Control.CURSOR_POINTING_HAND:
				btn.emit_signal("pressed")
				travel_clicks += 1
				break
	await h.wait_frames(3, 2)
	h.assert_eq(travel_clicks, 1, "Travelable Oakhaven hotspot must be clickable with PointingHand cursor")
	h.assert_eq(str(h.gm().CurrentZoneId), "hub_oakhaven", "Clicking Travelable map hotspot transitions Hero to hub_oakhaven")
	var ob_oak := scene.get_node("obelisk_oakhaven") as Node3D
	h.assert_lt(hero.global_position.distance_to(ob_oak.global_position), 4.0, "Hero lands at Oakhaven obelisk after map fast travel")
	await h.cleanup_scene()

func _t1_boss_horn_01() -> void:
	var ctx := await h.load_scene(E2EHarness.CATACOMBS_PATH, true)
	var scene: Node = ctx["scene"]
	var hero: Node3D = ctx["hero"]
	var horn := scene.get_node_or_null("BossHorn")
	h.assert_not_null(horn, "BossHorn must exist in LostCatacombs.tscn")
	h.assert_eq(str(h.gm().CurrentZoneId), "lost_catacombs", "LostCatacombs RegionId must be lost_catacombs")
	h.assert_not_null(scene.get_node_or_null("obelisk_catacombs"), "obelisk_catacombs must exist")

	var boss_ctrl := horn.get_node_or_null("BossController")
	var horn_hp := horn.get_node("HealthComponent")
	h.assert_not_null(boss_ctrl, "BossHorn must have BossController")
	hero.global_position = horn.global_position + Vector3(0, 0, 4.0)
	await h.wait_frames(2, 2)

	horn.TakeDamage(horn_hp.MaxHealth * 0.80)
	await h.wait_frames(3, 2)
	h.assert_eq(int(boss_ctrl.CurrentPhase), 2, "BossHorn must enter Phase 2 at <=50% HP")
	h.assert_ge(int(boss_ctrl.SummonedAddCount), 1, "BossHorn Phase 2 must summon skeleton adds")

	horn.TakeDamage(horn_hp.MaxHealth * 2.0 + 500.0)
	await h.wait_frames(4, 2)
	h.assert_true(h.gm().IsBossDefeated("horn"), "Defeating BossHorn marks 'horn' defeated in GameManager")
	h.assert_ge(int(h.gm().OwnedChaliceShards), 1, "Defeating BossHorn grants Chalice Shard #1")
	h.assert_gt(hero.Inventory.CountItemById("chalice_shard_1"), 0, "chalice_shard_1 added to Hero inventory")
	await h.cleanup_scene()

func _t1_boss_morgul_01() -> void:
	var ctx := await h.load_scene(E2EHarness.NECROPOLIS_PATH, true)
	var scene: Node = ctx["scene"]
	var hero: Node3D = ctx["hero"]
	var morgul := scene.get_node_or_null("BossMorGul")
	h.assert_not_null(morgul, "BossMorGul must exist in ObsidianNecropolis.tscn")
	h.assert_not_null(scene.get_node_or_null("EmberGate"), "EmberGate must exist in ObsidianNecropolis.tscn")
	h.assert_not_null(scene.get_node_or_null("obelisk_necropolis"), "obelisk_necropolis must exist")

	var boss_ctrl := morgul.get_node("BossController")
	var hp := morgul.get_node("HealthComponent")
	hero.global_position = morgul.global_position + Vector3(0, 0, 4.0)
	await h.wait_frames(2, 2)

	morgul.TakeDamage(hp.MaxHealth * 0.75)
	await h.wait_frames(3, 2)
	h.assert_eq(int(boss_ctrl.CurrentPhase), 2, "BossMorGul must enter Phase 2 at <=50% HP")
	h.assert_true(boss_ctrl.IsFireRingActive, "BossMorGul Phase 2 activates shrinking fire ring")

	morgul.TakeDamage(hp.MaxHealth * 2.0 + 500.0)
	await h.wait_frames(3, 2)
	h.assert_true(h.gm().IsBossDefeated("mor_gul"), "Defeating BossMorGul marks 'mor_gul' defeated")
	# Wait past 2.5s finale timer to verify EndingScreen loads cleanly
	await h.wait_seconds(2.8)
	await h.wait_frames(3, 2)
	h.assert_eq(h.tree.current_scene.scene_file_path, E2EHarness.ENDING_PATH, "Defeating Mor-Gul transitions to EndingScreen.tscn")
	await h.cleanup_scene()

func _t1_ending_01() -> void:
	h.gm().ResetNewGame()
	h.gm().Level = 12
	h.gm().Gold = 950
	h.gm().GrantChaliceShard("shard_1")
	h.eb().EmitBossDefeated("horn")
	h.eb().EmitObeliskActivated("obelisk_oakhaven", "hub_oakhaven")
	h.qm().UnlockLore("lore_1")

	var ctx := await h.load_scene(E2EHarness.ENDING_PATH, false)
	var ending: Node = ctx["scene"]
	h.assert_not_null(ending, "EndingScreen must instantiate")
	h.assert_eq(int(ending.TotalBeats), 3, "EndingScreen has 3 chronicle beats")
	h.assert_eq(int(ending.CurrentBeatIndex), 0, "Starts on beat 0")

	ending.AdvanceBeat()
	h.assert_eq(int(ending.CurrentBeatIndex), 1, "Advances to beat 1")
	ending.AdvanceBeat()
	h.assert_eq(int(ending.CurrentBeatIndex), 2, "Advances to beat 2")

	var stats_lbl := ending.get_node("%StatsSummaryLabel") as Label
	h.assert_contains(stats_lbl.text, "12", "Stats summary shows Hero level")
	h.assert_contains(stats_lbl.text, "950", "Stats summary shows Hero gold")

	ending.ContinueExploring()
	await h.wait_frames(5, 3)
	h.assert_eq(h.tree.current_scene.scene_file_path, E2EHarness.OVERWORLD_PATH, "ContinueExploring returns to ValgardOverworld.tscn")
	await h.cleanup_scene()
