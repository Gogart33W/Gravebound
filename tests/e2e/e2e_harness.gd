extends RefCounted
class_name E2EHarness

const SHOTS_DIR := "/tmp/gravebound_e2e_shots"
const ARENA_SCENE_PATH := "res://scenes/world/TestArena.tscn"
const HERO_SCENE_PATH := "res://scenes/actors/Hero.tscn"
const DUMMY_SCENE_PATH := "res://scenes/actors/DummyEnemy.tscn"
const WORLD_ITEM_SCENE_PATH := "res://scenes/items/WorldItem.tscn"

const ALL_ITEM_PATHS := [
	"res://data/items/armor_steel.tres",
	"res://data/items/boots_steel.tres",
	"res://data/items/gloves_steel.tres",
	"res://data/items/helmet_knight.tres",
	"res://data/items/helmet_skull.tres",
	"res://data/items/potion_health.tres",
	"res://data/items/shield_wooden.tres",
	"res://data/items/sword_obsidian.tres",
	"res://data/items/sword_rusty.tres",
]

class E2ELogger extends Logger:
	var _mutex := Mutex.new()
	var errors: Array[String] = []
	var warnings: Array[String] = []

	func _log_error(
		function: String,
		file: String,
		line: int,
		code: String,
		rationale: String,
		_editor_notify: bool,
		error_type: int,
		_script_backtraces: Array
	) -> void:
		var msg := "[type=%d] %s:%d (%s) %s | %s" % [error_type, file, line, function, code, rationale]
		_mutex.lock()
		if error_type == 1:
			warnings.append(msg)
		else:
			errors.append(msg)
		_mutex.unlock()

	func _log_message(message: String, error: bool) -> void:
		if not error:
			return
		_mutex.lock()
		errors.append("[stderr] " + message.strip_edges())
		_mutex.unlock()

	func pop_errors() -> Array[String]:
		_mutex.lock()
		var copy: Array[String] = errors.duplicate()
		errors.clear()
		_mutex.unlock()
		return copy

	func clear() -> void:
		_mutex.lock()
		errors.clear()
		warnings.clear()
		_mutex.unlock()

var tree: SceneTree
var logger: E2ELogger
var shots_enabled := false
var verbose := false

var results: Array[Dictionary] = []
var _current_test := {}
var _current_failures: Array[String] = []
var _expected_error_substrings: Array[String] = []

func _init(p_tree: SceneTree, p_shots: bool = false, p_verbose: bool = false) -> void:
	tree = p_tree
	shots_enabled = p_shots
	verbose = p_verbose
	logger = E2ELogger.new()
	OS.add_logger(logger)

func shutdown() -> void:
	if logger != null:
		OS.remove_logger(logger)
		logger = null

func begin_test(tier: int, test_id: String, feature_id: String, title: String) -> void:
	logger.clear()
	_current_failures.clear()
	_expected_error_substrings.clear()
	_current_test = {
		"tier": tier,
		"id": test_id,
		"feature": feature_id,
		"title": title,
	}

func allow_expected_error(substring: String) -> void:
	_expected_error_substrings.append(substring)

func pop_captured_errors() -> Array[String]:
	return logger.pop_errors()

func end_test() -> bool:
	var errs := logger.pop_errors()
	var unexpected_errs: Array[String] = []
	for err in errs:
		var expected := false
		for sub in _expected_error_substrings:
			if err.find(sub) != -1:
				expected = true
				break
		if not expected:
			unexpected_errs.append(err)

	for uerr in unexpected_errs:
		_current_failures.append("Unexpected Godot runtime/script/shader error: " + uerr)

	var passed := _current_failures.is_empty()
	var record := {
		"tier": _current_test.get("tier", 0),
		"id": _current_test.get("id", "?"),
		"feature": _current_test.get("feature", "?"),
		"title": _current_test.get("title", ""),
		"passed": passed,
		"failures": _current_failures.duplicate(),
	}
	results.append(record)

	var status := "PASS" if passed else "FAIL"
	print("[%s] [T%d][%s] %s — %s" % [
		status,
		record["tier"],
		record["feature"],
		record["id"],
		record["title"],
	])
	if not passed:
		for f in _current_failures:
			print("       -> %s" % f)

	_current_test = {}
	return passed

# --- Assertions ---

func fail(msg: String) -> bool:
	_current_failures.append(msg)
	return false

func assert_true(cond: bool, msg: String) -> bool:
	if not cond:
		_current_failures.append("Expected true: " + msg)
		return false
	return true

func assert_false(cond: bool, msg: String) -> bool:
	if cond:
		_current_failures.append("Expected false: " + msg)
		return false
	return true

func assert_not_null(val: Variant, msg: String) -> bool:
	if val == null:
		_current_failures.append("Expected non-null: " + msg)
		return false
	if val is Object and not is_instance_valid(val):
		_current_failures.append("Expected valid object instance: " + msg)
		return false
	return true

func assert_null(val: Variant, msg: String) -> bool:
	if val != null:
		if not (val is Object) or is_instance_valid(val):
			_current_failures.append("Expected null, got %s: %s" % [str(val), msg])
			return false
	return true

func assert_eq(actual: Variant, expected: Variant, msg: String) -> bool:
	if typeof(actual) == typeof(expected) and actual == expected:
		return true
	if (typeof(actual) == TYPE_FLOAT or typeof(actual) == TYPE_INT) and (typeof(expected) == TYPE_FLOAT or typeof(expected) == TYPE_INT):
		if is_equal_approx(float(actual), float(expected)):
			return true
	_current_failures.append("%s (expected=%s, actual=%s)" % [msg, str(expected), str(actual)])
	return false

func assert_ne(actual: Variant, not_expected: Variant, msg: String) -> bool:
	if actual == not_expected:
		_current_failures.append("%s (did not expect %s)" % [msg, str(not_expected)])
		return false
	return true

func assert_gt(actual: float, threshold: float, msg: String) -> bool:
	if not (actual > threshold):
		_current_failures.append("%s (expected > %s, actual=%s)" % [msg, str(threshold), str(actual)])
		return false
	return true

func assert_ge(actual: float, threshold: float, msg: String) -> bool:
	if not (actual >= threshold):
		_current_failures.append("%s (expected >= %s, actual=%s)" % [msg, str(threshold), str(actual)])
		return false
	return true

func assert_lt(actual: float, threshold: float, msg: String) -> bool:
	if not (actual < threshold):
		_current_failures.append("%s (expected < %s, actual=%s)" % [msg, str(threshold), str(actual)])
		return false
	return true

func assert_le(actual: float, threshold: float, msg: String) -> bool:
	if not (actual <= threshold):
		_current_failures.append("%s (expected <= %s, actual=%s)" % [msg, str(threshold), str(actual)])
		return false
	return true

func assert_approx(actual: float, expected: float, eps: float, msg: String) -> bool:
	if absf(actual - expected) > eps:
		_current_failures.append("%s (expected=%s +/- %s, actual=%s)" % [msg, str(expected), str(eps), str(actual)])
		return false
	return true

func assert_contains(haystack: String, needle: String, msg: String) -> bool:
	if haystack.find(needle) == -1:
		_current_failures.append("%s (expected '%s' in '%s')" % [msg, needle, haystack])
		return false
	return true

func assert_not_contains(haystack: String, needle: String, msg: String) -> bool:
	if haystack.find(needle) != -1:
		_current_failures.append("%s (did not expect '%s' in '%s')" % [msg, needle, haystack])
		return false
	return true

# --- Scene & Lifecycle Helpers ---

func set_viewport_resolution(res: Vector2i) -> void:
	if DisplayServer.get_name() != "headless":
		if DisplayServer.window_get_size() != res:
			DisplayServer.window_set_size(res)
	if tree.root.size != res:
		tree.root.size = res

func reset_world_state() -> void:
	for wi in tree.get_nodes_in_group("WorldItems"):
		if is_instance_valid(wi):
			wi.queue_free()

var _arena_packed: PackedScene = null
var _active_arena: Node = null

func load_arena(res: Vector2i = Vector2i(1600, 900)) -> Dictionary:
	await cleanup_arena()
	set_viewport_resolution(res)
	reset_world_state()
	if _arena_packed == null:
		_arena_packed = ResourceLoader.load(ARENA_SCENE_PATH) as PackedScene
	assert_not_null(_arena_packed, "TestArena.tscn PackedScene must load")
	if _arena_packed == null:
		return {}
	var scene := _arena_packed.instantiate()
	assert_not_null(scene, "TestArena.tscn must instantiate")
	if scene == null:
		return {}
	_active_arena = scene
	tree.root.add_child(scene)
	tree.current_scene = scene
	await wait_frames(4, 3)

	var hero := tree.get_first_node_in_group("Hero")
	var cam_rig := scene.get_node_or_null("IsoCameraRig")
	var cam3d := tree.root.get_camera_3d()
	var hud := scene.get_node_or_null("DebugCombatUI")
	var inv_ui := scene.get_node_or_null("InventoryUI")
	var nav_region := scene.get_node_or_null("NavigationRegion3D")
	var dummies := tree.get_nodes_in_group("Enemies")

	return {
		"scene": scene,
		"hero": hero,
		"cam_rig": cam_rig,
		"cam3d": cam3d,
		"hud": hud,
		"inv_ui": inv_ui,
		"nav_region": nav_region,
		"dummies": dummies,
	}

func cleanup_arena() -> void:
	for wi in tree.get_nodes_in_group("WorldItems"):
		if is_instance_valid(wi):
			wi.queue_free()
	if _active_arena != null and is_instance_valid(_active_arena):
		_active_arena.queue_free()
	_active_arena = null
	if tree.current_scene != null and is_instance_valid(tree.current_scene):
		tree.current_scene.queue_free()
	tree.current_scene = null
	await wait_frames(3, 1)

func wait_frames(proc_frames: int = 2, phys_frames: int = 2) -> void:
	for _i in range(proc_frames):
		await tree.process_frame
	for _j in range(phys_frames):
		await tree.physics_frame

func wait_seconds(seconds: float) -> void:
	var timer := tree.create_timer(seconds)
	await timer.timeout

# --- Input Simulation Helpers ---

func warp_and_move_mouse(pos: Vector2) -> void:
	tree.root.warp_mouse(pos)
	var motion := InputEventMouseMotion.new()
	motion.position = pos
	motion.global_position = pos
	Input.parse_input_event(motion)

func send_mouse_button(button: MouseButton, pos: Vector2, pressed: bool) -> void:
	warp_and_move_mouse(pos)
	var mb := InputEventMouseButton.new()
	mb.button_index = button
	mb.pressed = pressed
	mb.position = pos
	mb.global_position = pos
	Input.parse_input_event(mb)

func click_screen(pos: Vector2, button: MouseButton = MOUSE_BUTTON_LEFT) -> void:
	send_mouse_button(button, pos, true)
	await wait_frames(1, 2)
	send_mouse_button(button, pos, false)
	await wait_frames(1, 1)

func click_world_point(cam3d: Camera3D, world_pos: Vector3, button: MouseButton = MOUSE_BUTTON_LEFT) -> Vector2:
	var screen_pos := cam3d.unproject_position(world_pos)
	await click_screen(screen_pos, button)
	return screen_pos

func scroll_wheel(pos: Vector2, up: bool, steps: int = 1) -> void:
	warp_and_move_mouse(pos)
	for _i in range(steps):
		var mb := InputEventMouseButton.new()
		mb.button_index = MOUSE_BUTTON_WHEEL_UP if up else MOUSE_BUTTON_WHEEL_DOWN
		mb.pressed = true
		mb.position = pos
		mb.global_position = pos
		Input.parse_input_event(mb)
		await wait_frames(1, 1)

func send_key(keycode: Key, pressed: bool) -> void:
	var ev := InputEventKey.new()
	ev.keycode = keycode
	ev.physical_keycode = keycode
	ev.pressed = pressed
	Input.parse_input_event(ev)

func tap_key(keycode: Key) -> void:
	send_key(keycode, true)
	await wait_frames(1, 1)
	send_key(keycode, false)
	await wait_frames(1, 1)

func canvas_to_input_pos(ctrl: Control, canvas_pos: Vector2) -> Vector2:
	if DisplayServer.get_name() == "headless":
		return ctrl.get_viewport().get_final_transform() * canvas_pos
	return canvas_pos

func hover_control(ctrl: Control) -> void:
	var rect := ctrl.get_global_rect()
	var canvas_center := rect.position + rect.size * 0.5
	if DisplayServer.get_name() != "headless":
		tree.root.warp_mouse(canvas_center)
	else:
		warp_and_move_mouse(canvas_to_input_pos(ctrl, canvas_center))

func send_control_right_click(ctrl: Control) -> void:
	var rect := ctrl.get_global_rect()
	var canvas_center := rect.position + rect.size * 0.5
	var input_pos := canvas_to_input_pos(ctrl, canvas_center)
	if DisplayServer.get_name() != "headless":
		tree.root.warp_mouse(canvas_center)
		await wait_frames(1, 0)
		var mb_down := InputEventMouseButton.new()
		mb_down.button_index = MOUSE_BUTTON_RIGHT
		mb_down.pressed = true
		mb_down.position = canvas_center
		mb_down.global_position = canvas_center
		Input.parse_input_event(mb_down)
		await wait_frames(1, 1)
		var mb_up := InputEventMouseButton.new()
		mb_up.button_index = MOUSE_BUTTON_RIGHT
		mb_up.pressed = false
		mb_up.position = canvas_center
		mb_up.global_position = canvas_center
		Input.parse_input_event(mb_up)
		await wait_frames(1, 1)
	else:
		await click_screen(input_pos, MOUSE_BUTTON_RIGHT)

# --- 3D Mesh / Skeleton / Material Helpers ---

func collect_mesh_instances(node: Node) -> Array[MeshInstance3D]:
	var out: Array[MeshInstance3D] = []
	if node is MeshInstance3D:
		out.append(node)
	for child in node.get_children():
		out.append_array(collect_mesh_instances(child))
	return out

func compute_world_aabb(meshes: Array[MeshInstance3D]) -> AABB:
	var initialized := false
	var combined := AABB()
	for m in meshes:
		if not m.visible or m.mesh == null:
			continue
		var local_aabb := m.mesh.get_aabb()
		var xf := m.global_transform
		var corners := [
			local_aabb.position,
			local_aabb.position + Vector3(local_aabb.size.x, 0, 0),
			local_aabb.position + Vector3(0, local_aabb.size.y, 0),
			local_aabb.position + Vector3(0, 0, local_aabb.size.z),
			local_aabb.position + Vector3(local_aabb.size.x, local_aabb.size.y, 0),
			local_aabb.position + Vector3(local_aabb.size.x, 0, local_aabb.size.z),
			local_aabb.position + Vector3(0, local_aabb.size.y, local_aabb.size.z),
			local_aabb.position + local_aabb.size,
		]
		for c in corners:
			var wc: Vector3 = xf * c
			if not initialized:
				combined = AABB(wc, Vector3.ZERO)
				initialized = true
			else:
				combined = combined.expand(wc)
	return combined

func get_bone_world_transform(skel: Skeleton3D, bone_name: String) -> Transform3D:
	var idx := skel.find_bone(bone_name)
	if idx == -1:
		return Transform3D.IDENTITY
	return skel.global_transform * skel.get_bone_global_pose(idx)

func compute_sword_palm_dot(skel: Skeleton3D, sword_vis: Node3D) -> float:
	var p_idx := skel.find_bone("index_01_r")
	var p_pnk := skel.find_bone("pinky_01_r")
	if p_idx == -1 or p_pnk == -1:
		return 0.0
	var pos_idx := (skel.global_transform * skel.get_bone_global_pose(p_idx)).origin
	var pos_pnk := (skel.global_transform * skel.get_bone_global_pose(p_pnk)).origin
	var palm_axis := (pos_idx - pos_pnk).normalized()
	var meshes := collect_mesh_instances(sword_vis)
	if meshes.is_empty() or meshes[0].mesh == null:
		return 0.0
	var mi := meshes[0]
	var aabb := mi.mesh.get_aabb()
	var max_axis := Vector3.RIGHT
	if aabb.size.y >= aabb.size.x and aabb.size.y >= aabb.size.z:
		max_axis = Vector3.UP
	elif aabb.size.z >= aabb.size.x and aabb.size.z >= aabb.size.y:
		max_axis = Vector3.BACK
	var geom_dir := (mi.global_transform.basis * max_axis).normalized()
	var center_dir := (mi.global_transform * aabb.get_center() - mi.global_transform.origin).normalized()
	if center_dir.length_squared() > 0.001 and geom_dir.dot(center_dir) < 0.0:
		geom_dir = -geom_dir
	return palm_axis.dot(geom_dir)

# --- UI & Text Helpers ---

func has_cyrillic(text: String) -> bool:
	for i in range(text.length()):
		var cp := text.unicode_at(i)
		if cp >= 0x0400 and cp <= 0x04FF:
			return true
	return false

func has_fallback_emoji(text: String) -> bool:
	const FORBIDDEN_CHARS := ["🎯", "⚔", "🏃", "🎒", "📜", "❤", "💧", "🛡", "ᛯ", "🔥", "❄", "🧪", "✕"]
	for ch in FORBIDDEN_CHARS:
		if text.find(ch) != -1:
			return true
	return false

func collect_visible_labels(node: Node) -> Array[Label]:
	var out: Array[Label] = []
	if node is Control and not node.is_visible_in_tree():
		return out
	if node is Label:
		out.append(node)
	for child in node.get_children():
		out.append_array(collect_visible_labels(child))
	return out

func control_within_viewport(ctrl: Control, _vp_size: Vector2 = Vector2.ZERO) -> bool:
	var vp := ctrl.get_viewport_rect().size
	var r := ctrl.get_global_rect()
	return r.position.x >= -0.5 and r.position.y >= -0.5 and (r.position.x + r.size.x) <= (vp.x + 0.5) and (r.position.y + r.size.y) <= (vp.y + 0.5)

# --- Screenshot Capture Helper ---

func save_screenshot(name: String) -> String:
	if not shots_enabled or DisplayServer.get_name() == "headless":
		return ""
	DirAccess.make_dir_recursive_absolute(SHOTS_DIR)
	await wait_frames(3, 1)
	var tex := tree.root.get_texture()
	if tex == null:
		fail("Viewport texture is null during screenshot capture: " + name)
		return ""
	var img := tex.get_image()
	if img == null or img.is_empty():
		fail("Captured viewport image is empty: " + name)
		return ""
	var path := "%s/%s.png" % [SHOTS_DIR, name]
	var err := img.save_png(path)
	assert_eq(err, OK, "save_png must succeed for " + path)
	# Basic non-uniformity check (must not be a blank solid screen)
	var w := img.get_width()
	var h := img.get_height()
	var c0 := img.get_pixel(0, 0)
	var varied := false
	for sx in [w / 4, w / 2, (w * 3) / 4]:
		for sy in [h / 4, h / 2, (h * 3) / 4]:
			if img.get_pixel(sx, sy) != c0:
				varied = true
				break
		if varied:
			break
	assert_true(varied, "Screenshot must contain rendered pixels, not uniform solid color: " + name)
	return path
