// Le soir qui tombe sur le chantier : le soleil se couche à l'ouest, en haut à gauche de l'image. Mode multiplié ; sa lueur est à part.
shader_type canvas_item;
render_mode unshaded, blend_mul;

uniform float soir = 0.0;   // 0 = plein jour, 0.5 = soleil au ras de l'horizon, 1 = crépuscule

void fragment() {
	float est = smoothstep(0.0, 1.0, SCREEN_UV.x * 0.72 + SCREEN_UV.y * 0.28);
	vec3 dore = mix(vec3(1.0, 0.88, 0.62), vec3(0.88, 0.64, 0.52), est);
	vec3 bleu = mix(vec3(0.74, 0.46, 0.42), vec3(0.33, 0.30, 0.50), est);
	vec3 c = soir < 0.5 ? mix(vec3(1.0), dore, soir * 2.0) : mix(dore, bleu, soir * 2.0 - 1.0);
	COLOR = vec4(c, 1.0);
}
