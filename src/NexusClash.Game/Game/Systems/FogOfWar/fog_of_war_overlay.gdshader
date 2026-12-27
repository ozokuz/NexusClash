shader_type spatial;
render_mode unshaded, depth_test_disabled, depth_draw_never, cull_disabled;

uniform sampler2D depth_texture : hint_depth_texture, filter_nearest;
uniform sampler2D fog_tex : filter_linear, repeat_disable;
uniform vec4 fog_color : source_color = vec4(0.04, 0.06, 0.09, 1.0);
uniform float unexplored_alpha : hint_range(0.0, 1.0) = 0.98;
uniform float explored_alpha : hint_range(0.0, 1.0) = 0.56;
uniform vec2 fog_origin = vec2(-48.0, -48.0);
uniform vec2 fog_size = vec2(96.0, 96.0);
uniform float fog_top = 10.0;

void vertex() {
	POSITION = vec4(VERTEX.xy, 1.0, 1.0);
}

void fragment() {
	float raw_depth = texture(depth_texture, SCREEN_UV).x;

#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
	if (raw_depth >= 0.9999) {
		discard;
	}
	vec3 ndc = vec3(SCREEN_UV * 2.0 - 1.0, raw_depth * 2.0 - 1.0);
#else
	if (raw_depth <= 0.0001) {
		discard;
	}
	vec3 ndc = vec3(SCREEN_UV * 2.0 - 1.0, raw_depth);
#endif

	vec4 view = INV_PROJECTION_MATRIX * vec4(ndc, 1.0);
	view.xyz /= view.w;
	vec4 world = INV_VIEW_MATRIX * vec4(view.xyz, 1.0);
	vec3 world_pos = world.xyz;

	// Only what stands on the ground (static obstacles, deposits, buildings), not what hangs in the sky.
	if (world_pos.y < -1.5 || world_pos.y > fog_top) {
		discard;
	}

	vec2 safe_size = max(fog_size, vec2(1.0, 1.0));
	vec2 fog_uv = clamp((world_pos.xz - fog_origin) / safe_size, vec2(0.0), vec2(1.0));
	float vis = texture(fog_tex, fog_uv).r;

	float alpha;
	if (vis < 0.5) {
		float t = clamp(vis * 2.0, 0.0, 1.0);
		alpha = mix(unexplored_alpha, explored_alpha, t);
	} else {
		float t = clamp((vis - 0.5) * 2.0, 0.0, 1.0);
		alpha = mix(explored_alpha, 0.0, t);
	}

	ALBEDO = fog_color.rgb;
	ALPHA = alpha;
}
