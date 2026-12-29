"""Ce qu'il faut au jeu quand on clique sur un cartouche : python3 outils/hieroglyphes/noms.py

- game/assets/cartouches/<roi>_<1 ou 2>.webp : chaque nom de roi, dessiné en grand et couché ;
- game/assets/cartouches/places.json : où sont les cartouches des pylônes de Louxor et du Ramesséum (x depuis l'axe, z depuis le sol, en mètres)
  et ceux des colonnes de Karnak (x le long du tour). Ceux des tombes sont écrits par outils/decors_tombes/generer.py.
La lecture et la traduction de chaque nom sont dans game/data/cartouches.json. À relancer quand un décor change.
"""
import json
import sys
from pathlib import Path

ICI = Path(__file__).resolve().parent
sys.path[:0] = [str(ICI), str(ICI.parent / "karnak"), str(ICI.parent / "louxor")]
import decor as D
import facade
import signes as H
import textes as T

SORTIE = ICI.parents[1] / "game/assets/cartouches"
ROIS = ("hatchepsout", "thoutmosis_iii", "amenhotep_ii", "amenhotep_iii", "toutankhamon", "ay", "horemheb", "sethi_ier", "ramses_ii", "ramses_iii", "ramses_vi")


def arrondi(noms):
    return [[round(q, 2) for q in n[:4]] + [n[4]] for n in noms if n[4]]


def pylone(sujet, demi, sommet, bas=0.0, tout=24.0):
    """Même report de la planche sur la façade que « pylone » dans outils/louxor/generer.py."""
    facade.SUJETS[sujet](12)
    kx, kz = 2 * demi / 66, sommet / (tout - bas)
    return arrondi([(a * kx - demi, (b - bas) * kz, c * kx - demi, (d - bas) * kz, t) for a, b, c, d, t in D.Planche.derniere.noms if d > bas and b < tout])


if __name__ == "__main__":
    SORTIE.mkdir(parents=True, exist_ok=True)
    for roi in ROIS:
        for k in (1, 2): H.cartouche(T.noms(roi)[k], 96, False).save(SORTIE / f"{roi}_{k}.webp", quality=92, method=4)
    # Dans sa tombe, Séthi Ier évite l'animal de Seth : Osiris prend sa place.
    H.cartouche(T.noms("sethi_ier", True)[2], 96, False).save(SORTIE / "sethi_ier_2_tombe.webp", quality=92, method=4)
    places = {f"louxor_{s}": pylone(s, 33.0, 24.0) for s in facade.SUJETS}
    places["ramesseum_qadech"] = pylone("qadech", 34.7, 22.0)
    places["ramesseum_offrande"] = pylone("offrande", 29.0, 16.0, 7.6, 23.8)
    D.mur_sud(12); places["mur_sud"] = arrondi(D.Planche.derniere.noms)
    for g, s in ((True, "leve"), (False, "leve"), (False, "creux"), (False, "cartouches")):
        D.pour("sethi_ier" if s == "leve" else "ramses_ii")
        D.colonne(g, "cartouches" if s == "cartouches" else "scenes", 40)
        places[("grande_" if g else "petite_") + s] = arrondi(D.Planche.derniere.noms)
    (SORTIE / "places.json").write_text("{\n" + ",\n".join(f"  {json.dumps(k)}: {json.dumps(v)}" for k, v in places.items()) + "\n}\n")
    print({k: len(v) for k, v in places.items()})
