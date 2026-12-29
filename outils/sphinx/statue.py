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


TETE = 1.357         # la tête, plus grande que la vraie d'un tiers, comme sur les rendus de référence (la vraie paraît minuscule vue d'ici)


@njit(**FM)
def monte(z):
    """La simulation compte des rangs d'un mètre jusqu'à 21 ; au-dessus du dos, chacun est étiré pour loger la grande tête.
    Même formule que SphinxView.Rise et sphinx.gdshader."""
    return z if z <= 11.0 else 11.0 + (z - 11.0) * 1.45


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
        g = max(g, monte(min(f, 20.9)))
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
    """Petite tête royale coiffée du némès, d'après le colosse d'Abou Simbel : elle ne sert plus qu'à la statue de Khéphren (roi.py)."""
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


# Profil et face de la coiffe, en mètres : relevés sur des photos (profil sud, trois quarts de Bonfils) et sur le relevé de M. Lehner
# (Cambridge Archaeological Journal 2, 1992) : plan de 20 coudées sur 20, un peu moins de 12 coudées de haut, dessus presque plat.
COIFFE_Z = (14.2, 14.7, 15.2, 17.0, 18.4, 19.2, 19.75, 20.05, 20.3)
COIFFE_L = (4.95, 5.0, 4.85, 4.25, 3.6, 3.05, 2.4, 1.7, 0.5)          # demi-largeur, de face
COIFFE_D = (6.0, 6.3, 6.7, 6.5, 5.6, 4.6, 3.6, 2.6, 1.0)             # profondeur derrière les oreilles, de profil


@njit(**FM)
def table(t, z):
    if z <= COIFFE_Z[0]:
        return t[0]
    for k in range(len(COIFFE_Z) - 1):
        if z < COIFFE_Z[k + 1]:
            return t[k] + (t[k + 1] - t[k]) * (z - COIFFE_Z[k]) / (COIFFE_Z[k + 1] - COIFFE_Z[k])
    return t[-1]


@njit(**F)
def tete(x, y, z, barbe):
    """La tête du Sphinx : visage large et court, mâchoire carrée, grandes oreilles, coiffe évasée et profonde, cou épais."""
    x -= 1.0
    a = abs(y)
    if (x - 10.5) ** 2 + a * a + (z - 15.5) ** 2 > 1500.0:
        return math.sqrt((x - 10.5) ** 2 + a * a + (z - 15.5) ** 2) - 11.5, NEMES
    # Visage
    v = oeuf(x, a, z, 11.5, 0, 16.7, 2.45, 2.5, 2.75)
    v = smin(v, boite(x, a, z, 11.5, 0, 15.65, 2.0, 2.55, 1.6, 0.95), 0.6)                      # mâchoire carrée
    v = smin(v, oeuf(x, a, z, 12.6, 1.35, 16.1, 1.3, 1.1, 1.0), 0.8)                       # joues pleines
    v = smin(v, oeuf(x, a, z, 13.1, 0, 15.35, 1.35, 1.6, 0.95), 0.7)                           # bas du visage, en avant
    v = smin(v, boite(x, a, z, 12.7, 0, 14.55, 1.35, 1.4, 0.55, 0.5), 0.7)                          # menton
    v = smin(v, os_(x, a, z, 13.45, 0.3, 18.2, 13.0, 1.85, 18.2, 0.24, 0.18), 0.35)              # arcade
    v = -smin(-v, oeuf(x, a, z, 13.95, 1.1, 17.72, 0.62, 0.78, 0.42), 0.3)                     # orbite
    v = smin(v, oeuf(x, a, z, 12.75, 1.12, 17.72, 0.72, 0.85, 0.5), 0.12)                      # œil
    v = smin(v, os_(x, a, z, 13.4, 0, 18.1, 14.3, 0, 16.6, 0.24, 0.33), 0.35)                 # nez droit et large
    v = smin(v, oeuf(x, a, z, 13.95, 0.42, 16.45, 0.42, 0.27, 0.22), 0.2)
    v = smin(v, oeuf(x, a, z, 13.95, 0, 15.62 + 0.05 * a * a, 0.55, 1.2, 0.21), 0.16)                        # lèvres : 2,3 m de large
    v = smin(v, oeuf(x, a, z, 13.9, 0, 15.18 + 0.05 * a * a, 0.55, 1.05, 0.24), 0.16)
    v = -smin(-v, oeuf(x, a, z, 14.55, 0, 15.41 + 0.05 * a * a, 0.35, 1.25, 0.05), 0.08)
    m = PEAU
    if x > 12.2:
        r = math.sqrt(((a - 1.12) / 0.74) ** 2 + ((z - 17.72 - 0.05 * (a - 1.12)) / 0.25) ** 2)
        v -= 0.05 * math.exp(-((r - 1.12) / 0.16) ** 2)                                         # paupières
        if r < 1.0:
            m = NOIR if (a - 1.08) ** 2 + (z - 17.75) ** 2 < 0.10 else MACON
        elif r < 1.22 or (1.7 < a < 2.45 and abs(z - 17.73) < 0.055):
            m = NOIR
        elif 0.35 < a < 2.1 and abs(z - 18.32 + 0.16 * (a - 1.0) ** 2) < 0.07:
            m = NOIR
    d = v
    # Oreilles, tournées vers l'avant
    e = oeuf(x, a, z, 11.75, 2.95, 17.05, 0.34, 0.62, 1.08)
    e = -smin(-e, oeuf(x, a, z, 12.12, 3.0, 17.2, 0.26, 0.34, 0.68), 0.1)
    if e < d:
        d, m = e, PEAU
    # Cou épais, qui s'élargit vers les épaules
    c = os_(x, a, z, 10.9, 0, 15.2, 10.4, 0, 10.6, 2.35, 3.1)
    c = smin(c, os_(x, a, z, 8.0, 0, 15.2, 7.6, 0, 10.6, 2.2, 3.0), 0.8)
    if c < d:
        d, m = c, PEAU
    d = min(d, smin(v, c, 0.5))
    # Coiffe : évasée de face, profonde de profil, coupée net devant les oreilles
    f = 0.03 * math.cos(z * 10.0)
    l, p = table(COIFFE_L, z), table(COIFFE_D, z)
    q = ((a / l) ** 2.3 + (max(0.0, 11.4 - x) / p) ** 2.3) ** (1 / 2.3) - 1.0
    n = max(max(q * min(l, p) * 0.7, x - 11.4), max(14.2 + 0.10 * (5.0 - a) - z, z - 20.22))
    n = smin(n, max(oeuf(x, a, z, 10.9, 0, 18.5, 2.7, 2.95, 1.95), max(18.75 - z, z - 20.22)), 0.35)     # le devant, au-dessus du bandeau
    n = smin(n, os_(x, a, z, 5.8, 0, 15.0, 3.4, 0, 12.2, 1.3, 0.95), 0.6)                                # natte sur le dos
    # Les pans descendent des oreilles sur le poitrail
    s = 11.55 + 0.62 * max(0.0, 15.0 - z)
    n = smin(n, boite((x - s) * 0.85, a, z, 0, 2.75 - 0.10 * (14.0 - z), 12.7, 0.3, 1.08, 2.8, 0.15), 0.25) + f
    if n < d:
        d, m = n, NEMES
    n = max(max(math.sqrt(((x - 10.9) * 1.07) ** 2 + a * a) - 2.93, abs(z - 18.72) - 0.24), 10.9 - x)
    if n < d:
        d, m = n, OR
    n = min(os_(x, a, z, 13.6, 0, 18.7, 13.35, 0, 19.7, 0.17, 0.32), oeuf(x, a, z, 13.62, 0, 20.05, 0.4, 0.2, 0.2))
    if n < d:
        d, m = n, OR
    if barbe:                      # barbe divine, tressée, relevée au bout, portée par un pilier contre la poitrine
        t = min(1.0, max(0.0, (14.5 - z) / 4.2))
        b = max(math.sqrt((x - 13.6 - 1.5 * t * t) ** 2 + a * a) - (0.55 + 0.12 * t), max(z - 14.6, 10.2 - z)) * 0.9 + 0.04 * math.cos(z * 9)
        if b < d:
            d, m = b, BARBE
        b = boite(x, a, z, 12.6, 0, 12.4, 1.1 , 0.3, 2.1, 0.03)
        if b < d:
            d, m = b, PIERRE
    return d * 0.85, m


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
    d = -smin(-q * 4.6, -(qx + 1.6), 5.5)                                                  # la croupe tombe en s'arrondissant
    d = smin(d, boite(x, y, z, -28.6, 0, 3.3, 6.6, 6.6, 5.0, 4.4), 1.8)                       # croupe
    e = boite(x, y, z, 10.0, 0, 5.0, 7.2, 6.4, 4.8, 3.0)                                    # poitrail droit, qui monte vers le cou
    e = smin(e, oeuf(x, y, z, 8.4, 0, 8.8, 5.4, 5.4, 3.0), 1.8)
    d = smin(d, e, 1.8)
    d = smin(d, oeuf(x, y, z, 12.6, 0, 4.2, 5.8, 5.8, 4.4), 1.6)                             # le poitrail avance vers le bas
    # Côtes et creux du flanc
    if -14 < x < 8 and 3 < z < 9:
        d += 0.13 * math.cos(x * 2.3 + z * .35) * min(1.0, max(0.0, 1 - abs(z - 6) / 3))
    # Hanches et pattes arrière
    h = oeuf(x, a, z, -24.6, 5.6, 4.3, 7.6, 3.3, 5.6)                                     # la cuisse, ronde et bien détachée du dos
    h = smin(h, oeuf(x, a, z, -20.0, 6.6, 2.6, 5.6, 2.9, 3.4), 0.9)
    h = smin(h, os_(x, a, z, -14.0, 7.4, 3.2, -19.0, 7.6, 1.8, 2.2, 1.7), 1.2)
    h = smin(h, boite(x, a, z, -12.5, 7.7, 1.45, 8.5, 1.65, 1.45, 0.9), 0.9)
    f = boite(x, a, z, -5.6, 7.7, 1.7, 2.6, 1.95, 1.7, 1.1)
    if x > -6.5:
        f += 0.22 * max(0.0, math.cos((a - 7.7) * 2 * math.pi / 0.98 + math.pi)) * min(1.0, (x + 6.5) / 2.0)
    h = smin(h, f, 0.7)
    if brise and y > 0:
        c = x + 13.6 + 0.35 * (z - 6) + 0.8 * bruit(y * 0.8, z * 0.8, 1.0)
        h = max(h, -max(boite(x, y, z, -16.5, 9.0, 7.6, 6.5, 4.3, 5.6, 0.3) + 0.9 * (bruit(x * 0.7, y * 0.7, z * 0.7) - 0.5), -99.0))
    d = smin(d, h, 0.35)
    if brise:
        d = max(d, -(boite(x, y, z, -16.0, 7.6, 8.8, 5.6, 3.4, 4.6, 0.3) + 0.9 * (bruit(x * 0.7, y * 0.7, z * 0.7) - 0.5)))
    # Épaules et pattes avant : quinze mètres devant le poitrail
    e = oeuf(x, a, z, 7.6, 5.2, 6.2, 4.7, 3.1, 5.2)
    e = smin(e, oeuf(x, a, z, 10.6, 5.6, 4.0, 5.0, 3.0, 3.4), 1.0)
    e = smin(e, os_(x, a, z, 6.5, 6.4, 2.7, 15.0, 6.2, 2.8, 2.9, 2.8), 1.4)
    p = boite(x, a, z, 22.5, 6.0, 2.25, 12.0, 2.55, 2.25, 1.5)
    p = smin(p, boite(x, a, z, 32.2, 6.0, 2.55, 4.1, 3.05, 2.55, 1.7), 1.6)
    if x > 32.0:                                                                            # quatre doigts
        p += 0.36 * max(0.0, math.cos((a - 6.0) * 2 * math.pi / 1.53 + math.pi)) * min(1.0, (x - 32.0) / 2.5) - 0.05
    e = smin(e, p, 1.2)
    d = smin(d, e, 0.4)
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
        c = abs(x + 13.0 + 0.16 * (z - 6) + 0.7 * (bruit(z * 0.5, y * 0.4, 2.0) - 0.5)) - (0.02 + 0.015 * max(0.0, z - 2.0))
        if c < 0.35:
            d = max(d, -max(c, d - 99.0 if False else -(0.35 + d)))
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
    d = min(d, boite(x, a, z, -24.0, 0, 0, 11.6, 8.2, 11.58, 0.7))
    d = min(d, boite(x, a, z, -8.0, 0, 0, 14.0, 9.7, 2.9, 0.4))
    d = min(d, boite(x, a, z, -6.0, 0, 0, 26.0, 6.9, 13.61, 0.8))
    d = min(d, boite(x, a, z, 13.0, 0, 0, 8.0, 8.6, 10.9, 0.7))
    d = min(d, boite(x, a, z, 13.0, 0, 11, 7.2, 7.0, 8.99, 0.6))
    d = min(d, boite(x, a, z, 13.0, 0, 14, 6.4, 5.4, 10.63, 0.6))
    d = min(d, boite(x, a, z, 27.0, 6.0, 0, 10.0, 3.4, 5.5, 0.4))
    return max(d + 0.35 * bruit(x * 0.8, y * 0.8, z * 0.8) + 0.18 * bruit(x * 2.1, y * 2.1, z * 2.1), -z)


@njit(**F)
def decor(x, y, z, etat, avec_tete):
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
    if etat != 5 and abs(x) < 41 and abs(y) < 24 and z < 26.5:
        if etat == 1:
            a, am = masse(x, y, z), PIERRE
        else:
            a, am = corps(x, y, z, etat == 4)
            if avec_tete:
                b, bm = tete(10.5 + (x - 10.5) / TETE, y / TETE, 9.0 + (z - 9.0) / TETE, etat == 3)
                b *= TETE
            else:                                                  # le moignon du cou, sous l'image de la tête
                b, bm = max(os_(x, abs(y), z, 11.6, 0, 12.0, 11.2, 0, 10.6, 3.0, 3.9), z - 12.4), CORPS
            if b < a:
                a, am = b, bm
        if a < d:
            d, m = a, am
    return d * 0.8, m


@njit(**F)
def monde(x, y, z, etat):
    return decor(x, y, z, etat, True)


@njit(**F)
def sans_tete(x, y, z, etat):
    """La même scène, sans la tête : elle vient d'une image (bible.py), et le volume ne sert plus qu'à son ombre et à ses altitudes."""
    return decor(x, y, z, etat, False)
