shader_type spatial;

// A patch on the ground (GroundPatch.cs). COLOR.r is how far inside it a facet is, COLOR.g its luck. With a width, cracks run through it in large plates, pale on one side, as in the ice of a pond.

uniform vec3 rim : source_color = vec3(0.5);
uniform vec3 middle : source_color = vec3(0.4);
uniform vec3 deep : source_color = vec3(0.3);
uniform vec3 crack : source_color = vec3(0.1);
uniform float luck : hint_range(0.0, 1.0) = 0.3;
// How far in facets are missing by their luck.
uniform float frayed : hint_range(0.0, 1.0) = 0.0;
uniform float crack_width = 0.0;
uniform float plate_size = 3.0;
uniform float rough : hint_range(0.0, 1.0) = 1.0;
uniform float shine : hint_range(0.0, 1.0) = 0.1;

varying vec2 place;
varying flat vec2 facet;

vec2 random(vec2 cell) {
	return fract(sin(vec2(dot(cell, vec2(127.1, 311.7)), dot(cell, vec2(269.5, 183.3)))) * 43758.5453);
}

// How far it is to the side of the plate at p, in metres.
float to_side(vec2 p) {
	p /= plate_size;
	vec2 cell = floor(p);
	vec2 nearest = vec2(0.0);
	float least = 8.0;
	for (int z = -1; z <= 1; z++) {
		for (int x = -1; x <= 1; x++) {
			vec2 at = cell + vec2(float(x), float(z));
			vec2 to = at + random(at) - p;
			if (dot(to, to) < least) {
				least = dot(to, to);
				nearest = to;
			}
		}
	}
	float side = 8.0;
	for (int z = -2; z <= 2; z++) {
		for (int x = -2; x <= 2; x++) {
			vec2 at = cell + vec2(float(x), float(z));
			vec2 to = at + random(at) - p;
			if (distance(to, nearest) > 0.001) {
				side = min(side, dot(0.5 * (to + nearest), normalize(to - nearest)));
			}
		}
	}
	return side * plate_size;
}

void vertex() {
	place = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xz;
	facet = COLOR.rg;
}

void fragment() {
	if (facet.x < frayed * (facet.y - 0.35)) {
		discard;
	}
	float along = clamp(facet.x + (facet.y - 0.5) * luck, 0.0, 1.0);
	vec3 colour = along < 0.5 ? mix(rim, middle, along * 2.0) : mix(middle, deep, along * 2.0 - 1.0);
	if (crack_width > 0.0 && facet.x > 0.12) {
		float side = to_side(place);
		colour = side < crack_width ? crack : side < crack_width * 2.6 ? mix(colour, rim, 0.45) : colour;
	}
	ALBEDO = colour;
	ROUGHNESS = rough;
	SPECULAR = shine;
}
