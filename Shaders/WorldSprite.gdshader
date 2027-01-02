// Alles über dem Boden ohne eigenes Material (Figuren, Geschosse, Beute, Häuser, Effekte): angehoben, vom Gelände
// verdeckt, im Sichtkreis der Spieler durchsichtig (Shaders/Lift.gdshaderinc). Terrain.Elevation weist es zu.
shader_type canvas_item;
#include "res://Shaders/HeightFog.gdshaderinc"
#include "res://Shaders/Lift.gdshaderinc"

varying vec3 base;
varying vec2 drawn;

void vertex()
{
	vec3 lb; vec2 ld; VERTEX = liftVertex(VERTEX, MODEL_MATRIX, lb, ld); base = lb; drawn = ld;
}

void fragment()
{
	vec4 c = texture(TEXTURE, UV) * COLOR;
	c = liftCover(c, drawn, base);
	c.a *= 1.0 - liftSeeObject(drawn, base);
	COLOR = c;
}
