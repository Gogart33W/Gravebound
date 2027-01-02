@tool
extends SceneTree

# Cluster Mesh Baker — merges static Anchors & Clutter by active material into
# scenes/world/clusters/meshes/cl_*_{anchors,clutter}.res and emits lean baked
# scenes/world/clusters/cl_*.tscn prefabs (2-8 draw calls, 1-4 Layer-16 colliders).
#
# Usage:
#   godot --headless --audio-driver Dummy --path . --script tests/tools/bake_clusters.gd -- [--only=<pat>]

const ValidatorLib = preload("res://tests/tools/scene_validator_lib.gd")

const DEFAULT_SRC_DIR := "res://scenes/world/clusters/src"
const DEFAULT_OUT_DIR := "res://scenes/world/clusters"
const DEFAULT_MESH_DIR := "res://scenes/world/clusters/meshes"

func _init() -> void:
	call_deferred("_run")

func _parse_args() -> Dictionary:
	var cfg := {
		"only": "",
		"src": DEFAULT_SRC_DIR,
		"out": DEFAULT_OUT_DIR,
		"meshes": DEFAULT_MESH_DIR,
		"invalid": false,
		"err": "",
	}
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--only="):
			cfg["only"] = a.substr("--only=".length()).to_lower()
		elif a.begins_with("--src="):
			cfg["src"] = a.substr("--src=".length())
		elif a.begins_with("--out="):
			cfg["out"] = a.substr("--out=".length())
		elif a.begins_with("--meshes="):
			cfg["meshes"] = a.substr("--meshes=".length())
		else:
			cfg["invalid"] = true
			cfg["err"] = "Unknown arg: " + a
			return cfg
	return cfg

func _list_source_clusters(src_dir: String, only_pat: String) -> Array[String]:
	var out: Array[String] = []
	if not DirAccess.dir_exists_absolute(src_dir):
		return out
	var da := DirAccess.open(src_dir)
	if da == null:
		return out
	da.list_dir_begin()
	var fname := da.get_next()
	while fname != "":
		if not da.current_is_dir() and fname.begins_with("cl_") and fname.ends_with(".tscn"):
			if only_pat == "" or fname.to_lower().find(only_pat) != -1:
				out.append(src_dir.path_join(fname))
		fname = da.get_next()
	da.list_dir_end()
	out.sort()
	return out

func _mat_key(mat: Material) -> String:
	if mat == null:
		return "__null__"
	if mat.resource_path != "":
		return mat.resource_path
	if mat is StandardMaterial3D:
		var sm := mat as StandardMaterial3D
		var tex_p := sm.albedo_texture.resource_path if sm.albedo_texture != null else ""
		return "std:%s|r=%.2f|m=%.2f|e=%s|em=%s|t=%s|tr=%d" % [
			str(sm.albedo_color), sm.roughness, sm.metallic, str(sm.emission_enabled), str(sm.emission), tex_p, int(sm.transparency)
		]
	return "res:%d" % mat.get_instance_id()

func _extract_clean_surface_mesh(mesh: Mesh, surf_idx: int, flip_winding: bool) -> Dictionary:
	var arrays: Array
	if mesh is ArrayMesh:
		var am := mesh as ArrayMesh
		if surf_idx < 0 or surf_idx >= am.get_surface_count():
			return {}
		arrays = am.surface_get_arrays(surf_idx)
	else:
		# PrimitiveMesh -> single surface
		if surf_idx != 0:
			return {}
		arrays = mesh.get_mesh_arrays()

	if arrays.size() <= Mesh.ARRAY_VERTEX or arrays[Mesh.ARRAY_VERTEX] == null:
		return {}
	var verts: PackedVector3Array = arrays[Mesh.ARRAY_VERTEX]
	if verts.is_empty():
		return {}

	var norms: PackedVector3Array = PackedVector3Array()
	if arrays.size() > Mesh.ARRAY_NORMAL and arrays[Mesh.ARRAY_NORMAL] != null:
		norms = arrays[Mesh.ARRAY_NORMAL]
	var has_uv := false
	var uvs: PackedVector2Array = PackedVector2Array()
	if arrays.size() > Mesh.ARRAY_TEX_UV and arrays[Mesh.ARRAY_TEX_UV] != null and (arrays[Mesh.ARRAY_TEX_UV] as PackedVector2Array).size() == verts.size():
		uvs = arrays[Mesh.ARRAY_TEX_UV]
		has_uv = true
	else:
		uvs.resize(verts.size())
		uvs.fill(Vector2.ZERO)

	var indices: PackedInt32Array = PackedInt32Array()
	if arrays.size() > Mesh.ARRAY_INDEX and arrays[Mesh.ARRAY_INDEX] != null and (arrays[Mesh.ARRAY_INDEX] as PackedInt32Array).size() > 0:
		indices = (arrays[Mesh.ARRAY_INDEX] as PackedInt32Array).duplicate()
	else:
		indices.resize(verts.size())
		for i in range(verts.size()):
			indices[i] = i

	if flip_winding:
		var i := 0
		while i + 2 < indices.size():
			var tmp := indices[i + 1]
			indices[i + 1] = indices[i + 2]
			indices[i + 2] = tmp
			i += 3

	var clean_arr := []
	clean_arr.resize(Mesh.ARRAY_MAX)
	clean_arr[Mesh.ARRAY_VERTEX] = verts
	clean_arr[Mesh.ARRAY_TEX_UV] = uvs
	clean_arr[Mesh.ARRAY_INDEX] = indices
	if norms.size() == verts.size():
		clean_arr[Mesh.ARRAY_NORMAL] = norms

	var single := ArrayMesh.new()
	single.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, clean_arr)
	if norms.size() != verts.size():
		var st := SurfaceTool.new()
		st.create_from(single, 0)
		st.generate_normals()
		single = st.commit()
	return {"mesh": single, "has_uv": has_uv, "tris": indices.size() / 3}

func _merge_items_to_array_mesh(items: Array) -> ArrayMesh:
	if items.is_empty():
		return null
	var buckets := {}
	var bucket_order: Array[String] = []
	for it in items:
		var mi: MeshInstance3D = it["mi"]
		var rel: Transform3D = it["rel"]
		var m := mi.mesh
		if m == null:
			continue
		var sc := m.get_surface_count()
		for s in range(sc):
			var mat := mi.get_active_material(s)
			var key := _mat_key(mat)
			if not buckets.has(key):
				buckets[key] = {"mat": mat, "entries": []}
				bucket_order.append(key)
			buckets[key]["entries"].append({"mesh": m, "surf": s, "rel": rel})

	var out_mesh := ArrayMesh.new()
	for key in bucket_order:
		var b: Dictionary = buckets[key]
		var mat: Material = b["mat"]
		var entries: Array = b["entries"]
		var st := SurfaceTool.new()
		st.begin(Mesh.PRIMITIVE_TRIANGLES)
		var any_added := false
		var all_have_uv := true
		for e in entries:
			var rel: Transform3D = e["rel"]
			var flip := rel.basis.determinant() < 0.0
			var ext := _extract_clean_surface_mesh(e["mesh"], e["surf"], flip)
			if ext.is_empty():
				continue
			if not ext["has_uv"]:
				all_have_uv = false
			st.append_from(ext["mesh"], 0, rel)
			any_added = true
		if not any_added:
			continue
		if all_have_uv:
			st.generate_tangents()
		var surf_idx := out_mesh.get_surface_count()
		st.commit(out_mesh)
		if mat != null:
			out_mesh.surface_set_material(surf_idx, mat)
	return out_mesh if out_mesh.get_surface_count() > 0 else null

func _bake_one(src_path: String, out_dir: String, mesh_dir: String) -> Dictionary:
	var fname := src_path.get_file()
	var base := fname.get_basename()
	var res := {"name": base, "ok": false, "err": "", "tris": 0, "surfaces": 0, "colliders": 0}

	var src_txt := FileAccess.get_file_as_string(src_path)
	for pat in SceneValidatorLib.BANNED_ASSETS:
		if src_txt.find(pat) != -1:
			res["err"] = "Source references banned asset '%s'" % pat
			return res

	var ps := load(src_path) as PackedScene
	if ps == null:
		res["err"] = "Failed to load PackedScene"
		return res

	var src_inst := ps.instantiate() as Node3D
	if src_inst == null:
		res["err"] = "Source root is not Node3D"
		return res
	root.add_child(src_inst)
	await process_frame

	var root_inv := src_inst.global_transform.affine_inverse()

	# Gather colliders from SolidBody (preferred) or fallback to any StaticBody3D
	var col_items: Array[Dictionary] = []
	var sb_node := src_inst.get_node_or_null("SolidBody")
	var col_sources: Array[StaticBody3D] = []
	if sb_node is StaticBody3D:
		col_sources.append(sb_node as StaticBody3D)
	else:
		var q_sb: Array[Node] = [src_inst]
		while not q_sb.is_empty():
			var c: Node = q_sb.pop_front()
			if c is StaticBody3D:
				col_sources.append(c as StaticBody3D)
			for ch in c.get_children():
				q_sb.append(ch)
	for sb in col_sources:
		for ch in sb.get_children():
			if ch is CollisionShape3D and not (ch as CollisionShape3D).disabled and (ch as CollisionShape3D).shape != null:
				var cs := ch as CollisionShape3D
				col_items.append({
					"name": cs.name,
					"shape": cs.shape.duplicate(),
					"rel": root_inv * cs.global_transform,
				})

	if col_items.is_empty() or col_items.size() > 4:
		src_inst.queue_free()
		await process_frame
		res["err"] = "Collider count %d outside [1, 4]" % col_items.size()
		return res

	# Gather visual meshes (Anchors vs Clutter), lights, and particles
	var anchor_items: Array[Dictionary] = []
	var clutter_items: Array[Dictionary] = []
	var lights: Array[Dictionary] = []
	var particles: Array[Dictionary] = []

	var anchors_root := src_inst.get_node_or_null("Anchors")
	var q: Array[Dictionary] = [{"node": src_inst, "in_anchor": false}]
	while not q.is_empty():
		var item: Dictionary = q.pop_front()
		var cur: Node = item["node"]
		var in_a: bool = item["in_anchor"]
		if cur == anchors_root:
			in_a = true
		for ch in cur.get_children():
			var child_in_a := in_a or (ch == anchors_root)
			if ch is MeshInstance3D:
				var mi := ch as MeshInstance3D
				if mi.mesh != null and mi.visible:
					var tc := ValidatorLib._count_mesh_tris(mi.mesh)
					if tc["tris"] >= 1500:
						src_inst.queue_free()
						await process_frame
						res["err"] = "Unbaked sub-mesh '%s' has %d tris >= 1500" % [mi.name, tc["tris"]]
						return res
					var entry := {"mi": mi, "rel": root_inv * mi.global_transform}
					if child_in_a:
						anchor_items.append(entry)
					else:
						clutter_items.append(entry)
			elif ch is OmniLight3D:
				var ol := ch as OmniLight3D
				lights.append({
					"name": ol.name,
					"rel": root_inv * ol.global_transform,
					"color": ol.light_color,
					"energy": ol.light_energy,
					"range": ol.omni_range,
					"atten": ol.omni_attenuation,
				})
			elif ch is GPUParticles3D:
				var gp := ch as GPUParticles3D
				particles.append({
					"node": gp.duplicate(),
					"rel": root_inv * gp.global_transform,
				})
			q.append({"node": ch, "in_anchor": child_in_a})

	if lights.size() > 1:
		src_inst.queue_free()
		await process_frame
		res["err"] = "Too many OmniLight3D nodes (%d > 1)" % lights.size()
		return res

	var anchor_mesh := _merge_items_to_array_mesh(anchor_items)
	var clutter_mesh := _merge_items_to_array_mesh(clutter_items)

	src_inst.queue_free()
	await process_frame

	var anchor_res_path := mesh_dir.path_join(base + "_anchors.res")
	var clutter_res_path := mesh_dir.path_join(base + "_clutter.res")
	if anchor_mesh != null:
		var err_a := ResourceSaver.save(anchor_mesh, anchor_res_path)
		if err_a != OK:
			res["err"] = "Failed saving %s (err=%d)" % [anchor_res_path, err_a]
			return res
	if clutter_mesh != null:
		var err_c := ResourceSaver.save(clutter_mesh, clutter_res_path)
		if err_c != OK:
			res["err"] = "Failed saving %s (err=%d)" % [clutter_res_path, err_c]
			return res

	var baked_root := Node3D.new()
	baked_root.name = base

	var solid_body := StaticBody3D.new()
	solid_body.name = "SolidBody"
	solid_body.collision_layer = 16
	solid_body.collision_mask = 0
	solid_body.add_to_group("nav_bake_source", true)
	baked_root.add_child(solid_body)
	solid_body.owner = baked_root

	for ci in range(col_items.size()):
		var cinfo: Dictionary = col_items[ci]
		var cs := CollisionShape3D.new()
		cs.name = "Col_%d" % (ci + 1)
		cs.transform = cinfo["rel"]
		cs.shape = cinfo["shape"]
		solid_body.add_child(cs)
		cs.owner = baked_root

	if anchor_mesh != null:
		var ami := MeshInstance3D.new()
		ami.name = "AnchorVisuals"
		ami.mesh = ResourceLoader.load(anchor_res_path, "", ResourceLoader.CACHE_MODE_REPLACE)
		ami.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_ON
		ami.visibility_range_end = 135.0
		ami.visibility_range_end_margin = 10.0
		ami.visibility_range_fade_mode = GeometryInstance3D.VISIBILITY_RANGE_FADE_SELF
		baked_root.add_child(ami)
		ami.owner = baked_root

	if clutter_mesh != null:
		var cmi := MeshInstance3D.new()
		cmi.name = "MergedClutter"
		cmi.mesh = ResourceLoader.load(clutter_res_path, "", ResourceLoader.CACHE_MODE_REPLACE)
		cmi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		cmi.visibility_range_end = 120.0
		cmi.visibility_range_end_margin = 10.0
		cmi.visibility_range_fade_mode = GeometryInstance3D.VISIBILITY_RANGE_FADE_SELF
		baked_root.add_child(cmi)
		cmi.owner = baked_root

	for li in lights:
		var ol := OmniLight3D.new()
		ol.name = li["name"]
		ol.transform = li["rel"]
		ol.light_color = li["color"]
		ol.light_energy = li["energy"]
		ol.omni_range = li["range"]
		ol.omni_attenuation = li["atten"]
		ol.shadow_enabled = false
		ol.distance_fade_enabled = true
		ol.distance_fade_begin = 26.0
		ol.distance_fade_length = 8.0
		baked_root.add_child(ol)
		ol.owner = baked_root

	for pi in particles:
		var gp: GPUParticles3D = pi["node"]
		gp.transform = pi["rel"]
		gp.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		baked_root.add_child(gp)
		gp.owner = baked_root

	var out_tscn := out_dir.path_join(fname)
	var out_ps := PackedScene.new()
	var pack_err := out_ps.pack(baked_root)
	if pack_err != OK:
		baked_root.free()
		res["err"] = "Failed packing %s (err=%d)" % [out_tscn, pack_err]
		return res
	var save_err := ResourceSaver.save(out_ps, out_tscn)
	if save_err != OK:
		baked_root.free()
		res["err"] = "Failed saving %s (err=%d)" % [out_tscn, save_err]
		return res

	# Validate baked output inline via ValidatorLib
	root.add_child(baked_root)
	await process_frame
	var vres := ValidatorLib.validate_cluster_scene(baked_root, out_tscn)
	baked_root.queue_free()
	await process_frame

	if not vres["violations"].is_empty():
		var msgs: Array[String] = []
		for v in vres["violations"]:
			msgs.append(v["msg"])
		res["err"] = "Baked validation failed: " + "; ".join(msgs)
		return res

	res["ok"] = true
	res["tris"] = vres["stats"]["tris"]
	res["surfaces"] = vres["stats"]["surfaces"]
	res["colliders"] = vres["stats"]["colliders"]
	return res

func _run() -> void:
	var cfg := _parse_args()
	if cfg["invalid"]:
		printerr("[bake_clusters] ", cfg["err"])
		quit(1)
		return

	DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path(cfg["out"]))
	DirAccess.make_dir_recursive_absolute(ProjectSettings.globalize_path(cfg["meshes"]))

	var sources := _list_source_clusters(cfg["src"], cfg["only"])
	if sources.is_empty():
		printerr("[bake_clusters] No cl_*.tscn sources found in ", cfg["src"])
		quit(1)
		return

	var ok_count := 0
	var fail_count := 0
	var max_surf := 0
	var max_tris := 0
	for s in sources:
		var r := await _bake_one(s, cfg["out"], cfg["meshes"])
		if r["ok"]:
			ok_count += 1
			max_surf = maxi(max_surf, r["surfaces"])
			max_tris = maxi(max_tris, r["tris"])
			print("[bake_clusters] OK %s | tris=%d surfaces=%d colliders=%d" % [r["name"], r["tris"], r["surfaces"], r["colliders"]])
		else:
			fail_count += 1
			printerr("[bake_clusters] FAIL %s: %s" % [r["name"], r["err"]])

	print("=================================================================")
	print("[bake_clusters] DONE ok=%d fail=%d max_tris=%d max_surfaces=%d" % [ok_count, fail_count, max_tris, max_surf])
	quit(0 if fail_count == 0 else 1)
