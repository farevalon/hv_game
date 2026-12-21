// Entry point: load the case pool, draw 5 cases for the seed, build the scene and run the game loop.
import * as THREE from "three";
import { createRenderer, createScene, buildBackground, buildRoute, MAT } from "./scene.js";
import { buildStation } from "./stations.js";
import { FirstPersonControls } from "./controls.js";
import { Game, MAX_LIVES } from "./game.js";
import { Hud } from "./hud.js";
import { Ui } from "./ui.js";
import { sounds } from "./audio.js";
import { selectIndices, selectEmergency, newSeed } from "./random.js";

const CASES_PER_RUN = 5;
const APPROACH_M = 2.2; // the route passes this far in front of each station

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
  const param = Number.parseInt(new URLSearchParams(window.location.search).get("seed") ?? "", 10);
  const seed = Number.isFinite(param) && param >= 0 ? param : newSeed();
  const cases = selectIndices(pool.cases.length, CASES_PER_RUN, seed).map((i) => pool.cases[i]);
  const emergency = pool.emergencies?.length ? pool.emergencies[selectEmergency(pool.emergencies.length, seed)] : null;
  const layout = pool.layout;

  const renderer = createRenderer(document.getElementById("app"));
  const scene = createScene();
  const camera = new THREE.PerspectiveCamera(70, window.innerWidth / window.innerHeight, 0.05, 80);
  const controls = new FirstPersonControls(camera, renderer.domElement, layout.area_m / 2 - 0.3);
  scene.add(controls.rig);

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
    live: s.live.map((p) => ({ label: p.label, voltage: p.voltage, box: boxOf(p.mesh), deenergisable: p.deenergisable, victim: p.victim })),
    targets: Object.fromEntries(Object.entries(s.targets).map(([name, obj]) => {
      const v = obj.getWorldPosition(new THREE.Vector3());
      return [name, { x: v.x, y: v.y, z: v.z }];
    })),
    approach,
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
    overheat: (on) => background.transformerMaterial.emissive.setHex(on ? 0x661100 : 0x000000),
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

  const hud = new Hud(camera);
  const ui = new Ui();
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
    .on("sound", (name) => sounds[name]?.())
    .on("teleport", (x, z) => {
      controls.teleport(x, z);
      // lastSafe may since be covered by an effect (barrier, casualty): step out to a free, safe spot.
      controls.pushOut((px, pz) => !game.verdictAt(px, pz).startsWith("violation"));
    })
    .on("effect", (index, targetName) => {
      routeStations[index].effects[targetName]?.();
      updateObstacles(); // effects can move objects (barrier placed, casualty moved)
      // If the moved object now covers the player, step aside to the nearest free spot outside any violation.
      controls.pushOut((x, z) => !game.verdictAt(x, z).startsWith("violation"));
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
    })
    .on("question", (step) => {
      ui.question(step, (i) => game.answer(i), () => {
        game.closeQuestion();
        resume();
      });
    })
    .on("caseDone", (kase, result) => {
      if (kase.emergency) stopEmergencyEffects();
      setTimeout(() => {
        ui.caseSummary(kase, result, game.caseIndex === game.cases.length - 1, () => {
          game.nextCase();
          if (!game.finished) resume();
        });
      }, 900);
    })
    .on("finished", (report) => {
      stopEmergencyEffects();
      // After a final accident or time-out, let the red flash and message show before the report.
      setTimeout(() => {
        hud.setVisible(false);
        ui.report(report, () => reload(seed), () => reload());
      }, report.gameOver || report.timeUp ? 2500 : 0);
    });

  let started = false;
  const resume = () => {
    ui.hide();
    controls.enabled = true;
    controls.lock();
  };

  document.addEventListener("pointerlockchange", () => {
    if (document.pointerLockElement) return;
    controls.enabled = false;
    if (started && !ui.open && !game.finished) ui.pause(resume);
  });

  document.addEventListener("keydown", (e) => {
    if (ui.open === "question" && ui.questionKey) {
      ui.questionKey(e.key);
      return;
    }
    if (!started || game.finished) return;
    if (e.code === "KeyI") {
      if (ui.open === "inventory") resume();
      else if (!ui.open) {
        controls.enabled = false;
        ui.inventory(pool.items, game.equipped, (id) => { game.toggleItem(id); sounds.click(); }, resume);
      }
    } else if (e.code === "KeyE" && !ui.open) {
      game.interact(controls.position.x, controls.position.z);
    }
  });

  window.addEventListener("resize", () => {
    camera.aspect = window.innerWidth / window.innerHeight;
    camera.updateProjectionMatrix();
    renderer.setSize(window.innerWidth, window.innerHeight);
    hud.layout();
  });

  ui.start(seed, cases, pool.voltages, Math.round(game.routeTimeTotal), () => {
    started = true;
    hud.say("Follow the yellow line to station 1. Watch the distance meter (top right).", "info", 6);
    resume();
  });

  const clock = new THREE.Clock();
  let hudTimer = 0;
  renderer.setAnimationLoop(() => {
    const dt = Math.min(clock.getDelta(), 0.1);
    controls.update(dt);
    const { x, z } = controls.position;
    const { nearest } = game.update(started && controls.enabled ? dt : 0, x, z);
    if (started && controls.enabled) game.checkEquip();

    const kase = game.kase;
    const step = game.step;
    marker.visible = Boolean(step?.type === "interact" && game.atStation(x, z));
    if (marker.visible) {
      const t = game.station.targets[step.target];
      marker.position.set(t.x, t.y + 0.45 + Math.sin(clock.elapsedTime * 4) * 0.06, t.z);
    }
    beacon.visible = Boolean(kase) && !game.atStation(x, z);
    if (beacon.visible) beacon.position.set(game.station.approach.x, 0.03, game.station.approach.z);
    if (sirenTimer && kiosk) kiosk.lamp.material = Math.floor(clock.elapsedTime * 3) % 2 ? lampOn : MAT.cabinetDark;

    hudTimer -= dt;
    if (hudTimer <= 0 && started) {
      hudTimer = 0.1;
      hud.drawLegend({
        progress: game.progress,
        kase,
        voltageLabel: kase ? voltageLabel(kase) : "",
        briefing: kase?.emergency ? `${kase.alarm} ${kase.briefing}` : kase?.briefing,
        steps: kase ? kase.steps.map((s, i) => ({ text: s.text, done: i < game.stepIndex, current: i === game.stepIndex })) : [],
        requires: step?.type === "interact" ? game.labels(step.requires) : [],
        hint: game.hint(x, z),
        seed,
        score: game.score,
        lives: game.lives,
        maxLives: MAX_LIVES,
      });
      hud.drawStatus({ nearest, equipped: game.labels([...game.equipped]), clock: game.clock });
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
