#include "../common.gdshaderinc"
// La mezcla de visión y luz: lo que se ve está iluminado, como si alumbrara la mirada; lo demás es el
// mismo sitio con una luz más tenue y fría. Sigue la niebla del juego 2D, no decide nada.

uniform vec2 eyes; // quien mira, en píxeles
uniform float gaze = 0.0; // 0 si no hay nadie mirando: todo por igual
uniform float fill = 0.5; // luz pareja de lo que se ve
uniform float dim = 0.6; // cuánto queda de lo que no se ve
uniform float cold = 0.5; // y cuánto pierde su color
uniform vec3 cold_tone : source_color = vec3(0.86, 0.91, 1.0);
uniform vec3 warm_tone : source_color = vec3(1.0, 0.965, 0.91);
uniform vec3 dark_corner; // un rincón en penumbra por mapa: sitio y radio; radio 0, ninguno

varying float hidden;

float covered(vec2 at) {
	vec2 beyond = max(max(view_area.xy - at, at - view_area.xy - view_area.zw), 0.0);
	return max(texture(fog_mask, (at - fog_area.xy) / fog_area.zw).a / 0.72, smoothstep(4.0, 70.0, length(beyond)));
}

// Como unseen(), con penumbra: el borde de la sombra es más blando cuanto más lejos.
float shade(vec2 at) {
	vec2 away = at - eyes;
	float far = length(away);
	vec2 across = vec2(-away.y, away.x) / max(far, 1.0) * (1.5 + min(far, 900.0) * 0.016);
	float sum = covered(at) * 0.28 + (covered(at + across * 0.45) + covered(at - across * 0.45)) * 0.22 + (covered(at + across) + covered(at - across)) * 0.14;
	return clamp(sum, 0.0, 1.0);
}

// El tejado de una pared no se tapa ni se descubre de golpe: toma la luz del suelo que tiene alrededor.
float shade_above(vec2 at) {
	float sum = 0.0;
	for (int i = 0; i < 8; i++) {
		float turn = float(i) * 0.7854;
		sum += min(covered(at + vec2(cos(turn), sin(turn)) * 52.0), covered(at + vec2(cos(turn), sin(turn)) * 92.0));
	}
	return smoothstep(0.35, 1.0, sum / 8.0);
}

float corner(vec2 at) { return dark_corner.z <= 0.0 ? 1.0 : mix(0.5, 1.0, smoothstep(dark_corner.z * 0.45, dark_corner.z, distance(at, dark_corner.xy))); }

// El color propio, tal como queda con esa luz.
vec3 toned(vec3 color, float unlit) {
	vec3 away = mix(color, vec3(dot(color, vec3(0.3, 0.55, 0.15))) * 1.1, cold) * cold_tone * dim;
	return mix(color * mix(vec3(1.0), warm_tone, 0.6), away, unlit);
}

// La luz pareja de la mirada: más cerca, algo más fuerte.
vec3 glance(vec2 at, float unlit) {
	float near = mix(1.0, 0.92 + 0.1 * exp(-distance(at, eyes) / 500.0), gaze);
	return warm_tone * fill * near * (1.0 - unlit);
}

// Relieve sacado de una altura, en unidades.
vec3 raised(vec3 normal, vec3 vertex, float height) {
	vec3 dx = dFdx(vertex), dy = dFdy(vertex), a = cross(dy, normal), b = cross(normal, dx);
	float area = dot(dx, a);
	return normalize(abs(area) * normal - sign(area) * (dFdx(height) * a + dFdy(height) * b));
}
