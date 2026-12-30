// Une pyramide de nos jours : assises nues en escalier, pierre par pierre, arêtes rongées, et ce qui reste du parement.
// Chaque face est un seul polygone ; UV donne la place sur la face, en mètres depuis son milieu (x) et depuis le sol (y).
shader_type canvas_item;
render_mode unshaded;

uniform vec4 forme = vec4(115.0, 146.6, 0.0, 0.0); // demi-base, hauteur, hauteur du coude, demi-largeur au coude
uniform float sommet = 138.5;                      // hauteur qui reste
uniform float ronge = 1.6;                         // profondeur des arêtes rongées, en mètres
uniform float assise = 0.95;                       // hauteur moyenne d'une assise
uniform vec4 garde[3];                             // parement encore en place : de, à, bord irrégulier, largeur perdue aux arêtes
uniform float trous[3];                            // part des pierres arrachées
uniform vec3 pierre : source_color = vec3(0.80, 0.665, 0.455);
uniform vec3 calcaire : source_color = vec3(0.925, 0.875, 0.745);
uniform vec3 rose : source_color = vec3(0.70, 0.475, 0.42);
uniform float granit = 0.0;                        // le parement est en granit jusqu'à cette hauteur
uniform float graine = 0.0;

varying flat float cote;                           // 0 : sud, au soleil ; 1 : est, à l'ombre ; 2 : la plate-forme du sommet

void vertex() { cote = floor(COLOR.r * 2.0 + 0.5); }

float hash(vec2 p) { p = fract(p * vec2(0.1031, 0.1030) + graine * 0.137); p += dot(p, p.yx + 33.33); return fract((p.x + p.y) * p.x * 7.13 + p.y); }
float doux(vec2 p) {
	vec2 i = floor(p), f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash(i), hash(i + vec2(1.0, 0.0)), f.x), mix(hash(i + vec2(0.0, 1.0)), hash(i + vec2(1.0, 1.0)), f.x), f.y);
}
float demi(float z) { return forme.z > 0.0 && z < forme.z ? mix(forme.x, forme.w, z / forme.z) : forme.z > 0.0 ? forme.w * (forme.y - z) / (forme.y - forme.z) : forme.x * (1.0 - z / forme.y); }

// Le parement tient-il encore ici ? Décidé par pierre, pour que le bord soit en marches d'escalier.
float pare(vec2 p) {
	float rang = floor(p.y / 1.3);
	vec2 q = vec2(floor(p.x / 2.2 + mod(rang, 2.0) * 0.5) * 2.2, rang * 1.3);
	float bord = demi(q.y) - abs(q.x), vague = doux(vec2(q.x / 17.0 + cote * 40.0, 1.0)) * 0.75 + hash(q) * 0.25;
	for (int k = 0; k < 3; k++) {
		vec4 g = garde[k];
		if (g.y <= g.x || q.y < g.x - 0.01 + (g.x > 0.5 ? vague * g.z : 0.0) || q.y > g.y - vague * g.z * (g.y < sommet - 1.0 ? 1.0 : 0.0)) continue;
		float coin = g.w * (0.35 + 1.3 * doux(vec2(q.y / 7.0, 3.0 + cote * 9.0 + sign(q.x) * 5.0)));
		if (bord < coin) continue;
		if (trous[k] > 0.0 && doux(q / vec2(7.0, 4.0) + 60.0) * 0.6 + hash(q + 5.0) * 0.4 < trous[k] * 0.86 + 0.07) continue;
		return 1.0;
	}
	return 0.0;
}

void fragment() {
	vec2 p = UV;
	float fin = fwidth(p.y);                       // mètres par pixel : ce que l'on peut encore distinguer
	vec3 col;
	if (cote > 1.5) {
		vec2 id = floor(p / vec2(1.9, 1.3));
		col = pierre * (1.12 + (hash(id) - 0.5) * 0.2);
	} else {
		float z = p.y, bord = demi(z) - abs(p.x);
		bool crete = (cote < 0.5) == (p.x > 0.0);  // l'arête tournée vers nous ; les autres se découpent sur le désert
		float lisse = pare(p);
		// Assises de hauteur inégale : le numéro et la place dans l'assise.
		float onde = z / assise + 0.45 * sin(z * 0.31 + graine) + 0.2 * sin(z * 1.7);
		float rang = floor(onde), f = fract(onde);
		float lointain = smoothstep(0.35, 0.95, fin / assise);
		float grande = floor(z / 4.0);
		float morsure = lisse > 0.5 ? 0.0 : 1.2 + ronge * (0.55 * hash(vec2(rang, 3.0 + cote)) + 0.75 * hash(vec2(grande, 8.0)));
		if (z > sommet - 1.6 * hash(vec2(floor(p.x / 2.4), 77.0))) COLOR.a = 0.0;
		if (bord < morsure && !crete) COLOR.a = 0.0;
		if (lisse > 0.5) {
			bool rouge = z < granit;
			float r = floor(z / 1.05);
			vec2 id = vec2(floor(p.x / 2.6 + mod(r, 2.0) * 0.43 + hash(vec2(r, 1.0))), r);
			float trait = max(1.0 - smoothstep(0.0, 0.07 + fin, abs(fract(z / 1.05) - 0.5) * -1.05 + 0.525), 0.0) * (1.0 - smoothstep(0.15, 0.5, fin));
			col = (rouge ? rose : calcaire) * (0.97 + (hash(id) - 0.5) * 0.10 + (doux(p / 9.0) - 0.5) * 0.16);
			col *= 1.0 - 0.16 * trait;
			col = mix(col, pierre * 1.08, smoothstep(0.62, 0.85, doux(p / vec2(5.0, 11.0) + 20.0)) * (rouge ? 0.12 : 0.22)); // patine
			if (cote > 0.5) col *= vec3(0.755, 0.68, 0.625);
		} else {
			float marche = step(f, 0.24);          // le dessus de l'assise d'en dessous, en pleine lumière
			float colonne = p.x / 1.55 + hash(vec2(rang, 2.0)) * 5.0;
			vec2 id = vec2(floor(colonne), rang);
			float teinte = hash(id) - 0.5, tare = hash(id + 41.0);
			float joint = (1.0 - smoothstep(0.02, 0.09 + fin * 0.5, min(fract(colonne), 1.0 - fract(colonne)) * 1.55)) * (1.0 - marche);
			vec3 paroi = pierre * (0.93 + teinte * 0.26) * (1.0 - 0.32 * joint) * mix(0.80, 1.04, smoothstep(0.24, 0.6, f));
			paroi *= tare > 0.965 ? 0.70 : 1.0;     // une pierre manque
			vec3 dessus = pierre * (1.17 + teinte * 0.12);
			if (cote > 0.5) { paroi *= vec3(0.70, 0.625, 0.58); dessus *= vec3(0.88, 0.83, 0.79); }
			vec3 pres = mix(paroi, dessus, marche), loin = mix(paroi, dessus, 0.24);
			col = mix(pres, mix(loin, (cote > 0.5 ? vec3(0.72, 0.65, 0.60) : vec3(0.98)) * pierre, 0.5), lointain);
			// De loin, les grandes assises, les ravines et les éboulis restent lisibles.
			float bandes = hash(vec2(floor(z / 2.9 + 0.3 * sin(z * 0.2)), 5.0)) - 0.5, plaques = doux(p / vec2(13.0, 5.0)) - 0.5, ravine = doux(vec2(p.x / 5.0, z / 34.0) + 9.0);
			col *= 1.0 + bandes * 0.13 + plaques * 0.24 - 0.16 * smoothstep(0.62, 0.95, ravine);
			float moyen = hash(floor(vec2(p.x / 3.1 + mod(floor(z / 2.3), 2.0) * 0.5, z / 2.3)) + 13.0);
			col *= 1.0 + (moyen - 0.5) * 0.17 - (moyen > 0.965 ? 0.12 : 0.0);
			// L'ombre du parement qui surplombe encore.
			for (int k = 1; k <= 3; k++) if (pare(p + vec2(0.0, float(k) * 0.8)) > 0.5) { col *= 0.70 + 0.07 * float(k); break; }
			// L'arête : une facette rongée, entre lumière et ombre.
			if (crete && bord < morsure) col = mix(pierre * vec3(0.86, 0.81, 0.77), col, 0.35) * (0.9 + 0.2 * hash(vec2(rang, floor(p.x * 1.4))));
		}
		col *= 1.0 - 0.13 * smoothstep(7.0, 0.0, z);  // la poussière et l'ombre du pied
	}
	COLOR.rgb = col;
}
