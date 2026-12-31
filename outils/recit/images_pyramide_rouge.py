#!/usr/bin/env python3
"""Images de la pyramide rouge : carnet et tableaux.
Usage : python3 images_pyramide_rouge.py CHEMIN/imhotep-images/inspiration/decoupes DOSSIER_DES_RENDUS   (rendus de tableaux_pyramide_rouge.py)
"""
import glob, os, shutil, sys
from PIL import Image, ImageDraw, ImageFilter, ImageFont, ImageOps
D, R = sys.argv[1:3]
JEU = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "game", "assets"); K = os.path.join(JEU, "recit", "pyramide_rouge")
for d in ("carnet", "tableaux"): os.makedirs(os.path.join(K, d), exist_ok=True)
def bible(n): return Image.open(glob.glob(f"{D}/bible/*/{n}.png")[0]).convert("RGBA")
def garder(nom, im, cote=420):
    im = im.crop(im.getbbox()); im.thumbnail((cote, cote), Image.LANCZOS); im.save(os.path.join(K, "carnet", nom + ".webp"), quality=90)
def tirage(im): t = Image.new("RGB", (im.width + 24, im.height + 24), (241, 234, 217)); t.paste(im.convert("RGB"), (12, 12)); return t.convert("RGBA")
def coin(im, x0, y0, x1, y1, taille): return tirage(im.crop((round(im.width * x0), round(im.height * y0), round(im.width * x1), round(im.height * y1))).resize(taille, Image.LANCZOS))
def chaud(im):  # le calcaire de Dahchour, plus chaud que le rendu
    r, v, b, al = im.convert("RGBA").split(); return Image.merge("RGBA", (r.point(lambda x: min(255, int(x * 1.14))), v.point(lambda x: min(255, int(x * 1.03))), b.point(lambda x: int(x * 0.84)), al))

for nom, b in dict(leviers="leviers_bloc", echelle="echelle", coudee="coudee_royale", scribe="scribe_accroupi_peint", pretre="pretre_libation", ville="maisons_jumelles").items(): garder(nom, bible(b))
rouge = bible("carriere_gradins"); r, v, b, al = rouge.split(); garder("carriere", Image.merge("RGBA", (r, v.point(lambda x: int(x * 0.80)), b.point(lambda x: int(x * 0.70)), al)))  # le calcaire de l'ouest, rougi par le fer
for nom, m in dict(pain="boulanger", haleur="haleur", tailleur="tailleur").items(): garder(nom, Image.open(os.path.join(JEU, "tutoriel", f"metier_{m}.png")).convert("RGBA"))
for nom, d in dict(snefrou="rhomboidale", perring="rhomboidale", petrie="kheops").items(): shutil.copy(os.path.join(JEU, "recit", d, "carnet", nom + ".webp"), os.path.join(K, "carnet"))

# ---------------------------------------------------------------- les rendus
for f in sorted(glob.glob(os.path.join(R, "*.png"))):
    nom = os.path.basename(f)[:-4]; im = Image.open(f)
    if nom == "carnet_date":
        # « Année, fois, quinze » : l'année du quinzième recensement, à l'encre rouge, d'un trait rapide.
        im = chaud(im); w, h = im.size; e = Image.new("L", (w, h), 0); police = ImageFont.truetype(os.path.join(JEU, "..", "fonts", "NotoSansEgyptianHieroglyphs-Regular.ttf"), round(w * 0.115))
        ImageDraw.Draw(e).text((w * 0.27, h * 0.40), "𓆳𓊗𓎆𓏾", font=police, fill=255, stroke_width=1); e = e.rotate(-3, resample=Image.BICUBIC).filter(ImageFilter.GaussianBlur(0.8))
        im.paste(Image.new("RGBA", (w, h), (158, 44, 24, 255)), (0, 0), e.point(lambda x: int(x * 0.86))); garder("date", im); continue
    if nom.startswith("carnet_"): garder(nom[7:], chaud(im)); continue
    im.convert("RGB").save(os.path.join(K, "tableaux", nom + ".webp"), quality=88, method=6)
    if nom == "antichambre": garder("voute", coin(im, 0.32, 0, 0.68, 0.853, (315, 420)))
    if nom == "porte_haute": garder("porte", coin(im, 0.36, 0.10, 0.72, 0.953, (315, 420)))
    if nom == "pyramidion": garder("stadelmann", coin(im, 0.28, 0.50, 0.86, 1, (420, 204)))
print(sorted(os.listdir(os.path.join(K, "carnet"))), sorted(os.listdir(os.path.join(K, "tableaux"))))
