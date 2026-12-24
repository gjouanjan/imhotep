"""La statue de Khéphren que l'on tire jusqu'au sanctuaire : roi assis en diorite sombre, sur son traîneau de bois.
D'après la statue du musée du Caire (temple de la vallée), simplifiée. Écrit game/assets/sphinx/roi.webp et sa place dans plan.json."""
import json
import os
import sys
import numpy as np
from numba import njit
from PIL import Image

ICI = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(ICI, "..", "abou_simbel"))
import objets as O
import generer as G
sys.path.insert(1, ICI)
import statue as S
from volumes import F, boite, os_, oeuf, smin

T = 0.092     # la tête du Sphinx, à l'échelle d'une statue de 2,60 m


@njit(**F)
def roi(x, y, z):
    """Khéphren assis, tourné vers +x, les pieds en z = 0 ; la tête est celle du Sphinx."""
    v = abs(y)
    d = min(boite(x, v, z, -0.45, 0, 0.42, 0.55, 0.52, 0.42, 0.03), boite(x, v, z, 0.55, 0, 0.05, 0.62, 0.5, 0.06, 0.02))
    d = min(d, boite(x, v, z, -0.92, 0, 1.15, 0.1, 0.34, 0.8, 0.05))                     # pilier du dos
    c = min(os_(x, v, z, -0.35, 0.21, 0.98, 0.46, 0.21, 0.95, 0.2, 0.17), os_(x, v, z, 0.47, 0.21, 0.92, 0.45, 0.21, 0.2, 0.165, 0.11))
    c = min(c, boite(x, v, z, 0.66, 0.21, 0.16, 0.27, 0.1, 0.07, 0.05))
    b = smin(oeuf(x, v, z, -0.42, 0, 1.25, 0.27, 0.34, 0.42), oeuf(x, v, z, -0.42, 0, 1.68, 0.27, 0.47, 0.3), 0.15)
    b = smin(b, os_(x, v, z, -0.42, 0.36, 1.84, -0.42, 0.47, 1.78, 0.13, 0.13), 0.12)    # épaules
    b = smin(b, os_(x, v, z, -0.42, 0.5, 1.76, -0.32, 0.5, 1.22, 0.12, 0.1), 0.05)
    b = min(b, os_(x, v, z, -0.32, 0.5, 1.22, 0.3, 0.27, 1.2, 0.1, 0.075))
    d = min(d, min(c, b))
    t, _ = S.buste((x + 0.62) / T + 9.6, y / T, (z - 1.72) / T + 12.2, False, 1.84, 1.84)
    return min(d, t * T * 0.8)


@njit(**F)
def scene(x, y, z, etat):
    """etat 0 : le traîneau est dans le sens de x ; 1 : dans celui de y ; + 2 : la statue seule, pour la détourer."""
    u, v = (x, abs(y)) if etat % 2 == 0 else (y, abs(x))
    d, m = min(boite(u, v, z, 0, 0.5, 0.12, 1.5, 0.09, 0.12, 0.03), boite(u, v, z, 0, 0, 0.29, 1.25, 0.66, 0.06, 0.02)), O.PORTE_BOIS
    if etat > 1:
        d = 99.0
    a = roi(x, y, z - 0.36)
    if a < d:
        d, m = a, O.PEAU
    return d * 0.8, m


if __name__ == "__main__":
    sortie = os.path.join(ICI, "..", "..", "game", "assets", "sphinx")
    images = []
    cadre = np.array([-1.7, 1.7, -1.7, 1.7, 3.6])
    for etat in (0, 1):
        im, pied, pas = G.objet(scene, etat, cadre, 1.0, 2, True)
        seul, _, _ = G.objet(scene, etat + 2, cadre, 1.0, 2, True)
        c = im[..., :3].astype(float)
        lum = c.mean(2, keepdims=True) / 255
        # Diorite sombre, veinée de clair et polie : la lumière y fait des reflets.
        diorite = np.clip(np.array([74, 82, 80]) * (0.25 + 2.1 * lum) + 150 * np.clip(lum - 0.5, 0, 1), 0, 255)
        f = seul[..., 3:].astype(float) / 255
        im[..., :3] = (diorite * f + c * (1 - f)).astype(np.uint8)
        images.append((im, pied, pas))
    w, h = images[0][0].shape[1], images[0][0].shape[0]
    Image.fromarray(np.hstack([i[0] for i in images])).save(os.path.join(sortie, "roi.webp"), quality=92, method=4)
    chemin = os.path.join(sortie, "plan.json")
    plan = json.load(open(chemin))
    for k, (im, pied, pas) in enumerate(images):
        plan[f"roi_{'xy'[k]}"] = [k * w, 0, w, h, round(pied[0], 1), round(pied[1], 1), pas]
    json.dump(plan, open(chemin, "w"), indent=1)
    Image.fromarray(np.hstack([i[0] for i in images])).resize((w * 4, h * 2)).save("/tmp/sx/roi.png")
