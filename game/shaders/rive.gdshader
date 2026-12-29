// Le désert de Nubie et le Nil devant la falaise. Le fleuve coule le long de la façade ; y grandit de la falaise vers l'eau.
shader_type canvas_item;
render_mode unshaded;

uniform sampler2D sable : filter_linear_mipmap, repeat_enable;
uniform sampler2D bruit : filter_linear_mipmap, repeat_enable;
uniform vec2 pied;                  // pied du mur, en cases
uniform vec2 nil = vec2(50.0, 118.0); // rives, en mètres depuis le mur
uniform bool est = false;            // le fleuve coule à l'est, le long de x, et non devant une façade
uniform bool champs = false;         // des champs au-delà de l'autre rive, même si l'eau coule devant la façade
uniform float aval = -1.0;            // sens du courant le long de la rive, toujours vers le nord : -1 si x va vers le sud, 1 si x va vers le nord
uniform float temps = 0.0;
uniform float monte = 0.0;          // crue : 0 basses eaux, 1 plein d'Akhet

varying vec2 p;

void vertex() { p = VERTEX; }

void fragment() {
	vec2 g = vec2(p.y / 32.0 + p.x / 64.0, p.y / 32.0 - p.x / 64.0) * 0.5 - pied;
	if (est) g = g.yx;
	float n = texture(bruit, g / 90.0).r, f = texture(bruit, g / 17.0 + 0.3).r;
	vec3 c = texture(sable, p / vec2(512.0, 256.0)).rgb * (0.90 + 0.2 * n);
	// De très loin, le grain du sable se perd : il ne reste que de grandes nappes.
	float recul = smoothstep(5.0, 22.0, fwidth(p.x));
	c = mix(c, vec3(0.87, 0.715, 0.475) * (0.90 + 0.12 * texture(bruit, g / 900.0).r + 0.07 * texture(bruit, g / 310.0 + 0.4).r), recul);
	float rive = nil.x - 5.0 * monte + (n - 0.5) * 11.0 + (f - 0.5) * 2.0, autre = nil.y + 4.0 * monte + (n - 0.5) * 15.0;
	float terre = smoothstep(rive - 9.0, rive - 3.5, g.y) + (1.0 - smoothstep(autre + 4.0, autre + 12.0, g.y)) * step(rive, g.y);
	vec3 culture = vec3(0.42, 0.40, 0.20) * (0.75 + 0.5 * f);
	if (est || champs) {
		// L'autre rive est la grande vallée cultivée : des parcelles de tailles et de verts différents, entre des digues et des canaux.
		vec2 q = g + vec2(9.0, 6.0) * (texture(bruit, g / 420.0).r - 0.5) * 2.0;
		float bande = floor(q.y / 46.0), dans = fract(q.y / 46.0) * 46.0;
		float large_p = 24.0 + 34.0 * fract(sin(bande * 12.9898) * 437.585), rang = floor(q.x / large_p), bord_x = fract(q.x / large_p) * large_p;
		float sort = fract(sin(dot(vec2(rang, bande), vec2(12.9898, 78.233))) * 43.7585);
		vec3 champ = sort < 0.38 ? vec3(0.36, 0.42, 0.16) : sort < 0.62 ? vec3(0.47, 0.47, 0.20) : sort < 0.85 ? vec3(0.62, 0.54, 0.27) : vec3(0.40, 0.29, 0.17);
		champ *= 0.88 + 0.24 * f + 0.05 * sin(q.x * 2.6) * (1.0 - recul);
		float flou = max(fwidth(q.x), fwidth(q.y));
		float digue = max(1.0 - smoothstep(0.9, 1.5 + flou, min(bord_x, large_p - bord_x)), 1.0 - smoothstep(0.9, 1.5 + flou, 46.0 - dans));
		champ = mix(champ, vec3(0.60, 0.48, 0.29), digue * 0.8);
		champ = mix(champ, vec3(0.16, 0.30, 0.33), (1.0 - smoothstep(1.4, 2.4 + flou, dans)) * step(0.5, fract(bande * 0.5 + 0.25)));
		culture = mix(culture, champ, smoothstep(autre + 18.0, autre + 30.0, g.y));
	}
	c = mix(c, culture, clamp(terre, 0.0, 1.0) * (est || champs ? 0.86 : 0.72));
	float eau = smoothstep(rive - 0.6, rive + 0.5, g.y) * (1.0 - smoothstep(autre - 0.5, autre + 0.6, g.y));
	float large = clamp(min(g.y - rive, autre - g.y) / 16.0, 0.0, 1.0);
	float vague = texture(bruit, vec2(g.x - aval * temps * 0.55, g.y * 3.2) / 23.0).r * 0.6 + texture(bruit, vec2(g.x + aval * temps * 0.3, g.y * 2.6) / 9.0).r * 0.4;
	vec3 onde = mix(vec3(0.27, 0.43, 0.42), vec3(0.09, 0.27, 0.36), large) + (vague - 0.5) * 0.10 + smoothstep(0.63, 0.72, vague) * vec3(0.16, 0.20, 0.18);
	onde = mix(onde, vec3(0.44, 0.30, 0.18), monte * 0.35);
	c = mix(c, onde, eau);
	COLOR = vec4(c, 1.0);
}
