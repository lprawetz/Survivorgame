// Erzeugt Retro-Soundeffekte als 16-bit-Mono-WAV, ohne Abhaengigkeiten.
// Aufruf: node Tools/gen_sfx.js Assets/Audio/SFX
const fs = require('fs');
const path = require('path');

const RATE = 44100;
const outDir = process.argv[2] || '.';
fs.mkdirSync(outDir, { recursive: true });

// --- Bausteine -------------------------------------------------------------
let seed = 12345;
const rnd = () => ((seed = (seed * 1664525 + 1013904223) >>> 0) / 4294967296) * 2 - 1;

const osc = {
  sine: p => Math.sin(2 * Math.PI * p),
  square: (p, duty = 0.5) => ((p % 1) < duty ? 1 : -1),
  saw: p => 2 * (p % 1) - 1,
  tri: p => 1 - 4 * Math.abs((p % 1) - 0.5),
};

// Huellkurve: Attack, Decay, Sustain-Pegel, Release (Sekunden), t = Zeit, dur = Gesamtdauer
function adsr(t, dur, a, d, s, r) {
  if (t < a) return t / a;
  if (t < a + d) return 1 - (1 - s) * ((t - a) / d);
  if (t < dur - r) return s;
  return Math.max(0, s * (dur - t) / r);
}

// Einfacher Tiefpass (1-polig)
function lowpass(buf, cutoff) {
  const k = 1 - Math.exp(-2 * Math.PI * cutoff / RATE);
  let y = 0;
  return buf.map(x => (y += k * (x - y)));
}

function render(dur, fn) {
  const n = Math.floor(dur * RATE);
  const out = new Float32Array(n);
  for (let i = 0; i < n; i++) out[i] = fn(i / RATE, i);
  return out;
}

// Frequenz-Verlauf integrieren -> Phase (wichtig fuer saubere Sweeps)
function sweep(dur, freqAt, wave, ampAt) {
  let phase = 0;
  return render(dur, t => {
    phase += freqAt(t) / RATE;
    return wave(phase) * ampAt(t);
  });
}

function writeWav(name, buf, gain = 0.8) {
  const peak = buf.reduce((m, v) => Math.max(m, Math.abs(v)), 1e-9);
  const data = Buffer.alloc(buf.length * 2);
  buf.forEach((v, i) => data.writeInt16LE(Math.round((v / peak) * gain * 32767), i * 2));
  const h = Buffer.alloc(44);
  h.write('RIFF', 0); h.writeUInt32LE(36 + data.length, 4); h.write('WAVE', 8);
  h.write('fmt ', 12); h.writeUInt32LE(16, 16); h.writeUInt16LE(1, 20); h.writeUInt16LE(1, 22);
  h.writeUInt32LE(RATE, 24); h.writeUInt32LE(RATE * 2, 28); h.writeUInt16LE(2, 32); h.writeUInt16LE(16, 34);
  h.write('data', 36); h.writeUInt32LE(data.length, 40);
  fs.writeFileSync(path.join(outDir, name + '.wav'), Buffer.concat([h, data]));
  console.log('geschrieben:', name + '.wav', (buf.length / RATE).toFixed(2) + 's');
}

// --- Effekte ---------------------------------------------------------------

// Treffer: kurzer Rausch-Knall + fallender Rechteck-Ton
writeWav('hit', render(0.18, t => {
  const noise = rnd() * Math.exp(-t * 40);
  const tone = osc.square(t * (220 - t * 800)) * Math.exp(-t * 25) * 0.5;
  return noise + tone;
}));

// Item aufheben: zwei schnelle aufsteigende Toene
writeWav('pickup', render(0.22, t => {
  const f = t < 0.08 ? 880 : 1320;
  return osc.square(t * f, 0.25) * adsr(t, 0.22, 0.005, 0.05, 0.6, 0.1);
}), 0.5);

// Level-Up: Arpeggio C-E-G-C
{
  const notes = [523.25, 659.25, 783.99, 1046.5];
  const step = 0.09, dur = step * notes.length + 0.25;
  writeWav('levelup', render(dur, t => {
    const idx = Math.min(notes.length - 1, Math.floor(t / step));
    const local = t - idx * step;
    const env = idx === notes.length - 1 ? adsr(local, dur - idx * step, 0.005, 0.1, 0.5, 0.2)
                                         : Math.exp(-local * 12);
    return (osc.tri(t * notes[idx]) + 0.3 * osc.square(t * notes[idx] * 2, 0.125)) * env;
  }), 0.6);
}

// Feuerball: aufsteigender Saegezahn-Sweep + gefiltertes Rauschen
{
  const dur = 0.45;
  const body = sweep(dur, t => 120 + 300 * t, osc.saw, t => adsr(t, dur, 0.02, 0.1, 0.6, 0.25));
  const hiss = lowpass(render(dur, t => rnd() * adsr(t, dur, 0.05, 0.1, 0.7, 0.2)), 1800);
  writeWav('fireball', body.map((v, i) => v * 0.5 + hiss[i]));
}

// Donnerschlag (passt zu Skarnyx): Krachen + langes tiefes Grollen
{
  const dur = 2.2;
  const crack = render(dur, t => rnd() * Math.exp(-t * 18));
  const rumble = lowpass(lowpass(render(dur, t =>
    rnd() * adsr(t, dur, 0.05, 0.4, 0.5, 1.4) * (0.7 + 0.3 * Math.sin(t * 9))), 220), 160);
  writeWav('thunder', crack.map((v, i) => v * 0.6 + rumble[i] * 4), 0.9);
}

// Spieler stirbt: fallender Ton mit Vibrato
{
  const dur = 0.9;
  writeWav('death', sweep(dur, t => 440 * Math.pow(0.15, t / dur) * (1 + 0.03 * Math.sin(t * 60)),
    p => osc.square(p, 0.5), t => adsr(t, dur, 0.01, 0.2, 0.7, 0.4)), 0.5);
}
