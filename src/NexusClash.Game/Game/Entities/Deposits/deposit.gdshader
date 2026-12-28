shader_type spatial;
render_mode cull_disabled;
// Marks where a Deposit is what one sees, so that a Unit behind it shines through there and nowhere else (silhouette.gdshader).
stencil_mode write, compare_always, 1;

// Every Deposit, joined into one mesh (DepositShape). Each corner has its own colour (sRGB); UV.x is how strongly it
// glows in it, which only crystal does, and UV.y how rough it is.

varying flat vec3 colour;
varying flat vec2 look;

void vertex() {
	colour = mix(pow((COLOR.rgb + 0.055) / 1.055, vec3(2.4)), COLOR.rgb / 12.92, lessThan(COLOR.rgb, vec3(0.04045)));
	look = UV;
}

void fragment() {
	ALBEDO = colour;
	EMISSION = colour * look.x;
	ROUGHNESS = look.y;
}
