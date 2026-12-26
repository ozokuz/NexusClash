extends Node

const WIDTH := 222
const HEIGHT := 174
const PORTRAIT_SIZE := 128
const OUTPUT_DIR := "res://Game/Ui/Hud/BuildBar/Previews"

func _ready() -> void:
	call_deferred("_render_all")


func _render_all() -> void:
	var dir_abs := ProjectSettings.globalize_path(OUTPUT_DIR)
	DirAccess.make_dir_recursive_absolute(dir_abs)

	# Instantiate C# BuildPreviewBridge via dynamic script class lookup
	var bridge_node := _create_bridge()
	if bridge_node == null:
		push_error("[BuildPreviewRenderer] Failed to instantiate BuildPreviewBridge")
		get_tree().quit(1)
		return
	add_child(bridge_node)

	var viewport := SubViewport.new()
	viewport.size = Vector2i(WIDTH, HEIGHT)
	viewport.transparent_bg = true
	viewport.own_world_3d = true
	viewport.msaa_3d = Viewport.MSAA_4X
	viewport.render_target_update_mode = SubViewport.UPDATE_ALWAYS
	add_child(viewport)

	var env := Environment.new()
	env.background_mode = Environment.BG_COLOR
	env.background_color = Color(0.0, 0.0, 0.0, 0.0)
	env.ambient_light_source = Environment.AMBIENT_SOURCE_COLOR
	env.ambient_light_color = Color(0.75, 0.80, 0.88, 1.0)
	env.ambient_light_energy = 0.55

	var world_env := WorldEnvironment.new()
	world_env.environment = env
	viewport.add_child(world_env)

	var key_light := DirectionalLight3D.new()
	key_light.name = "KeyLight"
	key_light.light_color = Color(1.0, 0.97, 0.92, 1.0)
	key_light.light_energy = 1.25
	key_light.rotation_degrees = Vector3(-50.0, 20.0, 0.0)
	viewport.add_child(key_light)

	var fill_light := DirectionalLight3D.new()
	fill_light.name = "FillLight"
	fill_light.light_color = Color(0.75, 0.85, 1.0, 1.0)
	fill_light.light_energy = 0.55
	fill_light.rotation_degrees = Vector3(-20.0, -120.0, 0.0)
	viewport.add_child(fill_light)

	var camera := Camera3D.new()
	camera.name = "PreviewCamera"
	camera.projection = Camera3D.PROJECTION_ORTHOGONAL
	camera.near = 0.1
	camera.far = 200.0
	camera.current = true
	viewport.add_child(camera)

	var stage := Node3D.new()
	stage.name = "Stage"
	viewport.add_child(stage)

	var names: Array = bridge_node.call("GetBuildableNames")
	var aspect := float(WIDTH) / float(HEIGHT)

	for type_name in names:
		for child in stage.get_children():
			stage.remove_child(child)
			child.free()

		var root: Node3D = bridge_node.call("BuildOperationalVisual", stage, type_name)
		if root == null:
			push_error("[BuildPreviewRenderer] Failed to build visual for %s" % type_name)
			get_tree().quit(1)
			return

		var bounds := _compute_bounds(root)
		_frame_bounds(camera, bounds, aspect)

		if not await _save_view(viewport, "%s/%s.png" % [dir_abs, type_name.to_snake_case()]):
			return

	print("[NexusClash] Rendered %d build previews." % names.size())
	var variants: Dictionary = bridge_node.call("GetVariantPaths")
	for variant_name in variants:
		for child in stage.get_children():
			stage.remove_child(child)
			child.free()
		var variant: Node3D = bridge_node.call("BuildVariantVisual", stage, variants[variant_name])
		_frame_bounds(camera, _compute_bounds(variant), aspect)
		if not await _save_view(viewport, "%s/%s.png" % [dir_abs, variant_name]):
			return

	for tool_name in bridge_node.call("GetRoadToolNames"):
		for child in stage.get_children():
			stage.remove_child(child)
			child.free()
		var road: Node3D = bridge_node.call("BuildRoadVisual", stage, tool_name)
		_frame_bounds(camera, _compute_bounds(road), aspect, 45.0, 55.0)
		if not await _save_view(viewport, "%s/%s.png" % [dir_abs, tool_name]):
			return

	await _render_heroes(bridge_node, viewport, camera, stage)
	get_tree().quit(0)


func _render_heroes(bridge_node: Node, viewport: SubViewport, camera: Camera3D, stage: Node3D) -> void:
	viewport.size = Vector2i(PORTRAIT_SIZE, PORTRAIT_SIZE)
	var paths: Dictionary = bridge_node.call("GetHeroPortraitPaths")
	for type_name in paths:
		for child in stage.get_children():
			stage.remove_child(child)
			child.free()
		var root: Node3D = bridge_node.call("BuildHeroVisual", stage, type_name)
		if root == null:
			push_error("[BuildPreviewRenderer] Failed to build visual for %s" % type_name)
			get_tree().quit(1)
			return
		_frame_bounds(camera, _compute_bounds(root), 1.0, 12.0, 20.0)
		if not await _save_view(viewport, ProjectSettings.globalize_path(paths[type_name])):
			return
	print("[NexusClash] Rendered %d Hero portraits." % paths.size())


# Waits two frames so the SubViewport renders the newly placed model, then saves it.
func _save_view(viewport: SubViewport, out_path: String) -> bool:
	await get_tree().process_frame
	await RenderingServer.frame_post_draw
	await get_tree().process_frame
	await RenderingServer.frame_post_draw

	var img := viewport.get_texture().get_image()
	var err := img.save_png(out_path)
	if err != OK:
		push_error("[BuildPreviewRenderer] Failed to save %s (err %d)" % [out_path, err])
		get_tree().quit(1)
		return false

	print("[NexusClash] Rendered %s (%dx%d)" % [out_path, img.get_width(), img.get_height()])
	return true


func _create_bridge() -> Node:
	var cs_script := load("res://Tools/BuildPreviewBridge.cs")
	if cs_script != null:
		return cs_script.new()
	return null


func _compute_bounds(root: Node3D) -> AABB:
	var has_bounds := false
	var combined := AABB()
	var stack: Array[Node] = [root]
	while not stack.is_empty():
		var node: Node = stack.pop_back()
		if node is Node3D and not node.visible:
			continue
		if node is MeshInstance3D or node is MultiMeshInstance3D:
			var mi := node as GeometryInstance3D
			var local_aabb := mi.get_aabb()
			var world_aabb := mi.global_transform * local_aabb
			if not has_bounds:
				combined = world_aabb
				has_bounds = true
			else:
				combined = combined.merge(world_aabb)
		for child in node.get_children():
			stack.append(child)

	if not has_bounds:
		return AABB(Vector3(-0.5, 0.0, -0.5), Vector3.ONE)
	return combined


# Front-right, looking down 30 degrees unless told otherwise.
func _frame_bounds(camera: Camera3D, bounds: AABB, aspect: float, pitch := 30.0, yaw := 35.0) -> void:
	var pitch_rad := deg_to_rad(pitch)
	var yaw_rad := deg_to_rad(yaw)
	var dir_to_cam := Vector3(
		sin(yaw_rad) * cos(pitch_rad),
		sin(pitch_rad),
		cos(yaw_rad) * cos(pitch_rad)
	).normalized()

	var c := bounds.get_center()
	camera.global_position = c + dir_to_cam * 50.0
	camera.look_at(c, Vector3.UP)

	var cam_right := camera.global_basis.x
	var cam_up := camera.global_basis.y

	var min_x := INF
	var max_x := -INF
	var min_y := INF
	var max_y := -INF
	for i in range(8):
		var corner := bounds.get_endpoint(i)
		var offset := corner - c
		var x := offset.dot(cam_right)
		var y := offset.dot(cam_up)
		min_x = minf(min_x, x)
		max_x = maxf(max_x, x)
		min_y = minf(min_y, y)
		max_y = maxf(max_y, y)

	var centre := c + cam_right * ((min_x + max_x) * 0.5) + cam_up * ((min_y + max_y) * 0.5)
	var full_height := (max_y - min_y)
	var full_width := (max_x - min_x)
	camera.size = maxf(full_height, full_width / aspect) * 1.06
	camera.global_position = centre + dir_to_cam * 50.0
	camera.look_at(centre, Vector3.UP)
