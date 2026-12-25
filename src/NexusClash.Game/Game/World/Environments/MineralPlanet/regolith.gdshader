shader_type spatial;

// The Mineral Planet's ground: grey dust in flat facets, as its concept art has it, with shallow craters.
// It works from the world position alone, as the ground mesh has no texture coordinates, and
// samples no texture, so that every graphics quality can afford it.

uniform vec3 dust : source_color = vec3(0.40, 0.385, 0.42);
uniform vec3 dust_dark : source_color = vec3(0.31, 0.295, 0.335);
uniform vec3 cliff : source_color = vec3(0.28, 0.265, 0.31);
uniform float facet_size = 1.6;
uniform float facet_contrast : hint_range(0.0, 0.5) = 0.1;
uniform float crater_cell = 17.0;
uniform float crater_depth : hint_range(0.0, 1.0) = 0.3;

varying vec3 world_position;
varying vec3 world_normal;

float hash(vec2 p) {
	p = fract(p * vec2(0.1031, 0.1130));
	p += dot(p, p.yx + 33.33);
	return fract((p.x + p.y) * p.x * 7.13);
}

float value_noise(vec2 p) {
	vec2 cell = floor(p);
	vec2 f = smoothstep(0.0, 1.0, fract(p));
	return mix(
		mix(hash(cell), hash(cell + vec2(1.0, 0.0)), f.x),
		mix(hash(cell + vec2(0.0, 1.0)), hash(cell + vec2(1.0, 1.0)), f.x), f.y);
}

// The middle of the triangle p lies in, on a grid of squares each cut in two.
vec2 facet(vec2 p) {
	vec2 bent = p + (vec2(value_noise(p * 0.45), value_noise(p * 0.45 + 40.0)) - 0.5) * 1.3;
	vec2 cell = floor(bent);
	vec2 f = bent - cell;
	bool flipped = mod(cell.x + cell.y, 2.0) > 0.5;
	float side = flipped ? step(f.x, f.y) : step(1.0, f.x + f.y);
	return cell + (flipped ? mix(vec2(0.67, 0.33), vec2(0.33, 0.67), side) : mix(vec2(0.33), vec2(0.67), side));
}

// Above 0 on a crater's rim, below 0 in its bowl.
float crater(vec2 p) {
	vec2 cell = floor(p / crater_cell);
	float seed = hash(cell + 7.0);
	if (seed < 0.45) {
		return 0.0;
	}
	float radius = mix(1.6, 4.2, hash(cell + 19.0));
	vec2 middle = (cell + mix(vec2(0.3), vec2(0.7), vec2(hash(cell + 3.0), hash(cell + 11.0)))) * crater_cell;
	float q = distance(p, middle) / radius;
	return exp(-pow((q - 1.0) * 4.5, 2.0)) * 0.6 - (1.0 - smoothstep(0.35, 0.95, q));
}

void vertex() {
	world_position = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	world_normal = normalize((MODEL_MATRIX * vec4(NORMAL, 0.0)).xyz);
}

void fragment() {
	bool is_wall = abs(world_normal.y) < 0.5;
	vec2 spot = is_wall
		? vec2(world_position.x + world_position.z, world_position.y * 0.6)
		: world_position.xz;
	vec2 middle = facet(spot / facet_size);
	float shade = 1.0 + (hash(middle + 0.5) - 0.5) * 2.0 * facet_contrast;
	vec3 colour = cliff;
	if (!is_wall) {
		colour = mix(dust_dark, dust, smoothstep(0.3, 0.7, value_noise(middle * facet_size * 0.11)));
		shade += crater(middle * facet_size) * crater_depth;
	}
	ALBEDO = colour * shade;
	ROUGHNESS = 1.0;
	SPECULAR = 0.1;
}
