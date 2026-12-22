"""Icônes de l'interface en jeu : détourées dans le rendu de Guillaume, ou dessinées dans le même style.

Usage : python3 outils/habillage/icones.py   (numpy, scipy, pillow)
Lit outils/habillage/rendu_chantier.jpeg, écrit game/assets/habillage/icones/<nom>.png.
"""
from math import cos, pi, sin
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter
from scipy import ndimage

ICI = Path(__file__).resolve().parent
SORTIE = ICI.parents[1] / "game/assets/habillage/icones"
CREME, SOMBRE = "#f3dcae", "#3a2110"

# Nom : rectangle dans le rendu (x0, y0, x1, y1).
DECOUPES = {
    "grain": (10, 9, 29, 27), "pain": (63, 10, 83, 26),
    "calcaire": (168, 9, 188, 26), "granit": (221, 9, 241, 26), "brique": (274, 9, 293, 26), "corde": (327, 9, 346, 27),
    "ouvriers": (382, 9, 401, 26),
    "construction": (22, 176, 64, 214), "logistique": (22, 241, 64, 279), "connaissances": (21, 371, 65, 405), "savoir": (26, 432, 62, 466),
    "jeux": (23, 507, 64, 540), "echafaudage": (356, 689, 373, 706), "ciseau": (356, 709, 374, 727),
}
PASTILLES = {"grain", "pain", "calcaire", "granit", "brique", "corde", "ouvriers"}  # posées sur un fond plus sombre
SEUILS = {"logistique": 15}
AGRANDI = 3


def detourer(im, boite, pastille=False, seuil=26):
    """Fond brun uni : ce qui s'en écarte est gardé, les creux enfermés aussi."""
    m = 0 if pastille else 2; x0, y0, x1, y1 = boite
    a = np.asarray(im.crop((x0 - m, y0 - m, x1 + m, y1 + m)).resize(((x1 - x0 + 2 * m) * AGRANDI, (y1 - y0 + 2 * m) * AGRANDI), Image.LANCZOS)).astype(np.float32)
    bord = np.concatenate([a[:4].reshape(-1, 3), a[-4:].reshape(-1, 3), a[:, :4].reshape(-1, 3), a[:, -4:].reshape(-1, 3)])
    fond = np.array([70, 42, 28]) if pastille else np.median(bord, 0)
    ecart = np.abs(a - fond).max(2)
    masque = ndimage.binary_closing(ecart > seuil, iterations=3)
    masque = ndimage.binary_fill_holes(masque)
    zones, n = ndimage.label(masque)
    tailles = ndimage.sum(masque, zones, range(1, n + 1))
    masque = np.isin(zones, [i + 1 for i, t in enumerate(tailles) if t > max(tailles) * .06])
    alpha = Image.fromarray((masque * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(1.1))
    r = Image.fromarray(a.clip(0, 255).astype(np.uint8)).filter(ImageFilter.UnsharpMask(3, 110, 2)).convert("RGBA")
    r.putalpha(alpha)
    return r.crop(alpha.getbbox())


def signe(nom, tracer):
    """Signe crème à ombre brune, 48 x 48, dessiné quatre fois plus grand."""
    n = 192; im = Image.new("L", (n, n)); tracer(ImageDraw.Draw(im), n)
    r = Image.new("RGBA", (n, n)); r.paste(Image.new("RGBA", (n, n), SOMBRE), (0, 8), im); r.paste(Image.new("RGBA", (n, n), CREME), (0, 0), im)
    r.resize((48, 48), Image.LANCZOS).save(SORTIE / f"{nom}.png")


def signes():
    P = lambda d, *p: d.polygon([(x * 1.92, y * 1.92) for x, y in p], fill=255)
    R = lambda d, x0, y0, x1, y1, v=255: d.rectangle((x0 * 1.92, y0 * 1.92, x1 * 1.92, y1 * 1.92), fill=v)
    C = lambda d, x, y, r, v=255: d.ellipse(((x - r) * 1.92, (y - r) * 1.92, (x + r) * 1.92, (y + r) * 1.92), fill=v)
    L = lambda d, l, *p: d.line([(x * 1.92, y * 1.92) for x, y in p], fill=255, width=int(l * 1.92), joint="curve")
    signe("lecture", lambda d, n: P(d, (24, 12), (84, 48), (24, 84)))
    signe("pause", lambda d, n: (R(d, 22, 14, 41, 82), R(d, 57, 14, 76, 82)))
    signe("lent", lambda d, n: (R(d, 14, 20, 25, 76), P(d, (82, 18), (34, 48), (82, 78))))
    signe("vite", lambda d, n: (P(d, (8, 20), (48, 48), (8, 76)), P(d, (50, 20), (92, 48), (50, 76))))
    signe("tres_vite", lambda d, n: (P(d, (4, 24), (32, 48), (4, 72)), P(d, (32, 24), (62, 48), (32, 72)), P(d, (62, 24), (94, 48), (62, 72))))

    def rouage(d, n):
        for k in range(8):
            a = k * pi / 4; u, v = cos(a), sin(a)
            P(d, *[(48 + u * r - v * w, 48 + v * r + u * w) for r, w in ((20, -10), (42, -7), (42, 7), (20, 10))])
        C(d, 48, 48, 30); C(d, 48, 48, 12, 0)
    signe("rouage", rouage)

    def calendrier(d, n):
        R(d, 12, 20, 84, 84); R(d, 19, 38, 77, 77, 0)
        for x in (28, 48, 68): R(d, x - 5, 8, x + 5, 26)
        for y in (48, 65):
            for x in (31, 48, 65): R(d, x - 5, y - 5, x + 5, y + 5)
    signe("calendrier", calendrier)

    def oeil(d, n):
        t = [(6 + 84 * i / 40, 48 - 30 * sin(pi * i / 40)) for i in range(41)]; b = [(6 + 84 * i / 40, 48 + 26 * sin(pi * i / 40)) for i in range(41)]
        L(d, 8, *t); L(d, 8, *b); C(d, 48, 47, 15); C(d, 48, 47, 6, 0)
    signe("oeil", oeil)
    signe("coupe", lambda d, n: (L(d, 7, (48, 12), (8, 82), (48, 82), (48, 12)), P(d, (48, 12), (88, 82), (48, 82))))
    signe("salles", lambda d, n: (L(d, 7, (10, 12), (10, 84), (86, 84), (86, 40), (46, 40), (46, 12), (10, 12)), R(d, 56, 54, 72, 70)))
    signe("ouvrir", lambda d, n: (P(d, (36, 14), (36, 82), (4, 82)), P(d, (60, 14), (60, 82), (92, 82))))
    signe("pyramide", lambda d, n: [P(d, (48 - 44 + 11 * k, 84 - 18 * k), (48 + 44 - 11 * k, 84 - 18 * k), (48 + 38 - 11 * k, 69 - 18 * k), (48 - 38 + 11 * k, 69 - 18 * k)) for k in range(4)])
    signe("bateau", lambda d, n: (P(d, (6, 62), (90, 62), (74, 84), (22, 84)), P(d, (44, 8), (44, 56), (14, 56)), P(d, (52, 16), (52, 56), (80, 56))))
    signe("plus", lambda d, n: (R(d, 39, 14, 57, 82), R(d, 14, 39, 82, 57)))
    signe("moins", lambda d, n: R(d, 14, 39, 82, 57))
    signe("liste", lambda d, n: [R(d, 12, y, 84, y + 11) for y in (18, 42, 66)])
    signe("sauver", lambda d, n: (P(d, (38, 10), (58, 10), (58, 42), (76, 42), (48, 68), (20, 42), (38, 42)), L(d, 9, (12, 62), (12, 84), (84, 84), (84, 62))))
    signe("carte", lambda d, n: (P(d, (8, 20), (34, 12), (34, 76), (8, 84)), P(d, (39, 12), (58, 20), (58, 84), (39, 76)), P(d, (63, 20), (88, 12), (88, 76), (63, 84))))
    signe("vallee", lambda d, n: (P(d, (4, 82), (34, 22), (52, 58), (62, 40), (92, 82)), R(d, 40, 66, 52, 82, 0)))


def tableaux():
    """Vignettes du panneau du bas : celle du rendu pour Djéser, une pyramide lisse pour Khéops."""
    dossier = SORTIE.parent / "tableaux"; dossier.mkdir(exist_ok=True)
    im = Image.open(ICI / "rendu_chantier.jpeg").convert("RGB").crop((267, 677, 345, 746))
    im.resize((234, 207), Image.LANCZOS).filter(ImageFilter.UnsharpMask(3, 110, 2)).save(dossier / "djeser.png")
    # Khéops : pyramide lisse, assise par assise.
    e = 3; im = Image.open(SORTIE.parent / "papyrus.png").convert("RGB").resize((234 * e, 207 * e)); d = ImageDraw.Draw(im); n = 26
    haut, gauche, avant, droite = (117, 26), (14, 138), (117, 188), (220, 138)
    m = lambda p, q, t: ((p[0] + (q[0] - p[0]) * t) * e, (p[1] + (q[1] - p[1]) * t) * e)
    for cote, clair in ((gauche, (226, 200, 150)), (droite, (172, 138, 94))):
        for k in range(n):
            t0, t1 = k / n, (k + 1) / n; v = 1 - .05 * (k % 2)
            d.polygon([m(haut, cote, t0), m(haut, avant, t0), m(haut, avant, t1), m(haut, cote, t1)], fill=tuple(int(c * v) for c in clair))
            d.line([m(haut, cote, t1), m(haut, avant, t1)], fill=tuple(int(c * .8) for c in clair), width=2)
    d.line([m(haut, haut, 0), m(gauche, gauche, 0), m(avant, avant, 0), m(droite, droite, 0), m(haut, haut, 0), m(avant, avant, 0)], fill="#5a3a20", width=2 * e, joint="curve")
    im.resize((234, 207), Image.LANCZOS).save(dossier / "kheops.png")


if __name__ == "__main__":
    SORTIE.mkdir(parents=True, exist_ok=True)
    rendu = Image.open(ICI / "rendu_chantier.jpeg").convert("RGB")
    for nom, boite in DECOUPES.items(): detourer(rendu, boite, nom in PASTILLES, SEUILS.get(nom, 26)).save(SORTIE / f"{nom}.png")
    # Calcaire fin de Tourah : le même bloc, plus blanc, pour le distinguer du calcaire local.
    bloc = Image.open(SORTIE / "calcaire.png").convert("RGBA")
    a = np.asarray(bloc).astype(np.float32)
    clair = a[..., :3].mean(axis=2, keepdims=True)
    a[..., :3] = np.clip(clair * 1.16 + 14 + (a[..., :3] - clair) * 0.25, 0, 255)
    local = np.asarray(bloc).astype(np.float32)
    local[..., :3] *= (0.95, 0.85, 0.66)
    Image.fromarray(a.astype(np.uint8)).save(SORTIE / "calcaire_fin.png")
    Image.fromarray(local.astype(np.uint8)).save(SORTIE / "calcaire.png")
    signes()
    tableaux()
