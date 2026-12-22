// Vue en coupe : ne garde que ce qui se tient sur la dalle du monument, puis l'efface quand on plonge.
shader_type canvas_item;

uniform vec4 dalle = vec4(0.0);
uniform float coupe = 0.0;
uniform float opacite = 1.0;

varying flat float reste;

void vertex() {
	// Le point d'appui au sol d'un sprite est l'origine de son nœud.
	vec2 p = (MODEL_MATRIX * vec4(0.0, 0.0, 0.0, 1.0)).xy;
	vec2 g = vec2(p.y / 32.0 + p.x / 64.0, p.y / 32.0 - p.x / 64.0) * 0.5;
	float dedans = float(all(greaterThanEqual(g, dalle.xy)) && all(lessThan(g, dalle.zw)));
	reste = mix(1.0, dedans, coupe) * opacite;
}

void fragment() { COLOR.a *= reste; }
