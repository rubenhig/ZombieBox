shader_type spatial;
render_mode cull_disabled;
#include "gaze.gdshaderinc"
// Varios suelos por mapa. Cuál va en cada casilla sale de la textura de zonas.

const int MANY = 14; // MapTheme.MaxFloors
uniform int styles[MANY]; // Ground, en MapTheme.cs
uniform vec3 tones_a[MANY] : source_color;
uniform vec3 tones_b[MANY] : source_color;
uniform sampler2D zones : filter_nearest, repeat_disable, hint_default_black;
uniform sampler2D concrete : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D planks : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D tiles : source_color, filter_linear_mipmap_anisotropic, repeat_enable;

varying vec3 place;
const float SHEEN = 0.7;

void vertex() { place = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }

int zone(ivec2 cell) { return int(texelFetch(zones, clamp(cell, ivec2(0), textureSize(zones, 0) - 1), 0).r * 255.0 + 0.5); }

// Distancia a la junta más cercana de una cuadrícula.
float grid(vec2 inside, vec2 size) { return min(min(inside.x, size.x - inside.x), min(inside.y, size.y - inside.y)); }

void fragment() {
	vec2 at = place.xz * PX;
	ivec2 cell = ivec2(floor((at - map_area.xy) / 64.0));
	int mine = zone(cell), style = styles[mine];
	// Solo hay que mirar la casilla del lado más cercano para saber si aquí cambia el suelo.
	vec2 off = fract((at - map_area.xy) / 64.0) - 0.5;
	ivec2 way = abs(off.x) > abs(off.y) ? ivec2(off.x > 0.0 ? 1 : -1, 0) : ivec2(0, off.y > 0.0 ? 1 : -1);
	float seam = zone(cell + way) == mine ? 64.0 : (0.5 - max(abs(off.x), abs(off.y))) * 64.0;

	float grain = noise(at * 0.35) * 0.5 + noise(at * 0.09) * 0.5, stain = noise(at * 0.012 + 7.0);
	float joint = 20.0, piece = 0.5, deep = 0.66, relief = 1.5, rough = 0.0;
	vec2 look = at / 300.0;
	float worn;
	if (style == 1) {
		// Tablones de 24 px de ancho, cada fila desplazada.
		float row = floor(at.y / 24.0), along = at.x + hash(vec2(row, 3.0)) * 190.0;
		joint = grid(vec2(mod(along, 190.0), mod(at.y, 24.0)), vec2(190.0, 24.0));
		piece = hash(vec2(floor(along / 190.0), row));
		grain = mix(grain, noise(vec2(at.x * 0.04, at.y * 0.7)), 0.7);
	} else if (style == 3) {
		// Moqueta en losetas.
		vec2 tile = floor(at / 64.0);
		piece = hash(tile) * 0.5;
		grain = mix(noise(at * vec2(0.9, 0.25)), noise(at * 0.8), mod(tile.x + tile.y, 2.0));
		joint = grid(mod(at, 64.0), vec2(64.0));
		deep = 0.88;
		relief = 0.3;
		rough = 0.2;
	} else if (style == 4) {
		float blades = noise(at * vec2(0.5, 0.3)) * 0.6 + noise(at * 0.9) * 0.4, bald = smoothstep(0.62, 0.8, noise(at * 0.02) * 0.7 + noise(at * 0.11) * 0.3);
		piece = mix(blades, 1.6, bald);
		grain = blades;
		relief = 0.0;
		rough = 0.2;
	} else if (style == 5) {
		// Adoquines a matajunta, algo desiguales.
		float row = floor(at.y / 21.333), along = at.x + mod(row, 2.0) * 16.0 + (noise(at * 0.05) - 0.5) * 3.0;
		joint = grid(vec2(mod(along, 32.0), mod(at.y, 21.333)), vec2(32.0, 21.333)) + 0.3;
		piece = hash(vec2(floor(along / 32.0), row));
		deep = 0.6;
		relief = 1.3;
		rough = 0.12;
	} else if (style == 7) {
		// Chapa con su dibujo antideslizante.
		joint = grid(mod(at, 128.0), vec2(128.0));
		piece = hash(floor(at / 128.0)) * 0.6;
		vec2 small = mod(at, 16.0) - 8.0;
		float turn = mod(floor(at.x / 16.0) + floor(at.y / 16.0), 2.0);
		vec2 bar = turn > 0.5 ? small : small.yx;
		grain = mix(grain, 1.6, (1.0 - smoothstep(4.0, 5.5, abs(bar.x))) * (1.0 - smoothstep(0.8, 2.0, abs(bar.y))) * 0.6);
		rough = -0.12;
	} else if (style == 9) {
		// Tierra de obra, con piedrecillas.
		float bits = noise(at * 0.55) * 0.55 + noise(at * 1.3) * 0.45;
		piece = smoothstep(0.35, 0.75, bits) * 0.8 + noise(at * 0.03) * 0.5;
		grain = bits;
		relief = 0.0;
		rough = 0.2;
	} else {
		float size = style == 0 ? 128.0 : style == 2 ? 32.0 : style == 6 ? 256.0 : 64.0;
		vec2 tile = floor(at / size);
		joint = grid(mod(at, size), vec2(size));
		piece = hash(tile);
		if (style == 2) piece = mix(piece * 0.7, mod(tile.x + tile.y, 2.0), 0.4);
		if (style == 8) piece = mix(piece * 0.5, mod(tile.x + tile.y, 2.0) * 1.5, 0.75);
		if (style == 6) piece *= 0.4;
	}
	look += vec2(0.0, piece * 0.37);
	if (style == 1) worn = dot(texture(planks, at.yx / 300.0 + vec2(0.0, piece * 0.37)).rgb, vec3(0.333));
	else if (style == 2 || style == 8 || style == 5) worn = dot(texture(tiles, look).rgb, vec3(0.333));
	else if (style == 3 || style == 4) worn = 0.48;
	else worn = dot(texture(concrete, look).rgb, vec3(0.333));

	vec3 color = mix(tones_a[mine], tones_b[mine], piece * 0.5 + stain * 0.35) * mix(0.9, 1.08, grain) * mix(0.72, 1.3, worn);
	if (style == 4) color *= mix(0.72, 1.2, grain);
	color *= mix(deep, 1.0, smoothstep(0.3, 2.0, joint));
	// Un listón donde cambia el suelo.
	float strip = 1.0 - smoothstep(4.0, 5.0, seam);
	color = mix(color, tones_b[0] * mix(0.5, 0.8, smoothstep(0.0, 4.5, seam)), strip);
	// Sombra de contacto al pie de las paredes.
	float wall = max(to_wall(at), 0.0);
	color *= 1.0 - 0.5 * exp(-wall / 11.0);

	hidden = shade(at);
	NORMAL = raised(NORMAL, VERTEX, (smoothstep(0.0, 3.4, joint) * relief * (1.0 - strip) + worn * 0.7 + piece * 0.3) / PX);
	ALBEDO = toned(color, hidden, 1.0);
	EMISSION = ALBEDO * (lamps(at) * mix(0.5, 0.4, hidden) + glance(at, hidden));
	ROUGHNESS = clamp(mix(0.56, 0.8, grain) + 0.15 * (1.0 - smoothstep(0.3, 2.0, joint)) + rough, 0.3, 1.0);
}
#include "lit.gdshaderinc"
