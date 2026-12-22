#!/usr/bin/env python3
"""Fabrique blocs_lisse.png et pyramides_reines.png (game/assets/sprites), les blocs des pyramides à faces lisses.

    python3 outils/sprites/pyramide_lisse.py

Tout part de blocs.png (déjà dans le dépôt) : aucune image extérieure n'est nécessaire. L'assise mesure 25 px au lieu
de 28 : deux assises par gradin d'un bloc donnent alors la vraie pente de Khéops, 51,8°.

L'échelle est celle d'un ouvrier de 1,70 m : un bloc du jeu mesure 5 m, soit quatre vraies pierres de côté et quatre lits
de haut. L'image est donc dessinée quatre fois plus fine (K), pour rester nette quand on s'approche.

Cases (16 par ligne, 66 px de pas, un pixel de marge, le tout × K) :
  0-44    mêmes cases que blocs.png, ramenées à 25 px
  48-51   rocher naturel          52-55  granit d'Assouan
  64-127  parement en biais : (position × 2 + demi-gradin) × 4 variantes
  128-191 rampe enroulée : (face × 4 + place dans la pente, 3 = palier) × 4 (bord extérieur × 2 + parité)
"""
from pathlib import Path
import numpy as np
from PIL import Image

DIR = Path(__file__).resolve().parents[2] / "game/assets/sprites"
OLD, H, K = 28, 25, 4
SHADE = np.array([.74, .68, .70])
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
    if spread:  # déborde d'un pixel : pas de liseré entre deux pierres en vue éloignée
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


def shift_cube(c):
    """Bloc plein : le dessus ne change pas, les faces passent de 28 à 25 px."""
    hit, x, y, z = cast(CUBE)
    edge = np.where(xx <= 32, 16 + xx / 2, 16 + (64 - xx) / 2)
    rows = np.where(hit == 0, yy, edge + (yy - edge) * OLD / H)
    return rgba(c[np.clip(rows.astype(int), 0, 63), np.arange(64)[None, :]][..., :3], hit >= 0)


def lot(stones, k):
    """Un bloc du jeu, fait de K × K × K vraies pierres tirées parmi « stones »."""
    pick = np.random.default_rng(300 + k)
    out = Image.new("RGBA", (64 * K, 64 * K))
    for z in range(K):
        for y in range(K):
            for x in range(K):
                out.alpha_composite(Image.fromarray(stones[pick.integers(len(stones))], "RGBA"), ((x - y) * 32 + 32 * K - 32, (x + y) * 16 + (K - 1 - z) * H))
    return np.asarray(out)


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


def ashlar(u, v, seed):
    """Quatre lits de fin calcaire par assise ; joints à peine visibles, comme ceux que Petrie a mesurés."""
    r = np.clip((v * 4).astype(int), 0, 3)
    widths = np.random.default_rng(seed).uniform(-.05, .05, (4, 5))
    tone = np.random.default_rng(seed + 50).normal(0, .016, (4, 6))
    offset = np.array([0, .13, .06, .17])[r]
    s = (u + offset) * 4
    n = s.astype(int) % 6
    lum = 1 + tone[r, n]
    fv = v * 4 - r
    lum = np.where(fv < .07, lum - .06, lum)
    fu = s - s.astype(int) + widths[r, n % 5]
    return np.where((fu >= 0) & (fu < .05), lum - .045, lum)


def slope(dx, dy, half, variant):
    # Chaque face extérieure recule d'un demi-bloc par assise.
    planes = [(0, 0, 1, 1), (0, 1, .5, 1 - half / 2) if dy > 0 else (0, 1, 0, 1), (1, 0, .5, 1 - half / 2) if dx > 0 else (1, 0, 0, 1),
              (0, 0, -1, 0), (-1, 0, .5, -half / 2) if dx < 0 else (-1, 0, 0, 0), (0, -1, .5, -half / 2) if dy < 0 else (0, -1, 0, 0)]
    hit, x, y, z = cast(planes)
    sun, stone = np.array([253, 246, 228.]), np.array([240, 226, 198.])
    lum = np.where(hit == 1, ashlar(x, z, variant * 7 + half), np.where(hit == 2, ashlar(1 - y, z, variant * 7 + half + 3), 1))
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


ROAD = {(b, p): unwrap_top(36 + (1 + b) * 2 + p) for b in (0, 1) for p in (0, 1)}
CURB = [unwrap_top(36 + 6 + p) for p in (0, 1)]  # bord de brique du côté y = 1
WALL = [unwrap_side(36 + 6 + p) for p in (0, 1)]


def ramp(face, step, outer, parity):
    # t : avancée dans le sens de la montée ; e : du cœur (0) vers le vide (1).
    lo, hi = (1, 1) if step == 3 else (step / 3, (step + 1) / 3)
    g = hi - lo
    up = {0: (0, -g, 1, lo), 1: (-g, 0, 1, lo), 2: (0, g, 1, hi), 3: (g, 0, 1, hi)}[face]
    hit, x, y, z = cast([up, (0, 1, 0, 1), (1, 0, 0, 1), (0, 0, -1, 0), (-1, 0, 0, 0), (0, -1, 0, 0)])
    t = {0: y, 1: x, 2: 1 - y, 3: 1 - x}[face]
    e = {0: 1 - x, 1: y, 2: x, 3: 1 - y}[face]
    top = wrapped(CURB[parity] if outer else ROAD[(parity, parity)], tiled(t), e)
    rgb = np.where((hit == 0)[..., None], top, 0)
    rgb = np.where((hit == 1)[..., None], wrapped(WALL[parity], tiled(x), tiled(1 - z)), rgb)
    rgb = np.where((hit == 2)[..., None], wrapped(WALL[parity], tiled(1 - y), tiled(1 - z)) * SHADE, rgb)
    return rgba(rgb, hit >= 0)


def main():
    stones = {n: shift_cube(cell(n)) for n in range(12)}
    for k in range(4):
        stones[48 + k] = rough(k, (192, 160, 116), .08, .26)
        stones[52 + k] = rough(20 + k, (200, 146, 128), .22, .14)
    cells = {n: lot([stones[n // 4 * 4 + v] for v in range(4)], n) for n in stones}
    pixels(K)
    for n in range(12, 44):
        piece = n - 12
        cells[n] = frontal(piece // 8, piece % 8)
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
    for face in range(4):
        for step in range(4):
            for outer in (0, 1):
                for parity in (0, 1):
                    cells[128 + (face * 4 + step) * 4 + outer * 2 + parity] = ramp(face, step, outer, parity)
    atlas = Image.new("RGBA", (16 * 66 * K, 12 * 66 * K))
    for n, c in cells.items():
        atlas.paste(Image.fromarray(c, "RGBA"), (n % 16 * 66 * K + K, n // 16 * 66 * K + K))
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
                    if (dx, dy) == (0, 0):
                        c = small[v].copy()
                    elif l >= done:
                        c = small[64 + (POSITIONS.index((dx, dy)) * 2 + l % 2) * 4 + v]
                    else:
                        c = small[4 + v].copy()
                    if l < done or (dx, dy) == (0, 0):  # même ombre que dans blocs.gdshader
                        c[right, :3] = (c[right, :3] * SHADE).astype("uint8")
                    sheet.alpha_composite(Image.fromarray(c, "RGBA"), (stage * w + ((bx - by) * 32 - 32) * f + w // 2, ((bx + by) * 16 + (q - 1 - l) * H) * f))
    sheet.save(DIR / "pyramides_reines.png")
    print(f"pyramides_reines.png : {sheet.size}")


def frontal(step, piece):
    """Rampe droite de blocs.png : même dessin, à 25 px par assise. Elle monte vers l'est ; bandes 0 et 3 = bords."""
    band, parity = divmod(piece, 2)
    lo, hi = (1, 1) if step == 3 else (step / 3, (step + 1) / 3)
    hit, x, y, z = cast([(-(hi - lo), 0, 1, lo), (0, 1, 0, 1), (1, 0, 0, 1), (0, 0, -1, 0), (-1, 0, 0, 0), (0, -1, 0, 0)])
    rgb = np.where((hit == 0)[..., None], wrapped(unwrap_top(36 + piece), tiled(x), y), 0)
    rgb = np.where((hit == 1)[..., None], wrapped(WALL[parity], tiled(x), tiled(1 - z)), rgb)
    rgb = np.where((hit == 2)[..., None], wrapped(WALL[parity], tiled(1 - y), tiled(1 - z)) * SHADE, rgb)
    return rgba(rgb, hit >= 0)


if __name__ == "__main__":
    main()
