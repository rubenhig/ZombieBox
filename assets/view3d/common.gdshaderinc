// Lo que comparten el suelo, las paredes y los personajes: la niebla del juego 2D y la luz de las lámparas.
const float PX = 32.0; // píxeles del juego por unidad (Space3D.PixelsPerUnit)

uniform sampler2D fog_mask : filter_linear, repeat_disable; // FogOverlay, dibujada tal cual
global uniform vec4 view3d_fog_area; // qué trozo del mundo cubre, en píxeles: origen y tamaño
global uniform vec4 view3d_view_area; // lo que se ve en 2D: más allá no se enseña nada
uniform sampler2D lamp_light : filter_linear, repeat_disable, hint_default_black;
uniform sampler2D wall_distance : filter_linear, repeat_disable, hint_default_white; // 0.5 es el borde; más, hacia fuera
uniform vec4 map_area;

const vec3 DARK = vec3(0.005, 0.0055, 0.0085);
const float LAMP_RANGE = 2.5;

// De 0, se ve, a 1, no se ve.
float unseen(vec2 at) {
	// Cuatro lecturas algo separadas: sin ellas el borde tras una pared sale dentado.
	vec2 uv = (at - view3d_fog_area.xy) / view3d_fog_area.zw, texel = 0.8 / vec2(textureSize(fog_mask, 0));
	float covered = texture(fog_mask, uv + texel * vec2(0.4, 1.0)).a + texture(fog_mask, uv + texel * vec2(-1.0, 0.4)).a
		+ texture(fog_mask, uv + texel * vec2(-0.4, -1.0)).a + texture(fog_mask, uv + texel * vec2(1.0, -0.4)).a;
	covered /= 4.0 * 0.72;
	vec2 beyond = max(max(view3d_view_area.xy - at, at - view3d_view_area.xy - view3d_view_area.zw), 0.0);
	return clamp(max(covered, smoothstep(4.0, 70.0, length(beyond))), 0.0, 1.0);
}

// Los colores que van en los vértices o en cada copia no los convierte Godot: en Forward+ hay que hacerlo.
vec3 paint(vec3 color) {
#if CURRENT_RENDERER == RENDERER_COMPATIBILITY
	return color;
#else
	return pow(color, vec3(2.2));
#endif
}

vec3 lamps(vec2 at) { return texture(lamp_light, (at - map_area.xy) / map_area.zw).rgb * LAMP_RANGE; }

// Píxeles hasta la pared más cercana; negativo, dentro de ella. Como mucho 64.
float to_wall(vec2 at) { return (texture(wall_distance, (at - map_area.xy) / map_area.zw).r - 0.5) * 128.0; }

float hash(vec2 p) {
	p = fract(p * vec2(123.34, 456.21));
	p += dot(p, p + 45.32);
	return fract(p.x * p.y);
}

float noise(vec2 p) {
	vec2 i = floor(p), f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash(i), hash(i + vec2(1, 0)), f.x), mix(hash(i + vec2(0, 1)), hash(i + vec2(1, 1)), f.x), f.y);
}

// El muro de alrededor del mapa, de una casilla, y lo que hay más allá: ahí no se juega.
const float BORDER = 64.0;
bool outside(vec2 at) {
	vec2 from = at - map_area.xy - BORDER, left = map_area.zw - 2.0 * BORDER - from;
	return min(min(from.x, from.y), min(left.x, left.y)) < 0.0;
}
