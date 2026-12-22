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
    t = rvb(teinte) * (.74 + .5 * g + .08 * (f - .5))[..., None]
    t = np.concatenate([t, t[:, ::-1]], 1); t = np.concatenate([t, t[::-1]], 0)
    return Image.fromarray(np.clip(t, 0, 255).astype(np.uint8))


def frise(l, h):
    """Mosaïque turquoise, ocre et or, au pas de 64 pixels."""
    im = Image.new("RGB", (64, h), NOIR); d = ImageDraw.Draw(im)
    for x0, x1, c in ((2, 33, TURQUOISE), (37, 45, OCRE), (49, 60, OR)):
        d.rectangle((x0, 1, x1, h - 2), fill=c)
        d.line((x0, 1, x1, 1), fill=tuple(int(v) for v in np.clip(rvb(c) * 1.3, 0, 255)))
        d.line((x0, h - 2, x1, h - 2), fill=tuple(int(v) for v in rvb(c) * .7))
    s = Image.new("RGB", (l, h))
    for x in range(0, l, 64): s.paste(im, (x, 0))
    return s


def panneau(nom, haut=0, bas=0, clous=True):
    """Bois encadré : intérieur 256 x 128, marges de 16 sur les côtés, 16 (+ frise) en haut et en bas."""
    m = 16; l, h = 256 + 2 * m, 128 + 2 * m + haut + bas
    im = Image.new("RGB", (l, h), NOIR)
    fond = bois(256, 128, "#5b3a24")
    for x in range(-240, l, 256):
        for y in range(m + haut - 128, h, 128): im.paste(fond, (x, y))
    d = ImageDraw.Draw(im)
    for i, c in enumerate((NOIR, NOIR, CADRE_CLAIR, CADRE, CADRE, NOIR, NOIR)): d.rectangle((i, i, l - 1 - i, h - 1 - i), outline=c)
    if haut:
        im.paste(frise(256, haut), (m, 7)); im.paste(frise(64, haut).crop((55, 0, 64, haut)), (7, 7)); im.paste(frise(64, haut).crop((0, 0, 9, haut)), (l - m, 7))
        d.line((7, 7 + haut, l - 8, 7 + haut), fill=CADRE); d.line((7, 8 + haut, l - 8, 8 + haut), fill=NOIR)
    if bas:
        y = h - 7 - bas; im.paste(frise(256, bas), (m, y)); im.paste(frise(64, bas).crop((55, 0, 64, bas)), (7, y)); im.paste(frise(64, bas).crop((0, 0, 9, bas)), (l - m, y))
        d.line((7, y - 1, l - 8, y - 1), fill=CADRE)
    if clous:
        for x in (0, l - 14):
            for y in (0, h - 14):
                d.rectangle((x, y, x + 13, y + 13), fill=CADRE, outline=NOIR); d.line((x + 1, y + 1, x + 12, y + 1), fill=CADRE_CLAIR); d.line((x + 1, y + 1, x + 1, y + 12), fill=CADRE_CLAIR)
                d.rectangle((x + 4, y + 4, x + 9, y + 9), fill=OR, outline=NOIR)
    im.save(SORTIE / f"{nom}.png")


def barre():
    """Bandeau du haut : 256 x 52, bord doré en bas seulement."""
    im = bois(256, 64, "#5b3a24").crop((0, 6, 256, 58)); d = ImageDraw.Draw(im)
    for i, c in enumerate((NOIR, NOIR, CADRE, CADRE, CADRE_CLAIR, NOIR)): d.line((0, 51 - i, 256, 51 - i), fill=c)
    im.save(SORTIE / "barre.png")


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
    Image.fromarray(np.clip(a, 0, 255).astype(np.uint8)).save(SORTIE / "accueil.jpg", quality=93, subsampling=0)
    # Bouton choisi : la même pierre, dorée, dans un halo (marge de 16 unités)
    m = p(16); o = Image.new("RGBA", (L - 2 * p(8) + 2 * m, H - 2 * p(6) + 2 * m + p(1)))
    halo = Image.new("L", o.size); ImageDraw.Draw(halo).rounded_rectangle((m - p(3), m - p(3), o.width - m + p(3), o.height - m + p(3)), p(9), fill=255)
    halo = halo.filter(ImageFilter.GaussianBlur(p(5))).point(lambda v: int(v * .85)); o.paste((255, 208, 84, 255), (0, 0, *o.size)); o.putalpha(halo)
    dore = np.clip(modele[p(6):H - p(6), p(8):L - p(8)] * np.array([1.12, 1.08, .84]) + np.array([12, 9, -8]), 0, 255).astype(np.uint8)
    masque = Image.new("L", dore.shape[1::-1]); ImageDraw.Draw(masque).rounded_rectangle((0, 0, masque.width - 1, masque.height - 1), p(7), fill=255)
    o.paste(Image.fromarray(dore), (m, m), masque); ImageDraw.Draw(o).rounded_rectangle((m - 1, m - 1, m + masque.width, m + masque.height), p(7), outline=(236, 172, 48, 255), width=p(2.5))
    o.save(SORTIE / "accueil_choix.png")
    return im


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


if __name__ == "__main__":
    SORTIE.mkdir(parents=True, exist_ok=True)
    panneau("bois"); panneau("bois_frise", haut=12); panneau("plaque", bas=9, clous=False); barre()
    case("case", False); case("case_cochee", True)
    bouton("bouton", "#80522f", "#5f3b20", CADRE); bouton("bouton_survol", "#96643c", "#74492a", OR); bouton("bouton_appuye", "#4c2e19", "#5f3b20", CADRE, enfonce=True); bouton("bouton_inactif", "#4d3422", "#42301f", "#6e5232", 0)
    bouton("turquoise", "#2f8f90", "#1d6468", "#d9a550"); bouton("turquoise_survol", "#3caaa9", "#25797c", "#f4cd74"); bouton("turquoise_appuye", "#1d6468", "#277f81", "#d9a550", enfonce=True)
    logo(accueil())
