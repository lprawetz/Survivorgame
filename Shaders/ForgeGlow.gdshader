// Leuchtende und bewegte Teile der Legendären Schmiede. Gezeichnet wird die Leuchtmaske <Name>_fx.png aus
// Tools/WorldArt/ForgeGen.cs: Rot = Art × 16, Grün und Blau = Lage innerhalb der Fläche.
// Nur exakte Palettenfarben, ganze Pixel und 12 Bilder je Sekunde, damit Feuer und Lava zu den Sprites passen.
shader_type canvas_item;

uniform float heat = 1.0;                        // Feuerstärke (steigt, wenn der Blasebalg drückt)
uniform float awake = 0.0;                       // 0 = niemand da, 1 = Figur steht vor der Schmiede
uniform float ready = 0.0;                       // 1 = alle drei Bruchstücke im Rucksack, oder es wird geschmiedet
uniform float work = 0.4;                        // Glut des Rohlings auf dem Amboss
uniform vec3  ready_color = vec3(0.99, 0.79, 0.23);

const vec3 F1 = vec3(173.0,  50.0,   2.0) / 255.0;   // Feuer_1
const vec3 F2 = vec3(203.0,  82.0,   4.0) / 255.0;   // Feuer_2
const vec3 F3 = vec3(234.0, 113.0,   5.0) / 255.0;   // Feuer_3
const vec3 F4 = vec3(254.0, 151.0,  48.0) / 255.0;   // Feuer_4
const vec3 B4 = vec3(253.0, 202.0,  58.0) / 255.0;   // Bernstein_4
const vec3 B5 = vec3(255.0, 236.0, 149.0) / 255.0;   // Bernstein_5

float hash(vec2 p)
{
	p = fract(p * vec2(0.1031, 0.1137));
	p += dot(p, p.yx + 33.33);
	return fract((p.x + p.y) * p.x * 7.13);
}

float noise(vec2 p)
{
	vec2 i = floor(p), f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash(i), hash(i + vec2(1.0, 0.0)), f.x), mix(hash(i + vec2(0.0, 1.0)), hash(i + vec2(1.0, 1.0)), f.x), f.y);
}

vec3 ember(float s)
{
	if (s < 0.18) return F1;
	if (s < 0.36) return F2;
	if (s < 0.56) return F3;
	if (s < 0.74) return F4;
	if (s < 0.90) return B4;
	return B5;
}

void fragment()
{
	vec4 m = texture(TEXTURE, UV);
	if (m.a < 0.5) discard;
	int kind = int(m.r * 255.0 / 16.0 + 0.5);
	vec2 px = floor(UV / TEXTURE_PIXEL_SIZE);
	float t = floor(TIME * 12.0) / 12.0;
	vec3 c = vec3(0.0);

	if (kind == 1 || kind == 5)                    // Flammen; 5 = Schlot (nur Zungen, außer beim Schmieden)
	{
		float u = m.g * 2.0 - 1.0, v = m.b;
		float power = kind == 5 ? 0.42 + 0.25 * (heat - 1.0) + 0.75 * ready : 0.62 + 0.45 * heat;
		float n = noise(vec2(px.x * 0.13 + 3.0, px.y * 0.09 + t * 5.5)) * 0.62 + noise(vec2(px.x * 0.29, px.y * 0.21 + t * 9.0)) * 0.38;
		float sway = (noise(vec2(t * 1.7, px.y * 0.03)) - 0.5) * 0.7 * v;
		float s = power - v * 1.05 - pow(abs(u + sway), 2.4) * (0.35 + 0.9 * v) + (n - 0.5) * (0.55 + 0.9 * v);
		if (s < 0.12) discard;
		c = ember((s - 0.12) * 1.15);
	}
	else if (kind == 2)                            // Lava: Schollen und helle Adern treiben mit der Strömung
	{
		float s = floor(m.g * 512.0), rim = abs(m.b * 2.0 - 1.0);
		float n = noise(vec2(s * 0.10 - t * 1.6, m.b * 3.0)) * 0.6 + noise(vec2(s * 0.27 - t * 2.6, m.b * 5.0 + 7.0)) * 0.4;
		c = ember(n * 1.05 + 0.10 * (heat - 1.0) + 0.14 * awake - rim * 0.12);
	}
	else if (kind == 3)                            // Runen: glimmen; steht jemand davor, läuft Licht hindurch
	{
		float wave = 0.5 + 0.5 * sin(t * 2.2 - m.g * 9.0);
		float s = mix(0.16 + 0.22 * wave, 0.34 + 0.62 * wave, awake) + 0.4 * ready;
		if (s < 0.20) discard;
		c = ember(s);
	}
	else if (kind == 4)                            // Augen: Schlitz öffnet sich, wenn jemand kommt
	{
		float open = 0.25 + 0.75 * awake + 0.2 * ready;
		if (m.b < 1.0 - open) discard;
		c = ember((0.10 + 0.55 * awake + 0.2 * ready) + m.b * 0.35 + (noise(vec2(t * 6.0, 1.0)) - 0.5) * 0.18);
	}
	else if (kind == 6)                            // Hammerzeichen, Kronstein, Hammerrune: Farbe der Waffe, wenn bereit
	{
		float wave = 0.5 + 0.5 * sin(t * 1.8 - m.g * 6.0);
		float s = 0.10 + 0.30 * m.b * wave + 0.25 * awake;
		if (ready > 0.5) c = wave * m.b > 0.45 ? mix(ready_color, vec3(1.0, 0.95, 0.85), 0.45) : ready_color;
		else if (s < 0.17) discard;
		else c = ember(s);
	}
	else                                             // Rohling auf dem Amboss
		c = ember(work * (0.55 + 0.45 * m.b) + (noise(vec2(px.x * 0.2, t * 3.0)) - 0.5) * 0.12);

	COLOR = vec4(c, 1.0);
}
