// Erzeugt 16x16-Pixel-Icons fuer die Ruestung ohne Set (Kopf, Brust, Haende, Fuesse) und die
// veredelten Materialien. Nur Farben aus Assets/Palette/Survivorgame_Palette.gpl, kein Dithering.
// Ueberschreibt keine Set-/Schmuck-Icons (die kommen aus gen_item_icons.js).
// Aufruf: node gen_item_icons_armor.js <ausgabeordner> <vorschau.png>
const fs = require('fs');
const path = require('path');
const zlib = require('zlib');

const outDir = process.argv[2];
const previewPath = process.argv[3];
fs.mkdirSync(outDir, { recursive: true });

// o=Kontur d=Schatten m=Basis l=Licht h=Glanz a=Akzent A=Akzent hell
const T = {
  Helm: [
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
  Cap: [
    "................",
    "................",
    "................",
    "......oooo......",
    "....oohllmoo....",
    "...ohlllllmdo...",
    "..ohllaaallmdo..",
    "..ohlaAAalmmdo..",
    "..olllaaallmdo..",
    ".ooommmmmmmdooo.",
    "ohllllllllmmmddo",
    "oddddddddddddddo",
    ".oooooooooooooo.",
    "................",
    "................",
    "................",
  ],
  Hood: [
    "................",
    "......oooo......",
    ".....ohllmo.....",
    "....ohllllmo....",
    "...ohlllllmmo...",
    "..ohlllllmmmdo..",
    "..ohlloooommdo..",
    ".ohlloddddommdo.",
    ".ohlod.AA.domdo.",
    ".ohlod....domdo.",
    ".ohlodd..ddommdo",
    ".ohllooooooommdo",
    ".ohlllaAalmmmddo",
    "..oommmmmmmddoo.",
    "....oooooooo....",
    "................",
  ],
  Scout: [
    "................",
    "................",
    ".....oooooo.....",
    "...oohhllmmoo...",
    "..ohhllllmmmdo..",
    ".ohllllllmmmmdo.",
    ".olllllmmmmmmdo.",
    "oooooooooooooooo",
    "oAAaoaoooAAaoaoo",
    "oAaaooo.oAaaoodo",
    ".oooommmooooomdo",
    ".omlllmmmmmmmddo",
    "..omllmmmmmmddo.",
    "...oommmmmddoo..",
    ".....oooooo.....",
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
  Robe: [
    "................",
    "....ooo..ooo....",
    "...ohlmooomdo...",
    "..ohllmaamdddo..",
    ".ohlllmaAmmmddo.",
    ".ohlllmaammmddo.",
    ".oolllmaammmdoo.",
    "..olllmaammmdo..",
    "..oddddaadddddo.",
    "..olllmaammmmdo.",
    ".ohlllmaammmmddo",
    ".ohlllmaammmmddo",
    "ohllllmaammmmmdo",
    "ohlllmmaammmmmdo",
    "oooooooooooooooo",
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
  // ─── Veredelte Materialien ───
  Ingot: [
    "................",
    "................",
    "............A...",
    "...........AhA..",
    "............A...",
    "....oooooooooo..",
    "...ohhllllllmdo.",
    "..ohllllllllmddo",
    ".oooooooooooodo.",
    ".ohlllllllllmdo.",
    ".olllllllllmmdo.",
    ".ommmmmmmmmmddo.",
    ".oddddddddddddo.",
    ".oooooooooooooo.",
    "................",
    "................",
  ],
  Gem: [
    "................",
    "................",
    "....oooooooo....",
    "...ohhAAllmmo...",
    "..ohAAhllllmdo..",
    ".ohhhhllllmmmdo.",
    ".oooooooooooooo.",
    ".ohlllAllmmmmdo.",
    "..ohllAlmmmmdo..",
    "...ohlAlmmmdo...",
    "....ohAlmmdo....",
    ".....ohlmdo.....",
    "......ohdo......",
    ".......oo.......",
    "................",
    "................",
  ],
  Core: [
    "................",
    "................",
    ".....oooooo.....",
    "...oohhllmmoo...",
    "..ohhlaaaalmdo..",
    "..ohlaAAAaamdo..",
    ".ohlaAAhAAaamdo.",
    ".ohlaAhhhAaamdo.",
    ".ohlaAAhAAaamdo.",
    ".ohllaAAAaammdo.",
    "..ollaaaaammdo..",
    "..ommmmmmmmddo..",
    "...oodddddddo...",
    ".....oooooo.....",
    "................",
    "................",
  ],
  Shard: [
    "................",
    ".......oo.......",
    "......ohAo......",
    "......ohAo......",
    ".....ohhAlo.....",
    ".....ohAAlo.....",
    "....ohhAAllo....",
    "....ohAAAlmo....",
    "...ohhAAAllmo...",
    "...ohAAAAlmmo...",
    "....ohAAAlmo....",
    "....ohAAllmo....",
    ".....ohAlmo.....",
    "......ohlo......",
    ".......oo.......",
    "................",
  ],
};

const O = "1B051C"; // Umriss Neutral_1
// Palette (Assets/Palette/Survivorgame_Palette.gpl)
const LEATHER = { d: "5F3029", m: "814530", l: "9F5F3A", h: "BA8150" };       // Erde_1–4
const IRON    = { d: "393929", m: "55543E", l: "737058", h: "9D8B7D" };       // Stein, Neutral_5
const STEEL   = { d: "50667A", m: "7C97A3", l: "96B8C3", h: "D6EDEE" };       // Kuehlgrau_3, Wind
const CLOTH_B = { d: "1C1E5D", m: "1F348D", l: "1A51BD", h: "2279DC" };       // Wasser_1–4
const CLOTH_D = { d: "250A3B", m: "480B61", l: "711883", h: "9B2F9D" };       // Tod_1–4
const SAND    = { d: "9F5F3A", m: "BA8150", l: "CFAB77", h: "FCF3D9" };       // Erde_3–5, Neutral_7
const SCALE   = { d: "58081B", m: "8E0122", l: "C50520", h: "FF9FA2" };       // Gefahr
const FROST   = { d: "1F348D", m: "2279DC", l: "45A2EC", h: "86CAF4" };       // Wasser

const acc = (a, A) => ({ a, A });
const pal = (base, accent) => Object.assign({ o: O }, base, accent);

// Dateiname → [Vorlage, Palette]
const icons = {
  Head_Lederkappe:  ["Cap",   pal(LEATHER, acc("55543E", "9D8B7D"))],
  Head_Eisenhelm:   ["Helm",  pal(IRON,    acc("737058", "C9BCA7"))],
  Head_Kapuze:      ["Hood",  pal(CLOTH_D, acc("C95BBA", "EEA2D4"))],
  Head_Spaeher:     ["Scout", pal(SAND,    acc("45A2EC", "86CAF4"))],
  Chest_Wams:       ["Chest", pal(LEATHER, acc("BA8150", "CFAB77"))],
  Chest_Kettenhemd: ["Chest", pal(STEEL,   acc("737058", "FCF3D9"))],
  Chest_Robe:       ["Robe",  pal(CLOTH_B, acc("CA7F08", "FDCA3A"))],
  Chest_Schuppen:   ["Chest", pal(SCALE,   acc("EA7105", "FE9730"))],
  Hands_Leder:      ["Hands", pal(LEATHER, acc("CFAB77", "FCF3D9"))],
  Hands_Eisen:      ["Hands", pal(IRON,    acc("9D8B7D", "D6EDEE"))],
  Hands_Runen:      ["Hands", pal(CLOTH_D, acc("0DBBC0", "A6F7EB"))],
  Feet_Wander:      ["Feet",  pal(LEATHER, acc("55543E", "9D8B7D"))],
  Feet_Leicht:      ["Feet",  pal(SAND,    acc("96B8C3", "D6EDEE"))],
  Feet_Eisen:       ["Feet",  pal(IRON,    acc("CA7F08", "FDCA3A"))],
  Feet_Sturm:       ["Feet",  pal(FROST,   acc("B5D4DB", "FCF3D9"))],
  // Veredelte Materialien
  Mat_Sternenstahl:   ["Ingot", { o: O, d: "2E3E53", m: "50667A", l: "96B8C3", h: "D6EDEE", A: "FFEC95" }],
  Mat_Eisherz:        ["Gem",   { o: O, d: "1C1E5D", m: "1A51BD", l: "45A2EC", h: "86CAF4", A: "D6EDEE" }],
  Mat_Flammenkern:    ["Core",  { o: O, d: "332039", m: "4E415B", l: "6A657D", h: "9D8B7D", a: "CB5204", A: "FE9730" }],
  Mat_Bernsteinkern:  ["Core",  { o: O, d: "A85B05", m: "CA7F08", l: "E7A203", h: "FFEC95", a: "EA7105", A: "FDCA3A" }],
  Mat_Sturmglas:      ["Shard", { o: O, d: "50667A", m: "7C97A3", l: "B5D4DB", h: "FCF3D9", A: "D6EDEE" }],
  Mat_Seelenkristall: ["Gem",   { o: O, d: "250A3B", m: "711883", l: "C95BBA", h: "EEA2D4", A: "FCF3D9" }],
};

function hex(h) { return [parseInt(h.slice(0, 2), 16), parseInt(h.slice(2, 4), 16), parseInt(h.slice(4, 6), 16)]; }

function render(template, p) {
  if (template.length !== 16) throw new Error("Hoehe != 16");
  const px = new Uint8Array(16 * 16 * 4);
  template.forEach((row, y) => {
    if (row.length !== 16) throw new Error("Zeile != 16: " + row);
    row.split('').forEach((c, x) => {
      if (c === '.') return;
      if (!p[c]) throw new Error("Farbe fehlt: " + c);
      const rgb = hex(p[c]); const i = (y * 16 + x) * 4;
      px[i] = rgb[0]; px[i + 1] = rgb[1]; px[i + 2] = rgb[2]; px[i + 3] = 255;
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
for (const [name, [tpl, p]] of Object.entries(icons)) {
  const px = render(T[tpl], p);
  fs.writeFileSync(path.join(outDir, `${name}.png`), png(16, 16, px));
  all.push(px);
}

// Vorschau: 4 Spalten, 8-fach, auf dunklem Hintergrund
const S = 8, cell = 16 * S + 8, cols = 4, rows = Math.ceil(all.length / cols), W = cell * cols, H = cell * rows;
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
