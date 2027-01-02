shader_type spatial;
render_mode unshaded, blend_mix, cull_back, depth_draw_never, depth_test_inverted, shadows_disabled;
// Lo que una pared tapa de alguien a quien ya se ve: se adivina a través, sin llegar a dibujarlo. Solo donde
// hay algo delante, y una vez por píxel: character deja un 1 donde se ha dibujado a alguien.
stencil_mode read, write, compare_not_equal, 1;
#include "gaze.gdshaderinc"

uniform sampler2D skin : source_color, filter_linear_mipmap;
uniform float fallen = 0.0;
uniform float clarity = 1.0;
uniform float under_fog = 1.0;

varying vec3 place;

void vertex() { place = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }

void fragment() {
	hidden = shade(place.xz * PX) * under_fog;
	ALBEDO = mix(texture(skin, UV).rgb, vec3(0.75, 0.82, 0.9), 0.35) * 0.9;
	// En la sombra, nada: no dice de nadie más de lo que ya se ve.
	ALPHA = 0.5 * clamp(clarity, 0.0, 1.0) * (1.0 - hidden) * (1.0 - fallen);
}
