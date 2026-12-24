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


@njit(fastmath=True)
def droit(x, y, z):
    """Le volume simplifié du roi debout, adossé à son pilier : huit mètres avec son socle. L'image de la bible graphique est projetée dessus."""
    s = .39
    b = boite(x, y, z - .45, 1.25, 1.55, .45)
    X, Y, z = x / s, y / s + 2.0, (z - .9) / s
    x = abs(X)
    d, m = boite(X, Y - .1, z - 6.8, 1.75, .8, 6.8), A.PIERRE
    j = A.os_(x, Y, z, .85, 1.75, 8.0, .9, 1.9, 4.7, 1.0, .74)
    j = A.smin(j, A.os_(x, Y, z, .9, 1.9, 4.6, .9, 1.9, .8, .78, .55), .4)
    j = A.smin(j, A.boite(x, Y, z, .95, 2.9, .38, .6, 1.45, .38, .25), .4)
    k = A.boite(X, Y, z, 0, 1.9, 7.2, 1.9, 1.3, 1.75, .7)
    c = A.boite(X, Y, z, 0, 1.75, 10.2, 1.75, 1.15, 2.2, .8)
    c = A.smin(c, A.boite(x, Y, z, 0, 1.75, 12.2, 2.4, 1.1, 1.25, .8), .8)
    a = A.os_(x, Y, z, 2.65, 1.75, 12.6, 2.85, 1.85, 9.6, .84, .66)
    a = A.smin(a, A.os_(x, Y, z, 2.85, 1.85, 9.6, 2.75, 2.2, 6.6, .64, .5), .3)
    a = A.smin(a, A.boite(x, Y, z, 2.7, 2.3, 6.2, .42, .55, .6, .3), .25)
    c = min(min(j, k), A.smin(c, a, .15))
    if c < d: d, m = c, A.PEAU
    v = A.smin(A.oeuf(X, Y, z, 0, 2.25, 15.6, 1.35, 1.5, 1.8), A.cone(X, Y, z, 0, 1.9, 13.2, 15.0, 1.05, .95), .4)
    v = A.smin(v, A.oeuf(X, Y, z, 0, 3.7, 15.4, .22, .35, .4), .2)
    v = min(v, A.cone(X, Y, z, 0, 3.0, 12.3, 14.5, .48, .36))
    n = max(A.oeuf(X, Y, z, 0, 1.8, 16.3, 1.75, 1.85, 1.75), 15.9 - z)
    l = min(1.0, max(0.0, (17.4 - z) / 4.4))
    n = A.smin(n, max((x - (1.3 + 1.15 * l)) * .85, abs(Y - 1.35) - .85, z - 17.0, 13.3 - z), .3)
    n = min(n, A.boite(x, Y, z, 1.25, 2.7, 12.9, .5, .45, 1.35, .15))
    c = min(v, n)
    if c < d: d, m = c, A.PEAU
    d *= s
    if b < d: return b, A.SOCLES
    return d, m


@njit(fastmath=True)
def piedestal(x, y, z, _e):
    return boite(x, y, z - .45, 1.25, 1.55, .45), A.SOCLES


@njit(fastmath=True)
def debout(x, y, z, e):
    """Le même, couché sur le côté puis redressé : e = degrés déjà parcourus, le pied vers -x. Il bascule sur l'arête de son socle."""
    if e >= 90: return droit(x, y, z)
    a = math.radians(90.0 - e)
    # Pivot : l'arête droite du socle, qui reste au sol.
    px, z = x - 1.25, z
    c, s = math.cos(a), math.sin(a)
    u, w = px * c - z * s, px * s + z * c
    return droit(u + 1.25, y, w)


@njit(fastmath=True)
def sphinx(x, y, z, _e):
    """Un sphinx à tête de roi, tourné vers +x. Trois mètres et demi de socle."""
    d, m = boite(x, y, z - .6, 2.35, .8, .6), SOCLE
    z = z - 1.2
    c = capsule(x, y, z, -1.35, 0, .5, .55, 0, .58, .45)
    for s in (-1, 1):
        c = union(c, capsule(x, y, z, -1.35, s * .3, .4, -1.05, s * .42, .3, .3), .12)
        c = union(c, capsule(x, y, z, -.9, s * .52, .1, -.3, s * .52, .1, .1), .05)
        c = union(c, capsule(x, y, z, .5, s * .36, .16, 2.0, s * .36, .13, .15), .1)
    c = union(c, capsule(x, y, z, .55, 0, .65, .78, 0, 1.12, .36), .2)
    if c < d: d, m = c, CORPS
    t = A.oeuf(x, y, z, .95, 0, 1.6, .27, .23, .32)
    t = min(t, capsule(x, y, z, 1.2, 0, 1.6, 1.24, 0, 1.52, .04))
    if t < d: d, m = t, TETE
    n = max(A.oeuf(x, y, z, .82, 0, 1.68, .36, .34, .34), x - 1.02)
    l = min(max((1.75 - z) / .75, 0.0), 1.0)
    n = min(n, max((abs(y) - .3 - .22 * math.sqrt(l)) * .85, abs(x - .78) - .2, z - 1.72, .98 - z))
    n = min(n, boite(x - 1.02, abs(y) - .3, z - .98, .08, .1, .26))
    if n < d: d, m = n, OR
    b = capsule(x, y, z, 1.14, 0, 1.3, 1.16, 0, 1.02, .06)
    if b < d: d, m = b, TETE
    return d, m
