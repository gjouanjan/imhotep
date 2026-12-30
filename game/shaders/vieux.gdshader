// La pierre après trois mille ans : les couleurs parties, sauf par endroits, et le grès patiné. Sert aux dessins qui n'existent que peints.
shader_type canvas_item;
render_mode unshaded;

uniform float pali = 0.88;           // part de la couleur disparue

varying vec2 p;

void vertex() { p = VERTEX; }

float hasard(vec2 v) { return fract(sin(dot(floor(v), vec2(12.9898, 78.233))) * 43758.5453); }
float flou(vec2 v) {
	vec2 f = smoothstep(0.0, 1.0, fract(v));
	return mix(mix(hasard(v), hasard(v + vec2(1.0, 0.0)), f.x), mix(hasard(v + vec2(0.0, 1.0)), hasard(v + 1.0), f.x), f.y);
}

void fragment() {
	vec3 c = COLOR.rgb;
	float n = flou(p / 190.0) * 0.65 + flou(p / 47.0) * 0.35, l = dot(c, vec3(0.34, 0.46, 0.20));
	vec3 gres = mix(vec3(l), vec3(0.66), 0.12) * mix(vec3(1.14, 0.97, 0.74), vec3(1.02, 0.86, 0.65), n);
	COLOR = vec4(mix(c, gres, clamp(pali + (n - 0.55) * 0.35, 0.0, 1.0)), COLOR.a);
}
