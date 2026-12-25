"""Lancer de rayons dans la projection du jeu : case de 1 m = 128 x 64 px, un mètre de haut = 78,4 px, vue sous 30 degrés."""
import math
import numpy as np
from numba import njit, prange
import volumes as V

PX = 78.4
VX, VY, VZ = 0.6125, 0.6125, 0.5            # vers le spectateur
L = np.array([-0.56, 0.50, 0.66]); L /= np.linalg.norm(L)      # soleil au nord-ouest de l'image, comme partout dans le jeu


def ecran(x, y, z):
    return (x - y) * 64.0, (x + y) * 32.0 - z * PX


def fabrique(scene, ombre=None):
    """scene(x, y, z, etat) -> (distance, matière). Rend une fonction qui calcule matière, position, normale, lumière, ombre et creux.
    ombre : une autre scène pour les seules ombres portées, quand un volume est ajouté ensuite en image."""
    ombre = ombre or scene
    @njit(parallel=True, fastmath=True)
    def trace(x0, y0, w, h, pas, etat, boite, bas):
        # boite : xmin, xmax, ymin, ymax, zmax ; bas : altitude du sol
        out = np.zeros((h, w, 9), np.float32)
        lx, ly, lz = L[0], L[1], L[2]
        for j in prange(h):
            for i in range(w):
                sx, sy = x0 + (i + 0.5) * pas, y0 + (j + 0.5) * pas
                # Point du rayon à l'altitude z : x - y = a, x + y = b + 2,45 z
                a, b = sx / 64.0, sy / 32.0
                z = boite[4]
                px, py = (a + b + z * PX / 32.0) / 2, (b + z * PX / 32.0 - a) / 2
                t, touche, m = 0.0, False, 0
                fin = (z - bas) / VZ
                # Entrée dans la boîte
                for lo, hi, p, v in ((boite[0], boite[1], px, VX), (boite[2], boite[3], py, VY)):
                    if p > hi:
                        t = max(t, (p - hi) / v)
                    fin = min(fin, (p - lo) / v)
                x = y = 0.0
                for _ in range(420):
                    if t > fin:
                        break
                    x, y, z = px - VX * t, py - VY * t, boite[4] - VZ * t
                    d, m = scene(x, y, z, etat)
                    if d < 0.0015:
                        touche = True
                        break
                    t += max(d, 0.004)
                if not touche:
                    continue
                rude = m == V.ROCHE or m == V.SABLE     # relief naturel : normale et ombre plus douces, sinon les lits se zèbrent
                e = 0.14 if rude else 0.03
                nx = scene(x + e, y, z, etat)[0] - scene(x - e, y, z, etat)[0]
                ny = scene(x, y + e, z, etat)[0] - scene(x, y - e, z, etat)[0]
                nz = scene(x, y, z + e, etat)[0] - scene(x, y, z - e, etat)[0]
                n = math.sqrt(nx * nx + ny * ny + nz * nz) + 1e-9
                nx, ny, nz = nx / n, ny / n, nz / n
                # Ombre portée
                o, s = 1.0, 0.5 if rude else 0.12
                dur, ecart = (3.5, 0.16) if rude else (9.0, 0.04)
                if nx * lx + ny * ly + nz * lz > 0:
                    for _ in range(48):
                        qx, qy, qz = x + nx * ecart + lx * s, y + ny * ecart + ly * s, z + nz * ecart + lz * s
                        d = ombre(qx, qy, qz, etat)[0]
                        o = min(o, dur * d / s)
                        if o < 0.02 or s > 26:
                            break
                        s += min(1.6, max(0.05, d))
                else:
                    o = 0.0
                # Creux
                c = 0.0
                for k, r in enumerate((0.12, 0.35, 0.9, 2.0)):
                    d = scene(x + nx * r, y + ny * r, z + nz * r, etat)[0]
                    c += max(0.0, r - d) / r * (0.3, 0.3, 0.25, 0.15)[k]
                out[j, i, 0] = m + 1
                out[j, i, 1], out[j, i, 2], out[j, i, 3] = x, y, z
                out[j, i, 4], out[j, i, 5], out[j, i, 6] = nx, ny, nz
                out[j, i, 7], out[j, i, 8] = min(1.0, max(0.0, o)), min(1.0, c)
        return out
    return trace


def lisse(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


@njit(parallel=True, fastmath=True)
def nappe(x, y, z, fx, fy, fz):
    r = np.zeros(x.shape, np.float32)
    for j in prange(x.shape[0]):
        for i in range(x.shape[1]):
            r[j, i] = V.bruit(x[j, i] * fx + 50, y[j, i] * fy + 50, z[j, i] * fz + 50)
    return r


def signes(u, v, graine=0):
    """Hiéroglyphes en creux : une grille de petits signes, chacun tiré au sort. u, v en signes ; rend 1 dans le trait."""
    iu, iv = np.floor(u).astype(np.int64), np.floor(v).astype(np.int64)
    fu, fv = u - iu, v - iv
    k = ((iu * 7919 + iv * 104729 + graine * 31) * 2654435761 >> 7) % 9
    r = np.hypot(fu - .5, fv - .5)
    b = lambda x0, x1, y0, y1: (fu > x0) & (fu < x1) & (fv > y0) & (fv < y1)
    formes = [
        (r < .34) & (r > .2) | (r < .08), b(.12, .88, .2, .32) | b(.12, .88, .45, .57) | b(.12, .88, .7, .82),
        b(.44, .58, .1, .6) | b(.22, .8, .4, .52) | (np.hypot(fu - .5, fv - .75) < .2) & (np.hypot(fu - .5, fv - .75) > .09),
        b(.25, .4, .1, .9) | b(.4, .75, .6, .9), b(.15, .85, .1, .24) | b(.3, .7, .24, .7) | b(.55, .85, .6, .85),
        b(.2, .8, .15, .8) & ~b(.33, .67, .15, .66), (np.abs(fv - .45 - .14 * np.sin(fu * 19)) < .08), b(.6, .72, .1, .9) | b(.3, .6, .35, .5) | b(.2, .34, .35, .75),
        (np.hypot(fu - .4, fv - .5) < .24) | b(.55, .9, .55, .68) | b(.35, .5, .08, .35)]
    s = np.zeros(u.shape, bool)
    for n, f in enumerate(formes):
        s |= (k == n) & f
    return s


H = lambda h: np.array([int(h[i:i + 2], 16) for i in (0, 2, 4)], np.float32) / 255

GRES = [H('cb9c69'), H('dbb27e'), H('bf8b5c'), H('e3c08e')]


def couleur(g, etat, peint=False, centres=V.COLOSSES, pas=2.0, trait=True):
    """Habille les volumes : grès en lits, hachures de taille, signes gravés, peinture ; puis lumière, ombres et contours."""
    m = g[..., 0].astype(int) - 1
    x, y, z = g[..., 1], g[..., 2], g[..., 3]
    n = g[..., 4:7]
    vu = m >= 0
    objet = centres is None                # pilier, statue ou barque : ni corniche ni socles de la façade
    centres = V.COLOSSES if objet else centres
    lit = nappe(x, y, z, .04, .04, 1.25) * .6 + nappe(x, y, z, .12, .12, 3.1) * .4
    grain = nappe(x, y, z, 2.3, 2.3, 2.3)
    large = nappe(x, y, z, .09, .09, .09)
    t = np.clip((lit - .3) / .4, 0, .999) * 3
    k = t.astype(int)
    pal = np.stack(GRES)
    c = pal[k] * (1 - (t - k))[..., None] + pal[k + 1] * (t - k)[..., None]
    c = c * (.9 + .16 * large + .08 * grain)[..., None]
    sable = m == V.SABLE
    rides = .5 + .5 * np.sin((x * .8 + y * 1.6 + 3 * large) * 5)
    c = np.where(sable[..., None], H('e6c48e') * (.93 + .07 * large + .03 * rides)[..., None], c)
    taille = etat >= 1
    if taille:
        frais = H('dfb985') * (.94 + .06 * lit + .06 * grain)[..., None]
        c = np.where(((m != V.ROCHE) & ~sable)[..., None], c * .35 + frais * .65, c)
    grave = np.zeros(m.shape, bool)
    if etat == 1:   # coups de pic en biais
        h = np.sin((x + y) * 7 + z * 11 + 5 * large) > .55
        c = np.where((h & (m != V.ROCHE))[..., None], c * .88, c)
    if etat >= 2 and objet:                # une colonne de signes sur chaque face des piliers
        q = np.where(np.abs(n[..., 0]) > .7, y, x)
        grave |= (m == V.MUR) & (z > 1.2) & (z < 8.4) & (np.abs(n[..., 2]) < .5) & (np.abs(q) < .36) & signes((q + .36) / .36, z / .36, 9)
        grave |= (m == V.MUR) & (z > 1.0) & (z < 8.6) & (np.abs(n[..., 2]) < .5) & (np.abs(np.abs(q) - .46) < .03)
    if etat >= 2 and not objet:
        dx = np.min(np.abs(x[..., None] - np.array(centres)), -1)
        cote = np.abs(n[..., 0]) > .7
        # Inscription sous la corniche, flancs des trônes, socles, montants de la porte
        band = (m == V.MUR) & (np.abs(x) < 18) & (z > 25.4) & (z < 27.0)
        grave |= band & signes(x / .8, (z - 25.4) / .8)
        grave |= (m == V.MUR) & (np.abs(x) < 18) & ((np.abs(z - 25.3) < .05) | (np.abs(z - 27.1) < .05))
        tr = (m == V.TRONE) & cote & (z > 2.0) & (z < 6.3) & (y > .3) & (y < 4.7)
        grave |= tr & (signes(y / .62, z / .62, 3) | (np.abs(np.mod(y + .15, 1.24) - .62) > .585))
        so = (m == V.SOCLES) & (z > .3) & (z < 1.25) & (n[..., 2] < .5)
        grave |= so & signes(np.where(cote, y, x) / .48, z / .48, 5)
        po = (m == V.PORTE) & (np.abs(x) > 1.6) & (z < 7.8)
        grave |= po & signes(x / .4, z / .4, 7)
        # Cartouches aux épaules
        ca = (m == V.PEAU) & (dx > 2.7) & (z > 11) & (z < 13)
        ov = np.hypot((y - 2.0) / .38, (z - 12.0) / .72)
        grave |= ca & ((np.abs(ov - 1) < .13) | (ov < .8) & signes(y / .22, z / .3, 11))
        # Scènes très douces au bas du mur
        mu = (m == V.MUR) & (z > 17.6) & (z < 24.6) & (np.abs(x) < 4.4)
        grave |= mu & signes(x / .62, z / .62, 13)
    if peint:
        p = np.zeros(c.shape, np.float32); a = np.zeros(m.shape, np.float32)
        def met(ou, h, f):
            p[ou] = H(h) if isinstance(h, str) else h[ou]
            a[ou] = f
        met(m == V.PEAU, 'b4623a', .5)
        raies = np.sin(z * 12.5) > 0
        met((m == V.NEMES) & (raies if not objet else np.sin(z * 34) > 0), '2f6f95', .72); met((m == V.NEMES) & ~(raies if not objet else np.sin(z * 34) > 0), 'e6b23f', .72)
        met(m == V.ROUGE, 'b23a22', .72); met(m == V.BLANC, 'f6ecd6', .78); met(m == V.PAGNE, 'f3e6c8', .66)
        met(m == V.OR, 'e8b032', .8); met(m == V.BARBE, '2c3d55', .72); met(m == V.BLEU, '2f6f95', .7); met(m == V.PLUME, 'd9c08a', .5)
        met(m == V.NOIR, '20140f', .85)
        b = np.floor(np.mod(x / .5, 4)).astype(int)
        pal4 = np.stack([H('2f6f95'), H('ead9ae'), H('b23a22'), H('4e8a5a')])[b]
        if not objet: met((m == V.CORNICHE) & (z > 28.1), pal4, .62)
        if not objet: met((m == V.CORNICHE) & (z <= 28.1), 'c9703a', .4)
        met(m == V.BABOUIN, 'b98a4a', .3); met((m == V.TRONE), 'efdcb2', .3); met(m == V.SOCLES, 'e4c890', .3)
        if objet: met(m == V.MUR, 'efdcb2', .55); met((m == V.MUR) & (np.abs(q) < .36) & (np.abs(n[..., 2]) < .5), 'f6ead0', .5)
        met((m == V.MUR) & (np.abs(x) < 18) & (z > 25.3) & (z < 27.1), 'f1e0b6', .5)
        dxs = x - np.array(centres)[np.argmin(np.abs(x[..., None] - np.array(centres)), -1)]
        rc = np.hypot(dxs, (z - 13.6) * 1.05)      # large collier
        col = (m == V.PEAU) & (z > 10.6) & (z < 13.3) & (y > 1.2) & (rc < 2.7) & (rc > 1.0)
        met(col & ~objet & (np.mod(rc, .5) < .25), '2f6f95', .7); met(col & ~objet & (np.mod(rc, .5) >= .25), 'e6b23f', .7)
        met(grave, '7a3420', .75)
        c = c * (1 - a[..., None]) + p * a[..., None] * (.92 + .1 * grain)[..., None]
        grave &= False
    c = np.where(grave[..., None], c * .66, c)
    c = np.where((m == V.NOIR)[..., None] & (z < 7)[..., None] & (not objet), H('2a1a14'), c)
    # Lumière : trois valeurs franches adoucies, comme sur les planches
    di = np.clip(n @ L.astype(np.float32), 0, 1) * g[..., 7]
    di = .55 * di + .45 * (lisse(.06, .16, di) * .45 + lisse(.42, .56, di) * .35 + lisse(.78, .9, di) * .2)
    ciel = .5 + .5 * n[..., 2]
    creux = 1 - .72 * np.clip(g[..., 8], 0, 1) ** .8
    # La roche en place reste un fond : moins de contraste que les statues, et le plateau est semé de cailloux.
    roc = (m == V.ROCHE)[..., None]
    plat = ((m == V.ROCHE) & (n[..., 2] > .75))[..., None]
    c = np.where(plat, c * .55 + H('d9b98c') * .45 * (.86 + .22 * nappe(x, y, z, 1.1, 1.1, 1.1) + .14 * grain)[..., None], c)
    c = np.where(roc, c * .86 + c.mean(-1, keepdims=True) * np.array([1.06, .99, .88]) * .14, c)
    creux = np.where(roc[..., 0], .35 + .65 * creux, creux)
    di = np.where(roc[..., 0], di * .88, di)
    lum = (di[..., None] * np.array([1.0, .95, .85]) * .86 + (ciel * creux)[..., None] * np.array([.50, .47, .52]) + creux[..., None] * np.array([.27, .21, .17]))
    c = c * lum
    if trait:
        c = np.where(roc | (m == V.SABLE)[..., None], c * .6 + .4 * contours(c, m, x, y, z, n, vu, pas), contours(c, m, x, y, z, n, vu, pas))
    return np.clip(c, 0, 1), vu


def contours(c, m, x, y, z, n, vu, pas):
    """Trait brun là où le volume décroche ou tourne brusquement."""
    prof = (x + y) * .6125 + z * .5
    e = np.zeros(m.shape, np.float32)
    f = np.zeros(m.shape, np.float32)
    for dj, di in ((0, 1), (1, 0)):
        a = [slice(None, -1) if q else slice(None) for q in (dj, di)]; b = [slice(1, None) if q else slice(None) for q in (dj, di)]
        a, b = tuple(a), tuple(b)
        saut = prof[a] - prof[b]
        bord = vu[a] != vu[b]
        v = np.clip((np.abs(saut) - .32) / .5, 0, 1); v[bord] = 1
        # Le trait se pose du côté le plus proche du spectateur
        w = np.zeros_like(e); w[a] = np.where(saut > 0, v, 0); e = np.maximum(e, w)
        w = np.zeros_like(e); w[b] = np.where(saut <= 0, v, 0); e = np.maximum(e, w)
        pli = np.clip((.55 - np.sum(n[a] * n[b], -1)) / .7, 0, 1)
        w = np.zeros_like(f); w[a] = pli; f = np.maximum(f, w)
    s = np.maximum(e * .62, f * .3)[..., None]
    return c * (1 - s) + H('4a2414') * s
