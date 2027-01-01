shader_type spatial;
render_mode blend_mix, cull_disabled, depth_draw_never, shadows_disabled;
#include "gaze.gdshaderinc"
// Lo pintado y lo tirado en el suelo: números, flechas, franjas, manchas y papeles. Es plano, y gastado
// para que no destaque más que quien juega.
varying vec3 place;
varying vec4 color;
varying float worn; // 0 entero, 1 pintura gastada, 2 mancha redonda
const float SHEEN = 0.3;

void vertex() {
	place = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	color = vec4(paint(COLOR.rgb), COLOR.a);
	worn = UV2.x;
}

void fragment() {
	vec2 at = place.xz * PX;
	float a = color.a;
	if (worn > 1.5) {
		vec2 p = UV * 2.0 - 1.0;
		a *= smoothstep(1.0, 0.45, length(p) + (noise(at * 0.06) - 0.5) * 0.9);
	} else if (worn > 0.5) a *= smoothstep(0.22, 0.5, noise(at * 0.13) * 0.55 + noise(at * 0.5) * 0.45);
	hidden = shade(at);
	ALBEDO = toned(color.rgb, hidden, 1.0);
	EMISSION = ALBEDO * (lamps(at) * mix(0.5, 0.4, hidden) + glance(at, hidden));
	ALPHA = a;
	ROUGHNESS = 0.8;
}
#include "lit.gdshaderinc"
