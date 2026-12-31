"""Photos d'archives de Djéser. Usage : python3 photos.py DOSSIER_DES_ORIGINAUX
Lit <id>.jpg pour chaque photo, la recadre (jamais de retouche des personnes) et écrit game/data/recit/djeser_photos.json.
Une photo absente du dossier est laissée de côté : le récit s'en passe. Licences lues sur la page de chaque fichier de Wikimedia Commons.
"""
import json, os, sys
from PIL import Image
JEU = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "game")
DEST = os.path.join(JEU, "assets/recit/djeser/photos")
DASS = "Achille Dassonville, fonds de la MMSH (CNRS, Aix-Marseille Université), MédiHAL"
LO, DP, CC0 = "Licence Ouverte 2.0", "domaine public", "CC0"
# id, recadrage en parts de l'original, légende, année, auteur ou source, licence, page
PHOTOS = [
 ("avant", None, "La pyramide avant les fouilles, photographiée par Félix Bonfils", "vers 1870-1885", "Archives photographiques du Museo Egizio, Turin", CC0, "Saqqara, Pyramid of Djoser and nearby tombs, Pictures, F. Bonfils, photo 3 of 8 - Archivio fotografico Museo Egizio, Turin INV01 002.jpg"),
 ("minutoli", None, "Le général von Minutoli, peint par Ernst Gebauer", "1823", "Ernst Gebauer", DP, "HeinrichFreiherrvonMenu.JPG"),
 ("planche", (0.085, 0.082, 0.907, 0.842), "La pyramide pendant les fouilles, dans un livre de l'époque", "vers 1930", "Wellcome Collection", "CC BY 4.0", "View of the step pyramid of Sakkara showing excavations Wellcome M0001945EA.jpg"),
 ("fouilles", None, "Les fouilles du complexe", "1934-1939", "Collection Matson, Bibliothèque du Congrès", DP, "Egypt. Sakkara. Section of the temple excavations LOC matpc.18011.jpg"),
 ("firth", None, "La galerie bleue de la tombe sud, photographiée par Cecil Firth lui-même", "vers 1928", "Cecil M. Firth, publiée par Jean Capart en 1930", DP, "Djoser-tombe-sud-firth.jpg"),
 ("statue", (0.19, 0.04, 0.83, 0.985), "La statue du roi Djéser au musée du Caire", "début du XXe siècle", "Archives photographiques du Museo Egizio, Turin", CC0, "Cairo, Egyptian Museum, Antiquities, photo 42 of 97 - Archivio fotografico Museo Egizio, Turin Album3 039 (cropped).jpg"),
 ("lauer1", (0.0635, 0.142, 0.4535, 0.838), "Jean-Philippe Lauer sur son chantier, devant les colonnes qu'il relève", "1935", DASS, LO, "Fonds Achille Dassonville (1890-1967) - Egypte - Jean-Philippe Lauer (1902-2001) pose devant l'anastylose en cours de fouilles, à l'entrée du complexe funéraire de Djéser, Saqqarah (MédiHAL 4087167).jpg"),
 ("lauer2", (0.058, 0.09, 0.482, 0.88), "Jean-Philippe Lauer au pied du mur d'enceinte", "1935", DASS, LO, "Fonds Achille Dassonville (1890-1967) - Egypte - L'architecte Jean-Philippe Lauer (1902-2001) à coté du complexe funéraire de Djéser à Saqqarah (MédiHAL 4100603).jpg"),
 ("vue1935", (0.53, 0.085, 0.963, 0.90), "La pyramide et les premières colonnes relevées, pendant les travaux de Lauer", "1935", DASS, LO, "Fonds Achille Dassonville (1890-1967) - Egypte - Vue sur le complexe funéraire de Djoser et la pyramide à degrés à Saqqarah (MédiHAL 4100708).jpg"),
 ("fete", (0.008, 0.012, 0.992, 0.985), "Les chapelles de la fête royale, au pied de la pyramide", "XXe siècle", "Archives photographiques du Museo Egizio, Turin", CC0, "Saqqara, Pyramid of Djoser and nearby tombs, Pictures, photo 6 of 8 - Archivio fotografico Museo Egizio, Turin INV87 002.jpg"),
]
os.makedirs(DEST, exist_ok=True); liste = []
for id, coupe, legende, annee, source, licence, page in PHOTOS:
    f = os.path.join(sys.argv[1], id + ".jpg")
    if id == "avant": f = os.path.join(JEU, "data/savoir/images/djeser_bonfils.jpg")  # déjà livrée avec les fiches
    if not os.path.exists(f) or open(f, "rb").read(2) != b"\xff\xd8": print("absente :", id); continue
    im = Image.open(f).convert("RGB")
    if coupe: im = im.crop(tuple(round(v * (im.width, im.height)[k % 2]) for k, v in enumerate(coupe)))
    im.thumbnail((1500, 1200), Image.LANCZOS); im.save(os.path.join(DEST, id + ".webp"), quality=88, method=6)
    liste.append({"id": id, "image": f"res://assets/recit/djeser/photos/{id}.webp", "legende": legende, "annee": annee, "source": source, "licence": licence, "page": "https://commons.wikimedia.org/wiki/File:" + page.replace(" ", "_")})
# Pages « Jean-Philippe Lauer » et « Cecil Firth » du carnet : un petit tirage recadré, sur lui ou sur la statue qu'il a trouvée.
for page, photo, (x0, y0, x1, y1) in (("lauer", "lauer1", (0.46, 0.50, 0.76, 0.88)), ("firth", "statue", (0.06, 0.02, 0.88, 0.40))):
    im = Image.open(os.path.join(DEST, photo + ".webp")); w, h = im.size
    im = im.crop((round(w * x0), round(h * y0), round(w * x1), round(h * y1))).resize((325, 343), Image.LANCZOS)
    tirage = Image.new("RGB", (349, 367), (241, 234, 217)); tirage.paste(im, (12, 12))
    tirage.save(os.path.join(JEU, "assets/recit/djeser/carnet/" + page + ".webp"), quality=90)
json.dump(liste, open(os.path.join(JEU, "data/recit/djeser_photos.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=1)
print(len(liste), "photos")
