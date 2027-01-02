shader_type spatial;

// The floor of a channel (GroundPatch.cs): dark plates of old crust with cracks that glow a little here and there. Before lava comes the glow grows from crack to crack, runs along the channel the way the lava will, and its banks light up.
// COLOR.r is how far inside the channel a facet is, COLOR.g its luck and COLOR.b how far along it.
#include "res://Game/World/Environments/CinderReach/plates.gdshaderinc"

uniform vec3 crust : source_color = vec3(0.17, 0.13, 0.13);
uniform vec3 edge : source_color = vec3(0.25, 0.21, 0.2);
uniform vec3 ember : source_color = vec3(0.62, 0.15, 0.05);
uniform vec3 flame : source_color = vec3(0.95, 0.42, 0.12);

// 0 while nothing comes, 1 when the lava does.
instance uniform float soon = 0.0;
instance uniform float metres = 40.0;

varying vec3 at;
varying flat vec3 facet;

void vertex() {
	at = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	facet = COLOR.rgb;
}

void fragment() {
	vec4 plate = plate_of(at.xz, 2.3);
	float here = soft(at.xz * 0.15 + 3.0) * 0.7 + soft(at.xz * 0.5) * 0.3;
	float wave = smoothstep(0.55, 1.0, 1.0 - abs(fract(facet.b * metres / 16.0 - TIME * 0.45) * 2.0 - 1.0)) * step(0.001, soon);
	float heat = clamp(0.12 + soon * 0.7 + wave * 0.35, 0.0, 1.0);
	float wide = (0.03 + 0.1 * heat) * smoothstep(0.78 - heat * 0.8, 0.95 - heat * 0.65, here) * smoothstep(0.15, 0.4, facet.r);
	float crack = 1.0 - step(wide, plate.x);
	float bank = (1.0 - step(0.3, facet.r)) * step(0.001, soon) * (0.45 + 0.55 * wave);
	vec3 glow = mix(ember, flame, heat * heat);
	ALBEDO = mix(mix(edge, crust, smoothstep(0.0, 0.5, facet.r)) * (0.92 + 0.16 * facet.g), glow * 0.3, max(crack, bank));
	EMISSION = glow * crack * (0.3 + 0.8 * heat) + ember * bank * (0.35 + 0.65 * soon);
	ROUGHNESS = 0.95;
	SPECULAR = 0.1;
}
