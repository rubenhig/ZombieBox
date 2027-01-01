shader_type spatial;
render_mode unshaded, blend_add, cull_disabled, depth_draw_never, shadows_disabled;
#include "common.gdshaderinc"
// Lo que brilla: balas, chispas, fogonazos y ondas. El color va en cada copia y su claridad, en la opacidad.

uniform float power = 1.0; // por encima de 1, resplandece
uniform int shape = 0; // 0 trazo, 1 punto suave, 2 aro
varying vec4 color;

void vertex() { color = vec4(paint(COLOR.rgb), COLOR.a); }

void fragment() {
	vec2 p = UV * 2.0 - 1.0;
	float a;
	if (shape == 0) a = pow(UV.x, 1.6) * smoothstep(1.0, 0.25, abs(p.y)) * smoothstep(1.0, 0.93, UV.x);
	else if (shape == 1) a = pow(max(1.0 - length(p), 0.0), 1.8);
	else a = smoothstep(0.72, 0.9, length(p)) * smoothstep(1.0, 0.94, length(p));
	ALBEDO = color.rgb * a * color.a * power;
}
