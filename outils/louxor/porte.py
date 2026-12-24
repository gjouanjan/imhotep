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
def assis(x, y, z, _e):
    """Le colosse d'Abou Simbel, ramené à quatorze mètres avec son socle, tourné vers +y ; y = 0 en son milieu."""
    s = .635
    q = boite(x, y, z - .45, 2.55, 3.35, .45)
    d, m = A.colosse(x / s, y / s + 4.35, (z - .5) / s, 0)
    d *= s
    if q < d and q < .5: return q, A.SOCLES
    return min(d, q), m


@njit(fastmath=True)
def droit(x, y, z):
    """Un roi debout, en marche, adossé à son pilier : neuf mètres et demi avec le socle et la double couronne."""
    s = .39
    b = boite(x, y, z - .45, 1.25, 1.55, .45)
    X, Y, z = x / s, y / s + 2.0, (z - .9) / s
    x = abs(X)
    d, m = boite(X, Y - .15, z - 8.4, 1.5, .85, 8.4), A.PIERRE
    # Jambes : la gauche s'avance.
    for g in (-1, 1):
        p = 1.75 if g < 0 else .25
        j = A.os_(X, Y, z, g * .95, 1.75, 8.0, g * .98, 1.75 + p * .55, 4.7, 1.12, .82)
        j = A.smin(j, A.os_(X, Y, z, g * .98, 1.7 + p * .55, 4.6, g * 1.0, 1.55 + p, .8, .86, .56), .4)
        j = A.smin(j, A.boite(X, Y, z, g * 1.0, 2.35 + p, .38, .58, 1.35, .38, .25), .4)
        if j < d: d, m = j, A.PEAU
    k = A.smin(A.oeuf(X, Y, z, 0, 1.75, 8.9, 2.0, 1.3, 1.5), A.boite(X, Y, z, 0, 2.05, 7.0, 1.95, 1.35, 1.35, .5), .6)
    k = A.smin(k, A.boite(X, Y, z, 0, 3.35, 6.9, .55, .28, 1.4, .15), .25)
    k = max(k, 5.55 - z)
    if k < d: d, m = k, A.PAGNE
    u = z - 2.25
    c = A.oeuf(x, Y, u, 0, 1.75, 8.1, 1.8, 1.25, 1.9)
    c = A.smin(c, A.oeuf(x, Y, u, 0, 1.8, 10.0, 2.55, 1.4, 1.75), .9)
    c = A.smin(c, A.oeuf(x, Y, u, 1.1, 2.7, 10.15, 1.1, .6, .85), .5)
    c = A.smin(c, A.oeuf(x, Y, u, 0, 1.6, 11.35, 2.3, 1.05, .75), .6)
    c = A.smin(c, A.oeuf(x, Y, u, 2.7, 1.75, 10.75, .98, 1.05, 1.0), .5)
    a = A.os_(x, Y, z, 3.0, 1.75, 12.7, 3.15, 1.85, 9.6, .84, .66)
    a = A.smin(a, A.os_(x, Y, z, 3.15, 1.85, 9.6, 2.95, 2.35, 6.5, .64, .46), .3)
    a = A.smin(a, A.boite(x, Y, z, 2.9, 2.45, 6.1, .4, .55, .5, .3), .25)
    c = A.smin(c, a, .15)
    if c < d: d, m = c, A.PEAU
    q = A.boite(X, Y, z, 0, 1.8, 9.35, 1.95, 1.42, .26, .1)
    if q < d: d, m = q, A.OR
    if z > 10.9:
        # La tête, la barbe et la double couronne sont celles des colosses assis ; le buste est déjà là.
        t, tm = A.colosse(X, Y, u + A.SOCLE, 0)
        if u < 11.2 and tm != A.NEMES and tm != A.BARBE: t = max(t, 11.2 - u)
        if t < d: d, m = t, tm
    d *= s
    if b < d: return b, A.SOCLES
    return d, m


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
