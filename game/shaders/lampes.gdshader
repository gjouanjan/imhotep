// Pénombre des salles souterraines : chaque lampe à huile rend ses couleurs à ce qui l'entoure.
// Se pose par-dessus les salles en mode multiplié ; le point d'éclairage suit aussi la souris.
shader_type canvas_item;
render_mode unshaded, blend_mul;

const int MAX = 48;
uniform vec3 lampes[MAX];          // position et rayon
uniform int nombre = 0;
uniform vec3 souris = vec3(0.0);   // lampe tenue par le visiteur
uniform float temps = 0.0;
uniform float penombre = 1.0;      // 0 = pleine lumière

varying vec2 p;

void vertex() { p = VERTEX; }

float halo(vec3 l, float phase) {
	vec2 d = (p - l.xy) * vec2(1.0, 1.75);
	float r = l.z * (1.0 + 0.035 * sin(temps * 9.0 + phase) + 0.03 * sin(temps * 5.3 + phase * 2.7));
	float k = clamp(1.0 - dot(d, d) / (r * r), 0.0, 1.0);
	return k * k;
}

void fragment() {
	vec3 nuit = vec3(0.27, 0.25, 0.36);
	float chaud = 0.0;
	for (int i = 0; i < nombre; i++) chaud += halo(lampes[i], float(i) * 1.9);
	chaud = 1.0 - exp(-1.5 * chaud);
	float main_ = halo(souris, 40.0);
	vec3 c = nuit + chaud * (vec3(1.0, 0.89, 0.70) - nuit);
	c = max(c, mix(nuit, vec3(1.0, 0.94, 0.82), main_ * 0.9));
	COLOR = vec4(mix(vec3(1.0), c, penombre), 1.0);
}
