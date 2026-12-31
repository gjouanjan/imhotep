"""Photos d'archives d'un récit. Usage : python3 photos.py DOSSIER_DES_ORIGINAUX [djeser|kheops|khephren|rhomboidale|pyramide_rouge]
Lit <id>.jpg pour chaque photo, la recadre (jamais de retouche des personnes) et écrit game/data/recit/<monument>_photos.json.
Une photo absente du dossier est laissée de côté : le récit s'en passe. Licences lues sur la page de chaque fichier de Wikimedia Commons.
"""
import json, os, sys
from PIL import Image
JEU = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "game")
MONUMENT = sys.argv[2] if len(sys.argv) > 2 else "djeser"
DEST = os.path.join(JEU, "assets/recit", MONUMENT, "photos")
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
BONFILS = "Maison Bonfils, Bibliothèque du Congrès"
KHEOPS = [
 ("entree", None, "L'entrée d'origine, sous ses chevrons de pierre", "1867", BONFILS, DP, "Entrée_de_la_grande_pyramide_de_Chéops_-_Bonfils._LCCN2004666759.jpg"),
 ("ascension", None, "Des touristes escaladent la Grande Pyramide", "1867", BONFILS, DP, "Ascension_de_la_grande_pyramide_par_un_touriste_-_Bonfils._LCCN2004666847.jpg"),
 ("gizeh1867", None, "Le Sphinx encore dans le sable, et les pyramides de Khéphren et de Khéops", "1867", BONFILS, DP, "Pyramides_de_Chéops_et_de_Cheffren,_le_sphynx,_et_la_temple_de_Cheffren_-_Bonfils._LCCN2004666849.jpg"),
 ("petrie1880", None, "Flinders Petrie devant le tombeau où il s'est installé, à Gizeh", "1880", "Flinders Petrie", DP, "Petrie in Giza in 1880.jpg"),
]
RHOMBOIDALE = [
 ("lepsius", (0.03, 0.03, 0.975, 0.97), "Le plan de Dahchour dressé par l'expédition de Lepsius", "1849", "Carl Richard Lepsius", DP, "Pyramiden und Todtenfeld von Dahschur (Dahshûr) (NYPL b14291191-37538).jpg"),
 ("lanzone", (0.05, 0.40, 0.98, 0.80), "La pyramide rhomboïdale", "1870", "Rodolfo Vittorio Lanzone, Archives photographiques du Museo Egizio, Turin", CC0, "Miscellanea, Dahshur, The Bent Pyramid, 1870, photo 1 of 1 - Archivio fotografico Museo Egizio, Turin Album1 009.jpg"),
 ("statue", None, "Le roi Snéfrou, au Grand Musée égyptien", "2025", "Hyspaosines", "CC BY 4.0", "King Snefru at GEM (54976260211).jpg"),
 ("stele", None, "Une stèle de Snéfrou venue de Dahchour, au musée du Caire", "2007", "Jon Bodsworth, Egypt Archive", "usage libre", "Snefru stele.jpg"),
 ("parement", None, "Le parement de calcaire, encore en place au-dessus des pierres arrachées", "2008", "Lexie", "CC BY 2.0", "Bent Pyramid Casing.jpg"),
 ("porte", None, "La porte de la face nord, vue de l'intérieur", "2007", "Ivrienen", "CC BY 3.0", "View of the outer door at the Bent Pyramid in Dahshur.jpg"),
 ("couloir", None, "Le long couloir, vu d'en bas vers l'entrée", "2021", "BrendonJH", "CC BY-SA 4.0", "Descending Passageway of the Bent Pyramid.jpg"),
 ("voute", None, "À l'intérieur de la pyramide, l'escalier des visiteurs", "2007", "Ivrienen", "CC BY 3.0", "Inside Snofrus Bent Pyramid in Dahshur (3).JPG"),
 ("troncs", None, "Des poutres de bois, dans un passage de la pyramide", "2007", "Ivrienen", "CC BY 3.0", "Wooden bars in the Bent Pyramid.jpg"),
 ("fakhry", None, "Ahmed Fakhry, au centre, entre les physiciens Luis Alvarez et Jerry Anderson", "années 1960", "Laboratoire Lawrence de Berkeley", DP, "Luis Alvarez, Ahmed Fakhry, Jerry Anderson - Pyramid Project.JPG"),
 ("temple_bas", None, "Ce qui reste du temple bas", "2000", "Roland Unger", "CC BY-SA 3.0", "DahshurBentPyrValleyTemple.jpg"),
 ("coude", None, "Le changement de pente, de près", "2023", "Darer101", "CC BY-SA 4.0", "11-degree angle change of the Bent Pyramid at Dahshur.jpg"),
]
LASCAR, BODSWORTH = "Jorge Láscar", "Jon Bodsworth, Egypt Archive"
ROUGE = [
 ("statue", None, "Le roi Snéfrou, au Grand Musée égyptien", "2025", "Hyspaosines", "CC BY 4.0", "King Snefru at GEM (54976260211).jpg"),
 ("lepsius", (0.03, 0.03, 0.975, 0.97), "Le plan de Dahchour dressé par l'expédition de Lepsius", "1849", "Carl Richard Lepsius", DP, "Pyramiden und Todtenfeld von Dahschur (Dahshûr) (NYPL b14291191-37538).jpg"),
 ("gravure1879", None, "Dahchour, dans un livre de voyage", "1879", "W. J. Loftie, collection TIMEA", "CC BY-SA 2.5", "Dashoor. (1879) - TIMEA.jpg"),
 ("petrie1880", None, "Flinders Petrie devant le tombeau où il s'était installé, à Gizeh", "1880", "Flinders Petrie", DP, "Petrie in Giza in 1880.jpg"),
 ("loin", None, "La rhomboïdale et la pyramide rouge, vues de Saqqarah", "2015", "MusikAnimal", "CC BY-SA 3.0", "Bent Pyramid and Red Pyramid from Saqqarah.JPG"),
 ("blocs", None, "Les blocs de calcaire rouge, de près", "2007", "Ivrienen", "CC BY 3.0", "Bricks of the Red Pyramid in Dahshur.jpg"),
 ("escalier", None, "La montée vers l'entrée, dans la face nord", "2012", LASCAR, "CC BY 2.0", "Entry to the Red Pyramid (The third largest granite building of the world) (14613492710).jpg"),
 ("vue", None, "Le désert, vu de l'entrée de la pyramide", "2012", LASCAR, "CC BY 2.0", "View from the entry of the Red Pyramid (14613517348).jpg"),
 ("couloir", None, "Le couloir qui descend vers les salles", "2012", LASCAR, "CC BY 2.0", "Inside the Red Pyramid - The 61m. long passage leading to the master chamber (14795442922).jpg"),
 ("voute", None, "Les rangs de pierre qui se resserrent", "2007", BODSWORTH, "usage libre", "11 red corbel 1.jpg"),
 ("encorbellement", None, "La voûte de la chambre du roi, vue du sol", "2012", LASCAR, "CC BY 2.0", "Massive corbel-vaulted ceiling of the Red Pyramid's Main burial chamber (14609359948).jpg"),
 ("salle", None, "Le passage entre les deux premières salles", "2007", BODSWORTH, "usage libre", "10 red chamber.jpg"),
 ("chambre", None, "La chambre du roi, et son sol arraché", "2000", "Roland Unger", "CC BY-SA 3.0", "DahshurRedPyrChamber.jpg"),
 ("pyramidion", None, "Le pyramidion recollé, au pied de la pyramide", "2007", BODSWORTH, "usage libre", "09 red pyramidion.jpg"),
 ("soir", None, "La pyramide rouge, au soleil du soir", "2020", "Middle East Minorities", "CC BY 4.0", "Red Pyramid at Dahshur in evening light, Egypt, 2020.jpg"),
]
KHEPHREN = [
 ("statue", (0.09, 0.06, 0.93, 0.99), "Le roi Khéphren, un faucon derrière la tête, au musée du Caire", "2015", "A. Parrot", CC0, "Khafre Enthroned, three-quarter view.JPG"),
 ("chambre", None, "La chambre du roi, son toit en pente et le sarcophage au fond", "2022", "Onceinawhile", "CC BY-SA 4.0", "Interior of Khafra Pyramid 2022.jpg"),
 ("fond", None, "Le fond de la chambre, et le sarcophage dans le sol", "2007", BODSWORTH, "usage libre", "06 khafre chamber.jpg"),
 ("sarcophage", None, "Le sarcophage de granit, encastré dans le sol, et son couvercle", "2007", BODSWORTH, "usage libre", "07 khafre coffer.jpg"),
 ("inscription", None, "« Découverte par G. Belzoni, 2 mars 1818 », en italien, sur le mur de la chambre", "2006", "Hispalois", "CC BY-SA 3.0", "PiramideKefren - interior - graffiti.JPG"),
 ("belzoni", None, "Giovanni Belzoni, peint par Jan Adam Kruseman", "1824", "Jan Adam Kruseman", DP, "Portrait of Giovanni Belzoni by Jan Adam Kruseman, 1824.jpg"),
 ("angle", None, "Un angle de la pyramide, dépouillé de son parement ; la coiffe est tout en haut", "2010", "Wknight94", "CC BY-SA 3.0", "Khafre's Pyramid 2010 closeup.jpg"),
 ("temple", None, "La pyramide, par une porte du temple de Khéphren", "2015", "Sailko", "CC BY 3.0", "Giza, tempio di chefren 02.JPG"),
 ("couloir", None, "Les couloirs, à l'endroit où les chemins se rejoignent", "2007", BODSWORTH, "usage libre", "04 khafre passage.jpg"),
 ("entree1820", None, "L'entrée trouvée par Belzoni, dessinée pour son livre", "1820", "Giovanni Battista Belzoni, image Rawpixel", "CC BY 2.0", "Plate 9 - Entrance into the Pyramid of Cephrene illustration from the kings tombs in Thebes by Giovanni Battista Belzoni (1778-1823) from Plates illustrative of the researches and operations in Egypt and Nubia (1820).jpg"),
 ("chambre1820", None, "La grande chambre, dessinée pour le livre de Belzoni", "vers 1820", "Agostino Aglio", DP, "Great Chamber in the second pyramid of Gizeh.jpg"),
 ("mariette1853", None, "Les fouilles de Mariette : une porte de granit, à gauche du Sphinx", "1853", "John Beasly Greene", DP, "John Beasly Greene (American, born France - (Pyramides de Giseh, Travaux de M. Mariette, Porte de Granit Découverte à Gauche du Sphinx Excavatio... - Google Art Project.jpg"),
 ("temple_haut", None, "Ce qui reste du temple haut, au pied de la pyramide", "2006", "HoremWeb", "CC BY-SA 4.0", "Khafre's mortuary yard.jpg"),
 ("roche", None, "Le rocher taillé autour de la pyramide, et les traces des blocs enlevés", "2007", BODSWORTH, "usage libre", "09 khafre cutting.jpg"),
 ("coiffe", None, "La pyramide et sa coiffe : le parement encore en place", "2008", "Bastique", "CC BY-SA 2.0", "Khafre from Khufu.jpg"),
 ("port", None, "Les abords du temple de la vallée, là où accostaient les bateaux", "2007", "Salamis", "CC BY-SA 3.0", "Harbour of the Valley Temple of King Khephren.jpg"),
 ("gizeh1867", None, "Le Sphinx encore dans le sable, et les pyramides de Khéphren et de Khéops", "1867", BONFILS, DP, "Pyramides_de_Chéops_et_de_Cheffren,_le_sphynx,_et_la_temple_de_Cheffren_-_Bonfils._LCCN2004666849.jpg"),
 ("fakhry", None, "Ahmed Fakhry, au centre, entre les physiciens Luis Alvarez et Jerry Anderson", "années 1960", "Laboratoire Lawrence de Berkeley", DP, "Luis Alvarez, Ahmed Fakhry, Jerry Anderson - Pyramid Project.JPG"),
]
# Photos déjà livrées avec les fiches du Puits de savoir.
LIVREES = {"avant": "djeser_bonfils", "entree": "kheops_entree", "ascension": "kheops_ascension", "gizeh1867": "khephren_temple", "lepsius": "dahchour_lepsius", "lanzone": "rhomboidale_1870"}
# Photos déjà livrées avec un autre récit.
REPRISES = {"statue": "rhomboidale/photos/statue", "lepsius": "rhomboidale/photos/lepsius", "petrie1880": "kheops/photos/petrie1880"} if MONUMENT == "pyramide_rouge" else {"fakhry": "rhomboidale/photos/fakhry"} if MONUMENT == "khephren" else {}
PHOTOS = {"kheops": KHEOPS, "rhomboidale": RHOMBOIDALE, "pyramide_rouge": ROUGE, "khephren": KHEPHREN}.get(MONUMENT, PHOTOS)
os.makedirs(DEST, exist_ok=True); liste = []
for id, coupe, legende, annee, source, licence, page in PHOTOS:
    f = os.path.join(sys.argv[1], id + ".jpg")
    if id in LIVREES: f = os.path.join(JEU, "data/savoir/images", LIVREES[id] + ".jpg")
    if id in REPRISES: f, coupe = os.path.join(JEU, "assets/recit", REPRISES[id] + ".webp"), None
    elif not os.path.exists(f) or open(f, "rb").read(2) != b"\xff\xd8": print("absente :", id); continue
    im = Image.open(f).convert("RGB")
    if coupe: im = im.crop(tuple(round(v * (im.width, im.height)[k % 2]) for k, v in enumerate(coupe)))
    im.thumbnail((1500, 1200), Image.LANCZOS); im.save(os.path.join(DEST, id + ".webp"), quality=88, method=6)
    liste.append({"id": id, "image": f"res://assets/recit/{MONUMENT}/photos/{id}.webp", "legende": legende, "annee": annee, "source": source, "licence": licence, "page": "https://commons.wikimedia.org/wiki/File:" + page.replace(" ", "_")})
# Pages « Jean-Philippe Lauer » et « Cecil Firth » du carnet : un petit tirage recadré, sur lui ou sur la statue qu'il a trouvée.
for page, photo, (x0, y0, x1, y1) in (("lauer", "lauer1", (0.46, 0.50, 0.76, 0.88)), ("firth", "statue", (0.06, 0.02, 0.88, 0.40))) if MONUMENT == "djeser" else ():
    im = Image.open(os.path.join(DEST, photo + ".webp")); w, h = im.size
    im = im.crop((round(w * x0), round(h * y0), round(w * x1), round(h * y1))).resize((325, 343), Image.LANCZOS)
    tirage = Image.new("RGB", (349, 367), (241, 234, 217)); tirage.paste(im, (12, 12))
    tirage.save(os.path.join(JEU, "assets/recit/djeser/carnet/" + page + ".webp"), quality=90)
# Rhomboïdale : Ahmed Fakhry et la stèle du roi, en petits tirages dans le carnet.
for page, photo, (x0, y0, x1, y1) in (("fakhry", "fakhry", (0.385, 0.27, 0.53, 0.465)), ("stele", "stele", (0.26, 0.03, 0.80, 0.98))) if MONUMENT == "rhomboidale" else ():
    im = Image.open(os.path.join(DEST, photo + ".webp")); w, h = im.size; im = im.crop((round(w * x0), round(h * y0), round(w * x1), round(h * y1))); im = im.resize((round(343 * im.width / im.height), 343), Image.LANCZOS)
    tirage = Image.new("RGB", (im.width + 24, 367), (241, 234, 217)); tirage.paste(im, (12, 12)); tirage.save(os.path.join(JEU, "assets/recit/rhomboidale/carnet/" + page + ".webp"), quality=90)
# Pyramide rouge : le vrai pyramidion recollé, en petit tirage dans le carnet.
if MONUMENT == "pyramide_rouge" and os.path.exists(os.path.join(DEST, "pyramidion.webp")):
    im = Image.open(os.path.join(DEST, "pyramidion.webp")); w, h = im.size; im = im.crop((round(w * 0.12), round(h * 0.26), round(w * 0.84), round(h * 0.68))); im = im.resize((round(343 * im.width / im.height), 343), Image.LANCZOS)
    tirage = Image.new("RGB", (im.width + 24, 367), (241, 234, 217)); tirage.paste(im, (12, 12)); tirage.save(os.path.join(JEU, "assets/recit/pyramide_rouge/carnet/pyramidion.webp"), quality=90)
# Khéphren : le roi, Belzoni, Mariette (ses fouilles), l'inscription, le sarcophage, la coiffe et Luis Alvarez, en petits tirages dans le carnet.
if MONUMENT == "khephren":
    os.makedirs(os.path.join(JEU, "assets/recit/khephren/carnet"), exist_ok=True)
    for page, photo, (x0, y0, x1, y1) in (("statue", "statue", (0, 0, 1, 1)), ("khephren", "statue", (0.10, 0, 0.72, 0.36)), ("belzoni", "belzoni", (0.10, 0, 0.95, 0.85)), ("mariette", "mariette1853", (0.1, 0.12, 0.9, 0.95)), ("inscription", "inscription", (0.10, 0.20, 0.95, 0.68)), ("sarcophage", "sarcophage", (0, 0.03, 1, 1)), ("coiffe", "coiffe", (0.22, 0, 0.72, 0.62)), ("alvarez", "fakhry", (0.10, 0.20, 0.36, 0.62)), ("chambre", "fond", (0, 0.05, 1, 0.95))):
        im = Image.open(os.path.join(DEST, photo + ".webp")); w, h = im.size; im = im.crop((round(w * x0), round(h * y0), round(w * x1), round(h * y1))); im.thumbnail((400, 343), Image.LANCZOS) if im.height > 343 or im.width > 400 else None
        tirage = Image.new("RGB", (im.width + 24, im.height + 24), (241, 234, 217)); tirage.paste(im, (12, 12)); tirage.save(os.path.join(JEU, "assets/recit/khephren/carnet/" + page + ".webp"), quality=90)
petrie = os.path.join(DEST, "petrie1880.webp")
if MONUMENT == "kheops" and os.path.exists(petrie):
    im = Image.open(petrie); im = im.resize((round(343 * im.width / im.height), 343), Image.LANCZOS); tirage = Image.new("RGB", (im.width + 24, 367), (241, 234, 217)); tirage.paste(im, (12, 12))
    os.makedirs(os.path.join(JEU, "assets/recit/kheops/carnet"), exist_ok=True); tirage.save(os.path.join(JEU, "assets/recit/kheops/carnet/petrie.webp"), quality=90)
json.dump(liste, open(os.path.join(JEU, f"data/recit/{MONUMENT}_photos.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=1)
print(len(liste), "photos")
