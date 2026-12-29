"""Rend les images de Karnak dans game/assets/karnak : python3 outils/karnak/generer.py [essai] [noms...]

La couleur dans RVB et, pour les colonnes, l'altitude dans la transparence (0 = rien, sinon 1 + 6 par mètre), comme pour Abou Simbel et le Sphinx, dont ce script
reprend le lancer de rayons (outils/abou_simbel/rendu.py). Les dessins viennent de decor.py, les volumes de formes.py. Il faut numpy, numba, scipy
et Pillow. « essai » : des images plus petites dans /tmp/ka.
"""
import json
import math
import os
import sys
import numpy as np
from numba import njit
from PIL import Image
from scipy.ndimage import gaussian_filter

ICI = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [ICI]
import formes as V
import decor as D
sys.path.insert(1, os.path.join(ICI, "..", "abou_simbel"))
import rendu as R

SORTIE = os.path.join(ICI, "..", "..", "game", "assets", "karnak")
H = R.H
GRES = [H('dcb988'), H('ecd2a3'), H('cfa777'), H('f0dcb2')]
LUM = R.L.astype(np.float32)
plan = {}
ESSAI = False


def cadre(b):
    c = [R.ecran(x, y, z) for x in b[:2] for y in b[2:4] for z in (0, b[4])]
    return min(p[0] for p in c), min(p[1] for p in c), max(p[0] for p in c), max(p[1] for p in c)


def lire(planche, u, v):
    """Valeur d'une planche (h, l[, 3]) aux coordonnées u (0 à 1, en boucle) et v (0 en bas, 1 en haut)."""
    h, l = planche.shape[:2]
    j = np.clip(((1 - v) * h).astype(int), 0, h - 1)
    i = np.mod((u * l).astype(int), l)
    return planche[j, i]


def relief(masque, creux, force=1.0, ombre=1.0):
    """Ombrage d'un bas-relief éclairé d'en haut à gauche : clair d'un côté du contour, sombre de l'autre ; inversé dans le creux."""
    doux = gaussian_filter(masque, 1.0 * ombre)
    dy, dx = np.gradient(doux)
    pente = (dx * -.7 + dy * -.9) * (-1 if creux else 1)   # la lumière vient d'en haut à gauche ; y descend
    e = np.clip(-pente * 3.2, -1, 1) * force
    bord = np.clip(np.hypot(dx, dy) * 3, 0, 1) * force
    fond = (gaussian_filter(masque, 5 * ombre) - masque) if creux else 0 * masque
    return np.clip(1 + .34 * e - .16 * bord - .05 * np.clip(fond, 0, 1), .45, 1.35)


def pierre(x, y, z, lits=1.6):
    a = R.nappe(x, y, z, .05, .05, lits) * .6 + R.nappe(x, y, z, .16, .16, lits * 2.6) * .4
    t = np.clip((a - .28) / .44, 0, .999) * 3
    k = t.astype(int)
    pal = np.stack(GRES)
    c = pal[k] * (1 - (t - k))[..., None] + pal[k + 1] * (t - k)[..., None]
    return c * (.9 + .1 * R.nappe(x, y, z, .5, .5, .5) + .08 * R.nappe(x, y, z, 3.1, 3.1, 3.1))[..., None]


def eclaire(c, g, pas, trait=True, reflet=.5):
    m = g[..., 0].astype(int) - 1
    x, y, z, n = g[..., 1], g[..., 2], g[..., 3], g[..., 4:7]
    di = np.clip(n @ LUM, 0, 1) * g[..., 7]
    di = .6 * di + .4 * (R.lisse(.06, .16, di) * .45 + R.lisse(.42, .56, di) * .35 + R.lisse(.78, .9, di) * .2)
    ciel = .5 + .5 * n[..., 2]
    creux = 1 - .6 * np.clip(g[..., 8], 0, 1) ** .8
    lum = di[..., None] * np.array([1.0, .95, .85]) * .82 + (ciel * creux)[..., None] * np.array([.50, .47, .52]) + creux[..., None] * np.array([.30, .24, .20])
    # Le sol clair renvoie le jour vers les faces à l'ombre.
    lum = lum + (np.clip(n[..., 0], 0, 1) * creux)[..., None] * np.array([.40, .33, .26]) * reflet
    c = c * lum
    return np.clip(R.contours(c, m, x, y, z, n, m >= 0, pas) if trait else c, 0, 1)


def reduit(c, vu, z, fin, doux=False):
    h, w = vu.shape[0] // fin, vu.shape[1] // fin
    v = vu[:h * fin, :w * fin].reshape(h, fin, w, fin).astype(np.float32)
    q = np.maximum(v.sum((1, 3)), 1e-6)
    c = (c[:h * fin, :w * fin].reshape(h, fin, w, fin, 3) * v[..., None]).sum((1, 3)) / q[..., None]
    z = (z[:h * fin, :w * fin].reshape(h, fin, w, fin) * v).sum((1, 3)) / q
    return c, v.mean((1, 3)) if doux else v.mean((1, 3)) >= .5, z


def ecrit(nom, c, vu, z, x0, y0, pas):
    """Coupe les marges et note la place de l'image : coin haut gauche en pixels du monde, taille, échelle."""
    js, is_ = np.where((vu > .1).any(1))[0], np.where((vu > .1).any(0))[0]
    a, b, d, e = js[0], js[-1] + 1, is_[0], is_[-1] + 1
    # Une image « douce » garde ses bords lissés et une transparence ordinaire ; les colonnes portent leur altitude.
    alpha = np.where(vu, np.clip(1 + z * 6, 1, 254), 0) if vu.dtype == bool else vu * 255
    # La couleur déborde un peu sous le vide : sinon le lissage des bords mord sur du noir.
    plein = c * vu[..., None]
    fl = gaussian_filter(plein, (1.2, 1.2, 0)) / np.maximum(gaussian_filter(vu.astype(np.float32), 1.2), 1e-3)[..., None]
    c = np.where(vu[..., None] > .5, c, fl)
    im = np.dstack([np.clip(c, 0, 1) * 255, alpha]).round().astype(np.uint8)[a:b, d:e]
    plan[nom] = [round(float(x0 + d * pas), 2), round(float(y0 + a * pas), 2), int(e - d), int(b - a), pas]
    dossier = "/tmp/ka" if ESSAI else SORTIE
    os.makedirs(dossier, exist_ok=True)
    Image.fromarray(im, "RGBA").save(os.path.join(dossier, nom + ".webp"), quality=90, method=4, exact=True, alpha_quality=100)
    print(nom, im.shape, flush=True)


# ------------------------------------------------------------------ colonnes

@njit(fastmath=True)
def _colonnes(x, y, z, e):
    return V.colonne(x, y, z, e >= 2, e % 2 == 1)


TRACE_COL = R.fabrique(_colonnes)


def colonnes():
    pas = 2.0 if ESSAI else 1.0
    fin = 2
    for grande in [g for g, n in ((False, "petites"), (True, "grandes")) if n in CHOIX]:
        haut, rayon = (21, 2.8) if grande else (15, 1.95)
        b = np.array([-rayon, rayon, -rayon, rayon, haut + .1])
        x0, y0, x1, y1 = cadre(b)
        w, h = int((x1 - x0) / pas) * fin, int((y1 - y0) / pas) * fin
        nom = "grande" if grande else "petite"
        g = TRACE_COL(x0, y0, w, h, pas / fin, (2 if grande else 0) + 1, b, -.02)
        c = pierre(g[..., 1], g[..., 2], g[..., 3])
        coups = np.sin((g[..., 1] - g[..., 2]) * 9 + g[..., 3] * 13) > .6
        c = np.where((coups & (g[..., 0] > 0))[..., None], c * .93, c)
        c = eclaire(c, g, pas / fin)
        ecrit(f"{nom}_brute", *reduit(c, g[..., 0] > 0, g[..., 3], fin), x0, y0, pas)
        g = TRACE_COL(x0, y0, w, h, pas / fin, 2 if grande else 0, b, -.02)
        m, z, vu = g[..., 0].astype(int) - 1, g[..., 3], g[..., 0] > 0
        tour = np.arctan2(g[..., 2], g[..., 1]) / (2 * math.pi) + .5
        sommet = 19.6 if grande else 14.0
        for sorte in (("leve", "creux", "cartouches") if not grande else ("leve",)):
            pl, mk = DECORS[(grande, sorte)]
            ombre = relief(mk, sorte != "leve")
            fut = ((m == V.FUT) | (m == V.BASE)) & (z < sommet - .02)
            # Le tour part de l'arrière : la scène principale fait face au spectateur.
            u = tour * -1 + .63
            o = np.where(fut, lire(ombre, u, z / sommet), 1.0)
            frais = pierre(g[..., 1], g[..., 2], z) * .35 + H('ecd4a6') * .65
            # Abaque : cartouches sur ses faces
            ab = (m == V.ABAQUE) & (g[..., 6] < .5)
            q = np.where(np.abs(g[..., 4]) > .7, g[..., 2], g[..., 1])
            ep = 1.4 if grande else 1.0
            ab_c, ab_m = ABAQUES[(grande, sorte)]
            cote = 1.28 if grande else .98
            ua, va = np.clip((q + cote) / (2 * cote), 0, .999), np.clip((z - sommet) / ep, 0, .999)
            o = np.where(ab, lire(relief(ab_m, sorte != "leve"), ua, va), o)
            taille = eclaire(frais * o[..., None], g, pas / fin)
            coul = lire(pl, u, np.clip(z / sommet, 0, .999))
            coul = np.where(ab[..., None], lire(ab_c, ua, va), coul)
            peint = np.where((fut | ab)[..., None], coul * .84 + frais * .16, frais)
            grain = .93 + .1 * R.nappe(g[..., 1], g[..., 2], z, 1.7, 1.7, 1.7)
            peint = eclaire(peint * (grain * (.35 + .65 * o))[..., None], g, pas / fin)
            for etat, im in (("taillee", taille), ("peinte", peint)):
                ecrit(f"{nom}_{etat}_{sorte}", *reduit(im, vu, z, fin), x0, y0, pas)


def abaque(grande):
    pl = D.Planche(2.56 if grande else 1.96, 1.4 if grande else 1.0, 80)
    l, h = pl.large, pl.haut
    for k in range(3):
        D.cartouche(pl, (k + .5) * l / 3, h * .12, l * .22, h * .76, k, sable=False)
    pl.rect(0, 0, l, h * .06, D.BLEU); pl.rect(0, h * .94, l, h, D.ROUGE)
    return pl.rend()


# ------------------------------------------------------------------ pylône, obélisque, bélier

@njit(fastmath=True)
def _pylone(x, y, z, e):
    return V.pylone(x, y, z, e)


@njit(fastmath=True)
def _obelisque(x, y, z, e):
    return V.obelisque(x, y, z, e)


@njit(fastmath=True)
def _belier(x, y, z, e):
    # e : 0 tourné vers +x, 1 vers -x
    return V.belier(x, y, z, 0) if e == 0 else V.belier(-x, y, z, 0)


def pylone():
    pas = 6.0 if ESSAI else 2.5
    b = np.array([-51.5, 51.5, -15.5, 1.5, 30.8])
    x0, y0, x1, y1 = cadre(b)
    w, h = int((x1 - x0) / pas), int((y1 - y0) / pas)
    fin = 2
    g = R.fabrique(_pylone)(x0, y0, w * fin, h * fin, pas / fin, 0, b, -.02)
    m, x, y, z, n = g[..., 0].astype(int) - 1, g[..., 1], g[..., 2], g[..., 3], g[..., 4:7]
    c = pierre(x, y, z, .9) * .4 + H('ecd6aa') * .6
    # Assises : joints très légers
    c = np.where(((np.mod(z, 1.05) < .06) & (m == V.MUR))[..., None], c * .93, c)
    pl, mk = D.pylone(26)
    o = relief(mk, True, 1.1)
    face = (m == V.MUR) & (n[..., 1] > .7) & (np.abs(x) > 5.5)
    ax = np.abs(x)
    u, v = np.clip((np.where(x < 0, ax, ax) - 4.6) / 46, 0, .999), np.clip(z / 30, 0, .999)
    dessin, om = lire(pl, u, v), lire(o, u, v)
    vide = np.abs(dessin - np.array(D.rvb(D.FOND)) / 255).sum(-1) < .04
    c = np.where((face & ~vide)[..., None], dessin * .72 + c * .28, c)
    c = np.where(face[..., None], c * om[..., None], c)
    cote = (m == V.MUR) & (np.abs(n[..., 0]) > .7)       # petit côté : trois registres de cartouches
    c = np.where((cote & (np.abs(np.mod(z, 6.5) - .2) < .08))[..., None], H('b5381f') * .7 + c * .3, c)
    co = m == V.CORNICHE
    long = np.where(np.abs(n[..., 1]) > np.abs(n[..., 0]), x, y)
    raie = np.stack([H(D.TURQUOISE), H('efe0bb'), H(D.ROUGE), H('efe0bb')])[np.floor(long / .62).astype(int) % 4]
    c = np.where((co & (n[..., 2] < .8))[..., None], raie * .75 + c * .25, c)
    c = np.where((m == V.TORE)[..., None], np.where((np.mod(z * 1.0 + long * .8, 1.2) < .6)[..., None], H('d9b377'), H('b5613a')), c)
    po = (m == V.PORTE) & (n[..., 1] > .7)
    s = po & (np.abs(x) > 3.3) & (np.abs(x) < 5.9) & (z < 15.4) & R.signes((np.abs(x) - 3.3) / .87, z / .87, 0, 'horemheb', 15.4 / .87)
    c = np.where(s[..., None], H('2f6f95') * .8 + c * .2, c)
    s = po & (z > 16) & (z < 18.7) & (np.abs(x) < 5.8)
    c = np.where(s[..., None], np.where((np.hypot(x / 1.0, (z - 17.3) / 1.0) < .85)[..., None], H('b5381f'), np.where((np.abs(z - 17.3 - .1 * np.abs(x)) < .55)[..., None], H('3aa39a'), c)), c)
    c = eclaire(c, g, pas / fin, reflet=.75)
    ecrit("pylone", *reduit(c, m >= 0, z, fin, True), x0, y0, pas)


def obelisque():
    pas = 4.0 if ESSAI else 2.0
    b = np.array([-2.1, 2.1, -2.1, 2.1, 30.4])
    x0, y0, x1, y1 = cadre(b)
    w, h, fin = int((x1 - x0) / pas), int((y1 - y0) / pas), 3
    g = R.fabrique(_obelisque)(x0, y0, w * fin, h * fin, pas / fin, 0, b, -.02)
    m, x, y, z, n = g[..., 0].astype(int) - 1, g[..., 1], g[..., 2], g[..., 3], g[..., 4:7]
    c = H('c98268') * (.86 + .22 * R.nappe(x, y, z, 5, 5, 5))[..., None]
    c = np.where((m == V.OR)[..., None], H('f2c14a'), np.where((m == V.SOCLE)[..., None], H('d9a07e'), c))
    q = np.where(np.abs(n[..., 0]) > .7, y, x)
    s = (m == V.MUR) & (np.abs(q) < .42) & (z > 2.4) & (z < 27) & R.signes((q + .42) / .84, z / .84, 0, 'hatchepsout', 27 / .84)
    c = np.where((s | (m == V.MUR) & (np.abs(np.abs(q) - .5) < .04))[..., None], H('f0c869') * .75 + c * .25, c)
    c = eclaire(c, g, pas / fin, reflet=.75)
    ecrit("obelisque", *reduit(c, m >= 0, z, fin, True), x0, y0, pas)


def beliers():
    pas = 2.0 if ESSAI else 1.0
    b = np.array([-2.4, 2.4, -.9, .9, 3.4])
    x0, y0, x1, y1 = cadre(b)
    w, h, fin = int((x1 - x0) / pas), int((y1 - y0) / pas), 2
    trace = R.fabrique(_belier)
    for e, nom in enumerate(("belier_sud", "belier_nord")):
        g = trace(x0, y0, w * fin, h * fin, pas / fin, e, b, -.02)
        m, x, y, z = g[..., 0].astype(int) - 1, g[..., 1], g[..., 2], g[..., 3]
        c = pierre(x, y, z) * .5 + H('ead0a0') * .5
        c = np.where((m == V.OR)[..., None], H('dcaa5a'), c)
        c = np.where(((m == V.SOCLE) & (g[..., 6] < .5) & (np.abs(z - .55) < .28) & R.signes((x + y) / .56, (z - .27) / .56, 3, rang=True))[..., None], H('8a5a3a'), c)
        c = eclaire(c, g, pas / fin, reflet=.8)
        ecrit(nom, *reduit(c, m >= 0, z, fin, True), x0, y0, pas)


# ------------------------------------------------------------------ surfaces planes, pour les murs dessinés par le jeu

def plats():
    dossier = "/tmp/ka" if ESSAI else SORTIE
    os.makedirs(dossier, exist_ok=True)

    def sauve(nom, c, alpha=None):
        a = (np.clip(c, 0, 1) * 255).round().astype(np.uint8)
        if alpha is not None:
            a = np.dstack([a, alpha.astype(np.uint8)])
        Image.fromarray(a).save(os.path.join(dossier, nom + ".webp"), quality=88, method=4)
        print(nom, a.shape, flush=True)

    def fond(h, l, ppm):
        v, u = np.mgrid[0:h, 0:l].astype(np.float32) / ppm
        c = pierre(u, u * 0, v, 1.1)
        assise = np.mod(v, 1.04)
        joint = (assise < .05) | (np.mod(u + np.floor(v / 1.04) * .9, 2.3) < .05)
        return c, joint, (u, v)

    for nom, f, creux in (("mur_nord", D.mur_nord, False), ("mur_sud", D.mur_sud, True)):
        ppm = 20 if ESSAI else 40
        c, mk = f(ppm)
        p, joint, (u, v) = fond(*mk.shape, ppm)
        brut = p * (.84 + .24 * R.nappe(u, u * 0, v, 2.1, 1, 2.1))[..., None]
        brut = np.where(joint[..., None], brut * .74, brut)
        o = relief(mk, creux, 1.1, .8)
        lisse = p * .35 + H('ecd4a6') * .65
        sauve(nom + "_brut", brut)
        sauve(nom + "_taille", lisse * np.where(joint, .95, 1)[..., None] * o[..., None])
        sauve(nom + "_peint", (c * .84 + lisse * .16) * (.35 + .65 * o)[..., None] * (.95 + .08 * R.nappe(u, u * 0, v, 1.7, 1, 1.7))[..., None])
    c, mk = D.architrave(64)
    p, joint, _ = fond(*mk.shape, 64)
    o = relief(mk, True)
    lisse = p * .35 + H('ecd4a6') * .65
    sauve("architrave", np.vstack([p, lisse * o[..., None], (c * .84 + lisse * .16) * (.4 + .6 * o)[..., None]]))
    c, mk, vide = D.claustra(64)
    p, joint, _ = fond(*mk.shape, 64)
    lisse = p * .35 + H('ecd4a6') * .65
    o = relief(np.where(vide, 0, .8) + mk * .2, False)
    nuit = H('5b4632')
    a = np.where(vide[..., None], nuit, p * .95)
    b = np.where(vide[..., None], nuit, (c * .84 + lisse * .16) * o[..., None])
    sauve("claustra", np.hstack([a, b]))


if __name__ == "__main__":
    ESSAI = "essai" in sys.argv
    CHOIX = [n for n in sys.argv[1:] if n != "essai"] or ["petites", "grandes", "pylone", "obelisque", "beliers", "plats"]
    if "petites" in CHOIX or "grandes" in CHOIX:
        # Le relief levé est de Séthi Ier ; le relief en creux et les grands cartouches sont de Ramsès II.
        DECORS, ABAQUES = {}, {}
        for g, s in ((True, "leve"), (False, "leve"), (False, "creux"), (False, "cartouches")):
            D.pour("sethi_ier" if s == "leve" else "ramses_ii")
            DECORS[(g, s)], ABAQUES[(g, s)] = D.colonne(g, "cartouches" if s == "cartouches" else "scenes"), abaque(g)
        colonnes()
    for n, f in (("pylone", pylone), ("obelisque", obelisque), ("beliers", beliers), ("plats", plats)):
        if n in CHOIX:
            f()
    # Plusieurs générations peuvent tourner ensemble : on relit le plan juste avant de l'écrire.
    chemin = os.path.join("/tmp/ka" if ESSAI else SORTIE, "plan.json")
    if os.path.exists(chemin):
        plan = {**json.load(open(chemin)), **plan}
    json.dump(plan, open(chemin, "w"), indent=1)
