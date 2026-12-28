// Entry point: load the case pool, draw 5 cases for the seed, build the scene and run the game loop.
import * as THREE from "three";
import { createRenderer, createScene, buildBackground, buildRoute, MAT, Lightning } from "./scene.js";
import { buildStation, gameFire, gameTargets } from "./stations.js";
import { FirstPersonControls, chooseView, nextView, slotForKey, NEXT_TOOL_KEY, VIEW_STORAGE_KEY } from "./controls.js";
import { Player } from "./player.js";
import { Game, MAX_LIVES, DEATH_SECONDS, partName } from "./game.js";
import { Hud } from "./hud.js";
import { Ui, showReleaseError } from "./ui.js";
import {
  taskPanelModel, choosePanel, TASK_PANEL_STORAGE_KEY, guideLabels, chooseGuide, GUIDE_STORAGE_KEY, pauseSummary, runLabel,
} from "./taskpanel.js";
import { GuideMarkers } from "./guide.js";
import { scadaModel } from "./scada.js";
import { VIEWFINDER_ASPECT, VIEWFINDER_CROP, viewfinderSpotRadius, viewfinderViewFor } from "./thermal.js";
import { sounds, Ambient, setMuted, isMuted, chooseSound, SOUND_STORAGE_KEY } from "./audio.js";
import { selectRun, newSeed, UnknownReleaseError } from "./random.js";
import { chooseReduceFlash, REDUCE_FLASH_STORAGE_KEY } from "./flash.js";
import { Flame } from "./flame.js";
import { flameHome, flameSpot, glidePathClear, newPenalties, offerFor, offerSayDelay, failureContext, runContext, OFFER_SECONDS } from "./flameoffer.js";
import { AssistantClient, fetchStatus } from "./assistantclient.js";

const CASES_PER_RUN = 5;
const APPROACH_M = 2.2; // the route passes this far in front of each station
const FADE_S = 0.7; // fade to black at the end of the electrocution sequence, and back in after the respawn
const SWITCHING_TARGETS = new Set(["handle", "switch_panel", "isolator", "earth_switch"]); // an arc as they operate
const REACH_M = 2.5; // E acts on equipment aimed at within this horizontal distance of the player's body
const smooth = (f) => (f <= 0 ? 0 : f >= 1 ? 1 : f * f * (3 - 2 * f));

function boxOf(object) {
  const b = new THREE.Box3().setFromObject(object);
  return { min: { x: b.min.x, y: b.min.y, z: b.min.z }, max: { x: b.max.x, y: b.max.y, z: b.max.z } };
}

function reload(seed) {
  const url = new URL(window.location.href);
  if (seed === undefined) url.searchParams.delete("seed");
  else url.searchParams.set("seed", seed);
  window.location.href = url.toString();
}

async function main() {
  const response = await fetch("data/cases.json");
  if (!response.ok) throw new Error(`could not load data/cases.json (${response.status}); run: uv run python main.py`);
  const pool = await response.json();
  const params = new URLSearchParams(window.location.search);
  const param = Number.parseInt(params.get("seed") ?? "", 10);
  const seed = Number.isFinite(param) && param >= 0 ? param : newSeed();
  // ?release=v2.0 plays a release subset of the pool (same run as `hv-game cases --seed N --release v2.0` and Unity).
  // An unknown release is an error, never a fallback: the start screen names the known ones and Start stays off.
  const release = params.get("release") || null; // an empty ?release= means no release (the pure functions throw on "")
  let run;
  try {
    run = selectRun(pool, seed, release, CASES_PER_RUN);
  } catch (error) {
    if (!(error instanceof UnknownReleaseError)) throw error;
    console.error(error.message);
    showReleaseError(error);
    return;
  }
  const { cases, emergency } = run;
  const layout = pool.layout;

  const renderer = createRenderer(document.getElementById("app"));
  const scene = createScene();
  const camera = new THREE.PerspectiveCamera(70, window.innerWidth / window.innerHeight, 0.05, 80);
  const controls = new FirstPersonControls(camera, renderer.domElement, layout.area_m / 2 - 0.3);
  scene.add(controls.rig);
  const player = new Player(controls.rig, scene);
  player.attachViewModel(camera); // the tool in hand in first person
  controls.onViewChange((view) => player.setFirstPerson(view === "first"));
  let storedView = null;
  try {
    storedView = window.localStorage.getItem(VIEW_STORAGE_KEY);
  } catch {
    // Storage can be blocked (private mode, file://): the default view is used.
  }
  controls.setView(chooseView(new URLSearchParams(window.location.search).get("view"), storedView));
  const remember = (key, value) => {
    try {
      window.localStorage.setItem(key, value);
    } catch {
      // Not remembered without storage; the choice still applies to this run.
    }
  };
  const setView = (view) => remember(VIEW_STORAGE_KEY, controls.setView(view));
  const lightning = new Lightning(scene);
  try {
    setMuted(!chooseSound(window.localStorage.getItem(SOUND_STORAGE_KEY)));
  } catch {
    // Storage blocked: sound stays on.
  }
  const setSound = (on) => {
    setMuted(!on);
    remember(SOUND_STORAGE_KEY, on ? "on" : "off");
  };

  const background = buildBackground(scene, layout);
  const stations = cases.map((kase, i) => buildStation(kase, layout.slots[i]));
  for (const s of stations) scene.add(s.group);
  const approaches = stations.map((s, i) => ({ x: layout.slots[i].x + s.front.x * APPROACH_M, z: layout.slots[i].z + s.front.z * APPROACH_M }));
  buildRoute(scene, [layout.start, ...approaches, layout.start]);

  // Emergency kiosk (always visible, off the route; the game decides when its emergency starts).
  const kioskSlot = layout.emergency_slot;
  const kiosk = emergency ? buildStation(emergency, kioskSlot) : null;
  if (kiosk) scene.add(kiosk.group);
  const kioskApproach = kiosk && { x: kioskSlot.x + kiosk.front.x * APPROACH_M, z: kioskSlot.z + kiosk.front.z * APPROACH_M };

  const toGameStation = (s, approach) => ({
    live: s.live.map((p) => ({ label: p.label, voltage: p.voltage, box: boxOf(p.mesh), deenergisable: p.deenergisable, victim: p.victim, target: p.target, coveredBy: p.coveredBy })),
    targets: gameTargets(s),
    approach,
    stands: Object.fromEntries(Object.entries(s.climb ?? {}).map(([name, c]) => {
      const v = c.stand.getWorldPosition(new THREE.Vector3());
      return [name, { x: v.x, z: v.z }];
    })),
    fire: gameFire(s),
  });

  const game = new Game({
    pool,
    cases,
    seed,
    start: layout.start,
    background: background.live.map((p) => ({ label: p.label, voltage: p.voltage, box: boxOf(p.mesh) })),
    stations: stations.map((s, i) => toGameStation(s, approaches[i])),
    emergency,
    emergencyStation: kiosk && toGameStation(kiosk, kioskApproach),
  });

  // Visual stations in the same order as the game's route, so effect indices match game.cases.
  const routeStations = [...stations];
  if (kiosk) routeStations.splice(game.emergencyIndex, 0, kiosk);
  // Positional ambient noise: transformer hum, and a buzz with corona crackle near every group of 24 kV parts.
  const union = (boxes) => boxes.reduce((u, b) => ({
    min: { x: Math.min(u.min.x, b.min.x), y: Math.min(u.min.y, b.min.y), z: Math.min(u.min.z, b.min.z) },
    max: { x: Math.max(u.max.x, b.max.x), y: Math.max(u.max.y, b.max.y), z: Math.max(u.max.z, b.max.z) },
  }));
  const ambient = new Ambient();
  const hv = pool.voltages.hv24;
  ambient.add({ box: boxOf(background.tank), level: hv, kind: "transformer" });
  ambient.add({ box: union(game.background.map((p) => p.box)), level: hv, kind: "buzz" });
  game.stations.forEach((station, i) => {
    const parts = station.live.filter((p) => p.voltage === "hv24");
    if (!parts.length) return;
    ambient.add({
      box: union(parts.map((p) => p.box)),
      level: hv,
      kind: "buzz",
      isLive: () => parts.some((p) => !(p.deenergisable && game.deenergised.has(i))),
    });
  });
  // Hum of a station that declares one, until it is isolated: `hum` is the mesh it comes from and `humKind` the sound
  // (default the mains hum: C10's 460 V panel with the casualty; "buzz": C12's loose joint buzzing and crackling).
  routeStations.forEach((s, i) => {
    if (!s.hum) return;
    ambient.add({ box: boxOf(s.hum), level: pool.voltages[game.cases[i].voltage], kind: s.humKind ?? "transformer", isLive: () => !game.deenergised.has(i) });
  });

  // C12: the live viewfinder (thermal.js) while the thermographic camera is in hand. It shows the central part of the
  // view (crosshair = spot meter) with a heat blob at each measured joint of a station that has `thermal` readings.
  const thermalStations = routeStations.filter((s) => s.thermal);
  const spotPos = new THREE.Vector3();
  const eyePos = new THREE.Vector3();
  const viewfinderView = () => {
    if (game.held !== "thermal_camera") return null;
    camera.getWorldPosition(eyePos);
    const cropY = (VIEWFINDER_CROP * camera.aspect) / VIEWFINDER_ASPECT;
    const spots = [];
    let source = null;
    for (const s of thermalStations) {
      for (const spot of s.thermal.spots) {
        spot.object.getWorldPosition(spotPos);
        const distance = spotPos.distanceTo(eyePos);
        spotPos.project(camera);
        if (spotPos.z > 1) continue; // behind the camera
        const u = (spotPos.x / VIEWFINDER_CROP + 1) / 2;
        const v = (1 - spotPos.y / cropY) / 2;
        if (u < -0.1 || u > 1.1 || v < -0.1 || v > 1.1) continue;
        spots.push({ label: spot.label, c: spot.c, u, v, r: viewfinderSpotRadius(distance) });
        source = s;
      }
    }
    const ambientC = source?.thermal.ambientC ?? thermalStations[0]?.thermal.ambientC ?? 20;
    return viewfinderViewFor(spots, ambientC, Boolean(source?.thermal.saved));
  };

  const updateObstacles = () => {
    controls.obstacles = [...background.obstacles, ...routeStations.flatMap((s) => s.obstacles)].map((m) => new THREE.Box3().setFromObject(m));
  };
  updateObstacles();

  // Emergency effects: siren, blinking alarm lamp, and the emergency's `effect` (smoke at the kiosk panel or the
  // background transformer overheating); outage = blackout.
  let sirenTimer = null;
  const lampOn = new THREE.MeshBasicMaterial({ color: 0xff1744 });
  const EFFECTS = {
    smoke: (on) => { if (kiosk) kiosk.smoke.visible = on; },
    overheat: (on) => {
      transformerAlarm = on;
      background.transformerMaterial.emissive.setHex(on ? 0x661100 : 0x000000);
      ambient.setStrain(on);
    },
  };
  const stopEmergencyEffects = () => {
    clearInterval(sirenTimer);
    sirenTimer = null;
    if (kiosk) kiosk.lamp.material = MAT.cabinetDark;
    for (const effect of Object.values(EFFECTS)) effect(false);
  };
  const blackout = () => {
    for (const light of scene.children.filter((c) => c.isLight)) light.intensity *= 0.25;
    scene.background.setHex(0x2a3340);
    scene.fog.color.setHex(0x2a3340);
  };

  // ---- interactables: what E can act on (step targets, live parts, equipment), found by a ray from the camera (third person: also from the pivot) ----
  const interactables = []; // {object, station, target, label, info (string or function)}
  const proxyMaterial = new THREE.MeshBasicMaterial({ transparent: true, opacity: 0, depthWrite: false });
  const humanize = (name) => name.replace(/_/g, " ");
  // Readable equipment names for station housings in the inspect prompt ("E: inspect the 24 kV feeder bay").
  const EQUIPMENT = {
    cabinet_24kv: "switchgear cabinet", disconnector: "disconnector", ct_vt: "instrument transformer bay",
    switchgear_ppe: "switchgear panel", lv_panel_460: "distribution panel", ir_panel: "distribution panel",
    switchgear_bay: "feeder bay", tester_bay: "distribution panel", operating_area: "auxiliary transformer bay",
    victim: "distribution panel", fire_cabinet: "auxiliary cabinet", ir_disconnector: "disconnector", control_room: "control kiosk",
  };
  const equipmentName = (kase, level) =>
    kase.station === "control_room" ? "control kiosk" : `${level.label} ${EQUIPMENT[kase.station] ?? humanize(kase.station)}`;
  const register = (object, hit) => {
    if (interactables.some((i) => i.source === object)) return;
    let mesh = object;
    if (!object.isMesh) { // an empty target point: give the ray something to hit
      mesh = new THREE.Mesh(new THREE.SphereGeometry(0.18, 8, 6), proxyMaterial);
      object.add(mesh);
    }
    interactables.push({ object: mesh, source: object, ...hit });
  };
  const liveInfo = (level) => `live at ${level.label}. Vicinity zone ${level.dv_m} m (only with the PPE), live working zone ${level.dl_m > 0 ? `${level.dl_m} m` : "on contact"}: never enter it.`;
  routeStations.forEach((s, i) => {
    const kase = game.cases[i];
    const level = pool.voltages[kase.voltage];
    for (const [name, object] of Object.entries(s.targets)) {
      const step = kase.steps.find((st) => st.target === name);
      register(object, { station: i, target: name, label: humanize(name), info: `part of the station "${kase.title}".${step ? ` Step: ${step.text}.` : ""}` });
    }
    s.live.forEach((p, k) => register(p.mesh, { station: i, target: p.target ?? null, live: k, label: partName(p, pool.voltages[p.voltage ?? kase.voltage]), info: liveInfo(pool.voltages[p.voltage ?? kase.voltage]) }));
    for (const mesh of s.obstacles) register(mesh, { station: i, target: null, label: equipmentName(kase, level), info: kase.briefing });
  });
  let transformerAlarm = false;
  register(background.tank, {
    station: null, target: null, label: "24 kV transformer T1",
    info: () => transformerAlarm
      ? "ALARM: top-oil temperature at the alarm level. Check it from the control kiosk, never at the transformer."
      : `oil-immersed, energised. The bushings on the cover are ${liveInfo(pool.voltages.hv24)}`,
  });
  // Kiosk SCADA screen (scada.js): E on it opens the full-screen view (ui.js).
  const scadaScreen = kiosk?.screen.mesh ?? null;
  if (scadaScreen) register(scadaScreen, { station: null, target: null, label: "SCADA screen", info: "live single-line diagram and alarm list of the section." });
  background.live.forEach((p, k) => register(p.mesh, { station: null, target: null, live: k, label: partName(p, pool.voltages[p.voltage]), info: liveInfo(pool.voltages[p.voltage]) }));
  for (const mesh of background.fence) register(mesh, { station: null, target: null, label: "perimeter fence", info: "2.0 m chain-link fence; its gate is kept locked when nobody passes. Everything inside is a closed electrical operating area, for skilled or instructed persons only." });
  for (const mesh of background.obstacles) register(mesh, { station: null, target: null, label: "5 m portal mast", info: "galvanised steel portal carrying the 24 kV conductors at 4.4 m." });
  const raycaster = new THREE.Raycaster();
  const highlight = new THREE.BoxHelper(undefined, 0x00e5ff);
  highlight.visible = false;
  scene.add(highlight);
  let aimed = null; // the interactable aimed at and in reach
  // `live`: index of a live part in its station's (or the background's) list, so E on it can be a touch (game.js).
  const resolveHit = (i) => i && { station: i.station, target: i.target, ...(i.live !== undefined && { live: i.live }), label: i.label, info: typeof i.info === "function" ? i.info() : i.info };
  const aimOrigin = new THREE.Vector3();
  const aimDir = new THREE.Vector3();
  const screenCentre = new THREE.Vector2(0, 0);
  const objects = interactables.map((i) => i.object);
  const isStepTarget = (item) => Boolean(item?.target) && game.step?.target === item.target && item.station === game.caseIndex;
  /** First interactable hit by the raycaster beyond `skip` metres, if within reach of the body (else null). */
  const firstInReach = (skip) => {
    const step = game.step;
    for (const hit of raycaster.intersectObjects(objects, false)) {
      if (hit.distance < skip) continue;
      const item = interactables.find((i) => i.object === hit.object);
      const reach = isStepTarget(item) ? Math.max(REACH_M, step.max_m + 0.3) : REACH_M;
      if (Math.hypot(hit.point.x - controls.position.x, hit.point.z - controls.position.z) <= reach) return item;
      return null; // the nearest object blocks the ones behind it
    }
    return null;
  };
  /**
   * The interactable under the crosshair, in front of the player and within reach of the body (not the camera).
   * Third person also casts from the player's pivot along the view direction: the camera sits 0.57 m beside and
   * above the pivot, so a target closer than that cannot be put under the crosshair. The current step's target
   * wins, then the crosshair's hit, then the pivot's.
   */
  const findAimed = () => {
    controls.rig.updateMatrixWorld(true); // the camera moved this frame, before the renderer updates matrices
    raycaster.setFromCamera(screenCentre, camera);
    if (controls.view === "first") return firstInReach(0);
    controls.pivot.getWorldPosition(aimOrigin);
    const behind = camera.getWorldPosition(aimDir).distanceTo(aimOrigin) - 0.3; // skip hits between camera and player
    const fromCamera = firstInReach(behind);
    if (isStepTarget(fromCamera)) return fromCamera;
    camera.getWorldDirection(aimDir);
    raycaster.set(aimOrigin, aimDir);
    const fromPivot = firstInReach(0);
    return isStepTarget(fromPivot) ? fromPivot : fromCamera ?? fromPivot;
  };

  const hud = new Hud(camera);
  const ui = new Ui();
  ui.onShow = () => controls.stop(); // no walking behind a dialog, whatever opened it; resume() starts again (T-388)

  // ---- version 1.1 safety assistant (T-316): the blue flame and its panel, only when the server has /api/assistant.
  // On GitHub Pages and the plain static server the status request fails: no flame, no buttons, v1 unchanged.
  const assistant = { status: null, client: null, flame: null, offer: null, pending: null, seen: [] };
  const openAssistant = (phase, offer = null) => {
    const back = ui.open; // "summary" or "report"; null during play
    ui.assistant({
      phase, offer, client: assistant.client, status: assistant.status, failure: offer?.failure ?? null,
      context: () => runContext(game, phase),
      onClose: () => (back === "summary" || back === "report" ? ui.show(back) : resume()),
    });
  };
  /** Glide there, or jump with a fade when the straight path would cross a zone or an obstacle. */
  const moveFlame = (to) => {
    const clear = glidePathClear(assistant.flame.position, to, [...game.liveParts()], pool, controls.obstacles);
    assistant.flame.moveTo(to.x, to.z, { jump: !clear });
  };
  const clearOffer = () => {
    assistant.offer = null;
    assistant.flame.setOffer(false);
    moveFlame(assistant.flame.home);
  };
  /** After a failure the flame floats beside the player (outside every zone) and offers "Want to know why?". */
  const showOffer = (offer, t) => {
    assistant.offer = { ...offer, until: t + OFFER_SECONDS, sayAt: t + offerSayDelay(offer.kind), caseIndex: game.caseIndex };
    const spot = flameSpot(controls.position.x, controls.position.z, controls.rig.rotation.y, [...game.liveParts()], pool, layout);
    if (spot) moveFlame(spot);
    assistant.flame.setOffer(true);
  };
  /** Per frame while the run goes on: new failures become offers (an electrocution's after the respawn). */
  const updateAssistant = (dt, t, running) => {
    if (!assistant.flame) return;
    assistant.flame.update(dt, t, { reduceFlash: hud.reduceFlash });
    if (!running) return;
    const { events, seen } = newPenalties(game.results, assistant.seen);
    assistant.seen = seen;
    const last = events.filter((e) => offerFor(e.event)).at(-1);
    if (last) {
      const offer = { ...offerFor(last.event), failure: failureContext(game, last.caseIndex, last.event) };
      if (last.event.kind === "live_zone" || last.event.kind === "burned") assistant.pending = offer;
      else showOffer(offer, t);
    }
    if (assistant.pending && !game.dying && !game.finished) {
      showOffer(assistant.pending, t);
      assistant.pending = null;
    }
    const o = assistant.offer;
    if (o && o.sayAt !== null && t >= o.sayAt) {
      hud.say(`Blue flame: ${o.line} ${o.question} Look at the flame and press E.`, "info", 6); // after the game's own message
      o.sayAt = null;
    }
    if (o && (t > o.until || game.caseIndex !== o.caseIndex)) clearOffer();
  };
  const sessionStore = (() => {
    try {
      return window.sessionStorage;
    } catch {
      return null; // storage blocked: the access code is asked for each page
    }
  })();
  fetchStatus().then((status) => {
    if (!status.enabled) return;
    assistant.status = status;
    assistant.client = new AssistantClient({ fetchFn: window.fetch.bind(window), storage: sessionStore });
    assistant.flame = new Flame(scene, flameHome(layout));
    assistant.seen = game.results.map((r) => r.events.length);
    register(assistant.flame.hitMesh, { station: null, target: null, label: "blue flame (safety assistant)", info: "ask me about electrical safety." });
    objects.push(assistant.flame.hitMesh);
    ui.assistantAvailable((phase) => openAssistant(phase));
  });
  const onFlame = () => Boolean(assistant.flame) && aimed?.source === assistant.flame.hitMesh;
  ui.bindView(() => controls.view, setView);
  ui.bindSound(() => !isMuted(), setSound);
  // Reduce flashing (start/pause screens): the electrocution flash becomes one steady red fade. With nothing stored
  // (or storage blocked) the system's "reduce motion" setting decides; otherwise off.
  const prefersReducedMotion = Boolean(window.matchMedia?.("(prefers-reduced-motion: reduce)").matches);
  let storedFlash = null;
  try {
    storedFlash = window.localStorage.getItem(REDUCE_FLASH_STORAGE_KEY);
  } catch {
    // Storage blocked: prefers-reduced-motion decides.
  }
  hud.reduceFlash = chooseReduceFlash(storedFlash, prefersReducedMotion);
  ui.bindReduceFlash(() => hud.reduceFlash, (on) => {
    hud.reduceFlash = on;
    remember(REDUCE_FLASH_STORAGE_KEY, on ? "on" : "off");
  });
  player.setEquipment(new Set(), null);
  // 2D task panel (left) on flat screen; T swaps it with the in-scene legend (kept for VR). Remembered if possible.
  let panelOn = true;
  try {
    panelOn = choosePanel(window.localStorage.getItem(TASK_PANEL_STORAGE_KEY));
  } catch {
    // Storage blocked: the panel is shown.
  }
  // Guide me (start/pause screens, off by default): numbered markers above the stations; display only.
  let guideOn = false;
  try {
    guideOn = chooseGuide(window.localStorage.getItem(GUIDE_STORAGE_KEY));
  } catch {
    // Storage blocked: the guide stays off.
  }
  const guideMarkers = new GuideMarkers(scene, routeStations);
  const refreshPanel = () => {
    if (started && panelOn) ui.taskPanel(taskPanelModel(game, controls.position, { guide: guideOn }));
  };
  // SCADA screen in the kiosk and its full-screen view: redrawn from scadaModel(game) when it changes.
  let scadaLast = "";
  const refreshScada = (tick = false) => {
    if (!kiosk) return;
    const model = scadaModel(game);
    const blink = tick && model.blinking; // the blink clock only matters while something flashes
    const key = `${JSON.stringify(model)}${blink}${ui.open}`;
    if (key === scadaLast) return;
    scadaLast = key;
    kiosk.screen.update(model, blink);
    ui.scadaRefresh(model, blink);
  };
  refreshScada();
  ui.bindGuide(() => guideOn, (on) => {
    guideOn = on;
    remember(GUIDE_STORAGE_KEY, on ? "on" : "off");
    refreshPanel();
  });
  const setPanel = (on) => {
    panelOn = on;
    hud.showLegend(!on);
    ui.showTaskPanel(on && started && !game.finished);
    remember(TASK_PANEL_STORAGE_KEY, on ? "on" : "off");
    refreshPanel();
  };
  hud.showLegend(!panelOn);
  for (const name of ["say", "effect", "caseDone", "emergency", "outage", "electrocuted", "burned", "respawn", "lives", "held"]) game.on(name, () => refreshPanel());
  const voltageLabel = (kase) => pool.voltages[kase.voltage].label;

  // Marker above the current target and a beacon at the next station.
  const marker = new THREE.Mesh(new THREE.ConeGeometry(0.12, 0.3, 12), MAT.marker);
  marker.rotation.x = Math.PI;
  scene.add(marker);
  const beacon = new THREE.Mesh(new THREE.CylinderGeometry(0.35, 0.35, 0.05, 24), MAT.marker);
  scene.add(beacon);

  controls.teleport(layout.start.x, layout.start.z);
  controls.lookAt(approaches[0].x, approaches[0].z);

  game
    .on("say", (text, kind, seconds) => hud.say(text, kind, seconds))
    .on("alarm", () => hud.alarm())
    .on("sound", (name) => {
      sounds[name]?.();
      if (name === "success" && !player.action) player.play("success");
    })
    .on("electrocuted", (info) => {
      // Electrocution sequence (DEATH_SECONDS): arc from the live part to the body, flash, frozen input, collapse.
      const chest = controls.position.clone().add(new THREE.Vector3(0, 1.25, 0));
      lightning.strike(info.point, chest, 0.6, { reduced: hud.reduceFlash });
      hud.electrocuted();
      player.play("electrocute", { point: info.point });
      controls.frozen = true;
      death = { t: 0, gameOver: info.gameOver };
    })
    .on("burned", (info) => {
      // Clothes on fire: the same sequence with an orange glow instead of the arc; no strobe (hud.burned).
      hud.burned();
      player.play("electrocute", { point: info.point, burn: true, reduced: hud.reduceFlash });
      controls.frozen = true;
      death = { t: 0, gameOver: info.gameOver };
    })
    .on("respawn", (x, z) => {
      controls.teleport(x, z);
      // The approach point may since be covered by an effect (barrier, casualty): step out to a free, safe spot.
      controls.pushOut((px, pz) => !game.verdictAt(px, pz).startsWith("violation"));
      const goal = game.station && (game.atStation(x, z) ? Object.values(game.station.targets)[0] : game.station.approach);
      if (goal) controls.lookAt(goal.x, goal.z);
      controls.pitch = 0;
      player.reset();
      Object.assign(controls.effect, { shake: 0, roll: 0, drop: 0, pullOut: 0, pitch: 0 });
      controls.unfreeze(); // a key held through it must not walk back into the danger
      death = null;
      fadeIn = FADE_S;
    })
    .on("climb", ({ elevation, x, z, station, target }) => {
      // Climb steps (C02, C09): the ladder leans against the structure; up = feet on the ladder, movement locked.
      routeStations[station]?.climb?.[target]?.raise();
      controls.climbTo(x, z, elevation);
      if (elevation === 0) controls.pushOut((px, pz) => !game.verdictAt(px, pz).startsWith("violation"));
      sounds.click();
    })
    .on("vicinity", () => player.play("recoil"))
    .on("heat", () => player.play("recoil"))
    .on("held", (id) => {
      // Tool in hand (1-9, mouse wheel, Q = next tool, or the first tool taken): shown in the hand, the view model and the HUD.
      player.setEquipment(game.equipped, id);
      if (id) {
        const slot = game.toolSlots.indexOf(id) + 1;
        hud.say(`In hand (${slot}): ${game.items[id].label}. X uses it, Q: next tool.`, "info", 2);
      }
      sounds.click();
    })
    .on("effect", (index, targetName) => {
      const step = game.cases[index]?.steps.find((s) => s.target === targetName);
      const point = game.stations[index]?.targets[targetName];
      const tools = [step?.tool, ...(step?.requires ?? [])];
      player.play(tools.includes("co2_extinguisher") ? "spray" : "interact", { point });
      if (SWITCHING_TARGETS.has(targetName)) sounds.switching();
      routeStations[index].effects[targetName]?.();
      // Effects can move a later step's target (C10: the casualty collapses): re-read the points, so the step marker
      // and the distances follow the object.
      if (game.stations[index]) Object.assign(game.stations[index].targets, gameTargets(routeStations[index]));
      updateObstacles(); // effects can move objects (barrier placed, casualty moved)
      // If the moved object now covers the player, step aside to the nearest free spot outside any violation
      // (not on a ladder: the stand may be over a plinth's footprint).
      if (!controls.climbing) controls.pushOut((x, z) => !game.verdictAt(x, z).startsWith("violation"));
    })
    .on("emergency", (kase, seconds) => {
      hud.say(`${kase.alarm} Go to the control kiosk: ${Math.round(seconds)} s.`, "danger", 7);
      sounds.siren();
      sirenTimer = setInterval(() => sounds.siren(), 2500);
      if (kase.effect) EFFECTS[kase.effect]?.(true);
    })
    .on("outage", () => {
      stopEmergencyEffects();
      blackout();
      ambient.stop();
      sounds.outage();
      player.play("lookAround");
    })
    .on("question", (step) => {
      ui.question(step, (i) => game.answer(i), () => {
        game.closeQuestion();
        resume();
      });
    })
    .on("caseDone", (kase, result) => {
      if (kase.emergency) stopEmergencyEffects();
      if (result.completed) player.play("thumbsUp");
      setTimeout(() => {
        ui.caseSummary(kase, result, game.caseIndex === game.cases.length - 1, () => {
          game.nextCase();
          if (!game.finished) resume();
        });
      }, 900);
    })
    .on("finished", (report) => {
      stopEmergencyEffects();
      ui.showTaskPanel(false);
      // After the final electrocution, let the sequence play and fade out; after a time-out, show the message first.
      setTimeout(() => {
        hud.setVisible(false);
        ui.report({ ...report, release }, () => reload(seed), () => reload()); // replay keeps ?release=
      }, report.gameOver ? DEATH_SECONDS * 1000 + 300 : report.timeUp ? 2500 : 0);
    });

  let started = false;
  let death = null; // {t, gameOver} while the electrocution sequence runs
  let fadeIn = 0;
  // The run was resumed with Esc (true, "hinted" once the player was told to click): browsers do not accept Esc as a
  // gesture for the pointer lock, so the lock is refused and the run goes on with the keyboard until a click.
  let keyResume = false;
  const resume = () => {
    ui.hide();
    controls.enabled = true;
    controls.lock();
  };
  // Pause screen (T-241): help, the current task and goal from taskPanelModel, and restart / new route. Both reuse
  // reload(), as the report's buttons do: the same seed (and ?release=), or a new seed keeping ?release=.
  const pause = () => {
    keyResume = false;
    ui.pause({
      summary: pauseSummary(taskPanelModel(game, controls.position, { guide: guideOn })),
      run: runLabel(seed, release),
      onResume: resume,
      onRestart: () => reload(seed),
      onNew: () => reload(),
    });
  };

  // If the browser refuses the lock (e.g. Resume clicked right after Esc), show the pause overlay again so the
  // player can retry, and let a click on the scene lock it too. After Esc on the pause screen (no gesture, so the
  // lock is refused) the run goes on with the keyboard and a click on the view captures the mouse.
  const lockFailed = () => {
    if (document.pointerLockElement === controls.dom) return; // another request already holds the lock
    if (keyResume && started && !ui.open && !game.finished) {
      if (keyResume === "hinted") return; // the promise and pointerlockerror may both report it: one hint
      keyResume = "hinted";
      hud.say("Resumed. Click the view to look around with the mouse (the browser needs a click).", "info", 4);
      return;
    }
    controls.enabled = false;
    if (started && !ui.open && !game.finished) pause();
  };
  controls.onLockError = lockFailed;
  controls.onToolWheel = (step) => {
    if (started && !ui.open && !game.finished && !game.dying) game.cycleTool(step);
  };
  document.addEventListener("pointerlockerror", lockFailed);
  renderer.domElement.addEventListener("click", () => {
    if (started && !ui.open && !game.finished && !document.pointerLockElement) {
      keyResume = false; // a click is a gesture: a refused lock now pauses as usual
      resume();
    }
  });

  document.addEventListener("pointerlockchange", () => {
    if (document.pointerLockElement) {
      keyResume = false;
      // A lock that lands while an overlay is open (or before Start, or after the report) would hide and capture
      // the cursor behind it, so the overlay could not be clicked: release it at once.
      if (!started || ui.open || game.finished) document.exitPointerLock();
      return;
    }
    controls.enabled = false;
    if (started && !ui.open && !game.finished) pause();
  });

  document.addEventListener("keydown", (e) => {
    if (ui.open === "assistant") {
      if (e.code === "Escape" && !e.repeat) ui.assistantClose?.(); // typing in the panel never reaches the game keys
      return;
    }
    if (e.repeat) return; // a held key acts once: not again when a dialog closes under it
    if (ui.open === "question" && ui.questionKey) {
      ui.questionKey(e.key);
      return;
    }
    if (!started || game.finished) return;
    if (e.code === "Escape" && !e.repeat) {
      if (ui.open === "pause") {
        keyResume = true;
        ui.pauseEscape(); // closes the confirmation, else resumes
        if (ui.open) keyResume = false; // still paused (confirmation closed, or the Esc that opened the screen)
        return;
      }
      // Esc while the run goes on without the lock (after Esc resumed it): pause again. With the lock held the
      // browser releases it and pointerlockchange opens the pause screen.
      if (!ui.open && !document.pointerLockElement) {
        pause();
        return;
      }
    }
    if (e.code === "KeyM") {
      setSound(isMuted());
      ui.syncView();
      hud.say(isMuted() ? "Sound off (M)." : "Sound on (M).", "info", 2);
      return;
    }
    if (e.code === "KeyT") {
      setPanel(!panelOn);
      hud.say(panelOn ? "Task panel on (T)." : "Task panel off: the legend is in the scene (T).", "info", 2);
      return;
    }
    if (e.code === "KeyV" && !ui.open) {
      setView(nextView(controls.view, controls.allowThirdPerson));
      return;
    }
    if (game.dying) return; // no input during the electrocution sequence
    if (e.code === "KeyI") {
      if (ui.open === "inventory") resume();
      else if (!ui.open) {
        ui.inventory(pool.items, game.equipped, (id) => {
          game.toggleItem(id);
          player.setEquipment(game.equipped, game.held);
          sounds.click();
        }, resume);
      }
    } else if (e.code === "KeyC" && !ui.open) {
      game.climbDown(controls.position.x, controls.position.z); // off the ladder (no-op on the ground)
    } else if (ui.open === "scada" && (e.code === "Escape" || e.code === "KeyE")) {
      resume(); // close the full-screen SCADA view
    } else if (e.code === "KeyE" && !ui.open && onFlame()) {
      e.preventDefault(); // no "e" in the focused question box (T-336)
      const offer = assistant.offer;
      clearOffer();
      openAssistant("play", offer); // the clocks pause while the panel is open
    } else if (e.code === "KeyE" && !ui.open && scadaScreen && aimed?.source === scadaScreen) {
      ui.scada(scadaModel(game), resume);
    } else if (e.code === "KeyE" && !ui.open) {
      game.interactWith(resolveHit(aimed), controls.position.x, controls.position.z);
    } else if (e.code === "KeyX" && !ui.open) {
      game.useHeldTool(resolveHit(aimed), controls.position.x, controls.position.z); // use the tool in hand
    } else if (slotForKey(e.code) && !ui.open) {
      game.selectSlot(slotForKey(e.code));
    } else if (e.code === NEXT_TOOL_KEY && !ui.open) {
      game.nextTool(); // Q: the next carried tool in slot order, wrapping ("held" updates hand, view model and HUD)
    }
  });

  window.addEventListener("resize", () => {
    camera.aspect = window.innerWidth / window.innerHeight;
    camera.updateProjectionMatrix();
    renderer.setSize(window.innerWidth, window.innerHeight);
    hud.layout();
  });

  ui.start(seed, cases, pool.voltages, Math.round(game.routeTimeTotal), release, () => {
    started = true;
    ui.showTaskPanel(panelOn);
    refreshPanel();
    ambient.start(); // after the Start click: browsers allow audio only after a user gesture
    hud.say("Follow the yellow line to station 1. Watch the distance meter (top right).", "info", 6);
    resume();
  });

  /** Camera during the electrocution sequence: shake, then pull out (third person) or drop and tilt to the ground
   * (first person), then fade to black (respawn or report). */
  const animateDeath = (dt) => {
    const before = death.t;
    death.t += ui.open && !death.gameOver ? 0 : dt;
    const t = death.t;
    if (before < 1.15 && t >= 1.15) sounds.thud(); // the body hits the ground
    const e = controls.effect;
    e.shake = t < 0.9 ? 0.02 + 0.07 * (1 - t / 0.9) : 0;
    const fall = smooth((t - 0.6) / 1.0);
    if (controls.view === "first") {
      Object.assign(e, { drop: 1.3 * fall, roll: 1.2 * fall, pitch: -0.3 * fall, pullOut: 0 });
    } else {
      Object.assign(e, { pullOut: 2.5 * smooth((t - 0.5) / 2.0), pitch: -0.55 * fall, drop: 0, roll: 0 });
    }
    hud.fade(smooth((t - (DEATH_SECONDS - FADE_S)) / FADE_S));
  };

  const clock = new THREE.Clock();
  let hudTimer = 0;
  let panelTimer = 0;
  renderer.setAnimationLoop(() => {
    const dt = Math.min(clock.getDelta(), 0.1);
    if (death) animateDeath(dt);
    else if (fadeIn > 0) hud.fade((fadeIn = Math.max(0, fadeIn - dt)) / FADE_S);
    controls.halted = game.paused; // from a station's last step to the next one: the summary opens 0.9 s later
    controls.update(dt);
    player.update(dt, controls.speed);
    lightning.update(dt);
    for (const s of routeStations) s.animate?.(dt, clock.elapsedTime, hud.reduceFlash); // station effects (C11 flames and smoke)
    ambient.update(controls.position.x, controls.position.z, controls.rig.rotation.y);
    const { x, z } = controls.position;
    // The electrocution sequence keeps running while the pointer is locked or released, but not behind an overlay.
    const running = started && !ui.open && (controls.enabled || game.dying);
    const { nearest } = game.update(running ? dt : 0, x, z, running && controls.bumped); // a bump can be contact
    if (started && controls.enabled) game.checkEquip();
    updateAssistant(dt, clock.elapsedTime, running && !game.finished);

    const kase = game.kase;
    const step = game.step;
    marker.visible = Boolean((step?.type === "interact" || step?.type === "use") && game.atStation(x, z));
    if (marker.visible) {
      const t = game.station.targets[step.target];
      marker.position.set(t.x, t.y + 0.45 + Math.sin(clock.elapsedTime * 4) * 0.06, t.z);
    }
    beacon.visible = Boolean(kase) && !game.atStation(x, z);
    if (beacon.visible) beacon.position.set(game.station.approach.x, 0.03, game.station.approach.z);
    guideMarkers.update(guideLabels(game), guideOn && started && !game.finished, clock.elapsedTime);
    if (sirenTimer && kiosk) kiosk.lamp.material = Math.floor(clock.elapsedTime * 3) % 2 ? lampOn : MAT.cabinetDark;

    panelTimer -= dt;
    if (panelTimer <= 0) {
      panelTimer = 0.25; // ~4 Hz: clocks and the hint
      refreshPanel();
      refreshScada(Math.floor(clock.elapsedTime * 2) % 2 === 0);
    }
    hudTimer -= dt;
    if (hudTimer <= 0 && started) {
      hudTimer = 0.1;
      aimed = !ui.open && !game.dying && !game.finished ? findAimed() : null;
      const hit = resolveHit(aimed);
      const use = game.useAction(hit, x, z);
      const action = use.kind === "use" || use.kind === "pushFree" ? use : game.actionFor(hit, x, z); // X with the right tool (or on a live casualty) comes first
      const onScreen = Boolean(scadaScreen) && aimed?.source === scadaScreen;
      const flamePrompt = onFlame() && (assistant.offer ? "E: ask the safety assistant why" : "E: ask the safety assistant");
      hud.setPrompt(flamePrompt || (onScreen ? "E: open the SCADA screen (full screen)" : action.prompt), Boolean(flamePrompt) || onScreen || action.kind === "step" || action.kind === "decide" || action.kind === "use" || action.kind === "pushFree");
      highlight.visible = Boolean(aimed);
      if (aimed) highlight.setFromObject(aimed.source.isMesh ? aimed.source : aimed.object);
      hud.drawLegend({
        progress: game.progress,
        kase,
        voltageLabel: kase ? voltageLabel(kase) : "",
        briefing: kase?.emergency ? `${kase.alarm} ${kase.briefing}` : kase?.briefing,
        steps: kase ? kase.steps.map((s, i) => ({ text: s.text, done: i < game.stepIndex, current: i === game.stepIndex })) : [],
        requires: step?.type === "interact" ? game.labels(step.requires) : step?.type === "use" ? game.labels([step.tool, ...step.requires]) : [],
        hint: game.hint(x, z),
        seed,
        release,
        score: game.score,
        lives: game.lives,
        maxLives: MAX_LIVES,
        guide: guideOn ? guideLabels(game) : null,
      });
      hud.drawViewfinder(started && !ui.open && !game.finished && !game.dying ? viewfinderView() : null);
      hud.drawStatus({
        nearest,
        items: [...game.equipped].map((id) => ({ id, unsafe: Boolean(game.items[id]?.unsafe) })),
        held: game.held && { id: game.held, label: game.items[game.held]?.label ?? game.held, slot: game.toolSlots.indexOf(game.held) + 1 },
        clock: game.clock,
        view: controls.view,
        sound: !isMuted(),
      });
    }
    hud.update(dt);
    renderer.render(scene, camera);
  });
}

main().catch((error) => {
  console.error(error);
  const el = document.getElementById("error");
  el.textContent = `Could not start the game: ${error.message}`;
  el.hidden = false;
});
