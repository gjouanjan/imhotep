#!/usr/bin/env python3
"""Parois des appartements souterrains de Djéser : roche, calcaire, faïence bleue, stèles du roi, granit.

Chaque image couvre une case de paroi (128 × 192, deux fois la taille affichée) et se raccorde à sa voisine.
Dépendances : numpy, pillow.   python3 outils/interieur/parois.py
"""
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

OUT = Path(__file__).resolve().parents[2] / "game/assets/interieur"
W, H = 128, 192


def smooth(rng, sx, sy, w=W, h=H):
    """Bruit doux, périodique en largeur."""
    gx, gy = max(2, w // sx), max(2, h // sy + 2)
    g = rng.random((gy, gx))
    x, y = np.arange(w) / w * gx, np.arange(h) / sy
    x0, y0 = x.astype(int), y.astype(int)
    fx, fy = x - x0, y - y0
    fx, fy = fx * fx * (3 - 2 * fx), fy * fy * (3 - 2 * fy)
    y1 = np.minimum(y0 + 1, gy - 1)
    a = g[y0][:, x0] * (1 - fx) + g[y0][:, (x0 + 1) % gx] * fx
    b = g[y1][:, x0] * (1 - fx) + g[y1][:, (x0 + 1) % gx] * fx
    return a * (1 - fy)[:, None] + b * fy[:, None]


def relief(height, strength=1.0):
    """Éclairage d'un relief, lumière en haut à gauche."""
    dx = np.roll(height, -1, 1) - np.roll(height, 1, 1)
    dy = np.gradient(height, axis=0) * 2
    return np.clip(1 - (dx + dy) * strength, 0.45, 1.5)


def save(name, rgb):
    Image.fromarray(np.clip(rgb, 0, 255).astype(np.uint8)).quantize(96, method=Image.Quantize.MEDIANCUT, dither=0).convert("RGB").save(OUT / f"{name}.png")


def color(hexa):
    return np.array([int(hexa[i:i + 2], 16) for i in (0, 2, 4)], float)


def limestone(rng, base="d8c7a0"):
    n = smooth(rng, 32, 24) * 0.6 + smooth(rng, 8, 6) * 0.4
    return color(base) * (0.9 + 0.2 * n)[..., None] + rng.normal(0, 2.5, (H, W, 1))


def rock(k):
    rng = np.random.default_rng(10 + k)
    bed = smooth(rng, 64, 16) * 0.7 + smooth(rng, 16, 5) * 0.3
    h = bed * 7 + smooth(rng, 8, 8) * 4
    im = Image.new("L", (W, H))
    d = ImageDraw.Draw(im)
    for _ in range(70):  # coups de pic, tous du même geste
        x, y, l = rng.integers(0, W), rng.integers(0, H), rng.integers(7, 17)
        for ox in (-W, 0, W):
            d.line((x + ox, y, x + ox - l * 0.45, y + l), fill=int(rng.integers(110, 255)), width=2)
    h = h - np.asarray(im.filter(ImageFilter.GaussianBlur(0.8)), float) / 255 * 2.2
    col = color("a98658") * (0.78 + 0.4 * bed)[..., None]
    save(f"roche_{k}", col * relief(h, 0.17)[..., None])


def ashlar(k):
    """Calcaire dressé, en assises régulières."""
    rng = np.random.default_rng(30 + k)
    col, h = limestone(rng), np.zeros((H, W))
    for r in range(6):
        y0 = r * 32
        shift = 32 if (r + k) % 2 else 0
        for c in range(-1, 3):
            x0 = c * 64 + shift
            xs = np.arange(max(0, x0), min(W, x0 + 64))
            if len(xs):
                col[y0:y0 + 32, xs] *= rng.uniform(0.94, 1.05) if 0 <= x0 <= 64 else 1.0
        h[y0:y0 + 2] -= 2
        for c in range(2):
            x = (c * 64 + shift) % W
            h[y0:y0 + 32, x:x + 2] -= 2
    save(f"calcaire_{k}", col * relief(h, 0.13)[..., None])


def tiles(col, h, rng, y0, y1, th=9, tw=16):
    """Rangs de carreaux bombés de faïence, sertis dans le calcaire."""
    glaze = [color(c) for c in ("1f7f86", "2b9399", "36a39f", "1b6f7d", "4db3a4", "2a8a9a")]
    r = 0
    for y in range(y0, y1 - th + 1, th + 2):
        off = (r % 2) * (tw // 2 + 1)
        for c in range(W // tw + 1):
            x = c * tw + off
            g = glaze[rng.integers(0, 6)] * rng.uniform(0.88, 1.1)
            lost = rng.random() < 0.012
            for j in range(th):
                for i in range(tw - 2):
                    v = 1 - ((j - th / 2 + 0.5) / (th / 2)) ** 2
                    p, q = (x + i) % W, y + j
                    if lost:
                        h[q, p] -= 1.5
                        continue
                    col[q, p] = g * (0.72 + 0.42 * v) + (70 if 1 <= j <= 2 and 2 <= i <= 8 else 0)
        r += 1


def faience(k):
    rng = np.random.default_rng(50 + k)
    col, h = limestone(rng, "e2d5b4"), np.zeros((H, W))
    top = 30
    if k == 1:
        # Arceaux portés par des piliers djed, au-dessus des nattes.
        top = 72
        im = Image.new("L", (W * 4, H * 4))
        d = ImageDraw.Draw(im)
        for c in range(4):
            cx = (c * 32 + 16) * 4
            d.rectangle((cx - 14, 130, cx + 14, 276), fill=255)
            for t in range(4):
                d.rectangle((cx - 36, 136 + t * 18, cx + 36, 146 + t * 18), fill=255)
            d.rectangle((cx - 30, 262, cx + 30, 280), fill=255)
        m = np.asarray(im.resize((W, H), Image.LANCZOS), float) / 255
        blue = color("23838c") * (0.9 + 0.2 * smooth(rng, 16, 8))[..., None]
        panel = np.zeros((H, W)); panel[31:70] = 1
        col = np.where(panel[..., None] > 0, blue * (1 - m[..., None]) + col * m[..., None], col)
        h += m * 2 * panel
    # Corniche et bandeaux de calcaire à cordelettes.
    for y in (4, 9, 14, 24, 28):
        h[y:y + 2] += 1.6
    col[17:23] = color("b4472e") * 0.95
    for x in range(0, W, 16):
        col[18:22, x + 4:x + 12] = color("e3b04b")
    for a, b in ((top, 118), (128, 172)):
        tiles(col, h, rng, a + 1, b)
    for y in (119, 124, 174, 180):
        h[y:y + 2] += 1.6
    col[182:] *= 0.72
    save(f"faience_{k}", col * relief(h, 0.12)[..., None])


def king(d, s):
    """Djéser courant la fête-Sed, en à-plat ; (0, 0) = pied d'appui, s = échelle."""
    def poly(*p): d.polygon([(x * s + ox, y * s + oy) for x, y in p], fill=255)
    def ball(x, y, r): d.ellipse(((x - r) * s + ox, (y - r) * s + oy, (x + r) * s + ox, (y + r) * s + oy), fill=255)
    ox, oy = W * 2, 163 * 4
    # Jambes en pleine course, pied arrière levé.
    poly((-5, -38), (4, -38), (14, -20), (12, -2), (19, 0), (6, 0), (7, -19), (-2, -30))
    poly((-7, -38), (2, -38), (-6, -21), (-18, -9), (-21, -2), (-25, -5), (-20, -14), (-11, -24))
    poly((-8, -47), (5, -47), (9, -33), (-10, -33))            # pagne court
    poly((5, -45), (12, -32), (8, -32))
    poly((-5, -47), (4, -47), (11, -66), (-11, -66))           # torse de face
    poly((-10, -66), (-16, -56), (-9, -47), (-7, -50), (-12, -56), (-7, -63))    # bras au flanc
    poly((9, -66), (18, -58), (25, -66), (27, -64), (18, -53), (7, -61))          # bras tendu
    poly((24, -80), (26, -80), (28, -58), (26, -58)); poly((26, -80), (32, -72), (30, -71), (25, -77))  # flagellum
    poly((-2, -66), (3, -66), (3, -71), (-2, -71))
    ball(1, -74, 5); poly((4, -76), (9, -73), (4, -71))
    poly((3, -70), (6, -70), (6, -64), (4, -64))               # barbe
    poly((-6, -75), (6, -78), (4, -88), (2, -96), (-1, -98), (-4, -95), (-5, -86))     # couronne blanche
    ball(-1, -98, 2.6)


def stela(k):
    """Fausse porte : embrasures emboîtées et relief du roi."""
    rng = np.random.default_rng(70 + k)
    col, h = limestone(rng, "e6dabb"), np.zeros((H, W))
    for i, (m, t) in enumerate(((10, 18), (17, 27), (24, 36))):
        h[t:178, m:W - m] -= 2.6
        col[t:178, m:W - m] *= 0.965
    im = Image.new("L", (W * 4, H * 4))
    d = ImageDraw.Draw(im)
    king(d, 4 * 1.12)
    d.rectangle((30 * 4, 164 * 4, 98 * 4, 166 * 4), fill=255)
    # Colonnes de signes devant et derrière le roi.
    for x0, y0, n in ((28, 42, 5), (92, 40, 2), (28, 100, 4)):
        for i in range(n):
            x, y, g = (x0 + 1) * 4, (y0 + i * 11) * 4, (i * 3 + x0 + k) % 5
            if g == 0: d.ellipse((x + 4, y, x + 26, y + 22), outline=255, width=6)
            elif g == 1:
                for z in range(2): d.line([(x + j * 7, y + 6 + z * 12 + (j % 2) * 6) for j in range(5)], fill=255, width=5)
            elif g == 2: d.rectangle((x + 12, y, x + 18, y + 32), fill=255); d.polygon([(x + 18, y), (x + 30, y + 8), (x + 18, y + 14)], fill=255)
            elif g == 3: d.polygon([(x, y + 26), (x + 8, y + 8), (x + 20, y + 4), (x + 28, y + 12), (x + 18, y + 26)], fill=255)
            else: d.rectangle((x + 2, y + 10, x + 28, y + 17), fill=255); d.rectangle((x + 12, y, x + 18, y + 30), fill=255)
    m = np.asarray(im.resize((W, H), Image.LANCZOS).filter(ImageFilter.GaussianBlur(0.7)), float) / 255
    if k == 1:  # la seconde stèle regarde la première
        m = m[:, ::-1]
    h += m * 5.5
    col = col * (1 - 0.10 * m[..., None]) + color("c98a5a") * 0.10 * m[..., None]
    # Montants de faïence de part et d'autre.
    for x in list(range(0, 9)) + list(range(W - 9, W)):
        col[18:178, x] = color("2b9399") * (0.8 + 0.25 * ((np.arange(160) % 10) / 10))[:, None]
    for y in range(18, 178, 10):
        col[y:y + 2, :9] = col[y:y + 2, W - 9:] = color("d9c8a2")
    for y in (4, 10): h[y:y + 3] += 1.6
    col[178:] *= 0.75
    save(f"stele_{k}", col * relief(h, 0.105)[..., None])


def granite():
    rng = np.random.default_rng(90)
    n = rng.random((H, W))
    col = color("b06a58") * (0.86 + 0.24 * smooth(rng, 16, 16))[..., None]
    blur = np.asarray(Image.fromarray((n * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(1.1)), float)
    col[blur > 146] = color("d79c86")
    col[blur < 108] = color("4d3533")
    h = np.zeros((H, W))
    for y in (0, 64, 128): h[y:y + 2] -= 3
    for r in range(3): h[r * 64:r * 64 + 64, (r % 2) * 64:(r % 2) * 64 + 2] -= 3
    save("granit", col * relief(h, 0.12)[..., None])


if __name__ == "__main__":
    OUT.mkdir(parents=True, exist_ok=True)
    for k in range(3): rock(k)
    for k in range(2): ashlar(k); faience(k); stela(k)
    granite()
