shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled;
#include "common.gdshaderinc"
// La caja que se cierra, en el suelo: lo de fuera rayado en rojo, dónde estará el borde dentro de
// un rato, a trazos, y el sitio en el que acaba.

uniform vec4 now; // origen y fin, en píxeles
uniform vec4 later;
uniform vec2 target;
uniform vec4 danger : source_color = vec4(1.0, 0.2, 0.1, 1.0);
uniform vec4 warn : source_color = vec4(1.0, 0.7, 0.2, 1.0);
uniform float closing = 0.0; // 1: ya hay algo fuera
varying vec3 place;

void vertex() { place = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }

// Distancia al borde de un rectángulo: negativa, dentro.
float from_edge(vec2 at, vec4 r) {
	vec2 d = max(r.xy - at, at - r.zw);
	return length(max(d, 0.0)) + min(max(d.x, d.y), 0.0);
}

void fragment() {
	vec2 at = place.xz * PX;
	float soft = max(fwidth(at.x), 0.5), edge = from_edge(at, now);
	float out_there = closing * smoothstep(-soft, soft, edge);
	float stripe = smoothstep(0.24, 0.27, abs(fract((at.x + at.y + TIME * 14.0) / 64.0) - 0.5));
	vec3 color = danger.rgb * mix(0.55, 1.0, stripe);
	float a = out_there * mix(0.3, 0.46, stripe);
	// El resplandor del borde, por dentro.
	a = max(a, closing * (1.0 - out_there) * 0.4 * smoothstep(-46.0, 0.0, edge));

	// A trazos, adónde llega.
	float next = from_edge(at, later);
	vec2 side = abs(at - (later.xy + later.zw) * 0.5) - (later.zw - later.xy) * 0.5;
	float along = abs(side.x) < abs(side.y) ? at.y : at.x;
	float dash = smoothstep(0.2, 0.24, abs(fract(along / 44.0) - 0.5));
	float mark = (1.0 - smoothstep(2.5 - soft, 2.5 + soft, abs(next))) * dash * step(edge, -6.0);
	// Y dónde acaba: una diana con cuatro flechas hacia dentro.
	vec2 p = at - target;
	float far = length(p);
	mark = max(mark, 1.0 - smoothstep(2.0 - soft, 2.0 + soft, abs(far - 30.0)));
	mark = max(mark, 1.0 - smoothstep(4.0, 4.0 + soft, far));
	vec2 q = abs(p.x) > abs(p.y) ? vec2(abs(p.x), p.y) : vec2(abs(p.y), p.x);
	float beat = 4.0 * sin(TIME * 4.0);
	float head = step(40.0 + beat, q.x) * step(q.x, 56.0 + beat) * (1.0 - smoothstep(-soft, soft, abs(q.y) - (q.x - 40.0 - beat) * 0.7));
	mark = max(mark, head);
	ALBEDO = mix(color, warn.rgb, mark) * mix(1.0, 0.8, unseen(at));
	ALPHA = max(a, mark * 0.85);
}
