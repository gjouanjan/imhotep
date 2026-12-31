"""Le traîneau funéraire du roi, vu comme dans le jeu (axonométrie 2:1). Usage : python3 funerailles3d.py SORTIE.webp
Neuf pixels d'image pour un pixel de jeu au grossissement 1 ; il va vers l'ouest. Pas de cercueil doré : ils viendront plus de mille ans après Djéser.
"""
import math, os, sys
import bpy
from PIL import Image
import enceinte3d as e, tableaux3d as t

K = 9
e.PX = 128 / (10 * math.sqrt(2)) * K; e.COTE = 520; e.VISE = 0.6


def traineau(_):
    bois = t.mat("bois", (0.40, 0.22, 0.11), bosse=0.4, grain=18, usure=0.35); lin = t.mat("lin", (0.92, 0.86, 0.72), bosse=0.25, grain=60, usure=0.08)
    bande = t.mat("bande", (0.70, 0.30, 0.16), bosse=0.2, grain=40); natte = t.mat("natte", (0.62, 0.46, 0.22), bosse=0.8, grain=50); corde = t.mat("corde", (0.50, 0.36, 0.20), bosse=0.6, grain=60)
    for y in (-0.48, 0.48):
        t.boite(-1.35, y - 0.07, 0, 1.4, y + 0.07, 0.17, bois, 0.03)
        t.boite(-1.68, y - 0.07, 0.05, -1.22, y + 0.07, 0.21, bois, 0.03, (0, 0.55, 0))
    for x in (-1.0, -0.35, 0.35, 1.0): t.boite(x - 0.07, -0.58, 0.17, x + 0.07, 0.58, 0.27, bois, 0.02)
    # Le lit funéraire, sa natte, et le corps enveloppé de lin.
    for x in (-0.98, 0.98):
        for y in (-0.36, 0.36): t.boite(x - 0.05, y - 0.05, 0.27, x + 0.05, y + 0.05, 0.78, bois, 0.015)
    t.boite(-1.1, -0.42, 0.62, 1.1, 0.42, 0.72, bois, 0.02); t.boite(-1.04, -0.38, 0.72, 1.04, 0.38, 0.76, natte, 0.01)
    t.boite(1.06, -0.42, 0.62, 1.12, 0.42, 1.15, bois, 0.02)
    m = t.momie(lin, bande, True); m.location = (0.92, 0, 0.92)
    t.rondin(-1.9, -1.3, 0, 0.2, 0.03, corde)


if __name__ == "__main__":
    brut = "/tmp/bl/traineau_roi.png"; e.image(brut, traineau)
    im = Image.open(brut).convert("RGBA"); box = im.getchannel("A").point(lambda a: 255 * (a > 3)).getbbox(); im.crop(box).save(sys.argv[1], quality=92, method=6)
    print("milieu du sol dans l'image :", round(im.width / 2 - box[0], 1), round(im.height / 2 + e.VISE * math.cos(math.radians(30)) * e.PX - box[1], 1))
