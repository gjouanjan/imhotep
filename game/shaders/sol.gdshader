// Sol du chantier : tuiles de la bible graphique, lisières irrégulières entre terrains, piste, Nil animé et ombres portées.
// Un seul rectangle couvre l'écran ; la carte des terrains est lue case par case.
shader_type canvas_item;
render_mode unshaded;

uniform sampler2DArray sols : filter_linear_mipmap, repeat_enable;
uniform sampler2D pistes : filter_linear_mipmap, repeat_disable;
uniform sampler2D carte : filter_nearest, repeat_disable;   // r = terrain, g = variante, b = raccords de piste
uniform sampler2D ombres : filter_linear, repeat_disable;   // ombre du monument, une valeur par bloc
uniform sampler2D bruit : filter_linear, repeat_enable;
uniform vec2 taille = vec2(128.0);                           // carte, en cases
uniform vec2 nil = vec2(1000.0, 1010.0);                     // rives du fleuve (x, en cases)
uniform vec3 bassin = vec3(1e6, 0.0, 0.0);              // port creusé dans la rive ouest : bord ouest, nord et sud ; il s'ouvre sur le fleuve
uniform float zoom = 1.0;
uniform float temps = 0.0;
uniform bool souterrain = false;
uniform vec4 dalle = vec4(0.0);          // vue en coupe : cases gardées (x0, y0, x1, y1)
uniform float coupe = 0.0;               // 0 = tout le désert, 1 = la dalle seule
uniform float opacite = 1.0;
uniform vec2 saison = vec2(0.0);          // champs : part d'inondation (Akhet), part de moisson (Chémou) ; verts sinon
uniform vec3 carriere = vec3(1.0);        // couleur de la roche du plateau, à l'ouest du chantier : rouge à Dahchour
uniform float finesse = 1.0;             // > 1 à l'échelle réelle : de près, le sol montre un grain à la mesure des hommes

const int SILT = 5;
const int EAU = 8;
const int QUAI = 10;
const int ROCHE = 11;
const int GALERIE = 12;

varying vec2 monde;

void vertex() { monde = VERTEX; }

vec2 grille(vec2 p) { return vec2(p.y / 32.0 + p.x / 64.0, p.y / 32.0 - p.x / 64.0) * 0.5; }

ivec3 lire(vec2 g) {
	ivec2 c = ivec2(clamp(floor(g), vec2(0.0), taille - 1.0));
	return ivec3(texelFetch(carte, c, 0).rgb * 255.0 + 0.5);
}

vec3 tuile(vec2 uv, int genre, int variante, float lod) {
	float couche = float(genre * 4 + variante);
	vec3 loin = textureLod(sols, vec3(uv, couche), lod).rgb;
	float pres = finesse > 1.0 ? smoothstep(1.2, 3.0, zoom) : 0.0;
	return pres > 0.0 ? mix(loin, textureLod(sols, vec3(uv * finesse, couche), 0.0).rgb, pres * 0.85) : loin;
}

void fragment() {
	float lod = max(0.0, -log2(zoom));
	// De près, on se cale sur les pixels des tuiles : le dessin reste net et la lisière est elle aussi en pixels.
	vec2 p = zoom >= 0.999 ? (floor(monde * finesse) + 0.5) / finesse : monde;
	vec2 g = grille(p);
	vec2 tremble = vec2(texture(bruit, p / 420.0).r, texture(bruit, p / 420.0 + 0.37).r) - 0.5;
	vec2 grain = vec2(texture(bruit, p / 61.0).r, texture(bruit, p / 61.0 + 0.61).r) - 0.5;
	ivec3 ici = lire(g);
	ivec3 t = lire(g + tremble * 1.3 + grain * 0.45);
	if (souterrain || ici.r == QUAI || t.r == QUAI || ici.r == EAU || t.r == EAU) t = ici;

	vec2 c = floor(g);
	vec2 coin = vec2((c.x - c.y) * 64.0 - 64.0, (c.x + c.y) * 32.0);
	vec2 uv = (p - coin) / vec2(128.0, 64.0);
	vec3 col;

	if (souterrain) {
		float large = texture(bruit, p / 900.0).r;
		vec3 roche = tuile(uv, 3, t.g, lod) * vec3(0.36, 0.28, 0.24) * (0.8 + 0.4 * large);
		if (t.r == GALERIE) {
			col = tuile(uv, 3, t.g, lod) * vec3(0.92, 0.76, 0.58);
			// L'ombre tombe au pied des parois du fond.
			vec2 f = fract(g);
			if (lire(g - vec2(1.0, 0.0)).r == ROCHE) col *= mix(0.55, 1.0, smoothstep(0.0, 0.5, f.x));
			if (lire(g - vec2(0.0, 1.0)).r == ROCHE) col *= mix(0.7, 1.0, smoothstep(0.0, 0.35, f.y));
		} else {
			col = roche;
			// Paroi du fond : la roche au-dessus d'une galerie montre sa tranche.
			float pied = -1.0;
			for (int i = 1; i <= 14; i++) if (pied < 0.0 && lire(grille(p + vec2(0.0, float(i) * 4.0))).r == GALERIE) pied = float(i) * 4.0;
			if (pied > 0.0) {
				// Le pied exact, au pixel près, entre les deux derniers pas.
				for (float e = 2.0; e >= 1.0; e *= 0.5) if (lire(grille(p + vec2(0.0, pied - e))).r == GALERIE) pied -= e;
				float strate = texture(bruit, vec2(p.x / 260.0, (p.y + pied) / 40.0 - pied / 46.0)).r;
				bool gauche = lire(grille(p + vec2(6.0, pied + 6.0))).r == GALERIE && lire(grille(p + vec2(-10.0, pied))).r != GALERIE;
				col = mix(vec3(0.56, 0.41, 0.28), vec3(0.78, 0.61, 0.42), strate) * (gauche ? 0.78 : 1.0) * (0.72 + 0.28 * (1.0 - pied / 56.0));
			}
		}
	} else if (t.r == EAU) {
		float rive = max(min(g.x - nil.x, nil.y - g.x), min(min(g.x - bassin.x, nil.y - g.x), min(g.y - bassin.y, bassin.z - g.y))) + tremble.x * 1.1 + grain.x * 0.35;
		vec2 fil = p / vec2(128.0, 64.0) + vec2(-0.5, 0.5) * temps * 0.22;
		vec2 fil2 = p / vec2(128.0, 64.0) + vec2(-0.5, 0.5) * temps * 0.16 + 0.33;
		int im = int(temps * 3.0) % 4;
		vec3 fond = mix(tuile(fil, 8, im, lod), tuile(fil2, 8, (im + 2) % 4, lod), 0.35);
		vec3 bord = tuile(fil, 9, im, lod) * vec3(0.72, 0.9, 0.86);
		col = mix(bord, fond, smoothstep(0.5, 2.1, rive));
		col *= 0.93 + 0.16 * texture(bruit, p / 1100.0 + temps * 0.01).r;
		// Écume qui lèche la berge.
		float vague = rive - 0.16 - 0.09 * sin(temps * 1.3 + g.y * 2.4 + tremble.y * 9.0);
		col = mix(col, vec3(0.86, 0.95, 0.9), (1.0 - smoothstep(0.0, 0.07, abs(vague))) * 0.75);
		// Éclats de soleil.
		float eclat = textureLod(bruit, p / 700.0 + vec2(temps * 0.012, -temps * 0.008), 0.0).r * textureLod(bruit, p / 1130.0 - temps * 0.009, 0.0).r;
		col += smoothstep(0.36, 0.5, eclat) * smoothstep(0.38, 0.62, col.g) * vec3(0.34, 0.33, 0.24);
		// Tranche de la berge (limon) ou du quai (pierre de taille), un peu au-dessus de l'eau.
		int haut = lire(grille(p - vec2(0.0, 22.0))).r;
		if (haut == QUAI) {
			float rang = floor((p.y + p.x * 0.5) / 11.0);
			float joint = step(0.86, fract((p.y + p.x * 0.5) / 11.0)) + step(0.94, fract(p.x / 26.0 + mod(rang, 2.0) * 0.5));
			col = mix(vec3(0.62, 0.52, 0.4), vec3(0.4, 0.31, 0.23), min(joint, 1.0));
		} else if (lire(grille(p - vec2(0.0, 9.0))).r != EAU) {
			col = vec3(0.27, 0.19, 0.15);
		}
	} else {
		col = tuile(uv, t.r, t.g, lod);
		// Grandes nappes claires et sombres : le désert n'est pas un papier peint.
		float large = texture(bruit, p / 2300.0).r;
		float moyen = texture(bruit, p / 760.0 + 0.2).r;
		if (t.r <= 1) col *= mix(vec3(0.93, 0.89, 0.86), vec3(1.05, 1.04, 1.0), large * 0.65 + moyen * 0.35);
		else col *= 0.92 + 0.14 * moyen;
		if (t.r == 3 && g.x < 24.0) col *= carriere;
		if (t.r == 6) {
			col *= vec3(1.12, 1.24, 1.08);
			float clarte = dot(col, vec3(0.35, 0.5, 0.15));
			col = mix(col, clarte * vec3(1.95, 1.5, 0.72) + vec3(0.1, 0.06, 0.0), saison.y * 0.85);
			vec2 nappe = p / vec2(128.0, 64.0) + vec2(-0.5, 0.5) * temps * 0.04;
			float onde = dot(tuile(nappe, 9, int(temps * 1.5) % 4, lod), vec3(0.3, 0.45, 0.25));
			vec3 crue = onde * vec3(0.98, 1.0, 0.88) * (0.85 + 0.3 * moyen); // eau chargée de limon, sans le turquoise du fleuve
			col = mix(col, crue, saison.x * 0.8);
		}
		// Terre humide au bord de l'eau.
		float berge = min(abs(g.x - nil.x), abs(g.x - nil.y));
		if (t.r == SILT) col *= mix(0.8, 1.0, smoothstep(0.0, 0.8, berge));
		if (ici.b > 0) {
			int m = ici.b - 1;
			vec4 r = textureLod(pistes, (vec2(float(m % 4), float(m / 4)) + clamp(uv, 0.004, 0.996)) / 4.0, lod);
			col = mix(col, r.rgb, r.a);
		}
	}

	if (!souterrain) {
		float o = texture(ombres, g / taille).r;
		o = smoothstep(0.25, 0.75, o + grain.x * 0.12);
		col *= mix(vec3(1.0), vec3(0.64, 0.56, 0.6), o);
	}
	float dedans = float(all(greaterThanEqual(g, dalle.xy)) && all(lessThan(g, dalle.zw)));
	COLOR = vec4(col, mix(1.0, dedans, coupe) * opacite);
}
