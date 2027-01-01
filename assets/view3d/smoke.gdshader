shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled;
#include "gaze.gdshaderinc"
// Una nube. Se dibuja en una sola lámina en el suelo, del tamaño de la regla: cada píxel busca por su rayo el
// bulto que tiene delante. Así tiene volumen, pero su borde es exacto y nunca se pinta encima de nadie.

uniform float near = 80.0; // SmokeField.Near: más cerca se ve a través
uniform float clock = 0.0;
uniform bool on_walls = false;

varying vec3 place;
varying vec3 look; // del suelo a la cámara
varying flat float r;
varying flat float grown;
varying flat float faded;
varying flat float within; // 1: se mira desde dentro
varying flat float seed;
varying flat vec2 center;

const vec3 SUN = vec3(-0.38, 0.79, 0.485); // la luz general de View3D
const int LOBES = 17;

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

void fragment() {
	vec2 at = place.xz * PX, p = at - center;
	float far = length(p);
	if (on_walls && to_wall(at) > 0.0 || outside(at)) discard;
	float puff = noise(at / 15.0 + vec2(clock * 0.5, seed * 40.0)), wide = noise(at / 38.0 - vec2(clock * 0.22, seed * 17.0));
	// La sombra que echa en el suelo, por fuera.
	float cast = (1.0 - smoothstep(r * 0.84, r * 1.1, length(p - vec2(0.15, -0.17) * r))) * 0.42 * (1.0 - faded) * grown;
	float soft = max(fwidth(far), 0.6), cover = 1.0 - smoothstep(r - soft, r, far);

	vec3 v = normalize(look);
	vec2 lean = v.xz / v.y; // lo que se desplaza en planta al subir
	vec2 bent = p + (vec2(puff, noise(at / 15.0 + 31.0 - clock * 0.4)) - 0.5) * 9.0;
	vec3 from = vec3(bent.x, 0.0, bent.y);
	float top = 0.0, total = 1.0, rise = (0.45 + 0.55 * grown) * (1.0 - faded * 0.55);
	vec3 normal = vec3(0.0, 1.0, 0.0);
	float second = 0.0;
	for (int i = 0; i < LOBES; i++) {
		float f = float(i), dice = hash(vec2(f + 1.0, floor(seed * 64.0) + 3.0));
		// Tres coronas: fuera bajas, en medio más altas y una arriba.
		float ring = i < 9 ? 0.0 : i < 15 ? 1.0 : 2.0;
		float count = ring < 0.5 ? 9.0 : ring < 1.5 ? 6.0 : 2.0;
		float turn = (f + dice * 0.5) / count * TAU + seed * 6.3 + clock * (ring < 0.5 ? 0.035 : -0.06);
		float s = r * (ring < 0.5 ? 0.27 + 0.07 * dice : 0.3 + 0.1 * dice) * (1.0 + 0.05 * sin(clock * 0.9 + f * 2.4));
		float away = ring < 0.5 ? r - s * 1.13 : r * (ring < 1.5 ? 0.42 : 0.16);
		float high = r * (ring < 0.5 ? 0.06 : ring < 1.5 ? 0.24 : 0.4) * rise;
		// El sitio se elige ya proyectado: así ningún bulto se sale del círculo.
		vec2 spot = vec2(cos(turn), sin(turn)) * away + lean * high;
		vec3 to = vec3(spot.x, high, spot.y) - from;
		float b = dot(to, v), c = dot(to, to) - s * s, q = b * b - c;
		if (q <= 0.0) continue;
		float hit = b + sqrt(q);
		if (hit <= 0.0) continue;
		vec3 n = (v * hit - to) / s;
		float w = exp(hit / r * 6.5) * smoothstep(0.0, 0.3, q / (s * s)); // se funden: es humo, no piedra
		normal += n * w;
		total += w;
		if (hit > top) { second = top; top = hit; } else second = max(second, hit);
	}
	normal = normalize(normal / total + vec3(puff - 0.5, 0.0, wide - 0.5) * 0.35);
	float crease = 1.0 - smoothstep(0.0, r * 0.1, top - second);
	float lit = dot(normal, SUN) * 0.9 + top / r * 0.3 - crease * 0.03 + (wide - 0.5) * 0.18;
	// Por tramos, como los personajes.
	vec3 color = mix(vec3(0.43, 0.38, 0.34), vec3(0.6, 0.545, 0.485), smoothstep(0.2, 0.62, lit));
	color = mix(color, vec3(0.76, 0.7, 0.62), smoothstep(0.55, 0.9, lit));
	color = mix(color, vec3(0.89, 0.83, 0.74), smoothstep(0.88, 1.15, lit));
	// Al pie, más oscura, y el borde de la regla con un filo claro.
	color *= mix(0.78, 1.0, smoothstep(0.0, r * 0.25, r - far));
	color = mix(color, vec3(0.96, 0.9, 0.8), smoothstep(r - 4.0, r - 2.5, far) * 0.75);

	float unlit = (on_walls ? shade_above(at, false) : shade(at)) * (1.0 - within);
	color = color * (0.86 + lamps(at) * 0.22) * mix(vec3(1.0), cold_tone * 0.5, unlit);

	// De cerca se ve a través.
	float gap = distance(at, view3d_eyes.xy) + (puff - 0.5) * 10.0;
	float seen = (1.0 - smoothstep(near * 0.8, near, gap)) * view3d_eyes.z;
	float body = cover * mix(mix(0.985, 0.86, faded), 0.07 + 0.12 * wide, seen);
	float shadow = cast * (1.0 - cover) * (1.0 - seen) * (1.0 - unlit * 0.6);
	ALPHA = body + shadow;
	ALBEDO = mix(vec3(0.02, 0.018, 0.016), color, body / max(body + shadow, 0.001));
}
