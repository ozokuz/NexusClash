shader_type spatial;
render_mode unshaded, cull_disabled, shadows_disabled;

// Low-poly flames that sway and stretch slowly. INSTANCE_CUSTOM: how high they burn (0 to 1), and where in its sway this tree is.
uniform vec4 root : source_color = vec4(0.72, 0.1, 0.02, 1.0);
uniform vec4 body : source_color = vec4(1.0, 0.33, 0.04, 1.0);
uniform vec4 tip : source_color = vec4(1.0, 0.68, 0.16, 1.0);
uniform float glow = 1.0;
uniform float sway = 0.12;
uniform float speed = 2.2;

varying float up;

void vertex() {
	up = UV.y;
	vec3 foot = vec3(UV2.x, COLOR.r, UV2.y);
	float phase = 6.283 * (UV.x * 3.0 + INSTANCE_CUSTOM.y) + TIME * speed;
	vec3 flame = (VERTEX - foot) * INSTANCE_CUSTOM.x;
	flame.y *= 1.0 + 0.22 * sin(phase * 1.3);
	flame.xz += vec2(sin(phase), cos(phase * 0.8)) * sway * up * up * INSTANCE_CUSTOM.x;
	VERTEX = foot + flame;
}

void fragment() {
	vec3 look = mix(root.rgb, body.rgb, smoothstep(0.0, 0.4, up));
	ALBEDO = mix(look, tip.rgb, smoothstep(0.4, 1.0, up)) * glow;
}
