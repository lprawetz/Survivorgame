// Gelände lesen und Nebel in der Tiefe – gemeinsam für Boden (WorldGround), Bewuchs (WindSway, WorldObject) und
// deren Schatten (PaletteShadow). Werte setzt WorldArtLayer (SetTerrainParameters, UpdateFog).

// Gelände (Terrain.TerrainMap), je Chunk eine Lage zu 130 × 130 Texeln (8 px, 1 Texel Rand):
// R = Höhe / 1024 px, G = Nähe zum Weg (1 = Wegmitte), B = Felskuppe,
// A = 1, wenn es hier Gelände gibt, dazu bis 0,4 für den Abstand zum Bachufer (WorldGround, brookAt)
uniform sampler2DArray terrain_tex : filter_linear, repeat_disable;
uniform int terrain_slots = 10;
uniform float chunk_px = 1024.0;

uniform float fog_eye = 0.0;        // Höhe der Gruppe
uniform float fog_reach = 1.0;      // so viel tiefer als üblich muss etwas liegen, um im Nebel zu verschwinden
uniform float fog_strength = 0.0;   // 0 = unten (kein Nebel), 1 = hoch oben im Gebirge
uniform vec3  fog_color = vec3(0.71, 0.83, 0.86);
uniform bool  haze_on = false;      // immer leichter Dunst nach Entfernung zur Bildmitte
uniform vec2  haze_center;

vec4 terrain(vec2 q)
{
	vec2 c = floor(q / chunk_px);
	vec2 k = mod(c, float(terrain_slots));   // nicht %: bei negativen Zahlen undefiniert
	vec2 t = (q - c * chunk_px) / 8.0 + 1.0;
	return textureLod(terrain_tex, vec3(t / (chunk_px / 8.0 + 2.0), round(k.y * float(terrain_slots) + k.x)), 0.0) * vec4(1024.0, 1.0, 1.0, 1.0);
}

float fogHash(vec2 p) { p = mod(p, 289.0); p = fract(p * vec2(123.34, 456.21)); p += dot(p, p + 45.32); return fract(p.x * p.y); }
float fogNoise(vec2 p)
{
	vec2 i = floor(p), f = fract(p);
	vec2 u = f * f * (3.0 - 2.0 * f);
	return mix(mix(fogHash(i), fogHash(i + vec2(1.0, 0.0)), u.x), mix(fogHash(i + vec2(0.0, 1.0)), fogHash(i + vec2(1.0, 1.0)), u.x), u.y);
}

// Nebel an einem Punkt p der Höhe h: nur, was deutlich tiefer liegt als die Gruppe, dazu ziehende Bänke.
// In Stufen, damit es zur Pixelgrafik passt.
// Dazu kommt leichter Dunst nach Entfernung (unabhängig von den Spielern); fog_eye ist die Höhe
// des tiefsten Spielers: Solange einer unten ist, bleibt das Tal klar.
float heightFog(vec2 p, float h, float time)
{
	float haze = haze_on ? smoothstep(700.0, 2400.0, distance(p, haze_center)) * 0.30 : 0.0;
	if (fog_strength <= 0.0 && haze <= 0.0) return 0.0;
	float below = (fog_eye - h) / fog_reach;
	float base = smoothstep(70.0, 220.0, below) * 0.66;
	float n = fogNoise(p * 0.0021 + vec2(time * 0.020, time * 0.008)) * 0.65 + fogNoise(p * 0.0052 - vec2(time * 0.013, 0.0)) * 0.35;
	float bank = smoothstep(0.48, 0.70, n) * smoothstep(50.0, 160.0, below) * 0.50;
	float valley = (1.0 - (1.0 - base) * (1.0 - bank)) * fog_strength;
	return floor((1.0 - (1.0 - valley) * (1.0 - haze)) * 8.0 + 0.5) / 8.0;
}
