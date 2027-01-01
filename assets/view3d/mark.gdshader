shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled;
#include "common.gdshaderinc"
// Una marca en el suelo: hasta dónde llega o cuánto ocupa algo. El borde de fuera es la medida exacta. Lleva
// un filo oscuro a cada lado para leerse igual en el suelo claro que en el oscuro.

uniform int shape = 0; // 0 círculo, 1 cono, 2 carril
uniform vec2 size = vec2(100.0); // radio, o largo y ancho del carril, en píxeles
uniform float spread = 0.5; // medio ángulo del cono, en radianes
uniform vec2 sheet = vec2(200.0); // lo que mide la lámina en la que se dibuja
uniform vec4 tint : source_color = vec4(1.0);
uniform float fill = 0.2;
uniform float edge = 4.0;
uniform float dashes = 0.0; // trozos del borde; 0, seguido
uniform float hatch = 0.0; // rayado de «no se puede»
uniform float progress = 0.0; // de 0 a 1, un relleno que crece desde el centro
uniform float clock = 0.0;
uniform bool on_walls = false; // la copia que va sobre los tejados

varying vec3 place;

void vertex() { place = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }

void fragment() {
	if (on_walls && to_wall(place.xz * PX) > 0.0 || outside(place.xz * PX)) discard;
	vec2 p = (UV - 0.5) * sheet;
	float far = length(p), d, deep = size.x;
	if (shape == 0) d = far - size.x;
	else if (shape == 1) {
		float turn = abs(atan(p.y, p.x));
		float side = turn - spread > 1.57 ? far : far * sin(turn - spread);
		d = max(far - size.x, side);
	} else {
		vec2 q = abs(p - vec2(size.x * 0.5, 0.0)) - size * 0.5;
		d = length(max(q, 0.0)) + min(max(q.x, q.y), 0.0);
		deep = size.y * 0.5;
	}
	float soft = max(fwidth(d), 0.5);
	float inside = 1.0 - smoothstep(-soft, 0.0, d);
	float line = inside * smoothstep(-edge - soft, -edge, d);
	float dark = (1.0 - smoothstep(0.5, 3.0, d)) * smoothstep(-edge - 3.5, -edge, d);
	if (dashes > 0.0) {
		float along = fract(atan(p.y, p.x) / TAU * dashes + clock * 0.25);
		float cut = smoothstep(0.0, 0.04, along) * (1.0 - smoothstep(0.58, 0.62, along));
		line *= cut;
		dark *= cut;
	}
	// Más lleno hacia el borde: dentro se sigue viendo el suelo y a la gente.
	float body = inside * fill * mix(0.35, 1.0, smoothstep(-deep, 0.0, d) * smoothstep(-deep * 0.6, 0.0, d));
	body = max(body, inside * (1.0 - smoothstep(deep * progress - 2.0, deep * progress, far)) * fill * step(0.001, progress) * 1.3);
	float stripe = smoothstep(0.42, 0.5, abs(fract((p.x + p.y) / 26.0 - clock * 0.15) - 0.5) * 2.0);
	body = mix(body, inside * fill * mix(0.5, 2.2, stripe), hatch);
	float a = max(line, body);
	float shadow = dark * 0.5 * (1.0 - line);
	ALPHA = (a + shadow * (1.0 - a)) * tint.a;
	ALBEDO = mix(vec3(0.03, 0.025, 0.02), tint.rgb, a / max(a + shadow * (1.0 - a), 0.001));
}
