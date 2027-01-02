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

const DENSITY_CELL_SIZE := 12.0
const OVERWORLD_HALF_WIDTH := 540.0
const OVERWORLD_HALF_DEPTH := 360.0
const TERRAIN_GRID_STEP := 1.5
const DENSITY_WATER_MAX_H := 0.05
const DENSITY_CLIFF_MIN_NY := 0.80
const DENSITY_RIM_MAX_H := 12.0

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
	var category: String = "prop" # wall, fence, pillar, gate, building, bridge, boulder, tree, prop, mm_col, cluster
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
	var cluster_root: Node3D = null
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


static func _is_container_scene(sf: String) -> bool:
	return sf.find("/sectors/") != -1


static func _is_cluster_scene(sf: String) -> bool:
	return sf.find("/clusters/") != -1


static func _classify_prop(prop_name: String, scene_file: String) -> Array[String]:
	var ln := prop_name.to_lower()
	var lf := scene_file.to_lower()
	if _is_cluster_scene(lf):
		return ["cluster", ""]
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


static func _build_obb_from_shape(cs: CollisionShape3D, prop_name: String, scene_file: String, node_ref: Node3D, is_mm_col: bool = false, cluster_ref: Node3D = null) -> OBB2D:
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
	obb.cluster_root = cluster_ref
	obb.center = Vector2(gt.origin.x, gt.origin.z)
	obb.ux = ux
	obb.uz = uz
	obb.yaw_deg = rad_to_deg(atan2(ux.y, ux.x))

	var cls := _classify_prop(prop_name, scene_file)
	if is_mm_col:
		obb.category = "mm_col"
		obb.style = ""
	elif cluster_ref != null:
		obb.category = "cluster"
		obb.style = ""
	else:
		obb.category = cls[0]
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


static func _find_prop_and_cluster_root(n: Node, scene_root: Node) -> Dictionary:
	var chain: Array[Node] = []
	var cur := n
	while cur != null and cur != scene_root:
		chain.append(cur)
		cur = cur.get_parent()
	var cluster_root: Node3D = null
	var prop_root: Node3D = null
	for i in range(chain.size() - 1, -1, -1):
		var nd := chain[i]
		if nd is Node3D:
			var sf: String = nd.scene_file_path
			if sf != "":
				if _is_container_scene(sf):
					continue
				if _is_cluster_scene(sf):
					if cluster_root == null:
						cluster_root = nd as Node3D
					continue
				if prop_root == null:
					prop_root = nd as Node3D
	if cluster_root != null and prop_root == null:
		var parent_n := n.get_parent()
		if parent_n != null and parent_n != cluster_root and parent_n is Node3D:
			prop_root = parent_n as Node3D
		elif n is Node3D:
			prop_root = n as Node3D
	if prop_root == null and n is Node3D:
		prop_root = n as Node3D
	return {"prop_root": prop_root, "cluster_root": cluster_root}


static func _find_prop_root(n: Node, scene_root: Node) -> Node3D:
	return _find_prop_and_cluster_root(n, scene_root)["prop_root"]


static func _collect_shapes(root: Node, scene_root: Node, out_obbs: Array[OBB2D], seen_props: Dictionary) -> void:
	for child in root.get_children():
		if child.name == "TerrainBody" or child.name.begins_with("TerrainBody_") or child.name == "TerrainBodies" or child.name == "TerrainTiles" or child.name == "NavigationRegions" or child.name.begins_with("NavChunk_") or child.name == "RiverWaterColliders" or (child.name.begins_with("StoneBridge_") and child.name.ends_with("_Walkable")):
			continue
		if child.name.begins_with("Floor") or (child.name.begins_with("Wall") and child.get_parent() != null and (child.get_parent().name == "NavigationRegion3D" or child.get_parent().name.begins_with("NavChunk_"))):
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
						var cl_ref: Node3D = null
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
							var info := _find_prop_and_cluster_root(sb, scene_root)
							pref = info["prop_root"]
							cl_ref = info["cluster_root"]
							if cl_ref != null:
								seen_props[cl_ref] = true
							if pref != null:
								pname = ("%s/%s" % [cl_ref.name, pref.name]) if cl_ref != null else pref.name
								sfile = pref.scene_file_path
								seen_props[pref] = true
							else:
								pname = sb.name
						if is_solid:
							var obb := _build_obb_from_shape(cs, pname, sfile, pref, is_mm, cl_ref)
							if obb != null:
								out_obbs.append(obb)
		else:
			_collect_shapes(child, scene_root, out_obbs, seen_props)


static func _collect_all_tracked_props_and_clusters(scene: Node) -> Dictionary:
	var props: Array[Node3D] = []
	var clusters: Array[Node3D] = []
	var queue: Array[Node] = [scene]
	while not queue.is_empty():
		var cur: Node = queue.pop_front()
		for c in cur.get_children():
			if c.name == "Hero" or c.name == "FoliageMultiMeshes" or c.name == "NavigationRegion3D" or c.name == "NavigationRegions" or c.name.begins_with("NavChunk_") or c.name == "TerrainTiles" or c.name == "TerrainBodies" or c.name == "RiverWater":
				continue
			if c is Node3D and c.scene_file_path != "":
				var sf: String = c.scene_file_path
				if _is_container_scene(sf):
					queue.append(c)
					continue
				if sf.find("/actors/") == -1 and sf.find("/vfx/") == -1 and sf.find("/ui/") == -1 and sf.find("/items/") == -1:
					props.append(c as Node3D)
					if _is_cluster_scene(sf):
						clusters.append(c as Node3D)
				continue
			queue.append(c)
	return {"props": props, "clusters": clusters}


static func _collect_all_tracked_props(scene: Node) -> Array[Node3D]:
	return _collect_all_tracked_props_and_clusters(scene)["props"]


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


static func validate_scene(scene: Node, scene_id: String, scene_path: String, opts: Dictionary = {}) -> Dictionary:
	var violations: Array[Dictionary] = []
	var stats := {
		"scene_id": scene_id,
		"scene_path": scene_path,
		"solid_obbs": 0,
		"tracked_props": 0,
		"clusters": 0,
		"gates": 0,
	}

	var obbs: Array[OBB2D] = []
	var seen_props := {}
	_collect_shapes(scene, scene, obbs, seen_props)
	stats["solid_obbs"] = obbs.size()

	var tracked_info := _collect_all_tracked_props_and_clusters(scene)
	var tracked_props: Array[Node3D] = tracked_info["props"]
	var clusters: Array[Node3D] = tracked_info["clusters"]
	stats["tracked_props"] = tracked_props.size()
	stats["clusters"] = clusters.size()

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
		if _is_cluster_scene(p.scene_file_path):
			continue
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

	_scan_nested_banned_assets(scene, scene_path, violations)

	if scene_id == "overworld" and not clusters.is_empty():
		_validate_cluster_children(clusters, tb, polylines, violations)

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

	# =========================================================================
	# V7: 12x12m Grid Density Check (Overworld)
	# =========================================================================
	if scene_id == "overworld" and tb != null:
		var density := _compute_density_v7(scene, tb, tracked_props, clusters, prop_obbs, opts)
		stats["density"] = density
		if density["enforced"] and density["empty_authored_pct"] > density["max_empty_pct"]:
			violations.append({
				"check": "V7",
				"node": "ValgardOverworld",
				"pos": Vector2.ZERO,
				"msg": "Empty open 12x12m cells %.2f%% (%d/%d) > %.2f%%" % [
					density["empty_authored_pct"], density["empty_authored_count"], density["open_cells"], density["max_empty_pct"]
				]
			})

	if tb != null:
		tb.free()

	return {
		"scene_id": scene_id,
		"scene_path": scene_path,
		"stats": stats,
		"violations": violations,
	}


static func _scan_nested_banned_assets(scene: Node, scene_path: String, violations: Array[Dictionary]) -> void:
	var tscn_paths := {}
	if scene_path != "":
		tscn_paths[scene_path] = true
	var q: Array[Node] = [scene]
	while not q.is_empty():
		var cur: Node = q.pop_front()
		if cur is Node3D and cur.scene_file_path != "":
			var sf: String = cur.scene_file_path
			if sf.ends_with(".tscn"):
				tscn_paths[sf] = true
		for ch in cur.get_children():
			q.append(ch)
	# Also follow [ext_resource type="PackedScene" ...] .tscn references recursively up to depth 3
	var to_expand: Array[String] = []
	for p in tscn_paths.keys():
		to_expand.append(p)
	var depth := 0
	while not to_expand.is_empty() and depth < 3:
		var next_expand: Array[String] = []
		for p in to_expand:
			var txt := FileAccess.get_file_as_string(p)
			if txt == "":
				continue
			for line in txt.split("\n"):
				if not line.begins_with("[ext_resource ") or line.find("PackedScene") == -1:
					continue
				var hit := line.find("res://")
				if hit == -1:
					continue
				var end_q := line.find("\"", hit)
				if end_q == -1:
					continue
				var sub_p := line.substr(hit, end_q - hit)
				if sub_p.ends_with(".tscn") and not tscn_paths.has(sub_p):
					tscn_paths[sub_p] = true
					next_expand.append(sub_p)
		to_expand = next_expand
		depth += 1

	for p in tscn_paths.keys():
		var txt := FileAccess.get_file_as_string(p)
		if txt == "":
			continue
		for pat in BANNED_ASSETS:
			if txt.find(pat) != -1:
				violations.append({
					"check": "V5",
					"node": p.get_file(),
					"pos": Vector2.ZERO,
					"msg": "Scene '%s' references banned asset '%s'" % [p, pat]
				})


static func _compute_mesh_world_aabb(mi: MeshInstance3D) -> AABB:
	var local_aabb := mi.mesh.get_aabb()
	var gt := mi.global_transform
	var min_v := Vector3(1e9, 1e9, 1e9)
	var max_v := Vector3(-1e9, -1e9, -1e9)
	for ix in [0.0, 1.0]:
		for iy in [0.0, 1.0]:
			for iz in [0.0, 1.0]:
				var wp := gt * (local_aabb.position + local_aabb.size * Vector3(ix, iy, iz))
				min_v = min_v.min(wp)
				max_v = max_v.max(wp)
	return AABB(min_v, max_v - min_v)


static func _compute_mesh_local_aabb(mi: MeshInstance3D, ref_node: Node3D) -> AABB:
	var local_aabb := mi.mesh.get_aabb()
	var rel := ref_node.global_transform.affine_inverse() * mi.global_transform
	var min_v := Vector3(1e9, 1e9, 1e9)
	var max_v := Vector3(-1e9, -1e9, -1e9)
	for ix in [0.0, 1.0]:
		for iy in [0.0, 1.0]:
			for iz in [0.0, 1.0]:
				var lp := rel * (local_aabb.position + local_aabb.size * Vector3(ix, iy, iz))
				min_v = min_v.min(lp)
				max_v = max_v.max(lp)
	return AABB(min_v, max_v - min_v)


static func _is_inside_solid_body(n: Node, stop_at: Node) -> bool:
	var cur := n.get_parent()
	while cur != null and cur != stop_at:
		if cur is StaticBody3D:
			return true
		cur = cur.get_parent()
	return false


static func _validate_cluster_children(clusters: Array[Node3D], tb: Object, polylines: Array, violations: Array[Dictionary]) -> void:
	for cl in clusters:
		var q: Array[Node] = [cl]
		while not q.is_empty():
			var cur: Node = q.pop_front()
			for ch in cur.get_children():
				if ch is Label3D or ch is OmniLight3D or ch is GPUParticles3D or ch is CollisionShape3D or ch is Area3D:
					continue
				var cname_l: String = ch.name.to_lower()
				if ch is MeshInstance3D:
					var mi := ch as MeshInstance3D
					if mi.mesh != null:
						# V1 non-solid child mesh road check
						if not polylines.is_empty() and not _is_inside_solid_body(mi, cl):
							var p2 := Vector2(mi.global_position.x, mi.global_position.z)
							var d := _poly_dist(p2, polylines)
							if d < 1.90:
								violations.append({
									"check": "V1",
									"node": "%s/%s" % [cl.name, mi.name],
									"pos": p2,
									"msg": "Non-solid cluster mesh intrudes on roadbed %.2fm < 1.90m" % d
								})
						# V5 ground-level child grounding check
						if tb != null and cname_l.find("flame") == -1 and cname_l.find("shadowcurtain") == -1 and cname_l.find("banner") == -1 and cname_l.find("roof") == -1 and cname_l.find("lantern") == -1 and cname_l.find("candle") == -1 and cname_l.find("torch") == -1:
							var laabb := _compute_mesh_local_aabb(mi, cl)
							if laabb.position.y <= 0.35:
								var waabb := _compute_mesh_world_aabb(mi)
								var wx := waabb.position.x + waabb.size.x * 0.5
								var wz := waabb.position.z + waabb.size.z * 0.5
								var th: float = tb.GetHeightAt(wx, wz)
								var dy := waabb.position.y - th
								var is_natural := (cname_l.find("boulder") != -1 or cname_l.find("rock") != -1 or cname_l.find("root") != -1 or cname_l.find("stump") != -1 or cname_l.find("mergedclutter") != -1 or cname_l.find("bush") != -1 or cname_l.find("fern") != -1 or cname_l.find("moss") != -1)
								var min_dy := -0.45 if is_natural else -0.35
								if dy > 0.20 or dy < min_dy:
									violations.append({
										"check": "V5",
										"node": "%s/%s" % [cl.name, mi.name],
										"pos": Vector2(wx, wz),
										"msg": "Cluster child grounding dy=%.2fm outside [%.2f, 0.20] (base_y=%.2f, terrain=%.2f)" % [dy, min_dy, waabb.position.y, th]
									})
								elif mi.name != "MergedClutter" and maxf(waabb.size.x, waabb.size.z) > 1.2:
									var min_cth := 1e9
									for cx_c in [waabb.position.x, waabb.end.x]:
										for cz_c in [waabb.position.z, waabb.end.z]:
											min_cth = minf(min_cth, tb.GetHeightAt(cx_c, cz_c))
									var max_overhang := 0.45 if mi.name == "AnchorVisuals" else 0.22
									if waabb.position.y - min_cth > max_overhang:
										violations.append({
											"check": "V5",
											"node": "%s/%s" % [cl.name, mi.name],
											"pos": Vector2(wx, wz),
											"msg": "Cluster child downhill corner overhang %.2fm > %.2fm" % [waabb.position.y - min_cth, max_overhang]
										})
				if ch is Node3D and ch.scene_file_path != "":
					# Nested sub-prop inside an unbaked cluster: skip descending if flame/etc., else inspect child meshes
					if cname_l.find("flame") != -1:
						continue
				q.append(ch)


static func _sample_terrain_normal(tb: Object, x: float, z: float) -> Vector3:
	var hL: float = tb.GetHeightAt(x - TERRAIN_GRID_STEP, z)
	var hR: float = tb.GetHeightAt(x + TERRAIN_GRID_STEP, z)
	var hD: float = tb.GetHeightAt(x, z - TERRAIN_GRID_STEP)
	var hU: float = tb.GetHeightAt(x, z + TERRAIN_GRID_STEP)
	return Vector3((hL - hR) / (2.0 * TERRAIN_GRID_STEP), 1.0, (hD - hU) / (2.0 * TERRAIN_GRID_STEP)).normalized()


static func _build_waterway_cache(tb: Object) -> Array:
	var channels := []
	for cname in ["main", "creek", "east"]:
		var samples: Array = tb.GetWaterwaySamples(cname)
		if samples.size() < 2:
			continue
		var min_x := 1e9
		var max_x := -1e9
		var min_z := 1e9
		var max_z := -1e9
		var max_hw := 0.0
		for s in samples:
			var p: Vector2 = s["pos"]
			var hw: float = s["half_width"]
			min_x = minf(min_x, p.x)
			max_x = maxf(max_x, p.x)
			min_z = minf(min_z, p.y)
			max_z = maxf(max_z, p.y)
			max_hw = maxf(max_hw, hw)
		var pad := max_hw * 1.06 + 0.5
		channels.append({
			"samples": samples,
			"min": Vector2(min_x - pad, min_z - pad),
			"max": Vector2(max_x + pad, max_z + pad),
		})
	return channels


static func _is_in_water_polygon(p: Vector2, waterways: Array) -> bool:
	if p.distance_to(Vector2(-120.0, -210.0)) <= 25.5:
		return true
	for ch in waterways:
		var cmin: Vector2 = ch["min"]
		var cmax: Vector2 = ch["max"]
		if p.x < cmin.x or p.x > cmax.x or p.y < cmin.y or p.y > cmax.y:
			continue
		var samples: Array = ch["samples"]
		for i in range(samples.size() - 1):
			var a: Vector2 = samples[i]["pos"]
			var b: Vector2 = samples[i + 1]["pos"]
			var ab := b - a
			var l2 := ab.length_squared()
			var t := 0.0 if l2 < 1e-6 else clampf((p - a).dot(ab) / l2, 0.0, 1.0)
			var d := p.distance_to(a + ab * t)
			var hw: float = lerpf(samples[i]["half_width"], samples[i + 1]["half_width"], t) * 1.06
			if d <= hw:
				return true
	return false


static func _point_in_obb(p: Vector2, obb: OBB2D) -> bool:
	var d := p - obb.center
	return absf(d.dot(obb.ux)) <= obb.hx + 0.25 and absf(d.dot(obb.uz)) <= obb.hz + 0.25


static func _water_surface_y_at(p: Vector2, waterways: Array) -> float:
	if p.distance_to(Vector2(-120.0, -210.0)) <= 25.5:
		return 11.20
	for ch in waterways:
		var cmin: Vector2 = ch["min"]
		var cmax: Vector2 = ch["max"]
		if p.x < cmin.x or p.x > cmax.x or p.y < cmin.y or p.y > cmax.y:
			continue
		var samples: Array = ch["samples"]
		for i in range(samples.size() - 1):
			var a: Vector2 = samples[i]["pos"]
			var b: Vector2 = samples[i + 1]["pos"]
			var ab := b - a
			var len2 := ab.length_squared()
			var t := 0.0
			if len2 > 0.0001:
				t = clampf((p - a).dot(ab) / len2, 0.0, 1.0)
			var d := p.distance_to(a + ab * t)
			var hw: float = lerpf(samples[i]["half_width"], samples[i + 1]["half_width"], t) * 1.06
			if d <= hw:
				return lerpf(samples[i].get("water_y", -0.35), samples[i + 1].get("water_y", -0.35), t)
	return -0.35


static func _collect_bridge_deck_obbs(scene: Node, tracked_props: Array[Node3D]) -> Array[OBB2D]:
	var out: Array[OBB2D] = []
	var containers: Array[Node] = [scene]
	var nav := scene.get_node_or_null("NavigationRegion3D")
	if nav != null:
		containers.append(nav)
	for container in containers:
		for ch in container.get_children():
			if ch.name.begins_with("StoneBridge_") and ch.name.ends_with("_Walkable"):
				var q: Array[Node] = [ch]
				while not q.is_empty():
					var cur: Node = q.pop_front()
					for sub in cur.get_children():
						if sub is CollisionShape3D and not (sub as CollisionShape3D).disabled:
							if sub.get_parent() != null and sub.get_parent().name == "Rails":
								continue
							var ob := _build_obb_from_shape(sub as CollisionShape3D, ch.name, "", ch as Node3D)
							if ob != null:
								out.append(ob)
						else:
							q.append(sub)
	for p in tracked_props:
		var sf := p.scene_file_path
		if p.name.begins_with("WoodenStoneBridge") or sf.find("WoodenStoneBridge") != -1 or p.name.find("RotmireBoardwalk") != -1 or sf.find("RotmireBoardwalk") != -1:
			out.append(_visual_obb_fallback(p))
	return out


static func _mark_cell(wx: float, wz: float, cells: Dictionary) -> void:
	cells[Vector2i(floori(wx / DENSITY_CELL_SIZE), floori(wz / DENSITY_CELL_SIZE))] = true


static func _mark_aabb(min_xz: Vector2, max_xz: Vector2, cells: Dictionary) -> void:
	var ix0 := floori(min_xz.x / DENSITY_CELL_SIZE)
	var ix1 := floori(max_xz.x / DENSITY_CELL_SIZE)
	var iz0 := floori(min_xz.y / DENSITY_CELL_SIZE)
	var iz1 := floori(max_xz.y / DENSITY_CELL_SIZE)
	for ix in range(ix0, ix1 + 1):
		for iz in range(iz0, iz1 + 1):
			cells[Vector2i(ix, iz)] = true


static func _mark_mm_cells(mmi: MultiMeshInstance3D, cells: Dictionary) -> void:
	if mmi.multimesh == null:
		return
	var mm := mmi.multimesh
	var count := mm.instance_count
	if count <= 0:
		return
	var buf := mm.buffer
	var stride := 12 + (4 if mm.use_colors else 0) + (4 if mm.use_custom_data else 0)
	var use_buf := (buf.size() >= count * stride)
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
		_mark_cell(wp.x, wp.z, cells)


static func _compute_density_v7(scene: Node, tb: Object, tracked_props: Array[Node3D], clusters: Array[Node3D], prop_obbs: Array[OBB2D], opts: Dictionary) -> Dictionary:
	var xmin := -OVERWORLD_HALF_WIDTH
	var xmax := OVERWORLD_HALF_WIDTH
	var zmin := -OVERWORLD_HALF_DEPTH
	var zmax := OVERWORLD_HALF_DEPTH
	if opts.has("density_bounds") and opts["density_bounds"] != null:
		var b = opts["density_bounds"]
		if b.size() == 4:
			xmin = clampf(float(b[0]), -OVERWORLD_HALF_WIDTH, OVERWORLD_HALF_WIDTH)
			xmax = clampf(float(b[1]), -OVERWORLD_HALF_WIDTH, OVERWORLD_HALF_WIDTH)
			zmin = clampf(float(b[2]), -OVERWORLD_HALF_DEPTH, OVERWORLD_HALF_DEPTH)
			zmax = clampf(float(b[3]), -OVERWORLD_HALF_DEPTH, OVERWORLD_HALF_DEPTH)
	var max_empty_pct := float(opts.get("max_empty_pct", 10.0))
	var enforce_density := bool(opts.get("enforce_density", false))

	var authored_cells := {}
	var obbs_by_node := {}
	var obbs_by_cluster := {}
	for o in prop_obbs:
		if o.cluster_root != null:
			if not obbs_by_cluster.has(o.cluster_root):
				obbs_by_cluster[o.cluster_root] = []
			obbs_by_cluster[o.cluster_root].append(o)
		elif o.node != null:
			if not obbs_by_node.has(o.node):
				obbs_by_node[o.node] = []
			obbs_by_node[o.node].append(o)

	# 1. Clusters (Tier A)
	for cl in clusters:
		_mark_cell(cl.global_position.x, cl.global_position.z, authored_cells)
		if obbs_by_cluster.has(cl):
			for o in obbs_by_cluster[cl]:
				_mark_aabb(o.aabb_min, o.aabb_max, authored_cells)
		var q: Array[Node] = [cl]
		while not q.is_empty():
			var cur: Node = q.pop_front()
			for ch in cur.get_children():
				if ch is Label3D or ch is OmniLight3D or ch is Marker3D or ch is Area3D:
					continue
				if ch is MeshInstance3D:
					var mi := ch as MeshInstance3D
					_mark_cell(mi.global_position.x, mi.global_position.z, authored_cells)
					if mi.name == "AnchorVisuals" and mi.mesh != null:
						var wa := _compute_mesh_world_aabb(mi)
						var inset := Vector2(minf(0.5, wa.size.x * 0.25), minf(0.5, wa.size.z * 0.25))
						_mark_aabb(Vector2(wa.position.x + inset.x, wa.position.z + inset.y), Vector2(wa.end.x - inset.x, wa.end.z - inset.y), authored_cells)
				q.append(ch)

	# 2. Authored Props & Structures (Tier A)
	for p in tracked_props:
		var sf := p.scene_file_path
		if _is_cluster_scene(sf):
			continue
		if p.name.begins_with("PlateauRimCliff_") or p.name.begins_with("CragpassCliff_") or p.name.begins_with("ObsidianPassCliff_") or p.name.begins_with("RotmireBankCliff_"):
			continue
		if p.name.begins_with("StoneBridge_") or sf.find("Bridge") != -1 or sf.find("RotmireBoardwalk") != -1:
			continue
		_mark_cell(p.global_position.x, p.global_position.z, authored_cells)
		if obbs_by_node.has(p):
			for o in obbs_by_node[p]:
				if maxf(o.hx * 2.0, o.hz * 2.0) > 1.5:
					_mark_aabb(o.aabb_min, o.aabb_max, authored_cells)
		else:
			var vo := _visual_obb_fallback(p)
			if maxf(vo.hx * 2.0, vo.hz * 2.0) > 1.5:
				_mark_aabb(vo.aabb_min, vo.aabb_max, authored_cells)

	# 3. Inline authored dressing meshes, named story landmarks, and MM_cluster_authored_* outside FoliageMultiMeshes
	var story_prefixes := ["RunicObelisk", "LorePedestal", "MerchantNPC", "StashChest", "EmberGate", "ZoneEntrance", "QuestPickupNode", "ElderOlgerd", "BlacksmithBrann", "AlchemistSelena", "CaptainTorin", "CatacombsEntrance", "NecropolisEntrance", "Ashbloom_", "Oakhaven", "Cragpass", "RotmireSwampGate", "ObsidianPassGate"]
	var authored_containers := ["WorldArchitecture", "OakhavenDressing", "AshgravesDressing", "DeadwoodEdgeDressing", "M3EnrichmentDressing"]
	var aq: Array[Dictionary] = [{"node": scene, "in_authored": false}]
	while not aq.is_empty():
		var item: Dictionary = aq.pop_front()
		var cur: Node = item["node"]
		var in_auth: bool = item["in_authored"]
		for ch in cur.get_children():
			var cname: String = ch.name
			if cname == "FoliageMultiMeshes" or cname == "NavigationRegion3D" or cname == "NavigationRegions" or cname.begins_with("NavChunk_") or cname == "RegionTriggers" or cname == "TerrainBody" or cname.begins_with("TerrainBody_") or cname == "TerrainBodies" or cname == "TerrainTiles" or cname == "RiverWater" or cname == "RiverWaterColliders" or cname == "Hero" or cname == "HeroSpawn" or cname == "IsoCameraRig" or cname == "WorldEnvironment":
				continue
			if cname.begins_with("SpawnFrom") or cname.begins_with("CacheDrop_") or cname.begins_with("PlateauRimCliff_") or cname.begins_with("CragpassCliff_") or cname.begins_with("ObsidianPassCliff_") or cname.begins_with("RotmireBankCliff_") or cname.begins_with("StoneBridge_"):
				continue
			if ch is Node3D and ch.scene_file_path != "":
				var sf: String = ch.scene_file_path
				if _is_container_scene(sf):
					aq.append({"node": ch, "in_authored": true})
				continue
			if ch is MultiMeshInstance3D and cname.begins_with("MM_cluster_authored_"):
				_mark_mm_cells(ch as MultiMeshInstance3D, authored_cells)
				continue
			var child_auth := in_auth or (cname in authored_containers) or cname.begins_with("Sector_")
			if ch is Node3D:
				var is_story := false
				for sp in story_prefixes:
					if cname.begins_with(sp):
						is_story = true
						break
				if is_story and not (ch is Light3D) and not (ch is Camera3D):
					var nd3 := ch as Node3D
					_mark_cell(nd3.global_position.x, nd3.global_position.z, authored_cells)
				elif in_auth and ch is MeshInstance3D:
					var mi := ch as MeshInstance3D
					if mi.mesh != null and cname.find("Cliff") == -1 and cname.find("ShadowCurtain") == -1:
						_mark_cell(mi.global_position.x, mi.global_position.z, authored_cells)
						var wa := _compute_mesh_world_aabb(mi)
						if maxf(wa.size.x, wa.size.z) > 1.5:
							_mark_aabb(Vector2(wa.position.x, wa.position.z), Vector2(wa.end.x, wa.end.z), authored_cells)
			aq.append({"node": ch, "in_authored": child_auth})

	# 4. Tier B (Natural non-tuft landmarks) & Tier C (Ground tufts/noise scatter)
	var natural_cells := authored_cells.duplicate()
	var tuft_cells := {}
	var natural_prefixes := ["MM_wpines", "MM_dw_broad", "MM_dw_tall", "MM_crooked", "MM_ash_trees", "MM_rot_trees", "MM_boulders", "MM_cliff_boulders", "MM_obs_spikes", "MM_roots", "MM_stumps", "MM_dw_fences"]
	var tuft_prefixes := ["MM_ground_tufts", "MM_dw_ferns", "MM_oakhaven_courtyard_moss", "MM_dark_bushes", "MM_bank_reeds", "MM_ashgraves_cem_clutter"]
	var foliage_root := scene.get_node_or_null("FoliageMultiMeshes")
	if foliage_root != null:
		for ch in foliage_root.get_children():
			if ch is MultiMeshInstance3D:
				var mmi := ch as MultiMeshInstance3D
				var mname: String = mmi.name
				var is_nat := false
				for np in natural_prefixes:
					if mname.begins_with(np):
						is_nat = true
						break
				if is_nat:
					_mark_mm_cells(mmi, natural_cells)
					continue
				var is_tuft := false
				for tp in tuft_prefixes:
					if mname.begins_with(tp):
						is_tuft = true
						break
				if is_tuft:
					_mark_mm_cells(mmi, tuft_cells)

	# 5. Classify 12x12m Grid Cells
	var waterways := _build_waterway_cache(tb)
	var bridge_obbs := _collect_bridge_deck_obbs(scene, tracked_props)

	var total_cells := 0
	var water_cells := 0
	var cliff_cells := 0
	var bridge_cells := 0
	var open_cells := 0
	var empty_authored_cells: Array[Dictionary] = []
	var empty_natural_count := 0
	var tuft_only_count := 0

	var ix_start := floori(xmin / DENSITY_CELL_SIZE)
	var ix_end := floori(xmax / DENSITY_CELL_SIZE)
	var iz_start := floori(zmin / DENSITY_CELL_SIZE)
	var iz_end := floori(zmax / DENSITY_CELL_SIZE)

	for iz in range(iz_start, iz_end + 1):
		var cz := float(iz) * DENSITY_CELL_SIZE + DENSITY_CELL_SIZE * 0.5
		if cz < zmin or cz > zmax or absf(cz) > OVERWORLD_HALF_DEPTH:
			continue
		for ix in range(ix_start, ix_end + 1):
			var cx := float(ix) * DENSITY_CELL_SIZE + DENSITY_CELL_SIZE * 0.5
			if cx < xmin or cx > xmax or absf(cx) > OVERWORLD_HALF_WIDTH:
				continue
			total_cells += 1

			var pts: Array[Vector2] = [
				Vector2(cx, cz),
				Vector2(cx - 4.0, cz - 4.0),
				Vector2(cx + 4.0, cz - 4.0),
				Vector2(cx - 4.0, cz + 4.0),
				Vector2(cx + 4.0, cz + 4.0),
			]

			# Step 1: Bridge deck exclusion
			var is_bridge := false
			if not bridge_obbs.is_empty():
				for bo in bridge_obbs:
					if _point_in_obb(pts[0], bo):
						is_bridge = true
						break
					var hits := 0
					for pt in pts:
						if _point_in_obb(pt, bo):
							hits += 1
					if hits >= 3:
						is_bridge = true
						break
			if is_bridge:
				bridge_cells += 1
				continue

			# Step 2: Water exclusion
			var hs: Array[float] = []
			var is_water := false
			for pt in pts:
				var h: float = tb.GetHeightAt(pt.x, pt.y)
				hs.append(h)
				if h < DENSITY_WATER_MAX_H or (_is_in_water_polygon(pt, waterways) and h < _water_surface_y_at(pt, waterways) + 0.50):
					is_water = true
					break
			if is_water:
				water_cells += 1
				continue

			# Step 3: Steep cliff & basin rim exclusion
			var center_h: float = hs[0]
			var avg_h: float = (hs[0] + hs[1] + hs[2] + hs[3] + hs[4]) / 5.0
			var center_ny: float = _sample_terrain_normal(tb, cx, cz).y
			if center_h > DENSITY_RIM_MAX_H or avg_h > DENSITY_RIM_MAX_H or center_ny < DENSITY_CLIFF_MIN_NY:
				cliff_cells += 1
				continue
			var sum_ny := center_ny
			for pi in range(1, 5):
				sum_ny += _sample_terrain_normal(tb, pts[pi].x, pts[pi].y).y
			if (sum_ny / 5.0) < DENSITY_CLIFF_MIN_NY:
				cliff_cells += 1
				continue

			# Step 4: Open playable cell
			open_cells += 1
			var key := Vector2i(ix, iz)
			var has_auth := authored_cells.has(key)
			if not has_auth:
				empty_authored_cells.append({
					"ix": ix,
					"iz": iz,
					"cx": snappedf(cx, 0.1),
					"cz": snappedf(cz, 0.1),
					"h": snappedf(center_h, 0.01),
					"ny": snappedf(center_ny, 0.01),
				})
				if tuft_cells.has(key):
					tuft_only_count += 1
			if not natural_cells.has(key):
				empty_natural_count += 1

	var empty_authored_pct := 100.0 * float(empty_authored_cells.size()) / float(maxi(1, open_cells))
	var empty_with_natural_pct := 100.0 * float(empty_natural_count) / float(maxi(1, open_cells))
	return {
		"bounds": [xmin, xmax, zmin, zmax],
		"cell_size": DENSITY_CELL_SIZE,
		"max_empty_pct": max_empty_pct,
		"enforced": enforce_density,
		"total_cells": total_cells,
		"excluded_water": water_cells,
		"excluded_cliff": cliff_cells,
		"excluded_bridge": bridge_cells,
		"open_cells": open_cells,
		"authored_occupied_cells": open_cells - empty_authored_cells.size(),
		"empty_authored_count": empty_authored_cells.size(),
		"empty_authored_pct": snappedf(empty_authored_pct, 0.01),
		"empty_with_natural_pct": snappedf(empty_with_natural_pct, 0.01),
		"tuft_only_open_cells": tuft_only_count,
		"empty_cells": empty_authored_cells,
	}


static func _count_mesh_tris(mesh: Mesh) -> Dictionary:
	if mesh == null:
		return {"tris": 0, "surfaces": 0}
	var tris := 0
	var sc := mesh.get_surface_count()
	if mesh is ArrayMesh:
		var am := mesh as ArrayMesh
		for s in range(sc):
			var arr := am.surface_get_arrays(s)
			if arr.size() > Mesh.ARRAY_INDEX and arr[Mesh.ARRAY_INDEX] != null and (arr[Mesh.ARRAY_INDEX] as PackedInt32Array).size() > 0:
				tris += (arr[Mesh.ARRAY_INDEX] as PackedInt32Array).size() / 3
			elif arr.size() > Mesh.ARRAY_VERTEX and arr[Mesh.ARRAY_VERTEX] != null:
				tris += (arr[Mesh.ARRAY_VERTEX] as PackedVector3Array).size() / 3
	else:
		var faces := mesh.get_faces()
		tris += faces.size() / 3
	return {"tris": tris, "surfaces": sc}


static func validate_cluster_scene(cluster_root: Node, cluster_path: String) -> Dictionary:
	var violations: Array[Dictionary] = []
	var cname := cluster_path.get_file()
	var stats := {
		"cluster_path": cluster_path,
		"tris": 0,
		"surfaces": 0,
		"mesh_nodes": 0,
		"visual_elements": 0,
		"colliders": 0,
		"footprint_x": 0.0,
		"footprint_z": 0.0,
		"min_y": 0.0,
	}

	if not (cluster_root is Node3D):
		violations.append({
			"check": "V5",
			"node": cname,
			"pos": Vector2.ZERO,
			"msg": "Cluster root is not Node3D"
		})
		return {"cluster_path": cluster_path, "stats": stats, "violations": violations}

	var cl3 := cluster_root as Node3D
	var overall_min := Vector3(1e9, 1e9, 1e9)
	var overall_max := Vector3(-1e9, -1e9, -1e9)
	var found_mesh := false
	var has_baked_mesh := false
	var total_tris := 0
	var total_surfaces := 0
	var mesh_nodes := 0
	var collider_count := 0

	var q: Array[Node] = [cl3]
	while not q.is_empty():
		var cur: Node = q.pop_front()
		if cur is MeshInstance3D:
			var mi := cur as MeshInstance3D
			if mi.mesh != null:
				mesh_nodes += 1
				var la := _compute_mesh_local_aabb(mi, cl3)
				overall_min = overall_min.min(la.position)
				overall_max = overall_max.max(la.end)
				found_mesh = true
				if la.position.y < -0.25:
					violations.append({
						"check": "V5",
						"node": "%s/%s" % [cname, mi.name],
						"pos": Vector2.ZERO,
						"msg": "Cluster mesh '%s' local min_y=%.2fm < -0.25m" % [mi.name, la.position.y]
					})
				var tc := _count_mesh_tris(mi.mesh)
				var mtris: int = tc["tris"]
				var msurfs: int = tc["surfaces"]
				total_tris += mtris
				total_surfaces += msurfs
				var is_merged := (
					mi.name.find("Merged") != -1 or
					mi.name == "AnchorVisuals" or
					mi.name == "MergedClutter" or
					mi.mesh.resource_path.find("/clusters/meshes/") != -1
				)
				if is_merged:
					has_baked_mesh = true
				elif mtris >= 1500:
					violations.append({
						"check": "V5",
						"node": "%s/%s" % [cname, mi.name],
						"pos": Vector2.ZERO,
						"msg": "Sub-mesh '%s' has %d tris >= 1500" % [mi.name, mtris]
					})
		elif cur is MultiMeshInstance3D:
			var mmi := cur as MultiMeshInstance3D
			if mmi.multimesh != null and mmi.multimesh.mesh != null:
				var tc2 := _count_mesh_tris(mmi.multimesh.mesh)
				total_tris += int(tc2["tris"]) * mmi.multimesh.instance_count
				total_surfaces += int(tc2["surfaces"])
				mesh_nodes += 1
		elif cur is StaticBody3D:
			var sb := cur as StaticBody3D
			var sname := sb.name.to_lower()
			var pname := sb.get_parent().name.to_lower() if (sb.get_parent() != null and sb.get_parent() != cl3) else ""
			if (sb.collision_layer & 16) == 0:
				violations.append({
					"check": "V5",
					"node": "%s/%s" % [cname, sb.name],
					"pos": Vector2.ZERO,
					"msg": "StaticBody3D '%s' missing Layer 5 (16) collision_layer=%d" % [sb.name, sb.collision_layer]
				})
			var clutter_kw := ["tuft", "fern", "grass", "moss", "mushroom", "pebble", "flower", "skull", "candle", "clutter", "mergedclutter"]
			for kw in clutter_kw:
				if sname.find(kw) != -1 or pname.find(kw) != -1:
					violations.append({
						"check": "V5",
						"node": "%s/%s" % [cname, sb.name],
						"pos": Vector2.ZERO,
						"msg": "Collider found on small clutter node '%s'" % sb.name
					})
					break
			for ch in sb.get_children():
				if ch is CollisionShape3D and not (ch as CollisionShape3D).disabled:
					collider_count += 1
		for ch in cur.get_children():
			q.append(ch)

	stats["tris"] = total_tris
	stats["surfaces"] = total_surfaces
	stats["mesh_nodes"] = mesh_nodes
	stats["visual_elements"] = mesh_nodes
	stats["colliders"] = collider_count

	if found_mesh:
		var span_x := overall_max.x - overall_min.x
		var span_z := overall_max.z - overall_min.z
		stats["footprint_x"] = snappedf(span_x, 0.01)
		stats["footprint_z"] = snappedf(span_z, 0.01)
		stats["min_y"] = snappedf(overall_min.y, 0.01)
		if overall_min.y > 0.15:
			violations.append({
				"check": "V5",
				"node": cname,
				"pos": Vector2.ZERO,
				"msg": "Cluster floats above local origin: min_y=%.2fm > 0.15m" % overall_min.y
			})
		if span_x > 12.0 or span_z > 12.0:
			violations.append({
				"check": "V5",
				"node": cname,
				"pos": Vector2.ZERO,
				"msg": "Cluster XZ footprint %.2fx%.2fm exceeds 12.0m bound" % [span_x, span_z]
			})
	else:
		violations.append({
			"check": "V5",
			"node": cname,
			"pos": Vector2.ZERO,
			"msg": "Cluster contains no MeshInstance3D visuals"
		})

	if total_tris > 12000:
		violations.append({
			"check": "V5",
			"node": cname,
			"pos": Vector2.ZERO,
			"msg": "Cluster total tris %d > 12000" % total_tris
		})
	if has_baked_mesh and total_surfaces > 8:
		violations.append({
			"check": "V5",
			"node": cname,
			"pos": Vector2.ZERO,
			"msg": "Baked cluster surface count %d > 8" % total_surfaces
		})
	if collider_count > 4:
		violations.append({
			"check": "V5",
			"node": cname,
			"pos": Vector2.ZERO,
			"msg": "Cluster has %d enabled CollisionShape3Ds > 4" % collider_count
		})

	_scan_nested_banned_assets(cl3, cluster_path, violations)

	return {
		"cluster_path": cluster_path,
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
