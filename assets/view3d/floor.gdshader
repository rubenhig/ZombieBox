shader_type spatial;
render_mode cull_disabled, specular_schlick_ggx;
#include "common.gdshaderinc"

uniform int style = 0; // 0 losas, 1 tablones, 2 baldosas
uniform vec3 tone_a : source_color = vec3(0.4);
uniform vec3 tone_b : source_color = vec3(0.3);

varying vec3 place;

void vertex() { place = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }

void fragment() {
	vec2 at = place.xz * PX;
	float grain = noise(at * 0.35) * 0.5 + noise(at * 0.09) * 0.5, stain = noise(at * 0.012 + 7.0);
	float joint, piece;
	if (style == 1) {
		// Tablones de 24 px de ancho, cada fila desplazada.
		float row = floor(at.y / 24.0);
		float along = at.x + hash(vec2(row, 3.0)) * 190.0;
		vec2 in_plank = vec2(mod(along, 190.0), mod(at.y, 24.0));
		joint = min(min(in_plank.x, 190.0 - in_plank.x), min(in_plank.y, 24.0 - in_plank.y));
		piece = hash(vec2(floor(along / 190.0), row));
		grain = mix(grain, noise(vec2(at.x * 0.04, at.y * 0.7)), 0.7);
	} else {
		float size = style == 0 ? 128.0 : 32.0;
		vec2 cell = floor(at / size), inside = mod(at, size);
		joint = min(min(inside.x, size - inside.x), min(inside.y, size - inside.y));
		piece = hash(cell);
		if (style == 2) piece = mix(piece * 0.5, mod(cell.x + cell.y, 2.0), 0.55);
	}
	vec3 color = mix(tone_a, tone_b, piece * 0.55 + stain * 0.45) * mix(0.82, 1.14, grain);
	color *= mix(0.55, 1.0, smoothstep(0.4, 2.2, joint));

	// Manchas grandes y sombra de contacto al pie de las paredes.
	color *= mix(0.78, 1.06, smoothstep(0.2, 0.75, stain));
	float wall = max(to_wall(at), 0.0);
	color *= 1.0 - 0.6 * exp(-wall / 15.0);

	float hidden = unseen(at);
	float lit = 1.0 - hidden * 0.52;
	ALBEDO = color * lit;
	EMISSION = color * lamps(at) * (1.0 - hidden * 0.8) + DARK * hidden;
	ROUGHNESS = mix(0.95, 0.62, smoothstep(0.35, 0.8, grain));
	SPECULAR = 0.25 * (1.0 - hidden);
}
