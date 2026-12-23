// Façade d'un temple rupestre. Quatre images de la même falaise, vues du même point : roche en place, dégrossie, sculptée, peinte.
// La couleur est dans RVB, l'altitude dans la transparence (0 = rien, sinon 1 + 6 par mètre). Pour chaque colonne on connaît l'altitude
// au-dessus de laquelle la roche est abattue, sculptée et peinte : chaque point de l'écran choisit son état, et la terrasse des
// terrassiers apparaît là où la roche est tranchée à plat. La vue en coupe tranche tout de la même façon à une altitude donnée.
shader_type canvas_item;
render_mode unshaded;

uniform sampler2D brut : filter_linear_mipmap, repeat_disable;
uniform sampler2D degrossi : filter_linear_mipmap, repeat_disable;
uniform sampler2D sculpte : filter_linear_mipmap, repeat_disable;
uniform sampler2D peint : filter_linear_mipmap, repeat_disable;
uniform sampler2D sculpte_brise : filter_linear_mipmap, repeat_disable;
uniform sampler2D peint_brise : filter_linear_mipmap, repeat_disable;
uniform sampler2D roche : filter_linear_mipmap, repeat_enable;
uniform vec4 cadre;                 // coin et taille des quatre images, en pixels du monde
uniform vec4 cadre_brise;           // la pièce où le deuxième colosse a perdu son buste
uniform bool brise = false;
const int MAX = 32;
uniform vec3 lignes[MAX];           // par colonne de deux mètres : altitude abattue, sculptée, peinte
uniform int colonnes = 19;
uniform vec2 depart = vec2(0.0);    // place du dessin par rapport au pied du mur
uniform bool devant = false;        // seulement les colosses du nord déjà peints : ils cachent ceux qui passent dans l'allée
uniform float coupe = 99.0;         // altitude où la vue en coupe tranche la montagne

varying vec2 p;                     // depuis le pied du mur, dans l'axe

void vertex() { p = VERTEX + depart; }

float altitude(sampler2D image, vec2 uv) {
	ivec2 t = textureSize(image, 0);
	float a = texelFetch(image, clamp(ivec2(uv * vec2(t)), ivec2(0), t - 1), 0).a * 255.0;
	return a < 0.5 ? -9.0 : (a - 1.0) / 6.0;
}

// Le point du rayon situé à l'altitude z a cette abscisse le long du mur.
float le_long(float z) { return (p.x / 64.0 + (p.y + z * 78.4) / 32.0) * 0.5; }

vec3 ligne(float x) {
	float b = clamp((x + float(colonnes)) * 0.5 - 0.5, 0.0, float(colonnes - 1));
	int i = int(b);
	return mix(lignes[i], lignes[min(i + 1, colonnes - 1)], fract(b));
}

float plan(int metier, float z) {
	for (int k = 0; k < 7; k++) z = mix(z, ligne(le_long(z))[metier], 0.8);
	return z;
}

// Le grès en plein soleil : jamais jaune vif, même là où l'image est à son maximum.
vec3 gres(vec3 c) { return vec3(c.r, min(c.g, c.r * 0.83), min(c.b, c.r * 0.66)) * 0.95; }

vec3 terrasse(float z, float bord) {
	float x = le_long(z), y = x - p.x / 64.0;
	vec3 grain = texture(roche, vec2(x - y, (x + y) * 0.5) * 0.22).rgb;
	vec3 c = vec3(0.84, 0.68, 0.49) * (0.62 + 0.50 * grain.r);
	return c * mix(1.08, 1.0, smoothstep(0.0, 0.5, bord)); // l'arête de la terrasse accroche la lumière
}

void fragment() {
	vec2 uv = (p - cadre.xy) / cadre.zw;
	float hp = altitude(sculpte, uv), hd = altitude(degrossi, uv), hb = altitude(brut, uv);
	vec3 cs = texture(sculpte, uv).rgb, cp = texture(peint, uv).rgb;
	vec2 ub = (p - cadre_brise.xy) / cadre_brise.zw;
	if (brise && ub.x > 0.0 && ub.x < 1.0 && ub.y > 0.0 && ub.y < 1.0) {
		float h = altitude(sculpte_brise, ub);
		hp = h; cs = texture(sculpte_brise, ub).rgb; cp = texture(peint_brise, ub).rgb; // hors du colosse, les deux images sont les mêmes
	}
	vec3 c = vec3(0.0);
	float z = -9.0;
	vec3 l = ligne(le_long(max(hp, 0.0)));
	if (devant && (hp < 0.08 || hp > min(coupe, 21.0) || hp < l.z || le_long(hp) < 2.45)) discard;
	if (hp >= 0.0 && hp >= l.z) { c = cp; z = hp; }
	else if (hp >= 0.0 && hp >= l.y) { c = cs; z = hp; }
	else {
		float zs = plan(1, 16.0);
		if (hd >= zs) { z = zs; c = terrasse(z, hd - zs); }
		else if (hd >= 0.0 && hd >= ligne(le_long(hd)).x) { z = hd; c = gres(texture(degrossi, uv).rgb); }
		else {
			float zc = plan(0, 16.0);
			if (hb >= zc) { z = zc; c = terrasse(z, hb - zc); }
			else if (hb >= 0.0) { z = hb; c = gres(texture(brut, uv).rgb); }
		}
	}
	if (z < 0.08) discard; // le sol lui-même est celui de la rive
	float a = 1.0;
	if (hp < z) a = smoothstep(0.08, 0.7, z); // une terrasse qui touche le sol s'y fond
	if (z < 0.05 && hb < 0.8) a = smoothstep(0.0, 0.8, hb);
	if (z > coupe) {
		c = mix(vec3(0.30, 0.225, 0.18) * (0.6 + 0.7 * texture(roche, p / vec2(512.0, 256.0)).r), vec3(0.78, 0.58, 0.38), 1.0 - smoothstep(0.0, 0.16, z - coupe));
	}
	else { float x = le_long(z); a *= 1.0 - smoothstep(20.0, 20.55, x < 0.0 ? -x : x - 2.0); }
	COLOR = vec4(c, a);
}
