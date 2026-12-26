@tool
extends SceneTree

const HarnessScript = preload("res://tests/e2e/e2e_harness.gd")
const Tier1Script = preload("res://tests/e2e/test_tier1_features.gd")
const Tier2Script = preload("res://tests/e2e/test_tier2_boundaries.gd")
const Tier3Script = preload("res://tests/e2e/test_tier3_combinations.gd")
const Tier4Script = preload("res://tests/e2e/test_tier4_scenarios.gd")

func _init() -> void:
	call_deferred("_run")

func _parse_args() -> Dictionary:
	var cfg := {
		"tier": "all",
		"feature": "",
		"shots": false,
		"verbose": false,
		"require_gpu": false,
		"invalid": false,
		"error_msg": "",
	}
	var args := OS.get_cmdline_user_args()
	var i := 0
	while i < args.size():
		var a := args[i]
		if a.begins_with("--tier="):
			cfg["tier"] = a.substr("--tier=".length()).to_lower()
		elif a == "--tier" and i + 1 < args.size():
			i += 1
			cfg["tier"] = args[i].to_lower()
		elif a.begins_with("--feature="):
			cfg["feature"] = a.substr("--feature=".length()).to_upper()
		elif a == "--feature" and i + 1 < args.size():
			i += 1
			cfg["feature"] = args[i].to_upper()
		elif a == "--shots":
			cfg["shots"] = true
		elif a == "--verbose":
			cfg["verbose"] = true
		elif a == "--require-gpu":
			cfg["require_gpu"] = true
		else:
			cfg["invalid"] = true
			cfg["error_msg"] = "Unknown argument: " + a
			return cfg
		i += 1

	if not ["1", "2", "3", "4", "all"].has(cfg["tier"]):
		cfg["invalid"] = true
		cfg["error_msg"] = "Invalid --tier value '%s'. Expected 1|2|3|4|all." % cfg["tier"]
	return cfg

func _run() -> void:
	var cfg := _parse_args()
	if cfg["invalid"]:
		printerr("[E2E] ", cfg["error_msg"])
		printerr("[E2E] Usage: godot --headless --audio-driver Dummy --path . --script tests/e2e/run_e2e.gd -- --tier=1|2|3|4|all [--feature=SAVE] [--require-gpu] [--shots] [--verbose]")
		quit(1)
		return

	var tier_arg: String = cfg["tier"]
	var feature_filter: String = cfg["feature"]
	var shots: bool = cfg["shots"]
	var verbose: bool = cfg["verbose"]
	var require_gpu: bool = cfg["require_gpu"]

	print("=================================================================")
	print("GRAVEBOUND E2E TEST SUITE (tier=%s, feature=%s, display=%s, gpu=%s)" % [
		tier_arg,
		feature_filter if feature_filter != "" else "ALL",
		DisplayServer.get_name(),
		str(require_gpu),
	])
	print("=================================================================")

	var harness = HarnessScript.new(self, shots, verbose, require_gpu)

	if tier_arg == "1" or tier_arg == "all":
		print("\n--- TIER 1: FEATURE COVERAGE ---")
		var t1 = Tier1Script.new(harness)
		await t1.run_all(feature_filter)

	if tier_arg == "2" or tier_arg == "all":
		print("\n--- TIER 2: BOUNDARY & CORNER CASES ---")
		var t2 = Tier2Script.new(harness)
		await t2.run_all(feature_filter)

	if tier_arg == "3" or tier_arg == "all":
		print("\n--- TIER 3: CROSS-FEATURE COMBINATIONS ---")
		var t3 = Tier3Script.new(harness)
		await t3.run_all(feature_filter)

	if tier_arg == "4" or tier_arg == "all":
		print("\n--- TIER 4: REAL-WORLD CAMPAIGN & PERFORMANCE ---")
		var t4 = Tier4Script.new(harness)
		await t4.run_all(feature_filter)

	harness.shutdown()

	var tier_stats := {}
	for t in [1, 2, 3, 4]:
		tier_stats[t] = {"pass": 0, "pending": 0, "fail": 0}

	var total_pass := 0
	var total_pending := 0
	var total_fail := 0
	var failed_records: Array = []
	var pending_records: Array = []

	for r in harness.results:
		var t: int = r["tier"]
		var st: String = r["status"]
		if st == "PASS":
			total_pass += 1
			tier_stats[t]["pass"] += 1
		elif st == "PENDING":
			total_pending += 1
			tier_stats[t]["pending"] += 1
			pending_records.append(r)
		else:
			total_fail += 1
			tier_stats[t]["fail"] += 1
			failed_records.append(r)

	print("\n=================================================================")
	print("E2E SUMMARY")
	print("=================================================================")
	for t in [1, 2, 3, 4]:
		var p: int = tier_stats[t]["pass"]
		var pend: int = tier_stats[t]["pending"]
		var f: int = tier_stats[t]["fail"]
		if p + pend + f > 0:
			print("  Tier %d: %d PASSED, %d PENDING, %d FAILED (Total %d)" % [t, p, pend, f, p + pend + f])
	print("  OVERALL: %d PASSED, %d PENDING, %d FAILED (Total %d)" % [total_pass, total_pending, total_fail, total_pass + total_pending + total_fail])

	if total_pending > 0:
		print("\nPENDING TESTS:")
		for pr in pending_records:
			print("  - [T%d][%s] %s: %s -> %s" % [pr["tier"], pr["feature"], pr["id"], pr["title"], pr["pending_reason"]])

	if total_fail > 0:
		print("\nFAILED TESTS:")
		for fr in failed_records:
			print("  - [T%d][%s] %s: %s" % [fr["tier"], fr["feature"], fr["id"], fr["title"]])
			for msg in fr["failures"]:
				print("      * %s" % msg)

	quit(0 if total_fail == 0 else 1)
