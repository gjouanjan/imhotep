"""Une seule carrure pour tous les hommes du chantier.

Les planches ont été dessinées séparément : l'ouvrier y a une tête énorme et un corps trapu, les porteurs sont minces, et chaque
geste a sa propre échelle. À hauteur égale, ils ne semblaient pas de la même taille. On repart donc des images en haute
définition et on ramène chaque homme à la même mesure : debout 71 pixels (1,70 m), tête de 15 pixels de large, mêmes épaules.

Une ligne par animation, mesurée sur l'image d'origine à l'échelle du jeu :
(largeur de la tête, étirement du corps en largeur, en hauteur, largeur voulue de la tête).
"""
import re

import numpy as np
from PIL import Image
from scipy.ndimage import label, map_coordinates

TETE = 15.5
MESURES = {
    "ouvrier_walk": (23, .90, 1.09), "ouvrier_idle": (23.5, .88, 1.10), "ouvrier_celebrate": (27, .93, 1.06),
    "ouvrier_lever": (19, 1, 1.06), "ouvrier_mortar": (18.5, 1, 1.07), "ouvrier_trowel": (19, 1, 1.07),
    "ouvrier_sleep": (24, .95, 1.0), "ouvrier_eat": (16, 1.05, 1.05),
    "boulanger_knead": (23, .95, 1.05), "boulanger_oven": (23, .95, 1.12),
    "artisan_deir_stand": (24, .88, 1.10), "contremaitre_order": (22, .90, 1.0),
    "tireur_pull": (19, .97, 1.03), "excavateur_dig": (18.5, 1.08, 1.12), "excavateur_scoop": (17.5, 1.05, 1.05),
    "excavateur_stand": (16, .97, .98), "porteur_eau_pour": (18.5, .92, .98), "tailleur_chisel": (18.5, 1, 1.03), "tailleur_pound": (19, 1, 1.05),
    "charpentier_lash": (20, 1, 1.03), "charpentier_saw": (20, .95, 1.0), "garde_stand": (19, .95, 1.0),
    "peintre_paint": (17.5, .97, 1.0), "paysan_stand": (17, .97, 1.0), "batelier_stand": (16, 1, 1.0),
    "porteur_eau_walk": (14, .96, .95), "porteur_stand": (13, 1.07, .97), "porteur_load": (14, .97, .96), "porteur_unload": (14, .97, .95),
    "architecte_plan": (14, .95, .92), "architecte_walk": (14, .95, .92), "architecte_stand": (13, 1.05, .93), "contremaitre_stand": (15, 1.02, .93), "duo_chat": (17, .97, .97),
}


def tete(a, large):
    """Milieu de la tête : la première masse assez large en partant du haut ; un bras levé ou un manche est plus mince."""
    h, w = a.shape
    for y in range(h):
        bords = np.flatnonzero(np.diff(np.r_[0, a[y].astype(int), 0]))
        for g, d in zip(bords[::2], bords[1::2]):
            if d - g >= .5 * large:
                bas = min(h - 1, y + int(.3 * large))
                x = (g + d) // 2
                ligne = np.flatnonzero(a[bas, max(0, x - int(.55 * large)):x + int(.55 * large)])
                cx = max(0, x - int(.55 * large)) + (ligne[0] + ligne[-1]) / 2 if len(ligne) else x
                return cx, y + .46 * large
    raise ValueError("tête introuvable")


def reformer(petit, grand, nom, bas=None):
    """L'homme remis à la mesure commune, sur une toile dont le milieu et la ligne des pieds restent ceux de l'image d'origine.
    bas : ligne des pieds commune à toute l'animation, pour qu'un homme qui saute quitte bien le sol."""
    cle = next((k for k in MESURES if re.fullmatch(k, nom)), None)
    if cle is None:
        return petit
    large, sx, sy, *voulue = MESURES[cle]
    voulue = voulue[0] if voulue else TETE
    p, g = np.asarray(petit), np.asarray(grand).astype(np.float32)
    plein = p[..., 3] > 120
    cx, cy = tete(plein, large)
    yy, xx = np.nonzero(plein)
    corps = np.array([xx.mean() - cx, yy.mean() - cy])
    corps /= max(np.hypot(*corps), 1)
    ax, ay = cx + corps[0] * .40 * large, cy + corps[1] * .40 * large     # le cou, qui ne bouge pas
    kx, ky = min(1, voulue / (large * sx)), min(1, voulue / (large * sy))
    # Toile : même milieu en largeur, mêmes pieds ; de la place en haut et sur les côtés.
    bas = bas or yy.max() + 1
    w, h, fin = petit.width, petit.height, 4
    W, haut = int(np.ceil(w * max(1, sx) / 2)) * 2 + 4 + w % 2, int(np.ceil(bas * max(1, sy))) + 2
    H = haut + h - bas
    Y, X = (np.mgrid[0:H * fin, 0:W * fin] + .5) / fin
    X = (X - W / 2) / sx + w / 2
    Y = np.where(Y <= haut, bas + (Y - haut) / sy, bas + Y - haut)
    ccx, ccy = ax + (cx - ax) * kx, ay + (cy - ay) * ky
    r = np.hypot((X - ccx) / (large * .56 * kx), (Y - ccy) / (large * .56 * ky))
    t = np.clip((r - 1) / 1.0, 0, 1)
    # Au-delà du crâne, tout suit la tête : sinon le haut des cheveux resterait en l'air.
    # Des poings levés de chaque côté, eux, restent où ils sont ; un bout de bandeau suit la tête.
    cote = plein & (np.abs(np.arange(w) - cx) > .62 * large) & (np.arange(h)[:, None] < cy)
    large_haut = 3 if cote.sum() > 45 else 5
    dehors = np.clip(-((X - ccx) * corps[0] + (Y - ccy) * corps[1]) / (large * .56 * ky), 0, 1)
    dehors *= np.clip(large_haut - 2 * np.abs((X - ccx) * corps[1] - (Y - ccy) * corps[0]) / (large * .56 * kx), 0, 1)
    poids = np.maximum(1 - t * t * (3 - 2 * t), dehors * dehors * (3 - 2 * dehors))
    X, Y = X + (X - ax) * (1 / kx - 1) * poids, Y + (Y - ay) * (1 / ky - 1) * poids
    fx, fy = grand.width / w, grand.height / h
    g[..., :3] *= g[..., 3:] / 255
    img = np.stack([map_coordinates(g[..., c], [Y * fy - .5, X * fx - .5], order=1, cval=0) for c in range(4)], -1)
    img = img.reshape(H, fin, W, fin, 4).mean((1, 3))
    # Une mèche restée seule au-dessus de la tête n'a rien à y faire.
    n, combien = label(img[..., 3] > 120, np.ones((3, 3)))
    for k in range(1, combien + 1):
        if (n == k).sum() < 30 and np.nonzero(n == k)[0].max() < haut - (bas - cy) * sy:
            img[n == k] = 0
    al = img[..., 3]
    rgb = np.where(al[..., None] > 0, img[..., :3] * 255 / np.maximum(al[..., None], 1), 0).clip(0, 255).astype("uint8")
    q = Image.fromarray(rgb).quantize(48, dither=Image.NONE).convert("RGB")
    return Image.merge("RGBA", (*q.split(), Image.fromarray(np.where(al > 120, 255, 0).astype("uint8"))))
