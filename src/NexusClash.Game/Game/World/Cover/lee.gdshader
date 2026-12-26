shader_type spatial;
render_mode unshaded, cull_disabled, shadows_disabled, depth_draw_never;

// Covered ground: a light tint, thin streaks along the wind and a line where the cover ends. COLOR says on which sides of its cell that is: -Z, +X, +Z, -X.
uniform vec4 tint : source_color = vec4(0.45, 0.85, 0.8, 1.0);
uniform float fill : hint_range(0.0, 1.0) = 0.14;
uniform float streak : hint_range(0.0, 1.0) = 0.12;
uniform float edge : hint_range(0.0, 1.0) = 0.7;
uniform float edge_width : hint_range(0.0, 0.5) = 0.09;
uniform float strength : hint_range(0.0, 1.0) = 1.0;
uniform float wind_yaw = 0.0;

varying vec3 place;

void vertex() {
	place = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	float across = place.x * cos(wind_yaw) - place.z * sin(wind_yaw);
	float along = place.x * sin(wind_yaw) + place.z * cos(wind_yaw);
	float row = floor(across * 1.4);
	float line = smoothstep(0.36, 0.46, abs(fract(across * 1.4) - 0.5));
	line *= step(0.45, fract(along * 0.28 + row * 0.37));
	float rim = max(max(COLOR.r * step(UV.y, edge_width), COLOR.b * step(1.0 - edge_width, UV.y)),
		max(COLOR.a * step(UV.x, edge_width), COLOR.g * step(1.0 - edge_width, UV.x)));
	ALBEDO = tint.rgb;
	ALPHA = max(fill + line * streak, rim * edge) * strength;
}
