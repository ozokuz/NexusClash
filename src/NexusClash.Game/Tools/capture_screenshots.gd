extends Node

## Screenshot capture tool scene.
##
## Default run: captures the Field Guide pages into res://Game/Ui/Dialogs/FieldGuide
## (plus the reference views when --ref-dir=<dir> is given; --only-refs skips the Field Guide).
##
## Parity run (--set=parity): captures the parity shot set (entities, HUD, screens and dialogs)
## at a fixed 1280x720 into --out-dir=<dir> (default res://build/parity). Shots with a UI scale of
## their own are captured at that scale.
##
## Every run has settings of its own, never the player's: UI scale 100% and default quality, or
## --quality=low|medium|high.
## --shots=a,b limits either run to the named shots.
## --size=1920x1080 captures a parity run at another size.
## --ui-scale=1.5 enlarges the UI too, as the game does in a window of 1920x1080.
## --look=slate dresses the UI in another look than the one of a new player.
## --measure-looks=brass,glass measures those looks in turns, several times over, and prints how much more the later ones cost than the first. With --measure.
## --measure=300 also draws each parity shot that many times and prints what a frame costs.

const LOOK_ROUNDS := 8
const FIELD_GUIDE_DIR := "res://Game/Ui/Dialogs/FieldGuide"
const PARITY_DEFAULT_OUT_DIR := "res://build/parity"
const DEFAULT_SIZE := Vector2i(1280, 720)
const MAX_RESIZE_FRAMES := 120

var _parity := false
var _capture_size := DEFAULT_SIZE
var _ui_scale := 1.0
var _measured_frames := 0
var _measured_looks: PackedStringArray = []


func _ready() -> void:
	call_deferred("_capture_all")


func _capture_all() -> void:
	var args := OS.get_cmdline_user_args()
	var ref_dir := ""
	var skip_field_guide := false
	var shot_set := ""
	var out_dir := ""
	var quality := ""
	var look := ""
	var only_shots: Array[String] = []
	for arg in args:
		if arg.begins_with("--ref-dir="):
			ref_dir = arg.substr("--ref-dir=".length())
		elif arg == "--only-refs":
			skip_field_guide = true
		elif arg.begins_with("--set="):
			shot_set = arg.substr("--set=".length())
		elif arg.begins_with("--out-dir="):
			out_dir = arg.substr("--out-dir=".length())
		elif arg.begins_with("--size="):
			var sides := arg.substr("--size=".length()).split("x")
			_capture_size = Vector2i(int(sides[0]), int(sides[1]))
		elif arg.begins_with("--ui-scale="):
			_ui_scale = float(arg.substr("--ui-scale=".length()))
		elif arg.begins_with("--measure="):
			_measured_frames = int(arg.substr("--measure=".length()))
		elif arg.begins_with("--measure-looks="):
			_measured_looks = arg.substr("--measure-looks=".length()).split(",", false)
		elif arg.begins_with("--quality="):
			quality = arg.substr("--quality=".length())
		elif arg.begins_with("--look="):
			look = arg.substr("--look=".length())
		elif arg.begins_with("--shots="):
			for shot in arg.substr("--shots=".length()).split(",", false):
				only_shots.append(shot.strip_edges())

	if shot_set != "" and shot_set != "parity":
		push_error("[ScreenshotCapture] Unknown shot set: %s (known: parity)" % shot_set)
		get_tree().quit(2)
		return

	var cs_script := load("res://Tools/ScreenshotStagingBridge.cs")
	if cs_script == null:
		push_error("[ScreenshotCapture] Failed to load ScreenshotStagingBridge.cs")
		get_tree().quit(1)
		return

	var bridge: Node = cs_script.new()
	add_child(bridge)
	# Settings of its own for every run: a match that starts saves some, which would go into the player's.
	bridge.call("PrepareCapture", ProjectSettings.globalize_path("user://capture_settings.cfg"), quality, look)

	var stage := Node.new()
	stage.name = "CaptureStage"
	add_child(stage)

	if shot_set == "parity":
		var ok := await _capture_parity(bridge, stage, out_dir, only_shots)
		get_tree().quit(0 if ok else 1)
		return

	var fg_dir_abs := ProjectSettings.globalize_path(FIELD_GUIDE_DIR)
	DirAccess.make_dir_recursive_absolute(fg_dir_abs)

	if not skip_field_guide:
		var fg_shots: Array = bridge.call("GetFieldGuideShots")
		for shot_id in fg_shots:
			if not only_shots.is_empty() and not only_shots.has(str(shot_id)):
				continue
			var out_path := "%s/%s.png" % [fg_dir_abs, str(shot_id).to_snake_case()]
			var ok := await _capture_one(bridge, stage, str(shot_id), out_path)
			if not ok:
				get_tree().quit(1)
				return

	if ref_dir != "":
		DirAccess.make_dir_recursive_absolute(ref_dir)
		var ref_shots: Array = bridge.call("GetReferenceShots")
		for shot_id in ref_shots:
			var out_path := "%s/%s.png" % [ref_dir, shot_id]
			var ok := await _capture_one(bridge, stage, str(shot_id), out_path)
			if not ok:
				get_tree().quit(1)
				return

	print("[NexusClash] Screenshot capture completed.")
	get_tree().quit(0)


func _capture_parity(bridge: Node, stage: Node, out_dir: String, only_shots: Array[String]) -> bool:
	_parity = true
	var dir := out_dir if out_dir != "" else PARITY_DEFAULT_OUT_DIR
	if dir.begins_with("res://") or dir.begins_with("user://"):
		dir = ProjectSettings.globalize_path(dir)
	elif dir.is_relative_path():
		dir = ProjectSettings.globalize_path("res://").path_join(dir)
	DirAccess.make_dir_recursive_absolute(dir)
	# Keep Godot from importing the captured PNGs when the folder sits inside the project.
	_ensure_gdignore(dir)

	# Stage the first shot at the fixed size too, not at whatever size the window manager opened.
	await _settle_window_size()

	var all_shots: Array = bridge.call("GetParityShots")
	for wanted in only_shots:
		if not all_shots.has(wanted):
			push_error("[ScreenshotCapture] Unknown parity shot: %s" % wanted)
			return false

	var count := 0
	for shot_id in all_shots:
		if not only_shots.is_empty() and not only_shots.has(str(shot_id)):
			continue
		var out_path := "%s/%s.png" % [dir, shot_id]
		var ok := await _capture_one(bridge, stage, str(shot_id), out_path)
		if not ok:
			return false
		count += 1

	print("[NexusClash] Parity capture completed: %d shots -> %s" % [count, dir])
	return true


func _ensure_gdignore(dir: String) -> void:
	var project_root := ProjectSettings.globalize_path("res://").simplify_path()
	var current := dir.simplify_path()
	while current.begins_with(project_root) and current.length() > project_root.length():
		if current.get_base_dir().simplify_path() == project_root:
			var marker := current.path_join(".gdignore")
			if not FileAccess.file_exists(marker):
				FileAccess.open(marker, FileAccess.WRITE).close()
			return
		current = current.get_base_dir()


# A tiling window manager (e.g. Hyprland, i3, sway) may tile the window to any size and ignore
# resize requests, so the parity run renders the root viewport at a fixed size through the
# viewport stretch mode, whatever size the window ends up. This only applies to the capture run.
func _lock_capture_viewport() -> void:
	var root := get_tree().root
	root.content_scale_mode = Window.CONTENT_SCALE_MODE_VIEWPORT
	root.content_scale_aspect = Window.CONTENT_SCALE_ASPECT_KEEP
	root.content_scale_size = _capture_size
	root.content_scale_factor = 1.0


# Ask for the fixed window size and wait briefly for it; the locked viewport keeps the render
# at the fixed size even when the window manager refuses the request.
func _settle_window_size() -> void:
	DisplayServer.window_set_mode(DisplayServer.WINDOW_MODE_WINDOWED)
	_lock_capture_viewport()
	var frames := 0
	while get_viewport().get_visible_rect().size != Vector2(_capture_size) and frames < MAX_RESIZE_FRAMES:
		DisplayServer.window_set_size(_capture_size)
		await get_tree().process_frame
		frames += 1


# The UI at another UI scale, as the game shows it in a window of the capture size. A viewport of
# its own keeps text sharp: the locked root viewport would only enlarge a smaller picture.
func _create_scaled_viewport(ui_scale: float) -> SubViewport:
	var viewport := SubViewport.new()
	viewport.size = _capture_size
	viewport.size_2d_override = Vector2i(Vector2(_capture_size) / ui_scale)
	viewport.size_2d_override_stretch = true
	viewport.own_world_3d = true
	# An open list is a window of its own, which is only in the picture when it is drawn in here.
	viewport.gui_embed_subwindows = true
	viewport.render_target_update_mode = SubViewport.UPDATE_ALWAYS
	add_child(viewport)
	return viewport


func _capture_one(bridge: Node, stage: Node, shot_id: String, out_path: String) -> bool:
	for child in stage.get_children():
		stage.remove_child(child)
		child.free()

	await get_tree().process_frame

	var shot_viewport := get_viewport()
	var ui_scale: float = bridge.call("GetUiScale", shot_id) * _ui_scale
	if ui_scale != 1.0:
		shot_viewport = _create_scaled_viewport(ui_scale)
	stage.reparent(self if ui_scale == 1.0 else shot_viewport)

	var staged: Node = bridge.call("StageShot", stage, shot_id)
	if staged == null:
		push_error("[ScreenshotCapture] Failed to stage shot: %s" % shot_id)
		return false

	# Ensure saved display settings (e.g. fullscreen, UI scale) never alter the capture viewport
	DisplayServer.window_set_mode(DisplayServer.WINDOW_MODE_WINDOWED)
	DisplayServer.window_set_size(_capture_size)
	get_tree().root.content_scale_factor = 1.0

	if _parity:
		await _settle_window_size()
		# Shots that need laid-out UI (tooltips, cursor messages) finish staging here.
		for _i in range(2):
			await get_tree().process_frame
		if shot_viewport != get_viewport():
			# Its mouse would be over the ground in the top left corner. Over the Minimap it shows no tooltip.
			var mouse := InputEventMouseMotion.new()
			mouse.position = Vector2(100.0 * ui_scale, _capture_size.y - 100.0 * ui_scale)
			shot_viewport.push_input(mouse)
		bridge.call("SettleShot", stage, shot_id)

	# Wait several frames for UI layout, shadows, fog texture upload, and SSAO to settle
	for _i in range(6):
		await get_tree().process_frame
		await RenderingServer.frame_post_draw

	var img := shot_viewport.get_texture().get_image()
	if shot_viewport != get_viewport():
		stage.reparent(self)
		shot_viewport.queue_free()
	if _parity and img.get_size() != _capture_size:
		push_error("[ScreenshotCapture] %s captured at %dx%d, expected %dx%d" % [
			shot_id, img.get_width(), img.get_height(), _capture_size.x, _capture_size.y])
		return false

	var err := img.save_png(out_path)
	if err != OK:
		push_error("[ScreenshotCapture] Failed to save %s (err %d)" % [out_path, err])
		return false

	print("[NexusClash] Captured %s -> %s (%dx%d)" % [shot_id, out_path, img.get_width(), img.get_height()])
	if _measured_frames > 0:
		if _measured_looks.is_empty():
			await _measure(shot_id)
		else:
			await _measure_looks(bridge, shot_id)
	return true


# Draws what is staged now for some frames and prints what one costs. Run it with --disable-vsync.
func _measure(shot_id: String) -> void:
	var viewport := get_viewport().get_viewport_rid()
	RenderingServer.viewport_set_measure_render_time(viewport, true)
	for _i in range(60):
		await get_tree().process_frame
	var frames: Array[float] = []
	var gpu := 0.0
	var cpu := 0.0
	var last := Time.get_ticks_usec()
	for _i in range(_measured_frames):
		await get_tree().process_frame
		var now := Time.get_ticks_usec()
		frames.append((now - last) / 1000.0)
		last = now
		gpu += RenderingServer.viewport_get_measured_render_time_gpu(viewport)
		cpu += RenderingServer.viewport_get_measured_render_time_cpu(viewport) + RenderingServer.get_frame_setup_time_cpu()
	frames.sort()
	print("[NexusClash] Cost %s: frame %.2f ms (median %.2f, p95 %.2f), GPU %.2f ms, render CPU %.2f ms, %d draw calls, %d primitives, %d MB video memory" % [
		shot_id, frames.reduce(func(sum: float, one: float) -> float: return sum + one, 0.0) / frames.size(),
		frames[frames.size() / 2], frames[int(frames.size() * 0.95)], gpu / frames.size(), cpu / frames.size(),
		int(Performance.get_monitor(Performance.RENDER_TOTAL_DRAW_CALLS_IN_FRAME)),
		int(Performance.get_monitor(Performance.RENDER_TOTAL_PRIMITIVES_IN_FRAME)),
		int(Performance.get_monitor(Performance.RENDER_VIDEO_MEM_USED) / 1048576.0)])


# Shows the looks in turns, so that whatever else changes meanwhile, such as how warm the graphics card is, touches them alike.
func _measure_looks(bridge: Node, shot_id: String) -> void:
	var viewport := get_viewport().get_viewport_rid()
	RenderingServer.viewport_set_measure_render_time(viewport, true)
	var costs: Array[Dictionary] = []
	for _look in _measured_looks:
		costs.append({"gpu": [], "cpu": [], "frame": []})
	for _round in range(LOOK_ROUNDS):
		for i in range(_measured_looks.size()):
			bridge.call("ShowLook", _measured_looks[i])
			for _i in range(20):
				await get_tree().process_frame
			var gpu := 0.0
			var cpu := 0.0
			var start := Time.get_ticks_usec()
			for _i in range(_measured_frames):
				await get_tree().process_frame
				gpu += RenderingServer.viewport_get_measured_render_time_gpu(viewport)
				cpu += RenderingServer.viewport_get_measured_render_time_cpu(viewport) + RenderingServer.get_frame_setup_time_cpu()
			costs[i].gpu.append(gpu / _measured_frames)
			costs[i].cpu.append(cpu / _measured_frames)
			costs[i].frame.append((Time.get_ticks_usec() - start) / 1000.0 / _measured_frames)
	for i in range(_measured_looks.size()):
		var line := "[NexusClash] Cost %s %s:" % [shot_id, _measured_looks[i]]
		for kind: String in ["gpu", "frame", "cpu"]:
			line += " %s %.2f ms" % [kind, _mean(costs[i][kind])]
			if i > 0:
				var more: Array = []
				for turn in range(LOOK_ROUNDS):
					more.append(costs[i][kind][turn] - costs[0][kind][turn])
				var mean := _mean(more)
				var spread := sqrt(_mean(more.map(func(one: float) -> float: return (one - mean) * (one - mean))) / (LOOK_ROUNDS - 1))
				line += " (%+.2f +- %.2f)" % [mean, spread]
		print(line)


func _mean(values: Array) -> float:
	return values.reduce(func(sum: float, one: float) -> float: return sum + one, 0.0) / values.size()
