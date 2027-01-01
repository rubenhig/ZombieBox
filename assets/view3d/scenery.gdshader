shader_type spatial;
#include "gaze.gdshaderinc"
#include "smoked.gdshaderinc"
// El decorado: puestos, contenedores, estanterías, mesas... Todo el de un mapa es una sola malla.
// De qué es cada pieza (Stuff, en SceneryMesh.cs) va en la opacidad del color.

uniform vec3 edge : source_color = vec3(0.65, 0.75, 0.78);
uniform float height = 42.0; // px
uniform sampler2D wood : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D coat : source_color, filter_linear_mipmap_anisotropic, repeat_enable;

varying vec3 place;
varying vec3 facing;
varying vec4 color;
varying float open; // 1: da al suelo del mapa; 0: es parte del tejado
const float SHEEN = 1.0;

void vertex() {
	place = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	facing = NORMAL;
	color = vec4(paint(COLOR.rgb), COLOR.a);
	open = UV2.x;
}

float luma(vec3 c) { return dot(c, vec3(0.333)); }

void fragment() {
	vec2 at = place.xz * PX;
	float up = place.y * PX, bump = 0.0, rough = 0.8;
	int stuff = int(color.a * 16.0 + 0.5);
	vec3 tone = color.rgb;
	if (stuff == 1 || stuff == 8) {
		float plank = mod(UV.y, 10.7), which = stuff == 8 ? hash(vec2(floor(UV.y / 10.7), floor(UV.x / 300.0))) : 0.5;
		float gap = stuff == 8 ? smoothstep(0.2, 1.3, min(plank, 10.7 - plank)) : 1.0;
		float veins = luma(texture(wood, UV.yx / 150.0 + which).rgb);
		tone *= mix(0.9, 1.1, which) * mix(1.1, 1.65, veins) * mix(0.6, 1.0, gap);
		bump = gap * 0.8 + veins * 0.8;
		rough = 0.66;
	} else if (stuff == 2) {
		float wave = abs(fract(UV.x / 10.667) - 0.5) * 2.0, rust = smoothstep(0.68, 0.86, noise(UV * 0.05) * 0.6 + noise(UV * 0.2) * 0.4);
		tone *= mix(0.74, 1.05, smoothstep(0.2, 0.55, wave)) * mix(0.85, 1.15, luma(texture(coat, UV / 260.0).rgb));
		tone = mix(tone, vec3(0.2, 0.1, 0.055), rust * 0.4);
		bump = smoothstep(0.2, 0.6, wave) * 2.6;
		rough = mix(0.45, 0.85, rust);
	} else if (stuff == 3) {
		float leaf = noise(at * 0.28) * 0.6 + noise(at * 0.7) * 0.4;
		tone *= mix(0.5, 1.4, leaf);
		bump = leaf * 5.0;
	} else if (stuff == 4) {
		tone *= mix(0.9, 1.06, noise(at * 0.06)) * mix(0.95, 1.05, noise(at * 0.9));
		bump = noise(at * 0.05) * 3.0;
		rough = 0.95;
	} else if (stuff == 5) rough = 0.35;
	else if (stuff == 7) {
		tone *= mix(0.9, 1.08, noise(at * 0.12));
		rough = 0.92;
	} else if (stuff == 0) {
		float skin = luma(texture(coat, (abs(facing.y) > 0.5 ? at : UV) / 220.0).rgb);
		tone *= mix(0.8, 1.2, skin);
		bump = skin * 0.6;
		rough = 0.6;
	}

	float unlit;
	vec3 near;
	if (open > 0.5) {
		vec2 front = at + facing.xz * 9.0;
		tone *= mix(0.55, 1.0, smoothstep(0.0, 20.0, up));
		unlit = shade(front);
		near = lamps(front);
	} else {
		// Lo hundido, más oscuro; y el canto de fuera, claro: dónde acaba la pared se ve siempre.
		tone *= mix(0.45, 1.0, smoothstep(height - 14.0, height - 1.0, up));
		float inside = -to_wall(at), rim = (1.0 - smoothstep(3.0, 5.0, inside)) * step(height - 1.5, up);
		tone = mix(tone, mix(tone, edge, 0.75), rim);
		unlit = shade_above(at, true);
		near = lamps(at) * 0.25;
	}
	NORMAL = raised(NORMAL, VERTEX, bump / PX);
	hidden = unlit;
	ALBEDO = toned(tone, unlit, 0.5);
	EMISSION = ALBEDO * (near * mix(0.7, 0.5, unlit) + glance(at, unlit) * (open > 0.5 ? 0.8 : 0.65) + 0.04);
	if (stuff == 6) EMISSION += color.rgb * mix(0.75, 0.3, unlit);
	if (open > 0.5 && cloud_count > 0) {
		vec2 smoke = smoked(at + facing.xz * 2.0);
		ALBEDO *= 1.0 - smoke.x;
		EMISSION = mix(EMISSION, smoke_tone(at, up, min(smoke.y, unlit)), smoke.x);
	}
	ROUGHNESS = rough;
}
#include "lit.gdshaderinc"
