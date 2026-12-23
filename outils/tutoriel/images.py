"""Images du tutoriel et du guide, dans game/assets/tutoriel.

Usage : python3 outils/tutoriel/images.py CHEMIN/imhotep-images/inspiration [DOSSIER_DES_CAPTURES]
Les scènes sont recadrées dans les rendus de Guillaume, sans aucun morceau d'interface. Les captures (ecran, equipes, rampe,
carte et roche .png, en 1600 x 900) viennent du jeu : outils/tutoriel/captures.sh. Sans elles, celles déjà en place sont gardées.
"""
import sys
from pathlib import Path

from PIL import Image

SORTIE = Path(__file__).resolve().parents[2] / "game/assets/tutoriel"
TAILLE = (960, 540)
# rendu, puis coin haut-gauche et largeur en fraction de la largeur de l'image (toujours du 16/9)
CADRAGES = {
    "role": ("rendu_role_echelle_reelle", 0.012, 0.007, 0.976),
    "pierre": ("rendu_selection_bloc_parement", 0.300, 0.030, 0.700),
    "vivres": ("rendu_campement_ouvrier_saqqara", 0.080, 0.034, 0.780),
    "crue": ("rendu_evenement_saisonniers_crue", 0.140, 0.036, 0.670),
    "malfacon": ("rendu_alerte_effondrement_meidoum", 0.200, 0.055, 0.560),
    "savoirs": ("rendu_atelier_experimentation_lubrification", 0.212, 0.030, 0.630),
    "tombe": ("rendu_tombeau_toutankhamon_decoration", 0.200, 0.034, 0.790),
    "travail": ("rendu_travail_echelle_reelle", 0.012, 0.007, 0.976),
}
# Métiers : figures détourées de la bible (decoupes/chr) et des sprites (sprites_generes/hd/chr).
PLANCHE = "decoupes/chr/planche_ouvriers_metiers_actions/planche_ouvriers_metiers_actions_{}.png"
SPRITE = "sprites_generes/hd/chr/chr_{}.png"
METIERS = {
    "carrier": PLANCHE.format("r01c02"),
    "haleur": PLANCHE.format("r02c01"),
    "macon": SPRITE.format("ouvrier_trowel_se_f02_v01"),
    "remblayeur": PLANCHE.format("r02c03"),
    "terrassier": PLANCHE.format("r01c10"),
    "batelier": PLANCHE.format("r03c07"),
    "boulanger": SPRITE.format("boulanger_knead_se_f02_v01"),
    "reserve": SPRITE.format("ouvrier_stand_se_v01"),
    "envoye": SPRITE.format("ouvrier_walk_se_f02_v01"),
    "creuseur": SPRITE.format("excavateur_dig_se_f02_v01"),
    "porteur": PLANCHE.format("r02c04"),
    "tailleur": PLANCHE.format("r01c03"),
    "platrier": PLANCHE.format("r03c06"),
    "peintre": SPRITE.format("peintre_paint_e_f02_v01"),
    "contremaitre": PLANCHE.format("r04c01"),
}
CAPTURES = ("ecran", "equipes", "rampe", "carte", "roche")


def garder(im: Image.Image, nom: str, taille):
    im.convert("RGB").resize(taille, Image.LANCZOS).save(SORTIE / f"{nom}.jpg", quality=88, subsampling=0)


def taches(im: Image.Image, dedans):
    """Zones d'un seul tenant dont chaque pixel satisfait dedans(pixel)."""
    px, vus = im.load(), set()
    for y in range(im.height):
        for x in range(im.width):
            if (x, y) in vus or not dedans(px[x, y]):
                continue
            pile, zone = [(x, y)], []
            vus.add((x, y))
            while pile:
                a, b = pile.pop()
                zone.append((a, b))
                for v in ((a + 1, b), (a - 1, b), (a, b + 1), (a, b - 1)):
                    if 0 <= v[0] < im.width and 0 <= v[1] < im.height and v not in vus and dedans(px[v]):
                        vus.add(v)
                        pile.append(v)
            yield zone


def metier(source: Path, sortie: Path):
    """Figure nettoyée : ni fond blanc resté entre un bras et le corps, ni trait de la planche, ni marge vide."""
    im = Image.open(source).convert("RGBA")
    px = im.load()
    if "planche" in source.name:
        # Le fond de la planche est un blanc neutre ; les pagnes tirent sur le crème.
        for zone in list(taches(im, lambda p: p[3] > 0 and min(p[:3]) >= 228 and max(p[:3]) - min(p[:3]) <= 7)):
            if len(zone) > 60 and sum(min(px[v][:3]) >= 247 for v in zone) > len(zone) / 8:
                for v in zone:
                    px[v] = (0, 0, 0, 0)
    zones = sorted(taches(im, lambda p: p[3] > 40), key=len)
    for zone in zones[:-1]:
        if len(zone) < 60 or "planche" in source.name and len(zone) < len(zones[-1]) / 100:
            for v in zone:
                px[v] = (0, 0, 0, 0)
    im = im.crop(im.getbbox())
    im.thumbnail((280, 280), Image.LANCZOS)
    im.save(sortie)


def main(inspiration: Path, captures: Path | None):
    SORTIE.mkdir(parents=True, exist_ok=True)
    for nom, (rendu, x, y, large) in CADRAGES.items():
        im = Image.open(inspiration / "rendus" / f"{rendu}.jpeg")
        w = im.width
        garder(im.crop([round(v * w) for v in (x, y, x + large, y + large * 9 / 16)]), nom, TAILLE)
    # Imhotep en buste, détouré.
    im = Image.open(inspiration / "decoupes/chr/_unitaires/personnage_architecte_hd.png").convert("RGBA").crop((120, 0, 830, 860))
    px = im.load()
    pile, vus = [(im.width * 80 // 355, im.height * 390 // 430)], set()  # le blanc resté entre le bras et la hanche
    while pile:
        x, y = pile.pop()
        if (x, y) in vus or not (0 <= x < im.width and 0 <= y < im.height) or min(px[x, y][:3]) < 200:
            continue
        vus.add((x, y))
        px[x, y] = (0, 0, 0, 0)
        pile += [(x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)]
    im.resize((355, 430), Image.LANCZOS).save(SORTIE / "imhotep.png")
    for nom, source in METIERS.items():
        metier(inspiration / source, SORTIE / f"metier_{nom}.png")
    for nom in CAPTURES if captures else ():
        garder(Image.open(captures / f"{nom}.png"), nom, (1280, 720))


if __name__ == "__main__":
    main(Path(sys.argv[1]), Path(sys.argv[2]) if len(sys.argv) > 2 else None)
