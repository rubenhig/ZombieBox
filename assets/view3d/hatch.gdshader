shader_type spatial;
#include "common.gdshaderinc"
// Por donde salen los zombis: una rejilla en el suelo, como en 2D.

varying vec3 place;

void vertex() { place = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }

void fragment() {
	vec2 from = (UV - 0.5) * 60.0;
	float far = length(from);
	if (far > 29.0) discard;
	float bar = 1.0 - smoothstep(1.3, 2.3, abs(mod(from.x + 4.0, 8.0) - 4.0));
	float metal = max(smoothstep(23.5, 24.5, far), bar);
	vec2 at = place.xz * PX;
	float lit = 1.0 - unseen(at) * 0.52;
	// Entre los barrotes, lo negro con un fondo verdoso.
	vec3 color = mix(vec3(0.025, 0.04, 0.03), vec3(0.3, 0.35, 0.36) * mix(0.8, 1.1, noise(at * 0.4)), metal);
	ALBEDO = color * lit;
	EMISSION = color * lamps(at) * lit * metal;
	ROUGHNESS = 0.6;
	SPECULAR = 0.3;
}
