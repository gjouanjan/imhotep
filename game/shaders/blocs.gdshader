// Blocs du monument et de la rampe : chaque instance choisit sa case (66 × 66, un pixel de marge) dans blocs.png.
// La lumière vient de la gauche : la face droite des pierres est à l'ombre, comme tout bloc dominé par le gradin voisin.
shader_type canvas_item;
render_mode unshaded;

uniform vec2 atlas = vec2(1056.0, 198.0);
const vec3 SHADE = vec3(0.775, 0.68, 0.62); // chaude : le sable alentour l'éclaire. La même dans outils/sprites/pyramide_lisse.py.

uniform float opacite = 1.0;

varying vec2 local;
varying flat vec4 tint;
varying flat float dominated;
varying flat float stone;
// Granit laissé brut : la face garde les bosses de la carrière.
varying flat float rough;
varying flat float sliced;
varying flat vec3 block; // case du bloc et assise
// Parement en biais, à une ou deux pentes : le bloc est taillé par les plans des faces. x et y : côté du bloc où passe la face (0 aucune, 1 et 2 vers l'est
// ou le sud, 3 et 4 vers l'ouest ou le nord ; 2 et 4 pour le rang juste derrière), z : recul de la face au bas du bloc, w : recul par assise.
varying flat vec4 faces;
varying flat vec2 slope_cell;
const float LAYER = 25.0;
// Pente à grain fin (x : parts d'un bloc, y : recul au sol, z : recul par assise). La donnée d'une instance ne porte pas de si grands
// nombres : elle ne donne alors que les côtés et l'assise. x = 0 : une pente en neuvièmes, écrite dans la donnée.
uniform vec3 pente = vec3(0.0);
uniform vec3 granit = vec3(1.0); // teinte du granit taillé

void vertex() {
	vec2 cell = vec2(mod(INSTANCE_CUSTOM.x, 16.0), floor(INSTANCE_CUSTOM.x / 16.0));
	local = UV * 64.0;
	tint = COLOR;
	// y : 0 = plein soleil, 1 = dominé par le gradin voisin, 2 = tranche d'une coupe, éclairée de face, 3 = plein soleil sur du granit brut,
	// 4 et 5 = tranche dont la face taillée est en granit, poli ou brut.
	rough = step(2.5, INSTANCE_CUSTOM.y) * step(INSTANCE_CUSTOM.y, 3.5) + step(4.5, INSTANCE_CUSTOM.y);
	sliced = step(3.5, INSTANCE_CUSTOM.y);
	dominated = step(0.5, INSTANCE_CUSTOM.y) * step(INSTANCE_CUSTOM.y, 1.5);
	stone = max(max(step(INSTANCE_CUSTOM.x, 11.5), step(51.5, INSTANCE_CUSTOM.x) * step(INSTANCE_CUSTOM.x, 55.5)), step(191.5, INSTANCE_CUSTOM.x) * step(INSTANCE_CUSTOM.x, 239.5)) * max(step(INSTANCE_CUSTOM.y, 1.5), rough * (1.0 - sliced));
	float code = INSTANCE_CUSTOM.z;
	faces = vec4(mod(code, 5.0), mod(floor(code / 5.0), 5.0), mod(floor(code / 25.0), 9.0) / 9.0, (floor(code / 225.0) + 1.0) / 9.0);
	if (pente.x > 0.0) faces.zw = vec2(fract((pente.y + pente.z * floor(code / 25.0) + 0.01) / pente.x), pente.z / pente.x);
	float layer = floor(code / 25.0);
	vec2 origin = (MODEL_MATRIX * vec4(0.0, 0.0, 0.0, 1.0)).xy;
	float across = (origin.x + 32.0) / 32.0, down = (origin.y + LAYER * (layer + 1.0)) / 16.0;
	block = vec3(floor((down + across) * 0.5 + 0.5), floor((down - across) * 0.5 + 0.5), layer);
	slope_cell = vec2(INSTANCE_CUSTOM.w, 0.0);
	UV = (cell * 66.0 + 1.0 + UV * 64.0) / atlas;
}

// Place de la face du côté « side » à la hauteur z : le bloc s'arrête à cette valeur (est, sud) ou commence là (ouest, nord).
float inward(float side) { return faces.z - (side == 2.0 || side == 4.0 ? 1.0 : 0.0); }

float hash(vec2 p) { return fract(sin(dot(p, vec2(12.9898, 78.233))) * 43758.5453); }

// Trois assises réelles d'un mètre par assise du jeu, en pierres de largeur inégale, chacune bombée à sa façon. « place » court le long
// de toute la face, « row » du sol au sommet : rien ne se répète d'un bloc du jeu à l'autre.
vec3 bosses(float place, float line) {
	float row = floor(line), at = place * 1.7 + 0.32 * sin(place * 2.3 + row * 1.9) + row * 0.43;
	vec2 id = vec2(floor(at), row), q = vec2(fract(at), fract(line));
	float soft = clamp(fwidth(line) * 1.2, 0.0, 1.0), bump = 1.0 - smoothstep(0.35, 1.0, soft);
	float rim = min(min(q.x, 1.0 - q.x) * 1.9, min(q.y, 1.0 - q.y));
	float joint = smoothstep(0.0, 0.10 + soft * 0.35, rim);
	vec2 swell = vec2(0.35 + 0.3 * hash(id + 3.1), 0.4 + 0.25 * hash(id + 7.7)); // le sommet de la bosse n'est jamais au milieu
	float relief = (q.y - swell.y) * 0.15 * smoothstep(0.0, 0.45, rim) + (swell.x - q.x) * 0.07;
	float grain = hash(id) - 0.5, pits = hash(floor(vec2(at * 9.0, line * 6.0))) - 0.5;
	return vec3(0.95 + bump * (relief + grain * 0.13 + pits * 0.10)) * mix(vec3(0.86, 0.80, 0.79), vec3(1.0), mix(0.85, joint, bump));
}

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
			if (sliced > 0.5) COLOR.rgb *= granit;
			if (rough > 0.5) COLOR.rgb *= vec3(1.05, 1.05, 1.03) * bosses(hit < 3.5 ? block.y + at.y + rise * top : block.x + at.x + rise * top + 40.0, (block.z + top) * 3.0);
			shade = 0.0;
		}
	}
	// De loin, le bord d'une case ramène un filet de sa voisine : il se voyait le long des arêtes d'une pyramide ouverte.
	if (abs(local.x - 32.0) > 32.0 - 0.75 * clamp(fwidth(local.x), 0.0, 4.0) && texture(TEXTURE, UV + vec2(sign(32.0 - local.x) * 2.0 * clamp(fwidth(local.x), 1.0, 4.0) / atlas.x, 0.0)).a < 0.35) COLOR.a = 0.0;
	COLOR.rgb *= mix(vec3(1.0), SHADE, shade);
	COLOR.a *= opacite;
}
