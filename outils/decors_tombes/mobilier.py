"""Range le mobilier funéraire des planches de Guillaume dans game/assets/tombes/mobilier.webp : python3 outils/decors_tombes/mobilier.py

Les pièces viennent de la bible du dépôt privé (IMHOTEP_IMAGES), déjà détourées et mesurées. On ôte le violet du fond resté dans leurs bords.
mobilier.json : x, y, largeur, hauteur, point d'appui (x, y), échelle d'affichage tirée de la taille réelle.
Les pièces longues sont dessinées le long de la paroi de gauche ; le jeu les retourne contre l'autre.
"""
import json
import os
from pathlib import Path
import numpy as np
from PIL import Image
from scipy import ndimage as nd

ICI = Path(__file__).resolve().parent
RACINE = ICI.parents[1]
BIBLE = Path(os.environ.get("IMHOTEP_IMAGES", RACINE.parent / "imhotep-images")) / "inspiration/decoupes/bible"
PX = 78.4                                    # un mètre de haut à l'écran
FIN = 157                                    # pixels par mètre gardés : net jusqu'au plus fort zoom
LARGE = 512

PIECES = ["chacal_brancard", "canopes_albatre", "canopes_quatre", "coffre_dore", "coffre_ouchebtis_peint", "coffre_anubis_peint", "fauteuil_dore", "char_dore_petit",
          "lit_dore_lions", "barque_modele_dais", "bateau_maquette", "faucon_dore", "anubis_dore", "statuette_doree", "osiris_vegetant"]

# La bible mesure l'image entière ; ici, pixels par mètre d'après la pièce elle-même : un canope de 42 cm, un bateau modèle de 1,30 m, une statuette de 80 cm.
MESURE = {"canopes_albatre": 214, "canopes_quatre": 200, "osiris_vegetant": 200, "bateau_maquette": 160, "barque_modele_dais": 160, "statuette_doree": 207}


def propre(im):
    a = np.array(im.convert("RGBA")).astype(np.int32)
    r, g, b, t = (a[..., i] for i in range(4))
    violet = (r - g > 30) & (b - g > 22) & (t > 0)
    # Le violet du fond, mêlé aux bords, prend la couleur du voisin le plus proche ; tout au bord, il disparaît.
    dehors = nd.binary_dilation(t < 128, iterations=2)
    i = nd.distance_transform_edt(violet | (t == 0), return_distances=False, return_indices=True)
    a[..., :3] = np.where((violet | (t == 0))[..., None], a[i[0], i[1], :3], a[..., :3])
    a[..., 3] = np.where(violet & dehors, 0, t)
    im = Image.fromarray(a.astype(np.uint8), "RGBA")
    return im.crop(im.getbbox())


if __name__ == "__main__":
    index = json.loads((BIBLE / "index.json").read_text())
    x = y = haut = 0
    plan, pose = {}, []
    for nom in PIECES:
        e = next(v for k, v in (index.items() if isinstance(index, dict) else ((v["nom"], v) for v in index)) if k.split("/")[-1] == nom)
        im, k = propre(Image.open(BIBLE / e["famille"] / f"{nom}.png")), min(1, FIN / (metre := MESURE.get(nom, e["px_par_m"])))
        im = im.resize((round(im.width * k), round(im.height * k)), Image.LANCZOS)
        if x + im.width > LARGE: x, y, haut = 0, y + haut + 2, 0
        pose.append((im, x, y))
        # L'appui : le milieu du pied, un peu au-dessus du bord bas, car la pièce est vue en biais.
        plan[nom] = [x, y, im.width, im.height, im.width // 2, round(im.height - im.width * .22), round(PX / (metre * k), 3)]
        x, haut = x + im.width + 2, max(haut, im.height)
    feuille = Image.new("RGBA", (LARGE, y + haut))
    for im, x, y in pose: feuille.paste(im, (x, y))
    sortie = RACINE / "game/assets/tombes"
    feuille.save(sortie / "mobilier.webp", quality=92, method=4)
    (sortie / "mobilier.json").write_text("{\n" + ",\n".join(f'  "{n}": {json.dumps(v)}' for n, v in plan.items()) + "\n}\n")
    print(feuille.size, plan)
