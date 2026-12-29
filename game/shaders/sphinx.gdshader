// Une statue taillée dans une butte, dégagée de tous côtés. Même principe que falaise.gdshader : chaque image donne une couleur et une
// altitude (1 + 5 par mètre dans la transparence, + 128 sur la tête), et chaque colonne sait jusqu'où elle est abattue, sculptée, peinte.
// Ce qui change : la terrasse des terrassiers s'arrête au flanc de la butte, au nord comme au sud, et le joueur a choisi l'aspect.
shader_type canvas_item;
render_mode unshaded;

uniform sampler2D brut : filter_linear_mipmap, repeat_disable;
uniform sampler2D degrossi : filter_linear_mipmap, repeat_disable;
uniform sampler2D sculpte : filter_linear_mipmap, repeat_disable;
uniform sampler2D peint : filter_linear_mipmap, repeat_disable;
uniform sampler2D habille : filter_linear_mipmap, repeat_disable;
uniform sampler2D sculpte_barbe : filter_linear_mipmap, repeat_disable;
uniform sampler2D peint_barbe : filter_linear_mipmap, repeat_disable;
uniform sampler2D sculpte_brise : filter_linear_mipmap, repeat_disable;
uniform sampler2D peint_brise : filter_linear_mipmap, repeat_disable;
uniform sampler2D roche : filter_linear_mipmap, repeat_enable;
uniform vec4 cadre;          // coin et taille des images de la fosse, en pixels du monde
uniform vec4 cadre_statue;
uniform vec4 cadre_barbe;
uniform vec4 cadre_brise;
uniform bool barbe = false;
uniform bool brise = false;
uniform bool pare = false;   // habillé de calcaire fin
uniform bool nu = false;     // seule la tête est peinte
uniform bool comble = false; // la faille bourrée de maçonnerie
const int MAX = 40;
uniform vec3 lignes[MAX];
uniform int colonnes = 37;

varying vec2 p;

void vertex() { p = VERTEX; }

float lit(sampler2D image, vec2 uv, out bool tete) {
	ivec2 t = textureSize(image, 0);
	float a = floor(texelFetch(image, clamp(ivec2(uv * vec2(t)), ivec2(0), t - 1), 0).a * 255.0 + 0.5);
	tete = a >= 128.0;
	if (tete) a -= 128.0;
	return a < 0.5 ? -9.0 : (a - 1.0) / 5.0;
}

float altitude(sampler2D image, vec2 uv) { bool t; return lit(image, uv, t); }

float le_long(float z) { return (p.x / 64.0 + (p.y + z * 78.4) / 32.0) * 0.5; }

vec3 ligne(float x) {
	float b = clamp((x + float(colonnes)) * 0.5 - 0.5, 0.0, float(colonnes - 1));
	int i = int(b);
	return mix(lignes[i], lignes[min(i + 1, colonnes - 1)], fract(b));
}

float plan(int metier) {
	float z = 10.0;
	for (int k = 0; k < 9; k++) z = mix(z, ligne(le_long(z))[metier], 0.7);
	return z;
}

// La simulation compte des rangs d'un mètre ; à l'écran, ils s'étirent au-dessus du dos (SphinxView.Rise). Ici, le chemin inverse.
float rang(float z) { return z <= 11.0 ? z : 11.0 + (z - 11.0) / 1.45; }

// Les mêmes nombres que TombSimulation.Statue.cs et outils/sphinx/statue.py.
float crete(float x) {
	const float X[13] = {-60.0, -50.0, -38.0, -20.0, 0.0, 6.0, 13.0, 20.0, 25.0, 32.0, 38.0, 46.0, 54.0};
	const float Z[13] = {9.0, 10.5, 13.4, 15.2, 15.6, 19.0, 21.0, 20.6, 14.0, 8.8, 6.8, 2.2, 0.0};
	for (int k = 0; k < 12; k++) if (x < X[k + 1]) return mix(Z[k], Z[k + 1], clamp((x - X[k]) / (X[k + 1] - X[k]), 0.0, 1.0));
	return 0.0;
}

float butte(float x, float z) {
	float c = crete(x);
	z = rang(z);
	return c <= z ? 0.0 : 10.5 * pow(log(c / max(z, 0.05)), 1.0 / 3.0);
}

float bloc(float x, float de, float a, float large, float z, float haut) { return x > de && x < a && z < haut ? large : 0.0; }

float masse(float x, float z) {
	z = rang(z);
	float d = max(bloc(x, -36.3, -12.7, 10.6, z, 5.4), bloc(x, -35.6, -12.4, 8.2, z, 11.4));
	d = max(d, max(bloc(x, -22.0, 6.0, 9.7, z, 2.9), bloc(x, -32.0, 20.0, 6.9, z, 12.8)));
	d = max(d, max(bloc(x, 5.0, 21.0, 8.6, z, 10.9), max(bloc(x, 5.8, 20.2, 7.0, z, 17.2), bloc(x, 6.6, 19.4, 5.4, z, 20.4))));
	return max(d, bloc(x, 17.0, 37.0, 9.4, z, 5.5));
}

vec3 terrasse(float z, float bord) {
	float x = le_long(z), y = x - p.x / 64.0;
	float g = texture(roche, vec2(x - y, (x + y) * 0.5) * 0.22).r, large = texture(roche, vec2(x - y, (x + y) * 0.5) * 0.05).r;
	vec3 c = vec3(0.90, 0.76, 0.54) * (0.56 + 0.34 * g + 0.24 * large);
	return c * mix(1.1, 1.0, smoothstep(0.0, 0.5, bord)); // l'arête de la terrasse accroche la lumière
}

// Les tracés rouges des sculpteurs sur le bloc dégrossi : l'axe, les largeurs et des repères tous les six mètres, tirés au cordeau.
float trace(float z) {
	float x = le_long(z), y = x - p.x / 64.0;
	if (z < 0.4 || abs(y) > 10.8 || x > 37.2 || x < -36.5) return 0.0;
	// Sur les faces d'aplomb, l'altitude arrondie ferait trembler le trait : on part du plan de la face.
	float bord = masse(x, z + 0.05);
	if (abs(y - bord) < 0.45) x = (y = bord) + p.x / 64.0;
	else {
		float face = z < 5.5 ? 37.0 : z < 10.9 ? 21.0 : rang(z) < 17.2 ? 20.2 : 19.4;
		if (abs(x - face) < 0.45) y = (x = face) - p.x / 64.0;
	}
	float usure = texture(roche, vec2(x + y, z) * 0.21).r;
	float dx = abs(mod(x + 3.0, 6.0) - 3.0);
	float dy = min(abs(y), min(abs(abs(y) - 4.2), 9.0));
	float dz = min(abs(z - 2.7), min(abs(z - 8.2), min(abs(z - 15.0), abs(z - 18.0))));
	float d = min(dx, min(dy, dz)) + 0.05 * (usure - 0.5);
	return (1.0 - smoothstep(0.05, 0.10, d)) * smoothstep(0.12, 0.42, usure) * 0.8;
}

// Le bout du bloc dégrossi de la patte nord, à cet écart du point dessiné.
bool bout(vec2 e) {
	vec2 q = p + e;
	float h = altitude(degrossi, (q - cadre.xy) / cadre.zw), x = (q.x / 64.0 + (q.y + h * 78.4) / 32.0) * 0.5;
	return h > 0.3 && h < 5.8 && x > 30.0 && x < 37.6 && abs(x - q.x / 64.0) < 10.9;
}

bool dedans(vec2 u) { return u.x > 0.0 && u.x < 1.0 && u.y > 0.0 && u.y < 1.0; }

void fragment() {
	vec2 uv = (p - cadre.xy) / cadre.zw, us = (p - cadre_statue.xy) / cadre_statue.zw;
	float hd = altitude(degrossi, uv), hb = altitude(brut, uv), hp = -9.0;
	vec3 cb = texture(brut, uv).rgb, cd = texture(degrossi, uv).rgb, ch = texture(habille, us).rgb;
	vec3 cs = texture(sculpte, us).rgb, cp = texture(peint, us).rgb;
	bool tete = false;
	if (dedans(us)) hp = lit(peint, us, tete);
	vec2 ub = (p - cadre_barbe.xy) / cadre_barbe.zw;
	if (barbe && dedans(ub)) { hp = lit(peint_barbe, ub, tete); cs = texture(sculpte_barbe, ub).rgb; cp = texture(peint_barbe, ub).rgb; }
	ub = (p - cadre_brise.xy) / cadre_brise.zw;
	bool plaie = brise && dedans(ub);
	if (plaie) { hp = lit(peint_brise, ub, tete); cs = texture(sculpte_brise, ub).rgb; cp = texture(peint_brise, ub).rgb; }
	float xp = le_long(max(hp, 0.0));
	if (!tete) {
		if (pare && !plaie) cp = ch;
		else if (nu) cp = cs;
		if (comble && !plaie && hp > 0.3) {
			float f = 1.0 - smoothstep(1.7, 2.1, abs(xp + 12.8 + 0.12 * (hp - 7.0)));
			cs = mix(cs, ch * vec3(0.97, 0.93, 0.86), f);
			if (!pare) cp = mix(cp, ch * vec3(0.95, 0.86, 0.72), f);
		}
	}
	// L'ombre de la statue s'arrête avec son image : au bord, le fossé reprend sa propre lumière.
	float bord = smoothstep(0.88, 0.99, us.x) * (xp > 37.6 || xp - p.x / 64.0 < -12.0 ? 1.0 : 0.0);
	// Là où le bout du bloc dégrossi dépasse de la patte nord, on prend le sol d'à côté : sinon il resterait un coin de roche.
	float xd = le_long(hd);
	bool pan = bout(vec2(0.0)) || bout(vec2(-26.0, 0.0)) || bout(vec2(-14.0, 20.0)); // le trait qui le cerne compris
	vec3 sol = pan ? texture(degrossi, uv + vec2(190.0, 60.0) / cadre.zw).rgb : cd;
	cs = mix(cs, sol, bord); cp = mix(cp, sol, bord);
	vec3 c = vec3(0.0);
	float z = -9.0;
	vec3 l = ligne(xp);
	// La couleur avance par taches : le bord de la peinture n'est pas une ligne droite.
	float g = texture(roche, vec2(xp - p.x / 64.0 + xp, hp * 1.4) * 0.09).r - 0.45;
	float lp = tete ? l.z : max(l.y, l.z + clamp(l.z * 0.4, 0.0, 2.6) * g);
	// Là où la butte est encore en place, elle cache tout le reste.
	float xb = le_long(max(hb, 0.0)), reste = ligne(xb).x;
	if (hb >= 0.0 && (hb <= reste + 0.05 && reste > 0.3 || xb < -41.5 - 0.13 * hb)) { z = hb; c = cb; }
	else if (hp >= 0.0 && hp >= lp - 0.02) { c = cp; z = hp; }
	else if (hp >= 0.0 && hp >= l.y - 0.02) { c = cs; z = hp; }
	else {
		float zs = plan(1), xs = le_long(zs), ys = xs - p.x / 64.0;
		if (hd > zs + 0.1 && abs(ys) < masse(xs, zs + 0.05) + 0.2) { z = zs; c = terrasse(z, hd - zs); }
		else if (hd >= 0.0 && hd >= ligne(le_long(hd)).x - 0.02) { z = hd; c = mix(cd, vec3(0.66, 0.17, 0.10), trace(hd)); }
		else {
			float zc = plan(0), xc = le_long(zc), yc = xc - p.x / 64.0;
			if (hb > zc + 0.05 && xc > -41.5 - 0.13 * zc && abs(yc) < butte(xc, zc) + 0.1) { z = zc; c = terrasse(z, hb - zc); }
			else if (hd >= 0.0) { z = hd; c = cd; }
		}
	}
	if (z == hd && pan && !dedans(us) && hd > ligne(xd).y + 0.02) { c = sol; z = 0.0; }
	if (z < -0.5) discard; // au-delà : le plateau, dessiné dessous
	// Le sol du fossé se fond dans le sable de l'esplanade, au sud et à l'est.
	float x = le_long(z), y = x - p.x / 64.0;
	float a = z > 0.5 ? 1.0 : 1.0 - max(smoothstep(12.5, 18.5, y), smoothstep(42.0, 50.0, x));
	a *= smoothstep(-26.6, -23.0, y) * smoothstep(-49.5, -46.5, x) * (1.0 - smoothstep(47.0, 51.0, x)); // les bords rejoignent l'image du plateau
	COLOR = vec4(c, a);
}
