// Plates of cooled crust with straight sides, each with a luck of its own, and how far a place is from the seam round its plate.
float luck_of(vec2 cell) {
	return fract(sin(dot(cell, vec2(127.1, 311.7))) * 43758.5453);
}

vec2 stray_of(vec2 cell) {
	return vec2(luck_of(cell), luck_of(cell + 57.3)) * 0.8 + 0.1;
}

float soft(vec2 p) {
	vec2 cell = floor(p);
	vec2 rest = smoothstep(0.0, 1.0, fract(p));
	return mix(mix(luck_of(cell), luck_of(cell + vec2(1.0, 0.0)), rest.x), mix(luck_of(cell + vec2(0.0, 1.0)), luck_of(cell + vec2(1.0)), rest.x), rest.y);
}

// x: metres to the seam, y: the luck of the plate, zw: its middle.
vec4 plate_of(vec2 p, float size) {
	vec2 q = p / size;
	vec2 cell = floor(q);
	vec2 best = vec2(0.0);
	float least = 9.0;
	for (int i = 0; i < 9; i++) {
		vec2 other = cell + vec2(float(i % 3) - 1.0, float(i / 3) - 1.0);
		float away = length(other + stray_of(other) - q);
		if (away < least) {
			least = away;
			best = other;
		}
	}
	vec2 middle = best + stray_of(best);
	float seam = 9.0;
	for (int i = 0; i < 25; i++) {
		vec2 other = best + vec2(float(i % 5) - 2.0, float(i / 5) - 2.0);
		vec2 next = other + stray_of(other);
		if (length(next - middle) > 0.001) {
			seam = min(seam, dot((next + middle) * 0.5 - q, normalize(next - middle)));
		}
	}
	return vec4(seam * size, luck_of(best * 3.0 + 11.0), middle * size);
}
