// La lampe du visiteur : le centre de l'écran est éclairé, le reste s'enfonce dans le noir. Par-dessus la scène, sous l'interface.
shader_type canvas_item;
render_mode unshaded;

uniform vec2 ecran = vec2(1600.0, 900.0);
uniform float force = 0.0;   // 0 : rien ; 1 : tout est noir hors du halo
uniform float rayon = 0.5;   // en hauteurs d'écran
uniform float temps = 0.0;

void fragment() {
	vec2 p = (UV - vec2(0.5, 0.47)) * vec2(ecran.x / ecran.y, 1.0);
	float r = rayon * (1.0 + 0.018 * sin(temps * 9.0) + 0.015 * sin(temps * 5.3 + 1.0));
	float d = length(p) / r;
	float nuit = smoothstep(0.55, 1.7, d);
	COLOR = vec4(0.02, 0.01, 0.0, force * nuit);
}
