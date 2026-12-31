extends Node
## Mouse and keys of the game's window for the simulated headset on a PC (T-540). Only the build of godot-quest-on-pc.yml
## has this script (scripts/quest_on_pc/prepare.py adds it as an autoload in the job's checkout); neither the desktop game nor the Quest's
## package does. It decides nothing: once per picture it reports what is pressed to bridge.py, on this computer only.
## A click on the picture takes the mouse, F10 or another window in front gives it back.

const PORT := "HVGAME_BRIDGE_PORT"
const SCALE := "HVGAME_XR_SCALE"

var _bridge := PacketPeerUDP.new()
var _active := false
var _down := {}
var _tapped := {}
var _move := Vector2.ZERO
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
	get_window().focus_exited.connect(_free)
	print("[Bridge] input goes to port ", port)


func _process(_delta: float) -> void:
	if _scale > 0:  # the null compositor asks for tiny pictures
		var xr := XRServer.find_interface("OpenXR") as OpenXRInterface
		if xr != null and xr.is_initialized() and not is_equal_approx(xr.render_target_size_multiplier, _scale):
			xr.render_target_size_multiplier = _scale
	var keys := _down.duplicate()
	keys.merge(_tapped)
	var news := {"active": _active, "keys": keys.keys(), "dx": _move.x, "dy": _move.y, "wheel": _wheel}
	_bridge.put_packet(JSON.stringify(news).to_utf8_buffer())
	_tapped.clear()
	_move = Vector2.ZERO
	_wheel = 0


func _input(event: InputEvent) -> void:
	get_viewport().set_input_as_handled()  # the headset's hands play, not the desktop's keys
	if event is InputEventMouseButton:
		_button(event)
	elif event is InputEventMouseMotion and _active:
		_move += event.screen_relative
	elif event is InputEventKey and _active and not event.echo:
		if event.physical_keycode == KEY_F10:
			_free()
		else:
			_press(OS.get_keycode_string(event.physical_keycode), event.pressed)


func _button(event: InputEventMouseButton) -> void:
	if not _active:
		if event.pressed and event.button_index == MOUSE_BUTTON_LEFT:
			_active = true
			Input.mouse_mode = Input.MOUSE_MODE_CAPTURED
		return
	match event.button_index:
		MOUSE_BUTTON_LEFT:
			_press("MouseLeft", event.pressed)
		MOUSE_BUTTON_RIGHT:
			_press("MouseRight", event.pressed)
		MOUSE_BUTTON_WHEEL_UP:
			_wheel += int(event.pressed)
		MOUSE_BUTTON_WHEEL_DOWN:
			_wheel -= int(event.pressed)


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
	Input.mouse_mode = Input.MOUSE_MODE_VISIBLE
