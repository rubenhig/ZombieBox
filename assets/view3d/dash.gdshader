shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled;
#include "common.gdshaderinc"
// Un trazo redondeado con filo oscuro, para el arco de un lanzamiento. En el azar de cada copia va su proporción.
varying vec4 color;
varying float ratio;

void vertex() {
	color = vec4(paint(COLOR.rgb), COLOR.a);
	ratio = INSTANCE_CUSTOM.x;
}

void fragment() {
	vec2 p = (UV * 2.0 - 1.0) * vec2(ratio, 1.0);
	float d = length(vec2(max(abs(p.x) - (ratio - 1.0), 0.0), p.y)), soft = fwidth(d);
	float core = 1.0 - smoothstep(0.62 - soft, 0.62, d);
	ALBEDO = mix(vec3(0.03, 0.025, 0.02), color.rgb, core);
	ALPHA = (1.0 - smoothstep(0.75, 1.0, d)) * mix(0.55, 1.0, core) * color.a;
}
