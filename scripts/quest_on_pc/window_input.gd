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

var _bridge := PacketPeerUDP.new()
var _remote := false
var _active := false
var _down := {}
var _tapped := {}
var _move := Vector2.ZERO
var _pointer := []  # what the free pointer did, in order: [what, x, y] in the window's pixels
var _wheel := 0
var _scale := 0.0


func _ready() -> void:
	process_mode = Node.PROCESS_MODE_ALWAYS
	var port := OS.get_environment(PORT).to_int()
	if port <= 0 or _bridge.connect_to_host("127.0.0.1", port) != OK:
		set_process(false)
		set_process_input(false)
		return
	_scale = OS.get_environment(SCALE).to_float()
	_remote = OS.get_environment(MOUSE) == "remote"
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
	var keys := _down.duplicate()
	keys.merge(_tapped)
	var size := get_window().size
	var news := {
		"active": _active, "keys": keys.keys(), "dx": _move.x, "dy": _move.y, "wheel": _wheel,
		"pointer": _pointer, "size": [size.x, size.y],
	}
	_bridge.put_packet(JSON.stringify(news).to_utf8_buffer())
	_tapped.clear()
	_pointer.clear()
	_move = Vector2.ZERO
	_wheel = 0


func _input(event: InputEvent) -> void:
	get_viewport().set_input_as_handled()  # the headset's hands play, not the desktop's keys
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
	if what == "hover" and not _pointer.is_empty() and _pointer[-1][0] == "hover":
		_pointer.pop_back()  # only the last place counts
	_pointer.append([what, roundi(at.x), roundi(at.y)])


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
