#!/usr/bin/env python3
"""Fabrique blocs_lisse.png et pyramides_reines.png (game/assets/sprites), les blocs des pyramides à faces lisses.

    python3 outils/sprites/pyramide_lisse.py

Tout part de blocs.png (déjà dans le dépôt) : aucune image extérieure n'est nécessaire. L'assise mesure 25 px au lieu
de 28 : deux assises par gradin d'un bloc donnent alors la vraie pente de Khéops, 51,8°.

L'échelle est celle d'un ouvrier de 1,70 m : un bloc du jeu mesure 5 m, soit quatre vraies pierres de côté et quatre lits
de haut. L'image est donc dessinée quatre fois plus fine (K), pour rester nette quand on s'approche.

Cases (16 par ligne, 66 px de pas, un pixel de marge, le tout × K) :
  12-44   rampe droite et contour de sélection de blocs.png, ramenés à 25 px
  48-51   rocher naturel          52-55  granit d'Assouan
  64-127  parement en biais : (position × 2 + demi-gradin) × 4 variantes
  128-191 rampe enroulée, suite en 304-400 (voir wrap_pieces) : piste continue et bord extérieur droit, en biais
  192-239 pierres appareillées (voir appareil.py) : 16 cases pour le cœur, le parement brut, le parement dressé ;
          0-7 en plein mur, 8-10 angle sud-est, 11-12 sud-ouest, 13-14 nord-est, 15 nord-ouest
  240-287 rampe droite plus raide (2 blocs par assise : 16 cases) et plus douce (4 blocs : 32 cases)
  288-289 poteau de retenue, au bord nord puis au bord sud de la rampe
  404-407 échafaudage léger dressé sur un gradin : contre la face sud (2 variantes), puis contre la face est
"""
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw

from appareil import BEDS, LONG, SHORT, check, layout, stones

DIR = Path(__file__).resolve().parents[2] / "game/assets/sprites"
OLD, H, K = 28, 25, 4
SHADE = np.array([.775, .68, .62])   # même ombre que blocs.gdshader : chaude, celle du sable alentour
src = np.asarray(Image.open(DIR / "blocs.png").convert("RGBA"))


def pixels(k):
    """Dessine désormais à k points par pixel ; xx et yy restent exprimés dans la case de 64."""
    global yy, xx, A
    yy, xx = (np.mgrid[0:64 * k, 0:64 * k] + 0.5) / k
    A = (xx - 32) / 32  # x - y, constant le long du regard


pixels(1)


def cell(n):
    r, c = divmod(n, 16)
    return src[r * 66 + 1:r * 66 + 65, c * 66 + 1:c * 66 + 65]


def cast(planes):
    """Premier point touché dans un bloc borné par des plans « p·(x, y, z) <= d ». Rend le plan touché (-1 : rien), x, y, z."""
    # À la hauteur z, le pixel vise x + y = (py - (1 - z) H) / 16.
    x0, y0 = ((yy - H) / 16 + A) / 2, ((yy - H) / 16 - A) / 2
    s = H / 32
    hi, lo, hit = np.full(xx.shape, 9.), np.full(xx.shape, -9.), np.full(xx.shape, -1)
    for k, (a, b, c, d) in enumerate(planes):
        slope, rest = a * s + b * s + c, d - a * x0 - b * y0
        if slope > 0:
            z = rest / slope
            hit = np.where(z < hi, k, hit)
            hi = np.minimum(hi, z)
        else:
            lo = np.maximum(lo, rest / slope)
    seen = hi >= lo - 1e-9
    return np.where(seen, hit, -1), x0 + s * hi, y0 + s * hi, hi


def wrapped(tex, u, v):
    h, w = tex.shape[:2]
    return tex[np.clip((v * h).astype(int), 0, h - 1), np.clip((u * w).astype(int), 0, w - 1)].astype(float)


def tiled(v):
    """Motif répété K fois par bloc ; le liseré de la case d'origine reste dehors."""
    return .06 + .88 * (v * K % 1)


def rgba(rgb, seen, spread=False):
    out = np.zeros((*xx.shape, 4), "uint8")
    out[..., :3], out[..., 3] = rgb.clip(0, 255), np.where(seen, 255, 0)
    for _ in range(spread):  # déborde d'un pixel : pas de liseré entre deux pierres en vue éloignée
        for dy, dx in ((1, 0), (0, 1), (0, -1), (-1, 0)):
            near = np.roll(out, (dy, dx), (0, 1))
            if dy > 0: near[0] = 0
            if dy < 0: near[-1] = 0
            if dx > 0: near[:, 0] = 0
            if dx < 0: near[:, -1] = 0
            out = np.where((out[..., 3:] == 0) & (near[..., 3:] > 0), near, out)
    return out


# ---------------------------------------------------------------- pierres pleines
CUBE = [(0, 0, 1, 1), (0, 1, 0, 1), (1, 0, 0, 1), (0, 0, -1, 0), (-1, 0, 0, 0), (0, -1, 0, 0)]


def bled(c):
    """Donne aux pixels vides la couleur du bord le plus proche dans leur colonne. Invisibles de près, ils évitent un trait sombre
    entre deux cases quand la carte graphique réduit l'image."""
    c, full = c.copy(), c[..., 3] > 0
    some = full.any(0)
    first, last = full.argmax(0), c.shape[0] - 1 - full[::-1].argmax(0)
    row, col = np.arange(c.shape[0])[:, None], np.arange(c.shape[1])
    near = np.where(row < first, first, np.where(row > last, last, row))
    c[..., :3] = np.where((~full & some)[..., None], c[near, col, :3], c[..., :3])
    return c


def lot(pieces, k):
    """Un bloc du jeu, fait de K × K × K vraies pierres tirées parmi « pieces » (rocher, granit)."""
    pick = np.random.default_rng(300 + k)
    out = Image.new("RGBA", (64 * K, 64 * K))
    for z in range(K):
        for y in range(K):
            for x in range(K):
                out.alpha_composite(Image.fromarray(pieces[pick.integers(len(pieces))], "RGBA"), ((x - y) * 32 + 32 * K - 32, (x + y) * 16 + (K - 1 - z) * H))
    return np.asarray(out)


# ---------------------------------------------------------------- pierres appareillées
def stretched(tex, w, h, m=3):
    """Agrandit une pierre peinte sans élargir son contour : les m pixels du bord gardent leur taille."""
    def axis(n, size):
        inner = m + (np.arange(n) - m + .5) * (size - 2 * m) / max(1, n - 2 * m)
        i = np.where(np.arange(n) < m, np.arange(n), np.where(np.arange(n) >= n - m, size - n + np.arange(n), inner))
        return np.clip(i.astype(int), 0, size - 1)
    return tex[axis(h, tex.shape[0])[:, None], axis(w, tex.shape[1])[None, :]].astype(float)


JOINT = np.array([104, 78, 48.])


def masonry(size, rows, pieces, seed, depth, dressed):
    """Mur ou dallage à plat. rows : (haut, bas, joints, angles), en fractions ; angles : bords (gauche, droite) taillés."""
    w, h = size
    img = np.zeros((h, w, 3))
    rng = np.random.default_rng(seed)
    for n, (top, bottom, cuts, corner) in enumerate(rows):
        y0, y1 = round(top * h), round(bottom * h)
        for u0, u1, shared in stones(cuts):
            x0, x1 = round(u0 * w), round(u1 * w)
            pick = np.random.default_rng(900 + n) if shared else rng     # à cheval sur deux blocs : la même pierre des deux côtés
            angle = corner[0] and u0 == 0 or corner[1] and u1 == 1
            tex = (dressed if angle else pieces)[pick.integers(4)]
            stone = stretched(tex, x1 - x0, y1 - y0)
            stone *= 1.1 if angle else 1 + pick.normal(0, .035)
            if angle:                                                     # ciselure : une bande lisse borde la pierre taillée
                rim = np.ones(stone.shape[:2], bool); rim[4:-5, 4:-5] = False
                stone[rim] = stone[rim] * .72 + np.array([255, 238, 200]) * .28
            # Joint sombre en bas et à droite, bord éclairé en haut : chaque pierre se détache de ses voisines.
            stone[-2:] = stone[-2:] * (1 - depth) + JOINT * depth
            stone[:, -2:] = stone[:, -2:] * (1 - depth) + JOINT * depth
            stone[:1] = stone[:1] * .7 + 255 * .3 * .95
            if not angle and x1 - x0 > 8:                                 # coins émoussés, pas ceux des pierres taillées
                for cy, cx in ((-3, -3), (-3, 0), (0, -3)):
                    stone[cy, cx] = stone[cy, cx] * .5 + JOINT * .5
            a, b = max(0, x0), min(w, x1)
            img[y0:y1, a:b] = stone[:, a - x0:b - x0]
    return img


KINDS = [(0, .62), (4, .62), (8, .4)]     # première case de blocs.png, force des joints : cœur, brut, dressé
CORNERS = [None] * 8 + [(1, 1)] * 3 + [(-1, 1)] * 2 + [(1, -1)] * 2 + [(-1, -1)]
walls = [], []                            # faces en plein mur, sud et est : elles se superposent dans n'importe quel ordre
FLOOR = [0, SHORT, .5, 1 - SHORT, 1]      # rangs du dessus : les joints du lit du haut, à l'est


def bonded(kind, n):
    """Bloc du jeu en vraies pierres : joints décalés, et chaînage d'angle s'il forme une arête (n : voir CORNERS)."""
    base, depth = KINDS[kind]
    corner, seed = CORNERS[n] or (0, 0), kind * 40 + n
    sides, tops = [unwrap_side(base + v) for v in range(4)], [unwrap_top(base + v)[3:-3, 3:-3] for v in range(4)]  # sans le contour en escalier
    cut_sides, cut_tops = [unwrap_side(8 + v) for v in range(4)], [unwrap_top(8 + v)[3:-3, 3:-3] for v in range(4)]
    if kind < 2:                          # taillées dans la même pierre que le mur, à peine plus claires
        cut_sides, cut_tops = [(a * .5 + b * .5) for a, b in zip(cut_sides, sides)], [(a * .5 + b * .5) for a, b in zip(cut_tops, tops)]
    south_ends, east_ends = (corner == (-1, 1), corner == (1, 1)), (corner == (1, -1), corner == (1, 1))
    south = layout(seed, 0, *south_ends)
    east = layout(seed + 7, 1, *east_ends)
    east[3] = FLOOR
    if not any(south_ends): walls[0].append(south)
    if not any(east_ends): walls[1].append(east)
    check([south]), check([east])
    face = lambda beds, ends, s: masonry((32 * K, H * K), [(1 - BEDS[r + 1], 1 - BEDS[r], beds[r], ends) for r in range(4)], sides, s, depth, cut_sides)
    # Dessus : le rang du sud prolonge le dernier lit de la face sud, puis les rangs alternent.
    ranks = []
    for r in range(4):
        ends = (corner[0] < 0 and (r == 0 and corner[1] < 0 or r == 3 and corner[1] > 0), corner[0] > 0 and (r == 0 and corner[1] < 0 or r == 3 and corner[1] > 0))
        cuts = south[3] if r == 3 else layout(seed + 20 + r, r % 2 - 1, *ends)[1 if r % 2 else 0] if not any(ends) else layout(seed + 20 + r, 0, *ends)[3]
        ranks.append((FLOOR[r], FLOOR[r + 1], cuts, ends))
    floor = masonry((32 * K, 32 * K), ranks, tops, seed + 3, depth * .6, cut_tops)
    hit, x, y, z = cast(CUBE)
    rgb = np.where((hit == 0)[..., None], wrapped(floor, x, y), 0)
    rgb = np.where((hit == 1)[..., None], wrapped(face(south, south_ends, seed + 1), x, 1 - z), rgb)
    rgb = np.where((hit == 2)[..., None], wrapped(face(east, east_ends, seed + 2), y, 1 - z), rgb)
    if corner == (1, 1):                  # l'arête, abattue au ciseau, accroche la lumière
        rgb = np.where(((hit == 1) & (x > .975) | (hit == 2) & (y > .98))[..., None], rgb * .55 + np.array([255, 240, 205]) * .45, rgb)
    if corner[1] > 0:
        rgb = np.where(((hit == 0) & (y > .975))[..., None], rgb * .6 + np.array([255, 240, 205]) * .4, rgb)
    if corner[0] > 0:
        rgb = np.where(((hit == 0) & (x > .975))[..., None], rgb * .6 + np.array([255, 240, 205]) * .4, rgb)
    return rgba(rgb, hit >= 0, True)


def noise(size, seed, step):
    g = np.random.default_rng(seed).random((size // step + 2, size // step + 2))
    im = Image.fromarray((g * 255).astype("uint8")).resize((size + 2 * step, size + 2 * step), Image.BICUBIC)
    return np.asarray(im)[:size, :size] / 255 - .5


def rough(k, base, speck, contrast):
    hit, x, y, z = cast(CUBE)
    big, small = noise(64, 90 + k, 16), noise(64, 40 + k, 4)
    fine = np.random.default_rng(k).random((64, 64)) - .5
    light = np.where(hit == 0, 1.06, np.where(hit == 1, .92, .92 * .74))
    lum = 1 + contrast * (big + .8 * small) + speck * fine
    rgb = np.array(base) * (lum * light)[..., None]
    rgb[(hit == 0) & (np.abs(xx - 32) / 32 + np.abs(yy - 16) / 16 > .95)] *= .9
    return rgba(rgb, hit >= 0)


# ---------------------------------------------------------------- parement en biais
POSITIONS = [(0, 1), (1, 1), (1, 0), (1, -1), (0, -1), (-1, -1), (-1, 0), (-1, 1)]  # même ordre dans BlockArt.Slope


def ashlar(u, v, seed, first, start, end):
    """Fin calcaire de Tourah : même appareil, joints à peine visibles, comme ceux que Petrie a mesurés.
    start, end : fonctions donnant le bord de la face à une hauteur (arête inclinée), ou None en plein mur."""
    lum = np.ones(u.shape)
    beds = layout(seed, first)
    for r in range(4):
        low, high, odd = BEDS[r], BEDS[r + 1], (r + first) % 2
        cuts, quoin = beds[r], LONG if odd else SHORT
        # Pierre d'angle : son joint suit l'arête à distance constante.
        a = start((low + high) / 2) + quoin if start else -1
        b = end((low + high) / 2) - quoin if end else 2
        cuts = [c for c in cuts if a + .1 < c < b - .1 and abs(c - b + (LONG - SHORT) * (1 if not odd else 0)) > .06] + [c for c in (a, b) if -1 < c < 2]
        here = (v >= low) & (v < high)
        edges = [-1, *sorted(cuts), 2]
        for n, (u0, u1) in enumerate(zip(edges[:-1], edges[1:])):
            shared = u0 < 0 or u1 > 1
            tone = 0 if shared else np.random.default_rng(seed * 31 + r * 7 + n).normal(0, .013)
            stone = here & (u >= u0) & (u < u1)
            lum = np.where(stone, 1 + tone, lum)
            lum = np.where(stone & (u < u0 + .012), lum - .055, lum)
        lum = np.where(here & (v < low + .017), lum - .065, lum)
    return lum


def slope(dx, dy, half, variant):
    # Chaque face extérieure recule d'un demi-bloc par assise.
    planes = [(0, 0, 1, 1), (0, 1, .5, 1 - half / 2) if dy > 0 else (0, 1, 0, 1), (1, 0, .5, 1 - half / 2) if dx > 0 else (1, 0, 0, 1),
              (0, 0, -1, 0), (-1, 0, .5, -half / 2) if dx < 0 else (-1, 0, 0, 0), (0, -1, .5, -half / 2) if dy < 0 else (0, -1, 0, 0)]
    hit, x, y, z = cast(planes)
    sun, stone = np.array([253, 246, 228.]), np.array([240, 226, 198.])
    back = lambda m: (m + half) / 2       # recul de l'arête à la hauteur m
    lum = np.where(hit == 1, ashlar(x, z, variant * 7 + half, 0, back if dx < 0 else None, (lambda m: 1 - back(m)) if dx > 0 else None),
                   np.where(hit == 2, ashlar(y, z, variant * 7 + half + 3, 1, back if dy < 0 else None, (lambda m: 1 - back(m)) if dy > 0 else None), 1))
    rgb = np.where((hit == 0)[..., None], stone, sun) * lum[..., None]
    rgb[hit == 2] *= SHADE * 1.04
    if dx > 0 and dy > 0:  # l'arête accroche la lumière
        rgb[(hit == 1) & (x + (z + half) / 2 > .965)] *= 1.03
    return rgba(rgb, hit >= 0, True)


# ---------------------------------------------------------------- rampe enroulée
def unwrap_top(n):
    """Dessus plat d'une case de blocs.png, déplié en carré 32 × 32 (ligne = y, colonne = x)."""
    c = cell(n)
    gy, gx = np.mgrid[0:32, 0:32] / 32 + 1 / 64
    return c[np.clip(((gx + gy) * 16).astype(int), 0, 63), np.clip((32 + (gx - gy) * 32).astype(int), 0, 63), :3]


def unwrap_side(n):
    """Face sud d'une case de blocs.png, dépliée : ligne = profondeur sous le sommet, colonne = x."""
    c = cell(n)
    return np.stack([c[np.clip(16 + int(px / 2) + 1 + np.arange(26), 0, 63), px, :3] for px in range(32)], 1)


WALL = [unwrap_side(36 + 6 + p) for p in (0, 1)]


LANE, LANE_HALF, CURB = .65, .37, .2      # écart d'une piste au milieu de la rampe, demi-largeur, bordure de brique (en blocs)
BARS = 8                                  # traverses par bloc : une tous les 60 cm


def soft(px, py, seed, scale):
    """Bruit doux et sans couture, périodique sur 6 blocs."""
    g = np.random.default_rng(seed).random((6 * scale, 6 * scale))
    u, v = px * scale, py * scale
    i, j = np.floor(u).astype(int), np.floor(v).astype(int)
    fu, fv = u - i, v - j
    fu, fv = fu * fu * (3 - 2 * fu), fv * fv * (3 - 2 * fv)
    at = lambda a, b: g[(j + b) % (6 * scale), (i + a) % (6 * scale)]
    return (at(0, 0) * (1 - fu) + at(1, 0) * fu) * (1 - fv) + (at(0, 1) * (1 - fu) + at(1, 1) * fu) * fv - .5


def road(along, across, lanes, curbs):
    """Dessus d'une rampe : terre tassée, pistes de traverses continues, bordures de brique.
    along : avancée en blocs ; across : écart en travers ; lanes : distance au milieu de chaque piste ; curbs : distance à chaque bord."""
    light = 1 + .10 * soft(along, across, 1, 2) + .08 * soft(along, across, 2, 9) + .05 * soft(along * 2, across * 2, 3, 16)
    rgb = np.array([224, 184, 124.]) * light[..., None]
    pebble = soft(along, across, 4, 14) > .43
    rgb[pebble] *= .88
    for k, off in enumerate(lanes):
        n = np.floor(along * BARS).astype(int) % (6 * BARS)
        rng = np.random.default_rng(50 + k)
        tone, left, right, skew = rng.normal(1, .07, 6 * BARS), rng.uniform(-.035, .035, 6 * BARS), rng.uniform(-.035, .035, 6 * BARS), rng.uniform(-.05, .05, 6 * BARS)
        # Terre creusée et assombrie par les patins, fondue sur les côtés.
        worn = np.clip((LANE_HALF + .1 + .05 * soft(along, across, 6 + k, 8) - np.abs(off)) / .1, 0, 1)
        rgb = rgb * (1 - worn[..., None] * np.array([.16, .22, .28]))
        u = along * BARS % 1 - .5 + skew[n] * off * 2
        wood = (np.abs(u) < .27) & (off > -LANE_HALF + left[n]) & (off < LANE_HALF + right[n])
        shade = (u >= .27) & (u < .42) & (off > -LANE_HALF + left[n]) & (off < LANE_HALF + right[n])
        rgb[shade] *= .72
        grain = tone[n] * (1 - .35 * np.clip(u / .27, -1, 1) ** 3 * .6) * (1 + .12 * soft(along * 3, across, 9, 12))
        rgb = np.where(wood[..., None], np.array([126, 84, 56.]) * grain[..., None], rgb)
    for gap in curbs:
        brick = (gap < CURB)
        joint = (along * 5 % 1 < .07) | (gap > CURB - .02)
        rgb = np.where(brick[..., None], np.array([204, 128, 90.]) * (light * np.where(joint, .8, 1))[..., None], rgb)
        rgb = np.where(((gap >= CURB) & (gap < CURB + .06))[..., None], rgb * .86, rgb)
    return rgb


def beams(rgb, on, u, z, shade):
    """Bouts des poutres posées en travers de la rampe pour la tenir : un rang par assise, deux par bloc, ombre portée dessous.
    Attestées à Licht (rampes de brique d'Amenemhat I et de Sésostris I) ; supposées à Khéops."""
    du = (u * 2 % 1 - .5) / 2                           # 2,5 m d'axe en axe
    dz = (z - .42) * H / 32                             # en blocs, comme du
    head = np.hypot(du, dz)
    cast_ = on & (np.hypot(du - .03, (dz + .055) / 1.5) < .055)
    rgb = np.where(cast_[..., None], rgb * .55, rgb)
    ring = 1 - .30 * (head > .042) + .10 * (np.sin(head * 260) > .3)
    return np.where((on & (head < .058))[..., None], np.array([178, 134, 88.]) * ring[..., None] * shade, rgb)


def body(hit, x, y, z, parity=0, side=0, top=None):
    """Flancs de brique crue. De loin, chaque case se mélange à ses voisines : le bord des flancs cachés prend donc leur teinte
    (side : 1 si le flanc sud est le bord de la rampe, 2 si c'est l'est ; top : le dessus, qui continue sur la case d'à côté)."""
    rgb = np.where((hit == 1)[..., None], wrapped(WALL[parity], tiled(x), tiled(1 - z)), 0.)
    rgb = np.where((hit == 2)[..., None], wrapped(WALL[parity], tiled(1 - y), tiled(1 - z)) * SHADE, rgb)
    rgb = beams(beams(rgb, hit == 1, x, z, 1), hit == 2, 1 - y, z, SHADE)
    solid = np.where(hit > 0, xx, np.nan)
    seam = np.nanmin(np.where(hit == 2, solid, np.nan)) if (hit == 2).any() else 32  # l'arête entre les deux flancs
    rim = (abs(xx - seam) < 5) | (xx < 5) | (xx > 59)
    if side == 1: rgb = np.where(((hit == 2) & rim)[..., None], wrapped(WALL[parity], tiled(x), tiled(1 - z)), rgb)
    if side == 2: rgb = np.where(((hit == 1) & rim)[..., None], wrapped(WALL[parity], tiled(1 - y), tiled(1 - z)) * SHADE, rgb)
    if top is not None:
        above = np.roll(hit, 4 * K, 0) == 0  # 4 px sous le dessus
        above[:4 * K] = False
        hidden = (hit > 0) & (hit != side)
        rgb = np.where((hidden & above)[..., None], np.roll(top, 4 * K, 0), rgb)
    return rgb


def wrap_piece(face, lane, v, climbs=True):
    """Case de rampe enroulée. lane : 0 contre la pyramide, 3 l'épaulement extérieur. v : 0-5 place dans une montée de deux
    assises, 6 palier avant la première, 7 palier entre les deux. En deux assises la pyramide recule d'un bloc : la rampe
    dérive d'autant, sans à-coup, et son bord reste une seule droite."""
    drift, turn = (v / 6, 1 / 6) if v < 6 else ((v - 6) / 2, 0)
    lo, hi = (v % 3 / 3, v % 3 / 3 + 1 / 3) if v < 6 and climbs else (1, 1)
    g = hi - lo
    up = {0: (0, -g, 1, lo), 1: (-g, 0, 1, lo), 2: (0, g, 1, hi), 3: (g, 0, 1, hi)}[face]
    planes = [up, (0, 1, 0, 1), (1, 0, 0, 1), (0, 0, -1, 0), (-1, 0, 0, 0), (0, -1, 0, 0)]
    if lane == 3:  # e + turn × t <= 1 - drift
        q = 1 - drift
        cut = {0: (-1, turn, 0, q - 1), 1: (turn, 1, 0, q), 2: (1, -turn, 0, q - turn), 3: (-turn, -1, 0, q - 1 - turn)}[face]
        if face == 1: planes[1] = cut
        elif face == 2: planes[2] = cut
        else: planes.append(cut)
    hit, x, y, z = cast(planes)
    t = {0: y, 1: x, 2: 1 - y, 3: 1 - x}[face]
    e = {0: 1 - x, 1: y, 2: x, 3: 1 - y}[face]
    d, shift = lane + e, drift + turn * t
    along = t + (v if v < 6 else 0)
    middle = d - (2 - shift)
    lanes = [] if lane == 3 and v >= 6 else [middle - LANE, middle + LANE]  # l'épaulement borde aussi les virages, sans piste
    top = road(along, middle, lanes, [4 - shift - d])
    side = face if face in (1, 2) else 0
    rgb = np.where((hit == 0)[..., None], top, body(hit, x, y, z, side=side, top=top if climbs else None))
    return rgba(rgb, hit >= 0, 3)


def wrap_corner(face, odd):
    """Coin extérieur d'un virage, entre la face « face » et la suivante."""
    q = .5 if odd else 1
    sx, sy = {0: (-1, 1), 1: (1, 1), 2: (1, -1), 3: (-1, -1)}[face]
    planes = [(0, 0, 1, 1), (0, 1, 0, q if sy > 0 else 1), (1, 0, 0, q if sx > 0 else 1), (0, 0, -1, 0), (-1, 0, 0, 0 if sx > 0 else q - 1), (0, -1, 0, 0 if sy > 0 else q - 1)]
    hit, x, y, z = cast(planes)
    ex, ey = x if sx > 0 else 1 - x, y if sy > 0 else 1 - y
    rgb = np.where((hit == 0)[..., None], road(x, y, [], [q - ex, q - ey]), body(hit, x, y, z))
    return rgba(rgb, hit >= 0, 3)


def wrap_pieces():
    """Même ordre dans BlockArt.WrapPiece : par face, 4 places en travers × 8 places dans la montée, puis 6 corps d'épaulement ;
    ensuite les 8 coins de virage et le sol nu des virages."""
    out = []
    for face in range(4):
        out += [wrap_piece(face, lane, v) for lane in range(4) for v in range(8)]
        out += [wrap_piece(face, 3, v, climbs=False) for v in range(6)]
    out += [wrap_corner(face, odd) for face in range(4) for odd in (0, 1)]
    hit, x, y, z = cast(CUBE)
    top = road(x, y, [], [])
    out.append(rgba(np.where((hit == 0)[..., None], top, body(hit, x, y, z, top=top)), hit >= 0, 3))
    return out


def scaffold(east, variant):
    """Échafaudage léger : perches liées à la corde, plancher au ras du lit suivant. Des échafaudages de ce genre sont peints dans la
    tombe de Rekhmirê, bien après Khéops. u : le long du mur, o : écart au mur, z : hauteur, le tout en blocs et en assises."""
    n, rng = 2, np.random.default_rng(70 + 2 * east + variant)  # dessiné deux fois plus grand, puis réduit : bords doux
    im = Image.new("RGBA", (64 * K * n, 64 * K * n))
    d = ImageDraw.Draw(im)
    light = SHADE if east else np.ones(3)
    def at(u, o, z):
        x, y = (o, 1 - u) if east else (u, o)
        return ((x - y) * 32 + 32) * K * n, ((x + y) * 16 + (1 - z) * H) * K * n
    def ink(rgb, tone=1.):
        return tuple(int(v) for v in np.clip(np.array(rgb) * tone * light, 0, 255)) + (255,)
    def pole(a, b, width, tone=1.):
        p, q, w = at(*a), at(*b), width * 32 * K * n
        d.line([p, q], ink((96, 62, 38), tone), round(w))
        d.line([(p[0] - w * .15, p[1] - w * .1), (q[0] - w * .15, q[1] - w * .1)], ink((172, 124, 78), tone), round(w * .55))
    def rope(u, o, z):
        x, y = at(u, o, z)
        r = .034 * 32 * K * n
        d.ellipse([x - r, y - r, x + r, y + r], ink((214, 184, 128)))
        d.line([(x - r, y - r * .3), (x + r, y + r * .3)], ink((142, 108, 66)), n)
    near, far, deck = .1, .56, .97
    for u in (.25, .75): pole((u, near, 0), (u, near, 1), .05, .8)
    pole((0, near, deck - .05), (1, near, deck - .05), .042, .8)
    for u in (.25, .75): pole((u, near - .04, deck - .04), (u, far + .06, deck - .04), .042, .9)
    planks = 5
    for k in range(planks):
        a, b = near + (far - near) * k / planks, near + (far - near) * (k + .9) / planks
        d.polygon([at(0, a, deck), at(1, a, deck), at(1, b, deck), at(0, b, deck)], ink((176, 130, 84), rng.uniform(.86, 1.1)))
        j = rng.uniform(.15, .85)
        d.line([at(j, a, deck), at(j, b, deck)], ink((92, 60, 38)), n)
    d.polygon([at(0, far, deck), at(1, far, deck), at(1, far, deck - .03), at(0, far, deck - .03)], ink((112, 74, 46)))
    pole((0, far, deck - .06), (1, far, deck - .06), .046)
    pole(*(((.25, far, .04), (.75, far, .9)) if variant == 0 else ((.75, far, .04), (.25, far, .9))), .04, .92)
    for u in (.25, .75):
        pole((u, far, 0), (u, far, 1), .056)
        rope(u, far, deck - .06)
    pole((0, far, .36), (1, far, .36), .036)  # garde-corps du plancher d'en dessous
    for u in (.25, .75): rope(u, far, .36)
    return np.asarray(im.resize((64 * K, 64 * K), Image.BOX))


def main():
    pieces = {}
    for k in range(4):
        pieces[48 + k] = rough(k, (192, 160, 116), .08, .26)
        pieces[52 + k] = rough(20 + k, (200, 146, 128), .22, .14)
    cells = {n: lot([pieces[n // 4 * 4 + v] for v in range(4)], n) for n in pieces}
    pixels(K)
    for kind in range(3):
        for n in range(16):
            cells[192 + kind * 16 + n] = bonded(kind, n)
    for faces in walls:
        check(faces)
    for n in range(12, 44):
        piece = n - 12
        cells[n] = frontal(piece // 8, piece % 8)
    for n in range(240, 288):  # pentes au choix du joueur
        piece = n - 240
        cells[n] = frontal(piece // 8, piece % 8, 2) if piece < 16 else frontal(piece // 8 - 2, piece % 8, 4)
    cells[288], cells[289] = post(.1), post(.9)
    for n in range(4): cells[404 + n] = scaffold(n > 1, n % 2)
    hit, *_ = cast(CUBE)
    ring = np.zeros((*xx.shape, 4), "uint8")
    inner = np.abs(xx - 32) / 32 + np.abs(yy - 16) / 16
    edge = np.where(xx <= 32, 16 + xx / 2, 16 + (64 - xx) / 2)
    ring[((hit == 0) & (inner > .86)) | ((hit > 0) & ((yy > edge + H - 2.5) | (xx < 2.5) | (xx > 61.5)))] = (255, 216, 74, 255)
    cells[44] = ring
    for p, (dx, dy) in enumerate(POSITIONS):
        for half in (0, 1):
            for v in range(4):
                cells[64 + (p * 2 + half) * 4 + v] = slope(dx, dy, half, v)
    for n, piece in enumerate(wrap_pieces()):
        cells[128 + n if n < 64 else 240 + n] = piece
    atlas = Image.new("RGBA", (16 * 66 * K, 26 * 66 * K))
    for n, c in cells.items():
        # La marge répète les bords : sans elle, les réductions y mêlent du vide et chaque bloc se cerne d'un trait vertical vu de loin.
        atlas.paste(Image.fromarray(np.pad(c if n == 44 else bled(c), ((K, K), (K, K), (0, 0)), "edge"), "RGBA"), (n % 16 * 66 * K, n // 16 * 66 * K))
    atlas.save(DIR / "blocs_lisse.png")
    print(f"blocs_lisse.png : {atlas.size}, {len(cells)} cellules")
    queens(cells)


def queens(cells):
    """Pyramides des reines (47 m, soit 10 × 10 blocs et 10 assises) : quatre étapes côte à côte, de la première assise aux faces lisses."""
    q, f = 10, 2  # f : points par pixel de l'image
    w, h, small = q * 64 * f, (q * 32 + q * H) * f, {n: np.asarray(Image.fromarray(c, "RGBA").resize((64 * f, 64 * f), Image.BOX)) for n, c in cells.items()}
    pixels(f)
    right = (xx > 32) & (yy > 16 + (64 - xx) / 2)
    sheet = Image.new("RGBA", (4 * w, h))
    for stage, (layers, done) in enumerate(((3, 99), (6, 99), (q, 6), (q, 0))):
        for l in range(layers):
            s = l // 2
            for by in range(s, q - s):
                for bx in range(s, q - s):
                    dx, dy = (bx == q - 1 - s) - (bx == s), (by == q - 1 - s) - (by == s)
                    v = (bx * 7 + by * 13 + l * 5) % 4
                    angle = {(1, 1): 8, (-1, 1): 11, (1, -1): 13, (-1, -1): 15}.get((dx, dy), v)
                    if (dx, dy) == (0, 0):
                        c = small[192 + v].copy()
                    elif l >= done:
                        c = small[64 + (POSITIONS.index((dx, dy)) * 2 + l % 2) * 4 + v]
                    else:
                        c = small[208 + angle].copy()
                    if l < done or (dx, dy) == (0, 0):  # même ombre que dans blocs.gdshader
                        c[right, :3] = (c[right, :3] * SHADE).astype("uint8")
                    sheet.alpha_composite(Image.fromarray(c, "RGBA"), (stage * w + ((bx - by) * 32 - 32) * f + w // 2, ((bx + by) * 16 + (q - 1 - l) * H) * f))
    sheet.save(DIR / "pyramides_reines.png")
    print(f"pyramides_reines.png : {sheet.size}")


def frontal(step, piece, run=3):
    """Rampe droite de blocs.png : même dessin, à 25 px par assise. Elle monte vers l'est d'une assise en « run » blocs ; bandes 0 et 3 = bords."""
    band, parity = divmod(piece, 2)
    lo, hi = (1, 1) if step == run else (step / run, (step + 1) / run)
    hit, x, y, z = cast([(-(hi - lo), 0, 1, lo), (0, 1, 0, 1), (1, 0, 0, 1), (0, 0, -1, 0), (-1, 0, 0, 0), (0, -1, 0, 0)])
    # Une piste à cheval sur les bandes 0 et 1, une autre sur les bandes 2 et 3.
    top = road(x + parity + 2 * (step % 3), y + band, [y - (1 if band % 2 == 0 else 0)], [y] if band == 0 else [1 - y] if band == 3 else [])
    rgb = np.where((hit == 0)[..., None], top, body(hit, x, y, z, parity, side=1, top=top))
    return rgba(rgb, hit >= 0, 3)


def post(y):
    """Poteau de 2 m planté au bord de la rampe, deux tours de corde à mi-hauteur ; son pied est au sol de la case."""
    x0, foot, tall, half = 32 + (.5 - y) * 32, (.5 + y) * 16 + H, 16, 1.5
    side = (xx - x0) / half
    out = np.zeros((*xx.shape, 4), "uint8")
    up = foot - yy
    # Ombre courte vers la droite, puis le bois, éclairé à gauche.
    out[(np.abs(yy - foot - (xx - x0) * .25) < .8) & (xx > x0) & (xx < x0 + 9)] = (60, 34, 20, 90)
    wood = (np.abs(side) < 1) & (up > -.6 * np.sqrt(np.maximum(0, 1 - side ** 2))) & (up < tall)
    light = 1 - .28 * (side + 1) + .1 * np.sin(yy * 2.1 + xx * 5)
    out[wood] = np.dstack([np.clip(c * light, 0, 255) for c in (164, 112, 66)] + [np.full(xx.shape, 255)]).astype("uint8")[wood]
    out[wood & (up > tall - 1)] = (206, 158, 104, 255)
    rope = (np.abs(side) < 1.35) & (np.abs(up - tall * .55 + side * .4) < 1.8)
    out[rope] = np.dstack([np.clip(c * (light + .1 * np.sin(yy * 7)), 0, 255) for c in (222, 190, 128)] + [np.full(xx.shape, 255)]).astype("uint8")[rope]
    return out


if __name__ == "__main__":
    main()
