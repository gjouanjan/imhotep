"""Peint les parois des tombes et d'Abou Simbel dans game/assets/tombes : python3 outils/decors_tombes/generer.py [essai] [tombe...]

Deux images par tombe : « <tombe>.webp », les parois peintes, et « <tombe>_trait.webp », le même dessin au trait rouge sur son quadrillage, à demi-taille.
« <tombe>.json » dit où se trouve chaque paroi. Les mesures des salles viennent de plans.json, écrit par le programme du dossier plans (à relancer si une
tombe change). Les textes sont de vraies inscriptions (outils/hieroglyphes) ; les personnages viennent des planches de Guillaume, découpées dans le dépôt
privé (variable IMHOTEP_IMAGES, sinon à côté de ce dépôt). « essai » écrit dans /tmp/tombes. Il faut numpy, scipy, Pillow et fonttools.
"""
import json
import math
import os
import re
import sys
import unicodedata
from functools import lru_cache
from multiprocessing import Pool
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage as nd

ICI = Path(__file__).resolve().parent
RACINE = ICI.parents[1]
sys.path[:0] = [str(ICI.parent / "hieroglyphes"), str(ICI.parent / "karnak")]
import signes as H
import textes as T

IMAGES = Path(os.environ.get("IMHOTEP_IMAGES", RACINE.parent / "imhotep-images"))
FIGURES = IMAGES / "inspiration/decoupes/parois"
E = 118                                      # pixels par mètre pendant le dessin
LARGE, HAUTE = 96, 118                       # pixels par mètre de l'image écrite : un mètre de paroi se voit plus étroit que haut
ROIS = {"kv20": "hatchepsout", "kv34": "thoutmosis_iii", "kv35": "amenhotep_ii", "wv22": "amenhotep_iii", "kv62": "toutankhamon", "kv57": "horemheb",
        "kv17": "sethi_ier", "kv7": "ramses_ii", "kv11": "ramses_iii", "kv9": "ramses_vi", "abou_simbel": "ramses_ii"}
ROUGE, BLEU, OR, NOIR, VERT, NUIT, BLANC = "a83a22", "2f6a95", "e0ab3a", "2a1d18", "3b9a8c", "23466e", "f6eedb"
rvb = H.rvb

# Sens du regard des personnages découpés : 1 vers la droite.
SENS = {"roi_fleurs": 1, "pretre_vase": 1, "porteur": 1, "roi_trone": -1, "isis_ailee": -1, "anubis": 1, "thot": -1, "horus": -1, "osiris_isis": -1,
        "naos_osiris": -1, "pretre_encens": 1, "nout": -1, "hathor": -1, "re": -1, "porteur_ble": -1, "momie": 1}
DIEU_DE = {"osiris": "osiris_isis", "isis": "isis_ailee", "anubis": "anubis", "horus": "horus", "re": "re", "thot": "thot", "hathor": "hathor", "nout": "nout"}


@lru_cache(None)
def source(nom):
    """Une figure détourée ; quelques dieux se font en changeant la coiffe d'un autre."""
    if nom in ("nout", "hathor"):
        a = np.array(Image.open(FIGURES / "isis_ailee.png"))
        a[:109] = 0
        im = Image.fromarray(a).crop((0, 40 if nom == "hathor" else 109, a.shape[1], a.shape[0]))
        if nom == "hathor":
            d = ImageDraw.Draw(im)
            c = im.width * .70
            d.ellipse((c - 25, 12, c + 25, 62), fill=rvb("c0452b") + (255,), outline=rvb(NOIR) + (255,), width=3)
            for s in (-1, 1):
                d.line([(c + s * 14, 68), (c + s * 33, 52), (c + s * 36, 26), (c + s * 28, 2)], fill=rvb(NOIR) + (255,), width=11, joint="curve")
                d.line([(c + s * 14, 68), (c + s * 33, 52), (c + s * 36, 26), (c + s * 28, 5)], fill=rvb(OR) + (255,), width=6, joint="curve")
        return im
    if nom == "re":
        h = Image.open(FIGURES / "horus.png")
        im = Image.new("RGBA", (h.width, h.height + 22), (0, 0, 0, 0))
        im.alpha_composite(h, (0, 22))
        q = Image.new("RGBA", (120, 120), (0, 0, 0, 0))
        ImageDraw.Draw(q).ellipse((4, 4, 115, 115), fill=rvb("c0452b") + (255,), outline=rvb(NOIR) + (255,), width=5)
        im.alpha_composite(q.resize((27, 27), Image.LANCZOS), (round(h.width * .47) - 13, 0))
        return im
    if nom == "barque":                       # sans l'eau : la barque du cortège est posée sur un traîneau
        im = Image.open(FIGURES / "barque_funeraire.png")
        return im.crop((0, 0, im.width, round(im.height * .755)))
    return Image.open(FIGURES / f"{nom}.png").convert("RGBA")


class Mur:
    """Une paroi, en mètres : x depuis la gauche, z depuis le sol."""

    def __init__(self, large, haut, fond, style):
        self.l, self.h, self.fond, self.style = large, haut, fond, style
        self.im = Image.new("RGBA", (round(large * E), round(haut * E)), (0, 0, 0, 0))
        self.d = ImageDraw.Draw(self.im)
        self.bas, self.haut = 0, haut
        self.noms = []                       # les cartouches lisibles : x0, z0, x1, z1 et leur roi

    def rect(self, x0, z0, x1, z1, c):
        a, b, c0, d = round(x0 * E), round((self.h - z1) * E), round(x1 * E) - 1, round((self.h - z0) * E) - 1
        if c0 >= a and d >= b: self.d.rectangle((a, b, c0, d), fill=rvb(c) + (255,))

    def pose(self, im, x, z, miroir=False):
        """Colle une image, son coin bas gauche en (x, z)."""
        if miroir: im = im.transpose(Image.FLIP_LEFT_RIGHT)
        a, b = round(x * E), round((self.h - z) * E) - im.height
        ca, cb = max(0, -a), max(0, -b)
        if ca or cb: im = im.crop((ca, cb, im.width, im.height))
        if a + ca < self.im.width and b + cb < self.im.height and im.width and im.height: self.im.alpha_composite(im, (a + ca, b + cb))

    def figure(self, nom, x, z, h, regarde=1, large=None):
        """Un personnage, les pieds en z, centré sur x. Rend sa largeur en mètres."""
        s = source(nom)
        k = h * E / s.height
        if large and s.width * k > large * E: k = large * E / s.width
        im = reduit(nom, max(1, round(s.width * k)), max(1, round(s.height * k)))
        self.pose(im, x - im.width / E / 2, z, SENS.get(nom, regarde) != regarde)
        return im.width / E

    def glyphe(self, code, x, z, h, teinte=None, regarde=-1, large=9, style=None):
        a, b = H.taille(code)
        k = min(h * E / b, large * E / a)
        im = H.dessine(code, round(a * k, 1), round(b * k, 1), style or ("encre" if self.style == "papyrus" else "peint"), teinte)
        self.pose(im, x - im.width / E / 2, z, regarde > 0)

    def texte(self, textes, x, z, l, h, u, regarde=-1, debut=0, filet=True):
        if l < u * .9 or h < u * 2: return
        encre = self.style == "papyrus"
        im = H.colonnes(textes, l * E, h * E, u * E, "encre" if encre else "peint", (ROUGE if encre else NOIR) if filet else None, regarde > 0, debut=debut)
        self.pose(im, x, z)
        for a, b, c, d, t in im.noms: self.nomme(x + a / E, z + (im.height - d) / E, x + c / E, z + (im.height - b) / E, T.cle(t))

    def nomme(self, x0, z0, x1, z1, roi):
        if roi: self.noms.append([round(x0, 2), round(z0, 2), round(x1, 2), round(z1, 2), roi])

    def ligne(self, texte, x, z, l, u, regarde=-1):
        self.pose(H.ligne(texte, u * E, large=l * E, miroir=regarde > 0), x, z)

    def cadre(self, etoiles=True):
        """Frise de khékérou, bande étoilée et soubassement, sur toute la paroi."""
        petit = self.h < 2.1
        k, e, b = (.15, .09, .20) if petit else (.21, .13, .30)
        n = max(2, round(self.l / (k * .52))); p = self.l / n
        for i in range(n):
            self.pose(khekerou(round(p * E * .92), round(k * E), (BLEU, VERT, ROUGE)[i % 3] if self.style != "papyrus" else (BLEU, VERT)[i % 2]), i * p + p * .04, self.h - k - .015)
        z = self.h - k - .03
        self.rect(0, z - .02, self.l, z, NOIR)
        n = max(3, round(self.l / .17)); p = self.l / n
        for i in range(n): self.rect(i * p, z - .065, (i + 1) * p, z - .02, (BLEU, OR, ROUGE, OR, VERT, OR)[i % 6])
        self.rect(0, z - .08, self.l, z - .065, NOIR)
        z -= .08
        if etoiles and self.h > 1.6:
            self.rect(0, z - e, self.l, z, NUIT)
            n = max(2, round(self.l / .15))
            for i in range(n): self.pose(etoile(round(e * E * .82)), (i + .5) * self.l / n - e * .41, z - e * .92)
            self.rect(0, z - e - .015, self.l, z - e, NOIR)
            z -= e + .015
        self.rect(0, 0, self.l, b * .5, NOIR); self.rect(0, b * .5, self.l, b * .72, ROUGE); self.rect(0, b * .72, self.l, b * .76, NOIR)
        self.rect(0, b * .76, self.l, b * .96, OR); self.rect(0, b * .96, self.l, b, NOIR)
        self.bas, self.haut = b, z

    def filet(self, z, x0=0, x1=None):
        x1 = self.l if x1 is None else x1
        self.rect(x0, z - .012, x1, z, ROUGE)
        if self.style != "papyrus": self.rect(x0, z - .034, x1, z - .012, OR); self.rect(x0, z - .042, x1, z - .034, NOIR)


@lru_cache(None)
def reduit(nom, l, h):
    return source(nom).resize((l, h), Image.LANCZOS)


@lru_cache(None)
def khekerou(l, h, c):
    """Un faisceau de roseaux noué, le motif qui couronne presque toutes les parois."""
    f = 5
    im = Image.new("RGBA", (l * f, h * f), (0, 0, 0, 0)); d = ImageDraw.Draw(im)
    q = lambda *p: [(x * l * f, (1 - z) * h * f) for x, z in p]
    d.polygon(q((.06, 0), (.94, 0), (.64, .36), (.94, .70), (.62, .98), (.38, .98), (.06, .70), (.36, .36)), fill=rvb(c) + (255,), outline=rvb(NOIR) + (255,))
    d.polygon(q((.28, .02), (.72, .02), (.56, .3), (.44, .3)), fill=rvb(OR) + (255,))
    d.rectangle((*q((.26, .42))[0], *q((.74, .32))[0]), fill=rvb(OR) + (255,), outline=rvb(NOIR) + (255,))
    d.ellipse((*q((.34, .80))[0], *q((.66, .58))[0]), fill=rvb(ROUGE if c != ROUGE else BLEU) + (255,), outline=rvb(NOIR) + (255,))
    return im.resize((l, h), Image.LANCZOS)


@lru_cache(None)
def etoile(t):
    im = Image.new("RGBA", (t * 5, t * 5), (0, 0, 0, 0))
    c = t * 2.5
    ImageDraw.Draw(im).polygon([(c + math.sin(a * math.pi / 5) * c * (.98 if a % 2 == 0 else .34), c - math.cos(a * math.pi / 5) * c * (.98 if a % 2 == 0 else .34)) for a in range(10)], fill=rvb("f0cf6a") + (255,))
    return im.resize((t, t), Image.LANCZOS)


# ------------------------------------------------------------------ les scènes ; chacune remplit x..x+l entre m.bas et m.haut

class Salle:
    def __init__(self, tombe, salle):
        self.roi, self.tombe, self.s = ROIS[tombe], tombe != "abou_simbel", salle
        self.alea = np.random.default_rng(sum(map(ord, tombe + salle["id"])))
        self.titres = T.titulature(self.roi, self.tombe)
        self.nom = f"<{T.noms(self.roi, self.tombe)[1]}>"

    def lettre(self, qui=None):
        """Des textes à la suite : titre du livre, noms du roi, paroles des dieux."""
        t = list(self.titres)
        for d in qui or ("osiris", "re"): t += T.dieu(d) + [self.titres[1]]
        return t


def corps(m, x, l, sa, livre, u=None, regarde=-1):
    """Un pan entier de colonnes : le titre du livre, puis les noms du roi et les paroles des dieux."""
    u = u or (.135 if m.style != "papyrus" else .12)
    m.texte([livre] + sa.lettre(("re", "osiris", "thot", "isis", "anubis")), x, m.bas + .02, l, m.haut - m.bas - .03, u, regarde, int(sa.alea.integers(9)) if x > .5 else 0)


def face_a_face(m, x, l, sa, qui, inverse=False, roi="roi_fleurs", z=None, h=None):
    """Le roi devant un dieu, chacun sous ses textes."""
    z, h = m.bas if z is None else z, (m.haut - m.bas) if h is None else h
    if l < .75:
        return m.texte(sa.titres, x + .03, z + .02, l - .06, h - .04, .15)
    s = -1 if inverse else 1
    f = min(1.78, h * .76, l * .95)
    if l < 1.45:                             # la place d'un seul personnage : le dieu
        m.figure(DIEU_DE[qui], x + l / 2, z, f, -s, l * .94)
        return m.texte(T.dieu(qui)[:1] + [sa.titres[0]], x + .06, z + f + .04, l - .12, h - f - .07, .13, -s)
    c = x + l / 2
    w = l * .25
    m.figure(roi, c - s * w, z, f * .93, s, l * .47)
    m.figure(DIEU_DE[qui], c + s * w * .98, z, f * (.96 if qui == "osiris" else 1.0), -s, l * .52)
    if h - f > .3:
        u = min(.15, (h - f) / 3.4)
        m.texte(sa.titres, c - s * w - l * .22, z + f + .05, l * .44, h - f - .08, u, s)
        m.texte(T.dieu(qui), c + s * w - l * .22, z + f + .05, l * .44, h - f - .08, u, -s)


def dieux(m, x, l, sa, qui=("osiris", "hathor", "anubis", "isis", "re", "thot")):
    n = max(1, round(l / 2.15)); p = l / n
    d = int(sa.alea.integers(len(qui)))
    for k in range(n):
        face_a_face(m, x + k * p, p, sa, qui[(k + d) % len(qui)], inverse=(k + d) % 2 == 1)
        if k: m.rect(x + k * p - .012, m.bas, x + k * p + .012, m.haut, NOIR)


HABITANTS = ("A53", "A40", "C2", "C6", "A53", "C10", "C3", "A53", "C1", "C18", "C11", "I12", "A53", "C9", "E15", "C2", "L1", "C4", "G7", "A53", "C6", "I14")


def rang(m, x, l, z, h, sa, d, habitants=HABITANTS, noms=True):
    """Un registre d'êtres de l'au-delà, chacun sous son nom."""
    n = max(1, round(l / (h * .52))); p = l / n
    encre = m.style == "papyrus"
    for k in range(n):
        c = habitants[(k * 5 + d * 7) % len(habitants)]
        t = (ROUGE if (k + d) % 5 == 0 else NOIR) if encre else None
        m.glyphe(c, x + (k + .5) * p, z, h * (.66 if noms else .88), t, large=p * .92)
        if noms: m.texte([("I10-S43", "R8-O29", "N5:Z1", "Q1:D4", "V30:N1", "S34-R11", "N14-R8")[(k + d) % 7]], x + (k + .5) * p - h * .1, z + h * .70, h * .2, h * .27, h * .12, filet=False)


def barque_de_re(m, x, l, z, h, sa):
    """La barque de Rê sur le fleuve de la nuit : le dieu sous son dais, l'équipage devant et derrière."""
    encre = m.style == "papyrus"
    f = 3
    w, k = round(l * E), round(h * E)
    im = Image.new("RGBA", (w * f, k * f), (0, 0, 0, 0)); d = ImageDraw.Draw(im)
    X, Z = lambda u: u * w * f, lambda v: (1 - v) * k * f
    if not encre:
        for r in range(3): d.line([(X(i / 60), Z(.05 + r * .035 + .012 * (-1) ** i)) for i in range(61)], fill=rvb(BLEU) + (255,), width=3)
    haut_ = [(X(u), Z(.20 + 3.1 * abs(u - .5) ** 3.3)) for u in np.linspace(.03, .97, 40)]
    bas = [(X(u), Z(.11 + 2.7 * abs(u - .5) ** 3.0)) for u in np.linspace(.96, .04, 40)]
    d.polygon(haut_ + bas, fill=None if encre else rvb(OR) + (255,))
    d.line(haut_ + bas + haut_[:1], fill=rvb(NOIR) + (255,), width=5, joint="curve")
    for u, s in ((.03, -1), (.97, 1)):
        d.polygon([(X(u), Z(.50)), (X(u + s * .028), Z(.72)), (X(u - s * .028), Z(.72))], fill=rvb(VERT if not encre else ROUGE) + (255,), outline=rvb(NOIR) + (255,))
    a, b = X(.40), X(.60)
    if not encre: d.rectangle((a, Z(.80), b, Z(.21)), fill=rvb("f3e3b4") + (255,))
    d.arc((a, Z(.93), b, Z(.67)), 180, 360, fill=rvb(NOIR if encre else VERT) + (255,), width=9)
    for q in (a, b): d.line((q, Z(.80), q, Z(.2)), fill=rvb(NOIR if encre else VERT) + (255,), width=9)
    m.pose(im.resize((w, k), Image.LANCZOS), x, z)
    p = z + h * .205
    if encre:
        m.glyphe("C4", x + l * .5, p, h * .46, NOIR)
        for u, g in ((.18, "C2"), (.26, "A53"), (.33, "C10"), (.67, "C6"), (.75, "A53"), (.83, "G5")): m.glyphe(g, x + l * u, p + h * .06, h * .36, ROUGE if g == "C2" else NOIR, large=l * .08)
    else:
        m.figure("re", x + l * .5, p, h * .55, -1, l * .19)
        for u, g in ((.19, "horus"), (.27, "thot"), (.345, "anubis"), (.655, "isis_ailee"), (.735, "horus"), (.81, "thot")): m.figure(g, x + l * u, p + h * .04, h * .46, -1, l * .1)


def registres(m, x, l, sa, livre, genre):
    """Un livre de l'au-delà : trois registres (plus si la paroi est très haute), la barque au milieu, des colonnes entre les scènes."""
    H0 = m.haut - m.bas
    n = max(2, min(5, round(H0 / .98)))
    h = H0 / n
    col = min(.62, l * .2) if l > 1.6 else 0
    for r in range(n):
        z = m.bas + r * h
        if r: m.filet(z + .02, x, x + l)
        milieu = r == n // 2
        a, w = x + (col if r % 2 == 0 else 0), l - col
        if col: m.texte([livre] + sa.lettre(("re", "osiris")), x if r % 2 == 0 else x + l - col, z + .03, col, h - .06, .098, debut=r * 2)
        d = int(sa.alea.integers(50)) + r
        if milieu and w > h * 1.7:
            b = min(w * .72, h * 3.0)
            g = (w - b) / 2
            barque_de_re(m, a + g, b, z, h * .97, sa)
            if g > .4:
                rang(m, a, g, z + .03, h * .93, sa, d); rang(m, a + g + b, g, z + .03, h * .93, sa, d + 3)
        elif genre == "portes" and r == 0:
            porte(m, a, z, h, sa); rang(m, a + h * .62, w - h * .62, z + .03, h * .93, sa, d)
        elif genre == "cavernes" and r % 2 == 0:
            cavernes(m, a, w, z, h, sa, d)
        else:
            rang(m, a, w, z + .03, h * .93, sa, d)


def porte(m, x, z, h, sa):
    """Une porte de la nuit et le serpent dressé qui la garde."""
    m.rect(x + .03, z + .02, x + h * .5, z + h * .92, NOIR); m.rect(x + .045, z + .02, x + h * .5 - .015, z + h * .905, OR)
    m.rect(x + .09, z + .02, x + h * .5 - .06, z + h * .78, ROUGE); m.rect(x + .105, z + .02, x + h * .5 - .075, z + h * .765, m.fond)
    m.glyphe("I10", x + h * .265, z + .04, h * .62, VERT if m.style != "papyrus" else NOIR, large=h * .3)


def cavernes(m, x, l, z, h, sa, d):
    """Livre des Cavernes, Livre de la Terre : grands disques rouges, corps dans leurs ovales, ennemis liés."""
    n = max(1, round(l / (h * 1.0))); p = l / n
    for k in range(n):
        c = x + (k + .5) * p
        g = (k + d) % 4
        if g == 0:
            m.glyphe("N5", c, z + h * .14, h * .66, "bf3f26", large=p * .8); m.glyphe(("L1", "C4", "A53")[k % 3], c, z + h * .28, h * .36, OR)
        elif g == 1:
            a, b = min(p * .92, h * .9) * E, h * .30 * E
            for r in range(2):
                im = Image.new("RGBA", (round(a) * 3, round(b) * 3), (0, 0, 0, 0))
                ImageDraw.Draw(im).ellipse((2, 2, im.width - 3, im.height - 3), fill=rvb(("7fa9b8", "d8b058")[(r + k) % 2]) + (255,), outline=rvb(NOIR) + (255,), width=6)
                m.pose(im.resize((round(a), round(b)), Image.LANCZOS), c - a / E / 2, z + h * (.12 + .40 * r))
                m.glyphe("A55", c, z + h * (.17 + .40 * r), h * .19, "f0e4c6")
        elif g == 2:
            for u in range(3): m.glyphe("A13", c + (u - 1) * p * .28, z + h * .06, h * .36, (ROUGE, "4a5f78", NOIR)[u]); 
            m.glyphe("I14", c, z + h * .52, h * .3, OR, large=p * .9)
        else:
            m.glyphe("C11", c, z + h * .08, h * .56, large=p * .8); m.glyphe("N5", c, z + h * .66, h * .24, "bf3f26")


def litanie(m, x, l, sa, debut):
    """La Litanie de Rê : le roi devant Rê, le grand disque avec le scarabée et le bélier, puis les colonnes."""
    if l > 5 and debut:
        face_a_face(m, x, 2.2, sa, "re"); m.rect(x + 2.2, m.bas, x + 2.215, m.haut, NOIR)
        c = x + 2.95; h = m.haut - m.bas
        m.glyphe("I14", c, m.haut - h * .17, h * .14, OR, large=1.2)
        m.glyphe("N5", c, m.bas + h * .30, min(1.25, h * .46), "c0452b", large=1.25)
        m.glyphe("L1", c - .2, m.bas + h * .40, .5, "2f5f86"); m.glyphe("C4", c + .24, m.bas + h * .40, .52, OR)
        m.glyphe("I3", c, m.bas + h * .08, h * .16, VERT, large=1.2)
        x, l = x + 3.7, l - 3.7
    corps(m, x, l, sa, T.LITANIE)


def formes_de_re(m, x, l, sa):
    """Les formes de Rê, debout dans leurs niches, au-dessus et au-dessous du texte."""
    H0 = m.haut - m.bas
    h = min(.85, H0 * .27)
    rang(m, x, l, m.haut - h - .02, h, sa, 3, noms=False); m.filet(m.haut - h - .04, x, x + l)
    m.texte([T.LITANIE] + sa.lettre(("re", "thot")), x, m.bas + h + .06, l, H0 - 2 * h - .14, .135)
    m.filet(m.bas + h + .05, x, x + l); rang(m, x, l, m.bas + .02, h, sa, 9, noms=False)


def bouche(m, x, l, sa):
    """L'ouverture de la bouche : le prêtre devant la statue du roi, sur deux registres si la paroi le permet."""
    H0 = m.haut - m.bas
    n = max(1, round(l / 2.4)); p = l / n
    for k in range(n):
        a, f = x + k * p, min(1.5, H0 * .66)
        if p < 1.3:
            m.texte(sa.lettre(), a, m.bas + .02, p, H0 - .03, .135); continue
        m.figure(("pretre_vase", "pretre_encens")[k % 2], a + p * .27, m.bas, f, 1, p * .5)
        m.rect(a + p * .56, m.bas, a + p * .96, m.bas + .1, NOIR); m.rect(a + p * .57, m.bas + .015, a + p * .95, m.bas + .085, BLEU)
        if k % 2: m.glyphe("A53", a + p * .76, m.bas + .1, f * .96, "f0e6cf", large=p * .38)
        else: m.figure("roi_trone", a + p * .75, m.bas + .02, f, -1, p * .46)
        m.texte([T.ENCENS] + sa.lettre(("osiris",)), a + .03, m.bas + f + .06, p - .06, H0 - f - .09, .125, debut=k)
        if k: m.rect(a - .01, m.bas, a + .01, m.haut, NOIR)


def pesee(m, x, l, sa):
    """Livre des Morts, chapitre 125 : la pesée du cœur devant Osiris."""
    H0 = m.haut - m.bas
    if l < 3.6: return corps(m, x, l, sa, T.OSIRIS_ROI)
    w = min(l, 6.2); f = min(1.55, H0 * .74)
    if l - w > .5: corps(m, x + w, l - w, sa, T.OSIRIS_ROI)
    m.figure("roi_fleurs", x + w * .08, m.bas, f * .92, 1, w * .16); m.figure("anubis", x + w * .22, m.bas, f * .97, 1, w * .15)
    m.figure("balance", x + w * .42, m.bas, f, 1, w * .28); m.figure("thot", x + w * .62, m.bas, f * .95, -1, w * .14)
    m.figure("naos_osiris", x + w * .84, m.bas, min(f * 1.24, H0 * .97), -1, w * .32)
    if H0 - f > .3: m.texte(T.dieu("thot") + sa.lettre(("osiris", "anubis")), x + .03, m.bas + f + .05, w * .66, H0 - f - .08, .125)


def vache(m, x, l, sa):
    """Le Livre de la Vache du Ciel : Nout en vache étoilée, soutenue par les dieux."""
    H0 = m.haut - m.bas
    if l < 1.8: return corps(m, x, l, sa, "N14-R8")
    w = min(l, H0 * 1.25); h = w * .62
    z = m.bas + .04
    m.glyphe("E1", x + w / 2, z, h * 1.05, "d9b25a", large=w * .96)
    for k in range(9): m.pose(etoile(round(.10 * E)), x + w * (.26 + .055 * k), z + h * .60)
    for u in (.36, .5, .64): m.glyphe("C11", x + w * u, z + .02, h * .40, VERT)
    if H0 - h > .5: m.texte(sa.lettre(("re",)), x + .02, z + h * 1.1 + .06, w - .04, H0 - h * 1.1 - .14, .125)
    if l - w > .3: corps(m, x + w, l - w, sa, "N14-R8")


def cortege(m, x, l, sa):
    """Toutânkhamon, paroi de l'est : les douze amis du palais tirent la momie du roi, sous un dais, dans sa barque."""
    H0 = m.haut - m.bas
    m.figure("barque", x + l * .70, m.bas + .16, H0 * .62, 1, l * .58)
    m.rect(x + l * .44, m.bas + .05, x + l * .97, m.bas + .15, NOIR); m.rect(x + l * .445, m.bas + .065, x + l * .965, m.bas + .135, "9a6233")
    for k in range(6): m.glyphe("A21", x + l * (.05 + .062 * k), m.bas + .02, min(1.15, H0 * .5), "f3ead6", regarde=-1)
    m.rect(x + .1, m.bas + .58, x + l * .5, m.bas + .60, NOIR)
    m.texte(sa.lettre(("osiris",)), x + .04, m.haut - H0 * .30, l - .08, H0 * .28, .15)


def ouverture_ay(m, x, l, sa):
    """Toutânkhamon, paroi du nord : Aÿ ouvre la bouche du roi, puis Nout l'accueille."""
    H0 = m.haut - m.bas
    f = min(1.85, H0 * .68)
    if l < 1.4:
        m.figure("nout", x + l / 2, m.bas, f, 1, l * .9)
        return m.texte(sa.titres, x + .05, m.bas + f + .05, l - .1, H0 - f - .08, .15)
    m.figure("pretre_vase", x + l * .26, m.bas, f, 1, l * .46)
    m.figure("osiris_isis" if l > 3.4 else "roi_trone", x + l * .72, m.bas, f, -1, l * .5)
    ay = T.ROIS["ay"]
    m.texte([f"R8-F35-{T.DEUX_TERRES}-<{ay[1]}>", f"{T.FILS_RE}-<{ay[2]}>-{T.VIE}"], x + .05, m.bas + f + .05, l * .45, H0 - f - .08, .15, 1)
    m.texte(sa.titres, x + l * .5, m.bas + f + .05, l * .47, H0 - f - .08, .15)


def babouins(m, x, l, sa):
    """Toutânkhamon, paroi de l'ouest : première heure de l'Amdouat, les douze babouins et la barque du scarabée."""
    H0 = m.haut - m.bas
    h = H0 * .30
    n = max(1, round(l / .62)); c = l / n
    for r in range(2):
        for k in range(n):
            a, z = x + k * c, m.bas + r * h
            m.rect(a, z + h - .014, a + c, z + h, NOIR); m.rect(a, z, a + .014, z + h, NOIR)
            m.glyphe("E36", a + c / 2, z + .04, h * .72, "8d9c9a", large=c * .8)
    m.rect(x + l - .014, m.bas, x + l, m.bas + 2 * h, NOIR)
    z = m.bas + 2 * h + .02
    m.glyphe("P3", x + l / 2, z + .02, H0 * .20, OR, large=l * .9); m.glyphe("L1", x + l / 2, z + H0 * .09, H0 * .13, BLEU)
    m.texte([T.AMDOUAT] + sa.titres, x + .03, z + H0 * .22, l - .06, m.haut - z - H0 * .22 - .02, .14)


def catalogue(m, x, l, sa):
    """Thoutmosis III : le répertoire des 741 divinités, chacune dans sa case, avec son nom et une étoile."""
    n, r = max(1, round(l / .36)), max(2, round((m.haut - m.bas) / .42))
    c, h = l / n, (m.haut - m.bas) / r
    for j in range(r):
        for k in range(n):
            a, z = x + k * c, m.bas + j * h
            m.rect(a, z, a + .008, z + h, ROUGE); m.rect(a, z + h - .008, a + c, z + h, ROUGE)
            m.glyphe(HABITANTS[(k * 7 + j * 3) % len(HABITANTS)], a + c * .62, z + .025, h * .58, large=c * .6)
            m.glyphe("N14", a + c * .2, z + h * .08, h * .2, ROUGE, large=c * .25)
            m.pose(H.ligne(("R8-O29", "N5:Z1", "Q1:D4", "G17-R14", "S34", "V30:N1", "I10-S43")[(k * 3 + j) % 7], h * .2 * E, "encre"), a + c * .22, z + h * .72)


def vie(m, x, l, sa, ident):
    """Les petites pièces de Ramsès III : cuisines, bateaux, champs d'Ialou, vases, harpistes."""
    H0 = m.haut - m.bas
    if ident == "Cd":
        for k in range(max(1, round(l / 1.1))):
            c = x + .55 + k * 1.1
            m.glyphe("Y7", c + .24, m.bas + .02, H0 * .62, "b5702c", large=.5); m.glyphe("A1", c - .2, m.bas + .02, H0 * .44, "a9562f", regarde=1)
        return m.texte(sa.lettre(("re",)), x + .02, m.haut - H0 * .32, l - .04, H0 * .30, .105)
    jeu = {"Ba": ("brasseuses", "potiers"), "Bb": ("peche",), "Ca": ("offrandes", "offrandes"), "Cb": ("porteur_ble",), "Cc": ("offrandes", "potiers"), "Ce": ("moisson",), "Cf": ("ane_scribe",), "Cg": ("porteur",), "Ch": ("offrandes", "porteur")}[ident]
    n = max(1, round(l / 1.9)) if len(jeu) > 1 else 1
    f = H0 * .60
    for k in range(n):
        m.figure(jeu[(k + (x > .2)) % len(jeu)], x + (k + .5) * l / n, m.bas + .02, f, 1, l / n * .95)
    m.texte(sa.lettre(("re",)), x + .02, m.bas + f + .08, l - .04, H0 - f - .1, .105)


def peuples(m, x, l, sa):
    """Livre des Portes, cinquième heure : Égyptiens, Asiatiques, Nubiens et Libyens."""
    h = min(1.2, (m.haut - m.bas) * .42)
    n = max(4, round(l / (h * .46))); n -= n % 4; p = l / n
    for k in range(n): m.glyphe("A21", x + (k + .5) * p, m.bas + .02, h * .95, ("a9522d", "d9a552", "4b352b", "e6cfa0")[k * 4 // n], large=p * .98)
    m.filet(m.bas + h + .05, x, x + l)
    bas = m.bas; m.bas += h + .05
    registres(m, x, l, sa, "S29-D58-Aa1:X1-O32", "portes"); m.bas = bas


def qadech(m, x, l, sa):
    """Abou Simbel, grande salle : le roi sur son char en bas, les offrandes au-dessus, les noms du roi en haut."""
    import decor as D
    H0 = m.haut - m.bas
    a = H0 * .38
    w = a * 1.75
    n = max(1, int(l // w)); p = l / n
    for k in range(n):
        if p < a * 1.2: corps(m, x, l, sa, sa.titres[0]); return
        pl = D.Planche(p, a, E, fin=2)
        D.char(pl, p * .22, .05, a * .86); c, _ = pl.rend()
        c = (c * 255).astype(np.uint8)
        v = np.abs(c.astype(int) - rvb(D.FOND)).sum(-1) > 26
        m.pose(Image.fromarray(np.dstack([c, v * 255]).astype(np.uint8)), x + k * p, m.bas + .03)
    m.filet(m.bas + a + .05, x, x + l)
    bas, haut = m.bas, m.haut
    m.bas, m.haut = bas + a + .06, haut - H0 * .2
    dieux(m, x, l, sa, ("re", "hathor", "horus", "isis", "thot", "osiris"))
    m.filet(m.haut + .03, x, x + l)
    noms = T.noms(sa.roi)
    u = H0 * .2 / 5.2
    n = max(1, round(l / (u * 2.4)))
    for k in range(n):
        c = H.cartouche(noms[1 + k % 2], u * E * (1 if k % 2 == 0 else .92)); k0 = min(1, (H0 * .17 * E) / c.height)
        c = c.resize((round(c.width * k0), round(c.height * k0)), Image.LANCZOS)
        a = x + (k + .5) * l / n - c.width / E / 2
        m.pose(c, a, m.haut + .06); m.nomme(a, m.haut + .06, a + c.width / E, m.haut + .06 + c.height / E, f"{sa.roi}:{1 + k % 2}")
    m.bas, m.haut = bas, haut


# ------------------------------------------------------------------ une salle, une paroi

def sans_accent(t):
    return unicodedata.normalize("NFD", t.lower()).encode("ascii", "ignore").decode()


def remplit(m, x, l, sa, tombe, cote, premier):
    d, i = sans_accent(sa.s["decor"]), sa.s["id"]
    dit = lambda *mots: any(q in d for q in mots)
    if tombe == "kv62": return (cortege if l > 2.5 and cote == "g" else ouverture_ay if cote == "d" else babouins)(m, x, l, sa)
    if tombe == "kv11" and i in ("Ba", "Bb") or tombe == "kv11" and re.match("C[a-h]", i): return vie(m, x, l, sa, i)
    if dit("catalogue"): return catalogue(m, x, l, sa)
    if dit("frise de khekerou"): return None
    if dit("qadesh"): return qadech(m, x, l, sa)
    if dit("peuples"): return peuples(m, x, l, sa)
    if dit("djed"):
        m.glyphe("R11", x + l * .16, m.bas + .02, (m.haut - m.bas) * .8, large=l * .3); return face_a_face(m, x + l * .3, l * .7, sa, "osiris")
    if dit("litanie") and tombe not in ("kv34",): return formes_de_re(m, x, l, sa) if i == "C" else litanie(m, x, l, sa, premier)
    if dit("bouche"): return bouche(m, x, l, sa)
    if dit("livre des morts"): return pesee(m, x, l, sa) if l > 3.6 else dieux(m, x, l, sa)
    if dit("chapitres"): return pesee(m, x, l, sa)
    if dit("vache") and not dit("portes"): return vache(m, x, l, sa)
    if dit("cavernes", "de la terre"): return registres(m, x, l, sa, T.AMDOUAT, "cavernes")
    if dit("portes"): return registres(m, x, l, sa, "S29-D58-Aa1:X1-O32", "portes")
    if dit("amdouat", "barque solaire"): return registres(m, x, l, sa, T.AMDOUAT, "amdouat")
    if dit("devant osiris"): return dieux(m, x, l, sa, ("osiris",))
    if dit("hathor, isis"): return dieux(m, x, l, sa, ("hathor", "isis", "osiris", "horus"))
    if dit("hathor, nout"): return dieux(m, x, l, sa, ("hathor", "nout", "anubis", "osiris")) if "nout" in T.DIEUX else dieux(m, x, l, sa, ("hathor", "isis", "anubis", "osiris"))
    if tombe == "abou_simbel": return dieux(m, x, l, sa, ("re", "thot", "hathor", "horus", "isis"))
    return dieux(m, x, l, sa)


def paroi(tombe, fond, style, salle, cote):
    plan = salle[cote]
    m = Mur(len(plan), salle["hauteur"], fond.lstrip("#"), style)
    m.cadre()
    sa = Salle(tombe, salle)
    if cote == "d": sa.alea = np.random.default_rng(7 + sum(map(ord, tombe + salle["id"])))
    pans = [(q.start(), q.end() - q.start()) for q in re.finditer("m+", plan)] or [(0, len(plan))]
    for n, (x, l) in enumerate(pans): remplit(m, x + .02, l - .04, sa, tombe, cote, n == 0)
    return m


def pilier(tombe, fond, style, salle, k):
    m = Mur(1, salle["hauteur"], fond.lstrip("#"), style)
    m.cadre()
    sa = Salle(tombe, salle)
    H0 = m.haut - m.bas
    if style == "papyrus" and tombe != "kv35":
        rangs = max(3, round(H0 / .5)); h = H0 / rangs
        for r in range(rangs):
            rang(m, .06, .88, m.bas + r * h + .02, h * .92, sa, k * 3 + r, noms=False); m.filet(m.bas + r * h + .01, .04, .96)
    else:
        f = min(1.75, H0 * .72)
        qui = ("hathor", "osiris", "anubis", "isis") if tombe in ("kv35", "wv22") else ("osiris", "re", "isis", "anubis")
        roi = k == 3 and tombe not in ("kv35", "wv22")
        # Un pilier très haut porte deux figures, l'une sur l'autre.
        etages = 2 if H0 > 4.2 else 1
        pas = H0 / etages
        for e in range(etages):
            z = m.bas + e * pas; f = min(1.75, pas * .70)
            q = qui[(k + e) % 4]
            m.figure("roi_fleurs" if roi and e == 0 else DIEU_DE[q], .5, z, f, 1 if k % 2 else -1, .86)
            m.texte((sa.titres if roi and e == 0 else T.dieu(q)) + sa.titres, .08, z + f + .05, .84, pas - f - .1, .135, 1 if k % 2 else -1, debut=e)
            if e: m.filet(z, .04, .96)
        for a in (.03, .955): m.rect(a, m.bas, a + .015, m.haut, NOIR)
    return m


def peint(m, graine):
    """Le dessin sur son enduit, avec un léger grain ; puis le même au trait rouge sur le quadrillage des dessinateurs."""
    rng = np.random.default_rng(graine)
    a = np.asarray(m.im, np.float32)
    h, l = a.shape[:2]
    grain = nd.zoom(rng.normal(0, 1, (h // 9 + 3, l // 9 + 3)), 9, order=1)[:h, :l] * 3 + rng.normal(0, 2.2, (h, l))
    fond = np.array(rvb(m.fond), np.float32) + grain[..., None]
    q = a[..., 3:] / 255 * .96
    c = fond * (1 - q) + (a[..., :3] + grain[..., None] * .8) * q
    t = round(m.l * LARGE), round(m.h * HAUTE)
    couleur = Image.fromarray(c.clip(0, 255).astype(np.uint8)).resize(t, Image.LANCZOS)
    # Trait : là où la couleur ou l'opacité change brusquement.
    g = a[..., :3].mean(-1) * a[..., 3] / 255 + (255 - a[..., 3]) * .9
    b = np.hypot(nd.sobel(g, 0), nd.sobel(g, 1))
    b = np.clip(b / 420 - .12, 0, 1)
    y, x = np.mgrid[0:h, 0:l]
    maille = E * .14
    grille = ((y % maille) < 2.2) | ((x % maille) < 2.2)
    p = np.array(rvb("e9dfc8"), np.float32) + grain[..., None]
    p = np.where(grille[..., None], p * .74 + np.array(rvb("c9543a")) * .26, p)
    p = p * (1 - b[..., None]) + np.array(rvb("98301d"), np.float32) * b[..., None]
    return couleur, Image.fromarray(p.clip(0, 255).astype(np.uint8)).resize((max(1, t[0] // 2), max(1, t[1] // 2)), Image.BOX)


def une(tache):
    tombe, fond, style, salle, quoi = tache
    m = pilier(tombe, fond, style, salle, int(quoi[1])) if quoi[0] == "p" else paroi(tombe, fond, style, salle, quoi)
    return salle["id"], quoi, m.noms, peint(m, sum(map(ord, tombe + salle["id"] + quoi)))


def assemble(tombe, plan, sortie, pool):
    taches = [(tombe, plan["fond"], plan["style"], s, q) for s in plan["salles"] for q in ["g", "d"] + ([f"p{k}" for k in range(4)] if s["piliers"] and tombe != "abou_simbel" else [])]
    morceaux = pool.map(une, taches, chunksize=1)
    # Rangées de même hauteur, dans une image large d'au plus 4096 pixels ; tout est pair, pour que le trait tombe juste.
    morceaux.sort(key=lambda q: -q[3][0].height)
    large = 4096 if sum(q[3][0].width * q[3][0].height for q in morceaux) > 3e6 else 2048
    x = y = rang_ = 0
    places, jeu = {}, 8
    for ident, quoi, _, (c, _) in morceaux:
        if x + c.width > large: x, y, rang_ = 0, y + rang_ + jeu, 0
        places.setdefault(ident, {})[quoi] = [x, y, c.width, c.height]
        x += c.width + jeu; x += x % 2
        rang_ = max(rang_, c.height + c.height % 2)
    w = max(p[0] + p[2] for s in places.values() for p in s.values()); w += w % 2
    haut = y + rang_
    A, B = Image.new("RGB", (w, haut), rvb(plan["fond"].lstrip("#"))), Image.new("RGB", (w // 2, haut // 2), rvb("e9dfc8"))
    for ident, quoi, _, (c, t) in morceaux:
        p = places[ident][quoi]
        A.paste(c, (p[0], p[1])); B.paste(t, (p[0] // 2, p[1] // 2))
    sortie.mkdir(parents=True, exist_ok=True)
    A.save(sortie / f"{tombe}.webp", quality=88, method=4); B.save(sortie / f"{tombe}_trait.webp", quality=80, method=4)
    lignes = ",\n".join(f'  {json.dumps(i)}: {json.dumps(p)}' for i, p in sorted(places.items()))
    (sortie / f"{tombe}.json").write_text("{\n" + lignes + "\n}\n")
    noms = ",\n".join(f'  {json.dumps(i + "/" + q)}: {json.dumps(n)}' for i, q, n, _ in sorted(morceaux, key=lambda q: q[:2]) if n)
    (sortie / f"{tombe}_noms.json").write_text("{\n" + noms + "\n}\n")
    print(tombe, A.size, (sortie / f"{tombe}.webp").stat().st_size // 1024, "Ko", flush=True)


if __name__ == "__main__":
    plans = json.loads((ICI / "plans.json").read_text())
    choix = [a for a in sys.argv[1:] if a != "essai"] or list(plans)
    sortie = Path("/tmp/tombes") if "essai" in sys.argv else RACINE / "game/assets/tombes"
    with Pool() as pool:
        for t in choix: assemble(t, plans[t], sortie, pool)
