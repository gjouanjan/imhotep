"""Les volumes de Karnak en champs de distance : colonnes, pylône, obélisque, sphinx à tête de bélier. Mesures en mètres."""
import math
import numpy as np
from numba import njit

FUT, ABAQUE, BASE, MUR, CORNICHE, TORE, PORTE, OR, SOCLE, CORPS, TETE = range(2, 13)

# Profils : hauteur, rayon. Les mêmes hauteurs que HallShape.cs (quinze mètres et vingt et un, abaque compris).
GZ = np.array([0, .5, .52, 1.2, 2.4, 8.0, 15.0, 15.9, 16.0, 16.8, 17.8, 18.7, 19.2, 19.45, 19.6, 19.62, 21.0])
GR = np.array([2.32, 2.25, 1.55, 1.68, 1.75, 1.68, 1.48, 1.46, 1.50, 1.62, 1.86, 2.25, 2.58, 2.70, 2.62, 1.2, 1.2])
PZ = np.array([0, .4, .42, 1.0, 1.9, 6.0, 10.9, 11.65, 11.7, 12.3, 12.9, 13.5, 14.0, 14.02, 15.0])
PR = np.array([1.85, 1.76, 1.16, 1.28, 1.35, 1.30, 1.14, 1.12, 1.20, 1.36, 1.34, 1.18, 1.02, .9, .9])


@njit(fastmath=True)
def interp(z, a, b):
    if z <= a[0]: return b[0]
    for k in range(len(a) - 1):
        if z < a[k + 1]:
            return b[k] + (b[k + 1] - b[k]) * (z - a[k]) / (a[k + 1] - a[k])
    return b[-1]


@njit(fastmath=True)
def tourne(r, z, a, b):
    """Distance signée au solide de révolution dont le profil est la ligne brisée (hauteurs a, rayons b), fermée en haut et en bas."""
    d = 1e9
    n = len(a)
    for k in range(-1, n):
        if k < 0: r0, z0, r1, z1 = 0.0, a[0], b[0], a[0]
        elif k == n - 1: r0, z0, r1, z1 = b[k], a[k], 0.0, a[k]
        else: r0, z0, r1, z1 = b[k], a[k], b[k + 1], a[k + 1]
        u, v = r1 - r0, z1 - z0
        t = min(max(((r - r0) * u + (z - z0) * v) / (u * u + v * v + 1e-12), 0.0), 1.0)
        q = (r - r0 - u * t) ** 2 + (z - z0 - v * t) ** 2
        if q < d: d = q
    d = math.sqrt(d)
    return -d if a[0] < z < a[n - 1] and r < interp(z, a, b) else d


@njit(fastmath=True)
def boite(x, y, z, a, b, c):
    dx, dy, dz = abs(x) - a, abs(y) - b, abs(z) - c
    e = math.sqrt(max(dx, 0) ** 2 + max(dy, 0) ** 2 + max(dz, 0) ** 2)
    return e + min(max(dx, max(dy, dz)), 0)


@njit(fastmath=True)
def bruit(x, y, z):
    i, j, k = math.floor(x), math.floor(y), math.floor(z)
    u, v, w = x - i, y - j, z - k
    u, v, w = u * u * (3 - 2 * u), v * v * (3 - 2 * v), w * w * (3 - 2 * w)
    s = 0.0
    for a in range(2):
        for b in range(2):
            for c in range(2):
                h = (int(i + a) * 374761393 + int(j + b) * 668265263 + int(k + c) * 2147483647) & 0xffffffff
                h = ((h ^ (h >> 13)) * 1274126177) & 0xffffffff
                s += (h / 4294967295.0) * (u if a else 1 - u) * (v if b else 1 - v) * (w if c else 1 - w)
    return s


@njit(fastmath=True)
def colonne(x, y, z, grande, brute):
    """Un fût, sa base et son abaque. Brut : tambours épannelés, avec leurs bossages et leurs joints ouverts."""
    a, b = (GZ, GR) if grande else (PZ, PR)
    d = 9.0
    pied, haut, sous, cote = (.5, 21.0, 19.6, 1.28) if grande else (.4, 15.0, 14.0, .98)
    r = math.sqrt(x * x + y * y)
    m = BASE if z < pied + .01 else FUT
    if brute:
        # Chaque tambour est un disque épais, aux arêtes un peu abattues. Le bloc d'où l'on tirera le chapiteau est à peine arrondi.
        d = max(r - b[0] - .1, z - pied, -z) if r < b[0] + .1 or 0 < z < pied else math.sqrt(max(r - b[0] - .1, 0) ** 2 + max(z - pied, -z, 0.0) ** 2)
        m = BASE
        t = math.atan2(y, x)
        rang = math.floor(z)
        for k in range(rang - 1, rang + 2):
            if k < 0 or k >= sous: continue
            bas, som = max(float(k), pied), min(k + 1.0, sous)
            plein = max(interp(som - .03, a, b), interp(bas + .03, a, b)) + .13 + .05 * (bruit(k * 3.7, 0, 0) - .5)
            plein += .09 * (bruit(t * 2.2 + k * 5, z * 1.7, k) - .5)
            u, v = r - plein + .05, abs(z - (bas + som) / 2) - (som - bas) / 2 + .05
            q = (math.sqrt(max(u, 0) ** 2 + max(v, 0) ** 2) + min(max(u, v), 0) - .05) * .9
            if q < d: d, m = q, FUT
        if z < -1 or z > sous + 1: d = max(d, min(abs(z), abs(z - sous)) * .5) if d > 5 else d
    else:
        d = tourne(r, z, a, b) * .95
    e = cote + (.12 if brute else 0)
    q = boite(x, y, z - (sous + haut) / 2, e, e, (haut - sous) / 2 - (.02 if brute else 0))
    if q < d:
        return q, ABAQUE
    return d, m


@njit(fastmath=True)
def pylone(x, y, z, _e):
    """Deux môles et leur porte, 98 m de large. La face décorée regarde vers +y ; y = 0 au pied de cette face."""
    ax = abs(x)
    f = .085                                             # fruit des murs
    haut = 28.0
    cx = 27.5
    # Môle : pyramide tronquée
    dx = abs(ax - cx) - (22.5 - f * z)
    dy = abs(y + 7.0) - (7.0 - f * z)
    d = max(max(dx, dy) * .99, z - haut, -z)
    m = MUR
    # Tore d'angle et tore sous la corniche
    ex, ey = 22.5 - f * z, 7.0 - f * z
    t = math.sqrt((abs(ax - cx) - ex) ** 2 + (abs(y + 7) - ey) ** 2) - .28
    t = max(t, z - haut)
    if t < d: d, m = t, TORE
    hx, hy = 22.5 - f * haut, 7.0 - f * haut
    qx, qy = abs(ax - cx) - hx, abs(y + 7) - hy
    e = max(qx, qy) if max(qx, qy) < 0 else math.sqrt(max(qx, 0) ** 2 + max(qy, 0) ** 2)
    t = math.sqrt(e * e + (z - haut) ** 2) - .3
    if t < d: d, m = t, TORE
    # Gorge égyptienne
    if z > haut - .5:
        g = min(max((z - haut) / 2.2, 0.0), 1.0)
        o = .1 + 1.05 * g ** 2.2
        t = max(max(qx, qy) - o, z - haut - 2.6, haut - z) * .7
        if t < d: d, m = t, CORNICHE
    # Porte
    t = max(ax - 6.2, abs(y + 7) - 6.6, z - 19.0, -z)
    t = max(t, -max(ax - 3.0, z - 15.5))
    if t < d: d, m = t, PORTE
    if z > 18.5:
        g = min(max((z - 19) / 1.6, 0.0), 1.0)
        t = max(ax - 6.3 - .7 * g * g, abs(y + 7) - 6.7 - .7 * g * g, z - 20.8, 19 - z) * .7
        if t < d: d, m = t, CORNICHE
    # Rainures des mâts : deux par môle
    for c in (16.0, 32.0):
        t = max(abs(ax - c) - .85, -(y + 1.7 + f * z * .0), z - 22.0)
        if -t > d and y > -3: d, m = -t, MUR
    return d, m


@njit(fastmath=True)
def obelisque(x, y, z, _e):
    """Trente mètres de granit et leur pointe dorée, sur un socle carré."""
    s = boite(x, y, z - .8, 1.9, 1.9, .8)
    h = min(max((z - 1.6) / 26.2, 0.0), 1.0)
    c = 1.2 - .36 * h
    d = max(abs(x) - c, abs(y) - c, z - 27.8, 1.6 - z) * .98
    m = MUR
    t = max(max(abs(x), abs(y)) - .84 * (1 - (z - 27.8) / 2.4), 27.8 - z) * .85
    if t < d: d, m = t, OR
    if s < d: d, m = s, SOCLE
    return d, m


@njit(fastmath=True)
def capsule(x, y, z, ax, ay, az, bx, by, bz, r):
    ux, uy, uz = bx - ax, by - ay, bz - az
    t = min(max(((x - ax) * ux + (y - ay) * uy + (z - az) * uz) / (ux * ux + uy * uy + uz * uz), 0.0), 1.0)
    return math.sqrt((x - ax - ux * t) ** 2 + (y - ay - uy * t) ** 2 + (z - az - uz * t) ** 2) - r


@njit(fastmath=True)
def union(a, b, k):
    h = max(k - abs(a - b), 0.0) / k
    return min(a, b) - h * h * k * .25


@njit(fastmath=True)
def belier(x, y, z, _e):
    """Un sphinx à tête de bélier, tourné vers +x, avec une statuette du roi entre les pattes. Quatre mètres de long."""
    d, m = boite(x, y, z - .55, 2.3, .78, .55), SOCLE
    z = z - 1.1
    c = capsule(x, y, z, -1.35, 0, .52, .55, 0, .62, .46)
    for s in (-1, 1):
        c = union(c, capsule(x, y, z, -1.35, s * .3, .4, -1.05, s * .42, .3, .3), .12)
        c = union(c, capsule(x, y, z, -.9, s * .52, .1, -.3, s * .52, .1, .1), .05)
        c = union(c, capsule(x, y, z, .5, s * .36, .16, 1.95, s * .36, .13, .15), .1)
    c = union(c, capsule(x, y, z, .55, 0, .7, .85, 0, 1.35, .36), .2)
    if c < d: d, m = c, CORPS
    t = capsule(x, y, z, .85, 0, 1.65, 1.45, 0, 1.42, .23)
    t = union(t, capsule(x, y, z, .8, 0, 1.6, .85, 0, 1.7, .33), .1)
    if t < d: d, m = t, TETE
    for s in (-1, 1):                                    # cornes enroulées
        q = math.sqrt((x - .78) ** 2 + (z - 1.55) ** 2)
        t = math.sqrt((q - .27) ** 2 + (y - s * .36) ** 2) - .09
        if t < d: d, m = t, OR
    t = boite(x - 1.15, y, z - .45, .12, .16, .45)
    t = min(t, capsule(x, y, z, 1.15, 0, 1.0, 1.15, 0, 1.05, .12))
    if t < d: d, m = t, OR
    return d, m
