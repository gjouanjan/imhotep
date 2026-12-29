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
from scipy.ndimage import binary_dilation, gaussian_filter, map_coordinates

ICI = os.path.dirname(os.path.abspath(__file__))
_s = importlib.util.spec_from_file_location("karnak_generer", os.path.join(ICI, "..", "karnak", "generer.py"))
K = importlib.util.module_from_spec(_s)
_s.loader.exec_module(K)
sys.path.insert(0, ICI)
import facade
import porte as V

R, D, H = K.R, K.D, K.H
A = V.A
sys.path.insert(1, os.path.join(ICI, "..", "colosses"))
import bible as B
LUM = R.L.astype(np.float32)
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

def pylone(prefixe="pylone", scene=V.pylone, demi=33.0, epais=10.0, sommet=24.0, linteau=15.2, passage=12.4, mats=V.MATS, rainure=17.5, sujets=None, bas=0.0, tout=24.0):
    """Un pylône brut, taillé, peint. « bas » et « tout » : la part de la planche dessinée que l'on applique, en mètres de planche."""
    pas, fin = (6.0 if ESSAI else 2.5), 2
    b = [-demi - 1.5, demi + 1.5, -epais - 1.5, 1.6, sommet + .1]
    x0, y0, g = trace(scene, b, pas, fin, 1)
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
    ecrit(prefixe + "_brut", *K.reduit(c, m >= 0, z, fin), x0, y0, pas, 10)

    x0, y0, g = trace(scene, b, pas, fin, 0)
    m, x, y, z, n = g[..., 0].astype(int) - 1, g[..., 1], g[..., 2], g[..., 3], g[..., 4:7]
    pierre = K.pierre(x, y, z, .9) * .4 + H('ecd6aa') * .6
    long = np.where(np.abs(n[..., 1]) > np.abs(n[..., 0]), x, y)
    pierre = np.where(((np.mod(z, 1.0) < .055) | (np.mod(long + np.mod(np.floor(z), 2) * 1.0 + 40, 2.0) < .045))[..., None] & (m == V.MUR)[..., None], pierre * .92, pierre)
    face = (m == V.MUR) & (n[..., 1] > .7) & (np.abs(x) > 3.6)
    # Dans les rainures des mâts, rien n'est gravé.
    for a in mats: face &= ~((np.abs(np.abs(x) - a) < .75) & (z < rainure + .1))
    u, v = np.clip((x + demi) / (2 * demi), 0, .9999), np.clip((bas + z / sommet * (tout - bas)) / 24, 0, .9999)
    co, to, po = m == V.CORNICHE, m == V.TORE, (m == V.PORTE) & (n[..., 1] > .7)
    cote = (m == V.MUR) & (n[..., 0] > .7) & (x > 20)
    raie = np.stack([H(D.TURQUOISE), H('efe0bb'), H(D.ROUGE), H('efe0bb')])[np.floor(long / .5).astype(int) % 4]
    for nom, f in (sujets or facade.SUJETS).items():
        pl, mk = f(12 if ESSAI else 34)
        o = K.relief(mk, True, 1.15)
        dessin, om = K.lire(pl, u, v), K.lire(o, u, v)
        vide = np.abs(dessin - np.array(D.rvb(D.FOND)) / 255).sum(-1) < .04
        # Petit côté, vers le Nil : trois scènes l'une sur l'autre, prises dans la façade.
        us, vs = np.clip((-y + 20) / 66, 0, .9999), v
        signe = po & (np.abs(x) > 2.9) & (np.abs(x) < 5.1) & (z < passage - .2) & R.signes((np.abs(x) - 2.9) / .73, z / .73, 0, haut=(passage - .2) / .73)
        disque = np.hypot(x, z - passage - 1.4) < .75
        ailes = po & (z > passage + .7) & (z < passage + 2.2) & (np.abs(x) < 4.9) & (np.abs(z - passage - 1.5 - .06 * np.abs(x)) < .5)
        grave = np.where((signe | ailes)[..., None], .72, 1)
        bande = cote & (np.abs(np.mod(z, 6.6) - .2) < .07)
        cs = cote & (np.abs(y + epais / 2) < epais / 2 - 1.4) & (z < sommet - 3.5) & R.signes((y + epais - 1.4) / .9, z / .9, 1, haut=(sommet - 3.5) / .9)
        t = pierre * np.where(face, om, 1)[..., None] * grave
        t = np.where((bande | cs)[..., None], t * .8, t)
        ecrit(prefixe + "_taille_" + nom, *K.reduit(K.eclaire(t, g, pas / fin, reflet=.75), m >= 0, z, fin), x0, y0, pas, 10)
        p = np.where((face & ~vide)[..., None], dessin * .74 + pierre * .26, pierre)
        p = p * np.where(face, .3 + .7 * om, 1)[..., None]
        p = np.where((co & (n[..., 2] < .8))[..., None], raie * .78 + p * .22, p)
        p = np.where(to[..., None], np.where((np.mod(z + long * .8, 1.2) < .6)[..., None], H('d9b377'), H('b5613a')), p)
        p = np.where(signe[..., None], H('2f6f95') * .8 + p * .2, p)
        p = np.where(ailes[..., None], H('3aa39a') * .85 + p * .15, p)
        p = np.where((po & disque)[..., None], H('b5381f'), p)
        p = np.where(bande[..., None], H('b5381f') * .7 + p * .3, p)
        p = np.where(cs[..., None], np.where((np.mod(z, 3.6) < 1.8)[..., None], H('2f6f95'), H('a9522d')) * .7 + p * .3, p)
        ecrit(prefixe + "_peint_" + nom, *K.reduit(K.eclaire(p, g, pas / fin, reflet=.75), m >= 0, z, fin), x0, y0, pas, 10)


# ------------------------------------------------------------------ colosses

def assis():
    """Le roi assis de la bible graphique, en granit noir comme les vrais : douze mètres, quatorze avec la couronne."""
    pas, k = (3.0 if ESSAI else 1.25), .60
    lum, a, parts = B.assis()
    lum = np.where((parts["rouge"] | parts["blanche"]) & (lum > .15), lum + .10, lum)
    # Un reste de dorure et de couleur sur la pierre polie, sans la cacher.
    c = B.habille(lum, parts, B.GRANODIORITE, 0)
    for ou, h, f in (("bandeau", 'd9a441', .55), ("rouge", '8a4436', .30), ("blanche", 'e6dccb', .30)): c = np.where(parts[ou][..., None], c * (1 - f) + H(h) * (.42 + .78 * lum)[..., None] * f, c)
    pied = B.PIED[0], B.PIED[1] + B.SOMMET
    c, a = reechantillonne(c, a, k / pas)
    ecrit("assis", c, a, a, -pied[0] * k, -pied[1] * k, pas)


def reechantillonne(c, a, k):
    """Réduit une image à la bonne échelle sans que le fond déteigne sur les bords."""
    t = (max(1, round(a.shape[1] * k)), max(1, round(a.shape[0] * k)))
    petit = lambda q: np.asarray(Image.fromarray(q.astype(np.float32)).resize(t, Image.LANCZOS if k < 1.4 else Image.BICUBIC))
    q = np.clip(petit(a), 0, 1)
    return np.stack([petit(c[..., i] * a) for i in range(3)], -1) / np.maximum(q, 1e-2)[..., None], q


ANGLES = (0, 12, 25, 40, 55, 72, 90)


def debout():
    """Le roi en marche de la planche, en granit rose : droit, c'est son image ; couché ou penché, elle tourne dans le plan où il bascule."""
    pas, k = (3.0 if ESSAI else 1.5), 1.30
    lum, a, _ = B.debout(True)
    c, q = reechantillonne(np.repeat(lum[..., None], 3, 2), a, 1 / (k * pas))
    def granit(l): return B.pierre(np.clip(l + R.nappe(*np.mgrid[0:l.shape[0], 0:l.shape[1]].astype(np.float32) * .11, np.zeros(l.shape, np.float32), 1, 1, 1) * .12 - .06, 0, 1), B.GRANIT)
    ecrit("debout_90", granit(c[..., 0]), q, q, -a.shape[1] / k / 2, a.shape[1] / k / 4 - a.shape[0] / k, pas)
    lum, a, (fx, fy) = B.debout()
    e0 = np.array(R.ecran(1, 0, 0)); e2 = np.array(R.ecran(0, 0, 1))
    droit = np.column_stack([e0, e2])
    for e in ANGLES[:-1]:
        x0, y0, g = trace(V.piedestal, [-1.5, 10.2, -1.7, 1.7, 9.6], pas, 2, e)
        m, x, y, z, n = g[..., 0].astype(int) - 1, g[..., 1], g[..., 2], g[..., 3], g[..., 4:7]
        l = .24 + .48 * np.clip(n @ LUM, 0, 1) * (.5 + .5 * g[..., 7]) + .16 * np.clip(n[..., 2], 0, 1) + R.nappe(x, y, z, 7, 7, 7) * .1 - .05
        c, vu, _ = K.reduit(K.R.contours(B.pierre(np.clip(l, 0, 1), B.GRANIT), m, x, y, z, n, m >= 0, pas / 2), m >= 0, z, 2, True)
        t = math.radians(90 - e)
        co, si = math.cos(t), math.sin(t)
        penche = np.column_stack([co * e0 - si * e2, si * e0 + co * e2])
        inv = droit @ np.linalg.inv(penche)
        # Le dessus du socle, sous les pieds, après la bascule autour de l'arête droite.
        ax, az, _h = *V.SOCLE_ROI[::2], 0
        pied = np.array(R.ecran(ax + (-ax) * co + 2 * az * si, 0, ax * si + 2 * az * co))
        Y, X = np.mgrid[0:vu.shape[0], 0:vu.shape[1]].astype(np.float32)
        dx, dy = (X + .5) * pas + x0 - pied[0], (Y + .5) * pas + y0 - pied[1]
        px, py = (inv[0, 0] * dx + inv[0, 1] * dy) * k + fx, (inv[1, 0] * dx + inv[1, 1] * dy) * k + fy
        lisse_ = lambda im, md: map_coordinates(gaussian_filter(im, .9), [py, px], order=1, cval=0, mode=md)
        ia, il = lisse_(a, "constant"), lisse_(lum, "nearest")
        c, vu = c * (1 - ia[..., None]) + granit(il) * ia[..., None], np.maximum(vu, ia)
        ecrit(f"debout_{e}", c, vu, vu, x0, y0, pas)


CALCAIRE = ["3b2415", "7d5b38", "a98557", "cba973", "e2c78f", "f3e2b4"]


def sphinx():
    """À l'ouest, le sphinx de la planche ; à l'est on ne le voit que de dos, vue que la planche n'a pas : un volume, dans les mêmes tons et le même trait."""
    pas, k = (2.0 if ESSAI else 1.0), 403 / 224
    c, a = B.statue("sphinx_d", k / pas)
    ecrit("sphinx_ouest", c, a, a, -a.shape[1] * pas / 2, a.shape[1] * pas / 4 - a.shape[0] * pas, pas)
    from numba import njit

    @njit(fastmath=True)
    def dos(x, y, z, e):
        return V.sphinx(-x, y, z, 0)
    x0, y0, g = trace(dos, [-2.2, 2.2, -1.1, 1.1, 3.5], pas, 2)
    m, x, y, z, n = g[..., 0].astype(int) - 1, g[..., 1], g[..., 2], g[..., 3], g[..., 4:7]
    l = .30 + .50 * np.clip(n @ LUM, 0, 1) * (.45 + .55 * g[..., 7]) + .20 * np.clip(n[..., 2], 0, 1) - .14 * np.clip(g[..., 8], 0, 1)
    l = l + R.nappe(x, y, z, 5, 5, 5) * .10 - .05 + (R.nappe(x, y, z, 1.4, 1.4, 1.4) - .5) * .06
    # Des aplats, comme le dessin de la planche, et les raies du némès.
    l = .45 * l + .55 * np.round(l * 7) / 7
    raies = np.sin((z + .55 * np.abs(y)) * 46)
    l = np.where((m == V.OR) & (raies > .35), l - .17, l)
    c = K.R.contours(B.pierre(np.clip(l, 0, 1), CALCAIRE), m, x, y, z, n, m >= 0, pas / 2)
    # Le trait brun du dessin : le tour, et chaque forme qui passe devant une autre.
    vu, trait = m >= 0, np.zeros(m.shape, bool)
    prof = np.where(vu, (x + y) * .6125 + z * .5, -9)
    for ax in (0, 1):
        saut = (np.abs(np.diff(prof, axis=ax)) > .07) | (np.diff(m, axis=ax) != 0)
        trait |= np.pad(saut, [(0, 1), (0, 0)] if ax == 0 else [(0, 0), (0, 1)])
    c = np.where((binary_dilation(trait, iterations=2) & vu)[..., None], c * .25 + H(CALCAIRE[0]) * .75, c)
    c, vu, _ = K.reduit(c, m >= 0, z, 2, True)
    ecrit("sphinx_est", c, vu, vu, x0, y0, pas)


def granit_plat():
    """Une face d'obélisque, à plat : deux mètres et demi de large au pied, vingt et un de haut ; trois colonnes au nom de Ramsès II."""
    ppm = 24 if ESSAI else 56
    pl = D.Planche(2.8, 21, ppm, "c98268", fin=3)
    D.FOND = "c98268"
    D.pour("ramses_ii")
    h, t, n = D.T.noms("ramses_ii")
    noms = [f"{D.T.ROI}-<{t}>-{D.T.FILS_RE}-<{n}>", f"{D.T.DEUX_TERRES}-<{t}>-{D.T.COURONNES}-<{n}>"]
    # Chaque colonne commence par le nom d'Horus ; au milieu « aimé de Rê », sur les côtés la suite des titres et les vœux.
    for k, x in enumerate((.38, 1.07, 1.76)):
        suite = [f"G5-{h}-{noms[0]}", D.T.aime("amon", "ramses_ii"), noms[1], f"{D.T.TOUT}-{D.T.JOIE}", noms[0], D.T.DONNE, f"{D.T.VIE}-{D.T.DJET}"]
        D.signes(pl, x, .55, .66, 20.1, 0, .55, False, suite[:1] + suite[1 + k:] + suite[1:1 + k], k == 2, "plein", "e9bf7a")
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
