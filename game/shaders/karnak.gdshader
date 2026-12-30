// Une colonne de Karnak : du tambour brut à la couleur. Les trois images portent l'altitude de chaque pixel dans leur transparence
// (0 = rien, sinon 1 + 6 par mètre) ; on choisit l'état d'après la ligne atteinte par les tailleurs et par les peintres.
shader_type canvas_item;
render_mode unshaded;

uniform sampler2D brut : filter_linear_mipmap, repeat_disable;
uniform sampler2D taille : filter_linear_mipmap, repeat_disable;
uniform sampler2D peint : filter_linear_mipmap, repeat_disable;
uniform vec4 cadre_brut;             // coin haut gauche et taille, en pixels du monde
uniform vec4 cadre;
uniform float terre = 0.0;           // en dessous, le fût est enterré
uniform float sommet = 0.0;          // au-dessus, rien n'est encore posé, ou la vue est coupée
uniform float ligne_taille = 99.0;
uniform float ligne_peinture = 99.0;
uniform float ternie = 0.0;          // la poussière du chantier s'est posée sur la peinture fraîche

uniform float vieux = 0.0;            // aujourd'hui : le grès patiné

varying vec2 p;

void vertex() { p = VERTEX; }

float altitude(sampler2D image, vec2 uv) {
	if (uv.x <= 0.0 || uv.x >= 1.0 || uv.y <= 0.0 || uv.y >= 1.0) return -9.0;
	ivec2 t = textureSize(image, 0);
	float a = floor(texelFetch(image, clamp(ivec2(uv * vec2(t)), ivec2(0), t - 1), 0).a * 255.0 + 0.5);
	return a < 0.5 ? -9.0 : (a - 1.0) / 6.0;
}

void fragment() {
	vec2 u = (p - cadre.xy) / cadre.zw, ub = (p - cadre_brut.xy) / cadre_brut.zw;
	float h = altitude(peint, u), hb = altitude(brut, ub);
	vec3 cp = texture(peint, u).rgb, ct = texture(taille, u).rgb, cb = texture(brut, ub).rgb;
	vec3 c;
	float z;
	if (h >= ligne_peinture - 0.05) { z = h; c = mix(cp, vec3(dot(cp, vec3(0.35, 0.45, 0.2))) * vec3(1.02, 0.90, 0.72), ternie * (0.42 + 0.2 * sin(p.x * 0.05 + p.y * 0.021))); }
	else if (h >= ligne_taille - 0.05) { z = h; c = ct; }
	else { z = hb; c = cb; }
	if (z < terre - 0.08 || z > sommet || z < -1.0) discard;
	c *= mix(0.72, 1.0, smoothstep(0.0, 1.1, z - terre)); // la terre renvoie moins de jour au pied du fût
	c = mix(c, mix(vec3(dot(c, vec3(0.34, 0.46, 0.20))) * vec3(1.13, 0.95, 0.72), c, 0.3) * (0.95 + 0.07 * sin(p.x * 0.013 + p.y * 0.031)), vieux);
	COLOR = vec4(c, 1.0);
}
