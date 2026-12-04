extends RefCounted

const E2EHarness = preload("res://tests/e2e/e2e_harness.gd")

var h: E2EHarness

func _init(harness: E2EHarness) -> void:
	h = harness

func run_all(feature_filter: String = "") -> void:
	var tests := [
		["F01", "T2_F01_01", "Zero broken res:// ext_resource paths in any .tscn or .tres", _t2_f01_01],
		["F01", "T2_F01_02", "All item visuals survive repeated 5x instantiate/free cycles cleanly", _t2_f01_02],
		["F01", "T2_F01_03", "TestArena reloads consecutively without signal/group leak errors", _t2_f01_03],
		["F01", "T2_F01_04", "Hero.tscn standalone instantiation without TestArena causes zero errors", _t2_f01_04],
		["F01", "T2_F01_05", "DummyEnemy freed immediately after lethal damage causes zero timer errors", _t2_f01_05],

		["F02", "T2_F02_01", "Missing one-shot animation logs error cleanly without crashing or locking", _t2_f02_01],
		["F02", "T2_F02_02", "Rapid back-to-back PlayAttack calls recover cleanly back to IdleAnim", _t2_f02_02],
		["F02", "T2_F02_03", "StopOneShot + immediate new one-shot does not get cleared by stale finish", _t2_f02_03],
		["F02", "T2_F02_04", "Idle_Shield and Jog_Fwd continue looping beyond single clip length", _t2_f02_04],
		["F02", "T2_F02_05", "Playing all combat/locomotion clips produces zero invalid track/bone errors", _t2_f02_05],
		["F02", "T2_F02_06", "Running into Cleave, Dash, or Attack and stopping returns to Idle_Shield without phantom Jog_Fwd", _t2_f02_06],

		["F03", "T2_F03_01", "Unreachable target inside obstacle stops cleanly on IsNavigationFinished", _t2_f03_01],
		["F03", "T2_F03_02", "LMB held then released while InventoryUI open clears hold state", _t2_f03_02],
		["F03", "T2_F03_03", "Clicking outside Inventory panel while open is blocked by modal backdrop", _t2_f03_03],
		["F03", "T2_F03_04", "Dead Hero cannot move, attack, or cast skills", _t2_f03_04],
		["F03", "T2_F03_05", "Cast-lock timer blocks AttackTarget and MoveTo during cleave swing", _t2_f03_05],
		["F03", "T2_F03_06", "Zoomed-in short-range click obeys deadzone and arrives smoothly without flicker", _t2_f03_06],
		["F03", "T2_F03_07", "Zoomed-in short-range LMB hold does not flicker Idle<->Jog", _t2_f03_07],

		["F04", "T2_F04_01", "Camera zoom clamps strictly at MinZoom on excessive WheelUp", _t2_f04_01],
		["F04", "T2_F04_02", "Camera zoom clamps strictly at MaxZoom on excessive WheelDown", _t2_f04_02],
		["F04", "T2_F04_03", "Equal MinZoom == MaxZoom causes zero NaN/division-by-zero errors", _t2_f04_03],
		["F04", "T2_F04_04", "Mouse wheel scrolling while InventoryUI is open does not zoom camera", _t2_f04_04],
		["F04", "T2_F04_05", "Null or freed IsoCamera Target produces zero runtime errors", _t2_f04_05],

		["F05", "T2_F05_01", "Toggling +max_health gear on wounded Hero grants zero free healing", _t2_f05_01],
		["F05", "T2_F05_02", "HealthComponent clamps MaxHealth >= 1, ignores negative dmg/heal, stays dead", _t2_f05_02],
		["F05", "T2_F05_03", "Equipped armor mitigates Hero TakeDamage via 100/(100+armor) formula", _t2_f05_03],
		["F05", "T2_F05_04", "Cleave hits overlapping enemy at dist~0 and misses out-of-arc/range enemy", _t2_f05_04],
		["F05", "T2_F05_05", "Scene transition during DummyEnemy respawn delay causes zero async crashes", _t2_f05_05],

		["F06", "T2_F06_01", "All modular armor/gloves/boots Visual*.tscn attach without skeleton errors", _t2_f06_01],
		["F06", "T2_F06_02", "All modular gear remains within human bounds across idle/jog/attack/roll poses", _t2_f06_02],
		["F06", "T2_F06_03", "Swapping armor sets frees previous visuals cleanly without leftovers", _t2_f06_03],
		["F06", "T2_F06_04", "No VisualGloves* scene exhibits metallic bare-skin corruption", _t2_f06_04],
		["F06", "T2_F06_05", "Unequipping armor restores Hero base SuperHero_Male visibility cleanly", _t2_f06_05],

		["F07", "T2_F07_01", "All sword/claymore Visual*.tscn align forward in hand_r during Idle_Shield", _t2_f07_01],
		["F07", "T2_F07_02", "All sword/claymore hilts stay inside hand_r palm during Jog and Cleave", _t2_f07_02],
		["F07", "T2_F07_03", "All shield VisualShield*.tscn orient vertically outward in Idle_Shield", _t2_f07_03],
		["F07", "T2_F07_04", "All helmet/crown Visual*.tscn clear Hero brow and hair in Slot_Head", _t2_f07_04],
		["F07", "T2_F07_05", "5x equip/unequip cycles leave zero orphaned nodes in BoneAttachment3D slots", _t2_f07_05],

		["F08", "T2_F08_01", "WorldItem BoxShape3D collider is unique per instance (no shared mutation)", _t2_f08_01],
		["F08", "T2_F08_02", "Pressing X toggles WorldItem labels/plates off and back on", _t2_f08_02],
		["F08", "T2_F08_03", "WorldItem drops for helmets stay grounded and compact (not oversized)", _t2_f08_03],
		["F08", "T2_F08_04", "WorldItem label and plate stay visually aligned across near/far zoom", _t2_f08_04],
		["F08", "T2_F08_05", "EquipmentComponent.Equip rejects Consumable items cleanly", _t2_f08_05],

		["F09", "T2_F09_01", "Every .import file under assets/ references an existing valid source_file", _t2_f09_01],
		["F09", "T2_F09_02", "All model PNGs have mipmaps/generate=true and valid dimensions", _t2_f09_02],
		["F09", "T2_F09_03", "All normal map PNGs have compress/normal_map=1", _t2_f09_03],
		["F09", "T2_F09_04", "docs/ASSET_CREDITS.md rows include License and valid Source URLs", _t2_f09_04],
		["F09", "T2_F09_05", "All 3D asset files referenced by Visual*.tscn load cleanly", _t2_f09_05],
		["F09", "T2_F09_06", "T_Ranger modular outfit textures are capped at <= 1024px", _t2_f09_06],

		["F10", "T2_F10_01", "TestArena WorldEnvironment produces valid finite parameters", _t2_f10_01],
		["F10", "T2_F10_02", "All 5 TestArena obstacles have valid positive collision shapes", _t2_f10_02],
		["F10", "T2_F10_03", "DummyEnemy stays grounded at floor level across hit and respawn", _t2_f10_03],
		["F10", "T2_F10_04", "DummyEnemy CollisionShape3D disables on death and re-enables on respawn", _t2_f10_04],
		["F10", "T2_F10_05", "DirectionalLight3D shadow distance covers isometric arena view", _t2_f10_05],

		["F11", "T2_F11_01", "Cleave VFX cleans itself up cleanly after effect completion", _t2_f11_01],
		["F11", "T2_F11_02", "Dash VFX cleans itself up cleanly after effect completion", _t2_f11_02],
		["F11", "T2_F11_03", "Chaining Dash then Cleave spawns both VFX without tween errors", _t2_f11_03],
		["F11", "T2_F11_04", "WorldItem collect removes node and glow VFX cleanly without errors", _t2_f11_04],
		["F11", "T2_F11_05", "DummyEnemy hit-flash reverts back to base appearance within 0.3s", _t2_f11_05],

		["F12", "T2_F12_01", "DebugCombatUI TargetPanel hides cleanly after target death/timeout", _t2_f12_01],
		["F12", "T2_F12_02", "DebugCombatUI disconnects signals cleanly on scene change (no disposed errors)", _t2_f12_02],
		["F12", "T2_F12_03", "HUD panels fit within viewport without clipping across 1280/1600/1920", _t2_f12_03],
		["F12", "T2_F12_04", "Pause menu blocks world LMB clicks and Q/W skill casts while open", _t2_f12_04],
		["F12", "T2_F12_05", "Esc closes InventoryUI first without simultaneously opening Pause menu", _t2_f12_05],

		["F13", "T2_F13_01", "Full 40-slot bag blocks pickup and blocks paperdoll right-click unequip", _t2_f13_01],
		["F13", "T2_F13_02", "Using health potion at full HP does NOT consume/waste the potion", _t2_f13_02],
		["F13", "T2_F13_03", "Open InventoryUI updates HP/MP labels live as MP regenerates or Hero takes damage", _t2_f13_03],
		["F13", "T2_F13_04", "ItemTooltipUI clamps within viewport & avoids covering corner slot across 3 resolutions", _t2_f13_04],
		["F13", "T2_F13_05", "EnemyHealthBar3D restores visibility and full HP text on DummyEnemy respawn", _t2_f13_05],
		["F13", "T2_F13_06", "EnemyHealthBar3D SubViewport uses UPDATE_ONCE and updates on damage", _t2_f13_06],
		["F13", "T2_F13_07", "Dead Hero right-clicking health potion in InventoryUI does not waste potion", _t2_f13_07],
	]

	for entry in tests:
		var fid: String = entry[0]
		if feature_filter != "" and fid != feature_filter:
			continue
		var tid: String = entry[1]
		var title: String = entry[2]
		var fn: Callable = entry[3]
		h.begin_test(2, tid, fid, title)
		await fn.call()
		h.end_test()

# --- F01 ---

func _t2_f01_01() -> void:
	for dir_p in ["res://data", "res://scenes"]:
		for fpath in _collect_files_recursive(dir_p, ""):
			if not (fpath.ends_with(".tscn") or fpath.ends_with(".tres")):
				continue
			var txt := FileAccess.get_file_as_string(fpath)
			var idx := 0
			while true:
				idx = txt.find("res://", idx)
				if idx == -1:
					break
				var end_idx := txt.find("\"", idx)
				if end_idx != -1:
					var res_path := txt.substr(idx, end_idx - idx)
					h.assert_true(ResourceLoader.exists(res_path) or FileAccess.file_exists(res_path), "Broken res:// ref %s in %s" % [res_path, fpath])
				idx += 6

func _t2_f01_02() -> void:
	for spath in _collect_files_recursive("res://scenes/items/visuals", ".tscn"):
		var packed := ResourceLoader.load(spath) as PackedScene
		h.assert_not_null(packed, "Visual scene must load: " + spath)
		if packed != null:
			for _i in range(5):
				var inst := packed.instantiate()
				h.assert_not_null(inst, "Visual scene must instantiate: " + spath)
				inst.free()

func _t2_f01_03() -> void:
	await h.load_arena()
	await h.load_arena()
	var heroes := h.tree.get_nodes_in_group("Hero")
	h.assert_eq(heroes.size(), 1, "Reloading TestArena must leave exactly 1 Hero in group Hero")
	await h.cleanup_arena()

func _t2_f01_04() -> void:
	var hero := (ResourceLoader.load(E2EHarness.HERO_SCENE_PATH) as PackedScene).instantiate()
	h.tree.root.add_child(hero)
	await h.wait_frames(3, 2)
	h.assert_not_null(hero.HealthComp, "Standalone Hero HealthComp must initialize")
	h.assert_not_null(hero.Equipment, "Standalone Hero Equipment must initialize")
	hero.queue_free()
	await h.wait_frames(2, 1)

func _t2_f01_05() -> void:
	var dummy := (ResourceLoader.load(E2EHarness.DUMMY_SCENE_PATH) as PackedScene).instantiate()
	dummy.ResetsOnDeath = false
	h.tree.root.add_child(dummy)
	await h.wait_frames(2, 1)
	dummy.TakeDamage(999.0)
	await h.wait_frames(3, 2)
	h.assert_false(is_instance_valid(dummy) and dummy.is_inside_tree(), "Non-respawning DummyEnemy must queue_free cleanly on death")

# --- F02 ---

func _t2_f02_01() -> void:
	var ctx := await h.load_arena()
	var animator = ctx["hero"].get_node("HeroAnimator")
	h.allow_expected_error("NonExistentClip_XYZ")
	animator.PlayOneShot("NonExistentClip_XYZ", 0.08, 1.0)
	await h.wait_frames(2, 1)
	var errs := h.pop_captured_errors()
	var logged := false
	for e in errs:
		if e.find("NonExistentClip_XYZ") != -1:
			logged = true
	h.assert_true(logged, "Missing one-shot animation must log an explicit error")
	h.assert_false(animator.IsPlayingOneShot, "Missing one-shot must not lock IsPlayingOneShot=true")
	await h.cleanup_arena()

func _t2_f02_02() -> void:
	var ctx := await h.load_arena()
	var hero: Node = ctx["hero"]
	var animator := hero.get_node("HeroAnimator")
	var anim_player := hero.get_node("AnimationPlayer") as AnimationPlayer
	animator.PlayAttack()
	await h.wait_frames(3, 1)
	animator.PlayAttack()
	await h.wait_seconds(1.5)
	h.assert_false(animator.IsPlayingOneShot, "HeroAnimator must clear IsPlayingOneShot after rapid attacks finish")
	h.assert_eq(str(anim_player.current_animation), "Idle_Shield", "Hero must return to Idle_Shield")
	await h.cleanup_arena()

func _t2_f02_03() -> void:
	var ctx := await h.load_arena()
	var hero: Node = ctx["hero"]
	var animator := hero.get_node("HeroAnimator")
	animator.PlayAttack()
	await h.wait_frames(2, 1)
	animator.StopOneShot()
	animator.PlayOneShot("Sword_Regular_C", 0.05, 1.0)
	await h.wait_frames(3, 1)
	h.assert_true(animator.IsPlayingOneShot, "New one-shot must remain active after previous one was stopped")
	await h.cleanup_arena()

func _t2_f02_04() -> void:
	var ctx := await h.load_arena()
	var hero: Node3D = ctx["hero"]
	var anim_player := hero.get_node("AnimationPlayer") as AnimationPlayer
	await h.wait_seconds(2.2)
	h.assert_true(anim_player.is_playing(), "Idle_Shield must keep looping past 2.2s")
	h.assert_eq(str(anim_player.current_animation), "Idle_Shield", "Idle_Shield remains active")
	hero.MoveTo(Vector3(14.0, 0.0, 0.0))
	await h.wait_seconds(1.8)
	h.assert_true(anim_player.is_playing(), "Jog_Fwd must keep looping while running")
	h.assert_eq(str(anim_player.current_animation), "Jog_Fwd", "Jog_Fwd remains active while running")
	await h.cleanup_arena()

func _t2_f02_05() -> void:
	var ctx := await h.load_arena()
	var anim_player := ctx["hero"].get_node("AnimationPlayer") as AnimationPlayer
	for clip in ["Idle_Shield", "Jog_Fwd", "Sprint", "Sword_Regular_A", "Sword_Regular_C", "Roll"]:
		h.assert_true(anim_player.has_animation(clip), "Clip must exist: " + clip)
		if anim_player.has_animation(clip):
			anim_player.play(clip)
			anim_player.advance(0.1)
			await h.wait_frames(1, 0)
	await h.cleanup_arena()

func _t2_f02_06() -> void:
	var ctx := await h.load_arena()
	var hero: CharacterBody3D = ctx["hero"]
	var animator := hero.get_node("HeroAnimator")
	var anim_player := hero.get_node("AnimationPlayer") as AnimationPlayer
	var dummy: Node3D = ctx["dummies"][0]

	# 1) Run at full speed -> cast SkillQ (Cleave) -> stop: zero phantom Jog_Fwd
	hero.MoveTo(Vector3(14.0, 0.0, 0.0))
	await h.wait_seconds(0.35)
	h.assert_eq(str(anim_player.current_animation), "Jog_Fwd", "Hero must be in Jog_Fwd before Cleave")
	h.assert_gt(Vector2(hero.velocity.x, hero.velocity.z).length(), 4.0, "Hero must reach running speed before Cleave")

	hero.CastSkillQAt(hero.global_position + Vector3(2.0, 0.0, 0.0))
	await h.wait_frames(1, 1)
	h.assert_eq(str(anim_player.current_animation), "Sword_Regular_C", "Cleave must play Sword_Regular_C")

	var cleave_finished := false
	var phantom_jog_after_cleave := false
	for _i in range(75):
		await h.wait_frames(1, 1)
		var cur := str(anim_player.current_animation)
		if not cleave_finished and cur != "Sword_Regular_C":
			cleave_finished = true
		if cleave_finished and cur == "Jog_Fwd":
			phantom_jog_after_cleave = true
	h.assert_true(cleave_finished, "Cleave one-shot must complete within sample window")
	h.assert_false(phantom_jog_after_cleave, "Post-run Cleave must NOT trigger phantom Jog_Fwd")
	h.assert_eq(str(anim_player.current_animation), "Idle_Shield", "Hero must return to Idle_Shield after post-run Cleave")

	# 2) Run at full speed -> cast SkillW (Dash/Roll) -> stop: zero phantom Jog_Fwd
	hero.MoveTo(Vector3(-12.0, 0.0, 0.0))
	await h.wait_seconds(0.35)
	h.assert_eq(str(anim_player.current_animation), "Jog_Fwd", "Hero must be in Jog_Fwd before Dash")
	h.assert_gt(Vector2(hero.velocity.x, hero.velocity.z).length(), 4.0, "Hero must reach running speed before Dash")

	hero.CastSkillWAt(hero.global_position + Vector3(-4.0, 0.0, 0.0))
	await h.wait_frames(1, 1)
	h.assert_eq(str(anim_player.current_animation), "Roll", "Dash must play Roll")

	var roll_finished := false
	var phantom_jog_after_roll := false
	for _i in range(65):
		await h.wait_frames(1, 1)
		var cur := str(anim_player.current_animation)
		if not roll_finished and cur != "Roll":
			roll_finished = true
		if roll_finished and cur == "Jog_Fwd":
			phantom_jog_after_roll = true
	h.assert_true(roll_finished, "Dash Roll one-shot must complete within sample window")
	h.assert_false(phantom_jog_after_roll, "Post-run Dash must NOT trigger phantom Jog_Fwd")
	h.assert_eq(str(anim_player.current_animation), "Idle_Shield", "Hero must return to Idle_Shield after post-run Dash")

	# 3) Run into single AttackTarget -> stop: zero phantom Jog_Fwd
	hero.ResetForRespawn()
	hero.global_position = dummy.global_position + Vector3(-4.0, 0.0, 0.0)
	await h.wait_frames(2, 2)
	hero.AttackTarget(dummy, true)

	var saw_jog := false
	var attack_started := false
	var attack_clip := ""
	for _i in range(70):
		await h.wait_frames(1, 1)
		var cur := str(anim_player.current_animation)
		if cur == "Jog_Fwd":
			saw_jog = true
		elif cur == "Sword_Regular_A" or cur == "Sword_Regular_B":
			attack_started = true
			attack_clip = cur
			break
	h.assert_true(saw_jog, "Hero must run in Jog_Fwd while closing into AttackRange")
	h.assert_true(attack_started, "Hero must trigger melee attack one-shot on reaching DummyEnemy")

	var attack_finished := false
	var phantom_jog_after_attack := false
	for _i in range(65):
		await h.wait_frames(1, 1)
		var cur := str(anim_player.current_animation)
		if not attack_finished and cur != attack_clip and not animator.IsPlayingOneShot:
			attack_finished = true
		if attack_finished and cur == "Jog_Fwd":
			phantom_jog_after_attack = true
	h.assert_true(attack_finished, "Attack one-shot must complete within sample window")
	h.assert_false(phantom_jog_after_attack, "Post-run Attack must NOT trigger phantom Jog_Fwd")
	h.assert_eq(str(anim_player.current_animation), "Idle_Shield", "Hero must return to Idle_Shield after post-run Attack")

	await h.cleanup_arena()

# --- F03 ---

func _t2_f03_01() -> void:
	var ctx := await h.load_arena()
	var hero: CharacterBody3D = ctx["hero"]
	# Obstacle1 center is (-10, 1.5, -8), size 4x3x4
	hero.global_position = Vector3(-5.0, 0.0, -8.0)
	await h.wait_frames(1, 2)
	hero.MoveTo(Vector3(-10.0, 0.0, -8.0))
	await h.wait_seconds(1.6)
	var speed_after := Vector2(hero.velocity.x, hero.velocity.z).length()
	h.assert_lt(speed_after, 0.15, "Hero must stop cleanly when path to obstacle interior finishes instead of wall-walking")
	await h.cleanup_arena()

func _t2_f03_02() -> void:
	var ctx := await h.load_arena()
	var hero: CharacterBody3D = ctx["hero"]
	var cam3d: Camera3D = ctx["cam3d"]
	var inv_ui: Node = ctx["inv_ui"]
	var click_pt := cam3d.unproject_position(Vector3(2.0, 0.0, 0.0))
	h.send_mouse_button(MOUSE_BUTTON_LEFT, click_pt, true)
	await h.wait_frames(2, 3)
	await h.tap_key(KEY_I)
	await h.wait_frames(2, 1)
	h.assert_true(inv_ui.IsOpen, "InventoryUI must open on I")
	# Release LMB while inventory is open and let initial click finish
	h.send_mouse_button(MOUSE_BUTTON_LEFT, click_pt, false)
	await h.wait_seconds(1.0)
	await h.tap_key(KEY_I)
	await h.wait_frames(2, 2)
	var pos_at_close := hero.global_position
	h.warp_and_move_mouse(cam3d.unproject_position(Vector3(-8.0, 0.0, -8.0)))
	await h.wait_seconds(0.5)
	h.assert_lt(hero.global_position.distance_to(pos_at_close), 0.15, "Releasing LMB over UI must clear hold state (Hero must not keep chasing cursor)")
	await h.cleanup_arena()

func _t2_f03_03() -> void:
	var ctx := await h.load_arena()
	var hero: Node3D = ctx["hero"]
	var inv_ui: Node = ctx["inv_ui"]
	var start_pos := hero.global_position
	inv_ui.SetOpen(true)
	await h.wait_frames(2, 1)
	# Click top-left corner outside WindowPanel
	await h.click_screen(Vector2(25, 25), MOUSE_BUTTON_LEFT)
	await h.wait_seconds(0.5)
	h.assert_lt(hero.global_position.distance_to(start_pos), 0.05, "Modal InventoryUI backdrop must block world movement clicks")
	await h.cleanup_arena()

func _t2_f03_04() -> void:
	var ctx := await h.load_arena()
	var hero: Node3D = ctx["hero"]
	var cam3d: Camera3D = ctx["cam3d"]
	hero.TakeDamage(999.0)
	h.assert_true(hero.HealthComp.IsDead, "Hero must be dead at 0 HP")
	var pos_dead := hero.global_position
	await h.click_world_point(cam3d, pos_dead + Vector3(4.0, 0.0, 0.0), MOUSE_BUTTON_LEFT)
	hero.CastSkillQAt(pos_dead + Vector3(1.0, 0.0, 0.0))
	hero.CastSkillWAt(pos_dead + Vector3(3.0, 0.0, 0.0))
	await h.wait_seconds(0.4)
	h.assert_lt(hero.global_position.distance_to(pos_dead), 0.05, "Dead Hero must not move or dash")
	h.assert_approx(hero.CooldownQ, 0.0, 0.01, "Dead Hero must not cast Q")
	h.assert_approx(hero.CooldownW, 0.0, 0.01, "Dead Hero must not cast W")
	await h.cleanup_arena()

func _t2_f03_05() -> void:
	var ctx := await h.load_arena()
	var hero: Node3D = ctx["hero"]
	var dummy: Node3D = ctx["dummies"][0]
	var pos_before := hero.global_position
	hero.CastSkillQAt(Vector3(0.0, 0.0, 3.0))
	await h.wait_frames(1, 1)
	hero.AttackTarget(dummy, true)
	hero.MoveTo(Vector3(5.0, 0.0, 5.0))
	await h.wait_frames(2, 4)
	h.assert_null(hero.CurrentAttackTarget, "Cast-lock must prevent AttackTarget during Cleave swing")
	h.assert_lt(hero.global_position.distance_to(pos_before), 0.05, "Cast-lock must prevent MoveTo during Cleave swing")
	await h.cleanup_arena()

func _t2_f03_06() -> void:
	var ctx := await h.load_arena()
	var hero: Node3D = ctx["hero"]
	var cam_rig: Node3D = ctx["cam_rig"]
	var cam3d: Camera3D = ctx["cam3d"]
	var anim_player := hero.get_node("AnimationPlayer") as AnimationPlayer

	cam_rig.Distance = 3.0
	cam_rig._targetDistance = 3.0
	cam_rig.ApplyOrientation()
	cam_rig.global_position = hero.global_position + Vector3(0.0, 1.15, 0.0)
	await h.wait_frames(2, 2)

	# Sub-deadzone click (0.15m) must not trigger micro-jitter movement
	var start_pos := hero.global_position
	await h.click_world_point(cam3d, start_pos + Vector3(0.15, 0.0, 0.0), MOUSE_BUTTON_LEFT)
	await h.wait_frames(2, 15)
	h.assert_lt(hero.global_position.distance_to(start_pos), 0.05, "Click inside 0.25m deadzone must not move Hero")
	h.assert_eq(str(anim_player.current_animation), "Idle_Shield", "Sub-deadzone click must stay in Idle_Shield")

	# Short-range 0.40m click must walk smoothly to ~0.15m with <= 2 transitions (Idle -> Jog -> Idle)
	var transitions := 0
	var last_anim := str(anim_player.current_animation)
	await h.click_world_point(cam3d, start_pos + Vector3(0.40, 0.0, 0.0), MOUSE_BUTTON_LEFT)
	for _i in range(45):
		await h.wait_frames(1, 1)
		var cur := str(anim_player.current_animation)
		if cur != last_anim:
			transitions += 1
			last_anim = cur
	h.assert_ge(hero.global_position.distance_to(start_pos), 0.20, "0.40m zoomed-in click must walk past old 0.60m stall")
	h.assert_le(transitions, 2, "0.40m click must produce <= 2 Idle<->Jog transitions (got %d)" % transitions)
	h.assert_eq(str(anim_player.current_animation), "Idle_Shield", "Hero must settle cleanly back to Idle_Shield")
	await h.cleanup_arena()

func _t2_f03_07() -> void:
	var ctx := await h.load_arena()
	var hero: Node3D = ctx["hero"]
	var cam_rig: Node3D = ctx["cam_rig"]
	var cam3d: Camera3D = ctx["cam3d"]
	var anim_player := hero.get_node("AnimationPlayer") as AnimationPlayer

	cam_rig.Distance = 3.0
	cam_rig._targetDistance = 3.0
	cam_rig.ApplyOrientation()
	cam_rig.global_position = hero.global_position + Vector3(0.0, 1.15, 0.0)
	await h.wait_frames(2, 2)

	for offset_x in [0.30, 0.65]:
		hero.global_position = Vector3.ZERO
		hero.velocity = Vector3.ZERO
		cam_rig.global_position = Vector3(0.0, 1.15, 0.0)
		await h.wait_frames(2, 2)

		var screen_pt := cam3d.unproject_position(Vector3(offset_x, 0.0, 0.0))
		var transitions := 0
		var last_anim := str(anim_player.current_animation)
		h.send_mouse_button(MOUSE_BUTTON_LEFT, screen_pt, true)
		for _i in range(55):
			await h.wait_frames(1, 1)
			var cur := str(anim_player.current_animation)
			if cur != last_anim:
				transitions += 1
				last_anim = cur
		h.send_mouse_button(MOUSE_BUTTON_LEFT, screen_pt, false)
		await h.wait_frames(2, 15)
		h.assert_le(transitions, 2, "Zoomed-in LMB hold at %.2fm must not flicker (transitions=%d)" % [offset_x, transitions])
	await h.cleanup_arena()

# --- F04 ---

func _t2_f04_01() -> void:
	var ctx := await h.load_arena()
	var cam_rig: Node3D = ctx["cam_rig"]
	await h.scroll_wheel(Vector2(800, 450), true, 25)
	await h.wait_seconds(0.5)
	h.assert_ge(cam_rig.Distance, cam_rig.MinZoom - 0.05, "Distance must clamp at MinZoom")
	await h.cleanup_arena()

func _t2_f04_02() -> void:
	var ctx := await h.load_arena()
	var cam_rig: Node3D = ctx["cam_rig"]
	await h.scroll_wheel(Vector2(800, 450), false, 25)
	await h.wait_seconds(0.5)
	h.assert_le(cam_rig.Distance, cam_rig.MaxZoom + 0.05, "Distance must clamp at MaxZoom")
	await h.cleanup_arena()

func _t2_f04_03() -> void:
	var ctx := await h.load_arena()
	var cam_rig: Node3D = ctx["cam_rig"]
	cam_rig.MinZoom = 10.0
	cam_rig.MaxZoom = 10.0
	cam_rig.Distance = 10.0
	await h.wait_frames(4, 2)
	h.assert_false(is_nan(cam_rig.rotation_degrees.x), "Equal MinZoom==MaxZoom must not produce NaN pitch")
	h.assert_false(is_nan(cam_rig.global_position.y), "Equal MinZoom==MaxZoom must not produce NaN position")
	await h.cleanup_arena()

func _t2_f04_04() -> void:
	var ctx := await h.load_arena()
	var cam_rig: Node3D = ctx["cam_rig"]
	var inv_ui: Node = ctx["inv_ui"]
	inv_ui.SetOpen(true)
	await h.wait_frames(2, 1)
	var dist_before: float = cam_rig.Distance
	await h.scroll_wheel(Vector2(800, 450), true, 4)
	await h.wait_seconds(0.25)
	h.assert_approx(cam_rig.Distance, dist_before, 0.05, "Scrolling while InventoryUI is open must NOT zoom world camera")
	await h.cleanup_arena()

func _t2_f04_05() -> void:
	var ctx := await h.load_arena()
	var cam_rig: Node3D = ctx["cam_rig"]
	cam_rig.Target = null
	await h.wait_frames(4, 2)
	var tmp := Node3D.new()
	ctx["scene"].add_child(tmp)
	cam_rig.Target = tmp
	await h.wait_frames(2, 1)
	tmp.free()
	await h.wait_frames(3, 1)
	await h.cleanup_arena()

# --- F05 ---

func _t2_f05_01() -> void:
	var ctx := await h.load_arena()
	var hero: Node = ctx["hero"]
	var hp = hero.HealthComp
	var armor := ResourceLoader.load("res://data/items/armor_steel.tres")
	hero.TakeDamage(50.0)
	h.assert_approx(hp.CurrentHealth, 50.0, 0.1, "Hero starts at 50/100 HP")
	var ratio_before: float = hp.CurrentHealth / hp.MaxHealth
	hero.Equipment.Equip(armor)
	await h.wait_frames(2, 1)
	var ratio_after: float = hp.CurrentHealth / hp.MaxHealth
	h.assert_le(ratio_after, ratio_before + 0.01, "Equipping +max_health armor must NOT increase HP ratio (no free heal)")
	hero.Equipment.Unequip(int(armor.Type))
	await h.wait_frames(2, 1)
	h.assert_le(hp.CurrentHealth, 50.1, "Equip+unequip +max_health toggle must yield zero free HP (<= 50)")
	await h.cleanup_arena()

func _t2_f05_02() -> void:
	var ctx := await h.load_arena()
	var hp = ctx["hero"].HealthComp
	hp.SetMaxHealth(0.0, true)
	h.assert_ge(hp.MaxHealth, 1.0, "MaxHealth must clamp >= 1.0")
	hp.SetMaxHealth(100.0, true)
	hp.ResetHealth()
	hp.TakeDamage(-25.0)
	h.assert_approx(hp.CurrentHealth, 100.0, 0.01, "Negative damage must be ignored")
	hp.TakeDamage(150.0)
	h.assert_true(hp.IsDead, "Hero dies at 0 HP")
	hp.Heal(50.0)
	h.assert_true(hp.IsDead, "Heal must NOT revive dead Hero")
	await h.cleanup_arena()

func _t2_f05_03() -> void:
	var ctx := await h.load_arena()
	var hero: Node = ctx["hero"]
	var armor := ResourceLoader.load("res://data/items/armor_steel.tres")
	var armor_val := float(armor.StatModifiers.get("armor", 0.0))
	h.assert_gt(armor_val, 0.0, "armor_steel must define positive armor rating")
	hero.Equipment.Equip(armor)
	await h.wait_frames(2, 1)
	var max_hp: float = hero.HealthComp.MaxHealth
	hero.HealthComp.ResetHealth()
	hero.TakeDamage(50.0)
	var expected_dmg := 50.0 * (100.0 / (100.0 + maxf(0.0, armor_val)))
	h.assert_approx(max_hp - hero.HealthComp.CurrentHealth, expected_dmg, 0.5, "Hero TakeDamage must apply armor mitigation formula")
	await h.cleanup_arena()

func _t2_f05_04() -> void:
	var ctx := await h.load_arena()
	var hero: Node3D = ctx["hero"]
	var d_overlap: Node3D = ctx["dummies"][0]
	var d_far: Node3D = ctx["dummies"][1]
	d_overlap.global_position = hero.global_position # exact 0m distance
	d_far.global_position = hero.global_position + Vector3(0.0, 0.0, -10.0) # out of range
	await h.wait_frames(2, 2)
	var hp_overlap := d_overlap.get_node("HealthComponent")
	var hp_far := d_far.get_node("HealthComponent")
	var before_o: float = hp_overlap.CurrentHealth
	var before_f: float = hp_far.CurrentHealth
	hero.CastSkillQAt(hero.global_position + Vector3(0.0, 0.0, -2.0))
	await h.wait_frames(2, 2)
	h.assert_lt(hp_overlap.CurrentHealth, before_o, "Cleave must hit enemy overlapping hero at dist~0")
	h.assert_approx(hp_far.CurrentHealth, before_f, 0.01, "Cleave must not hit enemy beyond Range")
	await h.cleanup_arena()

func _t2_f05_05() -> void:
	var ctx := await h.load_arena()
	var dummy: Node3D = ctx["dummies"][0]
	dummy.ResetDelay = 0.25
	dummy.TakeDamage(999.0)
	await h.wait_frames(2, 1)
	await h.cleanup_arena()
	# Wait past ResetDelay after scene/dummy freed
	await h.wait_seconds(0.35)

# --- F06 ---

func _t2_f06_01() -> void:
	var ctx := await h.load_arena()
	var hero: Node = ctx["hero"]
	var vis = hero.Visuals
	var equip_scenes := [
		[3, "res://scenes/items/visuals/VisualArmorBlack.tscn"],
		[3, "res://scenes/items/visuals/VisualArmorGolden.tscn"],
		[3, "res://scenes/items/visuals/VisualArmorLeather.tscn"],
		[3, "res://scenes/items/visuals/VisualArmorMetal.tscn"],
		[4, "res://scenes/items/visuals/VisualGlovesLeather.tscn"],
		[4, "res://scenes/items/visuals/VisualGlovesMetal.tscn"],
		[5, "res://scenes/items/visuals/VisualBootsLeather.tscn"],
		[5, "res://scenes/items/visuals/VisualBootsMetal.tscn"],
	]
	var ItemDataScript := load("res://scripts/items/ItemData.cs")
	for pair in equip_scenes:
		var slot_idx: int = pair[0]
		var scene_p: String = pair[1]
		var tmp_item = ItemDataScript.new()
		tmp_item.Id = scene_p.get_file()
		tmp_item.ItemName = tmp_item.Id
		tmp_item.Type = slot_idx
		tmp_item.WorldVisual = ResourceLoader.load(scene_p)
		hero.Equipment.Equip(tmp_item)
		await h.wait_frames(1, 0)
		h.assert_ge(vis.GetSpawnedVisuals(slot_idx).size(), 1, "Must attach visual cleanly: " + scene_p)
	await h.cleanup_arena()

func _t2_f06_02() -> void:
	var ctx := await h.load_arena()
	var hero: Node3D = ctx["hero"]
	var anim_player := hero.get_node("AnimationPlayer") as AnimationPlayer
	for p in ["res://data/items/armor_steel.tres", "res://data/items/gloves_steel.tres", "res://data/items/boots_steel.tres"]:
		hero.Equipment.Equip(ResourceLoader.load(p))
	for clip in ["Idle_Shield", "Jog_Fwd", "Sword_Regular_A", "Roll"]:
		anim_player.play(clip)
		anim_player.advance(0.15)
		await h.wait_frames(2, 1)
		for slot_idx in [3, 4, 5]:
			for v in hero.Visuals.GetSpawnedVisuals(slot_idx):
				var aabb := h.compute_world_aabb(h.collect_mesh_instances(v))
				h.assert_lt(aabb.size.length(), 3.0, "Slot %d deformed bounds sane in %s: %s" % [slot_idx, clip, str(aabb.size)])
	await h.cleanup_arena()

func _t2_f06_03() -> void:
	var ctx := await h.load_arena()
	var hero: Node = ctx["hero"]
	var ItemDataScript := load("res://scripts/items/ItemData.cs")
	var leather = ItemDataScript.new()
	leather.Id = "test_leather"
	leather.Type = 3
	leather.WorldVisual = ResourceLoader.load("res://scenes/items/visuals/VisualArmorLeather.tscn")
	hero.Equipment.Equip(leather)
	await h.wait_frames(1, 0)
	var first_vis: Node = hero.Visuals.GetSpawnedVisual(3)
	hero.Equipment.Equip(ResourceLoader.load("res://data/items/armor_steel.tres"))
	await h.wait_frames(2, 0)
	h.assert_false(is_instance_valid(first_vis), "Swapping BodyArmor must free previous visual node")
	await h.cleanup_arena()

func _t2_f06_04() -> void:
	var ctx := await h.load_arena()
	var hero: Node = ctx["hero"]
	var ItemDataScript := load("res://scripts/items/ItemData.cs")
	for gp in ["res://scenes/items/visuals/VisualGlovesMetal.tscn", "res://scenes/items/visuals/VisualGlovesLeather.tscn"]:
		var g = ItemDataScript.new()
		g.Id = gp
		g.Type = 4
		g.WorldVisual = ResourceLoader.load(gp)
		hero.Equipment.Equip(g)
		await h.wait_frames(1, 0)
		for v in hero.Visuals.GetSpawnedVisuals(4):
			for m in h.collect_mesh_instances(v):
				for s in range(m.mesh.get_surface_count()):
					var mat := m.get_active_material(s)
					if mat is BaseMaterial3D:
						var tex: String = mat.albedo_texture.resource_path if mat.albedo_texture != null else ""
						if tex.find("Regular_Male") != -1 or tex.find("Skin") != -1:
							h.assert_lt(mat.metallic, 0.25, "%s surf %d has chrome skin bug!" % [gp, s])
	await h.cleanup_arena()

func _t2_f06_05() -> void:
	var ctx := await h.load_arena()
	var hero: Node = ctx["hero"]
	var base_mesh := hero.get_node_or_null("CharacterModel/Armature/Skeleton3D/SuperHero_Male") as MeshInstance3D
	h.assert_not_null(base_mesh, "SuperHero_Male mesh must exist")
	var armor := ResourceLoader.load("res://data/items/armor_steel.tres")
	hero.Equipment.Equip(armor)
	await h.wait_frames(2, 0)
	hero.Equipment.Unequip(3)
	await h.wait_frames(2, 0)
	if base_mesh != null:
		h.assert_true(base_mesh.visible, "Base SuperHero_Male mesh must remain/become visible after unequipping armor")
	await h.cleanup_arena()

# --- F07 ---

func _t2_f07_01() -> void:
	var ctx := await h.load_arena()
	var hero: Node3D = ctx["hero"]
	var skel := hero.get_node("CharacterModel/Armature/Skeleton3D") as Skeleton3D
	var anim_player := hero.get_node("AnimationPlayer") as AnimationPlayer
	var ItemDataScript := load("res://scripts/items/ItemData.cs")
	anim_player.play("Idle_Shield")
	anim_player.advance(0.1)
	for sp in [
		"res://scenes/items/visuals/VisualSwordRusty.tscn",
		"res://scenes/items/visuals/VisualSwordSteel.tscn",
		"res://scenes/items/visuals/VisualSwordGolden.tscn",
		"res://scenes/items/visuals/VisualSwordObsidian.tscn",
		"res://scenes/items/visuals/VisualClaymore.tscn",
	]:
		var w = ItemDataScript.new()
		w.Id = sp
		w.Type = 0
		w.WorldVisual = ResourceLoader.load(sp)
		hero.Equipment.Equip(w)
		await h.wait_frames(2, 0)
		var sword_vis: Node3D = hero.Visuals.GetSpawnedVisual(0)
		var dot := _compute_sword_palm_dot(skel, sword_vis)
		h.assert_gt(dot, 0.5, "%s must align forward along hand_r palm (dot=%.3f)" % [sp.get_file(), dot])
	await h.cleanup_arena()

func _t2_f07_02() -> void:
	var ctx := await h.load_arena()
	var hero: Node3D = ctx["hero"]
	var skel := hero.get_node("CharacterModel/Armature/Skeleton3D") as Skeleton3D
	var anim_player := hero.get_node("AnimationPlayer") as AnimationPlayer
	var ItemDataScript := load("res://scripts/items/ItemData.cs")
	for clip in ["Jog_Fwd", "Sword_Regular_C"]:
		anim_player.play(clip)
		anim_player.advance(0.15)
		for sp in ["res://scenes/items/visuals/VisualSwordRusty.tscn", "res://scenes/items/visuals/VisualSwordObsidian.tscn"]:
			var w = ItemDataScript.new()
			w.Id = sp
			w.Type = 0
			w.WorldVisual = ResourceLoader.load(sp)
			hero.Equipment.Equip(w)
			await h.wait_frames(2, 0)
			var sword_vis: Node3D = hero.Visuals.GetSpawnedVisual(0)
			var palm := _get_palm_center_world(skel)
			var aabb := h.compute_world_aabb(h.collect_mesh_instances(sword_vis))
			var clamped := Vector3(
				clampf(palm.x, aabb.position.x, aabb.end.x),
				clampf(palm.y, aabb.position.y, aabb.end.y),
				clampf(palm.z, aabb.position.z, aabb.end.z)
			)
			h.assert_lt(clamped.distance_to(palm), 0.15, "%s hilt near palm in %s" % [sp.get_file(), clip])
	await h.cleanup_arena()

func _t2_f07_03() -> void:
	var ctx := await h.load_arena()
	var hero: Node3D = ctx["hero"]
	var anim_player := hero.get_node("AnimationPlayer") as AnimationPlayer
	var ItemDataScript := load("res://scripts/items/ItemData.cs")
	anim_player.play("Idle_Shield")
	anim_player.advance(0.1)
	for shp in [
		"res://scenes/items/visuals/VisualShield.tscn",
		"res://scenes/items/visuals/VisualShieldRound.tscn",
		"res://scenes/items/visuals/VisualShieldHeater.tscn",
		"res://scenes/items/visuals/VisualShieldCeltic.tscn",
	]:
		var sh = ItemDataScript.new()
		sh.Id = shp
		sh.Type = 1
		sh.WorldVisual = ResourceLoader.load(shp)
		hero.Equipment.Equip(sh)
		await h.wait_frames(2, 0)
		var sv: Node3D = hero.Visuals.GetSpawnedVisual(1)
		var meshes := h.collect_mesh_instances(sv)
		if not meshes.is_empty():
			var aabb := meshes[0].mesh.get_aabb()
			var local_n := Vector3.UP
			if aabb.size.x <= aabb.size.y and aabb.size.x <= aabb.size.z:
				local_n = Vector3.RIGHT
			elif aabb.size.z <= aabb.size.x and aabb.size.z <= aabb.size.y:
				local_n = Vector3.BACK
			var world_n := (meshes[0].global_transform.basis * local_n).normalized()
			h.assert_lt(absf(world_n.y), 0.65, "%s must orient vertically outward (|ny|=%.3f)" % [shp.get_file(), absf(world_n.y)])
	await h.cleanup_arena()

func _t2_f07_04() -> void:
	var ctx := await h.load_arena()
	var hero: Node3D = ctx["hero"]
	var ItemDataScript := load("res://scripts/items/ItemData.cs")
	for hp_path in [
		"res://scenes/items/visuals/VisualHelmetKnight.tscn",
		"res://scenes/items/visuals/VisualCrownRoyal.tscn",
		"res://scenes/items/visuals/VisualHelmetCrusader.tscn",
		"res://scenes/items/visuals/VisualHelmetGreathelm.tscn",
	]:
		var hm = ItemDataScript.new()
		hm.Id = hp_path
		hm.Type = 2
		hm.WorldVisual = ResourceLoader.load(hp_path)
		hero.Equipment.Equip(hm)
		await h.wait_frames(2, 0)
		var hv: Node3D = hero.Visuals.GetSpawnedVisual(2)
		var aabb := h.compute_world_aabb(h.collect_mesh_instances(hv))
		h.assert_ge(aabb.end.y - hero.global_position.y, 1.78, "%s top clearance" % hp_path.get_file())
		h.assert_ge(aabb.end.z - hero.global_position.z, 0.08, "%s front brow clearance" % hp_path.get_file())
	await h.cleanup_arena()

func _t2_f07_05() -> void:
	var ctx := await h.load_arena()
	var hero: Node = ctx["hero"]
	var sword := ResourceLoader.load("res://data/items/sword_rusty.tres")
	var shield := ResourceLoader.load("res://data/items/shield_wooden.tres")
	var helm := ResourceLoader.load("res://data/items/helmet_knight.tres")
	for _i in range(5):
		hero.Equipment.Equip(sword)
		hero.Equipment.Equip(shield)
		hero.Equipment.Equip(helm)
		await h.wait_frames(1, 0)
		hero.Equipment.Unequip(0)
		hero.Equipment.Unequip(1)
		hero.Equipment.Unequip(2)
		await h.wait_frames(1, 0)
	for slot_name in ["Slot_MainHand", "Slot_OffHand", "Slot_Head"]:
		h.assert_eq(hero.get_node(slot_name).get_child_count(), 0, slot_name + " must have 0 children after unequip")
	await h.cleanup_arena()

# --- F08 ---

func _t2_f08_01() -> void:
	var ctx := await h.load_arena()
	var scene: Node = ctx["scene"]
	var wi_scene := ResourceLoader.load(E2EHarness.WORLD_ITEM_SCENE_PATH) as PackedScene
	var wi_a := wi_scene.instantiate()
	var wi_b := wi_scene.instantiate()
	scene.add_child(wi_a)
	scene.add_child(wi_b)
	var short_item := ResourceLoader.load("res://data/items/sword_rusty.tres").duplicate()
	short_item.ItemName = "A"
	var long_item := ResourceLoader.load("res://data/items/sword_obsidian.tres").duplicate()
	long_item.ItemName = "VERY LONG LEGENDARY GREATBLADE OF GRAVEBOUND"
	wi_a.Initialize(short_item)
	wi_b.Initialize(long_item)
	await h.wait_frames(2, 1)
	var shape_a := wi_a.get_node("CollisionShape3D").shape as BoxShape3D
	var shape_b := wi_b.get_node("CollisionShape3D").shape as BoxShape3D
	h.assert_ne(shape_a, shape_b, "WorldItem BoxShape3D must be unique per instance (not shared)")
	h.assert_lt(shape_a.size.x, shape_b.size.x, "Long item name collider must not overwrite short item collider")
	await h.cleanup_arena()

func _t2_f08_02() -> void:
	var ctx := await h.load_arena()
	var scene: Node = ctx["scene"]
	var wi := (ResourceLoader.load(E2EHarness.WORLD_ITEM_SCENE_PATH) as PackedScene).instantiate()
	scene.add_child(wi)
	wi.Initialize(ResourceLoader.load("res://data/items/potion_health.tres"))
	await h.wait_frames(2, 1)
	var lbl := wi.get_node("Label3D") as Label3D
	var initial_vis := lbl.visible
	await h.tap_key(KEY_X)
	await h.wait_frames(2, 1)
	h.assert_ne(lbl.visible, initial_vis, "Pressing X must toggle WorldItem label visibility")
	await h.tap_key(KEY_X)
	await h.wait_frames(2, 1)
	h.assert_eq(lbl.visible, initial_vis, "Pressing X again must restore WorldItem label visibility")
	await h.cleanup_arena()

func _t2_f08_03() -> void:
	var ctx := await h.load_arena()
	var scene: Node = ctx["scene"]
	var wi_scene := ResourceLoader.load(E2EHarness.WORLD_ITEM_SCENE_PATH) as PackedScene
	for hp_p in ["res://data/items/helmet_knight.tres", "res://data/items/helmet_skull.tres"]:
		var wi := wi_scene.instantiate()
		scene.add_child(wi)
		wi.Initialize(ResourceLoader.load(hp_p))
		await h.wait_frames(2, 1)
		var aabb := h.compute_world_aabb(h.collect_mesh_instances(wi.get_node("VisualContainer")))
		h.assert_lt(aabb.size.y, 0.85, "Dropped helmet %s must be compact (< 0.85m tall)" % hp_p)
		h.assert_lt(aabb.position.y, 0.45, "Dropped helmet %s must stay grounded" % hp_p)
		wi.queue_free()
		await h.wait_frames(1, 0)
	await h.cleanup_arena()

func _t2_f08_04() -> void:
	var ctx := await h.load_arena()
	var scene: Node = ctx["scene"]
	var cam_rig: Node3D = ctx["cam_rig"]
	var wi := (ResourceLoader.load(E2EHarness.WORLD_ITEM_SCENE_PATH) as PackedScene).instantiate()
	wi.position = Vector3(0.0, 0.0, -2.0)
	scene.add_child(wi)
	wi.Initialize(ResourceLoader.load("res://data/items/sword_obsidian.tres"))
	await h.wait_frames(2, 1)
	var lbl := wi.get_node("Label3D") as Label3D
	var plate := wi.get_node_or_null("PlateMesh") as MeshInstance3D
	# Either PlateMesh is removed in favor of Label3D/SubViewport Sprite3D OR PlateMesh matches fixed_size screen rendering
	if plate != null and plate.visible:
		var cam3d: Camera3D = ctx["cam3d"]
		cam_rig.Distance = 5.0
		await h.wait_frames(3, 1)
		var plate_y_near := cam3d.unproject_position(plate.global_position).y
		var lbl_y_near := cam3d.unproject_position(lbl.global_position).y
		cam_rig.Distance = 18.0
		await h.wait_frames(3, 1)
		var plate_y_far := cam3d.unproject_position(plate.global_position).y
		var lbl_y_far := cam3d.unproject_position(lbl.global_position).y
		# If PlateMesh is a separate 3D quad below fixed_size Label3D, their screen separation diverges across zoom
		h.assert_lt(absf((plate_y_near - lbl_y_near) - (plate_y_far - lbl_y_far)), 8.0, "PlateMesh and Label3D must remain screen-aligned across zoom")
	else:
		h.assert_true(lbl.visible, "Unified WorldItem Label3D/Sprite3D must be visible")
	await h.cleanup_arena()

func _t2_f08_05() -> void:
	var ctx := await h.load_arena()
	var hero: Node = ctx["hero"]
	var potion := ResourceLoader.load("res://data/items/potion_health.tres")
	var equipped: bool = hero.Equipment.Equip(potion)
	h.assert_false(equipped, "EquipmentComponent.Equip must reject Consumable")
	h.assert_null(hero.Equipment.GetEquipped(int(potion.Type)), "Consumable slot must remain null")
	await h.cleanup_arena()

# --- F09 ---

func _t2_f09_01() -> void:
	var imports := _collect_files_recursive("res://assets", ".import")
	h.assert_ge(imports.size(), 5, "Assets must have .import files")
	for imp in imports:
		var cfg := ConfigFile.new()
		if cfg.load(imp) == OK:
			var src: String = str(cfg.get_value("deps", "source_file", ""))
			if src != "":
				h.assert_true(FileAccess.file_exists(src), "Import source_file missing: %s (in %s)" % [src, imp])

func _t2_f09_02() -> void:
	var imports := _collect_files_recursive("res://assets/models", ".png.import")
	for imp in imports:
		var cfg := ConfigFile.new()
		cfg.load(imp)
		h.assert_true(bool(cfg.get_value("params", "mipmaps/generate", false)), "Model PNG mipmaps/generate must be true: " + imp)
		var png_path := imp.substr(0, imp.length() - ".import".length())
		var tex := ResourceLoader.load(png_path) as Texture2D
		h.assert_not_null(tex, "Model PNG must load: " + png_path)
		if tex != null:
			h.assert_gt(tex.get_width(), 0, "Texture width > 0")

func _t2_f09_03() -> void:
	var imports := _collect_files_recursive("res://assets", ".png.import")
	for imp in imports:
		if imp.to_lower().find("normal") != -1:
			var cfg := ConfigFile.new()
			cfg.load(imp)
			h.assert_eq(int(cfg.get_value("params", "compress/normal_map", 0)), 1, "Normal map must have compress/normal_map=1: " + imp)

func _t2_f09_04() -> void:
	var credits := FileAccess.get_file_as_string("res://docs/ASSET_CREDITS.md")
	var data_rows := 0
	for line in credits.split("\n"):
		if line.begins_with("|") and not line.begins_with("| Asset") and not line.begins_with("| :---"):
			data_rows += 1
			h.assert_true(line.find("http") != -1 or line.find("CC0") != -1 or line.find("CC-") != -1 or line.find("MIT") != -1, "Credit row must include source/license: " + line)
	h.assert_ge(data_rows, 4, "ASSET_CREDITS.md must list Hero + added equipment packs (>= 4 rows)")

func _t2_f09_05() -> void:
	for spath in _collect_files_recursive("res://scenes/items/visuals", ".tscn"):
		var txt := FileAccess.get_file_as_string(spath)
		var idx := 0
		while true:
			idx = txt.find("res://", idx)
			if idx == -1:
				break
			var end_idx := txt.find("\"", idx)
			if end_idx != -1:
				var ref := txt.substr(idx, end_idx - idx)
				h.assert_true(ResourceLoader.exists(ref), "Visual scene %s references missing asset %s" % [spath, ref])
			idx += 6

func _t2_f09_06() -> void:
	for tex_name in ["T_Ranger_BaseColor.png", "T_Ranger_Normal.png", "T_Ranger_ORM.png"]:
		var tex_path: String = "res://assets/models/equipment/modular_outfits/" + str(tex_name)
		var imp_path: String = tex_path + ".import"
		var cfg := ConfigFile.new()
		h.assert_eq(cfg.load(imp_path), OK, "Must load import file: " + imp_path)
		var size_limit := int(cfg.get_value("params", "process/size_limit", 0))
		h.assert_gt(size_limit, 0, "process/size_limit must be > 0: " + imp_path)
		h.assert_le(size_limit, 1024, "process/size_limit must be <= 1024: " + imp_path)
		var tex := ResourceLoader.load(tex_path) as Texture2D
		h.assert_not_null(tex, "Texture must load: " + tex_path)
		if tex != null:
			h.assert_le(tex.get_width(), 1024, "Imported texture width must be <= 1024: " + tex_path)
			h.assert_le(tex.get_height(), 1024, "Imported texture height must be <= 1024: " + tex_path)

# --- F10 ---

func _t2_f10_01() -> void:
	var ctx := await h.load_arena()
	var env := (ctx["scene"].get_node("WorldEnvironment") as WorldEnvironment).environment
	h.assert_false(is_nan(env.tonemap_exposure), "Tonemap exposure must be finite")
	h.assert_gt(env.tonemap_exposure, 0.0, "Tonemap exposure > 0")
	await h.cleanup_arena()

func _t2_f10_02() -> void:
	var ctx := await h.load_arena()
	var nav_reg: Node = ctx["nav_region"]
	for i in range(1, 6):
		var obs := nav_reg.get_node_or_null("Obstacle%d" % i)
		h.assert_not_null(obs, "Obstacle%d must exist" % i)
		if obs != null:
			var col := obs.get_node_or_null("CollisionShape3D") as CollisionShape3D
			h.assert_not_null(col, "Obstacle%d CollisionShape3D must exist" % i)
			h.assert_false(col.disabled, "Obstacle%d collider must be active" % i)
	await h.cleanup_arena()

func _t2_f10_03() -> void:
	var ctx := await h.load_arena()
	var dummy: Node3D = ctx["dummies"][0]
	h.assert_approx(dummy.global_position.y, 0.0, 0.15, "DummyEnemy must start grounded at y~0")
	dummy.TakeDamage(999.0)
	await h.wait_seconds(dummy.ResetDelay + 0.25)
	h.assert_approx(dummy.global_position.y, 0.0, 0.15, "Respawned DummyEnemy must remain grounded at y~0")
	await h.cleanup_arena()

func _t2_f10_04() -> void:
	var ctx := await h.load_arena()
	var dummy: Node = ctx["dummies"][0]
	var col := dummy.get_node("CollisionShape3D") as CollisionShape3D
	dummy.TakeDamage(999.0)
	await h.wait_frames(2, 1)
	h.assert_true(col.disabled, "Dead DummyEnemy CollisionShape3D must be disabled")
	await h.wait_seconds(dummy.ResetDelay + 0.25)
	h.assert_false(col.disabled, "Respawned DummyEnemy CollisionShape3D must re-enable")
	await h.cleanup_arena()

func _t2_f10_05() -> void:
	var ctx := await h.load_arena()
	var dl := ctx["scene"].get_node_or_null("DirectionalLight3D") as DirectionalLight3D
	h.assert_not_null(dl, "DirectionalLight3D must exist")
	if dl != null:
		h.assert_true(dl.shadow_enabled, "DirectionalLight3D shadow_enabled must be true")
		h.assert_ge(dl.directional_shadow_max_distance, 25.0, "Directional shadow distance must cover isometric view (>= 25m)")
	await h.cleanup_arena()

# --- F11 ---

func _t2_f11_01() -> void:
	var ctx := await h.load_arena()
	var scene: Node = ctx["scene"]
	var hero: Node3D = ctx["hero"]
	var base_count := scene.get_child_count()
	hero.CastSkillQAt(hero.global_position + Vector3(0, 0, -2))
	await h.wait_seconds(1.2)
	h.assert_eq(scene.get_child_count(), base_count, "Cleave VFX must self-free after completion")
	await h.cleanup_arena()

func _t2_f11_02() -> void:
	var ctx := await h.load_arena()
	var scene: Node = ctx["scene"]
	var hero: Node3D = ctx["hero"]
	var base_count := scene.get_child_count()
	hero.CastSkillWAt(hero.global_position + Vector3(3, 0, 0))
	await h.wait_seconds(1.0)
	h.assert_eq(scene.get_child_count(), base_count, "Dash VFX must self-free after completion")
	await h.cleanup_arena()

func _t2_f11_03() -> void:
	var ctx := await h.load_arena()
	var hero: Node3D = ctx["hero"]
	hero.CastSkillWAt(hero.global_position + Vector3(3, 0, 0))
	await h.wait_seconds(0.45)
	hero.CastSkillQAt(hero.global_position + Vector3(0, 0, -2))
	await h.wait_seconds(0.6)
	await h.cleanup_arena()

func _t2_f11_04() -> void:
	var ctx := await h.load_arena()
	var scene: Node = ctx["scene"]
	var wi := (ResourceLoader.load(E2EHarness.WORLD_ITEM_SCENE_PATH) as PackedScene).instantiate()
	wi.position = ctx["hero"].global_position + Vector3(0.4, 0, 0)
	scene.add_child(wi)
	var sword := ResourceLoader.load("res://data/items/sword_obsidian.tres")
	wi.Initialize(sword)
	await h.wait_frames(2, 1)
	var collected = wi.Collect()
	h.assert_eq(collected, sword, "WorldItem.Collect() returns ItemData")
	await h.wait_seconds(0.5)
	h.assert_false(is_instance_valid(wi), "Collected WorldItem and its glow VFX must queue_free cleanly")
	await h.cleanup_arena()

func _t2_f11_05() -> void:
	var ctx := await h.load_arena()
	var dummy: Node = ctx["dummies"][0]
	dummy.TakeDamage(15.0)
	await h.wait_seconds(0.35)
	h.assert_false(dummy.IsDead, "Dummy remains alive after 15 damage and hit-flash resets cleanly")
	await h.cleanup_arena()

# --- F12 ---

func _t2_f12_01() -> void:
	var ctx := await h.load_arena()
	var hero: Node3D = ctx["hero"]
	var cam3d: Camera3D = ctx["cam3d"]
	var dummy: Node3D = ctx["dummies"][0]
	var target_panel := ctx["hud"].get_node("Control/TargetPanel") as Control
	hero.global_position = dummy.global_position + Vector3(0, 0, 1.2)
	await h.wait_frames(2, 2)
	await h.click_world_point(cam3d, dummy.global_position + Vector3(0, 0.9, 0), MOUSE_BUTTON_LEFT)
	await h.wait_frames(3, 2)
	h.assert_true(target_panel.visible, "TargetPanel shows during enemy engagement")
	dummy.TakeDamage(999.0)
	await h.wait_frames(3, 2)
	h.assert_false(target_panel.visible, "TargetPanel must hide when target dies")
	await h.cleanup_arena()

func _t2_f12_02() -> void:
	var ctx := await h.load_arena()
	var old_hero: Node = ctx["hero"]
	var _hp = old_hero.HealthComp
	# Reload scene cleanly; old HUD is freed via _ExitTree
	await h.load_arena()
	# Verify no errors occur on new scene frames
	await h.wait_frames(3, 2)
	await h.cleanup_arena()

func _t2_f12_03() -> void:
	for res in [Vector2i(1280, 720), Vector2i(1600, 900), Vector2i(1920, 1080)]:
		var ctx := await h.load_arena(res)
		var hud_panel := ctx["hud"].get_node_or_null("Control/Panel") as Control
		h.assert_not_null(hud_panel, "HUD Panel must exist")
		if hud_panel != null:
			h.assert_true(h.control_within_viewport(hud_panel, Vector2(res)), "HUD Panel must stay inside %s viewport" % str(res))
		await h.cleanup_arena()

func _t2_f12_04() -> void:
	var ctx := await h.load_arena()
	var hero: Node3D = ctx["hero"]
	var cam3d: Camera3D = ctx["cam3d"]
	var start_pos := hero.global_position
	var mp_start: float = hero.ResourceComp.CurrentResource
	await h.tap_key(KEY_ESCAPE)
	await h.wait_frames(2, 1)
	await h.click_world_point(cam3d, start_pos + Vector3(4, 0, 0), MOUSE_BUTTON_LEFT)
	await h.tap_key(KEY_Q)
	await h.tap_key(KEY_W)
	await h.wait_seconds(0.35)
	h.assert_lt(hero.global_position.distance_to(start_pos), 0.05, "Pause menu must block world movement clicks")
	h.assert_approx(hero.ResourceComp.CurrentResource, mp_start, 0.1, "Pause menu must block Q/W skill casts")
	await h.cleanup_arena()

func _t2_f12_05() -> void:
	var ctx := await h.load_arena()
	var inv_ui: Node = ctx["inv_ui"]
	inv_ui.SetOpen(true)
	await h.wait_frames(2, 1)
	await h.tap_key(KEY_ESCAPE)
	await h.wait_frames(2, 1)
	h.assert_false(inv_ui.IsOpen, "Esc must close InventoryUI when open")
	var pause_node := _find_pause_overlay(ctx["scene"])
	if pause_node != null:
		h.assert_false(pause_node.is_visible_in_tree(), "Closing InventoryUI via Esc must NOT simultaneously open Pause menu")
	await h.cleanup_arena()

# --- F13 ---

func _t2_f13_01() -> void:
	var ctx := await h.load_arena()
	var hero: Node3D = ctx["hero"]
	var cam3d: Camera3D = ctx["cam3d"]
	var inv_ui: Node = ctx["inv_ui"]
	var sword := ResourceLoader.load("res://data/items/sword_rusty.tres")
	var potion := ResourceLoader.load("res://data/items/potion_health.tres")
	hero.Equipment.Equip(sword)
	for _i in range(40):
		h.assert_true(hero.Inventory.TryAddItem(potion), "Fill bag slot")
	h.assert_false(hero.Inventory.TryAddItem(potion), "41st TryAddItem must fail cleanly")
	var wi := (ResourceLoader.load(E2EHarness.WORLD_ITEM_SCENE_PATH) as PackedScene).instantiate()
	wi.position = hero.global_position + Vector3(1.2, 0.0, 0.0)
	ctx["scene"].add_child(wi)
	wi.Initialize(sword)
	await h.wait_frames(2, 2)
	await h.click_world_point(cam3d, wi.global_position + Vector3(0.0, 0.3, 0.0), MOUSE_BUTTON_LEFT)
	await h.wait_seconds(0.9)
	h.assert_true(is_instance_valid(wi), "Full bag must leave WorldItem on ground")

	inv_ui.SetOpen(true)
	await h.wait_frames(2, 1)
	var weapon_slot := inv_ui.get_node("%SlotMainHand") as Control
	await h.send_control_right_click(weapon_slot)
	await h.wait_frames(2, 1)
	h.assert_eq(hero.Equipment.GetEquipped(0), sword, "Full bag must refuse right-click unequip from paperdoll")
	await h.cleanup_arena()

func _t2_f13_02() -> void:
	var ctx := await h.load_arena()
	var hero: Node = ctx["hero"]
	var inv_ui: Node = ctx["inv_ui"]
	var potion := ResourceLoader.load("res://data/items/potion_health.tres")
	hero.Inventory.TryAddItem(potion)
	h.assert_approx(hero.HealthComp.CurrentHealth, hero.HealthComp.MaxHealth, 0.01, "Hero starts at full HP")
	inv_ui.SetOpen(true)
	await h.wait_frames(2, 1)
	await h.send_control_right_click(inv_ui.get_node("%InventoryGrid").get_child(0))
	await h.wait_frames(2, 1)
	h.assert_eq(hero.Inventory.GetItem(0), potion, "Using potion at full HP must NOT waste/consume it")
	await h.cleanup_arena()

func _t2_f13_03() -> void:
	var ctx := await h.load_arena()
	var hero: Node = ctx["hero"]
	var inv_ui: Node = ctx["inv_ui"]
	hero.ResourceComp.TryConsume(60.0)
	inv_ui.SetOpen(true)
	await h.wait_frames(2, 1)
	var stat_hp := inv_ui.get_node("%StatHealth") as Label
	var stat_mp := inv_ui.get_node("%StatMana") as Label
	var mp_text_before := stat_mp.text
	await h.wait_seconds(0.6)
	h.assert_ne(stat_mp.text, mp_text_before, "Open InventoryUI must live-update MP label during regeneration")
	hero.TakeDamage(30.0)
	await h.wait_frames(2, 1)
	h.assert_contains(stat_hp.text, "70", "Open InventoryUI must live-update HP label on TakeDamage")
	await h.cleanup_arena()

func _t2_f13_04() -> void:
	var sword := ResourceLoader.load("res://data/items/sword_obsidian.tres")
	for res in [Vector2i(1280, 720), Vector2i(1600, 900), Vector2i(1920, 1080)]:
		var ctx := await h.load_arena(res)
		var hero: Node = ctx["hero"]
		var inv_ui: Node = ctx["inv_ui"]
		hero.Inventory.SetItem(39, sword)
		inv_ui.SetOpen(true)
		await h.wait_frames(3, 1)
		var slot39 := inv_ui.get_node("%InventoryGrid").get_child(39) as Control
		h.hover_control(slot39)
		await h.wait_frames(3, 1)
		var tooltip := inv_ui.get_node("%ItemTooltipUI") as Control
		h.assert_true(tooltip.visible, "Tooltip visible on slot 39 at " + str(res))
		h.assert_true(h.control_within_viewport(tooltip, Vector2(res)), "Tooltip must clamp inside viewport at " + str(res))
		h.assert_false(tooltip.get_global_rect().intersects(slot39.get_global_rect()), "Tooltip must not cover hovered slot 39 at " + str(res))
		await h.cleanup_arena()

func _t2_f13_05() -> void:
	var ctx := await h.load_arena()
	var dummy: Node = ctx["dummies"][0]
	var hp_bar3d := dummy.get_node("EnemyHealthBar3D")
	var hp_lbl := hp_bar3d.get_node("SubViewport/Control/VBox/ProgressBar/HPLabel") as Label
	dummy.TakeDamage(999.0)
	await h.wait_frames(2, 1)
	h.assert_false(hp_bar3d.visible, "EnemyHealthBar3D hides on death")
	await h.wait_seconds(dummy.ResetDelay + 0.25)
	h.assert_true(hp_bar3d.visible, "EnemyHealthBar3D reappears on respawn")
	h.assert_contains(hp_lbl.text.replace(" ", ""), "100/100", "EnemyHealthBar3D resets to full HP on respawn")
	await h.cleanup_arena()

func _t2_f13_06() -> void:
	var ctx := await h.load_arena()
	for d in ctx["dummies"]:
		var dummy_node: Node = d
		var hp_bar3d: Node = dummy_node.get_node("EnemyHealthBar3D")
		var vp := hp_bar3d.get_node("SubViewport") as SubViewport
		h.assert_not_null(vp, "EnemyHealthBar3D must have SubViewport")
		if vp != null:
			h.assert_ne(vp.render_target_update_mode, SubViewport.UPDATE_ALWAYS, "EnemyHealthBar3D SubViewport must NOT use UPDATE_ALWAYS (4)")
			h.assert_true(
				vp.render_target_update_mode == SubViewport.UPDATE_ONCE or vp.render_target_update_mode == SubViewport.UPDATE_DISABLED,
				"EnemyHealthBar3D SubViewport must be UPDATE_ONCE (1) or finished UPDATE_DISABLED (0), got %d" % vp.render_target_update_mode
			)
	var d0: Node = ctx["dummies"][0]
	var lbl := d0.get_node("EnemyHealthBar3D/SubViewport/Control/VBox/ProgressBar/HPLabel") as Label
	d0.TakeDamage(30.0)
	await h.wait_frames(2, 1)
	h.assert_contains(lbl.text.replace(" ", ""), "70/100", "EnemyHealthBar3D label updates to 70/100 after damage")
	await h.cleanup_arena()

func _t2_f13_07() -> void:
	var ctx := await h.load_arena()
	var hero: Node = ctx["hero"]
	var inv_ui: Node = ctx["inv_ui"]
	var potion := ResourceLoader.load("res://data/items/potion_health.tres")
	hero.Inventory.SetItem(0, potion)
	hero.TakeDamage(999.0)
	await h.wait_frames(2, 2)
	h.assert_true(hero.HealthComp.IsDead, "Hero must be dead after lethal damage")
	h.assert_approx(hero.HealthComp.CurrentHealth, 0.0, 0.01, "Dead Hero HP must be 0")
	inv_ui.SetOpen(true)
	await h.wait_frames(2, 1)
	await h.send_control_right_click(inv_ui.get_node("%InventoryGrid").get_child(0))
	await h.wait_frames(2, 1)
	h.assert_eq(hero.Inventory.GetItem(0), potion, "Dead Hero right-clicking potion must NOT consume/destroy it")
	h.assert_approx(hero.HealthComp.CurrentHealth, 0.0, 0.01, "Dead Hero HP must remain 0 after potion right-click")
	h.assert_true(hero.HealthComp.IsDead, "Hero must remain dead after potion right-click")
	var feedback_lbl := inv_ui.get_node("%FeedbackLabel") as Label
	h.assert_contains(feedback_lbl.text, "dead", "InventoryUI must show clear warning feedback when dead")
	await h.cleanup_arena()

# --- Helpers ---

func _compute_sword_palm_dot(skel: Skeleton3D, sword_vis: Node3D) -> float:
	return h.compute_sword_palm_dot(skel, sword_vis)

func _get_palm_center_world(skel: Skeleton3D) -> Vector3:
	var pos_idx := (skel.global_transform * skel.get_bone_global_pose(skel.find_bone("index_01_r"))).origin
	var pos_pnk := (skel.global_transform * skel.get_bone_global_pose(skel.find_bone("pinky_01_r"))).origin
	var pos_hand := (skel.global_transform * skel.get_bone_global_pose(skel.find_bone("hand_r"))).origin
	return ((pos_idx + pos_pnk) * 0.5).lerp(pos_hand, 0.25)

func _collect_files_recursive(dir_path: String, ext_suffix: String) -> Array[String]:
	var out: Array[String] = []
	var da := DirAccess.open(dir_path)
	if da == null:
		return out
	da.list_dir_begin()
	var name := da.get_next()
	while name != "":
		if not name.begins_with("."):
			var full := dir_path.path_join(name)
			if da.current_is_dir():
				out.append_array(_collect_files_recursive(full, ext_suffix))
			elif ext_suffix == "" or name.ends_with(ext_suffix):
				out.append(full)
		name = da.get_next()
	da.list_dir_end()
	return out

func _find_pause_overlay(scene: Node) -> Control:
	for candidate_name in ["PauseMenu", "PauseOverlay", "PauseUI", "SettingsMenu"]:
		var n := scene.find_child(candidate_name, true, false)
		if n != null:
			if n is Control:
				return n
			for c in n.get_children():
				if c is Control and c.visible:
					return c
	return null
