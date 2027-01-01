shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled;
#include "common.gdshaderinc"
// Hasta dónde llega de verdad algo que se para en las paredes: la malla trae ya su contorno (ver Reaches3D). Lo
// que ve una cámara lleva ondas; lo que alcanza una cegadora, rayos. Así no depende solo del color.

uniform vec2 center;
uniform float radius = 300.0; // píxeles
uniform vec4 tint : source_color = vec4(1.0);
uniform float fill = 0.12;
uniform float edge = 3.0;
uniform float waves = 0.0;
uniform float rays = 0.0;
uniform float clock = 0.0;

varying vec3 place;

void vertex() { place = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }

void fragment() {
	vec2 at = place.xz * PX, p = at - center;
	float far = length(p), d = far - radius;
	if (d > 2.0 || outside(at)) discard;
	float soft = max(fwidth(far), 0.5), inside = 1.0 - smoothstep(-soft, 0.0, d);
	float line = inside * smoothstep(-edge - soft, -edge, d);
	float body = fill * mix(0.55, 1.0, far / radius);
	// Una onda cada dos segundos, del centro hacia fuera.
	float wave = fract(far / radius - clock * 0.5);
	body += waves * fill * 1.1 * smoothstep(0.86, 1.0, wave) * (1.0 - far / radius);
	float ray = abs(fract(atan(p.y, p.x) / TAU * 24.0) - 0.5) * 2.0;
	body += rays * fill * 1.6 * smoothstep(0.62, 0.74, ray) * smoothstep(0.12, 0.3, far / radius) * (1.0 - smoothstep(0.55, 0.95, far / radius));
	ALPHA = max(line * 0.9, body * inside) * tint.a;
	ALBEDO = tint.rgb;
}
