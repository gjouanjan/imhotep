"""Vignettes des sites en pixel art, dessinées par code (provisoires : Gemini fournira les versions finales).

Repère isométrique 2:1 comme en jeu : x vers le sud-est (droite-bas), y vers le sud-ouest (gauche-bas), z vers le haut.
Lumière du nord-ouest : dessus clair, face gauche éclairée, face droite dans l'ombre.
"""
import numpy as np
from PIL import Image, ImageDraw

L, H = 64, 64            # taille d'une case de l'atlas
CX, BAS = 32, 46         # origine au sol (centre de la base)
ENCRE = (28, 20, 18, 255)


def c(h): return tuple(int(h[i:i + 2], 16) for i in (0, 2, 4)) + (255,)


def ton(col, k): return tuple(int(max(0, min(255, v * k))) for v in col[:3]) + (255,)


CALC, CLAIR, GRES, BRIQUE, OCRE, GRANIT = c("DFCEA8"), c("F4EAD6"), c("D3AC7C"), c("B98A5C"), c("A95B3D"), c("C57E6E")
OR, TURQ, LAPIS, NOIR, LIN, VERT, BOIS = c("E9B23C"), c("2C9C98"), c("1F3F6D"), c("2A1D18"), c("F2EAD8"), c("527D38"), c("6D482C")
ROCHE, ROCHEC = c("C08E60"), c("E3C496")


class V:
    def __init__(s, ox=0, oy=0):
        s.im = Image.new("RGBA", (L, H), (0, 0, 0, 0)); s.d = ImageDraw.Draw(s.im); s.o = (CX + ox, BAS + oy)

    def p(s, x, y, z=0): return (round(s.o[0] + x - y), round(s.o[1] + (x + y) / 2 - z))

    def poly(s, pts, col, trait=None):
        s.d.polygon([s.p(*q) for q in pts], fill=col, outline=trait or ton(col, .86))

    def bloc(s, x0, y0, x1, y1, z0, z1, col, fruit=0.0, assises=0):
        f = fruit
        a, b = (x0 + f, y0 + f, z1), (x1 - f, y0 + f, z1)
        e, g = (x1 - f, y1 - f, z1), (x0 + f, y1 - f, z1)
        s.poly([(x0, y1, z0), (x1, y1, z0), e, g], ton(col, .95))           # face gauche (sud-ouest), éclairée
        s.poly([(x1, y0, z0), (x1, y1, z0), e, b], ton(col, .66))           # face droite (sud-est), ombrée
        s.poly([a, b, e, g], ton(col, 1.12))
        for i in range(1, assises):
            k = i / assises; z = z0 + (z1 - z0) * k; q = f * k
            s.ligne((x0 + q, y1 - q, z), (x1 - q, y1 - q, z), ton(col, .82))
            s.ligne((x1 - q, y1 - q, z), (x1 - q, y0 + q, z), ton(col, .56))

    def ligne(s, a, b, col, w=1): s.d.line([s.p(*a), s.p(*b)], fill=col, width=w)

    def pyramide(s, r, h, col, x=0, y=0, assises=True, pointe=None):
        som = (x, y, h)
        s.poly([(x - r, y + r, 0), (x + r, y + r, 0), som], ton(col, 1.04))
        s.poly([(x + r, y - r, 0), (x + r, y + r, 0), som], ton(col, .64))
        if assises:
            for z in range(3, h - 2, 3):
                q = r * (1 - z / h)
                s.ligne((x - q, y + q, z), (x + q, y + q, z), ton(col, .93)); s.ligne((x + q, y + q, z), (x + q, y - q, z), ton(col, .56))
        if pointe:
            z = h * .78; q = r * .22
            s.poly([(x - q, y + q, z), (x + q, y + q, z), som], pointe); s.poly([(x + q, y - q, z), (x + q, y + q, z), som], ton(pointe, .7))

    def pylone(s, x, y, larg, ep, h, col, mats=True):
        """Pylône tourné vers le sud-ouest, porte au milieu."""
        m = larg * .38
        s.bloc(x + larg - m, y, x + larg, y + ep, 0, h, col, 1.2)
        s.bloc(x + m, y + .5, x + larg - m, y + ep - .5, 0, h * .62, col)
        s.bloc(x, y, x + m, y + ep, 0, h, col, 1.2)
        s.poly([(x + m + .5, y + ep, 0), (x + larg - m - .5, y + ep, 0), (x + larg - m - .5, y + ep, h * .45), (x + m + .5, y + ep, h * .45)], NOIR)
        for q in (x + 1, x + larg - m + 1):
            s.ligne((q, y + ep - 1, h - 2), (q + m - 2, y + ep - 1, h - 2), TURQ); s.ligne((q, y + ep - 1, h * .5), (q + m - 2, y + ep - 1, h * .5), OCRE)
        if mats:
            for q in (x + m * .5, x + larg - m * .5):
                a = s.p(q, y + ep, 0); b = s.p(q, y + ep, h + 6)
                s.d.line([a, b], fill=BOIS); s.d.line([(b[0] + 1, b[1]), (b[0] + 3, b[1] + 1)], fill=OCRE)

    def colonnade(s, x0, x1, y, z0, z1, n, col, fond=NOIR):
        s.poly([(x0, y, z0), (x1, y, z0), (x1, y, z1), (x0, y, z1)], fond)
        for i in range(n):
            x = x0 + (x1 - x0) * i / (n - 1)
            a, b = s.p(x, y, z0), s.p(x, y, z1); s.d.line([a, b], fill=col)

    def obelisque(s, x, y, h, col=GRANIT):
        a = s.p(x, y)
        s.d.rectangle([a[0] - 1, a[1] - h, a[0], a[1]], fill=ton(col, 1.1)); s.d.line([(a[0] + 1, a[1] - h + 1), (a[0] + 1, a[1])], fill=ton(col, .68))
        s.d.rectangle([a[0] - 1, a[1] - h - 1, a[0] + 1, a[1] - h], fill=OR); s.d.point((a[0], a[1] - h - 2), fill=OR)

    def palmier(s, x, y, h=8):
        a = s.p(x, y); s.d.line([(a[0], a[1]), (a[0] + 1, a[1] - h)], fill=BOIS)
        for dx, dy in [(-4, 1), (-3, -2), (0, -3), (3, -2), (5, 1), (-2, 2), (3, 2)]:
            s.d.line([(a[0] + 1, a[1] - h), (a[0] + 1 + dx, a[1] - h + dy)], fill=VERT if dy > 0 else c("6F9641"))

    def falaise(s, larg, h, col=ROCHE):
        """Paroi rocheuse vue de face, crête irrégulière."""
        rng = np.random.default_rng(larg * 7 + h); x0 = s.o[0] - larg // 2; b = s.o[1]
        cr = [h * (.72 + .28 * np.sin(np.pi * i / larg)) + rng.integers(-1, 2) for i in range(larg)]
        for i, z in enumerate(cr):
            x = x0 + i; z = int(z); k = 1.05 if (i // 4) % 3 else .84
            s.d.line([(x, b - z), (x, b)], fill=ton(col, k)); s.d.line([(x, b - z), (x, b - z + 2)], fill=ton(ROCHEC, 1.04))
            if i % 5 == 0: s.d.line([(x, b - z + 5), (x, b - z + 9 + i % 4)], fill=ton(col, .68))

    def porte(s, x, larg, h, dy=0, cadre=CLAIR):
        X, Y = s.o[0] + x, s.o[1] - dy
        s.d.rectangle([X - 1, Y - h - 1, X + larg, Y], fill=cadre); s.d.rectangle([X, Y - h, X + larg - 1, Y], fill=NOIR)

    def fini(s):
        """Contour encré d'un pixel autour de la silhouette."""
        a = np.asarray(s.im).copy(); m = a[..., 3] > 0
        v = np.zeros_like(m)
        v[1:] |= m[:-1]; v[:-1] |= m[1:]; v[:, 1:] |= m[:, :-1]; v[:, :-1] |= m[:, 1:]
        a[v & ~m] = ENCRE
        return Image.fromarray(a)


def degres():
    v = V()
    for i in range(6): v.bloc(-15 + 2.3 * i, -13 + 2.1 * i, 15 - 2.3 * i, 13 - 2.1 * i, 4 * i, 4 * i + 4, CALC, .4, 2)
    return v
def rhomboidale():
    v = V(); r = 14
    v.bloc(-r, -r, r, r, 0, 13, CLAIR, 6.5, 5); som = (0, 0, 21); q = 7.5
    v.poly([(-q, q, 13), (q, q, 13), som], ton(CLAIR, 1.05)); v.poly([(q, -q, 13), (q, q, 13), som], ton(CLAIR, .7)); return v
def pyramide_ruine():
    v = V(); v.bloc(-11, -11, 11, 11, 0, 5, GRES, 2, 2); v.bloc(-7, -8, 7, 7, 5, 9, GRES, 1.5, 2); v.bloc(-4, -5, 3, 2, 9, 12, GRES, 1)
    for x, y in [(12, 4), (3, 14), (13, 10), (-5, 13)]: v.bloc(x, y, x + 2, y + 2, 0, 2, CALC)
    return v
def meidoum():
    v = V(); v.pyramide(15, 13, GRES, assises=False); v.bloc(-7, -7, 7, 7, 6, 17, CALC, 1, 3); v.bloc(-5, -5, 5, 5, 17, 23, CALC, .8, 2); v.bloc(-3, -3, 3, 3, 23, 26, CALC, .5); return v
def pyramide_brique():
    v = V(); v.pyramide(12, 13, BRIQUE); v.bloc(-1, 12, 3, 16, 0, 3, CALC); return v
def gizeh():
    v = V(-2, 0); v.pyramide(6, 10, GRES, -14, 4); v.pyramide(9, 15, CALC, -5, 4); v.pyramide(12, 22, CLAIR, 7, -4, pointe=OR)
    # Sphinx
    x, y = v.p(13, 16)
    v.d.rectangle([x - 9, y - 4, x + 3, y], fill=ton(GRES, .98)); v.d.rectangle([x - 9, y - 1, x + 7, y], fill=ton(GRES, .78))
    v.d.rectangle([x + 1, y - 9, x + 5, y - 3], fill=OR); v.d.rectangle([x + 3, y - 8, x + 5, y - 4], fill=GRES); v.d.line([(x + 1, y - 7), (x + 1, y - 3)], fill=LAPIS); v.d.point((x + 4, y - 7), fill=NOIR)
    return v
def temple_solaire():
    v = V(); v.bloc(-13, -10, 13, 10, 0, 2, CALC); v.bloc(-8, -8, 4, 4, 2, 9, CALC, 2, 3); v.bloc(-4, -4, 0, 0, 9, 22, CLAIR, 1)
    a = v.p(-2, -2, 22); v.d.line([(a[0], a[1] - 3), (a[0], a[1])], fill=OR, width=2); v.bloc(6, 4, 9, 7, 2, 4, CLAIR); return v
def tombe_rupestre():
    v = V(); v.falaise(34, 21); v.porte(-12, 4, 7, 2); v.porte(-3, 5, 9, 2)
    for x in (-3, 1): v.d.line([(v.o[0] + x, v.o[1] - 11), (v.o[0] + x, v.o[1] - 2)], fill=CLAIR)
    v.porte(8, 4, 7, 2); return v
def vallee_rois():
    v = V(); v.falaise(42, 20); X, Y = v.o                                   # la cime en forme de pyramide
    v.d.polygon([(X - 14, Y - 16), (X - 1, Y - 32), (X + 1, Y - 32), (X + 15, Y - 16)], fill=ton(ROCHEC, 1.0)); v.d.polygon([(X + 1, Y - 32), (X + 15, Y - 16), (X + 3, Y - 16)], fill=ton(ROCHE, .78))
    v.porte(-15, 5, 7, 0, OR); v.porte(-2, 5, 8, 0, OR); v.porte(10, 5, 7, 0, OR)
    for x in (-13, 0, 12): v.d.line([(X + x, Y - 3), (X + x, Y)], fill=OCRE)
    return v
def deir_el_bahari():
    v = V(0, 1); v.falaise(50, 30); X, Y = v.o
    for i, (w, z) in enumerate([(46, 0), (38, 6), (28, 12)]):
        v.d.rectangle([X - w // 2, Y - z - 6, X + w // 2, Y - z], fill=NOIR)
        for x in range(X - w // 2, X + w // 2 + 1, 3): v.d.line([(x, Y - z - 5), (x, Y - z)], fill=CLAIR)
        v.d.line([(X - w // 2, Y - z - 6), (X + w // 2, Y - z - 6)], fill=CLAIR); v.d.line([(X - w // 2, Y - z - 7), (X + w // 2, Y - z - 7)], fill=CALC)
    v.d.polygon([(X - 3, Y), (X + 3, Y), (X + 2, Y - 13), (X - 2, Y - 13)], fill=ton(CALC, 1.08)); v.d.line([(X + 3, Y), (X + 2, Y - 13)], fill=ton(CALC, .7)); return v
def ville():
    v = V(); v.bloc(-16, -12, 16, 13, 0, 1, c("E3CFA0"))
    for x, y, a, b, h in [(-14, -10, -5, -3, 5), (-2, -11, 6, -4, 6), (9, -10, 15, -3, 4), (-14, 0, -8, 6, 4), (8, 0, 15, 5, 6), (-13, 8, -4, 12, 4)]: v.bloc(x, y, a, b, 1, h + 1, LIN)
    v.bloc(-5, -1, 6, 6, 1, 4, CLAIR); v.pylone(-4, 7, 13, 3, 11, CLAIR); v.palmier(13, 9); v.palmier(-15, 14, 7)
    a = v.p(-3, -14, 14); v.d.ellipse([a[0] - 3, a[1] - 3, a[0] + 3, a[1] + 3], fill=OR); return v
def enceinte():
    v = V(); v.bloc(-15, -11, 15, 11, 0, 9, BRIQUE, .6)
    v.poly([(-13, -9, 9), (13, -9, 9), (13, 9, 9), (-13, 9, 9)], ton(BRIQUE, .5)); v.poly([(-13, -4, 4), (9, -4, 4), (9, 9, 9), (-13, 9, 9)], c("D9BC88"))
    for x in range(-13, 15, 4): v.ligne((x, 11, 0), (x, 11, 7), ton(BRIQUE, .66))
    for y in range(-9, 11, 4): v.ligne((15, y, 0), (15, y, 7), ton(BRIQUE, .44))
    v.poly([(-2, 11, 0), (2, 11, 0), (2, 11, 6), (-2, 11, 6)], NOIR); return v
def temple():
    v = V(1, 0); v.bloc(-10, -15, 9, 6, 0, 8, GRES, 0, 2); v.pylone(-14, 7, 27, 5, 18, GRES); return v
def louxor():
    v = V(2, 0); v.bloc(-9, -16, 8, 4, 0, 7, GRES); v.colonnade(-9, 8, 4, 0, 6, 5, CLAIR); v.pylone(-14, 6, 27, 5, 17, GRES); v.obelisque(-9, 16, 21)
    for x in (-3, 1): a = v.p(x + 4, 15); v.d.rectangle([a[0] - 1, a[1] - 6, a[0] + 1, a[1]], fill=GRANIT)
    return v
def karnak():
    v = V(3, 1); v.bloc(-15, -18, 14, 5, 0, 9, GRES, 0, 2)
    for x in range(-12, 13, 4):
        for y in (-14, -9, -4, 1): a = v.p(x, y, 9); v.d.line([(a[0], a[1] - 5), (a[0], a[1])], fill=CLAIR); v.d.line([(a[0] - 1, a[1] - 5), (a[0] + 1, a[1] - 5)], fill=TURQ)
    v.obelisque(-14, -6, 29); v.obelisque(-9, -14, 27); v.pylone(-18, 7, 34, 5, 19, GRES); return v
def temple_colonnes():
    v = V(); v.bloc(-14, -10, 14, 8, 0, 13, GRES, .5); v.colonnade(-12, 12, 8, 0, 10, 7, CLAIR, c("5A3526")); v.ligne((-12, 8, 11), (12, 8, 11), TURQ); v.ligne((-14, 8, 13), (14, 8, 13), OCRE); return v
def temple_hathor():
    v = V(); v.bloc(-14, -13, 14, 8, 0, 16, GRES, .8, 2); v.colonnade(-11, 11, 8, 0, 12, 6, CLAIR, c("3A2530"))
    for i in range(6): a = v.p(-11 + 22 * i / 5, 8, 10); v.d.rectangle([a[0] - 1, a[1] - 1, a[0] + 1, a[1] + 1], fill=TURQ)
    v.ligne((-14, 8, 15), (14, 8, 15), OR); return v
def colosses():
    v = V(0, 0); X, Y = v.o
    for x in (-12, 3):
        a = X + x; v.d.rectangle([a - 1, Y - 5, a + 10, Y], fill=ton(GRES, .8)); v.d.rectangle([a, Y - 14, a + 8, Y - 5], fill=GRES)       # socle, trône
        v.d.rectangle([a + 1, Y - 21, a + 7, Y - 13], fill=ton(GRES, 1.08)); v.d.rectangle([a + 2, Y - 27, a + 6, Y - 21], fill=ton(GRES, 1.12))
        v.d.line([(a + 1, Y - 26), (a + 1, Y - 20)], fill=LAPIS); v.d.line([(a + 7, Y - 26), (a + 7, Y - 20)], fill=LAPIS); v.d.line([(a + 2, Y - 28), (a + 6, Y - 28)], fill=OR)
        v.d.rectangle([a + 1, Y - 12, a + 3, Y - 4], fill=ton(GRES, 1.05)); v.d.rectangle([a + 5, Y - 12, a + 7, Y - 4], fill=ton(GRES, 1.0)); v.d.line([(a + 4, Y - 12), (a + 4, Y - 4)], fill=ton(GRES, .55))
        v.d.line([(a + 8, Y - 20), (a + 8, Y)], fill=ton(GRES, .6)); v.d.point([(a + 3, Y - 24), (a + 5, Y - 24)], fill=NOIR)
    return v
def abou_simbel():
    v = V(0, 1); v.falaise(50, 32, c("C98A58")); X, Y = v.o
    v.d.polygon([(X - 21, Y), (X + 21, Y), (X + 18, Y - 26), (X - 18, Y - 26)], fill=ton(GRES, .82)); v.d.line([(X - 18, Y - 26), (X + 18, Y - 26)], fill=CLAIR)
    for x in (-19, -11, 5, 13):
        a = X + x; v.d.rectangle([a, Y - 11, a + 6, Y], fill=ton(GRES, 1.1)); v.d.rectangle([a + 1, Y - 18, a + 5, Y - 10], fill=ton(GRES, 1.2)); v.d.rectangle([a + 2, Y - 22, a + 4, Y - 18], fill=ton(GRES, 1.22))
        v.d.line([(a + 1, Y - 21), (a + 1, Y - 17)], fill=ton(OCRE, .9)); v.d.line([(a + 5, Y - 21), (a + 5, Y - 17)], fill=ton(OCRE, .9)); v.d.rectangle([a + 2, Y - 25, a + 4, Y - 23], fill=ton(GRES, 1.25)); v.d.line([(a + 3, Y - 9), (a + 3, Y)], fill=ton(GRES, .6))
    v.porte(-2, 5, 11, 0, CLAIR); v.d.rectangle([X - 1, Y - 18, X + 1, Y - 14], fill=OR); return v
def philae():
    v = V(1, 0); v.d.ellipse([v.o[0] - 25, v.o[1] - 11, v.o[0] + 23, v.o[1] + 13], fill=c("3A7F9C")); v.d.ellipse([v.o[0] - 22, v.o[1] - 9, v.o[0] + 20, v.o[1] + 10], fill=c("6F9641"))
    v.bloc(-10, -11, 6, 1, 0, 7, GRES); v.pylone(-11, 2, 19, 4, 15, GRES, False); v.bloc(10, 1, 15, 7, 0, 8, CLAIR); v.palmier(-13, 9, 9); v.palmier(12, -9, 9); return v
def village():
    v = V()
    for x, y, h in [(-12, -7, 4), (-4, -8, 5), (4, -7, 4), (-12, 1, 5), (-4, 1, 4), (4, 1, 5)]: v.bloc(x, y, x + 7, y + 6, 0, h, LIN if h == 4 else BRIQUE); v.poly([(x + 2, y + 6, 0), (x + 4, y + 6, 0), (x + 4, y + 6, 3), (x + 2, y + 6, 3)], NOIR)
    v.pyramide(3, 8, CLAIR, 14, -4, False); v.pyramide(3, 8, CLAIR, 13, 6, False); return v
def oasis():
    v = V(1, 0); v.bloc(-9, -10, 7, 4, 0, 7, GRES); v.pylone(-11, 5, 19, 4, 13, GRES, False)
    for x, y, h in [(-16, 2, 10), (-14, 10, 11), (13, -4, 11), (14, 7, 9), (9, 13, 8)]: v.palmier(x, y, h)
    return v


NOMS = ["degres", "gizeh", "rhomboidale", "meidoum", "pyramide_brique", "pyramide_ruine", "temple_solaire", "tombe_rupestre", "vallee_rois", "deir_el_bahari", "ville",
        "enceinte", "temple", "louxor", "karnak", "temple_colonnes", "temple_hathor", "colosses", "abou_simbel", "philae", "village", "oasis"]


def toutes(): return {n: globals()[n]().fini() for n in NOMS}


def bateau(voile=True):
    """Bateau du joueur, profil tourné vers la droite (32 x 32)."""
    im = Image.new("RGBA", (32, 32), (0, 0, 0, 0)); d = ImageDraw.Draw(im)
    d.polygon([(2, 20), (6, 25), (24, 25), (30, 18), (27, 22), (5, 22)], fill=BOIS); d.line([(5, 22), (27, 22)], fill=OR); d.line([(6, 25), (24, 25)], fill=ton(BOIS, .6))
    d.line([(2, 20), (1, 16)], fill=OR); d.line([(30, 18), (31, 14)], fill=OR); d.rectangle([7, 17, 11, 21], fill=LIN); d.line([(7, 17), (11, 17)], fill=OCRE)
    d.line([(16, 4), (16, 21)], fill=ton(BOIS, .8))
    if voile:
        d.polygon([(10, 5), (23, 5), (25, 11), (23, 17), (10, 17), (12, 11)], fill=LIN); d.line([(9, 5), (24, 5)], fill=BOIS); d.line([(9, 17), (24, 17)], fill=BOIS)
        d.ellipse([15, 8, 20, 13], fill=OR); d.line([(23, 6), (25, 11)], fill=ton(LIN, .75)); d.line([(25, 11), (23, 16)], fill=ton(LIN, .75))
    for x in (13, 20, 24): d.rectangle([x, 19, x + 1, 21], fill=c("8A5230")); d.point((x, 18), fill=NOIR)
    v = V(); v.im = im; return v.fini()


REPERES = {"calcaire": CLAIR, "port": c("3A7F9C"), "cuivre": c("567C65"), "albatre": c("F6E7C0"), "pierre_noire": c("5A5450"), "gres": GRES, "granite": GRANIT}


def repere(genre):
    v = V(); v.im = Image.new("RGBA", (32, 24), (0, 0, 0, 0)); v.d = ImageDraw.Draw(v.im); v.o = (16, 17); col = REPERES[genre]
    if genre == "port":
        v.d.line([(16, 5), (16, 19)], fill=BOIS); v.d.polygon([(17, 6), (24, 12), (17, 13)], fill=LIN); v.d.polygon([(9, 17), (12, 21), (22, 21), (25, 16)], fill=BOIS)
    else:
        v.bloc(-6, -3, 1, 4, 0, 5, col); v.bloc(1, 0, 7, 6, 0, 4, col); v.bloc(-3, -2, 2, 2, 5, 9, col)
    return v.fini()
