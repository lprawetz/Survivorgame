// Schlagschatten: Wo die Maske (weiß) liegt, wird jede Bildschirmfarbe durch ihre nächstdunklere
// Palettenfarbe ersetzt (Gras_5 → Gras_4 usw.). Kein Abdunkeln mit Schwarz, keine Mischfarben.
// Alle Schatten lesen dieselbe Bildschirmkopie – überlappende Schatten werden nicht doppelt dunkel.
shader_type canvas_item;

uniform sampler2D screen_tex : hint_screen_texture, filter_nearest;
uniform vec3 pal_src[65];
uniform vec3 pal_dst[65];
uniform int pal_count = 65;

void fragment()
{
	if (texture(TEXTURE, UV).a < 0.5) discard;
	vec3 c = texture(screen_tex, SCREEN_UV).rgb;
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
