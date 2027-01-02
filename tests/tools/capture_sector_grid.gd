extends SceneTree

# Top-Down Sector Grid Capture Tool (and optional gameplay-camera eye-level capture via --eye)
# Usage:
#   godot --windowed --position 20,20 --resolution 1920x1080 --audio-driver Dummy --path . \
#     --script tests/tools/capture_sector_grid.gd -- --scene=overworld --out=/tmp/gravebound_audit

const SCENES := {
	"overworld": "res://scenes/world/ValgardOverworld.tscn",
	"catacombs": "res://scenes/world/LostCatacombs.tscn",
	"necropolis": "res://scenes/world/ObsidianNecropolis.tscn",
	"act2": "res://scenes/world/Act2_Cragpass.tscn",
	"act3": "res://scenes/world/Act3_Rotmire.tscn",
}

const SECTORS := {
	"overworld": [
		{"id": "ov_01_awakening", "cx": -340.0, "cz": 170.0, "size": 45.0},
		{"id": "ov_02_crossroads", "cx": -268.0, "cz": 134.0, "size": 55.0},
		{"id": "ov_03_cemetery", "cx": -190.0, "cz": 160.0, "size": 55.0},
		{"id": "ov_04_nw_crypts", "cx": -248.0, "cz": 56.0, "size": 50.0},
		{"id": "ov_05_abbey_creek", "cx": -134.0, "cz": 98.0, "size": 70.0},
		{"id": "ov_06_deadwood_ambush", "cx": -26.0, "cz": 70.0, "size": 55.0},
		{"id": "ov_07_stalker_glade", "cx": -56.0, "cz": -4.0, "size": 55.0},
		{"id": "ov_08a_watchtower", "cx": 36.0, "cz": 22.0, "size": 55.0},
		{"id": "ov_08b_cragpass_gate", "cx": 14.0, "cz": -78.0, "size": 55.0},
		{"id": "ov_09_main_bridge", "cx": 102.0, "cz": 34.0, "size": 65.0},
		{"id": "ov_10_oakhaven", "cx": 185.0, "cz": -6.0, "size": 110.0},
		{"id": "ov_11a_foothills_crossing", "cx": 122.0, "cz": 88.0, "size": 65.0},
		{"id": "ov_11b_foothills_catacombs", "cx": 64.0, "cz": 156.0, "size": 75.0},
		{"id": "ov_12_se_rotmire", "cx": 228.0, "cz": 62.0, "size": 55.0},
		{"id": "ov_13a_obsidian_vanguard", "cx": 248.0, "cz": -60.0, "size": 75.0},
		{"id": "ov_13b_obsidian_summit", "cx": 318.0, "cz": -130.0, "size": 85.0},
		{"id": "ov_14_highland_tarn", "cx": -120.0, "cz": -210.0, "size": 80.0},
		{"id": "ov_15_timber_ford", "cx": -138.0, "cz": -118.0, "size": 55.0},
		{"id": "ov_16_highland_gorge_bridge", "cx": 54.0, "cz": -46.0, "size": 65.0},
	],
	"catacombs": [
		{"id": "cat_00_overview", "cx": 0.0, "cz": -28.0, "size": 180.0},
		{"id": "cat_01_vestibule", "cx": 0.0, "cz": 18.0, "size": 50.0},
		{"id": "cat_02_west_wing", "cx": -42.0, "cz": -12.0, "size": 65.0},
		{"id": "cat_03_east_wing", "cx": 42.0, "cz": -12.0, "size": 65.0},
		{"id": "cat_04_boss_horn", "cx": 0.0, "cz": -54.0, "size": 60.0},
	],
	"necropolis": [
		{"id": "nec_00_overview", "cx": 0.0, "cz": -28.0, "size": 180.0},
		{"id": "nec_01_courtyard", "cx": 0.0, "cz": 18.0, "size": 55.0},
		{"id": "nec_02_west_wing", "cx": -40.0, "cz": -10.0, "size": 60.0},
		{"id": "nec_03_east_wing", "cx": 40.0, "cz": -10.0, "size": 60.0},
		{"id": "nec_04_ember_bridge", "cx": 0.0, "cz": -32.0, "size": 50.0},
		{"id": "nec_05_morgul", "cx": 0.0, "cz": -76.0, "size": 60.0},
	],
}

func _init() -> void:
	call_deferred("_run")

func _parse_args() -> Dictionary:
	var cfg := {
		"scene": "overworld",
		"out": "/tmp/gravebound_audit",
		"auto_grid": false,
		"eye": false,
		"invalid": false,
		"err": "",
	}
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--scene="):
			cfg["scene"] = a.substr("--scene=".length()).to_lower()
		elif a.begins_with("--out="):
			cfg["out"] = a.substr("--out=".length())
		elif a == "--auto-grid":
			cfg["auto_grid"] = true
		elif a == "--eye":
			cfg["eye"] = true
		else:
			cfg["invalid"] = true
			cfg["err"] = "Unknown argument: " + a
			return cfg
	return cfg

func _hide_hud_and_cam(node: Node) -> void:
	if node is CanvasLayer:
		(node as CanvasLayer).visible = false
	if node.name == "IsoCameraRig" or node.name == "DebugCombatUI":
		node.process_mode = Node.PROCESS_MODE_DISABLED
	for c in node.get_children():
		_hide_hud_and_cam(c)

func _compute_auto_grid(scene: Node) -> Array:
	var min_xz := Vector2(1e9, 1e9)
	var max_xz := Vector2(-1e9, -1e9)
	var found := false
	var q: Array[Node] = [scene]
	while not q.is_empty():
		var cur: Node = q.pop_front()
		if cur is MeshInstance3D:
			var mi := cur as MeshInstance3D
			if mi.mesh != null and cur.name != "RiverWater":
				var aabb := mi.mesh.get_aabb()
				var pos := mi.global_position
				min_xz.x = minf(min_xz.x, pos.x + aabb.position.x)
				min_xz.y = minf(min_xz.y, pos.z + aabb.position.z)
				max_xz.x = maxf(max_xz.x, pos.x + aabb.end.x)
				max_xz.y = maxf(max_xz.y, pos.z + aabb.end.z)
				found = true
		for ch in cur.get_children():
			q.append(ch)
	var out: Array = []
	if not found:
		return out
	var step := 55.0
	var tile := 65.0
	var ix := 0
	var x := min_xz.x + step * 0.5
	while x <= max_xz.x + 5.0:
		var iz := 0
		var z := min_xz.y + step * 0.5
		while z <= max_xz.y + 5.0:
			out.append({"id": "grid_%02d_%02d" % [ix, iz], "cx": x, "cz": z, "size": tile})
			iz += 1
			z += step
		ix += 1
		x += step
	return out

func _run() -> void:
	var cfg := _parse_args()
	if cfg["invalid"]:
		printerr("[capture_sector_grid] ", cfg["err"])
		quit(1)
		return

	if DisplayServer.get_name() == "headless":
		printerr("[capture_sector_grid] Cannot capture viewport images in headless mode. Use --windowed --position 20,20 --resolution 1920x1080 --audio-driver Dummy.")
		quit(1)
		return

	var targets: Array[String] = []
	if cfg["scene"] == "all":
		targets = ["overworld", "catacombs", "necropolis"]
	elif SCENES.has(cfg["scene"]):
		targets = [cfg["scene"]]
	else:
		printerr("[capture_sector_grid] Unknown scene: ", cfg["scene"])
		quit(1)
		return

	var base_out: String = cfg["out"]
	DirAccess.make_dir_recursive_absolute(base_out)

	for sid in targets:
		var spath: String = SCENES[sid]
		if not ResourceLoader.exists(spath):
			print("[capture_sector_grid] Skipping missing scene: ", spath)
			continue
		var ps := load(spath) as PackedScene
		var inst := ps.instantiate()
		root.add_child(inst)
		for _i in range(4):
			await process_frame
		for _j in range(2):
			await physics_frame

		_hide_hud_and_cam(inst)
		var we := inst.find_child("WorldEnvironment", true, false) as WorldEnvironment
		var orig_fog := false
		if we != null and we.environment != null:
			orig_fog = we.environment.fog_enabled
			we.environment.fog_enabled = false

		var cam := Camera3D.new()
		cam.projection = Camera3D.PROJECTION_ORTHOGONAL
		cam.rotation_degrees = Vector3(-90.0, 0.0, 0.0)
		cam.near = 0.5
		cam.far = 250.0
		inst.add_child(cam)
		cam.current = true

		var sectors: Array = []
		if cfg["auto_grid"] or not SECTORS.has(sid):
			sectors = _compute_auto_grid(inst)
		else:
			sectors = SECTORS[sid]

		var tb = null
		if sid == "overworld":
			var tb_script := load("res://scripts/world/TerrainBuilder.cs")
			if tb_script != null:
				tb = tb_script.new()

		var scene_out := base_out.path_join(sid)
		DirAccess.make_dir_recursive_absolute(scene_out)

		for sec in sectors:
			var cx: float = sec["cx"]
			var cz: float = sec["cz"]
			var base_y := 0.0
			if tb != null:
				base_y = tb.GetHeightAt(cx, cz)
			cam.position = Vector3(cx, base_y + 90.0, cz)
			cam.size = sec["size"]
			for _k in range(3):
				await process_frame
			var img := root.get_viewport().get_texture().get_image()
			var fname := scene_out.path_join(sec["id"] + ".png")
			img.save_png(fname)
			print("[capture_sector_grid] Saved ", fname)

		if cfg["eye"] and sid == "overworld":
			if we != null and we.environment != null:
				we.environment.fog_enabled = orig_fog
			cam.projection = Camera3D.PROJECTION_PERSPECTIVE
			cam.fov = 52.0
			var eye_out := base_out.path_join(sid + "_eye")
			DirAccess.make_dir_recursive_absolute(eye_out)
			var hero := inst.find_child("Hero", true, false) as Node3D
			var eye_shots := [
				{"id": "eye_01_awakening", "pos": Vector3(-340.0, 0.0, 170.0)},
				{"id": "eye_02_crossroads", "pos": Vector3(-262.0, 0.0, 134.0)},
				{"id": "eye_03_cemetery_w", "pos": Vector3(-212.0, 0.0, 154.0)},
				{"id": "eye_03b_cemetery_in", "pos": Vector3(-190.0, 0.0, 160.0)},
				{"id": "eye_04_nw_crypts", "pos": Vector3(-248.0, 0.0, 68.0)},
				{"id": "eye_05_abbey", "pos": Vector3(-156.0, 0.0, 96.0)},
				{"id": "eye_06_deadwood_ambush", "pos": Vector3(-26.0, 0.0, 70.0)},
				{"id": "eye_07_stalker_glade", "pos": Vector3(-58.0, 0.0, -4.0)},
				{"id": "eye_08_watchtower", "pos": Vector3(32.0, 0.0, 22.0)},
				{"id": "eye_09_main_bridge", "pos": Vector3(88.0, 0.0, 34.0)},
				{"id": "eye_10_oakhaven_plaza", "pos": Vector3(185.0, 0.0, -4.0)},
				{"id": "eye_11_oakhaven_west", "pos": Vector3(156.0, 0.0, -4.0)},
				{"id": "eye_12_foothills_cat", "pos": Vector3(72.0, 0.0, 168.0)},
				{"id": "eye_13_se_rotmire", "pos": Vector3(230.0, 0.0, 64.0)},
				{"id": "eye_14_obsidian_ridge", "pos": Vector3(252.0, 0.0, -64.0)},
				{"id": "eye_14b_necropolis_ent", "pos": Vector3(340.0, 0.0, -154.0)},
				{"id": "eye_15_highland_tarn", "pos": Vector3(-118.0, 0.0, -182.0)},
				{"id": "eye_16_highland_barrow", "pos": Vector3(-145.8, 0.0, -234.0)},
				{"id": "eye_17_highland_bridge", "pos": Vector3(54.0, 0.0, -46.0)},
				{"id": "eye_18_prologue_gate", "pos": Vector3(-340.0, 0.0, 170.0)},
			]
			for es in eye_shots:
				var p: Vector3 = es["pos"]
				if tb != null:
					p.y = tb.GetHeightAt(p.x, p.z) + 0.1
				if hero != null:
					hero.global_position = p
				# IsoCamera offset matches default 45deg yaw, ~52deg pitch, distance 13m
				var cam_off := Vector3(-6.0, 11.2, 6.0)
				cam.position = p + cam_off
				cam.look_at(p + Vector3(0.0, 1.0, 0.0), Vector3.UP)
				for _k in range(3):
					await process_frame
				var img := root.get_viewport().get_texture().get_image()
				var fname := eye_out.path_join(es["id"] + ".png")
				img.save_png(fname)
				print("[capture_sector_grid] Saved ", fname)

		if tb != null:
			tb.free()
		inst.queue_free()
		await process_frame

	quit(0)
