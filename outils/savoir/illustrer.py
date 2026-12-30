#!/usr/bin/env python3
"""Illustrations des articles et des livres du puits de savoir : python3 outils/savoir/illustrer.py CHEMIN/imhotep-images

Prend les éléments détourés de la bible (dépôt privé, inspiration/decoupes/bible) que citent game/data/savoir/articles.json et tombes/*.json, les met
à la bonne taille d'écran, et dessine les noms en hiéroglyphes avec la police Noto Sans Egyptian Hieroglyphs (licence OFL).
"""
import json, re, sys
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

R = Path(__file__).resolve().parent.parent.parent
BIBLE = Path(sys.argv[1]) / "inspiration/decoupes/bible"
OUT = R / "game/data/savoir/illustrations"
POLICE = R / "outils/hieroglyphes/NotoSansEgyptianHieroglyphs-Regular.ttf"

articles = json.loads(re.sub(r"^\s*//.*$", "", (R / "game/data/savoir/articles.json").read_text(), flags=re.M))
livres = [json.loads(f.read_text()) for f in sorted((R / "game/data/savoir/tombes").glob("*.json"))]
index = json.loads((BIBLE / "index.json").read_text())
OUT.mkdir(parents=True, exist_ok=True)
voulu = set()
def etapes(livre):
    yield from livre.get("decor", [])
    for partie in (livre["regne"], livre["visite"], livre["scene"]["etapes"], livre["voyage"], livre["galerie"]):
        yield from (e["image"] for e in partie if e.get("image") and ":" not in e["image"])


for a in articles + livres:
    for nom in ([p["fichier"] for p in a["illustrations"]] if "illustrations" in a else etapes(a)):
        voulu.add(nom)
        if (OUT / f"{nom}.webp").exists(): continue
        im = Image.open(BIBLE / index[nom]["famille"] / f"{nom}.png").convert("RGBA")
        k = min(640 / im.width, 860 / im.height, 2)          # les petits dessins sont doublés, jamais plus
        if k != 1: im = im.resize((round(im.width * k), round(im.height * k)), Image.LANCZOS)
        im.save(OUT / f"{nom}.webp", quality=88, method=6)
    if a.get("signes"):
        voulu.add(f"signes_{a['id']}")
        f = ImageFont.truetype(str(POLICE), 84)
        g, h, d, b = f.getbbox(a["signes"])
        im = Image.new("RGBA", (d - g + 8, 108), (0, 0, 0, 0))
        ImageDraw.Draw(im).text((4 - g, 54 - (h + b) / 2), a["signes"], font=f, fill=(74, 55, 40, 255))
        im.save(OUT / f"signes_{a['id']}.webp", lossless=True)
for f in OUT.glob("*.webp*"):
    if f.name.split(".")[0] not in voulu: f.unlink()
print(len(voulu), "images")
