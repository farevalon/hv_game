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

/** A new random seed (shown in the HUD so a run can be replayed). */
export function newSeed() {
  return Math.floor(Math.random() * 1_000_000);
}
