"""Le décor de Karnak, dessiné à plat : figures, cartouches, frises. Chaque planche rend une image en couleurs et un masque de relief.

Une planche se dessine quatre fois trop grande puis se réduit. Mesures en mètres, l'origine en bas à gauche ; les figures sont de profil.
Dessins originaux, d'après les conventions du Nouvel Empire ; les signes sont inventés, sauf les cartouches, simplifiés.
"""
import math
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

FOND, PEAU, BLANC, BLEU, OR, ROUGE, VERT, NOIR = "efe0bb", "a9522d", "f8f0da", "2f6f95", "e3ab35", "b5381f", "3f8a63", "2b1c16"
TURQUOISE = "3aa39a"


def rvb(h):
    return tuple(int(h[i:i + 2], 16) for i in (0, 2, 4))


class Planche:
    """Une surface à décorer, de « large » par « haut » mètres, à « ppm » pixels par mètre."""

    def __init__(self, large, haut, ppm, fond=FOND, fin=3):
        self.large, self.haut, self.ppm, self.fin = large, haut, ppm, fin
        self.e = ppm * fin
        taille = (round(large * self.e), round(haut * self.e))
        self.im, self.mk = Image.new("RGB", taille, rvb(fond)), Image.new("L", taille, 0)
        self.d, self.m = ImageDraw.Draw(self.im), ImageDraw.Draw(self.mk)

    def p(self, x, z):
        return x * self.e, (self.haut - z) * self.e

    def poly(self, pts, coul, relief=255):
        q = [self.p(*a) for a in pts]
        self.d.polygon(q, fill=rvb(coul))
        if relief is not None:
            self.m.polygon(q, fill=relief)

    def rect(self, x0, z0, x1, z1, coul, relief=255):
        self.poly([(x0, z0), (x1, z0), (x1, z1), (x0, z1)], coul, relief)

    def rond(self, x, z, rx, rz, coul, relief=255):
        a, b = self.p(x - rx, z + rz), self.p(x + rx, z - rz)
        self.d.ellipse([a, b], fill=rvb(coul))
        if relief is not None:
            self.m.ellipse([a, b], fill=relief)

    def trait(self, pts, ep, coul, relief=255):
        q = [self.p(*a) for a in pts]
        w = max(1, round(ep * self.e))
        self.d.line(q, fill=rvb(coul), width=w, joint="curve")
        if relief is not None:
            self.m.line(q, fill=relief, width=w, joint="curve")

    def rend(self):
        """Couleurs (0 à 1), masque de relief (0 à 1)."""
        t = (round(self.large * self.ppm), round(self.haut * self.ppm))
        return np.asarray(self.im.resize(t, Image.BOX), np.float32) / 255, np.asarray(self.mk.resize(t, Image.BOX), np.float32) / 255


def figure(pl, x, z, h, sens=1, qui="roi", geste="offre"):
    """Un personnage debout, haut de h (couronne non comprise), les pieds en (x, z), tourné vers la droite si sens = 1."""
    def P(*pts):
        return [(x + sens * u * h, z + v * h) for u, v in pts]
    femme, momie = qui in ("mout",), qui in ("khonsou", "ptah")
    peau = {"roi": PEAU, "amon": BLEU, "mout": "d99a52", "khonsou": VERT, "min": NOIR}.get(qui, PEAU)
    robe = ROUGE if femme else BLANC
    if momie:
        pl.poly(P((-.07, 0), (.12, 0), (.12, .03), (.06, .05), (.075, .5), (.10, .74), (-.10, .74), (-.075, .5)), robe)
        pl.trait(P((-.085, .6), (.085, .6)), .012 * h, ROUGE, None)
    elif femme:
        pl.poly(P((-.10, 0), (.0, 0), (.0, .03), (-.05, .06), (-.10, .06)), peau)
        pl.poly(P((.0, 0), (.13, 0), (.12, .03), (.05, .06), (.0, .06)), peau)
        pl.poly(P((-.09, .06), (.075, .06), (.065, .45), (.08, .74), (-.08, .74), (-.065, .45)), robe)
        for v in (.12, .2, .28, .36):
            pl.trait(P((-.085, v), (.07, v)), .008 * h, OR, None)
    else:
        for u, r in ((-.13, 1), (.10, 1)):              # jambes en marche
            pl.poly(P((u - .035, 0), (u + .10, 0), (u + .085, .03), (u + .03, .05), (u * .35 + .045, .30), (u * .3 + .05, .46), (u * .3 - .06, .46), (u * .6 - .04, .26), (u - .025, .06)), peau)
        pl.poly(P((-.085, .50), (.085, .50), (.17, .30), (.03, .27), (-.10, .30)), BLANC)      # pagne à devanteau
        pl.poly(P((.03, .49), (.085, .49), (.17, .30), (.09, .27)), OR)
        pl.trait(P((-.085, .50), (.09, .50)), .022 * h, OR)
        if qui == "roi":
            pl.trait(P((-.08, .46), (-.15, .22), (-.16, .08)), .02 * h, BLANC)                 # queue de taureau
    # Buste de face, large d'épaules
    pl.poly(P((-.075, .49), (.075, .49), (.09, .62), (.155, .775), (.04, .81), (-.04, .81), (-.155, .775), (-.09, .62)), robe if momie else peau)
    if qui == "amon":
        pl.poly(P((-.08, .52), (.08, .52), (.10, .68), (-.10, .68)), OR)
        for v in (.55, .6, .65):
            pl.trait(P((-.085, v), (.085, v)), .01 * h, ROUGE, None)
    # Collier large
    pl.poly(P((-.095, .79), (.095, .79), (.075, .725), (0, .70), (-.075, .725)), TURQUOISE)
    pl.trait(P((-.085, .755), (0, .728), (.085, .755)), .012 * h, OR, None)
    # Tête de profil
    cou = P((-.03, .79), (.035, .79), (.03, .86), (-.03, .86))
    pl.poly(cou, peau)
    pl.poly(P((-.045, .855), (.03, .845), (.058, .862), (.056, .885), (.072, .895), (.055, .925), (.05, .965), (-.02, .985), (-.06, .95)), peau)
    pl.poly(P((.018, .918), (.042, .913), (.042, .922), (.02, .928)), NOIR, None)
    if qui in ("amon", "ptah", "min"):
        pl.poly(P((.035, .85), (.055, .862), (.075, .79), (.06, .78)), BLEU)                   # barbe divine
    if qui == "roi":
        pl.poly(P((-.075, .94), (-.02, .955), (.05, .955), (.06, .99), (.02, 1.10), (-.05, 1.15), (-.10, 1.12), (-.085, 1.02)), BLEU)   # couronne bleue
        pl.trait(P((-.07, .945), (.055, .96)), .016 * h, OR)
        pl.trait(P((.055, .965), (.085, .985), (.075, 1.02)), .014 * h, OR)
        pl.trait(P((-.07, .945), (-.12, .85), (-.11, .74)), .012 * h, ROUGE)
    elif qui == "amon":
        pl.poly(P((-.065, .95), (.055, .95), (.055, 1.0), (-.05, 1.0)), ROUGE)
        for u in (-.045, .01):                          # les deux hautes plumes
            pl.poly(P((u, 1.0), (u + .05, 1.0), (u + .055, 1.30), (u + .03, 1.35), (u - .002, 1.30)), OR)
            for v in (1.05, 1.1, 1.15, 1.2, 1.25):
                pl.trait(P((u + .004, v), (u + .05, v)), .009 * h, BLEU if round(v * 20) % 2 else VERT, None)
    elif qui == "mout":
        pl.poly(P((-.075, .97), (-.02, .995), (.045, .97), (-.02, .93), (-.045, .80), (-.10, .74), (-.09, .88)), NOIR)
        pl.poly(P((-.05, .985), (.04, .985), (.05, 1.06), (-.055, 1.12), (-.06, 1.05)), ROUGE)
        pl.poly(P((-.035, 1.05), (.03, 1.05), (.02, 1.17), (-.005, 1.25), (-.03, 1.17)), BLANC)
    elif qui == "khonsou":
        pl.rond(x - sens * .005 * h, z + 1.05 * h, .06 * h, .06 * h, ROUGE)
        pl.trait(P((-.075, 1.03), (-.04, .995), (.03, .995), (.065, 1.03)), .02 * h, OR)
        pl.poly(P((-.06, .95), (-.03, .985), (-.05, .74), (-.075, .74)), BLEU)
    # Bras et ce qu'ils tiennent
    if geste == "offre":
        pl.trait(P((.13, .765), (.20, .66), (.33, .73)), .042 * h, peau)
        pl.trait(P((-.12, .765), (.05, .62), (.30, .66)), .042 * h, peau)
        for u, v in ((.35, .76), (.33, .69)):
            pl.rond(x + sens * u * h, z + v * h, .032 * h, .032 * h, OR)
    elif geste == "sceptre":
        pl.trait(P((.13, .765), (.19, .64), (.27, .62)), .042 * h, peau)
        pl.trait(P((.27, 0), (.27, .90)), .017 * h, OR)
        pl.trait(P((.235, .93), (.27, .90), (.30, .915)), .02 * h, OR)
        pl.trait(P((-.13, .765), (-.17, .62), (-.16, .47)), .042 * h, peau)
        pl.trait(P((-.16, .45), (-.16, .35)), .014 * h, OR)
        pl.rond(x - sens * .16 * h, z + .455 * h, .02 * h, .028 * h, OR)
    elif geste == "adore":
        pl.trait(P((.13, .765), (.22, .70), (.28, .86)), .042 * h, peau)
        pl.trait(P((-.12, .765), (.10, .66), (.22, .84)), .042 * h, peau)
    elif geste == "frappe":                             # la massue levée, l'autre main tient les vaincus par les cheveux
        pl.trait(P((-.13, .775), (-.27, .86), (-.23, 1.02)), .045 * h, peau)
        pl.trait(P((-.28, .97), (-.08, 1.12)), .018 * h, OR)
        pl.rond(x - sens * .07 * h, z + 1.13 * h, .035 * h, .045 * h, BLANC)
        pl.trait(P((.13, .765), (.25, .66), (.38, .62)), .045 * h, peau)
        pl.trait(P((.38, .30), (.38, .74)), .013 * h, OR)
        for k in range(4):
            u = .40 + .055 * k
            pl.poly(P((u - .05, 0), (u + .10, 0), (u + .06, .14), (u + .035, .33), (u - .045, .33), (u - .05, .14)), (PEAU, "c98a4b", "8a4527", "d3a062")[k])
            pl.rond(x + sens * u * h, z + .39 * h, .042 * h, .05 * h, (PEAU, "c98a4b", "8a4527", "d3a062")[k])
            pl.poly(P((u - .05, .39), (u + .02, .46), (u + .035, .42), (u - .01, .37)), NOIR)
            pl.trait(P((u, .30), (u + .09, .40), (u + .10, .50)), .028 * h, (PEAU, "c98a4b", "8a4527", "d3a062")[k])


def signes(pl, x, z, l, h, graine=0, taille=.32, cadre=True):
    """Des colonnes de signes inventés, lus de haut en bas, dans un rectangle de l par h mètres."""
    alea = np.random.default_rng(graine)
    n = max(1, round(l / (taille * 1.25)))
    pas = l / n
    for c in range(n):
        if cadre:
            pl.trait([(x + c * pas, z), (x + c * pas, z + h)], .022, NOIR)
        u0 = x + (c + .5) * pas
        v = z + h - taille * .55
        while v > z + taille * .45:
            signe(pl, u0, v, taille * .84, int(alea.integers(12)), (BLEU, ROUGE, NOIR, VERT, BLEU)[int(alea.integers(5))])
            v -= taille * 1.02
    if cadre:
        pl.trait([(x + l, z), (x + l, z + h)], .022, NOIR)


def signe(pl, x, z, t, k, coul):
    q = lambda u, v: (x + u * t, z + v * t)
    if k == 0:
        pl.rond(x, z, .4 * t, .4 * t, ROUGE); pl.rond(x, z, .13 * t, .13 * t, FOND, 0)
    elif k == 1:
        for v in (-.28, 0, .28): pl.trait([q(-.45 + .15 * i, v + (.07 if i % 2 else -.07)) for i in range(7)], .1 * t, BLEU)
    elif k == 2:                                        # ankh
        pl.trait([q(0, -.48), q(0, .1)], .13 * t, coul); pl.trait([q(-.32, .04), q(.32, .04)], .13 * t, coul)
        pl.rond(x, z + .29 * t, .18 * t, .21 * t, coul); pl.rond(x, z + .28 * t, .08 * t, .11 * t, FOND, 0)
    elif k == 3:                                        # oiseau
        pl.poly([q(-.45, -.12), q(-.1, .16), q(.05, .42), (x + .25 * t, z + .42 * t), q(.42, .30), q(.22, .24), q(.2, -.05), q(-.02, -.2)], coul)
        pl.trait([q(.02, -.18), q(.02, -.45), q(.2, -.45)], .07 * t, coul)
    elif k == 4:                                        # roseau
        pl.poly([q(-.05, -.48), q(.05, -.48), q(.06, -.05), q(.24, .3), q(.05, .48), q(-.12, .3)], coul)
    elif k == 5:                                        # bouche
        pl.poly([q(-.46, 0), q(-.2, .16), q(.2, .16), q(.46, 0), q(.2, -.16), q(-.2, -.16)], ROUGE)
    elif k == 6:                                        # pain
        pl.poly([q(-.35, -.18), q(.35, -.18), q(.28, .08), q(0, .2), q(-.28, .08)], coul)
    elif k == 7:                                        # œil
        pl.poly([q(-.45, 0), q(-.12, .2), q(.22, .16), q(.45, 0), q(.1, -.14), q(-.15, -.14)], BLANC); pl.rond(x, z + .02 * t, .13 * t, .13 * t, NOIR)
        pl.trait([q(-.45, .02), q(-.12, .22), q(.22, .18), q(.45, 0)], .06 * t, coul)
    elif k == 8:                                        # cobra
        pl.trait([q(-.4, -.4), q(-.1, -.44), q(.1, -.2), q(-.05, .1), q(.12, .38), q(.32, .36)], .14 * t, coul)
    elif k == 9:                                        # maison
        pl.trait([q(-.1, -.3), q(-.38, -.3), q(-.38, .3), q(.38, .3), q(.38, -.3), q(.15, -.3)], .11 * t, coul)
    elif k == 10:                                       # scarabée
        pl.rond(x, z - .06 * t, .27 * t, .33 * t, coul); pl.rond(x, z + .32 * t, .15 * t, .13 * t, coul)
        for s in (-1, 1):
            for v in (-.3, -.05, .2): pl.trait([q(s * .2, v), q(s * .42, v + .1)], .05 * t, coul)
    else:                                               # plume
        pl.poly([q(-.1, -.48), q(.03, -.48), q(.1, .3), q(-.04, .48), q(-.2, .34)], coul)


def cartouche(pl, x, z, l, h, graine=0, fond=OR, sable=True):
    """Le nom du roi dans son anneau de corde, debout ; coiffé d'un disque et de deux plumes si « sable »."""
    e = l * .1
    for d, c in ((0, BLEU), (e, fond)):
        r = l / 2 - d
        pl.rond(x, z + l / 2, r, r, c, 255 if d == 0 else 110)
        pl.rond(x, z + h - l / 2, r, r, c, 255 if d == 0 else 110)
        pl.rect(x - r, z + l / 2, x + r, z + h - l / 2, c, 255 if d == 0 else 110)
    pl.rect(x - l * .55, z - e * 1.4, x + l * .55, z, BLEU)
    alea = np.random.default_rng(graine)
    n = max(3, int((h - l * .5) / (l * .55)))
    for k in range(n):
        v = z + h - l * .42 - k * (h - l * .75) / (n - 1)
        signe(pl, x, v, l * .52, (0, 7, 2, 11, 1, 6, 3)[(k + graine) % 7], (ROUGE, BLEU, NOIR)[int(alea.integers(3))])
    if sable:
        pl.rond(x, z + h + l * .22, l * .2, l * .2, ROUGE)
        for s in (-1, 1):
            pl.poly([(x + s * l * .06, z + h + .05 * l), (x + s * l * .46, z + h + .12 * l), (x + s * l * .5, z + h + .7 * l), (x + s * l * .3, z + h + .86 * l), (x + s * l * .14, z + h + .6 * l)], TURQUOISE)


def frise(pl, z, h, sorte="khekerou"):
    """Une bande sur toute la largeur."""
    if sorte == "khekerou":
        n = max(3, round(pl.large / (h * .42))); p = pl.large / n
        for k in range(n):
            x = (k + .5) * p
            c = (BLEU, VERT, ROUGE)[k % 3]
            pl.poly([(x - p * .3, z), (x + p * .3, z), (x + p * .12, z + h * .4), (x + p * .3, z + h * .72), (x + p * .12, z + h), (x - p * .12, z + h), (x - p * .3, z + h * .72), (x - p * .12, z + h * .4)], c)
            pl.rect(x - p * .16, z + h * .4, x + p * .16, z + h * .48, OR)
    elif sorte == "blocs":
        n = max(4, round(pl.large / (h * 1.5))); p = pl.large / n
        pl.rect(0, z, pl.large, z + h, NOIR, 80)
        for k in range(n):
            pl.rect(k * p + p * .08, z + h * .14, (k + 1) * p - p * .08, z + h * .86, (BLEU, OR, ROUGE, OR, VERT, OR)[k % 6], 180)
    elif sorte == "uraeus":
        n = max(3, round(pl.large / (h * .5))); p = pl.large / n
        for k in range(n):
            x = (k + .5) * p
            pl.poly([(x - p * .3, z), (x + p * .3, z), (x + p * .22, z + h * .5), (x + p * .3, z + h * .68), (x, z + h * .72), (x - p * .28, z + h * .5)], (BLEU, VERT)[k % 2])
            pl.rond(x, z + h * .84, p * .22, p * .22, ROUGE)


def feuilles(pl, z, h, coul=(VERT, BLEU), n=None):
    """Les sépales pointus au pied d'une colonne ou d'un chapiteau."""
    n = n or max(4, round(pl.large / (h * .55))); p = pl.large / n
    for rang, (r, c) in enumerate(((1, coul[0]), (.72, OR), (.5, coul[1]))):
        for k in range(n + 1):
            x = k * p
            pl.poly([(x - p * .5 * r, z), (x + p * .5 * r, z), (x + p * .42 * r, z + h * r * .4), (x, z + h * r), (x - p * .42 * r, z + h * r * .4)], c, 255 - 60 * rang)
    for k in range(n):
        x = (k + .5) * p
        pl.poly([(x - p * .22, z), (x + p * .22, z), (x, z + h * .8)], ROUGE, 120)


def table(pl, x, z, h):
    """Un guéridon d'offrandes entre deux personnages."""
    pl.trait([(x, z), (x, z + h * .55)], h * .06, ROUGE); pl.poly([(x - h * .13, z), (x + h * .13, z), (x, z + h * .12)], ROUGE)
    pl.rect(x - h * .25, z + h * .55, x + h * .25, z + h * .6, OR)
    for k, c in enumerate((BLANC, OR, VERT, BLANC, ROUGE)):
        pl.poly([(x - h * .23 + k * h * .095, z + h * .6), (x - h * .14 + k * h * .095, z + h * .6), (x - h * .15 + k * h * .095, z + h * .92), (x - h * .2 + k * h * .095, z + h * .97)], c)


def barque(pl, x, z, l):
    """La barque sacrée d'Amon sur les épaules des prêtres."""
    h = l * .11
    for k in range(9):
        figure(pl, x - l * .38 + k * l * .095, z, l * .155, 1, "pretre", "adore")
    y = z + l * .145
    pl.rect(x - l * .46, y, x + l * .46, y + l * .012, OR)
    pl.poly([(x - l * .5, y + h * 1.25), (x - l * .44, y + h * .5), (x - l * .3, y + h * .12), (x + l * .3, y + h * .12), (x + l * .44, y + h * .5), (x + l * .5, y + h * 1.25), (x + l * .42, y + h * .75), (x + l * .28, y + h * .42), (x - l * .28, y + h * .42), (x - l * .42, y + h * .75)], OR)
    for s in (-1, 1):                                   # têtes de bélier en proue et en poupe
        pl.rond(x + s * l * .5, y + h * 1.35, l * .025, l * .03, OR); pl.trait([(x + s * l * .48, y + h * 1.3), (x + s * l * .47, y + h * 1.02)], l * .018, BLEU)
        pl.rond(x + s * l * .5, y + h * 1.75, l * .018, l * .018, ROUGE)
    pl.rect(x - l * .12, y + h * .4, x + l * .12, y + h * 1.7, BLANC); pl.rect(x - l * .135, y + h * 1.7, x + l * .135, y + h * 1.9, BLEU)
    pl.rect(x - l * .10, y + h * .5, x + l * .10, y + h * .62, ROUGE); pl.rond(x, y + h * 1.15, l * .035, l * .035, ROUGE)
    for s in (-1, 1): pl.poly([(x + s * l * .04, y + h * 1.0), (x + s * l * .11, y + h * 1.25), (x + s * l * .11, y + h * 1.45), (x + s * l * .035, y + h * 1.3)], TURQUOISE)


def char(pl, x, z, h):
    """Le roi sur son char, l'arc tendu, les chevaux cabrés."""
    for d, c in ((.10, "8a4a28"), (0, "e9dcc0")):       # deux chevaux
        q = lambda u, v: (x + (u + d) * h, z + (v + d * .5) * h)
        # Croupe ronde, ventre levé, encolure arquée, tête ramenée vers le poitrail
        pl.poly([q(.56, .36), q(.58, .46), q(.66, .51), q(.78, .50), q(.94, .54), q(1.03, .64), q(1.08, .75), q(1.16, .81), q(1.22, .80), q(1.27, .74), q(1.33, .64),
                 q(1.30, .60), q(1.25, .63), q(1.19, .67), q(1.18, .60), q(1.19, .50), q(1.14, .40), q(1.04, .36), q(.86, .37), q(.74, .33), q(.62, .29)], c)
        for a, b, e in (((.61, .36), (.54, .17), (.47, .02)), ((.68, .36), (.69, .17), (.62, .02)), ((1.10, .43), (1.30, .42), (1.35, .29)), ((1.05, .42), (1.22, .33), (1.22, .20))):
            pl.trait([q(*a), q(*b), q(*e)], .06 * h, c)
        pl.trait([q(.57, .45), q(.48, .36), q(.46, .18)], .05 * h, NOIR)
        pl.trait([q(.98, .62), q(1.05, .77), q(1.15, .84)], .035 * h, NOIR)
        pl.trait([q(1.16, .84), q(1.17, .95)], .06 * h, BLEU)
        pl.poly([q(.70, .52), q(.93, .55), q(.95, .38), q(.72, .35)], ROUGE)
    pl.rond(x, z + .2 * h, .2 * h, .2 * h, OR); pl.rond(x, z + .2 * h, .16 * h, .16 * h, FOND, 0)
    for a in range(3):
        w = a * math.pi / 3
        pl.trait([(x - .17 * h * math.cos(w), z + .2 * h - .17 * h * math.sin(w)), (x + .17 * h * math.cos(w), z + .2 * h + .17 * h * math.sin(w))], .025 * h, OR)
    pl.poly([(x - .22 * h, z + .26 * h), (x + .16 * h, z + .26 * h), (x + .2 * h, z + .55 * h), (x - .1 * h, z + .5 * h)], BLEU)
    pl.trait([(x + .15 * h, z + .3 * h), (x + .62 * h, z + .42 * h)], .035 * h, OR)
    figure(pl, x - .03 * h, z + .28 * h, .72 * h, 1, "roi", "arc")
    pl.trait([(x + .02 * h, z + .82 * h), (x + .34 * h, z + .84 * h)], .032 * h, PEAU)
    pl.trait([(x + .28 * h, z + .58 * h), (x + .40 * h, z + .72 * h), (x + .42 * h, z + .84 * h), (x + .40 * h, z + .96 * h), (x + .28 * h, z + 1.10 * h)], .025 * h, ROUGE)
    pl.trait([(x + .28 * h, z + .58 * h), (x - .06 * h, z + .84 * h), (x + .28 * h, z + 1.10 * h)], .008 * h, BLANC, None)


# ------------------------------------------------------------------ les planches

def scene(pl, x, z, l, h, graine, qui="amon", inverse=False):
    """Le roi devant un dieu, la table entre eux, les textes au-dessus."""
    s = -1 if inverse else 1
    c = x + l / 2
    f = h * .60
    figure(pl, c - s * l * .27, z, f, s, "roi", ("offre", "adore")[graine % 2])
    figure(pl, c + s * l * .30, z, f, -s, qui, "sceptre")
    table(pl, c + s * l * .02, z, f * .55)
    signes(pl, c + s * l * .03 - l * .10, z + f * .98, l * .2, h - f * 1.0, graine, h * .05)
    signes(pl, c - s * l * .36 - l * .1, z + f * 1.24, l * .22, h - f * 1.26, graine + 3, h * .05)


def colonne(grande, sorte="scenes", ppm=80):
    """Décor déroulé d'une colonne : le tour en largeur, la hauteur jusqu'à l'abaque."""
    tour, haut = (2 * math.pi * 1.75, 19.6) if grande else (2 * math.pi * 1.35, 14.0)
    pl = Planche(tour, haut, ppm)
    pied = .5 if grande else .4
    lien, bas = (15.0, 16.0) if grande else (10.9, 11.7)
    feuilles(pl, pied, 2.0 if grande else 1.6)
    z = pied + (2.2 if grande else 1.75)
    pl.rect(0, z, tour, z + .12, ROUGE); pl.rect(0, z + .16, tour, z + .3, BLEU)
    z += .42
    if sorte == "cartouches":
        n = 4
        for k in range(n):
            cartouche(pl, (k + .5) * tour / n, z + .3, tour / n * .52, lien - z - 2.1, k)
            if k % 2 == 0: signes(pl, (k + 1) * tour / n - .16, z, .32, lien - z - .5, 40 + k, .3)
    else:
        rangs = ((z, 2.2), (z + 2.6, 5.2), (z + 8.2, lien - z - 8.6)) if grande else ((z, 1.7), (z + 2.0, 4.1), (z + 6.45, lien - z - 6.75))
        a, h = rangs[0]
        n = 6 if grande else 5
        for k in range(n):
            cartouche(pl, (k + .5) * tour / n, a + .12, h * .30, h * .66, k)
        pl.rect(0, a + h + .1, tour, a + h + .2, ROUGE)
        a, h = rangs[1]
        dieux = ("amon", "mout", "khonsou")
        for k in range(2):
            scene(pl, k * tour / 2, a, tour / 2, h, k + (7 if grande else 1), dieux[(k + grande) % 3], k == 1)
        pl.rect(0, a + h + .06, tour, a + h + .16, ROUGE); pl.rect(0, a + h + .2, tour, a + h + .3, BLEU)
        a, h = rangs[2]
        if h > .8:
            n = 5 if grande else 6
            for k in range(n):
                cartouche(pl, (k + .5) * tour / n, a + .1, min(h * .34, tour / n * .5), h * .72, k + 2)
                pl.rect((k + 1) * tour / n - .05, a, (k + 1) * tour / n + .05, a + h, OR)
    # Les cinq liens sous le chapiteau
    e = (bas - lien) / 5
    for k, c in enumerate((BLEU, ROUGE, OR, VERT, BLEU)):
        pl.rect(0, lien + k * e + .02, tour, lien + (k + 1) * e - .02, c, 200)
    if grande:                                          # ombelle ouverte : fond bleu, longs sépales verts et bleus cernés d'ocre, fleurs au bord
        pl.rect(0, bas, tour, haut, BLEU, 120)
        def sepales(n, h, c, decale, e=.86):
            p = tour / n
            for k in range(n + 1):
                x = (k + decale) * p
                for r, t, coul in ((1, 1, OR), (e, .95, c)):
                    pl.poly([(x - p * .34 * r, bas), (x + p * .34 * r, bas), (x + p * .47 * r, bas + h * .45 * t), (x + p * .3 * r, bas + h * .75 * t), (x, bas + h * t), (x - p * .3 * r, bas + h * .75 * t), (x - p * .47 * r, bas + h * .45 * t)], coul, 255 if r == 1 else 200)
        sepales(16, 3.15, TURQUOISE, .5, .74)
        sepales(8, 2.75, BLEU, 0); sepales(8, 2.1, VERT, .5); sepales(8, 1.35, ROUGE, 0); sepales(8, .85, VERT, .5)
        n = 16; p = tour / n
        for k in range(n + 1):
            pl.rond(k * p, bas + 3.0, p * .34, .3, OR); pl.rond(k * p, bas + 3.04, p * .24, .2, ROUGE)
    else:                                               # bouton fermé : sépales, cartouches, bandeau
        p = tour / 8
        for k in range(9):
            pl.poly([(k * p - p * .45, bas), (k * p + p * .45, bas), (k * p, bas + 1.25)], VERT); pl.poly([(k * p - p * .26, bas), (k * p + p * .26, bas), (k * p, bas + .85)], OR, 180)
            pl.poly([((k + .5) * p - p * .2, bas), ((k + .5) * p + p * .2, bas), ((k + .5) * p, bas + .75)], BLEU)
        for k in range(8):
            cartouche(pl, (k + .5) * p, bas + 1.0, .36, .82, k, sable=False)
        pl.rect(0, bas + 1.95, tour, bas + 2.05, ROUGE); pl.rect(0, bas + 2.1, tour, bas + 2.22, BLEU)
    return pl.rend()


def mur_nord(ppm=44):
    """Face intérieure du mur nord : trois registres du roi devant les dieux, la grande barque d'Amon au milieu."""
    pl = Planche(52, 16.6, ppm, fin=2)
    pl.rect(0, 0, 52, 1.0, "6b4a34", None); pl.rect(0, 1.0, 52, 1.12, OR); pl.rect(0, 1.15, 52, 1.35, ROUGE)
    dieux = ("amon", "mout", "khonsou", "ptah")
    for r, (z, h) in enumerate(((1.45, 4.6), (6.35, 4.6), (11.25, 3.7))):
        k = 0
        x = 0.4
        while x < 51:
            if r == 1 and 18 < x < 30:
                barque(pl, 26, z, 12.4); signes(pl, 19.9, z + 3.4, 4.0, 1.1, 71, .28); signes(pl, 28.1, z + 3.4, 4.0, 1.1, 72, .28); x = 32.4
                continue
            l = 6.4
            scene(pl, x, z, l, h, r * 11 + k, dieux[(k + r) % 4], True); x += l; k += 1
            pl.trait([(x - .02, z), (x - .02, z + h)], .06, NOIR)
        pl.rect(0, z + h + .08, 52, z + h + .16, ROUGE); pl.rect(0, z + h + .18, 52, z + h + .26, BLEU)
    frise(pl, 15.3, 1.2)
    return pl.rend()


def mur_sud(ppm=44):
    """Face extérieure du mur sud : Ramsès II et la bataille de Qadech."""
    pl = Planche(52, 16.6, ppm, fin=2)
    alea = np.random.default_rng(5)
    char(pl, 9, 2.2, 8.6); char(pl, 33, 2.2, 8.6)
    for x0, x1 in ((23, 30), (47, 52)):                # ennemis en déroute, la ville sur l'Oronte
        for k in range(26):
            x, z = alea.uniform(x0, x1), alea.uniform(2, 9)
            figure(pl, x, z, 1.25, 1 if k % 3 else -1, "ennemi", "adore")
    for x in (27, 49.4):
        pl.rect(x - 2, 9.6, x + 2, 12.6, "d9b27a"); pl.rect(x - 1.5, 12.6, x + 1.5, 14.2, "d9b27a")
        for k in range(6): pl.rect(x - 2 + k * .72, 12.6, x - 1.65 + k * .72, 13.0, ROUGE)
        for k in range(5): pl.rect(x - 1.5 + k * .66, 14.2, x - 1.2 + k * .66, 14.55, ROUGE)
    signes(pl, .6, 12.0, 14, 3.0, 81, .5); signes(pl, 16, 12.0, 7, 3.0, 82, .5); signes(pl, 33, 12.6, 13, 2.4, 83, .5)
    frise(pl, 15.4, 1.1, "uraeus")
    pl.rect(0, 0, 52, 1.0, "8a6a48", None); pl.rect(0, 1.1, 52, 1.3, ROUGE)
    return pl.rend()


def architrave(ppm=64):
    """Huit mètres d'architrave : cartouches et titres, à répéter."""
    pl = Planche(8, 1.5, ppm)
    pl.rect(0, 0, 8, .1, BLEU); pl.rect(0, 1.4, 8, 1.5, BLEU); pl.rect(0, .13, 8, .18, ROUGE); pl.rect(0, 1.32, 8, 1.37, ROUGE)
    alea = np.random.default_rng(3)
    x = .3
    while x < 7.8:
        signe(pl, x, .75 + (0 if (x * 10) % 3 > 1 else .18), .52, int(alea.integers(12)), (BLEU, ROUGE, VERT, NOIR)[int(alea.integers(4))]); x += .5
    for c in (2.1, 5.9):
        pl.rect(c - 1.05, .2, c + 1.05, 1.3, FOND, 0)
        for d, k in ((0, BLEU), (.09, OR)):
            pl.rond(c - .62, .75, .48 - d, .48 - d, k); pl.rond(c + .62, .75, .48 - d, .48 - d, k); pl.rect(c - .62, .27 + d, c + .62, 1.23 - d, k)
        for j, k in enumerate((0, 7, 2, 11)): signe(pl, c - .62 + j * .42, .75, .46, k, (ROUGE, BLEU, NOIR, VERT)[j])
    return pl.rend()


def claustra(ppm=64):
    """Une fenêtre haute : deux rangs de barreaux de grès entre deux piliers inscrits, sur 5,5 m par 6 m."""
    pl = Planche(5.5, 6, ppm)
    pl.rect(.9, .5, 4.6, 5.2, "8b7355", 0)
    for r in (.62, 2.95):
        for k in range(9):
            pl.rect(.98 + k * .41, r, 1.16 + k * .41, r + 2.1, "ecd9ae")
    pl.rect(.9, 2.72, 4.6, 2.95, "ecd9ae"); pl.rect(0, 5.3, 5.5, 5.42, ROUGE); pl.rect(0, 5.5, 5.5, 5.7, BLEU)
    vide = np.zeros((round(6 * ppm), round(5.5 * ppm)), bool)
    im, m = None, None
    signes(pl, .18, .5, .5, 4.7, 21, .38); signes(pl, 4.82, .5, .5, 4.7, 22, .38)
    im, m = pl.rend()
    n = (np.abs(im - np.array(rvb("8b7355")) / 255).sum(-1) < .05)
    return im, m, n


def pylone(ppm=22):
    """Un môle de pylône, 44 m par 30 : le roi abat ses ennemis devant Amon."""
    pl = Planche(46, 30, ppm, fin=2)
    figure(pl, 15, 3.2, 17, 1, "roi", "frappe"); figure(pl, 36, 3.2, 15.5, -1, "amon", "sceptre")
    signes(pl, 26.5, 17.5, 5, 9, 61, .95); signes(pl, 3, 24, 9, 3.4, 62, .95)
    cartouche(pl, 23.4, 21.6, 1.7, 4.4, 1); cartouche(pl, 41.5, 22.2, 1.7, 4.2, 2)
    for r in range(3):
        for k in range(22): figure(pl, 1.6 + k * 2.05, .5 + r * 0, 1.9, 1, "pretre", "adore") if r == 0 else None
    pl.rect(0, 2.7, 46, 2.95, ROUGE)
    return pl.rend()


if __name__ == "__main__":
    for nom, (c, m) in {"col_g": colonne(True), "col_p": colonne(False), "mur": mur_nord(24), "sud": mur_sud(24), "arch": architrave(), "pyl": pylone(20)}.items():
        Image.fromarray((np.hstack([c, np.repeat(m[..., None], 3, -1)]) * 255).astype(np.uint8)).save(f"/tmp/kd_{nom}.png")
