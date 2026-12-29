"""Les volumes de l'entrée de Louxor en champs de distance : pylône, colosses, sphinx. Mesures en mètres, celles de GateShape.cs."""
import math
from numba import njit
from formes import boite, capsule, union, MUR, CORNICHE, TORE, PORTE, SOCLE, CORPS, TETE, OR
import volumes as A

BRIQUE = 20
FRUIT = .075
HAUT = 21.6                    # sous la corniche ; vingt-quatre mètres avec elle
MATS = (11.0, 25.0)            # rainures des mâts, deux par tour


@njit(fastmath=True)
def pylone(x, y, z, brut):
    """Deux tours de trente mètres et leur porte. La façade regarde vers +y, y = 0 à son pied. Brut : la masse montée par assises, passage muré."""
    ax, f = abs(x), FRUIT
    if brut:
        k = math.floor(z)
        j = 1.0 if int(k) % 2 else 0.0
        bosse = .05 * math.sin(k * 5.1 + math.floor((x + j) / 2.0) * 3.7) if abs(y) < 1.5 or y > -2 else .05 * math.sin(k * 5.1 + math.floor((y + j) / 2.0) * 3.7)
        ex, ey = 33.05 - f * z + bosse, 5.05 - f * z + bosse
        d = max(max(ax - ex, abs(y + 5) - ey) * .9, z - 24.0, -z)
        # Le joint de chaque assise, un peu creusé.
        t = z - k
        if min(t, 1 - t) < .045 and d > -.04: d += .035
        return d, BRIQUE if ax < 3.0 + f * z else MUR
    cx = 18.0
    ex, ey = 15.0 - f * z, 5.0 - f * z
    d = max(max(abs(ax - cx) - ex, abs(y + 5) - ey) * .99, z - HAUT, -z)
    m = MUR
    t = max(math.sqrt((abs(ax - cx) - ex) ** 2 + (abs(y + 5) - ey) ** 2) - .24, z - HAUT)
    if t < d: d, m = t, TORE
    qx, qy = abs(ax - cx) - (15.0 - f * HAUT), abs(y + 5) - (5.0 - f * HAUT)
    e = max(qx, qy) if max(qx, qy) < 0 else math.sqrt(max(qx, 0) ** 2 + max(qy, 0) ** 2)
    t = math.sqrt(e * e + (z - HAUT) ** 2) - .26
    if t < d: d, m = t, TORE
    if z > HAUT - .5:
        g = min(max((z - HAUT) / 2.0, 0.0), 1.0)
        t = max(max(qx, qy) - .1 - .95 * g ** 2.2, z - 24.0, HAUT - z) * .7
        if t < d: d, m = t, CORNICHE
    t = max(ax - 5.4, abs(y + 4.6) - 5.0, z - 15.2, -z)
    t = max(t, -max(ax - 2.6, z - 12.4))
    if t < d: d, m = t, PORTE
    if z > 14.6:
        g = min(max((z - 15.2) / 1.4, 0.0), 1.0)
        t = max(ax - 5.5 - .6 * g * g, abs(y + 4.6) - 5.1 - .6 * g * g, z - 16.8, 15.2 - z) * .7
        if t < d: d, m = t, CORNICHE
    for c in MATS:
        t = max(abs(ax - c) - .7, -(y + 1.5), z - 17.5)
        if -t > d and y > -3: d, m = -t, MUR
    return d, m


SOCLE_ROI = (1.05, 1.32, .27)       # demi-côtés et demi-hauteur du socle du roi debout, mesurés sur la planche


@njit(fastmath=True)
def piedestal(x, y, z, e):
    """Le socle du roi debout, couché sur le côté puis redressé : e = degrés déjà parcourus. Il bascule sur son arête droite, qui reste au sol."""
    a = math.radians(90.0 - e)
    px, c, s = x - 1.05, math.cos(a), math.sin(a)
    return boite(px * c - z * s + 1.05, y, px * s + z * c - .27, 1.05, 1.32, .27), A.SOCLES


@njit(fastmath=True)
def sphinx(x, y, z, _e):
    """Le sphinx de la planche de Guillaume, tourné vers +x : il ne sert que de dos, la planche ne le montre que de face."""
    d, m = min(boite(x, y, z - .2, 2.1, 1.05, .2), boite(x, y, z - .6, 1.94, .9, .2)), SOCLE
    z = z - .8
    c = A.oeuf(x, y, z, -.35, 0, .72, 1.45, .60, .66)
    c = union(c, A.oeuf(x, y, z, .55, 0, .80, .62, .60, .80), .25)
    for s in (-1, 1):
        c = union(c, A.oeuf(x, y, z, -1.05, s * .42, .62, .66, .34, .64), .06)
        c = union(c, capsule(x, y, z, -1.2, s * .70, .15, -.45, s * .74, .13, .14), .05)
        c = union(c, capsule(x, y, z, .55, s * .50, .24, 1.6, s * .52, .19, .19), .12)
        c = union(c, A.oeuf(x, y, z, 1.65, s * .52, .17, .26, .22, .18), .05)
    # La queue fait le tour de la croupe et se couche le long de la cuisse.
    c = min(c, capsule(x, y, z, -1.72, .05, .42, -1.72, .55, .16, .08))
    c = min(c, capsule(x, y, z, -1.72, .55, .16, -1.25, .84, .09, .08))
    c = min(c, capsule(x, y, z, -1.25, .84, .09, -.55, .88, .10, .09))
    if c < d: d, m = c, CORPS
    t = A.oeuf(x, y, z, 1.02, 0, 1.85, .36, .36, .50)
    if t < d: d, m = t, TETE
    n = max(A.oeuf(x, y, z, .82, 0, 2.02, .56, .58, .56), x - 1.22)
    l = min(max((2.15 - z) / 1.15, 0.0), 1.0)
    n = A.smin(n, max((abs(y) - .52 - .26 * math.sqrt(l)) * .85, abs(x - .74) - .26 + .06 * l, z - 2.2, 1.0 - z), .12)
    n = A.smin(n, capsule(x, y, z, .48, 0, 1.75, .06, 0, 1.28, .17), .16)
    if n < d: d, m = n, OR
    return d, m
