// Seeded case selection. Mirrors src/hv_game/cases/generator.py: the same seed gives the same cases.

/** mulberry32: small seeded PRNG returning floats in [0, 1). */
export function mulberry32(seed) {
  let a = seed >>> 0;
  return function next() {
    a = (a + 0x6d2b79f5) >>> 0;
    let t = Math.imul(a ^ (a >>> 15), a | 1);
    t = ((t + Math.imul(t ^ (t >>> 7), t | 61)) ^ t) >>> 0;
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}

/** Pick `count` distinct indices of range(poolSize), in route order (partial Fisher-Yates). */
export function selectIndices(poolSize, count, seed) {
  if (!(count > 0 && count <= poolSize)) throw new Error(`count must be between 1 and ${poolSize}`);
  const rand = mulberry32(seed);
  const indices = Array.from({ length: poolSize }, (_, i) => i);
  for (let i = 0; i < count; i++) {
    const j = i + Math.floor(rand() * (poolSize - i));
    [indices[i], indices[j]] = [indices[j], indices[i]];
  }
  return indices.slice(0, count);
}

/** Index of the emergency drawn for `seed`; mirrors select_emergency in generator.py. */
export function selectEmergency(poolSize, seed) {
  if (poolSize < 1) throw new Error("the emergency pool is empty");
  return Math.floor(mulberry32((seed ^ 0x5bd1e995) >>> 0)() * poolSize);
}

/** Thrown for a release name the pool does not define; `known` lists the defined ones. */
export class UnknownReleaseError extends Error {
  constructor(release, known) {
    super(`unknown release "${release}" (known: ${known.length ? known.join(", ") : "none"})`);
    this.name = "UnknownReleaseError";
    this.release = release;
    this.known = known;
  }
}

/** Cases and emergencies a release plays, in its listed order; the whole pool without a release (null/undefined).
 * Mirrors release_subset in generator.py. An unknown release, "" included, throws UnknownReleaseError (never a
 * fallback); main.js maps an empty ?release= to null before calling. */
export function releaseSubset(pool, release) {
  if (release === null || release === undefined) {
    return { cases: pool.cases, emergencies: pool.emergencies ?? [] };
  }
  const releases = pool.releases ?? {};
  if (!Object.hasOwn(releases, release)) throw new UnknownReleaseError(release, Object.keys(releases).sort());
  const byId = (list) => new Map((list ?? []).map((c) => [c.id, c]));
  const cases = byId(pool.cases);
  const emergencies = byId(pool.emergencies);
  return {
    cases: releases[release].cases.map((id) => cases.get(id)),
    emergencies: releases[release].emergencies.map((id) => emergencies.get(id)),
  };
}

/** The cases (route order) and emergency (null if none) of one run, optionally within a release. Mirrors select_run. */
export function selectRun(pool, seed, release = null, count = 5) {
  const { cases, emergencies } = releaseSubset(pool, release);
  return {
    cases: selectIndices(cases.length, count, seed).map((i) => cases[i]),
    emergency: emergencies.length ? emergencies[selectEmergency(emergencies.length, seed)] : null,
  };
}

/** Index of the weather drawn for `seed` by whole-number `weights`, a stream of its own; mirrors select_weather in generator.py. */
export function selectWeather(weights, seed) {
  if (!weights.length || weights.some((w) => !(w >= 1))) throw new Error("the weather list is empty or has a weight below 1");
  let rest = Math.floor(mulberry32((seed ^ 0x9e3779b9) >>> 0)() * weights.reduce((sum, w) => sum + w, 0));
  let index = 0;
  while (rest >= weights[index]) rest -= weights[index++];
  return index;
}

/** Index of the question asked during the thunderstorm of `seed`; mirrors select_storm_question in generator.py. */
export function selectStormQuestion(count, seed) {
  if (count < 1) throw new Error("the storm has no questions");
  return Math.floor(mulberry32((seed ^ 0x2545f491) >>> 0)() * count);
}

/** Thrown for a weather id the pool does not define; `known` lists the defined ones. */
export class UnknownWeatherError extends Error {
  constructor(weather, known) {
    super(`unknown weather "${weather}" (known: ${known.length ? known.join(", ") : "none"})`);
    this.name = "UnknownWeatherError";
    this.weather = weather;
    this.known = known;
  }
}

/** The weather of a run: the one `seed` draws (null/undefined), or the chosen id. An unknown id, "" included, throws
 * UnknownWeatherError (never a fallback). Mirrors run_weather in generator.py. Only for versions that can show it. */
export function runWeather(pool, seed, weather = null) {
  const kinds = pool.weather ?? [];
  if (weather === null || weather === undefined) return kinds[selectWeather(kinds.map((k) => k.weight), seed)];
  const chosen = kinds.find((k) => k.id === weather);
  if (!chosen) throw new UnknownWeatherError(weather, kinds.map((k) => k.id));
  return chosen;
}

/** A new random seed (shown in the HUD so a run can be replayed). */
export function newSeed() {
  return Math.floor(Math.random() * 1_000_000);
}
