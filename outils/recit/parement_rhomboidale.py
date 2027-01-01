"""La planche P242 montre la pyramide rhomboïdale telle qu'on la voit aujourd'hui, le parement arraché. Le jour des funérailles, elle est neuve :
ce script lui rend son parement lisse, à l'aquarelle, sans toucher au ciel, au sable ni au cortège.
Usage : python3 parement_rhomboidale.py P242.png SORTIE.png
"""
import sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

im = Image.open(sys.argv[1]).convert("RGB"); O = np.array((800, 120)); K = 2; r = np.random.default_rng(7)
SOMMET, COUDE_G, COUDE_D, ARETE = (861, 31), (350, 364), (1368, 374), (946, 380)
PIED = [(60, 651), (100, 648), (155, 645), (185, 647), (240, 661), (300, 652), (365, 643), (400, 650), (460, 663), (490, 665), (530, 655), (590, 645), (640, 650), (715, 649), (760, 661), (800, 667), (850, 668), (880, 660), (930, 653), (970, 655), (1028, 671)]
PIED2 = [(1028, 671), (1070, 660), (1095, 660), (1115, 666), (1180, 658), (1240, 660), (1275, 645), (1310, 632), (1350, 632), (1400, 640), (1440, 637), (1520, 645), (1560, 640), (1618, 640)]
GAUCHE, DROITE = [SOMMET, COUDE_G] + PIED + [ARETE], [SOMMET, ARETE] + PIED2 + [COUDE_D]
def pts(l, k=1): return [tuple((np.array(p) + O) * k) for p in l]
def masque(l):
    m = Image.new("L", (im.width * K, im.height * K)); ImageDraw.Draw(m).polygon(pts(l, K), fill=255)
    return np.asarray(m.resize(im.size, Image.LANCZOS), np.float32)[..., None] / 255
def lavis(echelle, force):
    b = Image.fromarray((r.random((im.height // echelle + 2, im.width // echelle + 2)) * 255).astype("uint8")).resize(im.size, Image.BICUBIC)
    return (np.asarray(b, np.float32) / 255 - 0.5)[..., None] * force
a = np.asarray(im, np.float32); haut = ((np.arange(im.height)[:, None, None] - 150) / 640).clip(0, 1)
grain = lavis(170, 13) + lavis(60, 13) + lavis(9, 4) + lavis(2, 7); chaud = np.array((1, 1.02, 1.12))
neuf = a.copy()
for forme, clair, bas in ((GAUCHE, (249, 236, 212), (243, 226, 196)), (DROITE, (205, 184, 158), (190, 168, 141))):
    m = masque(forme); ton = np.array(clair) * (1 - haut) + np.array(bas) * haut + grain * chaud
    neuf = neuf * (1 - m) + ton * m
# Les restes de gradins qui débordaient de la silhouette : le ciel et les dunes lointaines, repris juste à côté.
out = Image.fromarray(neuf.clip(0, 255).astype("uint8")); vieux = Image.new("L", im.size); d = ImageDraw.Draw(vieux)
sil = [COUDE_G, SOMMET, COUDE_D]
d.line(pts([PIED[0]] + sil + [PIED2[-1]]), fill=255, width=46); dehors = np.asarray(vieux.filter(ImageFilter.GaussianBlur(2)), np.float32)[..., None] / 255
dehors *= 1 - np.maximum(masque(GAUCHE), masque(DROITE)); dehors[O[1] + 628:] = 0
n = np.asarray(out, np.float32); loin = np.zeros_like(n); moitie = O[0] + 861
loin[:, :moitie] = np.roll(n, 62, 1)[:, :moitie]; loin[:, moitie:] = np.roll(n, -62, 1)[:, moitie:]
out = Image.fromarray((n * (1 - dehors) + loin * dehors).clip(0, 255).astype("uint8"))
# L'encre : les arêtes, et quelques joints à peine visibles.
t = Image.new("RGBA", (im.width * K, im.height * K)); d = ImageDraw.Draw(t); encre = (70, 50, 34)
def trait(l, large, alpha):
    p = []
    for q, s in zip(l, l[1:]):
        for u in np.linspace(0, 1, 40): p.append(((np.array(q) * (1 - u) + np.array(s) * u) + O + r.normal(0, 0.35, 2)) * K)
    d.line([tuple(x) for x in p], fill=encre + (alpha,), width=large, joint="curve")
trait([PIED[0], COUDE_G, SOMMET, COUDE_D, PIED2[-1]], 5, 235); trait([SOMMET, ARETE, PIED2[0]], 3, 150); trait([COUDE_G, ARETE, COUDE_D], 2, 90); trait(PIED, 4, 200); trait(PIED2, 4, 170)
def bord(y, l): ys = [p[1] for p in l]; return float(np.interp(y, ys, [p[0] for p in l]))
for y in np.arange(62, 640, 17.0):
    for g, dr, al in (([SOMMET, COUDE_G, PIED[0]], [SOMMET, ARETE, PIED2[0]], 42), ([SOMMET, ARETE, PIED2[0]], [SOMMET, COUDE_D, PIED2[-1]], 50)):
        x0, x1 = bord(y, g), bord(y, dr); x = x0 + 6
        while x < x1 - 12:
            l = r.uniform(18, 110)
            if r.random() < 0.42: d.line([tuple((np.array((x, y + r.normal(0, .5))) + O) * K), tuple((np.array((min(x + l, x1 - 5), y + r.normal(0, .5))) + O) * K)], fill=encre + (al,), width=2)
            x += l + r.uniform(8, 60)
out.paste(t.resize(im.size, Image.LANCZOS), (0, 0), t.resize(im.size, Image.LANCZOS)); out.save(sys.argv[2])
