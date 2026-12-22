"""Habillage des panneaux de la carte : rouleau de papyrus, frise des époques, cadre en mosaïque, boutons, icônes, illustrations.

Usage : python3 outils/carte/cadres.py
Écrit dans game/assets/carte/habillage/. Les cadres sont dessinés en gros pixels (2 pixels d'écran) et découpés en neuf
zones par MapStyle.cs ; les illustrations posent les vignettes Gemini dans un paysage.
"""
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw

import terrain as ter
import vignettes as vig

SORTIE = Path(__file__).resolve().parents[2] / "game/assets/carte/habillage"
ENCRE, OMBRE = "#4A3728", "#2B1F16"
PAPYRUS = ["#B99A66", "#CBAE79", "#D9C08D", "#E6D5B8", "#EFE2C6", "#F8EFDA"]
OR, OR_CLAIR, OR_SOMBRE = "#D8A03E", "#F7D88A", "#8C5F24"
BOIS, BOIS_CLAIR, BOIS_SOMBRE = "#6D482C", "#8A5E3A", "#3A281D"
TURQUOISE, OCRE, LAPIS = "#2C9C98", "#A95B3D", "#1F3F6D"
IL, IH = 340, 132                # taille d'une illustration


def toile(l, h):
    im = Image.new("RGBA", (l, h)); return im, ImageDraw.Draw(im)


def ecrire(im, nom, echelle=2):
    im.resize((im.width * echelle, im.height * echelle), Image.NEAREST).save(SORTIE / f"{nom}.png")


def rouleau():
    """96 x 100 ; marges de découpe 20 (côtés) et 22 (haut, bas)."""
    l, h = 96, 100; im, d = toile(l, h); rng = np.random.default_rng(3)
    # Corps : bords usés, fibres, colonnes de signes estompés
    bord = rng.integers(0, 2, h)
    for y in range(12, h - 12):
        g = 9 + bord[y] + (y % 27 in (5, 6)); r = l - 10 - bord[(y * 7) % h] - (y % 31 in (12, 13))
        d.line([(g, y), (r, y)], fill=PAPYRUS[4]); d.point([(g, y), (r, y)], fill=ENCRE); d.point([(g + 1, y), (r - 1, y)], fill=PAPYRUS[1]); d.point([(g + 2, y), (r - 2, y)], fill=PAPYRUS[3])
    for _ in range(46):
        x, y, n = rng.integers(20, l - 26), rng.integers(22, h - 22), rng.integers(3, 9); d.line([(x, y), (min(x + n, l - 21), y)], fill="#EADBBB")
    for x0 in (13, l - 17):
        for k, y in enumerate(range(22, h - 22, 7)):
            t = PAPYRUS[2]
            [lambda: d.rectangle([x0, y, x0 + 3, y + 3], outline=t), lambda: (d.line([(x0, y + 2), (x0 + 3, y + 2)], fill=t), d.line([(x0 + 1, y), (x0 + 1, y + 4)], fill=t)),
             lambda: d.line([(x0, y), (x0 + 1, y + 1), (x0 + 2, y), (x0 + 3, y + 1)], fill=t), lambda: d.ellipse([x0, y, x0 + 3, y + 3], outline=t)][k % 4]()
    for y in (18, 19): d.line([(11, y), (l - 12, y)], fill=PAPYRUS[5 - 3 * (y == 18)])                 # ombre portée du rouleau
    d.line([(11, h - 19), (l - 12, h - 19)], fill=PAPYRUS[2])
    # Rouleaux
    degrade = [5, 5, 4, 4, 4, 3, 3, 3, 3, 2, 2, 1, 0]
    for y0 in (3, h - 17):
        d.rectangle([1, y0 + 2, l - 2, y0 + 11], fill=BOIS, outline=OMBRE); d.line([(2, y0 + 4), (l - 3, y0 + 4)], fill=BOIS_CLAIR); d.line([(3, y0 + 3), (3, y0 + 10)], fill=OMBRE); d.line([(l - 4, y0 + 3), (l - 4, y0 + 10)], fill=OMBRE)
        d.rectangle([5, y0, l - 6, y0 + 14], fill=PAPYRUS[4], outline=ENCRE)
        for i, k in enumerate(degrade): d.line([(6, y0 + 1 + i), (l - 7, y0 + 1 + i)], fill=PAPYRUS[k])
        for x in (8, l - 9): d.line([(x, y0 + 2), (x, y0 + 12)], fill=PAPYRUS[1])
    ecrire(im, "rouleau")


def frise():
    """Barre sombre à montants dorés, 80 x 52 (hauteur fixe, seul le milieu s'étire), et l'onglet du titre."""
    l, h = 80, 52; im, d = toile(l, h)
    d.rectangle([6, 3, l - 7, h - 4], fill=BOIS_SOMBRE, outline=OMBRE)
    for y in (4, h - 7): d.rectangle([7, y, l - 8, y + 2], fill=OR); d.line([(7, y), (l - 8, y)], fill=OR_CLAIR); d.line([(7, y + 2), (l - 8, y + 2)], fill=OR_SOMBRE)
    d.line([(7, 7), (l - 8, 7)], fill=OMBRE)
    for x in (0, l - 14):
        d.rectangle([x + 1, 0, x + 12, h - 1], fill=OR, outline=OMBRE); d.line([(x + 2, 1), (x + 2, h - 2)], fill=OR_CLAIR); d.line([(x + 11, 1), (x + 11, h - 2)], fill=OR_SOMBRE)
        for y in (0, h - 8): d.rectangle([x, y, x + 13, y + 7], fill=OR, outline=OMBRE); d.line([(x + 1, y + 1), (x + 12, y + 1)], fill=OR_CLAIR); d.ellipse([x + 5, y + 2, x + 8, y + 5], fill=OCRE)
        for i, y in enumerate(range(10, h - 12, 8)):
            c = (LAPIS, TURQUOISE, OCRE, TURQUOISE)[i % 4]
            d.polygon([(x + 4, y), (x + 9, y), (x + 7, y + 6), (x + 6, y + 6)], fill=c); d.line([(x + 3, y + 7), (x + 10, y + 7)], fill=OR_SOMBRE)
    ecrire(im, "frise")
    l, h = 48, 19; im, d = toile(l, h)
    d.polygon([(8, 0), (l - 9, 0), (l - 1, h - 1), (0, h - 1)], fill=OR, outline=OMBRE); d.polygon([(10, 3), (l - 11, 3), (l - 5, h - 1), (4, h - 1)], fill=BOIS, outline=OR_SOMBRE)
    d.line([(9, 1), (l - 10, 1)], fill=OR_CLAIR); d.rectangle([5, h - 1, l - 6, h - 1], fill=BOIS)
    ecrire(im, "onglet")


def mosaique():
    """64 x 64, marges de découpe 12, motif de 8 pixels."""
    l = 64; im, d = toile(l, l)
    d.rectangle([0, 0, l - 1, l - 1], fill=OR, outline=OMBRE); d.rectangle([2, 2, l - 3, l - 3], fill=OMBRE); d.rectangle([8, 8, l - 9, l - 9], fill=OR, outline=OR_SOMBRE); d.rectangle([10, 10, l - 11, l - 11], fill=PAPYRUS[4], outline=ENCRE)
    d.line([(1, 1), (l - 2, 1)], fill=OR_CLAIR); d.line([(1, 1), (1, l - 2)], fill=OR_CLAIR)
    for i in range(12, l - 12, 8):
        for a in (3, l - 8):
            d.rectangle([i, a, i + 4, a + 4], fill=TURQUOISE); d.rectangle([i + 6, a, i + 6, a + 4], fill=OCRE); d.line([(i, a), (i + 4, a)], fill="#5FC0B6")
            d.rectangle([a, i, a + 4, i + 4], fill=TURQUOISE); d.rectangle([a, i + 6, a + 4, i + 6], fill=OCRE); d.line([(a, i), (a, i + 4)], fill="#5FC0B6")
    for x in (0, l - 11):
        for y in (0, l - 11): d.rectangle([x, y, x + 10, y + 10], fill=OR, outline=OMBRE); d.rectangle([x + 2, y + 2, x + 8, y + 8], outline=OR_SOMBRE); d.rectangle([x + 4, y + 4, x + 6, y + 6], fill=OCRE); d.line([(x + 1, y + 1), (x + 9, y + 1)], fill=OR_CLAIR)
    ecrire(im, "mosaique")


def bouton(nom, fond, haut, bas, lisere):
    """24 x 18, marges de découpe 5, coins entaillés."""
    l, h = 24, 18; im, d = toile(l, h)
    d.rectangle([2, 0, l - 3, h - 1], fill=OMBRE); d.rectangle([0, 2, l - 1, h - 3], fill=OMBRE); d.rectangle([1, 1, l - 2, h - 2], fill=OMBRE)
    d.rectangle([3, 1, l - 4, h - 2], fill=lisere); d.rectangle([1, 3, l - 2, h - 4], fill=lisere); d.rectangle([2, 2, l - 3, h - 3], fill=lisere)
    d.rectangle([4, 3, l - 5, h - 4], fill=bas); d.rectangle([3, 4, l - 4, h - 5], fill=bas); d.rectangle([4, 4, l - 5, h - 5], fill=fond); d.line([(4, 3), (l - 5, 3)], fill=haut)
    d.line([(3, 1), (l - 4, 1)], fill=OR_CLAIR if lisere == OR else BOIS_CLAIR)
    ecrire(im, nom)


SIGNES = {
    "ankh": ["...ooooo...", "..oo...oo..", "..o.....o..", "..o.....o..", "..oo...oo..", "...oo.oo...", "....ooo....", ".ooooooooo.", ".ooooooooo.", "....ooo....", "....ooo....", "....ooo....", "....ooo....", "...ooooo..."],
    "cadenas": ["...ooooo...", "..oo...oo..", "..o.....o..", "..o.....o..", ".ooooooooo.", ".ooooooooo.", ".oooo.oooo.", ".oooo.oooo.", ".ooooooooo.", ".ooooooooo."],
}


def icones():
    """Ankh doré et cadenas : deux cases de 13 x 16."""
    im, d = toile(26, 16)
    for i, (signe, c, clair) in enumerate([("ankh", OR, OR_CLAIR), ("cadenas", "#8C7B66", "#A89780")]):
        s = SIGNES[signe]; pts = {(x, y) for y, r in enumerate(s) for x, v in enumerate(r) if v == "o"}; oy = 15 - len(s)
        for x, y in pts:
            for a in (-1, 0, 1):
                for b in (-1, 0, 1): d.point((i * 13 + 1 + x + a, oy + y + b), fill=OMBRE)
        for x, y in pts: d.point((i * 13 + 1 + x, oy + y), fill=clair if (x, y - 1) not in pts or (x - 1, y) not in pts else c)
    ecrire(im, "icones")


def paysage(graine):
    """Ciel tramé, nuages, dunes lointaines et sable."""
    rng = np.random.default_rng(graine); h, l = IH // 2, IL // 2
    v = np.repeat(np.linspace(0, 1, h)[:, None], l, 1); im = ter.tramer(np.clip(v * 1.7, 0, 1), ter.rampe("5C9CC4", "7FB4CF", "A9CDD6", "D9E2D0", "F1E3BE"), .8)
    img = Image.fromarray(im); d = ImageDraw.Draw(img)
    for _ in range(4):
        x, y = int(rng.integers(0, l)), int(rng.integers(5, 18))
        for k in range(4): a, b = int(rng.integers(5, 13)), int(rng.integers(1, 4)); d.ellipse([x + k * 6 - a, y - b, x + k * 6 + a, y + b], fill="#F3EEDC")
        d.line([(x - 8, y + 3), (x + 26, y + 3)], fill="#C9DAD6")
    x = np.arange(l)
    for base, amp, c, cl in [(33, 4, "#C99A64", "#DDB67E"), (39, 3, "#D9B078", "#EBCB94")]:
        cr = base + amp * np.sin(x / rng.uniform(13, 24) + rng.uniform(0, 6)) + amp * .5 * np.sin(x / rng.uniform(6, 10) + rng.uniform(0, 6))
        for i in x: d.line([(int(i), int(cr[i])), (int(i), h)], fill=c); d.point((int(i), int(cr[i])), fill=cl)
    a = np.asarray(img).copy(); sol = np.clip(.45 + .35 * ter.bruit((h, l), 26, graine) + .25 * np.linspace(-1, 1, h)[:, None], 0, 1)
    a[45:] = ter.tramer(sol, ter.rampe("C4965E", "D3A96E", "E0BC82", "ECCF9C"), .8)[45:]
    return Image.fromarray(a).resize((IL, IH), Image.NEAREST)


def illustrations():
    """Une bande par vignette, dans l'ordre de l'atlas de la carte."""
    noms = [(p, c, l, i) for p, c, l, e in vig.SITES for i in range(len(e))]; feuille = Image.new("RGB", (IL, IH * len(noms)))
    for n, (p, c, l, i) in enumerate(noms):
        rgb, alpha = vig.case(p, c, l, i); x0, y0, x1, y1 = b = vig.cadrage(alpha)
        largeur = round(min((IH - 14) / (y1 - y0), (IL - 40) / (x1 - x0)) * (x1 - x0)); s = vig.reduire(rgb, alpha, b, largeur, 64)
        fond = paysage(20 + n).convert("RGBA"); x, y = (IL - s.width) // 2, IH - 5 - s.height
        ombre = Image.new("RGBA", fond.size); m = Image.new("L", s.size); m.paste(110, mask=s.getchannel("A")); ombre.paste((60, 35, 20, 255), (x + 7, y + 2), m)
        o = np.asarray(ombre).copy(); o[:92] = 0; fond.alpha_composite(Image.fromarray(o)); fond.alpha_composite(s, (x, y))
        feuille.paste(fond.convert("RGB"), (0, n * IH))
    feuille.save(SORTIE / "illustrations.png")


if __name__ == "__main__":
    SORTIE.mkdir(parents=True, exist_ok=True)
    rouleau(); frise(); mosaique(); icones(); illustrations()
    bouton("bouton", BOIS, BOIS_CLAIR, BOIS_SOMBRE, OR_SOMBRE); bouton("bouton_survol", BOIS_CLAIR, "#A8764A", BOIS, OR); bouton("bouton_appuye", BOIS_SOMBRE, OMBRE, BOIS, OR)
    bouton("bouton_or", "#E9B850", OR_CLAIR, "#B98330", OR); bouton("bouton_or_survol", "#F7D075", "#FFF0BE", OR, OR_CLAIR)
    print(f"Habillage écrit dans {SORTIE}")
