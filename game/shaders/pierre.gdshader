// Face de calcaire à dresser, vue de face sous une lumière rasante venue du haut et de la gauche.
// La hauteur (mm) vient de la simulation du mini-jeu ; le grain et les veines sont calculés ici.
shader_type canvas_item;
render_mode unshaded;

uniform sampler2D relief : filter_linear, repeat_disable;   // R : hauteur en mm, G : ocre
uniform vec2 taille = vec2(144.0, 96.0);
uniform float tolerance = 1.0;
uniform vec2 lampe = vec2(-0.75, -0.55);

float hash(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }
float noise(vec2 p) {
	vec2 i = floor(p), f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(hash(i), hash(i + vec2(1.0, 0.0)), f.x), mix(hash(i + vec2(0.0, 1.0)), hash(i + vec2(1.0, 1.0)), f.x), f.y);
}
float fbm(vec2 p) { return noise(p) * 0.5 + noise(p * 2.1 + 7.3) * 0.28 + noise(p * 4.3 + 1.7) * 0.15 + noise(p * 8.9) * 0.07; }

// Lecture adoucie : sans elle, les facettes de la grille se verraient sous la lumière rasante.
vec2 lire(vec2 uv) {
	vec2 p = uv * taille - 0.5, i = floor(p), f = p - i;
	f = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);
	return texture(relief, (i + f + 0.5) / taille).rg;
}

void fragment() {
	vec2 px = 1.0 / taille;
	vec2 c = lire(UV);
	float h = c.x;
	float e = 0.6;
	float hx = lire(UV + vec2(px.x * e, 0.0)).x - lire(UV - vec2(px.x * e, 0.0)).x;
	float hy = lire(UV + vec2(0.0, px.y * e)).x - lire(UV - vec2(0.0, px.y * e)).x;
	// Une face brute accroche la lumière, une face polie la laisse glisser.
	float brut = clamp(abs(h) / 3.0, 0.12, 1.0);
	vec2 g = UV * taille;
	float grain = fbm(g * 1.3) - 0.5;
	float gx = fbm((g + vec2(0.35, 0.0)) * 1.3) - 0.5 - grain, gy = fbm((g + vec2(0.0, 0.35)) * 1.3) - 0.5 - grain;
	vec3 n = normalize(vec3(-(hx * 0.55 + gx * 1.6 * brut), -(hy * 0.55 + gy * 1.6 * brut), 1.0));
	vec3 l = normalize(vec3(lampe, 0.62));
	float d = max(dot(n, l), 0.0);

	vec3 pierre = mix(vec3(0.84, 0.76, 0.61), vec3(0.95, 0.90, 0.79), fbm(g * vec2(0.05, 0.16)));
	pierre *= 0.95 + 0.12 * grain;
	pierre = mix(pierre, vec3(0.70, 0.57, 0.40), smoothstep(0.62, 0.8, fbm(g * vec2(0.035, 0.11) + 11.0)) * 0.35);
	vec3 col = pierre * mix(vec3(0.38, 0.33, 0.36), vec3(1.30, 1.22, 1.06), d);
	// Creux : l'ombre y reste, un peu bleue.
	col *= mix(vec3(1.0), vec3(0.55, 0.55, 0.68), smoothstep(tolerance, tolerance + 5.0, -h) * 0.8);
	// Fini : un voile clair là où le plan est atteint.
	float fini = 1.0 - smoothstep(tolerance * 0.7, tolerance * 1.2, abs(h));
	col += vec3(0.07, 0.065, 0.05) * fini;
	// Ocre laissé par la règle, en traînées.
	float trace = c.y * smoothstep(0.15, 0.6, 0.45 + 0.75 * noise(g * vec2(0.35, 3.0)));
	col = mix(col, vec3(0.70, 0.20, 0.12) * (0.55 + 0.75 * d), clamp(trace, 0.0, 0.85));
	// Bords arrondis d'une ombre légère, éclats plus sombres.
	vec2 b = min(UV, 1.0 - UV) * taille;
	col *= 0.80 + 0.20 * smoothstep(0.0, 1.6, min(b.x, b.y));
	COLOR = vec4(col, 1.0);
	if (h < -1.5 && min(b.x, b.y) < -h * 0.75 - 1.0 + noise(g * 0.8) * 2.2) COLOR.rgb *= 0.35;
}
