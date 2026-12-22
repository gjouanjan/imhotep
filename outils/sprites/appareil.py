"""Appareil des pierres : la règle commune à tous les monuments dessinés à l'échelle réelle.

Un bloc du jeu (5 m) montre quatre lits de vraies pierres. Deux principes, lisibles sur les pyramides de Giza :

- joints décalés : un joint ne tombe jamais au-dessus d'un autre. Les lits pairs commencent sur le bord du bloc, les lits
  impairs à cheval sur deux blocs ; les blocs voisins se raccordent donc sans que leur limite se voie ;
- chaînage d'angle : sur les arêtes, de grandes pierres taillées, longues sur une face et courtes sur l'autre, qui
  s'inversent d'un lit au suivant.

Les longueurs sont en fractions de bloc : u court le long de la face, v monte.
"""
import numpy as np

BEDS = [0, .26, .5, .76, 1]          # hauteur des lits, un peu inégale
LONG, SHORT = .4, .24               # pierres d'angle
STRADDLE = (.12, .88)               # joints des lits impairs les plus proches des bords : les mêmes partout
GAP = .05                            # décalage minimal entre deux joints superposés


def layout(seed, first, left=False, right=False, whole_top=False):
    """Joints de chaque lit d'une face. « first » : 0 si le lit du bas est pair, 1 sinon ; left / right : arête à ce bout."""
    rng = np.random.default_rng(seed)
    beds = []
    for r in range(4):
        odd = (r + first) % 2
        inner = [.38, .62] if odd else [.25, .5, .75]
        if left or right:                                    # l'angle fixe le premier joint, les suivants s'en écartent
            inner = [.36] if odd else [.2, .48]
        play = .024 if left or right else .034
        cuts = [c + rng.uniform(-play, play) for c in inner]
        if len(cuts) > 1 and rng.random() < .45 and not (whole_top and r == 3):   # une pierre plus longue de temps en temps
            cuts.pop(rng.integers(len(cuts)))
        quoin = LONG if odd else SHORT                       # inversé sur l'autre face, dont « first » est inversé
        if left or right:
            cuts = ([STRADDLE[0]] if odd else [0]) + cuts + [1 - quoin, 1]
            if left:
                cuts = [1 - c for c in reversed(cuts)]
        else:
            cuts = ([STRADDLE[0]] if odd else [0]) + cuts + ([STRADDLE[1]] if odd else [1])
        beds.append(cuts)
    return beds


def stones(cuts):
    """Pierres (u0, u1, à cheval) d'un lit ; celles des bords débordent chez le voisin."""
    out = list(zip(cuts[:-1], cuts[1:], [False] * len(cuts)))
    if cuts[0] > 0:
        out.insert(0, (STRADDLE[1] - 1, cuts[0], True))
    if cuts[-1] < 1:
        out.append((cuts[-1], 1 + STRADDLE[0], True))
    return out


def check(faces):
    """Aucun joint au-dessus d'un autre, dans une face comme d'un bloc à celui qui le surmonte."""
    for a in faces:
        for b in faces:
            for low, high in [*zip(a[:-1], a[1:]), (a[3], b[0])]:
                for c in low:
                    for d in high:
                        if 0 < c < 1 and 0 < d < 1:
                            assert abs(c - d) >= GAP, f"joints alignés : {c:.2f} et {d:.2f}"
