@tool
extends SceneTree

const ValidatorLib = preload("res://tests/tools/scene_validator_lib.gd")

const SCENES := {
	"overworld": "res://scenes/world/ValgardOverworld.tscn",
	"catacombs": "res://scenes/world/LostCatacombs.tscn",
	"necropolis": "res://scenes/world/ObsidianNecropolis.tscn",
	"prologue": "res://scenes/world/PrologueTower.tscn",
	"highland_barrow": "res://scenes/world/HighlandBarrow.tscn",
}

const CLUSTERS_DIR := "res://scenes/world/clusters"

func _init() -> void:
	call_deferred("_run")

func _parse_args() -> Dictionary:
	var cfg := {
		"scene": "all",
		"json": "",
		"density_bounds": null,
		"max_empty_pct": 10.0,
		"enforce_density": false,
		"density_json": "",
		"invalid": false,
		"err": "",
	}
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--scene="):
			cfg["scene"] = a.substr("--scene=".length()).to_lower()
		elif a.begins_with("--json="):
			cfg["json"] = a.substr("--json=".length())
		elif a.begins_with("--density-bounds="):
			var raw: String = a.substr("--density-bounds=".length())
			var parts := raw.split(",")
			if parts.size() != 4:
				cfg["invalid"] = true
				cfg["err"] = "Invalid --density-bounds '%s'. Expected xmin,xmax,zmin,zmax" % raw
				return cfg
			var vals: Array[float] = []
			for p in parts:
				if not p.is_valid_float():
					cfg["invalid"] = true
					cfg["err"] = "Non-float in --density-bounds: '%s'" % p
					return cfg
				vals.append(float(p))
			if vals[0] >= vals[1] or vals[2] >= vals[3]:
				cfg["invalid"] = true
				cfg["err"] = "Invalid --density-bounds order (require xmin < xmax and zmin < zmax): '%s'" % raw
				return cfg
			cfg["density_bounds"] = vals
		elif a.begins_with("--max-empty-pct="):
			var raw_pct: String = a.substr("--max-empty-pct=".length())
			if not raw_pct.is_valid_float():
				cfg["invalid"] = true
				cfg["err"] = "Invalid --max-empty-pct '%s'" % raw_pct
				return cfg
			var pct := float(raw_pct)
			if pct < 0.0 or pct > 100.0:
				cfg["invalid"] = true
				cfg["err"] = "--max-empty-pct must be in [0, 100], got %.2f" % pct
				return cfg
			cfg["max_empty_pct"] = pct
		elif a == "--enforce-density":
			cfg["enforce_density"] = true
		elif a.begins_with("--density-json="):
			cfg["density_json"] = a.substr("--density-json=".length())
		else:
			cfg["invalid"] = true
			cfg["err"] = "Unknown arg: " + a
			return cfg
	if not ["overworld", "catacombs", "necropolis", "prologue", "highland_barrow", "clusters", "all"].has(cfg["scene"]):
		cfg["invalid"] = true
		cfg["err"] = "Invalid --scene '%s'. Expected overworld|catacombs|necropolis|prologue|highland_barrow|clusters|all" % cfg["scene"]
	return cfg

func _list_cluster_paths() -> Array[String]:
	var paths: Array[String] = []
	if not DirAccess.dir_exists_absolute(CLUSTERS_DIR):
		return paths
	var da := DirAccess.open(CLUSTERS_DIR)
	if da == null:
		return paths
	da.list_dir_begin()
	var fname := da.get_next()
	while fname != "":
		if not da.current_is_dir() and fname.begins_with("cl_") and fname.ends_with(".tscn"):
			paths.append(CLUSTERS_DIR.path_join(fname))
		fname = da.get_next()
	da.list_dir_end()
	paths.sort()
	return paths

func _run() -> void:
	var cfg := _parse_args()
	if cfg["invalid"]:
		printerr("[validate_scenes] ", cfg["err"])
		quit(1)
		return

	var targets: Array[String] = []
	var run_clusters := false
	if cfg["scene"] == "all":
		targets = ["overworld", "catacombs", "necropolis", "prologue", "highland_barrow"]
		run_clusters = not _list_cluster_paths().is_empty()
	elif cfg["scene"] == "clusters":
		run_clusters = true
	else:
		targets = [cfg["scene"]]

	var opts := {
		"density_bounds": cfg["density_bounds"],
		"max_empty_pct": cfg["max_empty_pct"],
		"enforce_density": cfg["enforce_density"],
	}

	var all_results: Array = []
	var total_violations := 0
	var overworld_density: Dictionary = {}

	for sid in targets:
		var path: String = SCENES[sid]
		if not ResourceLoader.exists(path):
			printerr("[validate_scenes] Missing scene: ", path)
			total_violations += 1
			continue
		var ps := load(path) as PackedScene
		if ps == null:
			printerr("[validate_scenes] Failed to load PackedScene: ", path)
			total_violations += 1
			continue
		var inst := ps.instantiate()
		root.add_child(inst)
		await process_frame
		await physics_frame

		var res := ValidatorLib.validate_scene(inst, sid, path, opts)
		all_results.append(res)
		var vlist: Array = res["violations"]
		total_violations += vlist.size()

		var by_check := {}
		for v in vlist:
			var chk: String = v["check"]
			by_check[chk] = by_check.get(chk, 0) + 1

		print("=================================================================")
		print("[VALIDATOR] %s (%s) — tracked=%d, solid_obbs=%d, gates=%d, VIOLATIONS=%d" % [
			sid, path, res["stats"]["tracked_props"], res["stats"]["solid_obbs"], res["stats"]["gates"], vlist.size()
		])
		if not by_check.is_empty():
			print("  Breakdown: ", by_check)
		for i in range(vlist.size()):
			var v: Dictionary = vlist[i]
			print("  [%s] %s: %s" % [v["check"], v["node"], v["msg"]])

		if sid == "overworld" and res["stats"].has("density"):
			var d: Dictionary = res["stats"]["density"]
			overworld_density = d
			var b: Array = d["bounds"]
			print("[DENSITY V7] bounds=[%.1f,%.1f,%.1f,%.1f] open=%d (excl water=%d cliff=%d bridge=%d) | empty_authored=%d (%.2f%%, max=%.2f%%, enforced=%s) | empty_with_natural=%.2f%% | tuft_only=%d" % [
				b[0], b[1], b[2], b[3],
				d["open_cells"], d["excluded_water"], d["excluded_cliff"], d["excluded_bridge"],
				d["empty_authored_count"], d["empty_authored_pct"], d["max_empty_pct"], str(d["enforced"]),
				d["empty_with_natural_pct"], d["tuft_only_open_cells"]
			])
			var empties: Array = d["empty_cells"]
			if d["enforced"] and d["empty_authored_pct"] > d["max_empty_pct"]:
				for ec in empties:
					print("  [V7 EMPTY CELL] (%.1f, %.1f) ix=%d iz=%d h=%.2f ny=%.2f" % [
						ec["cx"], ec["cz"], ec["ix"], ec["iz"], ec["h"], ec["ny"]
					])
			elif not empties.is_empty():
				var limit := mini(10, empties.size())
				for ei in range(limit):
					var ec: Dictionary = empties[ei]
					print("  [DENSITY V7 SAMPLE] (%.1f, %.1f) ix=%d iz=%d h=%.2f ny=%.2f" % [
						ec["cx"], ec["cz"], ec["ix"], ec["iz"], ec["h"], ec["ny"]
					])

		inst.queue_free()
		await process_frame

	if run_clusters:
		var cl_paths := _list_cluster_paths()
		if cl_paths.is_empty():
			printerr("[validate_scenes] No cl_*.tscn files found in ", CLUSTERS_DIR)
			total_violations += 1
		else:
			var cl_violations := 0
			var cl_results: Array = []
			for cpath in cl_paths:
				var cps := load(cpath) as PackedScene
				if cps == null:
					printerr("[validate_scenes] Failed to load cluster: ", cpath)
					cl_violations += 1
					continue
				var cinst := cps.instantiate()
				root.add_child(cinst)
				await process_frame
				var cres := ValidatorLib.validate_cluster_scene(cinst, cpath)
				cl_results.append(cres)
				all_results.append(cres)
				var cv: Array = cres["violations"]
				cl_violations += cv.size()
				for v in cv:
					print("  [%s] %s: %s" % [v["check"], v["node"], v["msg"]])
				cinst.queue_free()
				await process_frame
			total_violations += cl_violations
			print("=================================================================")
			print("[VALIDATOR] clusters (%s) — count=%d, VIOLATIONS=%d" % [CLUSTERS_DIR, cl_paths.size(), cl_violations])

	if cfg["json"] != "":
		var f := FileAccess.open(cfg["json"], FileAccess.WRITE)
		if f != null:
			f.store_string(JSON.stringify(all_results, "\t"))
			f.close()

	if cfg["density_json"] != "":
		var df := FileAccess.open(cfg["density_json"], FileAccess.WRITE)
		if df != null:
			df.store_string(JSON.stringify(overworld_density, "\t"))
			df.close()

	print("=================================================================")
	print("[VALIDATOR] TOTAL VIOLATIONS = %d" % total_violations)
	quit(0 if total_violations == 0 else 1)
