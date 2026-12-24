"""Rend les images de Louxor dans game/assets/louxor : python3 outils/louxor/generer.py [essai] [noms...]

Même lancer de rayons et même lumière que Karnak et Abou Simbel. Les images du pylône portent l'altitude de chaque pixel dans leur transparence
(0 = rien, sinon 1 + 10 par mètre). Volumes dans porte.py, dessins dans facade.py. « essai » : images plus petites dans /tmp/lx.
"""
import importlib.util
import json
import math
import os
import sys
import numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter

ICI = os.path.dirname(os.path.abspath(__file__))
_s = importlib.util.spec_from_file_location("karnak_generer", os.path.join(ICI, "..", "karnak", "generer.py"))
K = importlib.util.module_from_spec(_s)
_s.loader.exec_module(K)
sys.path.insert(0, ICI)
import facade
import porte as V

R, D, H = K.R, K.D, K.H
A = V.A
ESSAI = "essai" in sys.argv
SORTIE = "/tmp/lx" if ESSAI else os.path.join(ICI, "..", "..", "game", "assets", "louxor")
plan = {}


def trace(scene, b, pas, fin, etat=0):
    x0, y0, x1, y1 = K.cadre(np.array(b))
    w, h = int((x1 - x0) / pas), int((y1 - y0) / pas)
    return x0, y0, R.fabrique(scene)(x0, y0, w * fin, h * fin, pas / fin, etat, np.array(b), -.02)


def ecrit(nom, c, vu, z, x0, y0, pas, altitude=0):
    js, is_ = np.where((vu > .1).any(1))[0], np.where((vu > .1).any(0))[0]
    a, b, d, e = js[0], js[-1] + 1, is_[0], is_[-1] + 1
    alpha = np.where(vu, np.clip(1 + z * altitude, 1, 254), 0) if altitude else vu * 255
    fl = gaussian_filter(c * vu[..., None], (1.2, 1.2, 0)) / np.maximum(gaussian_filter(vu.astype(np.float32), 1.2), 1e-3)[..., None]
    c = np.where(vu[..., None] > .5, c, fl)
    im = np.dstack([np.clip(c, 0, 1) * 255, alpha]).round().astype(np.uint8)[a:b, d:e]
    plan[nom] = [round(float(x0 + d * pas), 2), round(float(y0 + a * pas), 2), int(e - d), int(b - a), pas]
    os.makedirs(SORTIE, exist_ok=True)
    Image.fromarray(im, "RGBA").save(os.path.join(SORTIE, nom + ".webp"), quality=90, method=4, exact=True, alpha_quality=100)
    print(nom, im.shape, flush=True)


# ------------------------------------------------------------------ pylône

def pylone():
    pas, fin = (6.0 if ESSAI else 2.5), 2
    b = [-34.5, 34.5, -11.5, 1.6, 24.1]
    x0, y0, g = trace(V.pylone, b, pas, fin, 1)
    m, x, y, z, n = g[..., 0].astype(int) - 1, g[..., 1], g[..., 2], g[..., 3], g[..., 4:7]
    c = K.pierre(x, y, z, .9) * .8 + H('e8cc9a') * .2
    long = np.where(n[..., 1] > .7, x, y)
    rang = np.floor(z)
    bloc = np.floor((long + np.mod(rang, 2) * 1.0 + 40) / 2.0)
    ton = np.mod(np.sin(bloc * 12.9 + rang * 78.2) * 437.5, 1)
    joint = (np.mod(z, 1) < .07) | (np.mod(long + np.mod(rang, 2) * 1.0 + 40, 2.0) < .06)
    c = c * (.88 + .16 * ton)[..., None]
    c = np.where((np.sin((x + y) * 8 + z * 12) > .7)[..., None], c * .95, c)
    c = np.where((joint & (m == V.MUR))[..., None], c * .68, c)
    # Le passage muré : briques crues.
    br = H('b98f63') * (.85 + .25 * np.mod(np.sin(np.floor(long / .4 + np.mod(np.floor(z / .16), 2) * .5) * 7.7 + np.floor(z / .16) * 3.1) * 91.7, 1))[..., None]
    br = np.where((np.mod(z, .16) < .03)[..., None], br * .75, br)
    c = np.where((m == V.BRIQUE)[..., None], br, c)
    c = K.eclaire(c, g, pas / fin, reflet=.75)
    ecrit("pylone_brut", *K.reduit(c, m >= 0, z, fin), x0, y0, pas, 10)

    x0, y0, g = trace(V.pylone, b, pas, fin, 0)
    m, x, y, z, n = g[..., 0].astype(int) - 1, g[..., 1], g[..., 2], g[..., 3], g[..., 4:7]
    pierre = K.pierre(x, y, z, .9) * .4 + H('ecd6aa') * .6
    long = np.where(np.abs(n[..., 1]) > np.abs(n[..., 0]), x, y)
    pierre = np.where(((np.mod(z, 1.0) < .055) | (np.mod(long + np.mod(np.floor(z), 2) * 1.0 + 40, 2.0) < .045))[..., None] & (m == V.MUR)[..., None], pierre * .92, pierre)
    face = (m == V.MUR) & (n[..., 1] > .7) & (np.abs(x) > 3.6)
    # Dans les rainures des mâts, rien n'est gravé.
    for a in V.MATS: face &= ~((np.abs(np.abs(x) - a) < .75) & (z < 17.6))
    u, v = np.clip((x + 33) / 66, 0, .9999), np.clip(z / 24, 0, .9999)
    co, to, po = m == V.CORNICHE, m == V.TORE, (m == V.PORTE) & (n[..., 1] > .7)
    cote = (m == V.MUR) & (n[..., 0] > .7) & (x > 20)
    raie = np.stack([H(D.TURQUOISE), H('efe0bb'), H(D.ROUGE), H('efe0bb')])[np.floor(long / .5).astype(int) % 4]
    for nom, f in facade.SUJETS.items():
        pl, mk = f(12 if ESSAI else 34)
        o = K.relief(mk, True, 1.15)
        dessin, om = K.lire(pl, u, v), K.lire(o, u, v)
        vide = np.abs(dessin - np.array(D.rvb(D.FOND)) / 255).sum(-1) < .04
        # Petit côté, vers le Nil : trois scènes l'une sur l'autre, prises dans la façade.
        us, vs = np.clip((-y + 20) / 66, 0, .9999), v
        signe = po & (np.abs(x) > 2.9) & (np.abs(x) < 5.1) & (z < 12.2) & R.signes((np.abs(x) - 2.9) / .73, z / .73, 4)
        disque = np.hypot(x, z - 13.8) < .75
        ailes = po & (z > 13.1) & (z < 14.6) & (np.abs(x) < 4.9) & (np.abs(z - 13.9 - .06 * np.abs(x)) < .5)
        grave = np.where((signe | ailes)[..., None], .72, 1)
        bande = cote & (np.abs(np.mod(z, 6.6) - .2) < .07)
        cs = cote & (np.abs(y + 5) < 3.6) & (z < 20.5) & R.signes((y + 8.6) / .9, z / .9, 21)
        t = pierre * np.where(face, om, 1)[..., None] * grave
        t = np.where((bande | cs)[..., None], t * .8, t)
        ecrit("pylone_taille_" + nom, *K.reduit(K.eclaire(t, g, pas / fin, reflet=.75), m >= 0, z, fin), x0, y0, pas, 10)
        p = np.where((face & ~vide)[..., None], dessin * .74 + pierre * .26, pierre)
        p = p * np.where(face, .3 + .7 * om, 1)[..., None]
        p = np.where((co & (n[..., 2] < .8))[..., None], raie * .78 + p * .22, p)
        p = np.where(to[..., None], np.where((np.mod(z + long * .8, 1.2) < .6)[..., None], H('d9b377'), H('b5613a')), p)
        p = np.where(signe[..., None], H('2f6f95') * .8 + p * .2, p)
        p = np.where(ailes[..., None], H('3aa39a') * .85 + p * .15, p)
        p = np.where((po & disque)[..., None], H('b5381f'), p)
        p = np.where(bande[..., None], H('b5381f') * .7 + p * .3, p)
        p = np.where(cs[..., None], np.where((np.mod(z, 3.6) < 1.8)[..., None], H('2f6f95'), H('a9522d')) * .7 + p * .3, p)
        ecrit("pylone_peint_" + nom, *K.reduit(K.eclaire(p, g, pas / fin, reflet=.75), m >= 0, z, fin), x0, y0, pas, 10)


# ------------------------------------------------------------------ colosses

def granit(g, fond, pas, etat=1.0):
    """Granit poli, rehaussé de couleurs : coiffe, colliers, pagne. Le reste garde sa pierre."""
    m, x, y, z, n = g[..., 0].astype(int) - 1, g[..., 1], g[..., 2], g[..., 3], g[..., 4:7]
    c = fond * (.84 + .2 * R.nappe(x, y, z, 6, 6, 6) + .14 * R.nappe(x, y, z, 1.1, 1.1, 1.1))[..., None]
    def met(ou, h, f):
        nonlocal c
        c = np.where(ou[..., None], H(h) * f + c * (1 - f), c)
    raies = np.sin(z * 19) > 0
    met((m == A.NEMES) & raies, '2f6f95', .62); met((m == A.NEMES) & ~raies, 'e3ab35', .66)
    met(m == A.ROUGE, 'b23a22', .5); met(m == A.BLANC, 'f3e8cf', .62); met(m == A.OR, 'e8b032', .8); met(m == A.BARBE, '2c3d55', .6)
    met(m == A.PAGNE, 'efe0c0', .42); met(m == A.NOIR, '20140f', .85); met(m == A.PEAU, 'a9603c', .16)
    q = np.where(np.abs(n[..., 0]) > .7, y, x)
    so = (m == A.SOCLES) & (z > .2) & (z < .82) & (n[..., 2] < .5) & R.signes(q / .3, z / .3, 5)
    tr = (m == A.TRONE) & (np.abs(n[..., 0]) > .7) & (z > 1.7) & (z < 4.3) & R.signes(y / .42, z / .42, 3)
    met(so | tr, 'f0d48e', .55)
    return K.eclaire(c, g, pas, reflet=.8)


def assis():
    pas, fin = (3.0 if ESSAI else 1.25), 2
    x0, y0, g = trace(V.assis, [-2.7, 2.7, -3.5, 3.5, 14.6], pas, fin)
    ecrit("assis", *K.reduit(granit(g, H('9a8a80'), pas / fin), g[..., 0] > 0, g[..., 3], fin, True), x0, y0, pas)


ANGLES = (0, 12, 25, 40, 55, 72, 90)


def debout():
    pas, fin = (3.0 if ESSAI else 1.5), 2
    for a in ANGLES:
        x0, y0, g = trace(V.debout, [-1.4, 11.8 if a < 80 else 1.4, -1.7, 1.7, 10.4 if a > 40 else 9.4], pas, fin, a)
        # Les couleurs ne viennent qu'une fois la statue debout ; couchée, elle est encore de pierre nue.
        c = granit(g, H('b5785f'), pas / fin) if a == 90 else K.eclaire(H('b5785f') * (.86 + .24 * R.nappe(g[..., 1], g[..., 2], g[..., 3], 6, 6, 6))[..., None], g, pas / fin, reflet=.8)
        ecrit(f"debout_{a}", *K.reduit(c, g[..., 0] > 0, g[..., 3], fin, True), x0, y0, pas)


def sphinx():
    pas, fin = (2.0 if ESSAI else 1.0), 2
    from numba import njit

    @njit(fastmath=True)
    def vers(x, y, z, e):
        return V.sphinx(x, y, z, 0) if e == 0 else V.sphinx(-x, y, z, 0)
    for e, nom in enumerate(("sphinx_ouest", "sphinx_est")):
        x0, y0, g = trace(vers, [-2.4, 2.4, -.9, .9, 3.4], pas, fin, e)
        m, x, y, z = g[..., 0].astype(int) - 1, g[..., 1], g[..., 2], g[..., 3]
        c = K.pierre(x, y, z) * .5 + H('ead0a0') * .5
        c = np.where(((m == V.OR) & (np.sin(z * 44) > 0))[..., None], c * .86, c)
        c = np.where(((m == V.SOCLE) & (g[..., 6] < .5) & (np.abs(z - .6) < .28) & R.signes((x + y) / .5, (z - .32) / .56, 3))[..., None], H('8a5a3a'), c)
        ecrit(nom, *K.reduit(K.eclaire(c, g, pas / fin, reflet=.8), m >= 0, z, fin, True), x0, y0, pas)


def granit_plat():
    """Une face d'obélisque, à plat : deux mètres et demi de large au pied, vingt et un de haut ; trois colonnes de signes."""
    ppm = 24 if ESSAI else 56
    pl = D.Planche(2.8, 21, ppm, "c98268", fin=3)
    D.FOND = "c98268"
    for k, x in enumerate((.45, 1.12, 1.79)):
        t = .56
        D.cartouche(pl, x + t / 2, 17.0, .5, 1.5, k, "d99a78", False)
        z = 16.5
        i = 0
        while z > .8:
            D.signe(pl, x + t / 2, z, .5, (k * 5 + i * 7) % 12, "e9bf7a"); z -= .62; i += 1
        z = 20.4
        while z > 18.8: D.signe(pl, x + t / 2, z, .5, (k * 3 + i * 5) % 12, "e9bf7a"); z -= .62; i += 1
    for x in (.36, 1.06, 1.74, 2.42): pl.trait([(x, .5), (x, 20.7)], .035, "e2b070")
    c, mk = pl.rend()
    # Les signes gardent tous la même teinte : du granit gravé, à peine rehaussé.
    c = np.where((mk > .3)[..., None], H('c98268') * .45 + H('eec587') * .55, H('c98268'))
    v, u = np.mgrid[0:c.shape[0], 0:c.shape[1]].astype(np.float32) / ppm
    c = c * (.84 + .16 * R.nappe(u, u * 0, v, 9, 1, 9) + .14 * R.nappe(u, u * 0, v, 1.5, 1, .8))[..., None] * K.relief(mk, True, .9)[..., None]
    os.makedirs(SORTIE, exist_ok=True)
    Image.fromarray((np.clip(c, 0, 1) * 255).round().astype(np.uint8)).save(os.path.join(SORTIE, "obelisque.webp"), quality=90, method=4)
    print("obelisque", c.shape)


def colonnes():
    """Les colonnes de Karnak, en transparence ordinaire et à demi-taille : la cour et le vieux temple sont loin derrière le pylône."""
    ka = os.path.join(ICI, "..", "..", "game", "assets", "karnak")
    pk = json.load(open(os.path.join(ka, "plan.json")))
    for nom, de in (("colonne_brute", "petite_brute"), ("colonne_peinte", "petite_peinte_cartouches"), ("grande", "grande_peinte_leve")):
        im = np.asarray(Image.open(os.path.join(ka, de + ".webp")).convert("RGBA"), np.float32) / 255
        h, l = im.shape[0] // 2 * 2, im.shape[1] // 2 * 2
        v = (im[:h, :l, 3] > 0).astype(np.float32)
        c, a, _ = K.reduit(im[:h, :l, :3], v, v * 0, 2, True)
        x0, y0 = pk["petite_peinte_leve" if nom == "colonne_peinte" else de][:2]
        ecrit(nom, c, a, a * 0, x0, y0, 2.0)


if __name__ == "__main__":
    choix = [n for n in sys.argv[1:] if n != "essai"]
    for nom, f in (("pylone", pylone), ("assis", assis), ("debout", debout), ("sphinx", sphinx), ("obelisque", granit_plat), ("colonnes", colonnes)):
        if not choix or nom in choix: f()
    chemin = os.path.join(SORTIE, "plan.json")
    if os.path.exists(chemin): plan = {**json.load(open(chemin)), **plan}
    json.dump(plan, open(chemin, "w"), indent=1)
