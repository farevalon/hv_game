// Sounds synthesised with WebAudio (no audio files): warnings, electrocution (crack, arc sizzle, thud), switching
// arcs, and positional ambient noise of the HV installation (transformer hum, buzz and corona crackle near 24 kV
// parts). The context is created on the first sound, which always follows a user gesture (the Start button).
// Pure helpers (humLevel, chooseSound) have no WebAudio and are tested in Node.
import { distanceToBox, classify } from "./zones.js";

export const SOUND_STORAGE_KEY = "hv-game-sound";

/** Sound on unless the stored choice is "off" (pure). */
export function chooseSound(stored) {
  return stored !== "off";
}

/**
 * Gain (0..1) of an ambient source heard at `distance` m (from the body surface, as in zones.js): linear rolloff
 * to 0 at `range`, plus a boost inside the vicinity zone and more inside the live working zone, so the noise
 * itself warns the player (pure).
 */
export function humLevel(distance, zone, range = 8) {
  const base = Math.max(0, 1 - distance / range) ** 2;
  const boost = zone === "live" ? 1.8 : zone === "vicinity" ? 1.4 : 1;
  return Math.min(1, base * boost);
}

let ctx = null;
let master = null;
let muted = false;

function context() {
  if (!ctx) {
    ctx = new (window.AudioContext || window.webkitAudioContext)();
    master = ctx.createGain();
    master.gain.value = muted ? 0 : 1;
    master.connect(ctx.destination);
  }
  if (ctx.state === "suspended") ctx.resume();
  return ctx;
}

/** Mute or unmute everything (the M key and the Sound checkbox). */
export function setMuted(on) {
  muted = on;
  if (master) master.gain.setTargetAtTime(on ? 0 : 1, ctx.currentTime, 0.05);
}

export function isMuted() {
  return muted;
}

/** Run `fn(c)` with the audio context; audio is optional (blocked autoplay, no device): the HUD shows everything. */
function play(fn) {
  try {
    return fn(context());
  } catch {
    return null;
  }
}

function noiseBuffer(c, seconds, shape = () => 1) {
  const length = Math.max(1, Math.floor(c.sampleRate * seconds));
  const buffer = c.createBuffer(1, length, c.sampleRate);
  const data = buffer.getChannelData(0);
  for (let i = 0; i < length; i++) data[i] = (Math.random() * 2 - 1) * shape(i / length);
  return buffer;
}

export function beep(freq = 880, duration = 0.12, volume = 0.15, type = "square") {
  play((c) => {
    const osc = c.createOscillator();
    const gain = c.createGain();
    osc.type = type;
    osc.frequency.value = freq;
    gain.gain.setValueAtTime(volume, c.currentTime);
    gain.gain.exponentialRampToValueAtTime(0.0001, c.currentTime + duration);
    osc.connect(gain).connect(master);
    osc.start();
    osc.stop(c.currentTime + duration);
  });
}

/** Loud crack: a sharp transient and a short decaying noise burst. */
export function crack(volume = 0.9, duration = 0.5) {
  play((c) => {
    const source = c.createBufferSource();
    source.buffer = noiseBuffer(c, duration, (t) => (t < 0.01 ? 1 : (Math.random() < 0.03 ? 1 : 0.4) * Math.exp(-6 * t)));
    const gain = c.createGain();
    gain.gain.value = volume;
    source.connect(gain).connect(master);
    source.start();
  });
}

/** Sustained arc sizzle for `seconds`: band-passed crackling noise over a 50 Hz-modulated 100 Hz sawtooth buzz. */
export function arcSizzle(seconds = 0.6, volume = 0.5) {
  play((c) => {
    const t0 = c.currentTime;
    const noise = c.createBufferSource();
    noise.buffer = noiseBuffer(c, seconds, () => (Math.random() < 0.05 ? 1 : 0.35));
    const band = c.createBiquadFilter();
    band.type = "bandpass";
    band.frequency.value = 2800;
    band.Q.value = 0.7;
    const saw = c.createOscillator();
    saw.type = "sawtooth";
    saw.frequency.value = 100;
    const mod = c.createOscillator(); // 50 Hz amplitude modulation: the mains rhythm of the arc
    mod.frequency.value = 50;
    const modGain = c.createGain();
    modGain.gain.value = 0.5;
    const buzz = c.createGain();
    buzz.gain.value = 0.5;
    mod.connect(modGain).connect(buzz.gain);
    const out = c.createGain();
    out.gain.setValueAtTime(volume, t0);
    out.gain.setValueAtTime(volume, t0 + seconds * 0.8);
    out.gain.exponentialRampToValueAtTime(0.0001, t0 + seconds);
    noise.connect(band).connect(out);
    saw.connect(buzz).connect(out);
    out.connect(master);
    for (const node of [noise, saw, mod]) {
      node.start(t0);
      node.stop(t0 + seconds);
    }
  });
}

/** Body hitting the ground: a falling low sine and low-passed noise. */
export function thud(volume = 0.7) {
  play((c) => {
    const t0 = c.currentTime;
    const osc = c.createOscillator();
    osc.frequency.setValueAtTime(90, t0);
    osc.frequency.exponentialRampToValueAtTime(35, t0 + 0.3);
    const gain = c.createGain();
    gain.gain.setValueAtTime(volume, t0);
    gain.gain.exponentialRampToValueAtTime(0.0001, t0 + 0.4);
    osc.connect(gain).connect(master);
    osc.start(t0);
    osc.stop(t0 + 0.4);
    const noise = c.createBufferSource();
    noise.buffer = noiseBuffer(c, 0.25, (t) => Math.exp(-10 * t));
    const low = c.createBiquadFilter();
    low.type = "lowpass";
    low.frequency.value = 400;
    const ng = c.createGain();
    ng.gain.value = volume;
    noise.connect(low).connect(ng).connect(master);
    noise.start(t0);
  });
}

/** Short switching arc (disconnector, breaker, earthing switch operated). */
export function zap(volume = 0.4) {
  crack(volume * 0.8, 0.15);
  arcSizzle(0.18, volume * 0.6);
}

export const sounds = {
  warning: () => beep(660, 0.1, 0.08),
  violation: () => { beep(220, 0.35, 0.2, "sawtooth"); setTimeout(() => beep(180, 0.35, 0.2, "sawtooth"), 180); },
  success: () => { beep(660, 0.1, 0.1, "sine"); setTimeout(() => beep(990, 0.15, 0.1, "sine"), 110); },
  click: () => beep(1200, 0.04, 0.05, "sine"),
  siren: () => { beep(740, 0.4, 0.1, "triangle"); setTimeout(() => beep(990, 0.4, 0.1, "triangle"), 450); },
  /** Electrocution: crack + arc sizzle for the lightning (0.6 s); the collapse thud follows from main.js. */
  zap: () => { crack(1.0, 0.6); arcSizzle(0.6, 0.55); },
  switching: () => zap(0.4),
  thud: () => thud(),
  outage: () => { crack(0.6, 0.4); setTimeout(() => thud(0.5), 120); },
};

/**
 * Positional ambient noise of the installation. Each source has a box, a voltage level (for the zone boost), a
 * kind ("transformer" hum or "buzz" with corona crackle) and an `isLive()` callback; `update(x, z, yaw)` sets
 * every source's gain from humLevel and its stereo pan from the direction relative to the view.
 */
export class Ambient {
  constructor() {
    this.sources = [];
    this.strain = 1; // transformer overtemperature: louder hum and fans
    this.stopped = false;
    this.started = false;
  }

  /** Register a source before or after start(). */
  add({ box, level, kind, isLive = () => true }) {
    const source = { box, level, kind, isLive, gain: null, pan: null };
    this.sources.push(source);
    if (this.started) this.connect(source);
    return source;
  }

  /** Create the audio graph (call after a user gesture). */
  start() {
    if (this.started) return;
    play(() => {
      this.started = true;
      for (const source of this.sources) this.connect(source);
    });
  }

  connect(source) {
    play((c) => {
      const gain = c.createGain();
      gain.gain.value = 0;
      const pan = c.createStereoPanner ? c.createStereoPanner() : c.createGain();
      gain.connect(pan).connect(master);
      if (source.kind === "transformer") {
        // Magnetostriction hum: 100 Hz (twice the mains frequency) with 200 and 300 Hz harmonics.
        for (const [f, a] of [[100, 0.12], [200, 0.06], [300, 0.03]]) {
          const osc = c.createOscillator();
          osc.frequency.value = f;
          const g = c.createGain();
          g.gain.value = a;
          osc.connect(g).connect(gain);
          osc.start();
        }
        const fans = c.createBufferSource(); // cooling fans, heard only under strain
        fans.buffer = noiseBuffer(c, 2);
        fans.loop = true;
        const low = c.createBiquadFilter();
        low.type = "lowpass";
        low.frequency.value = 600;
        source.fans = c.createGain();
        source.fans.gain.value = 0;
        fans.connect(low).connect(source.fans).connect(gain);
        fans.start();
      } else {
        const saw = c.createOscillator();
        saw.type = "sawtooth";
        saw.frequency.value = 100;
        const low = c.createBiquadFilter();
        low.type = "lowpass";
        low.frequency.value = 500;
        const g = c.createGain();
        g.gain.value = 0.025;
        saw.connect(low).connect(g).connect(gain);
        saw.start();
        const crackle = c.createBufferSource(); // corona: sparse clicks in high-passed noise
        crackle.buffer = noiseBuffer(c, 3, () => (Math.random() < 0.002 ? 1 : 0.02));
        crackle.loop = true;
        const high = c.createBiquadFilter();
        high.type = "highpass";
        high.frequency.value = 3000;
        const cg = c.createGain();
        cg.gain.value = 0.25;
        crackle.connect(high).connect(cg).connect(gain);
        crackle.start();
      }
      source.gain = gain;
      source.pan = pan.pan ? pan : null;
    });
  }

  /** Transformer under strain (E01 overtemperature): louder hum and fan noise. */
  setStrain(on) {
    this.strain = on ? 1.8 : 1;
    for (const s of this.sources) if (s.fans) s.fans.gain.value = on ? 0.05 : 0;
  }

  /** Outage: the installation is de-energised, every hum and buzz stops. */
  stop() {
    this.stopped = true;
  }

  update(x, z, yaw) {
    if (!this.started || !ctx) return;
    for (const s of this.sources) {
      if (!s.gain) continue;
      const distance = distanceToBox(x, z, s.box);
      const range = s.kind === "transformer" ? 8 : 5;
      const live = !this.stopped && s.isLive();
      const level = live ? humLevel(distance, classify(distance, s.level), range) * (s.kind === "transformer" ? this.strain : 1) : 0;
      // Schedule a ramp only when the value changes noticeably, not every frame.
      const gain = Math.min(level, 1.8);
      if (s.lastGain === undefined || Math.abs(gain - s.lastGain) > 0.01) {
        s.gain.gain.setTargetAtTime(gain, ctx.currentTime, 0.1);
        s.lastGain = gain;
      }
      if (s.pan) {
        const cx = (s.box.min.x + s.box.max.x) / 2 - x;
        const cz = (s.box.min.z + s.box.max.z) / 2 - z;
        // Right of the view direction (-sin yaw, -cos yaw) is (cos yaw, -sin yaw).
        const right = (cx * Math.cos(yaw) - cz * Math.sin(yaw)) / Math.max(Math.hypot(cx, cz), 0.5);
        const pan = Math.max(-1, Math.min(1, right)) * 0.8;
        if (s.lastPan === undefined || Math.abs(pan - s.lastPan) > 0.02) {
          s.pan.pan.setTargetAtTime(pan, ctx.currentTime, 0.1);
          s.lastPan = pan;
        }
      }
    }
  }
}
