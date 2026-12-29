"""Rend les images du Ramesséum dans game/assets/ramesseum : python3 outils/ramesseum/generer.py [essai] [noms...]

Tout vient des outils de Louxor : mêmes volumes de pylône à d'autres mesures, mêmes dessins, même lumière. Les statues et les piliers sont tirés de
la bible graphique de Guillaume, qui reste dans le dépôt privé (variable IMHOTEP_IMAGES). « essai » : petites images dans /tmp/rm.
"""
import importlib.util
import json
import os
import sys
import numpy as np
from scipy.ndimage import binary_dilation, binary_fill_holes, gaussian_filter

ICI = os.path.dirname(os.path.abspath(__file__))
_s = importlib.util.spec_from_file_location("louxor_generer", os.path.join(ICI, "..", "louxor", "generer.py"))
L = importlib.util.module_from_spec(_s)
_s.loader.exec_module(L)
B, H, V, K, ESSAI = L.B, L.H, L.V, L.K, L.ESSAI
L.SORTIE = SORTIE = "/tmp/rm" if ESSAI else os.path.join(ICI, "..", "..", "game", "assets", "ramesseum")


def premier():
    """Soixante-neuf mètres quarante sur vingt-deux : la bataille de Qadech, qui couvre vraiment ce pylône-là."""
    m = dict(demi=34.7, epais=10.0, sommet=22.0, linteau=13.6, passage=10.8, mats=(11.0, 26.0), rainure=16.0)
    L.pylone("pylone", V.tours(**m), sujets={"qadech": L.facade.qadech}, **m)


def second():
    """Le fond de la première cour : plus bas, plus mince, sans mâts. Deux registres d'offrandes, pris en haut de la planche."""
    m = dict(demi=29.0, epais=5.0, sommet=16.0, linteau=10.4, passage=7.8, mats=(), rainure=0.0)
    L.pylone("second", V.tours(**m), sujets={"offrande": L.facade.offrande}, bas=7.6, tout=23.8, **m)


def geant():
    """« Soleil des princes » : seize mètres avec la couronne, en granit rose, un reste d'or au bandeau."""
    pas, k = (3.0 if ESSAI else 1.25), .60 * 16 / 14
    lum, a, parts = B.assis()
    lum = np.where((parts["rouge"] | parts["blanche"]) & (lum > .15), lum + .06, lum)
    c = B.habille(lum, parts, B.GRANIT, 0)
    for ou, h, f in (("bandeau", 'e0aa45', .6), ("collier", 'd9a441', .22), ("ceinture", 'd9a441', .3)):
        c = np.where(parts[ou][..., None], c * (1 - f) + H(h) * (.42 + .78 * lum)[..., None] * f, c)
    c, a = L.reechantillonne(c, a, k / pas)
    L.ecrit("geant", c, a, a, -B.PIED[0] * k, -(B.PIED[1] + B.SOMMET) * k, pas)


def planche(nom, k, garde=None):
    """Une statue de la bible, agrandie ; « garde » : le polygone à conserver, en pixels de la planche."""
    c, a = B.statue("../bible/statues/" + nom, k)
    if garde:
        t = (a.shape[1] * 2, a.shape[0] * 2)
        a = a * np.asarray(L.Image.fromarray(B.masque(t, [(x * k * 2, y * k * 2) for x, y in garde]).astype(np.uint8) * 255).resize((a.shape[1], a.shape[0]), 1), np.float32) / 255
    return c, a


def touy():
    """La mère du roi, neuf mètres. La planche la montre à côté de Ramsès : on ne garde que sa moitié du groupe, coupée d'équerre."""
    pas = 3.0 if ESSAI else 1.5
    # Du dossier au socle, la planche fait 210 pixels de haut pour neuf mètres.
    k = 3.3
    coupe = [(q[0] / 4, q[1] / 4) for q in ((370, 1344), (370, 1103), (490, 1044), (490, 772), (505, 750), (531, 752), (536, 722), (572, 684), (600, 640), (616, 596), (620, 560), (640, 470), (640, 140), (640, 0), (1024, 0), (1024, 1344))]
    c, a = planche("couple_royal_assis", k / pas, coupe)
    c = B.pierre(np.clip((B.clarte(c) - .16) / .60, 0, 1), B.GRANIT)
    # Milieu de la dalle, au sol.
    px, py = (370 + 1010) / 8 * k, 1165 / 4 * k
    L.ecrit("touy", c, a, a, -px, -py, pas)


def osiride():
    """Le pilier osiriaque de la planche : le roi en Osiris contre son pilier, huit mètres soixante-dix sous l'architrave."""
    pas, k = (3.0 if ESSAI else 1.5), 2.5
    c, a = planche("pilier_osiriaque", k / pas)
    L.ecrit("osiride", c, a, a, -68 * k, -302 * k, pas)


if __name__ == "__main__":
    choix = [n for n in sys.argv[1:] if n != "essai"]
    for nom, f in (("pylone", premier), ("second", second), ("geant", geant), ("touy", touy), ("osiride", osiride)):
        if not choix or nom in choix: f()
    chemin = os.path.join(SORTIE, "plan.json")
    if os.path.exists(chemin): L.plan = {**json.load(open(chemin)), **L.plan}
    json.dump(L.plan, open(chemin, "w"), indent=1)
