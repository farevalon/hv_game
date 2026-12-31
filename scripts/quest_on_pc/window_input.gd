extends Node
## Mouse and keys of the game's window for the simulated headset on a PC (T-540). Only the build of godot-quest-on-pc.yml
## has this script (scripts/quest_on_pc/prepare.py adds it as an autoload in the job's checkout); neither the desktop game nor the Quest's
## package does. It decides nothing: once per picture it reports what happened to bridge.py, on this computer only.
##
## HVGAME_MOUSE says how the mouse works. "remote": the pointer stays free and is never captured, since a remote desktop
## says where the pointer is, not how far it moved; the window plays while it has the focus. "capture": a click on the
## picture takes the mouse, F10 or another window in front gives it back.

const PORT := "HVGAME_BRIDGE_PORT"
const SCALE := "HVGAME_XR_SCALE"
const MOUSE := "HVGAME_MOUSE"
const VIEW := "HVGAME_XR_VIEW"
const THINGS := 3  # PhysicsLayers.AimRay
const LEFT_EYE_M := -0.0315
const FAR_M := 7.0
const DIALOG_M := 1.5  # XrBoards.Dialog.DistanceM
const DIALOG_FAR_M := 2.2
const DIALOG_ASIDE := Vector2(25, 15)  # degrees sideways, and up or down
const PANELS := ["StartScreen", "InventoryPanel", "QuestionPanel", "ScadaPanel", "SummaryPanel", "ReportPanel", "PausePanel"]

var _bridge := PacketPeerUDP.new()
var _remote := false
var _active := false
var _down := {}
var _tapped := {}
var _move := Vector2.ZERO
var _pointer := []  # what the free pointer did, in order: [what, x, y] in the window's pixels; a release also has the distance
var _place := Vector2(-1, -1)  # where the free pointer is; before the first event, and for a captured mouse, the middle
var _view := Vector2.ZERO  # half of the picture's width and height, as tangents
var _depth := 0.0
var _boards: Node
var _dialog := false
var _tested := false  # for try_out.py: which panel is open, and where its buttons are in the window
var _wheel := 0
var _scale := 0.0


func _ready() -> void:
	process_mode = Node.PROCESS_MODE_ALWAYS
	process_priority = 1000  # after the game has put its boards into their places
	var port := OS.get_environment(PORT).to_int()
	if port <= 0 or _bridge.connect_to_host("127.0.0.1", port) != OK:
		set_process(false)
		set_physics_process(false)
		set_process_input(false)
		return
	_scale = OS.get_environment(SCALE).to_float()
	var view := OS.get_environment(VIEW).split_floats("x")
	if view.size() == 2:
		_view = Vector2(view[0], view[1])
	_remote = OS.get_environment(MOUSE) == "remote"
	_tested = OS.get_environment("HVGAME_COUNT_FILE") != ""
	get_window().focus_exited.connect(_free)
	if _remote:
		Input.use_accumulated_input = false  # each place by itself, so that a jump can be told from a movement
	print("[Bridge] input goes to port ", port, ", mouse: ", "remote" if _remote else "capture")


func _process(_delta: float) -> void:
	if _scale > 0:  # the null compositor asks for tiny pictures
		var xr := XRServer.find_interface("OpenXR") as OpenXRInterface
		if xr != null and xr.is_initialized() and not is_equal_approx(xr.render_target_size_multiplier, _scale):
			xr.render_target_size_multiplier = _scale
	if _remote:
		_active = _active or get_window().has_focus()
		if Input.mouse_mode != Input.MOUSE_MODE_VISIBLE:
			Input.mouse_mode = Input.MOUSE_MODE_VISIBLE
	_keep_dialog_in_sight()
	var keys := _down.duplicate()
	keys.merge(_tapped)
	var size := get_window().size
	var news := {
		"active": _active, "keys": keys.keys(), "dx": _move.x, "dy": _move.y, "wheel": _wheel,
		"pointer": _pointer, "size": [size.x, size.y], "depth": _depth,
		"dialog": _dialog,
	}
	if _tested:
		news["test"] = _seen()
	_bridge.put_packet(JSON.stringify(news).to_utf8_buffer())
	_tapped.clear()
	_pointer.clear()
	_move = Vector2.ZERO
	_wheel = 0


## A window shows less than a headset, and nobody turns the head to look for a dialog: it stands before the eyes when it
## opens. With a free pointer it also comes round again as soon as its buttons could be outside the picture (the game itself
## waits for 75 degrees). Not with a captured mouse: that points with the view, and would push the button away from itself.
func _keep_dialog_in_sight() -> void:
	if not is_instance_valid(_boards):  # a new run builds a new world
		_boards = get_tree().root.find_child("XrScreen", true, false)
	var board: Node3D = null
	if _boards != null:
		board = _boards.get_node_or_null("Dialogs") as Node3D
	var camera := get_viewport().get_camera_3d()
	var open := board != null and camera != null and board.visible
	if open:
		var to := camera.global_transform.affine_inverse() * board.global_position
		var aside := rad_to_deg(absf(atan2(to.x, -to.z)))
		var above := rad_to_deg(absf(atan2(to.y, Vector2(to.x, to.z).length())))
		var lost := aside > DIALOG_ASIDE.x or above > DIALOG_ASIDE.y or to.length() > DIALOG_FAR_M
		if not _dialog or (_remote and lost):
			var eyes := camera.global_position
			board.call("Face", eyes - camera.global_basis.z.normalized() * DIALOG_M, eyes)
	_dialog = open


func _seen() -> Dictionary:
	var camera := get_viewport().get_camera_3d()
	if camera == null:
		return {}
	var ahead := -camera.global_basis.z
	var found := {
		"at": [camera.global_position.x, camera.global_position.z], "yaw": rad_to_deg(atan2(-ahead.x, -ahead.z)), "panel": "", "buttons": [],
	}
	var cues := get_tree().root.find_child("Cues", true, false)
	if cues != null:
		for part: Node in cues.get_children():
			var thing := part as Node3D
			if thing != null and thing.visible:
				var there := thing.global_position
				found[str(thing.name)] = [_pixel(camera, there), [there.x, there.y, there.z]]
	if not _dialog:
		return found
	var face := _boards.get_node("Dialogs/Face") as MeshInstance3D
	var view := _boards.get_node("Dialogs/View") as SubViewport
	for name_of_panel: String in PANELS:
		var panel := view.find_child(name_of_panel, true, false) as Control
		if panel == null or not panel.is_visible_in_tree():
			continue
		found["panel"] = name_of_panel
		for button: BaseButton in panel.find_children("*", "BaseButton", true, false):
			if not button.is_visible_in_tree() or button.disabled:
				continue
			var unit := button.get_global_rect().get_center() / Vector2(view.size_2d_override) - Vector2(0.5, 0.5)
			var wide: Vector2 = (face.mesh as QuadMesh).size
			var words := [str(button.get("text"))]
			for label: Label in button.find_children("*", "Label", true, false):  # a card of the equipment, with its "ON"
				words.append(label.text)
			found["buttons"].append([" ".join(words).strip_edges(), str(button.name), _pixel(camera, face.global_transform * Vector3(unit.x * wide.x, -unit.y * wide.y, 0))])
	return found


func _pixel(camera: Camera3D, place: Vector3) -> Array:
	var to := camera.global_transform.affine_inverse() * place - Vector3(LEFT_EYE_M, 0, 0)
	if to.z > -0.05:
		return []
	var size := Vector2(get_window().size)
	var scale := maxf(size.x / (2 * _view.x), size.y / (2 * _view.y))
	return [roundi(size.x / 2 - to.x / to.z * scale), roundi(size.y / 2 + to.y / to.z * scale)]


## How far ahead the thing is that the player sees under the pointer (0: nothing). The hand is beside the eye, so its ray
## meets the pointer at one distance only.
func _physics_process(_delta: float) -> void:
	_depth = _ahead()


func _ahead() -> float:
	var camera := get_viewport().get_camera_3d()
	if camera == null or _view == Vector2.ZERO:
		return 0.0
	var size := Vector2(get_window().size)
	var from_middle := (_place - size / 2) if _place.x >= 0 else Vector2.ZERO
	var scale := maxf(size.x / (2 * _view.x), size.y / (2 * _view.y))  # controls.py's picture_scale
	var eye := camera.global_transform * Vector3(LEFT_EYE_M, 0, 0)
	var way := camera.global_basis * Vector3(from_middle.x / scale, -from_middle.y / scale, -1)
	var nearest := 0.0
	var face: MeshInstance3D = null
	if is_instance_valid(_boards):  # an open dialog is drawn and pressed over the board at the left hand, though that is nearer
		face = _boards.get_node_or_null("Dialogs/Face" if _dialog else "Hand/Face") as MeshInstance3D
	if face != null and face.is_visible_in_tree():
		nearest = _on_board(face, eye, way)
	if _dialog:
		return nearest if nearest > 0 else DIALOG_M
	if nearest == 0:
		var ray := PhysicsRayQueryParameters3D.create(eye, eye + way * FAR_M, THINGS)
		ray.collide_with_areas = true
		var hit := camera.get_world_3d().direct_space_state.intersect_ray(ray)
		if not hit.is_empty():
			nearest = eye.distance_to(hit.position) / way.length()
	return nearest


func _on_board(face: MeshInstance3D, eye: Vector3, way: Vector3) -> float:
	var back := face.global_transform.affine_inverse()
	var from := back * eye
	var to := back.basis * way
	if is_zero_approx(to.z):
		return 0.0
	var depth := -from.z / to.z
	var at := from + to * depth
	var half: Vector2 = (face.mesh as QuadMesh).size / 2
	return depth if absf(at.x) <= half.x and absf(at.y) <= half.y else 0.0


func _input(event: InputEvent) -> void:
	get_viewport().set_input_as_handled()  # the headset's hands play, not the desktop's keys
	if event is InputEventMouse:
		_let_go_of_modifiers(event)
	if event is InputEventMouseButton:
		_button(event)
	elif event is InputEventMouseMotion and _active:
		if _remote:
			_point("drag" if event.button_mask & MOUSE_BUTTON_MASK_LEFT else "hover", event)
		else:
			_move += event.screen_relative
	elif event is InputEventKey and _active and not event.echo:
		if event.physical_keycode == KEY_F10:
			if not _remote:
				_free()
		else:
			_press(OS.get_keycode_string(event.physical_keycode), event.pressed)


func _button(event: InputEventMouseButton) -> void:
	if not _active:
		if not event.pressed or event.button_index != MOUSE_BUTTON_LEFT:
			return
		_active = true
		if not _remote:
			Input.mouse_mode = Input.MOUSE_MODE_CAPTURED
			return
	match event.button_index:
		MOUSE_BUTTON_LEFT:
			if _remote:
				_point("press" if event.pressed else "release", event)
			else:
				_press("MouseLeft", event.pressed)
		MOUSE_BUTTON_RIGHT:
			if _remote:
				_point("drag" if event.button_mask & MOUSE_BUTTON_MASK_LEFT else "hover", event)
			_press("MouseRight", event.pressed)
		MOUSE_BUTTON_WHEEL_UP:
			_wheel += int(event.pressed)
		MOUSE_BUTTON_WHEEL_DOWN:
			_wheel -= int(event.pressed)


func _point(what: String, event: InputEventMouse) -> void:
	# The window's pixels. Neither the visible rectangle nor the window's mouse_exited helps: with OpenXR both mean the
	# headset's picture. While a button is held, places outside the window come too.
	var at := get_viewport().get_final_transform() * event.position
	_place = at if Rect2(Vector2.ZERO, get_window().size).has_point(at) else Vector2(-1, -1)
	if what == "hover" and not _pointer.is_empty() and _pointer[-1][0] == "hover":
		_pointer.pop_back()  # only the last place counts
	_pointer.append([what, roundi(at.x), roundi(at.y)])
	if what == "release":  # a click: how far away the thing at this place is, not what the pointer meets later
		_pointer[-1].append(_ahead())


## Ctrl and Shift, if their release never came: every event of the mouse says whether they are down.
func _let_go_of_modifiers(event: InputEventMouse) -> void:
	if not event.ctrl_pressed:
		_down.erase("Ctrl")
	if not event.shift_pressed:
		_down.erase("Shift")


func _press(key: String, down: bool) -> void:
	if down:
		_down[key] = true
		_tapped[key] = true
	else:
		_down.erase(key)


func _free() -> void:
	_active = false
	_down.clear()
	_tapped.clear()
	_pointer.clear()
	Input.mouse_mode = Input.MOUSE_MODE_VISIBLE
