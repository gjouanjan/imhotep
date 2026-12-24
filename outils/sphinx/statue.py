"""Le Sphinx de Gizeh en volumes (fonctions de distance), en mètres.

Repère : X le long du corps, vers l'est (le visage regarde vers +X), Y vers le sud, Z vers le haut ; l'origine est au sol, au milieu du corps.
Trois états d'une même butte de calcaire, chacun contenu dans le précédent : la roche en place, le dégrossi, le sculpté.
Longueur 72,5 m, hauteur 20,2 m, largeur 19 m aux hanches : cotes publiées. Le modelé et la butte d'origine sont restitués.
"""
import math
import os
import sys
from numba import njit

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "abou_simbel"))
from volumes import (F, FM, smin, boite, oeuf, os_, cone, bruit, tirage)

# Matières. ROCHE et SABLE gardent les numéros d'Abou Simbel : le lancer de rayons les éclaire plus doucement.
ROCHE, PIERRE, PEAU, NEMES, OR, CORPS, BARBE, NOIR, MACON, FAILLE, SOL = 0, 1, 2, 3, 16, 5, 8, 14, 9, 10, 11
SABLE = 20
TEMPLE = 12
CHEMIN = 13


@njit(**FM)
def pas(a, b, x):
    t = min(1.0, max(0.0, (x - a) / (b - a)))
    return t * t * (3 - 2 * t)


# ---------------------------------------------------------------- la butte et le plateau

CRETE_X = (-60.0, -50.0, -38.0, -20.0, 0.0, 6.0, 13.0, 20.0, 25.0, 32.0, 38.0, 46.0, 54.0)
CRETE_Z = (9.0, 10.5, 13.4, 15.2, 15.6, 19.0, 21.0, 20.6, 14.0, 8.8, 6.8, 2.2, 0.0)


@njit(**FM)
def crete(x):
    """Hauteur de la butte dans l'axe : les mêmes nombres que TombSimulation.Statue.cs."""
    if x <= CRETE_X[0] or x >= CRETE_X[-1]:
        return 9.0 if x < 0 else 0.0
    for k in range(len(CRETE_X) - 1):
        if x < CRETE_X[k + 1]:
            t = (x - CRETE_X[k]) / (CRETE_X[k + 1] - CRETE_X[k])
            return CRETE_Z[k] + (CRETE_Z[k + 1] - CRETE_Z[k]) * t
    return 0.0


@njit(**F)
def terrain(x, y):
    """Le plateau monte vers l'ouest et vers le nord ; au sud et à l'est, l'esplanade du chantier est à plat."""
    x += 26.0 * (bruit(y * 0.045, 3.0, 9.0) - 0.5) * pas(-19.0, -40.0, y)      # le bord du banc serpente
    ouest = 8.5 * pas(-38.0, -58.0, x) * pas(16.0 + 1.6 * max(0.0, -44.0 - x), 7.0 + 1.6 * max(0.0, -44.0 - x), y)
    nord = 7.0 * pas(-13.0, -26.0, y) * pas(52.0, 8.0, x)
    g = max(ouest, nord) + 0.018 * max(0.0, -x - 60.0) + 0.016 * max(0.0, -y - 40.0) * pas(90.0, 20.0, x)
    if g > 0.05:
        g += min(1.0, g / 3.0) * (1.6 * (bruit(x * 0.05, y * 0.05, 2.0) - 0.5) + 0.5 * (bruit(x * 0.3, y * 0.3, 7.0) - 0.5))
    return g


@njit(**F)
def butte(x, y):
    g = terrain(x, y)
    c = crete(x)
    if c > 0.1 and abs(y) < 22:
        f = c * math.exp(-(abs(y) / 10.5) ** 3)
        if f > 0.05:
            f += min(1.0, f / 3.0) * (1.2 * (bruit(x * 0.16, y * 0.16, 3.0) - 0.62) + 0.7 * (bruit(x * 0.6, y * 0.6, 5.0) - 0.6))
        g = max(g, min(f, 20.9))
    # Les lits de calcaire font des marches : bancs durs en saillie, bancs tendres en retrait.
    if g > 0.4:
        p = 1.7
        k = g / p + 0.25 * bruit(x * 0.08, y * 0.08, 1.0)
        f = k - math.floor(k)
        g += p * (pas(0.25, 0.75, f) - f) * 0.62
    return g


@njit(**F)
def fosse(x, y, z):
    """Volume à ôter autour de la statue ; négatif dedans. Ouvert à l'est et au sud, où l'on travaille."""
    n = max(max(-41.5 - 0.13 * z - x, x - 62.0), max(-15.5 - 0.15 * z - y, y - 40.0))
    n = max(n, -z)
    # Près de la queue, le fossé n'a jamais été fini : un banc de roche est resté.
    b = boite(x, y, z, -39.5, -11.0, 0.8, 3.4, 5.5, 1.1, 0.15) + 0.35 * (bruit(x, y, z) - 0.5)
    return max(n, -b)


# ---------------------------------------------------------------- la statue

@njit(**F)
def buste(x, y, z, barbe, s, sz):
    """Tête royale coiffée du némès, d'après le colosse d'Abou Simbel mis à l'échelle ; sans double couronne."""
    Y = (x - 9.6) / s            # avant, dans le repère du colosse
    z = (z - 20.25) / sz + 15.9
    x = abs(y) / s
    y = Y
    d, m = 99.0, PEAU
    v = cone(x, y, z, 0, 1.7, 9.5, 12.9, 1.5, 1.05)
    v = smin(v, oeuf(x, y, z, 0, 2.25, 13.5, 1.44, 1.55, 1.85), 0.4)
    v = smin(v, oeuf(x, y, z, 0, 2.75, 12.5, 1.0, 1.12, 0.95), 0.6)
    v = smin(v, oeuf(x, y, z, 0.76, 3.02, 13.2, 0.55, 0.42, 0.55), 0.4)
    v = -smin(-v, oeuf(x, y, z, 0.66, 3.98, 13.84, 0.56, 0.3, 0.25), 0.14)      # orbites
    v = smin(v, oeuf(x, y, z, 0.66, 3.50, 13.82, 0.46, 0.2, 0.17), 0.05)
    v = smin(v, os_(x, y, z, 0.16, 3.70, 14.2, 0.75, 3.55, 14.27, 0.07, 0.07), 0.12)  # sourcils
    v = smin(v, os_(x, y, z, 0.75, 3.55, 14.27, 1.22, 3.15, 14.12, 0.07, 0.04), 0.1)
    v = smin(v, os_(x, y, z, 0, 3.62, 14.0, 0, 3.92, 13.38, 0.13, 0.22), 0.2)     # nez droit et large
    v = smin(v, oeuf(x, y, z, 0.2, 3.78, 13.3, 0.22, 0.2, 0.13), 0.1)
    v = smin(v, oeuf(x, y, z, 0, 3.66, 12.92, 0.62, 0.24, 0.09), 0.07)             # lèvres
    v = smin(v, oeuf(x, y, z, 0, 3.62, 12.74, 0.52, 0.25, 0.11), 0.07)
    v = min(v, oeuf(x, y, z, 1.6, 2.4, 13.65, 0.2, 0.4, 0.6))
    if v < d:
        d, m = v, PEAU
    e = oeuf(x, y, z, 0.66, 3.52, 13.82, 0.38, 0.2, 0.12)
    if e < d + 0.03 and 13.6 < z < 14.02:
        m = NOIR if math.sqrt((x - 0.66) ** 2 + (z - 13.82) ** 2) < 0.125 or e > d - 0.004 else MACON
    # Némès : calotte plate, ailes qui s'évasent, retombées sur la poitrine, natte dans le dos
    f = 0.026 * math.cos(z * 13.5)
    n = max(oeuf(x, y, z, 0, 1.6, 14.35, 2.0, 2.05, 1.5), -(z - 14.35))
    l = min(1.0, max(0.0, (15.1 - z) / 4.0))
    aile = max((x - (1.55 + 1.35 * math.sqrt(l))) * 0.85, max(abs(y - 1.3) - (1.05 + 0.15 * l), max(z - 14.95, 10.9 - z)))
    n = smin(n, aile - 0.08, 0.2)
    r = boite(x, y - 0.12 * (12.2 - z), z, 1.3, 2.95, 11.0, 0.72, 0.36, 1.5, 0.15)
    n = smin(n, r, 0.15) + f * 0.6
    n = smin(n, os_(x, y, z, 0, 0.9, 14.2, 0, -0.5, 11.4, 1.5, 1.05) + f * 0.5, 0.3)          # la nuque descend en pente jusqu'au dos
    n = smin(n, boite(x, y, z, 0, 1.35, 14.75, 1.55, 1.35, 0.7, 0.45), 0.3)
    n = max(n, -(oeuf(x, y, z, 0, 3.55, 13.25, 1.55, 1.4, 1.6)))
    if n < d:
        d, m = n, NEMES
    n = max(cone(x, y, z, 0, 1.75, 14.3, 14.72, 1.94, 1.98), -(y - 1.0))
    if n < d:
        d, m = n, OR
    n = min(os_(x, y, z, 0, 3.7, 14.45, 0, 3.92, 15.05, 0.18, 0.3), oeuf(x, y, z, 0, 4.12, 15.25, 0.2, 0.32, 0.2))
    if n < d:
        d, m = n, OR
    if barbe:                      # barbe divine, tressée, relevée au bout, portée par un pilier contre la poitrine
        t = min(1.0, max(0.0, (12.2 - z) / 2.8))
        b = max(math.sqrt((x * 1.0) ** 2 + (y - 3.72 - 0.75 * t) ** 2) - (0.40 + 0.16 * t), max(z - 12.3, 9.5 - z)) + 0.03 * math.cos(z * 17)
        if b < d:
            d, m = b, BARBE
        b = boite(x, y, z, 0, 3.1, 10.8, 0.2, 0.9, 1.2, 0.03)
        if b < d:
            d, m = b, PIERRE
    return d * min(s, sz), m


# Cotes de la vraie tête : bouche de 2,3 m, coiffe de 10 à 11 m de large. Moins haute que large, elle laisse voir le cou, comme sur les photos.
TAILLE_TETE, HAUT_TETE = 1.9, 1.62


@njit(**F)
def tete(x, y, z, barbe):
    return buste(x, y, z, barbe, TAILLE_TETE, HAUT_TETE)


@njit(**F)
def corps(x, y, z, brise):
    """Le lion couché : tronc, hanches, pattes, queue. brise : la hanche du sud s'est détachée le long de la faille."""
    a = abs(y)
    # Tronc : une longue poutre arrondie, plus étroite à la taille, plus haute aux épaules
    t = pas(-22.0, 10.0, x)
    haut = 9.9 + 1.7 * t - 0.25 * math.exp(-((x + 10.0) / 7.0) ** 2)      # dos presque plat, un peu plus haut aux épaules
    demi = 4.9 + 1.2 * math.exp(-((x + 25.0) / 8.0) ** 2) + 1.7 * math.exp(-((x - 8.0) / 9.0) ** 2)
    qx = max(-31.0 - x, x - 13.0)
    q = ((a / demi) ** 2.8 + (max(0.0, z - 4.0) / (haut - 4.0)) ** 2.8) ** (1 / 2.8) - 1.0
    d = -smin(-q * 4.6, -(qx + 1.2), 4.0)                                                  # la croupe tombe en s'arrondissant
    d = smin(d, boite(x, y, z, -28.6, 0, 3.9, 7.0, 6.8, 5.0, 3.6), 2.0)                       # croupe
    e = boite(x, y, z, 10.0, 0, 5.0, 7.2, 6.4, 4.8, 3.0)                                    # poitrail droit, qui monte vers le cou
    e = smin(e, oeuf(x, y, z, 8.4, 0, 8.8, 5.4, 5.4, 3.0), 1.8)
    d = smin(d, e, 1.8)
    d = smin(d, oeuf(x, y, z, 12.6, 0, 4.2, 5.8, 5.8, 4.4), 1.6)                             # le poitrail avance vers le bas
    # Côtes et creux du flanc
    if -14 < x < 8 and 3 < z < 9:
        d += 0.10 * math.cos(x * 1.9) * min(1.0, max(0.0, 1 - abs(z - 6) / 3))
    # Hanches et pattes arrière
    h = oeuf(x, a, z, -23.5, 6.0, 3.4, 8.2, 3.4, 4.6)
    h = smin(h, os_(x, a, z, -14.0, 7.4, 3.2, -19.0, 7.6, 1.8, 2.2, 1.7), 1.2)
    h = smin(h, boite(x, a, z, -12.5, 7.7, 1.45, 8.5, 1.65, 1.45, 0.9), 0.9)
    f = boite(x, a, z, -5.6, 7.7, 1.7, 2.6, 1.95, 1.7, 1.1)
    if x > -6.5:
        f += 0.22 * max(0.0, math.cos((a - 7.7) * 2 * math.pi / 0.98 + math.pi)) * min(1.0, (x + 6.5) / 2.0)
    h = smin(h, f, 0.7)
    if brise and y > 0:
        c = x + 13.6 + 0.35 * (z - 6) + 0.8 * bruit(y * 0.8, z * 0.8, 1.0)
        h = max(h, -max(boite(x, y, z, -16.5, 9.0, 7.6, 6.5, 4.3, 5.6, 0.3) + 0.9 * (bruit(x * 0.7, y * 0.7, z * 0.7) - 0.5), -99.0))
    d = smin(d, h, 0.9)
    if brise:
        d = max(d, -(boite(x, y, z, -16.0, 7.6, 8.8, 5.6, 3.4, 4.6, 0.3) + 0.9 * (bruit(x * 0.7, y * 0.7, z * 0.7) - 0.5)))
    # Épaules et pattes avant : quinze mètres devant le poitrail
    e = oeuf(x, a, z, 8.6, 5.3, 5.8, 6.2, 3.3, 5.6)
    e = smin(e, os_(x, a, z, 6.5, 6.4, 2.7, 15.0, 6.2, 2.8, 2.9, 2.8), 1.4)
    p = boite(x, a, z, 22.5, 6.0, 2.25, 12.0, 2.55, 2.25, 1.5)
    p = smin(p, boite(x, a, z, 32.2, 6.0, 2.55, 4.1, 3.05, 2.55, 1.7), 1.6)
    if x > 32.0:                                                                            # quatre doigts
        p += 0.36 * max(0.0, math.cos((a - 6.0) * 2 * math.pi / 1.53 + math.pi)) * min(1.0, (x - 32.0) / 2.5) - 0.05
    e = smin(e, p, 1.2)
    d = smin(d, e, 0.8)
    m = CORPS
    # Queue enroulée sur la cuisse du sud
    q, ax, ay, az = 99.0, -35.0, 0.5, 2.6
    for k in range(1, 13):
        t = k / 12.0
        w = 1.0 - (1.0 - t) ** 1.7
        bx, by, bz = -35.4 + 23.5 * t * t + 1.0 * t, 0.5 + 9.9 * math.sin(min(1.0, 1.5 * t) * 1.5708), 2.6 - 1.7 * w + 4.2 * max(0.0, t - 0.72) ** 1.3 * 2.2
        if t > 0.72:
            by -= 1.3 * (t - 0.72)
        q = min(q, os_(x, y, z, ax, ay, az, bx, by, bz, 0.62, 0.62 if k < 11 else 0.9))
        ax, ay, az = bx, by, bz
    d = min(d, q)
    d = max(d, -z)
    # La grande faille à la taille, plus large en haut
    if abs(x + 13.0) < 4 and not brise:
        c = abs(x + 13.0 + 0.16 * (z - 6) + 0.7 * (bruit(z * 0.5, y * 0.4, 2.0) - 0.5)) - (0.02 + 0.03 * max(0.0, z - 2.0))
        if c < 0.35:
            d = max(d, -max(c, d - 99.0 if False else -(0.7 + d)))
            if c < 0.05:
                m = FAILLE
    if brise:
        g = boite(x + y * 0.5, y, z, -10.5, 14.3, 0.8, 2.2, 1.4, 1.2, 0.4)
        g = min(g, oeuf(x, y, z, -21.0, 14.8, 0.7, 2.0, 1.4, 1.3))
        g = min(g, boite(x, y - x * 0.4, z, -18.0, 21.4, 0.4, 1.0, 0.9, 0.8, 0.3)) + 0.5 * (bruit(x * 1.1, y * 1.1, z * 1.1) - 0.5)
        if g < d:
            d, m = g, PIERRE
    return d, m


@njit(**F)
def masse(x, y, z):
    """Le dégrossi : des blocs francs où la statue tient tout entière. Mêmes cotes que MassFront dans la simulation."""
    a = abs(y)
    d = boite(x, a, z, -24.5, 0, 0, 11.8, 10.6, 5.4, 0.4)
    d = min(d, boite(x, a, z, -24.0, 0, 0, 11.6, 8.2, 11.4, 0.7))
    d = min(d, boite(x, a, z, -8.0, 0, 0, 14.0, 9.7, 2.9, 0.4))
    d = min(d, boite(x, a, z, -6.0, 0, 0, 26.0, 6.9, 12.8, 0.8))
    d = min(d, boite(x, a, z, 13.0, 0, 0, 8.0, 8.6, 10.9, 0.7))
    d = min(d, boite(x, a, z, 13.0, 0, 11, 7.2, 7.0, 6.2, 0.6))
    d = min(d, boite(x, a, z, 13.0, 0, 14, 6.4, 5.4, 6.4, 0.6))
    d = min(d, boite(x, a, z, 27.0, 6.0, 0, 10.0, 3.4, 5.5, 0.4))
    return max(d + 0.35 * bruit(x * 0.8, y * 0.8, z * 0.8) + 0.18 * bruit(x * 2.1, y * 2.1, z * 2.1), -z)


@njit(**F)
def monde(x, y, z, etat):
    """etat : 0 roche en place, 1 dégrossi, 2 sculpté, 3 sculpté avec la barbe, 4 sculpté, hanche brisée,
    5 le fossé seul, sans la statue. Rend (distance, matière)."""
    d, m = (z - butte(x, y)) * 0.42, ROCHE
    if etat == 0:
        return d, (ROCHE if butte(x, y) > 0.12 else SOL)
    n = fosse(x, y, z)
    c = -(n + 0.25 * (bruit(x * 0.5, y * 0.5, z * 1.6) - 0.5)) * 0.9
    if c > d:
        d, m = c, ROCHE
        if z < 0.25:
            m = SOL
    elif z < 0.12:
        m = SOL
    if d > z:                                  # le sol de l'esplanade et du fossé
        d, m = z, SOL
    if etat != 5 and abs(x) < 41 and abs(y) < 24 and z < 22.5:
        if etat == 1:
            a, am = masse(x, y, z), PIERRE
        else:
            a, am = corps(x, y, z, etat == 4)
            b, bm = tete(x, y, z, etat == 3)
            if b < a:
                a, am = b, bm
        if a < d:
            d, m = a, am
    return d * 0.8, m
