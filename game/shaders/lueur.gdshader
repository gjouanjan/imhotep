// Lueur du soleil couchant, ajoutée depuis l'ouest (en haut à gauche de l'image).
shader_type canvas_item;
render_mode unshaded, blend_add;

uniform float force = 0.0;

void fragment() {
	vec2 d = (SCREEN_UV - vec2(-0.04, 0.02)) * vec2(1.0, 0.72);
	float r = length(d);
	float rayon = 0.88 + 0.12 * sin(atan(d.y, d.x) * 23.0) * sin(atan(d.y, d.x) * 9.0 + 1.3);
	float k = exp(-r * 3.1) * mix(1.0, rayon, smoothstep(0.05, 0.4, r));
	COLOR = vec4(vec3(1.0, 0.52, 0.18) * k * force, 1.0);
}
