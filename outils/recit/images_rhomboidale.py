#!/usr/bin/env python3
"""Images de la pyramide rhomboïdale : carnet et tableaux.
Usage : python3 images_rhomboidale.py CHEMIN/imhotep-images/inspiration/decoupes DOSSIER_DES_RENDUS   (rendus de tableaux_rhomboidale.py)
"""
import glob, os, sys
from PIL import Image, ImageDraw, ImageFilter, ImageOps
D, R = sys.argv[1:3]
JEU = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "game", "assets"); K = os.path.join(JEU, "recit", "rhomboidale")
for d in ("carnet", "tableaux"): os.makedirs(os.path.join(K, d), exist_ok=True)
def bible(n): return Image.open(glob.glob(f"{D}/bible/*/{n}.png")[0]).convert("RGBA")
def garder(nom, im, cote=420):
    im = im.crop(im.getbbox()); im.thumbnail((cote, cote), Image.LANCZOS); im.save(os.path.join(K, "carnet", nom + ".webp"), quality=90)
def teinter(im, sombre, clair, milieu):
    r = ImageOps.colorize(ImageOps.autocontrast(im.convert("L"), cutoff=2), sombre, clair, milieu).convert("RGBA"); r.putalpha(im.getchannel("A")); return r
def tirage(im): t = Image.new("RGB", (im.width + 24, im.height + 24), (241, 234, 217)); t.paste(im.convert("RGB"), (12, 12)); return t.convert("RGBA")
def coin(im, x0, y0, x1, y1, taille): return tirage(im.crop((round(im.width * x0), round(im.height * y0), round(im.width * x1), round(im.height * y1))).resize(taille, Image.LANCZOS))

for nom, b in dict(platre="platre_panier", maillet="ciseaux_maillet", bateau="voilier_charge", carrier="carriere_bloc_marques", port="ponton_felouque").items(): garder(nom, bible(b))
for nom, m in dict(macon="macon", charpentier="contremaitre", marin="batelier").items(): garder(nom, Image.open(os.path.join(JEU, "tutoriel", f"metier_{m}.png")).convert("RGBA"))
pierre = ("#5a452c", "#fff6e2", "#dcc49a")
garder("snefrou", teinter(bible("roi_assis_se"), *pierre)); garder("stele", teinter(bible("stele_cintree_peinte"), *pierre)); garder("domaines", teinter(bible("porteuse_offrandes"), *pierre))
savoir = os.path.join(JEU, "..", "data", "savoir", "images")
oies = Image.open(os.path.join(savoir, "meidoum_oies.jpg")); garder("nefermaat", tirage(oies.crop((620, 0, 990, 211)).resize((400, 228), Image.LANCZOS)))

# ---------------------------------------------------------------- les rendus
for f in sorted(glob.glob(os.path.join(R, "*.png"))):
    nom = os.path.basename(f)[:-4]; im = Image.open(f)
    if nom in ("carnet_herse", "carnet_petite"):  # le calcaire de Dahchour, plus chaud que le rendu
        r, v, b, al = im.convert("RGBA").split(); im = Image.merge("RGBA", (r.point(lambda x: min(255, int(x * 1.16))), v.point(lambda x: min(255, int(x * 1.04))), b.point(lambda x: int(x * 0.82)), al))
    if nom.startswith("carnet_"): garder({"tronc": "cedre"}.get(nom[7:], nom[7:]), im.convert("RGBA")); continue
    if nom.split("_")[-1] in ("devant", "couvercle"): im.convert("RGBA").save(os.path.join(K, "tableaux", nom + ".webp"), quality=92, method=6); continue
    im.convert("RGB").save(os.path.join(K, "tableaux", nom + ".webp"), quality=88, method=6)
    if nom == "voute": garder("voute", coin(im, 0.32, 0, 0.68, 0.853, (315, 420)))
    if nom == "vent": garder("lanterne", coin(im, 0.36, 0.44, 0.60, 0.80, (400, 338)))
    if nom == "porte_ouest": garder("fakhry", coin(im, 0.30, 0.28, 0.66, 0.70, (420, 276)))
    if nom == "vent": garder("perring", coin(im, 0.14, 0, 0.86, 1, (420, 328)))
print(sorted(os.listdir(os.path.join(K, "carnet"))), sorted(os.listdir(os.path.join(K, "tableaux"))))
