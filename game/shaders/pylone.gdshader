// Un pylône, Louxor ou l'un des deux du Ramesséum : des tranches qui montent, puis que l'on sculpte et que l'on peint du haut vers le bas.
// Les trois images portent l'altitude de chaque pixel dans leur transparence (0 = rien, sinon 1 + 10 par mètre).
shader_type canvas_item;
render_mode unshaded;

uniform sampler2D brut : filter_linear_mipmap, repeat_disable;
uniform sampler2D taille : filter_linear_mipmap, repeat_disable;
uniform sampler2D peint : filter_linear_mipmap, repeat_disable;
uniform vec4 cadre_brut;             // coin haut gauche et taille, en pixels du monde
uniform vec4 cadre;
uniform float demi = 33.0;           // demi-longueur du pylône, largeur d'une tranche, nombre de tranches
uniform float pas = 3.75;
uniform int tranches = 16;
uniform float sommet[16];
uniform float ligne_taille[16];
uniform float ligne_peinture[16];
uniform float porte = 99.0;          // jusqu'où le passage est encore muré
uniform float coupe = 99.0;          // la vue de la cour coupe le pylône

uniform float vieux = 0.0;            // aujourd'hui : le grès patiné

varying vec2 p;

void vertex() { p = VERTEX; }

float altitude(sampler2D image, vec2 uv) {
	if (uv.x <= 0.0 || uv.x >= 1.0 || uv.y <= 0.0 || uv.y >= 1.0) return -9.0;
	ivec2 t = textureSize(image, 0);
	float a = floor(texelFetch(image, clamp(ivec2(uv * vec2(t)), ivec2(0), t - 1), 0).a * 255.0 + 0.5);
	return a < 0.5 ? -9.0 : (a - 1.0) / 10.0;
}

void fragment() {
	vec2 u = (p - cadre.xy) / cadre.zw, ub = (p - cadre_brut.xy) / cadre_brut.zw;
	float h = altitude(peint, u), hb = altitude(brut, ub), z = max(h, hb);
	if (z < -1.0) discard;
	// Le mur penche de 7,5 cm par mètre ; on retrouve ainsi la tranche à laquelle appartient le pixel.
	float x = p.x / 64.0 - 0.075 * max(z, 0.0);
	int m = tranches / 2;
	int b = x < 0.0 ? clamp(int(floor((x + demi) / pas)), 0, m - 1) : clamp(m + int(floor((x - 3.0) / pas)), m, tranches - 1);
	bool passage = abs(x) < 3.0 + 0.075 * max(hb, 0.0) && hb > -1.0;
	if (passage && vieux > 0.5 && tranches < 8) discard; // le second pylône du Ramesséum a perdu sa porte
	vec3 c;
	if (passage && hb < porte) { z = hb; c = texture(brut, ub).rgb; }
	else if (h > -1.0 && h >= ligne_peinture[b] - 0.05) { z = h; c = texture(peint, u).rgb; }
	else if (h > -1.0 && (h >= ligne_taille[b] - 0.05 || passage)) { z = h; c = texture(taille, u).rgb; }
	else if (hb > -1.0 && !passage && hb < ligne_taille[b]) { z = hb; c = texture(brut, ub).rgb; }
	else discard;
	if (z > min(sommet[b], coupe) + 0.03) discard;
	c = mix(c, mix(vec3(dot(c, vec3(0.34, 0.46, 0.20))) * vec3(1.13, 0.95, 0.72), c, 0.3) * (0.95 + 0.07 * sin(p.x * 0.013 + p.y * 0.031)), vieux);
	COLOR = vec4(c, 1.0);
}
