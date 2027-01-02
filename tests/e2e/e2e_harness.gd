extends RefCounted
class_name E2EHarness

const OVERWORLD_PATH := "res://scenes/world/ValgardOverworld.tscn"
const CATACOMBS_PATH := "res://scenes/world/LostCatacombs.tscn"
const NECROPOLIS_PATH := "res://scenes/world/ObsidianNecropolis.tscn"
const CRAGPASS_PATH := "res://scenes/world/Act2_Cragpass.tscn"
const ROTMIRE_PATH := "res://scenes/world/Act3_Rotmire.tscn"
const MAIN_MENU_PATH := "res://scenes/ui/MainMenu.tscn"
const ENDING_PATH := "res://scenes/ui/EndingScreen.tscn"

const FORBIDDEN_EMOJIS := [
	"🎯", "⚔", "🏃", "🎒", "📜", "❤", "💧", "🛡", "ᛯ",
	"🔥", "❄", "🧪", "✕", "📦", "🛒", "💰", "✔", "⏳",
	"🔒", "★", "📖", "✦"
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

	func pop_warnings() -> Array[String]:
		_mutex.lock()
		var copy: Array[String] = warnings.duplicate()
		warnings.clear()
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
var require_gpu := false

var results: Array[Dictionary] = []
var _current_test := {}
var _current_failures: Array[String] = []
var _expected_error_substrings: Array[String] = []
var _pending_reason := ""
var _saved_backup: Dictionary = {}

var _e2e_save_dir := ""

func _init(p_tree: SceneTree, p_shots: bool = false, p_verbose: bool = false, p_require_gpu: bool = false) -> void:
	tree = p_tree
	shots_enabled = p_shots
	verbose = p_verbose
	require_gpu = p_require_gpu
	logger = E2ELogger.new()
	OS.add_logger(logger)
	_e2e_save_dir = "user://saves_e2e_%d" % OS.get_process_id()
	if ss() != null:
		ss().SavesDirectoryOverride = _e2e_save_dir
		ss().ResetActiveSlot()
	clear_saves_dir()

func shutdown() -> void:
	clear_saves_dir()
	var abs_dir := _saves_abs_dir()
	if DirAccess.dir_exists_absolute(abs_dir):
		DirAccess.remove_absolute(abs_dir)
	if ss() != null:
		ss().SavesDirectoryOverride = ""
		ss().ResetActiveSlot()
	if logger != null:
		OS.remove_logger(logger)
		logger = null

# --- Save Isolation ---

func _saves_abs_dir() -> String:
	if _e2e_save_dir != "":
		return ProjectSettings.globalize_path(_e2e_save_dir)
	return ProjectSettings.globalize_path("user://saves")

func _backup_user_saves() -> void:
	pass

func clear_saves_dir() -> void:
	if ss() != null:
		ss().ResetActiveSlot()
	var abs_dir := _saves_abs_dir()
	if not DirAccess.dir_exists_absolute(abs_dir):
		DirAccess.make_dir_recursive_absolute(abs_dir)
		return
	var dir := DirAccess.open(abs_dir)
	if dir == null:
		return
	dir.list_dir_begin()
	while true:
		var fn := dir.get_next()
		if fn == "":
			break
		if not dir.current_is_dir():
			DirAccess.remove_absolute(abs_dir.path_join(fn))
	dir.list_dir_end()

func _restore_user_saves() -> void:
	pass

# --- Autoload Accessors ---

func gm() -> Node:
	return tree.root.get_node_or_null("GameManager")

func qm() -> Node:
	return tree.root.get_node_or_null("QuestManager")

func ss() -> Node:
	return tree.root.get_node_or_null("SaveSystem")

func eb() -> Node:
	return tree.root.get_node_or_null("EventBus")

# --- Test Lifecycle ---

func begin_test(tier: int, test_id: String, feature_id: String, title: String) -> void:
	logger.clear()
	_current_failures.clear()
	_expected_error_substrings.clear()
	_pending_reason = ""
	_current_test = {
		"tier": tier,
		"id": test_id,
		"feature": feature_id,
		"title": title,
	}

func allow_expected_error(substring: String) -> void:
	_expected_error_substrings.append(substring)

func mark_pending(reason: String) -> void:
	_pending_reason = reason

func pop_captured_errors() -> Array[String]:
	return logger.pop_errors()

func end_test() -> String:
	var errs := logger.pop_errors()
	for err in errs:
		var expected := false
		for sub in _expected_error_substrings:
			if err.find(sub) != -1:
				expected = true
				break
		if not expected:
			_current_failures.append("Runtime error: " + err)

	var status := "PASS"
	if not _current_failures.is_empty():
		status = "FAIL"
	elif _pending_reason != "":
		status = "PENDING"

	var record := {
		"tier": _current_test.get("tier", 0),
		"id": _current_test.get("id", "?"),
		"feature": _current_test.get("feature", "?"),
		"title": _current_test.get("title", ""),
		"status": status,
		"passed": status == "PASS",
		"pending": status == "PENDING",
		"pending_reason": _pending_reason,
		"failures": _current_failures.duplicate(),
	}
	results.append(record)

	if status == "PENDING":
		print("[PENDING] [T%d][%s] %s — %s (%s)" % [
			record["tier"], record["feature"], record["id"], record["title"], _pending_reason
		])
	else:
		print("[%s] [T%d][%s] %s — %s" % [
			status, record["tier"], record["feature"], record["id"], record["title"]
		])
		if status == "FAIL":
			for f in _current_failures:
				print("       -> %s" % f)

	_current_test = {}
	return status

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
	if val == null or (val is Object and not is_instance_valid(val)):
		_current_failures.append("Expected non-null valid object: " + msg)
		return false
	return true

func assert_null(val: Variant, msg: String) -> bool:
	if val != null and (not (val is Object) or is_instance_valid(val)):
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

# --- Scene & Lifecycle Helpers ---

func set_viewport_resolution(res: Vector2i) -> void:
	if DisplayServer.get_name() != "headless":
		if DisplayServer.window_get_size() != res:
			DisplayServer.window_set_size(res)
	if tree.root.size != res:
		tree.root.size = res

func wait_frames(proc_frames: int = 2, phys_frames: int = 2) -> void:
	for _i in range(proc_frames):
		await tree.process_frame
	for _j in range(phys_frames):
		await tree.physics_frame

func wait_seconds(seconds: float) -> void:
	var timer := tree.create_timer(seconds)
	await timer.timeout

func load_scene(scene_path: String, reset_new_game: bool = true, res: Vector2i = Vector2i(1920, 1080)) -> Dictionary:
	await cleanup_scene()
	set_viewport_resolution(res)
	if reset_new_game:
		if gm() != null:
			gm().ResetNewGame()
		if ss() != null:
			ss().ResetActiveSlot()
	var packed: PackedScene = null
	if gm() != null:
		packed = gm().GetOrLoadPinnedScene(scene_path)
	else:
		packed = ResourceLoader.load(scene_path) as PackedScene
	assert_not_null(packed, "Scene must load: " + scene_path)
	if packed == null:
		return {}
	var scene := packed.instantiate()
	assert_not_null(scene, "Scene must instantiate: " + scene_path)
	if scene == null:
		return {}
	tree.root.add_child(scene)
	tree.current_scene = scene
	await wait_frames(4, 3)
	return get_scene_context()

func get_scene_context() -> Dictionary:
	var scene := tree.current_scene
	if scene == null:
		return {}
	var nav_regions: Array[NavigationRegion3D] = []
	var nav_container := scene.get_node_or_null("NavigationRegions")
	if nav_container != null:
		for ch in nav_container.get_children():
			if ch is NavigationRegion3D:
				nav_regions.append(ch)
	var legacy_nav := scene.get_node_or_null("NavigationRegion3D") as NavigationRegion3D
	if nav_regions.is_empty() and legacy_nav != null:
		nav_regions.append(legacy_nav)
	return {
		"scene": scene,
		"hero": tree.get_first_node_in_group("Hero"),
		"cam_rig": scene.get_node_or_null("IsoCameraRig"),
		"cam3d": tree.root.get_camera_3d(),
		"hud": scene.get_node_or_null("DebugCombatUI"),
		"inv_ui": scene.get_node_or_null("InventoryUI"),
		"nav_region": nav_regions[0] if not nav_regions.is_empty() else null,
		"nav_regions": nav_regions,
	}

func cleanup_scene() -> void:
	tree.paused = false
	for wi in tree.get_nodes_in_group("WorldItems"):
		if is_instance_valid(wi):
			wi.queue_free()
	if tree.current_scene != null and is_instance_valid(tree.current_scene):
		tree.current_scene.queue_free()
	tree.current_scene = null
	await wait_frames(3, 1)

# --- Input & Traversal Helpers ---

func click_world_point(cam3d: Camera3D, world_pos: Vector3, button: MouseButton = MOUSE_BUTTON_LEFT) -> void:
	var screen_pos := cam3d.unproject_position(world_pos)
	tree.root.warp_mouse(screen_pos)
	var mb_down := InputEventMouseButton.new()
	mb_down.button_index = button
	mb_down.pressed = true
	mb_down.position = screen_pos
	mb_down.global_position = screen_pos
	Input.parse_input_event(mb_down)
	await wait_frames(1, 2)
	var mb_up := InputEventMouseButton.new()
	mb_up.button_index = button
	mb_up.pressed = false
	mb_up.position = screen_pos
	mb_up.global_position = screen_pos
	Input.parse_input_event(mb_up)
	await wait_frames(1, 1)

func tap_key(keycode: Key) -> void:
	var ev_d := InputEventKey.new()
	ev_d.keycode = keycode
	ev_d.physical_keycode = keycode
	ev_d.pressed = true
	Input.parse_input_event(ev_d)
	await wait_frames(1, 1)
	var ev_u := InputEventKey.new()
	ev_u.keycode = keycode
	ev_u.physical_keycode = keycode
	ev_u.pressed = false
	Input.parse_input_event(ev_u)
	await wait_frames(1, 1)

func probe_body_walk(hero: CharacterBody3D, start_pos: Vector3, end_pos: Vector3, speed: float = 5.0, max_steps: int = 120) -> Dictionary:
	hero.CancelNavigation()
	hero.global_position = start_pos
	hero.velocity = Vector3.ZERO
	hero.reset_physics_interpolation()
	await wait_frames(1, 3)

	var max_dy := 0.0
	var prev_y := hero.global_position.y
	var reached := false
	var min_progress := 999999.0
	var dt := 1.0 / 60.0

	for _step in range(max_steps):
		var flat_delta := Vector2(end_pos.x - hero.global_position.x, end_pos.z - hero.global_position.z)
		var dist := flat_delta.length()
		min_progress = minf(min_progress, dist)
		if dist <= 0.65:
			reached = true
			break
		var dir2 := flat_delta / dist
		hero.velocity = Vector3(dir2.x * speed, -4.0, dir2.y * speed)
		hero.move_and_slide()
		await tree.physics_frame
		var dy := absf(hero.global_position.y - prev_y)
		if dy > max_dy:
			max_dy = dy
		prev_y = hero.global_position.y

	hero.velocity = Vector3.ZERO
	return {
		"reached": reached,
		"final_pos": hero.global_position,
		"dist_to_end": Vector2(end_pos.x - hero.global_position.x, end_pos.z - hero.global_position.z).length(),
		"max_dy_per_tick": max_dy,
	}

# --- Inspection Helpers ---

func find_forbidden_glyphs(text: String) -> Array[String]:
	var found: Array[String] = []
	for ch in FORBIDDEN_EMOJIS:
		if text.find(ch) != -1:
			found.append(ch)
	for i in text.length():
		var code := text.unicode_at(i)
		if code >= 0x0400 and code <= 0x04FF:
			var c := text.substr(i, 1)
			if not found.has(c):
				found.append(c)
	return found

func collect_all_labels_recursive(node: Node) -> Array[Node]:
	var out: Array[Node] = []
	if node is Label or node is Button or node is Label3D:
		out.append(node)
	for child in node.get_children():
		out.append_array(collect_all_labels_recursive(child))
	return out

func find_first_solid_layer_mask(node: Node) -> int:
	if node is StaticBody3D:
		return int(node.collision_layer)
	for child in node.get_children():
		var m := find_first_solid_layer_mask(child)
		if m != 0:
			return m
	return 0
