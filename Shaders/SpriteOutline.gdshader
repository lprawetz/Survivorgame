// Dunkler 1-Pixel-Umriss um Figuren (Spieler, Gegner), damit sie sich vom Boden abheben.
// Der Umriss wird im Sprite selbst gezeichnet: auf transparenten Pixeln, die an ein deckendes grenzen.
// Modulate (Tönung, Blinken) wirkt auf die Figur; der Umriss übernimmt nur dessen Deckkraft.
shader_type canvas_item;

uniform vec4 outline_color : source_color = vec4(0.106, 0.02, 0.11, 0.85); // Neutral_1

void fragment() {
	vec4 tex = texture(TEXTURE, UV);
	if (tex.a > 0.5) {
		COLOR = tex * COLOR;
	} else {
		vec2 px = TEXTURE_PIXEL_SIZE;
		float n = texture(TEXTURE, UV + vec2(px.x, 0.0)).a
		        + texture(TEXTURE, UV - vec2(px.x, 0.0)).a
		        + texture(TEXTURE, UV + vec2(0.0, px.y)).a
		        + texture(TEXTURE, UV - vec2(0.0, px.y)).a;
		if (n > 0.5) {
			COLOR = vec4(outline_color.rgb, outline_color.a * COLOR.a);
		} else {
			COLOR = tex * COLOR;
		}
	}
}
