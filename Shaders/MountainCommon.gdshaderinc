// Gemeinsame Höhenkarten-Projektion der Gebirgsprobe (Scripts/World/Mountains/MountainProbe.cs).
//
// Die Welt ist eine Höhenkarte h(p) in Weltpixeln. Ein Geländepunkt p mit Höhe t erscheint auf dem
// Bildschirm bei  s = p + t * ((0, -lift) + persp * (p - cam)):  nach oben versetzt (Schrägsicht wie
// die übrige Weltgrafik) und leicht von der Bildmitte weg (Perspektive: Hohes rückt beim Laufen
// gegen Tiefes – daraus entsteht die Tiefenwirkung). mt_ray sucht für einen Bildpunkt den vordersten
// sichtbaren Geländepunkt: von oben (mt_hmax) nach unten, erster Treffer gewinnt.
//
// Absinken: Gelände „hinter der Kamera“ (südlich der Figur, unterhalb des Bildausschnitts) verliert
// sanft seine Höhe – wer an einem Berg vorbeiläuft, sieht ihn wegsinken statt von ihm verdeckt zu werden.
// Sichtbereich: verdeckt Fels oder ein Objekt die Figur, wird es in einem weichen Kreis um sie
// teilweise durchsichtig (nie ganz) – dahinter erscheint das Gelände, wie es ohne den Fels aussähe.
// Beides ändert nur die Darstellung, nicht das Laufen.

uniform sampler2D mt_height : filter_linear, repeat_disable; // R = Höhe (px), G = Pfad, B = Wasser, A = Kälte
uniform vec2  mt_world = vec2(6144.0);
uniform vec2  mt_cam;
uniform float mt_persp = 0.0;        // 0: Berge ziehen genauso schnell vorbei wie der Boden
uniform float mt_lift = 1.0;
uniform float mt_hmax = 1200.0;
uniform vec3  mt_player;            // Boden x, y und (sichtbare) Höhe des Spielers
uniform vec3  mt_fog_color : source_color = vec3(0.71, 0.83, 0.86);
uniform float mt_sink_on = 1.0;
uniform float mt_sink_a = 1e9;      // ab dieser Boden-y beginnt das Absinken …
uniform float mt_sink_b = 2e9;      // … hier ist das Gelände ganz flach
uniform float mt_cut_on = 1.0;
uniform vec2  mt_cut_center;        // Bildschirmmitte der Figur
uniform float mt_cut_radius = 150.0;

float mt_h(vec2 p)     { return texture(mt_height, p / mt_world).r; }
float mt_path(vec2 p)  { return texture(mt_height, p / mt_world).g; }
float mt_water(vec2 p) { return texture(mt_height, p / mt_world).b; }
float mt_cold(vec2 p)  { return texture(mt_height, p / mt_world).a; } // so viel px tiefer liegen Baum-/Schneegrenze (Nordhang)

float mt_sink(float y) { return mix(1.0, 1.0 - smoothstep(mt_sink_a, mt_sink_b, y), mt_sink_on); }

/// Sichtbare Höhe: abgesenkt, beim Ausblenden vor der Figur auf ihre Höhe gekappt.
float mt_he(vec2 p, bool cut)
{
	float h = mt_h(p) * mt_sink(p.y);
	if (cut && p.y > mt_player.y + 6.0) h = min(h, mt_player.z);
	return h;
}

/// Bodenpunkt, der in Höhe t unter dem Bildpunkt s läge.
vec2 mt_ground(vec2 s, float t)
{
	return (s + vec2(0.0, t * mt_lift) + t * mt_persp * mt_cam) / (1.0 + t * mt_persp);
}

vec3 mt_ray_cut(vec2 s, bool cut)
{
	const int STEPS = 72;
	float dt = mt_hmax / float(STEPS);
	for (int i = 0; i <= STEPS; i++)
	{
		float t = mt_hmax - float(i) * dt;
		if (mt_he(mt_ground(s, t), cut) >= t)
		{
			float lo = t, up = min(t + dt, mt_hmax);
			for (int k = 0; k < 6; k++)
			{
				float m = 0.5 * (lo + up);
				if (mt_he(mt_ground(s, m), cut) >= m) lo = m; else up = m;
			}
			return vec3(mt_ground(s, lo), lo);
		}
	}
	return vec3(s, 0.0);
}

float mt_bayer(vec2 c)
{
	vec2 q = mod(floor(c), 4.0);
	int i = int(q.x) + int(q.y) * 4;
	const float M[16] = float[16](0.0, 8.0, 2.0, 10.0, 12.0, 4.0, 14.0, 6.0, 3.0, 11.0, 1.0, 9.0, 15.0, 7.0, 13.0, 5.0);
	return (M[i] + 0.5) / 16.0;
}

/// Sichtbarer Geländepunkt unter dem Bildpunkt s: vec3(Boden x, Boden y, sichtbare Höhe).
vec3 mt_ray(vec2 s) { return mt_ray_cut(s, false); }

uniform float mt_see_max = 0.75;     // Sichtbereich: höchstens so durchsichtig (nie ganz weg)
uniform float mt_see_inner = 0.35;  // bis hierhin (Anteil des Radius) voll durchsichtig, dann Verlauf

/// Sichtbereich um die Figur: wie durchsichtig darf Verdeckendes am Bildpunkt s sein (0 … mt_see_max)?
/// Elliptisch (Figur ist höher als breit), nach außen weich auslaufend.
float mt_see(vec2 s)
{
	vec2 d = (s - mt_cut_center) / vec2(mt_cut_radius, mt_cut_radius * 1.15);
	return mt_cut_on * mt_see_max * (1.0 - smoothstep(mt_see_inner, 1.0, length(d)));
}

/// Verdeckt der Geländepunkt hit die Figur (liegt er vor ihr und höher)?
bool mt_in_front(vec3 hit) { return hit.y > mt_player.y + 6.0 && hit.z > mt_player.z + 10.0; }

/// Dunst: unter dem Spieler liegendes Gelände (Blick hinab) und Entfernung.
float mt_fog(vec2 p, float t)
{
	float below = mt_player.z - t;
	float fogH  = smoothstep(20.0, 420.0, below) * 0.55;
	float fogD  = smoothstep(1100.0, 3400.0, distance(p, mt_player.xy)) * 0.6;
	return 1.0 - (1.0 - fogH) * (1.0 - fogD);
}
