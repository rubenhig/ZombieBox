shader_type spatial;
render_mode cull_disabled;
#include "gaze.gdshaderinc"
// La tela de una bandera al viento. El color va en cada copia; la forma dice de quién es:
// propia, con dos puntas y un redondel; rival, en pico y con bandas.

varying vec3 place;
varying vec3 color;
varying float rival;
const float SHEEN = 0.2;

void vertex() {
	float along = UV.x, phase = along * 6.0 - TIME * 5.5 + INSTANCE_CUSTOM.y * 7.0;
	VERTEX.z += along * sin(phase) * 0.26;
	VERTEX.y += along * (sin(phase * 0.7 + 1.0) * 0.1 - 0.12 * along);
	NORMAL = normalize(vec3(-cos(phase) * 0.9 * along, 0.25, 1.0));
	place = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	color = paint(COLOR.rgb);
	rival = INSTANCE_CUSTOM.x;
}

void fragment() {
	vec2 p = UV;
	float middle = abs(p.y - 0.5), border, badge;
	if (rival > 0.5) {
		border = (1.0 - p.x) * 0.5 - middle;
		badge = smoothstep(0.1, 0.12, abs(fract(p.x * 2.6) - 0.5)) < 0.5 ? 1.0 : 0.0;
	} else {
		border = 1.0 - p.x - (0.5 - middle) * 0.5;
		badge = 1.0 - smoothstep(0.17, 0.19, length((p - vec2(0.38, 0.5)) * vec2(1.3, 1.0)));
	}
	if (border < 0.0) discard;
	vec3 dye = mix(color, vec3(1.0, 0.95, 0.85), badge * 0.9);
	dye = mix(dye, color * 0.45, 1.0 - smoothstep(0.03, 0.06, min(border, min(p.y, 1.0 - p.y))));
	hidden = shade(place.xz * PX);
	ALBEDO = dye;
	float fold = 0.72 + 0.28 * NORMAL.x;
	EMISSION = dye * mix(0.5, 0.34, hidden) * fold; // se reconoce también a oscuras
	ROUGHNESS = 0.9;
}
#include "lit.gdshaderinc"
