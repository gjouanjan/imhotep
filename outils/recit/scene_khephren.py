"""Mise en scène du récit de Khéphren, et les dix-huit trouvailles du carnet.

Mêmes règles que scene_djeser.py. Tranches de pierres : 1 l'assise de granit et le toit de la chambre, 2 le cœur jusqu'à 76 m, 3 la pointe.
« enceinte » élève ici le temple de l'est ; « fermeture » : 1 le roi repose dans la chambre et la herse est tombée, 2 la herse est à demi relevée, le couvercle cassé.
"""
from scene_pyramide_rouge import p, c, q, r, FULL

SCENE = {
 # ------------------------------------------------------------ pourquoi
 (0, 0): dict(plans=[p(0, "vallee", 0.34), p(0.55, "village:2,-8", 0.5), p(1, "village:4,-2", 1.1)], croquis=[q("photo:statue", 0.03, 0.42), q("nom_khephren", 0.45)], saison="shemou", pause=5),
 (0, 1): dict(plans=[p(0, "monument:34,-36", 0.40), p(0.5, "monument:32,-32", 0.55), p(1, "monument:14,-16", 0.32)], pause=5),
 (0, 2): dict(plans=[p(0, "monument:16,-18", 0.32), p(1, "monument:4,-4", 0.45)], croquis=[q("plus_haut", 0.05)], pause=6),
 # ------------------------------------------------------------ défis
 (1, 0): dict(plans=[p(0, "monument", 0.5), p(1, "monument", 0.66)], croquis=[q("sol_penche", 0.04)], acteurs=["carriere"], pause=5),
 (1, 1): dict(plans=[p(0, "carriere", 1.0), p(1, "carriere:0,2", 1.7)], croquis=[q("trois_quatre_cinq", 0.04)], acteurs=["carriere"], pause=5),
 (1, 2): dict(plans=[p(0, "monument", 0.7), p(1, "monument", 0.44)], croquis=[q("quatre_aretes", 0.04)], acteurs=["carriere"], pause=5),
 # ------------------------------------------------------------ construction
 (2, 0): dict(etat={"terrain": 1}, pendant=[0.02, 0.9], plans=[p(0, "monument", 0.5), p(0.45, "monument:-4,-4", 1.2), p(1, "monument", 0.46)], croquis=[q("photo:roche", 0.62)], acteurs=["carriere"], pause=9),
 (2, 1): dict(etat={"galeries": 1}, pendant=[0.06, 0.95], plans=[p(0, "monument", 0.6), p(0.10, "monument", 0.6), p(0.4, "salle:chambre", 2.0), p(0.75, "salle:couloir_plat", 1.6), p(1, "salle:couloir_plat:10,0", 1.2)], vue="interieur", bascule=0.06, acteurs=["carriere"], pause=12),
 (2, 2): dict(etat={"pierres": 0.18}, debut={"rampe": 1}, pendant=[0.0, 0.9], plans=[p(0, "monument", 0.55), p(0.4, "monument:-9,9", 1.3), p(1, "monument:-7,8", 1.0)], croquis=[q("granit", 0.40)], acteurs=FULL, pause=9),
 (2, 3): dict(plans=[p(0, "quai:-12,3", 0.5), p(0.5, "quai", 1.5), p(1, "quai:2,0", 1.0)], acteurs=FULL + ["bateaux"], saison="akhet", pause=8),
 (2, 4): dict(etat={"pierres": 1}, pendant=[0.08, 0.95], plans=[p(0, "monument", 0.55), p(0.10, "monument", 0.55), p(0.35, "salle:chambre", 2.8), p(0.8, "salle:chambre", 3.6), p(1, "salle:chambre", 2.4)], vue="interieur", bascule=0.07, acteurs=FULL, pause=12),
 (2, 5): dict(plans=[p(0, "salle:couloir_bas_plat", 1.6), p(0.45, "salle:couloir_haut:-6,2", 1.6), p(1, "salle:couloir_plat:12,0", 1.1)], vue="interieur", croquis=[q("deux_portes", 0.05)], acteurs=FULL, pause=7),
 (2, 6): dict(etat={"pierres": 1.12}, plans=[p(0, "carriere:2,0", 0.8), p(0.4, "carriere", 2.0), p(1, "carriere:0,1", 2.8)], croquis=[q("lion", 0.22)], acteurs=FULL, pause=8),
 (2, 7): dict(etat={"pierres": 1.5}, pendant=[0.0, 0.97], plans=[p(0, "attelage", 2.6), p(0.55, "attelage", 3.0), p(1, "monument:-4,0", 0.55)], acteurs=FULL, pause=14),
 (2, 8): dict(etat={"pierres": 1.62}, plans=[p(0, "ville:-3,-2", 0.8), p(0.5, "ville", 1.7), p(1, "ville:2,0", 1.4)], acteurs=FULL, pause=8),
 (2, 9): dict(etat={"pierres": 2}, pendant=[0.0, 0.97], plans=[p(0, "monument:0,-1", 0.6), p(0.5, "sommet:0,2", 1.1), p(1, "monument:0,-2", 0.45)], croquis=[q("tourne", 0.26)], acteurs=FULL, pause=14),
 (2, 10): dict(plans=[p(0, "quai:-8,2", 0.7), p(1, "quai:-3,0", 1.1)], croquis=[q("route_pierre", 0.04)], acteurs=FULL + ["bateaux"], pause=6),
 (2, 11): dict(etat={"pierres": 3}, pendant=[0.0, 0.86], plans=[p(0, "monument:-3,-3", 0.5), p(0.4, "sommet:0,2", 1.3), p(0.85, "sommet", 2.2), p(1, "monument:0,-3", 0.40)], croquis=[q("levier", 0.22, 0.62)], acteurs=["traineaux", "carriere"], pause=16),
 (2, 12): dict(etat={"habit": 1, "rampe": 0}, pendant=[0.02, 0.92], plans=[p(0, "sommet", 1.3), p(0.4, "monument:2,2", 0.55), p(1, "monument:0,-1", 0.36)], pause=16),
 (2, 13): dict(etat={"enceinte": 1}, pendant=[0.06, 0.9], plans=[p(0, "monument:6,0", 0.5), p(0.3, "temple_est", 1.6), p(0.8, "temple_est", 2.0), p(1, "temple_est:1,0", 1.4)], croquis=[q("cinq_parties", 0.20, 0.78), q("photo:temple_haut", 0.82)], pause=8),
 (2, 14): dict(plans=[p(0, "vallee", 0.4), p(1, "vallee", 0.5)], tableau="temple_granit", pause=9),
 # Les funérailles : devant la pyramide, puis dans la chambre ; la herse tombe ; enfin, la pyramide ouverte.
 (2, 15): dict(lumiere="torches", tableau="convoi_khephren", plans=[p(0, "chaussee:8,0", 0.8), p(0.26, "cortege:-0.5,0", 5.0), p(0.50, "cortege:0.1,0", 6.0), c(0.51, "cortege:-2.3,0", 4.4), p(0.60, "cortege:0,0", 5.0), p(0.80, "cortege:0.6,0", 5.6), p(1, "cortege:0,1", 0.9)], cortege=[p(0, "chaussee:10,0", 0), p(0.51, "chaussee:6,-2", 0)], pause=7),
 (2, 16): dict(plans=[p(0, "entree_nord", 1.4), p(1, "entree_nord", 1.6)], tableau="tombeau_khephren", pause=9),
 (2, 17): dict(etat={"fermeture": 1}, pendant=[0.25, 0.85], plans=[p(0, "salle:couloir_plat:32,0", 3.0), p(0.2, "salle:couloir_plat:-29,0", 5.0), p(0.85, "salle:couloir_plat:-29,0", 6.5), p(1, "salle:couloir_haut", 2.0)], vue="interieur", lampe=0.75, pause=8),
 (2, 18): dict(plans=[p(0, "monument", 0.34), p(0.12, "monument", 0.34), p(0.32, "coupe", 0.27), p(0.44, "coupe", 0.27), p(0.72, "salle:chambre", 2.6), p(0.80, "salle:chambre", 2.8), p(1, "coupe", 0.27)], vue="coupe", bascule=0.08,
   reperes=[r(0.24, 0.52, "salle:chambre", "La chambre du roi", (-300, -90)), r(0.28, 0.52, "salle:couloir_haut", "Les deux entrées", (160, -150)), r(0.88, 1, "salle:chambre", "La chambre du roi", (-300, -90))], pause=7),
 # ------------------------------------------------------------ visite
 (3, 0): dict(debut={"fermeture": 2}, plans=[p(0, "entree_nord", 0.8), p(1, "entree_nord", 1.6)], tableau="entree_khephren", pause=8),
 (3, 1): dict(plans=[p(0, "salle:couloir_haut", 3.0), p(0.35, "salle:couloir_plat:-29,0", 6.0), p(0.6, "salle:couloir_plat:-28,0", 6.0), p(1, "salle:couloir_plat:6,0", 3.0)], vue="interieur", lampe=0.55, croquis=[q("photo:couloir", 0.56, 0.96)], pause=8),
 (3, 2): dict(plans=[p(0, "salle:couloir_bas_plat", 3.0), p(0.5, "salle:annexe", 4.6), p(1, "salle:annexe", 5.4)], vue="interieur", lampe=0.55, pause=6),
 (3, 3): dict(plans=[p(0, "salle:chambre", 3.6), p(1, "salle:chambre", 4.2)], tableau="chambre_khephren", pause=10),
 (3, 4): dict(plans=[p(0, "vallee", 0.4), p(1, "vallee", 0.5)], tableau="temple_jour", pause=9),
 # ------------------------------------------------------------ redécouverte
 (4, 0): dict(plans=[p(0, "salle:chambre", 2.4), p(1, "salle:chambre", 3.6)], vue="interieur", lampe=0.6, croquis=[q("pleine", 0.42)], pause=6),
 (4, 1): dict(plans=[p(0, "monument:-10,8", 0.5), p(1, "monument:-8,6", 0.8)], croquis=[q("photo:belzoni", 0.03, 0.50), q("decalee", 0.53)], epoque=1, pause=7),
 (4, 2): dict(plans=[p(0, "salle:couloir_plat:-29,0", 4.0), p(1, "salle:couloir_plat:-29,0", 5.0)], tableau="belzoni", epoque=1, pause=10),
 (4, 3): dict(plans=[p(0, "vallee", 0.4), p(1, "vallee", 0.5)], tableau="mariette", epoque=1, pause=9),
 (4, 4): dict(plans=[p(0, "salle:chambre", 2.8), p(1, "coupe", 0.40)], vue="coupe", croquis=[q("photo:fakhry", 0.03, 0.34), q("rayons", 0.37)], epoque=1, pause=7),
 # ------------------------------------------------------------ avant et aujourd'hui
 (5, 0): dict(debut={"fermeture": 1}, plans=[p(0, "monument:-1,-3", 0.32), p(1, "monument:-1,-3", 0.38)], rideau=[[0, 1], [0.14, 1], [0.30, 0.5], [0.7, 0.5], [1, 0]], epoque=1, pause=7),
 (5, 1): dict(plans=[p(0, "monument:0,-2", 0.45), p(1, "monument:2,0", 0.8)], tableau="coiffe", epoque=1, pause=7),
 (5, 2): dict(plans=[p(0, "monument", 0.4), p(1, "monument:0,-2", 0.3)], tableau="suite_khephren", epoque=1, pause=6),
}

# Le monument achevé, après la visite : trois vues, et les noms posés sur les deux dernières.
ACHEVE = {"vues": [
  {"nom": "Le monument", "bulle": "La pyramide de Khéphren, le jour où elle est finie", "lieu": "monument:0,-1", "zoom": 0.36},
  {"nom": "Où est le tombeau ?", "bulle": "La pyramide ouverte, et la chambre taillée dans la roche", "lieu": "coupe", "zoom": 0.27},
  {"nom": "Entrer dans la pyramide", "bulle": "La chambre du roi et son sarcophage, de près", "lieu": "salle:chambre:0,-1", "zoom": 2.6}],
 "reperes": [{"lieu": "salle:chambre", "texte": "La chambre du roi", "vers": [-255, -60]}, {"lieu": "salle:couloir_haut", "texte": "L'entrée du haut", "vers": [150, -150]},
  {"lieu": "salle:couloir_bas", "texte": "L'entrée du bas", "vers": [150, 120]}, {"lieu": "salle:annexe", "texte": "La chambre annexe", "vers": [-60, 150]}]}

def t(id, nom, famille, etape, texte, voir, **k): return {"id": id, "nom": nom, "famille": famille, "etape": etape, "texte": texte, "voir": voir, "image": f"res://assets/recit/khephren/carnet/{id}.webp", **k}

TROUVAILLES = [
 t("corde", "La corde à nœuds", "Objets", "1.1", "Trois, quatre, cinq : avec ces trois longueurs, l'angle est toujours droit, et la pente toujours la même. La pyramide de Khéphren suit ce triangle de très près. L'ont-ils fait exprès ? Beaucoup le pensent.", "La pente mesurée par Petrie est de 53 degrés et 10 minutes. Celle du triangle : 53 degrés et 8 minutes."),
 t("boules", "Les boules de dolérite", "Objets", "2.2", "Des pierres rondes, lourdes et noires, plus dures que le granit. On frappe, et la surface s'écrase en poudre. Ensuite viennent le sable, l'eau et la patience.", "On en a ramassé des centaines dans les carrières d'Assouan."),
 t("sarcophage", "Le sarcophage", "Objets", "2.16", "Un seul bloc de granit, encastré dans le sol de la chambre. Son couvercle glissait dans des rainures. Belzoni l'a trouvé de travers, et cassé.", "Il est toujours à sa place, au fond de la chambre."),
 t("herse", "La herse de granit", "Objets", "2.17", "Une dalle qui descend dans deux rainures et ferme le couloir. Il suffit de retirer les cales. Pour la remonter, il a fallu de longs leviers et beaucoup de courage.", "Dans le couloir du haut : les visiteurs passent dessous."),
 t("statue", "Le roi et le faucon", "Objets", "4.3", "Un roi assis, calme, dans une pierre sombre venue du désert de Nubie. De face, on ne voit que lui. De côté, un faucon apparaît, les ailes ouvertes autour de sa tête.", "Au musée du Caire. Elle est aussi sur les billets égyptiens de dix livres."),
 t("inscription", "La signature de Belzoni", "Objets", "4.2", "« Scoperta da G. Belzoni. 2. mar. 1818 » : découverte par G. Belzoni, le 2 mars 1818. Aujourd'hui, écrire sur un monument est interdit, et c'est très bien ainsi.", "Sur un long mur de la chambre, en lettres noires."),
 t("pilote", "Le pilote du Nil", "Métiers", "2.3", "Il connaît chaque banc de sable entre Assouan et Gizeh. Avec des dizaines de tonnes de granit à bord, il n'a pas droit à l'erreur. Il navigue le jour, et il écoute l'eau.", "Le port de Khéphren se trouvait devant son temple de la vallée."),
 t("eleveur", "L'éleveur du chantier", "Métiers", "2.8", "Il amène les bœufs, les moutons et les chèvres depuis le delta. Les archéologues ont étudié les os retrouvés dans la ville : il y avait de quoi nourrir de viande des milliers de personnes.", "Les os ont été étudiés par l'équipe de Mark Lehner, à Heit el-Ghourab."),
 t("arpenteur", "L'homme qui vise", "Métiers", "2.9", "Il ne porte rien, il ne tire rien. Il regarde. À chaque étage, il vérifie que les quatre arêtes filent toujours vers le même point. Tout le chantier attend son signe.", "Sa toute petite erreur se mesure encore, près du sommet."),
 t("sculpteur", "Le sculpteur du roi", "Métiers", "2.10", "Il a devant lui une pierre très dure et le visage d'un roi. Pas de ciseau de fer : des pierres, du sable, des mois de polissage. On ne connaît pas son nom.", "Son chef-d'œuvre est au musée du Caire."),
 t("khephren", "Khéphren", "Personnes", "0.0", "Fils de Khéops, il a régné environ vingt-cinq ans. Son nom égyptien est Khafrê. Comme son frère Djédefrê, il se fait appeler « fils de Rê », le dieu du soleil.", "Son visage est au musée du Caire, et peut-être aussi sur le Sphinx."),
 t("belzoni", "Giovanni Belzoni", "Personnes", "4.1", "Né à Padoue en 1778. Il se montre dans les foires, étudie les machines à eau, puis part en Égypte. Il y ouvre la pyramide de Khéphren et la tombe de Séthi Ier. Ses méthodes étaient rudes, mais il dessinait et notait tout.", "Ses dessins sont dans le grand livre publié à Londres en 1820."),
 t("mariette", "Auguste Mariette", "Personnes", "4.3", "Un Français venu acheter des manuscrits, et resté pour fouiller. Il dégage le temple de granit, puis crée le service des Antiquités et le premier musée du Caire, pour que les trésors restent en Égypte.", "Son tombeau est dans le jardin du musée du Caire."),
 t("alvarez", "Luis Alvarez", "Personnes", "4.4", "Prix Nobel de physique en 1968. Il a eu l'idée de regarder à travers une pyramide avec des particules venues du ciel. Il n'a rien trouvé, mais sa méthode a fait école.", "La même idée a révélé un grand vide dans la pyramide de Khéops, en 2017."),
 t("sphinx", "Le Grand Sphinx", "Lieux", "2.6", "Soixante-treize mètres de long, taillés dans la butte que les carriers avaient laissée. Il se tient juste à côté du temple de la vallée et de la chaussée de Khéphren.", "Au bas du plateau de Gizeh, tourné vers le soleil levant."),
 t("ville", "La ville des bâtisseurs", "Lieux", "2.8", "Des galeries longues de trente-cinq mètres, des boulangeries, des magasins. Un grand mur de pierre la séparait des pyramides. Les Égyptiens l'appellent aujourd'hui Heit el-Ghourab, le mur du corbeau.", "Au sud du Sphinx. Elle date des règnes de Khéphren et de Mykérinos."),
 t("temple", "Le temple de granit", "Lieux", "2.14", "Seize piliers d'un seul bloc, un sol d'albâtre, vingt-trois places pour les statues du roi. C'est l'un des temples les mieux conservés de l'Ancien Empire.", "À côté du Sphinx. On le traverse en allant le voir."),
 t("coiffe", "La coiffe", "Lieux", "5.1", "Près de la pointe, le parement de calcaire est resté en place. Trop haut, trop risqué pour ceux qui venaient prendre la pierre. C'est le meilleur moyen d'imaginer les pyramides d'autrefois.", "Levez les yeux : on la reconnaît de très loin."),
]
