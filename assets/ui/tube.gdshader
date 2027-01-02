shader_type canvas_item;
// Lo que se ve dentro de un monitor: la imagen tirando a ámbar, con las esquinas redondas.
uniform float radius = 22.0;
uniform float amber = 0.16; // 1: de un solo color, como los de antes
uniform float gain = 1.12;
uniform float dusk = 0.0; // cuánto se oscurece arriba y abajo, donde se escribe
varying vec2 at;

void vertex() { at = VERTEX; }

void fragment() {
	vec2 size = at / max(UV, vec2(1e-4));
	vec2 q = abs(at - size * 0.5) - size * 0.5 + radius;
	float edge = length(max(q, 0.0)) - radius;
	vec3 color = texture(TEXTURE, UV).rgb;
	float grey = dot(color, vec3(0.35, 0.5, 0.15));
	color = mix(color, grey * vec3(1.25, 0.86, 0.45) * 1.25, amber) * gain;
	color *= 1.0 - dusk * (1.0 - smoothstep(0.02, 0.2, UV.y) * (1.0 - smoothstep(0.66, 0.92, UV.y)));
	COLOR = vec4(color, 1.0 - smoothstep(-1.0, 0.5, edge));
}
