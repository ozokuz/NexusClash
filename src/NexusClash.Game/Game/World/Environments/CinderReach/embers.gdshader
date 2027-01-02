shader_type spatial;
render_mode cull_disabled, shadows_disabled;

// Cracks in the floor of a cold channel that show what is below: a few of them always, and all of them before lava comes.
#include "res://Game/World/Environments/CinderReach/plates.gdshaderinc"

uniform vec3 ember : source_color = vec3(0.72, 0.24, 0.1);
uniform vec3 flame : source_color = vec3(0.95, 0.5, 0.2);
uniform float heat = 0.2;

varying vec3 at;

void vertex() {
	at = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	vec4 plate = plate_of(at.xz, 2.3);
	float here = soft(at.xz * 0.15 + 3.0) * 0.7 + soft(at.xz * 0.5) * 0.3;
	float wide = (0.03 + 0.075 * heat) * smoothstep(0.78 - heat * 0.75, 0.95 - heat * 0.6, here) * smoothstep(-1.6, -2.2, UV.x);
	if (plate.x > wide) {
		discard;
	}
	vec3 colour = mix(ember, flame, heat * (1.0 - plate.x / max(wide, 0.001)));
	ALBEDO = colour * 0.3;
	EMISSION = colour * (0.45 + 0.65 * heat);
	ROUGHNESS = 1.0;
}
