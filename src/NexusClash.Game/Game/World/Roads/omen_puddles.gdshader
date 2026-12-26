shader_type spatial;
render_mode depth_draw_never, cull_back;

// Puddles where a road will be mud, for the Omen of a Storm. They lie where the ground of the world has them, so neighbouring pieces of road share them.
uniform vec4 water : source_color = vec4(0.16, 0.19, 0.2, 0.85);
uniform float size = 0.95;
uniform float share : hint_range(0.0, 1.0) = 0.42;

varying vec2 ground;

float hash(vec2 at) {
	return fract(sin(dot(at, vec2(41.3, 289.1))) * 9173.7);
}

float hills(vec2 at) {
	vec2 cell = floor(at);
	vec2 part = smoothstep(vec2(0.0), vec2(1.0), fract(at));
	return mix(mix(hash(cell), hash(cell + vec2(1.0, 0.0)), part.x), mix(hash(cell + vec2(0.0, 1.0)), hash(cell + vec2(1.0, 1.0)), part.x), part.y);
}

void vertex() {
	ground = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xz;
}

void fragment() {
	float height = hills(ground / size) * 0.75 + hills(ground / size * 2.7) * 0.25;
	float edge = smoothstep(share, share - 0.05, height);
	ALBEDO = water.rgb;
	ROUGHNESS = 0.32;
	SPECULAR = 0.5;
	ALPHA = water.a * edge;
}
