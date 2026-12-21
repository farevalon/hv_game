// Approach zones around live parts (EN 50110-1). Mirrors src/hv_game/safety/zones.py.

export const REACH_HEIGHT_M = 2.25; // a standing person's hand/tool reach (EN 61936-1 basis for minimum heights)
export const BODY_RADIUS_M = 0.25; // horizontal half-width of the body: distances are measured from its surface

export function classify(distance, level) {
  if (distance <= level.dl_m) return "live";
  if (distance <= level.dv_m) return "vicinity";
  return "safe";
}

/** ok | warning | violation_no_ppe | violation_live_zone */
export function judge(distance, level, equipped) {
  const zone = classify(distance, level);
  if (zone === "live") return "violation_live_zone";
  if (zone === "vicinity") {
    const missing = level.required_ppe.filter((id) => !equipped.has(id));
    return missing.length ? "violation_no_ppe" : "warning";
  }
  return "ok";
}

/** Distance from a standing person at (x, z), feet `elevation` m above the ground (0 = floor, > 0 = on a ladder),
 * to a box {min:{x,y,z}, max:{x,y,z}} (world, metres). A negative elevation throws a RangeError (as zones.py). */
export function distanceToBox(x, z, box, bodyRadius = BODY_RADIUS_M, reach = REACH_HEIGHT_M, elevation = 0) {
  if (elevation < 0) throw new RangeError("elevation must not be negative");
  const dx = Math.max(box.min.x - x, 0, x - box.max.x);
  const dz = Math.max(box.min.z - z, 0, z - box.max.z);
  const horizontal = Math.max(Math.hypot(dx, dz) - bodyRadius, 0);
  const dy = Math.max(box.min.y - (elevation + reach), 0, elevation - box.max.y);
  return Math.hypot(horizontal, dy);
}
