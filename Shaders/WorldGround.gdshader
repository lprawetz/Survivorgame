// Weltboden im Stil der Stilprobe – alle Biome.
// biome_tex (1 Pixel je Kachel, nächster Nachbar): R = Biom-Index + 1 (0 = nicht geladen), G = Wald, B = Wasser.
// biome_soft ist dieselbe Textur weich gefiltert: G = Waldanteil, B = Wasseranteil, A = Glut (für Ufer und Waldrand).
// Biomgrenzen werden mit Pinselstrich-Rauschen verschoben. Alle Farben sind exakt Palettenfarben
// (Rampenstufen, kein Dithering). Wasser und Lava bewegen sich in ganzen Schritten (Pixel-Look).
shader_type canvas_item;

uniform sampler2D biome_tex : filter_nearest, repeat_disable;
uniform sampler2D biome_soft : filter_linear, repeat_disable;
uniform vec2 biome_origin;      // erste Kachel der Textur
uniform float biome_size = 96.0; // Kacheln je Seite
uniform float tile_px = 64.0;
uniform float snow_line = 680.0;   // Höhe, ab der im Gebirge Schnee liegt
#include "res://Shaders/HeightFog.gdshaderinc"
#include "res://Shaders/Lift.gdshaderinc"

varying vec2 world_pos;

// Palette B (65 Farben, Reihenfolge wie Survivorgame_Palette.gpl)
const vec3 PAL[65] = vec3[65](
	vec3(0.106,0.020,0.110), // 0 Neutral_1
	vec3(0.200,0.125,0.224), // 1 Neutral_2
	vec3(0.306,0.255,0.357), // 2 Neutral_3
	vec3(0.416,0.396,0.490), // 3 Neutral_4
	vec3(0.616,0.545,0.490), // 4 Neutral_5
	vec3(0.788,0.737,0.655), // 5 Neutral_6
	vec3(0.988,0.953,0.851), // 6 Neutral_7
	vec3(0.008,0.216,0.157), // 7 Gras_1
	vec3(0.012,0.325,0.184), // 8 Gras_2
	vec3(0.067,0.431,0.145), // 9 Gras_3
	vec3(0.259,0.506,0.086), // 10 Gras_4
	vec3(0.404,0.580,0.047), // 11 Gras_5
	vec3(0.616,0.690,0.200), // 12 Gras_6
	vec3(0.812,0.824,0.424), // 13 Gras_7
	vec3(0.224,0.224,0.161), // 14 Stein_1
	vec3(0.333,0.329,0.243), // 15 Stein_2
	vec3(0.451,0.439,0.345), // 16 Stein_3
	vec3(0.086,0.122,0.188), // 17 Kuehlgrau_1
	vec3(0.180,0.243,0.325), // 18 Kuehlgrau_2
	vec3(0.314,0.400,0.478), // 19 Kuehlgrau_3
	vec3(0.373,0.188,0.161), // 20 Erde_1
	vec3(0.506,0.271,0.188), // 21 Erde_2
	vec3(0.624,0.373,0.227), // 22 Erde_3
	vec3(0.729,0.506,0.314), // 23 Erde_4
	vec3(0.812,0.671,0.467), // 24 Erde_5
	vec3(0.659,0.357,0.020), // 25 Bernstein_1
	vec3(0.792,0.498,0.031), // 26 Bernstein_2
	vec3(0.906,0.635,0.012), // 27 Bernstein_3
	vec3(0.992,0.792,0.227), // 28 Bernstein_4
	vec3(1.000,0.925,0.584), // 29 Bernstein_5
	vec3(0.678,0.196,0.008), // 30 Feuer_1
	vec3(0.796,0.322,0.016), // 31 Feuer_2
	vec3(0.918,0.443,0.020), // 32 Feuer_3
	vec3(0.996,0.592,0.188), // 33 Feuer_4
	vec3(0.345,0.031,0.106), // 34 Gefahr_1
	vec3(0.557,0.004,0.133), // 35 Gefahr_2
	vec3(0.773,0.020,0.125), // 36 Gefahr_3
	vec3(0.976,0.047,0.090), // 37 Gefahr_4
	vec3(1.000,0.624,0.635), // 38 Gefahr_5
	vec3(0.741,0.467,0.420), // 39 Haut_1
	vec3(0.843,0.604,0.522), // 40 Haut_2
	vec3(0.918,0.737,0.635), // 41 Haut_3
	vec3(0.965,0.867,0.765), // 42 Haut_4
	vec3(0.110,0.118,0.365), // 43 Wasser_1
	vec3(0.122,0.204,0.553), // 44 Wasser_2
	vec3(0.102,0.318,0.741), // 45 Wasser_3
	vec3(0.133,0.475,0.863), // 46 Wasser_4
	vec3(0.271,0.635,0.925), // 47 Wasser_5
	vec3(0.525,0.792,0.957), // 48 Wasser_6
	vec3(0.027,0.412,0.482), // 49 Tuerkis_1
	vec3(0.012,0.569,0.616), // 50 Tuerkis_2
	vec3(0.051,0.733,0.753), // 51 Tuerkis_3
	vec3(0.239,0.886,0.867), // 52 Tuerkis_4
	vec3(0.651,0.969,0.922), // 53 Tuerkis_5
	vec3(0.486,0.592,0.639), // 54 Wind_1
	vec3(0.588,0.722,0.765), // 55 Wind_2
	vec3(0.710,0.831,0.859), // 56 Wind_3
	vec3(0.839,0.929,0.933), // 57 Wind_4
	vec3(0.145,0.039,0.231), // 58 Tod_1
	vec3(0.282,0.043,0.380), // 59 Tod_2
	vec3(0.443,0.094,0.514), // 60 Tod_3
	vec3(0.608,0.184,0.616), // 61 Tod_4
	vec3(0.788,0.357,0.729), // 62 Tod_5
	vec3(0.933,0.635,0.831), // 63 Tod_6
	vec3(0.133,0.094,0.063) // 64 Tiefbraun_1
);

// Rampen als Palettenindizes (dunkel → hell), Startposition und Länge siehe R_*
const int RAMPS[130] = int[130](
	8,9,10,11,12,13,      // R_MEADOW   0  Gras_2..7
	7,8,9,10,11,          // R_FOREST   6  Gras_1..5
	64,20,15,21,16,       // R_LITTER  11  Laub/Erde
	15,16,23,24,5,        // R_SAND    16  Halbwüste
	21,22,23,24,5,        // R_DESERT  21  Erde_2..5, Neutral_6
	14,15,16,12,          // R_DRY     26  trockene Halme
	64,14,7,15,8,9,       // R_SWAMP   30  Schlamm, Moos
	17,7,18,              // R_MURK    36  Sumpfwasser
	43,44,45,46,          // R_WATER   39  Wasser_1..4
	45,46,47,             // R_SHALLOW 43  Wasser_3..5
	54,55,48,56,57,       // R_ICE     46  Wind/Wasser_6
	55,56,57,6,           // R_SNOW    51  Wind_2..4, Neutral_7
	2,15,3,16,4,5,        // R_ROCK    55  Fels (warmes Olivgrau)
	0,64,1,14,2,          // R_BASALT  61
	30,31,32,27,28,29,    // R_LAVA    66  Feuer → Bernstein
	1,2,3,4,5,            // R_ASH     72  Neutral_2..6
	64,20,1,21,15,        // R_SCAR    77  verbrannte Erde
	3,16,4,5,42,          // R_BONE    82  gebleichter Boden
	18,19,54,55,56,       // R_TOMB    87  heller Stein
	19,15,16,54,55,       // R_COLD    92  Kältesteppe
	10,16,11,12,13,       // R_HIGH    97  Hochweide
	23,24,5,6,            // R_BEACH  102  Sand am Ufer
	18,19,54,55,          // R_GRAVEL 106  Kiesel
	64,14,15,16,          // R_GRAVE  110  Friedhofserde und verwitterte Platten
	20,21,22,23,24,       // R_ROAD   114  festgetretene Erde
	17,18,19,54,55,56,    // R_PEAK   119  kühler Fels der Hochlagen
	14,15,16,4,5          // R_SCREE  125  Geröllboden
);
const int R_MEADOW = 0;
const int R_FOREST = 6;
const int R_LITTER = 11;
const int R_SAND = 16;
const int R_DESERT = 21;
const int R_DRY = 26;
const int R_SWAMP = 30;
const int R_MURK = 36;
const int R_WATER = 39;
const int R_SHALLOW = 43;
const int R_ICE = 46;
const int R_SNOW = 51;
const int R_ROCK = 55;
const int R_BASALT = 61;
const int R_LAVA = 66;
const int R_ASH = 72;
const int R_SCAR = 77;
const int R_BONE = 82;
const int R_TOMB = 87;
const int R_COLD = 92;
const int R_HIGH = 97;
const int R_BEACH = 102;
const int R_GRAVEL = 106;
const int R_GRAVE = 110;
const int R_ROAD = 114;
const int R_PEAK = 119;
const int R_SCREE = 125;

// Biome (Reihenfolge wie BiomeType)
const int B_WATER = 0;
const int B_FROZEN = 1;
const int B_SWAMP = 2;
const int B_MEADOW = 3;
const int B_FOREST = 4;
const int B_MOUNTAIN = 5;
const int B_DESERT = 6;
const int B_ICEWASTE = 7;
const int B_ICEMOUNT = 8;
const int B_VOLCANO = 9;
const int B_SEMIDESERT = 10;
const int B_HIGHLAND = 11;
const int B_WETMEADOW = 12;
const int B_FROSTCOAST = 13;
const int B_ASHPLAIN = 14;
const int B_ASHSNOW = 15;
const int B_GLACIER = 16;
const int B_SCARRED = 17;
const int B_COLDSTEPPE = 18;
const int B_ISLAND = 19;
const int B_DRAGON = 20;
const int B_TOMB = 21;
const int B_SHALLOWS = 22;
const int B_LAVA = 23;
const int B_COOLED = 24;

const int FLOWERS[4] = int[4](6, 29, 42, 62); // Neutral_7, Bernstein_5, Haut_4, Tod_5

// Weit vom Ursprung reicht die Genauigkeit nicht (Streifen im Boden): dort wiederholt sich das Rauschen alle 289 Zellen.
// Dasselbe in WaterMap.Hash.
float hash(vec2 p) { p = mod(p, 289.0); p = fract(p * vec2(123.34, 456.21)); p += dot(p, p + 45.32); return fract(p.x * p.y); }
float vnoise(vec2 p)
{
	vec2 i = floor(p), f = fract(p);
	vec2 u = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash(i), hash(i + vec2(1.0, 0.0)), u.x), mix(hash(i + vec2(0.0, 1.0)), hash(i + vec2(1.0, 1.0)), u.x), u.y);
}
float fbm(vec2 p, int oct)
{
	float v = 0.0, a = 0.5, n = 0.0;
	for (int i = 0; i < 4; i++)
	{
		if (i >= oct) break;
		v += vnoise(p) * a; n += a; p = p * 2.03 + vec2(17.1, 9.7); a *= 0.5;
	}
	return v / n;
}
bool at(vec2 a, vec2 b) { return abs(a.x - b.x) < 0.5 && abs(a.y - b.y) < 0.5; }
vec3 ramp(int off, int n, float s) { return PAL[RAMPS[off + int(round(clamp(s, 0.0, 1.0) * float(n - 1)))]]; }
int rampLen(int off)
{
	if (off == R_MEADOW || off == R_SWAMP || off == R_ROCK || off == R_LAVA || off == R_PEAK) return 6;
	if (off == R_DRY || off == R_WATER || off == R_SNOW || off == R_BEACH || off == R_GRAVEL || off == R_GRAVE) return 4;
	if (off == R_MURK || off == R_SHALLOW) return 3;
	return 5;
}
vec3 rp(int off, float s) { return ramp(off, rampLen(off), s); }

// Dünne Linien (Risse, Lavaadern): Abstand zur 0,5-Höhenlinie eines Rauschfelds
float ridge(vec2 p, float freq, float seed) { return abs(fbm(p * freq + seed, 3) - 0.5); }
// Riss: dünne Linie, aber nur abschnittsweise sichtbar
bool crack(vec2 p, float freq, float seed, float w) { return ridge(p, freq, seed) < w && fbm(p * 0.011 + seed * 3.7, 2) > 0.52; }


// ─── Gelände ──────────────────────────────────────────────────────────────

const float TREE_LINE = 150.0;    // Höhenstufen wie im Bewuchs (TerrainMap.TreeLine, ShrubLine)
const float SHRUB_LINE = 250.0;

// Grobe Abdunkelung auf die nächste Palettenfarbe (nur für schmale Säume)
vec3 darker(vec3 c)
{
	vec3 want = c * 0.62;
	float best = 1e9; vec3 res = c;
	for (int i = 0; i < 65; i++) { vec3 d = want - PAL[i]; float dd = dot(d, d); if (dd < best) { best = dd; res = PAL[i]; } }
	return res;
}

// Bach: Abstand zum Ufer in px (innen positiv, −48 = weit weg)
float brookAt(vec4 ter) { return ((ter.a > 0.5 ? ter.a - 1.0 : ter.a) / 0.4 - 0.5) * 96.0; }

// Runde Steine auf versetztem Raster: Helligkeit 0 … 1 (Licht von links oben), −1 = Lücke, −2 = Schatten unter dem Stein
float stoneAt(vec2 p, float cell, float seed, float chance)
{
	vec2 c0 = floor(p / cell);
	float best = -1.0;
	for (int y = -1; y <= 1; y++)
		for (int x = -1; x <= 1; x++)
		{
			vec2 c = c0 + vec2(float(x), float(y));
			if (hash(c + seed) > chance) continue;
			vec2 m = (c + 0.5 + (vec2(hash(c + seed + 1.7), hash(c + seed + 3.1)) - 0.5) * 0.55) * cell;
			vec2 r = cell * vec2(0.32 + 0.20 * hash(c + seed + 4.3), 0.26 + 0.14 * hash(c + seed + 5.9));
			vec2 d = (p - m) / r;
			float a = dot(d, d);
			if (a < 1.0) best = max(best, clamp(0.45 - d.x * 0.22 - d.y * 0.42 + (hash(c + seed + 8.1) - 0.5) * 0.35, 0.0, 1.0));
			else if (best < 0.0) { vec2 e = (p - m - vec2(1.0, 2.0)) / r; if (dot(e, e) < 1.0) best = -2.0; }
		}
	return best;
}

void vertex()
{
	world_pos = (MODEL_MATRIX * vec4(VERTEX, 0.0, 1.0)).xy;
}

// ─── Fels wie in der Gebirgsprobe ─────────────────────────────────────────

const vec3  SUN = vec3(-0.6178, 0.1196, 0.7772);   // Licht aus Westen und von oben (Südhänge bleiben hell)
const vec2  SUN_DIR = vec2(-0.9818, 0.1901);       // Richtung zur Sonne am Boden
const float SUN_RISE = 1.235;                      // Steigung des Sonnenstrahls
const float STRATA = 46.0;                         // Felsschichten: ein Band je so viel Höhe

// Gesperrt (Felswand oder Massiv) am Bildpunkt q?
bool cliffAt(vec2 q) { return groundAt(q + vec2(0.0, terrain(q).r)).b >= 1.5; }

// Farbe des sichtbaren Bodens. p = Bildpunkt (Muster), g = Bodenpunkt (Biom, Licht), ter = Höhe, Weg, Fels, Bach.
// a = 0: hier ist noch nichts geladen.
vec4 paint(vec2 p, vec2 g, vec4 ter)
{
	float sa = 0.9394;                                    // cos(-0.35): Strichrichtung leicht schräg
	float sb = -0.3429;                                    // sin(-0.35)
	vec2 uv = vec2(p.x * sa - p.y * sb, p.x * sb + p.y * sa);
	float t6 = floor(TIME * 6.0) / 6.0;                    // Animation in Stufen (Pixel-Look)

	// Biomgrenze: Kachel an einer mit Rauschen verschobenen Position
	vec2 warp = vec2(fbm(uv * vec2(0.010, 0.05), 3), fbm(uv * vec2(0.010, 0.05) + 31.7, 3)) - 0.5;
	vec2 bp = g + warp * 70.0 + (vec2(fbm(uv * vec2(0.035, 0.18), 2), fbm(uv * vec2(0.035, 0.18) + 7.3, 2)) - 0.5) * 14.0;
	vec2 tile = floor(bp / tile_px) - biome_origin;
	if (tile.x < 0.0 || tile.y < 0.0 || tile.x >= biome_size || tile.y >= biome_size) return vec4(0.0);
	vec4 b = texture(biome_tex, (tile + 0.5) / biome_size);
	int id = int(round(b.r * 255.0)) - 1;
	if (id < 0) return vec4(0.0);                          // Chunk noch nicht geladen
	vec4 soft = texture(biome_soft, (bp / tile_px - biome_origin) / biome_size);
	float forest_w = texture(biome_soft, (g / tile_px - biome_origin) / biome_size).g; // weicher Waldanteil
	float water_w = soft.b;                                // weicher Wasseranteil an der Grenze
	float glow_w = soft.a;                                 // weicher Anteil glühender Lava

	float big = fbm(p * 0.004, 3);                          // große helle/dunkle Flächen
	float strokes = fbm(uv * vec2(0.035, 0.16), 3);         // lange Pinselstriche
	float fine = fbm(uv * vec2(0.11, 0.5), 2);
	float s = 0.5 + (big - 0.5) * 0.34 + (strokes - 0.5) * 0.11 + (fine - 0.5) * 0.05;

	// Gelände: Licht von links oben auf Hänge und Kuppen, dazu Schlagschatten nach rechts. Alles verschiebt nur
	// die Rampenstufe, es bleiben also Palettenfarben
	// Bäche: feine Linie über dem Boden daneben, Ufer leicht unregelmäßig
	float brook = brookAt(ter);
	if (brook > -40.0) brook += (fbm(p * 0.028 + 60.0, 2) - 0.5) * 14.0 + (fine - 0.5) * 6.0;
	bool land = id != B_WATER && id != B_LAVA && id != B_SHALLOWS && id != B_FROZEN;
	if (land && brook > 0.0) id = id == B_ICEWASTE || id == B_ICEMOUNT || id == B_FROSTCOAST || id == B_GLACIER ? B_FROZEN : B_SHALLOWS;
	if (ter.a > 0.5) s -= (big - 0.5) * 0.20;              // wo das Gelände Licht und Schatten macht, weniger aufgemalte Flächen
	if (ter.a > 0.5) s = mix(s, 0.5, 0.3);                 // das Licht der Hänge trägt, aufgemalte Flächen leiser
	vec2 grad = vec2(0.0);
	int wall = 0;
	float relief = 0.0;
	bool shaded = false;
	bool cliff = false;       // gesperrt (Felswand, Massiv)
	float lit = 0.0;          // Licht und Schatten des Geländes in Rampenanteilen
	if (ter.a > 0.5)
	{
		// Licht aus der Steigung am Boden, Schlagschatten am Boden Richtung Sonne (wie die Gebirgsprobe)
		vec2 gg = g + (vec2(vnoise(p * 0.11), vnoise(p * 0.11 + 40.0)) - 0.5) * 5.0;
		grad = vec2(groundH(gg + vec2(14.0, 0.0)) - groundH(gg - vec2(14.0, 0.0)), groundH(gg + vec2(0.0, 14.0)) - groundH(gg - vec2(0.0, 14.0))) / 28.0;
		cliff = ter.b >= 1.5;
		wall = cliff ? (grad.y < -0.3 ? 1 : 2) : 0;
		vec3 n = normalize(vec3(-grad.x, -grad.y, 1.0));
		relief = dot(n, SUN) - SUN.z + (vnoise(p * 0.03) - 0.5) * 0.04;
		for (int i = 1; i <= 16; i++)
		{
			float d = float(i) * (14.0 + 2.2 * float(i));
			if (groundH(g + SUN_DIR * d) > ter.r + d * SUN_RISE + 6.0) { shaded = true; break; }
		}
		float around = 0.25 * (groundH(g + vec2(80.0, 0.0)) + groundH(g - vec2(80.0, 0.0)) + groundH(g + vec2(0.0, 80.0)) + groundH(g - vec2(0.0, 80.0)));
		float hollow = clamp((around - ter.r) / 150.0, -0.10, 0.22);
		lit = clamp(relief * 2.4, -0.5, 0.36) - hollow - (shaded ? 0.28 : 0.0);
		if (lit < 0.0) lit = -0.5 * (1.0 - exp(lit / 0.5));     // Schatten weich begrenzt: dunkle Hänge behalten Struktur
	}
	// Wolkenschatten ziehen langsam über alles
	if (fbm(p * 0.0013 + vec2(TIME * 0.012, TIME * 0.005), 4) + (strokes - 0.5) * 0.10 > 0.64) lit -= 0.12;
	s += lit;
	vec3 col;
	int blades = -1;          // Rampe der Grashalme (−1 = keine)
	float bladeChance = 0.85;
	bool flowers = false;
	bool frozen = id == B_FROZEN || id == B_ICEWASTE || id == B_ICEMOUNT || id == B_FROSTCOAST || id == B_GLACIER || id == B_ASHSNOW;
	bool wet = id == B_WATER || id == B_FROZEN || id == B_SHALLOWS || id == B_LAVA;

	if (id == B_MEADOW || id == B_ISLAND || id == B_WETMEADOW)
	{
		float ss = s + 0.02 - 0.12 * smoothstep(0.05, 0.6, forest_w);
		if (id == B_ISLAND) ss += 0.08;
		if (id == B_WETMEADOW) ss -= 0.10;
		col = rp(R_MEADOW, ss);
		blades = R_MEADOW; flowers = forest_w < 0.2 && id != B_WETMEADOW;
		if (id == B_ISLAND && fbm(p * 0.012 + 3.0, 3) > 0.66) { col = rp(R_BEACH, s + 0.1); blades = -1; flowers = false; }
		if (id == B_WETMEADOW)
		{
			float pud = fbm(uv * vec2(0.018, 0.05) + 5.0, 3);
			if (pud > 0.64) { col = pud > 0.67 ? rp(R_SHALLOW, 0.2 + (fine - 0.5) * 0.8 + step(0.95, hash(floor(p / vec2(6.0, 2.0)) + t6)) * 0.6) : rp(R_SWAMP, 0.55); blades = -1; }
		}
	}
	else if (id == B_FOREST)
	{
		float ss = s - 0.04 + (big - 0.5) * -0.04 + (strokes - 0.5) * 0.01;
		col = rp(R_FOREST, ss);
		float lit = fbm(uv * vec2(0.02, 0.07) + 11.0, 3);   // Laub- und Erdflecken
		if (lit > 0.60) col = rp(R_LITTER, ss + (lit - 0.60) * 0.8 - 0.05);
		blades = R_FOREST;
	}
	else if (id == B_HIGHLAND)
	{
		col = rp(R_HIGH, s);
		if (fbm(p * 0.01 + 8.0, 3) > 0.63) col = rp(R_ROCK, s + 0.1 + (fine - 0.5) * 0.4);
		else { blades = R_HIGH; flowers = true; }
	}
	else if (id == B_SEMIDESERT)
	{
		col = rp(R_SAND, s);
		if (strokes > 0.55) { col = rp(R_DRY, s - 0.1 + (fine - 0.5) * 0.5); }
		blades = R_DRY; bladeChance = 0.45;
	}
	else if (id == B_DESERT)
	{
		// Dünen: Form aus dem Gelände (TerrainMap.Rolling), dazu schwache Bänder und feine Windrippel
		float dune = fract((p.y * 0.85 + p.x * 0.35 + (fbm(p * 0.003, 3) - 0.5) * 260.0) / 150.0);
		float ds = 0.55 + (dune < 0.55 ? 0.03 : -0.03) + (big - 0.5) * 0.20 + lit * 1.15;
		float rip = fract((p.y + p.x * 0.4 + fbm(p * 0.02, 2) * 18.0) / 7.0);
		if (rip < 0.16) ds -= 0.18;
		col = rp(R_DESERT, ds + (strokes - 0.5) * 0.08);
		vec2 pc = floor(p / 48.0);                          // vereinzelte Kiesel
		vec2 pp = pc * 48.0 + floor(vec2(hash(pc + 1.3), hash(pc + 2.7)) * 44.0) + 2.5;
		if (hash(pc + 9.1) < 0.12) { if (at(p, pp) || at(p, pp + vec2(1.0, 0.0))) col = PAL[16]; else if (at(p, pp + vec2(0.0, 1.0)) || at(p, pp + vec2(1.0, 1.0))) col = PAL[21]; }
	}
	else if (id == B_SWAMP)
	{
		col = rp(R_SWAMP, s - 0.05 + (strokes - 0.5) * 0.15);
		blades = R_SWAMP;
		float pool = fbm(uv * vec2(0.012, 0.03) + 2.0, 3);
		if (pool > 0.58)
		{
			col = rp(R_MURK, 0.5 + (fine - 0.5) * 0.9);
			blades = -1;
			if (pool < 0.60) col = PAL[64];                 // dunkler Schlammrand
			vec2 lc = floor(p / 36.0);                      // Seerosenblätter
			vec2 lp = lc * 36.0 + 8.0 + vec2(hash(lc + 0.3), hash(lc + 0.9)) * 20.0;
			vec2 d = (p - lp) / vec2(5.0, 3.0);
			if (hash(lc + 4.4) < 0.3 && dot(d, d) < 1.0 && !(d.x > 0.2 && abs(d.y) < 0.35)) col = d.y < -0.3 ? PAL[10] : PAL[9];
			// Blasen steigen in Stufen auf
			vec2 bc = floor(p / 28.0);
			vec2 bpx = bc * 28.0 + floor(vec2(hash(bc + 3.3), hash(bc + 5.5)) * 24.0) + 2.5;
			if (hash(bc + floor(TIME * 1.5)) < 0.08 && at(p, bpx)) col = PAL[19];
		}
	}
	else if (id == B_WATER)
	{
		float deep = smoothstep(0.55, 0.95, water_w);
		float ws = 0.30 + deep * -0.15 + (big - 0.5) * 0.45 + (strokes - 0.5) * 0.12;
		col = rp(R_WATER, ws + 0.25);
		// Lichtstreifen: kurze Wellenkämme, die langsam wandern
		vec2 wv = vec2(p.x + t6 * 9.0, p.y);
		vec2 wc = floor(wv / vec2(26.0, 9.0));
		vec2 wo = wv - wc * vec2(26.0, 9.0);
		float wlen = 6.0 + floor(hash(wc + 1.1) * 10.0);
		if (hash(wc + 7.3 + floor(t6 * 0.5)) < 0.35 && abs(wo.y - 4.0 - floor(hash(wc + 2.2) * 3.0)) < 0.5 && wo.x > 4.0 && wo.x < 4.0 + wlen)
			col = rp(R_WATER, ws + 0.55);
		if (water_w < 0.78) col = rp(R_SHALLOW, 0.35 + (fine - 0.5) * 0.6 + (0.78 - water_w) * 1.6);
		// Schaum an der Uferkante, in Stufen pulsierend
		float foam = 0.56 + 0.025 * sin(TIME * 1.4 + (p.x + p.y) * 0.02);
		if (water_w < foam && fbm(p * 0.15 + vec2(t6 * 0.7, 0.0), 2) > 0.38) col = water_w < foam - 0.03 ? PAL[6] : PAL[48];
	}
	else if (id == B_SHALLOWS)
	{
		// Seichtes Wasser: Kiesgrund scheint durch, helle Wellenlinien wandern darüber
		float bed = fbm(p * vec2(0.045, 0.06) + 3.0, 2);
		col = rp(R_SHALLOW, 0.62 + (fine - 0.5) * 0.7 + (big - 0.5) * 0.3);
		if (bed > 0.68) col = PAL[bed > 0.74 ? 50 : 46];
		vec2 gc = floor(p / 13.0);
		vec2 gp = gc * 13.0 + floor(vec2(hash(gc + 0.7), hash(gc + 1.7)) * 9.0) + 0.5;
		if (hash(gc + 4.2) < 0.20) { if (at(p, gp) || at(p, gp + vec2(1.0, 0.0))) col = PAL[55]; else if (at(p, gp + vec2(0.0, 1.0)) || at(p, gp + vec2(1.0, 1.0))) col = PAL[19]; }
		vec2 wv = vec2(p.x + t6 * 7.0, p.y);
		vec2 wc = floor(wv / vec2(22.0, 8.0));
		vec2 wo = wv - wc * vec2(22.0, 8.0);
		if (hash(wc + 5.3 + floor(t6 * 0.7)) < 0.30 && abs(wo.y - 3.5) < 0.5 && wo.x > 4.0 && wo.x < 9.0 + floor(hash(wc + 1.1) * 8.0)) col = PAL[48];
		if (!land)
		{
			// Furt im Fluss: Kiesbänke und Steine zeigen, dass man hier durchgehen kann
			float bar = fbm(uv * vec2(0.012, 0.035) + 15.0, 3);
			if (bar > 0.52) col = bar > 0.545 ? rp(R_GRAVEL, 0.35 + (fine - 0.5) * 0.9) : PAL[46];
			float st = stoneAt(p, 21.0, 5.0, clamp((bar - 0.36) * 3.2, 0.06, 0.60));
			if (st < 0.0) st = stoneAt(p, 10.0, 13.0, clamp((bar - 0.42) * 4.0, 0.0, 0.55));
			if (st >= 0.0) col = st > 0.80 ? PAL[55] : st > 0.50 ? PAL[54] : st > 0.24 ? PAL[19] : PAL[18];
			else if (st < -1.5) col = PAL[44];
		}
		if (wall == 1)
		{
			// Wasserfall: senkrechte, fallende Streifen
			float run = fbm(vec2(p.x * 0.16, p.y * 0.018 - t6 * 1.3), 2);
			col = run > 0.60 ? PAL[6] : run > 0.48 ? PAL[48] : run > 0.36 ? PAL[47] : PAL[46];
		}
	}
	else if (id == B_LAVA)
	{
		// Glühende Lava: zähe helle Bahnen, dunkle Schollen treiben darauf, zum Rand hin dunkler
		vec2 lp = p * 0.018 + (vec2(fbm(p * 0.012 + 5.0, 2), fbm(p * 0.012 + 25.0, 2)) - 0.5) * 2.2 - vec2(t6 * 0.05, t6 * 0.08);
		float hot = fbm(lp, 3);
		col = rp(R_LAVA, 0.10 + (hot - 0.30) * 1.9 + (glow_w - 0.6) * 0.5);
		float skin = fbm(p * 0.030 - vec2(t6 * 0.03, t6 * 0.05), 3);
		if (skin > 0.63) col = skin > 0.655 ? rp(R_BASALT, 0.75) : PAL[34];
		if (glow_w < 0.56) col = glow_w < 0.52 ? PAL[34] : PAL[30];
	}
	else if (id == B_COOLED)
	{
		// Erstarrt: dunkle Wülste, in wenigen Ritzen glimmt es noch
		float rope = fract(fbm(p * 0.012 + 8.0, 3) * 9.0 + p.y * 0.012);
		col = rp(R_BASALT, 0.42 + (rope < 0.18 ? -0.30 : rope > 0.75 ? 0.22 : 0.0) + (s - 0.5) * 0.7 + (fine - 0.5) * 0.3);
		if (crack(p, 0.011, 6.0, 0.006)) col = hash(floor(p / 9.0) + floor(TIME * 1.5)) < 0.5 ? PAL[30] : PAL[34];
	}
	else if (id == B_FROZEN)
	{
		col = rp(R_ICE, 0.55 + (big - 0.5) * 0.5 + (strokes - 0.5) * 0.25);
		if (crack(p, 0.006, 3.0, 0.005) || crack(p * vec2(1.0, 2.2), 0.004, 9.0, 0.004)) col = PAL[19]; // Risse
		else if (fbm(uv * vec2(0.03, 0.12) + 4.0, 3) > 0.64) col = rp(R_SNOW, 0.8);                       // Schneeverwehungen
		else if (fine > 0.72) col = PAL[57];                                                               // Glanz
	}
	else if (id == B_ICEWASTE || id == B_FROSTCOAST || id == B_GLACIER)
	{
		col = rp(R_SNOW, 0.62 + (big - 0.5) * 0.55 + (strokes - 0.5) * 0.2);
		if (id == B_FROSTCOAST && fbm(p * 0.03 + 6.0, 3) > 0.63) col = rp(R_GRAVEL, s + (fine - 0.5) * 0.8);
		if (id == B_GLACIER)
		{
			if (fbm(p * 0.008 + 2.0, 3) > 0.56) col = rp(R_ICE, 0.55 + (fine - 0.5) * 0.6);
			if (crack(p * vec2(1.0, 2.5), 0.005, 4.0, 0.005)) col = PAL[45];                               // Gletscherspalten
		}
		if (hash(p) < 0.004 + 0.003 * sin(TIME * 3.0 + p.x)) col = PAL[6];                                // Glitzern
	}
	else if (id == B_ICEMOUNT || id == B_MOUNTAIN)
	{
		// Höhenstufen: Bergwald und Weide – Sträucher und lückige Matten – Geröll und Fels – Schnee
		bool ice = id == B_ICEMOUNT;
		float t = ter.r + (fbm(p * 0.009 + 12.0, 3) - 0.5) * 90.0 + min(ter.b, 1.0) * 55.0;
		float gaps = fbm(uv * vec2(0.022, 0.06) + 3.0, 3);
		float bare = smoothstep(TREE_LINE - 30.0, SHRUB_LINE + 40.0, t);        // Anteil offener Boden
		bool grass = gaps > 0.26 + bare * 0.48;
		if (t > snow_line || (ice && t > SHRUB_LINE - 60.0 && gaps > 0.42)) col = rp(R_SNOW, min(0.62 + (s - 0.5) * 1.1, 0.80));
		else if (grass)
		{
			if (ice) { col = rp(R_SNOW, 0.6 + (s - 0.5) * 1.0); if (gaps < 0.34 + bare * 0.48) col = rp(R_COLD, s); }
			else
			{
				float low = 1.0 - smoothstep(TREE_LINE * 0.35, TREE_LINE, t);
				col = low > 0.5 ? mix(rp(R_MEADOW, s), rp(R_FOREST, s - 0.02), step(0.35, forest_w)) : rp(R_HIGH, s - 0.12);
				blades = low > 0.5 ? R_MEADOW : R_HIGH; bladeChance = 0.8; flowers = low > 0.5 && forest_w < 0.2;
			}
		}
		else
		{
			// Geröll: unten warm, oben kühl; einzelne helle Steine mit Schattenkante
			int off = ice ? R_TOMB : t > SHRUB_LINE + 110.0 ? R_PEAK : R_SCREE;
			col = rp(off, s + 0.02 + (strokes - 0.5) * 0.2 + (fine - 0.5) * 0.15);
			if (crack(p, 0.007, 1.0, 0.005)) col = rp(off, s - 0.12);              // dezent: dunkle Linien bedeuten Felskanten
			vec2 gc = floor(p / 10.0);
			vec2 gpx = gc * 10.0 + floor(vec2(hash(gc + 0.5), hash(gc + 1.5)) * 7.0) + 0.5;
			if (hash(gc + 2.5) < 0.26)
			{
				if (at(p, gpx) || at(p, gpx + vec2(1.0, 0.0)) || at(p, gpx + vec2(2.0, 0.0))) col = rp(off, s + 0.35);
				else if (at(p, gpx + vec2(0.0, 1.0)) || at(p, gpx + vec2(1.0, 1.0)) || at(p, gpx + vec2(2.0, 1.0))) col = rp(off, s - 0.3);
			}
			if (gaps > 0.20 + bare * 0.48) { blades = ice ? -1 : R_DRY; bladeChance = 0.5; }
		}
	}
	else if (id == B_VOLCANO || id == B_SCARRED)
	{
		bool scar = id == B_SCARRED;
		col = scar ? rp(R_SCAR, s + (strokes - 0.5) * 0.2) : rp(R_BASALT, s - 0.05 + (strokes - 0.5) * 0.25);
		float vein = ridge(p, scar ? 0.008 : 0.005, 7.0);
		float width = scar ? 0.010 : 0.022 + 0.01 * fbm(p * 0.01, 2);
		float flow = fbm(vec2(p.x * 0.03 - t6 * 0.6, p.y * 0.03), 2);
		if (vein < width * 0.30) col = PAL[64]; else if (vein < width * 0.5) col = rp(scar ? R_SCAR : R_BASALT, s - 0.25);   // nur Risse: was glüht, sperrt auch
		vec2 ec = floor(p / 30.0);                                                                          // Funken
		vec2 ep = ec * 30.0 + floor(vec2(hash(ec + 0.2), hash(ec + 0.8)) * 28.0) + 0.5 - vec2(0.0, mod(floor(TIME * 8.0 + hash(ec) * 40.0), 40.0));
		if (!scar && hash(ec + 6.0) < 0.12 && at(p, ep)) col = PAL[28];
		if (scar && vein > width && fbm(p * 0.01 + 4.0, 3) > 0.6) { blades = R_DRY; bladeChance = 0.35; }
	}
	else if (id == B_ASHPLAIN || id == B_ASHSNOW)
	{
		col = rp(R_ASH, s - 0.08 + (strokes - 0.5) * 0.3);
		if (id == B_ASHSNOW && fbm(uv * vec2(0.02, 0.06) + 9.0, 3) > 0.52) col = rp(R_SNOW, 0.45 + (big - 0.5) * 0.6);
		else if (crack(p, 0.009, 2.0, 0.005)) col = PAL[1];
		vec2 ec = floor(p / 40.0);
		vec2 ep = ec * 40.0 + floor(vec2(hash(ec + 0.2), hash(ec + 0.8)) * 38.0) + 0.5;
		if (id == B_ASHPLAIN && hash(ec + 3.0) < 0.10 && at(p, ep)) col = hash(ec + floor(TIME * 2.0)) < 0.5 ? PAL[32] : PAL[31]; // Glutreste
	}
	else if (id == B_COLDSTEPPE)
	{
		col = rp(R_COLD, s + (strokes - 0.5) * 0.15);
		if (fbm(uv * vec2(0.025, 0.08) + 1.0, 3) > 0.62) col = rp(R_SNOW, 0.5 + (fine - 0.5) * 0.4);
		else { blades = R_DRY; bladeChance = 0.6; }
	}
	else if (id == B_DRAGON)
	{
		col = rp(R_BONE, s + (strokes - 0.5) * 0.18);
		if (crack(p, 0.008, 5.0, 0.004)) col = PAL[3];
		vec2 fc = floor(p / 44.0);                                                                          // Knochensplitter
		vec2 fp = fc * 44.0 + floor(vec2(hash(fc + 0.4), hash(fc + 1.4)) * 36.0) + 0.5;
		float fl = 3.0 + floor(hash(fc + 2.4) * 4.0);
		if (hash(fc + 3.4) < 0.22)
		{
			vec2 d = p - fp;
			if (d.y == 0.0 && d.x >= 0.0 && d.x < fl) col = PAL[6];
			else if (d.y == 1.0 && d.x >= 0.0 && d.x < fl) col = PAL[3];
		}
		if (fbm(p * 0.01 + 30.0, 3) > 0.64) { blades = R_DRY; bladeChance = 0.4; }
	}
	else if (id == B_TOMB)
	{
		// Alter Friedhofsgrund (wie der Friedhof selbst): dunkle Erde und Moosgras, dazwischen einzelne
		// verwitterte, halb versunkene Steinplatten
		float over = fbm(p * 0.007 + 40.0, 3);
		col = rp(R_GRAVE, 0.3 + (big - 0.5) * 0.4 + (fine - 0.5) * 0.3);
		if (over > 0.47)
		{
			col = rp(R_FOREST, s - 0.15 + (strokes - 0.5) * 0.2);
			blades = R_FOREST; bladeChance = 0.6;
			if (over < 0.49) col = PAL[8];
		}
		vec2 cs = vec2(40.0, 26.0);
		float row = floor(p.y / cs.y);
		vec2 q = vec2(p.x + mod(row, 2.0) * cs.x * 0.5, p.y);
		vec2 cell = floor(q / cs);
		vec2 o = q - cell * cs;
		float stone = hash(cell + 0.5);
		float worn = fbm(p * 0.05 + cell, 2);   // Plattenränder bröckeln
		if (hash(cell + 3.0) < 0.42 && over < 0.62 && worn > 0.3)
		{
			if (o.x < 2.0 || o.y < 2.0) col = PAL[64];   // Fugen
			else
			{
				col = rp(R_GRAVE, 0.62 + stone * 0.3 + (fine - 0.5) * 0.25 + (o.y < 4.0 ? 0.12 : 0.0));
				if (worn < 0.36) col = PAL[15];
				if (fbm(p * 0.09 + 7.0, 2) > 0.66) col = PAL[8];   // Moosflecken
				blades = -1;
			}
		}
	}
	else col = rp(R_MEADOW, s);

	// Wasserfall, wo Fluss oder Bach eine Stufe zur Kamera hin hinabfällt (gestreckt gezeichnet),
	// weiße Gischt am Fuß
	if ((id == B_WATER || id == B_SHALLOWS) && grad.y < -0.45)
	{
		float run = fbm(vec2(p.x * 0.16, p.y * 0.018 - t6 * 1.3), 2);
		col = run > 0.60 ? PAL[6] : run > 0.48 ? PAL[48] : run > 0.36 ? PAL[47] : PAL[46];
		if (groundH(g + vec2(0.0, 10.0)) > ter.r - 8.0 && fbm(p * 0.12 + vec2(0.0, t6), 2) > 0.45) col = PAL[6];
	}

	// Ufer: Land neben Wasser bekommt einen Sandsaum, nasser Sand direkt an der Kante
	if (!wet && !frozen && water_w > 0.20)
	{
		bool rocky = id == B_MOUNTAIN || id == B_HIGHLAND || id == B_VOLCANO || id == B_SCARRED || id == B_ASHPLAIN || id == B_COOLED;
		col = rp(rocky ? R_GRAVEL : R_BEACH, 0.35 + (fine - 0.5) * 0.5 + (big - 0.5) * 0.3 - (water_w > 0.38 ? 0.35 : 0.0));
		blades = -1; flowers = false;
	}

	// Bachufer: feuchter, dunklerer Boden, stellenweise Kies
	if (land && !wet && !frozen && brook > -7.0)
	{
		bool rocky = id == B_MOUNTAIN || id == B_HIGHLAND || id == B_VOLCANO || id == B_SCARRED || id == B_ASHPLAIN || id == B_COOLED;
		if (fbm(p * 0.02 + 80.0, 2) > 0.52) col = rp(rocky ? R_GRAVEL : R_SAND, 0.30 + (fine - 0.5) * 0.7);
		else if (brook > -4.0) col = darker(col);
		blades = -1; flowers = false;
	}

	// Neben glühender Lava: verbrannter, rötlich angestrahlter Saum
	if (!wet && glow_w > 0.14)
	{
		col = glow_w > 0.40 ? PAL[20] : rp(R_SCAR, 0.45 + (fine - 0.5) * 0.7);
		blades = -1; flowers = false;
	}

	// Fels wie in der Gebirgsprobe – Schichten alle STRATA px Höhe, unten warmes, oben kühles Grau,
	// Schnee auf flachen Gipfeln. Steile Wände werden gestreckt gezeichnet, ihr Muster läuft deshalb über die Höhe.
	if (cliff && !wet)
	{
		float t = ter.r;
		float slope = length(grad);
		bool steep = slope > 1.3;
		vec2 tex = steep ? vec2(p.x + g.y * 0.4, t * 2.0) : p;
		bool high = t > SHRUB_LINE + 110.0 + (fbm(tex * 0.005, 2) - 0.5) * 160.0;
		int off = frozen ? R_TOMB : high ? R_PEAK : R_ROCK;
		bool snow = (t > snow_line && slope < 1.0) || (t > snow_line + 250.0 && slope < 1.6);
		float face = 0.5 + lit * 1.1;
		float strata = fract(t / STRATA + (fbm(tex * vec2(0.004, 0.002), 2) - 0.5) * 1.1);
		float part = fbm(tex * 0.02 + 7.0, 2);
		bool face_up = slope > 0.6;                                                  // Wand (sonst Kuppe des Massivs)
		if (!snow)
		{
			if (face_up && strata < 0.09) face -= 0.22;                               // Felsschichten machen die Höhe an Wänden ablesbar
			face += part > 0.66 ? 0.08 : part < 0.34 ? -0.08 : 0.0;                   // Felspartien, leise
			if (steep && vnoise(tex * vec2(0.11, 0.012)) > 0.84) face -= 0.2;        // senkrechte Risse in Wänden
		}
		col = snow ? rp(R_SNOW, 0.62 + lit * 1.2) : rp(off, face);
		if (!snow && !face_up)
		{
			// Kuppe: Geröll mit einzelnen hellen Steinen und Schattenkante, dezente Risse statt Schichten
			if (crack(p, 0.007, 1.0, 0.005)) col = rp(off, face - 0.12);
			vec2 gc = floor(p / 10.0);
			vec2 gpx = gc * 10.0 + floor(vec2(hash(gc + 0.5), hash(gc + 1.5)) * 7.0) + 0.5;
			if (hash(gc + 2.5) < 0.22)
			{
				if (at(p, gpx) || at(p, gpx + vec2(1.0, 0.0)) || at(p, gpx + vec2(2.0, 0.0))) col = rp(off, face + 0.3);
				else if (at(p, gpx + vec2(0.0, 1.0)) || at(p, gpx + vec2(1.0, 1.0)) || at(p, gpx + vec2(2.0, 1.0))) col = rp(off, face - 0.28);
			}
		}
		// Eine Bildsprache für alles, was sperrt: heller Grat oben, dunkle Linie am Fuß
		if (!cliffAt(p + vec2(0.0, 3.0))) col = off == R_ROCK ? PAL[14] : rp(off, 0.0);
		else if (!cliffAt(p - vec2(0.0, 4.0))) col = snow || frozen ? PAL[6] : rp(off, 0.95);
		blades = -1; flowers = false;
	}

	// Wege zwischen den Dörfern: ausgetretene Erde mit unregelmäßigem Rand, Kieseln und Fahrspuren
	float path = (1.0 - ter.g) * 256.0 + (fbm(p * 0.035, 3) - 0.5) * 34.0;
	if (ter.a > 0.5 && path < 42.0 && id != B_WATER && id != B_LAVA && wall == 0)
	{
		// Furt: Der Weg läuft durch, wird im Wasser aber dunkel, grau und voller Steine
		float ford = id == B_SHALLOWS ? (land ? min(brook, 12.0) : 12.0) : frozen ? -99.0 : brook;
		int off = frozen ? R_GRAVEL : R_ROAD;
		float rs = s + 0.08 + (fine - 0.5) * 0.25;
		rs -= lit * 0.45;                                                        // Weg nur halb so stark beleuchtet: Spur und Rand bleiben lesbar
		if (path > 34.0) rs -= 0.26;                                              // Rand
		else if (abs(path - 15.0) < 3.5 && strokes > 0.42) rs -= 0.20;          // Spur
		if (ford > -14.0) rs -= 0.35;                                             // nasse Erde
		col = rp(off, rs);
		vec2 pc = floor(p / 14.0);
		vec2 pp = pc * 14.0 + floor(vec2(hash(pc + 1.3), hash(pc + 2.7)) * 11.0) + 0.5;
		if (hash(pc + 9.1) < 0.22) { if (at(p, pp) || at(p, pp + vec2(1.0, 0.0))) col = PAL[5]; else if (at(p, pp + vec2(0.0, 1.0)) || at(p, pp + vec2(1.0, 1.0))) col = rp(off, rs - 0.4); }
		blades = path > 30.0 && !frozen && hash(floor(p / 16.0) + 5.0) < 0.5 ? blades : -1; flowers = false;
		if (ford > -16.0)
		{
			float stones = stoneAt(p, 19.0, 3.0, clamp(0.35 + (ford + 16.0) * 0.05, 0.0, 0.92));
			if (stones < 0.0) { float small = stoneAt(p, 9.0, 11.0, clamp(0.2 + (ford + 16.0) * 0.05, 0.0, 0.85)); if (small > -1.5 || stones > -1.5) stones = small; }
			if (stones >= 0.0) col = stones > 0.80 ? PAL[54] : stones > 0.50 ? PAL[19] : stones > 0.24 ? PAL[3] : PAL[18];
			else if (stones < -1.5) col = PAL[17];
			else if (ford > 0.0) col = fine > 0.60 ? PAL[44] : PAL[18];                 // Wasser rinnt zwischen den Steinen
			if (ford > 0.0 && stones < 0.0 && hash(floor(p / vec2(7.0, 3.0)) + floor(t6 * 0.8)) < 0.05) col = PAL[47];
			blades = -1;
		}
	}

	// Grashalme: je 16×16-Zelle höchstens ein kurzer Strich, dunkler Fuß, helle Spitze
	if (blades >= 0)
	{
		vec2 cell = floor(p / 16.0);
		float h = hash(cell + 3.1);
		if (h < bladeChance)
		{
			vec2 root = cell * 16.0 + vec2(2.0 + floor(hash(cell + 7.7) * 11.0), 7.0 + floor(hash(cell + 1.9) * 9.0)) + 0.5;
			float len = 3.0 + floor(hash(cell + 5.3) * 4.0);
			float lean = (hash(cell + 9.1) - 0.3) * 0.8;
			float k = root.y - p.y;
			if (k >= 0.0 && k < len && abs(p.x - (root.x + round(lean * k))) < 0.5)
			{
				float t = k / (len - 1.0);
				col = rp(blades, 0.30 + 0.50 * t + (big - 0.5) * 0.25);
			}
		}
	}

	// Blumen in kleinen Gruppen
	if (flowers)
	{
		vec2 gc = floor(p / 150.0);
		if (hash(gc + 0.7) < 0.45)
		{
			vec2 center = gc * 150.0 + 30.0 + vec2(hash(gc + 2.2), hash(gc + 4.4)) * 90.0;
			vec3 fc = PAL[FLOWERS[int(hash(gc + 6.6) * 3.99)]];
			for (int n = 0; n < 7; n++)
			{
				vec2 fp = floor(center + (vec2(hash(gc + float(n) * 1.37), hash(gc + float(n) * 2.71)) - 0.5) * vec2(28.0, 16.0)) + 0.5;
				bool wide = hash(gc + float(n) * 3.33) < 0.4;
				if (at(p, fp) || (wide && at(p, fp + vec2(1.0, 0.0)))) col = fc;
				else if (at(p, fp + vec2(0.0, 1.0))) col = PAL[8];
			}
		}
	}
	// Tunnel (TerrainMap, TunnelMap): Gangboden vor der Öffnung, dunkle Öffnung in der Felswand darüber
	float tf = tunnelFloor(g);
	if (tf >= 0.0)
	{
		float above = ter.r - tf;
			if (above <= 24.0) col = rp(R_GRAVEL, 0.25 + (fine - 0.5) * 0.6 + lit * 0.5);
			else if (above < 110.0) col = above > 100.0 ? rp(R_ROCK, 0.05) : PAL[0];
	}
	return vec4(col, 1.0);
}

// Sichtkreis: sichtbare Höhe am Bildpunkt s, wenn das Gelände südlich des Spielers (Fuß f) auf lim gekappt ist.
// Von der ungekappten Höhe top abwärts suchen, dann genau eingrenzen.
float hcap(vec2 q, vec4 f, float lim) { float h = groundH(q); return q.y > f.y + 6.0 ? min(h, lim) : h; }
float hiddenHit(vec2 s, vec4 f, float lim, float top)
{
	const int N = 40;
	float dt = max(top, 1.0) / float(N);
	for (int i = 0; i <= N; i++)
	{
		float t = top - float(i) * dt;
		if (hcap(s + vec2(0.0, t), f, lim) >= t)
		{
			float lo = t, up = min(t + dt, top);
			for (int k = 0; k < 5; k++)
			{
				float m = 0.5 * (lo + up);
				if (hcap(s + vec2(0.0, m), f, lim) >= m) lo = m; else up = m;
			}
			return lo;
		}
	}
	return 0.0;
}

void fragment()
{
	vec2 p = floor(world_pos) + 0.5;                       // ganze Weltpixel
	vec4 ter = terrain(p);
	vec2 g = vec2(p.x, p.y + ter.r);                       // Bodenpunkt: um die sichtbare Höhe weiter südlich
	ter = vec4(ter.r, groundAt(g).gba);
	vec4 c = paint(p, g, ter);
	if (c.a < 0.5) discard;
	vec3 col = c.rgb;
	if (lift_on)
	{
		// Sichtkreis: Gelände vor einem Spieler (südlich und höher als sein Fuß) wird durchsichtig. Darunter ein waagerechter
		// Schnitt auf Höhe der Figur (einfarbig, dunkle Randlinie, liegt fest in der Welt), daneben der Boden dahinter.
		float see = 0.0; int who = 0;
		for (int i = 0; i < 4; i++)
			if (g.y > see_foot[i].y + 6.0 && ter.r > see_foot[i].z + 40.0)
			{
				float v = seeCircle(i, p);
				if (v > see) { see = v; who = i; }
			}
		if (see > 0.01)
		{
			vec4 f = see_foot[who];
			float lim = f.z + 24.0;
			vec2 q = p + vec2(0.0, lim);
			vec3 under;
			float tq = tunnelFloor(q);
			if (tq >= 0.0 && tq < lim)
			{
				// Im Tunnel: dunkler Gang, um den Spieler Fackelschein (warme Erdtöne, nach außen dunkler)
				float d = distance(q, f.xy);
				bool wallEdge = tunnelFloor(q + vec2(4.0, 0.0)) < 0.0 || tunnelFloor(q - vec2(4.0, 0.0)) < 0.0 || tunnelFloor(q + vec2(0.0, 4.0)) < 0.0 || tunnelFloor(q - vec2(0.0, 4.0)) < 0.0;
				float torch = 1.0 - smoothstep(40.0, 190.0, d + (hash(floor(p / 3.0) + floor(TIME * 8.0)) - 0.5) * 18.0);
				under = wallEdge ? PAL[14] : torch > 0.05 ? rp(R_ROAD, torch * 0.75 - 0.1) : PAL[0];
			}
			else if (q.y > f.y + 6.0 && groundH(q) > lim)
			{
				const float W = 3.0;
				bool rim = groundH(q + vec2(W, 0.0)) <= lim || groundH(q - vec2(W, 0.0)) <= lim || groundH(q + vec2(0.0, W)) <= lim || groundH(q - vec2(0.0, W)) <= lim;
				bool high = ter.r > SHRUB_LINE + 110.0;
				under = rim ? (high ? PAL[17] : PAL[14]) : (high ? PAL[18] : PAL[15]);
			}
			else
			{
				float t = hiddenHit(p, f, lim, ter.r);
				vec2 g2 = p + vec2(0.0, t);
				vec4 c2 = paint(p, g2, vec4(t, groundAt(g2).gba));
				under = c2.a > 0.5 ? c2.rgb : col;
			}
			col = mix(col, under, see);
		}
	}
	COLOR = vec4(mix(col, fog_color, heightFog(p, ter.r, TIME)), 1.0);
}
