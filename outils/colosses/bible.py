"""Les colosses d'après la bible graphique de Guillaume.

Le roi assis vient de « etape_statue_colosse_6 », le roi debout de la planche « chantiers, statues, sphinx, obélisque ». Ces images restent dans
le dépôt privé imhotep-images : on ne garde ici que ce qu'on en tire. Le chemin se donne par la variable IMHOTEP_IMAGES. Elles regardent vers la
droite ; dans le jeu, colosses de Louxor et d'Abou Simbel regardent vers la gauche : on les retourne. L'échelle de l'image assise tombe juste :
un pixel pour un pixel du monde quand le roi mesure vingt mètres sans sa couronne.
"""
import os
import sys
import numpy as np
from numba import njit
from PIL import Image, ImageDraw
from scipy.ndimage import binary_dilation, binary_erosion, binary_fill_holes, distance_transform_edt, gaussian_filter, label

ICI = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(1, os.path.join(ICI, "..", "abou_simbel"))
import rendu as R
import volumes as V

SOURCE = os.path.join(os.environ.get("IMHOTEP_IMAGES", os.path.join(ICI, "..", "..", "..", "imhotep-images")), "inspiration")
H = R.H
# Du plus sombre au plus clair : quatre pierres pour le même modelé.
GRANODIORITE = ["241c19", "4d423c", "796a60", "9d8d80", "c5b5a5", "e8dbca"]
GRANIT = ["41201a", "7c4536", "a9654f", "c58169", "dba58b", "f3d2b9"]
GRES = ["4a2a18", "8d5c38", "bb8655", "d3a26d", "e6c08c", "f8e0b4"]
PIED = (600, 1750)          # milieu du socle, au sol, dans l'image retournée
SOMMET = 400                # place ajoutée en haut pour la couronne


def masque(taille, *polygones):
    im = Image.new("L", taille, 0)
    for p in polygones:
        ImageDraw.Draw(im).polygon([(x, y) for x, y in p], fill=255)
    return np.asarray(im) > 0


def pierre(lum, tons):
    """Le même modelé dans une autre pierre : la clarté choisit le ton."""
    p = np.stack([H(t) for t in tons])
    t = np.clip(lum, 0, .9999) * (len(tons) - 1)
    k = t.astype(int)
    f = (t - k)[..., None]
    return p[k] * (1 - f) + p[k + 1] * f


def clarte(c):
    return c @ np.array([.35, .5, .15], np.float32)


@njit(fastmath=True)
def couronne(x, y, z, _e):
    """La double couronne : la rouge, évasée, à haut dossier ; la blanche en sort et finit par un bulbe. Zéro au sommet du némès."""
    r = np.sqrt(x * x + y * y)
    a = V.cone(x, y, z, 0, 0, -.5, 1.35, 1.62, 1.94)
    a = max(a, -max(r - 1.7, 1.0 - z))
    b = max(V.boite(x, y, z, 0, -1.7, 1.75, .8 - .08 * max(0.0, z - 1.4), .16, 1.65, .1), -z)
    # La blanche : une longue quille qui s'amincit jusqu'au bulbe.
    t = min(max((z - .7) / 3.5, 0.0), 1.0)
    c = max(r - (.40 + 1.2 * .5 * (1 + np.cos(np.pi * t))), z - 4.3) * .7
    c = V.smin(c, V.oeuf(x, y, z, 0, 0, 4.4, .5, .5, .44), .15)
    if c < min(a, b): return c, V.BLANC
    return min(a, b), V.ROUGE


def _couronne():
    b = np.array([-2.3, 2.3, -2.3, 2.3, 5.0])
    fin, w, h = 2, 420, 560
    x0, y0 = -210, -440
    g = R.fabrique(couronne)(x0, y0, w * fin, h * fin, 1 / fin, 0, b, -.5)
    m, x, y, z, n = g[..., 0].astype(int) - 1, g[..., 1], g[..., 2], g[..., 3], g[..., 4:7]
    di = np.clip(n @ R.L.astype(np.float32), 0, 1) * (.4 + .6 * g[..., 7])
    di = .5 * di + .5 * (R.lisse(.06, .2, di) * .4 + R.lisse(.4, .6, di) * .35 + R.lisse(.75, .92, di) * .25)
    lum = .20 + .62 * di + .16 * (.5 + .5 * n[..., 2]) - .18 * g[..., 8] + .10 * (R.nappe(x, y, z, 7, 7, 7) - .5) + .07 * (R.nappe(x, y, z, 1.7, 1.7, 1.7) - .5)
    prof = (x + y) * .6125 + z * .5
    vu = m >= 0
    trait = np.zeros(m.shape, bool)
    for ax in (0, 1):
        saut = np.abs(np.diff(np.where(vu, prof, -9), axis=ax)) > .22
        trait |= np.pad(saut, [(0, 1), (0, 0)] if ax == 0 else [(0, 0), (0, 1)])
    trait = binary_dilation(trait, iterations=2) & vu
    lum = np.where(trait, .10, lum)
    r = lambda a: a.reshape(h, fin, w, fin).mean((1, 3))
    q = np.maximum(r(vu.astype(np.float32)), 1e-3)
    return r(np.where(vu, lum, 0)) / q, r(vu.astype(np.float32)), r((m == V.ROUGE).astype(np.float32)) > .5, (x0, y0)


def assis():
    """Le roi assis, tourné vers la gauche : clarté, transparence, et les parties à peindre. SOMMET pixels de ciel au-dessus."""
    im = np.asarray(Image.open(os.path.join(SOURCE, "decoupes/mon/_unitaires/etape_statue_colosse_6.png")).convert("RGBA"), np.float32)[:, ::-1] / 255
    c, a = im[..., :3], im[..., 3] > .5
    h, w = a.shape
    # Le sable et le blanc restés autour de la découpe : clairs et sans couleur.
    sat = c.max(-1) - c.min(-1)
    a &= ~((sat < .13) & (c.min(-1) > .55))
    a = binary_erosion(a, iterations=1)
    n, _ = label(a)
    a = n == np.bincount(n.ravel())[1:].argmax() + 1
    trou = masque((w, h), [(398, 938), (500, 890), (518, 815), (500, 800), (380, 930)]) & (c.min(-1) > .8)
    a = binary_fill_holes(a) & ~binary_dilation(trou, iterations=2)
    lum = np.clip((clarte(c) - .13) / .76, 0, 1)

    P = lambda *p: masque((w, h), *p)
    coiffe = P([(527, 65), (600, 22), (700, 0), (790, 20), (850, 70), (890, 130), (908, 200), (930, 290), (955, 380), (948, 398), (905, 428), (850, 458), (802, 505), (778, 562), (748, 622), (712, 654), (664, 648), (680, 590), (700, 500), (716, 458), (748, 392), (757, 325), (800, 292), (808, 240), (790, 212), (762, 215), (745, 200), (640, 172), (525, 158), (522, 330), (552, 390), (556, 560), (534, 612), (490, 596), (474, 540), (490, 392), (452, 325), (475, 250), (500, 150)])
    bandeau = P([(524, 155), (620, 163), (720, 182), (760, 205), (755, 232), (725, 250), (718, 226), (640, 200), (524, 192)], [(555, 62), (605, 62), (640, 20), (655, 28), (618, 88), (645, 105), (650, 135), (620, 148), (602, 180), (570, 178), (558, 140), (550, 110)])
    barbe = P([(556, 392), (626, 402), (606, 520), (592, 562), (535, 556), (528, 524), (556, 512)])
    collier = P([(606, 494), (702, 484), (682, 590), (668, 622), (610, 616), (545, 596), (556, 556), (592, 562)], [(782, 590), (780, 562), (804, 505), (852, 458), (905, 428), (940, 462), (880, 490), (830, 540)])
    ceinture = P([(498, 850), (560, 905), (640, 922), (720, 915), (800, 890), (806, 910), (740, 962), (640, 972), (560, 950), (500, 902)])
    pagne = P([(500, 902), (560, 950), (640, 972), (740, 962), (640, 1022), (560, 1040), (505, 1078), (512, 1096), (428, 1172), (322, 1132), (385, 1040), (348, 1028), (400, 940)], [(722, 1092), (900, 990), (920, 1005), (912, 1112), (640, 1268), (634, 1152)])
    trone = P([(882, 120), (1130, 260), (1130, 1550), (720, 1785), (532, 1692), (590, 1282), (642, 1266), (914, 1112), (925, 1000), (990, 900), (1004, 560), (944, 432), (958, 382)], [(150, 1110), (206, 1085), (222, 1560), (150, 1530)])
    socle = P([(0, 1690), (62, 1640), (60, 1560), (160, 1512), (225, 1562), (90, 1650), (85, 1700), (130, 1742), (180, 1725), (345, 1640), (400, 1640), (262, 1772), (275, 1812), (400, 1826), (440, 1770), (530, 1720), (720, 1782), (1124, 1540), (1344, 1540), (1344, 2009), (0, 2009)], [(348, 1190), (425, 1190), (410, 1640), (345, 1640)])
    parts = dict(coiffe=coiffe, bandeau=bandeau, barbe=barbe, collier=collier, ceinture=ceinture, pagne=pagne, trone=trone, socle=socle)

    # La couronne, posée sur le némès.
    H2 = h + SOMMET
    L2, A2 = np.zeros((H2, w), np.float32), np.zeros((H2, w), np.float32)
    L2[SOMMET:], A2[SOMMET:] = lum, a
    parts = {k: np.pad(v, ((SOMMET, 0), (0, 0))) for k, v in parts.items()}
    cl, ca, rouge, (x0, y0) = _couronne()
    # Milieu de la calotte ; le bord bas de la rouge suit la courbe du némès.
    cx, cy = 712, SOMMET + 62
    i, j = cx + x0, cy + y0
    zone = (slice(j, j + ca.shape[0]), slice(i, i + ca.shape[1]))
    # Le cobra se dresse devant la couronne.
    cobra = np.pad(P([(552, 66), (575, 60), (605, 64), (614, 100), (645, 105), (650, 135), (620, 148), (602, 182), (570, 180), (556, 140), (548, 110)]), ((SOMMET, 0), (0, 0)))
    ca = np.where(cobra[zone], 0, ca)
    L2[zone] = L2[zone] * (1 - ca) + cl * ca
    A2[zone] = np.maximum(A2[zone], ca)
    haut = ca > .5
    for k in parts: parts[k][zone] &= ~haut
    parts["rouge"] = np.zeros((H2, w), bool); parts["rouge"][zone] = haut & rouge
    parts["blanche"] = np.zeros((H2, w), bool); parts["blanche"][zone] = haut & ~rouge
    famille(L2, A2, parts)
    return L2, A2, parts


def famille(lum, a, parts):
    """La reine et les enfants du roi, contre ses jambes ; jamais plus hauts que les genoux."""
    @njit(fastmath=True)
    def scene(x, y, z, e):
        return V.debout(x, y, z, 3.0 if e == 1 else 4.4, 1 if e == 1 else 0)
    tr = R.fabrique(scene)
    fin, w, h = 2, 220, 460
    toutes = np.zeros(a.shape, bool)
    for e, (px, py) in ((0, (176, 1618)), (1, (382, 1700)), (0, (652, 1800))):
        g = tr(-110, -400, w * fin, h * fin, 1 / fin, e, np.array([-1.0, 1.0, -1.0, 1.0, 5.5]), 0.0)
        m, n = g[..., 0].astype(int) - 1, g[..., 4:7]
        vu = m >= 0
        di = np.clip(n @ R.L.astype(np.float32), 0, 1) * (.4 + .6 * g[..., 7])
        l = .22 + .58 * di + .14 * (.5 + .5 * n[..., 2]) - .2 * g[..., 8] + .1 * (R.nappe(g[..., 1], g[..., 2], g[..., 3], 7, 7, 7) - .5)
        bord = vu & ~binary_erosion(vu, iterations=4)
        l = np.where(bord, .10, l)
        r = lambda q: q.reshape(h, fin, w, fin).mean((1, 3))
        q = r(vu.astype(np.float32))
        l = r(np.where(vu, l, 0)) / np.maximum(q, 1e-3)
        j, i = py - 400 + SOMMET, px - 110
        s = (slice(max(j, 0), j + h), slice(max(i, 0), i + w))
        l, q = l[max(-j, 0):, max(-i, 0):], q[max(-j, 0):, max(-i, 0):]
        lum[s] = lum[s] * (1 - q) + l * q
        a[s] = np.maximum(a[s], q)
        toutes[s] |= q > .5
    for k in parts: parts[k] &= ~toutes
    parts["famille"] = toutes


def casse(lum, a, parts):
    """Le deuxième colosse d'Abou Simbel après la secousse : le buste est tombé, il reste le trône, les jambes et un pan du dossier."""
    h, w = a.shape
    y, x = np.mgrid[0:h, 0:w].astype(np.float32)
    y -= SOMMET
    dent = 26 * np.sin(x * .031) + 14 * np.sin(x * .083 + 1) + 7 * np.sin(x * .21)
    ligne = np.where(x < 1003, 868 + dent * .8 + .05 * (x - 500), 640 + dent * 1.5 - .4 * (x - 1003))
    garde = y > ligne
    # La pierre fraîche de la cassure, claire, en facettes.
    fond_ = gaussian_filter(np.random.default_rng(4).standard_normal((h, w)).astype(np.float32), 5)
    fond_ = np.round(fond_ / fond_.std() * 1.5) / 1.5
    frais = garde & (y < ligne + np.where((x > 500) & (x < 1000), 62, 20))
    lum = np.where(frais, np.clip(.74 + .07 * fond_, .4, .95), lum)
    lum = np.where(garde & (y < ligne + 4), .2, lum)
    for k in parts: parts[k] &= ~frais
    return lum, a * garde


def habille(lum, parts, tons, peint=0.0):
    """La statue dans sa pierre ; peint = force des couleurs, zéro pour la pierre nue."""
    c = pierre(lum, tons)
    if peint <= 0: return c
    reste = np.ones(lum.shape, bool)
    # Les couleurs gardent le modelé : on multiplie la teinte par la clarté.
    ton = np.clip(.42 + .78 * lum, 0, 1.12)[..., None]
    def met(ou, h, f=1.0):
        nonlocal c, reste
        k = f * peint
        c = np.where(ou[..., None], c * (1 - k) + H(h) * ton * k, c)
        reste &= ~ou
    # Les raies suivent celles qui sont gravées : on lisse le long du trait, on compare en travers.
    raie = gaussian_filter(lum, (1.2, 5)) < gaussian_filter(lum, (9, 5)) + .01
    n = parts["coiffe"] & ~parts["bandeau"]
    met(n & ~raie, "ecb93f"); met(n & raie, "2c6f9c")
    met(parts["bandeau"], "f0b52c"); met(parts["barbe"], "33506f")
    raies = parts["collier"]
    met(raies & ~raie, "e7b440"); met(raies & raie, "2f7f8f")
    met(parts["ceinture"], "e6ae35"); met(parts["pagne"], "f7edd6")
    met(parts["rouge"], "b83e26"); met(parts["blanche"], "faf2de")
    met(parts["famille"], "e2a673", .7)
    met(parts["trone"], "f0dcb0", .35); met(parts["socle"], "e8cb95", .3)
    met(reste, "b9653c", .8)
    return c


def statue(nom, k, rose=False):
    """Une statue des planches de Guillaume (N08, N09), agrandie k fois sans escaliers ni liseré magenta : couleur (ou clarté si « rose »), transparence."""
    im = np.asarray(Image.open(os.path.join(SOURCE, "decoupes/statues", nom + ".png")).convert("RGBA"), np.float32) / 255
    a = im[..., 3] > .5
    # Le bord garde un peu du fond : on y remet la couleur de l'intérieur, assombrie comme le trait du dessin.
    i = distance_transform_edt(~binary_erosion(a, iterations=2), return_distances=False, return_indices=True)
    c = np.where((a & binary_erosion(a, iterations=1))[..., None], im[..., :3], im[..., :3][i[0], i[1]] * .55)
    # La pierre des planches est toujours plus jaune que mauve, sauf là où le fond a déteint.
    i = distance_transform_edt((c[..., 2] > c[..., 1] - .01) | ~a, return_distances=False, return_indices=True) if not rose else i
    c = c[i[0], i[1]] if not rose else c
    t = (round(a.shape[1] * k), round(a.shape[0] * k))
    grand = lambda q, m: np.asarray(Image.fromarray(q.astype(np.float32)).resize(t, m))
    c = np.stack([grand(c[..., n], Image.BICUBIC) for n in range(3)], -1)
    flou = gaussian_filter(c, (k * .7, k * .7, 0))
    c = np.clip(c + .8 * (c - flou), 0, 1)                      # le trait reste net malgré l'agrandissement
    a = np.clip((gaussian_filter(grand(a, Image.BICUBIC), k * .45) - .38) / .24, 0, 1)
    return (np.clip((clarte(c) - .20) / .74, 0, 1) if rose else c), a


ROI = (71, 262)             # entre les pieds du roi en marche, sur la planche


def debout(socle=False):
    """Le roi en marche, tourné vers la gauche : clarté, transparence, milieu des pieds au sol. Trois fois la taille de la planche."""
    lum, a = statue("roi_marchant_g", 3, True)
    if not socle:
        h, w = a.shape
        pieds = masque((w, h), [(0, 0), (w, 0), (w, 700), (300, 720), (262, 757), (222, 757), (212, 742), (206, 790), (190, 826), (118, 830), (110, 800), (150, 745), (168, 700), (168, 600), (0, 600)])
        a = a * pieds
    return lum, a, (ROI[0] * 3, ROI[1] * 3)


if __name__ == "__main__":
    l, a, p = assis()
    for nom, t, k in (("nord", GRANODIORITE, 0), ("gres", GRES, 0), ("peint", GRES, .8), ("rose", GRANIT, 0)):
        c = habille(l, p, t, k) * a[..., None] + H("caa468") * (1 - a[..., None])
        Image.fromarray((np.clip(c, 0, 1) * 255).astype(np.uint8)).resize((672, 1204), 1).save(f"/tmp/col/{nom}.png")
    l, a, _ = debout()
    c = pierre(l, GRANIT) * a[..., None] + H("caa468") * (1 - a[..., None])
    Image.fromarray((np.clip(c, 0, 1) * 255).astype(np.uint8)).save("/tmp/col/debout.png")
