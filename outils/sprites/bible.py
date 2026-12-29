"""Éléments de la bible graphique (planches de Guillaume) posés dans les villes et les abords. Appelé par assembler.py.

Source : dépôt privé, inspiration/decoupes/bible (index.json donne la taille réelle de chacun). Un petit décor y est dessiné sur sa
dalle ; ici on retire l'épaisseur de la dalle, on fond son sable dans celui du jeu, et on garde l'échelle dans proportions.json.
Seuls entrent les éléments sans détail anachronique. « nouvel » : attesté au Nouvel Empire seulement, réservé à Karnak, Louxor…
"""
import json
import re
from pathlib import Path

import numpy as np
from PIL import Image
from scipy import ndimage as nd

ICI = Path(__file__).resolve().parent
FINESSE = 41.8  # pixels par mètre des dessins existants (un ouvrier de 1,70 m mesure 71 px)

# genre de proportions.json : noms
ELEMENTS = {
    "atelier": """four_pain mouture_grain brasserie tissage vannerie jarres_eau blanchisserie salaison enclos_chevres menuiserie canards scribe_abri
        sechoir_poissons four_poterie marche_grain four_a_pain metier_tisser fabrique_papyrus pesee_scribe four_potier ruches atelier_faience echoppe
        etal_poissonnier pesee_grain etal_poterie grenier_silo briqueterie puits_abrite abri_attente treille_repas medecin
        atelier_vases_pierre greniers_silos marche_couvert poterie_quartier rucher boulangerie_poterie briques_batiment sciage_pierre""",
    "nouvel": """chadouf_canal char_abri jardin_clos kiosque_palmiers chapelle_cobra place_stele atelier_sculpteur stele_statue_atelier""",
    "arbre": "palmier_dattier palmier_doum sycomore acacia_nilotica tamaris",
    "terrain": "chaos_rocheux gradins_calcaire dalle_calcaire_fendue plateau_pierreux dune_rochers",
    "bateau": "barque_roseaux chaland_pierres voilier_charge chaland_betail",
    "objet": """jarres_ratelier pains_panier meule corbeille_linge jarre_filtre herbes_sechoir tour_potier fourneau_double natte_tressage outre_jarre
        amphores_paire coffre_linge rondins madriers echelle traineau_briques fourches_boisseau""",
    "statue": """amon_hd sekhmet_hd mout_hd khonsou_hd sekhmet_assise_socle roi_assis_granit belier_amon_socle""",
}
# Trois mètres de large sur la planche, mais des couches de détail : on ne réduit jamais sous cette largeur en pixels.
SOL = {"atelier", "nouvel", "arbre", "terrain"}


def sable(c):
    """Couleurs de sable et de terre claire, celles que le sol du jeu continue."""
    r, g, b = (c[..., i].astype(int) for i in range(3))
    return (r > 120) & (r - b > 22) & (r - b < 130) & (r >= g) & (g >= b) & (r - g < 62)


def sans_dalle(im, roche=False):
    """Retire les flancs de la dalle et fond le bord de son sable. Rend l'image et le centre du losange.
    Une « roche » affleure : tout son bord s'émiette, pas seulement le sable."""
    a = np.asarray(im).copy()
    m = a[..., 3] > 128
    h, w = m.shape
    cols = np.flatnonzero(m.any(0)); x0, x1 = cols[0], cols[-1]

    def bord(xs):
        hauts, bas = [], []
        for x in xs:
            y = np.flatnonzero(m[:, x])
            if len(y): hauts.append(y[0]); bas.append(y[-1])
        return np.median(hauts), np.median(bas)
    (hg, bg), (hd, bd) = bord(range(x0, x0 + 4)), bord(range(x1 - 3, x1 + 1))
    ep = max(0, min(bg - hg, bd - hd) - 3)
    yl = (min(bg, bd) - ep + (max(bg, bd) - ep)) / 2
    cx, demi = (x0 + x1) / 2, (x1 - x0) / 2
    bas = np.flatnonzero(m[:, int(cx) - 3:int(cx) + 4].any(1))[-1]
    b = max(bas - ep - yl, demi * .4)
    y, x = np.mgrid[0:h, 0:w]
    r = np.abs(x - cx) / demi + np.abs(y - yl) / b
    a[(y > yl) & (r > 1), 3] = 0
    grain = nd.zoom(np.random.default_rng(7).uniform(-1, 1, (h // 7 + 2, w // 7 + 2)), 7, order=1)[:h, :w]
    fondu = np.clip((1.0 + grain * .07 - r) / .26, 0, 1)
    # Derrière, le sable n'est à nu que là où rien ne dépasse du losange : ailleurs, c'est un mur ou un toit.
    haut = np.where(m.any(0), m.argmax(0), h)
    dos = yl - b * (1 - np.abs(np.arange(w) - cx) / demi)
    nu = nd.binary_opening(np.abs(haut - dos) < max(5, h * (.16 if roche else .025)), iterations=2)
    libre = (y > yl) | nu[None, :]
    sol = nd.binary_opening(sable(a), iterations=1) & (r > .6) & libre
    if roche:
        gros = nd.zoom(np.random.default_rng(3).uniform(-1, 1, (h // 23 + 3, w // 23 + 3)), 23, order=1)[:h, :w]
        sol, fondu = (r > .5) & libre, np.clip((.93 + gros * .16 + grain * .08 - r) / .1, 0, 1)
    a[..., 3] = np.where(sol, a[..., 3] * fondu, a[..., 3])
    a[(r > .955) & libre, 3] = 0                                   # le trait de contour de la dalle
    # Les cailloux et brins isolés du bord disparaissent avec le sable qui les portait.
    lab, n = nd.label(a[..., 3] > 100)
    if n > 1:
        t = np.bincount(lab.ravel()); petit = t < 25; petit[0] = False
        a[petit[lab], 3] = 0
    return Image.fromarray(a), cx, yl


def sans_eau(im):
    """Une barque est dessinée sur un losange de Nil : le jeu a le sien."""
    a = np.asarray(im).copy()
    c = a.astype(int)
    eau = (c[..., 2] > c[..., 0] + 18) & (c[..., 2] >= c[..., 1] - 6) | (a[..., 3] < 128)
    eau = nd.binary_closing(eau, iterations=1)
    lab, n = nd.label(eau)
    t = np.bincount(lab.ravel()); grand = t > 60; grand[0] = False
    a[grand[lab], 3] = 0
    lab, n = nd.label(a[..., 3] > 100)
    t = np.bincount(lab.ravel()); t[0] = 0
    a[(t < 90)[lab], 3] = 0
    im = Image.fromarray(a); box = im.getchannel("A").getbbox(); im = im.crop(box)
    return im, im.width / 2, im.height * .8


def tous(depot):
    """(nom, image, x, y du point d'appui, genre, pixels, mètres) de chaque élément."""
    dossier = Path(depot) / "decoupes/bible"
    index = json.loads((dossier / "index.json").read_text())
    for genre, noms in ELEMENTS.items():
        for nom in noms.split():
            e = index[nom]
            assert not e.get("defaut"), f"{nom} : {e.get('defaut')}"
            im = Image.open(dossier / e["famille"] / f"{nom}.png").convert("RGBA")
            ppm = (e["l"] / e["largeur_m"]) if "largeur_m" in e else (e["h"] / e["hauteur_m"])
            if genre in SOL: im, x, y = sans_dalle(im, genre == "terrain" and nom != "dune_rochers")
            elif genre == "bateau": im, x, y = sans_eau(im)
            else:
                larg = im.width
                x, y = larg / 2, im.height - larg * .22   # le milieu de la base, vue de trois quarts
            k = min(1, FINESSE / ppm)
            if k < 1: im = im.resize((max(1, round(im.width * k)), max(1, round(im.height * k))), Image.LANCZOS)
            yield f"bible_{nom}", im, round(x * k), round(y * k), {"nouvel": "atelier", "statue": "monument"}.get(genre, genre), ppm * k


def proportions(lignes):
    """Réécrit les lignes « bible_ » de proportions.json."""
    f = ICI.parent.parent / "game/data/proportions.json"
    s = re.sub(r'    // Bible graphique.*?(?=    // Dessinés à la taille)', "", f.read_text(), flags=re.S)
    bloc = "    // Bible graphique : mesures écrites par outils/sprites/bible.py, d'après decoupes/bible/index.json.\n"
    bloc += "".join(f'    "{n}": {{ "genre": "{g}", "repere": "taille réelle de la bible", "px": {p:.1f}, "m": 1 }},\n' for n, g, p in lignes)
    f.write_text(s.replace("    // Dessinés à la taille", bloc + "    // Dessinés à la taille", 1))


if __name__ == "__main__":
    import sys
    l = list(tous(sys.argv[1])); W = Image.new("RGB", (1500, 160 * ((len(l) + 9) // 10)), (206, 172, 118))
    for i, (n, im, x, y, g, p) in enumerate(l):
        im = im.copy(); im.thumbnail((146, 156)); W.paste(im, (i % 10 * 150 + 75 - im.width // 2, i // 10 * 160 + 158 - im.height), im)
    W.save(sys.argv[2]); print(len(l), sum(im.width * im.height for _, im, *_ in l) / 1e6)
