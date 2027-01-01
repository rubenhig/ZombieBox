shader_type spatial;
#include "gaze.gdshaderinc"
// Objetos de colores lisos: el color va en los vértices y, si hay, en cada copia.

uniform vec3 base : source_color = vec3(1.0);
uniform vec3 glow : source_color = vec3(0.0);
uniform vec4 flash : source_color = vec4(1.0, 1.0, 1.0, 0.0);
uniform float clarity = 1.0;
uniform float under_fog = 1.0;
uniform float readable = 0.0; // 1: se sigue distinguiendo en la sombra, como las paredes

varying vec3 place;
varying vec3 color;
const float SHEEN = 1.2;

void vertex() {
	place = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	color = paint(COLOR.rgb) * base;
}

void fragment() {
	if (fract(52.9829189 * fract(dot(floor(FRAGCOORD.xy), vec2(0.06711056, 0.00583715)))) >= clarity) discard;
	vec2 at = place.xz * PX;
	hidden = shade(at) * under_fog;
	float lit = 1.0 - hidden * mix(0.8, 0.3, readable);
	ALBEDO = toned(color, hidden, 1.0) * corner(at);
	EMISSION = ALBEDO * (lamps(at) * 0.6 + 0.04 + glance(at, hidden)) + glow * lit;
	EMISSION = mix(EMISSION, flash.rgb, flash.a);
	ROUGHNESS = 0.55;
}
#include "lit.gdshaderinc"
