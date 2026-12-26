shader_type canvas_item;
// Takes the colour out of the world behind the flow view.

uniform sampler2D screen : hint_screen_texture, repeat_disable, filter_nearest;
uniform float colour : hint_range(0.0, 1.0) = 0.12;
uniform float brightness : hint_range(0.0, 1.0) = 0.6;

void fragment() {
	vec3 world = texture(screen, SCREEN_UV).rgb;
	float grey = dot(world, vec3(0.299, 0.587, 0.114));
	COLOR = vec4(mix(vec3(grey), world, colour) * brightness, 1.0);
}
