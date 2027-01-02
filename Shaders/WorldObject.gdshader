// Felsen, Pfosten und andere unbewegte Objekte der Weltgrafik: unverändert, nur mit Nebel in der Tiefe.
// Angehoben und vom Gelände verdeckt (Shaders/Lift.gdshaderinc).
shader_type canvas_item;
#include "res://Shaders/HeightFog.gdshaderinc"
#include "res://Shaders/Lift.gdshaderinc"

varying float fog;
varying vec3 base;
varying vec2 drawn;

void vertex()
{
	vec2 foot = (MODEL_MATRIX * vec4(0.0, 0.0, 0.0, 1.0)).xy + vec2(0.0, 40.0);   // Sortierpunkt liegt 40 px über dem Fuß
	vec3 lb; vec2 ld; VERTEX = liftVertex(VERTEX, MODEL_MATRIX, lb, ld); base = lb; drawn = ld;
	fog = heightFog(foot, lift_on ? lb.z : terrain(foot).r, TIME);
}

void fragment()
{
	vec4 c = texture(TEXTURE, UV) * COLOR;
	c.rgb = mix(c.rgb, fog_color, fog);
	c = liftCover(c, drawn, base);
	c.a *= 1.0 - liftSeeObject(drawn, base);
	COLOR = c;
}
