@tool
extends SceneTree

const ValidatorLib = preload("res://tests/tools/scene_validator_lib.gd")

const SCENES := {
	"overworld": "res://scenes/world/ValgardOverworld.tscn",
	"catacombs": "res://scenes/world/LostCatacombs.tscn",
	"necropolis": "res://scenes/world/ObsidianNecropolis.tscn",
	"prologue": "res://scenes/world/PrologueTower.tscn",
}

func _init() -> void:
	call_deferred("_run")

func _parse_args() -> Dictionary:
	var cfg := {
		"scene": "all",
		"json": "",
		"invalid": false,
		"err": "",
	}
	for a in OS.get_cmdline_user_args():
		if a.begins_with("--scene="):
			cfg["scene"] = a.substr("--scene=".length()).to_lower()
		elif a.begins_with("--json="):
			cfg["json"] = a.substr("--json=".length())
		else:
			cfg["invalid"] = true
			cfg["err"] = "Unknown arg: " + a
			return cfg
	if not ["overworld", "catacombs", "necropolis", "prologue", "all"].has(cfg["scene"]):
		cfg["invalid"] = true
		cfg["err"] = "Invalid --scene '%s'. Expected overworld|catacombs|necropolis|prologue|all" % cfg["scene"]
	return cfg

func _run() -> void:
	var cfg := _parse_args()
	if cfg["invalid"]:
		printerr("[validate_scenes] ", cfg["err"])
		quit(1)
		return

	var targets: Array[String] = []
	if cfg["scene"] == "all":
		targets = ["overworld", "catacombs", "necropolis", "prologue"]
	else:
		targets = [cfg["scene"]]

	var all_results: Array = []
	var total_violations := 0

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

		var res := ValidatorLib.validate_scene(inst, sid, path)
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

		inst.queue_free()
		await process_frame

	if cfg["json"] != "":
		var f := FileAccess.open(cfg["json"], FileAccess.WRITE)
		if f != null:
			f.store_string(JSON.stringify(all_results, "\t"))
			f.close()

	print("=================================================================")
	print("[VALIDATOR] TOTAL VIOLATIONS = %d" % total_violations)
	quit(0 if total_violations == 0 else 1)
