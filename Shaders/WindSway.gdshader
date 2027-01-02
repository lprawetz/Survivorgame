// Wind für Bäume und Büsche: Die Krone wiegt sich in ganzen Pixeln, der Stamm bleibt stehen.
// Jede Pflanze hat ihre eigene Phase (aus der Weltposition), dazu langsame Böen.
// Es werden nur Texturpixel verschoben – keine neuen Farben, die Palette bleibt exakt.
// Angehoben, vom Gelände verdeckt und im Sichtkreis durchsichtig (Shaders/Lift.gdshaderinc).
shader_type canvas_item;
#include "res://Shaders/HeightFog.gdshaderinc"
#include "res://Shaders/Lift.gdshaderinc"

uniform float amplitude = 2.0;     // max. Ausschlag oben in Pixeln
uniform float stiff = 0.35;        // unterer Anteil der Höhe, der sich nicht bewegt (Stamm)
uniform float speed = 1.3;
uniform float margin_px = 3.0;     // so viel Rand hat die Textur links/rechts mindestens

varying float phase;
varying float fog;
varying vec3 base;
varying vec2 drawn;

void vertex()
{
	vec2 world = (MODEL_MATRIX * vec4(0.0, 0.0, 0.0, 1.0)).xy;
	phase = world.x * 0.013 + world.y * 0.007;
	vec3 lb; vec2 ld; VERTEX = liftVertex(VERTEX, MODEL_MATRIX, lb, ld); base = lb; drawn = ld;
	vec2 foot = world + vec2(0.0, 40.0);                    // Sortierpunkt liegt 40 px über dem Fuß
	fog = heightFog(foot, lift_on ? lb.z : terrain(foot).r, TIME);
}

void fragment()
{
	float h = 1.0 - UV.y;                                   // 0 unten, 1 oben
	float k = clamp((h - stiff) / (1.0 - stiff), 0.0, 1.0);
	k = k * k;                                              // oben stärker
	float gust = 0.55 + 0.45 * sin(TIME * 0.31 + phase * 0.5) * sin(TIME * 0.17 + phase);
	float sway = sin(TIME * speed + phase) * amplitude * gust * k;
	float px = clamp(round(sway), -margin_px, margin_px);   // ganze Pixel
	vec2 uv = UV - vec2(px * TEXTURE_PIXEL_SIZE.x, 0.0);
	vec4 c = texture(TEXTURE, uv) * COLOR;
	c.rgb = mix(c.rgb, fog_color, fog);
	c = liftCover(c, drawn, base);
	c.a *= 1.0 - liftSeeObject(drawn, base);
	COLOR = c;
}
