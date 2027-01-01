shader_type spatial;
// Marks where a Deposit is what one sees, so that a Unit behind it shines through there and nowhere else (silhouette.gdshader).
stencil_mode write, compare_always, 1;

// Columns of rock (MassMesh). The ore in them lies in seams that cross their sides at about one height, a little higher or lower from column to column.
// COLOR is the colour of a facet (sRGB), and its alpha how much of it is left beyond the Map. UV.x says how thick the seams are, 0 for none, and UV.y is 1 for a lump of ore.

#include "res://Game/World/Border/beyond_map.gdshaderinc"

uniform vec3 ore : source_color = vec3(0.945, 0.694, 0.232);

varying vec3 place;
varying flat vec3 colour;
varying flat vec2 look;
varying flat float upright;
varying flat float shift;

void vertex() {
	place = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	colour = fade_beyond(pow(COLOR.rgb, vec3(2.2)), 1.0 - COLOR.a);
	look = UV;
	upright = step(NORMAL.y, 0.3) * step(UV.y, 0.5);
	shift = COLOR.r * 63.0;
}

void fragment() {
	float height = place.y + 0.2 * sin(place.x * 0.4) + 0.2 * sin(place.z * 0.37 + 1.3) + 0.22 * sin(shift);
	float band = abs(fract(height / 1.25) - 0.5);
	float thick = 0.05 + 0.13 * look.x;
	float has_seam = step(0.05, look.x) * upright;
	float seam = step(band, thick) * has_seam;
	float edge = step(band, thick + 0.05) * has_seam;
	ALBEDO = mix(colour * (1.0 - 0.45 * edge), ore, seam);
	float metal = max(seam, look.y);
	ROUGHNESS = mix(1.0, 0.42, metal);
	METALLIC = 0.3 * metal;
	SPECULAR = 0.1 + 0.4 * metal;
}
