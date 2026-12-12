// Neuer Weltboden (Probe: Wiese & Wald) im Stil der Stilprobe.
// Biom je Kachel aus biome_tex (R = Wiese, G = Wald), Grenzen mit Pinselstrich-Rauschen verschoben.
// Alle Farben sind exakt Palettenfarben (Rampenstufen, kein Dithering). Kacheln anderer Biome
// werden verworfen – dort bleibt die alte Kachelgrafik sichtbar.
shader_type canvas_item;

uniform sampler2D biome_tex : filter_nearest, repeat_disable;
uniform sampler2D biome_soft : filter_linear, repeat_disable;
uniform vec2 biome_origin;      // erste Kachel der Textur
uniform float biome_size = 96.0; // Kacheln je Seite
uniform float tile_px = 64.0;

varying vec2 world_pos;

// Rampen (Palette B)
const vec3 MEADOW[6] = vec3[6](vec3(0.012,0.325,0.184), vec3(0.067,0.431,0.145), vec3(0.259,0.506,0.086),
                               vec3(0.404,0.580,0.047), vec3(0.616,0.690,0.200), vec3(0.812,0.824,0.424));
const vec3 FOREST[5] = vec3[5](vec3(0.008,0.216,0.157), vec3(0.012,0.325,0.184), vec3(0.067,0.431,0.145),
                               vec3(0.259,0.506,0.086), vec3(0.404,0.580,0.047));
const vec3 LITTER[5] = vec3[5](vec3(0.133,0.094,0.063), vec3(0.373,0.188,0.161), vec3(0.333,0.329,0.243),
                               vec3(0.506,0.271,0.188), vec3(0.451,0.439,0.345));
const vec3 FLOWERS[4] = vec3[4](vec3(0.988,0.953,0.851), vec3(1.0,0.925,0.584), vec3(0.965,0.867,0.765), vec3(0.988,0.953,0.851));

float hash(vec2 p) { p = fract(p * vec2(123.34, 456.21)); p += dot(p, p + 45.32); return fract(p.x * p.y); }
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
vec3 meadow(float s) { return MEADOW[int(round(clamp(s, 0.0, 1.0) * 5.0))]; }
vec3 forest(float s) { return FOREST[int(round(clamp(s, 0.0, 1.0) * 4.0))]; }
vec3 litter(float s) { return LITTER[int(round(clamp(s, 0.0, 1.0) * 4.0))]; }

void vertex()
{
	world_pos = (MODEL_MATRIX * vec4(VERTEX, 0.0, 1.0)).xy;
}

void fragment()
{
	vec2 p = floor(world_pos) + 0.5;                       // ganze Weltpixel
	float sa = 0.9394;                                     // cos(-0.35): Strichrichtung leicht schräg
	float sb = -0.3429;                                    // sin(-0.35)
	vec2 uv = vec2(p.x * sa - p.y * sb, p.x * sb + p.y * sa);

	// Biomgrenze: Kachel an einer mit Rauschen verschobenen Position
	vec2 warp = vec2(fbm(uv * vec2(0.010, 0.05), 3), fbm(uv * vec2(0.010, 0.05) + 31.7, 3)) - 0.5;
	vec2 bp = p + warp * 70.0 + (vec2(fbm(uv * vec2(0.035, 0.18), 2), fbm(uv * vec2(0.035, 0.18) + 7.3, 2)) - 0.5) * 14.0;
	vec2 tile = floor(bp / tile_px) - biome_origin;
	if (tile.x < 0.0 || tile.y < 0.0 || tile.x >= biome_size || tile.y >= biome_size) discard;
	vec4 b = texture(biome_tex, (tile + 0.5) / biome_size);
	bool is_forest = b.g > 0.5;
	if (!is_forest && b.r < 0.5) discard;                  // anderes Biom: alte Grafik
	float forest_w = texture(biome_soft, (p / tile_px - biome_origin) / biome_size).g; // weicher Waldanteil

	float big = fbm(p * 0.004, 3);                          // große helle/dunkle Flächen
	float strokes = fbm(uv * vec2(0.035, 0.16), 3);         // lange Pinselstriche
	float fine = fbm(uv * vec2(0.11, 0.5), 2);
	vec3 col;
	if (!is_forest)
	{
		float s = 0.52 + (big - 0.5) * 0.36 + (strokes - 0.5) * 0.10 + (fine - 0.5) * 0.05 - 0.12 * smoothstep(0.05, 0.6, forest_w);
		col = meadow(s);
	}
	else
	{
		float s = 0.46 + (big - 0.5) * 0.30 + (strokes - 0.5) * 0.12 + (fine - 0.5) * 0.05;
		col = forest(s);
		float lit = fbm(uv * vec2(0.02, 0.07) + 11.0, 3);   // Laub- und Erdflecken
		if (lit > 0.60) col = litter(s + (lit - 0.60) * 0.8 - 0.05);
	}

	// Grashalme: je 16×16-Zelle höchstens ein kurzer Strich, dunkler Fuß, helle Spitze
	vec2 cell = floor(p / 16.0);
	float h = hash(cell + 3.1);
	if (h < 0.85)
	{
		vec2 root = cell * 16.0 + vec2(2.0 + floor(hash(cell + 7.7) * 11.0), 7.0 + floor(hash(cell + 1.9) * 9.0)) + 0.5;
		float len = 3.0 + floor(hash(cell + 5.3) * 4.0);
		float lean = (hash(cell + 9.1) - 0.3) * 0.8;
		float k = root.y - p.y;
		if (k >= 0.0 && k < len && abs(p.x - (root.x + round(lean * k))) < 0.5)
		{
			float t = k / (len - 1.0);
			float s = 0.30 + 0.50 * t + (big - 0.5) * 0.25;
			col = is_forest ? forest(s) : meadow(s);
		}
	}

	// Blumen in kleinen Gruppen, nur auf der Wiese
	if (!is_forest)
	{
		vec2 gc = floor(p / 150.0);
		if (hash(gc + 0.7) < 0.45 && forest_w < 0.2)
		{
			vec2 center = gc * 150.0 + 30.0 + vec2(hash(gc + 2.2), hash(gc + 4.4)) * 90.0;
			vec3 fc = FLOWERS[int(hash(gc + 6.6) * 3.99)];
			for (int n = 0; n < 7; n++)
			{
				vec2 fp = floor(center + (vec2(hash(gc + float(n) * 1.37), hash(gc + float(n) * 2.71)) - 0.5) * vec2(28.0, 16.0)) + 0.5;
				bool wide = hash(gc + float(n) * 3.33) < 0.4;
				if (at(p, fp) || (wide && at(p, fp + vec2(1.0, 0.0)))) col = fc;
				else if (at(p, fp + vec2(0.0, 1.0))) col = MEADOW[1];
			}
		}
	}
	COLOR = vec4(col, 1.0);
}
