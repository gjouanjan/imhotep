"""Rend les images du Sphinx dans game/assets/sphinx : python3 outils/sphinx/generer.py [essai] [noms...]

La couleur dans RVB, l'altitude dans la transparence (0 = rien, sinon 1 + 5 par mètre ; 6 pour « loin »), comme pour Abou Simbel, dont ce script reprend le
lancer de rayons (outils/abou_simbel/rendu.py). Dans « peint », la tête porte 128 de plus : le jeu sait ainsi laisser le corps nu.
Il faut numpy, numba, scipy, Pillow, et le dépôt privé imhotep-images à côté de celui-ci pour la tête (bible.py). « essai » : des images quatre fois plus petites dans /tmp/sx, pour juger des formes.
"""
import json
import os
import sys
import numpy as np
from PIL import Image
from scipy.ndimage import distance_transform_edt, gaussian_filter
import bible as B
import statue as S
import rendu as R

ICI = os.path.dirname(os.path.abspath(__file__))
SORTIE = os.path.join(ICI, "..", "..", "game", "assets", "sphinx")
#            xmin   xmax   ymin   ymax  zmax
LOIN = np.array([-150.0, 130.0, -140.0, 60.0, 26.0])
FOSSE = np.array([-50.0, 52.0, -27.0, 19.5, 26.0])
STATUE = np.array([-37.0, 37.5, -11.5, 11.8, 25.0])
TETE = np.array([4.0, 23.0, -7.2, 7.2, 25.0])
HANCHE = np.array([-27.0, -6.0, 3.0, 23.0, 13.5])
H = R.H
LITS = [H('c9a877'), H('dcc091'), H('bd9763'), H('e4cc9f')]
plan = {}


def cadre(b):
    c = [R.ecran(x, y, z) for x in b[:2] for y in b[2:4] for z in (0, b[4])]
    return min(p[0] for p in c), min(p[1] for p in c), max(p[0] for p in c), max(p[1] for p in c)


def couleur(g, etat, peint, pas, habille=False):
    m = g[..., 0].astype(int) - 1
    x, y, z = g[..., 1], g[..., 2], g[..., 3]
    n = g[..., 4:7]
    vu = m >= 0
    # Trois bancs : la base dure et claire, le corps en lits tendres et jaunes, la tête dans un calcaire gris et ferme.
    lit = R.nappe(x, y, z, .03, .03, 1.5) * .55 + R.nappe(x, y, z, .10, .10, 3.6) * .45
    grain = R.nappe(x, y, z, 2.3, 2.3, 2.3)
    large = R.nappe(x, y, z, .09, .09, .09)
    t = np.clip((lit - .28) / .44, 0, .999) * 3
    k = t.astype(int)
    pal = np.stack(LITS)
    c = pal[k] * (1 - (t - k))[..., None] + pal[k + 1] * (t - k)[..., None]
    haut = R.lisse(11.5, 14.0, z)[..., None]
    c = c * (1 - haut * .75) + H('d2bb93') * (.92 + .12 * lit)[..., None] * haut * .75
    c = c * (.9 + .16 * large + .08 * grain)[..., None]
    sol = m == S.SOL
    taille = ~np.isin(m, (S.ROCHE, S.SOL))
    if etat >= 1:
        frais = H('e6cfa2') * (.90 + .10 * lit + .06 * grain)[..., None]
        c = np.where(taille[..., None], c * .45 + frais * .55, c)
    if etat == 1:
        h = np.sin((x + y) * 7 + z * 11 + 5 * large) > .55
        c = np.where((h & taille)[..., None], c * .9, c)
    c = np.where((m == S.MACON)[..., None] & peint, H('ece0c2'), c)
    trait = np.zeros(m.shape, bool)
    corps = np.isin(m, (S.CORPS, S.FAILLE))
    if habille:
        # Assises de calcaire fin plaquées sur le corps, joints croisés
        rang = np.floor(z / .62)
        long = np.where(np.abs(n[..., 0]) > .8, y, x)
        dessus = n[..., 2] >= .6
        joint = ~dessus & ((np.mod(z, .62) < .055) | (np.mod(long + rang * .77, 1.55) < .06))
        joint |= dessus & ((np.mod(x, 1.55) < .06) | (np.mod(y + np.floor(x / 1.55) * .6, 1.2) < .06))
        ton = R.nappe(np.floor((long + rang * .77) / 1.55) * 3.7, rang * 5.3, z * 0, 1, 1, 1)
        c = np.where(corps[..., None], H('f0e4c6') * (.90 + .13 * ton)[..., None], c)
        trait |= corps & joint
    if peint:
        def met(ou, h, f):
            nonlocal c
            c = np.where(ou[..., None], c * (1 - f) + H(h) * f * (.92 + .1 * grain)[..., None], c)
        met(m == S.PEAU, 'c4744a', .6)
        # Sur le dessus, les raies partent en éventail du bandeau vers la nuque ; sur les côtés, elles suivent les plis, à plat.
        raie = np.where((z > 18.9) & (n[..., 2] > .35), np.sin(np.arctan2(y, 15.6 - x) * 13), np.cos(z * 10.0)) > 0
        met((m == S.NEMES) & raie, '2f6f95', .72); met((m == S.NEMES) & ~raie, 'e6b23f', .74)
        met(m == S.OR, 'e8b032', .82); met(m == S.BARBE, '2c4a66', .75)
        if not habille:
            met(corps, '9a4c31', .74)
        # Le collier large et le pectoral, comme sur les rendus de la bible : rangs de perles entre deux filets d'or, bord en gouttes.
        r = np.sqrt((x - 10.5) ** 2 + y ** 2 + (z - 12.6) ** 2) / 1.17 - 3.9
        tour = np.arctan2(y, x - 10.5) * 7
        perle = np.mod(tour * 2.6, 1.0)
        autour = corps & (x > 4.5) & (r < 3.55) & (z > 6)
        met(autour, 'e3aa3a', .95)
        for de, a_, teinte in ((.0, .55, '2f7f95'), (.75, 1.25, 'b5402c'), (1.45, 1.95, '2f7f95'), (2.15, 2.6, '3f9a86')):
            met(autour & (r > de) & (r < a_) & (perle > .16), teinte, .95)
        met(autour & (r > 2.8) & (r < 3.3) & (np.abs(np.mod(tour * 1.7, 1.0) - .5) > .5 * (r - 2.75) / .6), '9a3423', .9)
        trait |= corps & (x > 4.5) & (z > 6) & (np.abs(r - 3.58) < .07)
        pend = corps & (x > 10) & (np.abs(y) < 1.1) & (r > 3.4) & (r < 6.0)
        met(pend, 'e8b440', .95)
        dans_ = pend & (np.abs(y) < .8) & (r > 3.75) & (r < 5.7)
        met(dans_, '2f7f95', .95)
        met(dans_ & (np.hypot(y / .42, (r - 4.35) / .42) < 1), 'c8432b', .95)
        met(dans_ & (r > 4.95) & (np.abs(y) < .5) & (np.mod(r * 2.4, 1) < .55), 'e8b440', .95)
        trait |= corps & (x > 10) & (r > 3.4) & (r < 6.06) & (np.abs(y) < 1.18) & ~pend
    c = np.where((m == S.NOIR)[..., None] & peint, H('20140f'), c)
    c = np.where((m == S.FAILLE)[..., None] & (not habille), c * .72, c)
    c = np.where(trait[..., None], c * .74, c)
    # Sol : sable tassé et poussière de taille
    c = np.where(sol[..., None], H('e3c594') * (.86 + .10 * large + .06 * grain + .04 * R.nappe(x, y, z, .5, .5, .5))[..., None], c)
    di = np.clip(n @ R.L.astype(np.float32), 0, 1) * g[..., 7]
    di = np.where(sol, di, .55 * di + .45 * (R.lisse(.06, .16, di) * .45 + R.lisse(.42, .56, di) * .35 + R.lisse(.78, .9, di) * .2))
    ciel = .5 + .5 * n[..., 2]
    creux = 1 - .72 * np.clip(g[..., 8], 0, 1) ** .8
    roc = m == S.ROCHE
    plat = roc & (n[..., 2] > .75)
    c = np.where(plat[..., None], c * .5 + H('dfc191') * .5 * (.86 + .20 * R.nappe(x, y, z, 1.1, 1.1, 1.1) + .12 * grain)[..., None], c)
    creux = np.where(roc, .35 + .65 * creux, creux)
    di = np.where(roc, di * .9, di)
    lum = di[..., None] * np.array([1.0, .95, .85]) * .86 + (ciel * creux)[..., None] * np.array([.50, .47, .52]) + creux[..., None] * np.array([.27, .21, .17])
    # Le sable renvoie le jour vers les faces tournées à l'est : le visage ne reste pas dans le noir.
    lum = lum + (taille * np.clip(n[..., 0], 0, 1) * creux)[..., None] * np.array([.42, .35, .27])
    # Le corps, comme la tête, se lit en aplats : quatre tons francs qui suivent le muscle, et non un dégradé.
    l = np.clip((lum @ np.array([.35, .5, .15], np.float32) - .30) / 1.0, 0, 1) + .035 * (grain - .5) + .05 * (large - .5)
    marche = .34 + .22 * R.lisse(.10, .15, l) + .22 * R.lisse(.30, .36, l) + .20 * R.lisse(.56, .62, l) + .14 * R.lisse(.78, .84, l)
    chaud = np.array([1.0, .97, .92]) * marche[..., None] + np.array([.05, .02, .0])
    lum = np.where(np.isin(m, (S.CORPS, S.FAILLE))[..., None], lum * .25 + chaud * 1.12 * .75, lum)
    c = c * lum
    d = R.contours(c, m, x, y, z, n, vu, pas)
    d = np.where(np.isin(m, (S.CORPS, S.FAILLE))[..., None], R.contours(d, m, x, y, z, n, vu, pas), d)      # trait plus franc sur la statue
    c = np.where((roc | sol)[..., None], c * .65 + .35 * d, d)
    return np.clip(c, 0, 1), vu, m


def rend(nom, boite, pas, etat, taille, peint=False, dans=None, fin=1, habille=False, tete=False):
    x0, y0, x1, y1 = cadre(dans if dans is not None else boite)
    w, h = int((x1 - x0) / pas), int((y1 - y0) / pas)
    if (nom_g := (etat, x0, y0, w, h, fin)) not in VUS:
        VUS.clear()
        VUS[nom_g] = TRACE(x0, y0, w * fin, h * fin, pas / fin, etat, boite, -0.05)
    g = VUS[nom_g]
    c, vu, m = couleur(g, taille, peint, pas / fin, habille)
    haut = g[..., 3]
    if etat in (2, 3, 4):
        # La tête vient du rendu de la bible ; son altitude, du volume sculpté qu'elle recouvre.
        if (nom_t := nom_g + ("tete",)) not in VUS:
            VUS[nom_t] = TETES(x0, y0, w * fin, h * fin, pas / fin, etat, boite, -0.05)
        t = VUS[nom_t]
        sienne = np.isin(t[..., 0].astype(int) - 1, (S.PEAU, S.NEMES, S.OR, S.BARBE, S.NOIR, S.MACON, S.PIERRE)) & (t[..., 3] > 8)
        q, f = B.pose(x0, y0, w * fin, h * fin, pas / fin, peint, etat == 3)
        if sienne.any() and f.max() > 0:
            # Son ombre douce sur le poitrail
            pose = np.roll(gaussian_filter(f, 22 / pas * fin), (int(26 / pas * fin), int(14 / pas * fin)), (0, 1))
            c = c * (1 - .42 * pose * np.isin(m, (S.CORPS, S.FAILLE)))[..., None]
            n = distance_transform_edt(~sienne, return_distances=False, return_indices=True)
            c = c * (1 - f[..., None]) + q * f[..., None]
            la = f > .5
            haut = np.where(la, t[..., 3][n[0], n[1]], haut)
            vu = vu | la
            m = np.where(la, S.NEMES, m)
    a = np.where(vu, np.clip(1 + haut * (6 if nom == 'loin' else 5), 1, 127), 0)
    if tete:
        a += np.where(vu & ~np.isin(m, (S.CORPS, S.FAILLE, S.ROCHE, S.SOL)), 128, 0)
    if fin > 1:
        poids = vu.reshape(h, fin, w, fin, 1).sum((1, 3))
        c = (c * vu[..., None]).reshape(h, fin, w, fin, 3).sum((1, 3)) / np.maximum(poids, 1)
        a = a.reshape(h, fin, w, fin).max((1, 3))
    im = Image.fromarray(np.dstack([c * 255, a]).round().astype(np.uint8))
    if ESSAI:
        im.convert("RGB").save(f"/tmp/sx/{nom}.png")
    else:
        im.save(os.path.join(SORTIE, nom + ".webp"), quality=88, alpha_quality=100, method=4)
    plan[nom] = [round(x0, 1), round(y0, 1), w, h, pas]
    print(nom, w, h, flush=True)


def traceurs():
    """La scène sans la tête, éclairée comme si la tête y était ; puis la scène entière."""
    return R.fabrique(S.sans_tete, S.monde), R.fabrique(S.monde)


VUS = {}
IMAGES = {
    # « gros » : la tête de près, pour l'œil seulement ; à demander par son nom, avec « essai ».
    "gros": lambda p: rend("gros", FOSSE, 1.5 * p, 2, 2, True, dans=TETE, fin=2),
    "gros_barbe": lambda p: rend("gros_barbe", FOSSE, 1.5 * p, 3, 2, True, dans=TETE, fin=2),
    "loin": lambda p: rend("loin", LOIN, 9.0 * p, 5, 0, fin=2),
    "brut": lambda p: rend("brut", FOSSE, 3.6 * p, 0, 0),
    "degrossi": lambda p: rend("degrossi", FOSSE, 3.0 * p, 1, 1),
    "sculpte": lambda p: rend("sculpte", FOSSE, 2.4 * p, 2, 2, dans=STATUE),
    "peint": lambda p: rend("peint", FOSSE, 2.4 * p, 2, 2, True, dans=STATUE, tete=True),
    "habille": lambda p: rend("habille", FOSSE, 2.4 * p, 2, 2, True, dans=STATUE, habille=True),
    "sculpte_barbe": lambda p: rend("sculpte_barbe", FOSSE, 2.4 * p, 3, 2, dans=TETE),
    "peint_barbe": lambda p: rend("peint_barbe", FOSSE, 2.4 * p, 3, 2, True, dans=TETE, tete=True),
    "sculpte_brise": lambda p: rend("sculpte_brise", FOSSE, 2.4 * p, 4, 2, dans=HANCHE),
    "peint_brise": lambda p: rend("peint_brise", FOSSE, 2.4 * p, 4, 2, True, dans=HANCHE, tete=True),
}

if __name__ == "__main__":
    ESSAI = "essai" in sys.argv
    TRACE, TETES = traceurs()
    os.makedirs(SORTIE, exist_ok=True)
    chemin = os.path.join(SORTIE, "plan.json")
    if os.path.exists(chemin):
        plan = json.load(open(chemin))
    for nom in [a for a in sys.argv[1:] if a != "essai"] or [n for n in IMAGES if not n.startswith("gros")]:
        IMAGES[nom](4 if ESSAI else 1)
    if not ESSAI:
        json.dump(plan, open(chemin, "w"), indent=1)
