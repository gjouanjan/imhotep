"""Mise en scène du récit de Khéops : ce que l'on voit pendant chaque étape, et les dix-huit trouvailles du carnet.

Mêmes règles que scene_djeser.py. Tranches de pierres : 1 socle, 2 chambre de la Reine, 3 Grande Galerie, 4 chambre du Roi, 5 vers le ciel, 6 pointe.
Dans la coupe, « salle:<id>:dy,dz » se décale en mètres, vers le sud et vers le haut. « fermeture » : herses, bouchons, puis sortie des hommes.
"""
def p(t, lieu, zoom): return {"t": t, "lieu": lieu, "zoom": zoom}
def c(t, lieu, zoom): return {**p(t, lieu, zoom), "coupe": True}
def q(id, de, a=1.0): return {"id": id, "de": de, "a": a}
def r(de, a, lieu, texte, vers): return {"de": de, "a": a, "lieu": lieu, "texte": texte, "vers": list(vers)}
FULL = ["traineaux", "carriere"]

SCENE = {
 # ------------------------------------------------------------ pourquoi
 (0, 0): dict(plans=[p(0, "vallee", 0.34), p(0.55, "village:2,-8", 0.5), p(1, "village:4,-2", 1.1)], croquis=[q("noms_kheops", 0.5)], saison="shemou", pause=5),
 (0, 1): dict(plans=[p(0, "monument", 0.42), p(1, "monument", 0.6)], croquis=[q("heritage", 0.06)], pause=5),
 (0, 2): dict(plans=[p(0, "monument", 0.32), p(1, "monument:2,0", 0.75)], pause=5),
 # ------------------------------------------------------------ défis
 (1, 0): dict(plans=[p(0, "carriere", 1.4), p(1, "carriere:0,2", 3.0)], croquis=[q("nombre", 0.18)], acteurs=["carriere"], pause=5),
 (1, 1): dict(plans=[p(0, "monument", 0.6), p(1, "monument", 0.6)], croquis=[q("etoiles", 0.12)], acteurs=["carriere"], pause=5),
 (1, 2): dict(plans=[p(0, "monument:0,2", 0.6), p(1, "monument", 0.5)], croquis=[q("vide", 0.22)], acteurs=["carriere"], pause=5),
 # ------------------------------------------------------------ construction
 (2, 0): dict(etat={"terrain": 1}, pendant=[0.02, 0.95], plans=[p(0, "monument", 0.6), p(0.45, "monument:-5,3", 1.3), p(1, "monument", 0.5)], acteurs=["carriere"], pause=8),
 (2, 1): dict(etat={"galeries": 1}, pendant=[0.05, 0.88], plans=[p(0, "monument:0,-8", 1.2), p(0.22, "salle:descenderie:-10,8", 1.1), p(0.7, "salle:souterraine:-6,0", 2.2), p(1, "salle:souterraine", 4.0)], vue="interieur", bascule=0.12, acteurs=["carriere"], pause=8),
 (2, 2): dict(etat={"pierres": 1}, debut={"rampe": 1}, pendant=[0.02, 0.96], plans=[p(0, "monument", 0.7), p(0.45, "monument:-10,1", 1.4), p(1, "monument", 0.5)], acteurs=FULL, pause=9),
 (2, 3): dict(plans=[p(0, "ville", 0.55), p(0.4, "ville:-6,-2", 1.1), p(1, "ville:8,-3", 1.4)], acteurs=FULL, pause=6),
 (2, 4): dict(plans=[p(0, "quai:4,0", 0.6), p(0.5, "quai", 1.5), p(1, "quai:-8,2", 0.6)], croquis=[q("merer", 0.02, 0.62)], acteurs=FULL + ["bateaux"], saison="akhet", pause=7),
 (2, 5): dict(etat={"pierres": 2}, pendant=[0.02, 0.8], plans=[p(0, "monument", 0.42), p(0.14, "monument", 0.42), p(0.36, "salle:reine:-6,0", 2.0), p(1, "salle:reine", 4.6)], vue="interieur", bascule=0.1, acteurs=FULL, pause=8),
 (2, 6): dict(etat={"pierres": 3}, pendant=[0.02, 0.9], plans=[p(0, "salle:galerie:-10,-6", 2.4), p(0.6, "salle:galerie:4,2", 2.4), p(1, "salle:galerie", 2.0)], vue="interieur", acteurs=FULL, pause=8),
 (2, 7): dict(plans=[p(0, "quai:-3,1", 1.4), p(0.24, "quai:-9,2", 1.0), {**p(0.241, "attelage", 2.6), "coupe": True}, p(0.8, "attelage", 3.0), p(1, "monument:-6,0", 0.5)], acteurs=FULL + ["bateaux"], pause=8),
 (2, 8): dict(etat={"pierres": 4}, pendant=[0.02, 0.92], plans=[p(0, "salle:roi", 5.0), p(0.3, "salle:roi", 4.6), p(0.7, "salle:decharge:0,-3", 3.0), p(1, "salle:roi:-6,2", 2.0)], vue="interieur", acteurs=FULL, pause=8),
 (2, 9): dict(etat={"pierres": 5}, pendant=[-0.01, 0.98], plans=[p(0, "monument:-2,0", 0.5), p(0.3, "monument:0,2", 0.6), p(0.62, "monument:2,1", 0.62), p(1, "monument:0,-1", 0.38)], acteurs=FULL + ["bateaux"], pause=20),
 (2, 10): dict(etat={"pierres": 6}, pendant=[0.02, 0.72], plans=[p(0, "monument", 0.5), p(0.2, "sommet:0,1", 2.6), p(0.75, "sommet", 3.2), p(1, "monument", 0.36)], croquis=[q("levier", 0.06, 0.46)], acteurs=FULL, pause=8),
 (2, 11): dict(etat={"habit": 1, "rampe": 0}, pendant=[0.02, 0.92], plans=[p(0, "sommet", 1.6), p(0.4, "monument:2,2", 0.6), p(1, "monument", 0.36)], pause=16),
 # Les funérailles : la chaussée, la face nord, la chambre de granit ; puis on ferme ; enfin, où est le tombeau.
 (2, 12): dict(tableau="convoi_kheops", plans=[p(0, "quai:3,1", 0.7), p(0.24, "quai:0.4,0.6", 2.6), p(0.40, "quai:0.3,0", 4.0), c(0.41, "cortege:0,0", 5.2), p(0.54, "cortege:-1.6,0", 4.8), p(0.66, "cortege:0.8,0", 5.6), p(0.88, "cortege:2.5,0", 5.0), p(1, "cortege:-2,0", 1.0)], cortege=[{**p(0, "quai:1.2,0", 0), "vers": "barque"}, p(0.41, "chaussee:8,0", 0)], pause=7),
 (2, 13): dict(plans=[p(0, "entree_nord", 1.4), p(1, "entree_nord", 1.6)], tableau="sarcophage", pause=9),
 (2, 14): dict(etat={"fermeture": 1}, pendant=[0.04, 0.93], plans=[p(0, "salle:antichambre", 6.0), p(0.28, "salle:antichambre", 5.0), p(0.42, "salle:couloir_montant:4,2", 2.6), p(0.62, "salle:couloir_montant", 2.8), p(0.76, "salle:puits:0,-8", 2.4), p(1, "salle:puits_bas:0,-4", 2.0)], vue="interieur", pause=8),
 (2, 15): dict(plans=[p(0, "monument", 0.40), p(0.14, "monument", 0.40), p(0.34, "coupe", 0.36), p(0.42, "coupe", 0.36), p(0.62, "salle:roi", 1.5), p(0.80, "salle:roi", 1.7), p(0.97, "coupe", 0.36)], vue="coupe", bascule=0.1, reperes=[r(0.26, 1, "salle:roi", "La chambre du roi, 43 m au-dessus du sol", (330, -60))], pause=7),
 # ------------------------------------------------------------ visite
 (3, 0): dict(debut={"fermeture": 2}, plans=[p(0, "entree_nord", 0.8), p(1, "entree_nord", 1.6)], tableau="entree", pause=7),
 (3, 1): dict(plans=[p(0, "salle:descenderie:-14,8", 2.6), p(0.4, "salle:couloir_bas:-6,2", 3.4), p(1, "salle:souterraine", 5.0)], vue="interieur", lampe=0.55, pause=9),
 (3, 2): dict(plans=[p(0, "salle:couloir_montant", 3.4), p(0.4, "salle:couloir_reine", 3.2), p(0.7, "salle:reine", 5.0), p(1, "salle:reine", 5.8)], vue="interieur", lampe=0.8, pause=8),
 (3, 3): dict(plans=[p(0, "salle:galerie", 2.0), p(1, "salle:galerie", 2.4)], tableau="galerie", pause=10),
 (3, 4): dict(plans=[p(0, "salle:roi", 4.6), p(1, "salle:roi", 5.6)], tableau="chambre", pause=9),
 (3, 5): dict(plans=[p(0, "salle:roi:0,2", 3.4), p(1, "salle:decharge", 4.4)], vue="interieur", lampe=0.9, pause=8),
 # ------------------------------------------------------------ redécouverte
 (4, 0): dict(plans=[p(0, "salle:couloir_montant:-8,0", 2.6), p(1, "salle:couloir_montant", 3.4)], vue="interieur", lampe=0.45, croquis=[q("tunnel", 0.3)], pause=5),
 (4, 1): dict(plans=[p(0, "salle:decharge", 3.6), p(1, "salle:decharge", 4.4)], tableau="marques", epoque=1, pause=8),
 (4, 2): dict(plans=[p(0, "monument", 0.5), p(1, "monument", 0.6)], tableau="petrie", epoque=1, pause=7),
 (4, 3): dict(plans=[p(0, "monument:0,8", 0.6), p(1, "monument:0,8", 0.8)], tableau="barque", epoque=1, pause=8),
 (4, 4): dict(plans=[p(0, "quai", 0.8), p(1, "quai", 1.2)], tableau="papyrus", epoque=1, pause=6),
 (4, 5): dict(plans=[p(0, "salle:galerie:0,6", 1.6), p(1, "salle:galerie:0,8", 2.0)], vue="interieur", lampe=0.7, croquis=[q("muons", 0.1)], pause=6),
 # ------------------------------------------------------------ avant et aujourd'hui
 (5, 0): dict(plans=[p(0, "monument:-1,-3", 0.36), p(1, "monument:-1,-3", 0.42)], rideau=[[0, 1], [0.18, 1], [0.36, 0.5], [0.7, 0.5], [1, 0]], epoque=1, pause=7),
 (5, 1): dict(plans=[p(0, "monument:0,-3", 0.4), p(1, "monument:0,-1", 0.5)], croquis=[q("hauteurs", 0.03)], epoque=1, pause=6),
 (5, 2): dict(plans=[p(0, "monument", 0.4), p(1, "monument:0,-2", 0.3)], tableau="suite_kheops", epoque=1, pause=6),
}

# Le monument achevé, après la visite : trois vues, et les noms posés sur les deux dernières.
ACHEVE = {"vues": [
  {"nom": "Le monument", "bulle": "La Grande Pyramide, le jour où elle est finie", "lieu": "monument:0,-1", "zoom": 0.38},
  {"nom": "Où est le tombeau ?", "bulle": "La pyramide ouverte, et la chambre du roi en son cœur", "lieu": "coupe", "zoom": 0.36},
  {"nom": "Entrer dans la pyramide", "bulle": "La Grande Galerie et les chambres de près", "lieu": "salle:galerie:0,2", "zoom": 1.7}],
 "reperes": [{"lieu": "salle:roi", "texte": "La chambre du roi, 43 m au-dessus du sol", "vers": [330, -60]}, {"lieu": "salle:galerie", "texte": "La Grande Galerie", "vers": [-260, -90]},
  {"lieu": "salle:reine", "texte": "La chambre dite de la Reine", "vers": [320, 40]}, {"lieu": "salle:souterraine", "texte": "La chambre inachevée, 30 m sous terre", "vers": [330, 30]}]}

def t(id, nom, famille, etape, texte, voir, **k): return {"id": id, "nom": nom, "famille": famille, "etape": etape, "texte": texte, "voir": voir, "image": f"res://assets/recit/kheops/carnet/{id}.webp", **k}

TROUVAILLES = [
 t("fil", "Le fil à plomb", "Objets", "1.1", "Une ficelle, un poids de pierre, et la verticale est trouvée. Avec une équerre, il devient un niveau. C'est avec ces outils tout simples que le sol de la pyramide est plat à deux centimètres près.", "Des fils à plomb et des équerres de bâtisseurs sont exposés au Musée égyptien du Caire."),
 t("levier", "Le levier et ses cales", "Objets", "2.10", "On soulève un bord, on glisse une cale, on recommence de l'autre côté. Le bloc monte de quelques centimètres à chaque fois. Hérodote parle déjà de machines de bois courtes, qui montaient les pierres de degré en degré.", "Des encoches de leviers se voient encore sur certains blocs, à Gizeh."),
 t("pyramidion", "Le pyramidion", "Objets", "2.10", "La toute dernière pierre est une pyramide en miniature. Celle de Khéops a disparu depuis l'Antiquité. On imagine sa forme d'après d'autres, retrouvées au pied de leur pyramide.", "Celui de la pyramide rouge a été recollé : il est exposé à son pied, à Dahchour."),
 t("sarcophage", "Le sarcophage", "Objets", "2.13", "Un seul bloc de granit d'Assouan, creusé à la scie de cuivre et au sable. Il sonne comme une cloche quand on le frappe. Son couvercle glissait dans une rainure ; il a disparu, et l'un des coins est cassé.", "Il n'a jamais quitté la chambre du roi : il est plus large que la porte."),
 t("herse", "La herse de granit", "Objets", "2.14", "Une dalle épaisse d'un demi-mètre, retenue par des cordes au-dessus du passage. Après l'enterrement, on laisse filer les cordes. Il y en avait trois. Des voleurs les ont brisées, et il n'en reste que des morceaux.", "Les rainures où elles descendaient sont toujours là, dans l'antichambre."),
 t("barque", "La barque de cèdre", "Objets", "4.3", "Quarante-trois mètres de long, et presque aucun clou : ses planches sont cousues avec des cordes, qui gonflent dans l'eau et serrent le bois. A-t-elle porté le corps du roi ? Devait-elle l'emmener dans le ciel ? On en discute encore.", "Au Grand Musée égyptien, près des pyramides, depuis 2021."),
 t("papyrus", "Le journal de Merer", "Objets", "4.4", "Deux colonnes par jour : le matin, le soir. Où l'on charge, où l'on dort, combien de pains on reçoit. Rien d'héroïque, et c'est ce qui le rend si précieux : c'est la voix d'un homme qui a vraiment travaillé à la Grande Pyramide.", "Des fragments sont montrés au Caire."),
 t("equipe", "L'équipe de haleurs", "Métiers", "2.7", "Vingt hommes pour un bloc ordinaire, plusieurs centaines pour une poutre de granit. Chaque équipe a son nom, et le peint sur les pierres. Elles se mesurent entre elles, un peu comme aujourd'hui des équipes de sport.", "Leurs noms sont peints dans les chambres de décharge."),
 t("boulanger", "Le boulanger", "Métiers", "2.3", "Il cuit la pâte dans de grands moules de terre, enterrés dans la braise. Un seul pain peut nourrir plusieurs hommes. À côté, on brasse la bière : épaisse, nourrissante, elle fait partie du salaire.", "Deux boulangeries ont été fouillées en 1991 au sud du Sphinx."),
 t("arpenteur", "L'arpenteur", "Métiers", "2.0", "Il connaît les cordes, les angles et les étoiles. Son carré de deux cent trente mètres ne se trompe que de quelques centimètres. Les bâtisseurs d'aujourd'hui, avec leurs lasers, l'admirent encore.", "Au pied de la face nord, le socle montre toujours la ligne qu'il a tracée."),
 t("medecin", "Le médecin du chantier", "Métiers", "2.2", "Des doigts écrasés, des bras cassés : le travail est dangereux. On soigne pourtant. Sur les squelettes des ouvriers, on a vu des os remis droits et bien ressoudés.", "Les tombes des ouvriers dominent leur village, à Gizeh."),
 t("tailleur", "Le tailleur de parement", "Métiers", "2.11", "Il travaille au-dessus du vide, en descendant. Ses joints font à peine un demi-millimètre, sur des pierres de plusieurs tonnes. Il ne reste que quelques-unes de ses pierres, tout en bas.", "Des blocs du parement sont encore en place au pied de la face nord."),
 t("kheops", "Khéops", "Personnes", "0.0", "Son vrai nom est Khnoum-Khoufou, « que Khnoum me protège ». Il a régné plus de vingt-cinq ans. Sur la plus grande pyramide du monde, il ne nous reste de lui qu'une seule statue sûre : elle est haute de sept centimètres et demi.", "La petite statue d'ivoire est au Musée égyptien du Caire."),
 t("hemiounou", "Hémiounou", "Personnes", "1.0", "Neveu du roi, vizir et chef de tous les travaux : c'est très probablement lui qui a dirigé le chantier. Il repose tout près de la pyramide. Sa statue le montre assis, large et calme, comme un homme habitué à décider.", "Sa statue est au musée de Hildesheim, en Allemagne."),
 t("petrie", "Flinders Petrie", "Personnes", "4.2", "Il arrive à vingt-sept ans pour vérifier des théories farfelues, et il les démolit, chiffres en main. Il passe ensuite sa vie à fouiller l'Égypte. C'est lui qui apprend aux archéologues à garder même les tessons de poterie.", "Le musée Petrie, à Londres, garde sa collection."),
 t("vyse", "Vyse et Perring", "Personnes", "4.1", "Un officier et un ingénieur. Leurs explosions ont fait bien des dégâts, et plus personne n'oserait travailler ainsi. Mais les dessins de John Perring sont si précis qu'on les consulte encore.", "Leurs chambres portent des noms de leurs amis, comme Wellington ou Nelson."),
 t("galerie", "La Grande Galerie", "Lieux", "3.3", "Quarante-sept mètres de long, huit mètres soixante de haut, et pas une fissure. On ne lui connaît aucun modèle. Le long des murs, des encoches régulières tenaient sans doute des pièces de bois, et les bouchons de granit.", "C'est le moment le plus fort de la visite, à Gizeh."),
 t("puits", "Le puits des derniers hommes", "Lieux", "2.14", "Un boyau qui part du pied de la Grande Galerie et rejoint le couloir du bas. Il a donné de l'air aux carriers, puis un chemin de sortie aux hommes qui avaient bloqué le couloir. Sans lui, ils seraient restés enfermés.", "Son ouverture se voit au pied de la Grande Galerie, derrière une grille."),
]
