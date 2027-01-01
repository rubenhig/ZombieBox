shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled;
#include "common.gdshaderinc"
// Un círculo marcado en el suelo: de quién es y cuánto lleva. También se distingue sin color:
// propio, aro entero; rival, aro partido y rayas; de nadie, puntos.

uniform vec4 tone : source_color = vec4(1.0);
uniform vec4 gain : source_color = vec4(1.0); // quien avanza
uniform float share = 0.0;
uniform float radius = 120.0;
uniform float extent = 136.0; // media lámina, en píxeles
uniform int kind = 0; // 0 propio, 1 rival, 2 de nadie
uniform float track = 0.0; // ancho del carril por el que avanza; 0, no tiene
uniform float inside = 0.1;
varying vec3 place;

void vertex() { place = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }

float line(float d, float half_width, float soft) { return 1.0 - smoothstep(half_width - soft, half_width + soft, abs(d)); }

void fragment() {
	vec2 p = (UV * 2.0 - 1.0) * extent;
	float far = length(p), soft = max(fwidth(p.x), 0.5), turn = fract(atan(p.x, -p.y) / TAU + 1.0);
	float pieces = floor(radius * 0.2 + 0.5), step_at = abs(fract(turn * pieces) - 0.5), edge = soft * pieces / (TAU * radius);
	float width = kind == 2 ? 2.0 : 3.6;
	float ring = line(far - radius, width, soft), rim = line(far - radius, width + 2.2, soft);
	if (kind == 1) { float cut = 1.0 - smoothstep(0.32 - edge, 0.32 + edge, step_at); ring *= cut; rim *= cut; }
	if (kind == 2) { float cut = 1.0 - smoothstep(0.2 - edge, 0.2 + edge, step_at); ring *= cut; rim *= cut; }

	float within = 1.0 - smoothstep(radius - soft, radius + soft, far);
	float a = within * inside * (0.5 + 1.3 * pow(far / radius, 3.0));
	if (kind == 1) a += within * inside * 0.9 * line(mod(p.x + p.y, 30.0) - 15.0, 3.5, soft);
	vec3 color = tone.rgb;

	if (track > 0.0) {
		float lane = line(far - radius + track * 0.5 + 6.0, track * 0.5, soft);
		float notch = smoothstep(0.03, 0.05, 0.5 - abs(fract(turn * 20.0) - 0.5));
		float done = step(turn, share) * lane * mix(0.55, 1.0, notch);
		float empty = share > 0.0 ? lane * 0.42 : 0.0;
		color = mix(color, vec3(0.03, 0.03, 0.05), empty / max(a + empty, 0.001));
		a = a + empty * (1.0 - a);
		color = mix(color, gain.rgb, done);
		a = mix(a, 0.95, done);
	}
	color = mix(color, vec3(0.04, 0.035, 0.05), rim * 0.7);
	a = max(a, rim * 0.55);
	color = mix(color, tone.rgb, ring);
	a = max(a, ring * 0.95);
	ALBEDO = color * mix(1.0, 0.72, unseen(place.xz * PX));
	ALPHA = a * tone.a;
}
