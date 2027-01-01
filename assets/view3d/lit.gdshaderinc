// Las luces de verdad (la de la mirada, los disparos) no pasan de lo que se ve; la general, sí.
void light() {
	float reach = LIGHT_IS_DIRECTIONAL ? 1.0 : 1.0 - hidden;
	vec3 come = LIGHT_COLOR * ATTENUATION * reach / PI;
	float turned = clamp(dot(NORMAL, LIGHT), 0.0, 1.0);
	DIFFUSE_LIGHT += come * turned;
	float sharp = mix(120.0, 6.0, ROUGHNESS);
	SPECULAR_LIGHT += come * turned * pow(clamp(dot(NORMAL, normalize(LIGHT + VIEW)), 0.0, 1.0), sharp) * (1.0 - ROUGHNESS) * SHEEN;
}
