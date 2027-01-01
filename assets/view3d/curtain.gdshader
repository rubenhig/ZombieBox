shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled;
#include "common.gdshaderinc"
// Una cortina de luz que sube del suelo y se deshace: el borde de una zona o el de la caja.

uniform vec4 tone : source_color = vec4(1.0);
uniform float bars = 0.0; // 1: a barrotes, para lo del rival
uniform float scan = 0.0; // 1: con franjas que suben
uniform float core = 0.0; // 1: el pie, casi blanco
varying vec3 place;
varying float up;

void vertex() {
	place = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	up = VERTEX.y + 0.5; // mallas de altura uno
}

void fragment() {
	float along = (place.x + place.z) * PX, tall = place.y * PX;
	float a = pow(1.0 - up, 1.7);
	a *= mix(1.0, 0.25 + 0.75 * smoothstep(0.2, 0.32, abs(fract(along / 15.0) - 0.5)), bars);
	a *= mix(1.0, 0.62 + 0.38 * smoothstep(0.25, 0.4, abs(fract((tall - TIME * 16.0) / 20.0 + 0.12 * sin(along * 0.05)) - 0.5)), scan);
	float foot = core * (1.0 - smoothstep(0.02, 0.09, up));
	ALBEDO = mix(tone.rgb, vec3(1.0, 0.88, 0.72), foot * 0.8) * mix(1.0, 0.8, unseen(place.xz * PX));
	ALPHA = clamp(a * tone.a + foot, 0.0, 1.0);
}
