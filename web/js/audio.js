// Warning sounds generated with WebAudio (no audio files).
let ctx = null;

function context() {
  if (!ctx) ctx = new (window.AudioContext || window.webkitAudioContext)();
  return ctx;
}

export function beep(freq = 880, duration = 0.12, volume = 0.15, type = "square") {
  try {
    const c = context();
    const osc = c.createOscillator();
    const gain = c.createGain();
    osc.type = type;
    osc.frequency.value = freq;
    gain.gain.setValueAtTime(volume, c.currentTime);
    gain.gain.exponentialRampToValueAtTime(0.0001, c.currentTime + duration);
    osc.connect(gain).connect(c.destination);
    osc.start();
    osc.stop(c.currentTime + duration);
  } catch {
    // Audio is optional (blocked autoplay or no device): the HUD still shows every warning.
  }
}

export const sounds = {
  warning: () => beep(660, 0.1, 0.08),
  violation: () => { beep(220, 0.35, 0.2, "sawtooth"); setTimeout(() => beep(180, 0.35, 0.2, "sawtooth"), 180); },
  success: () => { beep(660, 0.1, 0.1, "sine"); setTimeout(() => beep(990, 0.15, 0.1, "sine"), 110); },
  click: () => beep(1200, 0.04, 0.05, "sine"),
  siren: () => { beep(740, 0.4, 0.1, "triangle"); setTimeout(() => beep(990, 0.4, 0.1, "triangle"), 450); },
};
