shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled;
#include "gaze.gdshaderinc"
// Manchas, aros y la sombra de contacto. Fuera de lo que se ve, apagadas: que no llamen la atención.

uniform int shape = 0; // 0 salpicadura, 1 aro, 2 redondel suave
varying vec3 place;
varying vec4 color;
varying float seed;

void vertex() {
	place = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	color = vec4(paint(COLOR.rgb), COLOR.a);
	seed = INSTANCE_CUSTOM.x;
}

void fragment() {
	vec2 p = UV * 2.0 - 1.0, at = place.xz * PX;
	float far = length(p), a;
	if (shape == 0) {
		float angle = atan(p.y, p.x);
		vec2 around = vec2(cos(angle), sin(angle));
		float reach = 0.34 + 0.34 * noise(around * 1.6 + seed * 31.0) + 0.3 * pow(noise(around * 4.5 + seed * 57.0), 2.0);
		a = 1.0 - smoothstep(reach - 0.05, reach, far);
		a = max(a, smoothstep(0.8, 0.84, noise(p * 7.0 + seed * 91.0)) * (1.0 - smoothstep(0.7, 0.95, far)));
	} else if (shape == 1) a = smoothstep(0.74, 0.8, far) * (1.0 - smoothstep(0.94, 1.0, far));
	else a = pow(max(1.0 - far, 0.0), 1.4);
	float unlit = shade(at);
	ALBEDO = mix(color.rgb * 0.8, mix(color.rgb, vec3(dot(color.rgb, vec3(0.3, 0.55, 0.15))), 0.55) * 0.4, unlit);
	ALPHA = a * color.a * mix(1.0, 0.6, unlit);
}
