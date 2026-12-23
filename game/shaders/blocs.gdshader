// Blocs du monument et de la rampe : chaque instance choisit sa case (66 × 66, un pixel de marge) dans blocs.png.
// La lumière vient de la gauche : la face droite des pierres est à l'ombre, comme tout bloc dominé par le gradin voisin.
shader_type canvas_item;
render_mode unshaded;

uniform vec2 atlas = vec2(1056.0, 198.0);
const vec3 SHADE = vec3(0.74, 0.68, 0.70);

uniform float opacite = 1.0;

varying vec2 local;
varying flat vec4 tint;
varying flat float dominated;
varying flat float stone;
// Parement en biais, à une ou deux pentes : le bloc est taillé par les plans des faces. x et y : côté du bloc où passe la face (0 aucune, 1 et 2 vers l'est
// ou le sud, 3 et 4 vers l'ouest ou le nord ; 2 et 4 pour le rang juste derrière), z : recul de la face au bas du bloc, w : recul par assise.
varying flat vec4 faces;
varying flat vec2 slope_cell;
const float LAYER = 25.0;
// Pente à grain fin (x : parts d'un bloc, y : recul au sol, z : recul par assise). La donnée d'une instance ne porte pas de si grands
// nombres : elle ne donne alors que les côtés et l'assise. x = 0 : une pente en neuvièmes, écrite dans la donnée.
uniform vec3 pente = vec3(0.0);

void vertex() {
	vec2 cell = vec2(mod(INSTANCE_CUSTOM.x, 16.0), floor(INSTANCE_CUSTOM.x / 16.0));
	local = UV * 64.0;
	tint = COLOR;
	// y : 0 = plein soleil, 1 = dominé par le gradin voisin, 2 = tranche d'une coupe, éclairée de face.
	dominated = step(0.5, INSTANCE_CUSTOM.y) * step(INSTANCE_CUSTOM.y, 1.5);
	stone = max(step(INSTANCE_CUSTOM.x, 11.5), step(191.5, INSTANCE_CUSTOM.x) * step(INSTANCE_CUSTOM.x, 239.5)) * step(INSTANCE_CUSTOM.y, 1.5);
	float code = INSTANCE_CUSTOM.z;
	faces = vec4(mod(code, 5.0), mod(floor(code / 5.0), 5.0), mod(floor(code / 25.0), 9.0) / 9.0, (floor(code / 225.0) + 1.0) / 9.0);
	if (pente.x > 0.0) faces.zw = vec2(fract((pente.y + pente.z * floor(code / 25.0) + 0.01) / pente.x), pente.z / pente.x);
	slope_cell = vec2(INSTANCE_CUSTOM.w, 0.0);
	UV = (cell * 66.0 + 1.0 + UV * 64.0) / atlas;
}

// Place de la face du côté « side » à la hauteur z : le bloc s'arrête à cette valeur (est, sud) ou commence là (ouest, nord).
float inward(float side) { return faces.z - (side == 2.0 || side == 4.0 ? 1.0 : 0.0); }

void fragment() {
	float right_face = stone * step(32.0, local.x) * step(48.0 - local.x * 0.5, local.y);
	float shade = max(dominated, right_face);
	if (faces.x + faces.y > 0.0) {
		// Un pixel de débord à chaque bord, pour ne pas laisser de jour entre deux assises.
		// Le point vu d'un pixel monte le long du regard : x et y croissent avec z. On garde le premier plan touché.
		float a = (local.x - 32.0) / 32.0, b = (local.y - LAYER) / 16.0;
		vec2 at = vec2(b + a, b - a) * 0.5;
		float rise = LAYER / 32.0, s = faces.w;
		float top = 1.0, low = 0.0, hit = 0.0;
		vec2 back = -at / rise; // le bloc commence à x = 0, y = 0
		low = max(low, max(back.x, back.y));
		vec2 front = (1.0 - at) / rise;
		// Là où passe une face taillée, le flanc du bloc a disparu.
		if (front.x < top && (faces.x == 0.0 || faces.x > 2.5)) { top = front.x; hit = 1.0; }
		if (front.y < top && (faces.y == 0.0 || faces.y > 2.5)) { top = front.y; hit = 2.0; }
		for (int k = 0; k < 2; k++) {
			float side = k == 0 ? faces.x : faces.y, p = k == 0 ? at.x : at.y;
			if (side == 0.0) continue;
			float r = inward(side);
			if (side < 2.5) { float z = (1.0 - r - p) / (rise + s); if (z < top) { top = z; hit = 3.0 + float(k); } }
			else low = max(low, (r - p) / (rise - s));
		}
		if (top < low - 0.07) COLOR.a = 0.0;
		else if (hit > 2.5) {
			// Même pierre que la grande pente de Khéops, lue à la même place de la face.
			// En deçà des bords de l'image, pour ne pas en ramener un liseré.
			float z = clamp(top, 0.05, 0.96), along = clamp(hit < 3.5 ? at.y + rise * top : at.x + rise * top, 0.02, 0.98);
			float away = 1.0 - z * 0.5;
			vec2 p = hit < 3.5 ? vec2(away, along) : vec2(along, away);
			vec2 px = clamp(vec2(32.0 + 32.0 * (p.x - p.y), 16.0 * (p.x + p.y) + (1.0 - z) * LAYER), 0.5, 63.5);
			float n = hit < 3.5 ? slope_cell.x + 16.0 : slope_cell.x;
			vec2 c = vec2(mod(n, 16.0), floor(n / 16.0));
			vec4 face = textureGrad(TEXTURE, (c * 66.0 + 1.0 + px) / atlas, dFdx(UV), dFdy(UV));
			COLOR = vec4(face.rgb * tint.rgb, tint.a);
			shade = 0.0;
		}
	}
	COLOR.rgb *= mix(vec3(1.0), SHADE, shade);
	COLOR.a *= opacite;
}
