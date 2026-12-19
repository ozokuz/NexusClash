shader_type canvas_item;

// Matches Unity URP's SampleSceneProfile Vignette (intensity 0.25, smoothness 0.4, center 0.5/0.5).
uniform vec4 vignette_color : source_color = vec4(0.0, 0.0, 0.0, 1.0);
uniform vec2 center = vec2(0.5, 0.5);
uniform float intensity : hint_range(0.0, 1.0) = 0.25;
uniform float smoothness : hint_range(0.01, 1.0) = 0.4;

void fragment() {
	vec2 dist = abs(UV - center) * (intensity * 3.0);
	float vfactor = pow(clamp(1.0 - dot(dist, dist), 0.0, 1.0), smoothness * 5.0);
	COLOR = vec4(vignette_color.rgb, (1.0 - vfactor) * vignette_color.a);
}
