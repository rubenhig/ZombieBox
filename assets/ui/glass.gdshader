shader_type canvas_item;
// El cristal de un monitor, encima de todo: líneas, bordes oscuros y un reflejo.
uniform float radius = 22.0;
uniform float lines = 0.13;
varying vec2 at;

void vertex() { at = VERTEX; }

void fragment() {
	vec2 size = at / max(UV, vec2(1e-4));
	vec2 q = abs(at - size * 0.5) - size * 0.5 + radius;
	float inside = 1.0 - smoothstep(-1.0, 0.5, length(max(q, 0.0)) - radius);
	// Las líneas van a píxeles de la pantalla de verdad: a otra escala harían aguas.
	float period = max(3.0, floor(4.0 / max(fwidth(at.y), 1e-3) + 0.5));
	float line = step(period * 0.5, mod(FRAGCOORD.y, period)) * lines;
	float rim = smoothstep(0.55, 1.15, length((UV - vec2(0.5, 0.46)) * vec2(1.25, 1.35))) * 0.42;
	float shine = (1.0 - smoothstep(0.0, 0.34, UV.x * 0.35 + UV.y)) * 0.07;
	float dark = 1.0 - (1.0 - line) * (1.0 - rim);
	COLOR = vec4(vec3(shine / max(shine + dark, 1e-4)), max(dark, shine) * inside);
}
