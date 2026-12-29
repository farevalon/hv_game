// When a display shows lightning in the clouds and plays thunder during an active thunderstorm (pool weather `storm.light`).
// Pure, no rule depends on it. Mirrored by rules/HvGame.Rules/Runtime/StormLight.cs. The browser game shows no weather.

export const PULSE_RISE_S = 0.4; // one soft brightening of the sky per flash, longer than a second as a whole...
export const PULSE_FALL_S = 1.4;
export const FADE_RISE_S = 1.5; // ...and with Reduce flashing a single slow fade for the whole storm
export const FADE_FALL_S = 4;
export const HOLD_S = 1; // no lightning during another flash of the game (electrocution, violation, alarm) and this long after it
export const MIN_GAP_S = 10; // between two flashes, also across the moment the player gets into the van (schema.py checks the pool)

const smooth = (x) => x * x * (3 - 2 * x);

/** Brightness (0 to 1) of a pulse `age` seconds after its start. */
export function pulseLevel(age, reduced = false) {
  const [rise, fall] = reduced ? [FADE_RISE_S, FADE_FALL_S] : [PULSE_RISE_S, PULSE_FALL_S];
  if (age < 0 || age >= rise + fall) return 0;
  return age < rise ? smooth(age / rise) : 1 - smooth((age - rise) / fall);
}

/** Stroke `n` of a phase {flash_s, thunder_s}, or null: `near` goes on like its last one every `every_s`, `away` ends. */
export function stroke(light, phase, n) {
  if (phase === "sheltered") return light.away[n] ?? null;
  if (phase !== "near") return null;
  if (n < light.near.length) return light.near[n];
  const last = light.near.at(-1);
  const later = (n - light.near.length + 1) * light.every_s;
  return { flash_s: last.flash_s + later, thunder_s: last.thunder_s + later };
}

/** The lightning and thunder of one run: call tick once per drawn frame. */
export class StormLight {
  constructor(light) {
    this.light = light;
    this.nearest = Math.min(...light.near.map((s) => s.thunder_s - s.flash_s));
    this.phase = null;
    this.time = 0; // seconds in this phase
    this.flashes = 0; // strokes of this phase that have flashed
    this.pending = []; // thunders on their way: {rest: seconds, delay: seconds after the flash}
    this.since = Infinity; // seconds since the last flash
    this.age = null; // seconds since the running pulse began, or null
    this.faded = false; // Reduce flashing: the one fade was shown
    this.hold = 0;
  }

  /**
   * `phase`: Game.stormPhase; `reduced`: Reduce flashing; `busy`: another flash of the game is showing now (then the storm holds
   * its brightness and its clock, so that no more than three flashes fall into any second).
   * Returns {light: 0-1 for the clouds, thunder: loudness 0-1 of a thunder that starts now, or null}.
   */
  tick(dt, phase, { reduced = false, busy = false } = {}) {
    let thunder = null;
    if (phase !== this.phase) {
      this.phase = phase;
      this.flashes = 0;
      const first = stroke(this.light, phase, 0);
      this.time = first ? Math.min(0, this.since + first.flash_s - MIN_GAP_S) : 0;
      if (phase === "near") thunder = this.loudness(this.light.first_delay_s);
      if (!first) [this.age, this.pending] = [null, []]; // half an hour later
    }
    this.hold = busy ? HOLD_S : Math.max(0, this.hold - dt);
    if (busy || this.hold > 0) return { light: this.level(reduced), thunder };
    this.time += dt;
    this.since += dt;
    if (this.age !== null) this.age += dt;
    for (const t of this.pending) t.rest -= dt;
    for (let s = stroke(this.light, phase, this.flashes); s && s.flash_s <= this.time; s = stroke(this.light, phase, ++this.flashes)) {
      if (!reduced || !this.faded) this.age = this.time - s.flash_s;
      this.faded = true;
      this.since = this.time - s.flash_s;
      this.pending.push({ rest: s.thunder_s - this.time, delay: s.thunder_s - s.flash_s });
    }
    while (this.pending.length && this.pending[0].rest <= 0) thunder = this.loudness(this.pending.shift().delay);
    return { light: this.level(reduced), thunder };
  }

  level(reduced) {
    return this.age === null ? 0 : pulseLevel(this.age, reduced);
  }

  /** The nearest thunder of the storm is 1, one from twice as far 0.5. */
  loudness(delay) {
    return Math.min(1, this.nearest / delay);
  }
}
