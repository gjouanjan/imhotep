"""Les trois sujets que le joueur peut faire graver sur la façade, dessinés à plat : soixante-six mètres par vingt-quatre.

Les figures viennent de outils/karnak/decor.py. À gauche la tour de l'est, à droite celle de l'ouest, comme on les voit en arrivant de Karnak.
"""
import numpy as np
from decor import *

HAUT = 21.2
pour("ramses_ii")
# Les pays vaincus, écrits en signes simples : Kheta, Naharina, Qadech, Retenou, Kouch, Assour.
PAYS = ("Aa1:X1-G1", "N35-O4:D21-N35", "N29-D46-N37", "D21:X1-N35-W24", "V31-N37", "M17-S29-S29-D21")


def fonds(pl):
    for a in (.6, 37.6):
        pl.rect(a, 1.0, a + 27.8, 1.16, ROUGE); pl.rect(a, HAUT - .5, a + 27.8, HAUT - .38, ROUGE)
        n = 34
        for k in range(n):                              # frise de cobras, sous le tore
            x = a + (k + .5) * 27.8 / n
            pl.poly([(x - .3, HAUT - .3), (x + .3, HAUT - .3), (x + .22, HAUT + .1), (x + .28, HAUT + .22), (x, HAUT + .28), (x - .26, HAUT + .1)], (BLEU, VERT)[k % 2])


def tente(pl, x, z, h):
    pl.poly([(x - h * .8, z), (x + h * .8, z), (x + h * .6, z + h * .8), (x, z + h), (x - h * .6, z + h * .8)], BLANC)
    pl.trait([(x, z), (x, z + h)], .05 * h, ROUGE)


def soldats(pl, x0, z, n, h, sens, graine):
    """Une colonne de fantassins, le bouclier au bras et la lance levée."""
    alea = np.random.default_rng(graine)
    for k in range(n):
        x = x0 + k * h * .42
        figure(pl, x, z, h, sens, "soldat", "adore")
        pl.poly([(x + sens * .02 * h, z + .34 * h), (x + sens * .26 * h, z + .34 * h), (x + sens * .26 * h, z + .66 * h), (x + sens * .14 * h, z + .76 * h), (x + sens * .02 * h, z + .66 * h)], (BLANC, OR, ROUGE)[int(alea.integers(3))])
        pl.trait([(x + sens * .3 * h, z + .3 * h), (x + sens * .3 * h, z + 1.25 * h)], .025 * h, NOIR)


def poeme(pl):
    """Le long poème, en colonnes, au bas des deux tours."""
    for a, g in ((1.6, 5), (38.0, 6)):
        signes(pl, a, 1.4, 26.4, 2.9, g, .5)
        pl.rect(a - .4, 4.45, a + 26.8, 4.6, ROUGE)


def qadech(ppm):
    pl = Planche(66, 24, ppm, fin=2)
    fonds(pl); poeme(pl)
    alea = np.random.default_rng(12)
    # Tour de l'est : le roi sur son char charge les Hittites, la ville est au bord de l'Oronte.
    for r in range(4):
        for k in range(12):                            # la charrerie ennemie, prise dans les rangs du fleuve
            x, z = 15.5 + k * 1.15 + alea.uniform(-.3, .3), 5.2 + r * 2.5 + alea.uniform(-.3, .3)
            if x < 18.5 and r < 3: continue
            figure(pl, x, z, 1.7, (1, -1, 1)[k % 3], "ennemi", ("adore", "offre")[k % 2])
    for r in range(3): char(pl, 21.0 + (r % 2) * 1.2, 6.0 + r * 3.6, 2.6)
    for u in (0, .9): pl.trait([(4 + k, 15.9 + u + .35 * np.sin(k * .9)) for k in range(0, 26)], .28, BLEU)
    char(pl, 6.6, 4.9, 9.2)
    pl.rect(23.2, 17.0, 27.6, 19.2, "d9b27a"); pl.rect(24.0, 19.2, 26.8, 20.4, "d9b27a")
    for k in range(6): pl.rect(23.2 + k * .8, 19.2, 23.6 + k * .8, 19.55, ROUGE)
    signes(pl, 2.0, 17.6, 9, 2.7, 81, .55); signes(pl, 14.4, 17.6, 7.4, 2.7, 82, .5)
    cartouche(pl, 12.6, 17.4, 1.0, 2.5, 1)
    # Tour de l'ouest : le camp derrière ses boucliers, le conseil du roi, les espions battus.
    x0, z0, l, h = 45.5, 7.4, 17.6, 9.6
    for k in range(38):
        for z in (z0, z0 + h):
            pl.poly([(x0 + k * l / 38 + .05, z), (x0 + (k + 1) * l / 38 - .05, z), (x0 + (k + 1) * l / 38 - .05, z + .55), (x0 + (k + .5) * l / 38, z + .75), (x0 + k * l / 38 + .05, z + .55)], (BLANC, OR)[k % 2])
    for k in range(19):
        for x in (x0, x0 + l): pl.rond(x, z0 + (k + .5) * h / 19, .22, .27, (OR, BLANC)[k % 2])
    tente(pl, 58.4, 10.4, 4.2); cartouche(pl, 58.4, 11.0, .8, 2.1, 1, sable=False)
    for k in range(9):
        x, z = 47 + (k % 5) * 2.0, 8.7 + (k // 5) * 5.2
        if k % 3 == 0: tente(pl, x, z, 1.5)
        else: figure(pl, x, z, 1.8, 1 if k % 2 else -1, "soldat", "offre")
    char(pl, 48.6, 11.0, 2.4); char(pl, 60.8, 14.4, 1.9)
    pl.rect(38.9, 8.0, 41.1, 9.7, OR); pl.rect(38.9, 9.7, 39.3, 11.6, OR)      # le trône
    figure(pl, 40.2, 8.6, 5.4, 1, "roi", "sceptre")
    for k in range(3): figure(pl, 43.0 + k * .8, 8.0, 2.4, -1, "soldat", "adore")
    soldats(pl, 38.6, 5.0, 24, 2.0, 1, 3)
    signes(pl, 38.6, 17.8, 9.4, 2.6, 83, .5); signes(pl, 50.0, 17.8, 13.6, 2.6, 84, .5)
    return pl.rend()


def massacre(ppm):
    pl = Planche(66, 24, ppm, fin=2)
    fonds(pl)
    for sens, c in ((1, 9.6), (-1, 56.4)):
        figure(pl, c, 3.2, 12.6, sens, "roi", "frappe")
        figure(pl, c + sens * 14.6, 3.2, 11.6, -sens, "amon", "sceptre")
        signes(pl, c + sens * 8.6 - 1.6, 12.6, 3.2, 7.6, 61 + sens, .62)
        cartouche(pl, c + sens * 4.6 - .8, 15.4, 1.15, 3.2, 1); cartouche(pl, c + sens * 4.6 + .9, 15.4, 1.15, 3.2, 2)
        for k in range(13):                            # les villes prises, un nom dans chaque enceinte
            x = c - sens * 8.4 + sens * k * 2.05
            pl.rond(x, 2.05, .62, .5, OR); pl.rond(x, 2.05, .48, .38, FOND, 0); ecrit(pl, PAYS[k % len(PAYS)], x, 2.05, .74, .42, NOIR)
    return pl.rend()


def offrande(ppm):
    pl = Planche(66, 24, ppm, fin=2)
    fonds(pl)
    dieux = ("amon", "mout", "khonsou", "ptah")
    for a in (1.3, 37.7):
        for r, h in enumerate((6.1, 6.1, 5.9)):
            z = 1.6 + r * 6.45
            for k in range(3):
                scene(pl, a + k * 9.0, z, 9.0, h, r * 7 + k, dieux[(k + r + (a > 30)) % 4], a > 30)
                if k: pl.trait([(a + k * 9.0, z), (a + k * 9.0, z + h)], .09, NOIR)
            pl.rect(a, z + h + .05, a + 27, z + h + .2, BLEU)
    return pl.rend()


SUJETS = {"qadech": qadech, "massacre": massacre, "offrande": offrande}
