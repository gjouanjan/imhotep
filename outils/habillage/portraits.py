"""Portraits des fiches « Pourquoi ce monument ? », recadrés dans les rendus de Guillaume.

Usage : python3 outils/habillage/portraits.py CHEMIN/imhotep-images/inspiration/rendus
Le nom du fichier est l'identifiant du monument, ou à défaut sa silhouette dans catalogue.json (« tombe » sert aux dix tombes).
"""
import sys
from pathlib import Path

from PIL import Image

SORTIE = Path(__file__).resolve().parents[2] / "game/assets/habillage/portraits"
TAILLE = (800, 1222)
# rendu, coin haut-gauche, hauteur (la largeur suit) : cadrages sans aucun morceau d'interface
CADRAGES = {
    "djeser": ("rendu_accueil_echelle_reelle.jpeg", (684, 0), 756),
    "kheops": ("rendu_travaux_nuit_grande_pyramide.jpeg", (978, 142), 1116),
    "tombe": ("rendu_tombeau_toutankhamon_decoration.jpeg", (1718, 302), 1036),
}


def main(rendus: Path):
    SORTIE.mkdir(parents=True, exist_ok=True)
    for nom, (rendu, (x, y), haut) in CADRAGES.items():
        large = round(haut * TAILLE[0] / TAILLE[1])
        im = Image.open(rendus / rendu).convert("RGB").crop((x, y, x + large, y + haut))
        im.resize(TAILLE, Image.LANCZOS).save(SORTIE / f"{nom}.jpg", quality=92, subsampling=0)


if __name__ == "__main__":
    main(Path(sys.argv[1]))
