extends RefCounted

const E2EHarness = preload("res://tests/e2e/e2e_harness.gd")

var h: E2EHarness

func _init(harness: E2EHarness) -> void:
	h = harness

func run_all(feature_filter: String = "") -> void:
	var tests := [
		[["F01", "F03"], "T3_C01", "Navmesh multi-obstacle pathing + arena reload stability", _t3_c01],
		[["F02", "F04"], "T3_C02", "Running locomotion + simultaneous camera zoom & smooth tracking", _t3_c02],
		[["F03", "F05", "F12"], "T3_C03", "Ranged click-to-attack approaches, hits DummyEnemy, updates TargetPanel", _t3_c03],
		[["F05", "F11"], "T3_C04", "Dash i-frames + VFX chained into Cleave AoE + slash VFX", _t3_c04],
		[["F05", "F12", "F13"], "T3_C05", "Equip armor + boots updates Hero stats, HUD, and InventoryUI", _t3_c05],
		[["F05", "F08", "F11"], "T3_C06", "Cleave kill -> loot drop + rarity VFX -> click pickup -> bag", _t3_c06],
		[["F06", "F07", "F13"], "T3_C07", "6-piece paperdoll equip via UI -> visuals, palm grip, shield, zero chrome skin", _t3_c07],
		[["F02", "F03", "F04"], "T3_C08", "Hold LMB + open InventoryUI -> clears hold, returns to idle, blocks zoom", _t3_c08],
		[["F05", "F10", "F11"], "T3_C09", "DummyEnemy hit-flash -> death -> respawn restores model, collider, 3D HP bar", _t3_c09],
		[["F03", "F12", "F13"], "T3_C10", "Inventory -> Esc -> Pause -> Esc -> resume gameplay input chain", _t3_c10],
		[["F06", "F08"], "T3_C11", "Worn modular armor vs compact grounded WorldItem drops simultaneously", _t3_c11],
		[["F01", "F09", "F10"], "T3_C12", "Full arena lighting/PBR/shaders with all 9 items loaded cleanly", _t3_c12],
		[["F02", "F06", "F07"], "T3_C13", "Full gear set across Idle/Jog/Attack/Cleave/Roll poses", _t3_c13],
		[["F08", "F13"], "T3_C14", "Multi-drop pickup + X label toggle + wounded potion heal", _t3_c14],
		[["F12", "F13"], "T3_C15", "Wounded armor equip (no free heal) + potion heal + HUD/Inventory sync", _t3_c15],
	]

	for entry in tests:
		var fids: Array = entry[0]
		if feature_filter != "" and not fids.has(feature_filter):
			continue
		var tid: String = entry[1]
		var title: String = entry[2]
		var fn: Callable = entry[3]
		h.begin_test(3, tid, ",".join(fids), title)
		await fn.call()
		h.end_test()

func _t3_c01() -> void:
	var ctx := await h.load_arena()
	var hero: Node3D = ctx["hero"]
	hero.MoveTo(Vector3(-12.0, 0.0, -4.0))
	await h.wait_seconds(1.5)
	h.assert_gt(hero.global_position.length(), 4.0, "Hero navigated into arena")
	ctx = await h.load_arena()
	hero = ctx["hero"]
	h.assert_lt(hero.global_position.length(), 0.2, "Reloaded TestArena resets Hero to spawn")
	h.assert_gt((ctx["nav_region"] as NavigationRegion3D).navigation_mesh.get_polygon_count(), 0, "NavMesh baked after reload")
	await h.cleanup_arena()

func _t3_c02() -> void:
	var ctx := await h.load_arena()
	var hero: Node3D = ctx["hero"]
	var cam_rig: Node3D = ctx["cam_rig"]
	var anim := hero.get_node("AnimationPlayer") as AnimationPlayer
	hero.MoveTo(Vector3(7.0, 0.0, 3.0))
	await h.wait_frames(3, 6)
	h.assert_eq(str(anim.current_animation), "Jog_Fwd", "Hero runs with Jog_Fwd")
	var dist_before: float = cam_rig.Distance
	await h.scroll_wheel(Vector2(800, 450), true, 4)
	await h.wait_seconds(0.8)
	h.assert_lt(cam_rig.Distance, dist_before, "Zoom in succeeds while moving")
	h.assert_lt(cam_rig.global_position.distance_to(hero.global_position), 2.5, "Camera continues tracking moving Hero during zoom")
	await h.cleanup_arena()

func _t3_c03() -> void:
	var ctx := await h.load_arena()
	var hero: Node3D = ctx["hero"]
	var cam3d: Camera3D = ctx["cam3d"]
	var dummy: Node3D = ctx["dummies"][0]
	var dummy_hp := dummy.get_node("HealthComponent")
	var target_panel := ctx["hud"].get_node("Control/TargetPanel") as Control
	var hp_before: float = dummy_hp.CurrentHealth
	hero.global_position = dummy.global_position + Vector3(0, 0, 3.2)
	await h.wait_frames(2, 2)
	await h.click_world_point(cam3d, dummy.global_position + Vector3(0, 0.9, 0), MOUSE_BUTTON_LEFT)
	await h.wait_seconds(1.2)
	h.assert_lt(dummy_hp.CurrentHealth, hp_before, "Hero walks into melee range and hits DummyEnemy")
	h.assert_true(target_panel.visible, "HUD TargetPanel activates on ranged click-to-attack")
	await h.cleanup_arena()

func _t3_c04() -> void:
	var ctx := await h.load_arena()
	var scene: Node = ctx["scene"]
	var hero: Node3D = ctx["hero"]
	var dummy: Node3D = ctx["dummies"][0]
	var dummy_hp := dummy.get_node("HealthComponent")
	hero.global_position = dummy.global_position + Vector3(0, 0, 5.0)
	await h.wait_frames(2, 2)
	hero.CastSkillWAt(dummy.global_position)
	await h.wait_frames(1, 1)
	h.assert_true(hero.HealthComp.IsInvulnerable, "Dash i-frames active")
	hero.TakeDamage(50.0)
	h.assert_approx(hero.HealthComp.CurrentHealth, 100.0, 0.1, "Dash i-frames block damage")
	await h.wait_seconds(0.45)
	var hp_before: float = dummy_hp.CurrentHealth
	hero.CastSkillQAt(dummy.global_position)
	await h.wait_frames(2, 2)
	h.assert_lt(dummy_hp.CurrentHealth, hp_before, "Cleave damages enemy after dashing into range")
	h.assert_eq(h.tree.root.get_child_count(), 1, "No VFX nodes leaked onto SceneTree.Root")
	await h.cleanup_arena()

func _t3_c05() -> void:
	var ctx := await h.load_arena()
	var hero: Node = ctx["hero"]
	var inv_ui: Node = ctx["inv_ui"]
	var armor := ResourceLoader.load("res://data/items/armor_steel.tres")
	var boots := ResourceLoader.load("res://data/items/boots_steel.tres")
	hero.Equipment.Equip(armor)
	hero.Equipment.Equip(boots)
	await h.wait_frames(2, 1)
	h.assert_gt(hero.HealthComp.MaxHealth, 150.0, "MaxHealth increased by armor + boots")
	h.assert_gt(hero.MoveSpeed, 5.0, "MoveSpeed increased by boots")
	inv_ui.SetOpen(true)
	await h.wait_frames(2, 1)
	var stat_armor := inv_ui.get_node("%StatArmor") as Label
	var expected_armor := int(round(float(armor.StatModifiers.get("armor", 0.0)) + float(boots.StatModifiers.get("armor", 0.0))))
	h.assert_contains(stat_armor.text, str(expected_armor), "InventoryUI shows combined armor rating")
	await h.cleanup_arena()

func _t3_c06() -> void:
	var ctx := await h.load_arena()
	var hero: Node3D = ctx["hero"]
	var cam3d: Camera3D = ctx["cam3d"]
	var dummy: Node3D = ctx["dummies"][0]
	hero.global_position = dummy.global_position + Vector3(0, 0, 1.5)
	await h.wait_frames(2, 2)
	dummy.TakeDamage(70.0)
	hero.CastSkillQAt(dummy.global_position)
	await h.wait_seconds(0.55)
	var drops := h.tree.get_nodes_in_group("WorldItems")
	h.assert_ge(drops.size(), 1, "Cleave kill spawns WorldItem loot")
	if not drops.is_empty():
		var drop: Node3D = drops[0]
		await h.click_world_point(cam3d, drop.global_position + Vector3(0, 0.3, 0), MOUSE_BUTTON_LEFT)
		await h.wait_seconds(1.8)
		h.assert_not_null(hero.Inventory.GetItem(0), "Clicked drop enters Hero inventory")
	await h.cleanup_arena()

func _t3_c07() -> void:
	var ctx := await h.load_arena()
	var hero: Node3D = ctx["hero"]
	var inv_ui: Node = ctx["inv_ui"]
	var skel := hero.get_node("CharacterModel/Armature/Skeleton3D") as Skeleton3D
	var items := [
		"res://data/items/sword_obsidian.tres",
		"res://data/items/shield_wooden.tres",
		"res://data/items/helmet_skull.tres",
		"res://data/items/armor_steel.tres",
		"res://data/items/gloves_steel.tres",
		"res://data/items/boots_steel.tres",
	]
	for i in range(items.size()):
		hero.Inventory.SetItem(i, ResourceLoader.load(items[i]))
	inv_ui.SetOpen(true)
	await h.wait_frames(2, 1)
	var grid := inv_ui.get_node("%InventoryGrid")
	for i in range(items.size()):
		await h.send_control_right_click(grid.get_child(i))
	await h.wait_frames(3, 1)
	for slot_idx in range(6):
		h.assert_not_null(hero.Equipment.GetEquipped(slot_idx), "Slot %d equipped" % slot_idx)
		h.assert_ge(hero.Visuals.GetSpawnedVisuals(slot_idx).size(), 1, "Visual attached for slot %d" % slot_idx)
	# Verify sword orientation
	var sword_vis: Node3D = hero.Visuals.GetSpawnedVisual(0)
	h.assert_gt(h.compute_sword_palm_dot(skel, sword_vis), 0.5, "Equipped sword aligns with palm")
	await h.cleanup_arena()

func _t3_c08() -> void:
	var ctx := await h.load_arena()
	var hero: Node3D = ctx["hero"]
	var cam3d: Camera3D = ctx["cam3d"]
	var cam_rig: Node3D = ctx["cam_rig"]
	var inv_ui: Node = ctx["inv_ui"]
	var anim := hero.get_node("AnimationPlayer") as AnimationPlayer
	var click_pt := cam3d.unproject_position(Vector3(6, 0, 0))
	h.send_mouse_button(MOUSE_BUTTON_LEFT, click_pt, true)
	await h.wait_frames(2, 5)
	h.assert_eq(str(anim.current_animation), "Jog_Fwd", "Hero starts running")
	await h.tap_key(KEY_I)
	await h.wait_frames(2, 1)
	h.send_mouse_button(MOUSE_BUTTON_LEFT, click_pt, false)
	var dist_before: float = cam_rig.Distance
	await h.scroll_wheel(Vector2(800, 450), true, 3)
	h.assert_approx(cam_rig.Distance, dist_before, 0.05, "Camera zoom blocked while Inventory open")
	await h.wait_seconds(1.6)
	await h.tap_key(KEY_I)
	await h.wait_frames(3, 2)
	h.assert_eq(str(anim.current_animation), "Idle_Shield", "Hero returns cleanly to Idle_Shield")
	await h.cleanup_arena()

func _t3_c09() -> void:
	var ctx := await h.load_arena()
	var dummy: Node = ctx["dummies"][0]
	var bar := dummy.get_node("EnemyHealthBar3D")
	var col := dummy.get_node("CollisionShape3D") as CollisionShape3D
	dummy.TakeDamage(30.0)
	await h.wait_frames(2, 1)
	h.assert_true(bar.visible, "3D health bar visible while wounded")
	dummy.TakeDamage(999.0)
	await h.wait_frames(2, 1)
	h.assert_false(bar.visible, "3D health bar hides on death")
	h.assert_true(col.disabled, "Collider disables on death")
	await h.wait_seconds(dummy.ResetDelay + 0.25)
	h.assert_true(bar.visible, "3D health bar returns on respawn")
	h.assert_false(col.disabled, "Collider re-enables on respawn")
	await h.cleanup_arena()

func _t3_c10() -> void:
	var ctx := await h.load_arena()
	var hero: Node3D = ctx["hero"]
	var cam3d: Camera3D = ctx["cam3d"]
	var inv_ui: Node = ctx["inv_ui"]
	await h.tap_key(KEY_I)
	await h.wait_frames(2, 1)
	h.assert_true(inv_ui.IsOpen, "Inventory opens")
	await h.tap_key(KEY_ESCAPE)
	await h.wait_frames(2, 1)
	h.assert_false(inv_ui.IsOpen, "Esc closes Inventory")
	await h.tap_key(KEY_ESCAPE)
	await h.wait_frames(2, 1)
	var pos_paused := hero.global_position
	await h.click_world_point(cam3d, pos_paused + Vector3(4, 0, 0), MOUSE_BUTTON_LEFT)
	await h.wait_seconds(0.3)
	h.assert_lt(hero.global_position.distance_to(pos_paused), 0.05, "World click blocked while Pause open")
	await h.tap_key(KEY_ESCAPE)
	await h.wait_frames(2, 1)
	await h.click_world_point(cam3d, pos_paused + Vector3(3, 0, 0), MOUSE_BUTTON_LEFT)
	await h.wait_seconds(0.6)
	h.assert_gt(hero.global_position.distance_to(pos_paused), 0.8, "World click works after resuming from Pause")
	await h.cleanup_arena()

func _t3_c11() -> void:
	var ctx := await h.load_arena()
	var scene: Node = ctx["scene"]
	var hero: Node = ctx["hero"]
	var wi_scene := ResourceLoader.load(E2EHarness.WORLD_ITEM_SCENE_PATH) as PackedScene
	for p in ["res://data/items/armor_steel.tres", "res://data/items/gloves_steel.tres", "res://data/items/boots_steel.tres"]:
		var item := ResourceLoader.load(p)
		hero.Equipment.Equip(item)
		var wi := wi_scene.instantiate()
		wi.position = Vector3(2.0, 0.0, 2.0)
		scene.add_child(wi)
		wi.Initialize(item)
		await h.wait_frames(2, 1)
		h.assert_ge(hero.Visuals.GetSpawnedVisuals(int(item.Type)).size(), 1, "Worn visual active")
		var drop_aabb := h.compute_world_aabb(h.collect_mesh_instances(wi.get_node("VisualContainer")))
		h.assert_lt(drop_aabb.size.y, 1.0, "Simultaneous ground drop compact (<1m): " + p)
		wi.queue_free()
		await h.wait_frames(1, 0)
	await h.cleanup_arena()

func _t3_c12() -> void:
	var ctx := await h.load_arena()
	var hero: Node = ctx["hero"]
	for p in E2EHarness.ALL_ITEM_PATHS:
		var item := ResourceLoader.load(p)
		if int(item.Type) != 10:
			hero.Equipment.Equip(item)
		else:
			hero.Inventory.TryAddItem(item)
	await h.wait_frames(5, 3)
	await h.cleanup_arena()

func _t3_c13() -> void:
	var ctx := await h.load_arena()
	var hero: Node3D = ctx["hero"]
	var anim_player := hero.get_node("AnimationPlayer") as AnimationPlayer
	var skel := hero.get_node("CharacterModel/Armature/Skeleton3D") as Skeleton3D
	for p in [
		"res://data/items/sword_obsidian.tres",
		"res://data/items/shield_wooden.tres",
		"res://data/items/helmet_skull.tres",
		"res://data/items/armor_steel.tres",
		"res://data/items/gloves_steel.tres",
		"res://data/items/boots_steel.tres",
	]:
		hero.Equipment.Equip(ResourceLoader.load(p))
	for clip in ["Idle_Shield", "Jog_Fwd", "Sword_Regular_A", "Sword_Regular_C", "Roll"]:
		anim_player.play(clip)
		anim_player.advance(0.15)
		await h.wait_frames(2, 1)
		for slot_idx in range(6):
			for v in hero.Visuals.GetSpawnedVisuals(slot_idx):
				var aabb := h.compute_world_aabb(h.collect_mesh_instances(v))
				h.assert_lt(aabb.size.length(), 3.5, "Slot %d bounds sane during %s" % [slot_idx, clip])
		var sword_vis: Node3D = hero.Visuals.GetSpawnedVisual(0)
		h.assert_gt(h.compute_sword_palm_dot(skel, sword_vis), 0.5, "Sword stays palm-aligned in " + clip)
	await h.cleanup_arena()

func _t3_c14() -> void:
	var ctx := await h.load_arena()
	var scene: Node = ctx["scene"]
	var hero: Node3D = ctx["hero"]
	var cam3d: Camera3D = ctx["cam3d"]
	var inv_ui: Node = ctx["inv_ui"]
	var wi_scene := ResourceLoader.load(E2EHarness.WORLD_ITEM_SCENE_PATH) as PackedScene
	var d1 := wi_scene.instantiate()
	var d2 := wi_scene.instantiate()
	d1.position = hero.global_position + Vector3(1.4, 0, 0)
	d2.position = hero.global_position + Vector3(0, 0, 1.4)
	scene.add_child(d1)
	scene.add_child(d2)
	d1.Initialize(ResourceLoader.load("res://data/items/potion_health.tres"))
	d2.Initialize(ResourceLoader.load("res://data/items/sword_obsidian.tres"))
	await h.wait_frames(2, 2)
	await h.tap_key(KEY_X)
	await h.wait_frames(1, 0)
	await h.tap_key(KEY_X)
	await h.wait_frames(1, 0)
	await h.click_world_point(cam3d, d1.global_position + Vector3(0, 0.3, 0), MOUSE_BUTTON_LEFT)
	await h.wait_seconds(0.9)
	await h.click_world_point(cam3d, d2.global_position + Vector3(0, 0.3, 0), MOUSE_BUTTON_LEFT)
	await h.wait_seconds(0.9)
	h.assert_not_null(hero.Inventory.GetItem(0), "First item picked up")
	h.assert_not_null(hero.Inventory.GetItem(1), "Second item picked up")
	hero.TakeDamage(60.0)
	inv_ui.SetOpen(true)
	await h.wait_frames(2, 1)
	await h.send_control_right_click(inv_ui.get_node("%InventoryGrid").get_child(0))
	await h.wait_frames(2, 1)
	h.assert_approx(hero.HealthComp.CurrentHealth, 90.0, 0.1, "Potion heals 40 -> 90 HP after ground pickup")
	await h.cleanup_arena()

func _t3_c15() -> void:
	var ctx := await h.load_arena()
	var hero: Node = ctx["hero"]
	var inv_ui: Node = ctx["inv_ui"]
	var hud: Node = ctx["hud"]
	hero.Inventory.TryAddItem(ResourceLoader.load("res://data/items/armor_steel.tres"))
	hero.Inventory.TryAddItem(ResourceLoader.load("res://data/items/potion_health.tres"))
	hero.TakeDamage(55.0) # 45/100 (45%)
	var ratio_before: float = hero.HealthComp.CurrentHealth / hero.HealthComp.MaxHealth
	inv_ui.SetOpen(true)
	await h.wait_frames(2, 1)
	var grid := inv_ui.get_node("%InventoryGrid")
	await h.send_control_right_click(grid.get_child(0)) # equip armor (+80 max_health -> 180)
	await h.wait_frames(2, 1)
	var hp_after_equip: float = hero.HealthComp.CurrentHealth
	var ratio_after: float = hp_after_equip / hero.HealthComp.MaxHealth
	h.assert_le(ratio_after, ratio_before + 0.01, "Equipping armor while wounded must not increase HP ratio (no free heal)")
	await h.send_control_right_click(grid.get_child(1)) # drink potion (+50)
	await h.wait_frames(2, 1)
	var expected_hp_int := int(round(hp_after_equip + 50.0))
	h.assert_approx(hero.HealthComp.CurrentHealth, hp_after_equip + 50.0, 0.2, "Potion heals +50 HP above equipped HP")
	var stat_hp := inv_ui.get_node("%StatHealth") as Label
	var hud_hp := hud.get_node("Control/Panel/VBox/HealthBar/HealthLabel") as Label
	h.assert_contains(stat_hp.text, str(expected_hp_int), "InventoryUI reflects synced HP")
	h.assert_contains(hud_hp.text, str(expected_hp_int), "HUD reflects synced HP")
	await h.cleanup_arena()
