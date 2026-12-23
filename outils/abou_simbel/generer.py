"""Rend toutes les images d'Abou Simbel dans game/assets/abou_simbel : python3 outils/abou_simbel/generer.py [façade|objets]

Façade : la couleur dans RVB, l'altitude dans la transparence (0 = rien, sinon 1 + 6 par mètre). Le jeu choisit, point par point, entre la roche
en place, le dégrossi, le sculpté et le peint d'après l'avancement de chaque colonne (shaders/falaise.gdshader). Il faut numpy, numba et Pillow.
"""
import json
import os
import sys
import numpy as np
from PIL import Image
import objets as O
import rendu as R
import volumes as V

ICI = os.path.dirname(os.path.abspath(__file__))
SORTIE = os.path.join(ICI, "..", "..", "game", "assets", "abou_simbel")
PRES = np.array([-20.6, 22.6, -3.0, 17.5, 41.0])
LOIN = np.array([-150.0, 118.0, -110.0, 34.0, 44.0])
BRISE = np.array([-11.5, -1.5, -2.0, 17.5, 23.0])
plan = {}


def cadre(b):
    c = [R.ecran(x, y, z) for x in b[:2] for y in b[2:4] for z in (0, b[4])]
    return min(p[0] for p in c), min(p[1] for p in c), max(p[0] for p in c), max(p[1] for p in c)


def altitude(nom, tr, boite, pas, etat, taille, peint=False, dans=None, fin=1):
    x0, y0, x1, y1 = cadre(dans if dans is not None else boite)
    w, h = int((x1 - x0) / pas), int((y1 - y0) / pas)
    # fin : autant de rayons de plus dans chaque sens, puis moyenne ; l'altitude garde le point le plus haut, on ne moyenne pas un relief.
    g = tr(x0, y0, w * fin, h * fin, pas / fin, etat, boite, 0.0)
    c, vu = R.couleur(g, taille, peint, pas=pas / fin)
    a = np.where(vu, np.clip(1 + g[..., 3] * 6, 1, 255), 0)
    if fin > 1:
        poids = vu.reshape(h, fin, w, fin, 1).sum((1, 3))
        c = (c * vu[..., None]).reshape(h, fin, w, fin, 3).sum((1, 3)) / np.maximum(poids, 1)
        a = a.reshape(h, fin, w, fin).max((1, 3))
    Image.fromarray(np.dstack([c * 255, a]).round().astype(np.uint8)).save(os.path.join(SORTIE, nom + ".webp"), quality=88, alpha_quality=100, method=4)
    plan[nom] = [round(x0, 1), round(y0, 1), w, h, pas]
    print(nom, w, h, os.path.getsize(os.path.join(SORTIE, nom + ".webp")) // 1024, "Ko", flush=True)


def objet(scene, etat, boite, pas, taille=2, peint=True, fin=2):
    """Un objet isolé, détouré, avec son point d'appui (0, 0, 0)."""
    tr = R.fabrique(scene)
    x0, y0, x1, y1 = cadre(boite)
    w, h = int((x1 - x0) / pas), int((y1 - y0) / pas)
    g = tr(x0, y0, w * fin, h * fin, pas / fin, etat, boite, 0.0)
    c, vu = R.couleur(g, taille, peint, centres=None, pas=pas / fin)
    im = np.dstack([c * vu[..., None], vu]).reshape(h, fin, w, fin, 4).mean((1, 3))
    im[..., :3] /= np.maximum(im[..., 3:], 1e-3)
    return (np.clip(im, 0, 1) * 255).round().astype(np.uint8), (-x0 / pas, -y0 / pas), pas


def facade():
    tr = R.fabrique(V.monde)
    altitude("loin", tr, LOIN, 8.0, 0, 0, fin=2)
    altitude("brut", tr, PRES, 2.0, 0, 0)
    altitude("degrossi", tr, PRES, 2.0, 1, 1)
    altitude("sculpte", tr, PRES, 2.0, 2, 2)
    altitude("peint", tr, PRES, 2.0, 2, 2, True)
    altitude("sculpte_brise", tr, PRES, 2.0, 3, 2, dans=BRISE)
    altitude("peint_brise", tr, PRES, 2.0, 3, 2, True, dans=BRISE)


def objets():
    pil = np.array([-3.0, 3.0, -3.0, 3.0, 9.1])
    pieces = {}
    for nom, e in (("vers", 10), ("dos", 0)):
        pieces[f"pilier_{nom}_brut"] = objet(O.pilier, e, pil, 1.25, 1, False)
        pieces[f"pilier_{nom}_taille"] = objet(O.pilier, e + 1, pil, 1.25, 2, False)
        pieces[f"pilier_{nom}_peint"] = objet(O.pilier, e + 1, pil, 1.25, 2, True)
    san = np.array([-2.7, 2.7, -0.3, 1.5, 3.0])
    pieces["dieux_brut"] = objet(O.sanctuaire, 0, san, 1.0, 1, False)
    pieces["dieux_taille"] = objet(O.sanctuaire, 1, san, 1.0, 2, False)
    pieces["dieux_peint"] = objet(O.sanctuaire, 1, san, 1.0, 2, True)
    bar = np.array([-2.1, 2.1, -2.1, 2.1, 1.9])
    pieces["barque_x"] = objet(O.barque, 0, bar, 1.0)
    pieces["barque_y"] = objet(O.barque, 1, bar, 1.0)
    x = y = haut = 0
    pose, W = [], 2048
    for nom, (im, ancre, pas) in sorted(pieces.items(), key=lambda p: -p[1][0].shape[0]):
        l, r = np.where(im[..., 3].any(0))[0][[0, -1]]; t, b = np.where(im[..., 3].any(1))[0][[0, -1]]
        im = im[t:b + 1, l:r + 1]
        h, w = im.shape[:2]
        if x + w + 2 > W:
            x, y, haut = 0, y + haut + 2, 0
        pose.append((im, x, y)); plan[nom] = [x, y, w, h, round(ancre[0] - l, 1), round(ancre[1] - t, 1), pas]
        x += w + 2; haut = max(haut, h)
    page = np.zeros((y + haut, W, 4), np.uint8)
    for im, x, y in pose:
        page[y:y + im.shape[0], x:x + im.shape[1]] = im
    Image.fromarray(page).save(os.path.join(SORTIE, "objets.webp"), quality=92, alpha_quality=100, method=4)
    print("objets", page.shape, os.path.getsize(os.path.join(SORTIE, "objets.webp")) // 1024, "Ko")


if __name__ == "__main__":
    os.makedirs(SORTIE, exist_ok=True)
    chemin = os.path.join(SORTIE, "plan.json")
    if os.path.exists(chemin):
        plan = json.load(open(chemin))
    quoi = sys.argv[1:] or ["facade", "objets"]
    if "facade" in quoi:
        facade()
    if "objets" in quoi:
        objets()
    json.dump(plan, open(chemin, "w"), indent=1)
