extends RefCounted

const E2EHarness = preload("res://tests/e2e/e2e_harness.gd")

var h: E2EHarness

func _init(harness: E2EHarness) -> void:
	h = harness

func run_all(feature_filter: String = "") -> void:
	var scenarios := [
		[["F01", "F02", "F03", "F04", "F10"], "T4_S01", "Arena traversal & obstacle navigation loop with smooth camera and idle<->jog", _t4_s01],
		[["F02", "F05", "F11"], "T4_S02", "Full combat loop (LMB + Q Cleave + W Dash + MP regen + enemy death/respawn)", _t4_s02],
		[["F05", "F08", "F11"], "T4_S03", "Enemy kill -> loot drop -> label toggle -> ground click pickup -> cleanup", _t4_s03],
		[["F03", "F05", "F08", "F13"], "T4_S04", "Combat damage -> Inventory (I) -> drink potion (heal_amount) -> HP & HUD sync", _t4_s04],
		[["F06", "F07", "F08", "F13"], "T4_S05", "Full 6-piece gear progression across Idle, Jog, and Attack poses", _t4_s05],
		[["F12", "F13"], "T4_S06", "Inventory & Paperdoll round-trip (swap, unequip, edge tooltips, live MP regen)", _t4_s06],
		[["F03", "F05", "F12"], "T4_S07", "Pause menu (Esc) & modal input isolation during active combat/movement", _t4_s07],
		[["F02", "F04", "F06", "F07", "F10", "F11"], "T4_S08", "Multi-pose GPU Forward+ visual capture (unarmed vs full gear, 5 poses)", _t4_s08],
		[["F03", "F04", "F12", "F13"], "T4_S09", "Multi-resolution UI/UX verification & screenshots (1280x720, 1600x900, 1920x1080)", _t4_s09],
		[["F01", "F09", "F10"], "T4_S10", "180-frame TestArena stability soak + zero runtime/shader/resource error gate", _t4_s10],
		[["F01", "F02", "F03", "F10", "F11"], "T4_S11", "Prewarm cleanup + first-cast/hit/equip perf smoke with zero errors", _t4_s11],
	]

	for entry in scenarios:
		var fids: Array = entry[0]
		if feature_filter != "" and not fids.has(feature_filter):
			continue
		var tid: String = entry[1]
		var title: String = entry[2]
		var fn: Callable = entry[3]
		h.begin_test(4, tid, ",".join(fids), title)
		await fn.call()
		h.end_test()

func _t4_s01() -> void:
	var ctx := await h.load_arena()
	var hero: Node3D = ctx["hero"]
	var cam_rig: Node3D = ctx["cam_rig"]
	var cam3d: Camera3D = ctx["cam3d"]
	var anim := hero.get_node("AnimationPlayer") as AnimationPlayer

	h.assert_eq(str(anim.current_animation), "Idle_Shield", "Hero starts in Idle_Shield")
	await h.click_world_point(cam3d, Vector3(4.0, 0.0, 2.0), MOUSE_BUTTON_LEFT)
	await h.wait_frames(3, 8)
	h.assert_eq(str(anim.current_animation), "Jog_Fwd", "Hero plays Jog_Fwd while running")
	await h.wait_seconds(1.2)
	h.assert_gt(hero.global_position.length(), 2.5, "Hero traversed arena via click-to-move")
	h.assert_lt(cam_rig.global_position.distance_to(hero.global_position), 2.0, "Camera smoothly followed Hero")
	await h.wait_seconds(0.8)
	h.assert_eq(str(anim.current_animation), "Idle_Shield", "Hero returned to Idle_Shield at destination")
	await h.cleanup_arena()

func _t4_s02() -> void:
	var ctx := await h.load_arena()
	var hero: Node3D = ctx["hero"]
	var dummy: Node3D = ctx["dummies"][0]
	var dummy_hp := dummy.get_node("HealthComponent")
	hero.global_position = dummy.global_position + Vector3(0.0, 0.0, 4.0)
	await h.wait_frames(2, 2)

	# Dash into range (invuln active)
	hero.CastSkillWAt(dummy.global_position)
	await h.wait_frames(1, 1)
	h.assert_true(hero.HealthComp.IsInvulnerable, "Dash grants i-frames")
	await h.wait_seconds(0.45)

	# Cleave AoE
	hero.CastSkillQAt(dummy.global_position)
	await h.wait_frames(3, 2)
	h.assert_lt(dummy_hp.CurrentHealth, 100.0, "Cleave damages dummy")

	# Basic melee finisher (55 HP -> 3 clicks at 0.8s cooldown)
	await h.wait_seconds(0.55)
	for _swing in range(3):
		if dummy.IsDead:
			break
		hero.AttackTarget(dummy, true)
		await h.wait_seconds(0.85)
	h.assert_ge(h.tree.get_nodes_in_group("WorldItems").size(), 1, "Enemy killed and dropped loot")
	await h.wait_seconds(dummy.ResetDelay + 0.3)
	h.assert_false(dummy.IsDead, "Dummy respawned cleanly")
	await h.cleanup_arena()

func _t4_s03() -> void:
	var ctx := await h.load_arena()
	var hero: Node3D = ctx["hero"]
	var cam3d: Camera3D = ctx["cam3d"]
	var dummy: Node3D = ctx["dummies"][0]
	dummy.TakeDamage(999.0)
	await h.wait_frames(4, 2)
	var drops := h.tree.get_nodes_in_group("WorldItems")
	h.assert_ge(drops.size(), 1, "Loot spawned on ground")
	await h.tap_key(KEY_X)
	await h.wait_frames(2, 0)
	await h.tap_key(KEY_X)
	await h.wait_frames(2, 0)
	if not drops.is_empty():
		var target_drop: Node3D = drops[0]
		await h.click_world_point(cam3d, target_drop.global_position + Vector3(0, 0.3, 0), MOUSE_BUTTON_LEFT)
		await h.wait_seconds(1.5)
		h.assert_not_null(hero.Inventory.GetItem(0), "Loot picked up into bag slot 0")
	await h.cleanup_arena()

func _t4_s04() -> void:
	var ctx := await h.load_arena()
	var hero: Node = ctx["hero"]
	var inv_ui: Node = ctx["inv_ui"]
	var hud: Node = ctx["hud"]
	hero.Inventory.TryAddItem(ResourceLoader.load("res://data/items/potion_health.tres"))
	hero.TakeDamage(55.0)
	await h.tap_key(KEY_I)
	await h.wait_frames(2, 1)
	h.assert_true(inv_ui.IsOpen, "InventoryUI opens on I")
	await h.send_control_right_click(inv_ui.get_node("%InventoryGrid").get_child(0))
	await h.wait_frames(2, 1)
	h.assert_approx(hero.HealthComp.CurrentHealth, 95.0, 0.1, "Potion healed Hero from 45 to 95 HP")
	var hud_hp := hud.get_node("Control/Panel/VBox/HealthBar/HealthLabel") as Label
	h.assert_contains(hud_hp.text, "95", "HUD HP synced after potion")
	await h.cleanup_arena()

func _t4_s05() -> void:
	var ctx := await h.load_arena()
	var hero: Node3D = ctx["hero"]
	var anim := hero.get_node("AnimationPlayer") as AnimationPlayer
	var gear := [
		"res://data/items/sword_obsidian.tres",
		"res://data/items/shield_wooden.tres",
		"res://data/items/helmet_skull.tres",
		"res://data/items/armor_steel.tres",
		"res://data/items/gloves_steel.tres",
		"res://data/items/boots_steel.tres",
	]
	for p in gear:
		hero.Equipment.Equip(ResourceLoader.load(p))
	await h.wait_frames(3, 1)
	for slot_idx in range(6):
		h.assert_ge(hero.Visuals.GetSpawnedVisuals(slot_idx).size(), 1, "Equipped slot %d visual present" % slot_idx)
	for clip in ["Idle_Shield", "Jog_Fwd", "Sword_Regular_A"]:
		anim.play(clip)
		anim.advance(0.15)
		await h.wait_frames(2, 1)
		h.assert_true(anim.is_playing(), "Animation actively playing: " + clip)
	await h.cleanup_arena()

func _t4_s06() -> void:
	var ctx := await h.load_arena()
	var hero: Node = ctx["hero"]
	var inv_ui: Node = ctx["inv_ui"]
	var rusty := ResourceLoader.load("res://data/items/sword_rusty.tres")
	var obsidian := ResourceLoader.load("res://data/items/sword_obsidian.tres")
	hero.Inventory.SetItem(0, rusty)
	hero.Inventory.SetItem(39, obsidian)
	hero.ResourceComp.TryConsume(50.0)
	inv_ui.SetOpen(true)
	await h.wait_frames(3, 1)
	var grid := inv_ui.get_node("%InventoryGrid")
	# Equip rusty -> swap with obsidian -> unequip obsidian
	await h.send_control_right_click(grid.get_child(0))
	h.assert_eq(hero.Equipment.GetEquipped(0), rusty, "Rusty sword equipped")
	await h.send_control_right_click(grid.get_child(39))
	h.assert_eq(hero.Equipment.GetEquipped(0), obsidian, "Obsidian sword swapped in")
	h.assert_eq(hero.Inventory.GetItem(39), rusty, "Rusty sword swapped back to bag slot 39")
	await h.send_control_right_click(inv_ui.get_node("%SlotMainHand"))
	h.assert_null(hero.Equipment.GetEquipped(0), "MainHand unequipped via paperdoll right-click")
	await h.wait_seconds(0.5)
	h.assert_gt(hero.ResourceComp.CurrentResource, 54.0, "MP regenerated while Inventory open")
	await h.cleanup_arena()

func _t4_s07() -> void:
	var ctx := await h.load_arena()
	var hero: Node3D = ctx["hero"]
	var cam3d: Camera3D = ctx["cam3d"]
	hero.MoveTo(Vector3(5.0, 0.0, 0.0))
	await h.wait_frames(2, 4)
	await h.tap_key(KEY_ESCAPE)
	await h.wait_frames(2, 1)
	var pos_paused := hero.global_position
	await h.click_world_point(cam3d, Vector3(-6.0, 0.0, 4.0), MOUSE_BUTTON_LEFT)
	await h.tap_key(KEY_Q)
	await h.wait_seconds(0.35)
	h.assert_lt(hero.global_position.distance_to(pos_paused), 0.15, "Pause blocks new movement orders")
	h.assert_approx(hero.CooldownQ, 0.0, 0.01, "Pause blocks skill Q casts")
	await h.tap_key(KEY_ESCAPE)
	await h.wait_frames(2, 1)
	await h.cleanup_arena()

func _t4_s08() -> void:
	var ctx := await h.load_arena(Vector2i(1600, 900))
	var hero: Node3D = ctx["hero"]
	var cam_rig: Node3D = ctx["cam_rig"]
	var anim := hero.get_node("AnimationPlayer") as AnimationPlayer

	# Zoom in for hero visual inspection
	cam_rig.Distance = 5.5
	await h.wait_frames(4, 2)
	await h.save_screenshot("s08_unarmed_idle")

	for p in [
		"res://data/items/sword_obsidian.tres",
		"res://data/items/shield_wooden.tres",
		"res://data/items/helmet_skull.tres",
		"res://data/items/armor_steel.tres",
		"res://data/items/gloves_steel.tres",
		"res://data/items/boots_steel.tres",
	]:
		hero.Equipment.Equip(ResourceLoader.load(p))

	for pair in [
		["Idle_Shield", "s08_geared_idle"],
		["Jog_Fwd", "s08_geared_jog"],
		["Sword_Regular_A", "s08_geared_attack"],
		["Sword_Regular_C", "s08_geared_cleave"],
		["Roll", "s08_geared_roll"],
	]:
		var clip: String = pair[0]
		var shot: String = pair[1]
		h.assert_true(anim.has_animation(clip), "Pose clip must exist: " + clip)
		if anim.has_animation(clip):
			anim.play(clip)
			anim.advance(0.18)
			await h.wait_frames(3, 1)
			await h.save_screenshot(shot)
	await h.cleanup_arena()

func _t4_s09() -> void:
	var sword := ResourceLoader.load("res://data/items/sword_obsidian.tres")
	var armor := ResourceLoader.load("res://data/items/armor_steel.tres")
	for res in [Vector2i(1280, 720), Vector2i(1600, 900), Vector2i(1920, 1080)]:
		var tag := "%dx%d" % [res.x, res.y]
		var ctx := await h.load_arena(res)
		var hero: Node3D = ctx["hero"]
		var inv_ui: Node = ctx["inv_ui"]
		var hud: Node = ctx["hud"]
		var dummy: Node3D = ctx["dummies"][0]
		hero.Equipment.Equip(armor)
		hero.Inventory.SetItem(0, sword)
		hero.Inventory.SetItem(39, sword)
		hero.AttackTarget(dummy, true)
		await h.wait_frames(3, 2)
		h.assert_true(h.control_within_viewport(hud.get_node("Control/Panel"), Vector2(res)), "HUD Panel fits " + tag)
		await h.save_screenshot("s09_hud_" + tag)

		inv_ui.SetOpen(true)
		await h.wait_frames(3, 1)
		var win_panel := inv_ui.get_node("%WindowPanel") as Control
		h.assert_true(h.control_within_viewport(win_panel, Vector2(res)), "Inventory WindowPanel fits " + tag)
		var slot39 := inv_ui.get_node("%InventoryGrid").get_child(39) as Control
		h.hover_control(slot39)
		await h.wait_frames(3, 1)
		var tooltip := inv_ui.get_node("%ItemTooltipUI") as Control
		h.assert_true(tooltip.visible and h.control_within_viewport(tooltip, Vector2(res)), "Tooltip clamps inside " + tag)
		await h.save_screenshot("s09_inventory_tooltip_" + tag)
		await h.cleanup_arena()

func _t4_s10() -> void:
	var ctx := await h.load_arena()
	var hero: Node3D = ctx["hero"]
	var dummy: Node3D = ctx["dummies"][0]
	for p in [
		"res://data/items/sword_rusty.tres",
		"res://data/items/shield_wooden.tres",
		"res://data/items/helmet_knight.tres",
		"res://data/items/armor_steel.tres",
		"res://data/items/gloves_steel.tres",
		"res://data/items/boots_steel.tres",
	]:
		hero.Equipment.Equip(ResourceLoader.load(p))

	hero.MoveTo(Vector3(5.0, 0.0, -3.0))
	for frame_idx in range(180):
		if frame_idx == 60:
			hero.CastSkillQAt(dummy.global_position)
		elif frame_idx == 110:
			hero.CastSkillWAt(Vector3(-3.0, 0.0, 2.0))
		await h.tree.physics_frame
	h.assert_false(is_nan(hero.global_position.x), "Hero position remains valid after 180-frame soak")
	await h.cleanup_arena()

func _t4_s11() -> void:
	var t0 := Time.get_ticks_usec()
	var ctx := await h.load_arena()
	var load_ms := (Time.get_ticks_usec() - t0) / 1000.0
	var scene: Node = ctx["scene"]
	var hero: Node3D = ctx["hero"]
	var dummy: Node3D = ctx["dummies"][0]

	h.assert_null(scene.get_node_or_null("PrewarmBatch"), "PrewarmBatch must self-free within 3 frames after TestArena load")
	h.assert_lt(load_ms, 5000.0, "Arena load + prewarm must finish promptly (got %.1f ms)" % load_ms)

	hero.CastSkillQAt(dummy.global_position)
	await h.wait_frames(3, 2)
	hero.CastSkillWAt(hero.global_position + Vector3(2.0, 0.0, 0.0))
	await h.wait_frames(3, 2)
	dummy.TakeDamage(25.0)
	await h.wait_frames(3, 2)
	for p in [
		"res://data/items/armor_steel.tres",
		"res://data/items/gloves_steel.tres",
		"res://data/items/boots_steel.tres",
		"res://data/items/helmet_knight.tres",
		"res://data/items/sword_obsidian.tres",
		"res://data/items/shield_wooden.tres",
	]:
		hero.Equipment.Equip(ResourceLoader.load(p))
	await h.wait_frames(10, 5)
	h.assert_true(hero.Visuals.GetSpawnedVisuals(3).size() >= 1, "Full gear equipped cleanly in perf smoke")
	await h.cleanup_arena()

