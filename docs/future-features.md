# Future features

Tasks taken off the [kanban board](kanban.md) on 2026-12-23, when version 2 was re-planned for a hard
5-day limit (task T-249). Version 2.0.0 is a vertical slice: case **C01** (open 24 kV cabinet: zones,
electrocution, question) and emergency **E04** (kiosk SCADA alarm, 2 kg CO2), end to end in Unity with simple
geometry, frozen as tag `v2.0.0` (not published online; [Versions](versions.md)). The slice is one constant, `SliceRoute.Route` in
`unity/Assets/Scripts/Boot/SliceRoute.cs` (T-251); for comparison, `/v1/play/?seed=35` starts with C01 and draws
E04. Everything below waits until after that release. Nothing was
deleted: the ids are the old task ids (their history is in git, `kanban/board.json` before this change), and an
item goes back on the board as a backlog task with the same id when it is picked up.

## Deferred after v2.0.0 (maintainer: essentials only, 2026-12-24)

Open slice follow-ups the release review (T-105) took off the board; each is back in backlog with this note.

- **T-254** Greybox follow-ups: route line through the case stations only (v1 `buildRoute` leaves the kiosk off it), a C# route-clearance test, symbol references instead of main.js line numbers.
- **T-255** T-91 review follow-ups: effect targets refreshed from the built objects' transforms, one freeze owner (`GatePlayer`), scene tests for alarm, outage, time-out and respawn facing, the emergency alarm on the message line, main.js `FADE_S` guarded (its Reduce-flashing toggle came with T-96).
- **T-282** Mouse-wheel parity: `Run/ToolInput` steps once per 0.15 s, while controls.js `wheelStep` adds up 50 px of wheel delta per step (a quick three-notch flick moves three tools on /play/, one in Unity); its comment cites `WHEEL_NOTCH` as seconds.
- **T-283** Test hardening: `PanelSceneTests` checks the T-270 card click only `if (director != null)`, and `PlayerViewTests` the standing head only if the bone is found; assert both are present.

## Version 2.1 and later: the rest of the Unity port

After v2.0.0 (the C01 + E04 slice). The pool release `v2.0` (C01, C02, C05, C06, C07, C11; E01, E04) stays the trace-parity subset, so these cases already have C# rules and traces; they need stations, views and a playtest in Unity.

- **T-88** Other v2.0 stations: disconnector + ladder (C02), lv_panel_460 (C05), ir_panel (C06), switchgear_bay (C07), fire_cabinet (C11) and E01 (overheat) (T-88 was narrowed to cabinet_24kv + kiosk; these builders, their play-mode checks and the E01 SCADA/overheat state come next, then `release=v2.0` draws in Unity).
- **T-197** Full port wave 1: C08 (live-dead-live) and C12 (thermal viewfinder, use step) (stations, view models, traces).
- **T-198** Full port wave 2: C03, C04 and emergencies E02, E03 (SCADA states) (stations, traces).
- **T-199** Full port wave 3: C09 (operating area, fuses, climb) and C10 (casualty); default = full pool; tag v2.1.0 (C10's casualty rules and the C12 viewfinder are in the C# rules since T-298, with traces for every case).

## Unity polish (deferred until the slice plays)

User decision 2026-12-23: simple geometry first; no audio, particles, art import or extra panels in v2.0.0.

- **T-92** Main menu, briefing screens, settings persisted in PlayerPrefs (v2.0.0 has only the Boot start screen (T-85, T-251)).
- **T-94** Task panel from TaskPanelModel, T toggle, no overlap at 1366x768 and 1024x576 (v2.0.0 shows the current step in the HUD (T-93)).
- **T-97** Accessibility: key rebinding, text size, colour-blind palette, subtitles, reduce flashes, keyboard navigation (v2.0.0 keeps the zone word next to the colour, <= 3 flashes/s and a Reduce flashing checkbox on the pause screen (T-91, T-93, T-96)).
- **T-98** Effects: lightning arc, smoke and flames, overheat glow, blackout; C06 thermal heat map view (v2.0.0 uses a static smoke placeholder and a screen flash).
- **T-99** Audio: a volume setting, the C10/C12 station hums, E01's cooling fans (T-266 brought audio.js's sounds as generated clips, the hum and 24 kV buzz with distance and pan, and M to mute; T-270 the inventory click).
- **T-193** Worker model (Quaternius CC0 GLB), animations, ladder pose, first-person view model of the held tool (v2.0.0 has third person with v1's worker, Idle/Walk/Run blended by speed; the shock and fall on electrocution (T-275); still missing: the PPE recolouring, the ladder pose and the held-tool view model).
- **In-scene SCADA screen** (cut from T-192): the kiosk's screen as a world-space UI Toolkit panel (or a render texture) of the same `ScadaScreen` tree, so VR can read it without the full-screen view (v2.0.0 shows the SCADA model only in the full-screen view, E on the screen; the kiosk screen is a plain coloured plane).
- **T-194** Guide me: numbered station markers and legend strip from GuideLabels.
- **Surface relief and roughness maps** (left out of T-279): URP Simple Lit fixes the normal-map strength at 1 (it
  ignores `_BumpScale`) and has no roughness map, so the gravel and concrete cannot get v1's stronger relief or the
  `rm` maps' roughness variation there. Moving the textured materials to URP Lit (bump scale, detail maps, a smoothness
  map built from v1's `rm` maps) would add both, at the cost of more shader variants and a larger WebGL build.
- **T-229** Import the CC0 art into unity/Assets via LFS, URP materials, WebGL import settings (v2.0.0 uses primitives with v1's CC0 textures (T-264) and v1's worker glb (T-265)).

## Rules library (C#) hardening

- **T-78** Unity test that Game.Num prints JS-style numbers under Mono and IL2CPP (watch the slice's texts in the WebGL tester pass (T-103) meanwhile).
- **T-225** [Preserve] on the C# Game output types or a note that they are never reflected (only matters if IL2CPP stripping bites; T-103 would show it).

## CI, testing and release hardening

- **T-104** Browser and performance matrix: Chrome, Edge, Firefox; load time, size, fps, 1366x768 (v2.0.0 is checked in headless Chromium only).
- **T-228** USER: make the Unity jobs required in the branch ruleset after 5 green runs on main (not reachable within 5 days).

## VR

- **T-200** VR-ready rules for v2: all input via Input System actions, replaceable first-person rig, in-scene HUD option (the slice already routes all input through one actions asset (T-89)).
- **T-201** VR with OpenXR + XR Interaction Toolkit (WebXR or a headset build).

## Mobile and touch

Twenty tasks planned 2026-12-22 as "version 3"; nothing of it is needed for version 2. Version 3 is now the Godot
desktop and VR game (T-267, T-268; its assistant plan is T-280), so these wait for a later version.

- **T-161** (three.js) Input mode: detect touch vs mouse as a pure model, ?input= override.
- **T-162** (three.js) Touch gestures 1: gesture classifier; one-finger walk, two-finger look, pinch.
- **T-163** (three.js) Touch gestures 2: tap = E, hold = X, tool bar, Menu and Climb-down buttons.
- **T-164** (three.js) main.js on touch: bypass pointer lock, pause via a button.
- **T-165** (three.js) Mobile graphics profile: pixel ratio cap, cheaper shadows, ?gfx= override.
- **T-166** (three.js) Responsive landscape layout, rotate overlay, fullscreen, 44 px tap targets.
- **T-167** (three.js) In-scene HUD scaled for small screens.
- **T-168** (three.js) Headless mobile-emulation test (WebKit iPhone, Chromium Pixel, iPad).
- **T-169** (three.js) Docs for touch play (user guide, README, CLAUDE.md).
- **T-170** (three.js) Tester: whole run on emulated phone and tablet; desktop regression.
- **T-172** Idea: haptic feedback on touch.
- **T-173** Idea: optional gyroscope look on phones.
- **T-174** (three.js) USER: play a short run on your own phone.
- **T-175** (Unity) Mobile input with the same gesture scheme.
- **T-176** (Unity) Mobile quality tier (separate URP asset).
- **T-177** (Unity) UI Toolkit layouts for small screens.
- **T-178** (Unity) Decide the mobile build target: Android app and/or WebGL (Safari on iOS) (research).
- **T-179** (Unity) Android Build Support tools, only if T-178 picks Android.
- **T-180** (Unity) Mobile device testing on a phone and a tablet.
- **T-181** (Unity) Mobile parity check with the three.js touch layout.

## Version 1 (three.js) fixes and polish from reviews

Low-severity findings in `/play/`; `/v1/play/` is frozen and never changes.

- **T-128** Worker model follow-ups: CHANGELOG entry for the GLB, Node test of the model path.
- **T-129** Climbing pose on the ladder (arms raised by code).
- **T-133** Order penalty names the wrong step when two later steps share a target (C09 fuses).
- **T-135** Chain-link fence texture: light dots every 0.5 m.
- **T-138** Tool-in-hand follow-ups: water extinguisher fault counted twice, 'E/X' prompt.
- **T-140** Guide me: route hint numbering vs markers when the emergency is counted.
- **T-150** Cosmetic: mid-sentence item labels via itemName in prompts and PPE lists.
- **T-155** Viewfinder polish: phase tags clear of the header and spot meter.
- **T-183** Offer 'push the casualty free' only with insulating tools; clearer CO2 prompt.
- **T-216** Start screen with an unknown ?release=: keep the seed and options filled.
- **T-217** In-scene legend: long run label overlaps a wrapped hint.
- **T-235** Treat unsafe: "" consistently (C# and schema).
- **T-236** Replace 'until the distance meter is green' with the zone word (SAFE) (wording).
- **T-237** Lives hearts: shape cue for a lost heart, not colour only (hearts).
- **T-238** Distance meter: shorten the vicinity text to two lines (wording).
- **T-242** C05: E on the busbars mid-panel hits the 'terminals' marker (C05 is not in the slice).
- **T-243** C05 cover step: E on a busbar end is 'touch' from beside the panel (C05 is not in the slice).
- **T-247** C05 cover step: prompt says X although E does the step (C05 is not in the slice).

## Tooling and docs

- **T-117** Kanban follow-ups: sync only changed bodies; re-planning past planned; dashboard migration.
- **T-202** USER (optional): PATH order so `dotnet` is the .NET 10 SDK on D: (T-291) (scripts call the full path meanwhile).
- **T-218** Docs nits: LV tolerance wording, wrap long Markdown lines.
- **T-234** Trim the parity fixtures (state deltas, SCADA snapshots on change) (fixture trimming).

## Paused

- **T-147** Personal access keys for the game (Render web service, hashed keys, signed cookie) (paused 2026-12-21; Render is suspended and GitHub Pages is the host).

## Superseded (history only, no work left)

- **T-80** Frozen three.js game from a tag (done as T-51: tag v1.0.0 at /v1/play/).
- **T-102** Headless WebGL smoke in CI (done as T-256's `scripts/webgl_smoke.mjs` and T-258's `scripts/webgl_playthrough.mjs` in `unity.yml`).
- **T-81** C11 HV fuse + C12 surge arrester via GRP ladder (version 1 already ships 12 cases and climbing).
- C01 barrier: the "DANGER KEEP OUT" sign stations.js adds to the moved barrier (Unity greybox leaves it out; no rule affected). From the review of T-88.

## Versions 4 and 5, and the comparison

Maintainer decisions 2026-12-24, after version 3 (Godot, T-267/T-268); see [Versions](versions.md). The desktop games of both are finished since 2026-12-30 (4.0.0, 5.0.0); what is left here is VR on the Meta Quest 3.

- **T-284** Version 4: the Unity project as a native application for Windows desktop and Meta Quest (Android,
  OpenXR or the Meta XR SDK, XR rig and controller bindings, world-space UI Toolkit panels, mobile-GPU budget), with
  the C# rules unchanged. Decide with v3's VR milestone which version carries Quest first.
- **T-285** Version 5: an Unreal Engine application for desktop and VR; the rules ported (C++ or Blueprints) and
  checked against the same parity fixtures (`tests/parity/`).
- **T-286** Compare all versions on desktop and in VR with one method: the same cases and seeds, frame rate, load
  time, build size, visual quality, controls and comfort in VR, and development effort (CHANGELOG usage lines).
  Versions 1 and 2 have no VR mode: add WebXR or list them as desktop only. The round portal masts of version 2
  (square in version 1) are a maintainer decision (2026-12-24), not drift; version 3 follows version 2, and the
  colliders are the same.
