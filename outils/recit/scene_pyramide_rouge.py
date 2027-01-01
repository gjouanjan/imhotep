"""Mise en scène du récit de la pyramide rouge, et les dix-huit trouvailles du carnet.

Mêmes règles que scene_djeser.py. Tranches de pierres : 1 les grandes assises, 2 les trois salles, 3 le cœur jusqu'à 70 m, 4 vers la pointe.
« enceinte » élève ici le temple de l'est ; « fermeture » : 1 le roi repose dans la chambre, 2 le sol est arraché et l'escalier des visiteurs est posé.
"""
def p(t, lieu, zoom): return {"t": t, "lieu": lieu, "zoom": zoom}
def c(t, lieu, zoom): return {**p(t, lieu, zoom), "coupe": True}
def q(id, de, a=1.0): return {"id": id, "de": de, "a": a}
def r(de, a, lieu, texte, vers): return {"de": de, "a": a, "lieu": lieu, "texte": texte, "vers": list(vers)}
FULL = ["traineaux", "carriere"]

SCENE = {
 # ------------------------------------------------------------ pourquoi
 (0, 0): dict(plans=[p(0, "vallee", 0.34), p(0.55, "village:2,-8", 0.5), p(1, "village:4,-2", 1.1)], croquis=[q("photo:statue", 0.03, 0.40), q("nom_rouge", 0.42)], saison="shemou", pause=5),
 (0, 1): dict(plans=[p(0, "monument", 0.42), p(1, "monument", 0.6)], croquis=[q("lecons", 0.03)], pause=5),
 (0, 2): dict(plans=[p(0, "monument:0,8", 0.40), p(0.5, "monument:8,44", 0.36), p(1, "monument:7,36", 0.30)], pause=5),
 # ------------------------------------------------------------ défis
 (1, 0): dict(plans=[p(0, "monument", 0.5), p(1, "monument", 0.62)], croquis=[q("large", 0.05)], acteurs=["carriere"], pause=5),
 (1, 1): dict(plans=[p(0, "quai:-10,2", 0.6), p(1, "quai:-3,0", 1.0)], croquis=[q("deux_chantiers", 0.04)], acteurs=["carriere", "bateaux"], pause=5),
 (1, 2): dict(plans=[p(0, "carriere", 1.2), p(1, "carriere:0,2", 2.0)], croquis=[q("trois_salles", 0.05)], acteurs=["carriere"], pause=5),
 # ------------------------------------------------------------ construction
 (2, 0): dict(etat={"terrain": 1}, pendant=[0.02, 0.95], plans=[p(0, "monument", 0.5), p(0.45, "monument:-4,2", 1.3), p(1, "monument", 0.46)], acteurs=["carriere"], pause=8),
 (2, 1): dict(plans=[p(0, "monument:-9,9", 1.0), p(0.5, "monument:-9,10", 1.9), p(1, "monument:-6,6", 1.2)], croquis=[q("date", 0.16)], acteurs=["carriere"], pause=6),
 (2, 2): dict(etat={"pierres": 1}, debut={"rampe": 1}, pendant=[0.0, 0.97], plans=[p(0, "monument", 0.55), p(0.45, "monument:-9,1", 1.2), p(1, "monument", 0.46)], acteurs=FULL, pause=14),
 (2, 3): dict(plans=[p(0, "carriere:2,0", 0.8), p(0.4, "carriere", 2.2), p(1, "carriere:0,1", 3.0)], acteurs=FULL, pause=6),
 (2, 4): dict(plans=[p(0, "quai:4,0", 0.6), p(0.5, "quai", 1.5), p(1, "quai:-12,3", 0.5)], acteurs=FULL + ["bateaux"], saison="akhet", pause=7),
 (2, 5): dict(plans=[p(0, "attelage", 2.6), p(0.5, "attelage", 3.0), p(1, "monument:-6,0", 0.8)], croquis=[q("lits_plats", 0.24)], acteurs=FULL, pause=7),
 (2, 6): dict(etat={"pierres": 1.6}, pendant=[0.06, 0.98], plans=[p(0, "monument", 0.5), p(0.12, "monument", 0.5), p(0.36, "salle:antichambre_1", 2.6), p(0.66, "salle:antichambre_2", 2.4), p(1, "salle:chambre:0,-1", 2.4)], vue="interieur", bascule=0.09, acteurs=FULL, pause=12),
 (2, 7): dict(etat={"pierres": 2}, pendant=[0.0, 0.94], plans=[p(0, "salle:chambre:0,-1", 2.4), p(0.4, "salle:chambre", 3.6), p(1, "salle:antichambre_2", 2.2)], vue="interieur", croquis=[q("onze_rangs", 0.08)], acteurs=FULL, pause=10),
 (2, 8): dict(plans=[p(0, "salle:antichambre_2", 2.6), p(0.45, "salle:antichambre_2:1,-1", 3.4), p(0.7, "salle:couloir_haut", 4.6), p(1, "salle:couloir_haut:-1,1", 3.6)], vue="interieur", croquis=[q("porte_perchee", 0.10)], acteurs=FULL, pause=7),
 (2, 9): dict(etat={"pierres": 2.35}, plans=[p(0, "ville:-3,-2", 0.8), p(0.5, "ville", 1.7), p(1, "ville:2,0", 1.4)], acteurs=FULL, pause=8),
 (2, 10): dict(etat={"pierres": 3}, pendant=[0.0, 0.96], plans=[p(0, "monument:0,-1", 0.6), p(0.42, "monument:0,-2", 0.45), p(0.55, "monument:0,-2", 0.45), p(0.78, "salle:antichambre_2", 2.4), p(1, "salle:antichambre_2", 3.0)], vue="interieur", bascule=0.5, acteurs=FULL, pause=18),
 (2, 11): dict(plans=[p(0, "monument:-5,2", 0.8), p(1, "monument:0,-1", 0.42)], croquis=[q("quatre_ans", 0.04)], acteurs=FULL + ["bateaux"], pause=6),
 (2, 12): dict(etat={"pierres": 3.9}, pendant=[0.02, 0.98], plans=[p(0, "monument:-3,-3", 0.55), p(0.5, "sommet:0,2", 1.3), p(1, "sommet:0,2", 1.6)], acteurs=FULL + ["bateaux"], pause=16),
 (2, 13): dict(etat={"pierres": 4}, pendant=[0.0, 0.5], plans=[p(0, "sommet:0,1", 1.8), p(0.55, "sommet", 2.4), p(1, "monument:0,-3", 0.42)], croquis=[q("pyramidion", 0.12)], acteurs=["carriere"], pause=6),
 (2, 14): dict(etat={"habit": 1, "rampe": 0}, pendant=[0.02, 0.92], plans=[p(0, "sommet", 1.3), p(0.4, "monument:2,2", 0.55), p(1, "monument:0,-1", 0.36)], pause=16),
 (2, 15): dict(etat={"enceinte": 1}, pendant=[0.06, 0.9], plans=[p(0, "monument:6,0", 0.5), p(0.3, "temple_est", 1.8), p(0.8, "temple_est", 2.4), p(1, "temple_est:1,0", 1.6)], pause=7),
 # Les funérailles : devant la pyramide, puis dans la dernière salle ; enfin, la pyramide ouverte.
 (2, 16): dict(lumiere="couchant", tableau="convoi_rouge", plans=[p(0, "monument:12,6", 0.34), p(0.22, "cortege:-1.5,0", 4.4), p(0.55, "cortege:0.1,0", 5.4), c(0.56, "cortege:0.9,0", 5.8), p(0.80, "cortege:0,0", 3.2), p(1, "cortege:-3,2", 0.7)], cortege=[p(0, "chaussee:9,0", 0), p(0.56, "chaussee:5,-2", 0)], pause=7),
 (2, 17): dict(etat={"fermeture": 1}, plans=[p(0, "entree_nord", 1.4), p(1, "entree_nord", 1.6)], tableau="cercueil_rouge", pause=9),
 (2, 18): dict(plans=[p(0, "monument", 0.36), p(0.12, "monument", 0.36), p(0.30, "coupe", 0.40), p(0.40, "coupe", 0.40), p(0.62, "salle:antichambre_2:1,-1", 1.8), p(0.82, "salle:chambre", 2.6), p(0.98, "coupe", 0.40)], vue="coupe", bascule=0.08,
   reperes=[r(0.22, 0.52, "salle:chambre", "La chambre du roi", (-300, -70)), r(0.26, 0.52, "salle:antichambre_1", "Les deux salles jumelles", (260, 110)), r(0.86, 1, "salle:chambre", "La chambre du roi", (-300, -70))], pause=7),
 # ------------------------------------------------------------ visite
 (3, 0): dict(debut={"fermeture": 2}, plans=[p(0, "entree_nord", 0.8), p(1, "entree_nord", 1.6)], tableau="entree_rouge", pause=7),
 (3, 1): dict(plans=[p(0, "salle:entree", 3.6), p(0.75, "salle:descenderie:10,-5", 3.2), p(1, "salle:passage", 3.6)], vue="interieur", lampe=0.55, croquis=[q("photo:couloir", 0.03, 0.62)], pause=8),
 (3, 2): dict(plans=[p(0, "salle:antichambre_1", 3.0), p(1, "salle:antichambre_1", 3.4)], tableau="antichambre", pause=9),
 (3, 3): dict(plans=[p(0, "salle:couloir_antichambres", 5.4), p(0.4, "salle:antichambre_2", 3.6), p(0.62, "salle:antichambre_2", 3.2), p(1, "coupe", 0.55)], vue="interieur", lampe=0.6, croquis=[q("photo:salle", 0.03, 0.36)], pause=8),
 (3, 4): dict(plans=[p(0, "salle:antichambre_2", 3.6), p(1, "salle:couloir_haut", 4.2)], tableau="porte_haute", pause=8),
 (3, 5): dict(plans=[p(0, "salle:chambre", 3.6), p(1, "salle:chambre", 4.2)], tableau="sol_arrache", pause=10),
 # ------------------------------------------------------------ redécouverte
 (4, 0): dict(plans=[p(0, "salle:descenderie", 2.6), p(1, "salle:descenderie", 3.2)], tableau="chauves_souris", epoque=1, pause=7),
 (4, 1): dict(plans=[p(0, "salle:descenderie", 2.6), p(1, "salle:descenderie", 3.2)], tableau="hyene", epoque=1, pause=8),
 (4, 2): dict(plans=[p(0, "salle:chambre:0,3", 2.4), p(1, "salle:chambre", 3.6)], vue="interieur", lampe=0.6, croquis=[q("restes", 0.10)], pause=6),
 (4, 3): dict(plans=[p(0, "monument:-8,8", 0.7), p(1, "monument:-9,10", 1.3)], croquis=[q("dates", 0.05)], epoque=1, pause=6),
 (4, 4): dict(plans=[p(0, "temple_est", 1.4), p(1, "temple_est", 1.8)], tableau="pyramidion", epoque=1, pause=7),
 # ------------------------------------------------------------ avant et aujourd'hui
 (5, 0): dict(debut={"fermeture": 1}, plans=[p(0, "monument:-1,-3", 0.34), p(1, "monument:-1,-3", 0.40)], rideau=[[0, 1], [0.18, 1], [0.36, 0.5], [0.7, 0.5], [1, 0]], epoque=1, pause=7),
 (5, 1): dict(plans=[p(0, "monument:0,-2", 0.45), p(1, "monument:2,0", 0.8)], tableau="soir_rouge", epoque=1, pause=6),
 (5, 2): dict(plans=[p(0, "monument", 0.4), p(1, "monument:0,-2", 0.3)], tableau="suite_rouge", epoque=1, pause=6),
}

# Le monument achevé, après la visite : trois vues, et les noms posés sur les deux dernières.
ACHEVE = {"vues": [
  {"nom": "Le monument", "bulle": "La pyramide rouge, le jour où elle est finie : blanche", "lieu": "monument:0,-1", "zoom": 0.38},
  {"nom": "Où est le tombeau ?", "bulle": "La pyramide ouverte, et ses trois salles", "lieu": "coupe", "zoom": 0.40},
  {"nom": "Entrer dans la pyramide", "bulle": "Les trois salles et la porte perchée, de près", "lieu": "salle:antichambre_2:1,-1", "zoom": 2.0}],
 "reperes": [{"lieu": "salle:chambre", "texte": "La chambre du roi", "vers": [-255, -50]}, {"lieu": "salle:couloir_haut", "texte": "La porte perchée, à 7,60 m du sol", "vers": [-270, 180]},
  {"lieu": "salle:antichambre_1", "texte": "La première salle", "vers": [200, 150]}, {"lieu": "salle:antichambre_2", "texte": "La deuxième salle, sous la pointe", "vers": [85, 195]}]}

def t(id, nom, famille, etape, texte, voir, **k): return {"id": id, "nom": nom, "famille": famille, "etape": etape, "texte": texte, "voir": voir, "image": f"res://assets/recit/pyramide_rouge/carnet/{id}.webp", **k}

TROUVAILLES = [
 t("date", "La pierre datée", "Objets", "2.1", "« Année du quinzième recensement » : quelques signes rouges, tracés par un scribe pressé. Ils devaient disparaître à jamais sous la pyramide. Ce sont eux, pourtant, qui permettent de dater le chantier.", "Ces marques ont été relevées par l'équipe allemande de Rainer Stadelmann, à partir de 1982."),
 t("leviers", "Les leviers et leurs cales", "Objets", "2.12", "Une longue poutre, un point d'appui, et des cales que l'on glisse sous la pierre à chaque effort. Le bloc monte de quelques centimètres, puis on recommence. Personne ne sait si les derniers rangs ont vraiment été posés ainsi.", "Aucun des leviers de ce chantier ne nous est parvenu."),
 t("pyramidion", "Le pyramidion", "Objets", "2.13", "La pierre du sommet, taillée comme une pyramide miniature. On l'a retrouvée en morceaux, puis recollée. Elle est plus pentue que la pyramide, et les savants cherchent encore pourquoi.", "Il est posé au pied de la pyramide, du côté de l'est."),
 t("pain", "Le pain du chantier", "Objets", "2.9", "On chauffe un moule épais, on y verse la pâte, on le recouvre d'un autre moule. Le pain et la bière étaient le salaire des bâtisseurs. Sans boulangers, pas de pyramide.", "On a retrouvé de ces moules par milliers sur les chantiers de l'Ancien Empire."),
 t("echelle", "L'échelle", "Objets", "3.4", "Sept mètres et demi de mur, et rien pour grimper. Il fallait apporter son échelle, ou tailler des prises dans la pierre. Pour un voleur, c'était surtout une question : pourquoi monter, si l'on ne voit pas de porte ?", "Aujourd'hui, un escalier de bois mène les visiteurs jusqu'en haut."),
 t("coudee", "La coudée", "Objets", "1.0", "Cinquante-deux centimètres et demi : la règle de tout le chantier. La base de la pyramide en compte quatre cent vingt de chaque côté. Avec elle, on a gardé la même pente sur les quatre faces, jusqu'à la pointe.", "Des coudées de bois ou de pierre, plus récentes, sont au Louvre et à Turin."),
 t("scribe", "Le scribe du chantier", "Métiers", "2.1", "Il compte les blocs, les hommes, les pains. Il écrit la date sur les pierres, et parfois le nom de l'équipe qui les a apportées. Il écrit vite, à l'encre rouge, sans savoir qu'on le lira un jour.", "Des palettes de scribe, avec leur encre séchée, sont exposées dans tous les grands musées égyptiens."),
 t("haleur", "Le haleur", "Métiers", "2.5", "Il tire, au rythme d'un chant, sur une piste mouillée. À la fin du règne de Snéfrou, ses mains ont remué plus de pierre que celles de n'importe quel homme avant lui.", "La scène de halage la plus célèbre est peinte dans la tombe de Djéhoutihotep, à el-Bersha."),
 t("tailleur", "Le tailleur de parement", "Métiers", "2.14", "Il commence tout en haut et finit en bas. Il ne laisse derrière lui que du blanc. Presque tout son travail a disparu, emporté au Moyen Âge pour bâtir ailleurs.", "Quelques blocs lisses sont encore en place, au pied de la pyramide."),
 t("pretre", "Le prêtre du roi", "Métiers", "2.15", "Chaque jour, au pied de la face est, il pose du pain, de la bière et de la viande pour le roi mort. Le culte de Snéfrou a duré longtemps : on l'honorait encore à Dahchour des siècles plus tard.", "Il ne reste du temple que les fondations et quelques murs bas."),
 t("snefrou", "Snéfrou", "Personnes", "0.0", "Il a fait bâtir plus que tout autre roi : trois grandes pyramides, et sans doute une petite à Seïla. La dernière est la bonne. Dans les contes, il appelle ses serviteurs « mon frère » et « mon ami ».", "Sa statue est au Grand Musée égyptien, à Gizeh."),
 t("perring", "John Perring", "Personnes", "4.0", "Un ingénieur anglais, patient et précis. En 1839, il mesure les pyramides de Dahchour l'une après l'autre. Près de deux siècles plus tard, on cite encore ses chiffres.", "Ses plans ont été publiés à Londres, dans un grand livre en trois parties."),
 t("petrie", "Flinders Petrie", "Personnes", "4.1", "Il a mesuré la pyramide de Khéops mieux que personne avant lui. À Dahchour, il a dû laisser l'entrée à plus sauvage que lui. Il fait partie de ceux qui ont changé les fouilles en science.", "Un musée porte son nom, à Londres."),
 t("stadelmann", "Rainer Stadelmann", "Personnes", "4.3", "Archéologue allemand. Pendant des années, il fouille au pied de la pyramide. On lui doit le temple de l'est, le pyramidion recollé et les dates du chantier. Les pyramides de Snéfrou l'ont occupé une grande partie de sa vie.", "Ses découvertes se voient sur place, du côté est de la pyramide."),
 t("porte", "La porte perchée", "Lieux", "2.8", "Une ouverture d'un mètre à peine, à plus de sept mètres du sol. Était-ce une ruse contre les voleurs, ou une façon de garder le roi au plus haut ? On ne le sait pas vraiment.", "Dans le mur sud de la deuxième salle."),
 t("voute", "Les salles jumelles", "Lieux", "3.2", "Onze rangs de pierre qui se rapprochent, à plus de douze mètres de haut. Pas de fissure, pas d'étai. C'est la voûte de la rhomboïdale, réussie du premier coup.", "On les traverse l'une après l'autre, en venant de l'entrée."),
 t("carriere", "La carrière rouge", "Lieux", "2.3", "Un calcaire local, chargé d'un peu de fer. Il devait rester caché. C'est lui qui donne aujourd'hui à la pyramide sa couleur et son nom.", "À quelques centaines de mètres à l'ouest de la pyramide."),
 t("ville", "La ville des bâtisseurs", "Lieux", "2.9", "Un décret du roi Pépi Ier protège encore, trois siècles après Snéfrou, les habitants de la ville de ses deux pyramides. Il les dispense d'impôts et de corvées.", "Le décret est au Musée égyptien de Berlin. Les logements des ouvriers, près de la pyramide, sont en cours de fouille."),
]
