shader_type spatial;
render_mode shadows_disabled;

// Lava that fills a channel (GroundPatch.cs): dark plates of crust that lie on it, with glowing seams that are wider towards the middle. While it comes, only what its front has reached is there, and the front is brightest.
// COLOR.r is how far inside the channel a facet is, COLOR.g its luck and COLOR.b how far along it.
#include "res://Game/World/Environments/CinderReach/plates.gdshaderinc"

uniform vec3 crust : source_color = vec3(0.12, 0.075, 0.07);
uniform vec3 dull : source_color = vec3(0.27, 0.08, 0.05);
uniform vec3 ember : source_color = vec3(0.6, 0.13, 0.04);
uniform vec3 flame : source_color = vec3(0.92, 0.38, 0.1);

// How much of the channel is full.
instance uniform float flow = 1.0;
instance uniform float metres = 40.0;

varying vec3 at;
varying flat vec3 facet;

void vertex() {
	at = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	facet = COLOR.rgb;
}

void fragment() {
	float runs = step(flow, 0.999);
	float behind = (flow - facet.b) * metres + (facet.g - 0.5) * 1.6;
	if (runs > 0.5 && behind < 0.0) {
		discard;
	}
	float front = runs * (1.0 - smoothstep(0.5, 7.0, behind));
	float middle = smoothstep(0.25, 1.0, facet.r);
	vec4 plate = plate_of(at.xz, 1.9);
	float melts = step(plate.y, clamp(soft(plate.zw * 0.16 + 5.0) * 0.5 + middle * 0.25 - 0.42, 0.0, 0.5) + front * 0.7);
	float seam = 1.0 - smoothstep(0.04, 0.09 + 0.09 * middle, plate.x);
	float shore = 1.0 - step(0.2, facet.r);
	float hot = max(max(melts, seam), shore * 0.45);
	vec3 melt = mix(ember, flame, clamp(middle * 0.3 + (luck_of(plate.zw) - 0.5) * 0.4 + front * 0.7, 0.0, 1.0));
	ALBEDO = mix(mix(crust, dull, plate.y * 0.6 * (0.4 + 0.6 * middle)), melt * 0.35, hot);
	EMISSION = melt * hot * (0.62 + 0.5 * front) + dull * 0.1;
	ROUGHNESS = 0.85;
	SPECULAR = 0.15;
}
