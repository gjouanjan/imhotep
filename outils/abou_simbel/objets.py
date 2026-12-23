"""Ce qui se dresse dans le temple : piliers osiriaques, statues du sanctuaire, barque sacrée. Mètres ; etat : 0 brut, 1 sculpté (et peint)."""
import math
from numba import njit
from volumes import (F, FM, smin, boite, oeuf, os_, cone, bruit, ROCHE, PIERRE, PEAU, NEMES, ROUGE, BLANC, PAGNE, TRONE, BARBE, NOIR, SOCLES, OR, MUR, BLEU,
                     PLUME, CORNICHE)

PILIER = 9.0


@njit(**F)
def roi_osiris(x, y, z):
    """Le roi debout, bras croisés, crosse et fléau en mains ; 8 m, tourné vers +y. y = 0 : face du pilier."""
    z -= 0.35
    x = abs(x)
    y -= 0.45
    d, m = boite(x, y, z, 0, 0, -0.15, 0.95, 0.72, 0.2, 0.04), SOCLES
    c = os_(x, y, z, 0.36, 0.05, 2.6, 0.34, 0.0, 0.35, 0.36, 0.25)
    c = smin(c, boite(x, y, z, 0.35, 0.4, 0.16, 0.27, 0.55, 0.16, 0.1), 0.25)
    c = min(c, smin(oeuf(x, y, z, 0, 0, 4.6, 0.86, 0.5, 1.0), oeuf(x, y, z, 0.6, 0, 5.15, 0.42, 0.42, 0.42), 0.35))
    c = min(c, os_(x, y, z, 0.98, 0.02, 5.1, 0.95, 0.2, 4.05, 0.25, 0.2))
    c = smin(c, os_(x, y, z, 0.95, 0.2, 4.05, 0.12, 0.62, 4.65, 0.2, 0.17), 0.1)
    if c < d:
        d, m = c, PEAU
    k = cone(x, y * 1.25, z, 0, 0, 2.05, 3.9, 0.92, 0.72)
    k = max(k, -(boite(x, y, z, 0, 0.9, 2.0, 0.1, 0.4, 0.5, 0.02)))
    if k < d:
        d, m = k, PAGNE
    k = boite(x, y, z, 0, 0.75, 3.0, 0.2, 0.18, 0.95, 0.05)
    if k < d:
        d, m = k, OR
    k = min(os_(x, y, z, 0.12, 0.72, 4.6, 0.62, 0.66, 5.7, 0.07, 0.07), boite(x, y, z, 0, 0, 3.92, 0.76, 0.52, 0.12, 0.05))
    if k < d:
        d, m = k, OR
    v = smin(oeuf(x, y, z, 0, 0.12, 6.15, 0.45, 0.5, 0.58), oeuf(x, y, z, 0, 0.3, 5.88, 0.3, 0.34, 0.26), 0.12)
    v = smin(v, os_(x, y, z, 0, 0.6, 6.25, 0, 0.68, 6.05, 0.05, 0.08), 0.05)
    if v < d:
        d, m = v, PEAU
    o = oeuf(x, y, z, 0.18, 0.54, 6.22, 0.11, 0.07, 0.05)
    if o < d + 0.01:
        m = NOIR
    n = min(max(oeuf(x, y, z, 0, 0, 6.35, 0.62, 0.58, 0.5), 6.35 - z), boite(x, y, z, 0.5, -0.05, 5.85, 0.17, 0.32, 0.6, 0.1))
    n = min(n, boite(x, y, z, 0.4, 0.38, 5.2, 0.17, 0.12, 0.42, 0.05)) + 0.012 * math.cos(z * 34)
    if n < d:
        d, m = n, NEMES
    b = cone(x, y, z, 0, 0.5, 5.05, 5.7, 0.15, 0.1)
    if b < d:
        d, m = b, BARBE
    r = min(cone(x, y, z, 0, 0, 6.7, 7.35, 0.5, 0.64), boite(x, y, z, 0, -0.5, 7.5, 0.22, 0.1, 0.5, 0.05))
    if r < d:
        d, m = r, ROUGE
    w = smin(oeuf(x, y, z, 0, 0, 7.3, 0.46, 0.46, 0.85), oeuf(x, y, z, 0, 0, 8.12, 0.16, 0.16, 0.2), 0.15)
    if w < d:
        d, m = w, BLANC
    return d, m


@njit(**F)
def pilier(x, y, z, etat):
    """etat : 0/1 comme ailleurs ; +10 : la statue regarde vers +x, sinon vers -x (on n'en voit que l'épaule)."""
    vers = etat >= 10
    e = etat % 10
    d, m = boite(x, y, z, 0, 0, PILIER / 2, 0.98, 0.98, PILIER / 2, 0.02), MUR
    u, v = (-y, x - 0.98) if vers else (y, -x - 0.98)
    if e == 0:
        g = boite(u, v, z, 0, 0.5, 4.2, 1.15, 0.75, 4.25, 0.12)
        return min(d, g) + 0.10 * bruit(x * 1.7, y * 1.7, z * 1.7) - 0.05, PIERRE
    a, am = roi_osiris(u, v, z)
    if a < d:
        d, m = a, am
    return d, m


@njit(**F)
def dieu_assis(x, y, z, qui):
    """0 Ptah, 1 Amon, 2 le roi, 3 Rê-Horakhty ; 1,75 m assis, tourné vers +y."""
    x = abs(x)
    d, m = boite(x, y, z, 0, 0.32, 0.27, 0.38, 0.4, 0.27, 0.02), TRONE
    c = min(os_(x, y, z, 0.15, 0.3, 0.62, 0.15, 0.78, 0.6, 0.13, 0.12), os_(x, y, z, 0.15, 0.8, 0.58, 0.15, 0.8, 0.12, 0.12, 0.09))
    c = min(c, boite(x, y, z, 0.15, 0.92, 0.06, 0.09, 0.2, 0.06, 0.03))
    c = smin(c, oeuf(x, y, z, 0, 0.18, 0.98, 0.25, 0.18, 0.34), 0.08)
    c = min(c, os_(x, y, z, 0.31, 0.2, 1.15, 0.3, 0.3, 0.72, 0.085, 0.07))
    c = min(c, os_(x, y, z, 0.3, 0.3, 0.72, 0.17, 0.66, 0.74, 0.07, 0.06))
    t = oeuf(x, y, z, 0, 0.26, 1.45, 0.125, 0.15, 0.17)
    mt, mc = PEAU, PEAU
    if qui == 0:
        mc = BLANC
    if qui == 3:
        t = min(t, os_(x, y, z, 0, 0.38, 1.46, 0, 0.5, 1.4, 0.06, 0.02))
        mt = PLUME
    if c < d:
        d, m = c, (PAGNE if (z < 0.76 and y < 0.86 and z > 0.35 and qui != 0) else mc)
    if t < d:
        d, m = t, mt
    if qui == 0:
        k, km = max(oeuf(x, y, z, 0, 0.22, 1.5, 0.145, 0.16, 0.18), 1.5 - z), BLEU
    elif qui == 1:
        k, km = min(cone(x, y, z, 0, 0.22, 1.55, 1.68, 0.15, 0.17), boite(x, y, z, 0.075, 0.2, 1.98, 0.07, 0.035, 0.32, 0.03)), OR
    elif qui == 2:
        k, km = min(oeuf(x, y, z, 0, 0.17, 1.62, 0.19, 0.2, 0.2), boite(x, y, z, 0.16, 0.2, 1.3, 0.05, 0.08, 0.17, 0.03)), BLEU
    else:
        k, km = max(math.sqrt(x * x + (z - 1.82) ** 2) - 0.21, abs(y - 0.24) - 0.05), ROUGE
        w = min(oeuf(x, y, z, 0, 0.18, 1.48, 0.17, 0.15, 0.18), boite(x, y, z, 0.15, 0.24, 1.24, 0.06, 0.1, 0.2, 0.03))
        if w < k:
            k, km = w, BLEU
    if k < d:
        d, m = k, km
    if qui != 3:
        b = os_(x, y, z, 0, 0.42, 1.3, 0, 0.43, 1.12, 0.035, 0.03)
        if b < d:
            d, m = b, BARBE
    return d, m


@njit(**F)
def sanctuaire(x, y, z, etat):
    """Quatre statues taillées dans la paroi du fond, assises sur la même banquette ; 5 m de large. En entrant : Ptah à l'extrême gauche."""
    d, m = boite(x, y, z, 0, 0.55, 0.2, 2.45, 0.62, 0.2, 0.02), SOCLES
    b = boite(x, y, z, 0, 0.0, 1.2, 2.45, 0.1, 1.2, 0.02)
    if b < d:
        d, m = b, MUR
    if etat == 0:
        g = boite(x, y, z, 0, 0.45, 1.05, 2.35, 0.5, 1.05, 0.1) + 0.12 * bruit(x * 2, y * 2, z * 2) - 0.05
        return min(d, g), PIERRE
    i = min(3, max(0, int(math.floor((x + 2.3) / 1.15))))
    a, am = dieu_assis(x + 1.725 - i * 1.15, y - 0.02, z - 0.4, i)
    if a < d:
        d, m = a, am
    return d * 0.95, m


@njit(**F)
def barque(x, y, z, etat):
    """Barque sacrée sur son traîneau, 3,4 m, proue vers +x (etat 0) ou vers -y (etat 1)."""
    if etat == 1:
        x, y = -y, x
    v = abs(y)
    d, m = min(boite(x, v, z, 0, 0.36, 0.1, 1.35, 0.07, 0.09, 0.03), boite(x, v, z, 0, 0, 0.24, 1.0, 0.42, 0.05, 0.02)), PORTE_BOIS
    c = z - (0.45 + 0.36 * (abs(x) / 1.6) ** 3)
    q = max(abs(c) - 0.15, max(v - 0.34 * max(0.05, 1 - (x / 1.75) ** 4), abs(x) - 1.62)) * 0.75
    if q < d:
        d, m = q, OR
    for s in (-1.0, 1.0):
        e = min(os_(x, v, z, 1.52 * s, 0, 0.75, 1.62 * s, 0, 1.22, 0.07, 0.06), oeuf(x, v, z, 1.7 * s, 0, 1.3, 0.19, 0.09, 0.1))
        e = min(e, max(math.sqrt((x - 1.62 * s) ** 2 + (z - 1.52) ** 2) - 0.12, v - 0.03))
        g = os_(x, v, z, 1.45 * s, 0.09, 0.95, 1.55 * s, 0.09, 1.0, 0.07, 0.09)
        if e < d:
            d, m = e, OR
        if g < d:
            d, m = g, BLEU
    k = boite(x, v, z, -0.05, 0, 0.98, 0.52, 0.27, 0.42, 0.02)
    if k < d:
        d, m = k, (BLANC if abs(math.sin(x * 5.2)) > 0.3 else ROUGE)
    k = boite(x, v, z, -0.05, 0, 1.45, 0.62, 0.34, 0.07, 0.04)
    if k < d:
        d, m = k, OR
    return d * 0.9, m


PORTE_BOIS = SOCLES
