shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled;
#include "common.gdshaderinc"
// Humo y polvo: bolas blandas que recogen la luz de las lámparas.
varying vec4 color;
varying vec3 place;

void vertex() {
	color = vec4(paint(COLOR.rgb), COLOR.a);
	place = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
}

void fragment() {
	float far = length(UV * 2.0 - 1.0);
	ALBEDO = color.rgb * (0.35 + lamps(place.xz * PX));
	ALPHA = smoothstep(1.0, 0.35, far) * color.a;
}
