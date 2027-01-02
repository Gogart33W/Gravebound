extends RefCounted

const E2EHarness = preload("res://tests/e2e/e2e_harness.gd")

var h: E2EHarness

func _init(harness: E2EHarness) -> void:
	h = harness

func run_all(feature_filter: String = "") -> void:
	var scenarios := [
		["CAMPAIGN", "T4_CAMPAIGN_01", "Full Package A progression loop (Awakening -> Oakhaven -> Catacombs/Horn -> Necropolis/Mor-Gul -> Ending -> Hub)", _t4_campaign_01],
		["ACT2", "T4_ACT2_CRAGPASS_01", "Act2_Cragpass.tscn readiness (whispering_woods, obelisk_cragpass, lore_5, BossEdrik)", _t4_act2_cragpass_01],
		["ACT3", "T4_ACT3_ROTMIRE_01", "Act3_Rotmire.tscn readiness (rotmire, obelisk_rotmire, lore_6, spores, BossMotherOfRot)", _t4_act3_rotmire_01],
		["PERF", "T4_PERF_FPS_01", "1920x1080 GPU FPS (>= 60 FPS) & draw-call (<= 1100) / primitive (<= 1.8M) budget gate", _t4_perf_fps_01],
	]

	for entry in scenarios:
		var fid: String = entry[0]
		if feature_filter != "" and fid != feature_filter:
			continue
		h.begin_test(4, entry[1], fid, entry[2])
		await entry[3].call()
		h.end_test()

func _t4_campaign_01() -> void:
	h.clear_saves_dir()
	var gm := h.gm()
	var qm := h.qm()
	var ss := h.ss()
	var eb := h.eb()

	# 1. Start from MainMenu -> New Game -> ValgardOverworld
	var menu_ctx := await h.load_scene(E2EHarness.MAIN_MENU_PATH, true)
	menu_ctx["scene"].StartNewGameWithSlotName("CampaignE2E")
	await h.wait_frames(5, 3)
	h.assert_eq(h.tree.current_scene.scene_file_path, E2EHarness.OVERWORLD_PATH, "MainMenu starts ValgardOverworld.tscn")

	var scene := h.tree.current_scene
	var hero := h.tree.get_first_node_in_group("Hero") as CharacterBody3D
	h.assert_true(qm.IsQuestAccepted("quest_wake"), "quest_wake accepted at Awakening")

	# 2. Complete quest_wake -> auto-opens OakhavenSouthPosternGate -> approach CatacombsEntrance
	for _i in range(5):
		qm.OnEnemyKilled("skeleton_warrior", false)
	eb.EmitZoneEntered("hub_oakhaven")
	await h.wait_frames(2, 1)
	h.assert_true(qm.CompleteQuest("quest_wake", hero), "Turn in quest_wake to Olgerd")
	await h.wait_frames(3, 2)

	var postern := scene.get_node_or_null("OakhavenSouthPosternGate")
	h.assert_true(postern != null and postern.IsOpened, "OakhavenSouthPosternGate unlocked by quest_wake")
	var cat_ent := scene.get_node_or_null("CatacombsEntrance")
	h.assert_not_null(cat_ent, "CatacombsEntrance exists")
	cat_ent.TriggerTransition(hero)
	await h.wait_frames(5, 3)
	h.assert_eq(h.tree.current_scene.scene_file_path, E2EHarness.CATACOMBS_PATH, "CatacombsEntrance transitions to LostCatacombs.tscn")

	# 3. Defeat BossHorn -> Chalice Shard #1 -> return to Overworld -> ObsidianPassGate unlocks
	var cat_scene := h.tree.current_scene
	var horn := cat_scene.get_node_or_null("BossHorn")
	h.assert_not_null(horn, "BossHorn present in LostCatacombs")
	horn.TakeDamage(99999.0)
	await h.wait_frames(4, 2)
	h.assert_true(gm.IsBossDefeated("horn"), "BossHorn defeated")
	h.assert_ge(int(gm.OwnedChaliceShards), 1, "Chalice Shard #1 acquired")

	gm.TransitionToZone(E2EHarness.OVERWORLD_PATH, "SpawnFromCatacombs", null)
	await h.wait_frames(5, 3)
	scene = h.tree.current_scene
	hero = h.tree.get_first_node_in_group("Hero") as CharacterBody3D

	var obs_pass := scene.get_node_or_null("ObsidianPassGate")
	h.assert_true(obs_pass != null and obs_pass.IsUnlockRequirementMet(), "ObsidianPassGate unlock met after BossHorn + Shard #1")
	obs_pass.Interact(hero)
	await h.wait_frames(2, 1)
	h.assert_true(obs_pass.IsOpened, "ObsidianPassGate opens cleanly")

	# 4. Enter ObsidianNecropolis -> open inner EmberGate -> defeat BossMorGul -> EndingScreen -> ContinueExploring
	var nec_ent := scene.get_node_or_null("NecropolisEntrance")
	h.assert_true(nec_ent != null and nec_ent.IsUnlocked(), "NecropolisEntrance unlocked")
	nec_ent.TriggerTransition(hero)
	await h.wait_frames(5, 3)
	h.assert_eq(h.tree.current_scene.scene_file_path, E2EHarness.NECROPOLIS_PATH, "Transitions to ObsidianNecropolis.tscn")

	var nec_scene := h.tree.current_scene
	hero = h.tree.get_first_node_in_group("Hero") as CharacterBody3D
	var ember_gate := nec_scene.get_node_or_null("EmberGate")
	h.assert_not_null(ember_gate, "EmberGate exists in ObsidianNecropolis")
	ember_gate.Interact(hero)
	await h.wait_frames(2, 1)
	h.assert_true(ember_gate.IsOpened, "Inner EmberGate opens with Chalice Shard")

	var morgul := nec_scene.get_node_or_null("BossMorGul")
	h.assert_not_null(morgul, "BossMorGul exists in ObsidianNecropolis")
	morgul.TakeDamage(99999.0)
	await h.wait_seconds(2.8)
	await h.wait_frames(4, 2)
	h.assert_eq(h.tree.current_scene.scene_file_path, E2EHarness.ENDING_PATH, "Campaign finale reaches EndingScreen.tscn")

	h.tree.current_scene.ContinueExploring()
	await h.wait_frames(5, 3)
	h.assert_eq(h.tree.current_scene.scene_file_path, E2EHarness.OVERWORLD_PATH, "ContinueExploring returns to Oakhaven Hub cleanly")

	for slot in ss.ListSaveSlotsAsDicts():
		ss.DeleteSlot(str(slot["SlotId"]))
	await h.cleanup_scene()

func _t4_act2_cragpass_01() -> void:
	if not ResourceLoader.exists(E2EHarness.CRAGPASS_PATH):
		h.mark_pending("Awaiting Act II Cragpass scene creation (res://scenes/world/Act2_Cragpass.tscn)")
		return
	var ctx := await h.load_scene(E2EHarness.CRAGPASS_PATH, true)
	var scene: Node = ctx["scene"]
	h.assert_not_null(scene, "Act2_Cragpass.tscn must instantiate")
	h.assert_eq(str(h.gm().CurrentZoneId), "whispering_woods", "Act2_Cragpass RegionId must be whispering_woods")
	h.assert_not_null(scene.get_node_or_null("obelisk_cragpass"), "obelisk_cragpass must exist")
	h.assert_not_null(scene.get_node_or_null("LorePedestal_5"), "LorePedestal_5 must exist in Act2_Cragpass")
	h.assert_not_null(scene.get_node_or_null("BossEdrik"), "BossEdrik must exist in Act2_Cragpass")
	var nav := ctx["nav_region"] as NavigationRegion3D
	h.assert_true(nav != null and nav.navigation_mesh != null and nav.navigation_mesh.get_polygon_count() > 0, "Act2_Cragpass must have baked NavigationMesh")
	await h.cleanup_scene()

func _t4_act3_rotmire_01() -> void:
	if not ResourceLoader.exists(E2EHarness.ROTMIRE_PATH):
		h.mark_pending("Awaiting Act III Rotmire scene creation (res://scenes/world/Act3_Rotmire.tscn)")
		return
	var ctx := await h.load_scene(E2EHarness.ROTMIRE_PATH, true)
	var scene: Node = ctx["scene"]
	h.assert_not_null(scene, "Act3_Rotmire.tscn must instantiate")
	h.assert_eq(str(h.gm().CurrentZoneId), "rotmire", "Act3_Rotmire RegionId must be rotmire")
	h.assert_not_null(scene.get_node_or_null("obelisk_rotmire"), "obelisk_rotmire must exist")
	h.assert_not_null(scene.get_node_or_null("LorePedestal_6"), "LorePedestal_6 must exist in Act3_Rotmire")
	h.assert_not_null(scene.get_node_or_null("BossMotherOfRot"), "BossMotherOfRot must exist in Act3_Rotmire")
	var nav := ctx["nav_region"] as NavigationRegion3D
	h.assert_true(nav != null and nav.navigation_mesh != null and nav.navigation_mesh.get_polygon_count() > 0, "Act3_Rotmire must have baked NavigationMesh")
	await h.cleanup_scene()

func _t4_perf_fps_01() -> void:
	if DisplayServer.get_name() == "headless":
		if h.require_gpu:
			h.fail("--require-gpu specified but running in headless mode")
		else:
			h.mark_pending("Requires windowed GPU run (--windowed --position 20,20 --audio-driver Dummy -- --tier=4 --require-gpu)")
		return

	# Ensure windowed mode (NEVER fullscreen) at 1920x1080, and disable VSync to measure true uncapped GPU FPS
	DisplayServer.window_set_mode(DisplayServer.WINDOW_MODE_WINDOWED)
	DisplayServer.window_set_vsync_mode(DisplayServer.VSYNC_DISABLED)
	DisplayServer.window_set_size(Vector2i(1920, 1080))
	DisplayServer.window_set_position(Vector2i(20, 20))

	var ctx := await h.load_scene(E2EHarness.OVERWORLD_PATH, true, Vector2i(1920, 1080))
	var hero: Node3D = ctx["hero"]
	var cam_rig: Node3D = ctx["cam_rig"]

	var checkpoints := [
		["AwakeningCairn", Vector3(-340.0, 0.3, 170.0)],
		["DeadwoodBridge", Vector3(82.0, 0.65, 36.5)],
		["OakhavenPlaza", Vector3(185.0, 1.1, -4.0)],
		["HighlandGorgeBridge", Vector3(54.0, 1.2, -46.0)],
		["HighlandBarrow", Vector3(-145.8, 12.0, -234.0)],
	]

	for cp in checkpoints:
		hero.global_position = cp[1]
		hero.reset_physics_interpolation()
		if cam_rig != null:
			cam_rig.SnapToTarget()
		await h.wait_frames(15, 5) # Settle prewarm & shader pipeline

		var t0 := Time.get_ticks_usec()
		var sample_frames := 45
		for _i in range(sample_frames):
			await h.tree.process_frame
		var elapsed_sec := float(Time.get_ticks_usec() - t0) / 1_000_000.0
		var avg_fps := float(sample_frames) / maxf(0.001, elapsed_sec)

		var draw_calls := RenderingServer.get_rendering_info(RenderingServer.RENDERING_INFO_TOTAL_DRAW_CALLS_IN_FRAME)
		var primitives := RenderingServer.get_rendering_info(RenderingServer.RENDERING_INFO_TOTAL_PRIMITIVES_IN_FRAME)
		print("       [PERF] %s @ 1920x1080: %.1f FPS | draw_calls=%d | primitives=%d" % [cp[0], avg_fps, draw_calls, primitives])

		h.assert_ge(avg_fps, 60.0, "%s FPS must be >= 60.0 at 1920x1080 (got %.1f)" % [cp[0], avg_fps])
		h.assert_le(float(draw_calls), 1100.0, "%s draw calls <= 1100 (got %d)" % [cp[0], draw_calls])
		h.assert_le(float(primitives), 1800000.0, "%s primitives <= 1.8M (got %d)" % [cp[0], primitives])

	await h.cleanup_scene()
