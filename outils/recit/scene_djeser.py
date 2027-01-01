"""Mise en scène du récit de Djéser : ce que l'on voit pendant chaque étape, et les dix-huit trouvailles du carnet.

« etat » donne l'état du chantier à la FIN de l'étape (voir StoryState) ; ce qui n'est pas dit ne change pas.
« plans » : la caméra glisse d'un plan au suivant ; t = part de l'étape. Un lieu s'écrit « nom » ou « nom:dx,dy » (cases de 10 m).
« pause » : secondes de spectacle après la dernière phrase.
"""
def p(t, lieu, zoom): return {"t": t, "lieu": lieu, "zoom": zoom}
def q(id, de, a=1.0): return {"id": id, "de": de, "a": a}
def r(de, a, lieu, texte, vers): return {"de": de, "a": a, "lieu": lieu, "texte": texte, "vers": list(vers)}
FULL = ["traineaux", "carriere"]

SCENE = {
 # ------------------------------------------------------------ pourquoi
 (0, 0): dict(plans=[p(0, "vallee", 0.34), p(0.55, "village:2,-8", 0.5), p(1, "village:4,-2", 1.1)], croquis=[q("noms", 0.62)], saison="shemou", pause=5),
 (0, 1): dict(plans=[p(0, "necropole", 0.55), p(1, "necropole", 1.25)], croquis=[q("mastaba", 0.42)], pause=5),
 (0, 2): dict(plans=[p(0, "monument", 0.7), p(1, "monument", 1.0)], croquis=[q("brique", 0.0)], pause=6),
 # ------------------------------------------------------------ défis
 (1, 0): dict(plans=[p(0, "carriere", 1.6), p(1, "carriere:0,2", 3.4)], croquis=[q("outils", 0.5)], acteurs=["carriere"], pause=5),
 (1, 1): dict(plans=[p(0, "monument", 0.6), p(1, "monument", 0.6)], croquis=[q("poids", 0.0)], acteurs=["carriere"], pause=5),
 (1, 2): dict(plans=[p(0, "quai", 0.45), p(1, "quai", 1.0)], croquis=[q("nil", 0.05)], acteurs=["carriere", "bateaux"], pause=6),
 # ------------------------------------------------------------ construction
 (2, 0): dict(etat={"terrain": 1}, pendant=[0.06, 0.97], plans=[p(0, "monument", 0.75), p(0.5, "monument:-1,0", 1.6), p(1, "monument", 0.95)], acteurs=["carriere"], pause=13),
 (2, 1): dict(etat={"puits": 1}, pendant=[0.05, 0.97], plans=[p(0, "puits", 2.6), p(0.28, "puits", 4.2), p(0.36, "salle:puits", 1.5), p(1, "salle:puits", 2.4)], vue="coupe", bascule=0.3, acteurs=["carriere"], pause=13),
 (2, 2): dict(etat={"caveau": 1}, pendant=[0.05, 0.85], plans=[p(0, "salle:puits", 2.6), p(1, "salle:puits", 4.2)], vue="interieur", acteurs=["carriere"], pause=9),
 (2, 3): dict(etat={"pierres": 1}, debut={"rampe": 1}, pendant=[0.03, 0.96], plans=[p(0, "monument", 0.95), p(0.45, "monument:-6,1", 1.5), p(1, "monument", 0.8)], acteurs=FULL, pause=18),
 (2, 4): dict(etat={"galeries": 1, "parure": 1, "rampe": 0}, pendant=[0.02, 0.92], plans=[p(0, "salle:galerie_est", 2.4), p(0.45, "salle:couloir_steles", 2.7), p(0.6, "salle:chambre_bleue", 4.4), p(1, "salle:chambre_bleue", 5.4)], vue="interieur", acteurs=FULL, pause=12),
 (2, 5): dict(etat={"bande": 1, "puits_est": 1, "pierres": 2}, enchaine={"bande": [0.0, 0.3], "puits_est": [0.12, 0.62], "pierres": [0.64, 0.95]}, plans=[p(0, "puits_est", 1.4), p(0.5, "puits_est", 2.3), p(1, "puits_est:-2,0", 1.1)], acteurs=["carriere"], pause=15),
 (2, 6): dict(plans=[p(0, "monument", 0.9), p(1, "monument:-1,-2", 0.55)], croquis=[q("projets", 0.3)], acteurs=["carriere"], pause=6),
 (2, 7): dict(etat={"pierres": 3}, debut={"rampe": 1}, pendant=[-0.01, 0.97], plans=[p(0, "monument", 0.7), p(0.5, "monument:-3,0", 0.75), p(1, "monument:-1,-3", 0.5)], croquis=[q("poids", 0.34, 0.72)], acteurs=FULL, pause=24),
 (2, 8): dict(plans=[p(0, "carriere:0,2", 3.2), p(0.2, "carriere:1,2", 2.8), p(0.27, "attelage", 3.0), p(0.64, "attelage", 3.2), p(0.8, "rampe", 1.1), p(1, "monument:-5,0", 0.6)], acteurs=FULL, pause=12),
 (2, 9): dict(etat={"rampe": 0, "bande": 2}, plans=[p(0, "quai:4,0", 0.6), p(0.5, "quai", 1.5), p(1, "quai:-8,2", 0.6)], acteurs=FULL + ["bateaux"], saison="akhet", pause=10),
 (2, 10): dict(etat={"pierres": 4}, debut={"rampe": 1}, pendant=[-0.01, 0.97], plans=[p(0, "monument", 0.6), p(0.4, "monument:-5,0", 0.55), p(1, "monument:-1,-4", 0.42)], acteurs=FULL + ["bateaux"], pause=26),
 (2, 11): dict(etat={"habit": 1, "rampe": 0}, pendant=[0.03, 0.9], plans=[p(0, "sommet", 1.5), p(0.45, "monument:3,3", 1.2), p(1, "monument:-1,-3", 0.44)], croquis=[q("regle", 0.08, 0.5)], pause=16),
 (2, 12): dict(etat={"enceinte": 1}, pendant=[0.02, 0.62], plans=[p(0, "enceinte", 0.36), p(0.6, "enceinte", 0.3), p(0.78, "mur_est:0,-8", 0.95), p(1, "mur_est:0,2", 0.95)], pause=14),
 # Les funérailles : la vraie porte, puis la face nord ; le corps descend dans le caveau ; enfin, où est le tombeau.
 (2, 13): dict(lumiere="aube", tableau="convoi_djeser", plans=[p(0, "entree:3.4,1", 0.9), p(0.22, "cortege:0,0", 5.4), p(0.48, "cortege:-1.4,0", 4.8), p(0.57, "cortege:-1.2,0", 4.8), {**p(0.571, "cortege:0.5,0", 5.8), "coupe": True}, p(0.84, "cortege:2.3,0", 5.2), p(1, "temple:0,-1", 1.4)], cortege=[p(0, "entree:4.6,0", 0), p(0.57, "temple:5.6,-1.4", 0)], pause=9),
 (2, 14): dict(plans=[p(0, "temple", 1.4), p(1, "temple", 1.6)], tableau="caveau", pause=8),
 (2, 15): dict(plans=[p(0, "monument:0,-2", 0.42), p(0.12, "monument:0,-1", 0.42), p(0.32, "coupe", 0.40), p(0.42, "coupe", 0.40), p(0.62, "salle:puits", 1.9), p(0.78, "salle:puits", 2.1), p(0.97, "coupe", 0.40)], vue="coupe", bascule=0.09, reperes=[r(0.24, 1, "salle:puits", "Le caveau du roi, 28 m sous la pyramide", (270, 60))], pause=8),
 # ------------------------------------------------------------ visite
 (3, 0): dict(plans=[p(0, "entree:3,1", 1.1), p(0.4, "entree", 2.2), p(1, "colonnade", 2.0)], tableau="colonnade", pause=10),
 (3, 1): dict(plans=[p(0, "salle:descenderie", 3.0), p(1, "salle:puits:0,-3", 4.2)], vue="interieur", lampe=0.55, pause=10),
 (3, 2): dict(plans=[p(0, "salle:puits", 5.0), p(1, "salle:puits", 2.8)], vue="interieur", lampe=0.8, pause=10),
 (3, 3): dict(plans=[p(0, "salle:chambre_bleue", 4.4), p(1, "salle:chambre_bleue:1,-1", 6.6)], vue="interieur", lampe=0.9, pause=10),
 (3, 4): dict(plans=[p(0, "salle:chambre_steles", 4.6), p(1, "salle:chambre_steles", 6.4)], vue="interieur", lampe=0.9, pause=10),
 (3, 5): dict(plans=[p(0, "salle:galerie_vases:-2,0", 5.0), p(1, "salle:galerie_vases:2,0", 5.6)], vue="interieur", lampe=0.9, pause=10),
 (3, 6): dict(plans=[p(0, "serdab:2,-3", 1.2), p(1, "serdab", 3.2)], tableau="serdab", pause=12),
 # ------------------------------------------------------------ redécouverte
 (4, 0): dict(plans=[p(0, "temple", 1.2), p(1, "temple", 1.6)], tableau="graffiti", pause=6),
 (4, 1): dict(plans=[p(0, "salle:puits", 3.4), p(0.35, "salle:galerie_est", 4.4), p(1, "salle:chambre_bleue", 6.0)], vue="interieur", lampe=0.34, croquis=[q("photo:minutoli", 0.11, 0.5), q("photo:avant", 0.56, 0.96)], pause=5),
 (4, 2): dict(plans=[p(0, "serdab", 2.4), p(1, "serdab", 3.0)], tableau="fouille", epoque=1, pause=12),
 (4, 3): dict(plans=[p(0, "entree", 1.4), p(1, "entree", 1.8)], tableau="socle", epoque=1, pause=6),
 (4, 4): dict(plans=[p(0, "entree:0,-2", 1.2), p(1, "colonnade", 1.6)], tableau="lauer", epoque=1, pause=10),
 # ------------------------------------------------------------ avant et aujourd'hui
 (5, 0): dict(plans=[p(0, "monument:-1,-3", 0.44), p(1, "monument:-1,-3", 0.5)], rideau=[[0, 1], [0.32, 1], [0.52, 0.5], [0.8, 0.5], [1, 0]], epoque=1, pause=7),
 (5, 1): dict(plans=[p(0, "monument:0,-3", 0.6), p(1, "monument:3,-1", 0.95)], tableau="echafaudages", epoque=1, pause=6),
 (5, 2): dict(plans=[p(0, "monument", 0.5), p(1, "monument:0,-2", 0.3)], tableau="suite", epoque=1, pause=6),
}

# Le monument achevé, après la visite : trois vues, et les noms posés sur les deux dernières.
ACHEVE = {"vues": [
  {"nom": "Le monument", "bulle": "La pyramide et son enceinte, le jour où elles sont finies", "lieu": "monument:0,-2", "zoom": 0.46},
  {"nom": "Où est le tombeau ?", "bulle": "La pyramide et, dessous, le caveau du roi", "lieu": "coupe", "zoom": 0.40},
  {"nom": "Descendre au tombeau", "bulle": "Le caveau, les chambres bleues et les galeries de près", "lieu": "salle:puits:1,1", "zoom": 2.4}],
 "reperes": [{"lieu": "salle:puits", "texte": "Le caveau du roi, 28 m sous la pyramide", "vers": [-330, 30]}, {"lieu": "salle:chambre_bleue", "texte": "La chambre bleue", "vers": [190, 40]}, {"lieu": "salle:descenderie", "texte": "Le couloir du nord", "vers": [130, -70]}]}

def t(id, nom, famille, etape, texte, voir, **k): return {"id": id, "nom": nom, "famille": famille, "etape": etape, "texte": texte, "voir": voir, "image": f"res://assets/recit/djeser/carnet/{id}.webp", **k}

TROUVAILLES = [
 t("cordeau", "Le cordeau d'arpenteur", "Objets", "2.0", "Une corde, des nœuds à intervalles égaux et des piquets : c'est l'instrument qui trace la pyramide. Deux hommes la tendent, un troisième marque l'angle. Plus tard, « tendre le cordeau » deviendra une cérémonie que le roi accomplit lui-même.", "Des cordeaux enroulés sur leurs piquets sont exposés au Musée égyptien du Caire.", lieu="monument:-6.5,5.5"),
 t("ciseau", "Le ciseau de cuivre", "Objets", "1.0", "Le cuivre est mou : après quelques coups, le tranchant s'émousse et il faut le reforger. Il suffit pourtant à tailler le calcaire. Pour le granit, on frappe avec des boules de pierre plus dure encore.", "Le British Museum et le Louvre montrent des ciseaux de l'Ancien Empire.", lieu="carriere:-0.2,1.2"),
 t("traineau", "Le traîneau", "Objets", "2.8", "Pas de roue ici : dans le sable, elle s'enfoncerait. Le traîneau de bois glisse sur ses deux patins, tiré à la corde. On en a retrouvé de vrais, enterrés près de pyramides plus tardives.", "Un traîneau de Licht, au Metropolitan Museum de New York.", lieu="entrepot:-3,-1"),
 t("bouchon", "Le bouchon de granit", "Objets", "2.2", "Trois tonnes et demie de granit, taillées comme un bouchon de carafe. Il ferme l'unique ouverture du caveau, un trou rond dans le plafond. Des cordes l'ont descendu à sa place après les funérailles.", "Il est toujours au fond du grand puits, à Saqqarah.", lieu="salle:puits:0.9,-1.6"),
 t("faience", "Le carreau de faïence", "Objets", "2.4", "Du sable, de la cendre, un peu de cuivre et du feu : voilà le bleu. Il a fallu des dizaines de milliers de carreaux, bombés comme de petits coussins. Au dos, un tenon percé permet de les lier au mur.", "Des panneaux entiers au Caire, à Berlin et au Metropolitan Museum.", lieu="salle:chambre_bleue:-1.5,0.6"),
 t("vase", "Le vase de pierre", "Objets", "3.5", "Creuser un vase dans la pierre demande des semaines, avec une tige lestée que l'on fait tourner sur du sable. Il y en avait plus de quarante mille sous la pyramide. Beaucoup avaient déjà plusieurs siècles quand on les a rangés là.", "Le musée Imhotep de Saqqarah et le Louvre en montrent plusieurs.", lieu="salle:galerie_vases:0.4,0.3"),
 t("regle", "La règle à l'ocre rouge", "Objets", "2.11", "On enduit une règle de rouge et on la pose contre la pierre. Le rouge ne marque que les bosses : il n'y a plus qu'à les enlever. On recommence jusqu'à ce que toute la face se colore d'un coup.", "Des traces d'ocre se voient encore sur des blocs de Gizeh et de Saqqarah.", lieu="monument:4,6.6"),
 t("carrier", "Le carrier", "Métiers", "2.8", "Il dégage chaque bloc en creusant une tranchée tout autour, juste assez large pour son corps. Puis il le détache du sol avec des leviers. La poussière est partout ; c'est l'un des métiers les plus durs du chantier.", "Le grand fossé qui entoure le complexe de Djéser a servi de carrière.", lieu="carriere:-0.6,2.2"),
 t("haleur", "Le haleur", "Métiers", "2.7", "Tirer ensemble, voilà tout son art. Une voix donne la cadence, et vingt hommes ne font plus qu'un seul effort. Les équipes avaient un nom, dont elles étaient fières ; on en connaît surtout un peu plus tard, à Gizeh.", "Une célèbre peinture de haleurs, dans la tombe de Djéhoutihotep, à Deir el-Bersha.", lieu="rampe:4.5,0"),
 t("verseur", "Le verseur d'eau", "Métiers", "2.8", "Il marche devant le traîneau et mouille le sable. Bien dosée, l'eau colle les grains entre eux et la charge se tire deux fois plus facilement. Trop d'eau, et tout s'embourbe.", "On le voit, debout à l'avant du traîneau, dans la tombe de Djéhoutihotep.", lieu="attelage:0.8,0.5"),
 t("macon", "Le maçon", "Métiers", "2.3", "Il connaissait la brique, il apprend la pierre. Il fait glisser chaque bloc sur un lit de mortier, puis comble les vides avec des éclats. À Saqqarah, on voit son métier changer : les pierres grossissent d'une étape à l'autre.", "Regardez la face sud de la pyramide : les lits de pierre penchent vers l'intérieur.", lieu="monument:2,4"),
 t("batelier", "Le batelier", "Métiers", "2.9", "Le courant pousse vers le nord, le vent souffle vers le sud : le Nil est une route à deux sens. Le batelier connaît les bancs de sable, qui changent chaque année. Sans lui, pas de pierre blanche ni de granit.", "Les papyrus du ouadi el-Jarf racontent les voyages de l'un d'eux, Merer, sous Khéops.", lieu="bateau:0,0"),
 t("djeser", "Djéser", "Personnes", "0.0", "Sur ses monuments, il s'appelle Netjérikhet, « au corps divin ». Le nom de Djéser n'apparaît que bien plus tard, sous la plume de visiteurs. Il a régné une vingtaine d'années, au début de la troisième dynastie.", "Sa statue est au Musée égyptien du Caire.", ecran=[0.80, 0.42]),
 t("imhotep", "Imhotep", "Personnes", "4.3", "Chancelier du roi, grand prêtre d'Héliopolis, et sans doute maître d'œuvre de la pyramide. Son nom gravé près de celui du roi est un honneur rare. Deux mille ans plus tard, on le priait comme un dieu guérisseur, et les Grecs l'ont pris pour Asclépios.", "Le socle à son nom est au musée Imhotep, à l'entrée du site de Saqqarah.", ecran=[0.50, 0.46]),
 t("firth", "Cecil Firth", "Personnes", "4.2", "Cet archéologue anglais fouille Saqqarah à partir de 1924. Il dégage l'enceinte, les colonnes et la statue du roi. Il meurt en 1931, avant d'avoir pu publier tout son travail.", "Son livre, écrit avec James Quibell, paraît en 1935 : « The Step Pyramid ».", ecran=[0.30, 0.60]),
 t("lauer", "Jean-Philippe Lauer", "Personnes", "4.4", "Architecte, il vient pour huit mois en 1926. Il reste jusqu'à sa mort, en 2001. Ce qu'il relève n'est jamais inventé : chaque bloc retrouvé reprend sa vraie place, et les parties modernes restent visibles.", "La colonnade et le mur que l'on voit aujourd'hui sont en grande partie son œuvre.", ecran=[0.72, 0.58]),
 t("porte", "La vraie porte", "Lieux", "2.12", "Quinze portes dans le mur, une seule qui s'ouvre. Elle est près de l'angle sud-est, si étroite que deux hommes y passent à peine de front. Elle n'a pas de battant : les vantaux ouverts sont sculptés dans la pierre.", "C'est encore par là que l'on entre à Saqqarah.", lieu="entree:0.6,0"),
 t("trous", "La pièce aux deux trous", "Lieux", "3.6", "On l'appelle le serdab, « la cave » en arabe. La statue du roi y est enfermée, face au nord, vers les étoiles qui ne se couchent jamais. Par les deux trous, il pouvait voir et respirer l'encens.", "Une copie de la statue est restée sur place : on peut regarder par les trous.", ecran=[0.44, 0.42]),
]
