"""Constructions des abords dessinées par calcul, au même éclairage que les blocs : mastabas, baraquements, murs de brique.

Appelé par assembler.py. Tout est exprimé en mètres : x vers le bas à droite, y vers le bas à gauche, z vers le haut,
comme sur le chantier (un losange de 10 m y fait 128 × 64 px). La face sud (à gauche) est claire, la face est (à droite) sombre.
"""
import numpy as np
from PIL import Image

# Pixels du jeu par mètre à zoom 1 : 6,4 le long d'un axe au sol (projeté en x), 3,2 (en y), 7,84 en hauteur.
GX, GY, GZ = 6.4, 3.2, 7.84
INK = np.array([74, 46, 32.])


def noise(shape, seed, cell=3):
    rng = np.random.default_rng(seed)
    h, w = shape
    coarse = rng.uniform(-1, 1, (h // cell + 2, w // cell + 2))
    return np.repeat(np.repeat(coarse, cell, 0), cell, 1)[:h, :w] * .6 + rng.uniform(-1, 1, shape) * .4


def solid(lx, ly, h, density, top, side, batter=0., seed=1):
    """Massif lx × ly × h (mètres), « density » fois plus fin que le jeu. top(x, y) et side(u, z, est) rendent des teintes.

    Renvoie l'image et le point d'appui, au centre de la base."""
    k = density
    pad = 6
    w = int((lx + ly) * GX * k) + pad * 2
    hh = int((lx + ly) * GY * k + h * GZ * k) + pad * 2
    ox, oy = ly * GX * k + pad, h * GZ * k + pad  # projection du coin nord (0, 0, 0)
    py, px = np.mgrid[0:hh, 0:w] + .5
    out = np.zeros((hh, w, 4), np.float64)
    grain = noise((hh, w), seed)

    def plane(z):
        a, b = (px - ox) / (GX * k), (py - oy + z * GZ * k) / (GY * k)
        return (a + b) / 2, (b - a) / 2

    def put(mask, col):
        out[mask, :3] = col[mask] * (1 + grain[mask, None] * .045)
        out[mask, 3] = 255

    # Faces en fruit : on cherche la hauteur où le rayon rencontre le plan de la paroi.
    for east in (False, True):
        # paroi sud : y = ly - batter z ; paroi est : x = lx - batter z
        a, b = (px - ox) / (GX * k), (py - oy) / (GY * k)
        r = GZ / GY  # b gagne r par mètre de hauteur
        if east:   # x = (a + b + r z) / 2 = lx - batter z
            z = (2 * lx - a - b) / (r + 2 * batter)
            u = (b + r * z - a) / 2
            inside = (u >= batter * z) & (u <= ly - batter * z)
        else:      # y = (b + r z - a) / 2 = ly - batter z
            z = (2 * ly + a - b) / (r + 2 * batter)
            u = (a + b + r * z) / 2
            inside = (u >= batter * z) & (u <= lx - batter * z)
        inside &= (z >= 0) & (z <= h)
        put(inside, side(u, z, east))
    x, y = plane(h)
    m = batter * h
    put((x >= m) & (x <= lx - m) & (y >= m) & (y <= ly - m), top(x, y))
    # Arêtes sombres, comme les autres dessins.
    solid_ = out[..., 3] > 0
    edge = solid_ & ~(np.roll(solid_, 1, 0) & np.roll(solid_, -1, 0) & np.roll(solid_, 1, 1) & np.roll(solid_, -1, 1))
    out[edge, :3] = out[edge, :3] * .35 + INK * .65
    im = Image.fromarray(out.clip(0, 255).astype("uint8"), "RGBA")
    return im, int(ox + (lx - ly) / 2 * GX * k), int(oy + (lx + ly) / 2 * GY * k)


def rgb(*c):
    return np.array(c, float)


def paint(shape, base):
    return np.broadcast_to(base, (*shape, 3)).copy()


def brick_mastaba():
    """Mastaba archaïque de brique crue, façade à redans autrefois blanchie (Saqqarah, Ire et IIe dynasties)."""
    lx, ly, h = 15, 32, 4.5

    def top(x, y):
        c = paint(x.shape, rgb(204, 170, 122))
        c[(np.minimum(np.minimum(x - .5, lx - .5 - x), np.minimum(y - .5, ly - .5 - y)) < .7)] = rgb(222, 196, 152)
        return c

    def side(u, z, east):
        c = paint(u.shape, rgb(226, 203, 164))
        t = u % 3.0
        niche = (t > 1.7) & (z > .5) & (z < 3.9)
        c[niche] = rgb(176, 138, 98)
        c[niche & (t > 2.15) & (t < 2.6)] = rgb(128, 88, 62)
        c[(t < 1.7) & (np.abs(t % .57 - .28) < .06) & (z > .5) & (z < 3.7)] = rgb(196, 168, 128)
        c[z < .5] = rgb(178, 128, 88)
        c[(z > 4.0) & (z < 4.12)] = rgb(180, 146, 104)
        # l'enduit tombé laisse voir la brique
        gone = np.sin(u * 1.7 + 1) * np.sin(z * 2.1 + u * .35) > .72
        rows = (np.abs((z / .24) % 1 - .5) > .36) | (np.abs((u / .55 + np.floor(z / .24) * .5) % 1 - .5) > .42)
        c[gone] = np.where(rows[gone][:, None], rgb(140, 92, 62), rgb(182, 126, 84))
        return c * (.70 if east else 1)

    return solid(lx, ly, h, 1.8, top, side, .06, 3)


def stone_mastaba(done):
    """Mastaba de pierre du plateau de Gizeh : noyau en gradins de moellons, ou revêtement achevé."""
    lx, ly, h = 11, 24, 4.6

    def top(x, y):
        c = paint(x.shape, rgb(214, 190, 146) if not done else rgb(232, 216, 180))
        pit = (np.abs(x - lx / 2) < 1.1) & (np.abs(y - ly * .36) < 1.1)
        c[pit] = rgb(84, 58, 44)
        if not done:
            c[(np.sin(x * 5) * np.sin(y * 4.3) > .8)] = rgb(188, 160, 116)
        return c

    def side(u, z, east):
        c = paint(u.shape, rgb(236, 222, 190) if done else rgb(218, 194, 150))
        course = .92 if not done else .77
        row = np.floor(z / course)
        joint = (z % course < .09) | (np.abs((u / 1.5 + row * .47) % 1) < .055)
        tone = np.sin(row * 7.1 + np.floor(u / 1.5 + row * .47) * 3.7)
        c *= (1 + tone * (.02 if done else .06))[..., None]
        c[joint] = rgb(204, 184, 146) if done else rgb(150, 118, 82)
        if done and not east:
            pass
        if done and east:  # fausse porte et chapelle, à l'est
            door = (np.abs(u - ly * .68) < .55) & (z < 2.4)
            c[(np.abs(u - ly * .68) < 1.1) & (z < 3)] = rgb(214, 192, 150)
            c[door] = rgb(96, 66, 50)
        return c * (.72 if east else 1)

    return solid(lx, ly, h, 1.8, top, side, .11, 5 + done)


def barracks():
    """Rang de galeries-dortoirs : longues, étroites, une porte au bout de chacune (d'après Heit el-Ghourab)."""
    unit, n = 4.6, 5
    lx, ly, h = unit * n, 34, 2.9

    def top(x, y):
        c = paint(x.shape, rgb(208, 174, 124))
        t = x % unit
        reed = (y < ly * .42)
        c[reed] = rgb(196, 160, 92)
        c[reed & ((y * 3) % 1 < .3)] = rgb(166, 128, 68)
        porch = (y > ly * .46) & (y < ly * .72) & (t > .6)
        c[porch] = rgb(150, 112, 78)                       # cour ouverte, à l'ombre
        c[porch & (np.abs(y % 2.2 - 1.1) < .22) & (np.abs(t - 2.6) < .3)] = rgb(232, 206, 160)  # poteaux
        c[(t < .5)] = rgb(226, 198, 150)
        c[(np.abs(y - ly * .44) < .3) | (np.abs(y - ly * .74) < .3) | (y < .5) | (y > ly - .5) | (x > lx - .5)] = rgb(226, 198, 150)
        return c

    def side(u, z, east):
        c = paint(u.shape, rgb(218, 186, 138))
        c[z < .35] = rgb(178, 134, 92)
        if not east:
            t = u % unit
            c[(np.abs(t - unit / 2) < .75) & (z < 2.25)] = rgb(196, 160, 112)
            c[(np.abs(t - unit / 2) < .48) & (z < 1.95)] = rgb(80, 52, 40)
        c[np.sin(u * 2.3) * np.sin(z * 3 + u) > .86] = rgb(192, 150, 102)
        return c * (.70 if east else 1)

    return solid(lx, ly, h, 1.8, top, side, 0, 9)


def wall():
    """Dix mètres de mur de brique crue le long de x ; retourné, il court le long de y."""
    lx, ly, h = 10, .8, 1.7

    def top(x, y):
        return paint(x.shape, rgb(222, 188, 138))

    def side(u, z, east):
        row = np.floor(z / .24)
        c = paint(u.shape, rgb(198, 150, 102))
        c[(z % .24 < .06) | (np.abs((u / .55 + row * .5) % 1) < .12)] = rgb(160, 112, 74)
        c[z > 1.45] = rgb(214, 176, 126)
        return c * (.72 if east else 1)

    return solid(lx, ly, h, 2.2, top, side, 0, 13)


def all_sprites():
    """(nom, image, point d'appui) de chaque construction."""
    yield "mastaba_brique", *brick_mastaba()
    yield "mastaba_pierre_noyau", *stone_mastaba(0)
    yield "mastaba_pierre", *stone_mastaba(1)
    yield "baraquement", *barracks()
    yield "mur_brique", *wall()
