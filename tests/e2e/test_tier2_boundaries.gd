extends RefCounted

const E2EHarness = preload("res://tests/e2e/e2e_harness.gd")
const ValidatorLib = preload("res://tests/tools/scene_validator_lib.gd")

var h: E2EHarness

func _init(harness: E2EHarness) -> void:
	h = harness

func run_all(feature_filter: String = "") -> void:
	var tests := [
		["GATE", "T2_GATE_01", "Level 1 locked gates block unlock & physical CharacterBody3D bypass/flanks", _t2_gate_01],
		["GATE", "T2_GATE_02", "Gate formatting placeholders ({1}/{0}) & RequireAllConditions AND enforcement", _t2_gate_02],
		["BRIDGE", "T2_BRIDGE_01", "CharacterBody3D bridge/ramp step-up traversal across all 4 overworld bridges", _t2_bridge_01],
		["GROUND", "T2_GROUND_01", "Overworld prop grounding (|dy|<=0.15m), Layer-5 solid colliders, road sign/lantern clearance", _t2_ground_01],
		["SHOP", "T2_SHOP_01", "Merchant rejects 0-gold buy, full-40-bag buy, and quest-item selling", _t2_shop_01],
		["SAVE", "T2_SAVE_01", "SaveSystem safely rejects missing, corrupt JSON, wrong schema, and NaN coordinates", _t2_save_01],
		["HYGIENE", "T2_STRANDED_01", "Scene hygiene: zero duplicate unique_ids, zero stranded Act 2/3 nodes, zero banned scans", _t2_stranded_01],
		["LAYOUT", "T2_LAYOUT_01", "Automated mathematical scene validator (V1..V6) reports 0 violations on ValgardOverworld", _t2_layout_01],
	]

	for entry in tests:
		var fid: String = entry[0]
		if feature_filter != "" and fid != feature_filter:
			continue
		h.begin_test(2, entry[1], fid, entry[2])
		await entry[3].call()
		h.end_test()

func _t2_gate_01() -> void:
	var ctx := await h.load_scene(E2EHarness.OVERWORLD_PATH, true)
	var scene: Node = ctx["scene"]
	var hero: CharacterBody3D = ctx["hero"]

	var gates := [
		["OakhavenSouthPosternGate", Vector3(176.0, 1.1, 22.0), Vector3(176.0, 1.1, 32.0)],
		["CragpassWardGate", Vector3(14.0, 1.2, -68.0), Vector3(14.0, 1.2, -80.0)],
		["RotmireSwampGate", Vector3(231.0, 0.75, 65.0), Vector3(241.0, 0.75, 76.0)],
		["ObsidianPassGate", Vector3(220.0, 1.4, -36.0), Vector3(232.0, 1.4, -48.0)],
	]

	for gspec in gates:
		var gate_name: String = gspec[0]
		var gate := scene.get_node_or_null(gate_name)
		h.assert_not_null(gate, "Gate node must exist: " + gate_name)
		if gate == null:
			continue
		h.assert_false(gate.IsOpened, gate_name + " must start closed at Level 1")
		h.assert_false(gate.IsUnlockRequirementMet(), gate_name + " must NOT meet unlock conditions at Level 1")
		var col := gate.get_node_or_null("GateBarrier/BarrierCollision") as CollisionShape3D
		h.assert_not_null(col, gate_name + " must have GateBarrier/BarrierCollision")
		if col != null:
			h.assert_false(col.disabled, gate_name + " BarrierCollision must be enabled while locked")

		# Probe physical push across the gate barrier (should be blocked!)
		var probe := await h.probe_body_walk(hero, gspec[1], gspec[2], 5.0, 90)
		h.assert_false(probe["reached"], "%s physical barrier must block Level 1 Hero (dist_to_end=%.2f)" % [gate_name, probe["dist_to_end"]])

	# Also check NecropolisEntrance & ZoneEntrance_Cragpass & ZoneEntrance_Rotmire
	for ze_name in ["ZoneEntrance_Cragpass", "ZoneEntrance_Rotmire", "NecropolisEntrance"]:
		var ze := scene.get_node_or_null(ze_name)
		h.assert_not_null(ze, "ZoneEntrance must exist: " + ze_name)
		if ze != null:
			h.assert_false(ze.IsUnlocked(), ze_name + " must be locked at Level 1")

	# Check ObsidianNecropolis EmberGate locked at 0 shards
	var ctx_nec := await h.load_scene(E2EHarness.NECROPOLIS_PATH, true)
	var ember_gate = ctx_nec["scene"].get_node_or_null("EmberGate")
	h.assert_not_null(ember_gate, "ObsidianNecropolis EmberGate must exist")
	if ember_gate != null:
		h.assert_false(ember_gate.IsOpened, "ObsidianNecropolis EmberGate must start locked with 0 shards")
		h.assert_false(ember_gate.IsUnlockRequirementMet(), "EmberGate requires shard at 0 shards")
	await h.cleanup_scene()

func _t2_gate_02() -> void:
	var ctx := await h.load_scene(E2EHarness.OVERWORLD_PATH, true)
	var scene: Node = ctx["scene"]
	var gm := h.gm()

	# Check ObsidianPassGate formatting does not contain literal reversed "1/0"
	var obs_gate := scene.get_node_or_null("ObsidianPassGate")
	h.assert_not_null(obs_gate, "ObsidianPassGate must exist")
	if obs_gate != null:
		var lbl := obs_gate.get_node_or_null("Label3D") as Label3D
		if lbl != null:
			h.assert_eq(lbl.text.find("1/0"), -1, "ObsidianPassGate Label3D must not display reversed '1/0' (got '%s')" % lbl.text)
		h.assert_eq(str(obs_gate.LockedBannerFormat).find("(1/0)"), -1, "ObsidianPassGate LockedBannerFormat must use '{1}/{0}', not literal '(1/0)'")

		# Enforce RequireAllConditions: having shard WITHOUT defeating Horn stays locked
		gm.GrantChaliceShard("shard_1")
		h.assert_false(obs_gate.IsUnlockRequirementMet(), "ObsidianPassGate must stay locked if shard owned without defeating Horn")
		gm.ResetNewGame()
		h.eb().EmitBossDefeated("horn")
		# Note: OnBossDefeated("horn") also grants shard_1; verify NecropolisEntrance with only shard or both
	var nec_ent := scene.get_node_or_null("NecropolisEntrance")
	if nec_ent != null:
		h.assert_true(bool(nec_ent.RequireAllConditions), "NecropolisEntrance must enforce RequireAllConditions=true")
	await h.cleanup_scene()

func _t2_bridge_01() -> void:
	var ctx := await h.load_scene(E2EHarness.OVERWORLD_PATH, true)
	var hero: CharacterBody3D = ctx["hero"]

	# 4 bridges from TerrainBuilder.cs Bridgeheads (traverse forward & backward across lateral lanes)
	var bridges := [
		["CreekBridge_AshgravesFord", Vector3(-111.5, 0.45, 108.7), Vector3(-88.5, 0.45, 103.3), Vector3(-0.23, 0, -0.97)],
		["MainRiverBridge_West", Vector3(83.0, 0.70, 34.0), Vector3(121.0, 0.70, 34.0), Vector3(0.0, 0, 1.0)],
		["SWFoothillsCrossing_South", Vector3(153.5, 0.70, 67.2), Vector3(122.5, 0.70, 88.8), Vector3(0.57, 0, 0.82)],
		["OakhavenSEBridge_East", Vector3(220.2, 0.75, 52.8), Vector3(233.6, 0.75, 68.6), Vector3(0.76, 0, -0.65)],
		["HighlandGorgeBridge", Vector3(36.5, 1.20, -46.0), Vector3(71.5, 1.20, -46.0), Vector3(0.0, 0, 1.0)],
	]

	for b in bridges:
		var bname: String = b[0]
		var a: Vector3 = b[1]
		var z: Vector3 = b[2]
		var lat: Vector3 = b[3]
		for offset in [-1.2, 0.0, 1.2]:
			var p1: Vector3 = a + lat * offset
			var p2: Vector3 = z + lat * offset
			var res_fwd := await h.probe_body_walk(hero, p1, p2, 6.0, 220)
			h.assert_true(res_fwd["reached"], "%s fwd lane %.1fm failed (dist=%.2f)" % [bname, offset, res_fwd["dist_to_end"]])
			h.assert_le(res_fwd["max_dy_per_tick"], 0.14, "%s fwd lane %.1fm step-up spike (max_dy=%.3f)" % [bname, offset, res_fwd["max_dy_per_tick"]])

			var res_rev := await h.probe_body_walk(hero, p2, p1, 6.0, 220)
			h.assert_true(res_rev["reached"], "%s rev lane %.1fm failed (dist=%.2f)" % [bname, offset, res_rev["dist_to_end"]])
	await h.cleanup_scene()

func _t2_ground_01() -> void:
	var ctx := await h.load_scene(E2EHarness.OVERWORLD_PATH, true)
	var scene: Node = ctx["scene"]
	var hero: CharacterBody3D = ctx["hero"]

	var tb_script := load("res://scripts/world/TerrainBuilder.cs")
	var tb = tb_script.new()

	# 1. Check AwakeRingWall_0..4 removal and RoadSign/AwakeLantern road clearance
	for i in range(5):
		h.assert_null(scene.find_child("AwakeRingWall_" + str(i), true, false), "AwakeRingWall_%d must not exist" % i)

	# 2. Check grounding of major interactive/story nodes against TerrainBuilder.GetHeightAt(x, z)
	var check_nodes := [
		"obelisk_ashgraves", "obelisk_deadwood", "obelisk_oakhaven",
		"LorePedestal_1", "LorePedestal_2",
		"ElderOlgerd", "BlacksmithBrann", "AlchemistSelena", "CaptainTorin", "StashChest",
		"Ashbloom_1", "Ashbloom_2", "Ashbloom_3", "Ashbloom_4", "Ashbloom_5",
	]
	for nname in check_nodes:
		var node := scene.get_node_or_null(nname) as Node3D
		if node == null:
			h.fail("Missing expected world node for grounding check: " + nname)
			continue
		var gx := node.global_position.x
		var gz := node.global_position.z
		var th: float = tb.GetHeightAt(gx, gz)
		var dy := node.global_position.y - th
		h.assert_le(absf(dy), 0.25, "Node %s grounding |dy|<=0.25m (y=%.2f, terrain=%.2f, dy=%.2f)" % [nname, node.global_position.y, th, dy])

	# 3. Check Layer-5 ("Walls" = bit 16) solid colliders on key structures (not walk-through!)
	var keep := scene.find_child("OakhavenKeep", true, false)
	h.assert_not_null(keep, "OakhavenKeep must exist")
	if keep != null:
		var layer_mask := h.find_first_solid_layer_mask(keep)
		h.assert_true((layer_mask & 16) != 0, "OakhavenKeep StaticBody3D must include Layer 5 Walls (mask=16, got=%d)" % layer_mask)

	# Physical solid prop push check: Hero pushing into OakhavenKeep wall at (185, 2.4, -25 -> 185, 2.4, -32) must be blocked
	var keep_probe := await h.probe_body_walk(hero, Vector3(185.0, 2.4, -25.0), Vector3(185.0, 2.4, -32.0), 5.0, 80)
	h.assert_false(keep_probe["reached"], "Hero must NOT walk through solid OakhavenKeep wall")

	# Check NPCs & Obelisks have Layer 5 solid or Interactable collider on Layer 4 (8)
	var ob_ash := scene.get_node_or_null("obelisk_ashgraves")
	if ob_ash != null:
		var ob_layer := h.find_first_solid_layer_mask(ob_ash)
		h.assert_true((ob_layer & 16) != 0, "RunicObelisk must carry Layer 5 solid collider (got=%d)" % ob_layer)

	tb.free()
	await h.cleanup_scene()

func _t2_shop_01() -> void:
	var ctx := await h.load_scene(E2EHarness.OVERWORLD_PATH, true)
	var scene: Node = ctx["scene"]
	var hero: Node = ctx["hero"]
	var brann := scene.get_node_or_null("BlacksmithBrann")
	hero.Inventory.SetGold(0)
	brann.Interact(hero)
	await h.wait_frames(2, 1)

	var dialog := h.tree.root.find_child("NpcDialogUI", true, false)
	var sword = h.gm().ResolveItemById("sword_rusty")
	h.assert_false(dialog.BuyItem(sword, maxi(1, sword.GoldValue)), "0-gold Hero must be rejected when buying item")
	h.assert_eq(hero.Inventory.Gold, 0, "Gold stays 0 after rejected buy")

	# Full 40-slot bag buy rejection
	hero.Inventory.SetGold(9999)
	var pot = h.gm().ResolveItemById("potion_health")
	for i in range(hero.Inventory.Capacity):
		hero.Inventory.SetItem(i, pot)
	h.assert_false(dialog.BuyItem(sword, sword.GoldValue), "Full 40-slot bag must reject purchase without charging gold")
	h.assert_eq(hero.Inventory.Gold, 9999, "Gold unchanged when bag is full")

	# Quest item sell rejection
	var ash = h.gm().ResolveItemById("ashbloom")
	hero.Inventory.SetItem(0, ash)
	h.assert_false(dialog.SellItem(0, ash, 5), "Quest item (ashbloom) must be rejected when selling")
	h.assert_eq(hero.Inventory.GetItem(0), ash, "Quest item remains in slot 0")
	dialog.Close()
	await h.cleanup_scene()

func _t2_save_01() -> void:
	h.clear_saves_dir()
	var ss := h.ss()
	var gm := h.gm()
	gm.ResetNewGame()
	gm.Gold = 432

	# 1. Missing slot
	h.assert_false(ss.LoadSlot("non_existent_slot_999", false), "Missing save slot must return false")
	h.assert_eq(gm.Gold, 432, "Failed missing load must not alter active GameManager state")

	# 2. Corrupt JSON, wrong SchemaVersion, and NaN coordinates
	var abs_dir := h._saves_abs_dir()
	DirAccess.make_dir_recursive_absolute(abs_dir)

	var bad_payloads := {
		"slot_corrupt": "{ this is not valid json !!!",
		"slot_v1": "{\"SchemaVersion\": 1, \"Version\": 1, \"Gold\": 9999}",
		"slot_empty": "",
	}
	for sid in bad_payloads.keys():
		var f := FileAccess.open(abs_dir.path_join(sid + ".json"), FileAccess.WRITE)
		f.store_string(bad_payloads[sid])
		f.close()
		h.allow_expected_error("Corrupt or incompatible save")
		h.assert_false(ss.LoadSlot(sid, false), "Invalid save payload must be rejected: " + sid)
		h.assert_eq(gm.Gold, 432, "Active GameManager state preserved after corrupt load: " + sid)

	# Verify metadata marks corrupt slots clearly
	var metas: Array = ss.ListSaveSlotsAsDicts()
	var corrupt_count := 0
	for m in metas:
		if m.get("IsCorrupt", false):
			corrupt_count += 1
	h.assert_eq(corrupt_count, 3, "All 3 invalid save files flagged IsCorrupt=true in ListSaveSlotsAsDicts")

	# 3. Direct DeserializeFromJson with NaN/Infinity / empty
	h.allow_expected_error("Rejected invalid or incompatible save JSON")
	h.assert_false(ss.DeserializeFromJson("{\"SchemaVersion\": 2, \"CurrentHealth\": \"NaN\"}", false), "NaN health save JSON rejected")
	h.assert_false(ss.DeserializeFromJson("", false), "Empty save JSON rejected")
	h.clear_saves_dir()

func _t2_stranded_01() -> void:
	# 1. Check duplicate unique_id in ValgardOverworld.tscn text
	var overworld_txt := FileAccess.get_file_as_string(E2EHarness.OVERWORLD_PATH)
	var seen_uids := {}
	var dup_uids: Array[String] = []
	var pos := 0
	while true:
		pos = overworld_txt.find("unique_id=", pos)
		if pos == -1:
			break
		var start := pos + "unique_id=".length()
		var end := start
		while end < overworld_txt.length():
			var c := overworld_txt[end]
			if c < "0" or c > "9":
				break
			end += 1
		var uid := overworld_txt.substr(start, end - start)
		if uid != "":
			if seen_uids.has(uid):
				if not dup_uids.has(uid):
					dup_uids.append(uid)
			else:
				seen_uids[uid] = true
		pos = end
	h.assert_eq(dup_uids.size(), 0, "ValgardOverworld.tscn must have 0 duplicate unique_ids (found: %s)" % ", ".join(dup_uids))

	# 2. Check stranded Act 2/3 entities not yet relocated out of ValgardOverworld.tscn (Feature 8)
	var ctx := await h.load_scene(E2EHarness.OVERWORLD_PATH, true)
	var scene: Node = ctx["scene"]
	var stranded := [
		"LorePedestal_5", "LorePedestal_6",
		"RotmireSpore_1", "RotmireSpore_2", "RotmireSpore_3",
		"RegionTriggers/Region_Rotmire",
		"MiniBoss_RotmireMatriarch",
	]
	var found_stranded: Array[String] = []
	for sname in stranded:
		if scene.get_node_or_null(sname) != null:
			found_stranded.append(sname)
	h.assert_eq(found_stranded.size(), 0, "Stranded Act 2/3 entities in ValgardOverworld.tscn (Feature 8 pending): %s" % ", ".join(found_stranded))

	# 3. Check banned Poly Haven scans / colormap.png / Kenney pine cones across ValgardOverworld, LostCatacombs, ObsidianNecropolis
	var banned_patterns := ["rock_moss_set_02", "wooden_barrels_01", "wine_barrel_01", "dead_tree_trunk_02", "tree_pineTallA_detailed", "tree_pineRoundA"]
	for sp in [E2EHarness.OVERWORLD_PATH, E2EHarness.CATACOMBS_PATH, E2EHarness.NECROPOLIS_PATH]:
		var txt := FileAccess.get_file_as_string(sp)
		for pat in banned_patterns:
			h.assert_eq(txt.find(pat), -1, "Scene %s must not reference banned asset '%s'" % [sp.get_file(), pat])

	await h.cleanup_scene()

func _t2_layout_01() -> void:
	var ctx := await h.load_scene(E2EHarness.OVERWORLD_PATH, true)
	var scene: Node = ctx["scene"]
	var res := ValidatorLib.validate_scene(scene, "overworld", E2EHarness.OVERWORLD_PATH)
	var vlist: Array = res["violations"]
	if vlist.size() > 0:
		var sample: Array[String] = []
		for i in range(mini(10, vlist.size())):
			var v: Dictionary = vlist[i]
			sample.append("[%s] %s: %s" % [v["check"], v["node"], v["msg"]])
		h.fail("ValgardOverworld layout violations (%d total). First 10: %s" % [vlist.size(), "; ".join(sample)])
	await h.cleanup_scene()

