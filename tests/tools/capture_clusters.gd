extends SceneTree

# Offscreen Cluster Contact-Sheet & 4-View Closeup Renderer
# Usage (via mutter --headless --virtual-monitor 2000x1200):
#   env -u DISPLAY -u WAYLAND_DISPLAY \
#     mutter --headless --virtual-monitor 2000x1200 --wayland-display "wayland-gb-$$" -- \
#     /home/gogart/.local/bin/godot --display-driver x11 --audio-driver Dummy --disable-vsync \
#     --windowed --position 20,20 --resolution 1920x1080 \
#     --path /home/gogart/FastStorage/Projects/gravebound \
#     --script tests/tools/capture_clusters.gd -- --dir=res://scenes/world/clusters --out=/tmp/gravebound_clusters --grid=4x3

const ValidatorLib = preload("res://tests/tools/scene_validator_lib.gd")
const FONT_BOLD_PATH := "res://assets/ui/fonts/LiberationSans-Bold.ttf"

func _init() -> void:
	call_deferred("_run")

func _parse_args() -> Dictionary:
	var cfg := {
		"dir": "res://scenes/world/clusters",
		"out": "/tmp/gravebound_clusters",
		"grid": "4x3",
		"cluster": "",
		"show_colliders": false,
		"max_dc": 8,
		"max_cols": 4,
		"invalid": false,
		"err": "",
	}
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--dir="):
			cfg["dir"] = a.substr("--dir=".length())
		elif a.begins_with("--out="):
			cfg["out"] = a.substr("--out=".length())
		elif a.begins_with("--grid="):
			cfg["grid"] = a.substr("--grid=".length()).to_lower()
		elif a.begins_with("--cluster="):
			cfg["cluster"] = a.substr("--cluster=".length()).to_lower()
		elif a == "--show-colliders":
			cfg["show_colliders"] = true
		elif a.begins_with("--max-dc="):
			cfg["max_dc"] = int(a.substr("--max-dc=".length()))
		elif a.begins_with("--max-cols="):
			cfg["max_cols"] = int(a.substr("--max-cols=".length()))
		else:
			cfg["invalid"] = true
			cfg["err"] = "Unknown arg: " + a
			return cfg
	if not ["4x3", "3x3", "4x4"].has(cfg["grid"]):
		cfg["invalid"] = true
		cfg["err"] = "Invalid --grid '%s'. Expected 4x3|3x3|4x4" % cfg["grid"]
	return cfg

func _list_clusters(dir_path: String, filter_sub: String) -> Array[String]:
	var paths: Array[String] = []
	if not DirAccess.dir_exists_absolute(dir_path):
		return paths
	var da := DirAccess.open(dir_path)
	if da == null:
		return paths
	da.list_dir_begin()
	var fname := da.get_next()
	while fname != "":
		if not da.current_is_dir() and fname.begins_with("cl_") and fname.ends_with(".tscn"):
			if filter_sub == "" or fname.to_lower().find(filter_sub) != -1:
				paths.append(dir_path.path_join(fname))
		fname = da.get_next()
	da.list_dir_end()
	paths.sort()
	return paths

func _build_studio_viewport(vp_size: Vector2i) -> Dictionary:
	var svp := SubViewport.new()
	svp.size = vp_size
	svp.own_world_3d = true
	svp.render_target_update_mode = SubViewport.UPDATE_ALWAYS
	svp.msaa_3d = Viewport.MSAA_4X
	root.add_child(svp)

	var env := Environment.new()
	env.background_mode = Environment.BG_COLOR
	env.background_color = Color(0.16, 0.19, 0.23)
	env.tonemap_mode = Environment.TONE_MAPPER_AGX
	env.tonemap_exposure = 1.08
	env.fog_enabled = false
	env.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
	env.ambient_light_color = Color(0.55, 0.58, 0.62)
	env.ambient_light_energy = 0.65

	var we := WorldEnvironment.new()
	we.environment = env
	svp.add_child(we)

	var key_light := DirectionalLight3D.new()
	key_light.light_color = Color(1.0, 0.94, 0.84)
	key_light.light_energy = 1.25
	key_light.shadow_enabled = true
	key_light.rotation_degrees = Vector3(-48.0, -35.0, 0.0)
	svp.add_child(key_light)

	var fill_light := DirectionalLight3D.new()
	fill_light.light_color = Color(0.66, 0.76, 0.88)
	fill_light.light_energy = 0.40
	fill_light.shadow_enabled = false
	fill_light.rotation_degrees = Vector3(-30.0, 145.0, 0.0)
	svp.add_child(fill_light)

	# 24x24m mid-value ground pad
	var ground_mesh := PlaneMesh.new()
	ground_mesh.size = Vector2(24.0, 24.0)
	var ground_mat := StandardMaterial3D.new()
	ground_mat.albedo_color = Color(0.28, 0.27, 0.24)
	ground_mat.roughness = 0.95
	ground_mesh.material = ground_mat
	var ground := MeshInstance3D.new()
	ground.mesh = ground_mesh
	ground.position = Vector3(0.0, -0.004, 0.0)
	svp.add_child(ground)

	# 1m scale grid (+/-10m), bold 5m lines
	var im := ImmediateMesh.new()
	var line_mat := StandardMaterial3D.new()
	line_mat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	line_mat.vertex_color_use_as_albedo = true
	im.surface_begin(Mesh.PRIMITIVE_LINES, line_mat)
	for i in range(-10, 11):
		var c := Color(0.48, 0.45, 0.38) if (i % 5 == 0) else Color(0.35, 0.34, 0.31)
		if i == 0:
			c = Color(0.62, 0.56, 0.44)
		im.surface_set_color(c)
		im.surface_add_vertex(Vector3(float(i), 0.005, -10.0))
		im.surface_set_color(c)
		im.surface_add_vertex(Vector3(float(i), 0.005, 10.0))
		im.surface_set_color(c)
		im.surface_add_vertex(Vector3(-10.0, 0.005, float(i)))
		im.surface_set_color(c)
		im.surface_add_vertex(Vector3(10.0, 0.005, float(i)))
	im.surface_end()
	var grid_mi := MeshInstance3D.new()
	grid_mi.mesh = im
	grid_mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	svp.add_child(grid_mi)

	# 1.8m humanoid scale capsule at (-4.5, 0, 4.5)
	var cap_mesh := CapsuleMesh.new()
	cap_mesh.radius = 0.35
	cap_mesh.height = 1.80
	var cap_mat := StandardMaterial3D.new()
	cap_mat.albedo_color = Color(0.75, 0.68, 0.52)
	cap_mat.roughness = 0.7
	cap_mesh.material = cap_mat
	var hero_ref := MeshInstance3D.new()
	hero_ref.mesh = cap_mesh
	hero_ref.position = Vector3(-4.5, 0.90, 4.5)
	svp.add_child(hero_ref)

	var cam := Camera3D.new()
	cam.fov = 48.0
	cam.near = 0.2
	cam.far = 120.0
	svp.add_child(cam)
	cam.current = true

	var slot := Node3D.new()
	slot.name = "ClusterSlot"
	svp.add_child(slot)

	return {"svp": svp, "cam": cam, "slot": slot}

func _add_collider_overlays(cl_root: Node3D, overlay_parent: Node3D) -> void:
	var cmat := StandardMaterial3D.new()
	cmat.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	cmat.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA
	cmat.albedo_color = Color(0.25, 0.85, 1.0, 0.28)
	cmat.cull_mode = BaseMaterial3D.CULL_DISABLED
	var q: Array[Node] = [cl_root]
	while not q.is_empty():
		var cur: Node = q.pop_front()
		if cur is CollisionShape3D and not (cur as CollisionShape3D).disabled:
			var cs := cur as CollisionShape3D
			var m: Mesh = null
			if cs.shape is BoxShape3D:
				var bm := BoxMesh.new()
				bm.size = (cs.shape as BoxShape3D).size
				m = bm
			elif cs.shape is CylinderShape3D:
				var cm := CylinderMesh.new()
				var cyl := cs.shape as CylinderShape3D
				cm.top_radius = cyl.radius
				cm.bottom_radius = cyl.radius
				cm.height = cyl.height
				m = cm
			if m != null:
				m.surface_set_material(0, cmat)
				var mi := MeshInstance3D.new()
				mi.mesh = m
				mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
				overlay_parent.add_child(mi)
				mi.global_transform = cs.global_transform
		for ch in cur.get_children():
			q.append(ch)

func _frame_camera(cam: Camera3D, cl_root: Node3D, dir: Vector3, ortho: bool = false) -> void:
	var min_v := Vector3(1e9, 1e9, 1e9)
	var max_v := Vector3(-1e9, -1e9, -1e9)
	var found := false
	var q: Array[Node] = [cl_root]
	while not q.is_empty():
		var cur: Node = q.pop_front()
		if cur is MeshInstance3D:
			var mi := cur as MeshInstance3D
			if mi.mesh != null:
				var a := ValidatorLib._compute_mesh_world_aabb(mi)
				min_v = min_v.min(a.position)
				max_v = max_v.max(a.end)
				found = true
		for ch in cur.get_children():
			q.append(ch)
	var center := Vector3(0.0, 0.8, 0.0)
	var radius := 4.5
	if found:
		center = (min_v + max_v) * 0.5
		center.y = clampf(center.y, 0.4, 2.2)
		var ext := (max_v - min_v) * 0.5
		radius = maxf(2.6, maxf(ext.x, maxf(ext.y, ext.z)) * 1.15)
	if ortho:
		cam.projection = Camera3D.PROJECTION_ORTHOGONAL
		cam.size = maxf(10.0, radius * 2.5)
		cam.position = center + Vector3(0.0, 18.0, 0.01)
		cam.look_at(center, Vector3(0, 0, -1))
	else:
		cam.projection = Camera3D.PROJECTION_PERSPECTIVE
		cam.fov = 46.0
		var dist := radius / sin(deg_to_rad(cam.fov * 0.5)) * 0.88
		cam.position = center + dir.normalized() * clampf(dist, 6.8, 16.5)
		cam.look_at(center, Vector3.UP)

func _build_sheet_image(entries: Array, cols: int, rows: int, font: Font) -> Image:
	var tile_w := 1920 / cols
	var tile_h := 1080 / rows
	var sheet_img := Image.create(1920, 1080, false, Image.FORMAT_RGBA8)
	sheet_img.fill(Color(0.08, 0.09, 0.11))

	for idx in range(entries.size()):
		var r := idx / cols
		var c := idx % cols
		var x0 := c * tile_w
		var y0 := r * tile_h
		var e: Dictionary = entries[idx]
		var thumb: Image = e["img"].duplicate()
		thumb.resize(tile_w - 4, tile_h - 4, Image.INTERPOLATE_LANCZOS)
		if thumb.get_format() != Image.FORMAT_RGBA8:
			thumb.convert(Image.FORMAT_RGBA8)
		sheet_img.blit_rect(thumb, Rect2i(0, 0, tile_w - 4, tile_h - 4), Vector2i(x0 + 2, y0 + 2))
	return sheet_img

func _save_labeled_sheet(entries: Array, cols: int, rows: int, out_path: String, font: Font) -> void:
	var tile_w := 1920 / cols
	var tile_h := 1080 / rows

	var layer := CanvasLayer.new()
	root.add_child(layer)

	var bg := ColorRect.new()
	bg.color = Color(0.06, 0.07, 0.09)
	bg.set_anchors_preset(Control.PRESET_FULL_RECT)
	layer.add_child(bg)

	var grid := GridContainer.new()
	grid.columns = cols
	grid.set_anchors_preset(Control.PRESET_FULL_RECT)
	grid.add_theme_constant_override("h_separation", 2)
	grid.add_theme_constant_override("v_separation", 2)
	layer.add_child(grid)

	for i in range(cols * rows):
		var cell := Control.new()
		cell.custom_minimum_size = Vector2(tile_w - 2, tile_h - 2)
		cell.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		cell.size_flags_vertical = Control.SIZE_EXPAND_FILL
		grid.add_child(cell)

		if i < entries.size():
			var e: Dictionary = entries[i]
			var tr := TextureRect.new()
			tr.texture = ImageTexture.create_from_image(e["img"])
			tr.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
			tr.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_COVERED
			tr.set_anchors_preset(Control.PRESET_FULL_RECT)
			cell.add_child(tr)

			var bar := ColorRect.new()
			bar.color = Color(0.05, 0.06, 0.08, 0.82)
			bar.anchor_left = 0.0
			bar.anchor_right = 1.0
			bar.anchor_top = 1.0
			bar.anchor_bottom = 1.0
			bar.offset_top = -42
			bar.offset_bottom = 0
			cell.add_child(bar)

			var lbl := Label.new()
			var st: Dictionary = e["stats"]
			var status_tag := "OK" if e["ok"] else "FAIL"
			lbl.text = "%s [%s]\n%d tris | %d dc | %d col | %.1fx%.1fm" % [
				e["name"], status_tag, st["tris"], st["surfaces"], st["colliders"], st["footprint_x"], st["footprint_z"]
			]
			if font != null:
				lbl.add_theme_font_override("font", font)
			lbl.add_theme_font_size_override("font_size", 13)
			lbl.add_theme_color_override("font_color", Color(0.95, 0.90, 0.78) if e["ok"] else Color(1.0, 0.35, 0.35))
			lbl.set_anchors_preset(Control.PRESET_FULL_RECT)
			lbl.offset_left = 8
			lbl.offset_top = 3
			bar.add_child(lbl)

	for _f in range(3):
		await process_frame
	var full_img := root.get_viewport().get_texture().get_image()
	full_img.save_png(out_path)
	layer.queue_free()
	await process_frame

func _run() -> void:
	var cfg := _parse_args()
	if cfg["invalid"]:
		printerr("[capture_clusters] ", cfg["err"])
		quit(1)
		return

	if DisplayServer.get_name() == "headless":
		printerr("[capture_clusters] Cannot render in headless mode. Use mutter --headless --virtual-monitor 2000x1200 + --display-driver x11 --audio-driver Dummy.")
		quit(1)
		return

	DisplayServer.window_set_mode(DisplayServer.WINDOW_MODE_WINDOWED)
	DisplayServer.window_set_vsync_mode(DisplayServer.VSYNC_DISABLED)
	DisplayServer.window_set_size(Vector2i(1920, 1080))
	DisplayServer.window_set_position(Vector2i(20, 20))

	var cluster_paths := _list_clusters(cfg["dir"], cfg["cluster"])
	if cluster_paths.is_empty():
		printerr("[capture_clusters] No cl_*.tscn files found in ", cfg["dir"], " filter=", cfg["cluster"])
		quit(1)
		return

	var out_dir: String = cfg["out"]
	DirAccess.make_dir_recursive_absolute(out_dir)

	var font: Font = ResourceLoader.load(FONT_BOLD_PATH) as Font
	var grid_parts: Array = cfg["grid"].split("x")
	var cols := int(grid_parts[0])
	var rows := int(grid_parts[1])
	var per_sheet := cols * rows

	var studio := _build_studio_viewport(Vector2i(960, 720))
	var svp: SubViewport = studio["svp"]
	var cam: Camera3D = studio["cam"]
	var slot: Node3D = studio["slot"]

	var iso_dir := Vector3(-6.0, 11.2, 6.0).normalized()
	var manifest := []
	var tiles := []
	var gate_failures := 0

	for cpath in cluster_paths:
		var cname := cpath.get_file().get_basename()
		var ps := load(cpath) as PackedScene
		if ps == null:
			printerr("[capture_clusters] Failed loading ", cpath)
			gate_failures += 1
			continue
		var inst := ps.instantiate() as Node3D
		slot.add_child(inst)
		var overlay := Node3D.new()
		slot.add_child(overlay)
		await process_frame
		if cfg["show_colliders"]:
			_add_collider_overlays(inst, overlay)

		var vres := ValidatorLib.validate_cluster_scene(inst, cpath)
		var st: Dictionary = vres["stats"]
		var ok: bool = vres["violations"].is_empty()
		if int(st["surfaces"]) > int(cfg["max_dc"]):
			ok = false
			vres["violations"].append({"check": "CAP", "node": cname, "msg": "surfaces %d > max_dc %d" % [st["surfaces"], cfg["max_dc"]]})
		if int(st["colliders"]) > int(cfg["max_cols"]):
			ok = false
			vres["violations"].append({"check": "CAP", "node": cname, "msg": "colliders %d > max_cols %d" % [st["colliders"], cfg["max_cols"]]})
		if st["footprint_x"] > 10.5 or st["footprint_z"] > 10.5:
			# Warn if > 10.5m, hard-fail already at > 12.0m in ValidatorLib
			print("[capture_clusters] NOTE %s footprint=%.2fx%.2fm" % [cname, st["footprint_x"], st["footprint_z"]])
		if not ok:
			gate_failures += 1
			for v in vres["violations"]:
				printerr("[capture_clusters] FAIL %s: %s" % [cname, v["msg"]])

		_frame_camera(cam, inst, iso_dir, false)
		for _k in range(3):
			await process_frame
		var img := svp.get_texture().get_image()
		tiles.append({"name": cname, "img": img, "stats": st, "ok": ok})
		manifest.append({
			"name": cname,
			"path": cpath,
			"ok": ok,
			"stats": st,
			"violations": vres["violations"],
		})

		if cfg["cluster"] != "":
			var views := [
				{"label": cname + " | IsoCamera (45/52)", "dir": iso_dir, "ortho": false},
				{"label": cname + " | Opposite (135 deg)", "dir": Vector3(6.0, 7.5, -6.0).normalized(), "ortho": false},
				{"label": cname + " | Low Eye-Level", "dir": Vector3(-5.0, 2.2, 5.0).normalized(), "ortho": false},
				{"label": cname + " | Top-Down Ortho (1m grid)", "dir": Vector3.UP, "ortho": true},
			]
			var qtiles := []
			for vw in views:
				_frame_camera(cam, inst, vw["dir"], vw["ortho"])
				for _k2 in range(3):
					await process_frame
				var qimg := svp.get_texture().get_image()
				qtiles.append({"name": vw["label"], "img": qimg, "stats": st, "ok": ok})
			var closeup_path := out_dir.path_join("closeup_" + cname + ".png")
			await _save_labeled_sheet(qtiles, 2, 2, closeup_path, font)
			print("[capture_clusters] Saved ", closeup_path)

		overlay.queue_free()
		inst.queue_free()
		await process_frame

	svp.queue_free()
	await process_frame

	if cfg["cluster"] == "":
		var sheet_idx := 1
		var offset := 0
		while offset < tiles.size():
			var batch := tiles.slice(offset, mini(offset + per_sheet, tiles.size()))
			var spath := out_dir.path_join("sheet_%02d.png" % sheet_idx)
			await _save_labeled_sheet(batch, cols, rows, spath, font)
			print("[capture_clusters] Saved ", spath, " (%d tiles)" % batch.size())
			sheet_idx += 1
			offset += per_sheet

	var mpath := out_dir.path_join("clusters_manifest.json")
	var mf := FileAccess.open(mpath, FileAccess.WRITE)
	if mf != null:
		mf.store_string(JSON.stringify(manifest, "\t"))
		mf.close()
		print("[capture_clusters] Wrote ", mpath)

	print("=================================================================")
	print("[capture_clusters] TOTAL=%d GATE_FAILURES=%d" % [manifest.size(), gate_failures])
	quit(0 if gate_failures == 0 else 1)
