// La montagne autour de la façade : une seule image, l'altitude dans la transparence. Son pied se fond dans le sable.
shader_type canvas_item;
render_mode unshaded;

uniform sampler2D brut : filter_linear_mipmap, repeat_disable;
uniform sampler2D roche : filter_linear_mipmap, repeat_enable;
uniform vec4 cadre;
uniform float coupe = 99.0;
uniform float bords = 0.0;          // largeur du fondu sur les bords de l'image, en pixels du monde ; 0 : aucun

varying vec2 p;

void vertex() { p = VERTEX; }

// Le grès en plein soleil : jamais jaune vif, même là où l'image est à son maximum.
vec3 gres(vec3 c) { return vec3(c.r, min(c.g, c.r * 0.83), min(c.b, c.r * 0.66)) * 0.95; }

void fragment() {
	vec2 uv = (p - cadre.xy) / cadre.zw;
	vec4 t = texture(brut, uv);
	float a = texelFetch(brut, ivec2(uv * vec2(textureSize(brut, 0))), 0).a * 255.0;
	if (a < 0.5) discard;
	float z = (a - 1.0) / 6.0;
	// De près, le grain de la pierre remplace celui que l'image n'a pas.
	vec3 c = t.rgb * (0.80 + 0.40 * texture(roche, vec2(p.x, p.y * 0.8) / vec2(420.0, 300.0)).r);
	c = gres(c);
	float fond = smoothstep(0.1, 1.6, t.a * 42.5 - 0.17);
	if (z > coupe) {
		c = mix(vec3(0.30, 0.225, 0.18) * (0.6 + 0.7 * texture(roche, p / vec2(512.0, 256.0)).r), vec3(0.62, 0.47, 0.32), 1.0 - smoothstep(0.0, 0.5, z - coupe));
	}
	if (bords > 0.0) {
		// Bords du terrain, qui est un losange à l'écran : le sable prend le relais.
		vec2 sol = vec2(p.x / 64.0 + (p.y + z * 78.4) / 32.0, (p.y + z * 78.4) / 32.0 - p.x / 64.0) * 0.5;
		vec2 loin = min(sol - vec2(-150.0, -140.0), vec2(130.0, 60.0) - sol);
		fond *= smoothstep(0.0, bords / 64.0, min(loin.x, loin.y));
	}
	COLOR = vec4(c, fond);
}
