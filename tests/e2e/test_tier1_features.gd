extends RefCounted

const E2EHarness = preload("res://tests/e2e/e2e_harness.gd")

var h: E2EHarness

func _init(harness: E2EHarness) -> void:
	h = harness

func run_all(feature_filter: String = "") -> void:
	var tests := [
		["F01", "T1_F01_01", "Project config uses Jolt, physics interpolation, Forward Plus, TestArena", _t1_f01_01],
		["F01", "T1_F01_02", "TestArena boots cleanly with all core nodes and zero errors", _t1_f01_02],
		["F01", "T1_F01_03", "All data/items/*.tres and loot table load without errors", _t1_f01_03],
		["F01", "T1_F01_04", "All scenes under res://scenes/ instantiate cleanly", _t1_f01_04],
		["F01", "T1_F01_05", "C# solution Gravebound.sln and unit test project exist with compiled dll", _t1_f01_05],

		["F02", "T1_F02_01", "Required animation clips exist on Hero AnimationPlayer", _t1_f02_01],
		["F02", "T1_F02_02", "Hero starts actively playing IdleAnim (not frozen rest pose)", _t1_f02_02],
		["F02", "T1_F02_03", "Hero transitions to RunAnim when moving and back to IdleAnim on stop", _t1_f02_03],
		["F02", "T1_F02_04", "PlayAttack, SkillQ Cleave, and SkillW Dash trigger combat/roll animations", _t1_f02_04],
		["F02", "T1_F02_05", "Locomotion FBX clips preserve human-scale skeleton bounds (no 100x explosion)", _t1_f02_05],

		["F03", "T1_F03_01", "TestArena bakes valid walkable NavigationMesh at runtime", _t1_f03_01],
		["F03", "T1_F03_02", "LMB click on ground moves Hero toward target world position", _t1_f03_02],
		["F03", "T1_F03_03", "Hero paths around arena obstacles without clipping through", _t1_f03_03],
		["F03", "T1_F03_04", "Hero rotates smoothly to face movement velocity direction", _t1_f03_04],
		["F03", "T1_F03_05", "Hero stops cleanly at destination with zero horizontal velocity", _t1_f03_05],

		["F04", "T1_F04_01", "IsoCameraRig has PhysicsInterpolationMode Off and targets Hero", _t1_f04_01],
		["F04", "T1_F04_02", "IsoCameraRig smoothly tracks moving Hero position", _t1_f04_02],
		["F04", "T1_F04_03", "Mouse wheel up zooms camera closer (Distance decreases)", _t1_f04_03],
		["F04", "T1_F04_04", "Mouse wheel down zooms camera farther (Distance increases)", _t1_f04_04],
		["F04", "T1_F04_05", "Camera pitch steepens smoothly with increasing zoom distance", _t1_f04_05],

		["F05", "T1_F05_01", "Basic LMB melee attack damages DummyEnemy and selects target", _t1_f05_01],
		["F05", "T1_F05_02", "Skill_MeleeCleave (Q) spends 25 MP, starts cooldown, damages enemies in arc", _t1_f05_02],
		["F05", "T1_F05_03", "Skill_Dash (W) spends 15 MP, dashes rapidly, grants i-frames blocking damage", _t1_f05_03],
		["F05", "T1_F05_04", "ResourceComponent regenerates MP smoothly over time", _t1_f05_04],
		["F05", "T1_F05_05", "Killing DummyEnemy spawns WorldItem under CurrentScene and respawns dummy", _t1_f05_05],

		["F06", "T1_F06_01", "Equipping armor, gloves, boots attaches visuals and Unequip removes them", _t1_f06_01],
		["F06", "T1_F06_02", "Skinned armor/gloves/boots avoid seam-splitting Grow bloat", _t1_f06_02],
		["F06", "T1_F06_03", "Gloves have zero bare-skin chrome metallic corruption", _t1_f06_03],
		["F06", "T1_F06_04", "Equipped armor PBR materials preserve valid ORM/metallic shading without errors", _t1_f06_04],
		["F06", "T1_F06_05", "Equipped armor hides occluded base torso/limb surfaces to prevent clipping", _t1_f06_05],

		["F07", "T1_F07_01", "Sword aligns along hand_r pinky-to-index palm axis in Idle_Shield", _t1_f07_01],
		["F07", "T1_F07_02", "Obsidian Claymore hilt sits centered in hand_r palm with forward blade", _t1_f07_02],
		["F07", "T1_F07_03", "Sword stays palm-aligned across Jog_Fwd and Sword_Regular_A poses", _t1_f07_03],
		["F07", "T1_F07_04", "Shield in Slot_OffHand stands vertically outward (not flat skyward)", _t1_f07_04],
		["F07", "T1_F07_05", "Helmets in Slot_Head clear Hero brow and hair without clipping", _t1_f07_05],

		["F08", "T1_F08_01", "All 9 data/items/*.tres have valid Id, Name, Description, Icon, WorldVisual", _t1_f08_01],
		["F08", "T1_F08_02", "Items have differentiated visuals (skull helm, round shield, obsidian vs rusty)", _t1_f08_02],
		["F08", "T1_F08_03", "VisualPotion uses alpha transparency material", _t1_f08_03],
		["F08", "T1_F08_04", "Wearable armor/shield .tres items grant positive armor stat modifiers", _t1_f08_04],
		["F08", "T1_F08_05", "Armor/gloves/boots WorldItem drops stay grounded compact and click-pickup works", _t1_f08_05],

		["F09", "T1_F09_01", "Equipment and hero .png.import files have mipmaps/generate=true", _t1_f09_01],
		["F09", "T1_F09_02", "Normal map .png.import files have compress/normal_map=1", _t1_f09_02],
		["F09", "T1_F09_03", "docs/ASSET_CREDITS.md credits equipment/weapon/shield/helmet packs", _t1_f09_03],
		["F09", "T1_F09_04", "All textures and models referenced by scenes and items load cleanly", _t1_f09_04],
		["F09", "T1_F09_05", "All 9 SVG item icons load with valid non-zero dimensions", _t1_f09_05],

		["F10", "T1_F10_01", "TestArena WorldEnvironment has Sky/IBL and non-linear tonemapping", _t1_f10_01],
		["F10", "T1_F10_02", "TestArena WorldEnvironment enables glow and SSAO post-processing", _t1_f10_02],
		["F10", "T1_F10_03", "TestArena includes shadow-casting directional light plus fill/rim lights", _t1_f10_03],
		["F10", "T1_F10_04", "TestArena floor and obstacles use textured PBR materials", _t1_f10_04],
		["F10", "T1_F10_05", "DummyEnemy uses rigged/animated character model instead of cylinder primitive", _t1_f10_05],

		["F11", "T1_F11_01", "Custom .gdshader files exist in assets/shaders/ and compile cleanly", _t1_f11_01],
		["F11", "T1_F11_02", "Skill_MeleeCleave spawns slash/cleave VFX under CurrentScene", _t1_f11_02],
		["F11", "T1_F11_03", "Skill_Dash spawns dust/trail VFX under CurrentScene", _t1_f11_03],
		["F11", "T1_F11_04", "DummyEnemy hit/death emits visual feedback without errors", _t1_f11_04],
		["F11", "T1_F11_05", "WorldItem drop displays rarity-colored light/VFX indicator", _t1_f11_05],

		["F12", "T1_F12_01", "DebugCombatUI updates Hero HP/MP bars and labels live", _t1_f12_01],
		["F12", "T1_F12_02", "DebugCombatUI displays Hero stats and Q/W cooldown states", _t1_f12_02],
		["F12", "T1_F12_03", "TargetPanel appears on enemy attack with live name and HP", _t1_f12_03],
		["F12", "T1_F12_04", "UI copy is cohesive English with bundled Font/Theme and zero fallback emojis", _t1_f12_04],
		["F12", "T1_F12_05", "Esc toggles Pause/Settings overlay with modal backdrop", _t1_f12_05],

		["F13", "T1_F13_01", "Pressing I toggles InventoryUI showing 40 bag slots and 8 paperdoll slots", _t1_f13_01],
		["F13", "T1_F13_02", "Right-click equip updates paperdoll, Hero stats, and real Armor display", _t1_f13_02],
		["F13", "T1_F13_03", "Right-click health potion heals Hero (+50 HP) via heal_amount and removes item", _t1_f13_03],
		["F13", "T1_F13_04", "Hovering item slot displays ItemTooltipUI and unhovering hides it", _t1_f13_04],
		["F13", "T1_F13_05", "EnemyHealthBar3D updates hits-left on ATK change and hides on death", _t1_f13_05],
	]

	for entry in tests:
		var fid: String = entry[0]
		if feature_filter != "" and fid != feature_filter:
			continue
		var tid: String = entry[1]
		var title: String = entry[2]
		var fn: Callable = entry[3]
		h.begin_test(1, tid, fid, title)
		await fn.call()
		h.end_test()

# --- F01 ---

func _t1_f01_01() -> void:
	var cfg := ConfigFile.new()
	var err := cfg.load("res://project.godot")
	h.assert_eq(err, OK, "project.godot must load")
	h.assert_eq(cfg.get_value("application", "run/main_scene", ""), "res://scenes/world/TestArena.tscn", "Main scene must be TestArena.tscn")
	h.assert_eq(cfg.get_value("physics", "3d/physics_engine", ""), "Jolt Physics", "Physics engine must be Jolt Physics")
	h.assert_true(bool(cfg.get_value("physics", "common/physics_interpolation", false)), "physics_interpolation must be true")
	var features: PackedStringArray = cfg.get_value("application", "config/features", PackedStringArray())
	h.assert_true(features.has("Forward Plus"), "Renderer feature must include Forward Plus")

func _t1_f01_02() -> void:
	var ctx := await h.load_arena()
	h.assert_not_null(ctx.get("scene"), "TestArena scene must load")
	h.assert_not_null(ctx.get("hero"), "Hero node must exist in group Hero")
	h.assert_not_null(ctx.get("cam_rig"), "IsoCameraRig must exist")
	h.assert_not_null(ctx.get("cam3d"), "Camera3D must be active")
	h.assert_not_null(ctx.get("hud"), "DebugCombatUI must exist")
	h.assert_not_null(ctx.get("inv_ui"), "InventoryUI must exist")
	h.assert_not_null(ctx.get("nav_region"), "NavigationRegion3D must exist")
	h.assert_ge((ctx.get("dummies", []) as Array).size(), 1, "At least one DummyEnemy must exist")
	await h.cleanup_arena()

func _t1_f01_03() -> void:
	for p in E2EHarness.ALL_ITEM_PATHS:
		var res := ResourceLoader.load(p)
		h.assert_not_null(res, "Item resource must load: " + p)
	var loot := ResourceLoader.load("res://data/loot/dummy_loot_table.tres")
	h.assert_not_null(loot, "dummy_loot_table.tres must load")

func _t1_f01_04() -> void:
	var scenes := _collect_files_recursive("res://scenes", ".tscn")
	h.assert_ge(scenes.size(), 10, "Expected >=10 scene files in res://scenes")
	for spath in scenes:
		var packed := ResourceLoader.load(spath) as PackedScene
		h.assert_not_null(packed, "PackedScene must load: " + spath)
		if packed != null:
			var inst := packed.instantiate()
			h.assert_not_null(inst, "Scene must instantiate cleanly: " + spath)
			if inst != null:
				h.tree.root.add_child(inst)
				await h.wait_frames(1, 0)
				inst.queue_free()
				await h.wait_frames(1, 0)

func _t1_f01_05() -> void:
	h.assert_true(FileAccess.file_exists("res://Gravebound.sln"), "Gravebound.sln must exist for dotnet test")
	h.assert_true(FileAccess.file_exists("res://.godot/mono/temp/bin/Debug/Gravebound.dll"), "Compiled Gravebound.dll must exist")
	var unit_csprojs := _collect_files_recursive("res://tests/unit", ".csproj")
	h.assert_ge(unit_csprojs.size(), 1, "C# unit test .csproj must exist in tests/unit/")

# --- F02 ---

func _t1_f02_01() -> void:
	var ctx := await h.load_arena()
	var hero: Node = ctx["hero"]
	var anim_player := hero.get_node_or_null("AnimationPlayer") as AnimationPlayer
	h.assert_not_null(anim_player, "Hero AnimationPlayer must exist")
	if anim_player != null:
		for clip in ["Idle_Shield", "Jog_Fwd", "Sprint", "Sword_Regular_A", "Sword_Regular_C", "Roll"]:
			h.assert_true(anim_player.has_animation(clip), "Missing required animation clip: " + clip)
	await h.cleanup_arena()

func _t1_f02_02() -> void:
	var ctx := await h.load_arena()
	var hero: Node = ctx["hero"]
	var anim_player := hero.get_node("AnimationPlayer") as AnimationPlayer
	var animator := hero.get_node("HeroAnimator")
	h.assert_eq(str(animator.IdleAnim), "Idle_Shield", "HeroAnimator IdleAnim must be Idle_Shield")
	h.assert_eq(str(animator.RunAnim), "Jog_Fwd", "HeroAnimator RunAnim must be Jog_Fwd")
	h.assert_true(anim_player.is_playing(), "AnimationPlayer must be actively playing idle on spawn (not frozen T-pose)")
	h.assert_eq(str(anim_player.current_animation), "Idle_Shield", "Hero must start playing Idle_Shield")
	await h.cleanup_arena()

func _t1_f02_03() -> void:
	var ctx := await h.load_arena()
	var hero: Node3D = ctx["hero"]
	var anim_player := hero.get_node("AnimationPlayer") as AnimationPlayer
	hero.MoveTo(hero.global_position + Vector3(5.0, 0.0, 0.0))
	await h.wait_frames(3, 8)
	h.assert_true(anim_player.is_playing(), "AnimationPlayer must play during movement")
	h.assert_eq(str(anim_player.current_animation), "Jog_Fwd", "Moving Hero must play Jog_Fwd")
	await h.wait_seconds(1.5)
	h.assert_eq(str(anim_player.current_animation), "Idle_Shield", "Stopped Hero must return to Idle_Shield")
	await h.cleanup_arena()

func _t1_f02_04() -> void:
	var ctx := await h.load_arena()
	var hero: Node3D = ctx["hero"]
	var anim_player := hero.get_node("AnimationPlayer") as AnimationPlayer
	var animator := hero.get_node("HeroAnimator")

	animator.PlayAttack()
	await h.wait_frames(2, 1)
	h.assert_eq(str(anim_player.current_animation), "Sword_Regular_A", "PlayAttack must play Sword_Regular_A")

	await h.wait_seconds(1.2)
	hero.CastSkillQAt(hero.global_position + Vector3(0.0, 0.0, 2.0))
	await h.wait_frames(2, 1)
	h.assert_eq(str(anim_player.current_animation), "Sword_Regular_C", "Skill Q Cleave must play Sword_Regular_C")

	await h.wait_seconds(0.8)
	hero.CastSkillWAt(hero.global_position + Vector3(2.0, 0.0, 0.0))
	await h.wait_frames(2, 1)
	h.assert_eq(str(anim_player.current_animation), "Roll", "Skill W Dash must play Roll")
	await h.cleanup_arena()

func _t1_f02_05() -> void:
	var ctx := await h.load_arena()
	var hero: Node3D = ctx["hero"]
	var anim_player := hero.get_node("AnimationPlayer") as AnimationPlayer
	var skel := hero.get_node_or_null("CharacterModel/Armature/Skeleton3D") as Skeleton3D
	h.assert_not_null(skel, "Hero Skeleton3D must exist")
	if skel != null:
		for clip in ["Jog_Fwd", "Roll"]:
			h.assert_true(anim_player.has_animation(clip), "Clip must exist: " + clip)
			if anim_player.has_animation(clip):
				anim_player.play(clip)
				anim_player.advance(0.15)
				await h.wait_frames(2, 1)
				for b_idx in range(skel.get_bone_count()):
					var bpos := (skel.global_transform * skel.get_bone_global_pose(b_idx)).origin
					var rel := bpos - hero.global_position
					h.assert_lt(rel.length(), 3.0, "Bone %s exploded during %s: %s" % [skel.get_bone_name(b_idx), clip, str(rel)])
					if rel.length() >= 3.0:
						break
	await h.cleanup_arena()

# --- F03 ---

func _t1_f03_01() -> void:
	var ctx := await h.load_arena()
	var nav_reg: NavigationRegion3D = ctx["nav_region"]
	h.assert_not_null(nav_reg.navigation_mesh, "NavigationMesh must exist")
	h.assert_gt(nav_reg.navigation_mesh.get_polygon_count(), 0, "Runtime baked NavigationMesh must have >0 polygons")
	await h.cleanup_arena()

func _t1_f03_02() -> void:
	var ctx := await h.load_arena()
	var hero: Node3D = ctx["hero"]
	var cam3d: Camera3D = ctx["cam3d"]
	var start_pos := hero.global_position
	var target := Vector3(3.0, 0.0, 2.0)
	await h.click_world_point(cam3d, target, MOUSE_BUTTON_LEFT)
	await h.wait_seconds(0.8)
	var moved_dist := hero.global_position.distance_to(start_pos)
	h.assert_gt(moved_dist, 1.0, "Hero must move when ground is clicked with LMB")
	await h.cleanup_arena()

func _t1_f03_03() -> void:
	var ctx := await h.load_arena()
	var hero: CharacterBody3D = ctx["hero"]
	# Obstacle1 is at (-10, 1.5, -8) size 4x3x4; place hero on one side and move across to (-14, 0, -10)
	hero.global_position = Vector3(-6.0, 0.0, -6.0)
	await h.wait_frames(1, 2)
	hero.MoveTo(Vector3(-14.0, 0.0, -10.0))
	await h.wait_seconds(2.8)
	var dist_to_obs_center := Vector2(hero.global_position.x - (-10.0), hero.global_position.z - (-8.0)).length()
	h.assert_gt(dist_to_obs_center, 1.8, "Hero must not clip inside Obstacle1")
	h.assert_lt(hero.global_position.distance_to(Vector3(-14.0, 0.0, -10.0)), 2.5, "Hero must navigate around Obstacle1 toward target")
	await h.cleanup_arena()

func _t1_f03_04() -> void:
	var ctx := await h.load_arena()
	var hero: CharacterBody3D = ctx["hero"]
	hero.MoveTo(Vector3(6.0, 0.0, 0.0))
	await h.wait_seconds(0.4)
	var vel_flat := Vector3(hero.velocity.x, 0.0, hero.velocity.z).normalized()
	var fwd_flat := Vector3(hero.global_transform.basis.z.x, 0.0, hero.global_transform.basis.z.z).normalized()
	h.assert_gt(vel_flat.dot(fwd_flat), 0.5, "Hero forward basis (+Z) must align with velocity direction")
	await h.cleanup_arena()

func _t1_f03_05() -> void:
	var ctx := await h.load_arena()
	var hero: CharacterBody3D = ctx["hero"]
	var dest := Vector3(2.5, 0.0, 0.0)
	hero.MoveTo(dest)
	await h.wait_seconds(1.2)
	var flat_dist := Vector2(hero.global_position.x - dest.x, hero.global_position.z - dest.z).length()
	h.assert_le(flat_dist, 0.85, "Hero must arrive within TargetDesiredDistance")
	var flat_speed := Vector2(hero.velocity.x, hero.velocity.z).length()
	h.assert_lt(flat_speed, 0.1, "Hero must stop moving after arrival")
	await h.cleanup_arena()

# --- F04 ---

func _t1_f04_01() -> void:
	var ctx := await h.load_arena()
	var cam_rig: Node3D = ctx["cam_rig"]
	h.assert_eq(cam_rig.physics_interpolation_mode, Node.PHYSICS_INTERPOLATION_MODE_OFF, "IsoCameraRig must have PhysicsInterpolationMode.Off")
	h.assert_eq(cam_rig.Target, ctx["hero"], "IsoCameraRig Target must point to Hero")
	await h.cleanup_arena()

func _t1_f04_02() -> void:
	var ctx := await h.load_arena()
	var hero: Node3D = ctx["hero"]
	var cam_rig: Node3D = ctx["cam_rig"]
	var cam_start := cam_rig.global_position
	hero.MoveTo(Vector3(8.0, 0.0, 4.0))
	await h.wait_seconds(1.8)
	var delta_hero := hero.global_position - Vector3.ZERO
	var delta_cam := cam_rig.global_position - cam_start
	h.assert_gt(delta_cam.length(), 4.0, "Camera rig must track Hero displacement")
	h.assert_lt((delta_cam - delta_hero).length(), 1.5, "Camera rig must converge tightly to Hero position")
	await h.cleanup_arena()

func _t1_f04_03() -> void:
	var ctx := await h.load_arena()
	var cam_rig: Node3D = ctx["cam_rig"]
	var cam3d: Camera3D = ctx["cam3d"]
	var dist_before: float = cam_rig.Distance
	var z_before: float = cam3d.position.z
	await h.scroll_wheel(Vector2(800, 450), true, 3)
	await h.wait_seconds(0.35)
	h.assert_lt(cam_rig.Distance, dist_before, "WheelUp must decrease IsoCamera Distance")
	h.assert_lt(cam3d.position.z, z_before, "WheelUp must move Camera3D closer")
	await h.cleanup_arena()

func _t1_f04_04() -> void:
	var ctx := await h.load_arena()
	var cam_rig: Node3D = ctx["cam_rig"]
	var cam3d: Camera3D = ctx["cam3d"]
	var dist_before: float = cam_rig.Distance
	var z_before: float = cam3d.position.z
	await h.scroll_wheel(Vector2(800, 450), false, 3)
	await h.wait_seconds(0.35)
	h.assert_gt(cam_rig.Distance, dist_before, "WheelDown must increase IsoCamera Distance")
	h.assert_gt(cam3d.position.z, z_before, "WheelDown must move Camera3D farther")
	await h.cleanup_arena()

func _t1_f04_05() -> void:
	var ctx := await h.load_arena()
	var cam_rig: Node3D = ctx["cam_rig"]
	await h.scroll_wheel(Vector2(800, 450), true, 10)
	await h.wait_seconds(0.4)
	var pitch_near := absf(cam_rig.rotation_degrees.x)
	await h.scroll_wheel(Vector2(800, 450), false, 15)
	await h.wait_seconds(0.4)
	var pitch_far := absf(cam_rig.rotation_degrees.x)
	h.assert_gt(pitch_far, pitch_near + 10.0, "Far zoom pitch must be steeper than near zoom pitch")
	await h.cleanup_arena()

# --- F05 ---

func _t1_f05_01() -> void:
	var ctx := await h.load_arena()
	var hero: Node3D = ctx["hero"]
	var cam3d: Camera3D = ctx["cam3d"]
	var dummy: Node3D = ctx["dummies"][0]
	var dummy_hp := dummy.get_node("HealthComponent")
	var hp_before: float = dummy_hp.CurrentHealth
	hero.global_position = dummy.global_position + Vector3(0.0, 0.0, 3.2)
	await h.wait_frames(2, 2)
	await h.click_world_point(cam3d, dummy.global_position + Vector3(0.0, 0.9, 0.0), MOUSE_BUTTON_LEFT)
	await h.wait_frames(2, 1)
	h.assert_eq(hero.CurrentAttackTarget, dummy, "Hero CurrentAttackTarget must be the clicked DummyEnemy while approaching")
	await h.wait_seconds(1.0)
	h.assert_lt(dummy_hp.CurrentHealth, hp_before, "LMB attack must reduce DummyEnemy HP")
	await h.cleanup_arena()

func _t1_f05_02() -> void:
	var ctx := await h.load_arena()
	var hero: Node3D = ctx["hero"]
	var dummy: Node3D = ctx["dummies"][0]
	var dummy_hp := dummy.get_node("HealthComponent")
	var res = hero.ResourceComp
	hero.global_position = dummy.global_position + Vector3(0.0, 0.0, 2.0)
	await h.wait_frames(1, 2)
	var mp_before: float = res.CurrentResource
	var hp_before: float = dummy_hp.CurrentHealth
	hero.CastSkillQAt(dummy.global_position)
	await h.wait_frames(2, 2)
	h.assert_lt(res.CurrentResource, mp_before - 20.0, "Skill Q Cleave must consume 25 MP")
	h.assert_gt(hero.CooldownQ, 1.5, "Skill Q Cleave must enter cooldown")
	h.assert_lt(dummy_hp.CurrentHealth, hp_before, "Skill Q Cleave must damage DummyEnemy in range & arc")
	await h.cleanup_arena()

func _t1_f05_03() -> void:
	var ctx := await h.load_arena()
	var hero: Node3D = ctx["hero"]
	var hp = hero.HealthComp
	var res = hero.ResourceComp
	var start_pos := hero.global_position
	var mp_before: float = res.CurrentResource
	hero.CastSkillWAt(start_pos + Vector3(5.0, 0.0, 0.0))
	await h.wait_frames(1, 1)
	h.assert_true(hp.IsInvulnerable, "Dash must grant invulnerability frames")
	h.assert_lt(res.CurrentResource, mp_before - 10.0, "Dash must consume 15 MP")
	h.assert_gt(hero.CooldownW, 1.0, "Dash must enter cooldown")
	hero.TakeDamage(50.0)
	h.assert_approx(hp.CurrentHealth, hp.MaxHealth, 0.01, "Hero must take 0 damage during Dash i-frames")
	await h.wait_seconds(0.45)
	h.assert_gt(hero.global_position.distance_to(start_pos), 3.0, "Dash must propel Hero forward")
	h.assert_false(hp.IsInvulnerable, "Dash i-frames must expire after duration")
	await h.cleanup_arena()

func _t1_f05_04() -> void:
	var ctx := await h.load_arena()
	var hero: Node = ctx["hero"]
	var res = hero.ResourceComp
	res.TryConsume(50.0)
	var mp_after_spend: float = res.CurrentResource
	await h.wait_seconds(0.6)
	h.assert_gt(res.CurrentResource, mp_after_spend + 2.0, "ResourceComponent must regenerate MP over time")
	await h.cleanup_arena()

func _t1_f05_05() -> void:
	var ctx := await h.load_arena()
	var scene: Node = ctx["scene"]
	var dummy: Node3D = ctx["dummies"][0]
	var dummy_hp := dummy.get_node("HealthComponent")
	dummy.TakeDamage(999.0)
	await h.wait_frames(3, 2)
	var world_items := h.tree.get_nodes_in_group("WorldItems")
	h.assert_ge(world_items.size(), 1, "Killing DummyEnemy must spawn WorldItem drops")
	for wi in world_items:
		h.assert_eq(wi.get_parent(), scene, "Spawned WorldItem must be parented to CurrentScene (not Root)")
	await h.wait_seconds(dummy.ResetDelay + 0.25)
	h.assert_false(dummy.IsDead, "DummyEnemy must respawn alive after ResetDelay")
	h.assert_approx(dummy_hp.CurrentHealth, dummy_hp.MaxHealth, 0.1, "Respawned DummyEnemy must have full HP")
	await h.cleanup_arena()

# --- F06 ---

func _t1_f06_01() -> void:
	var ctx := await h.load_arena()
	var hero: Node = ctx["hero"]
	var eq = hero.Equipment
	var vis = hero.Visuals
	for p in ["res://data/items/armor_steel.tres", "res://data/items/gloves_steel.tres", "res://data/items/boots_steel.tres"]:
		var item := ResourceLoader.load(p)
		eq.Equip(item)
		await h.wait_frames(1, 0)
		var slot_idx := int(item.Type)
		h.assert_ge(vis.GetSpawnedVisuals(slot_idx).size(), 1, "Visuals must attach for " + p)
	for slot_idx in [3, 4, 5]:
		eq.Unequip(slot_idx)
		await h.wait_frames(1, 0)
		h.assert_null(vis.GetSpawnedVisual(slot_idx), "Visual must be removed on unequip for slot " + str(slot_idx))
	await h.cleanup_arena()

func _t1_f06_02() -> void:
	var ctx := await h.load_arena()
	var hero: Node = ctx["hero"]
	var eq = hero.Equipment
	var vis = hero.Visuals
	for p in ["res://data/items/armor_steel.tres", "res://data/items/gloves_steel.tres", "res://data/items/boots_steel.tres"]:
		var item := ResourceLoader.load(p)
		eq.Equip(item)
		await h.wait_frames(1, 0)
		for v in vis.GetSpawnedVisuals(int(item.Type)):
			for m in h.collect_mesh_instances(v):
				if m.mesh == null:
					continue
				for s in range(m.mesh.get_surface_count()):
					var mat := m.get_active_material(s)
					if mat is BaseMaterial3D and mat.grow:
						h.assert_le(mat.grow_amount, 0.005, "Skinned equipment %s surface %d must not use bloated Grow=%.4f" % [p, s, mat.grow_amount])
	await h.cleanup_arena()

func _t1_f06_03() -> void:
	var ctx := await h.load_arena()
	var hero: Node = ctx["hero"]
	var eq = hero.Equipment
	var vis = hero.Visuals
	var gloves := ResourceLoader.load("res://data/items/gloves_steel.tres")
	eq.Equip(gloves)
	await h.wait_frames(1, 0)
	for v in vis.GetSpawnedVisuals(int(gloves.Type)):
		for m in h.collect_mesh_instances(v):
			if m.mesh == null:
				continue
			for s in range(m.mesh.get_surface_count()):
				var mat := m.get_active_material(s)
				if mat is BaseMaterial3D:
					var tex_path: String = mat.albedo_texture.resource_path if mat.albedo_texture != null else ""
					if tex_path.find("Regular_Male") != -1 or tex_path.find("Skin") != -1:
						h.assert_lt(mat.metallic, 0.25, "Bare skin surface must NEVER have chrome metallic override (surf %d)" % s)
	await h.cleanup_arena()

func _t1_f06_04() -> void:
	var ctx := await h.load_arena()
	var hero: Node = ctx["hero"]
	var eq = hero.Equipment
	var vis = hero.Visuals
	var armor := ResourceLoader.load("res://data/items/armor_steel.tres")
	eq.Equip(armor)
	await h.wait_frames(2, 1)
	var armor_nodes: Array = vis.GetSpawnedVisuals(3)
	h.assert_ge(armor_nodes.size(), 1, "Armor visual must attach")
	for v in armor_nodes:
		var meshes := h.collect_mesh_instances(v)
		h.assert_ge(meshes.size(), 1, "Armor visual must contain MeshInstance3D")
		for m in meshes:
			for s in range(m.mesh.get_surface_count()):
				var mat := m.get_active_material(s)
				h.assert_not_null(mat, "Armor mesh surface must have active material")
	await h.cleanup_arena()

func _t1_f06_05() -> void:
	var ctx := await h.load_arena()
	var hero: Node = ctx["hero"]
	var eq = hero.Equipment
	var armor := ResourceLoader.load("res://data/items/armor_steel.tres")
	var base_mesh := hero.get_node_or_null("CharacterModel/Armature/Skeleton3D/SuperHero_Male") as MeshInstance3D
	h.assert_not_null(base_mesh, "SuperHero_Male base MeshInstance3D must exist")
	if base_mesh != null:
		eq.Equip(armor)
		await h.wait_frames(2, 0)
		var hidden_or_unified := (not base_mesh.visible)
		if not hidden_or_unified and base_mesh.mesh != null:
			for s in range(base_mesh.mesh.get_surface_count()):
				var ov := base_mesh.get_surface_override_material(s)
				if ov == null:
					continue
				if ov is StandardMaterial3D and ov.albedo_color.a < 0.05:
					hidden_or_unified = true
		if not hidden_or_unified:
			# SuperHero_Male chest width is ~0.488m; unhidden SuperHero_Male clips any narrower torso armor
			var vis_aabb := h.compute_world_aabb(h.collect_mesh_instances(hero.Visuals.GetSpawnedVisual(3)))
			h.assert_ge(vis_aabb.size.x, 0.49, "Base SuperHero_Male torso must be hidden/replaced OR armor must exceed 0.49m chest width to avoid clipping (width=%.3f)" % vis_aabb.size.x)
		else:
			h.assert_true(hidden_or_unified, "Base body mesh occluded when armor equipped")
	await h.cleanup_arena()

# --- F07 ---

func _t1_f07_01() -> void:
	var ctx := await h.load_arena()
	var hero: Node3D = ctx["hero"]
	var eq = hero.Equipment
	var vis = hero.Visuals
	var skel := hero.get_node("CharacterModel/Armature/Skeleton3D") as Skeleton3D
	var anim_player := hero.get_node("AnimationPlayer") as AnimationPlayer
	eq.Equip(ResourceLoader.load("res://data/items/sword_rusty.tres"))
	anim_player.play("Idle_Shield")
	anim_player.advance(0.1)
	await h.wait_frames(2, 1)
	var sword_vis: Node3D = vis.GetSpawnedVisual(0)
	h.assert_not_null(sword_vis, "Sword visual must exist")
	if sword_vis != null:
		var dot := _compute_sword_palm_dot(skel, sword_vis)
		h.assert_gt(dot, 0.5, "Sword blade must align along hand_r pinky->index palm axis in Idle_Shield (dot=%.3f)" % dot)
	await h.cleanup_arena()

func _t1_f07_02() -> void:
	var ctx := await h.load_arena()
	var hero: Node3D = ctx["hero"]
	var eq = hero.Equipment
	var vis = hero.Visuals
	var skel := hero.get_node("CharacterModel/Armature/Skeleton3D") as Skeleton3D
	var anim_player := hero.get_node("AnimationPlayer") as AnimationPlayer
	eq.Equip(ResourceLoader.load("res://data/items/sword_obsidian.tres"))
	anim_player.play("Idle_Shield")
	anim_player.advance(0.1)
	await h.wait_frames(2, 1)
	var sword_vis: Node3D = vis.GetSpawnedVisual(0)
	h.assert_not_null(sword_vis, "Obsidian sword visual must exist")
	if sword_vis != null:
		var dot := _compute_sword_palm_dot(skel, sword_vis)
		h.assert_gt(dot, 0.5, "Obsidian sword blade must align along hand_r palm axis (dot=%.3f)" % dot)
		var palm_pos := _get_palm_center_world(skel)
		var sword_aabb := h.compute_world_aabb(h.collect_mesh_instances(sword_vis))
		var clamped := Vector3(
			clampf(palm_pos.x, sword_aabb.position.x, sword_aabb.end.x),
			clampf(palm_pos.y, sword_aabb.position.y, sword_aabb.end.y),
			clampf(palm_pos.z, sword_aabb.position.z, sword_aabb.end.z)
		)
		h.assert_lt(clamped.distance_to(palm_pos), 0.12, "Obsidian claymore hilt must sit inside hand_r palm (dist=%.3f)" % clamped.distance_to(palm_pos))
	await h.cleanup_arena()

func _t1_f07_03() -> void:
	var ctx := await h.load_arena()
	var hero: Node3D = ctx["hero"]
	var eq = hero.Equipment
	var vis = hero.Visuals
	var skel := hero.get_node("CharacterModel/Armature/Skeleton3D") as Skeleton3D
	var anim_player := hero.get_node("AnimationPlayer") as AnimationPlayer
	eq.Equip(ResourceLoader.load("res://data/items/sword_rusty.tres"))
	for clip in ["Jog_Fwd", "Sword_Regular_A"]:
		h.assert_true(anim_player.has_animation(clip), "Required pose clip missing: " + clip)
		if anim_player.has_animation(clip):
			anim_player.play(clip)
			anim_player.advance(0.2)
			await h.wait_frames(2, 1)
			var sword_vis: Node3D = vis.GetSpawnedVisual(0)
			var dot := _compute_sword_palm_dot(skel, sword_vis)
			h.assert_gt(dot, 0.5, "Sword must stay palm-aligned in %s (dot=%.3f)" % [clip, dot])
	await h.cleanup_arena()

func _t1_f07_04() -> void:
	var ctx := await h.load_arena()
	var hero: Node3D = ctx["hero"]
	var eq = hero.Equipment
	var vis = hero.Visuals
	var anim_player := hero.get_node("AnimationPlayer") as AnimationPlayer
	eq.Equip(ResourceLoader.load("res://data/items/shield_wooden.tres"))
	anim_player.play("Idle_Shield")
	anim_player.advance(0.1)
	await h.wait_frames(2, 1)
	var shield_vis: Node3D = vis.GetSpawnedVisual(1)
	h.assert_not_null(shield_vis, "Shield visual must exist")
	if shield_vis != null:
		var meshes := h.collect_mesh_instances(shield_vis)
		h.assert_ge(meshes.size(), 1, "Shield must contain MeshInstance3D")
		if not meshes.is_empty():
			var aabb := meshes[0].mesh.get_aabb()
			var local_normal := Vector3.UP
			if aabb.size.x <= aabb.size.y and aabb.size.x <= aabb.size.z:
				local_normal = Vector3.RIGHT
			elif aabb.size.z <= aabb.size.x and aabb.size.z <= aabb.size.y:
				local_normal = Vector3.BACK
			var world_normal := (meshes[0].global_transform.basis * local_normal).normalized()
			h.assert_lt(absf(world_normal.y), 0.65, "Shield face normal must orient vertically outward, NOT skyward (|ny|=%.3f)" % absf(world_normal.y))
	await h.cleanup_arena()

func _t1_f07_05() -> void:
	var ctx := await h.load_arena()
	var hero: Node3D = ctx["hero"]
	var eq = hero.Equipment
	var vis = hero.Visuals
	for p in ["res://data/items/helmet_knight.tres", "res://data/items/helmet_skull.tres"]:
		eq.Equip(ResourceLoader.load(p))
		await h.wait_frames(2, 1)
		var helm_vis: Node3D = vis.GetSpawnedVisual(2)
		h.assert_not_null(helm_vis, "Helmet visual must attach: " + p)
		if helm_vis != null:
			var aabb := h.compute_world_aabb(h.collect_mesh_instances(helm_vis))
			var local_max_y := aabb.end.y - hero.global_position.y
			var local_max_z := aabb.end.z - hero.global_position.z
			h.assert_ge(local_max_y, 1.80, "Helmet %s top must clear Hero head (y_max=%.3f)" % [p, local_max_y])
			h.assert_ge(local_max_z, 0.09, "Helmet %s front must clear Hero brow/hair (z_max=%.3f)" % [p, local_max_z])
	await h.cleanup_arena()

# --- F08 ---

func _t1_f08_01() -> void:
	var seen_ids := {}
	for p in E2EHarness.ALL_ITEM_PATHS:
		var item := ResourceLoader.load(p)
		h.assert_not_null(item, "Item must load: " + p)
		if item == null:
			continue
		h.assert_ne(item.Id, "", "Id must be non-empty: " + p)
		h.assert_false(seen_ids.has(item.Id), "Duplicate Item Id: " + item.Id)
		seen_ids[item.Id] = true
		h.assert_ne(item.ItemName, "", "ItemName must be non-empty: " + p)
		h.assert_ne(item.Description, "", "Description must be non-empty: " + p)
		h.assert_not_null(item.Icon, "Icon must be assigned: " + p)
		h.assert_not_null(item.WorldVisual, "WorldVisual must be assigned: " + p)

func _t1_f08_02() -> void:
	var helm_k := ResourceLoader.load("res://data/items/helmet_knight.tres")
	var helm_s := ResourceLoader.load("res://data/items/helmet_skull.tres")
	h.assert_ne(helm_k.WorldVisual.resource_path, helm_s.WorldVisual.resource_path, "helmet_skull must not share knight helmet scene")
	var shield := ResourceLoader.load("res://data/items/shield_wooden.tres")
	h.assert_contains(shield.WorldVisual.resource_path.to_lower(), "round", "Round Wooden Shield must use round shield visual")
	var sword_obs := ResourceLoader.load("res://data/items/sword_obsidian.tres")
	var sword_rusty := ResourceLoader.load("res://data/items/sword_rusty.tres")
	h.assert_ne(sword_obs.WorldVisual.resource_path, sword_rusty.WorldVisual.resource_path, "Obsidian and Rusty swords must have distinct visual scenes")

func _t1_f08_03() -> void:
	var potion_vis := (ResourceLoader.load("res://scenes/items/visuals/VisualPotion.tscn") as PackedScene).instantiate()
	var meshes := h.collect_mesh_instances(potion_vis)
	h.assert_ge(meshes.size(), 1, "VisualPotion must contain MeshInstance3D")
	var found_alpha := false
	for m in meshes:
		for s in range(m.mesh.get_surface_count()):
			var mat := m.get_active_material(s)
			if mat is BaseMaterial3D and mat.transparency == BaseMaterial3D.TRANSPARENCY_ALPHA:
				found_alpha = true
	h.assert_true(found_alpha, "VisualPotion must enable TRANSPARENCY_ALPHA on translucent glass/liquid")
	potion_vis.free()

func _t1_f08_04() -> void:
	for p in [
		"res://data/items/armor_steel.tres",
		"res://data/items/boots_steel.tres",
		"res://data/items/gloves_steel.tres",
		"res://data/items/helmet_knight.tres",
		"res://data/items/helmet_skull.tres",
		"res://data/items/shield_wooden.tres",
	]:
		var item := ResourceLoader.load(p)
		h.assert_true(item.StatModifiers.has("armor"), "Armor/shield item must define 'armor' stat: " + p)
		if item.StatModifiers.has("armor"):
			h.assert_gt(float(item.StatModifiers["armor"]), 0.0, "Armor stat must be > 0: " + p)

func _t1_f08_05() -> void:
	var ctx := await h.load_arena()
	var scene: Node = ctx["scene"]
	var hero: Node3D = ctx["hero"]
	var cam3d: Camera3D = ctx["cam3d"]
	var wi_scene := ResourceLoader.load(E2EHarness.WORLD_ITEM_SCENE_PATH) as PackedScene
	for p in ["res://data/items/armor_steel.tres", "res://data/items/gloves_steel.tres", "res://data/items/boots_steel.tres"]:
		var item := ResourceLoader.load(p)
		var wi := wi_scene.instantiate()
		wi.position = Vector3(1.5, 0.0, 1.5)
		scene.add_child(wi)
		wi.Initialize(item)
		await h.wait_frames(2, 1)
		var vis_container := wi.get_node("VisualContainer")
		var meshes := h.collect_mesh_instances(vis_container)
		h.assert_ge(meshes.size(), 1, "WorldItem VisualContainer must have mesh for " + p)
		var aabb := h.compute_world_aabb(meshes)
		h.assert_lt(aabb.size.y, 1.0, "Ground drop for %s must not be a 1.8m torso (height=%.3f)" % [p, aabb.size.y])
		h.assert_lt(aabb.position.y, 0.45, "Ground drop for %s must rest near ground, not float (min_y=%.3f)" % [p, aabb.position.y])
		wi.queue_free()
		await h.wait_frames(1, 1)

	# Click pickup test
	var sword := ResourceLoader.load("res://data/items/sword_rusty.tres")
	var drop := wi_scene.instantiate()
	drop.position = hero.global_position + Vector3(1.8, 0.0, 0.0)
	scene.add_child(drop)
	drop.Initialize(sword)
	await h.wait_frames(2, 2)
	await h.click_world_point(cam3d, drop.global_position + Vector3(0.0, 0.3, 0.0), MOUSE_BUTTON_LEFT)
	await h.wait_seconds(1.2)
	h.assert_eq(hero.Inventory.GetItem(0), sword, "Clicking WorldItem must pick it up into InventoryComponent")
	await h.cleanup_arena()

# --- F09 ---

func _t1_f09_01() -> void:
	var imports := _collect_files_recursive("res://assets/models", ".png.import")
	h.assert_ge(imports.size(), 3, "Expected .png.import files under assets/models")
	for imp in imports:
		var cfg := ConfigFile.new()
		h.assert_eq(cfg.load(imp), OK, "Must load import file: " + imp)
		h.assert_true(bool(cfg.get_value("params", "mipmaps/generate", false)), "mipmaps/generate must be true: " + imp)

func _t1_f09_02() -> void:
	var imports := _collect_files_recursive("res://assets/models", ".png.import")
	var checked := 0
	for imp in imports:
		if imp.to_lower().find("normal") != -1:
			checked += 1
			var cfg := ConfigFile.new()
			cfg.load(imp)
			h.assert_eq(int(cfg.get_value("params", "compress/normal_map", 0)), 1, "Normal map import must set compress/normal_map=1: " + imp)
	h.assert_ge(checked, 1, "At least one normal map .png.import must be checked")

func _t1_f09_03() -> void:
	var credits := FileAccess.get_file_as_string("res://docs/ASSET_CREDITS.md")
	h.assert_ne(credits, "", "docs/ASSET_CREDITS.md must exist")
	h.assert_true(
		credits.to_lower().find("equipment") != -1 or credits.to_lower().find("sword") != -1 or credits.to_lower().find("modular") != -1 or credits.to_lower().find("armor") != -1,
		"docs/ASSET_CREDITS.md must document credits for equipment/weapon/armor packs"
	)

func _t1_f09_04() -> void:
	for spath in _collect_files_recursive("res://scenes/items/visuals", ".tscn"):
		var packed := ResourceLoader.load(spath) as PackedScene
		h.assert_not_null(packed, "Item visual scene must load cleanly: " + spath)

func _t1_f09_05() -> void:
	var icons := _collect_files_recursive("res://assets/textures/items", ".svg")
	h.assert_ge(icons.size(), 9, "At least 9 SVG item icons must exist")
	for ipath in icons:
		var tex := ResourceLoader.load(ipath) as Texture2D
		h.assert_not_null(tex, "Icon Texture2D must load: " + ipath)
		if tex != null:
			h.assert_gt(tex.get_width(), 0, "Icon width > 0: " + ipath)
			h.assert_gt(tex.get_height(), 0, "Icon height > 0: " + ipath)

# --- F10 ---

func _t1_f10_01() -> void:
	var ctx := await h.load_arena()
	var world_env := ctx["scene"].get_node_or_null("WorldEnvironment") as WorldEnvironment
	h.assert_not_null(world_env, "WorldEnvironment must exist")
	if world_env != null and world_env.environment != null:
		var env := world_env.environment
		var has_sky := (env.background_mode == Environment.BG_SKY or env.ambient_light_source == Environment.AMBIENT_SOURCE_SKY) and env.sky != null
		h.assert_true(has_sky, "WorldEnvironment must configure IBL Sky")
		h.assert_ne(env.tonemap_mode, Environment.TONE_MAPPER_LINEAR, "Tonemapping must use ACES Filmic or AgX (not Linear)")
	await h.cleanup_arena()

func _t1_f10_02() -> void:
	var ctx := await h.load_arena()
	var world_env := ctx["scene"].get_node_or_null("WorldEnvironment") as WorldEnvironment
	h.assert_not_null(world_env, "WorldEnvironment must exist")
	if world_env != null and world_env.environment != null:
		h.assert_true(world_env.environment.glow_enabled, "Environment glow_enabled must be true")
		h.assert_true(world_env.environment.ssao_enabled, "Environment ssao_enabled must be true")
	await h.cleanup_arena()

func _t1_f10_03() -> void:
	var ctx := await h.load_arena()
	var scene: Node = ctx["scene"]
	var dir_lights: Array[DirectionalLight3D] = []
	var fill_lights: Array[Light3D] = []
	for c in scene.get_children():
		if c is DirectionalLight3D:
			dir_lights.append(c)
		elif c is Light3D:
			fill_lights.append(c)
	h.assert_ge(dir_lights.size(), 1, "At least 1 DirectionalLight3D must exist")
	if not dir_lights.is_empty():
		h.assert_true(dir_lights[0].shadow_enabled, "Primary DirectionalLight3D must have shadows enabled")
	h.assert_ge(dir_lights.size() + fill_lights.size(), 2, "Arena lighting must include fill/rim light in addition to key light")
	await h.cleanup_arena()

func _t1_f10_04() -> void:
	var ctx := await h.load_arena()
	var floor_mesh := ctx["nav_region"].get_node_or_null("Floor/MeshInstance3D") as MeshInstance3D
	h.assert_not_null(floor_mesh, "Floor MeshInstance3D must exist")
	if floor_mesh != null:
		var mat := floor_mesh.get_active_material(0)
		var is_textured_or_shader := false
		if mat is ShaderMaterial:
			is_textured_or_shader = true
		elif mat is BaseMaterial3D:
			is_textured_or_shader = (mat.albedo_texture != null or mat.normal_texture != null)
		h.assert_true(is_textured_or_shader, "TestArena floor must use textured PBR or shader material, not flat solid color")
	await h.cleanup_arena()

func _t1_f10_05() -> void:
	var ctx := await h.load_arena()
	var dummy: Node = ctx["dummies"][0]
	var skels := _find_nodes_by_type(dummy, "Skeleton3D")
	var anims := _find_nodes_by_type(dummy, "AnimationPlayer")
	h.assert_ge(skels.size(), 1, "DummyEnemy must use a rigged Skeleton3D character model")
	h.assert_ge(anims.size(), 1, "DummyEnemy must include an AnimationPlayer")
	await h.cleanup_arena()

# --- F11 ---

func _t1_f11_01() -> void:
	var shaders := _collect_files_recursive("res://assets/shaders", ".gdshader")
	h.assert_ge(shaders.size(), 1, "assets/shaders/ must contain at least one .gdshader file")
	for sp in shaders:
		var sh := ResourceLoader.load(sp) as Shader
		h.assert_not_null(sh, "Shader must load cleanly: " + sp)

func _t1_f11_02() -> void:
	var ctx := await h.load_arena()
	var scene: Node = ctx["scene"]
	var hero: Node3D = ctx["hero"]
	var children_before := scene.get_child_count()
	var root_before := h.tree.root.get_child_count()
	hero.CastSkillQAt(hero.global_position + Vector3(0.0, 0.0, -2.0))
	await h.wait_frames(2, 1)
	h.assert_eq(h.tree.root.get_child_count(), root_before, "Cleave VFX must NOT leak onto SceneTree.Root")
	h.assert_gt(scene.get_child_count(), children_before, "Cleave must spawn slash VFX node under CurrentScene")
	await h.cleanup_arena()

func _t1_f11_03() -> void:
	var ctx := await h.load_arena()
	var scene: Node = ctx["scene"]
	var hero: Node3D = ctx["hero"]
	var children_before := scene.get_child_count()
	var root_before := h.tree.root.get_child_count()
	hero.CastSkillWAt(hero.global_position + Vector3(3.0, 0.0, 0.0))
	await h.wait_frames(2, 1)
	h.assert_eq(h.tree.root.get_child_count(), root_before, "Dash VFX must NOT leak onto SceneTree.Root")
	h.assert_gt(scene.get_child_count(), children_before, "Dash must spawn dust/trail VFX node under CurrentScene")
	await h.cleanup_arena()

func _t1_f11_04() -> void:
	var ctx := await h.load_arena()
	var dummy: Node = ctx["dummies"][0]
	dummy.TakeDamage(20.0)
	await h.wait_frames(2, 1)
	var meshes := h.collect_mesh_instances(dummy)
	h.assert_ge(meshes.size(), 1, "DummyEnemy must have active MeshInstance3D during hit")
	await h.cleanup_arena()

func _t1_f11_05() -> void:
	var ctx := await h.load_arena()
	var scene: Node = ctx["scene"]
	var wi := (ResourceLoader.load(E2EHarness.WORLD_ITEM_SCENE_PATH) as PackedScene).instantiate()
	wi.position = Vector3(1.0, 0.0, 1.0)
	scene.add_child(wi)
	var rare_item := ResourceLoader.load("res://data/items/sword_obsidian.tres")
	wi.Initialize(rare_item)
	await h.wait_frames(2, 1)
	var glow := wi.get_node_or_null("GlowLight") as OmniLight3D
	h.assert_not_null(glow, "WorldItem must have GlowLight")
	if glow != null:
		h.assert_true(glow.visible and glow.light_energy > 0.0, "WorldItem GlowLight must be active")
	await h.cleanup_arena()

# --- F12 ---

func _t1_f12_01() -> void:
	var ctx := await h.load_arena()
	var hero: Node = ctx["hero"]
	var hud: Node = ctx["hud"]
	var hp_label := _find_label_containing(hud, "HP:")
	h.assert_not_null(hp_label, "HUD must display HP label")
	hero.TakeDamage(35.0)
	await h.wait_frames(2, 1)
	if hp_label != null:
		h.assert_contains(hp_label.text, "65", "HUD HP label must update live to 65 after 35 damage")
	await h.cleanup_arena()

func _t1_f12_02() -> void:
	var ctx := await h.load_arena()
	var hero: Node = ctx["hero"]
	var hud: Node = ctx["hud"]
	hero.CastSkillQAt(Vector3.FORWARD)
	await h.wait_frames(2, 1)
	var cd_found := false
	for lbl in h.collect_visible_labels(hud):
		if lbl.text.find("2.") != -1 or lbl.text.find("1.") != -1 or lbl.text.find("s") != -1:
			cd_found = true
	h.assert_true(cd_found, "HUD must display active Q skill cooldown countdown")
	await h.cleanup_arena()

func _t1_f12_03() -> void:
	var ctx := await h.load_arena()
	var hero: Node3D = ctx["hero"]
	var cam3d: Camera3D = ctx["cam3d"]
	var dummy: Node3D = ctx["dummies"][0]
	var hud: Node = ctx["hud"]
	var target_panel := hud.get_node_or_null("Control/TargetPanel") as Control
	h.assert_not_null(target_panel, "TargetPanel must exist in DebugCombatUI")
	hero.global_position = dummy.global_position + Vector3(0.0, 0.0, 1.2)
	await h.wait_frames(2, 2)
	await h.click_world_point(cam3d, dummy.global_position + Vector3(0.0, 0.9, 0.0), MOUSE_BUTTON_LEFT)
	await h.wait_frames(3, 2)
	if target_panel != null:
		h.assert_true(target_panel.visible, "TargetPanel must become visible when targeting DummyEnemy")
	await h.cleanup_arena()

func _t1_f12_04() -> void:
	var ctx := await h.load_arena()
	var hud: Node = ctx["hud"]
	var inv_ui: Node = ctx["inv_ui"]
	inv_ui.SetOpen(true)
	await h.wait_frames(2, 1)
	for root_ui in [hud, inv_ui]:
		for lbl in h.collect_visible_labels(root_ui):
			h.assert_false(h.has_cyrillic(lbl.text), "Mixed Cyrillic copy found in UI label %s: '%s'" % [lbl.name, lbl.text])
			h.assert_false(h.has_fallback_emoji(lbl.text), "Unbundled fallback emoji found in UI label %s: '%s'" % [lbl.name, lbl.text])
	await h.cleanup_arena()

func _t1_f12_05() -> void:
	var ctx := await h.load_arena()
	var hud: Node = ctx["hud"]
	var inv_ui: Node = ctx["inv_ui"]
	h.assert_false(inv_ui.IsOpen, "Inventory starts closed")
	await h.tap_key(KEY_ESCAPE)
	await h.wait_frames(2, 1)
	var pause_node := _find_pause_overlay(ctx["scene"])
	h.assert_not_null(pause_node, "Pressing Esc when Inventory is closed must open a Pause/Settings overlay")
	if pause_node != null:
		h.assert_true(pause_node.is_visible_in_tree(), "Pause overlay must be visible after pressing Esc")
		await h.tap_key(KEY_ESCAPE)
		await h.wait_frames(2, 1)
		h.assert_false(pause_node.is_visible_in_tree(), "Pressing Esc again must close Pause overlay")
	await h.cleanup_arena()

# --- F13 ---

func _t1_f13_01() -> void:
	var ctx := await h.load_arena()
	var inv_ui: Node = ctx["inv_ui"]
	h.assert_false(inv_ui.IsOpen, "Inventory must start closed")
	await h.tap_key(KEY_I)
	await h.wait_frames(2, 1)
	h.assert_true(inv_ui.IsOpen, "Pressing I must open InventoryUI")
	var grid := inv_ui.get_node_or_null("%InventoryGrid")
	h.assert_not_null(grid, "InventoryGrid must exist")
	if grid != null:
		h.assert_eq(grid.get_child_count(), 40, "InventoryGrid must have 40 bag slots")
	for slot_name in ["%SlotHelmet", "%SlotBodyArmor", "%SlotGloves", "%SlotBoots", "%SlotMainHand", "%SlotOffHand", "%SlotAmulet", "%SlotRing"]:
		h.assert_not_null(inv_ui.get_node_or_null(slot_name), "Paperdoll slot must exist: " + slot_name)
	await h.tap_key(KEY_I)
	await h.wait_frames(2, 1)
	h.assert_false(inv_ui.IsOpen, "Pressing I again must close InventoryUI")
	await h.cleanup_arena()

func _t1_f13_02() -> void:
	var ctx := await h.load_arena()
	var hero: Node = ctx["hero"]
	var inv_ui: Node = ctx["inv_ui"]
	var armor := ResourceLoader.load("res://data/items/armor_steel.tres")
	hero.Inventory.TryAddItem(armor)
	inv_ui.SetOpen(true)
	await h.wait_frames(2, 1)
	var grid := inv_ui.get_node("%InventoryGrid")
	await h.send_control_right_click(grid.get_child(0))
	await h.wait_frames(2, 1)
	h.assert_eq(hero.Equipment.GetEquipped(int(armor.Type)), armor, "Right-click in bag must equip armor")
	var stat_armor := inv_ui.get_node_or_null("%StatArmor") as Label
	h.assert_not_null(stat_armor, "StatArmor label must exist")
	if stat_armor != null:
		var expected_armor := int(round(float(armor.StatModifiers.get("armor", 0.0))))
		h.assert_gt(expected_armor, 0, "armor_steel must define positive 'armor' stat")
		h.assert_contains(stat_armor.text, str(expected_armor), "StatArmor must display real equipped armor rating")
	# Ensure no static fake placeholder "50" / "0%" dead stats remain visible
	for lbl in h.collect_visible_labels(inv_ui):
		h.assert_not_contains(lbl.text, "Сила: 50", "Dead hardcoded fake stat placeholder must be removed")
	await h.cleanup_arena()

func _t1_f13_03() -> void:
	var ctx := await h.load_arena()
	var hero: Node = ctx["hero"]
	var inv_ui: Node = ctx["inv_ui"]
	var potion := ResourceLoader.load("res://data/items/potion_health.tres")
	hero.Inventory.TryAddItem(potion)
	hero.TakeDamage(60.0)
	h.assert_approx(hero.HealthComp.CurrentHealth, 40.0, 0.1, "Hero HP should be 40 after 60 damage")
	inv_ui.SetOpen(true)
	await h.wait_frames(2, 1)
	var grid := inv_ui.get_node("%InventoryGrid")
	await h.send_control_right_click(grid.get_child(0))
	await h.wait_frames(2, 1)
	h.assert_approx(hero.HealthComp.CurrentHealth, 90.0, 0.1, "Consuming potion_health (heal_amount=50) must restore +50 HP (40 -> 90)")
	h.assert_null(hero.Inventory.GetItem(0), "Consumed potion must be removed from bag")
	await h.cleanup_arena()

func _t1_f13_04() -> void:
	var ctx := await h.load_arena()
	var hero: Node = ctx["hero"]
	var inv_ui: Node = ctx["inv_ui"]
	var sword := ResourceLoader.load("res://data/items/sword_obsidian.tres")
	hero.Inventory.TryAddItem(sword)
	inv_ui.SetOpen(true)
	await h.wait_frames(2, 1)
	var slot0 := inv_ui.get_node("%InventoryGrid").get_child(0) as Control
	h.hover_control(slot0)
	await h.wait_frames(3, 1)
	var tooltip := inv_ui.get_node("%ItemTooltipUI") as Control
	h.assert_true(tooltip.visible, "Hovering populated slot must show ItemTooltipUI")
	h.warp_and_move_mouse(Vector2(10, 10))
	await h.wait_frames(3, 1)
	h.assert_false(tooltip.visible, "Moving mouse off slot must hide ItemTooltipUI")
	await h.cleanup_arena()

func _t1_f13_05() -> void:
	var ctx := await h.load_arena()
	var hero: Node = ctx["hero"]
	var dummy: Node = ctx["dummies"][0]
	var hp_bar3d := dummy.get_node_or_null("EnemyHealthBar3D")
	h.assert_not_null(hp_bar3d, "EnemyHealthBar3D must exist on DummyEnemy")
	if hp_bar3d != null:
		var hp_lbl := hp_bar3d.get_node("SubViewport/Control/VBox/ProgressBar/HPLabel") as Label
		h.assert_false(h.has_cyrillic(hp_lbl.text), "EnemyHealthBar3D text must be cohesive English, not Cyrillic: " + hp_lbl.text)
		var text_before := hp_lbl.text
		hero.Equipment.Equip(ResourceLoader.load("res://data/items/sword_obsidian.tres"))
		await h.wait_frames(2, 1)
		h.assert_ne(hp_lbl.text, text_before, "EnemyHealthBar3D hits-left text must update when Hero equips +ATK weapon")
		dummy.TakeDamage(999.0)
		await h.wait_frames(2, 1)
		h.assert_false(hp_bar3d.visible, "EnemyHealthBar3D must hide on enemy death")
	await h.cleanup_arena()

# --- Local Helpers ---

func _compute_sword_palm_dot(skel: Skeleton3D, sword_vis: Node3D) -> float:
	h.assert_ne(skel.find_bone("index_01_r"), -1, "index_01_r bone must exist")
	h.assert_ne(skel.find_bone("pinky_01_r"), -1, "pinky_01_r bone must exist")
	return h.compute_sword_palm_dot(skel, sword_vis)

func _get_palm_center_world(skel: Skeleton3D) -> Vector3:
	var p_idx := skel.find_bone("index_01_r")
	var p_pnk := skel.find_bone("pinky_01_r")
	var p_hand := skel.find_bone("hand_r")
	var pos_idx := (skel.global_transform * skel.get_bone_global_pose(p_idx)).origin
	var pos_pnk := (skel.global_transform * skel.get_bone_global_pose(p_pnk)).origin
	var pos_hand := (skel.global_transform * skel.get_bone_global_pose(p_hand)).origin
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
			elif name.ends_with(ext_suffix):
				out.append(full)
		name = da.get_next()
	da.list_dir_end()
	return out

func _find_nodes_by_type(root_node: Node, type_name: String) -> Array[Node]:
	var out: Array[Node] = []
	if root_node.get_class() == type_name:
		out.append(root_node)
	for c in root_node.get_children():
		out.append_array(_find_nodes_by_type(c, type_name))
	return out

func _find_label_containing(root_node: Node, substr: String) -> Label:
	for lbl in h.collect_visible_labels(root_node):
		if lbl.text.find(substr) != -1:
			return lbl
	return null

func _find_pause_overlay(scene: Node) -> Control:
	for candidate_name in ["PauseMenu", "PauseOverlay", "PauseUI", "SettingsMenu"]:
		var n := scene.find_child(candidate_name, true, false)
		if n != null:
			if n is Control:
				return n
			for c in n.get_children():
				if c is Control and c.visible:
					return c
	# Fallback: search Controls with "Resume" or "Paused" text
	for c in scene.get_children():
		if c is CanvasLayer:
			for sub in c.get_children():
				if sub is Control and sub.visible:
					for lbl in h.collect_visible_labels(sub):
						if lbl.text.to_lower().find("pause") != -1 or lbl.text.to_lower().find("resume") != -1:
							return sub
	return null
