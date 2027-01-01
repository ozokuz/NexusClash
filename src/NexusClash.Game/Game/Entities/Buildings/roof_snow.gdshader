shader_type spatial;

// Snow on what looks up in a building, and ice over its walls once it is frozen shut, drawn as a second skin over its parts (RoofSnow.cs). The patches have straight edges, as all else has facets.

uniform vec3 snow_top : source_color = vec3(0.7, 0.75, 0.82);
uniform vec3 snow_side : source_color = vec3(0.56, 0.63, 0.74);
uniform vec3 ice_pale : source_color = vec3(0.6, 0.72, 0.78);
uniform vec3 ice_dark : source_color = vec3(0.36, 0.52, 0.62);

// Lower than this lies a floor or a step, which people keep clear, in metres.
uniform float lowest = 1.05;
// So thin that marks on a roof stand out of it.
uniform float thickness = 0.012;

// How much of a roof is under snow, how much ice is on the walls, and how high the building stands.
instance uniform float snow = 0.5;
instance uniform float ice = 0.0;
instance uniform float base = 0.0;

varying vec3 place;
varying flat vec3 facing;

float luck(vec2 cell) {
	return fract(sin(dot(cell, vec2(127.1, 311.7))) * 43758.5453);
}

// Level from corner to corner of triangles one unit wide, so that a line of one height is a chain of straight pieces.
float patches(vec2 p) {
	vec2 cell = floor(p);
	vec2 in_cell = p - cell;
	float a = luck(cell);
	float c = luck(cell + vec2(1.0));
	return in_cell.x > in_cell.y
		? a + (luck(cell + vec2(1.0, 0.0)) - a) * in_cell.x + (c - luck(cell + vec2(1.0, 0.0))) * in_cell.y
		: a + (luck(cell + vec2(0.0, 1.0)) - a) * in_cell.y + (c - luck(cell + vec2(0.0, 1.0))) * in_cell.x;
}

void vertex() {
	facing = normalize(MODEL_NORMAL_MATRIX * NORMAL);
	place = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	vec3 lifted = place + (facing.y > 0.35 ? vec3(0.0, thickness, 0.0) : facing * 0.02);
	VERTEX = (inverse(MODEL_MATRIX) * vec4(lifted, 1.0)).xyz;
}

void fragment() {
	float height = place.y - base;
	bool is_up = facing.y > 0.35 && height > lowest;
	float here = patches(place.xz * 1.3) * 0.6 + patches(place.xz * 0.45 + 7.0) * 0.4;
	if (is_up && here < snow) {
		ALBEDO = mix(snow_side, snow_top, smoothstep(0.45, 0.95, facing.y));
	} else {
		vec2 wall = abs(facing.x) > abs(facing.z) ? place.zy : place.xy;
		float grown = patches(wall * vec2(1.5, 0.8)) + 0.16 * (height - 1.2);
		if (ice < 0.5 || facing.y < -0.2 || grown > 0.62) {
			discard;
		}
		ALBEDO = mix(ice_pale, ice_dark, smoothstep(0.2, 0.62, grown));
	}
	ROUGHNESS = 1.0;
	SPECULAR = 0.1;
}
