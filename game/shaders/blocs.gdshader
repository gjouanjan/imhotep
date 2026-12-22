// Blocs du monument et de la rampe : chaque instance choisit sa case (66 × 66, un pixel de marge) dans blocs.png.
shader_type canvas_item;
render_mode unshaded;

const vec2 ATLAS = vec2(1056.0, 198.0);

void vertex() {
	vec2 cell = vec2(mod(INSTANCE_CUSTOM.x, 16.0), floor(INSTANCE_CUSTOM.x / 16.0));
	UV = (cell * 66.0 + 1.0 + UV * 64.0) / ATLAS;
}
