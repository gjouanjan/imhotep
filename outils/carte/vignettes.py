"""Vignettes de la carte, découpées dans les planches Gemini de outils/carte/planches/ (éléments sur fond magenta).

Chaque élément est détouré, réduit au double de la résolution de la carte (affiché à l'échelle 1/2 en jeu),
ramené à une palette courte et cerné d'encre.
"""
from functools import lru_cache
from pathlib import Path

import numpy as np
from PIL import Image
from scipy import ndimage

PLANCHES = Path(__file__).resolve().parent / "planches"
DENSITE = 2                      # pixels de vignette par pixel de carte
L, H = 128, 128                  # taille d'une case de l'atlas
CX, BAS = 64, 92                 # point posé sur le site
LB, HB = 88, 72                  # case du bateau
LR, HR = 56, 56                  # case d'un repère
ENCRE = (28, 20, 18, 255)

# planche, colonnes, lignes, puis dans l'ordre de lecture : nom, largeur sur la carte, bas du dessin sous le point posé
SITES = [
    ("1_pyramides", 3, 2, [("degres", 60, 16), ("gizeh", 63, 16), ("rhomboidale", 58, 16), ("meidoum", 62, 17), ("pyramide_brique", 54, 14), ("pyramide_ruine", 50, 15)]),
    ("2_temples", 3, 2, [("temple", 56, 15), ("louxor", 58, 15), ("karnak", 62, 17), ("temple_colonnes", 51, 14), ("temple_hathor", 54, 14), ("philae", 60, 16)]),
    ("3_falaises", 3, 2, [("vallee_rois", 48, 4), ("deir_el_bahari", 56, 5), ("tombe_rupestre", 40, 4), ("abou_simbel", 56, 5), ("colosses", 33, 4), ("temple_solaire", 54, 15)]),
    ("4_villes", 2, 2, [("ville", 62, 16), ("enceinte", 56, 15), ("village", 60, 16), ("oasis", 62, 16)]),
]
REPERES = ["calcaire", "port", "cuivre", "albatre", "pierre_noire", "gres", "granite"]
# nom, largeur sur la carte, position (pixels de la carte, centre du dessin), socle : matière à effacer, ou flaque à arrondir
DECORS = [
    ("boussole", 150, (285, 985), None), ("hippopotame", 44, (1262, 1500), "flaque"), ("crocodile", 50, (1150, 1545), "sable"), ("caravane", 72, (640, 1085), None),
    ("navire", 74, (720, 130), "eau"), ("dauphin", 56, (1590, 850), "flaque"), ("oryx", 46, (380, 640), "sable"), ("faucon", 64, (1395, 330), None),
]


@lru_cache
def planche(nom):
    """Planche détourée : RGB débarrassé du reflet magenta, et opacité de 0 à 1."""
    a = np.asarray(Image.open(PLANCHES / f"{nom}.png").convert("RGB")).astype(np.float32)
    magenta = np.minimum(a[..., 0], a[..., 2]) - a[..., 1]
    alpha = 1 - np.clip((magenta - 30) / 190, 0, 1)
    fond = np.array([255, 0, 255], np.float32)
    rgb = (a - (1 - alpha[..., None]) * fond) / np.maximum(alpha[..., None], .05)
    rgb = np.clip(rgb, 0, 255)
    bord = ndimage.binary_dilation(alpha < .9, iterations=3)         # liseré rose restant le long des contours
    exces = np.clip(np.minimum(rgb[..., 0], rgb[..., 2]) - rgb[..., 1], 0, None) * bord
    rgb[..., 0] -= exces; rgb[..., 2] -= exces
    return rgb, alpha


def case(nom, colonnes, lignes, i):
    rgb, alpha = planche(nom); h, w = alpha.shape; x, y = i % colonnes, i // colonnes
    zone = np.s_[y * h // lignes:(y + 1) * h // lignes, x * w // colonnes:(x + 1) * w // colonnes]
    return rgb[zone], alpha[zone]


def cadrage(alpha):
    ys, xs = np.nonzero(alpha > .5); return xs.min(), ys.min(), xs.max() + 1, ys.max() + 1


def reduire(rgb, alpha, boite, largeur, couleurs=40, trait_jusqu=1.0):
    """Réduit la boîte à la largeur voulue (en pixels de vignette), bords francs, palette courte, trait d'encre (jusqu'à une fraction de la hauteur)."""
    x0, y0, x1, y1 = boite; k = largeur / (x1 - x0); taille = (largeur, max(1, round((y1 - y0) * k)))
    def r(c): return np.asarray(Image.fromarray(c.astype(np.float32)).resize(taille, Image.LANCZOS, box=(x0, y0, x1, y1)))
    a = r(alpha); m = a > .5
    c = np.stack([r(rgb[..., i] * alpha) for i in range(3)], -1) / np.maximum(a, .05)[..., None]
    c = np.clip(c, 0, 255).astype(np.uint8); c[~m] = c[m].mean(0)
    c = np.asarray(Image.fromarray(c).quantize(couleurs, Image.MEDIANCUT, kmeans=3, dither=Image.Dither.NONE).convert("RGB"))
    im = np.zeros((taille[1] + 2, taille[0] + 2, 4), np.uint8)
    im[1:-1, 1:-1][m] = np.dstack([c, np.full(m.shape, 255, np.uint8)])[m]
    plein = im[..., 3] > 0; trait = ndimage.binary_dilation(plein) & ~plein; trait[round(im.shape[0] * trait_jusqu):] = False
    im[trait] = ENCRE
    return Image.fromarray(im)


def poser(im, l, h, x, y):
    """Place le dessin dans une case l x h, son milieu en x, son bas en y ; s'arrête s'il déborde."""
    gx, gy = round(x - im.width / 2), round(y - im.height)
    assert gx >= 0 and gy >= 0 and gx + im.width <= l and gy + im.height <= h, f"dessin trop grand : {im.size} en {gx, gy} dans {l, h}"
    c = Image.new("RGBA", (l, h)); c.paste(im, (gx, gy)); return c


def sites():
    d = {}
    for nom, colonnes, lignes, elements in SITES:
        for i, (cle, largeur, bas) in enumerate(elements):
            rgb, alpha = case(nom, colonnes, lignes, i)
            d[cle] = poser(reduire(rgb, alpha, cadrage(alpha), largeur * DENSITE - 2), L, H, CX, BAS + bas * DENSITE)
    return d


def bateaux():
    """Cinq images au même cadrage : à quai voile ferlée, puis quatre temps de navigation."""
    cases = [case("5_bateau", 5, 1, i) for i in range(5)]
    boites = [cadrage(a) for _, a in cases]
    l, haut, bas = max(b[2] - b[0] for b in boites), min(b[1] for b in boites), max(b[3] for b in boites)
    return [poser(reduire(rgb, a, (b[0], haut, b[0] + l, bas), LB - 4), LB, HB, LB / 2, HB - 2) for (rgb, a), b in zip(cases, boites)]


def reperes():
    r = []
    for i in range(len(REPERES)):
        rgb, alpha = case("6_carrieres", 4, 2, i); r.append(poser(reduire(rgb, alpha, cadrage(alpha), 48, 24), LR, HR, LR / 2, HR - 2))
    return r


def sans_socle(rgb, alpha, matiere):
    """Efface l'eau ou le sable qui touche le bord du dessin : l'animal se pose alors directement sur la carte."""
    r, v, b = rgb[..., 0], rgb[..., 1], rgb[..., 2]
    if matiere == "eau": socle = (b > r + 18) & (b > 60)
    else: socle = (r > 150) & (r - b > 38) & (r - b < 125) & (v > 105)
    vide = alpha < .5
    n, _ = ndimage.label(socle | vide)
    dehors = np.isin(n, np.unique(n[vide])) & (n > 0)
    reste = ndimage.binary_opening(~dehors, iterations=1)
    n, nb = ndimage.label(ndimage.binary_dilation(reste, iterations=2))
    aires = ndimage.sum(reste, n, range(1, nb + 1)); garde = np.isin(n, [i + 1 for i, s in enumerate(aires) if s > max(aires) * .06]) & reste
    return np.where(garde, alpha, 0)


def arrondir_flaque(alpha):
    """Taille en ellipse le losange d'eau sous l'animal."""
    x0, _, x1, y1 = cadrage(alpha); yy, xx = np.mgrid[0:alpha.shape[0], 0:alpha.shape[1]]
    rx, ry = (x1 - x0) * .40, (x1 - x0) * .19; cx, cy = (x0 + x1) / 2, y1 - (x1 - x0) * .25
    dx, dy = np.abs(xx - cx) / rx, np.clip((yy - cy) / ry, 0, None)
    return np.where((yy < cy - ry) | (dx ** 2 + dy ** 2 < 1), alpha, 0)


def decors():
    d = {}
    for i, (cle, largeur, _, matiere) in enumerate(DECORS):
        rgb, alpha = case("7_decors", 4, 2, i)
        if matiere == "flaque": alpha = arrondir_flaque(alpha)
        elif matiere: alpha = sans_socle(rgb, alpha, matiere)
        d[cle] = reduire(rgb, alpha, cadrage(alpha), largeur * DENSITE, 48, .55 if matiere == "flaque" else 1.0)
    return d
