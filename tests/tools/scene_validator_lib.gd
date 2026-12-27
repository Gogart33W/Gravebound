extends RefCounted
class_name SceneValidatorLib

# Automated Mathematical Scene Validator (V1..V6)
# Grounded in Hero metric (capsule radius=0.40m, road half-width=1.80m -> 3.60m full road width).

const ROAD_CLEAR_DEFAULT := 2.50
const ROAD_CLEAR_FURNITURE := 3.20 # RoadSign, LanternPost, LorePedestal, QuestPickupNode
const GATE_MIN_CLEAR_ROAD := 3.60
const GATE_MIN_CLEAR_MINOR := 2.50
const GATE_MAX_THICK_RATIO := 2.20
const OBB_MAX_PEN := 0.15
const WALL_TELESCOPE_MAX_PEN := 0.65
const PILLAR_MAX_SIZE := 1.20
const INTERIOR_MIN_GAP := 2.50
const INTERIOR_FLUSH_EPS := 0.05
const COURTYARD_MAX_YAW_ERR_DEG := 12.0
const GROUND_MAX_DY := 0.15
const MM_ROAD_CLEAR_MIN := 2.50

const BANNED_ASSETS := [
	"rock_moss_set_02",
	"wooden_barrels_01",
	"wine_barrel_01",
	"dead_tree_trunk_02",
	"tree_pineTallA_detailed",
	"tree_pineRoundA",
]

class OBB2D:
	var id: String = ""
	var prop_name: String = ""
	var scene_file: String = ""
	var category: String = "prop" # wall, fence, pillar, gate, building, bridge, boulder, tree, prop, mm_col
	var style: String = "" # iron_cemetery, stone_fort, stone_ruin
	var center: Vector2 = Vector2.ZERO
	var ux: Vector2 = Vector2(1, 0)
	var uz: Vector2 = Vector2(0, 1)
	var hx: float = 0.5
	var hz: float = 0.5
	var ymin: float = -1.0
	var ymax: float = 1.0
	var yaw_deg: float = 0.0
	var is_circle: bool = false
	var aabb_min: Vector2 = Vector2.ZERO
	var aabb_max: Vector2 = Vector2.ZERO
	var node: Node3D = null
	var length_axis: int = 0 # 0 = ux, 1 = uz (longer horizontal axis)

	func compute_aabb() -> void:
		var ex := absf(ux.x) * hx + absf(uz.x) * hz
		var ez := absf(ux.y) * hx + absf(uz.y) * hz
		aabb_min = Vector2(center.x - ex, center.y - ez)
		aabb_max = Vector2(center.x + ex, center.y + ez)
		length_axis = 0 if hx >= hz else 1

	func sample_9() -> Array[Vector2]:
		var pts: Array[Vector2] = [center]
		for sx in [-1.0, 0.0, 1.0]:
			for sz in [-1.0, 0.0, 1.0]:
				if sx == 0.0 and sz == 0.0:
					continue
				pts.append(center + ux * (hx * sx) + uz * (hz * sz))
		return pts

	func length_dir() -> Vector2:
		return ux if length_axis == 0 else uz

	func half_length() -> float:
		return hx if length_axis == 0 else hz

	func half_thickness() -> float:
		return hz if length_axis == 0 else hx

	func endpoints() -> Array[Vector2]:
		var d := length_dir()
		var hl := half_length()
		return [center - d * hl, center + d * hl]


static func _seg_dist(p: Vector2, a: Vector2, b: Vector2) -> float:
	var ab := b - a
	var l2 := ab.length_squared()
	if l2 < 1e-6:
		return p.distance_to(a)
	var t := clampf((p - a).dot(ab) / l2, 0.0, 1.0)
	return p.distance_to(a + ab * t)


static func _poly_dist(p: Vector2, polylines: Array) -> float:
	var best := 1e9
	for poly in polylines:
		for i in range(poly.size() - 1):
			var d := _seg_dist(p, poly[i], poly[i + 1])
			if d < best:
				best = d
	return best


static func _seg_intersect_2d(a: Vector2, b: Vector2, c: Vector2, d: Vector2) -> Variant:
	var r := b - a
	var s := d - c
	var denom := r.x * s.y - r.y * s.x
	if absf(denom) < 1e-6:
		return null
	var qmp := c - a
	var t := (qmp.x * s.y - qmp.y * s.x) / denom
	var u := (qmp.x * r.y - qmp.y * r.x) / denom
	if t >= 0.0 and t <= 1.0 and u >= 0.0 and u <= 1.0:
		return a + r * t
	return null


static func _sat_penetration(a: OBB2D, b: OBB2D) -> float:
	# Quick AABB reject
	if a.aabb_max.x < b.aabb_min.x or b.aabb_max.x < a.aabb_min.x:
		return 0.0
	if a.aabb_max.y < b.aabb_min.y or b.aabb_max.y < a.aabb_min.y:
		return 0.0
	# Vertical overlap check (> 0.15m)
	var oy := minf(a.ymax, b.ymax) - maxf(a.ymin, b.ymin)
	if oy <= 0.15:
		return 0.0

	var axes: Array[Vector2] = [a.ux, a.uz, b.ux, b.uz]
	if a.is_circle and b.is_circle:
		return maxf(0.0, (a.hx + b.hx) - a.center.distance_to(b.center))
	if a.is_circle or b.is_circle:
		var circ := a if a.is_circle else b
		var box := b if a.is_circle else a
		var d := circ.center - box.center
		var lx := clampf(d.dot(box.ux), -box.hx, box.hx)
		var lz := clampf(d.dot(box.uz), -box.hz, box.hz)
		var closest := box.center + box.ux * lx + box.uz * lz
		return maxf(0.0, circ.hx - circ.center.distance_to(closest))

	var min_pen := 1e9
	var delta := b.center - a.center
	for axis in axes:
		if axis.length_squared() < 1e-6:
			continue
		var ax := axis.normalized()
		var ra := absf(a.ux.dot(ax)) * a.hx + absf(a.uz.dot(ax)) * a.hz
		var rb := absf(b.ux.dot(ax)) * b.hx + absf(b.uz.dot(ax)) * b.hz
		var dist := absf(delta.dot(ax))
		var pen := (ra + rb) - dist
		if pen <= 0.0:
			return 0.0
		if pen < min_pen:
			min_pen = pen
	return min_pen


static func _obb_edge_gap(a: OBB2D, b: OBB2D) -> float:
	if _sat_penetration(a, b) > 0.0:
		return 0.0
	var axes: Array[Vector2] = [a.ux, a.uz, b.ux, b.uz]
	var max_sep := -1e9
	var delta := b.center - a.center
	for axis in axes:
		if axis.length_squared() < 1e-6:
			continue
		var ax := axis.normalized()
		var ra := absf(a.ux.dot(ax)) * a.hx + absf(a.uz.dot(ax)) * a.hz
		var rb := absf(b.ux.dot(ax)) * b.hx + absf(b.uz.dot(ax)) * b.hz
		var sep := absf(delta.dot(ax)) - (ra + rb)
		if sep > max_sep:
			max_sep = sep
	# Approximate corner Euclidean distance if separated on 2 orthogonal axes
	if max_sep > 0.0:
		return max_sep
	return 0.0


static func _classify_prop(prop_name: String, scene_file: String) -> Array[String]:
	var ln := prop_name.to_lower()
	var lf := scene_file.to_lower()
	var cat := "prop"
	var style := ""
	if lf.find("cemeteryfencegate") != -1 or ln.find("cemgate") != -1:
		cat = "gate"
		style = "iron_cemetery"
	elif lf.find("cemeteryfence") != -1 or lf.find("ironfence") != -1 or ln.find("cemfence") != -1 or ln.find("cempillar") != -1 or ln.find("cemgateflank") != -1:
		cat = "fence"
		style = "iron_cemetery"
	elif lf.find("fortwallgate") != -1 or lf.find("embergate") != -1 or lf.find("ashgraveslanternarch") != -1 or ln.find("gate") != -1 and (lf.find("gate") != -1 or ln.find("embergate") != -1):
		cat = "gate"
		style = "stone_fort"
	elif lf.find("abbeyarch") != -1 or ln.find("abbeyarch") != -1:
		cat = "gate"
		style = "stone_ruin"
	elif lf.find("fortwallstraight") != -1 or ln.find("fortwall") != -1:
		cat = "wall"
		style = "stone_fort"
	elif lf.find("forttowerround") != -1 or ln.find("forttower") != -1:
		cat = "tower"
		style = "stone_fort"
	elif lf.find("abbeywall") != -1 or lf.find("ruinedwall") != -1 or lf.find("ruinedstonewall") != -1 or lf.find("castlehalfwall") != -1 or ln.find("wall") != -1:
		cat = "wall"
		style = "stone_ruin"
	elif lf.find("abbeypillar") != -1 or ln.find("pillar") != -1 or ln.find("column") != -1:
		cat = "pillar"
		style = "stone_ruin"
	elif lf.find("oakhavenkeep") != -1 or lf.find("oakhavenhouse") != -1 or lf.find("blacksmithforge") != -1 or lf.find("marketstall") != -1 or ln.begins_with("oakhavenhouse") or ln.begins_with("oakhavenchapel") or ln.begins_with("oakhaventavern") or ln.begins_with("marketstall") or ln.begins_with("bazaar_stall") or ln == "quartermaster_stall" or ln == "alchemymarketstall":
		cat = "building"
	elif lf.find("bridge") != -1 or ln.find("bridge") != -1:
		cat = "bridge"
	elif lf.find("boulder") != -1 or lf.find("rock") != -1 or lf.find("spire") != -1 or ln.find("rock") != -1 or ln.find("spire") != -1:
		cat = "boulder"
	elif lf.find("tree") != -1 or ln.find("tree") != -1:
		cat = "tree"
	return [cat, style]


static func _build_obb_from_shape(cs: CollisionShape3D, prop_name: String, scene_file: String, node_ref: Node3D, is_mm_col: bool = false) -> OBB2D:
	if cs.shape == null:
		return null
	var gt := cs.global_transform
	var sx := gt.basis.x.length()
	var sy := gt.basis.y.length()
	var sz := gt.basis.z.length()
	var ux := Vector2(gt.basis.x.x, gt.basis.x.z)
	var uz := Vector2(gt.basis.z.x, gt.basis.z.z)
	if ux.length_squared() < 1e-6 or uz.length_squared() < 1e-6:
		return null
	ux = ux.normalized()
	uz = uz.normalized()

	var obb := OBB2D.new()
	obb.id = str(cs.get_path())
	obb.prop_name = prop_name
	obb.scene_file = scene_file
	obb.node = node_ref
	obb.center = Vector2(gt.origin.x, gt.origin.z)
	obb.ux = ux
	obb.uz = uz
	obb.yaw_deg = rad_to_deg(atan2(ux.y, ux.x))

	var cls := _classify_prop(prop_name, scene_file)
	obb.category = "mm_col" if is_mm_col else cls[0]
	obb.style = cls[1]

	var hy := 1.0
	if cs.shape is BoxShape3D:
		var bs := cs.shape as BoxShape3D
		obb.hx = bs.size.x * 0.5 * sx
		hy = bs.size.y * 0.5 * sy
		obb.hz = bs.size.z * 0.5 * sz
		obb.is_circle = false
	elif cs.shape is CylinderShape3D:
		var cyl := cs.shape as CylinderShape3D
		var r := cyl.radius * maxf(sx, sz)
		obb.hx = r
		obb.hz = r
		hy = cyl.height * 0.5 * sy
		obb.is_circle = true
	elif cs.shape is CapsuleShape3D:
		var cap := cs.shape as CapsuleShape3D
		var r := cap.radius * maxf(sx, sz)
		obb.hx = r
		obb.hz = r
		hy = cap.height * 0.5 * sy
		obb.is_circle = true
	elif cs.shape is SphereShape3D:
		var sph := cs.shape as SphereShape3D
		var r := sph.radius * maxf(sx, maxf(sy, sz))
		obb.hx = r
		obb.hz = r
		hy = r
		obb.is_circle = true
	else:
		return null

	obb.ymin = gt.origin.y - hy
	obb.ymax = gt.origin.y + hy
	obb.compute_aabb()
	return obb


static func _find_prop_root(n: Node, scene_root: Node) -> Node3D:
	var cur := n
	var top: Node3D = null
	while cur != null and cur != scene_root:
		if cur is Node3D and cur.scene_file_path != "":
			top = cur as Node3D
		cur = cur.get_parent()
	return top if top != null else (n as Node3D)


static func _collect_shapes(root: Node, scene_root: Node, out_obbs: Array[OBB2D], seen_props: Dictionary) -> void:
	for child in root.get_children():
		if child.name == "TerrainBody" or child.name == "RiverWaterColliders" or child.name.begins_with("StoneBridge_") and child.name.ends_with("_Walkable"):
			continue
		if child.name.begins_with("Floor") or child.name.begins_with("Wall") and child.get_parent() != null and child.get_parent().name == "NavigationRegion3D":
			# Dungeon perimeter StaticBody3Ds: collect for V4A wall checks if needed, skip floor slabs
			if child.name.begins_with("Floor"):
				continue
		if child.name == "GateBarrier" or child.name.begins_with("CragpassCliff_") or child.name.begins_with("ObsidianPassCliff_") or child.name.begins_with("PlateauRimCliff_") or child.name.begins_with("RotmireBankCliff_"):
			continue

		if child is StaticBody3D:
			var sb := child as StaticBody3D
			var is_solid := (sb.collision_layer & 16) != 0
			var is_mm := sb.name == "SolidTreeAndBoulderColliders"
			var is_inline := sb.name == "InlineSolidPropColliders"
			if is_solid or (sb.collision_layer & 8) != 0:
				for sub in sb.get_children():
					if sub is CollisionShape3D and not (sub as CollisionShape3D).disabled:
						var cs := sub as CollisionShape3D
						var pname := ""
						var sfile := ""
						var pref: Node3D = null
						if is_inline:
							pname = cs.name.substr(4) if cs.name.begins_with("Col_") else cs.name
							var found := scene_root.find_child(pname, true, false)
							if found is Node3D:
								pref = found as Node3D
								sfile = pref.scene_file_path
								seen_props[pref] = true
						elif is_mm:
							pname = cs.name
						else:
							pref = _find_prop_root(sb, scene_root)
							if pref != null:
								pname = pref.name
								sfile = pref.scene_file_path
								seen_props[pref] = true
							else:
								pname = sb.name
						if is_solid:
							var obb := _build_obb_from_shape(cs, pname, sfile, pref, is_mm)
							if obb != null:
								out_obbs.append(obb)
		else:
			_collect_shapes(child, scene_root, out_obbs, seen_props)


static func _collect_all_tracked_props(scene: Node) -> Array[Node3D]:
	var props: Array[Node3D] = []
	var queue: Array[Node] = [scene]
	while not queue.is_empty():
		var cur: Node = queue.pop_front()
		for c in cur.get_children():
			if c.name == "Hero" or c.name == "FoliageMultiMeshes" or c.name == "NavigationRegion3D" or c.name == "RiverWater":
				continue
			if c is Node3D and c.scene_file_path != "":
				var sf: String = c.scene_file_path
				if sf.find("/actors/") == -1 and sf.find("/vfx/") == -1 and sf.find("/ui/") == -1 and sf.find("/items/") == -1:
					props.append(c as Node3D)
				continue
			queue.append(c)
	return props


static func _visual_obb_fallback(node: Node3D) -> OBB2D:
	var min_p := Vector3(1e9, 1e9, 1e9)
	var max_p := Vector3(-1e9, -1e9, -1e9)
	var found := false
	var q: Array[Node] = [node]
	while not q.is_empty():
		var cur: Node = q.pop_front()
		if cur is MeshInstance3D:
			var mi := cur as MeshInstance3D
			if mi.mesh != null:
				var aabb := mi.mesh.get_aabb()
				var rel := node.global_transform.affine_inverse() * mi.global_transform
				for ix in [0.0, 1.0]:
					for iy in [0.0, 1.0]:
						for iz in [0.0, 1.0]:
							var corner := rel * (aabb.position + aabb.size * Vector3(ix, iy, iz))
							min_p = min_p.min(corner)
							max_p = max_p.max(corner)
							found = true
		for ch in cur.get_children():
			q.append(ch)
	var obb := OBB2D.new()
	obb.prop_name = node.name
	obb.scene_file = node.scene_file_path
	obb.node = node
	var cls := _classify_prop(node.name, node.scene_file_path)
	obb.category = cls[0]
	obb.style = cls[1]
	var gt := node.global_transform
	var ux := Vector2(gt.basis.x.x, gt.basis.x.z)
	var uz := Vector2(gt.basis.z.x, gt.basis.z.z)
	obb.ux = ux.normalized() if ux.length_squared() > 1e-6 else Vector2(1, 0)
	obb.uz = uz.normalized() if uz.length_squared() > 1e-6 else Vector2(0, 1)
	if found:
		var sx := gt.basis.x.length()
		var sy := gt.basis.y.length()
		var sz := gt.basis.z.length()
		var local_c := (min_p + max_p) * 0.5
		var wc := gt * local_c
		obb.center = Vector2(wc.x, wc.z)
		obb.hx = maxf(0.15, (max_p.x - min_p.x) * 0.5 * sx)
		obb.hz = maxf(0.15, (max_p.z - min_p.z) * 0.5 * sz)
		obb.ymin = wc.y - (max_p.y - min_p.y) * 0.5 * sy
		obb.ymax = wc.y + (max_p.y - min_p.y) * 0.5 * sy
	else:
		obb.center = Vector2(gt.origin.x, gt.origin.z)
		obb.hx = 0.4
		obb.hz = 0.4
		obb.ymin = gt.origin.y
		obb.ymax = gt.origin.y + 1.5
	obb.yaw_deg = rad_to_deg(atan2(obb.ux.y, obb.ux.x))
	obb.compute_aabb()
	return obb


static func validate_scene(scene: Node, scene_id: String, scene_path: String) -> Dictionary:
	var violations: Array[Dictionary] = []
	var stats := {
		"scene_id": scene_id,
		"scene_path": scene_path,
		"solid_obbs": 0,
		"tracked_props": 0,
		"gates": 0,
	}

	var obbs: Array[OBB2D] = []
	var seen_props := {}
	_collect_shapes(scene, scene, obbs, seen_props)
	stats["solid_obbs"] = obbs.size()

	var tracked_props := _collect_all_tracked_props(scene)
	stats["tracked_props"] = tracked_props.size()

	var prop_obbs: Array[OBB2D] = []
	for o in obbs:
		if o.category != "mm_col":
			prop_obbs.append(o)

	# Also ensure every tracked prop without Layer-16 collider (e.g., LorePedestal, RunicObelisk, QuestPickupNode, RoadSign, LanternPost) is represented for V1/V4/V5
	var extra_prop_obbs: Array[OBB2D] = []
	for p in tracked_props:
		if not seen_props.has(p):
			extra_prop_obbs.append(_visual_obb_fallback(p))

	var all_prop_obbs: Array[OBB2D] = []
	all_prop_obbs.append_array(prop_obbs)
	all_prop_obbs.append_array(extra_prop_obbs)

	var tb = null
	var polylines := []
	if scene_id == "overworld":
		var tb_script := load("res://scripts/world/TerrainBuilder.cs")
		if tb_script != null:
			tb = tb_script.new()
			polylines = tb.GetRoadPolylines()

	# =========================================================================
	# V1: Road & Approach Clearance (Overworld)
	# =========================================================================
	if scene_id == "overworld" and not polylines.is_empty():
		var checked_v1 := {}
		for o in all_prop_obbs:
			if o.category in ["gate", "bridge", "mm_col"]:
				continue
			if o.prop_name.begins_with("Floor") or o.prop_name.begins_with("AbbeyFloor_") or o.prop_name.begins_with("path_"):
				continue
			if o.prop_name.begins_with("PlateauRimCliff_") or o.prop_name.begins_with("CragpassCliff_") or o.prop_name.begins_with("ObsidianPassCliff_") or o.prop_name.begins_with("RotmireBankCliff_"):
				continue
			if o.prop_name == "RunicFountain" or o.prop_name.begins_with("Fountain_Curb"):
				if o.center.distance_to(Vector2(185.0, -4.0)) <= 4.50:
					continue
			# Oakhaven wall segments terminate at gatehouse piers (~2.6-3.0m from road centerline) - only check non-wall/non-gate props or walls < 2.3m
			var is_furn := (
				o.scene_file.find("RoadSign") != -1 or o.prop_name.begins_with("RoadSign") or
				o.scene_file.find("LanternPost") != -1 or o.prop_name.find("Lantern") != -1 or
				o.scene_file.find("LorePedestal") != -1 or o.prop_name.begins_with("LorePedestal") or
				o.scene_file.find("QuestPickupNode") != -1 or o.prop_name.begins_with("Ashbloom_") or o.prop_name.begins_with("CacheDrop_")
			)
			var req := ROAD_CLEAR_FURNITURE if is_furn else ROAD_CLEAR_DEFAULT
			var min_d := 1e9
			for pt in o.sample_9():
				var d := _poly_dist(pt, polylines)
				if d < min_d:
					min_d = d
			if min_d < req:
				var key := o.prop_name + "@" + str(snappedf(o.center.x, 0.1))
				if not checked_v1.has(key):
					checked_v1[key] = true
					violations.append({
						"check": "V1",
						"node": o.prop_name,
						"pos": o.center,
						"msg": "Road clearance %.2fm < %.2fm at (%.1f, %.1f)" % [min_d, req, o.center.x, o.center.y]
					})

	# =========================================================================
	# V2: Gate / Arch Width & Style Match
	# =========================================================================
	var gate_nodes: Array[Node3D] = []
	for p in tracked_props:
		var cls := _classify_prop(p.name, p.scene_file_path)
		if cls[0] == "gate":
			gate_nodes.append(p)
	stats["gates"] = gate_nodes.size()

	for g in gate_nodes:
		var piers: Array[OBB2D] = []
		var q: Array[Node] = [g]
		while not q.is_empty():
			var cur: Node = q.pop_front()
			if cur.name == "GateBarrier" or cur is Area3D:
				continue
			if cur is CollisionShape3D and not (cur as CollisionShape3D).disabled:
				var ob := _build_obb_from_shape(cur as CollisionShape3D, g.name, g.scene_file_path, g)
				if ob != null:
					piers.append(ob)
			for ch in cur.get_children():
				q.append(ch)
		if piers.size() >= 2:
			# Pick the two pier shapes farthest apart
			var best_a := piers[0]
			var best_b := piers[1]
			var best_dist := -1.0
			for i in range(piers.size()):
				for j in range(i + 1, piers.size()):
					var d := piers[i].center.distance_to(piers[j].center)
					if d > best_dist:
						best_dist = d
						best_a = piers[i]
						best_b = piers[j]
			var span_axis := (best_b.center - best_a.center)
			if span_axis.length_squared() > 1e-6:
				var u := span_axis.normalized()
				var ext_a := absf(best_a.ux.dot(u)) * best_a.hx + absf(best_a.uz.dot(u)) * best_a.hz
				var ext_b := absf(best_b.ux.dot(u)) * best_b.hx + absf(best_b.uz.dot(u)) * best_b.hz
				var inner_w := best_dist - (ext_a + ext_b)
				var g_center := (best_a.center + best_b.center) * 0.5
				var on_road := true
				if scene_id == "overworld" and not polylines.is_empty():
					on_road = _poly_dist(g_center, polylines) < 4.5
				var req_w := GATE_MIN_CLEAR_ROAD if on_road else GATE_MIN_CLEAR_MINOR
				if inner_w < req_w:
					violations.append({
						"check": "V2",
						"node": g.name,
						"pos": g_center,
						"msg": "Gate inner_w %.2fm < %.2fm (style=%s)" % [inner_w, req_w, _classify_prop(g.name, g.scene_file_path)[1]]
					})

				# Style & thickness match against neighboring wall/fence segments
				var g_style := _classify_prop(g.name, g.scene_file_path)[1]
				var perp := Vector2(-u.y, u.x)
				var thick_a := 2.0 * (absf(best_a.ux.dot(perp)) * best_a.hx + absf(best_a.uz.dot(perp)) * best_a.hz)
				var thick_b := 2.0 * (absf(best_b.ux.dot(perp)) * best_b.hx + absf(best_b.uz.dot(perp)) * best_b.hz)
				var g_thick := maxf(thick_a, thick_b)
				for w in prop_obbs:
					if w.node == g or (w.category != "wall" and w.category != "fence"):
						continue
					var near_pier := minf(w.center.distance_to(best_a.center), w.center.distance_to(best_b.center))
					# Check distance from wall endpoints to piers
					var eps := w.endpoints()
					var ep_dist := minf(
						minf(eps[0].distance_to(best_a.center), eps[0].distance_to(best_b.center)),
						minf(eps[1].distance_to(best_a.center), eps[1].distance_to(best_b.center))
					)
					if minf(near_pier, ep_dist) < 2.2:
						if g_style == "stone_fort" and w.style == "iron_cemetery" or (g_style == "stone_ruin" and w.style == "iron_cemetery"):
							violations.append({
								"check": "V2",
								"node": g.name,
								"pos": g_center,
								"msg": "Gate style '%s' mismatches adjacent '%s' (%s)" % [g_style, w.style, w.prop_name]
							})
						var adj_thick := 2.0 * w.half_thickness()
						if adj_thick > 0.05 and (g_thick / adj_thick) > GATE_MAX_THICK_RATIO:
							violations.append({
								"check": "V2",
								"node": g.name,
								"pos": g_center,
								"msg": "Gate thickness %.2fm / %s %.2fm = %.2fx > %.2fx" % [g_thick, w.prop_name, adj_thick, g_thick / adj_thick, GATE_MAX_THICK_RATIO]
							})

	# =========================================================================
	# V3A: Pairwise Solid OBB Overlap
	# =========================================================================
	var n_props := prop_obbs.size()
	for i in range(n_props):
		var a := prop_obbs[i]
		for j in range(i + 1, n_props):
			var b := prop_obbs[j]
			if a.node != null and a.node == b.node:
				continue
			if a.prop_name == b.prop_name:
				continue
			var pen := _sat_penetration(a, b)
			if pen <= OBB_MAX_PEN:
				continue
			# Check allowed modular joins
			var cats := [a.category, b.category]
			cats.sort()
			if cats == ["tower", "wall"] and pen <= 2.2:
				# FortWallStraight end seated into FortTowerRound core
				var tower := a if a.category == "tower" else b
				var wall := b if a.category == "tower" else a
				var eps := wall.endpoints()
				var d_end := minf(eps[0].distance_to(tower.center), eps[1].distance_to(tower.center))
				if d_end <= tower.hx + 0.65:
					continue
			if cats == ["gate", "wall"] and pen <= 0.65:
				continue
			if cats == ["fence", "fence"] and pen <= 0.35:
				# Allow fence-to-pillar end-cap join only when one is a pillar (short square <= 0.95m)
				if (a.half_length() <= 0.50 or b.half_length() <= 0.50) and a.center.distance_to(b.center) > 0.8:
					continue
			if cats == ["fence", "gate"] and pen <= 0.45:
				continue
			if cats == ["wall", "wall"]:
				var dot_dir := absf(a.length_dir().dot(b.length_dir()))
				if dot_dir > 0.90:
					if pen > WALL_TELESCOPE_MAX_PEN:
						violations.append({
							"check": "V3A",
							"node": "%s <-> %s" % [a.prop_name, b.prop_name],
							"pos": (a.center + b.center) * 0.5,
							"msg": "Collinear wall telescoping %.2fm > %.2fm" % [pen, WALL_TELESCOPE_MAX_PEN]
						})
					continue
				# Corner perpendicular join up to wall thickness (~1.15m) allowed only at endpoints
				if dot_dir < 0.35 and pen <= 1.15:
					var epa := a.endpoints()
					var epb := b.endpoints()
					var min_ep := minf(
						minf(epa[0].distance_to(epb[0]), epa[0].distance_to(epb[1])),
						minf(epa[1].distance_to(epb[0]), epa[1].distance_to(epb[1]))
					)
					if min_ep <= 1.25:
						continue
			violations.append({
				"check": "V3A",
				"node": "%s <-> %s" % [a.prop_name, b.prop_name],
				"pos": (a.center + b.center) * 0.5,
				"msg": "Solid OBB overlap pen=%.2fm > %.2fm" % [pen, OBB_MAX_PEN]
			})

	# =========================================================================
	# V3B: Perimeter Seam Gaps & Dangling Ends (Overworld compounds)
	# =========================================================================
	if scene_id == "overworld":
		var oakhaven_walls: Array[OBB2D] = []
		var oakhaven_anchors: Array[OBB2D] = []
		var cem_fences: Array[OBB2D] = []
		var cem_anchors: Array[OBB2D] = []
		var abbey_walls: Array[OBB2D] = []
		var abbey_anchors: Array[OBB2D] = []
		for o in prop_obbs:
			if o.prop_name.begins_with("FortWall"):
				if o.category == "wall":
					oakhaven_walls.append(o)
				elif o.category == "gate":
					oakhaven_anchors.append(o)
			elif o.prop_name.begins_with("FortTower") or (o.prop_name.begins_with("Oakhaven") and o.category == "gate"):
				oakhaven_anchors.append(o)
			elif o.prop_name.begins_with("CemFence") or o.prop_name.begins_with("CemGateFlank"):
				cem_fences.append(o)
			elif o.prop_name.begins_with("CemPillar") or o.prop_name.begins_with("CemGate") or o.prop_name.begins_with("AshgravesLanternArch"):
				cem_anchors.append(o)
			elif o.prop_name.begins_with("AbbeyWall"):
				abbey_walls.append(o)
			elif o.prop_name.begins_with("AbbeyArch"):
				abbey_anchors.append(o)

		_check_chain_seams("Oakhaven", oakhaven_walls, oakhaven_anchors, 1.35, 3.60, violations)
		_check_chain_seams("Cemetery", cem_fences, cem_anchors, 0.45, 0.55, violations)
		_check_chain_seams("Abbey", abbey_walls, abbey_anchors, 1.10, 1.40, violations)

		# V3C: Road-Crossing Gatehouse Check (Oakhaven & Cemetery & Abbey hulls)
		if not polylines.is_empty():
			# Oakhaven tower polygon perimeter
			var towers: Array[OBB2D] = []
			for o in oakhaven_anchors:
				if o.category == "tower":
					towers.append(o)
			if towers.size() >= 4:
				var oakh_center := Vector2.ZERO
				for t in towers:
					oakh_center += t.center
				oakh_center /= float(towers.size())
				towers.sort_custom(func(x, y): return atan2(x.center.y - oakh_center.y, x.center.x - oakh_center.x) < atan2(y.center.y - oakh_center.y, y.center.x - oakh_center.x))
				var poly_pts: Array[Vector2] = []
				for t in towers:
					poly_pts.append(t.center)
				_check_road_gatehouse_crossings("Oakhaven", poly_pts, polylines, gate_nodes, violations)

			# Cemetery perimeter rectangle [-208,-172] x [144,176] if CemFence present
			if cem_fences.size() >= 4:
				var cmin := Vector2(1e9, 1e9)
				var cmax := Vector2(-1e9, -1e9)
				for f in cem_fences:
					cmin = cmin.min(f.center)
					cmax = cmax.max(f.center)
				var cem_poly: Array[Vector2] = [
					Vector2(cmin.x, cmin.y), Vector2(cmax.x, cmin.y),
					Vector2(cmax.x, cmax.y), Vector2(cmin.x, cmax.y)
				]
				_check_road_gatehouse_crossings("Cemetery", cem_poly, polylines, gate_nodes, violations)

			# Abbey perimeter rectangle
			if abbey_walls.size() >= 4:
				var amin := Vector2(1e9, 1e9)
				var amax := Vector2(-1e9, -1e9)
				for w in abbey_walls:
					amin = amin.min(w.center)
					amax = amax.max(w.center)
				var abb_poly: Array[Vector2] = [
					Vector2(amin.x, amin.y), Vector2(amax.x, amin.y),
					Vector2(amax.x, amax.y), Vector2(amin.x, amax.y)
				]
				_check_road_gatehouse_crossings("Abbey", abb_poly, polylines, gate_nodes, violations)

	# =========================================================================
	# V4A: Interior Pillar & Walkway Clearance
	# =========================================================================
	for o in prop_obbs:
		if o.category == "pillar":
			var w := o.hx * 2.0
			var d := o.hz * 2.0
			if maxf(w, d) > PILLAR_MAX_SIZE:
				violations.append({
					"check": "V4A",
					"node": o.prop_name,
					"pos": o.center,
					"msg": "Oversized interior pillar %.2fx%.2fm > %.2fm" % [w, d, PILLAR_MAX_SIZE]
				})
	# Check Abbey interior pillar/prop clearances
	if scene_id == "overworld":
		var abbey_items: Array[OBB2D] = []
		for o in prop_obbs:
			if o.prop_name.begins_with("Abbey") and o.category != "gate":
				abbey_items.append(o)
		for i in range(abbey_items.size()):
			var a := abbey_items[i]
			if a.category != "pillar":
				continue
			for j in range(abbey_items.size()):
				if i == j:
					continue
				var b := abbey_items[j]
				var gap := _obb_edge_gap(a, b)
				if gap > INTERIOR_FLUSH_EPS and gap < INTERIOR_MIN_GAP:
					violations.append({
						"check": "V4A",
						"node": "%s <-> %s" % [a.prop_name, b.prop_name],
						"pos": (a.center + b.center) * 0.5,
						"msg": "Tight Abbey gap %.2fm < %.2fm" % [gap, INTERIOR_MIN_GAP]
					})

	# =========================================================================
	# V4B: Courtyard Building Alignment & Setback (Oakhaven)
	# =========================================================================
	if scene_id == "overworld":
		var oakh_walls: Array[OBB2D] = []
		for o in prop_obbs:
			if o.prop_name.begins_with("FortWall") and o.category == "wall":
				oakh_walls.append(o)
		var b_checked := {}
		for o in all_prop_obbs:
			if o.category != "building":
				continue
			if o.center.distance_to(Vector2(185.0, -6.0)) > 45.0:
				continue
			if b_checked.has(o.prop_name):
				continue
			b_checked[o.prop_name] = true
			var ymod := fposmod(absf(o.yaw_deg), 90.0)
			var off_deg := minf(ymod, 90.0 - ymod)
			if off_deg > COURTYARD_MAX_YAW_ERR_DEG:
				violations.append({
					"check": "V4B",
					"node": o.prop_name,
					"pos": o.center,
					"msg": "Courtyard building off cardinal axis by %.1f deg > %.1f deg" % [off_deg, COURTYARD_MAX_YAW_ERR_DEG]
				})
			for w in oakh_walls:
				var gap := _obb_edge_gap(o, w)
				if gap > 0.20 and gap < 2.00:
					violations.append({
						"check": "V4B",
						"node": "%s <-> %s" % [o.prop_name, w.prop_name],
						"pos": o.center,
						"msg": "Building-to-wall dead alley gap %.2fm in (0.20..2.00m)" % gap
					})

	# =========================================================================
	# V5: Grounding, Anti-Soup, Banned Assets & MM Road Clearance
	# =========================================================================
	for p in tracked_props:
		var ln := p.name
		if ln.begins_with("AwakeRing") or ln.begins_with("AwakeFlag"):
			violations.append({
				"check": "V5",
				"node": ln,
				"pos": Vector2(p.global_position.x, p.global_position.z),
				"msg": "Forbidden AwakeRing/AwakeFlag soup pattern node present"
			})
		if scene_id == "overworld" and tb != null:
			var sf := p.scene_file_path
			if ln.begins_with("StoneBridge") or sf.find("Bridge") != -1 or sf.find("Stair") != -1 or ln.find("Stair") != -1 or ln.find("Banner") != -1 or ln.find("Cliff") != -1 or ln.find("RimRock") != -1 or ln.find("FlankRock") != -1 or ln.find("BankRock") != -1 or ln.find("Fountain_Curb") != -1 or ln.find("Torch") != -1 or ln.find("Candles") != -1 or (ln.find("Lantern") != -1 and p.global_position.y > tb.GetHeightAt(p.global_position.x, p.global_position.z) + 0.5):
				continue
			# Only check direct WorldArchitecture/root props (not sub-children)
			var th: float = tb.GetHeightAt(p.global_position.x, p.global_position.z)
			var dy := p.global_position.y - th
			if absf(dy) > GROUND_MAX_DY:
				violations.append({
					"check": "V5",
					"node": ln,
					"pos": Vector2(p.global_position.x, p.global_position.z),
					"msg": "Grounding |dy|=%.2fm > %.2fm (y=%.2f, terrain=%.2f)" % [absf(dy), GROUND_MAX_DY, p.global_position.y, th]
				})

	var scene_txt := FileAccess.get_file_as_string(scene_path)
	for pat in BANNED_ASSETS:
		if scene_txt.find(pat) != -1:
			violations.append({
				"check": "V5",
				"node": scene_path.get_file(),
				"pos": Vector2.ZERO,
				"msg": "Scene references banned asset '%s'" % pat
			})

	# MultiMesh road clearance check (Overworld)
	if scene_id == "overworld" and not polylines.is_empty():
		var foliage_root := scene.get_node_or_null("FoliageMultiMeshes")
		if foliage_root != null:
			var mm_intrude := 0
			var mm_examples: Array[String] = []
			for ch in foliage_root.get_children():
				if ch is MultiMeshInstance3D:
					var mmi := ch as MultiMeshInstance3D
					if mmi.multimesh == null:
						continue
					var mm := mmi.multimesh
					var count := mm.instance_count
					var buf := mm.buffer
					var stride := 12 + (4 if mm.use_colors else 0) + (4 if mm.use_custom_data else 0)
					var use_buf := (buf.size() >= count * stride and count > 0)
					var gxf := mmi.global_transform
					for idx in range(count):
						var local_pos := Vector3.ZERO
						var sc_len := 1.0
						if use_buf:
							var off := idx * stride
							local_pos = Vector3(buf[off + 3], buf[off + 7], buf[off + 11])
							sc_len = Vector3(buf[off + 0], buf[off + 4], buf[off + 8]).length()
						else:
							var t := mm.get_instance_transform(idx)
							local_pos = t.origin
							sc_len = t.basis.x.length()
						if sc_len < 0.01:
							continue
						var wp := gxf * local_pos
						var d := _poly_dist(Vector2(wp.x, wp.z), polylines)
						if d < MM_ROAD_CLEAR_MIN:
							mm_intrude += 1
							if mm_examples.size() < 5:
								mm_examples.append("%s#%d@(%d,%d) d=%.2f" % [mmi.name, idx, roundi(wp.x), roundi(wp.z), d])
			if mm_intrude > 0:
				violations.append({
					"check": "V5",
					"node": "FoliageMultiMeshes",
					"pos": Vector2.ZERO,
					"msg": "%d MultiMesh instances intrude < %.2fm of road (e.g. %s)" % [mm_intrude, MM_ROAD_CLEAR_MIN, ", ".join(mm_examples)]
				})

	# =========================================================================
	# V6: Terrain Slope Banding Static Guard (Overworld)
	# =========================================================================
	if scene_id == "overworld":
		var tb_txt := FileAccess.get_file_as_string("res://scripts/world/TerrainBuilder.cs")
		if tb_txt.find("Mathf.Floor(scaled)") != -1:
			violations.append({
				"check": "V6",
				"node": "TerrainBuilder.cs",
				"pos": Vector2.ZERO,
				"msg": "Quantized Mathf.Floor(scaled) terrace step present in TerrainBuilder.cs (causes slope ripples)"
			})
		var sh_txt := FileAccess.get_file_as_string("res://assets/shaders/terrain_overworld.gdshader")
		if sh_txt.find("sin(v_world_pos.y") != -1:
			violations.append({
				"check": "V6",
				"node": "terrain_overworld.gdshader",
				"pos": Vector2.ZERO,
				"msg": "strata sin(v_world_pos.y ...) banding present in terrain_overworld.gdshader"
			})
		if sh_txt.find("step(0.02, v_splat") != -1:
			violations.append({
				"check": "V6",
				"node": "terrain_overworld.gdshader",
				"pos": Vector2.ZERO,
				"msg": "Hard step(0.02, v_splat...) square jump present in terrain_overworld.gdshader"
			})

	if tb != null:
		tb.free()

	return {
		"scene_id": scene_id,
		"scene_path": scene_path,
		"stats": stats,
		"violations": violations,
	}


static func _check_chain_seams(tag: String, walls: Array[OBB2D], anchors: Array[OBB2D], max_wall_gap: float, max_anchor_dist: float, violations: Array[Dictionary]) -> void:
	for i in range(walls.size()):
		var w := walls[i]
		var eps := w.endpoints()
		for ei in range(2):
			var ep := eps[ei]
			var best_wall := 1e9
			var best_anchor := 1e9
			for j in range(walls.size()):
				if i == j:
					continue
				var w2 := walls[j]
				var eps2 := w2.endpoints()
				best_wall = minf(best_wall, minf(ep.distance_to(eps2[0]), ep.distance_to(eps2[1])))
			for a in anchors:
				# For gates, check distance to either pier edge/center
				best_anchor = minf(best_anchor, ep.distance_to(a.center))
			if best_wall > max_wall_gap and best_anchor > max_anchor_dist:
				violations.append({
					"check": "V3B",
					"node": "%s:%s" % [tag, w.prop_name],
					"pos": ep,
					"msg": "Dangling %s endpoint at (%.1f, %.1f): nearest wall=%.2fm, anchor=%.2fm" % [tag, ep.x, ep.y, best_wall, best_anchor]
				})
		# Check sawtooth collinear offset
		for j in range(i + 1, walls.size()):
			var w2 := walls[j]
			if absf(w.length_dir().dot(w2.length_dir())) > 0.978: # < ~12 deg
				var eps2 := w2.endpoints()
				var end_d := minf(
					minf(eps[0].distance_to(eps2[0]), eps[0].distance_to(eps2[1])),
					minf(eps[1].distance_to(eps2[0]), eps[1].distance_to(eps2[1]))
				)
				if end_d < 1.2:
					var n_perp := Vector2(-w.length_dir().y, w.length_dir().x)
					var perp_off := absf((w2.center - w.center).dot(n_perp))
					if perp_off > 0.50:
						violations.append({
							"check": "V3B",
							"node": "%s:%s<->%s" % [tag, w.prop_name, w2.prop_name],
							"pos": (w.center + w2.center) * 0.5,
							"msg": "Sawtooth collinear wall offset %.2fm > 0.50m" % perp_off
						})


static func _check_road_gatehouse_crossings(tag: String, poly_pts: Array[Vector2], polylines: Array, gate_nodes: Array[Node3D], violations: Array[Dictionary]) -> void:
	for r_idx in range(polylines.size()):
		var road: Array = polylines[r_idx]
		for si in range(road.size() - 1):
			var a: Vector2 = road[si]
			var b: Vector2 = road[si + 1]
			for pi in range(poly_pts.size()):
				var p1 := poly_pts[pi]
				var p2 := poly_pts[(pi + 1) % poly_pts.size()]
				var hit = _seg_intersect_2d(a, b, p1, p2)
				if hit != null:
					var hp: Vector2 = hit
					var best_g := 1e9
					for g in gate_nodes:
						var gp := Vector2(g.global_position.x, g.global_position.z)
						best_g = minf(best_g, hp.distance_to(gp))
					if best_g > 2.50:
						violations.append({
							"check": "V3C",
							"node": "%s_Road%d" % [tag, r_idx],
							"pos": hp,
							"msg": "Road crosses %s perimeter at (%.1f, %.1f) without gatehouse (nearest=%.2fm > 2.50m)" % [tag, hp.x, hp.y, best_g]
						})
