// Blocs du monument et de la rampe : chaque instance choisit sa case (66 × 66, un pixel de marge) dans blocs.png.
// La lumière vient de la gauche : la face droite des pierres est à l'ombre, comme tout bloc dominé par le gradin voisin.
shader_type canvas_item;
render_mode unshaded;

uniform vec2 atlas = vec2(1056.0, 198.0);
const vec3 SHADE = vec3(0.74, 0.68, 0.70);

uniform float opacite = 1.0;

varying vec2 local;
varying flat float dominated;
varying flat float stone;

void vertex() {
	vec2 cell = vec2(mod(INSTANCE_CUSTOM.x, 16.0), floor(INSTANCE_CUSTOM.x / 16.0));
	local = UV * 64.0;
	// y : 0 = plein soleil, 1 = dominé par le gradin voisin, 2 = tranche d'une coupe, éclairée de face.
	dominated = step(0.5, INSTANCE_CUSTOM.y) * step(INSTANCE_CUSTOM.y, 1.5);
	stone = max(step(INSTANCE_CUSTOM.x, 11.5), step(191.5, INSTANCE_CUSTOM.x) * step(INSTANCE_CUSTOM.x, 239.5)) * step(INSTANCE_CUSTOM.y, 1.5);
	UV = (cell * 66.0 + 1.0 + UV * 64.0) / atlas;
}

void fragment() {
	float right_face = stone * step(32.0, local.x) * step(48.0 - local.x * 0.5, local.y);
	COLOR.rgb *= mix(vec3(1.0), SHADE, max(dominated, right_face));
	COLOR.a *= opacite;
}
