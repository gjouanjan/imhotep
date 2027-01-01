"""Les figures propres aux cortèges funéraires, tirées des planches de Guillaume (dépôt privé).
Usage : python3 cortege.py CHEMIN/imhotep-images/inspiration   → game/assets/recit/cortege/figures.webp et game/data/recit/cortege.json
Deux pixels d'image pour un pixel des personnages du jeu (un homme de 1,70 m y fait 142 pixels). Ancre : le sol, entre les pieds ;
pour ce qu'on porte, le dessous de l'objet. Les marcheurs ordinaires (haleurs, bœufs, ânes) viennent de l'atlas du jeu.
"""
import json, os, sys
import numpy as np
from PIL import Image

SRC = sys.argv[1]; JEU = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "game")
HD, BIBLE = os.path.join(SRC, "sprites_generes/hd/chr"), os.path.join(SRC, "decoupes/bible")
HOMME = 142
cases = {}


def rogne(im): return im.crop(im.getchannel("A").point(lambda a: 255 * (a > 8)).getbbox())


def ajoute(nom, im, ancre): cases[nom] = (im, ancre)


def debout(nom, im, haut):
    """Une figure immobile : ses pieds donnent l'ancre."""
    im = rogne(im.convert("RGBA")); k = haut / im.height; im = im.resize((round(im.width * k), round(haut)), Image.LANCZOS)
    a = np.asarray(im.getchannel("A")) > 90; x = np.nonzero(a[int(im.height * 0.93):].any(0))[0]
    ajoute(nom, im, (float(x.min() + x.max()) / 2, im.height - 5))


# ---------------------------------------------------------------- les porteurs, sans leur panier de gravats
def porteur(d):
    ims = [Image.open(f"{HD}/chr_porteur_carry_{d}_f{k:02d}_v01.png").convert("RGBA") for k in range(1, 7)]
    bas = max(i.getchannel("A").getbbox()[3] for i in ims); k = HOMME / 206
    for n, im in enumerate(ims):
        a = np.asarray(im).copy(); c = a[..., :3].astype(int); h = np.arange(a.shape[0])[:, None]
        # Le panier et les pierres sont au-dessus du front ; la peau du bras levé, plus rouge, reste.
        peau = (c[..., 0] - c[..., 1] > 62) & (c[..., 0] > 120); large = np.zeros(peau.shape, bool)
        for dy in range(-3, 4):
            for dx in range(-3, 4): large |= np.roll(np.roll(peau, dy, 0), dx, 1)
        cote = np.arange(a.shape[1])[None, :]; bras = (cote > 84) if d == "ne" else (cote < 40)
        panier = (h < 82) & ~(large & bras & (h > 50))
        a[panier, 3] = 0
        o = Image.fromarray(a); o = o.resize((round(o.width * k), round(o.height * k)), Image.LANCZOS)
        ajoute(f"porteur_{d}_{n}", o, (o.width / 2, bas * k - 5))


def objet(nom, chemin, haut, boite=None):
    im = Image.open(os.path.join(BIBLE, chemin)).convert("RGBA")
    if boite: im = im.crop(boite)
    im = rogne(im); k = haut / im.height; im = im.resize((round(im.width * k), round(haut)), Image.LANCZOS); ajoute(nom, im, (im.width / 2, im.height - 3))


# ---------------------------------------------------------------- les pleureuses : la porteuse de jarre, sans sa jarre, une main sur la tête
def pleureuse(d, fiche, teinte, suffixe):
    im = Image.open(f"{BIBLE}/habitants/porteuse_jarre_{fiche}.png").convert("RGBA"); a = np.asarray(im).copy(); c = a[..., :3].astype(float)
    h = np.arange(a.shape[0])[:, None]; w = np.arange(a.shape[1])[None, :]
    a[(h < 78) & ~((w > 74) & (h > 46)), 3] = 0
    clair = c.min(-1) > 120   # la robe
    a[clair & (h > 90), :3] = (c[clair & (h > 90)] * np.array(teinte)).clip(0, 255).astype(np.uint8)
    debout(f"pleureuse{suffixe}_{d}", Image.fromarray(a), 142)


for d in ("ne", "se"):
    porteur(d)
    for k, (nom, haut) in {"pretre_leopard": ("sem", 142), "pretre": ("encenseur", 146), "reine": ("reine", 142)}.items():
        debout(f"{nom}_{d}", Image.open(f"{HD}/chr_{k}_stand_{d}_v01.png"), haut)
for d, n in (("ne", 3), ("se", 1)):
    pleureuse(d, n, (0.72, 0.82, 0.95), ""); pleureuse(d, n, (0.95, 0.93, 0.90), "_blanche")
    for nom, haut in (("fillette", 104), ("garcon", 100), ("mere", 138), ("ancien", 134), ("porteuse_jarre", 184)):
        debout(f"{nom}_{d}", Image.open(f"{BIBLE}/habitants/{nom}_{n}.png"), haut)

objet("pains", "objets/pains_natte.png", 38); objet("legumes", "objets/legumes_panier_2.png", 50); objet("figues", "objets/figues_raisins.png", 46)
objet("coffre", "objets/coffre_jonc.png", 50); objet("jarre", "objets/jarre_miel.png", 52)
objet("vase_haut", "objets/vases_albatre.png", 58, (38, 0, 86, 100)); objet("vase_rond", "objets/vases_albatre.png", 40, (0, 50, 42, 118))
objet("fauteuil", "funeraire/fauteuil_accoudoirs.png", 84); objet("coffre_bois", "objets/coffre_linge.png", 66); objet("plateau_vases", "funeraire/vases_albatre_plateau.png", 66); objet("jarres", "funeraire/jarres_trois.png", 76)
objet("faucon", "villes/enseigne_faucon.png", 62, (105, 0, 160, 74))

noms = sorted(cases, key=lambda n: -cases[n][0].height); W = 1400; x = y = rang = 0; place = {}
for n in noms:
    im = cases[n][0]
    if x + im.width > W: x = 0; y += rang + 4; rang = 0
    place[n] = (x, y); x += im.width + 4; rang = max(rang, im.height)
atlas = Image.new("RGBA", (W, y + rang)); sortie = {}
for n in sorted(cases):
    im, (ax, ay) = cases[n]; atlas.paste(im, place[n]); sortie[n] = [*place[n], im.width, im.height, round(ax, 1), round(ay, 1)]
atlas.save(os.path.join(JEU, "assets/recit/cortege/figures.webp"), quality=92, method=6)
json.dump(sortie, open(os.path.join(JEU, "data/recit/cortege.json"), "w"), indent=0)
print(len(cases), "figures,", atlas.size)
