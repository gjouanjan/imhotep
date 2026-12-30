"""Le Sphinx d'aujourd'hui, à partir de l'image sculptée du jeu : nez, cobra et bas du némès perdus, couches tendres du corps creusées par le
vent, pattes et flancs rhabillés de petites pierres par les restaurateurs. L'altitude (transparence) ne change pas : l'ombreur s'en sert.
Usage : python3 outils/sphinx/aujourdhui.py   (demande numpy, Pillow et opencv-python-headless)
"""
import json, os
import cv2
import numpy as np
from PIL import Image

ICI = os.path.join(os.path.dirname(__file__), "../../game/assets/sphinx/")
image = np.array(Image.open(ICI + "sculpte.webp").convert("RGBA"))
x0, y0, large, haut, pas = json.load(open(ICI + "plan.json"))["sculpte"]
rgb, alpha = image[..., :3].copy(), image[..., 3].astype(np.float32)
tete = np.array(Image.open(ICI + "peint.webp"))[..., 3] >= 128  # seule l'image peinte marque la tête
z = alpha.copy()
z = np.where(z < 0.5, 0, (z - 1) / 5)
H, W = alpha.shape
rng = np.random.default_rng(5)


def bruit(px, py):
    """Nuages lisses entre 0 et 1, de cette taille en pixels."""
    n = rng.random((H // py + 3, W // px + 3)).astype(np.float32)
    return cv2.resize(n, (W + 2 * px, H + 2 * py), interpolation=cv2.INTER_CUBIC)[:H, :W].clip(0, 1)


def zone(points, flou=0):
    """Points relevés sur un agrandissement deux fois du visage, coin (1300, 770)."""
    m = np.zeros((H, W), np.uint8)
    cv2.fillPoly(m, [(np.array(points) / 2 + (1300, 770)).astype(np.int32)], 255)
    return cv2.GaussianBlur(m, (0, 0), flou) if flou else m


# Ce qui est tombé : le cobra, le nez, les pans du némès sur la poitrine.
cobra = zone([(600, 240), (690, 130), (800, 125), (850, 230), (840, 330), (815, 400), (700, 400), (600, 335)])
nez = zone([(765, 440), (815, 470), (852, 590), (862, 640), (845, 685), (740, 690), (728, 630), (760, 560)])
pans = zone([(330, 985), (440, 960), (590, 985), (680, 1320), (560, 1350), (470, 1330), (395, 1160)]) | zone([(845, 960), (930, 985), (1040, 960), (1050, 1130), (1000, 1210), (935, 1235), (880, 1110)])
# Le modèle a posé des ombres d'échafaudage nettes : elles n'ont plus lieu d'être.
rgb = cv2.inpaint(rgb, cv2.dilate(cobra | nez | pans, np.ones((5, 5), np.uint8)), 9, cv2.INPAINT_TELEA)
c = rgb.astype(np.float32) / 255

# Le némès et le visage s'effacent : les traits du dessin perdent la moitié de leur force.
doux = cv2.GaussianBlur(c, (0, 0), 16)
fond = np.maximum(doux, 0.62 * np.array([1.0, 0.84, 0.60]))
c = np.where(tete[..., None], fond + (c - fond) * np.where(c < fond, 0.62, 0.9), c)
# La grande faille est bouchée au ciment depuis longtemps : le trait noir devient un joint pâle.
lisse = cv2.medianBlur((c.clip(0, 1) * 255).astype(np.uint8), 31).astype(np.float32) / 255
trait = (~tete & (c.mean(-1) < lisse.mean(-1) * 0.62) & (z > 2.4)).astype(np.uint8)
c = np.where(cv2.dilate(trait, np.ones((5, 5), np.uint8))[..., None] > 0, lisse * 1.06, c)
# L'altitude est rangée par pas de vingt centimètres : lissée, les couches ne font plus d'escalier.
plein = (z > 0.35).astype(np.float32)
z = np.where(z > 0.35, cv2.GaussianBlur((z * plein).astype(np.float32), (0, 0), 5) / np.maximum(cv2.GaussianBlur(plein, (0, 0), 5), 0.3), z)

# Place de chaque point sur la statue, en mètres (x vers l'est, y vers le sud), comme dans sphinx.gdshader.
px = x0 + (np.arange(W) + 0.5)[None, :] * pas
py = y0 + (np.arange(H) + 0.5)[:, None] * pas
x = (px / 64 + (py + z * 78.4) / 32) / 2
y = x - px / 64
corps = (z > 0.35) & (np.abs(y) < 11.2) & (x > -37.5) & (x < 38) & ~tete

# Couches tendres et dures : des bandes horizontales, creusées à l'ombre, saillantes à la lumière.
nuage, grain, fin = bruit(130, 90), bruit(26, 12), bruit(5, 4)
rang = z + (nuage - 0.5) * 1.1
couche = 0.5 + 0.5 * np.sin(rang * 4.6 + 1.7 * np.sin(rang * 1.9))
creux = np.clip((couche - 0.52) * 2.4, 0, 1) * np.clip((z - 3.6) / 1.6, 0, 1)
arete = np.clip(1 - np.abs(couche - 0.44) * 9, 0, 1) * np.clip((z - 3.6) / 1.6, 0, 1)
usure = 1 - 0.27 * creux * (0.15 + 1.1 * grain) * (0.4 + 0.8 * nuage) + 0.05 * arete
# Sur la tête, la roche est plus dure : quelques couches fines et des éclats.
visage = 1 - 0.07 * np.clip(np.sin(rang * 5 + 3 * nuage), 0, 1) - 0.10 * np.clip((grain - 0.62) * 5, 0, 1) - 0.06 * (fin - 0.5)
c *= np.where(tete, visage, np.where(corps, usure, 1))[..., None]

# Petites pierres des restaurations, de l'époque romaine à nos jours : pattes, bas des flancs, queue.
haut_pierres = 3.9 + 2.2 * (nuage - 0.5) + np.where(x > 18, 2.2, 0) + np.where(x < -22, 1.6, 0)
pierres = corps & (z < haut_pierres)
assise = np.floor(z / 0.52)
le_long = (x - y) * 0.72 + assise * 0.47
bloc = np.floor(le_long / 1.05)
ton = np.modf(np.abs(np.sin(assise * 12.9898 + bloc * 78.233) * 43758.5453))[0]
joint = np.minimum(np.minimum(np.mod(z, 0.52), 0.52 - np.mod(z, 0.52)) / 0.045, np.minimum(np.mod(le_long, 1.05), 1.05 - np.mod(le_long, 1.05)) / 0.05).clip(0, 1)
c = np.where(pierres[..., None], c * (0.90 + 0.16 * ton)[..., None] * (0.74 + 0.26 * joint)[..., None] * np.array([1.0, 0.98, 0.95]), c)

# Une cassure rugueuse à la place de ce qui est tombé.
for masque, force in ((nez, 0.30), (cobra, 0.10), (pans, 0.13)):
    m = cv2.GaussianBlur(masque, (0, 0), 2.2).astype(np.float32) / 255
    relief = (grain - 0.5) * 1.1 + (fin - 0.5) * 0.7
    bord = np.clip(cv2.GaussianBlur(masque, (0, 0), 5).astype(np.float32) / 255 * 2.0 - 1.0, -1, 1)
    c *= (1 - m * force * (0.55 + 0.9 * relief) - force * 0.8 * m * np.clip(1 - np.abs(bord) * 2.4, 0, 1))[..., None]
# Deux trous de barres au nez, l'ombre des orbites.
for gx, gy, r, f in ((790, 505, 7, 0.40), (846, 612, 6, 0.35)):
    cv2.circle(trou := np.zeros((H, W), np.uint8), (int(gx / 2 + 1300), int(gy / 2 + 770)), r, 255, -1)
    c *= (1 - f * cv2.GaussianBlur(trou, (0, 0), 3).astype(np.float32) / 255)[..., None]

# Le calcaire patiné : plus gris, un peu rosé, plus sombre que la pierre fraîche.
gris = (c @ np.array([0.34, 0.46, 0.20]))[..., None]
vieux = (gris * np.array([1.09, 0.945, 0.76]) * 0.75 + c * 0.25) * np.array([1.0, 0.94, 0.88])
c = np.where((tete | corps)[..., None], vieux, c * 0.985)
sortie = np.dstack([(c.clip(0, 1) * 255).astype(np.uint8), image[..., 3]])
Image.fromarray(sortie, "RGBA").save(ICI + "aujourdhui.webp", quality=88, alpha_quality=100, exact=True, method=6)
