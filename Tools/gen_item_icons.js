// Erzeugt 16x16-Pixel-Icons fuer alle Set-Teile (+ Heiltrank) als PNG.
// Aufruf: node gen_icons.js <ausgabeordner> <vorschau.png>
const fs = require('fs');
const path = require('path');
const zlib = require('zlib');

const outDir = process.argv[2];
const previewPath = process.argv[3];
fs.mkdirSync(outDir, { recursive: true });

// o=Kontur d=Schatten m=Basis l=Licht h=Glanz a=Akzent A=Akzent hell
const T = {
  Head: [
    "................",
    ".....oooooo.....",
    "...oohhllmmoo...",
    "..ohhllllmmmdo..",
    ".ohllllaalmmmdo.",
    ".ohlllaAAammmdo.",
    ".olllllaammmmdo.",
    ".ommmmmmmmmmddo.",
    ".oddddddddddddo.",
    ".omlooolloooddo.",
    ".omlmooloommddo.",
    ".omlmmolommmddo.",
    "..omlmolommddo..",
    "...oomoloomoo...",
    "......ooo.......",
    "................",
  ],
  Chest: [
    "................",
    "..ooo......ooo..",
    ".ohlmo....omddo.",
    ".ohllmooooomddo.",
    "ohllllmmmmmmmddo",
    "ohlllllaammmmddo",
    "ohllllaAAammmddo",
    ".ohlllaaaammddo.",
    ".ohllllaammmddo.",
    "..ollllmmmmddo..",
    "..ommmmmmmmddo..",
    "..oddddddddddo..",
    "..ollmmmmmmddo..",
    "..ommmmmmmmddo..",
    "...oooooooooo...",
    "................",
  ],
  Hands: [
    "................",
    "......oooo......",
    ".....ohlmdo.....",
    "..ooohlmmdooo...",
    ".ohlohlmmdolmo..",
    ".ohlohlmmdolmdo.",
    ".ohlohlmmdolmdo.",
    ".ohllhlmmmlmmdo.",
    "..ohlllmmmmmmdo.",
    "..ohllllammmdo..",
    "..ohlllaAammdo..",
    "...ollllmmmdo...",
    "...oddddddddo...",
    "...ohlmmmmddo...",
    "...oooooooooo...",
    "................",
  ],
  Feet: [
    "................",
    "....oooooo......",
    "....ohllmdo.....",
    "....ohlmmdo.....",
    "....ohlmmdo.....",
    "....oaAamdo.....",
    "....ohlmmdo.....",
    "....ohlmmddo....",
    "....ohlmmmddoo..",
    "...ohllmmmmmddo.",
    "..ohllllmmmmmddo",
    "..ohlllmmmmmmddo",
    "..oddddddddddddo",
    "..ooooooooooooo.",
    "................",
    "................",
  ],
  Potion: [
    "................",
    "......oooo......",
    "......ommo......",
    "......oddo......",
    ".......oo.......",
    "......ohlo......",
    ".....ohllmo.....",
    "....ohlmmmmo....",
    "...ohAAaaaaao...",
    "...ohAaaaaaao...",
    "...oAaaaaaaao...",
    "...oaaaaaaado...",
    "....oaaaaado....",
    ".....oooooo.....",
    "................",
    "................",
  ],
};

// Set-spezifische Verzierungen am Helm: [x, y, Zeichen]-Muster als ASCII mit Versatz
const HeadDeco = {
  Kharad: { x: 0, y: 1, rows: [   // Hoerner
    "oo............oo",
    "hho..........ohh",
    "ohho........ohho",
    ".ohho......ohho.",
  ] },
  Spiegelsee: { x: 6, y: 0, rows: [ // Flossenkamm
    ".oAo",
    "oAao",
  ] },
  Wind: { x: 11, y: 0, rows: [   // Feder
    "...oo",
    "..oAo",
    ".oAao",
    "oAao.",
    "oao..",
  ] },
  Asche: { x: 4, y: 9, rows: [    // gluehende Augen
    "AA..AA",
  ] },
  Koenigserbe: { x: 4, y: 0, rows: [ // Krone
    "o.o..o.o",
    "AoAooAoA",
    "aAaAAaAa",
  ] },
  Haendler: { x: 0, y: 6, rows: [  // breite Krempe
    "oooooooooooooooo",
    "ohllllllllmmmddo",
    "oooooooooooooooo",
  ] },
};

const P = {
  Kharad:      { o: "1E1812", d: "3A3024", m: "5A5040", l: "7A735A", h: "9E9878", a: "448866", A: "A8D4B0" },
  Spiegelsee:  { o: "05101A", d: "133A44", m: "1F6470", l: "2E97A6", h: "4FC4D4", a: "6FE3F0", A: "E6FAFC" },
  Wind:        { o: "0F2420", d: "1E3A33", m: "448866", l: "6FAE8A", h: "A8D4B0", a: "D6F5F2", A: "FFFFFF" },
  Asche:       { o: "140A22", d: "2E1747", m: "4F2878", l: "7A3DB0", h: "AA66DD", a: "DDB0FF", A: "E6FAFC" },
  Koenigserbe: { o: "2A0A10", d: "5E141E", m: "9E2228", l: "D9502E", h: "FF9A3C", a: "C9962E", A: "FFD166" },
  Haendler:    { o: "1E1812", d: "4A2A20", m: "8A5440", l: "C98B70", h: "F2C3A8", a: "C9962E", A: "FFCC44" },
  Potion:      { o: "05101A", d: "22384A", m: "3E5A6C", l: "6E8C9C", h: "E6FAFC", a: "9E2228", A: "D9502E" },
};

function hex(h) { return [parseInt(h.slice(0, 2), 16), parseInt(h.slice(2, 4), 16), parseInt(h.slice(4, 6), 16)]; }

function render(template, pal, deco) {
  const grid = template.map(r => { if (r.length !== 16) throw new Error("Zeile != 16: " + r); return r.split(''); });
  if (template.length !== 16) throw new Error("Hoehe != 16");
  if (deco) deco.rows.forEach((r, dy) => r.split('').forEach((c, dx) => { if (c !== '.') grid[deco.y + dy][deco.x + dx] = c; }));
  const px = new Uint8Array(16 * 16 * 4);
  for (let y = 0; y < 16; y++) for (let x = 0; x < 16; x++) {
    const c = grid[y][x]; const i = (y * 16 + x) * 4;
    if (c === '.') continue;
    const rgb = hex(pal[c]); px[i] = rgb[0]; px[i + 1] = rgb[1]; px[i + 2] = rgb[2]; px[i + 3] = 255;
  }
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

const sets = ["Kharad", "Spiegelsee", "Wind", "Asche", "Koenigserbe", "Haendler"];
const slots = ["Head", "Chest", "Hands", "Feet"];
const icons = [];
for (const s of sets) for (const slot of slots) {
  const px = render(T[slot], P[s], slot === "Head" ? HeadDeco[s] : null);
  fs.writeFileSync(path.join(outDir, `${s}_${slot}.png`), png(16, 16, px));
  icons.push(px);
}
const potion = render(T.Potion, P.Potion, null);
fs.writeFileSync(path.join(outDir, `Potion.png`), png(16, 16, potion));

// Vorschau: 4 Spalten x 7 Zeilen, 8-fach, auf dunklem Glas-Hintergrund
const S = 8, cell = 16 * S + 8, W = cell * 4, H = cell * 7;
const prev = new Uint8Array(W * H * 4);
for (let i = 0; i < W * H; i++) { prev[i * 4] = 8; prev[i * 4 + 1] = 23; prev[i * 4 + 2] = 31; prev[i * 4 + 3] = 255; }
[...icons, potion].forEach((px, n) => {
  const ox = (n % 4) * cell + 4, oy = Math.floor(n / 4) * cell + 4;
  for (let y = 0; y < 16 * S; y++) for (let x = 0; x < 16 * S; x++) {
    const si = (Math.floor(y / S) * 16 + Math.floor(x / S)) * 4;
    if (!px[si + 3]) continue;
    const di = ((oy + y) * W + ox + x) * 4;
    prev[di] = px[si]; prev[di + 1] = px[si + 1]; prev[di + 2] = px[si + 2];
  }
});
fs.writeFileSync(previewPath, png(W, H, prev));
console.log("ok", icons.length + 1, "Icons");

// ─── Schmuck, Gürtel und Materialien (Farben aus Assets/Palette/Survivorgame_Palette.gpl) ───
// Zusätzliche Zeichen: g = Edelstein dunkel (a/A = Edelstein mittel/hell)
const T2 = {
  Amulet: [
    "................",
    "..oo........oo..",
    "..olo......omo..",
    "...olo....omo...",
    "....olo..omo....",
    ".....oloomo.....",
    "......oooo......",
    ".....ohllmo.....",
    "....ohAAaamo....",
    "....olAaaago....",
    "....omaaggdo....",
    ".....omggdo.....",
    "......omdo......",
    ".......oo.......",
    "................",
    "................",
  ],
  Ring: [
    "................",
    "................",
    "......oooo......",
    ".....oAAago.....",
    ".....oaaggo.....",
    "......oooo......",
    "....oohllmoo....",
    "...ohl....mdo...",
    "..ohl......mdo..",
    "..ol........do..",
    "..ol........do..",
    "..ohl......mdo..",
    "...ohl....mdo...",
    "....oommddoo....",
    "......oooo......",
    "................",
  ],
  Belt: [
    "................",
    "................",
    "................",
    "................",
    "oooooooooooooooo",
    "ohhlllaaaaalllmo",
    "olllllaAdgallmmo",
    "ommmmmaAoogammdo",
    "ommmmmagddgammdo",
    "odddddaggggadddo",
    "oooooooooooooooo",
    "..........ommdo.",
    "..........oddo..",
    "...........oo...",
    "................",
    "................",
  ],
  Ore: [
    "................",
    "................",
    "................",
    "......oooo......",
    "....oohllmoo....",
    "...ohlAlmmmdo...",
    "..ohllllmAmmdo..",
    ".ohlAllmmmmmddo.",
    ".ollllmmmAmmddo.",
    ".olmmmmmmmmdddo.",
    ".ommAmmmmdddddo.",
    "..oddmmmddddoo..",
    "...ooddddddoo...",
    ".....oooooo.....",
    "................",
    "................",
  ],
  Crystal: [
    "................",
    ".......o........",
    "......oAo.......",
    "......oAlo......",
    ".....oAllo......",
    "..o..oAllmo.....",
    ".oAo.oAllmo.o...",
    ".oAlooAllmooAo..",
    ".oAlmoAlllmoAlo.",
    ".olllohllmmolmo.",
    "..olmolllmmolmo.",
    "..oommlmmmmdmdo.",
    "...oddmmmmdddo..",
    "....oooooooooo..",
    "................",
    "................",
  ],
  Stone: [
    "................",
    "................",
    "................",
    ".....oooooo.....",
    "...oohllmmmoo...",
    "..ohllAlmmmmdo..",
    ".ohllllAAmmmmdo.",
    ".ohlllmmmAmmmdo.",
    ".olllmmmmAAmmdo.",
    ".olAAmmmmmmAddo.",
    ".ommmAmmmmAdddo.",
    "..ommmAAAAdddo..",
    "...ooddddddoo...",
    ".....oooooo.....",
    "................",
    "................",
  ],
  Drop: [
    "................",
    ".......oo.......",
    "......ohlo......",
    "......ohlo......",
    ".....ohllmo.....",
    ".....ohllmo.....",
    "....ohAllmmo....",
    "...ohAAllmmmo...",
    "...ohAllmmmdo...",
    "..ohllllmmmmdo..",
    "..ohlllmmmmddo..",
    "..ollmmmmmmddo..",
    "...ommmmmdddo...",
    "....oodddddo....",
    "......oooo......",
    "................",
  ],
  Ash: [
    "................",
    "........A.......",
    ".......Aa.......",
    "......aA..A.....",
    ".......a.Aa.....",
    ".........a......",
    "................",
    "......oooo......",
    "....oohllmoo....",
    "...ohlllmmmdo...",
    "..ohllmmmmmddo..",
    ".ohllmmmmmmmddo.",
    "ohlmmmmmmmmmdddo",
    "oooooooooooooooo",
    "................",
    "................",
  ],
};

const O = "1B051C"; // Umriss Neutral_1
const GOLD   = { d: "A85B05", m: "CA7F08", l: "FDCA3A", h: "FFEC95" };
const SILVER = { d: "6A657D", m: "9D8B7D", l: "C9BCA7", h: "FCF3D9" };
const IRON   = { d: "393929", m: "55543E", l: "737058", h: "9D8B7D" };
const BONE   = { d: "9D8B7D", m: "C9BCA7", l: "CFAB77", h: "FCF3D9" };
const GEM = {
  amber: { g: "AD3202", a: "EA7105", A: "FE9730" },
  storm: { g: "1F348D", a: "2279DC", A: "86CAF4" },
  blood: { g: "58081B", a: "C50520", A: "FF9FA2" },
  iron:  { g: "393929", a: "737058", A: "C9BCA7" },
  wind:  { g: "7C97A3", a: "96B8C3", A: "D6EDEE" },
  death: { g: "480B61", a: "9B2F9D", A: "EEA2D4" },
  moon:  { g: "50667A", a: "B5D4DB", A: "FCF3D9" },
};
const pal2 = (metal, gem) => Object.assign({ o: O }, metal, gem);

// Dateiname → [Vorlage, Palette]
const extra = {
  // Amulette
  Amulet_Bernstein:  ["Amulet", pal2(GOLD, GEM.amber)],
  Amulet_Sturmauge:  ["Amulet", pal2(SILVER, GEM.storm)],
  Amulet_Blutstein:  ["Amulet", pal2(GOLD, GEM.blood)],
  // Ringe
  Ring_Eisen:        ["Ring", pal2(IRON, GEM.iron)],
  Ring_Boeen:        ["Ring", pal2(SILVER, GEM.wind)],
  Ring_Knochen:      ["Ring", pal2(BONE, GEM.death)],
  Ring_Siegel:       ["Ring", pal2(GOLD, GEM.blood)],
  Ring_Mondstein:    ["Ring", pal2(GOLD, GEM.moon)],
  // Gürtel: Riemen (d/m/l/h) + Schnalle (g/a/A)
  Belt_Leder:        ["Belt", { o: O, d: "5F3029", m: "814530", l: "9F5F3A", h: "BA8150", g: "55543E", a: "737058", A: "C9BCA7" }],
  Belt_Sturm:        ["Belt", { o: O, d: "161F30", m: "2E3E53", l: "50667A", h: "7C97A3", g: "6A657D", a: "C9BCA7", A: "FCF3D9" }],
  Belt_Wacht:        ["Belt", { o: O, d: "393929", m: "55543E", l: "737058", h: "9D8B7D", g: "A85B05", a: "FDCA3A", A: "FFEC95" }],
  // Materialien (kein Türkis: bleibt XP/Obelisken vorbehalten)
  Mat_Erz:           ["Ore",     { o: O, d: "393929", m: "55543E", l: "737058", h: "9D8B7D", A: "D6EDEE" }],
  Mat_Frostkristall: ["Crystal", { o: O, d: "1F348D", m: "2279DC", l: "45A2EC", h: "86CAF4", A: "D6EDEE" }],
  Mat_Glutstein:     ["Stone",   { o: O, d: "332039", m: "4E415B", l: "6A657D", h: "9D8B7D", A: "FE9730" }],
  Mat_Sumpfharz:     ["Drop",    { o: O, d: "A85B05", m: "CA7F08", l: "E7A203", h: "FFEC95", A: "FDCA3A" }],
  Mat_Wuestenglas:   ["Crystal", { o: O, d: "9F5F3A", m: "BA8150", l: "CFAB77", h: "FCF3D9", A: "FFEC95" }],
  Mat_Seelenasche:   ["Ash",     { o: O, d: "332039", m: "4E415B", l: "6A657D", h: "9D8B7D", a: "9B2F9D", A: "EEA2D4" }],
};

const extraIcons = [];
for (const [name, [tpl, pal]] of Object.entries(extra)) {
  const px = render(T2[tpl], pal, null);
  fs.writeFileSync(path.join(outDir, `${name}.png`), png(16, 16, px));
  extraIcons.push(px);
}

// Zweite Vorschau: 4 Spalten
const rows2 = Math.ceil(extraIcons.length / 4), W2 = cell * 4, H2 = cell * rows2;
const prev2 = new Uint8Array(W2 * H2 * 4);
for (let i = 0; i < W2 * H2; i++) { prev2[i * 4] = 8; prev2[i * 4 + 1] = 23; prev2[i * 4 + 2] = 31; prev2[i * 4 + 3] = 255; }
extraIcons.forEach((px, n) => {
  const ox = (n % 4) * cell + 4, oy = Math.floor(n / 4) * cell + 4;
  for (let y = 0; y < 16 * S; y++) for (let x = 0; x < 16 * S; x++) {
    const si = (Math.floor(y / S) * 16 + Math.floor(x / S)) * 4;
    if (!px[si + 3]) continue;
    const di = ((oy + y) * W2 + ox + x) * 4;
    prev2[di] = px[si]; prev2[di + 1] = px[si + 1]; prev2[di + 2] = px[si + 2];
  }
});
fs.writeFileSync(previewPath.replace(/\.png$/, "_extra.png"), png(W2, H2, prev2));
console.log("ok", extraIcons.length, "Zusatz-Icons");
