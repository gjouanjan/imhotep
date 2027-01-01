"""Les mises en bière et les convois peints par Guillaume (planches P230 à P244, dépôt privé), à la taille du jeu.
Usage : python3 images_funerailles.py CHEMIN/imhotep-images/inspiration/generations/P
"""
import glob, os, subprocess, sys, tempfile
from PIL import Image
P = sys.argv[1]; ICI = os.path.dirname(os.path.abspath(__file__)); JEU = os.path.join(ICI, "..", "..", "game", "assets", "recit")
def planche(n): return sorted(glob.glob(os.path.join(P, f"gen_P{n}_*.png")))[-1]
neuve = os.path.join(tempfile.mkdtemp(), "p242.png"); subprocess.run([sys.executable, os.path.join(ICI, "parement_rhomboidale.py"), planche(242), neuve], check=True)
for k, m in enumerate(("djeser", "kheops", "rhomboidale", "pyramide_rouge", "khephren")):
    for nom, f in (("depose_a", planche(230 + 2 * k)), ("depose_b", planche(231 + 2 * k)), ("convoi", neuve if m == "rhomboidale" else planche(240 + k))):
        Image.open(f).convert("RGB").resize((1920, 1080), Image.LANCZOS).save(os.path.join(JEU, m, "tableaux", nom + ".webp"), quality=86, method=6)
Image.open(planche(220)).convert("RGB").save(os.path.join(JEU, "djeser", "tableaux", "p220.webp"), quality=90, method=6)
