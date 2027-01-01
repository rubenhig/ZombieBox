#include "common.gdshaderinc"
// La mezcla de visión y luz: lo que se ve está iluminado, como si alumbrara la mirada; lo demás es el
// mismo sitio con una luz más tenue y fría. Sigue la niebla del juego 2D, no decide nada.

global uniform vec3 view3d_eyes; // quien mira, en píxeles; z, 0 si no hay nadie mirando
const float FILL = 0.27; // luz pareja de lo que se ve
const float DIM = 0.58; // cuánta luz queda en lo que no se ve
const float RICH = 0.1; // y cuánto gana de color, para que no se vea gris
uniform vec3 cold_tone : source_color = vec3(0.87, 0.93, 1.0);
uniform vec3 warm_tone : source_color = vec3(1.0, 0.965, 0.91);

varying float hidden;

float covered(vec2 at) {
	vec2 beyond = max(max(view3d_view_area.xy - at, at - view3d_view_area.xy - view3d_view_area.zw), 0.0);
	return max(texture(fog_mask, (at - view3d_fog_area.xy) / view3d_fog_area.zw).a / 0.72, smoothstep(4.0, 70.0, length(beyond)));
}

// Como unseen(), con penumbra: el borde de la sombra es más blando cuanto más lejos.
float shade(vec2 at) {
	vec2 away = at - view3d_eyes.xy;
	float far = length(away);
	vec2 across = vec2(-away.y, away.x) / max(far, 1.0) * (1.5 + min(far, 900.0) * 0.016);
	float sum = covered(at) * 0.28 + (covered(at + across * 0.45) + covered(at - across * 0.45)) * 0.22 + (covered(at + across) + covered(at - across)) * 0.14;
	return clamp(sum, 0.0, 1.0);
}

// El tejado de una pared: lo calcula WallTops, un valor por casilla.
uniform sampler2D wall_tops : filter_linear, repeat_disable, hint_default_black;
float shade_above(vec2 at, bool whole) {
	vec2 uv = (at - map_area.xy) / map_area.zw;
	if (whole) return 1.0 - texelFetch(wall_tops, ivec2(uv * vec2(textureSize(wall_tops, 0))), 0).r;
	return 1.0 - textureLod(wall_tops, uv, 0.0).r;
}

// El color propio, tal como queda con esa luz.
vec3 toned(vec3 color, float unlit, float keep) {
	float grey = dot(color, vec3(0.3, 0.55, 0.15));
	vec3 away = max(mix(color, vec3(grey), -RICH * keep), 0.0) * cold_tone * DIM;
	return mix(color * mix(vec3(1.0), warm_tone, 0.6), away, unlit);
}

// La luz de la mirada cae poco a poco con la distancia: se nota que sale de quien mira. Nunca hasta lo
// de las zonas que no se ven, y a los personajes no les afecta (ver character).
float reach(vec2 at) {
	float far = distance(at, view3d_eyes.xy) / 580.0;
	return mix(1.0, 0.44 + 0.68 * exp(-far * far), view3d_eyes.z);
}

vec3 glance(vec2 at, float unlit) { return warm_tone * FILL * reach(at) * (1.0 - unlit); }

// Relieve sacado de una altura, en unidades.
vec3 raised(vec3 normal, vec3 vertex, float height) {
	vec3 dx = dFdx(vertex), dy = dFdy(vertex), a = cross(dy, normal), b = cross(normal, dx);
	float area = dot(dx, a);
	return normalize(abs(area) * normal - sign(area) * (dFdx(height) * a + dFdy(height) * b));
}
