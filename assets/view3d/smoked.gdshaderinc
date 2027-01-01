// El humo que tapa los costados de las paredes y del decorado: la lámina de la nube va por el suelo y por los
// tejados, y entre los dos quedaría una franja sin humo.

uniform vec4 clouds[8]; // centro, radio y cuánto tapa (ver Gadgets3D)
uniform int cloud_count = 0;

// Cuánto lo tapa, de 0 a 1, y si la nube está en sombra. De cerca se ve a través, como en la nube.
vec2 smoked(vec2 at) {
	float covered = 0.0, unlit = 0.0;
	if (outside(at)) return vec2(0.0); // la cara de fuera del mapa
	for (int i = 0; i < cloud_count; i++) {
		vec4 c = clouds[i];
		float here = (1.0 - smoothstep(c.z - 12.0, c.z - 2.0, distance(at, c.xy))) * c.w;
		if (here <= covered) continue;
		covered = here;
		vec2 toward = view3d_eyes.xy - c.xy;
		unlit = shade(c.xy + toward / max(length(toward), 1.0) * c.z * 0.92) * smoothstep(c.z + 3.0, c.z + 10.0, length(toward)); // como en la nube
	}
	return vec2(covered * mix(1.0, smoothstep(62.0, 80.0, distance(at, view3d_eyes.xy)) * 0.9 + 0.1, view3d_eyes.z), unlit);
}

vec3 smoke_tone(vec2 at, float up, float unlit) {
	return mix(vec3(0.46, 0.4, 0.37), vec3(0.8, 0.73, 0.64), noise(vec2(at.x + at.y, up) / 26.0) * 0.7 + up / 42.0 * 0.3) * mix(vec3(1.0), cold_tone * 0.56, unlit);
}
