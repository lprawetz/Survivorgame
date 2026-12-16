// Erzeugt die 16x16-Pixel-Icons der Unique-Gegenstaende (Dateiname = Item-Id, siehe ItemCatalog.AddUniques).
// Nur Farben aus Assets/Palette/Survivorgame_Palette.gpl, kein Dithering.
// Aufruf: node gen_unique_icons.js <ausgabeordner> <vorschau.png>
const fs = require('fs');
const path = require('path');
const zlib = require('zlib');

const outDir = process.argv[2];
const previewPath = process.argv[3];
fs.mkdirSync(outDir, { recursive: true });

// o=Kontur d=Schatten m=Basis l=Licht h=Glanz a/A=Akzent (dunkel/hell) b/B=zweiter Akzent
const T = {
  // Krone des Bettlerkoenigs: Krone aus geflickten Lumpen mit Seelenstein
  Crown: [
    "................",
    "................",
    ".o.....oo.....o.",
    "oao...oaao...oao",
    "ohlo..ohlo..ohmo",
    "ohllmoohllmoohmo",
    "ohlllmmhllmmmhmo",
    "oooooooooooooooo",
    "ohlbbhlAAlhbbmdo",
    "ohlbbhaAAamhbbdo",
    "ommmmmmaammmmddo",
    "oddddddddddddddo",
    "..od..od..do.do.",
    "...o...o...o..o.",
    "................",
    "................",
  ],
  // Haut des Steinvaters: Brustpanzer aus Felsplatten, Risse gluehen
  StoneChest: [
    "................",
    "..oooo....oooo..",
    ".ohhlmo..ohlmdo.",
    ".ohllmooooolmdo.",
    ".ohllllhhllmmdo.",
    ".ohlallllllmmdo.",
    ".ohlAalllammmdo.",
    ".ohllaollaAmmdo.",
    ".oooooooooooooo.",
    ".ohlllmooAllmdo.",
    ".ohllammoallmdo.",
    ".ohlAamlolalmdo.",
    ".ommmmmmmmmmddo.",
    "..oddddddddddo..",
    "...oooooooooo...",
    "................",
  ],
  // Gluetfaeuste: Panzerhandschuh mit gluehenden Knoecheln und Glutband
  Gauntlet: [
    "................",
    "....oooooo......",
    "...ohAhAhAo.....",
    "..ohaAaAaAao....",
    "..ohlllllllmo...",
    "..ohllllllmmoo..",
    "..ohlllllmmohmo.",
    "..ohllllmmmmhmo.",
    "..ohlllmmmmmmdo.",
    "...ohllmmmmmdo..",
    "...oooooooooo...",
    "...oaAaAaAaAo...",
    "...ommmmmmmmdo..",
    "...odddddddddo..",
    "....ooooooooo...",
    "................",
  ],
  // Schritte des Nachtwinds: nachtblauer Stiefel, Windschlieren
  WindBoot: [
    "................",
    "................",
    "....oooooo......",
    "....ohllmo...A..",
    "....ohllmo..AA..",
    "....ohllmdo...A.",
    "....ohllmdo.....",
    ".A..ohlllmo.....",
    "AA..ohlllmdooo..",
    "....ohllllmmmdo.",
    "...ohlllllmmmmdo",
    "...ohlaaaalllmdo",
    "...ommmmmmmmmmdo",
    "...ooooooooooooo",
    ".AA..a.AAa......",
    "................",
  ],
  // Mondsichel: Silberring mit Mondsichel
  MoonRing: [
    "................",
    "........ooo.....",
    "......ooAAo.....",
    ".....oAAoo......",
    ".....oAao.......",
    ".....oAao.......",
    ".....oAAoo......",
    "......ooAAo.....",
    "....ooooooooo...",
    "...oohhllmmdoo..",
    "..ohoo.....oodo.",
    "..oho.......odo.",
    "..ohoo.....oodo.",
    "...oodddddddoo..",
    ".....ooooooo....",
    "................",
  ],
  // Herz der Gewitterschwinge: Herz-Amulett mit Blitz
  StormHeart: [
    "...o........o...",
    "....o......o....",
    ".....o....o.....",
    "......o..o......",
    "...ooo.oo.ooo...",
    "..ohhlo..ohlmo..",
    ".ohhllmoohAlmdo.",
    ".ohllllmAAllmdo.",
    ".ohlllAAAlmmmdo.",
    "..ohllllAAAmdo..",
    "...ohlllAAmdo...",
    "....ohlAmmdo....",
    ".....ohAmdo.....",
    "......omdo......",
    ".......oo.......",
    "................",
  ],
  // Guertel des Faehrmanns: dunkler Guertel, Seelenschnalle, Muenzen
  CoinBelt: [
    "................",
    "................",
    "................",
    "................",
    "oooooooooooooooo",
    "ohllllobbbolllmo",
    "ommmmmobBbommmdo",
    "odddddobbboddddo",
    "oooooooooooooooo",
    "...o.....o....o.",
    "..oo....oo...oo.",
    ".oAao..oAao.oAao",
    ".oaao..oaao.oaao",
    "..oo....oo...oo.",
    "................",
    "................",
  ],
  // Federleichte Sohlen: heller Stiefel mit Federn an der Ferse
  FeatherBoot: [
    "................",
    "..A.............",
    ".AaA.oooooo.....",
    "..Aa.ohllmo.....",
    "...a.ohllmo.....",
    ".....ohllmdo....",
    ".A...ohllmdo....",
    "AaA..ohlllmo....",
    ".Aa..ohlllmdooo.",
    "..a.ohllllmmmdo.",
    "...ohlllllmmmmdo",
    "...ohlaaaalllmdo",
    "...ommmmmmmmmmdo",
    "...ooooooooooooo",
    "................",
    "................",
  ],
  // Gurt des Nachhalls: Guertel mit Glutschnalle, Echo-Boegen darum
  EchoBelt: [
    "................",
    ".....aAAAAa.....",
    "....a......a....",
    "................",
    "oooooooooooooooo",
    "ohllllobbbolllmo",
    "ommmmmobBbommmdo",
    "odddddobbboddddo",
    "oooooooooooooooo",
    "................",
    "....a......a....",
    ".....aAAAAa.....",
    "................",
    "................",
    "................",
    "................",
  ],
};

const O = "1B051C"; // Umriss Neutral_1
const icons = {
  U_Bettlerkrone:   ["Crown",      { o: O, d: "5F3029", m: "814530", l: "9F5F3A", h: "BA8150", b: "1F348D", a: "C95BBA", A: "EEA2D4" }],
  U_Steinvaterhaut: ["StoneChest", { o: O, d: "393929", m: "55543E", l: "737058", h: "9D8B7D", a: "CB5204", A: "FDCA3A" }],
  U_Glutfaeuste:    ["Gauntlet",   { o: O, d: "393929", m: "55543E", l: "737058", h: "9D8B7D", a: "EA7105", A: "FDCA3A" }],
  U_Nachtwind:      ["WindBoot",   { o: O, d: "1C1E5D", m: "1F348D", l: "50667A", h: "96B8C3", a: "B5D4DB", A: "D6EDEE" }],
  U_Mondsichel:     ["MoonRing",   { o: O, d: "50667A", m: "7C97A3", l: "96B8C3", h: "D6EDEE", a: "FDCA3A", A: "FFEC95" }],
  U_Gewitterherz:   ["StormHeart", { o: O, d: "1C1E5D", m: "1A51BD", l: "45A2EC", h: "86CAF4", A: "FFEC95" }],
  U_Faehrmann:      ["CoinBelt",   { o: O, d: "5F3029", m: "814530", l: "9F5F3A", h: "BA8150", b: "711883", B: "C95BBA", a: "CA7F08", A: "FDCA3A" }],
  U_Federsohlen:    ["FeatherBoot", { o: O, d: "9F5F3A", m: "BA8150", l: "CFAB77", h: "FCF3D9", a: "86CAF4", A: "D6EDEE" }],
  U_Sprungecho:     ["EchoBelt",    { o: O, d: "393929", m: "55543E", l: "737058", h: "9D8B7D", b: "CB5204", B: "FDCA3A", a: "96B8C3", A: "D6EDEE" }],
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
