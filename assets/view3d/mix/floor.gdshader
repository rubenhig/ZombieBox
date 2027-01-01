shader_type spatial;
render_mode cull_disabled;
#include "gaze.gdshaderinc"

uniform int style = 0; // 0 losas, 1 tablones, 2 baldosas
uniform vec3 tone_a : source_color = vec3(0.4);
uniform vec3 tone_b : source_color = vec3(0.3);
uniform sampler2D detail : source_color, filter_linear_mipmap_anisotropic, repeat_enable;

varying vec3 place;
const float SHEEN = 0.7;

void vertex() { place = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }

void fragment() {
	vec2 at = place.xz * PX;
	float grain = noise(at * 0.35) * 0.5 + noise(at * 0.09) * 0.5, stain = noise(at * 0.012 + 7.0);
	float joint, piece;
	if (style == 1) {
		// Tablones de 24 px de ancho, cada fila desplazada.
		float row = floor(at.y / 24.0), along = at.x + hash(vec2(row, 3.0)) * 190.0;
		vec2 in_plank = vec2(mod(along, 190.0), mod(at.y, 24.0));
		joint = min(min(in_plank.x, 190.0 - in_plank.x), min(in_plank.y, 24.0 - in_plank.y));
		piece = hash(vec2(floor(along / 190.0), row));
		grain = mix(grain, noise(vec2(at.x * 0.04, at.y * 0.7)), 0.7);
	} else {
		float size = style == 0 ? 128.0 : 32.0;
		vec2 cell = floor(at / size), inside = mod(at, size);
		joint = min(min(inside.x, size - inside.x), min(inside.y, size - inside.y));
		piece = hash(cell);
		if (style == 2) piece = mix(piece * 0.7, mod(cell.x + cell.y, 2.0), 0.4);
	}
	float worn = dot(texture(detail, (style == 1 ? at.yx : at) / 300.0 + vec2(0.0, piece * 0.37)).rgb, vec3(0.333));
	vec3 color = mix(tone_a, tone_b, piece * 0.5 + stain * 0.35) * mix(0.9, 1.08, grain) * mix(0.72, 1.3, worn);
	color *= mix(0.66, 1.0, smoothstep(0.3, 2.0, joint));
	// Sombra de contacto al pie de las paredes.
	float wall = max(to_wall(at), 0.0);
	color *= 1.0 - 0.5 * exp(-wall / 11.0);

	hidden = shade(at);
	NORMAL = raised(NORMAL, VERTEX, (smoothstep(0.0, 3.4, joint) * 1.5 + worn * 0.7 + piece * 0.3) / PX);
	ALBEDO = toned(color, hidden, 1.0) * corner(at);
	EMISSION = ALBEDO * (lamps(at) * mix(0.5, 0.4, hidden) + glance(at, hidden));
	ROUGHNESS = mix(0.56, 0.8, grain) + 0.15 * (1.0 - smoothstep(0.3, 2.0, joint));
}
#include "lit.gdshaderinc"
