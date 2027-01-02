shader_type spatial;
stencil_mode write, 1; // para behind
#include "gaze.gdshaderinc"

uniform sampler2D skin : source_color, filter_linear_mipmap;
uniform float garment_hue = -1.0; // color de la ropa, o -1 para dejarla como está
uniform vec2 garment = vec2(1.0); // cuánto se satura y se aclara
uniform vec3 metal : source_color = vec3(1.0); // tinte de lo gris
uniform vec3 tint : source_color = vec3(1.0);
uniform vec4 flash : source_color = vec4(1.0, 0.25, 0.15, 0.0);
uniform vec3 glow : source_color = vec3(0.0);
uniform vec3 mark : source_color = vec3(0.0); // su color, bien visible desde arriba
uniform float fallen = 0.0; // un cuerpo en el suelo: apagado, para no confundirlo con alguien de pie
uniform float clarity = 1.0; // se desvanece a los lados de la mirada
uniform float under_fog = 1.0; // 0: uno mismo y lo que ve el equipo

varying vec3 place;

void vertex() { place = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }

vec3 to_hsv(vec3 c) {
	vec4 k = vec4(0.0, -1.0 / 3.0, 2.0 / 3.0, -1.0);
	vec4 p = mix(vec4(c.bg, k.wz), vec4(c.gb, k.xy), step(c.b, c.g));
	vec4 q = mix(vec4(p.xyw, c.r), vec4(c.r, p.yzx), step(p.x, c.r));
	float d = q.x - min(q.w, q.y);
	return vec3(abs(q.z + (q.w - q.y) / (6.0 * d + 1e-6)), d / (q.x + 1e-6), q.x);
}

vec3 to_rgb(vec3 c) {
	vec3 p = abs(fract(c.xxx + vec3(1.0, 2.0 / 3.0, 1.0 / 3.0)) * 6.0 - 3.0);
	return c.z * mix(vec3(1.0), clamp(p - 1.0, 0.0, 1.0), c.y);
}

float dither(vec2 pixel) {
	// Ruido de gradiente entrelazado: sin dibujo que llame la atención.
	return fract(52.9829189 * fract(dot(floor(pixel), vec2(0.06711056, 0.00583715))));
}

void fragment() {
	if (dither(FRAGCOORD.xy) >= clarity) discard;
	vec3 color = texture(skin, UV).rgb;
	vec3 hsv = to_hsv(color);
	// Ropa: ni piel ni cuero, que son tonos tierra.
	float cloth = step(0.14, hsv.x) * step(hsv.x, 0.94) + step(0.94, hsv.x) + step(hsv.x, 0.14) * step(0.93, hsv.y);
	cloth = clamp(cloth, 0.0, 1.0) * smoothstep(0.3, 0.42, hsv.y);
	if (garment_hue >= 0.0) color = mix(color, to_rgb(vec3(garment_hue, min(hsv.y * garment.x, 1.0), min(hsv.z * garment.y, 1.0))), cloth);
	color = mix(color * metal, color, smoothstep(0.12, 0.35, hsv.y)) * tint;

	vec2 at = place.xz * PX;
	hidden = shade(at) * under_fog;
	float over = smoothstep(0.25, 0.9, (INV_VIEW_MATRIX * vec4(NORMAL, 0.0)).y) * step(0.001, dot(mark, mark));
	color = mix(color, mark * mix(0.75, 1.1, dot(color, vec3(0.333))), over * 0.5);
	float lit = 1.0 - hidden * mix(0.45, 0.9, fallen) - fallen * 0.1;
	color = mix(color, vec3(dot(color, vec3(0.333))) * vec3(0.62, 0.56, 0.5), fallen * 0.72);
	ALBEDO = toned(color, hidden, 1.0);
	ALBEDO = mix(ALBEDO, vec3(0.17, 0.14, 0.12) * DIM, hidden * fallen * 0.7);
	// Un canto claro los despega del suelo.
	float rim = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 2.4);
	vec3 around = lamps(at);
	EMISSION = ALBEDO * (around * 0.4 + 0.08 + warm_tone * FILL * (1.0 - hidden) * 0.7) + rim * (mix(vec3(0.5, 0.46, 0.4), vec3(0.16, 0.2, 0.28), hidden) + around * 0.3) * lit + glow * lit;
	EMISSION = mix(EMISSION, flash.rgb, flash.a);
	ROUGHNESS = 0.75;
	SPECULAR = 0.3;
}

void light() {
	float reach = LIGHT_IS_DIRECTIONAL ? 1.0 : 1.0 - hidden;
	float facing = dot(NORMAL, LIGHT);
	float band = smoothstep(-0.08, 0.22, facing) * 0.68 + smoothstep(0.35, 0.75, facing) * 0.32;
	// Con un tope: ni la mirada de cerca ni un disparo al lado borran de quién se trata.
	DIFFUSE_LIGHT = min(DIFFUSE_LIGHT + band * reach * ATTENUATION * LIGHT_COLOR * 0.318, max(DIFFUSE_LIGHT, vec3(0.95)));
	vec3 halfway = normalize(LIGHT + VIEW);
	SPECULAR_LIGHT += smoothstep(0.9, 0.96, dot(NORMAL, halfway)) * reach * ATTENUATION * LIGHT_COLOR * 0.02;
}
