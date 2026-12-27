shader_type spatial;

// The land of an Environment and everything that lies and grows on it. Each corner has its own colour (sRGB), and
// in its alpha how much of it is left: far beyond the Map the land fades to the haze, which no light falls on.
// UV.x is how strongly a corner glows in its colour; only crystal does.
// It samples no texture, so that every graphics quality can afford it.

uniform vec4 haze : source_color = vec4(0.0, 0.0, 0.0, 1.0);

varying flat vec3 colour;

void vertex() {
	colour = mix(pow((COLOR.rgb + 0.055) / 1.055, vec3(2.4)), COLOR.rgb / 12.92, lessThan(COLOR.rgb, vec3(0.04045)));
}

void fragment() {
	ALBEDO = colour * COLOR.a;
	EMISSION = haze.rgb * (1.0 - COLOR.a) + colour * UV.x;
	ROUGHNESS = 1.0;
	SPECULAR = 0.1 * COLOR.a;
}
