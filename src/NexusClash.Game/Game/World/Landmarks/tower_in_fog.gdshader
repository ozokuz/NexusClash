shader_type spatial;
render_mode unshaded, depth_draw_always, cull_back, shadows_disabled;

// The top of a tall HQ over the Fog of war: hazy, and gone below where the Fog lies. Drawn after the Fog, which has render priority -10.
uniform vec4 colour : source_color = vec4(1.0);
uniform vec4 haze : source_color = vec4(0.32, 0.4, 0.5, 1.0);
uniform float haze_share : hint_range(0.0, 1.0) = 0.38;
uniform float fog_top = 4.2;
uniform float fog_bottom = 3.1;

varying float height;
varying vec3 facing;

void vertex() {
	height = VERTEX.y;
	facing = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}

void fragment() {
	float light = 0.55 + 0.45 * max(0.0, dot(normalize(facing), normalize(vec3(-0.45, 0.8, 0.4))));
	ALBEDO = mix(colour.rgb * light, haze.rgb, haze_share);
	ALPHA = smoothstep(fog_bottom, fog_top, height);
}
