// Boden und Gebirge der Gebirgsprobe: Höhenkarte schräg von oben, Licht aus Westen,
// Schlagschatten, Felsschichten, Schnee, Wolkenschatten und Dunst. Farben aus der Spielpalette,
// in Stufen (kein Verlauf), damit es zur Pixelgrafik passt.
shader_type canvas_item;
#include "res://Shaders/MountainCommon.gdshaderinc"

varying vec2 wpos;

// Palette (Assets/Palette/Survivorgame_Palette.gpl)
const vec3 GRAS_2 = vec3(3.0, 83.0, 47.0) / 255.0;
const vec3 GRAS_3 = vec3(17.0, 110.0, 37.0) / 255.0;
const vec3 GRAS_4 = vec3(66.0, 129.0, 22.0) / 255.0;
const vec3 GRAS_5 = vec3(103.0, 148.0, 12.0) / 255.0;
const vec3 GRAS_6 = vec3(157.0, 176.0, 51.0) / 255.0;
const vec3 ERDE_2 = vec3(129.0, 69.0, 48.0) / 255.0;
const vec3 ERDE_3 = vec3(159.0, 95.0, 58.0) / 255.0;
const vec3 ERDE_4 = vec3(186.0, 129.0, 80.0) / 255.0;
const vec3 ERDE_5 = vec3(207.0, 171.0, 119.0) / 255.0;
const vec3 STEIN_1 = vec3(57.0, 57.0, 41.0) / 255.0;
const vec3 STEIN_2 = vec3(85.0, 84.0, 62.0) / 255.0;
const vec3 STEIN_3 = vec3(115.0, 112.0, 88.0) / 255.0;
const vec3 NEUTRAL_5 = vec3(157.0, 139.0, 125.0) / 255.0;
const vec3 KG_1 = vec3(22.0, 31.0, 48.0) / 255.0;
const vec3 KG_2 = vec3(46.0, 62.0, 83.0) / 255.0;
const vec3 KG_3 = vec3(80.0, 102.0, 122.0) / 255.0;
const vec3 WIND_1 = vec3(124.0, 151.0, 163.0) / 255.0;
const vec3 WIND_2 = vec3(150.0, 184.0, 195.0) / 255.0;
const vec3 WIND_3 = vec3(181.0, 212.0, 219.0) / 255.0;
const vec3 WIND_4 = vec3(214.0, 237.0, 238.0) / 255.0;
const vec3 NEUTRAL_7 = vec3(252.0, 243.0, 217.0) / 255.0;
const vec3 WASSER_2 = vec3(31.0, 52.0, 141.0) / 255.0;
const vec3 WASSER_3 = vec3(26.0, 81.0, 189.0) / 255.0;
const vec3 WASSER_4 = vec3(34.0, 121.0, 220.0) / 255.0;
const vec3 WASSER_5 = vec3(69.0, 162.0, 236.0) / 255.0;
const vec3 WASSER_6 = vec3(134.0, 202.0, 244.0) / 255.0;

float hash(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }
float vnoise(vec2 p)
{
	vec2 i = floor(p), f = fract(p);
	vec2 u = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash(i), hash(i + vec2(1, 0)), u.x), mix(hash(i + vec2(0, 1)), hash(i + vec2(1, 1)), u.x), u.y);
}
float fbm(vec2 p)
{
	float v = 0.0, a = 0.5;
	for (int i = 0; i < 4; i++) { v += a * vnoise(p); p *= 2.03; a *= 0.5; }
	return v;
}

vec3 ramp(vec3 a, vec3 b, vec3 c, vec3 d, int i)
{
	i = clamp(i, 0, 3);
	return i == 0 ? a : i == 1 ? b : i == 2 ? c : d;
}

void vertex()
{
	wpos = (MODEL_MATRIX * vec4(VERTEX, 0.0, 1.0)).xy;
}

/// Farbe des Geländepunkts hit (Boden x, Boden y, sichtbare Höhe).
vec3 shade(vec3 hit)
{
	vec2 p = hit.xy;
	float te = hit.z;      // sichtbare Höhe (abgesenkt / ausgeblendet)
	float t = mt_h(p);     // echte Höhe: bestimmt Fels, Schnee, Schichten

	// Normale aus der Höhenkarte
	const float NE = 8.0;
	float hx = (mt_h(p + vec2(NE, 0.0)) - mt_h(p - vec2(NE, 0.0))) / (2.0 * NE);
	float hy = (mt_h(p + vec2(0.0, NE)) - mt_h(p - vec2(0.0, NE))) / (2.0 * NE);
	float slope = length(vec2(hx, hy));
	// Licht nach der sichtbaren (abgesenkten) Form
	float sk = mt_sink(p.y);
	vec3 n = normalize(vec3(-hx * sk, -hy * sk, 1.0));

	// Licht aus Westen und von oben: die sichtbaren Südhänge bleiben hell, Osthänge liegen im Schatten
	vec3 L = normalize(vec3(-0.62, 0.12, 0.78));
	float diff = clamp(dot(n, L), 0.0, 1.0);

	// Schlagschatten: Richtung Sonne laufen und prüfen, ob Gelände den Strahl überragt
	vec2 sunDir = normalize(L.xy);
	float rise = L.z / length(L.xy);
	float shade = 1.0;
	for (int i = 1; i <= 22; i++)
	{
		float d = float(i) * 36.0;
		if (mt_h(p + sunDir * d) > t + d * rise + 4.0) { shade = 0.0; break; }
	}

	// Mulden und Wandfüße dunkler (Umgebungsverdeckung)
	float avg = 0.25 * (mt_h(p + vec2(70.0, 0.0)) + mt_h(p - vec2(70.0, 0.0)) + mt_h(p + vec2(0.0, 70.0)) + mt_h(p - vec2(0.0, 70.0)));
	float ao = clamp((avg - t) / 180.0, 0.0, 1.0);

	// Wolkenschatten ziehen langsam über alles
	float cloud = fbm(p * 0.0008 + vec2(TIME * 0.010, TIME * 0.004));
	float cloudShade = step(0.6, cloud);

	float light = diff * mix(0.5, 1.0, shade);
	int lv = int(floor(light * 4.2)) - int(ao * 1.6 + 0.3) - int(cloudShade);

	vec3 col;
	float water = mt_water(p) + (vnoise(p * 0.05) - 0.5) * 0.12;
	if (water > 0.5)
	{
		// Bergsee: Wellen glitzern, am Ufer heller
		int w = 1 + int(vnoise(p * 0.04 + vec2(TIME * 0.25, 0.0)) > 0.72) - int(shade < 0.5) - int(cloudShade);
		col = water < 0.56 ? WASSER_6 : ramp(WASSER_2, WASSER_3, WASSER_4, WASSER_5, w);
	}
	else if (t < 2.0)
	{
		// Talboden: Wiese mit Flecken, Pfad aus Erde
		float patchN = fbm(p * 0.004);
		int g = 2 + int(patchN > 0.62) - int(patchN < 0.38);
		g -= int(shade < 0.5) + int(ao * 1.8 + 0.2) + int(cloudShade);
		col = g <= 0 ? GRAS_2 : g == 1 ? GRAS_3 : g == 2 ? GRAS_4 : g == 3 ? GRAS_5 : GRAS_6;
		float path = mt_path(p) + (vnoise(p * 0.08) - 0.5) * 0.5;
		if (path > 0.5)
		{
			int e = 2 - int(shade < 0.5) - int(cloudShade) + int(vnoise(p * 0.2) > 0.8);
			col = ramp(ERDE_2, ERDE_3, ERDE_4, ERDE_5, e);
		}
	}
	else
	{
		// Steile Wände werden schräg von oben gestreckt gezeichnet: ihr Muster läuft deshalb über die
		// Höhe t statt über den Bodenpunkt (sonst entstehen senkrechte Streifen)
		bool cliff = slope > 1.3;
		vec2 tex = cliff ? vec2(p.x + p.y * 0.4, t * 2.0) : p;
		// Höhenstufen (Docs/Generierungsregeln.md, Regel 3): Hochweide → Baumgrenze → lückige Matten → Fels
		// → Schnee. Nordhänge liegen im Schatten, dort sinken die Grenzen (mt_cold, wie im C#-Bewuchs).
		float cold = mt_cold(p);
		float treeLine = 430.0 - cold + (fbm(p * 0.01) - 0.5) * 40.0;
		float snowLine = 820.0 - 1.5 * cold + (fbm(p * 0.003) - 0.5) * 160.0;
		bool snow = (t > snowLine && slope < 1.0) || (t > snowLine + 250.0 && slope < 1.6);
		bool meadow = !snow && ((t < 60.0 && slope < 1.0) || (slope < 0.75 && t < treeLine));                      // Hochweide
		bool matte  = !snow && !meadow && slope < 0.75 && t < treeLine + 150.0
		           && fbm(p * 0.02) > 0.42 + (t - treeLine) / 300.0;                                               // alpine Matten, lückig
		if (!meadow && !matte)
		{
			// Felsschichten: waagerechte Bänder in Weltöhe – machen die Höhe ablesbar
			float strata = fract(t / 46.0 + (fbm(tex * vec2(0.004, 0.002)) - 0.5) * 1.1);
			if (!snow && strata < 0.09) lv -= 1;
			if (!snow) lv += int(fbm(tex * 0.009 + 7.0) > 0.62) - int(fbm(tex * 0.009 + 7.0) < 0.36); // Felspartien
			if (!snow && cliff && vnoise(tex * vec2(0.11, 0.012)) > 0.84) lv -= 1; // senkrechte Risse in Wänden
		}
		else
		{
			float patchN = fbm(p * 0.004 + 31.0);
			lv += int(patchN > 0.62) - int(patchN < 0.38) - int(matte);
		}
		float path = mt_path(p) + (vnoise(p * 0.08) - 0.5) * 0.5;

		if (snow)                         col = ramp(WIND_2, WIND_3, WIND_4, NEUTRAL_7, lv);
		else if (path > 0.5 && slope < 0.8) col = ramp(ERDE_2, ERDE_3, ERDE_4, ERDE_5, lv);
		else if (meadow || matte)         col = ramp(GRAS_2, GRAS_3, GRAS_4, GRAS_5, lv);
		else if (t < treeLine + fbm(tex * 0.005) * 160.0) col = ramp(STEIN_1, STEIN_2, STEIN_3, NEUTRAL_5, lv);
		else                              col = ramp(KG_1, KG_2, KG_3, WIND_1, lv);
		if (lv < -1) col *= 0.8;
	}

	// Dunst (Blick hinab, Entfernung) und ziehende Nebelbänke in den Tälern
	float d2 = distance(p, mt_player.xy);
	float mist = smoothstep(0.5, 0.78, fbm(p * 0.0015 + vec2(TIME * 0.018, TIME * 0.007)))
	           * (1.0 - smoothstep(30.0, 260.0, te)) * smoothstep(500.0, 1500.0, d2) * 0.65;
	float fog = 1.0 - (1.0 - mt_fog(p, te)) * (1.0 - mist);
	fog = floor(fog * 6.0 + 0.5) / 6.0;
	return mix(col, mt_fog_color, fog);
}

/// Liegt der Punkt g im Berg (über der Schnitthöhe)?
bool solid(vec2 g, float lim) { return mt_h(g) > lim; }

vec3 slice(vec2 s, float front)
{
	float z = mt_player.z;
	float lim = z + 24.0;
	vec2 g = mt_ground(s, z);
	if (!solid(g, lim)) return shade(mt_ray_cut(s, true));
	// Randlinie: ein Nachbar (2–3 px) liegt außerhalb
	const float W = 3.0;
	bool rim = !solid(g + vec2(W, 0.0), lim) || !solid(g - vec2(W, 0.0), lim)
	        || !solid(g + vec2(0.0, W), lim) || !solid(g - vec2(0.0, W), lim);
	// Farbe passend zum verdeckenden Fels davor: unten Erdgestein, oben kühler Fels
	bool high = front > 480.0;
	if (rim) return high ? KG_1 : STEIN_1;
	return high ? KG_2 : STEIN_2;
}

void fragment()
{
	vec2 s = (floor(wpos / 2.0) + 0.5) * 2.0; // 2-px-Raster wie die Sprites
	vec3 hit = mt_ray(s);
	vec3 col = shade(hit);
	// Sichtbereich: Fels vor der Figur wird durchsichtig. Darunter erscheint ein waagerechter Schnitt auf
	// Höhe der Figur: Berginneres als einfarbige Fläche mit dunkler Randlinie (die Höhenlinie liegt fest in
	// der Welt und wandert nicht mit), daneben das Gelände ohne den verdeckenden Fels.
	float see = mt_see(s);
	if (see > 0.01 && mt_in_front(hit))
		col = mix(col, slice(s, mt_h(hit.xy)), see);
	COLOR = vec4(col, 1.0);
}
