shader_type spatial;
render_mode unshaded, blend_mix, cull_disabled, depth_draw_never, shadows_disabled;
// Lo que el juego 2D pinta en el suelo y por encima de la niebla (la caja, las zonas, los objetivos), tal cual.
uniform sampler2D picture : source_color, filter_linear, repeat_disable;

void fragment() {
	vec4 c = texture(picture, UV);
	ALBEDO = c.rgb / max(c.a, 0.001);
	ALPHA = c.a;
}
