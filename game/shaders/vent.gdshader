// Vent de sable : un voile ocre traversé de rafales, posé sur le monde et non sur l'interface.
shader_type canvas_item;
render_mode unshaded;

uniform sampler2D bruit : repeat_enable, filter_linear_mipmap;
uniform float temps = 0.0;
uniform float force = 0.0;    // 0 = air clair, 1 = plein vent
uniform float maille = 1.0;   // taille des volutes : la même à l'écran quel que soit le zoom

varying vec2 p;

void vertex() { p = VERTEX; }

void fragment() {
	vec2 q = p * maille;
	vec2 vent = vec2(q.x * 0.82 + q.y * 0.36, q.y * 0.95 - q.x * 0.3);
	float large = texture(bruit, vent * vec2(0.00042, 0.0009) - vec2(temps * 0.055, 0.0)).r;
	float moyen = texture(bruit, vent * vec2(0.0011, 0.0034) - vec2(temps * 0.16, temps * 0.01)).r;
	float fin = texture(bruit, vent * vec2(0.0022, 0.016) - vec2(temps * 0.42, 0.0)).r;
	float voile = smoothstep(0.25, 0.8, large * 0.55 + moyen * 0.45);
	float rafale = smoothstep(0.52, 0.85, fin) * smoothstep(0.35, 0.7, moyen);
	float a = force * clamp(0.2 + 0.42 * voile + 0.28 * rafale, 0.0, 0.78);
	COLOR = vec4(mix(vec3(0.80, 0.62, 0.38), vec3(0.96, 0.84, 0.62), clamp(voile * 0.6 + rafale, 0.0, 1.0)), a);
}
