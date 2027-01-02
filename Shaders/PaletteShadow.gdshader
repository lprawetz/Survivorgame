// Schlagschatten: Wo die Maske (weiß) liegt, wird jede Bildschirmfarbe durch ihre nächstdunklere
// Palettenfarbe ersetzt (Gras_5 → Gras_4 usw.). Kein Abdunkeln mit Schwarz, keine Mischfarben.
// Alle Schatten lesen dieselbe Bildschirmkopie – überlappende Schatten werden nicht doppelt dunkel.
// Der Schatten liegt auf dem angehobenen Boden (je Ecke, Shaders/Lift.gdshaderinc).
shader_type canvas_item;
#include "res://Shaders/HeightFog.gdshaderinc"
#include "res://Shaders/Lift.gdshaderinc"

uniform sampler2D screen_tex : hint_screen_texture, filter_nearest;
uniform vec3 pal_src[65];
uniform vec3 pal_dst[65];
uniform int pal_count = 65;

varying float fog;
varying vec3 base;
varying vec2 drawn;

void vertex()
{
	vec2 at = (MODEL_MATRIX * vec4(0.0, 0.0, 0.0, 1.0)).xy;
	vec3 lb; vec2 ld; VERTEX = liftVertex(VERTEX, MODEL_MATRIX, lb, ld); base = lb; drawn = ld;
	fog = heightFog(at, lift_on ? lb.z : terrain(at).r, TIME);
}

void fragment()
{
	if (texture(TEXTURE, UV).a < 0.5) discard;
	if (liftCover(vec4(1.0), drawn, base).a < 0.5) discard;
	vec3 c = texture(screen_tex, SCREEN_UV).rgb;
	// Im Nebel sind es keine Palettenfarben mehr: nur leicht abdunkeln, je dichter, desto weniger
	if (fog > 0.0) { COLOR = vec4(c * mix(0.78, 0.96, fog), 1.0); }
	else
	{
	float best = 1e9; vec3 res = c * 0.75;
	for (int i = 0; i < 65; i++)
	{
		if (i >= pal_count) break;
		vec3 d = c - pal_src[i];
		float dd = dot(d, d);
		if (dd < best) { best = dd; res = pal_dst[i]; }
	}
	COLOR = vec4(res, 1.0);
	}
}
