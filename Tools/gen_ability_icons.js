// Erzeugt die 16x16-Pixel-Icons aller Faehigkeiten (Dateiname = Ability.Id) nach Assets/UI/Abilities.
// Einheitlich je Charakter: eigene Rahmenform und Farben aus der Charakterpalette, darin ein 10x10-Motiv.
// Nur Farben aus Assets/Palette/Survivorgame_Palette.gpl, kein Dithering.
// Aufruf: node gen_ability_icons.js <ausgabeordner> <vorschau.png>
const fs = require('fs');
const path = require('path');
const zlib = require('zlib');

const outDir = process.argv[2];
const previewPath = process.argv[3];
fs.mkdirSync(outDir, { recursive: true });

const O = "1B051C"; // Umriss Neutral_1
// Charakterstil: Rahmenform, Rand, Hintergrund und Motivfarben 1 (dunkel) – 4 (hell); 5/6 = Blut (Gefahr)
const STYLE = {
  Esmeralda: { shape: "round",   rim: "E7A203", bg: "58081B", c: ["AD3202", "EA7105", "FDCA3A", "FFEC95"] },
  Rusk:      { shape: "chamfer", rim: "737058", bg: "221810", c: ["814530", "9F5F3A", "CFAB77", "C9BCA7"] },
  Thalira:   { shape: "circle",  rim: "45A2EC", bg: "1C1E5D", c: ["1A51BD", "2279DC", "86CAF4", "D6EDEE"] },
  Vehyr:     { shape: "square",  rim: "B5D4DB", bg: "2E3E53", c: ["50667A", "7C97A3", "B5D4DB", "FCF3D9"] },
  Morvaine:  { shape: "tomb",    rim: "9B2F9D", bg: "250A3B", c: ["711883", "C95BBA", "EEA2D4", "D6EDEE"] },
};
const BLOOD = { 5: "C50520", 6: "FF9FA2" };

// Motive: 10x10, '.' = Hintergrund, 1–4 = Motivfarben des Charakters, 0 = Umriss, 5/6 = Blut
const G = {
  // ── Esmeralda (Feuer) ──
  esm_feuerball: ["..........", "......222.", ".....23432", "....234443", "...1233432", "..12.2332.", ".12...22..", "12........", "1.........", ".........."],
  esm_funkenregen: ["..3....4..", "..2..3.3..", "..1..2.2.3", ".4...1.1.2", ".3.4.....1", ".2.3..4...", ".1.2..3.4.", "...1..2.3.", "......1.2.", "........1."],
  esm_kronenflammen: ["..........", ".3...4...3", ".43.343.43", ".32.323.32", ".222222222", ".244424442", ".222222222", ".111111111", "..........", ".........."],
  esm_phoenixfeder: ["........3.", ".......343", "......3432", ".....3432.", "....3432..", "...3432...", "..2432....", "..222.....", ".1........", "1........."],
  esm_flammenatem: ["..........", ".....2.3..", "11..23.34.", "1223334434", "1234444443", "1223334434", "11..23.34.", ".....2.3..", "..........", ".........."],
  esm_glutsaat: ["..........", "...3...4..", "..343.343.", "...2...3..", "..........", ".4....3...", "343..343..", ".2....2...", "1111111111", ".........."],
  esm_erbe: ["....4.....", "...343....", "...333....", "....2.....", ".1111111..", "..12221...", ".1222221..", ".1233321..", "..12221...", "...111...."],
  // ── Rusk (Erde) ──
  rusk_steinwurf: ["..........", "......222.", ".....23342", "4...233432", "....222332", "44..122221", ".....1221.", "4.........", "..........", ".........."],
  rusk_erdstampfer: ["...2222...", "...2332...", "...2332...", "..233332..", "..222222..", "4..1111..4", ".4......4.", "1111111111", "2.2.22.2.2", ".........."],
  rusk_steinwall: ["..........", "3332333233", "2221222122", "1111111111", "3233323332", "2122212221", "1111111111", "3332333233", "2221222122", "1111111111"],
  rusk_fels: ["...1111...", "..123321..", ".12344321.", ".12343321.", ".12333221.", ".12232221.", "..122221..", "...1111...", "2.2.2.2.2.", ".........."],
  rusk_dornen: ["....4.....", ".4.222.4..", "..23332...", ".2334332..", "423333324.", ".2333332..", "..23332...", ".4.222.4..", "....4.....", ".........."],
  rusk_ruf: ["..........", "3........3", "43......34", "443....344", "43......34", "3........3", "..........", "1111..1111", "2221..1222", "...1111..."],
  rusk_erzader: ["......4...", "..4..343..", ".343.343..", ".343.343.4", ".342.34234", ".242.24234", ".242.24223", "1111111111", "1212121212", ".........."],
  rusk_herausforderung: ["....44....", "....33....", "3...33...3", ".3..33..3.", "3...33...3", "....22....", "..........", "....44....", "....33....", ".........."],
  // ── Thalira (Wasser) ──
  tha_wasserkugel: ["..........", "...2222...", "..234432..", ".23344432.", ".23333332.", ".22333322.", "..122221..", "...1111...", "..........", ".........."],
  tha_welle: ["..........", ".....333..", "...334443.", "..342..34.", ".342....3.", "3422......", "2222222222", "1111111111", "..........", ".........."],
  tha_quelle: ["....44....", "....44....", "..444444..", "..444444..", "....44....", "....44....", "3..2..2..3", ".33222233.", "1111111111", ".11111111."],
  tha_strudel: ["..222222..", ".2......2.", "2..3333..2", "2.3....3.2", "2.3.44.3.2", "2.3..4.3.2", "2..333..2.", ".2.....2..", "..22222...", ".........."],
  tha_spiegelbild: ["..44...33.", "..44...33.", ".4444.3333", ".4444.3333", "..44...33.", ".4..4.3..3", ".4..4.3..3", "..........", "1111111111", ".2.2.2.2.2"],
  tha_regen: ["...333....", ".33444333.", "3444444443", "3333333333", "..........", ".2..2..2..", "..2..2..2.", ".1..1..1..", "..1..1..1.", ".........."],
  tha_traenen: ["....3.....", "....3.....", "...343....", "...343....", "..34432...", "..34332...", "..23322...", "...222....", "..........", ".3......3."],
  // ── Vehyr (Wind) ──
  veh_windpfeil: ["..........", "..........", "3.3....4..", ".3.3...44.", "2222222444", ".3.3...44.", "3.3....4..", "..........", "..........", ".........."],
  veh_klingenwind: ["......3444", "....344...", "...34.....", "..34...344", ".34...34..", "34...34...", "3...34....", "...34.....", "..34......", ".........."],
  veh_schleppe: ["..........", "..222334..", "..........", "2223334444", "..........", ".2233344..", "..........", "...22334..", "..........", ".........."],
  veh_zyklon: ["3444444443", ".33333333.", "..333333..", "..22222...", "...2222...", "...222....", "....22....", "....2.....", ".....1....", "....1....."],
  veh_scherenschnitt: ["3.......3.", ".3.....3..", "..3...3...", "...3.3....", "....4.....", "...2.2....", "..2...2...", ".222.222..", "2..2.2..2.", ".22...22.."],
  veh_boeenschild: ["...3333...", ".33....33.", "3..2222..3", "3.2....2.3", "3.2.44.2.3", "3.2.44.2.3", "3.2....2.3", "3..2222..3", ".33....33.", "...3333..."],
  veh_falkenauge: ["..........", "...3333...", ".33....33.", "3...22...3", "3..2412..3", "3...22...3", ".33....33.", "...3333...", "..........", ".........."],
  // ── Morvaine (Seelen) ──
  mor_seelenfunke: ["....4.....", "...343....", "..34443...", "..34443...", "...343....", "..2.2.2...", ".2..2..2..", "....1.....", "...1......", ".........."],
  mor_seelenernte: ["..333333..", ".33444433.", ".34444443.", ".31144113.", ".31144113.", ".33344333.", "..334433..", "..343434..", "...2222...", ".........."],
  mor_grabeskaelte: ["....44....", ".3......3.", "..........", "4...22...4", "4..2112..4", "...2112...", "..........", ".3......3.", "....44....", ".........."],
  mor_knochenspeer: [".........4", "........43", ".......43.", "......43..", ".....43...", "....43....", "...43.....", ".343......", "343.......", ".3........"],
  mor_totenglocke: ["....33....", "...3443...", "..344443..", "..344443..", "..344443..", ".34444443.", "3333333333", "....22....", "..........", ".........."],
  mor_blutpakt: ["....5.....", "....5.....", "...565....", "...555....", "..55655...", "..55555...", "..15551...", "...111....", "..........", ".........."],
  mor_steine: ["..........", ".333......", "34443.....", "34143.333.", "3444334443", "3444334143", "3444334443", "1111111111", "1212121212", ".........."],
};

const CHAR = { esm: "Esmeralda", rusk: "Rusk", tha: "Thalira", veh: "Vehyr", mor: "Morvaine" };

function inShape(shape, x, y) {
  const cx = 7.5, cy = 7.5, dx = x - cx, dy = y - cy;
  switch (shape) {
    case "round":   { const r = 3, ix = Math.max(0, Math.abs(dx) - (7.5 - r)), iy = Math.max(0, Math.abs(dy) - (7.5 - r)); return ix * ix + iy * iy <= r * r + 0.5; }
    case "chamfer": return Math.abs(dx) + Math.abs(dy) <= 11.5;
    case "circle":  return dx * dx + dy * dy <= 7.9 * 7.9;
    case "square":  return true;
    case "tomb":    return y >= 7 ? true : dx * dx + dy * dy <= 7.9 * 7.9;
  }
}

function hex(h) { return [parseInt(h.slice(0, 2), 16), parseInt(h.slice(2, 4), 16), parseInt(h.slice(4, 6), 16)]; }

function render(id) {
  const st = STYLE[CHAR[id.split('_')[0]]];
  if (!st) throw new Error("Kein Stil fuer " + id);
  const glyph = G[id];
  if (glyph.length !== 10) throw new Error(id + ": Hoehe != 10");
  const grid = [];
  for (let y = 0; y < 16; y++) { grid.push([]); for (let x = 0; x < 16; x++) grid[y].push(inShape(st.shape, x, y)); }
  const inside = (x, y) => x >= 0 && y >= 0 && x < 16 && y < 16 && grid[y][x];
  const px = new Uint8Array(16 * 16 * 4);
  const put = (x, y, h) => { const c = hex(h), i = (y * 16 + x) * 4; px[i] = c[0]; px[i + 1] = c[1]; px[i + 2] = c[2]; px[i + 3] = 255; };
  for (let y = 0; y < 16; y++) for (let x = 0; x < 16; x++) {
    if (!grid[y][x]) continue;
    const edge = !inside(x - 1, y) || !inside(x + 1, y) || !inside(x, y - 1) || !inside(x, y + 1);
    const rim = !edge && (!inside(x - 2, y) || !inside(x + 2, y) || !inside(x, y - 2) || !inside(x, y + 2));
    put(x, y, edge ? O : rim ? st.rim : st.bg);
  }
  glyph.forEach((row, gy) => {
    if (row.length !== 10) throw new Error(id + ": Zeile != 10: " + row);
    row.split('').forEach((ch, gx) => {
      if (ch === '.') return;
      const h = ch === '0' ? O : BLOOD[ch] || st.c[Number(ch) - 1];
      if (!h) throw new Error(id + ": Farbe fehlt " + ch);
      put(gx + 3, gy + 3, h);
    });
  });
  return px;
}
function crc32(buf) {
  let c, crc = 0xFFFFFFFF;
  for (let n = 0; n < buf.length; n++) {
    c = (crc ^ buf[n]) & 0xFF;
    for (let k = 0; k < 8; k++) c = c & 1 ? 0xEDB88320 ^ (c >>> 1) : c >>> 1;
    crc = (crc >>> 8) ^ c;
  }
  return (crc ^ 0xFFFFFFFF) >>> 0;
}
function chunk(type, data) {
  const len = Buffer.alloc(4); len.writeUInt32BE(data.length);
  const td = Buffer.concat([Buffer.from(type), data]);
  const crc = Buffer.alloc(4); crc.writeUInt32BE(crc32(td));
  return Buffer.concat([len, td, crc]);
}
function png(w, h, rgba) {
  const raw = Buffer.alloc((w * 4 + 1) * h);
  for (let y = 0; y < h; y++) { raw[y * (w * 4 + 1)] = 0; Buffer.from(rgba.buffer, y * w * 4, w * 4).copy(raw, y * (w * 4 + 1) + 1); }
  const ihdr = Buffer.alloc(13); ihdr.writeUInt32BE(w, 0); ihdr.writeUInt32BE(h, 4); ihdr[8] = 8; ihdr[9] = 6;
  return Buffer.concat([Buffer.from([137, 80, 78, 71, 13, 10, 26, 10]), chunk('IHDR', ihdr), chunk('IDAT', zlib.deflateSync(raw)), chunk('IEND', Buffer.alloc(0))]);
}

const all = [];
for (const id of Object.keys(G)) {
  const px = render(id);
  fs.writeFileSync(path.join(outDir, `${id}.png`), png(16, 16, px));
  all.push(px);
}
// Vorschau: 4 Spalten, 8-fach, auf dunklem Hintergrund
const S = 8, cell = 16 * S + 8, cols = 8, rows = Math.ceil(all.length / cols), W = cell * cols, H = cell * rows;
const prev = new Uint8Array(W * H * 4);
for (let i = 0; i < W * H; i++) { prev[i * 4] = 8; prev[i * 4 + 1] = 23; prev[i * 4 + 2] = 31; prev[i * 4 + 3] = 255; }
all.forEach((px, n) => {
  const ox = (n % cols) * cell + 4, oy = Math.floor(n / cols) * cell + 4;
  for (let y = 0; y < 16 * S; y++) for (let x = 0; x < 16 * S; x++) {
    const si = (Math.floor(y / S) * 16 + Math.floor(x / S)) * 4;
    if (!px[si + 3]) continue;
    const di = ((oy + y) * W + ox + x) * 4;
    prev[di] = px[si]; prev[di + 1] = px[si + 1]; prev[di + 2] = px[si + 2];
  }
});
fs.writeFileSync(previewPath, png(W, H, prev));
console.log("ok", all.length, "Icons");
