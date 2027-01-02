shader_type canvas_item;
// Lo que se ve dentro de un monitor: la imagen tirando a ámbar, con las esquinas redondas.
uniform float radius = 22.0;
uniform float amber = 0.16; // 1: de un solo color, como los de antes
uniform float gain = 1.12;
uniform float dusk = 0.0; // cuánto se oscurece arriba y abajo, donde se escribe
uniform bool whole = false; // una foto recortada: entera, apoyada abajo y con luz detrás
varying vec2 at;

void vertex() { at = VERTEX; }

void fragment() {
	vec2 size = at / max(UV, vec2(1e-4));
	vec2 q = abs(at - size * 0.5) - size * 0.5 + radius;
	float edge = length(max(q, 0.0)) - radius;
	vec2 uv = UV;
	vec3 back = vec3(0.0);
	if (whole) {
		float ratio = (size.x / size.y) * (TEXTURE_PIXEL_SIZE.x / TEXTURE_PIXEL_SIZE.y);
		uv = vec2((UV.x - 0.5) * max(1.0, ratio) + 0.5, 1.0 - (1.0 - UV.y) * max(1.0, 1.0 / ratio));
		back = mix(vec3(0.5, 0.3, 0.13), vec3(0.16, 0.09, 0.03), clamp(length((UV - vec2(0.5, 0.45)) * vec2(1.3, 1.5)), 0.0, 1.0));
	}
	vec4 seen = texture(TEXTURE, uv);
	if (any(lessThan(uv, vec2(0.0))) || any(greaterThan(uv, vec2(1.0)))) seen = vec4(0.0);
	vec3 color = mix(back, seen.rgb, whole ? seen.a : 1.0);
	float grey = dot(color, vec3(0.35, 0.5, 0.15));
	color = mix(color, grey * vec3(1.25, 0.86, 0.45) * 1.25, amber) * gain;
	color *= 1.0 - dusk * (1.0 - smoothstep(0.02, 0.2, UV.y) * (1.0 - smoothstep(0.66, 0.92, UV.y)));
	COLOR = vec4(color, 1.0 - smoothstep(-1.0, 0.5, edge));
}
