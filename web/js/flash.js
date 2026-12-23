// Electrocution flash schedule (T-230, WCAG 2.3.1 "Three Flashes or Below Threshold"): the opacity of the full-view
// flash at each moment, as a pure function, so Node tests can prove the limit over the whole DEATH_SECONDS.
// Version 1 strobed at random every frame (up to ~30 changes a second); here the strobe has a fixed period of
// FLASH_PERIOD_S (2.5 flashes a second at most) and "Reduce flashing" replaces it with one steady fade.
import { PALETTE, rgba } from "./palette.js";

export const REDUCE_FLASH_STORAGE_KEY = "hv-reduce-flashing";
export const FLASH_SECONDS = 0.8; // length of the electrocution flash (strobe or steady fade)
export const FLASH_PERIOD_S = 0.4; // one strobe pulse per period: 2.5 flashes a second, under the limit of 3
export const FLASH_ON_S = 0.15; // bright part of each pulse
export const FLASH_DIM = 0.15; // opacity between pulses (relative to the envelope)
export const FADE_OUT_S = 0.3; // the envelope falls to 0 over the last FADE_OUT_S
export const REDUCED_PEAK = 0.55; // peak opacity of the steady red fade
export const REDUCED_RISE_S = 0.12; // the steady fade rises over this time, then falls once to 0

/** "Reduce flashing" on or off: a stored "on"/"off" wins; with nothing stored, the system's prefers-reduced-motion
 * (`prefersReducedMotion`, true or false) decides (default off: the capped strobe). */
export function chooseReduceFlash(stored, prefersReducedMotion = false) {
  if (stored === "on" || stored === "off") return stored === "on";
  return Boolean(prefersReducedMotion);
}

/**
 * Opacity in [0, 1] of the electrocution flash `t` seconds after it started (0 before and after it).
 * Strobe (default): pulses of FLASH_ON_S every FLASH_PERIOD_S under an envelope that fades out over the last
 * FADE_OUT_S; at most 3 flashes in any second. Reduced: a single rise to REDUCED_PEAK and a steady fall to 0
 * (one flash in all). `seconds` is the flash length.
 */
export function flashOpacity(t, { reduced = false, seconds = FLASH_SECONDS } = {}) {
  if (!(t >= 0) || t >= seconds) return 0;
  if (reduced) {
    if (t < REDUCED_RISE_S) return (REDUCED_PEAK * t) / REDUCED_RISE_S;
    return (REDUCED_PEAK * (seconds - t)) / (seconds - REDUCED_RISE_S);
  }
  const envelope = Math.min(1, (seconds - t) / FADE_OUT_S);
  const phase = t % FLASH_PERIOD_S;
  return envelope * (phase < FLASH_ON_S ? 1 : FLASH_DIM);
}

/** Index of the lightning bolts' jagged shape `t` seconds into a strike: a new shape once per strobe pulse (2.5 a
 * second), or one shape for the whole strike with "Reduce flashing". */
export function boltShape(t, { reduced = false } = {}) {
  return reduced ? 0 : Math.floor(Math.max(t, 0) / FLASH_PERIOD_S);
}

/** Colour of the full-view flash: white-blue strobe, or with "Reduce flashing" the steady red fade (the palette's
 * dark vermillion, `fill-danger`). */
export function flashColour(reduced) {
  return reduced ? rgba(PALETTE["fill-danger"], 1) : "rgba(225, 240, 255, 0.85)";
}
