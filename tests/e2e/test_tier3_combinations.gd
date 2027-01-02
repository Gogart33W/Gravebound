extends RefCounted

const E2EHarness = preload("res://tests/e2e/e2e_harness.gd")

var h: E2EHarness

func _init(harness: E2EHarness) -> void:
	h = harness

func run_all(feature_filter: String = "") -> void:
	var tests := [
		["GATE", "T3_WAKE_GATE_01", "quest_wake turn-in auto-opens OakhavenSouthPosternGate & Hero walks south to Catacombs road", _t3_wake_gate_01],
		["SAVE", "T3_SAVE_MID_01", "Mid-overworld save/load (in-scene + reload) snaps IsoCameraRig & refreshes RegionTrigger", _t3_save_mid_01],
		["GC", "T3_GC_TRANSITION_01", "Repeated zone transitions + EndingScreen.ContinueExploring() under object churn produce 0 GCHandle errors", _t3_gc_transition_01],
		["UI", "T3_GLYPH_01", "Zero emoji/unsupported glyph leakage across UI panels and 3D world prompts", _t3_glyph_01],
		["REGION", "T3_REGION_GAP_01", "RegionTriggers match canonical ZoneIds without ashgraves bleed into Deadwood/Cragpass", _t3_region_gap_01],
		["FLOW", "T3_COMBAT_HUD_01", "Combat + Equipment + Potion + Stash + Save round-trip keeps HUD, stats, and bags synchronized", _t3_combat_hud_01],
	]

	for entry in tests:
		var fid: String = entry[0]
		if feature_filter != "" and fid != feature_filter:
			continue
		h.begin_test(3, entry[1], fid, entry[2])
		await entry[3].call()
		h.end_test()

func _t3_wake_gate_01() -> void:
	var ctx := await h.load_scene(E2EHarness.OVERWORLD_PATH, true)
	var scene: Node = ctx["scene"]
	var hero: CharacterBody3D = ctx["hero"]
	var qm := h.qm()
	var postern := scene.get_node_or_null("OakhavenSouthPosternGate")
	h.assert_not_null(postern, "OakhavenSouthPosternGate must exist")
	h.assert_false(postern.IsOpened, "Postern gate starts locked before quest_wake turn-in")

	for _i in range(5):
		qm.OnEnemyKilled("skeleton_warrior", false)
	h.eb().EmitZoneEntered("hub_oakhaven")
	await h.wait_frames(1, 0)
	h.assert_true(qm.CompleteQuest("quest_wake", hero), "quest_wake turns in cleanly")
	await h.wait_frames(4, 3)

	h.assert_true(postern.IsOpened, "OakhavenSouthPosternGate must auto-open immediately upon quest_wake completion")
	h.assert_true(h.gm().IsGateOpened("oakhaven_south_postern"), "Gate marked opened in GameManager")
	var col := postern.get_node_or_null("GateBarrier/BarrierCollision") as CollisionShape3D
	h.assert_true(col.disabled, "Postern BarrierCollision must disable once opened")

	# Physically walk Hero straight through the open postern gate (Z=22 -> Z=32)
	var walk := await h.probe_body_walk(hero, Vector3(176.0, 1.1, 21.0), Vector3(176.0, 1.1, 33.0), 5.0, 120)
	h.assert_true(walk["reached"], "Hero must walk unobstructed through auto-opened OakhavenSouthPosternGate")
	await h.cleanup_scene()

func _t3_save_mid_01() -> void:
	h.clear_saves_dir()
	var ctx := await h.load_scene(E2EHarness.OVERWORLD_PATH, true)
	var hero: CharacterBody3D = ctx["hero"]
	var cam_rig: Node3D = ctx["cam_rig"]
	var ss := h.ss()

	# Place Hero in Deadwood West-Bank Obelisk Plaza clear of obelisk_deadwood (82.0, 0.65, 34.0)
	var saved_pos := Vector3(82.0, 0.65, 36.5)
	hero.global_position = saved_pos
	hero.reset_physics_interpolation()
	await h.wait_frames(3, 3)
	h.assert_eq(str(h.gm().CurrentZoneId), "deadwood_forest", "Hero at Deadwood plaza resolves Region_DeadwoodRoad ('deadwood_forest')")

	var slot_id: String = ss.CreateNewSlotId("MidOverworld", false)
	h.assert_true(ss.SaveGame(slot_id), "Save mid-overworld succeeds")

	# Move Hero away to Ashgraves Cemetery (non-hub region), verify region changes, then load with changeScene=false
	hero.global_position = Vector3(-190.0, 0.4, 160.0)
	hero.MoveTo(Vector3(-180.0, 0.4, 160.0))
	await h.wait_frames(3, 3)
	h.assert_eq(str(h.gm().CurrentZoneId), "ashgraves", "Moving away updates RegionTrigger to ashgraves")
	h.assert_true(ss.LoadSlot(slot_id, false), "In-scene LoadSlot(changeScene=false) succeeds")
	await h.wait_frames(3, 2)

	h.assert_lt(hero.global_position.distance_to(saved_pos), 0.1, "In-scene load restores exact Hero position")
	h.assert_false(hero.IsNavigating, "In-scene load cancels prior navigation")
	h.assert_lt(Vector2(cam_rig.global_position.x - saved_pos.x, cam_rig.global_position.z - saved_pos.z).length(), 0.25, "IsoCameraRig snaps to loaded position with zero lag")
	h.assert_eq(str(h.gm().CurrentZoneId), "deadwood_forest", "RegionTrigger refreshes CurrentZoneId back to deadwood_forest")

	# Full scene reload via LoadSlot(changeScene=true)
	h.assert_true(ss.LoadSlot(slot_id, true), "Full reload LoadSlot(changeScene=true) succeeds")
	await h.wait_frames(5, 3)
	var reloaded_hero := h.tree.get_first_node_in_group("Hero") as Node3D
	var reloaded_cam := h.tree.current_scene.get_node_or_null("IsoCameraRig") as Node3D
	h.assert_lt(reloaded_hero.global_position.distance_to(saved_pos), 0.15, "Full scene reload restores exact Hero position")
	h.assert_lt(Vector2(reloaded_cam.global_position.x - saved_pos.x, reloaded_cam.global_position.z - saved_pos.z).length(), 0.25, "Full scene reload snaps IsoCameraRig")
	h.assert_eq(str(h.gm().CurrentZoneId), "deadwood_forest", "Full scene reload resolves RegionTrigger to deadwood_forest")
	ss.DeleteSlot(slot_id)
	await h.cleanup_scene()

func _t3_gc_transition_01() -> void:
	h.clear_saves_dir()
	var ss := h.ss()
	var gm := h.gm()
	var slot_id: String = ss.CreateNewSlotId("GCStress", true)

	# Repeated transitions + transient C# object churn + EndingScreen.ContinueExploring()
	var sequence := [
		E2EHarness.OVERWORLD_PATH,
		E2EHarness.CATACOMBS_PATH,
		E2EHarness.OVERWORLD_PATH,
		E2EHarness.NECROPOLIS_PATH,
		E2EHarness.ENDING_PATH,
	]
	var item_script := load("res://scripts/items/ItemData.cs")
	for sp in sequence:
		var ctx := await h.load_scene(sp, false)
		h.assert_not_null(ctx.get("scene"), "Transition scene loaded: " + sp)
		# Churn transient C# Resource instances to pressure Mono GCHandle table
		var trash: Array = []
		for _i in range(40):
			var d = item_script.new()
			d.Id = "gc_tmp"
			trash.append(d)
		trash.clear()
		await h.wait_frames(3, 2)
		if sp == E2EHarness.ENDING_PATH:
			ctx["scene"].ContinueExploring()
			await h.wait_frames(5, 3)
			h.assert_eq(h.tree.current_scene.scene_file_path, E2EHarness.OVERWORLD_PATH, "ContinueExploring() transitions cleanly to Overworld")

	ss.DeleteSlot(slot_id)
	await h.cleanup_scene()
	# E2EHarness logger automatically fails if any GCHandle / SwapGCHandleForType / ObjectDisposedException error occurred

func _t3_glyph_01() -> void:
	var violations: Array[String] = []

	# Inspect all UI scenes + World scenes for forbidden emoji/glyphs in Labels, Buttons, Label3Ds
	for sp in [
		E2EHarness.MAIN_MENU_PATH,
		"res://scenes/ui/CutscenePlayer.tscn",
		"res://scenes/world/PrologueTower.tscn",
		E2EHarness.ENDING_PATH,
		E2EHarness.OVERWORLD_PATH,
		E2EHarness.CATACOMBS_PATH,
		E2EHarness.NECROPOLIS_PATH,
	]:
		var ctx := await h.load_scene(sp, true)
		var scene: Node = ctx["scene"]
		if sp == E2EHarness.OVERWORLD_PATH:
			# Open shared modal UIs briefly so their dynamic labels are inspected too
			for ui_name in ["QuestJournalUI", "WorldMapUI", "NpcDialogUI", "StashUI", "ObeliskUI"]:
				var ui := h.tree.root.find_child(ui_name, true, false)
				if ui != null:
					if ui_name == "NpcDialogUI":
						var brann := scene.get_node_or_null("BlacksmithBrann")
						if brann != null:
							brann.Interact(ctx["hero"])
					elif ui_name == "StashUI":
						ui.Open(ctx["hero"])
					elif ui_name == "ObeliskUI":
						ui.Open("obelisk_oakhaven")
					elif ui_name == "QuestJournalUI":
						ui.Open(false)
						await h.wait_frames(1, 0)
						for lbl in h.collect_all_labels_recursive(ui):
							var t := str(lbl.text)
							var g := h.find_forbidden_glyphs(t)
							if not g.is_empty():
								violations.append("%s(Quests)/%s: %s ('%s')" % [ui_name, lbl.name, ", ".join(g), t.left(48)])
						ui.Open(true)
					else:
						ui.Open()
					await h.wait_frames(1, 0)
					for lbl in h.collect_all_labels_recursive(ui):
						var t := str(lbl.text)
						var g := h.find_forbidden_glyphs(t)
						if not g.is_empty():
							violations.append("%s/%s: %s ('%s')" % [ui_name, lbl.name, ", ".join(g), t.left(48)])
					ui.Close()

		for node in h.collect_all_labels_recursive(scene):
			var txt := str(node.text)
			var glyphs := h.find_forbidden_glyphs(txt)
			if not glyphs.is_empty():
				violations.append("%s/%s: %s ('%s')" % [sp.get_file(), node.name, ", ".join(glyphs), txt.left(48)])

	h.assert_eq(violations.size(), 0, "Zero forbidden emojis/glyphs allowed in UI & world prompts (found %d, e.g. %s)" % [
		violations.size(),
		violations[0] if not violations.is_empty() else ""
	])
	await h.cleanup_scene()

func _t3_region_gap_01() -> void:
	var ctx := await h.load_scene(E2EHarness.OVERWORLD_PATH, true)
	var scene: Node = ctx["scene"]
	var hero: CharacterBody3D = ctx["hero"]
	var rt_script := load("res://scripts/world/RegionTrigger.cs")

	var expected_regions := [
		["Awakening Cairn", Vector3(-340.0, 0.3, 170.0), "ashgraves"],
		["Ashgraves Cemetery", Vector3(-190.0, 0.4, 160.0), "ashgraves"],
		["Highland Barrow Entrance", Vector3(-145.8, 12.0, -234.0), "valgard_highlands"],
		["Deadwood Ambush", Vector3(-26.0, 0.5, 70.0), "deadwood_forest"],
		["Deadwood Obelisk Plaza", Vector3(82.0, 0.65, 34.0), "deadwood_forest"],
		["Cragpass Approach Spur", Vector3(14.0, 1.2, -70.0), "deadwood_forest"],
		["Oakhaven Courtyard", Vector3(185.0, 1.1, -4.0), "hub_oakhaven"],
		["Catacombs Entrance", Vector3(72.0, 2.3, 174.0), "catacombs_foothills"],
		["Obsidian Ridge Entrance", Vector3(344.0, 6.8, -158.0), "necropolis_ridge"],
	]

	for pt in expected_regions:
		hero.global_position = pt[1]
		var best = rt_script.FindBestTriggerForHero(scene, hero)
		h.assert_not_null(best, "RegionTrigger must cover " + pt[0])
		if best != null:
			h.assert_eq(str(best.ZoneId), pt[2], "%s must resolve canonical ZoneId '%s'" % [pt[0], pt[2]])
	await h.cleanup_scene()

func _t3_combat_hud_01() -> void:
	h.clear_saves_dir()
	var ctx := await h.load_scene(E2EHarness.OVERWORLD_PATH, true)
	var hero: Node = ctx["hero"]
	var hud: Node = ctx["hud"]
	var gm := h.gm()
	var ss := h.ss()

	var armor = gm.ResolveItemById("armor_steel")
	var pot = gm.ResolveItemById("potion_health")
	hero.Inventory.SetItem(0, armor)
	hero.Inventory.SetItem(1, pot)
	hero.Equipment.Equip(armor)
	hero.TakeDamage(50.0)
	await h.wait_frames(2, 1)

	var hp_damaged: float = hero.HealthComp.CurrentHealth
	hero.TryConsumeConsumable(1, pot)
	await h.wait_frames(2, 1)
	h.assert_gt(hero.HealthComp.CurrentHealth, hp_damaged + 30.0, "Potion heals Hero after combat damage")

	var armor_lbl := hud.get_node("%ArmorLabel") as Label
	h.assert_contains(armor_lbl.text, str(int(round(hero.TotalArmor))), "HUD ArmorLabel reflects equipped steel armor")

	hero.Inventory.SetItem(2, gm.ResolveItemById("sword_obsidian"))
	gm.DepositFromHero(hero, 2)
	var slot_id: String = ss.CreateNewSlotId("SyncCheck", false)
	h.assert_true(ss.SaveGame(slot_id), "Save succeeds")
	gm.ResetNewGame()
	h.assert_true(ss.LoadSlot(slot_id, true), "Reload succeeds")
	await h.wait_frames(5, 3)

	var r_hero := h.tree.get_first_node_in_group("Hero")
	h.assert_not_null(r_hero.Equipment.GetEquipped(3), "Equipped armor persists across full reload")
	h.assert_not_null(gm.GetStashItem(0), "Deposited stash item persists across full reload")
	ss.DeleteSlot(slot_id)
	await h.cleanup_scene()
