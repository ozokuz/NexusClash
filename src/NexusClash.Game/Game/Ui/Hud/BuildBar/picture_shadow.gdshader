shader_type canvas_item;
// Puts a soft shadow under the picture of a building. The picture is drawn smaller than its rect by "room", so that the shadow is not cut off at its edge.

uniform vec4 shadow : source_color = vec4(0.0, 0.0, 0.0, 0.6);
uniform float room = 1.25;
// In shares of the picture's size.
uniform vec2 drop = vec2(0.0, 0.055);
uniform vec2 blur = vec2(0.05, 0.065);

const int RINGS = 2;
const int SPOKES = 8;

varying vec4 tint;

void vertex() {
	tint = COLOR;
	UV = (UV - 0.5) * room + 0.5;
}

void fragment() {
	// The picture is larger than it is drawn: four points of it for each pixel keep its edges smooth.
	vec2 across = dFdx(UV) * 0.25;
	vec2 down = dFdy(UV) * 0.25;
	vec4 picture = vec4(0.0);
	for (int i = 0; i < 4; i++) {
		vec4 point = texture(TEXTURE, UV + across * (i % 2 == 0 ? -1.0 : 1.0) + down * (i < 2 ? -1.0 : 1.0));
		picture += vec4(point.rgb * point.a, point.a) * 0.25;
	}

	picture *= vec4(tint.rgb * tint.a, tint.a);
	float under = texture(TEXTURE, UV - drop).a;
	float total = 1.0;
	for (int ring = 1; ring <= RINGS; ring++) {
		for (int spoke = 0; spoke < SPOKES; spoke++) {
			float turn = TAU * (float(spoke) + 0.5 * float(ring)) / float(SPOKES);
			float weight = 1.0 / float(ring);
			under += weight * texture(TEXTURE, UV - drop + vec2(cos(turn), sin(turn)) * blur * float(ring)).a;
			total += weight;
		}
	}

	float below = under / total * shadow.a * (1.0 - picture.a) * tint.a;
	float seen = picture.a + below;
	COLOR = vec4((picture.rgb + shadow.rgb * below) / max(seen, 0.001), seen);
}
