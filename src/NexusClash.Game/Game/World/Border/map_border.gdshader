shader_type spatial;
render_mode unshaded, cull_disabled, shadows_disabled, depth_draw_never;

// The line on the edge of the Map (MapBorder): clear near what is being placed, and faint further along. It is hidden while nothing is. UV.x goes from -1 to 1 across it.
uniform vec4 colour : source_color = vec4(0.8, 0.93, 0.88, 1.0);
uniform float faint : hint_range(0.0, 1.0) = 0.09;
uniform float clear : hint_range(0.0, 1.0) = 0.75;
// How far from it the line begins to be clear, and how far it is all clear, in metres.
uniform float reach = 13.0;
uniform float clear_reach = 6.0;
// Where something is being placed.
uniform vec3 placed = vec3(0.0);

varying float near;

void vertex() {
	vec3 at = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	near = 1.0 - smoothstep(clear_reach, reach, distance(at.xz, placed.xz));
}

void fragment() {
	ALBEDO = colour.rgb;
	ALPHA = colour.a * mix(faint, clear, near) * (1.0 - smoothstep(0.45, 1.0, abs(UV.x)));
}
