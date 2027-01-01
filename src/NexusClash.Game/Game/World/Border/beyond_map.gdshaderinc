// How everything beyond the edge of the Map loses its colour, for any shader that draws something out there: the land, its scenery, rock that runs on.
// BeyondMap.cs says how far it has at which distance.

// What its grey is tinted with.
uniform vec3 beyond_tint = vec3(1.0);

vec3 fade_beyond(vec3 colour, float faded) {
	vec3 grey = dot(colour, vec3(0.3, 0.55, 0.15)) * beyond_tint;
	vec3 pale = mix(colour, grey, 0.62 * faded) * mix(1.0, 0.68, faded);
	return mix(pale, 0.018 * beyond_tint, 0.22 * faded);
}
