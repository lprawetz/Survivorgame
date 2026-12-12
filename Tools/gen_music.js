// Erzeugt Chiptune-Musikloops fuer die Biome als WAV (mono, 16 bit, 22050 Hz).
// Jede Datei enthaelt einen "smpl"-Loop-Marker, den Godot beim Import erkennt
// (Loop Mode "Detect From WAV"). Nachhall und Echo laufen ueber das Loop-Ende
// hinaus wieder an den Anfang, damit der Loop nahtlos ist.
//
// Aufruf: node Tools/gen_music.js <ausgabeordner> [track ...]
//   ohne Track-Namen werden alle Stuecke erzeugt.
//
// Aufbau eines Stuecks: Abschnitte (A, B, C ...) mit eigener Akkordfolge, Bass-,
// Begleit- und Schlagzeugmuster. "A2" = Variation von A (veraenderte Melodie +
// Gegenstimme). Die Melodie entsteht aus einem zufaelligen 2-Takt-Motiv (fester
// Seed je Stueck), das ueber die Akkorde gelegt und variiert wird.
const fs = require('fs');
const path = require('path');

const RATE = 22050;

// ─── Zufall (reproduzierbar) ─────────────────────────────────────────────────
function mulberry32(a) {
  return function () {
    a |= 0; a = (a + 0x6D2B79F5) | 0;
    let t = Math.imul(a ^ (a >>> 15), 1 | a);
    t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}
const pick = (rng, arr) => arr[Math.floor(rng() * arr.length)];

// ─── Musiktheorie ────────────────────────────────────────────────────────────
const SCALES = {
  major:       [0, 2, 4, 5, 7, 9, 11],
  minor:       [0, 2, 3, 5, 7, 8, 10],
  dorian:      [0, 2, 3, 5, 7, 9, 10],
  mixolydian:  [0, 2, 4, 5, 7, 9, 10],
  lydian:      [0, 2, 4, 6, 7, 9, 11],
  harmMinor:   [0, 2, 3, 5, 7, 8, 11],
  phrygianDom: [0, 1, 4, 5, 7, 8, 10],
};
const mod = (a, n) => ((a % n) + n) % n;
const mtof = m => 440 * Math.pow(2, (m - 69) / 12);

// ─── Klangerzeuger ───────────────────────────────────────────────────────────
// Jeder liefert ein Float32Array fuer eine Note (inkl. Ausklang).

// Huellkurve: Anschlag, Abfall auf Haltepegel, Ausklang nach Notenende
function envelope(t, dur, o) {
  const a = o.attack ?? 0.004, rel = o.release ?? 0.06, s = o.sustain ?? 0.6, dec = o.decay ?? 0.15;
  let e = t < a ? t / a : s + (1 - s) * Math.exp(-(t - a) / dec);
  if (t > dur) e *= Math.max(0, 1 - (t - dur) / rel);
  return e;
}

function pulse(freq, dur, o = {}) {
  const rel = o.release ?? 0.06, n = Math.ceil((dur + rel) * RATE);
  const out = new Float32Array(n), duty = o.duty ?? 0.5;
  const vibD = o.vib ?? 0, vibR = o.vibRate ?? 5.5, vibDelay = o.vibDelay ?? 0.18;
  let ph = 0;
  for (let i = 0; i < n; i++) {
    const t = i / RATE;
    const v = t > vibDelay ? vibD * Math.min(1, (t - vibDelay) * 4) * Math.sin(2 * Math.PI * vibR * t) : 0;
    let f = freq * (1 + v);
    if (o.slide && t < 0.04) f *= Math.pow(2, (o.slide * (0.04 - t) / 0.04) / 12); // Anschleifen
    ph += f / RATE;
    out[i] = ((ph % 1) < duty ? 1 : -1) * envelope(t, dur, o);
  }
  return out;
}

// NES-artiges Dreieck mit 16 Stufen
function tri(freq, dur, o = {}) {
  const rel = o.release ?? 0.03, n = Math.ceil((dur + rel) * RATE), out = new Float32Array(n);
  let ph = 0;
  for (let i = 0; i < n; i++) {
    const t = i / RATE;
    ph += freq / RATE;
    const v = 1 - 4 * Math.abs((ph % 1) - 0.5);
    out[i] = (Math.round(v * 7.5) / 7.5) * envelope(t, dur, { sustain: 0.9, decay: 0.3, attack: 0.002, ...o, release: rel });
  }
  return out;
}

// Glocke: Dreieck + leiser Oberton, langer Ausklang
function bell(freq, dur, o = {}) {
  const len = Math.max(dur, o.ring ?? 1.2), n = Math.ceil(len * RATE), out = new Float32Array(n);
  let p1 = 0, p2 = 0;
  for (let i = 0; i < n; i++) {
    const t = i / RATE;
    p1 += freq / RATE; p2 += freq * 3.01 / RATE;
    const a = 1 - 4 * Math.abs((p1 % 1) - 0.5), b = Math.sin(2 * Math.PI * p2);
    const env = Math.min(1, t / 0.003) * Math.exp(-t / ((o.ring ?? 1.2) * 0.35));
    out[i] = (a + b * 0.25 * Math.exp(-t * 6)) * env;
  }
  return out;
}

// Schnelles Chiptune-Arpeggio: ein Kanal springt durch die Akkordtoene
function arp(freqs, dur, o = {}) {
  const rel = 0.03, n = Math.ceil((dur + rel) * RATE), out = new Float32Array(n);
  const rate = o.rate ?? 0.034, duty = o.duty ?? 0.25;
  let ph = 0;
  for (let i = 0; i < n; i++) {
    const t = i / RATE;
    ph += freqs[Math.floor(t / rate) % freqs.length] / RATE;
    out[i] = ((ph % 1) < duty ? 1 : -1) * envelope(t, dur, { attack: 0.005, sustain: o.sustain ?? 0.7, decay: 0.4, release: rel });
  }
  return out;
}

// Rauschen mit "Sample & Hold" -> koerniger Chip-Klang (hold = Samples pro Wert)
function noiseBurst(dur, hold, decay, rng) {
  const n = Math.ceil(dur * RATE), out = new Float32Array(n);
  let v = 0;
  for (let i = 0; i < n; i++) {
    if (i % hold === 0) v = rng() * 2 - 1;
    out[i] = v * Math.exp(-(i / RATE) / decay);
  }
  return out;
}

function kick() {
  const n = Math.ceil(0.22 * RATE), out = new Float32Array(n);
  let ph = 0;
  for (let i = 0; i < n; i++) {
    const t = i / RATE;
    ph += (45 + 110 * Math.exp(-t * 35)) / RATE;
    out[i] = Math.sin(2 * Math.PI * ph) * Math.exp(-t * 14);
  }
  return out;
}
function snare(rng) {
  const nz = noiseBurst(0.2, 2, 0.05, rng), out = new Float32Array(nz.length);
  for (let i = 0; i < out.length; i++) {
    const t = i / RATE;
    out[i] = nz[i] * 0.8 + Math.sin(2 * Math.PI * 190 * t) * Math.exp(-t * 35) * 0.6;
  }
  return out;
}
function hat(rng, open) {
  const nz = noiseBurst(open ? 0.18 : 0.05, 1, open ? 0.06 : 0.012, rng);
  for (let i = nz.length - 1; i > 0; i--) nz[i] = nz[i] - nz[i - 1] * 0.9; // Hochpass
  return nz;
}
function shaker(rng) {
  const nz = noiseBurst(0.07, 1, 0.02, rng);
  for (let i = 0; i < nz.length; i++) nz[i] *= Math.min(1, i / (0.012 * RATE)); // weicher Einsatz
  for (let i = nz.length - 1; i > 0; i--) nz[i] = nz[i] - nz[i - 1] * 0.7;
  return nz;
}
function tom(base) {
  const n = Math.ceil(0.3 * RATE), out = new Float32Array(n);
  let ph = 0;
  for (let i = 0; i < n; i++) {
    const t = i / RATE;
    ph += (base * (0.7 + 0.5 * Math.exp(-t * 18))) / RATE;
    const v = 1 - 4 * Math.abs((ph % 1) - 0.5);
    out[i] = (Math.round(v * 7.5) / 7.5) * Math.exp(-t * 9);
  }
  return out;
}

// ─── Schlagzeugmuster (X = betont, x = normal) ───────────────────────────────
const DRUMS = {
  light:     { k: 'x.......x.......', h: '..x...x...x...x.' },
  groove:    { k: 'x.....x...x.....', s: '....x.......x...', h: 'x.x.x.x.x.x.x.x.' },
  groove2:   { k: 'x.....x...x..x..', s: '....x.......x...', h: 'xxx.xxx.xxx.xxx.' },
  forest:    { k: 'x.......x.......', sh: '..x.x.x...x.x.xx', t: '..............x.' },
  forest2:   { k: 'x.....x.x.......', sh: 'x.xxx.x.x.xxx.xx', t: '......x.......x.' },
  march:     { k: 'x.......x.......', s: '....x..x....x.xx', t: 'x.......x...x...' },
  march2:    { k: 'x..x....x..x....', s: '....X..x....X.xx', h: 'x.x.x.x.x.x.x.x.', t: 'x.......x.x.x...' },
  drive:     { k: 'x...x...x...x...', s: '....X.......X...', h: 'xxxxxxxxxxxxxxxx' },
  drive2:    { k: 'x.x.x...x.x.x..x', s: '....X.......X.x.', h: 'xxxxxxxxxxxxxxxx' },
  tribal:    { t: 'x..x..x...x.x...', sh: '..x...x...x...x.', k: 'x.........x.....' },
  tribal2:   { t: 'x..x..x.x.x.x.xx', sh: 'x.xxx.xxx.xxx.xx', k: 'x.....x...x.....' },
  heartbeat: { k: 'x..x............' },
  heart2:    { k: 'x..x............', t: '........x.......', h: '..........x.....' },
  pulse:     { k: 'x.......x.......', t: '............x...' },
  // 3/4 (12 Schritte)
  waltz:     { k: 'x...........', h: '....x...x...' },
  waltz2:    { k: 'x...........', h: '....x...x...', sh: '..x...x...xx' },
  // 6/8 (12 Schritte, zwei punktierte Viertel)
  sea:       { k: 'x.....x.....', h: '....x.....x.' },
  sea2:      { k: 'x.....x.....', h: '..x.x...x.x.', sh: 'x.x.x.x.x.x.' },
};

// ─── Stueck-Erzeugung ───────────────────────────────────────────────────────
class Song {
  constructor(cfg) {
    this.cfg = cfg;
    this.spb = cfg.stepsPerBar ?? 16;          // 16tel je Takt
    this.beat = cfg.beatSteps ?? 4;            // 16tel je Schlag
    this.stepSec = 60 / cfg.bpm / 4;
    this.scale = SCALES[cfg.scale];
    this.root = cfg.root;
    this.rng = mulberry32(cfg.seed);
    this.sections = [];
    let bar = 0;
    for (const key of cfg.form) {
      const base = key[0], variant = key.length > 1 ? +key.slice(1) : 0;
      const s = { bars: 8, bpc: 2, ...cfg.sections[base], key, base, variant, startBar: bar };
      if (variant && cfg.sections[base].variant) Object.assign(s, cfg.sections[base].variant);
      bar += s.bars;
      this.sections.push(s);
    }
    this.totalBars = bar;
    this.totalSteps = bar * this.spb;
    this.N = Math.round(this.totalSteps * this.stepSec * RATE);
    this.layers = {};
    this.motifs = {};
  }

  layer(name) { return this.layers[name] ??= new Float32Array(this.N); }
  pitch(d, oct = 0) { return this.root + this.scale[mod(d, 7)] + 12 * (Math.floor(d / 7) + oct); }
  stepToSample(step) { return Math.round(step * this.stepSec * RATE); }

  // Mischt einen Klang zyklisch ein: was ueber das Ende hinausragt, landet am Anfang
  mix(layerName, step, buf, gain) {
    const L = this.layer(layerName), N = this.N;
    let off = this.stepToSample(step);
    for (let i = 0; i < buf.length; i++) L[(off + i) % N] += buf[i] * gain;
  }

  chordAt(sec, barInSec) { return sec.prog[Math.floor(barInSec / sec.bpc) % sec.prog.length]; }
  chordTones(c, seventh) { return seventh ? [c, c + 2, c + 4, c + 6] : [c, c + 2, c + 4]; }

  nearestChordTone(deg, chord, rootOnly) {
    const tones = rootOnly ? [chord] : this.chordTones(chord);
    let best = deg, bd = 1e9;
    for (const t of tones) for (let o = -3; o <= 3; o++) {
      const c = t + 7 * o, d = Math.abs(c - deg);
      if (d < bd || (d === bd && c < best)) { bd = d; best = c; }
    }
    return best;
  }

  // Liefert die Akkord-Abschnitte eines Abschnitts: [{step, len, chord}]
  chordSpans(sec) {
    const spans = [];
    for (let b = 0; b < sec.bars; b += sec.bpc) {
      spans.push({ step: (sec.startBar + b) * this.spb, len: Math.min(sec.bpc, sec.bars - b) * this.spb, chord: this.chordAt(sec, b) });
    }
    return spans;
  }

  render() {
    for (const sec of this.sections) {
      this.writeBass(sec);
      this.writeHarmony(sec);
      this.writeDrums(sec);
      this.writeLead(sec);
      if (sec.variant || sec.counter) this.writeCounter(sec);
    }
    this.writeAmbience();
    return this.mixdown();
  }

  // ── Bass ──
  writeBass(sec) {
    const c = this.cfg, style = sec.bass, spb = this.spb, beat = this.beat;
    if (!style) return;
    const bassNote = (step, len, deg, oct = -2, gain = 1) => {
      const f = mtof(this.pitch(deg, oct + (c.bassOct ?? 0)));
      this.mix('bass', step, tri(f, len * this.stepSec * 0.92), 0.30 * gain);
    };
    const spans = this.chordSpans(sec);
    spans.forEach((sp, si) => {
      const ch = sp.chord, next = spans[(si + 1) % spans.length].chord;
      for (let s = 0; s < sp.len; s++) {
        const st = sp.step + s, inBar = s % spb, beatIdx = Math.floor(inBar / beat), onBeat = inBar % beat === 0;
        const lastBeat = s >= sp.len - beat;
        switch (style) {
          case 'pedal': if (s === 0) bassNote(st, sp.len, ch); break;
          case 'half':
            if (inBar % (beat * 2) === 0) bassNote(st, beat * 2, beatIdx % 4 === 0 ? ch : ch + 4, beatIdx % 4 === 0 ? -2 : -3);
            break;
          case 'rootFifth':
            if (onBeat) bassNote(st, beat, [ch, ch + 4, ch + 7, ch + 4][beatIdx % 4], -2);
            break;
          case 'walk':
            if (onBeat) {
              let d = [ch, ch + 2, ch + 4, ch + 5][beatIdx % 4];
              if (lastBeat) d = next + (next > ch ? -1 : 1); // Annaeherung an den naechsten Akkord
              bassNote(st, beat, d, -2);
            }
            break;
          case 'eighths':
            if (s % 2 === 0) bassNote(st, 2, lastBeat && s % 4 === 2 ? next - 1 : ch, -2);
            break;
          case 'octave':
            if (s % 2 === 0) bassNote(st, 2, ch + ((s / 2) % 2 ? 7 : 0), -2);
            break;
          case 'gallop': // ta-taka
            if (inBar % beat === 0) bassNote(st, 2, ch, -2);
            if (inBar % beat === 2 || inBar % beat === 3) bassNote(st, 1, ch, -2, 0.8);
            break;
          case 'waltz':
            if (inBar === 0) bassNote(st, beat * 2, ch, -2);
            if (inBar === beat * 2 && c.stepsPerBar === 12) bassNote(st, beat, ch + 4, -3, 0.7);
            break;
          case 'rolling': // 6/8: Grundton auf 1, Quinte auf der zweiten Haelfte
            if (inBar === 0) bassNote(st, 5, ch, -2);
            if (inBar === 6) bassNote(st, 5, ch + 4, -3, 0.8);
            break;
        }
      }
    });
  }

  // ── Begleitung ──
  writeHarmony(sec) {
    const style = sec.harm, c = this.cfg;
    if (!style) return;
    const hOct = c.harmOct ?? 0;
    for (const sp of this.chordSpans(sec)) {
      const tones = this.chordTones(sp.chord, c.sevenths).map(d => mtof(this.pitch(d, hOct)));
      const durSec = sp.len * this.stepSec;
      switch (style) {
        case 'arp':
          this.mix('harm', sp.step, arp(tones, durSec * 0.98, { duty: c.arpDuty ?? 0.25, rate: c.arpRate ?? 0.034 }), 0.085);
          break;
        case 'broken': { // gebrochene Akkorde in 8teln (bzw. 16teln bei fastBroken)
          const step = c.brokenStep ?? 2, order = [0, 1, 2, 1, 0, 2, 1, 2];
          for (let s = 0; s < sp.len; s += step) {
            const t = tones[order[(s / step) % order.length] % tones.length];
            this.mix('harm', sp.step + s, pulse(t, step * this.stepSec * 0.7, { duty: 0.25, sustain: 0.3, decay: 0.08 }), 0.075);
          }
          break;
        }
        case 'pad':
          tones.slice(0, 3).forEach((t, i) => this.mix('harm', sp.step,
            pulse(t * (1 + (i - 1) * 0.002), durSec, { duty: 0.5, attack: 0.25, sustain: 0.8, decay: 1, release: 0.4, vib: c.padVib ?? 0, vibRate: 0.8, vibDelay: 0 }), 0.045));
          break;
        case 'stabs': // betonte Nachschlaege
          for (let s = 0; s < sp.len; s += this.beat) if ((s / this.beat) % 2 === 1)
            tones.forEach(t => this.mix('harm', sp.step + s, pulse(t, this.stepSec * 1.2, { duty: 0.125, sustain: 0.2, decay: 0.05 }), 0.05));
          break;
        case 'bells': { // Akkordtoene als Glocken verteilt
          const n = Math.max(2, Math.round(sp.len / (this.beat * 2)));
          for (let i = 0; i < n; i++) {
            const t = tones[(i * 2 + (sp.chord & 1)) % tones.length] * (i % 3 === 2 ? 2 : 1);
            this.mix('harm', sp.step + Math.round(i * sp.len / n), bell(t, 0.5, { ring: 1.6 }), 0.07);
          }
          break;
        }
        case 'organ':
          tones.slice(0, 3).forEach((t, i) => {
            this.mix('harm', sp.step, pulse(t, durSec, { duty: 0.5, attack: 0.4, sustain: 0.9, decay: 1, release: 0.6 }), 0.035);
            this.mix('harm', sp.step, pulse(t * 1.004, durSec, { duty: 0.25, attack: 0.5, sustain: 0.9, decay: 1, release: 0.6 }), 0.022);
          });
          break;
      }
    }
  }

  // ── Schlagzeug ──
  writeDrums(sec) {
    const pat = DRUMS[sec.drums];
    if (!pat) return;
    const r = this.rng, spb = this.spb;
    const play = (st, ch, accent) => {
      const g = accent ? 1.25 : 1;
      switch (ch) {
        case 'k': this.mix('drums', st, kick(), 0.42 * g); break;
        case 's': this.mix('drums', st, snare(r), 0.22 * g); break;
        case 'h': this.mix('drums', st, hat(r, false), 0.07 * g); break;
        case 'sh': this.mix('drums', st, shaker(r), 0.06 * g); break;
        case 't': this.mix('drums', st, tom(this.cfg.tomPitch ?? 110), 0.26 * g); break;
      }
    };
    for (let b = 0; b < sec.bars; b++) {
      const barStep = (sec.startBar + b) * spb, lastBar = b === sec.bars - 1;
      for (const [ch, str] of Object.entries(pat)) {
        if (str.length !== spb) throw new Error(`Muster ${sec.drums}/${ch} passt nicht zu ${spb} Schritten`);
        for (let s = 0; s < spb; s++) {
          if (str[s] === '.') continue;
          if (lastBar && sec.fill !== false && ch !== 'k' && s >= spb - this.beat) continue; // Platz fuer Fill
          play(barStep + s, ch, str[s] === 'X');
        }
      }
      // Fill am Abschnittsende
      if (lastBar && sec.fill !== false) {
        const inst = this.cfg.fillInst ?? (pat.s ? 's' : pat.t ? 't' : null);
        if (inst) for (let s = spb - this.beat; s < spb; s++) if (inst === 's' || s % 2 === 0) play(barStep + s, inst, s === spb - 1);
      }
    }
  }

  // ── Melodie ──
  motif(key, density, bars) {
    if (this.motifs[key]) return this.motifs[key];
    const r = this.rng, total = this.spb * bars, out = [];
    const c = this.cfg;
    const palette = c.fastLead ? [1, 2, 2, 2, 3, 4, 4] : density > 0.55 ? [2, 2, 2, 4, 4, 6, 1] : [4, 4, 6, 8, 2, 12];
    const moves = c.leadMoves ?? [-2, -1, -1, -1, 1, 1, 1, 2, 0, 3, -3, 4, -4];
    let pos = 0;
    while (pos < total) {
      let d = pick(r, palette);
      if (d === 1 && pos + 2 <= total) { // 16tel immer paarweise
        out.push({ pos, len: 1, rest: false, mv: pick(r, moves) });
        out.push({ pos: pos + 1, len: 1, rest: false, mv: pick(r, [-1, 1]) });
        pos += 2; continue;
      }
      d = Math.max(1, Math.min(d, total - pos));
      out.push({ pos, len: d, rest: pos > 0 && r() < (1 - density) * 0.45, mv: pick(r, moves) });
      pos += d;
    }
    return (this.motifs[key] = out);
  }

  writeLead(sec) {
    const L = sec.lead;
    if (!L) return;
    const c = this.cfg, r = this.rng, spb = this.spb;
    const motifBars = L.motifBars ?? 2;
    const motif = this.motif(L.motif, L.density ?? c.density ?? 0.55, motifBars);
    const lo = L.lo ?? c.leadLo ?? 6, hi = L.hi ?? c.leadHi ?? 15;
    let deg = L.start ?? c.leadStart ?? 9;
    const phrases = Math.floor(sec.bars / motifBars);
    const oct = (L.oct ?? 0) + (sec.variant ? (c.variantOct ?? 0) : 0);
    for (let k = 0; k < phrases; k++) {
      const lastPhrase = k === phrases - 1;
      const vary = sec.variant > 0 || k === 2 || (L.sparse && k % 2 === 1);
      let notes = motif.map(n => ({ ...n }));
      if (vary) {
        const v = [];
        for (const n of notes) {
          if (n.len >= 4 && r() < 0.35) { // Note teilen, Nachbarton einfuegen
            const h = Math.floor(n.len / 2);
            v.push({ ...n, len: h }, { ...n, pos: n.pos + h, len: n.len - h, mv: pick(r, [-1, 1]), rest: false });
          } else v.push({ ...n, rest: n.rest ? r() < 0.6 : r() < 0.06, mv: r() < 0.25 ? -n.mv : n.mv });
        }
        notes = v;
      }
      if (L.sparse) notes = notes.filter((n, i) => i === 0 || n.len >= 4 || r() < 0.3);
      if (lastPhrase) { // Phrasenende: letzte Note lang und auf dem Grundton
        const idx = notes.findIndex(n => n.pos >= motifBars * spb - spb);
        if (idx >= 0) { notes = notes.slice(0, idx + 1); const n = notes[idx]; n.len = motifBars * spb - n.pos; n.rest = false; n.end = true; }
      }
      for (const n of notes) {
        const abs = (sec.startBar + k * motifBars) * spb + n.pos;
        const barIn = Math.floor(abs / spb) - sec.startBar;
        const chord = this.chordAt(sec, barIn);
        deg += n.mv;
        if (deg > hi) deg = hi - (deg - hi);
        if (deg < lo) deg = lo + (lo - deg);
        if (n.rest) continue;
        const strong = n.pos % this.beat === 0 && (n.pos % (this.beat * 2) === 0 || n.len >= this.beat);
        if (strong || n.end) deg = this.nearestChordTone(deg, chord, n.end && lastPhrase && sec.bars - barIn <= motifBars);
        else if (c.avoid?.includes(mod(deg, 7))) deg += n.mv >= 0 ? 1 : -1;
        this.leadNote(abs, n.len, this.pitch(deg, oct), strong ? 1 : 0.82);
      }
    }
  }

  leadNote(step, len, midi, vel) {
    const c = this.cfg, f = mtof(midi), dur = len * this.stepSec * (c.legato ?? 0.85);
    let buf;
    if (c.leadInst === 'bell') buf = bell(f, dur, { ring: Math.max(0.8, dur * 1.5) });
    else if (c.leadInst === 'tri') buf = tri(f, dur, { sustain: 0.8, release: 0.08 });
    else buf = pulse(f, dur, { duty: c.leadDuty ?? 0.25, vib: c.vib ?? 0.006, vibRate: c.vibRate ?? 5.5, sustain: 0.55, decay: 0.25, release: 0.08, slide: c.slide && len >= 4 ? -1 : 0 });
    this.mix('lead', step, buf, (c.leadInst === 'bell' ? 0.26 : 0.17) * vel);
  }

  // Gegenstimme in Variationen: lange Akkordtoene unterhalb der Melodie
  writeCounter(sec) {
    const c = this.cfg;
    if (c.counter === false) return;
    let prev = c.leadLo ?? 6;
    for (const sp of this.chordSpans(sec)) {
      const half = Math.max(this.beat * 2, sp.len / 2);
      for (let s = 0; s < sp.len; s += half) {
        const target = this.nearestChordTone(prev + (s ? 1 : -1), sp.chord);
        prev = target;
        const f = mtof(this.pitch(target, -1 + (c.counterOct ?? 0)));
        this.mix('counter', sp.step + s, pulse(f, Math.min(half, sp.len - s) * this.stepSec * 0.9,
          { duty: 0.5, attack: 0.03, sustain: 0.6, decay: 0.5, release: 0.15, vib: 0.004 }), 0.07);
      }
    }
  }

  // ── Atmosphaere (zyklisch, damit der Loop nahtlos bleibt) ──
  writeAmbience() {
    const amb = this.cfg.ambience;
    if (!amb) return;
    const N = this.N, r = mulberry32(this.cfg.seed + 99), L = this.layer('amb');
    const loopSec = N / RATE;
    // LFO mit ganzzahliger Periodenzahl pro Loop
    const lfo = (cyclesApprox, i) => Math.sin(2 * Math.PI * Math.max(1, Math.round(loopSec / cyclesApprox)) * i / N);
    const filteredNoise = (cutoff, hold = 1) => {
      const nz = new Float32Array(N);
      let v = 0;
      for (let i = 0; i < N; i++) { if (i % hold === 0) v = r() * 2 - 1; nz[i] = v; }
      const out = new Float32Array(N), k = 1 - Math.exp(-2 * Math.PI * cutoff / RATE);
      let y1 = 0, y2 = 0;
      for (let pass = 0; pass < 2; pass++) for (let i = 0; i < N; i++) { // 2 Durchlaeufe = eingeschwungen am Loop-Anfang
        y1 += k * (nz[i] - y1); y2 += k * (y1 - y2);
        if (pass) out[i] = y2;
      }
      return out;
    };
    switch (amb) {
      case 'wind': {
        const a = filteredNoise(500), b = filteredNoise(1400);
        for (let i = 0; i < N; i++) {
          const m = 0.5 + 0.5 * lfo(9, i), m2 = 0.5 + 0.5 * lfo(13, i);
          L[i] += a[i] * (0.15 + 0.85 * m) * 1.6 + b[i] * m2 * m * 0.5;
        }
        break;
      }
      case 'waves': {
        const a = filteredNoise(700);
        for (let i = 0; i < N; i++) {
          const m = Math.pow(0.5 + 0.5 * lfo(7, i), 2);
          L[i] += a[i] * (0.1 + m) * 1.4;
        }
        break;
      }
      case 'rumble': {
        const a = filteredNoise(90);
        for (let i = 0; i < N; i++) L[i] += a[i] * (0.6 + 0.4 * lfo(11, i)) * 5;
        // vereinzeltes Knistern
        for (let n = 0; n < loopSec * 2.5; n++) {
          const pos = Math.floor(r() * N), len = 40 + Math.floor(r() * 120), g = 0.05 + r() * 0.1;
          for (let i = 0; i < len; i++) L[(pos + i) % N] += (r() * 2 - 1) * g * (1 - i / len);
        }
        break;
      }
      case 'bubbles': {
        const a = filteredNoise(250);
        for (let i = 0; i < N; i++) L[i] += a[i] * 1.2;
        for (let n = 0; n < loopSec * 1.3; n++) {
          const pos = Math.floor(r() * N), f0 = 180 + r() * 250, len = Math.floor((0.05 + r() * 0.08) * RATE);
          let ph = 0;
          for (let i = 0; i < len; i++) {
            const t = i / len;
            ph += f0 * (1 + 2.5 * t) / RATE;
            L[(pos + i) % N] += Math.sin(2 * Math.PI * ph) * Math.sin(Math.PI * t) * 0.12;
          }
        }
        break;
      }
      case 'drone': {
        const f = mtof(this.root - 24);
        for (let i = 0; i < N; i++) {
          const t = i / RATE;
          L[i] += (Math.sin(2 * Math.PI * f * t) + 0.5 * Math.sin(2 * Math.PI * f * 1.5 * t)) * (0.7 + 0.3 * lfo(8, i)) * 0.09;
        }
        const a = filteredNoise(300);
        for (let i = 0; i < N; i++) L[i] += a[i] * 0.8 * (0.5 + 0.5 * lfo(10, i));
        break;
      }
    }
  }

  // ── Abmischen ──
  mixdown() {
    const N = this.N, c = this.cfg, out = new Float32Array(N);
    const gains = { bass: 1, harm: 1, drums: 1, lead: 1, counter: 1, amb: c.ambGain ?? 0.5, ...(c.mix ?? {}) };
    // Echo auf Melodie (punktierte Achtel), zyklisch
    const lead = this.layers.lead;
    if (lead && c.echo !== 0) {
      const d = this.stepToSample(c.echoSteps ?? 3), fb = c.echo ?? 0.3, src = Float32Array.from(lead);
      for (let i = 0; i < N; i++) lead[i] += src[mod(i - d, N)] * fb + src[mod(i - 2 * d, N)] * fb * fb;
    }
    for (const [name, buf] of Object.entries(this.layers)) {
      const g = gains[name] ?? 1;
      for (let i = 0; i < N; i++) out[i] += buf[i] * g;
    }
    // Lautheit angleichen (RMS), damit Ueberblendungen gleichmaessig klingen, dann weich begrenzen
    let sum = 0;
    for (let i = 0; i < N; i++) sum += out[i] * out[i];
    const rms = Math.sqrt(sum / N), target = c.loudness ?? 0.14, g = target / Math.max(rms, 1e-9);
    for (let i = 0; i < N; i++) out[i] = Math.tanh(out[i] * g * 1.1) * 0.92;
    return out;
  }
}

// ─── WAV mit Loop-Marker ─────────────────────────────────────────────────────
function writeWav(file, buf) {
  const data = Buffer.alloc(buf.length * 2);
  for (let i = 0; i < buf.length; i++) data.writeInt16LE(Math.max(-32767, Math.min(32767, Math.round(buf[i] * 32767))), i * 2);
  const fmt = Buffer.alloc(24);
  fmt.write('fmt ', 0); fmt.writeUInt32LE(16, 4); fmt.writeUInt16LE(1, 8); fmt.writeUInt16LE(1, 10);
  fmt.writeUInt32LE(RATE, 12); fmt.writeUInt32LE(RATE * 2, 16); fmt.writeUInt16LE(2, 20); fmt.writeUInt16LE(16, 22);
  const smpl = Buffer.alloc(8 + 36 + 24);
  smpl.write('smpl', 0); smpl.writeUInt32LE(36 + 24, 4);
  smpl.writeUInt32LE(Math.round(1e9 / RATE), 16);  // Sample-Periode in ns
  smpl.writeUInt32LE(60, 20);                       // MIDI-Grundton
  smpl.writeUInt32LE(1, 36);                        // Anzahl Loops
  smpl.writeUInt32LE(0, 44 + 4);                    // Loop-Typ: vorwaerts
  smpl.writeUInt32LE(0, 44 + 8);                    // Start
  smpl.writeUInt32LE(buf.length - 1, 44 + 12);      // Ende (inklusiv)
  const dataHdr = Buffer.alloc(8);
  dataHdr.write('data', 0); dataHdr.writeUInt32LE(data.length, 4);
  const body = Buffer.concat([Buffer.from('WAVE'), fmt, smpl, dataHdr, data]);
  const riff = Buffer.alloc(8);
  riff.write('RIFF', 0); riff.writeUInt32LE(body.length, 4);
  fs.writeFileSync(file, Buffer.concat([riff, body]));
}

// ─── Die Stuecke ─────────────────────────────────────────────────────────────
// root = MIDI-Grundton (60 = C4). Akkorde = Stufen der Tonleiter (0 = I, 4 = V ...).
const TRACKS = {
  // Wiese, Hochweide: hell, beschwingt, Dur
  meadow: {
    bpm: 112, root: 53, scale: 'major', seed: 11, density: 0.6, leadDuty: 0.25, avoid: [3, 6],
    form: ['A', 'B', 'A2', 'C', 'B2', 'A3'],
    sections: {
      A: { prog: [0, 4, 5, 3], bass: 'rootFifth', harm: 'broken', drums: 'groove', lead: { motif: 'A' } },
      B: { prog: [3, 4, 2, 5], bass: 'walk', harm: 'arp', drums: 'groove2', lead: { motif: 'B', start: 11 }, variant: { harm: 'broken' } },
      C: { prog: [5, 3, 0, 4], bass: 'pedal', harm: 'arp', drums: 'light', lead: { motif: 'C', density: 0.35, sparse: true }, fill: true },
    },
  },
  // Wald: geheimnisvoll, Dorisch, weiche Floete, Schuettelrohr
  forest: {
    bpm: 96, root: 62, scale: 'dorian', seed: 23, density: 0.5, leadDuty: 0.5, vib: 0.012, slide: true,
    leadLo: 4, leadHi: 12, leadStart: 7, tomPitch: 140, harmOct: -1, echo: 0.35,
    form: ['A', 'B', 'A2', 'C', 'A3'],
    sections: {
      A: { prog: [0, 3, 0, 6], bass: 'walk', harm: 'arp', drums: 'forest', lead: { motif: 'A' } },
      B: { prog: [5, 6, 0, 4], bass: 'half', harm: 'broken', drums: 'forest2', lead: { motif: 'B', start: 9 } },
      C: { prog: [3, 3, 0, 4], bass: 'pedal', harm: 'arp', drums: 'light', lead: { motif: 'C', density: 0.3, sparse: true } },
    },
  },
  // Sumpf: traege, schaurig, harmonisch Moll, Blubbern
  swamp: {
    bpm: 76, root: 59, scale: 'harmMinor', seed: 37, density: 0.38, leadDuty: 0.125, vib: 0.02, vibRate: 3.5, slide: true,
    leadLo: 3, leadHi: 11, leadStart: 7, padVib: 0.006, harmOct: -1, tomPitch: 80, ambience: 'bubbles', ambGain: 0.6,
    leadMoves: [-1, -1, 1, 1, -2, 2, 0, 0, 3, -3],
    form: ['A', 'B', 'A2', 'C'],
    sections: {
      A: { prog: [0, 5, 3, 4], bass: 'half', harm: 'pad', drums: 'heartbeat', lead: { motif: 'A' } },
      B: { prog: [3, 0, 1, 4], bass: 'half', harm: 'pad', drums: 'heart2', lead: { motif: 'B', start: 5 } },
      C: { prog: [0, 0, 5, 4], bass: 'pedal', harm: 'arp', drums: 'heartbeat', lead: { motif: 'C', sparse: true, density: 0.25 }, fill: false },
    },
  },
  // Berge: episch, Marsch, Galopp-Bass, Wind
  mountains: {
    bpm: 104, root: 62, scale: 'minor', seed: 41, density: 0.55, leadDuty: 0.25, leadLo: 5, leadHi: 15, ambience: 'wind', ambGain: 0.25,
    tomPitch: 90,
    form: ['A', 'B', 'A2', 'C', 'B2', 'A3'],
    sections: {
      A: { prog: [0, 5, 2, 6], bass: 'gallop', harm: 'pad', drums: 'march', lead: { motif: 'A' } },
      B: { prog: [3, 0, 6, 4], bass: 'rootFifth', harm: 'arp', drums: 'march2', lead: { motif: 'B', start: 11 } },
      C: { prog: [5, 6, 0, 0], bass: 'pedal', harm: 'pad', drums: 'pulse', lead: { motif: 'C', density: 0.3, sparse: true } },
    },
  },
  // Wueste: phrygisch-dominant, Trommeln, Verzierungen
  desert: {
    bpm: 100, root: 64, scale: 'phrygianDom', seed: 53, density: 0.6, leadDuty: 0.125, vib: 0.018, vibRate: 6.5, fastLead: true,
    leadLo: 2, leadHi: 11, leadStart: 7, tomPitch: 120, harmOct: -1, ambience: 'wind', ambGain: 0.15,
    leadMoves: [-1, -1, -1, 1, 1, 1, -2, 2, 0],
    form: ['A', 'B', 'A2', 'C', 'B2', 'A3'],
    sections: {
      A: { prog: [0, 1, 0, 1], bass: 'rootFifth', harm: 'stabs', drums: 'tribal', lead: { motif: 'A' } },
      B: { prog: [3, 6, 1, 0], bass: 'eighths', harm: 'arp', drums: 'tribal2', lead: { motif: 'B', start: 9 } },
      C: { prog: [0, 0, 1, 1], bass: 'pedal', harm: 'stabs', drums: 'tribal', lead: { motif: 'C', density: 0.3, sparse: true } },
    },
  },
  // Eis (Eiswueste, Eisgebirge, gefrorenes Wasser, Frostkueste, Gletscher, Kaeltesteppe):
  // Walzer, lydisch, Glocken, Wind
  ice: {
    bpm: 84, root: 57, scale: 'lydian', seed: 61, density: 0.45, stepsPerBar: 12, beatSteps: 4,
    leadInst: 'bell', leadLo: 7, leadHi: 16, leadStart: 11, ambience: 'wind', ambGain: 0.35, echo: 0.4, echoSteps: 4,
    form: ['A', 'B', 'A2', 'C', 'B2', 'A3'],
    sections: {
      A: { prog: [0, 1, 0, 1], bass: 'waltz', harm: 'arp', drums: 'waltz', lead: { motif: 'A' } },
      B: { prog: [5, 4, 1, 0], bass: 'waltz', harm: 'bells', drums: 'waltz2', lead: { motif: 'B', start: 9 } },
      C: { prog: [3, 1, 5, 4], bass: 'pedal', harm: 'bells', drums: null, lead: { motif: 'C', density: 0.3, sparse: true } },
    },
    arpRate: 0.05, arpDuty: 0.5,
  },
  // Vulkan (+ Ascheebene, vernarbte Haenge, Asche-Schneeflanke): schnell, treibend
  volcano: {
    bpm: 140, root: 52, scale: 'harmMinor', seed: 71, density: 0.6, leadDuty: 0.25, fastLead: true, brokenStep: 1,
    leadLo: 7, leadHi: 16, leadStart: 11, ambience: 'rumble', ambGain: 0.35, variantOct: 0,
    form: ['A', 'B', 'A2', 'C', 'B2', 'A3', 'C2', 'A4'],
    sections: {
      A: { prog: [0, 5, 3, 4], bass: 'octave', harm: 'broken', drums: 'drive', lead: { motif: 'A' } },
      B: { prog: [3, 4, 0, 0], bass: 'gallop', harm: 'arp', drums: 'drive2', lead: { motif: 'B', start: 9 } },
      C: { prog: [5, 5, 4, 4], bass: 'eighths', harm: 'arp', drums: 'march', lead: { motif: 'C', density: 0.35, sparse: true } },
    },
  },
  // Wasser / Insel: wiegender 6/8-Takt, Wellen
  sea: {
    bpm: 92, root: 55, scale: 'mixolydian', seed: 83, density: 0.5, stepsPerBar: 12, beatSteps: 6,
    leadDuty: 0.5, vib: 0.01, leadLo: 7, leadHi: 15, leadStart: 9, ambience: 'waves', ambGain: 0.5, brokenStep: 2,
    form: ['A', 'B', 'A2', 'C', 'B2', 'A3'],
    sections: {
      A: { prog: [0, 6, 3, 0], bass: 'rolling', harm: 'broken', drums: 'sea', lead: { motif: 'A' } },
      B: { prog: [3, 4, 6, 0], bass: 'rolling', harm: 'arp', drums: 'sea2', lead: { motif: 'B', start: 11 } },
      C: { prog: [5, 3, 6, 4], bass: 'pedal', harm: 'broken', drums: null, lead: { motif: 'C', density: 0.3, sparse: true } },
    },
  },
  // Drachenfriedhof: langsam, duester, Herzschlag-Trommeln, tiefes Brummen
  dragon_graveyard: {
    bpm: 70, root: 50, scale: 'harmMinor', seed: 97, density: 0.3, leadDuty: 0.5, vib: 0.025, vibRate: 4,
    leadLo: 7, leadHi: 14, leadStart: 9, tomPitch: 70, ambience: 'drone', ambGain: 0.7, padVib: 0.004, counter: false,
    form: ['A', 'B', 'A2', 'C'],
    sections: {
      A: { prog: [0, 1, 0, 4], bass: 'pedal', harm: 'pad', drums: 'heartbeat', lead: { motif: 'A', sparse: true } },
      B: { prog: [5, 3, 1, 4], bass: 'half', harm: 'pad', drums: 'heart2', lead: { motif: 'B', start: 11 } },
      C: { prog: [0, 0, 1, 4], bass: 'pedal', harm: 'arp', drums: null, lead: null },
    },
    arpRate: 0.06,
  },
  // Grab der Helden: feierlich, hymnisch, Orgel und Glocken
  hero_tomb: {
    bpm: 66, root: 57, scale: 'dorian', seed: 101, density: 0.4, leadInst: 'bell', leadLo: 7, leadHi: 15, leadStart: 9,
    ambience: 'drone', ambGain: 0.4, echo: 0.45, echoSteps: 6, counter: false, fillInst: 't', tomPitch: 75,
    form: ['A', 'B', 'A2', 'C'],
    sections: {
      A: { prog: [0, 5, 3, 4], bass: 'pedal', harm: 'organ', drums: null, lead: { motif: 'A' } },
      B: { prog: [3, 0, 6, 4], bass: 'pedal', harm: 'organ', drums: 'pulse', lead: { motif: 'B', start: 11 } },
      C: { prog: [5, 6, 0, 0], bass: 'pedal', harm: 'bells', drums: null, lead: { motif: 'C', density: 0.25, sparse: true } },
    },
  },
};

// ─── Ausfuehren ─────────────────────────────────────────────────────────────
const outDir = process.argv[2];
if (!outDir) { console.error('Aufruf: node gen_music.js <ausgabeordner> [track ...]'); process.exit(1); }
fs.mkdirSync(outDir, { recursive: true });
const only = process.argv.slice(3);
for (const [name, cfg] of Object.entries(TRACKS)) {
  if (only.length && !only.includes(name)) continue;
  const song = new Song(cfg);
  const buf = song.render();
  let peak = 0, nan = false;
  for (const v of buf) { if (Number.isNaN(v)) nan = true; peak = Math.max(peak, Math.abs(v)); }
  if (nan) throw new Error(name + ': ungueltige Samples (NaN)');
  writeWav(path.join(outDir, name + '.wav'), buf);
  const seam = Math.abs(buf[0] - buf[buf.length - 1]);
  console.log(`${name.padEnd(17)} ${(buf.length / RATE).toFixed(1).padStart(6)}s  ${song.totalBars} Takte  ${cfg.bpm} BPM  Spitze ${peak.toFixed(2)}  Naht ${seam.toFixed(3)}`);
}
