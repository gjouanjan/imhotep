#!/usr/bin/env python3
"""Images de Khéphren : carnet et tableaux. Les petits tirages de photos viennent de photos.py.
Usage : python3 images_khephren.py CHEMIN/imhotep-images/inspiration/decoupes DOSSIER_DES_RENDUS   (rendus de tableaux_khephren.py, <scène>.png)
"""
import glob, os, shutil, sys
from PIL import Image
D, R = sys.argv[1:3]
JEU = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "game", "assets"); K = os.path.join(JEU, "recit", "khephren")
for d in ("carnet", "tableaux"): os.makedirs(os.path.join(K, d), exist_ok=True)
def bible(n): return Image.open(glob.glob(f"{D}/bible/*/{n}.png")[0]).convert("RGBA")
def garder(nom, im, cote=420): im = im.crop(im.getbbox()); im.thumbnail((cote, cote), Image.LANCZOS); im.save(os.path.join(K, "carnet", nom + ".webp"), quality=90)
def coin(im, x0, y0, x1, y1, taille):
    im = im.crop((round(im.width * x0), round(im.height * y0), round(im.width * x1), round(im.height * y1))).resize(taille, Image.LANCZOS); t = Image.new("RGB", (im.width + 24, im.height + 24), (241, 234, 217)); t.paste(im.convert("RGB"), (12, 12)); return t.convert("RGBA")

for nom, b in dict(eleveur="enclos_chevres", ville="four_pain").items(): garder(nom, bible(b))
for nom, (d, f) in dict(corde=("djeser", "cordeau"), pilote=("rhomboidale", "marin"), arpenteur=("kheops", "arpenteur"), sculpteur=("kheops", "tailleur")).items(): shutil.copy(os.path.join(JEU, "recit", d, "carnet", f + ".webp"), os.path.join(K, "carnet", nom + ".webp"))
garder("sphinx", Image.open(glob.glob(f"{D}/../sprites_generes/hd/*/mon_sphinx_stage04_v02.png")[0]).convert("RGBA"))   # le Sphinx à l'état de chantier
shutil.copy(os.path.join(JEU, "recit/kheops/tableaux/sarcophage_couvercle.webp"), os.path.join(K, "tableaux/tombeau_couvercle.webp"))   # le même couvercle de granit
NOMS = {"fond": "tombeau_fond", "devant": "tombeau_devant"}
for f in sorted(glob.glob(os.path.join(R, "*.png"))):
    nom = os.path.basename(f)[:-4]; im = Image.open(f)
    if nom.startswith("carnet_"): garder(nom[7:], im.convert("RGBA")); continue
    im.convert("RGBA" if nom == "devant" else "RGB").save(os.path.join(K, "tableaux", NOMS.get(nom, nom) + ".webp"), quality=88, method=6)
    if nom == "temple": garder("temple", coin(im, 0.05, 0.05, 0.65, 0.95, (420, 354)))
print(sorted(os.listdir(os.path.join(K, "carnet"))), sorted(os.listdir(os.path.join(K, "tableaux"))))
