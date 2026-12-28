# Version 3 (Godot): VR MVP design

Status: design input from the maintainer (2026-12-24), for the version 3 research (T-267) and plan (T-268).
Version 3 is a Godot desktop game that can be moved to a VR headset, in this repository as `godot/` next to `web/`
(v1) and `unity/` (v2). The desktop game is in development ([status](versions.md)); the VR work described here has not
started and follows the desktop release ([plan](godot-v3-plan.md), M4). The open points at the end were the questions
for the [research](godot-v3-research.md).

## Design rules

1. **View.** First person in VR; third person for desktop (as in `/play/`, `V` switches). The camera is never moved
   by the game in VR (no forced turns or head bob): the death sequence fades instead of moving the view.
2. **Input separate from rules.** Keyboard, mouse, gamepad and VR controllers trigger the same named actions
   (move/teleport, interact, answer, inventory, next tool, use tool, pause). The rules stay in one pure layer: the
   C# library `rules/HvGame.Rules` (Godot C# references it as a project) or a twin checked against
   `tests/parity/*.json`, as v1 (game.js) and v2 (Unity) already do.
3. **Movement by teleport** in VR (arc pointer, snap turn in steps), to reduce motion sickness; smooth movement only as
   an option. The zone rule still runs on the feet position after each teleport, and a teleport target inside a live
   working zone counts like walking into it.
4. **Light models and effects:** at least **72 frames per second** on a standalone headset (Meta Quest class): low
   polygon greybox plus the v1 CC0 textures at modest sizes, baked or simple lighting, no heavy post-processing.
5. **Gentle arc flash.** No bright full-view flash in a headset: a short, dim, low-contrast fade with sound and
   haptics, never more than 3 flashes a second (WCAG 2.3.1), and the "Reduce flashing" setting (one steady fade) is
   on by default in VR.
6. **World-space panels** for PPE selection (inventory), questions, the score and the task, placed in the scene or
   on the wrist, not a flat screen overlay. Desktop may use the same panels in front of the camera.

## Open points for T-267/T-268

- Godot 4 .NET on the Quest (Android export) versus GDScript twins of the rules.
- OpenXR setup (Godot OpenXR vendors plugin for Quest; SteamVR for PC VR) and Godot XR Tools for teleport and
  pointer interaction.
- Comfort settings: snap-turn angle, seated mode (the raised-hand height of the zone rule must follow the real
  height or a set standing height), and how ladders (climb steps) work in VR.
- CI: headless exports and tests (GUT or gdUnit4) on GitHub Actions, per-client workflow paths, a separate tag
  (`v3.0.0` or `godot-v3.0.0`).
