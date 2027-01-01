shader_type spatial;
#include "common.gdshaderinc"

uniform vec3 side : source_color = vec3(0.3);
uniform vec3 top : source_color = vec3(0.35);
uniform vec3 edge : source_color = vec3(0.65, 0.75, 0.78);
uniform vec3 stripe : source_color = vec3(0.8, 0.5, 0.2);
uniform float height = 50.0; // px
uniform int pattern = 0; // de los muros: 0 ladrillo, 1 paneles

varying vec3 place;
varying vec3 facing;
varying vec4 block; // los bloques sueltos llevan su color; en la opacidad, si son contenedores (0.5) o cajas de madera (0.75)

void vertex() {
	place = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	facing = NORMAL;
	block = vec4(paint(COLOR.rgb), COLOR.a);
}

void fragment() {
	vec2 at = place.xz * PX;
	float up = place.y * PX;
	if (facing.y > 0.5) {
		// Arriba: borde claro, como en 2D, con el canto redondeado por la luz.
		float inside = -to_wall(at);
		vec2 out_dir = vec2(to_wall(at + vec2(3, 0)) - to_wall(at - vec2(3, 0)), to_wall(at + vec2(0, 3)) - to_wall(at - vec2(0, 3)));
		out_dir = length(out_dir) > 0.01 ? normalize(out_dir) : vec2(0.0);
		float rim = 1.0 - smoothstep(4.0, 6.5, inside);
		vec3 base = top;
		if (block.a < 0.6) base = block.rgb * mix(0.6, 1.0, smoothstep(0.25, 0.5, abs(fract(at.x / 12.0) - 0.5) * 2.0)) * 0.8;
		else if (block.a < 0.9) {
			vec2 crate = mod(at, 64.0);
			float frame = min(min(crate.x, 64.0 - crate.x), min(crate.y, 64.0 - crate.y));
			base = block.rgb * mix(0.8, 1.05, hash(vec2(floor(at.y / 10.7), floor(at.x / 64.0)))) * mix(0.45, 1.0, smoothstep(0.3, 1.3, min(mod(at.y, 10.7), 10.7 - mod(at.y, 10.7))));
			base = mix(block.rgb * 1.15, base, smoothstep(8.5, 9.5, frame)) * mix(0.35, 1.0, smoothstep(0.5, 2.0, frame)) * mix(0.6, 1.0, smoothstep(0.0, 1.5, abs(frame - 9.5)));
		}
		vec3 color = base * mix(0.93, 1.05, noise(at * 0.5)) * mix(0.9, 1.06, noise(at * 0.03)) * mix(0.62, 1.0, smoothstep(6.0, 15.0, inside));
		vec3 line = block.a < 0.9 ? mix(block.rgb, edge, 0.6) : edge;
		color = mix(color, line, rim);
		vec3 bent = normalize(vec3(out_dir.x * rim * 0.9, 1.0, out_dir.y * rim * 0.9));
		NORMAL = normalize((VIEW_MATRIX * vec4(bent, 0.0)).xyz);
		ALBEDO = color;
		EMISSION = color * (0.05 + rim * lamps(at + out_dir * 14.0) * 0.5);
		ROUGHNESS = 0.8;
	} else {
		float along = abs(facing.x) > 0.5 ? at.y : at.x;
		vec3 color = side;
		if (block.a < 0.6) {
			// Contenedor: chapa ondulada con marco.
			float end = min(mod(along, 64.0), 64.0 - mod(along, 64.0));
			color = block.rgb * mix(0.62, 1.05, smoothstep(0.2, 0.55, abs(fract(along / 10.667) - 0.5) * 2.0));
			color *= mix(0.6, 1.0, smoothstep(2.0, 3.0, up));
		} else if (block.a < 0.9) {
			// Cajas de madera, una por casilla.
			float end = min(mod(along, 64.0), 64.0 - mod(along, 64.0)), frame = min(end, min(up, height - up));
			float plank = mod(up, 11.0);
			color = block.rgb * mix(0.82, 1.05, hash(vec2(floor(up / 11.0), floor(along / 64.0) + facing.x * 7.0))) * mix(0.5, 1.0, smoothstep(0.3, 1.2, min(plank, 11.0 - plank)));
			color = mix(block.rgb * 1.15, color, smoothstep(7.0, 8.0, frame)) * mix(0.35, 1.0, smoothstep(0.4, 1.8, end)) * mix(0.6, 1.0, smoothstep(0.0, 1.5, abs(frame - 8.0)));
		} else if (pattern == 0) {
			float row = floor(up / 12.5);
			vec2 brick = vec2(mod(along + mod(row, 2.0) * 16.0, 32.0), mod(up, 12.5));
			float joint = min(min(brick.x, 32.0 - brick.x), min(brick.y, 12.5 - brick.y));
			color *= mix(0.62, 1.0, smoothstep(0.3, 1.6, joint)) * mix(0.84, 1.14, hash(vec2(floor((along + mod(row, 2.0) * 16.0) / 32.0), row)));
		} else {
			float panel = mod(along, 64.0);
			color *= mix(0.6, 1.0, smoothstep(0.5, 2.0, min(panel, 64.0 - panel)));
			color = mix(color, stripe, smoothstep(9.0, 9.8, up) * (1.0 - smoothstep(14.0, 14.8, up)) * 0.85);
		}
		color = mix(color, edge, smoothstep(height - 4.0, height - 2.5, up) * 0.8);
		color *= mix(0.5, 1.0, smoothstep(0.0, 22.0, up)) * mix(0.9, 1.08, noise(vec2(along, up) * 0.2));
		vec2 front = at + facing.xz * 9.0;
		float lit = 1.0 - unseen(front) * 0.5;
		ALBEDO = color * lit;
		EMISSION = color * (lamps(front) * 1.15 * lit + 0.04);
		ROUGHNESS = 0.9;
	}
	SPECULAR = 0.2;
}
