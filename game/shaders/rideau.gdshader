// Avant/après : la vue « aujourd'hui » couvre l'écran à droite du rideau, ou dans la loupe.
shader_type canvas_item;
render_mode unshaded;

uniform float part = 0.5;       // place du rideau, de 0 (tout aujourd'hui) à 1 (tout autrefois)
uniform vec3 loupe = vec3(0.0); // centre et rayon, en pixels ; rayon nul : le rideau
uniform vec2 ecran = vec2(1600.0, 900.0);

void fragment() {
	vec2 p = UV * ecran;
	vec3 c = texture(TEXTURE, UV).rgb;
	float dedans;
	if (loupe.z > 0.0) {
		float d = distance(p, loupe.xy);
		dedans = 1.0 - smoothstep(loupe.z - 1.0, loupe.z + 1.0, d);
	} else {
		dedans = smoothstep(part * ecran.x - 0.5, part * ecran.x + 0.5, p.x);
	}
	COLOR = vec4(c, dedans);
}
