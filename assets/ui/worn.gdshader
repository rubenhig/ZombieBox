shader_type canvas_item;
// Tinta de sello: no ha agarrado en todas partes.
varying vec2 at;

float hash(vec2 p) {
	p = fract(p * vec2(123.34, 456.21));
	p += dot(p, p + 45.32);
	return fract(p.x * p.y);
}

float noise(vec2 p) {
	vec2 i = floor(p), f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash(i), hash(i + vec2(1, 0)), f.x), mix(hash(i + vec2(0, 1)), hash(i + vec2(1, 1)), f.x), f.y);
}

void vertex() { at = VERTEX; }

void fragment() {
	float ink = noise(at * 0.06) * 0.45 + noise(at * 0.4) * 0.55;
	COLOR.a *= mix(0.3, 0.92, smoothstep(0.26, 0.42, ink));
}
