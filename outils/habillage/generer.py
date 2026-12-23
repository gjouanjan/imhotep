"""Habillage du jeu d'après le rendu de Guillaume : écran d'accueil, panneaux de bois, boutons, logo et icône.

Usage : python3 outils/habillage/generer.py   (numpy, scipy, pillow)
Lit outils/habillage/rendu_menu_principal.jpeg, écrit dans game/assets/habillage/.
Les panneaux sont découpés en neuf zones par WoodStyle.cs ; leurs marges y sont répétées.
"""
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter
from scipy import ndimage

ICI = Path(__file__).resolve().parent
SORTIE = ICI.parents[1] / "game/assets/habillage"
NOIR, CADRE, CADRE_CLAIR, OR = "#2b1709", "#a8743a", "#d9a963", "#e4b455"
TURQUOISE, OCRE = "#2f9a98", "#c4622f"
rng = np.random.default_rng(7)


def rvb(c):
    return np.array([int(c[i:i + 2], 16) for i in (1, 3, 5)], np.float32)


def bruit(h, l, maille, sx=1.0, sy=1.0, octaves=4):
    s, poids, total = np.zeros((h, l), np.float32), 1.0, 0.0
    for i in range(octaves):
        cy, cx = max(1, maille * sy / 2 ** i), max(1, maille * sx / 2 ** i)
        g = rng.random((int(h / cy) + 3, int(l / cx) + 3)).astype(np.float32)
        s += np.asarray(Image.fromarray(g).resize((int(g.shape[1] * cx) + 1, int(g.shape[0] * cy) + 1), Image.BICUBIC))[:h, :l] * poids
        total += poids; poids *= .55
    return s / total


def bois(l, h, teinte):
    """Veines horizontales ; la moitié est renvoyée en miroir pour que le motif se répète sans couture."""
    g = bruit(h // 2, l // 2, 60, 9, .18, 5); f = bruit(h // 2, l // 2, 8, 4, .5, 2)
    t = rvb(teinte) * (.88 + .24 * g + .05 * (f - .5))[..., None]
    t = np.concatenate([t, t[:, ::-1]], 1); t = np.concatenate([t, t[::-1]], 0)
    return Image.fromarray(np.clip(t, 0, 255).astype(np.uint8))


BOIS, CREUX, FILET, FILET_CLAIR, TRAIT = "#644129", "#482b1b", "#b58557", "#d3a878", "#3d2010"


def frise(l, h):
    """Bande turquoise à signes sombres, coupée de barrettes crème, au pas de 32 pixels."""
    e = 4; im = Image.new("RGB", (32 * e, h * e), "#8a6a40"); d = ImageDraw.Draw(im)
    d.rectangle((3 * e, e, 26 * e, (h - 1) * e - 1), fill="#2b8a86"); d.rectangle((3 * e, e, 26 * e, 2 * e), fill="#58b7ae"); d.rectangle((3 * e, (h - 2) * e, 26 * e, (h - 1) * e - 1), fill="#1c5f60")
    for x0, y0, x1, y1 in ((6, .3, 7.4, .72), (6, .3, 12, .42), (10.6, .3, 12, .72), (15, .28, 16.4, .74), (15, .6, 22, .74), (19, .28, 23, .42)):
        d.rectangle((x0 * e, y0 * h * e, x1 * e, y1 * h * e), fill="#165254")
    d.rectangle((28 * e, e, 31 * e, (h - 1) * e - 1), fill="#e3c68c")
    im = im.resize((32, h), Image.LANCZOS); s = Image.new("RGB", (l, h))
    for x in range(0, l, 32): s.paste(im, (x, 0))
    return s


def filets(d, l, h, couleurs, cotes="gdhb"):
    """Filets d'encadrement, du bord vers l'intérieur."""
    for i, c in enumerate(couleurs):
        if "h" in cotes: d.line((0, i, l, i), fill=c)
        if "b" in cotes: d.line((0, h - 1 - i, l, h - 1 - i), fill=c)
    for i, c in enumerate(couleurs):
        if "g" in cotes: d.line((i, i if "h" in cotes else 0, i, h - 1 - i if "b" in cotes else h), fill=c)
        if "d" in cotes: d.line((l - 1 - i, i if "h" in cotes else 0, l - 1 - i, h - 1 - i if "b" in cotes else h), fill=c)


CADRE_DOUBLE = (TRAIT, FILET_CLAIR, FILET, FILET, TRAIT, "#7a4f30", TRAIT)


def coin(t):
    """Carré d'angle, gravé d'une croix de roseaux."""
    e = 4; n = t * e; im = Image.new("RGB", (n, n), TRAIT); d = ImageDraw.Draw(im)
    d.rectangle((e, e, n - 1 - e, n - 1 - e), fill="#cf9d66"); d.rectangle((e, e, n - 1 - e, 2 * e), fill="#edc692")
    d.rectangle((4 * e, 4 * e, n - 1 - 4 * e, n - 1 - 4 * e), fill="#8d5c33"); d.rectangle((5 * e, 5 * e, n - 1 - 5 * e, n - 1 - 5 * e), fill="#c08c57")
    a, b = 7 * e, n - 7 * e
    for p in (((a, a), (b, b)), ((a, b), (b, a))): d.line(p, fill="#7a4a28", width=2 * e)
    c = n // 2; d.ellipse((c - 2 * e, c - 2 * e, c + 2 * e, c + 2 * e), fill="#e2b57f", outline="#7a4a28", width=e)
    return im.resize((t, t), Image.LANCZOS)


def panneau(nom, haut=0, clous=True):
    """Bois encadré : intérieur 256 x 128, marges de 16 sur les côtés, 16 (+ frise) en haut et en bas."""
    m = 16; l, h = 256 + 2 * m, 128 + 2 * m + haut
    im = Image.new("RGB", (l, h)); fond = bois(256, 128, BOIS)
    for x in range(-240, l, 256):
        for y in range(m + haut - 128, h, 128): im.paste(fond, (x, y))
    d = ImageDraw.Draw(im); filets(d, l, h, CADRE_DOUBLE)
    if haut:
        im.paste(frise(l, haut).crop((0, 0, l - 10, haut)), (5, 4))
        d.line((4, 4 + haut, l - 5, 4 + haut), fill=TRAIT); d.line((4, 5 + haut, l - 5, 5 + haut), fill=FILET); d.line((4, 6 + haut, l - 5, 6 + haut), fill=TRAIT)
    if clous:
        for x in (0, l - 15):
            for y in (0, h - 15): im.paste(coin(15), (x, y))
    im.save(SORTIE / f"{nom}.png")


def panneau_bas():
    """Pièces du panneau du bas et de la colonne d'onglets : corps, bande de frise, angle, titre et ses embouts."""
    im = bois(256, 128, BOIS).resize((256, 128)); d = ImageDraw.Draw(im); filets(d, 256, 128, CADRE_DOUBLE, "gd"); im.save(SORTIE / "corps.png")
    im = bois(256, 128, BOIS); d = ImageDraw.Draw(im); filets(d, 256, 128, CADRE_DOUBLE, "d"); im.save(SORTIE / "corps_gauche.png")
    im = bois(256, 128, BOIS); d = ImageDraw.Draw(im); filets(d, 256, 128, CADRE_DOUBLE, "gb"); im.save(SORTIE / "corps_droit.png")
    h = 25; im = Image.new("RGB", (32, h), FILET); d = ImageDraw.Draw(im); im.paste(frise(32, 15), (0, 5))
    for y, c in ((0, TRAIT), (1, FILET_CLAIR), (4, TRAIT), (20, TRAIT), (21, FILET_CLAIR), (h - 1, TRAIT)): d.line((0, y, 32, y), fill=c)
    im.save(SORTIE / "bande.png"); coin(29).save(SORTIE / "coin.png")
    im = bois(256, 128, "#5c3a24").crop((0, 0, 256, 39)); d = ImageDraw.Draw(im); filets(d, 256, 39, (TRAIT, FILET_CLAIR, FILET, FILET, TRAIT), "hb"); im.save(SORTIE / "titre.png")
    e = 4; l, h = 24, 39; im = Image.new("RGBA", (l * e, h * e)); d = ImageDraw.Draw(im)
    p = lambda k: [(k * e, h * e - k * e), (9 * e + k * e * .7, k * e), (l * e, k * e), (l * e, h * e - k * e)]
    d.polygon(p(0), fill=TRAIT); d.polygon(p(1.2), fill="#c4935e")
    for k in range(5): d.line(((4 + k * 0) * e, (31 - 6 * k) * e, l * e, (31 - 6 * k) * e), fill="#8d5c33", width=e)
    for k in range(5): x = (15 if k % 2 else 19) * e; d.line((x, (31 - 6 * k) * e, x, (31 - 6 * k + 6) * e), fill="#8d5c33", width=e)
    masque = Image.new("L", im.size); ImageDraw.Draw(masque).polygon(p(0), fill=255); im.putalpha(masque)
    d.line(p(0)[:2], fill=TRAIT, width=2 * e); d.rectangle(((l - 1.5) * e, 0, l * e, h * e), fill=TRAIT)
    im.resize((l, h), Image.LANCZOS).save(SORTIE / "embout.png")


def plaque():
    """Plaque du titre, en trapèze sous la barre du haut : 352 x 64, dessinée deux fois plus grande."""
    e = 4; l, h = 352, 64; im = Image.new("RGBA", (l * e, h * e)); fond = bois(l * 2, h * 2, "#5c3822").resize((l * e, h * e)).convert("RGBA")
    def trapeze(k): return [(k * 1.15 * e, -4), ((34 + k * .75) * e, (h - 1 - k) * e), ((l - 34 - k * .75) * e, (h - 1 - k) * e), ((l - k * 1.15) * e, -4)]
    d = ImageDraw.Draw(im)
    d.polygon(trapeze(0), fill=TRAIT); d.polygon(trapeze(1), fill=FILET_CLAIR); d.polygon(trapeze(2), fill=FILET); d.polygon(trapeze(4), fill=TRAIT)
    m = Image.new("L", im.size); ImageDraw.Draw(m).polygon(trapeze(5), fill=255); im.paste(fond, (0, 0), m)
    # Mosaïque turquoise le long des deux côtés inclinés.
    for cote in (0, 1):
        n = 15
        for i in range(n):
            q = []
            for t, k in ((i / n, 5.5), (i / n, 10), ((i + .78) / n, 10), ((i + .78) / n, 5.5)):
                x = k * 1.15 + t * 34; y = t * (h - 5); q.append(((l - x if cote else x) * e, y * e))
            d.polygon(q, fill="#2b8a86" if i % 3 else "#e3c68c")
        x = 11 * 1.15; q = [(x * e, -4), ((x + 32) * e, (h - 6) * e)]; d.line([(l * e - a, b) if cote else (a, b) for a, b in q], fill=TRAIT, width=e)
        for k in range(3):
            x0, x1, y = 52 + 7 * k, 106 - 2 * k, 17 + 6 * k; d.line([((l - v if cote else v) * e, y * e) for v in (x0, x1)], fill="#d9b277", width=int(1.6 * e))
    im.resize((l * 2, h * 2), Image.LANCZOS).save(SORTIE / "plaque.png")


def barre():
    """Bandeau du haut : 256 x 46, double filet en bas."""
    im = bois(256, 64, BOIS).crop((0, 6, 256, 52)); d = ImageDraw.Draw(im); filets(d, 256, 46, (TRAIT, FILET, FILET_CLAIR, TRAIT), "b")
    im.save(SORTIE / "barre.png")


def onglet_actif():
    """Lueur d'or de l'onglet choisi."""
    y, x = np.mgrid[0:80, 0:100] / np.array([79, 99])[:, None, None]
    bord = np.minimum(np.minimum(x, 1 - x) * 1.25, np.minimum(y, 1 - y)); t = np.clip(1 - bord / .26, 0, 1)[..., None] ** 1.6
    im = Image.fromarray((rvb("#7d5230") * (1 - t) + rvb("#d59a45") * t).astype(np.uint8)); d = ImageDraw.Draw(im); d.rectangle((0, 0, 99, 79), outline="#e6b35c"); im.save(SORTIE / "onglet_actif.png")


def jauges():
    for nom, clair, fonce in (("or", "#ffc24a", "#d9861f"), ("verte", "#69bf52", "#3a8a35"), ("bleue", "#59aee6", "#2c70b4")):
        t = np.linspace(0, 1, 16)[:, None, None]; a = np.repeat(rvb(clair) * (1 - t) + rvb(fonce) * t, 8, 1); a[:3] = a[:3] * .6 + 255 * .4; Image.fromarray(a.astype(np.uint8)).save(SORTIE / f"jauge_{nom}.png")
    e = 4; im = Image.new("RGBA", (14 * e, 24 * e)); d = ImageDraw.Draw(im)
    d.rounded_rectangle((0, 0, 14 * e - 1, 24 * e - 1), 3 * e, fill=TRAIT); d.rounded_rectangle((e, e, 13 * e - 1, 23 * e - 1), 2 * e, fill="#e2b87a")
    for x in (4, 7, 10): d.line((x * e, 4 * e, x * e, 20 * e), fill="#9c6b3a", width=e)
    im.resize((14, 24), Image.LANCZOS).save(SORTIE / "curseur.png")


def papyrus():
    im = Image.fromarray(np.clip(rvb("#e6cfa0") * (.84 + .3 * bruit(200, 224, 40, 1, 1, 5))[..., None], 0, 255).astype(np.uint8)); a = np.asarray(im).astype(np.float32)
    y, x = np.mgrid[0:200, 0:224]; b = np.minimum(np.minimum(x, 223 - x), np.minimum(y, 199 - y)); a *= 1 - (1 - np.clip(b / 26, 0, 1))[..., None] * np.array([.2, .32, .46])
    Image.fromarray(a.astype(np.uint8)).save(SORTIE / "papyrus.png")


def bouton(nom, haut, bas, bord, lustre=.18, enfonce=False):
    """32 x 32, coins de 8."""
    e = 4; n = 32 * e; im = Image.new("RGBA", (n, n)); d = ImageDraw.Draw(im)
    d.rounded_rectangle((0, 0, n - 1, n - 1), 5 * e, fill=NOIR); d.rounded_rectangle((e, e, n - 1 - e, n - 1 - e), 4 * e, fill=bord); d.rounded_rectangle((3 * e, 3 * e, n - 1 - 3 * e, n - 1 - 3 * e), 3 * e, fill=NOIR)
    masque = Image.new("L", (n, n)); ImageDraw.Draw(masque).rounded_rectangle((int(3.6 * e), int(3.6 * e), n - 1 - int(3.6 * e), n - 1 - int(3.6 * e)), 3 * e, fill=255)
    t = np.linspace(0, 1, n)[:, None, None]; g = rvb(haut) * (1 - t) + rvb(bas) * t
    if enfonce: g[: 7 * e] *= .72
    else: g[: 6 * e] += 255 * lustre * .5
    f = Image.fromarray(np.clip(np.repeat(g, n, 1), 0, 255).astype(np.uint8)).convert("RGBA"); im.paste(f, (0, 0), masque)
    im.resize((32, 32), Image.LANCZOS).save(SORTIE / f"{nom}.png")


def case(nom, cochee):
    """Case à cocher : creux de bois cerclé d'or, coche turquoise dessinée en grand puis réduite."""
    im = Image.new("RGBA", (88, 88)); d = ImageDraw.Draw(im)
    d.rounded_rectangle((6, 6, 81, 81), 10, fill="#2a170b", outline="#d8a24a", width=7)
    if cochee:
        d.line([(24, 45), (39, 61), (65, 27)], fill="#4fd0c4", width=13, joint="curve")
    im.resize((22, 22), Image.LANCZOS).save(SORTIE / f"{nom}.png")


def accueil():
    """Le rendu, avec des boutons vierges (le jeu écrit dessus) et sans la clé-curseur ni la mention du bas."""
    im = Image.open(ICI / "rendu_menu_principal.jpeg").convert("RGB"); e = im.width / 1600
    a = np.asarray(im).astype(np.float32).copy(); p = lambda v: int(round(v * e))
    y0, h = p(512), p(60); a[y0:y0 + h, p(604):p(662)] = a[y0 + p(109.2):y0 + p(109.2) + h, p(604):p(662)]
    x0, x1 = p(326), p(640); modele = a[p(649):p(707), x0:x1].copy(); H, L = modele.shape[:2]
    i0, i1, j0, j1 = p(13), p(43), p(22), L - p(22)
    bord = np.concatenate([modele[i0:i1, p(16):p(22)], modele[i0:i1, L - p(22):L - p(16)]], 1).mean(1, keepdims=True)
    modele[i0:i1, j0:j1] = ndimage.gaussian_filter1d(bord, 3, axis=0) * (.95 + .10 * bruit(i1 - i0, j1 - j0, 40, 2, .6))[..., None]
    for y in (491, 546, 600, 655, 709, 764): a[p(y - 6):p(y - 6) + H, x0:x1] = modele
    z = np.s_[p(874):p(895), p(240):p(726)]; a[z] = ndimage.gaussian_filter(a[z], (8, 26, 0))
    stele = Image.fromarray(np.clip(a, 0, 255).astype(np.uint8))
    # Bouton choisi : la même pierre, dorée, dans un halo (marge de 16 unités)
    m = p(16); o = Image.new("RGBA", (L - 2 * p(8) + 2 * m, H - 2 * p(6) + 2 * m + p(1)))
    halo = Image.new("L", o.size); ImageDraw.Draw(halo).rounded_rectangle((m - p(3), m - p(3), o.width - m + p(3), o.height - m + p(3)), p(9), fill=255)
    halo = halo.filter(ImageFilter.GaussianBlur(p(5))).point(lambda v: int(v * .85)); o.paste((255, 208, 84, 255), (0, 0, *o.size)); o.putalpha(halo)
    dore = np.clip(modele[p(6):H - p(6), p(8):L - p(8)] * np.array([1.12, 1.08, .84]) + np.array([12, 9, -8]), 0, 255).astype(np.uint8)
    masque = Image.new("L", dore.shape[1::-1]); ImageDraw.Draw(masque).rounded_rectangle((0, 0, masque.width - 1, masque.height - 1), p(7), fill=255)
    o.paste(Image.fromarray(dore), (m, m), masque); ImageDraw.Draw(o).rounded_rectangle((m - 1, m - 1, m + masque.width, m + masque.height), p(7), outline=(236, 172, 48, 255), width=p(2.5))
    o.save(SORTIE / "accueil_choix.png")
    return im, stele


def composer(rendu):
    """Écran d'accueil : le paysage à l'échelle réelle de Guillaume, avec la stèle et le logo du premier rendu.

    Tout est décrit sur une feuille de 1600 x 900. Le paysage glisse de DECALAGE vers la droite (la gauche est prolongée en
    miroir) et la stèle de RECUL vers la gauche : la pyramide et sa rampe restent entières. HomeScreen.cs suit RECUL.
    """
    DECALAGE, RECUL = 140, 150
    e = rendu.width / 1600; p = lambda v: int(round(v * e))
    fond = Image.open(ICI / "rendu_accueil_echelle_reelle.jpeg").convert("RGB")
    fond = fond.crop((16, 9, fond.width - 16, fond.height - 9)).resize(rendu.size, Image.LANCZOS)  # sans le bord du papier
    im = Image.new("RGB", rendu.size); im.paste(fond, (p(DECALAGE), 0))
    im.paste(fond.crop((0, 0, p(DECALAGE), fond.height)).transpose(Image.FLIP_LEFT_RIGHT), (0, 0))
    im.crop((0, 0, p(160), im.height)).save(SORTIE / "accueil_bord.jpg", quality=90)  # reflet de gauche sur écran très large
    # Contour de la stèle : corniche, corps, socle
    contour = [(239, 418), (726, 418), (727, 430), (712, 452), (711, 822), (725, 836), (725, 867), (241, 867), (241, 836), (255, 822), (255, 452), (239, 430)]
    masque = Image.new("L", rendu.size); ImageDraw.Draw(masque).polygon([(p(x), p(y)) for x, y in contour], fill=255)
    masque = masque.filter(ImageFilter.GaussianBlur(1))
    ombre = Image.new("L", rendu.size); ombre.paste(masque, (p(14 - RECUL), p(9)))
    ombre = ombre.filter(ImageFilter.GaussianBlur(p(11))).point(lambda v: int(v * .5))
    im.paste((66, 38, 20), (0, 0, *im.size), ombre)
    im.paste(rendu, (-p(RECUL), 0), masque)
    logo = Image.open(SORTIE / "logo.png"); l = p(590); logo = logo.resize((l, round(logo.height * l / logo.width)), Image.LANCZOS)
    im.paste(logo, (p(483 - RECUL) - l // 2, p(56)), logo)
    im.save(SORTIE / "accueil.jpg", quality=92, subsampling=0)


def logo(im):
    """Logo détouré : tout ce qui communique avec le ciel, ou lui ressemble entre les lettres, devient transparent."""
    e = im.width / 1600; c = im.crop(tuple(int(v * e) for v in (150, 42, 816, 380))); a = np.asarray(c).astype(np.float32)
    clair = ndimage.gaussian_filter(a, (1, 1, 0)); lum = clair.mean(2); sat = clair.max(2) - clair.min(2)
    sombre = lum < 118                                        # le trait de contour ferme chaque forme
    barriere = ndimage.binary_closing(sombre, iterations=2)
    yy, xx = np.mgrid[: lum.shape[0], : lum.shape[1]]
    soleil = np.hypot(xx - 561 * e / 1.68, yy - 92 * e / 1.68) < 82 * e / 1.68
    zones, n = ndimage.label(~barriere & ~soleil)
    fond = np.zeros(lum.shape, bool)
    for k in range(1, n + 1):
        z = zones == k; aire = z.sum()
        touche = z[0].any() or z[:, 0].any() or z[:, -1].any() or z[-1].any()
        if touche or aire > 150 and lum[z].mean() > 205 and sat[z].mean() < 95: fond |= z
    morceaux, n = ndimage.label(~fond)                        # miettes de paysage autour du logo
    tailles = ndimage.sum(~fond, morceaux, range(1, n + 1)); fond |= ~np.isin(morceaux, 1 + np.flatnonzero(tailles > 400))
    r = Image.fromarray(np.dstack([np.asarray(c), np.where(fond, 0, 255).astype(np.uint8)]), "RGBA"); r = r.crop(r.getbbox())
    r.save(SORTIE / "logo.png")
    # Icône : le soleil et la pyramide, sur turquoise sombre
    m = r.width // 2 - 5; k = r.crop((m - 122, 0, m + 122, 212)); t = Image.new("RGBA", (256, 256)); d = ImageDraw.Draw(t)
    d.rounded_rectangle((0, 0, 255, 255), 40, fill=NOIR); d.rounded_rectangle((4, 4, 251, 251), 36, fill=OR); d.rounded_rectangle((11, 11, 244, 244), 30, fill="#174a50")
    masque = Image.new("L", (256, 256)); ImageDraw.Draw(masque).rounded_rectangle((11, 11, 244, 244), 30, fill=255)
    f = Image.new("RGBA", (256, 256)); f.paste(k, (6, 24), k); t.paste(f, (0, 0), Image.composite(f.getchannel("A"), Image.new("L", (256, 256)), masque))
    t.save(SORTIE / "icone.png")
    # Écran de lancement : le logo seul, sur bois sombre
    s = Image.new("RGB", (1600, 900), "#1c0f07"); s.paste(r, ((1600 - r.width) // 2, (900 - r.height) // 2), r); s.save(SORTIE / "lancement.png")
    chargement(r)


def chargement(logo):
    """Écran de chargement : le logo éteint, et à part ce qui s'allume (assises de la pyramide, turquoise de la frise du bas).

    Les découpes en assises et en tranches sont dans Loading.cs."""
    a = np.asarray(logo).astype(np.float32); h, l = a.shape[:2]; yy, xx = np.mgrid[:h, :l]
    forme = Image.new("L", (l, h)); ImageDraw.Draw(forme).polygon([(547, 73), (426, 212), (672, 212)], fill=255)
    pyramide = np.asarray(forme) > 0
    r, v, b = a[..., 0], a[..., 1], a[..., 2]
    email = ndimage.binary_dilation((yy > 434) & (v > r + 12) & (b > r)) & (yy > 434)
    allume = a.copy(); allume[..., 3] *= pyramide | email
    allume[allume[..., 3] == 0] = 0
    gris = a[..., :3].mean(2, keepdims=True); eteint = a.copy()
    eteint[pyramide, :3] = (rvb("#2a170c") + gris * rvb("#5a3a20") / 255 * .9)[pyramide]
    eteint[email, :3] = (rvb("#1a120c") + gris * rvb("#24413f") / 255 * .6)[email]
    for nom, t in (("chargement", eteint), ("chargement_allume", allume)): Image.fromarray(np.clip(t, 0, 255).astype(np.uint8), "RGBA").save(SORTIE / f"{nom}.png")


if __name__ == "__main__":
    SORTIE.mkdir(parents=True, exist_ok=True)
    panneau("bois"); panneau("bois_frise", haut=12); panneau_bas(); plaque(); barre(); onglet_actif(); jauges(); papyrus()
    case("case", False); case("case_cochee", True)
    bouton("bouton", "#80522f", "#5f3b20", CADRE); bouton("bouton_survol", "#96643c", "#74492a", OR); bouton("bouton_appuye", "#4c2e19", "#5f3b20", CADRE, enfonce=True); bouton("bouton_inactif", "#4d3422", "#42301f", "#6e5232", 0)
    bouton("turquoise", "#2f8f90", "#1d6468", "#d9a550"); bouton("turquoise_survol", "#3caaa9", "#25797c", "#f4cd74"); bouton("turquoise_appuye", "#1d6468", "#277f81", "#d9a550", enfonce=True)
    rendu, stele = accueil(); logo(rendu); composer(stele)
