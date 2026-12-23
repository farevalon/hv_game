// Flat vector pictograms for PPE, tools and HUD toggles. Drawn with canvas paths (no emoji, no image files), so the
// same icon looks identical on the in-scene HUD canvases, in the HTML overlays and later in VR.
// Design grid: 24 x 24 units, 2-unit strokes, rounded joins; scaled to the requested size.
// No DOM access at import time; the strike colour comes from palette.js (pure).
import { PALETTE as UI_PALETTE } from "./palette.js";

const OUTLINE = "#1f2a33";
const GREY_LINE = "#78909c"; // inactive: greyed outline
const GREY_FILL = "rgba(120, 144, 156, 0.18)";
const STRIKE = UI_PALETTE["zone-live"]; // unsuitable item: vermillion diagonal strike (shape + colour)
const LIGHT_LINE = "#dfe6ea"; // outline on dark backgrounds (opts.dark), e.g. the HUD panels

/** Small shared palette: PPE high-vis, tools steel/blue, hazard yellow/black, UI blue. */
export const PALETTE = {
  orange: "#ff8f00",
  yellow: "#ffd600",
  silver: "#e0e0e0",
  steel: "#90a4ae",
  steelDark: "#607d8b",
  blue: "#1e88e5",
  lightBlue: "#81d4fa",
  red: "#e53935",
  black: "#263238",
  white: "#fafafa",
  brown: "#8d6e63",
  brownDark: "#5d4037",
  purple: "#7e57c2",
  green: "#43a047",
  brass: "#d4a017",
  ui: "#42a5f5",
};
const C = PALETTE;

export const FALLBACK_ICON = "unknown";

/** Painter bound to one state: maps colours (inactive = grey) and draws filled/stroked paths. */
function painter(g, opts) {
  const active = opts.active !== false;
  const accent = opts.color;
  const col = (hex, role) => {
    if (!active) return role === "fill" ? GREY_FILL : GREY_LINE;
    return opts.dark && hex === OUTLINE ? LIGHT_LINE : hex;
  };
  return {
    active,
    /** The icon's main colour, overridable through opts.color. */
    accent: (hex) => accent ?? hex,
    /** Build a path with `build()` and fill and/or stroke it. */
    shape(build, fill, stroke = OUTLINE, width = 2) {
      g.beginPath();
      build();
      if (fill) {
        g.fillStyle = col(fill, "fill");
        g.fill();
      }
      if (stroke) {
        g.strokeStyle = col(stroke, "stroke");
        g.lineWidth = width;
        g.stroke();
      }
    },
    /** A thick bar along points with an outline (sticks, shafts, hoses). */
    bar(points, fill, width = 3) {
      for (const [colour, w] of [
        [OUTLINE, width + 1.6],
        [fill, width],
      ]) {
        g.beginPath();
        g.moveTo(points[0][0], points[0][1]);
        for (const [x, y] of points.slice(1)) g.lineTo(x, y);
        g.strokeStyle = col(colour, colour === OUTLINE ? "stroke" : "fill");
        if (!active && colour !== OUTLINE) g.strokeStyle = "rgba(120, 144, 156, 0.35)";
        g.lineWidth = w;
        g.stroke();
      }
    },
    text(str, x, y, px, colour) {
      g.font = `bold ${px}px sans-serif`;
      g.textAlign = "center";
      g.textBaseline = "alphabetic";
      g.fillStyle = col(colour, "stroke");
      g.fillText(str, x, y);
    },
  };
}

function rrect(g, x, y, w, h, r) {
  r = Math.min(r, w / 2, h / 2);
  g.moveTo(x + r, y);
  g.arcTo(x + w, y, x + w, y + h, r);
  g.arcTo(x + w, y + h, x, y + h, r);
  g.arcTo(x, y + h, x, y, r);
  g.arcTo(x, y, x + w, y, r);
  g.closePath();
}

function poly(g, points) {
  g.moveTo(points[0][0], points[0][1]);
  for (const [x, y] of points.slice(1)) g.lineTo(x, y);
  g.closePath();
}

// ---------------------------------------------------------------------------------------------------------------
// Shared shapes

const JACKET = [
  [8, 3], [3.5, 5.5], [1.5, 12], [5, 13], [6, 10], [6, 21], [18, 21], [18, 10], [19, 13], [22.5, 12], [20.5, 5.5],
  [16, 3], [14, 5], [10, 5],
];

function jacket(g, p, body, extra) {
  p.shape(() => poly(g, JACKET), p.accent(body));
  extra();
  p.shape(() => {
    g.moveTo(12, 5);
    g.lineTo(12, 21);
  }, null, OUTLINE, 1.2);
}

function glove(g, p, body, cuff, label) {
  p.shape(() => poly(g, [[7.5, 15], [3.4, 11.2], [3.4, 9.6], [4.8, 9.4], [8, 12]]), body); // thumb
  for (const [x, top, w] of [[7.4, 4, 2.4], [9.9, 2.6, 2.4], [12.4, 3.2, 2.4], [14.9, 5, 2.2]]) {
    p.shape(() => rrect(g, x, top, w, 9, 1.2), body);
  }
  p.shape(() => rrect(g, 7, 9.5, 10.2, 8.5, 2), body);
  p.shape(() => rrect(g, 6.6, 17.2, 11, 4.8, 1), cuff);
  if (label) p.text(label, 12.1, 21.1, 4.4, C.white);
}

function hardHat(g, p, cx, cy, r, colour) {
  p.shape(() => {
    g.moveTo(cx - r, cy);
    g.arc(cx, cy, r, Math.PI, 0);
    g.closePath();
  }, colour);
  p.shape(() => rrect(g, cx - r - 2.5, cy - 0.5, 2 * r + 5, 2.4, 1.2), colour);
  p.shape(() => {
    g.moveTo(cx, cy - r);
    g.lineTo(cx, cy - 1);
  }, null, OUTLINE, 1.2);
}

function extinguisher(g, p, band, decorate, horn) {
  p.shape(() => {
    g.moveTo(9.5, 5);
    g.bezierCurveTo(6, 5, 4.5, 7, 4.5, 10);
  }, null, OUTLINE, 1.6);
  if (horn) p.shape(() => poly(g, [[3.2, 10], [5.8, 10], [6.8, 17], [2.2, 17]]), C.black);
  else p.shape(() => rrect(g, 3.6, 9.5, 1.8, 3.5, 0.6), C.black);
  p.shape(() => rrect(g, 9.6, 3, 4, 4, 1), C.steel);
  p.shape(() => {
    g.moveTo(13.6, 4);
    g.lineTo(18, 2.6);
  }, null, OUTLINE, 1.8);
  p.shape(() => rrect(g, 7, 7, 10, 15, 3), p.accent(C.red));
  p.shape(() => g.rect(7, 11, 10, 5), band);
  decorate();
}

// ---------------------------------------------------------------------------------------------------------------
// Icons: each draws in the 24 x 24 grid.

const DRAW = {
  // PPE
  arc_suit(g, p) {
    jacket(g, p, C.orange, () => {
      for (const y of [14, 17.5]) p.shape(() => g.rect(6, y, 12, 1.8), C.yellow, OUTLINE, 0.8);
      p.shape(() => poly(g, [[15.6, 6.6], [14, 9.4], [15.4, 9.4], [14.6, 11.6], [16.8, 8.6], [15.4, 8.6]]), C.yellow, OUTLINE, 0.7);
    });
  },
  fleece_jacket(g, p) {
    jacket(g, p, C.purple, () => {
      p.shape(() => {
        for (const y of [9, 12.5, 16]) {
          g.moveTo(7, y);
          for (let x = 7; x < 17; x += 2) g.lineTo(x + 1, y + (x % 4 === 3 ? -1 : 1));
        }
      }, null, C.white, 0.9);
      p.shape(() => poly(g, [[10, 5], [12, 8], [14, 5]]), C.white, OUTLINE, 1);
    });
  },
  face_shield(g, p) {
    hardHat(g, p, 12, 10, 7, p.accent(C.yellow));
    p.shape(() => {
      g.moveTo(5.5, 12);
      g.lineTo(18.5, 12);
      g.lineTo(18, 19);
      g.quadraticCurveTo(12, 22.5, 6, 19);
      g.closePath();
    }, C.lightBlue);
    p.shape(() => {
      g.moveTo(8, 14);
      g.lineTo(8, 18);
    }, null, C.white, 1.2);
  },
  gloves_class0(g, p) {
    glove(g, p, p.accent(C.yellow), C.red, "0");
  },
  leather_gloves(g, p) {
    glove(g, p, p.accent(C.brown), C.brownDark, null);
    p.shape(() => {
      g.moveTo(8.5, 15.5);
      g.lineTo(15.8, 15.5);
    }, null, C.white, 0.8);
  },
  helmet(g, p) {
    hardHat(g, p, 12, 13, 8.5, p.accent(C.yellow));
    p.shape(() => g.arc(12, 15.4, 5.5, 0.15, Math.PI - 0.15), null, OUTLINE, 1.5);
  },
  boots(g, p) {
    p.shape(() => {
      g.moveTo(6, 3);
      g.lineTo(13, 3);
      g.lineTo(13, 12);
      g.lineTo(19, 14);
      g.quadraticCurveTo(22, 15, 22, 18);
      g.lineTo(22, 19.5);
      g.lineTo(5, 19.5);
      g.lineTo(5, 15);
      g.quadraticCurveTo(6, 13, 6, 11);
      g.closePath();
    }, p.accent(C.brown));
    p.shape(() => {
      g.moveTo(17, 19.5);
      g.lineTo(17, 15.5);
      g.quadraticCurveTo(21, 15.5, 22, 18);
    }, C.steel, OUTLINE, 1.2);
    p.shape(() => rrect(g, 4, 19.5, 19, 2.8, 1), C.black);
    p.shape(() => g.rect(6, 5.5, 7, 1.5), C.yellow, OUTLINE, 0.8);
  },

  // Tools
  insulated_tools(g, p) {
    p.bar([[11, 13], [20.5, 3.5]], C.steel, 1.6);
    p.bar([[3.5, 20.5], [11.5, 12.5]], p.accent(C.red), 4);
    p.bar([[6.2, 17.8], [8.4, 15.6]], C.yellow, 4);
    // double-triangle mark (IEC 60417-5216 style) for 1000 V tools
    p.shape(() => {
      poly(g, [[14.5, 13.5], [21.5, 13.5], [18, 17.5]]);
      poly(g, [[18, 17.5], [21.5, 21.5], [14.5, 21.5]]);
    }, C.yellow, OUTLINE, 1.2);
  },
  lv_tester(g, p) {
    p.shape(() => {
      g.moveTo(7.5, 3);
      g.bezierCurveTo(8, -0.5, 17.5, 4, 17.5, 10);
    }, null, OUTLINE, 1.6);
    p.shape(() => {
      g.moveTo(7.5, 16);
      g.lineTo(7.5, 21.5);
      g.moveTo(17.5, 18);
      g.lineTo(17.5, 21.5);
    }, null, C.steelDark, 2);
    p.shape(() => rrect(g, 3.5, 3, 8, 13.5, 2), p.accent(C.yellow));
    p.shape(() => rrect(g, 5.2, 5, 4.6, 4.2, 0.8), C.black, OUTLINE, 1);
    for (const [y, colour] of [[11.5, C.red], [14, C.green]]) p.shape(() => g.arc(7.5, y, 1, 0, 2 * Math.PI), colour, OUTLINE, 0.8);
    p.shape(() => rrect(g, 15, 10, 5, 8.5, 1.5), p.accent(C.yellow));
  },
  hv_detector(g, p) {
    p.bar([[3, 22], [14, 11]], p.accent(C.orange), 3);
    p.bar([[5.5, 19.5], [7, 18]], C.white, 3);
    p.shape(() => {
      g.moveTo(18.5, 5.5);
      g.lineTo(21.5, 2.5);
    }, null, C.steelDark, 2);
    p.shape(() => g.arc(16, 8, 4.5, 0, 2 * Math.PI), C.yellow);
    p.shape(() => g.arc(16, 8, 1.8, 0, 2 * Math.PI), C.red, OUTLINE, 1);
  },
  thermal_camera(g, p) {
    p.shape(() => rrect(g, 12, 17, 4.5, 5, 1), C.black, OUTLINE, 1.5);
    p.shape(() => rrect(g, 2.5, 7.5, 15, 10.5, 2), p.accent(C.steelDark));
    p.shape(() => g.arc(10, 12.75, 3.8, 0, 2 * Math.PI), C.orange, OUTLINE, 1.5);
    p.shape(() => g.arc(10, 12.75, 1.8, 0, 2 * Math.PI), C.yellow, null);
    p.shape(() => {
      for (const x of [19.5, 22]) {
        g.moveTo(x, 6);
        g.quadraticCurveTo(x + 1.5, 8.5, x, 11);
        g.quadraticCurveTo(x - 1.5, 13.5, x, 16);
      }
    }, null, C.red, 1.5);
  },
  padlock_tag(g, p) {
    p.shape(() => {
      g.moveTo(5, 11);
      g.lineTo(5, 7.5);
      g.arc(8.5, 7.5, 3.5, Math.PI, 0);
      g.lineTo(12, 11);
    }, null, OUTLINE, 2.6);
    p.shape(() => {
      g.moveTo(11, 6);
      g.lineTo(15.5, 8.5);
    }, null, OUTLINE, 1);
    p.shape(() => rrect(g, 2.5, 10.5, 12, 10.5, 2), p.accent(C.red));
    p.shape(() => {
      g.arc(8.5, 14.5, 1.4, 0, 2 * Math.PI);
      g.moveTo(8.5, 15);
      g.lineTo(8.5, 18);
    }, C.black, OUTLINE, 1.2);
    p.shape(() => rrect(g, 15, 8, 7, 12.5, 1), C.white, OUTLINE, 1.4);
    p.shape(() => g.rect(15, 8, 7, 3.2), C.red, OUTLINE, 1.2);
    p.shape(() => {
      for (const y of [14, 16.5]) {
        g.moveTo(16.5, y);
        g.lineTo(20.5, y);
      }
    }, null, OUTLINE, 1);
  },
  ct_shorting_link(g, p) {
    p.shape(() => rrect(g, 2.5, 10, 19, 10, 2), C.steel);
    p.shape(() => rrect(g, 5, 13, 14, 4.2, 2), p.accent(C.brass), OUTLINE, 1.5);
    for (const x of [7.5, 16.5]) {
      p.shape(() => g.arc(x, 15.1, 2.1, 0, 2 * Math.PI), C.silver, OUTLINE, 1.3);
      p.shape(() => {
        g.moveTo(x - 1.3, 15.1 + 1.3);
        g.lineTo(x + 1.3, 15.1 - 1.3);
      }, null, OUTLINE, 1);
    }
    p.shape(() => {
      g.moveTo(7.5, 10);
      g.lineTo(7.5, 4);
      g.moveTo(16.5, 10);
      g.lineTo(16.5, 4);
    }, null, C.steelDark, 1.6);
  },
  insulating_cover(g, p) {
    p.bar([[1.5, 18], [22.5, 18]], C.steel, 2.4);
    p.shape(() => {
      g.moveTo(4, 20.5);
      g.lineTo(4, 12);
      g.quadraticCurveTo(4, 5, 12, 5);
      g.quadraticCurveTo(20, 5, 20, 12);
      g.lineTo(20, 20.5);
      g.closePath();
    }, p.accent(C.orange));
    p.shape(() => {
      for (const x of [8, 12, 16]) {
        g.moveTo(x, 8);
        g.lineTo(x, 15);
      }
    }, null, C.yellow, 1.2);
  },
  voltage_pen(g, p) {
    g.save();
    g.translate(11, 13);
    g.rotate(-Math.PI / 4);
    p.shape(() => rrect(g, -9, -2.6, 13, 5.2, 2), p.accent(C.yellow));
    p.shape(() => poly(g, [[4, -2.6], [9, 0], [4, 2.6]]), C.white, OUTLINE, 1.5);
    p.shape(() => g.rect(-6, -3.6, 5, 1.2), C.black, OUTLINE, 0.8);
    g.restore();
    const tx = 11 + 9 * Math.SQRT1_2;
    const ty = 13 - 9 * Math.SQRT1_2;
    p.shape(() => {
      for (const r of [2.6, 4.8]) {
        g.moveTo(tx + r * Math.cos(-Math.PI / 4 - 0.8), ty + r * Math.sin(-Math.PI / 4 - 0.8));
        g.arc(tx, ty, r, -Math.PI / 4 - 0.8, -Math.PI / 4 + 0.8);
      }
    }, null, C.red, 1.5);
  },
  co2_extinguisher(g, p) {
    extinguisher(g, p, C.black, () => p.text("CO2", 12, 15, 3.6, C.white), true);
  },
  water_extinguisher(g, p) {
    extinguisher(g, p, C.white, () => {
      p.shape(() => {
        g.moveTo(12, 11.6);
        g.quadraticCurveTo(14.2, 14, 12, 15.5);
        g.quadraticCurveTo(9.8, 14, 12, 11.6);
      }, C.blue, C.blue, 1);
    }, false);
  },
  earthing_set(g, p) {
    p.bar([[3, 22], [13, 9]], p.accent(C.orange), 2.6); // insulating earthing stick
    p.shape(() => rrect(g, 11.5, 4, 5, 6, 1.2), C.steel, OUTLINE, 1.4); // clamp
    p.shape(() => {
      g.moveTo(16, 8);
      g.bezierCurveTo(23, 10, 22, 18, 16, 20.5);
    }, null, C.green, 2.2); // earthing lead
    p.shape(() => rrect(g, 13, 19, 6, 3.5, 1), C.yellow, OUTLINE, 1.2);
  },
  grp_ladder(g, p) {
    ladderIcon(g, p, p.accent(C.yellow));
  },
  aluminium_ladder(g, p) {
    ladderIcon(g, p, p.accent(C.silver));
  },
  wooden_broom(g, p) {
    p.bar([[19, 3], [9, 15]], p.accent(C.brown), 2.6); // dry wooden handle
    p.shape(() => poly(g, [[5, 13], [12, 19], [8, 23], [2, 17]]), C.brass, OUTLINE, 1.4); // bristle head
  },
  fuse_tongs(g, p) {
    p.bar([[4, 22], [11, 12]], p.accent(C.orange), 3);
    p.bar([[20, 22], [13, 12]], p.accent(C.orange), 3);
    p.shape(() => rrect(g, 8, 2.5, 8, 9, 2), C.white, OUTLINE, 1.5); // HV fuse-link held by the jaws
    p.shape(() => g.rect(8, 5.5, 8, 3), C.red, OUTLINE, 1);
  },
  metal_tape(g, p) {
    p.shape(() => g.rect(14, 15.5, 8.5, 3.5), C.silver, OUTLINE, 1.5);
    p.shape(() => {
      for (const x of [16, 18, 20]) {
        g.moveTo(x, 15.5);
        g.lineTo(x, 17);
      }
      g.moveTo(22.5, 14.5);
      g.lineTo(22.5, 19.5);
    }, null, OUTLINE, 1);
    p.shape(() => rrect(g, 2.5, 6, 13.5, 13.5, 3.5), p.accent(C.yellow));
    p.shape(() => g.arc(9.25, 12.75, 3, 0, 2 * Math.PI), C.black, OUTLINE, 1.4);
  },

  // HUD and UI toggles
  view_first(g, p) {
    p.shape(() => {
      g.moveTo(2, 12);
      g.quadraticCurveTo(12, 2.5, 22, 12);
      g.quadraticCurveTo(12, 21.5, 2, 12);
      g.closePath();
    }, C.white);
    p.shape(() => g.arc(12, 12, 3.8, 0, 2 * Math.PI), p.accent(C.ui), OUTLINE, 1.5);
    p.shape(() => g.arc(12, 12, 1.6, 0, 2 * Math.PI), C.black, null);
  },
  view_third(g, p) {
    p.shape(() => {
      for (const [x, y, dx, dy] of [[2, 2, 1, 1], [22, 2, -1, 1], [2, 22, 1, -1], [22, 22, -1, -1]]) {
        g.moveTo(x, y + 4 * dy);
        g.lineTo(x, y);
        g.lineTo(x + 4 * dx, y);
      }
    }, null, GREY_LINE, 1.5);
    p.shape(() => g.arc(12, 7, 3, 0, 2 * Math.PI), p.accent(C.ui));
    p.shape(() => {
      g.moveTo(6.5, 20);
      g.lineTo(6.5, 16);
      g.quadraticCurveTo(6.5, 11.5, 12, 11.5);
      g.quadraticCurveTo(17.5, 11.5, 17.5, 16);
      g.lineTo(17.5, 20);
      g.closePath();
    }, p.accent(C.ui));
  },
  sound_on(g, p) {
    speaker(g, p);
    p.shape(() => {
      for (const r of [4, 7.5]) {
        g.moveTo(12 + r * Math.cos(-0.8), 12 + r * Math.sin(-0.8));
        g.arc(12, 12, r, -0.8, 0.8);
      }
    }, null, C.green, 2);
  },
  sound_off(g, p) {
    speaker(g, p);
    p.shape(() => {
      g.moveTo(15, 9);
      g.lineTo(21, 15);
      g.moveTo(21, 9);
      g.lineTo(15, 15);
    }, null, C.red, 2.2);
  },
  pause(g, p) {
    for (const x of [5.5, 13.5]) p.shape(() => rrect(g, x, 4, 5, 16, 1.5), p.accent(C.ui));
  },
  inventory(g, p) {
    p.shape(() => {
      g.moveTo(8.5, 9);
      g.lineTo(8.5, 6);
      g.quadraticCurveTo(8.5, 4.5, 10, 4.5);
      g.lineTo(14, 4.5);
      g.quadraticCurveTo(15.5, 4.5, 15.5, 6);
      g.lineTo(15.5, 9);
    }, null, OUTLINE, 2);
    p.shape(() => rrect(g, 2.5, 9, 19, 11.5, 2), p.accent(C.orange));
    p.shape(() => {
      g.moveTo(2.5, 13.5);
      g.lineTo(21.5, 13.5);
    }, null, OUTLINE, 1.2);
    p.shape(() => rrect(g, 10.5, 12, 3, 3.5, 0.6), C.steel, OUTLINE, 1);
  },
  interact(g, p) {
    p.shape(() => rrect(g, 7, 4.5, 3.4, 10, 1.7), p.accent(C.orange));
    p.shape(() => rrect(g, 5, 11, 11, 10.5, 3.5), p.accent(C.orange));
    p.shape(() => {
      for (const x of [10.4, 13.2]) {
        g.moveTo(x, 11);
        g.lineTo(x, 14);
      }
    }, null, OUTLINE, 1);
    p.shape(() => rrect(g, 14, 1.5, 8.5, 8.5, 2), C.white, OUTLINE, 1.5);
    p.text("E", 18.25, 8.3, 6, C.black);
  },
  lives(g, p) {
    p.shape(() => {
      g.moveTo(12, 20.5);
      g.bezierCurveTo(5, 15.5, 2.5, 12, 2.5, 8.5);
      g.bezierCurveTo(2.5, 5.5, 5, 3.5, 7.5, 3.5);
      g.bezierCurveTo(9.5, 3.5, 11, 4.6, 12, 6.2);
      g.bezierCurveTo(13, 4.6, 14.5, 3.5, 16.5, 3.5);
      g.bezierCurveTo(19, 3.5, 21.5, 5.5, 21.5, 8.5);
      g.bezierCurveTo(21.5, 12, 19, 15.5, 12, 20.5);
      g.closePath();
    }, p.accent(C.red));
    p.shape(() => g.arc(7.5, 8.5, 2, Math.PI, 1.5 * Math.PI), null, C.white, 1.2);
  },
  clock(g, p) {
    p.shape(() => g.arc(12, 12, 9.5, 0, 2 * Math.PI), C.white, p.accent(OUTLINE));
    p.shape(() => {
      for (let i = 0; i < 12; i += 3) {
        const a = (i / 12) * 2 * Math.PI;
        g.moveTo(12 + 7.2 * Math.sin(a), 12 - 7.2 * Math.cos(a));
        g.lineTo(12 + 8.6 * Math.sin(a), 12 - 8.6 * Math.cos(a));
      }
    }, null, OUTLINE, 1.2);
    p.shape(() => {
      g.moveTo(12, 12);
      g.lineTo(12, 6.5);
      g.moveTo(12, 12);
      g.lineTo(16, 14);
    }, null, OUTLINE, 1.8);
    p.shape(() => g.arc(12, 12, 1.1, 0, 2 * Math.PI), C.red, null);
  },
  warning(g, p) {
    p.shape(() => {
      g.moveTo(12, 2.5);
      g.lineTo(22.5, 20.5);
      g.lineTo(1.5, 20.5);
      g.closePath();
    }, p.accent(C.yellow), C.black, 2);
    // lightning arrow as in ISO 7010 W012
    p.shape(() => poly(g, [[13.2, 7], [9.2, 13.4], [12, 13.4], [10.6, 18.2], [15, 11.8], [12.2, 11.8]]), C.black, null);
  },
  electrocution(g, p) {
    p.shape(() => {
      for (const [x1, y1, x2, y2] of [[3, 6, 5.5, 7.5], [2.5, 12, 5.5, 12], [21, 15, 18.5, 14], [21.5, 20, 18.8, 18.5]]) {
        g.moveTo(x1, y1);
        g.lineTo(x2, y2);
      }
    }, null, C.orange, 1.5);
    p.shape(() => poly(g, [[14.5, 1.5], [5.5, 13.5], [11, 13.5], [9, 22.5], [19, 9.5], [13.2, 9.5]]), p.accent(C.yellow));
  },
  emergency(g, p) {
    p.shape(() => {
      for (const [x1, y1, x2, y2] of [[12, 0.8, 12, 2.6], [3, 4.5, 4.8, 6.3], [21, 4.5, 19.2, 6.3], [1, 11, 3, 11], [23, 11, 21, 11]]) {
        g.moveTo(x1, y1);
        g.lineTo(x2, y2);
      }
    }, null, C.orange, 1.6);
    p.shape(() => {
      g.moveTo(6, 17);
      g.lineTo(6, 11);
      g.quadraticCurveTo(6, 5, 12, 5);
      g.quadraticCurveTo(18, 5, 18, 11);
      g.lineTo(18, 17);
      g.closePath();
    }, p.accent(C.red));
    p.shape(() => {
      g.moveTo(9, 15);
      g.lineTo(9, 11);
      g.quadraticCurveTo(9, 8.5, 11, 8);
    }, null, C.white, 1.4);
    p.shape(() => rrect(g, 3.5, 17, 17, 4.5, 1), C.black);
  },

  // Fallback for ids without a pictogram: a generic parts box.
  [FALLBACK_ICON](g, p) {
    p.shape(() => poly(g, [[3, 9], [12, 5], [21, 9], [21, 19], [12, 22.5], [3, 19]]), p.accent("#bcaaa4"));
    p.shape(() => {
      g.moveTo(3, 9);
      g.lineTo(12, 12.5);
      g.lineTo(21, 9);
      g.moveTo(12, 12.5);
      g.lineTo(12, 22.5);
    }, null, OUTLINE, 1.4);
    p.text("?", 7.6, 19, 6, C.black);
  },
};

function ladderIcon(g, p, rails) {
  p.bar([[7, 22], [9.5, 2]], rails, 2.4);
  p.bar([[17, 22], [14.5, 2]], rails, 2.4);
  p.shape(() => {
    for (const y of [6, 10, 14, 18]) {
      const inset = (22 - y) / 8;
      g.moveTo(7.6 + inset * 0.6, y);
      g.lineTo(16.4 - inset * 0.6, y);
    }
  }, null, OUTLINE, 1.6);
}

function speaker(g, p) {
  p.shape(() => poly(g, [[2.5, 9], [6.5, 9], [12, 4], [12, 20], [6.5, 15], [2.5, 15]]), p.accent(C.ui));
}

/** Pictograms for the item ids of cases/pool.yaml. */
export const ITEM_ICON_IDS = Object.freeze([
  "arc_suit", "face_shield", "gloves_class0", "helmet", "boots", "fleece_jacket", "leather_gloves",
  "insulated_tools", "lv_tester", "hv_detector", "thermal_camera", "padlock_tag", "ct_shorting_link",
  "insulating_cover", "voltage_pen", "co2_extinguisher", "water_extinguisher", "metal_tape", "earthing_set",
  "grp_ladder", "fuse_tongs", "aluminium_ladder", "wooden_broom",
]);
/** Pictograms for HUD states and toggles. */
export const UI_ICON_IDS = Object.freeze([
  "view_first", "view_third", "sound_on", "sound_off", "pause", "inventory", "interact", "lives", "clock",
  "warning", "electrocution", "emergency",
]);
/** Every id with its own pictogram (the fallback is not listed). */
export const ICON_IDS = Object.freeze([...ITEM_ICON_IDS, ...UI_ICON_IDS]);

/** True if `id` has its own pictogram (otherwise drawIcon uses the fallback box). */
export function hasIcon(id) {
  return ICON_IDS.includes(id);
}

/**
 * Draw the pictogram `id` with its top-left corner at (x, y), `size` pixels square.
 * opts: {active = true (full colour; false = greyed outline), unsafe = false (red diagonal strike, for distractor
 * items), color (override the icon's main colour), dark = false (light outlines for dark backgrounds such as the
 * HUD panels), tile = false (rounded light backing square, for contrast on any background; use without dark)}. Unknown ids draw the fallback box, so a new pool item never breaks the HUD.
 */
export function drawIcon(ctx, id, x, y, size, opts = {}) {
  if (!ctx || !(size > 0) || !Number.isFinite(size)) return;
  const draw = Object.hasOwn(DRAW, id) ? DRAW[id] : DRAW[FALLBACK_ICON];
  const p = painter(ctx, opts);
  ctx.save();
  try {
    ctx.translate(x, y);
    ctx.scale(size / 24, size / 24);
    ctx.lineJoin = "round";
    ctx.lineCap = "round";
    if (opts.tile) {
      ctx.beginPath();
      rrect(ctx, 0, 0, 24, 24, 5);
      ctx.fillStyle = p.active ? "rgba(236, 239, 241, 0.95)" : "rgba(120, 144, 156, 0.15)";
      ctx.fill();
      if (opts.unsafe || !p.active) {
        ctx.strokeStyle = opts.unsafe ? STRIKE : GREY_LINE;
        ctx.lineWidth = 1;
        ctx.stroke();
      }
    }
    draw(ctx, p);
    if (opts.unsafe) {
      for (const [colour, w] of [
        ["#ffffff", 4.6],
        [STRIKE, 2.6],
      ]) {
        ctx.beginPath();
        ctx.moveTo(3.5, 3.5);
        ctx.lineTo(20.5, 20.5);
        ctx.strokeStyle = colour;
        ctx.lineWidth = w;
        ctx.stroke();
      }
    }
  } finally {
    ctx.restore();
  }
}

const urlCache = new Map();

/**
 * Data URL (PNG) of an icon for HTML overlays, e.g. `<img src=... width=size height=size>`. Rendered at
 * `size * opts.scale` pixels (default: the screen's devicePixelRatio) for crisp edges. Cached per id/size/state.
 * Returns null when no canvas with toDataURL exists (e.g. in Node or a worker).
 */
export function iconDataUrl(id, size, opts = {}) {
  const scale = opts.scale ?? globalThis.devicePixelRatio ?? 1;
  const key = JSON.stringify([id, size, scale, opts.active !== false, Boolean(opts.unsafe), opts.color ?? "", Boolean(opts.dark), Boolean(opts.tile)]);
  if (urlCache.has(key)) return urlCache.get(key);
  const px = Math.max(1, Math.round(size * scale));
  let canvas = null;
  if (typeof document !== "undefined" && document?.createElement) canvas = document.createElement("canvas");
  else if (typeof OffscreenCanvas !== "undefined") canvas = new OffscreenCanvas(px, px);
  if (!canvas || typeof canvas.toDataURL !== "function") return null; // OffscreenCanvas has no synchronous export
  canvas.width = px;
  canvas.height = px;
  const ctx = canvas.getContext("2d");
  if (!ctx) return null;
  drawIcon(ctx, id, 0, 0, px, opts);
  const url = canvas.toDataURL("image/png");
  urlCache.set(key, url);
  return url;
}
