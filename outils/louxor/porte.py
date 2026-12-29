"""Les volumes de l'entrée de Louxor en champs de distance : pylône, colosses, sphinx. Mesures en mètres, celles de GateShape.cs."""
import math
from numba import njit
from formes import boite, capsule, union, MUR, CORNICHE, TORE, PORTE, SOCLE, CORPS, TETE, OR
import volumes as A

BRIQUE = 20
FRUIT = .075
MATS = (11.0, 25.0)            # rainures des mâts, deux par tour


def tours(demi=33.0, epais=10.0, sommet=24.0, linteau=15.2, passage=12.4, mats=MATS, rainure=17.5):
    """Les volumes d'un pylône à deux tours et leur porte ; sans mesures, celui de Louxor. La façade regarde vers +y, y = 0 à son pied."""
    haut, cx, l0, e0 = sommet - 2.4, (demi + 3) / 2, (demi - 3) / 2, epais / 2
    m1, m2 = (mats + (999.0, 999.0))[:2]

    @njit(fastmath=True)
    def pylone(x, y, z, brut):
        """Brut : la masse montée par assises, passage muré."""
        ax, f = abs(x), FRUIT
        if brut:
            k = math.floor(z)
            j = 1.0 if int(k) % 2 else 0.0
            bosse = .05 * math.sin(k * 5.1 + math.floor((x + j) / 2.0) * 3.7) if abs(y) < 1.5 or y > -2 else .05 * math.sin(k * 5.1 + math.floor((y + j) / 2.0) * 3.7)
            ex, ey = demi + .05 - f * z + bosse, e0 + .05 - f * z + bosse
            d = max(max(ax - ex, abs(y + e0) - ey) * .9, z - sommet, -z)
            # Le joint de chaque assise, un peu creusé.
            t = z - k
            if min(t, 1 - t) < .045 and d > -.04: d += .035
            return d, BRIQUE if ax < 3.0 + f * z else MUR
        ex, ey = l0 - f * z, e0 - f * z
        d = max(max(abs(ax - cx) - ex, abs(y + e0) - ey) * .99, z - haut, -z)
        m = MUR
        t = max(math.sqrt((abs(ax - cx) - ex) ** 2 + (abs(y + e0) - ey) ** 2) - .24, z - haut)
        if t < d: d, m = t, TORE
        qx, qy = abs(ax - cx) - (l0 - f * haut), abs(y + e0) - (e0 - f * haut)
        e = max(qx, qy) if max(qx, qy) < 0 else math.sqrt(max(qx, 0) ** 2 + max(qy, 0) ** 2)
        t = math.sqrt(e * e + (z - haut) ** 2) - .26
        if t < d: d, m = t, TORE
        if z > haut - .5:
            g = min(max((z - haut) / 2.0, 0.0), 1.0)
            t = max(max(qx, qy) - .1 - .95 * g ** 2.2, z - sommet, haut - z) * .7
            if t < d: d, m = t, CORNICHE
        t = max(ax - 5.4, abs(y + e0 - .4) - e0, z - linteau, -z)
        t = max(t, -max(ax - 2.6, z - passage))
        if t < d: d, m = t, PORTE
        if z > linteau - .6:
            g = min(max((z - linteau) / 1.4, 0.0), 1.0)
            t = max(ax - 5.5 - .6 * g * g, abs(y + e0 - .4) - e0 - .1 - .6 * g * g, z - linteau - 1.6, linteau - z) * .7
            if t < d: d, m = t, CORNICHE
        for c in (m1, m2):
            t = max(abs(ax - c) - .7, -(y + 1.5), z - rainure)
            if -t > d and y > -3: d, m = -t, MUR
        return d, m
    return pylone


pylone = tours()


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
