// Erzeugt 32x32-Pixel-Icons der Legendären Waffen und ihrer je 3 Bruchstücke (PNG) plus Vorschau.
// Aufruf (aus dem Projektordner):
//   node Tools/gen_legendary_icons.js Assets/UI/Items/Legendary Docs/Legendaere_Waffen_Vorschau.png
//
// Jede Waffe wird aus einfachen Formen (Linien, Kreise, Polygone) gemalt. Jede Form gehört zu einem
// Bruchstück (0 = Kopf/Klinge, 1 = Mitte, 2 = Griff). Schattierung: Licht von oben links
// (Kante oben/links hell, unten/rechts dunkel), danach Umriss Neutral_1. Alle Farben sind
// Palettennamen aus Assets/Palette/Survivorgame_Palette.gpl – kein Dithering.
// Bruchstücke: Teile der fertigen Waffe mit gezackter Bruchkante; die Bruchkante glimmt in der
// Akzentfarbe der Waffe.
const fs = require('fs');
const path = require('path');
const zlib = require('zlib');

const outDir = process.argv[2] || 'Assets/UI/Items/Legendary';
const previewPath = process.argv[3] || 'Docs/Legendaere_Waffen_Vorschau.png';
fs.mkdirSync(outDir, { recursive: true });

// ─── Palette ────────────────────────────────────────────────────────────
const PAL = {};
for (const line of fs.readFileSync('Assets/Palette/Survivorgame_Palette.gpl', 'utf8').split(/\r?\n/)) {
  const p = line.trim().split(/\s+/);
  if (p.length >= 4 && /^\d+$/.test(p[0])) PAL[p[3]] = [+p[0], +p[1], +p[2]];
}
const C = n => { if (!PAL[n]) throw new Error('Palettenfarbe fehlt: ' + n); return PAL[n]; };
const OUTLINE = C('Neutral_1');

// Materialien: [dunkel, mittel, hell, Glanz]
const M = {
  gold:    ['Bernstein_1', 'Bernstein_2', 'Bernstein_4', 'Bernstein_5'],
  redLth:  ['Gefahr_1', 'Gefahr_2', 'Gefahr_3', 'Gefahr_3'],
  fire:    ['Feuer_1', 'Feuer_3', 'Feuer_4', 'Bernstein_5'],
  lthBrn:  ['Tiefbraun_1', 'Erde_1', 'Erde_2', 'Erde_3'],
  wood:    ['Erde_1', 'Erde_2', 'Erde_3', 'Erde_4'],
  stone:   ['Stein_1', 'Stein_2', 'Stein_3', 'Neutral_5'],
  iron:    ['Neutral_2', 'Neutral_3', 'Neutral_4', 'Neutral_5'],
  lava:    ['Feuer_2', 'Feuer_3', 'Bernstein_3', 'Bernstein_4'],
  deepBl:  ['Wasser_1', 'Wasser_2', 'Wasser_3', 'Wasser_4'],
  shell:   ['Haut_1', 'Haut_2', 'Haut_3', 'Haut_4'],
  silver:  ['Neutral_4', 'Neutral_5', 'Neutral_6', 'Neutral_7'],
  pearl:   ['Wind_1', 'Wind_3', 'Wind_4', 'Neutral_7'],
  water:   ['Wasser_3', 'Wasser_4', 'Wasser_5', 'Wasser_6'],
  windMtl: ['Kuehlgrau_3', 'Wind_1', 'Wind_3', 'Wind_4'],
  windLth: ['Kuehlgrau_1', 'Kuehlgrau_2', 'Kuehlgrau_3', 'Wind_1'],
  storm:   ['Wasser_2', 'Wasser_4', 'Wasser_6', 'Wind_4'],
  string:  ['Wind_4', 'Wind_4', 'Wind_4', 'Wind_4'],
  shaftTd: ['Tod_1', 'Tod_2', 'Neutral_3', 'Neutral_4'],
  wrapTd:  ['Tod_2', 'Tod_3', 'Tod_4', 'Tod_5'],
  bone:    ['Neutral_5', 'Neutral_6', 'Neutral_7', 'Neutral_7'],
  death:   ['Tod_3', 'Tod_4', 'Tod_5', 'Tod_6'],
};

// ─── Malen ──────────────────────────────────────────────────────────────
const N = 32;
function canvas() {
  return { mat: new Array(N * N).fill(null), shape: new Int32Array(N * N).fill(-1), part: new Int8Array(N * N).fill(-1), next: 0 };
}
function plot(cv, inside, mat, part) {
  const id = cv.next++;
  for (let y = 0; y < N; y++) for (let x = 0; x < N; x++)
    if (inside(x + 0.5, y + 0.5)) { const i = y * N + x; cv.mat[i] = mat; cv.shape[i] = id; cv.part[i] = part; }
}
function segDist(px, py, ax, ay, bx, by) {
  const dx = bx - ax, dy = by - ay, l2 = dx * dx + dy * dy;
  let t = l2 ? ((px - ax) * dx + (py - ay) * dy) / l2 : 0; t = Math.max(0, Math.min(1, t));
  return Math.hypot(px - ax - t * dx, py - ay - t * dy);
}
const line = (cv, a, b, w, mat, part) => plot(cv, (x, y) => segDist(x, y, a[0], a[1], b[0], b[1]) <= w / 2, mat, part);
const circle = (cv, c, r, mat, part) => plot(cv, (x, y) => Math.hypot(x - c[0], y - c[1]) <= r, mat, part);
function poly(cv, pts, mat, part) {
  plot(cv, (x, y) => {
    let inside = false;
    for (let i = 0, j = pts.length - 1; i < pts.length; j = i++) {
      const [xi, yi] = pts[i], [xj, yj] = pts[j];
      if ((yi > y) !== (yj > y) && x < (xj - xi) * (y - yi) / (yj - yi) + xi) inside = !inside;
    }
    return inside;
  }, mat, part);
}
const add = (a, b, s = 1) => [a[0] + b[0] * s, a[1] + b[1] * s];
const U = [Math.SQRT1_2, -Math.SQRT1_2];   // entlang der Diagonale nach oben rechts
const P = [Math.SQRT1_2, Math.SQRT1_2];    // quer dazu

// Schattierung: Licht von oben links
function shade(cv) {
  const px = new Array(N * N).fill(null);
  const sh = (x, y) => (x < 0 || y < 0 || x >= N || y >= N) ? -1 : cv.shape[y * N + x];
  for (let y = 0; y < N; y++) for (let x = 0; x < N; x++) {
    const i = y * N + x, s = cv.shape[i];
    if (s < 0) continue;
    const up = sh(x, y - 1) !== s, left = sh(x - 1, y) !== s, down = sh(x, y + 1) !== s, right = sh(x + 1, y) !== s;
    const tone = up && left ? 3 : (up || left) ? 2 : (down || right) ? 0 : 1;
    px[i] = C(M[cv.mat[i]][tone]);
  }
  return px;
}

function outline(px) {
  const out = px.slice();
  for (let y = 0; y < N; y++) for (let x = 0; x < N; x++) {
    if (px[y * N + x]) continue;
    const nb = [[1, 0], [-1, 0], [0, 1], [0, -1]].some(([dx, dy]) => {
      const nx = x + dx, ny = y + dy;
      return nx >= 0 && ny >= 0 && nx < N && ny < N && px[ny * N + nx];
    });
    if (nb) out[y * N + x] = OUTLINE;
  }
  return out;
}

function hash(x, y, s) {
  let h = (x * 374761393 + y * 668265263 + s * 1442695041) | 0;
  h = Math.imul(h ^ (h >>> 13), 1274126177); h ^= h >>> 16;
  return (h >>> 0) / 4294967295;
}

// Bruchstück k: eigene Pixel, gezackte Kante, glimmende Bruchlinie, zentriert
function fragment(cv, px, k, accent, seed) {
  const own = new Array(N * N).fill(null);
  const part = (x, y) => (x < 0 || y < 0 || x >= N || y >= N) ? -1 : cv.part[y * N + x];
  for (let y = 0; y < N; y++) for (let x = 0; x < N; x++) {
    const i = y * N + x;
    if (cv.part[i] !== k) continue;
    const atBreak = [[1, 0], [-1, 0], [0, 1], [0, -1]].some(([dx, dy]) => { const q = part(x + dx, y + dy); return q >= 0 && q !== k; });
    if (atBreak && hash(x, y, seed + k) < 0.45) continue;      // gezackt abbrechen
    own[i] = atBreak ? C(M[accent][2]) : px[i];
  }
  // zweite Reihe der Bruchkante leicht glimmen lassen
  for (let y = 0; y < N; y++) for (let x = 0; x < N; x++) {
    const i = y * N + x;
    if (!own[i] || own[i] === C(M[accent][2])) continue;
    const nearGap = [[1, 0], [-1, 0], [0, 1], [0, -1]].some(([dx, dy]) => {
      const nx = x + dx, ny = y + dy;
      return nx >= 0 && ny >= 0 && nx < N && ny < N && !own[ny * N + nx] && cv.part[ny * N + nx] >= 0;
    });
    if (nearGap) own[i] = C(M[accent][1]);
  }
  // zentrieren
  let x0 = N, y0 = N, x1 = -1, y1 = -1;
  for (let y = 0; y < N; y++) for (let x = 0; x < N; x++) if (own[y * N + x]) { x0 = Math.min(x0, x); y0 = Math.min(y0, y); x1 = Math.max(x1, x); y1 = Math.max(y1, y); }
  const ox = Math.floor((N - (x1 - x0 + 1)) / 2) - x0, oy = Math.floor((N - (y1 - y0 + 1)) / 2) - y0;
  const moved = new Array(N * N).fill(null);
  for (let y = y0; y <= y1; y++) for (let x = x0; x <= x1; x++) if (own[y * N + x]) moved[(y + oy) * N + x + ox] = own[y * N + x];
  return outline(moved);
}

// ─── Waffen ─────────────────────────────────────────────────────────────
const weapons = [
  {
    id: 'Vaelithra', accent: 'fire',
    draw(cv) {
      // Griff (2)
      line(cv, [4.5, 27.5], [9.5, 22.5], 2.6, 'redLth', 2);
      circle(cv, [4.2, 27.8], 1.9, 'gold', 2);
      // Schaft (1)
      line(cv, [9, 23], [13.2, 18.8], 2.0, 'gold', 2);
      line(cv, [13.2, 18.8], [19.5, 12.5], 2.0, 'gold', 1);
      circle(cv, [15.2, 16.8], 1.5, 'fire', 1);
      circle(cv, [19.3, 12.7], 2.1, 'gold', 1);
      // Sonnenkrone (0)
      const c = [22.6, 9.4];
      for (let k = 0; k < 8; k++) {
        const a = k * Math.PI / 4 + Math.PI / 8, d = [Math.cos(a), Math.sin(a)];
        line(cv, add(c, d, 4.0), add(c, d, 6.7), 1.5, 'gold', 0);
      }
      circle(cv, c, 4.5, 'gold', 0);
      circle(cv, c, 2.6, 'fire', 0);
    },
  },
  {
    id: 'Grollmund', accent: 'lava',
    draw(cv) {
      line(cv, [4.5, 27.5], [10, 22], 2.8, 'lthBrn', 2);
      circle(cv, [4.2, 27.8], 2.0, 'stone', 2);
      line(cv, [9.5, 22.5], [13.3, 18.7], 2.3, 'wood', 2);
      line(cv, [13.3, 18.7], [19, 13], 2.3, 'wood', 1);
      circle(cv, [15.4, 16.6], 1.7, 'iron', 1);
      const c = [21.6, 10.4];
      poly(cv, [add(add(c, P, 7.4), U, 4.2), add(add(c, P, 7.4), U, -4.2), add(add(c, P, -7.4), U, -4.2), add(add(c, P, -7.4), U, 4.2)], 'stone', 0);
      line(cv, add(c, P, -5.2), add(c, P, 5.2), 1.0, 'lava', 0);
      circle(cv, c, 1.6, 'lava', 0);
    },
  },
  {
    id: 'Nerys', accent: 'water',
    draw(cv) {
      line(cv, [4.5, 27.5], [9, 23], 2.6, 'deepBl', 2);
      circle(cv, [4.2, 27.8], 2.0, 'shell', 2);
      line(cv, [8.5, 23.5], [12.7, 19.3], 1.8, 'silver', 2);
      line(cv, [12.7, 19.3], [19, 13], 1.8, 'silver', 1);
      circle(cv, [15, 17], 1.4, 'pearl', 1);
      const c = [20, 12];
      const e1 = add(c, P, 5.4), e2 = add(c, P, -5.4);
      line(cv, e2, e1, 2.0, 'silver', 0);
      for (const [from, len] of [[c, 10.2], [e1, 6.6], [e2, 6.6]]) {
        const tip = add(from, U, len);
        line(cv, from, tip, 1.7, 'silver', 0);
        poly(cv, [add(tip, U, 2.3), add(tip, P, 1.6), add(tip, P, -1.6)], 'silver', 0);
      }
      circle(cv, c, 1.8, 'water', 0);
    },
  },
  {
    id: 'Himmelsriss', accent: 'storm',
    draw(cv) {
      const s0 = [7, 5], s1 = [26.5, 24.5], n = [Math.SQRT1_2, -Math.SQRT1_2];
      const at = t => add([s0[0] + (s1[0] - s0[0]) * t, s0[1] + (s1[1] - s0[1]) * t], n, 8.6 * Math.sin(Math.PI * t));
      const partOf = t => t < 0.38 ? 0 : t > 0.62 ? 2 : 1;
      // Sehne zuerst (liegt hinter dem Bogen)
      for (let i = 0; i < 8; i++) {
        const t0 = i / 8, t1 = (i + 1) / 8;
        const a = [s0[0] + (s1[0] - s0[0]) * t0, s0[1] + (s1[1] - s0[1]) * t0];
        const b = [s0[0] + (s1[0] - s0[0]) * t1, s0[1] + (s1[1] - s0[1]) * t1];
        line(cv, a, b, 0.9, 'string', -2); // Sehne: gerissen, gehört zu keinem Bruchstück
      }
      for (let i = 0; i < 14; i++) {
        const t0 = i / 14, t1 = (i + 1) / 14, tm = (t0 + t1) / 2;
        line(cv, at(t0), at(t1), 1.3 + 1.3 * Math.sin(Math.PI * tm), 'windMtl', partOf(tm));
      }
      circle(cv, at(0), 1.4, 'gold', 0);
      circle(cv, at(1), 1.4, 'gold', 2);
      line(cv, at(0.43), at(0.57), 3.3, 'windLth', 1);
      circle(cv, at(0.5), 1.7, 'storm', 1);
    },
  },
  {
    id: 'LetzteErnte', accent: 'death',
    draw(cv) {
      line(cv, [7.5, 28.5], [12.6, 19], 2.0, 'shaftTd', 2);
      line(cv, [8.4, 26.6], [11.2, 21.6], 2.8, 'wrapTd', 2);
      circle(cv, [7.4, 28.4], 2.0, 'bone', 2);
      line(cv, [12.6, 19], [20.6, 5], 2.0, 'shaftTd', 1);
      line(cv, [15, 14.2], [19, 16.6], 1.6, 'bone', 1);
      poly(cv, [[21, 4.4], [16, 2.4], [10, 2.7], [5, 4.9], [2.4, 8.6], [7, 7], [12, 5.6], [17, 5.9], [21.6, 7.2]], 'silver', 0);
      line(cv, [3.4, 8.0], [7, 6.8], 1.0, 'death', 0);
      line(cv, [7, 6.8], [12, 5.5], 1.0, 'death', 0);
      line(cv, [12, 5.5], [17, 5.8], 1.0, 'death', 0);
      circle(cv, [21, 5.6], 1.9, 'iron', 0);
      circle(cv, [21, 5.6], 1.0, 'death', 0);
    },
  },
];

// ─── PNG ────────────────────────────────────────────────────────────────
function crc32(buf) {
  let c, crc = 0xffffffff;
  for (let n = 0; n < buf.length; n++) {
    c = (crc ^ buf[n]) & 0xff;
    for (let k = 0; k < 8; k++) c = c & 1 ? 0xedb88320 ^ (c >>> 1) : c >>> 1;
    crc = (crc >>> 8) ^ c;
  }
  return (crc ^ 0xffffffff) >>> 0;
}
function png(w, h, rgba) {
  const chunk = (type, data) => {
    const len = Buffer.alloc(4); len.writeUInt32BE(data.length);
    const td = Buffer.concat([Buffer.from(type), data]);
    const crc = Buffer.alloc(4); crc.writeUInt32BE(crc32(td));
    return Buffer.concat([len, td, crc]);
  };
  const ihdr = Buffer.alloc(13);
  ihdr.writeUInt32BE(w, 0); ihdr.writeUInt32BE(h, 4); ihdr[8] = 8; ihdr[9] = 6;
  const raw = Buffer.alloc((w * 4 + 1) * h);
  for (let y = 0; y < h; y++) { raw[y * (w * 4 + 1)] = 0; Buffer.from(rgba.buffer, y * w * 4, w * 4).copy(raw, y * (w * 4 + 1) + 1); }
  return Buffer.concat([Buffer.from([137, 80, 78, 71, 13, 10, 26, 10]), chunk('IHDR', ihdr), chunk('IDAT', zlib.deflateSync(raw)), chunk('IEND', Buffer.alloc(0))]);
}
function toRgba(px) {
  const out = new Uint8Array(N * N * 4);
  px.forEach((c, i) => { if (c) { out[i * 4] = c[0]; out[i * 4 + 1] = c[1]; out[i * 4 + 2] = c[2]; out[i * 4 + 3] = 255; } });
  return out;
}

// ─── Ausgabe ────────────────────────────────────────────────────────────
const rows = [];
weapons.forEach((w, wi) => {
  const cv = canvas();
  w.draw(cv);
  const full = outline(shade(cv));
  fs.writeFileSync(path.join(outDir, `${w.id}.png`), png(N, N, toRgba(full)));
  const row = [full];
  for (let k = 0; k < 3; k++) {
    const frag = fragment(cv, shade(cv), k, w.accent, 17 + wi * 7);
    fs.writeFileSync(path.join(outDir, `${w.id}_Frag${k + 1}.png`), png(N, N, toRgba(frag)));
    row.push(frag);
  }
  rows.push(row);
});

// Vorschau: je Zeile Waffe | Bruchstück 1–3, 5-fach vergrößert
const S = 5, CELL = N * S + 16, W = CELL * 4 + 24, H = CELL * rows.length;
const prev = new Uint8Array(W * H * 4);
const bg = C('Kuehlgrau_1'), bg2 = C('Neutral_1');
for (let y = 0; y < H; y++) for (let x = 0; x < W; x++) {
  const c = x < CELL ? bg2 : bg, i = (y * W + x) * 4;
  prev[i] = c[0]; prev[i + 1] = c[1]; prev[i + 2] = c[2]; prev[i + 3] = 255;
}
rows.forEach((row, r) => row.forEach((px, col) => {
  const ox = col * CELL + 8 + (col > 0 ? 24 : 0), oy = r * CELL + 8;
  for (let y = 0; y < N * S; y++) for (let x = 0; x < N * S; x++) {
    const c = px[Math.floor(y / S) * N + Math.floor(x / S)];
    if (!c) continue;
    const i = ((oy + y) * W + ox + x) * 4;
    prev[i] = c[0]; prev[i + 1] = c[1]; prev[i + 2] = c[2];
  }
}));
fs.writeFileSync(previewPath, png(W, H, prev));
console.log('ok', weapons.length, 'Waffen,', weapons.length * 3, 'Bruchstücke →', outDir, '+', previewPath);
