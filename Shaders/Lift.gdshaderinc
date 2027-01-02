// Schrägsicht (Docs/Gelaende_Zielbild.md) – gemeinsam für alles, was über dem Boden gezeichnet wird.
// Vorher HeightFog.gdshaderinc einbinden (terrain(): sichtbare Höhe am Bildpunkt).
//
//   Anheben    – alles wird um die Bodenhöhe an seinem Fußpunkt nach oben versetzt gezeichnet (s = p − (0, h)).
//                Spiellogik, Treffer und Kollision bleiben auf der flachen Ebene.
//   Verdecken  – liegt am Bildpunkt Gelände, dessen Boden südlich des Fußpunkts liegt und das höher ist, steht es davor.
//                Figuren (Spieler, Gegner, Geschosse, Beute) erscheinen dann als helle Silhouette, alles andere fehlt.
//   Sichtkreis – um jeden Spieler wird Verdeckendes bis zu see_max durchsichtig (Gelände und Objekte vor ihm).
//
// Werte setzt Terrain.Elevation: lift_on, ground_tex und die Spieler (see_*) für alle Materialien, die Instanzwerte
// (lift_*) je Objekt.

uniform sampler2DArray ground_tex : filter_linear, repeat_disable;   // wie terrain_tex, aber je Bodenpunkt: R Höhe, G Weg, B Fels (+2 Wand), A 1 + Bach
uniform bool  lift_on = false;
uniform vec4  see_foot[4];           // je Spieler: Boden x, y, Höhe am Fuß, 1 = aktiv
uniform vec4  see_at[4];             // je Spieler: Mitte der gezeichneten Figur x, y, Radius
uniform float see_max = 0.75;        // höchstens so durchsichtig (nie ganz weg)
const vec3 SILHOUETTE = vec3(0.839, 0.929, 0.933);   // Wind_4

instance uniform vec2  lift_foot = vec2(0.0);   // vom Ursprung des Objekts zum Fußpunkt (Weltkoordinaten)
instance uniform int   lift_mode = 0;           // 0 Objekt, 1 Figur (Silhouette), 2 fliegt (nie verdeckt), 3 je Ecke (Linien, Flächen)
instance uniform float lift_air = 0.0;          // Flughöhe über dem Boden

vec4 groundAt(vec2 q)
{
	vec2 c = floor(q / chunk_px);
	vec2 k = mod(c, float(terrain_slots));
	vec2 t = (q - c * chunk_px) / 8.0 + 1.0;
	return textureLod(ground_tex, vec3(t / (chunk_px / 8.0 + 2.0), round(k.y * float(terrain_slots) + k.x)), 0.0) * vec4(1024.0, 1.0, 1.0, 1.0);
}
float groundH(vec2 q) { return groundAt(q).r; }

// Tunnelmarke am Bodenpunkt (nächster Texel, nicht gefiltert): Gangboden oder −1
float tunnelFloor(vec2 q)
{
	vec2 c = floor(q / chunk_px);
	vec2 k = mod(c, float(terrain_slots));
	vec2 t = floor((q - c * chunk_px) / 8.0) + 1.5;
	float b = textureLod(ground_tex, vec3(t / (chunk_px / 8.0 + 2.0), round(k.y * float(terrain_slots) + k.x)), 0.0).b;
	return b >= 9.5 ? (b - 10.0) * 256.0 : -1.0;
}
// Höhe, auf der man an q steht: im Tunnel der Gangboden, sonst der Boden
float floorH(vec2 q) { float f = tunnelFloor(q); return f >= 0.0 ? f : groundH(q); }

// Vertex: hebt an. Gibt Fußpunkt und Bodenhöhe (base) und den gezeichneten Weltpunkt zurück.
vec2 liftVertex(vec2 v, mat4 model, out vec3 base, out vec2 drawn)
{
	vec2 world = (model * vec4(v, 0.0, 1.0)).xy;
	vec2 foot = lift_mode == 3 ? world : model[3].xy + lift_foot;
	float h = lift_on ? floorH(foot) : 0.0;
	float up = lift_on ? h + lift_air : 0.0;
	base = vec3(foot, h);
	drawn = world - vec2(0.0, up);
	if (up != 0.0) v += inverse(mat2(model[0].xy, model[1].xy)) * vec2(0.0, -up);
	return v;
}

// Sichtkreis des Spielers i am Bildpunkt s (0 … see_max)
float seeCircle(int i, vec2 s)
{
	if (see_foot[i].w < 0.5) return 0.0;
	vec2 d = (s - see_at[i].xy) / vec2(see_at[i].z, see_at[i].z * 1.15);
	return see_max * (1.0 - smoothstep(0.35, 1.0, length(d)));
}

// Wie durchsichtig ist etwas am Bildpunkt s, dessen Boden bei gy liegt und das bis zur Höhe top reicht?
// Nur, wenn es vor einem Spieler steht (südlich und höher als sein Fuß).
float seeThrough(vec2 s, float gy, float top)
{
	float v = 0.0;
	for (int i = 0; i < 4; i++)
		if (gy > see_foot[i].y + 6.0 && top > see_foot[i].z + 40.0) v = max(v, seeCircle(i, s));
	return v;
}

// Fragment: Verdeckung durch Gelände. c = Farbe des Objekts, s = gezeichneter Weltpunkt.
vec4 liftCover(vec4 c, vec2 s, vec3 base)
{
	if (!lift_on || lift_mode == 2) return c;
	float th = terrain(s).r;
	if (th > base.z + 10.0 && s.y + th > base.y + 8.0)
	{
		float see = seeThrough(s, s.y + th, th);
		if (lift_mode == 1) c = vec4(mix(SILHOUETTE, c.rgb, see / see_max), c.a * mix(0.55, 0.9, see / see_max));
		else if (see > 0.01) c.a *= see;
		else c.a = 0.0;
	}
	return c;
}

// Objekt vor einem Spieler (Baum, Haus): im Sichtkreis durchsichtig
float liftSeeObject(vec2 s, vec3 base)
{
	if (!lift_on || lift_mode != 0) return 0.0;
	float v = 0.0;
	for (int i = 0; i < 4; i++)
		if (base.y > see_foot[i].y + 4.0) v = max(v, seeCircle(i, s));
	return v;
}
