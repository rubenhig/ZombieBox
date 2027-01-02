shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled;
#include "gaze.gdshaderinc"
// Una nube. Se dibuja en una sola lámina en el suelo, del tamaño de la regla: cada píxel recorre su trozo de
// humo de arriba abajo. Así tiene volumen, pero su borde es exacto y nunca se pinta encima de nadie.

uniform float near = 80.0; // SmokeField.Near: más cerca se ve a través
uniform float clock = 0.0;
uniform bool on_walls = false;
uniform sampler3D puffs : filter_linear, repeat_enable; // bultos redondos, que se repiten (ver Gadgets3D)

varying vec3 place;
varying vec3 look; // del suelo a la cámara
varying flat float r;
varying flat float grown;
varying flat float faded;
varying flat float within; // 1: se mira desde dentro; cambia poco a poco al cruzar el borde
varying flat float seed;
varying flat vec2 center;

const vec3 SUN = vec3(-0.38, 0.79, 0.485); // la luz general de View3D
const int STEPS = 14;

void vertex() {
	place = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz;
	look = CAMERA_POSITION_WORLD - place;
	r = COLOR.r * 256.0;
	grown = COLOR.g;
	faded = COLOR.b;
	within = COLOR.a;
	seed = INSTANCE_CUSTOM.x;
	center = (MODEL_MATRIX * vec4(0.0, 0.0, 0.0, 1.0)).xz * PX;
}

// Cuánto humo hay en un punto, con el suelo en y = 0 y el centro en el origen. Más alto en medio.
float thick(vec3 at, float tall) {
	float dome = 1.0 - dot(at.xz, at.xz) / (r * r);
	float lump = texture(puffs, at / 265.0 + vec3(seed * 7.0 + clock * 0.006, seed * 3.0 - clock * 0.022, seed * 5.0)).r;
	return sqrt(max(dome, 0.0)) * 0.95 - at.y / tall + (lump - 0.5) * 1.6 - faded * 0.35;
}

void fragment() {
	vec2 at = place.xz * PX, p = at - center;
	float far = length(p);
	if (on_walls && to_wall(at) > 0.0 || outside(at)) discard;
	// La sombra que echa en el suelo, por fuera.
	float cast = (1.0 - smoothstep(r * 0.8, r * 1.12, length(p - vec2(0.15, -0.17) * r))) * 0.38 * (1.0 - faded) * grown;
	float wisp = noise(at / 17.0 + vec2(clock * 0.35, seed * 40.0)) * 0.6 + noise(at / 7.0 - vec2(clock * 0.3, seed * 9.0)) * 0.4;
	// Deshilachada por dentro del borde, nunca por fuera.
	float cover = 1.0 - smoothstep(r - 26.0 + wisp * 22.0, r, far);

	float tall = r * 0.62 * (0.5 + 0.5 * grown);
	vec3 v = normalize(look);
	vec2 lean = v.xz / v.y * 0.75; // lo que se desplaza en planta al subir; algo menos, para que quepa
	float seen_through = 1.0, jump = fract(hash(floor(FRAGCOORD.xy)) + 0.5);
	vec3 color = vec3(0.0);
	float side = dot(p, normalize(SUN.xz)) / r; // el lado que da a la luz
	for (int i = 0; i < STEPS; i++) {
		float high = tall * (1.25 - 1.25 * (float(i) + jump) / float(STEPS));
		vec3 spot = vec3(p.x + lean.x * (high - tall * 0.35), high, p.y + lean.y * (high - tall * 0.35));
		float d = thick(spot, tall);
		if (d <= 0.0) continue;
		// Cuánto más humo hay hacia la luz: con eso basta para saber si le da.
		float lit = 0.3 + (d - thick(spot + SUN * r * 0.22, tall)) * 1.0 + side * 0.16 + 0.3 * (high / tall - 0.5);
		vec3 here = mix(vec3(0.37, 0.325, 0.31), vec3(0.95, 0.87, 0.76), smoothstep(-0.12, 1.1, lit));
		float a = 1.0 - exp(-d * 2.6);
		color += here * a * seen_through;
		seen_through *= 1.0 - a;
		if (seen_through < 0.03) break;
	}
	vec3 low = mix(vec3(0.46, 0.41, 0.385), vec3(0.68, 0.61, 0.55), 0.5 + side * 0.5); // lo que queda pegado al suelo
	color += low * seen_through;
	// Hasta dónde llega de verdad.
	float rim = smoothstep(r - 3.2, r - 2.0, far) * (1.0 - smoothstep(r - 0.8, r, far));
	color = mix(color, vec3(0.97, 0.92, 0.84), rim * 0.45);
	cover = max(cover, rim * 0.45);

	// Encima de una pared, la misma luz que le da a la nube por el lado de quien mira: si no, saldría partida en dos.
	vec2 toward = view3d_eyes.xy - center;
	float unlit = on_walls ? min(shade_above(at, false), shade(center + toward / max(length(toward), 1.0) * min(length(toward), r * 0.92))) : shade(at);
	unlit *= 1.0 - within;
	color = color * (0.86 + lamps(at) * 0.22) * mix(vec3(1.0), cold_tone * 0.56, unlit);

	// De cerca se ve a través.
	float gap = distance(at, view3d_eyes.xy) + (wisp - 0.5) * 14.0;
	float seen = (1.0 - smoothstep(near * 0.75, near, gap)) * view3d_eyes.z;
	float body = cover * mix(mix(0.985, 0.8, faded), 0.05 + 0.16 * wisp, seen);
	float shadow = cast * (1.0 - cover) * (1.0 - seen) * (1.0 - unlit * 0.6);
	ALPHA = body + shadow;
	ALBEDO = mix(vec3(0.02, 0.018, 0.016), color, body / max(body + shadow, 0.001));
}
