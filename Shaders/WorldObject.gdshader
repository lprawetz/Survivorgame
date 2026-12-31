// Felsen, Pfosten und andere unbewegte Objekte der Weltgrafik: unverändert, nur mit Nebel in der Tiefe.
shader_type canvas_item;
#include "res://Shaders/HeightFog.gdshaderinc"

varying float fog;

void vertex()
{
	vec2 foot = (MODEL_MATRIX * vec4(0.0, 0.0, 0.0, 1.0)).xy + vec2(0.0, 40.0);   // Sortierpunkt liegt 40 px über dem Fuß
	fog = heightFog(foot, terrain(foot).r, TIME);
}

void fragment()
{
	COLOR.rgb = mix(COLOR.rgb, fog_color, fog);
}
