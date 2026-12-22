shader_type canvas_item;
// Pixel art net à tous les zooms : bords lissés sur un seul pixel d'écran en agrandissement, mipmaps en réduction.
uniform sampler2D atlas : source_color, filter_linear_mipmap;

varying vec4 teinte;

void vertex() { teinte = COLOR; }

void fragment() {
	vec2 taille = vec2(textureSize(atlas, 0));
	vec2 p = UV * taille;
	vec2 w = max(fwidth(p), vec2(1e-5));
	vec2 couture = floor(p + 0.5);
	vec2 q = mix(couture + clamp((p - couture) / w, -0.5, 0.5), p, step(1.0, w));
	COLOR = teinte * textureLod(atlas, q / taille, max(0.0, log2(w.x)));
}
