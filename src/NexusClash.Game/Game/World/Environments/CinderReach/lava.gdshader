shader_type spatial;
render_mode cull_disabled, shadows_disabled;

// Lava that fills a channel: dark plates of crust that drift on it, with glowing seams, thinner towards the middle. UV.x is how far outside the channel a place is, UV.y how far along it.
#include "res://Game/World/Environments/CinderReach/plates.gdshaderinc"

uniform vec3 crust : source_color = vec3(0.16, 0.1, 0.09);
uniform vec3 dull : source_color = vec3(0.36, 0.13, 0.08);
uniform vec3 ember : source_color = vec3(0.74, 0.25, 0.1);
uniform vec3 flame : source_color = vec3(0.93, 0.47, 0.17);
uniform float glow = 1.0;
// 1 for lava that cools: more crust and less light.
uniform float cooled = 0.0;

varying vec3 at;

void vertex() {
	at = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	float middle = smoothstep(-0.6, -3.0, UV.x);
	vec4 plate = plate_of(at.xz, 1.9);
	float open = soft(plate.zw * 0.16 + 5.0) * 0.55 + middle * 0.5 - cooled * 0.45;
	float melts = step(plate.y, clamp(open - 0.28, 0.0, 0.9));
	float seam = 1.0 - smoothstep(0.05, 0.1 + 0.13 * middle * (1.0 - cooled * 0.6), plate.x);
	vec3 solid = mix(crust, dull, plate.y * 0.55 * (0.4 + 0.6 * middle));
	vec3 melt = mix(ember, flame, clamp(middle * 0.55 + (luck_of(plate.zw) - 0.5) * 0.5, 0.0, 1.0));
	float hot = max(melts, seam);
	float shore = 1.0 - smoothstep(0.12, 0.3, abs(UV.x + 0.55));
	hot = max(hot, shore * 0.55);
	ALBEDO = mix(solid, melt * 0.35, hot);
	EMISSION = melt * hot * glow * (melts > 0.5 ? 0.78 : 1.0) + dull * 0.12 * glow;
	ROUGHNESS = 0.85;
	SPECULAR = 0.15;
}
