shader_type canvas_item;
// The ground of a glass panel: what lies behind the whole UI, blurred. The engine copies the screen once for each layer of the UI that shows glass, with
// its smaller and softer versions; this reads one of those, smoothed over four points so that its pixels don't show.

uniform sampler2D screen : hint_screen_texture, repeat_disable, filter_linear_mipmap;
// The blur's reach as a share of the screen's height.
uniform float reach = 0.0167;

void fragment() {
	float height = 1.0 / SCREEN_PIXEL_SIZE.y;
	float level = max(0.0, log2(reach * height) - 0.3);
	vec2 size = vec2(textureSize(screen, int(level)));
	vec2 at = SCREEN_UV * size - 0.5;
	vec2 cell = floor(at);
	vec2 f = at - cell;
	vec2 low = (1.0 - f) * (1.0 - f) * (1.0 - f) / 6.0 + (4.0 - 6.0 * f * f + 3.0 * f * f * f) / 6.0;
	vec2 first = cell - 0.5 + ((4.0 - 6.0 * f * f + 3.0 * f * f * f) / 6.0) / low;
	vec2 second = cell + 1.5 + (f * f * f / 6.0) / (1.0 - low);
	first /= size;
	second /= size;
	vec3 upper = mix(textureLod(screen, vec2(second.x, first.y), level).rgb, textureLod(screen, first, level).rgb, low.x);
	vec3 lower = mix(textureLod(screen, second, level).rgb, textureLod(screen, vec2(first.x, second.y), level).rgb, low.x);
	COLOR.rgb = mix(lower, upper, low.y);
}
