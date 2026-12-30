"""Range les images calculées par tableaux3d.py et enceinte3d.py dans le jeu. Usage : python3 ranger3d.py TABLEAUX ENCEINTE"""
import glob, json, math, os, sys
from PIL import Image, ImageEnhance
JEU = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "game")
T, M = (os.path.join(JEU, "assets/recit/djeser", d) for d in ("tableaux", "enceinte"))
os.makedirs(T, exist_ok=True); os.makedirs(M, exist_ok=True)
for f in glob.glob(os.path.join(sys.argv[1], "*.png")): Image.open(f).convert("RGB").save(os.path.join(T, os.path.basename(f)[:-3] + "webp"), quality=88, method=6)
cuts = {}
SOL = 5 * math.cos(math.radians(30)) * 128 / (10 * math.sqrt(2)) * 3  # le sol, sous le centre de l'image
for f in glob.glob(os.path.join(sys.argv[2], "*.png")):
    im = Image.open(f).convert("RGBA"); box = im.getchannel("A").point(lambda a: 255 * (a > 3)).getbbox(); box = (box[0] - 2, box[1] - 2, box[2] + 2, box[3] + 2)
    nom = os.path.basename(f)[:-4]; im.crop(box).save(os.path.join(M, nom + ".webp"), quality=92, method=6)
    cuts[nom] = [round(box[0] - im.width / 2, 1), round(box[1] - im.height / 2 - SOL, 1)]
if cuts: json.dump(cuts, open(os.path.join(JEU, "data/recit/enceinte.json"), "w"), indent=0, sort_keys=True)
print(len(cuts), "morceaux ;", len(os.listdir(T)), "tableaux")
