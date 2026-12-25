"""La tête du Sphinx d'après le rendu peint de Guillaume (tête au némès bleu et or, échafaudages au poitrail).

L'image reste dans le dépôt privé imhotep-images (inspiration/rendus/sphinx_etape_peinture.jpg) : on ne garde ici que la tête, détourée.
Le chemin se donne par la variable IMHOTEP_IMAGES. Elle regarde vers la gauche ; dans le jeu le Sphinx regarde vers la droite : on la retourne.
L'échelle est celle du vrai Sphinx : le sommet à 20,2 m, une coiffe large de dix mètres.
"""
import os
import numpy as np
from PIL import Image, ImageDraw
from scipy.ndimage import binary_dilation, distance_transform_edt, gaussian_filter, map_coordinates

ICI = os.path.dirname(os.path.abspath(__file__))
SOURCE = os.path.join(os.environ.get("IMHOTEP_IMAGES", os.path.join(ICI, "..", "..", "..", "imhotep-images")), "inspiration", "rendus", "sphinx_etape_peinture.jpg")
CADRE = (505, 95, 760, 385)               # la tête dans l'image
H = lambda h: np.array([int(h[i:i + 2], 16) for i in (0, 2, 4)], np.float32) / 255
K = 4.2                                   # pixels du monde par pixel de l'image
AXE, SOMMET = (633, 660.0), (106, -1312.0)  # colonne et ligne de l'image, et leur place à l'écran
PIERRE = ["553218", "96693a", "c4995c", "e0bd80", "f3d9a0", "fff0c4"]

TOUR = [(569, 124.5), (580, 119), (590, 113.5), (600, 110), (610, 107), (620, 106), (656, 106), (667, 111), (680, 118), (690, 126), (700, 136), (709, 151), (717, 166),
        (725, 183), (731, 199), (735, 213), (738, 228), (740, 240), (740, 251), (737, 262), (730, 273), (722, 281), (708, 287), (695, 293), (684, 301), (676, 311),
        (670, 321), (665, 331), (660, 343), (655, 355), (648, 367), (640, 373.5), (628, 376), (616, 374), (611.5, 371), (613, 362), (617, 350), (621, 335), (625, 322),
        (629, 310), (612, 313.5), (597, 311), (566, 311), (562, 325), (556, 345), (553, 352), (548, 352.5), (540, 348), (534.5, 339), (531.5, 328), (531.5, 315),
        (534, 300), (538, 285), (540, 270), (540.5, 255), (538, 245), (534, 238), (528, 230), (527, 224), (530, 213), (537, 197), (545, 178), (553, 158), (559, 145), (565, 133)]
BARBE = [(571, 268.5), (580, 272), (590, 273), (604, 274.5), (601, 290), (595.5, 310), (591, 325), (585, 338), (576, 343.5), (563, 341.5), (558.5, 335), (560, 328), (566, 312), (570, 290)]
OEILS = [[(559, 194), (567, 193), (574, 198), (579, 206), (572, 209), (564, 207), (560, 203)], [(594, 211), (600, 204), (607, 202), (615, 205), (622, 210), (638, 214), (638, 217), (625, 215), (617, 217), (606, 217), (599, 214)]]
SOURCILS = [[(559, 183), (569, 182), (577, 188), (579, 193), (575, 193), (569, 188), (559, 189)], [(593, 194), (600, 191), (613, 191), (621, 196), (630, 203), (639, 206), (638, 209), (628, 208), (618, 201), (610, 196), (597, 198)]]


def masque(*polygones):
    x0, y0, x1, y1 = CADRE
    im = Image.new("L", ((x1 - x0) * 8, (y1 - y0) * 8), 0)
    for p in polygones:
        ImageDraw.Draw(im).polygon([((x - x0 + .5) * 8, (y - y0 + .5) * 8) for x, y in p], fill=255)
    return np.asarray(im.resize((x1 - x0, y1 - y0), Image.BOX), np.float32) / 255


def clarte(c):
    return c @ np.array([.35, .5, .15], np.float32)


def tete(peint, barbe):
    """Couleur et transparence de la tête, dans le cadre de l'image."""
    im = np.asarray(Image.open(SOURCE).convert("RGB").crop(CADRE), np.float32) / 255
    y, x = np.mgrid[CADRE[1]:CADRE[3], CADRE[0]:CADRE[2]].astype(np.float32)
    a, b = masque(TOUR), masque(BARBE)
    c = im.copy()
    if barbe:
        a = np.maximum(a, b)
    else:
        # Sous la barbe, le cou : l'ombre du menton, puis la peau.
        cote = im[:, 606 - CADRE[0]:616 - CADRE[0]].mean(1)          # le ton du cou, juste à côté, ligne par ligne
        cou = np.repeat(gaussian_filter(cote, (1.5, 0))[:, None], c.shape[1], 1)
        cou = cou * (1 - .22 * np.exp(-np.maximum(0, y - 273) / 5) + .10 * np.clip((585 - x) / 14, -.4, 1))[..., None]
        k = binary_dilation(b > .02, iterations=2) & (y > 273 + .02 * (x - 570)) & (x < 606) & (x > 569.5 - .12 * np.maximum(0, y - 285))
        c = np.where(k[..., None], cou, c)
        trait = k & (np.abs(x - (569.8 - .16 * np.maximum(0, y - 285))) < .9)
        c = np.where(trait[..., None], H("3a1a12"), c)
    # Un trait brun, franc, tout autour : il remplace le contour du rendu, taché par le fond.
    dedans = distance_transform_edt(a > .5)
    bord = np.clip(1.9 - dedans, 0, 1) * ((y < 309) | (x < 562) | (x > 628) | (barbe and True))
    c = c * (1 - bord[..., None]) + H("2e1610") * bord[..., None]
    if peint:
        return c, a
    # La pierre nue : même modelé, sans les couleurs. Chaque peinture est ramenée à la clarté du calcaire ; les raies deviennent des sillons.
    l = clarte(c)
    noir = 1 - np.clip((l - .16) / .12, 0, 1)
    bleu = np.clip((c[..., 2] - c[..., 0] + .02) / .10, 0, 1)
    jaune = np.clip((c[..., 1] - c[..., 2] - .20) / .10, 0, 1) * np.clip((c[..., 1] / np.maximum(c[..., 0], .05) - .60) / .08, 0, 1) * (1 - bleu)
    peau = 1 - np.maximum(bleu, jaune)
    t = bleu * np.maximum(.44, .62 + .9 * (l - .37)) + jaune * (.80 + .75 * (l - .66)) + peau * (.74 + 1.05 * (l - .42))
    for p in OEILS + SOURCILS:
        q = np.clip(masque(p) * 1.5, 0, 1)
        t = t * (1 - q) + q * (.80 if p in OEILS else .84)
        noir = noir * (1 - q)
        bas = np.roll(q, 1, 0); haut = np.clip(q - bas, 0, 1)         # la paupière, le sourcil : une arête et son ombre
        t = t - .42 * haut - .20 * np.clip(bas - q, 0, 1)
    t = t * (1 - noir) + .08 * noir
    return pierre(t), a


def pierre(l):
    p = np.stack([H(t) for t in PIERRE])
    t = np.clip(l, 0, .9999) * (len(p) - 1)
    k = t.astype(int)
    f = (t - k)[..., None]
    return p[k] * (1 - f) + p[k + 1] * f


def pose(x0, y0, w, h, pas, peint, barbe):
    """La tête dans une image du jeu, qui commence en (x0, y0) avec « pas » pixels du monde par pixel."""
    c, a = tete(peint, barbe)
    j, i = np.mgrid[0:h, 0:w].astype(np.float32)
    u = AXE[0] - (x0 + (i + .5) * pas - AXE[1]) / K - CADRE[0]
    v = SOMMET[0] + (y0 + (j + .5) * pas - SOMMET[1]) / K - CADRE[1]
    s = max(0.0, pas / K - .8)
    lit = lambda q, o: map_coordinates(gaussian_filter(q, s * .5) if s else q, [v, u], order=o, mode="constant")
    # Les bords : la couleur de l'image déborde du masque, pour que rien du fond ne revienne.
    n = distance_transform_edt(a < .9, return_distances=False, return_indices=True)
    c = c[n[0], n[1]]
    rvb = np.stack([lit(c[..., k], 3) for k in range(3)], -1)
    return np.clip(rvb, 0, 1), np.clip((np.clip(lit(a, 1), 0, 1) - .25) / .5, 0, 1)
