shader_type spatial;
#include "gaze.gdshaderinc"
#include "smoked.gdshaderinc"

uniform vec3 side : source_color = vec3(0.3);
uniform vec3 top : source_color = vec3(0.35);
uniform vec3 edge : source_color = vec3(0.65, 0.75, 0.78);
uniform vec3 stripe : source_color = vec3(0.8, 0.5, 0.2);
uniform float height = 50.0; // px
uniform int pattern = 0; // de los muros: 0 ladrillo, 1 paneles, 2 fachada con tejas, 3 azulejo de estación
uniform sampler2D wood : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D coat : source_color, filter_linear_mipmap_anisotropic, repeat_enable;

varying vec3 place;
varying vec3 facing;
varying vec4 block; // los bloques sueltos llevan su color; en la opacidad, si son contenedores (0.5) o cajas de madera (0.75)
const float SHEEN = 1.0;

void vertex() {
	place = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	facing = NORMAL;
	block = vec4(paint(COLOR.rgb), COLOR.a);
}

float luma(vec3 c) { return dot(c, vec3(0.333)); }

void fragment() {
	vec2 at = place.xz * PX;
	float up = place.y * PX;
	bool above = facing.y > 0.5, metal = block.a < 0.6, crate = !metal && block.a < 0.9;
	float along = abs(facing.x) > 0.5 ? at.y : at.x;
	// El mismo dibujo por arriba que por los lados: en horizontal y en vertical.
	vec2 uv = above ? at : vec2(along, up);
	vec3 color, line = edge;
	float bump = 0.0, rough = 0.82, inside = above ? -to_wall(at) : 0.0;
	if (metal) {
		float wave = abs(fract((above ? at.x : along) / 10.667) - 0.5) * 2.0, rust = smoothstep(0.7, 0.86, noise(uv * 0.05) * 0.6 + noise(uv * 0.2) * 0.4);
		color = block.rgb * mix(0.72, 1.05, smoothstep(0.2, 0.55, wave)) * mix(0.85, 1.15, luma(texture(coat, uv / 260.0).rgb));
		color = mix(color, vec3(0.2, 0.1, 0.055), rust * 0.45);
		bump = smoothstep(0.2, 0.6, wave) * 2.6;
		rough = mix(0.4, 0.85, rust);
		line = mix(block.rgb, edge, 0.5);
	} else if (crate) {
		// Una caja por casilla: marco, tablas y la veta de la madera.
		vec2 cell = above ? mod(uv, 64.0) : vec2(mod(along, 64.0), up);
		float tall = above ? 64.0 : height, wide = min(cell.x, 64.0 - cell.x), frame = min(wide, min(cell.y, tall - cell.y));
		float plank = mod(cell.y, 10.7), which = hash(vec2(floor(uv.y / 10.7), floor(uv.x / 64.0) + facing.x * 7.0));
		bool rail = frame < 9.0;
		float veins = luma(texture(wood, (rail && wide < 9.0 ? uv : uv.yx) / 150.0 + which).rgb);
		color = block.rgb * (rail ? 1.18 : mix(0.9, 1.08, which)) * mix(1.15, 1.7, veins);
		float gap = smoothstep(0.2, 1.3, min(plank, 10.7 - plank)), lip = smoothstep(0.0, 1.6, abs(frame - 9.0)), rim = smoothstep(0.3, 1.8, wide);
		color *= (rail ? 1.0 : mix(0.62, 1.0, gap)) * mix(0.7, 1.0, lip) * mix(0.45, 1.0, rim);
		bump = (rail ? 2.0 : gap * 0.8) + veins * 0.8;
		bump *= rim;
		rough = 0.66;
		line = mix(block.rgb, edge, 0.55);
	} else if (above && pattern >= 2 && min(min(at.x - map_area.x, map_area.x + map_area.z - at.x), min(at.y - map_area.y, map_area.y + map_area.w - at.y)) > 64.0) {
		// Los edificios de dentro. El borde del mapa sigue siendo el bastidor del plató.
		float skin = luma(texture(coat, at / 260.0).rgb);
		if (pattern == 2) {
			// Tejas: canales de 16 px, en filas que se pisan.
			float row = floor(at.y / 21.333), down = fract(at.y / 21.333), round_ = abs(fract(at.x / 16.0) - 0.5) * 2.0;
			color = stripe * mix(1.1, 0.62, round_ * round_) * mix(0.74, 1.06, smoothstep(0.0, 0.3, down)) * mix(0.8, 1.16, hash(vec2(floor(at.x / 16.0), row))) * mix(0.75, 1.25, skin);
			bump = (1.0 - round_ * round_) * 3.2 + down * 1.2;
		} else {
			// Losas de piedra con su junta, y una moldura a lo largo.
			vec2 slab = mod(at, 64.0);
			float gap = smoothstep(0.5, 2.0, min(min(slab.x, 64.0 - slab.x), min(slab.y, 64.0 - slab.y))), groove = smoothstep(0.6, 1.8, abs(inside - 13.0));
			color = stripe * mix(0.6, 1.0, gap) * mix(0.72, 1.0, groove) * mix(0.9, 1.08, hash(floor(at / 64.0))) * mix(0.7, 1.3, skin);
			bump = gap * 1.2 + groove;
			rough = 0.62;
		}
	} else if (above) {
		// Por arriba se ve que son paredes de plató: un bastidor de listones sobre la tabla.
		vec2 bay = mod(at, 64.0);
		float bar = min(min(bay.x, 64.0 - bay.x), min(bay.y, 64.0 - bay.y)), rib = (1.0 - smoothstep(3.6, 4.4, bar)) * smoothstep(6.0, 7.0, inside);
		color = top * mix(0.8, 1.25, luma(texture(coat, at / 300.0).rgb)) * mix(0.72, 1.0, smoothstep(4.0, 9.0, bar));
		color = mix(color, mix(top, vec3(0.36, 0.24, 0.14), 0.7) * mix(1.1, 1.6, luma(texture(wood, at / 150.0).rgb)), rib);
		bump = rib * 2.0;
	}
	else if (pattern == 0) {
		float row = floor(up / 12.5), x = along + mod(row, 2.0) * 16.0;
		vec2 brick = vec2(mod(x, 32.0), mod(up, 12.5));
		float joint = smoothstep(0.2, 1.8, min(min(brick.x, 32.0 - brick.x), min(brick.y, 12.5 - brick.y)));
		float skin = luma(texture(coat, uv / 120.0).rgb);
		color = side * mix(0.68, 1.0, joint) * mix(0.84, 1.14, hash(vec2(floor(x / 32.0), row))) * mix(0.7, 1.3, skin);
		bump = joint * 1.8 + skin * 1.5;
	} else if (pattern == 2) {
		// Revoco pintado, con su zócalo y unas grietas.
		float skin = luma(texture(coat, uv / 180.0).rgb), foot = 1.0 - smoothstep(10.0, 11.0, up);
		color = side * mix(0.78, 1.18, skin) * mix(0.9, 1.06, noise(uv * 0.04));
		color = mix(color, side * 0.52 * mix(0.8, 1.2, skin), foot);
		bump = skin * 1.2 + foot * 1.4;
	} else if (pattern == 3) {
		// Azulejo biselado a matajunta, con una cenefa.
		float row = floor(up / 8.0), x = along + mod(row, 2.0) * 8.0;
		vec2 tile = vec2(mod(x, 16.0), mod(up, 8.0));
		float joint = smoothstep(0.2, 1.3, min(min(tile.x, 16.0 - tile.x), min(tile.y, 8.0 - tile.y)));
		color = mix(side, edge * 0.55, step(3.0, row) * step(row, 3.5)) * mix(0.66, 1.0, joint) * mix(0.92, 1.06, hash(vec2(floor(x / 16.0), row)));
		bump = joint * 1.3;
		rough = 0.38;
	} else {
		float panel = mod(along, 64.0), gap = smoothstep(0.5, 2.0, min(panel, 64.0 - panel));
		color = side * mix(0.66, 1.0, gap) * mix(0.8, 1.2, luma(texture(coat, uv / 200.0).rgb));
		color = mix(color, stripe, smoothstep(9.0, 9.8, up) * (1.0 - smoothstep(14.0, 14.8, up)) * 0.85);
		bump = gap * 1.5;
		rough = 0.6;
	}

	vec3 near;
	float unlit;
	if (above) {
		// Canto claro y redondeado, como en 2D.
		vec2 out_dir = vec2(to_wall(at + vec2(3, 0)) - to_wall(at - vec2(3, 0)), to_wall(at + vec2(0, 3)) - to_wall(at - vec2(0, 3)));
		out_dir = length(out_dir) > 0.01 ? normalize(out_dir) : vec2(0.0);
		float rim = 1.0 - smoothstep(3.0, 5.5, inside);
		color = mix(color * mix(0.74, 1.0, smoothstep(5.0, 14.0, inside)), line, rim * 0.8);
		NORMAL = normalize((VIEW_MATRIX * vec4(normalize(vec3(out_dir.x * rim * 0.9, 1.0, out_dir.y * rim * 0.9)), 0.0)).xyz);
		unlit = shade_above(at, metal || crate);
		near = lamps(at + out_dir * 14.0) * rim * 0.45;
	} else {
		vec2 front = at + facing.xz * 9.0;
		color = mix(color, line, smoothstep(height - 4.0, height - 2.5, up) * 0.7);
		color *= mix(0.55, 1.0, smoothstep(0.0, 20.0, up));
		unlit = shade(front);
		near = lamps(front);
	}
	NORMAL = raised(NORMAL, VERTEX, bump / PX);
	hidden = unlit;
	ALBEDO = toned(color, unlit, crate ? 0.3 : 1.0) * (crate ? mix(vec3(1.0, 0.97, 0.94), vec3(1.05, 1.0, 0.92), unlit) * (above ? 0.9 : 1.0) : vec3(1.0));
	EMISSION = ALBEDO * (near * mix(0.7, 0.5, unlit) + glance(at, unlit) * (above ? 0.65 : 0.8) + 0.04);
	if (!above && cloud_count > 0) {
		vec2 smoke = smoked(at + facing.xz * 2.0);
		ALBEDO *= 1.0 - smoke.x;
		EMISSION = mix(EMISSION, smoke_tone(at, up, min(smoke.y, unlit)), smoke.x);
	}
	ROUGHNESS = rough;
}
#include "lit.gdshaderinc"
