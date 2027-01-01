"""Mise en scène du récit de la pyramide rhomboïdale, et les dix-huit trouvailles du carnet.

Mêmes règles que scene_djeser.py. Tranches de pierres : 1 pyramide aiguë, 2 enveloppe, 3 pente raide jusqu'au coude, 4 vers la pointe.
De 2 à 2,05, le passage entre les deux chambres se perce ; de 2,85 à 3, les fissures s'ouvrent et les troncs de cèdre se calent (ProfileView.cs).
"""
def p(t, lieu, zoom): return {"t": t, "lieu": lieu, "zoom": zoom}
def c(t, lieu, zoom): return {**p(t, lieu, zoom), "coupe": True}
def q(id, de, a=1.0): return {"id": id, "de": de, "a": a}
def r(de, a, lieu, texte, vers): return {"de": de, "a": a, "lieu": lieu, "texte": texte, "vers": list(vers)}
FULL = ["traineaux", "carriere"]

SCENE = {
 # ------------------------------------------------------------ pourquoi
 (0, 0): dict(plans=[p(0, "vallee", 0.34), p(0.55, "village:2,-8", 0.5), p(1, "village:4,-2", 1.1)], croquis=[q("photo:statue", 0.03, 0.40), q("noms_snefrou", 0.42)], saison="shemou", pause=5),
 (0, 1): dict(plans=[p(0, "monument", 0.42), p(1, "monument", 0.6)], croquis=[q("lisse", 0.04)], pause=5),
 (0, 2): dict(plans=[p(0, "monument", 0.32), p(1, "monument:2,0", 0.9)], pause=5),
 # ------------------------------------------------------------ défis
 (1, 0): dict(plans=[p(0, "monument", 0.6), p(1, "monument", 0.7)], croquis=[q("pentes", 0.05)], acteurs=["carriere"], pause=5),
 (1, 1): dict(plans=[p(0, "monument:0,2", 0.8), p(1, "monument", 1.1)], croquis=[q("sol", 0.05)], acteurs=["carriere"], pause=5),
 (1, 2): dict(plans=[p(0, "carriere", 1.4), p(1, "carriere:0,2", 2.4)], croquis=[q("encorbellement", 0.08)], acteurs=["carriere"], pause=5),
 # ------------------------------------------------------------ construction
 (2, 0): dict(etat={"terrain": 1}, pendant=[0.02, 0.95], plans=[p(0, "monument", 0.6), p(0.45, "monument:-4,2", 1.4), p(1, "monument", 0.55)], acteurs=["carriere"], pause=8),
 (2, 1): dict(etat={"galeries": 1}, pendant=[0.04, 0.8], plans=[p(0, "monument", 0.8), p(0.24, "salle:descenderie:-8,10", 1.4), p(0.65, "salle:antichambre:-6,0", 2.2), p(1, "salle:chambre_basse:-2,0", 3.0)], vue="interieur", bascule=0.12, acteurs=["carriere"], pause=8),
 (2, 2): dict(etat={"pierres": 1}, debut={"rampe": 1}, pendant=[0.02, 0.96], plans=[p(0, "monument", 0.7), p(0.45, "monument:-9,1", 1.3), p(1, "monument", 0.55)], acteurs=FULL, pause=10),
 (2, 3): dict(plans=[p(0, "quai:4,0", 0.6), p(0.5, "quai", 1.5), p(1, "quai:-12,3", 0.5)], acteurs=FULL + ["bateaux"], saison="akhet", pause=7),
 (2, 4): dict(plans=[p(0, "quai", 1.3), p(1, "quai:2,-3", 0.8)], croquis=[q("cedre", 0.03)], acteurs=FULL + ["bateaux"], saison="akhet", pause=6),
 (2, 5): dict(etat={"rampe": 0}, pendant=[0.5, 0.6], plans=[p(0, "monument", 0.5), p(0.12, "monument", 0.5), p(0.4, "salle:entree:6,-4", 2.6), p(1, "salle:entree:9,-6", 3.2)], vue="interieur", bascule=0.09, croquis=[q("joint", 0.22)], acteurs=FULL, pause=7),
 (2, 6): dict(etat={"bande": 1, "pierres": 2, "rampe": 1}, enchaine={"bande": [0.0, 0.32], "rampe": [0.33, 0.35], "pierres": [0.34, 0.97]}, plans=[p(0, "monument:0,2", 1.0), p(0.34, "monument:-8,2", 0.9), p(1, "monument:-1,-1", 0.5)], acteurs=FULL, pause=18),
 (2, 7): dict(etat={"pierres": 2.05}, pendant=[0.68, 0.92], plans=[p(0, "monument", 0.5), p(0.12, "monument", 0.5), p(0.36, "salle:chambre_haute", 3.2), p(0.62, "salle:chambre_haute:-1,-3", 2.8), p(1, "salle:tunnel", 4.4)], vue="interieur", bascule=0.09, acteurs=FULL, pause=8),
 (2, 8): dict(etat={"pierres": 2.85}, pendant=[0.0, 0.98], plans=[p(0, "attelage", 2.8), p(0.4, "attelage", 3.0), p(0.62, "monument:-6,0", 0.7), p(1, "monument:0,-1", 0.45)], acteurs=FULL, pause=16),
 (2, 9): dict(etat={"pierres": 3}, pendant=[0.05, 0.82], plans=[p(0, "salle:chambre_basse:2,4", 2.6), p(0.3, "salle:chambre_basse:0,3", 3.4), p(0.5, "salle:chambre_haute", 3.8), p(1, "salle:chambre_haute", 4.6)], vue="interieur", acteurs=FULL, pause=8),
 (2, 10): dict(plans=[p(0, "monument:0,-1", 0.6), p(0.4, "sommet:0,-1", 0.8), p(1, "monument:0,-2", 0.5)], croquis=[q("coude", 0.04)], acteurs=["carriere"], pause=7),
 (2, 11): dict(etat={"pierres": 4}, pendant=[0.0, 0.88], plans=[p(0, "monument:-2,-2", 0.55), p(0.5, "monument:0,-3", 0.7), p(0.85, "sommet:0,2", 1.8), p(1, "monument:0,-1", 0.42)], croquis=[q("lits", 0.03, 0.42)], acteurs=FULL + ["bateaux"], pause=16),
 (2, 12): dict(etat={"habit": 1, "rampe": 0}, pendant=[0.02, 0.92], plans=[p(0, "sommet", 1.4), p(0.4, "monument:2,2", 0.6), p(1, "monument:0,-1", 0.40)], pause=15),
 (2, 13): dict(plans=[p(0, "monument:0,6", 0.5), p(0.45, "satellite", 1.5), p(1, "satellite", 1.9)], croquis=[q("satellite", 0.2)], pause=6),
 (2, 14): dict(plans=[p(0, "monument:0,-1", 0.40), p(1, "monument:0,-6", 0.34)], croquis=[q("rouge", 0.04)], pause=6),
 # Les funérailles : devant la pyramide, puis dans la pyramide rouge ; enfin, les deux chambres vides.
 (2, 15): dict(tableau="convoi_rhomboidale", plans=[p(0, "monument:10,2", 0.36), p(0.22, "cortege:0,-0.3", 4.6), p(0.50, "cortege:0,-0.9", 5.2), c(0.51, "cortege:0,0.5", 5.6), p(0.80, "cortege:0,2.6", 4.6), p(1, "cortege:-6,-1", 0.5)], cortege=[{**p(0, "chaussee:9.5,11", 0), "vers": "nord"}, {**p(0.51, "chaussee:9.5,6", 0), "vers": "nord"}], pause=7),
 (2, 16): dict(plans=[p(0, "entree_nord", 1.4), p(1, "entree_nord", 1.6)], tableau="cercueil", pause=9),
 (2, 17): dict(plans=[p(0, "monument", 0.42), p(0.14, "monument", 0.42), p(0.34, "coupe", 0.42), p(0.42, "coupe", 0.42), p(0.62, "salle:couloir_ouest", 1.9), p(0.80, "salle:couloir_ouest", 2.1), p(0.97, "coupe", 0.42)], vue="coupe", bascule=0.1,
   reperes=[r(0.26, 1, "salle:chambre_haute", "La chambre haute, dans la pierre", (330, -60)), r(0.32, 1, "salle:chambre_basse", "La chambre basse, 22 m sous le sol", (-300, 40))], pause=7),
 # ------------------------------------------------------------ visite
 (3, 0): dict(plans=[p(0, "entree_nord", 0.8), p(1, "entree_nord", 1.6)], tableau="porte_nord", pause=7),
 (3, 1): dict(plans=[p(0, "salle:entree", 3.6), p(0.62, "salle:descenderie:12,-6", 3.0), p(0.68, "salle:entree:3,-2", 4.6), p(1, "salle:entree:4,-3", 5.4)], vue="interieur", lampe=0.55, croquis=[q("photo:couloir", 0.05, 0.45)], pause=8),
 (3, 2): dict(plans=[p(0, "salle:chambre_basse", 3.0), p(1, "salle:chambre_basse", 3.4)], tableau="voute", pause=9),
 (3, 3): dict(plans=[p(0, "salle:chambre_basse:0,2", 3.6), p(0.35, "salle:tunnel", 5.6), p(1, "salle:tunnel:3,2", 6.0)], vue="interieur", lampe=0.6, pause=8),
 (3, 4): dict(plans=[p(0, "salle:chambre_haute", 3.6), p(1, "salle:chambre_haute", 4.2)], tableau="troncs", pause=10),
 (3, 5): dict(plans=[p(0, "salle:couloir_ouest", 4.6), p(1, "salle:couloir_ouest", 5.4)], vue="interieur", lampe=0.6, croquis=[q("herses", 0.08)], pause=7),
 # ------------------------------------------------------------ redécouverte
 (4, 0): dict(plans=[p(0, "salle:descenderie", 2.6), p(1, "salle:descenderie", 3.2)], tableau="vent", epoque=1, pause=8),
 (4, 1): dict(plans=[p(0, "monument:-4,-2", 0.7), p(1, "monument:-4,-3", 0.9)], tableau="porte_ouest", epoque=1, pause=8),
 (4, 2): dict(plans=[p(0, "temple_bas", 0.9), p(1, "temple_bas", 2.0)], croquis=[q("photo:temple_bas", 0.02, 0.27), q("domaines", 0.29)], pause=6),
 (4, 3): dict(plans=[p(0, "quai:-4,1", 0.5), p(0.5, "quai", 1.2), p(1, "quai:-8,2", 0.7)], acteurs=["bateaux"], saison="akhet", pause=7),
 (4, 4): dict(plans=[p(0, "salle:chambre_basse:0,6", 2.0), p(1, "salle:chambre_haute", 2.6)], vue="interieur", lampe=0.7, croquis=[q("plaques", 0.06)], pause=6),
 # ------------------------------------------------------------ avant et aujourd'hui
 (5, 0): dict(plans=[p(0, "monument:-1,-3", 0.38), p(1, "monument:-1,-3", 0.44)], rideau=[[0, 1], [0.18, 1], [0.36, 0.5], [0.7, 0.5], [1, 0]], epoque=1, pause=7),
 (5, 1): dict(plans=[p(0, "monument:0,-2", 0.5), p(1, "monument:2,0", 0.9)], croquis=[q("photo:lanzone", 0.04, 0.42), q("photo:coude", 0.46, 0.9)], epoque=1, pause=6),
 (5, 2): dict(plans=[p(0, "monument", 0.4), p(1, "monument:0,-2", 0.3)], tableau="suite_rhomboidale", epoque=1, pause=6),
}

# Le monument achevé, après la visite : trois vues, et les noms posés sur les deux dernières.
ACHEVE = {"vues": [
  {"nom": "Le monument", "bulle": "La pyramide rhomboïdale, le jour où elle est finie", "lieu": "monument:0,-1", "zoom": 0.42},
  {"nom": "Où est le tombeau ?", "bulle": "La pyramide ouverte, et ses deux chambres", "lieu": "coupe", "zoom": 0.42},
  {"nom": "Entrer dans la pyramide", "bulle": "Les deux chambres et le passage qui les relie, de près", "lieu": "salle:couloir_ouest:0,-1", "zoom": 1.9}],
 "reperes": [{"lieu": "salle:chambre_haute", "texte": "La chambre haute et ses troncs de cèdre", "vers": [320, -70]}, {"lieu": "salle:chambre_basse", "texte": "La chambre basse, 22 m sous le sol", "vers": [-300, 40]},
  {"lieu": "salle:tunnel", "texte": "Le passage percé après coup", "vers": [330, 40]}, {"lieu": "salle:couloir_ouest", "texte": "Le couloir de l'ouest, vu par le bout", "vers": [-320, -70]}]}

def t(id, nom, famille, etape, texte, voir, **k): return {"id": id, "nom": nom, "famille": famille, "etape": etape, "texte": texte, "voir": voir, "image": f"res://assets/recit/rhomboidale/carnet/{id}.webp", **k}

TROUVAILLES = [
 t("cedre", "Le tronc de cèdre", "Objets", "2.9", "Un tronc fendu en deux, long de plusieurs mètres, coincé entre deux murs. Il a fallu l'abattre au Liban, le remorquer par la mer, puis le hisser ici. Étai posé en urgence, ou support d'un aménagement funéraire ? Les savants hésitent encore.", "Les troncs sont toujours en place, dans la chambre haute."),
 t("platre", "Le plâtre des réparations", "Objets", "2.9", "Un pansement pour la pierre. Les maçons en ont rempli les fentes des chambres et des couloirs. Pour nous, c'est une preuve : la pyramide bougeait déjà pendant qu'on la bâtissait.", "On en voit des traces sur les murs des deux chambres."),
 t("maillet", "Le maillet et le ciseau", "Objets", "2.12", "Un maillet de bois, un ciseau de cuivre que l'on affûte sans arrêt. Avec cela, on a dressé quatre faces de calcaire fin, presque sans joint visible. Une bonne partie est encore là.", "Des maillets et des ciseaux de l'Ancien Empire sont exposés au Caire."),
 t("herse", "La herse à glissière", "Objets", "3.5", "Une dalle posée sur une pente, au bord du couloir. On retire la cale : elle glisse de travers et bouche le passage. L'une des deux n'a jamais bougé, retenue par sa pièce de bois.", "Dans le couloir de l'ouest, derrière la chambre haute."),
 t("stele", "La stèle au nom du roi", "Objets", "2.13", "Une grande dalle de calcaire, arrondie en haut, gravée du nom de Snéfrou. Il y en avait devant la grande pyramide, devant la petite et près du temple bas. On venait y déposer des offrandes.", "L'une d'elles est au Musée égyptien du Caire."),
 t("lanterne", "La lanterne de Perring", "Objets", "4.0", "Sans elle, on ne voit rien, et la flamme dit si l'air est bon. En octobre 1839, c'est elle qui a trahi le courant d'air venu du cœur de la pyramide.", "Perring a laissé la date de sa découverte sur le mur d'un couloir : le 20 octobre 1839."),
 t("bateau", "Le bateau de haute mer", "Objets", "2.4", "Il longe la côte jusqu'au Liban et revient chargé de troncs. La pierre de Palerme, une liste d'événements des anciens rois, parle de quarante navires pour une seule année du règne de Snéfrou.", "Le plus grand morceau de cette pierre est à Palerme, en Sicile."),
 t("macon", "Le maçon", "Métiers", "2.6", "Il a commencé une pyramide, puis il a fallu l'envelopper dans une autre. Il a appris ici, à ses dépens, ce qu'aucun maître n'aurait pu lui enseigner : comment une montagne de pierre se tasse.", "Le joint entre les deux pyramides se voit dans le couloir du nord."),
 t("carrier", "Le carrier", "Métiers", "1.2", "Il découpe la pierre tout près du chantier. Ses creux sont encore là, de deux cents à cinq cents mètres autour de la pyramide, à moitié remplis de sable.", "On les devine dans le désert, tout autour du monument."),
 t("charpentier", "Le charpentier", "Métiers", "2.10", "Traîneaux, leviers, cales, étais : sans lui, rien ne bouge et rien ne tient. Il travaille l'acacia du pays, et garde le cèdre pour les pièces qui comptent.", "Des outils de charpentier sont exposés dans tous les grands musées égyptiens."),
 t("marin", "Le marin", "Métiers", "2.3", "Il connaît le fleuve, ses bancs de sable et sa crue. Il amène le calcaire de Tourah jusqu'au fond du bassin, à l'abri du courant.", "Le bassin a été repéré sous les champs, au pied du plateau de Dahchour."),
 t("snefrou", "Snéfrou", "Personnes", "0.0", "Trois grandes pyramides, et plus de pierre remuée qu'aucun autre roi. Longtemps après sa mort, des contes le montrent simple et de bonne humeur, à se promener en barque sur son lac. Peu de pharaons ont laissé un si bon souvenir.", "Une stèle à son image, venue de Dahchour, est au Caire."),
 t("nefermaat", "Néfermaât", "Personnes", "1.0", "Fils de Snéfrou et vizir : le deuxième personnage du royaume. Le vizir dirigeait d'ordinaire les travaux du roi, et l'on pense donc qu'il a eu part à ces chantiers. Son fils, Hémiounou, s'occupera de la pyramide de Khéops.", "Les célèbres oies de Meïdoum viennent de sa tombe ; elles sont au Caire."),
 t("perring", "John Perring", "Personnes", "4.0", "Un ingénieur anglais qui mesure tout ce qu'il peut, dans la chaleur et la poussière. Ses plans des pyramides ont servi pendant plus d'un siècle.", "Son nom et une date se lisent encore dans la pyramide."),
 t("fakhry", "Ahmed Fakhry", "Personnes", "4.1", "Archéologue égyptien, amoureux du désert et des oasis. De 1951 à 1955, il fouille la pyramide, retrouve la porte de l'ouest et met au jour le temple bas avec ses sculptures.", "Ses livres sur Dahchour restent la base de tout ce que l'on sait du lieu."),
 t("voute", "La chambre basse", "Lieux", "3.2", "Dix-sept mètres de haut pour cinq de large à peine. Aucun arc, aucune poutre : seulement des rangs de pierre qui se rapprochent. On la retrouvera, agrandie, dans la Grande Galerie de Khéops.", "Au bout du couloir du nord, ouvert aux visiteurs depuis 2019."),
 t("port", "Le port de Dahchour", "Lieux", "4.3", "Un bassin de cent quarante-cinq mètres sur quatre-vingt-quinze, bordé de murs de brique. C'est l'un des plus vieux ports que l'on connaisse au pied d'une pyramide.", "Il est de nouveau sous les champs : on l'a fouillé, puis recouvert."),
 t("petite", "La petite pyramide", "Lieux", "2.13", "Vingt-six mètres de haut à l'origine. À l'intérieur, le couloir descend, puis remonte sous une voûte. On n'y a trouvé aucune trace d'enterrement.", "Juste au sud de la grande. Elle s'est ouverte aux visiteurs en même temps qu'elle, en 2019."),
]
