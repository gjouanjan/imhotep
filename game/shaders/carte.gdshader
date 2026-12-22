shader_type canvas_item;
// Carte de campagne : l'esquisse à l'encre se colore, en tramage 4 × 4, là où la campagne a « éveillé » l'Égypte.
uniform sampler2D couleur : source_color, filter_linear_mipmap;
uniform sampler2D papyrus : source_color, filter_linear_mipmap;
uniform sampler2D eau : filter_nearest;       // rouge = mer et lac, vert = Nil
uniform sampler2D eveil : filter_linear;      // 0 = papyrus, 1 = couleur

float hasard(vec2 p) { return fract(sin(dot(p, vec2(12.9898, 78.233))) * 43758.5453); }

float nuage(vec2 p) {
	vec2 i = floor(p), f = fract(p);
	f = f * f * (3.0 - 2.0 * f);
	return mix(mix(hasard(i), hasard(i + vec2(1, 0)), f.x), mix(hasard(i + vec2(0, 1)), hasard(i + vec2(1, 1)), f.x), f.y);
}

float bayer2(vec2 p) { p = mod(p, 2.0); return p.x < 0.5 ? (p.y < 0.5 ? 0.0 : 3.0) : (p.y < 0.5 ? 2.0 : 1.0); }
float bayer4(vec2 p) { return (bayer2(p) * 4.0 + bayer2(floor(p / 2.0)) + 0.5) / 16.0; }

void fragment() {
	vec2 taille = vec2(textureSize(couleur, 0));
	vec2 p = UV * taille;
	vec2 w = max(fwidth(p), vec2(1e-5));
	vec2 couture = floor(p + 0.5);
	vec2 q = mix(couture + clamp((p - couture) / w, -0.5, 0.5), p, step(1.0, w)) / taille;
	float lod = max(0.0, log2(w.x));
	vec2 pix = floor(p);
	vec2 centre = (pix + 0.5) / taille;

	vec3 vif = textureLod(couleur, q, lod).rgb;
	vec3 encre = textureLod(papyrus, q, lod).rgb;
	vec2 m = texture(eau, centre).rg;

	// Eau vivante, à 6 images par seconde comme une animation de sprites.
	float t = floor(TIME * 6.0) / 6.0;
	float houle = sin((pix.y + 2.5 * sin(pix.x / 9.0 + t * 0.4)) * 0.698 - t * 1.6);
	float crete = step(0.93, houle) * step(0.55, nuage(vec2(pix.x / 7.0 + t * 0.5, pix.y / 3.0)));
	vif += m.r * crete * vec3(0.10, 0.17, 0.16);
	float reflet = step(0.80, nuage(vec2(pix.x / 2.5, pix.y / 2.5 + t * 1.8)));
	vif += m.g * reflet * vec3(0.16, 0.20, 0.17);

	// Ombres de nuages très légères qui dérivent vers le sud-est.
	vec2 n = pix / 170.0 - vec2(TIME * 0.022, TIME * 0.012);
	float ombre = nuage(n) * 0.65 + nuage(n * 2.3) * 0.35;
	float trame = bayer4(pix);
	vif *= 1.0 - 0.10 * mix(step(0.60 + 0.14 * trame, ombre), smoothstep(0.58, 0.74, ombre), step(1.0, w.x));

	float e = texture(eveil, UV).r;
	float k = mix(step(trame * 0.92 + 0.04, e), e, step(1.0, w.x));
	COLOR = vec4(mix(encre, vif, k), 1.0);
}
