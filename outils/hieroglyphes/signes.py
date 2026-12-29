"""Vrais hiéroglyphes, peints comme sur les planches de Guillaume : dessine(code), colonnes(...), ligne(...), cartouche(...).

Les signes viennent de la police Noto Sans Egyptian Hieroglyphs (licence OFL, à côté), rangés par numéro de Gardiner. La police ne donne qu'un trait :
on remplit l'intérieur de la couleur du signe, on garde le trait en plus sombre. Les textes s'écrivent en « Manuel de codage » :
« - » met à la suite, « : » empile, « * » juxtapose, les parenthèses groupent, « <...> » entoure d'un cartouche. Les textes sont dans textes.py.
Rend des images RVBA ; les signes regardent à gauche, « miroir » les retourne. Il faut numpy, scipy et Pillow.
"""
import re
import unicodedata
from functools import lru_cache
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw, ImageFont
from scipy import ndimage as nd

ICI = Path(__file__).resolve().parent
BASE = 180                                   # taille à laquelle un signe est d'abord dessiné
POLICE = ImageFont.truetype(str(ICI / "NotoSansEgyptianHieroglyphs-Regular.ttf"), BASE)

OR, ROUGE, BLEU, VERT, PIERRE, BLANC, NOIR = "e0a93c", "b2492f", "2f6a95", "3b9a8c", "cdb583", "f4ecd8", "2a1c16"
FAMILLES = {"A": "b8623c", "B": "d9a552", "C": OR, "D": ROUGE, "E": "c98f45", "F": OR, "G": OR, "H": OR, "I": OR, "K": PIERRE, "L": BLEU, "M": VERT,
            "N": BLEU, "O": BLEU, "P": OR, "Q": BLEU, "R": VERT, "S": BLEU, "T": ROUGE, "U": ROUGE, "V": VERT, "W": ROUGE, "X": BLEU, "Y": OR, "Z": ROUGE, "AA": ROUGE}
SIGNES = {"N5": ROUGE, "D4": BLANC, "D10": BLANC, "G17": PIERRE, "G39": BLANC, "G26": BLANC, "G43": OR, "G14": PIERRE, "R8": OR, "R14": OR, "S29": ROUGE, "S38": OR,
          "S42": OR, "S40": OR, "S43": ROUGE, "N14": OR, "N28": OR, "N27": ROUGE, "N25": ROUGE, "N26": ROUGE, "Q3": ROUGE, "O28": ROUGE, "O49": BLEU, "O1": BLEU,
          "O29": OR, "V28": OR, "V13": ROUGE, "L2": OR, "L1": BLEU, "X8": OR, "C10": OR, "Z1": BLEU, "Z2": BLEU, "R19": OR, "R4": VERT, "W19": OR, "N16": VERT, "N17": VERT,
          "F31": ROUGE, "Y1": BLEU, "R11": VERT, "O34": ROUGE, "U21": ROUGE, "S12": OR, "C7": "8d8a80"}


def rvb(h):
    return tuple(int(h[i:i + 2], 16) for i in (0, 2, 4))


@lru_cache(None)
def _table():
    from fontTools.ttLib import TTFont
    t = {}
    for c in TTFont(str(ICI / "NotoSansEgyptianHieroglyphs-Regular.ttf")).getBestCmap():
        if 0x13000 <= c <= 0x1342F:
            m = re.match(r"([A-Z]+)0*(\d+)([A-Z]?)$", unicodedata.name(chr(c)).split()[-1])
            t[m[1] + m[2] + m[3]] = chr(c)
    return t


def _norme(code):
    return code[:2].upper() + code[2:] if code.lower().startswith("aa") else code


def existe(code):
    return _norme(code) in _table()


@lru_cache(None)
def _trait(code):
    """Trait et corps d'un signe, coupés au plus juste ; tailles en pixels de BASE."""
    car = _table()[_norme(code)]
    g = Image.new("L", (BASE * 4, BASE * 3), 0)
    ImageDraw.Draw(g).text((BASE, BASE // 2), car, font=POLICE, fill=255)
    a = np.asarray(g)
    js, is_ = np.where((a > 40).any(1))[0], np.where((a > 40).any(0))[0]
    a = np.pad(a[js[0]:js[-1] + 1, is_[0]:is_[-1] + 1], 6)
    return a, nd.binary_fill_holes(a > 60)


def taille(code):
    """Largeur et hauteur d'un signe, en cadrats."""
    a, _ = _trait(code)
    return (a.shape[1] - 12) / BASE, (a.shape[0] - 12) / BASE


def couleur(code):
    code = code.rstrip("ab")
    return SIGNES.get(code) or FAMILLES[re.match(r"[A-Za-z]+", _norme(code))[0].upper()]


@lru_cache(4096)
def dessine(code, larg, haut, style="peint", teinte=None):
    """Un signe à la taille voulue. Styles : peint, encre (trait noir des papyrus), plein (une seule couleur, pour la gravure)."""
    a, corps = _trait(code)
    k = max(1e-3, haut / (a.shape[0] - 12))
    # Le trait garde une épaisseur lisible quand le signe est petit.
    r = max(0, (.95 if style == "encre" else .62) / k - 2.2)
    trait = nd.grey_dilation(a, footprint=_disque(int(round(r / 2 + .3)))) if r > 1 else a
    trait = trait.astype(np.float32) / 255
    if style == "encre":
        alpha, rgb = trait, np.broadcast_to(np.array(rvb(teinte or NOIR), np.float32), a.shape + (3,))
    else:
        c = np.array(rvb(teinte or couleur(code)), np.float32)
        plein = nd.binary_dilation(corps, iterations=1).astype(np.float32)
        alpha = np.maximum(plein, trait)
        if style == "plein":
            rgb = np.broadcast_to(c, a.shape + (3,))
        else:
            haut_ = np.linspace(1.1, .92, a.shape[0])[:, None, None]
            sombre = c * .36 + np.array([18, 8, 4])
            f = np.clip(trait, 0, 1)[..., None] * (.92 if haut > 20 else .72)
            rgb = np.clip(c * haut_, 0, 255) * (1 - f) + sombre * f
    t = max(1, round(larg + 12 * k)), max(1, round(haut + 12 * k))
    pre = np.dstack([rgb * alpha[..., None], alpha * 255]).clip(0, 255).astype(np.uint8)
    im = np.asarray(Image.fromarray(pre, "RGBA").resize(t, Image.BOX if k < .5 else Image.LANCZOS), np.float32)
    q = np.maximum(im[..., 3:], 1) / 255
    return Image.fromarray(np.dstack([(im[..., :3] / q).clip(0, 255), im[..., 3]]).astype(np.uint8), "RGBA")


def _disque(r):
    y, x = np.mgrid[-r:r + 1, -r:r + 1]
    return x * x + y * y <= r * r + 1


# ------------------------------------------------------------------ lecture du codage

def lit(texte):
    """Suite de groupes : ("s", code), (":", [...]), ("*", [...]) ou ("c", [groupes]) pour un cartouche."""
    jetons = re.findall(r"Aa\d+[A-Za-z]?|[A-Z]+\d+[A-Za-z]?|[-:*()<>]", re.sub(r"\s+", "-", texte.strip()))
    i = 0

    def suite(fin):
        nonlocal i
        r = []
        while i < len(jetons) and jetons[i] != fin:
            if jetons[i] == "-":
                i += 1
            else:
                r.append(pile())
        return r

    def pile():
        nonlocal i
        l = [rang()]
        while i < len(jetons) and jetons[i] == ":":
            i += 1
            l.append(rang())
        return l[0] if len(l) == 1 else (":", l)

    def rang():
        nonlocal i
        l = [atome()]
        while i < len(jetons) and jetons[i] == "*":
            i += 1
            l.append(atome())
        return l[0] if len(l) == 1 else ("*", l)

    def atome():
        nonlocal i
        j = jetons[i]; i += 1
        if j == "(":
            r = suite(")"); i += 1
            return r[0] if len(r) == 1 else ("*", r)
        if j == "<":
            r = suite(">"); i += 1
            return ("c", r)
        if not existe(j):
            raise ValueError(f"signe inconnu : {j} dans « {texte} »")
        return ("s", j)
    return suite(None)


JEU = .09                                    # blanc entre deux signes, en cadrats


def mesure(g):
    if g[0] == "s":
        l, h = taille(g[1]); k = min(1, 1 / max(l, h)); return l * k, h * k
    m = [mesure(x) for x in g[1]]
    if g[0] == ":":
        l, h = max(a for a, _ in m), sum(b for _, b in m) + JEU * (len(m) - 1)
    else:
        l, h = sum(a for a, _ in m) + JEU * (len(m) - 1), max(b for _, b in m)
    k = min(1, 1 / max(l, h))
    return l * k, h * k


def _pose(im, g, x, y, l, h, style, teinte):
    """Dessine un groupe centré dans la case (x, y, l, h), en pixels."""
    if g[0] == "s":
        a, b = taille(g[1])
        k = min(l / a, h / b)
        s = dessine(g[1], round(a * k, 1), round(b * k, 1), style, teinte)
        im.alpha_composite(s, (max(0, round(x + (l - s.width) / 2)), max(0, round(y + (h - s.height) / 2))))
        return
    m = [mesure(q) for q in g[1]]
    debout = g[0] == ":"
    total = sum(q[debout] for q in m) + JEU * (len(m) - 1)
    large = max(q[not debout] for q in m)
    k = min((h if debout else l) / total, (l if debout else h) / large)
    v = (y + (h - total * k) / 2) if debout else (x + (l - total * k) / 2)
    for q, (a, b) in zip(g[1], m):
        if debout:
            _pose(im, q, x, v, l, b * k, style, teinte); v += (b + JEU) * k
        else:
            _pose(im, q, v, y, a * k, h, style, teinte); v += (a + JEU) * k


def paires(groupes):
    """Dans une colonne, deux signes étroits se rangent côte à côte, comme chez les scribes."""
    r, i = [], 0
    while i < len(groupes):
        g = groupes[i]
        if i + 1 < len(groupes) and g[0] != "c" and groupes[i + 1][0] != "c" and mesure(g)[0] + mesure(groupes[i + 1])[0] < 1.0 and mesure(g)[1] > .5 and mesure(groupes[i + 1])[1] > .5:
            r.append(("*", [g, groupes[i + 1]])); i += 2
        else:
            r.append(g); i += 1
    return r


@lru_cache(512)
def cartouche(texte, u, debout=True, style="peint", fond="efcb74", anneau=BLEU, teinte=None, long=None):
    """Un nom de roi dans son anneau ; u = largeur du cadrat en pixels, « long » = longueur imposée, où les signes se serrent ou s'espacent."""
    gs = paires(lit(texte)) if debout else lit(texte)
    lon = [mesure(g)[debout] for g in gs]
    L = sum(lon) * u + JEU * u * (len(gs) - 1)
    serre, jeu = 1, JEU * u
    if long:
        place = max(u * .5, long - 1.0 * u)
        serre = min(1, place / L)
        jeu = JEU * u * serre if len(gs) < 2 else (place - sum(lon) * u * serre) / (len(gs) - 1) if serre < 1 else min((place - sum(lon) * u) / (len(gs) - 1), .5 * u)
        debut = (place - sum(lon) * u * serre - jeu * (len(gs) - 1)) / 2
        L = place
    else: debut = 0
    l, h = (1.5 * u, L + 1.0 * u) if debout else (L + 1.0 * u, 1.5 * u)
    f = 4
    im = Image.new("RGBA", (round(l * f), round(h * f)), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    e = .11 * u * f
    fin = .14 * u * f
    a, b = im.size
    boite = (0, 0, a - 1, b - fin) if debout else (0, 0, a - fin, b - 1)
    d.rounded_rectangle(boite, radius=min(a, b) * .46, fill=rvb(anneau) + (255,))
    fo = (rvb(fond) + (255,)) if style == "peint" and fond else (0, 0, 0, 0)
    d.rounded_rectangle((boite[0] + e, boite[1] + e, boite[2] - e, boite[3] - e), radius=min(a, b) * .46 - e, fill=fo)
    d.rectangle((a * .04, b - fin * 1.3, a * .96, b) if debout else (a - fin * 1.3, b * .04, a, b * .96), fill=rvb(anneau) + (255,))
    im = im.resize((max(1, round(l)), max(1, round(h))), Image.LANCZOS)
    v = .42 * u + debut
    for g, q in zip(gs, lon):
        if debout:
            _pose(im, g, .25 * u, v, u, q * u * serre, style, teinte)
        else:
            _pose(im, g, v, .25 * u, q * u * serre, u, style, teinte)
        v += q * u * serre + jeu
    return im


def colonnes(textes, large, haut, u, style="peint", filet=NOIR, miroir=False, teinte=None, epais=None, debut=0):
    """Des colonnes serrées de texte. « textes » : une liste de textes, lus à la suite et repris au début quand ils sont finis.
    L'image porte en plus « noms » : la place de chaque cartouche entier, en pixels, et son texte."""
    noms = []
    im = Image.new("RGBA", (max(1, round(large)), max(1, round(haut))), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    n = max(1, round(large / (u * 1.36)))
    pas = large / n
    gs = [paires(lit(t)) for t in textes]
    plat = [g for t in gs for g in t]
    k = sum(len(t) for t in gs[:debut % len(gs)])
    ep = epais or max(1, round(u * .07))
    for c in range(n):
        x = c * pas
        v = .18 * u
        bouts = []
        while True:
            g = plat[k % len(plat)]
            if g[0] == "c":
                s = cartouche_groupe(g, min(u * .78, pas * .62), style, teinte)
                q = s.height
            else:
                s, q = None, mesure(g)[1] * u
            if v + q > haut - .1 * u:
                break
            bouts.append((g, s, q)); v += q + JEU * 1.5 * u; k += 1
        if not bouts:
            break
        # On répartit le blanc qui reste : les colonnes finissent toutes au même niveau.
        reste = min(.5 * u, (haut - .1 * u - v) / len(bouts))
        v = .18 * u
        for g, s, q in bouts:
            if s is not None:
                if miroir: s = s.transpose(Image.FLIP_LEFT_RIGHT)
                im.alpha_composite(s, (max(0, round(x + (pas - s.width) / 2)), round(v)))
                gauche = x + (pas - s.width) / 2
                noms.append((im.width - gauche - s.width if miroir else gauche, v, im.width - gauche if miroir else gauche + s.width, v + s.height, _dedans(g)))
            else:
                _pose(im, g, x + (pas - u) / 2, v, u, q, style, teinte)
            v += q + JEU * 1.5 * u + reste
        if filet:
            d.rectangle((round(x), 0, round(x) + ep - 1, im.height), fill=rvb(filet) + (255,))
    if filet:
        d.rectangle((im.width - ep, 0, im.width, im.height), fill=rvb(filet) + (255,))
    return _avec(im.transpose(Image.FLIP_LEFT_RIGHT) if miroir else im, noms)


def _avec(im, noms):
    im.noms = noms
    return im


def _dedans(g):
    return "-".join(_texte(q) for q in g[1])


def _texte(g):
    if g[0] == "s": return g[1]
    if g[0] == "c": return "<" + "-".join(_texte(q) for q in g[1]) + ">"
    return "(" + g[0].join(_texte(q) for q in g[1]) + ")"


def cartouche_groupe(g, u, style="peint", teinte=None, debout=True):
    return cartouche("-".join(_texte(q) for q in g[1]), u, debout, style, teinte=teinte, anneau=teinte or (NOIR if style == "encre" else BLEU))


def ligne(texte, u, style="peint", teinte=None, large=None, miroir=False):
    """Une ligne horizontale. « large » : on répète le texte jusqu'à remplir cette largeur."""
    gs = lit(texte)
    bouts, v, k = [], 0, 0
    while k < len(gs) if large is None else True:
        g = gs[k % len(gs)]; k += 1
        s = cartouche_groupe(g, u * .66, style, teinte, False) if g[0] == "c" else None
        q = s.width if s is not None else mesure(g)[0] * u
        if large is not None and v + q > large:
            break
        bouts.append((g, s, v, q)); v += q + JEU * 1.6 * u
    im = Image.new("RGBA", (max(1, round(large or v)), round(u * 1.04)), (0, 0, 0, 0))
    jeu = (large - v) / max(1, len(bouts)) if large else 0
    noms = []
    for n, (g, s, x, q) in enumerate(bouts):
        x += n * jeu
        if s is not None:
            im.alpha_composite(s, (round(x), max(0, round((im.height - s.height) / 2))))
            noms.append((im.width - x - s.width if miroir else x, 0, im.width - x if miroir else x + s.width, im.height, _dedans(g)))
        else:
            _pose(im, g, x, .02 * u, q, u, style, teinte)
    return _avec(im.transpose(Image.FLIP_LEFT_RIGHT) if miroir else im, noms)
