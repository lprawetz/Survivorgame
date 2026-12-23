// Figuren und Objekte der Gebirgsprobe: werden vom Gebirge davor verdeckt und versinken mit der
// Entfernung im Dunst. Im Sichtbereich um die Figur (mt_see) gilt:
//   - Objekte vor der Figur (Fuß südlich von ihr) werden teilweise durchsichtig, nach außen weich
//     auslaufend und nie ganz – Objekte hinter ihr bleiben unberührt.
//   - Was hinter durchsichtigem Fels steht, scheint im gleichen Maß durch.
//   - Die Figur selbst ist außerhalb davon hinter Fels als heller Umriss zu sehen.
shader_type canvas_item;
#include "res://Shaders/MountainCommon.gdshaderinc"

uniform vec2  foot;               // Fußpunkt am Boden
uniform float foot_h;             // Geländehöhe am Fußpunkt
uniform float fog_amt;            // Dunst (aus MountainProbe, gleiche Formel wie mt_fog)
uniform bool  silhouette = false; // Spieler: verdeckt als Umriss statt unsichtbar
uniform bool  test_occlusion = true;

varying vec2 wpos;

void vertex()
{
	wpos = (MODEL_MATRIX * vec4(VERTEX, 0.0, 1.0)).xy;
}

void fragment()
{
	vec4 c = texture(TEXTURE, UV) * COLOR;
	if (c.a < 0.01) discard;
	float see = mt_see(wpos);
	if (test_occlusion)
	{
		vec3 hit = mt_ray(wpos);
		if (hit.z > foot_h + 10.0 && hit.y > foot.y + 8.0)
		{
			// verdeckt: im Sichtbereich durchscheinend, sonst weg (Spieler: Umriss)
			if (silhouette) c = mix(vec4(0.84, 0.93, 0.93, c.a * 0.6), vec4(c.rgb, c.a * 0.85), clamp(see / mt_see_max, 0.0, 1.0));
			else if (see > 0.01 && mt_in_front(hit)) c.a *= see;
			else discard;
		}
	}
	// Objekt vor der Figur: im Sichtbereich durchsichtig
	if (!silhouette && foot.y > mt_player.y + 4.0) c.a *= 1.0 - see;
	c.rgb = mix(c.rgb, mt_fog_color, fog_amt);
	COLOR = c;
}
