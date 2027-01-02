shader_type canvas_item;
// La mesa de la sala de control: madera oscura con un flexo arriba a la izquierda y algo de grano.

float hash(vec2 p) {
	p = fract(p * vec2(123.34, 456.21));
	p += dot(p, p + 45.32);
	return fract(p.x * p.y);
}

void fragment() {
	vec2 at = UV * vec2(1920.0, 1080.0);
	float lamp = 1.0 - smoothstep(0.0, 1.0, length((at - vec2(650.0, 320.0)) / vec2(1250.0, 850.0)));
	vec3 color = mix(vec3(0.27, 0.208, 0.153), vec3(0.18, 0.131, 0.095), UV.y);
	color = mix(color, vec3(0.42, 0.318, 0.224), lamp * 0.7);
	COLOR = vec4(color * (1.0 + (hash(floor(FRAGCOORD.xy / 2.0)) - 0.5) * 0.07), 1.0);
}
