shader_type canvas_item;
// Cegado: casi negro todo menos lo que se tiene al lado. Va por encima del 3D entero, así que tapa también luces,
// sombras y estallidos. Para cada píxel busca qué sitio del suelo hay debajo. Nunca se pone blanco.

uniform float strength = 0.0;
uniform float near = 170.0;
uniform vec2 eyes;
uniform vec3 camera; // en píxeles del juego, con la altura en y
uniform mat3 facing;
uniform vec2 open; // tangente de medio ángulo de la cámara, a lo ancho y a lo alto
const float HEAD = 95.0; // de los pies a la cabeza: que a uno mismo no se la corte

vec2 under(vec3 way, float height) { return (camera + way * ((height - camera.y) / way.y)).xz; }

void fragment() {
	vec2 screen = vec2(UV.x * 2.0 - 1.0, 1.0 - UV.y * 2.0) * open;
	vec3 way = facing * vec3(screen, -1.0);
	vec2 low = under(way, 0.0), up = under(way, HEAD) - low;
	float far = distance(eyes, low + up * clamp(dot(eyes - low, up) / dot(up, up), 0.0, 1.0));
	COLOR = vec4(0.015, 0.015, 0.03, 0.97 * strength * smoothstep(near * 0.8, near, far));
}
