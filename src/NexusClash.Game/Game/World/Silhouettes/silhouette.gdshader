shader_type spatial;
render_mode unshaded, depth_test_inverted, depth_draw_never, shadows_disabled, fog_disabled;
// Drawn over the model of a Unit: only what lies behind something, and only where that is a Deposit (deposit.gdshader marks those).
stencil_mode read, compare_equal, 1;

uniform vec4 colour : source_color = vec4(1.0);

void fragment() {
	ALBEDO = colour.rgb;
	ALPHA = colour.a;
}
