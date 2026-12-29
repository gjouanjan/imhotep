"""Range le mobilier funéraire et les statues de Guillaume dans game/assets/tombes/mobilier.webp : python3 outils/decors_tombes/mobilier.py

Les pièces sont découpées dans le dépôt privé (IMHOTEP_IMAGES). On ôte la dalle de sable ou de pierre sur laquelle les planches les posent, et le reste de violet du fond.
mobilier.json : x, y, largeur, hauteur, point d'appui (x, y), échelle d'affichage. L'échelle vient de la taille réelle, en mètres, écrite ci-dessous.
"""
import json
import os
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage as nd

ICI = Path(__file__).resolve().parent
RACINE = ICI.parents[1]
STATUES = Path(os.environ.get("IMHOTEP_IMAGES", RACINE.parent / "imhotep-images")) / "inspiration/decoupes/statues"
PX = 78.4                                    # un mètre de haut à l'écran

# Hauteur réelle en mètres, hauteur correspondante dans l'image en pixels ; contour à garder quand la pièce est posée sur une dalle.
PIECES = {
    "coffre_anubis": (1.18, 200, [(0, 178), (60, 160), (70, 60), (100, 0), (240, 0), (245, 110), (299, 95), (299, 140), (252, 175), (170, 205), (150, 240), (70, 245), (60, 205), (15, 215)]),
    "coffre_canope": (.95, 170, [(20, 80), (60, 60), (60, 0), (245, 0), (250, 70), (282, 70), (285, 155), (250, 180), (212, 190), (205, 225), (110, 225), (100, 200), (20, 175)]),
    "coffre_ouchebtis": (.70, 175, [(55, 40), (90, 0), (235, 0), (238, 160), (165, 185), (155, 210), (60, 180)]),
    "barque_modele": (.95, 185, [(20, 70), (90, 0), (290, 0), (290, 130), (262, 170), (160, 232), (55, 185), (20, 130)]),
    "osiris_g": (.75, 300, None), "isis_debout": (.75, 300, None), "anubis_assis_g": (.65, 255, None),
    "sekhmet_assise_g": (2.05, 262, None), "sekhmet_assise_d": (2.05, 262, None), "amon_assis_g": (2.3, 290, None), "roi_marchant_g": (2.4, 285, None),
}


def propre(nom, contour):
    a = np.array(Image.open(STATUES / f"{nom}.png").convert("RGBA")).astype(np.int32)
    r, g, b, t = (a[..., i] for i in range(4))
    violet = (r - g > 30) & (b - g > 22) & (t > 0)
    # Le violet du fond, mêlé aux bords, prend la couleur du voisin le plus proche ; tout au bord, il disparaît.
    dehors = nd.binary_dilation(t < 128, iterations=2)
    ok = ~violet & (t > 0)
    i = nd.distance_transform_edt(~ok, return_distances=False, return_indices=True)
    a[..., :3] = np.where(violet[..., None], a[i[0], i[1], :3], a[..., :3])
    a[..., 3] = np.where(violet & dehors, 0, t)
    if contour:
        garde = Image.new("L", (a.shape[1], a.shape[0]), 0)
        ImageDraw.Draw(garde).polygon(contour, fill=255)
        a[..., 3] = np.where(np.asarray(garde) > 0, a[..., 3], 0)
        # Le sol clair qui touche encore le vide s'en va, jusqu'au trait sombre qui cerne la pièce.
        r, g, b = (a[..., k] for k in range(3))
        sol = (a[..., 3] > 0) & (r > 172) & (g > 128) & (r - b > 25) & (r - b < 125)
        if nom == "coffre_ouchebtis": sol = (a[..., 3] > 0) & (r > 150) & (g > 125) & (r - b < 95)
        vide = a[..., 3] == 0
        pris = nd.binary_propagation(nd.binary_dilation(vide) & sol, mask=sol)
        a[..., 3] = np.where(pris, 0, a[..., 3])
        n, k = nd.label(a[..., 3] > 0)
        gros = np.bincount(n.ravel()); gros[0] = 0
        a[..., 3] = np.where(np.isin(n, np.where(gros > 250)[0]), a[..., 3], 0)
    im = Image.fromarray(a.clip(0, 255).astype(np.uint8), "RGBA")
    return im.crop(im.getbbox())


if __name__ == "__main__":
    images = {n: propre(n, c) for n, (_, _, c) in PIECES.items()}
    x = y = haut = large = 0
    plan, pose = {}, []
    for n, im in sorted(images.items(), key=lambda q: -q[1].height):
        if x + im.width > 1024: x, y, haut = 0, y + haut + 4, 0
        metres, pixels, _ = PIECES[n]
        a = np.asarray(im)[..., 3] > 128
        bas = np.where(a[-12:].any(0))[0]     # la pièce repose sur le bas de son socle, au milieu de sa largeur
        plan[n] = [x, y, im.width, im.height, im.width / 2 if PIECES[n][2] else round(float(bas.mean()), 1), im.height - im.width * .16, round(metres * PX / pixels, 3)]
        pose.append((im, x, y)); x += im.width + 4; haut = max(haut, im.height); large = max(large, x)
    page = Image.new("RGBA", (large, y + haut), (0, 0, 0, 0))
    for im, x, y in pose: page.paste(im, (x, y))
    sortie = RACINE / "game/assets/tombes"
    page.save(sortie / "mobilier.webp", quality=92, method=4, exact=True)
    (sortie / "mobilier.json").write_text("{\n" + ",\n".join(f'  "{k}": {json.dumps(v)}' for k, v in plan.items()) + "\n}\n")
    print(page.size, plan)
