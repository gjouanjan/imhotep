"""Le grand temple d'Abou Simbel en volumes (fonctions de distance), en mètres.

Repère de la façade : X le long du mur (positif vers le nord, à droite quand on la regarde), Y vers le Nil (0 = pied du mur du fond),
Z vers le haut. Trois états d'une même falaise, chacun contenu dans le précédent : la roche en place, le dégrossi, le sculpté.
"""
import math
import numpy as np
from numba import njit

FM = dict(fastmath=True, cache=True, inline='always')
F = dict(fastmath=True, cache=True)

COLOSSES = (-13.9, -6.35, 6.35, 13.9)
SOCLE = 1.5          # hauteur du socle des colosses
HAUT = 33.4          # sommet de la frise des babouins

# Matières, pour la couleur
ROCHE, PIERRE, PEAU, NEMES, ROUGE, BLANC, PAGNE, TRONE, BARBE, COLLIER, CORNICHE, BABOUIN, BANDE, PORTE, NOIR, SOCLES, OR, MUR, BLEU, PLUME, SABLE = range(21)


@njit(**FM)
def smin(a, b, k):
    h = max(k - abs(a - b), 0.0) / k
    return min(a, b) - h * h * k * 0.25


@njit(**FM)
def boite(x, y, z, cx, cy, cz, hx, hy, hz, r):
    qx, qy, qz = abs(x - cx) - hx + r, abs(y - cy) - hy + r, abs(z - cz) - hz + r
    ox, oy, oz = max(qx, 0.0), max(qy, 0.0), max(qz, 0.0)
    return math.sqrt(ox * ox + oy * oy + oz * oz) + min(max(qx, max(qy, qz)), 0.0) - r


@njit(**FM)
def oeuf(x, y, z, cx, cy, cz, rx, ry, rz):
    a, b, c = (x - cx) / rx, (y - cy) / ry, (z - cz) / rz
    k0 = math.sqrt(a * a + b * b + c * c)
    a, b, c = a / rx, b / ry, c / rz
    k1 = math.sqrt(a * a + b * b + c * c)
    return k0 * (k0 - 1.0) / k1 if k1 > 1e-6 else -min(rx, ry, rz)


@njit(**FM)
def os_(x, y, z, ax, ay, az, bx, by, bz, ra, rb):
    dx, dy, dz = bx - ax, by - ay, bz - az
    px, py, pz = x - ax, y - ay, z - az
    t = (px * dx + py * dy + pz * dz) / (dx * dx + dy * dy + dz * dz)
    t = min(1.0, max(0.0, t))
    ex, ey, ez = px - dx * t, py - dy * t, pz - dz * t
    return math.sqrt(ex * ex + ey * ey + ez * ez) - (ra + (rb - ra) * t)


@njit(**FM)
def cone(x, y, z, cx, cy, z0, z1, r0, r1):
    t = min(1.0, max(0.0, (z - z0) / (z1 - z0)))
    d = math.sqrt((x - cx) ** 2 + (y - cy) ** 2) - (r0 + (r1 - r0) * t)
    return max(d * 0.95, max(z0 - z, z - z1))


# ---------------------------------------------------------------- hasard

@njit(**FM)
def tirage(i, j, k):
    n = (i * 374761393 + j * 668265263 + k * 1274126177) & 0xFFFFFFFF
    n = ((n ^ (n >> 13)) * 1103515245) & 0xFFFFFFFF
    return ((n ^ (n >> 16)) & 0xFFFF) / 65535.0


@njit(**F)
def bruit(x, y, z):
    ix, iy, iz = math.floor(x), math.floor(y), math.floor(z)
    fx, fy, fz = x - ix, y - iy, z - iz
    fx, fy, fz = fx * fx * (3 - 2 * fx), fy * fy * (3 - 2 * fy), fz * fz * (3 - 2 * fz)
    ix, iy, iz = int(ix), int(iy), int(iz)
    r = 0.0
    for a in range(2):
        for b in range(2):
            for c in range(2):
                r += tirage(ix + a, iy + b, iz + c) * (fx if a else 1 - fx) * (fy if b else 1 - fy) * (fz if c else 1 - fz)
    return r


# ---------------------------------------------------------------- petites statues debout

@njit(**F)
def debout(x, y, z, h, genre):
    """Figure debout de hauteur h, tournée vers +y. genre : 0 reine (perruque), 1 prince, 2 dieu à tête de faucon et disque."""
    s = h / 6.0
    x, y, z = abs(x) / s, y / s, z / s
    d = boite(x, y, z, 0, -0.45, 2.7, 0.62, 0.3, 2.7, 0.05)           # pilier dorsal
    m = PIERRE
    if genre == 0:
        c = os_(x, y, z, 0, 0, 0.5, 0, 0, 3.0, 0.52, 0.62)
    else:
        c = min(os_(x, y, z, 0.3, 0.05, 0.2, 0.32, 0, 2.6, 0.26, 0.36), boite(x, y, z, 0, 0.0, 2.55, 0.62, 0.42, 0.6, 0.15))
    c = smin(c, oeuf(x, y, z, 0, 0, 3.9, 0.72, 0.45, 0.85), 0.3)
    c = min(c, os_(x, y, z, 0.85, 0, 4.25, 0.86, 0.05, 2.3, 0.23, 0.18))
    c = min(c, boite(x, y, z, 0.3, 0.45, 0.16, 0.24, 0.5, 0.16, 0.08))
    if c < d:
        d, m = c, (PAGNE if (z < 3.1 and (genre == 0 or z > 1.9)) else PEAU)
    t = oeuf(x, y, z, 0, 0.1, 5.35, 0.42, 0.46, 0.55)
    if genre == 2:
        t = min(t, os_(x, y, z, 0, 0.45, 5.35, 0, 0.75, 5.15, 0.2, 0.07))
    if t < d:
        d, m = t, (PLUME if genre == 2 else PEAU)
    w = min(oeuf(x, y, z, 0, -0.1, 5.5, 0.6, 0.5, 0.55), boite(x, y, z, 0.45, 0.02, 4.75, 0.2, 0.32, 0.6, 0.1))
    if w < d:
        d, m = w, (BLEU if genre == 2 else BARBE)
    if genre == 2:
        o = max(math.sqrt(x * x + (z - 6.75) ** 2) - 0.85, abs(y) - 0.22)
        if o < d:
            d, m = o, ROUGE
    return d * s, m


# ---------------------------------------------------------------- un colosse assis

@njit(**FM)
def tour_blanche(z):
    """Rayon de la couronne blanche à la hauteur z : une quille qui s'affine sans angle, puis un petit bulbe."""
    if z < 19.45:
        t = min(1.0, max(0.0, (z - 15.6) / 3.85))
        return 0.47 + 1.08 * (1 - t ** 2.3) ** 0.95
    t = (z - 19.85) / 0.57
    return max(0.52 * math.sqrt(max(0.0, 1 - t * t)), 0.47 - 0.4 * max(0.0, z - 19.45))


@njit(**F)
def colosse(x, y, z, etat):
    """x, y, z depuis le milieu du dos, au sol. etat : 0 entier, 1 buste tombé."""
    z -= SOCLE
    b = boite(x, y, z, 0, 4.2, 9.2, 4.6, 5.4, 11.3, 0)
    if b > 1.2:
        return b, PIERRE
    X = x
    x = abs(x)
    d, m = boite(x, y, z, 0, 4.4, -SOCLE / 2, 3.55, 4.6, SOCLE / 2, 0.06), SOCLES
    t = boite(x, y, z, 0, 2.2, 2.55, 2.95, 2.75, 2.6, 0.08)
    t = min(t, boite(x, y, z, 0, 0.2, 6.3, 2.95, 0.9, 1.0, 0.1))
    if t < d:
        d, m = t, TRONE
    casse = etat == 1
    coupe = z - (7.3 + 0.55 * math.sin(X * 1.9) + 0.35 * math.sin(X * 4.3 + y * 2.1)) if casse else -9.0
    p = boite(x, y, z, 0, -0.2, 7.6, 1.75, 1.5, 7.6, 0.1)              # pilier dorsal
    if casse:
        p = max(p, z - (11.6 + 0.8 * math.sin(X * 2.3)))
    if p < d:
        d, m = p, PIERRE

    # Jambes, pieds, pagne
    j = os_(x, y, z, 1.42, 5.75, 5.5, 1.42, 5.75, 1.0, 1.06, 0.74)
    j = smin(j, os_(x, y, z, 1.4, 5.55, 3.9, 1.4, 5.5, 2.4, 0.95, 0.7), 0.5)       # mollet
    j = smin(j, oeuf(x, y, z, 1.42, 6.1, 5.75, 0.95, 0.9, 0.95), 0.4)              # genou
    j = smin(j, boite(x, y, z, 1.42, 6.95, 0.42, 0.78, 1.75, 0.42, 0.3), 0.55)
    if y > 7.9 and z < 0.75:                                                      # orteils
        j += 0.05 * max(0.0, math.cos((x - 1.42) * 2 * math.pi / 0.36)) * min(1.0, (y - 7.9) * 2)
    if j < d:
        d, m = j, PEAU
    k = os_(x, y, z, 1.3, 1.6, 6.05, 1.42, 5.6, 5.95, 1.28, 1.08)
    k = smin(k, boite(x, y, z, 0, 3.4, 5.95, 2.2, 2.6, 0.75, 0.35), 0.5)
    k += 0.035 * math.cos(y * 9.0) if m != TRONE else 0.0
    k = max(k, y - 5.75)
    if k < d:
        d, m = k, PAGNE
    if not casse or coupe < 1.0:
        # Torse, épaules, bras
        c = oeuf(x, y, z, 0, 1.75, 7.9, 1.95, 1.35, 1.9)
        c = smin(c, oeuf(x, y, z, 0, 1.8, 10.0, 2.7, 1.45, 1.75), 0.9)
        c = smin(c, oeuf(x, y, z, 1.15, 2.75, 10.15, 1.15, 0.62, 0.85), 0.5)       # pectoraux
        c = smin(c, oeuf(x, y, z, 0, 1.6, 11.35, 2.4, 1.1, 0.75), 0.6)
        c = smin(c, oeuf(x, y, z, 2.85, 1.75, 10.75, 1.05, 1.1, 1.0), 0.5)
        a = os_(x, y, z, 3.2, 1.75, 10.6, 3.3, 1.95, 7.55, 0.88, 0.72)
        a = smin(a, os_(x, y, z, 3.28, 2.0, 7.45, 2.0, 5.0, 7.35, 0.72, 0.48), 0.35)
        a = smin(a, boite(x, y, z, 1.62, 5.2, 7.2, 0.53, 0.55, 0.19, 0.16), 0.3)       # paume à plat sur la cuisse
        a = smin(a, os_(x, y, z, 1.14, 4.95, 7.18, 0.94, 5.6, 7.02, 0.16, 0.12), 0.1)  # pouce
        for i in range(4):                                                            # quatre doigts, le majeur un peu plus long
            u = 1.2 + 0.28 * i
            f = 6.42 if i == 1 or i == 2 else 6.24
            a = smin(a, os_(x, y, z, u, 5.6, 7.24, u, f, 7.04, 0.145, 0.115), 0.05)
        c = smin(c, a, 0.18)
        if casse:
            c = max(c, coupe)
        if c < d:
            d, m = c, PEAU
        q = max(boite(x, y, z, 0, 1.8, 6.95, 2.1, 1.55, 0.28, 0.1), coupe)         # ceinture
        if q < d:
            d, m = q, OR
    if not casse:
        # Cou, visage
        v = cone(x, y, z, 0, 1.9, 10.9, 12.9, 1.15, 1.0)
        v = smin(v, oeuf(x, y, z, 0, 2.3, 13.55, 1.5, 1.6, 1.85), 0.4)
        v = smin(v, oeuf(x, y, z, 0, 2.75, 12.65, 1.02, 1.12, 0.85), 0.5)
        v = smin(v, oeuf(x, y, z, 0.72, 3.25, 13.05, 0.55, 0.45, 0.5), 0.35)       # joues
        v = -smin(-v, oeuf(x, y, z, 0.62, 4.02, 13.78, 0.48, 0.3, 0.26), 0.12)      # orbites
        v = smin(v, oeuf(x, y, z, 0.62, 3.6, 13.76, 0.4, 0.2, 0.17), 0.05)         # yeux
        v = smin(v, os_(x, y, z, 0.12, 3.82, 14.15, 1.05, 3.5, 14.12, 0.09, 0.05), 0.08)   # sourcils
        v = smin(v, os_(x, y, z, 0, 3.75, 13.95, 0, 4.08, 13.3, 0.13, 0.24), 0.14)  # nez
        v = smin(v, oeuf(x, y, z, 0.17, 3.95, 13.24, 0.2, 0.2, 0.13), 0.08)
        v = smin(v, oeuf(x, y, z, 0, 3.8, 12.86, 0.52, 0.22, 0.1), 0.06)           # lèvres
        v = smin(v, oeuf(x, y, z, 0, 3.77, 12.66, 0.42, 0.22, 0.1), 0.06)
        v = min(v, oeuf(x, y, z, 1.56, 2.55, 13.6, 0.22, 0.42, 0.62))              # oreilles
        if v < d:
            d, m = v, PEAU
        e = oeuf(x, y, z, 0.62, 3.62, 13.76, 0.33, 0.2, 0.13)
        if e < d + 0.03 and z > 13.62 and z < 13.9:
            m = NOIR
        # Némès : calotte, ailes, retombées
        f = 0.05 * math.cos(z * 12.5)
        n = max(oeuf(x, y, z, 0, 1.85, 14.35, 1.95, 1.95, 1.55), -(z - 14.35))
        l = min(1.0, max(0.0, (15.0 - z) / 4.0))
        aile = max((x - (1.55 + 1.35 * math.sqrt(l))) * 0.85, max(abs(y - 1.45) - (1.0 + 0.1 * l), max(z - 14.9, 11.0 - z)))
        n = smin(n, aile - 0.08, 0.2)
        r = boite(x, y, z, 1.32, 2.85, 10.75, 0.6, 0.42, 1.35, 0.15)
        n = min(n, r) + f * 0.5
        n = max(n, -(oeuf(x, y, z, 0, 3.4, 13.2, 1.42, 1.3, 1.5)))
        if n < d:
            d, m = n, NEMES
        n = max(cone(x, y, z, 0, 1.9, 14.3, 14.75, 1.86, 1.9), -(y - 1.0))         # bandeau
        if n < d:
            d, m = n, OR
        n = min(os_(x, y, z, 0, 3.75, 14.5, 0, 3.95, 15.25, 0.17, 0.3), oeuf(x, y, z, 0, 4.15, 15.5, 0.2, 0.32, 0.2))
        if n < d:
            d, m = n, OR
        n = cone(x, y, z, 0, 3.15, 9.9, 12.3, 0.48, 0.34)
        if n < d:
            d, m = n, BARBE
        # Double couronne : la rouge, évasée, au dossier dressé ; la blanche, plus haute, en sort et finit par un bulbe
        r = math.sqrt(x * x + (y - 1.75) ** 2)
        n = max(cone(x, y, z, 0, 1.75, 15.0, 17.35, 1.62, 2.02), -max(r - 1.72, 16.9 - z))
        n = min(n, max(boite(x, y, z, 0, 0.12, 17.6, 0.95 - 0.12 * max(0.0, z - 17.3), 0.2, 1.75, 0.12), 15.6 - z))
        if n < d:
            d, m = n, ROUGE
        n = max((r - tour_blanche(z)) * 0.75, z - 20.42)
        if n < d:
            d, m = n, BLANC
    # Famille royale contre les jambes, jamais plus haute que les genoux
    for k in range(3):
        fx = 0.0 if k == 0 else (3.3 if k == 1 else -3.3)
        g, h = 1 if k == 0 else 0, 3.1 if k == 0 else 4.5
        fy = 6.6 if k == 0 else 5.75
        e, em = debout(X - fx, y - fy, z, h, g)
        if e < d:
            d, m = e, em
    return d, m


@njit(**F)
def babouin(x, y, z):
    """Babouin dressé, bras levés vers le soleil ; 2,3 m."""
    x = abs(x)
    d = oeuf(x, y, z, 0, 0.1, 0.85, 0.52, 0.5, 0.9)
    d = smin(d, oeuf(x, y, z, 0, 0.3, 1.75, 0.42, 0.42, 0.42), 0.2)
    d = min(d, oeuf(x, y, z, 0, 0.72, 1.66, 0.2, 0.3, 0.17))
    d = min(d, os_(x, y, z, 0.45, 0.15, 1.3, 0.62, 0.5, 1.75, 0.15, 0.13))
    return min(d, os_(x, y, z, 0.32, 0.25, 0.25, 0.32, 0.65, 0.12, 0.27, 0.18))


# ---------------------------------------------------------------- la falaise

@njit(**FM)
def recul(z):
    """Le mur du fond penche vers la montagne."""
    return -0.062 * z


@njit(**FM)
def demi_largeur(z):
    return 19.4 - 0.05 * z


@njit(**F)
def sentier(x, y, z):
    """Volume du chemin taillé au nord de la façade : quatre volées en lacets. Négatif dans le vide à creuser."""
    r = 99.0
    for k in range(4):
        z0 = k * 8.35
        a = (x - 21.5) / 13.0
        if k % 2 == 0:
            t = a
        else:
            t = 1.0 - a
        sol = z0 + 8.35 * min(1.0, max(0.0, t))
        fy = face(sol + 0.5) - 5.2
        r = min(r, max(max(20.3 - x, x - 35.6), max(sol - z, max(z - sol - 3.1, fy - 2.2 - y))))
    return r


@njit(**FM)
def face(z):
    """Pente naturelle de la falaise, avant tout travail."""
    return 11.6 - 0.26 * z


@njit(**F)
def falaise(x, y, z, fin):
    # Bancs de grès d'épaisseurs inégales : chaque lit avance ou recule, et se casse en grands blocs.
    ondule = 2.6 * (bruit(x * 0.028, 3.0, y * 0.028) - 0.5) + 0.5 * bruit(x * 0.16, 1.0, 1.0)
    lit = (z + ondule) / 3.9 + 0.42 * math.sin((z + ondule) * 0.55)
    k = math.floor(lit)
    f = lit - k
    ki = int(k)
    banc = 2.3 * bruit(x * 0.07 + ki * 7.3, ki * 1.7, 0.5) + 0.9 * tirage(ki, 5, 1)
    arr = 0.75 * math.exp(-min(f, 1 - f) * 9.0)                             # lits creusés par le vent
    larg = 6.5 + 6.0 * tirage(ki, 9, 2)
    bx = x / larg + tirage(ki, 11, 3) * 5 + 0.35 * bruit(x * 0.1, ki, z * 0.4) + 0.05 * z
    kb = math.floor(bx)
    fb = bx - kb
    bloc = 0.9 * tirage(int(kb), ki, 4) - (0.05 + 0.75 * tirage(int(kb), ki, 8) ** 2) * math.exp(-min(fb, 1 - fb) * larg * 2.6)
    fines = 0.22 * (bruit(x * 0.12, y * 0.12, z * 2.3) - 0.5) + 0.30 * (bruit(x * 0.45, y * 0.45, z * 1.1) - 0.5)
    creux = 5.0 * (bruit(x * 0.045 + 9.1, 2.2, z * 0.012) - 0.5)           # grandes avancées et ravines
    loin = max(0.0, abs(x) - 24.0)
    front = face(z) + banc - arr + bloc + fines - 1.6 + creux * min(1.0, loin / 14.0 + 0.12)
    d = min(1.0, max(0.0, (x - 17.7) / 1.8)) * min(1.0, max(0.0, (46.0 - x) / 9.0))
    front -= 5.2 * d * d * (3 - 2 * d)                                      # au nord, un repli porte le sentier
    front += 0.35 * (bruit(x * 0.9, y * 0.9, z * 1.6) - 0.5)
    sommet = 37.5 + 3.0 * (bruit(x * 0.05, y * 0.05, 8.0) - 0.5) + 0.05 * max(0.0, -y) - 0.07 * loin
    sommet += 1.0 * bruit(x * 0.19, y * 0.19, 4.0) + 0.5 * bruit(x * 0.6, y * 0.6, 6.0)
    # La colline s'abaisse sur ses bords ; au nord, elle disparaît sous une grande coulée de sable.
    bord = min(min((x + 104.0) * 0.95, (y + 88.0) * 0.8), (92.0 - x) * 0.95)
    sommet = min(sommet, bord + 3.0 * bruit(x * 0.09, y * 0.09, 3.0) - 2.0 + 1.6 * math.floor(bord / 4.0 - math.floor(bord / 4.0) + 0.5))
    d = max((y - front) * 0.72, (z - sommet) * 0.62)
    return max(d, -sentier(x, y, z) * 0.8)


@njit(**F)
def dune(x, y, z):
    """Sable poussé par le vent du nord-ouest contre la falaise, au nord du sentier et au pied de la roche au sud."""
    h = 0.0
    for cx, lx, cy, haut in ((67.0, 19.0, -16.0, 29.0), (-103.0, 24.0, -10.0, 17.0)):
        ly = 21.0 if y > cy else 50.0
        h = max(h, haut * math.exp(-((x - cx) / lx) ** 2 - ((y - cy) / ly) ** 2))
    creux = 1.1 * bruit(x * 0.035, y * 0.035, 5.0) + 0.35 * math.sin(x * 0.13 + y * 0.09 + 2.5 * bruit(x * 0.04, y * 0.04, 1.0))
    h += (creux - 0.6) * min(1.0, h / 6.0) * 2.0 - 0.45
    return (z - h) * 0.62 if h > 0.02 else 9.0


@njit(**F)
def niche(x, y, z):
    """Volume à ôter de la falaise pour dégager la façade ; négatif à l'intérieur."""
    fond = recul(min(z, HAUT)) + max(0.0, z - HAUT) * 0.95
    # Au nord, la falaise s'efface devant le sentier : la terrasse y débouche de plain-pied, sans laisser une lèvre de roche trop mince.
    cote = -x - demi_largeur(z) if x < 0 else x - 21.2
    return max(cote, fond - y)


@njit(**F)
def facade(x, y, z, etat, rois=True):
    """Tout ce qui est sculpté dans la niche ; rois : les quatre colosses, que l'on ôte quand leur image vient de la bible graphique."""
    r = recul(z)
    d, m = 99.0, MUR
    # Porte et son cadre
    a = boite(x, y, z, 0, r + 0.1, 4.2, 2.35, 0.55, 4.2, 0.05)
    a = min(a, boite(x, y, z, 0, r + 0.35, 8.55, 2.6, 0.65, 0.4, 0.2))
    if a < d:
        d, m = a, PORTE
    # Tore et corniche à gorge
    w = demi_largeur(z) - 0.45
    if z < 28.2:
        a = math.sqrt((abs(x) - w) ** 2 + (y - r - 0.15) ** 2) - 0.38
        if a < d:
            d, m = a, CORNICHE
    a = max(math.sqrt((z - 27.75) ** 2 + (y - r - 0.15) ** 2) - 0.4, abs(x) - w)
    if a < d:
        d, m = a, CORNICHE
    if z > 26.5:
        g = min(1.0, max(0.0, (z - 28.1) / 2.0))
        a = max(max(y - (r + 0.25 + 1.25 * g * g), abs(z - 29.3) - 1.2) * 0.8, max(abs(x) - w - 0.5, r - 0.5 - y))
        if a < d:
            d, m = a, CORNICHE
        # Vingt-deux babouins
        p = 1.66
        i = min(10.0, max(-11.0, math.floor(x / p)))
        a = babouin(x - (i + 0.5) * p, y - r - 0.45, z - 30.5)
        if a < d:
            d, m = a, BABOUIN
        a = boite(x, y, z, 0, r - 0.1, 31.7, w, 0.25, 1.3, 0.02)
        if a < d:
            d, m = a, MUR
    # Rê-Horakhty dans sa niche, au-dessus de la porte
    a, am = debout(x, y - r + 0.35, z - 9.6, 6.0, 2)
    if a < d:
        d, m = a, am
    # Le roi offre Maât, en léger relief, de part et d'autre
    q = abs(x) - 2.75
    a = boite(q, y, z, 0, r, 12.4, 0.62, 0.16, 2.6, 0.1)
    a = min(a, oeuf(q, y, z, 0, r, 15.6, 0.45, 0.2, 0.75))
    a = min(a, os_(q, y, z, 0, r, 13.9, -0.95, r, 14.2, 0.18, 0.16))
    if a < d:
        d, m = a, PEAU
    # Colosses
    for i in range(4 if rois else 0):
        c = COLOSSES[i]
        if abs(x - c) < 6.5:
            a, am = colosse(x - c, y, z, 1 if (etat == 1 and i == 1) else 0)
            if a < d:
                d, m = a, am
    # Parapet de la terrasse et ses statues
    if y > 7.5 and z < 4.5:
        a = max(boite(x, y, z, 0, 10.9, 0.45, 18.6, 0.28, 0.45, 0.05), 3.0 - abs(x))
        i = math.floor((abs(x) - 3.0) / 2.6)
        if 0 <= i <= 5:
            q = abs(x) - 3.0 - (i + 0.5) * 2.6
            a = min(a, boite(q, y, z, 0, 10.9, 0.55, 0.5, 0.5, 0.55, 0.05))
            if int(i) % 2 == 0:
                b, bm = debout(q, y - 10.9, z - 1.1, 1.9, 1)
            else:
                b = min(oeuf(q, y, z, 0, 10.9, 1.9, 0.42, 0.45, 0.85), oeuf(q, y, z, 0, 11.05, 2.75, 0.3, 0.38, 0.32))
                bm = PLUME
            if b < d:
                d, m = b, bm
        if a < d:
            d, m = a, SOCLES
    elif not rois:                                                                # le rayon ne doit pas sauter par-dessus le parapet
        d = min(d, max(7.5 - y, z - 4.5) + 0.4)
    if etat == 1:
        # Le buste tombé, au pied du colosse
        a = boite(x + 6.9, y, z, 0, 13.2, 1.0, 1.9, 1.5, 1.25, 0.5)
        a = min(a, oeuf(x, y, z, -3.6, 14.3, 0.9, 1.9, 1.5, 1.4))
        a = min(a, os_(x, y, z, -9.6, 14.6, 0.8, -8.3, 16.4, 0.7, 1.15, 0.7))
        a = min(a, boite(x, y, z, -10.3, 12.3, 0.5, 0.9, 0.8, 0.8, 0.25)) + 0.35 * (bruit(x * 1.3, y * 1.3, z * 1.3) - 0.5)
        if a < d:
            d, m = a, PIERRE
    return d, m


@njit(**F)
def monde(x, y, z, etat, rois=True):
    """etat : 0 roche en place, 1 dégrossi, 2 sculpté, 3 sculpté mais le deuxième colosse a perdu son buste. Rend (distance, matière)."""
    d, m = falaise(x, y, z, 0), ROCHE
    if x > 40.0 or x < -27.0:
        s = dune(x, y, z)
        if s < d:
            d, m = s, SABLE
    if etat == 0:
        return d, m
    n = niche(x, y, z)
    if etat == 1:
        n += 0.42 + 0.3 * (bruit(x * 0.7, y * 0.7, z * 0.9) - 0.5)
        n = max(n, 0.0 - z + 0.0)
    d = max(d, -n * 0.95)
    if n < 1.0 and abs(n) < 0.35:
        m = MUR
    # Baie de la porte et niche du dieu
    r = recul(z)
    trou = min(boite(x, y, z, 0, r - 2.0, 3.1, 1.45, 3.2, 3.3, 0.02), boite(x, y, z, 0, r - 0.2, 13.2, 1.55, 1.35, 3.9, 0.05))
    if abs(x) < 21 and y < 18 and z < 35:
        a, am = facade(x, y, z, 1 if etat == 3 else 0, rois)
        if etat == 1:
            for i in range(4):                                            # masses équarries, avant toute forme
                q = x - COLOSSES[i]
                if i == 0:
                    a = 99.0
                a = min(a, boite(q, y, z, 0, 4.6, 4.7, 3.95, 5.1, 5.0, 0.25))
                a = min(a, boite(q, y, z, 0, 1.4, 11.2, 3.95, 3.2, 3.6, 0.3))
                a = min(a, boite(q, y, z, 0, 1.5, 17.0, 2.7, 3.3, 5.3, 0.35))
            a = min(a, boite(x, y, z, 0, r + 0.2, 30.3, 18.2, 1.9, 3.0, 0.3))
            a = min(a, boite(x, y, z, 0, r, 13.0, 2.3, 1.0, 4.4, 0.3))
            a = min(a, max(boite(x, y, z, 0, 10.9, 1.5, 18.8, 0.8, 1.7, 0.2), 2.7 - abs(x)))
            facettes = 0.5 * bruit(x * 0.8, y * 0.8, z * 0.8) + 0.25 * bruit(x * 2.1, y * 2.1, z * 2.1)
            a += 0.30 * facettes
            am = PIERRE
            if a < d:
                d, m = a, am
            return d * 0.9, m
        if a < d:
            d, m = a, am
        if am != PLUME and -trou > d:
            # On creuse la baie, mais la statue du dieu reste dans sa niche.
            g, gm = debout(x, y - r + 0.35, z - 9.6, 6.0, 2)
            d, m = -trou, NOIR if z < 7 else MUR
            if g < d:
                d, m = g, gm
        elif -trou > d and z < 7:
            d, m = -trou, NOIR
    return d * 0.9, m


@njit(**F)
def fond(x, y, z, etat):
    """La façade sans ses colosses."""
    return monde(x, y, z, etat, etat < 2)


@njit(**F)
def rois(x, y, z, etat):
    """Les quatre colosses seuls : ils disent la profondeur et l'altitude de leurs images."""
    d, m = 9.0, PIERRE
    for i in range(4):
        q = x - COLOSSES[i]
        a, am = colosse(q, y, z, 0)
        a = max(a, abs(q) - 4.6)
        if a < d: d, m = a, am
    return d, m


@njit(**F)
def ombres(x, y, z, etat):
    return monde(x, y, z, etat, True)
