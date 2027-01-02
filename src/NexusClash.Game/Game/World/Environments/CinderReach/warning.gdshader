shader_type spatial;
render_mode unshaded, cull_disabled, shadows_disabled;

// What the Omen draws round a channel that will fill: a broken line along both banks, and arrows down the middle the way the lava will run. UV2.x is how far a place is from the middle.
uniform vec3 colour : source_color = vec3(0.9, 0.2, 0.12);
uniform float arrows = 1.0;
uniform float strength = 1.0;

void fragment() {
	float line = step(0.3, UV.x) * step(UV.x, 0.62) * step(fract(UV.y / 2.0), 0.66);
	float from_tip = UV.y + abs(UV2.x) * 0.9;
	float arrow = step(abs(UV2.x), 1.55) * step(fract(from_tip / 7.0), 0.085) * step(UV.x, -1.5) * arrows;
	float shown = max(line, arrow);
	if (shown < 0.5) {
		discard;
	}
	ALBEDO = colour;
	ALPHA = strength;
}
