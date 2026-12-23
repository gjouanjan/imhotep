"""Fabrique les bruitages et ambiances d'Imhotep : python3 outils/sons/bruitages.py DOSSIER_SOURCES

Matière première : de vrais enregistrements, tous en CC0 (domaine public), pris sur opengameart.org. Les pages et auteurs
sont dans SOURCES ; l'archive de chaque page est à décompresser dans DOSSIER_SOURCES/<page>/. Ils sont ensuite découpés,
superposés, transposés et filtrés ici. Sorties : un son court mono par variante, et des boucles stéréo sans raccord.
"""
import glob
import os
import subprocess
import sys

import numpy as np
from scipy.signal import resample_poly

from instruments import SR, filtre, peau

SORTIE = os.path.join(os.path.dirname(__file__), "../../game/assets/sons")
SOURCES = {  # page d'opengameart.org/content/... : auteur
    "15-vocal-male-strainhurtpainjump-sounds": "qubodup", "68-workshop-sounds": "bart", "75-cc0-breaking-falling-hit-sfx": "rubberduck",
    "80-cc0-rpg-sfx": "rubberduck", "100-cc0-metal-and-wood-sfx": "rubberduck", "100-cc0-sfx-2": "rubberduck", "50-rpg-sound-effects": "Kenney",
    "10-book-page-flips": "StarNinjas", "opening-and-closing-a-map-sounds": "Spring Spring", "baby-animals-sounds-pack": "Technopeasant",
    "crowd-shoutingspeaking-ambience": "StarNinjas", "fireplace-sound-loop": "PagDev", "mining-sample": "jordan4ibanez",
    "moving-boulder": "themightyglider", "park-ambiences": "Thimras", "scrapes": "AntumDeluge", "sea-and-river-wave-sounds": "RandomMind",
    "water-splash-and-sand-footsteps": "Peludo", "wind1": "Luke.RUSTLTD",
}
rng = np.random.default_rng(2026)


def lis(motif, vitesse=1.0, stereo=False, debut=0, duree=None):
    page = motif.split("/")[0]
    assert page in SOURCES, page
    chemin = sorted(glob.glob(os.path.join(sys.argv[1], motif), recursive=True))[0]
    coupe = ["-ss", str(debut)] + (["-t", str(duree)] if duree else [])
    # Une autre vitesse de lecture change la hauteur et la durée, comme une bande ralentie.
    r = subprocess.run(["ffmpeg", "-v", "error", *coupe, "-i", chemin, "-ac", "2" if stereo else "1", "-ar", str(round(SR / vitesse)), "-f", "f32le", "-"], capture_output=True, check=True)
    x = np.frombuffer(r.stdout, "<f4").astype(float)
    return x.reshape(-1, 2).T if stereo else x


def coups(x, combien, avant=0.004, duree=0.35, ecart=0.2):
    """Découpe une série de coups : un morceau par attaque nette, les plus forts d'abord."""
    e = np.abs(x)
    pas = SR // 200
    bloc = e[:len(e) // pas * pas].reshape(-1, pas).max(1)
    monte = np.maximum(0, bloc[1:] - bloc[:-1])
    pris = []
    for i in np.argsort(-monte):
        if all(abs(i - j) * pas > ecart * SR for j in pris):
            pris.append(i)
        if len(pris) == combien:
            break
    return [fondu(x[max(0, int((i + 1) * pas - avant * SR)):][:int(duree * SR)], 0.002, duree * 0.4) for i in sorted(pris)]


def fondu(x, entree=0.002, sortie=0.05):
    x = x.copy()
    a, b = min(len(x), int(entree * SR)), min(len(x), int(sortie * SR))
    x[:a] *= np.linspace(0, 1, a)
    x[len(x) - b:] *= np.linspace(1, 0, b) ** 1.5
    return x


def net(x):
    """Enlève le silence de tête et ramène la crête à 1."""
    x = x / (np.abs(x).max() + 1e-9)
    return x[max(0, np.argmax(np.abs(x) > 0.03) - 60):]


def somme(*parts, duree=None):
    """parts : (signal, retard s, gain)."""
    n = int(duree * SR) if duree else max(int(r * SR) + len(x) for x, r, _ in parts)
    out = np.zeros(n)
    for x, r, g in parts:
        a = int(r * SR)
        x = x[:max(0, n - a)]
        out[a:a + len(x)] += x * g
    return out


def boucle(x, fond=1.5):
    """Raccorde la fin au début par un fondu croisé : la boucle ne s'entend plus."""
    x = np.atleast_2d(x)
    f = int(fond * SR)
    n = x.shape[1] - f
    w = np.sqrt(np.linspace(0, 1, f))
    y = x[:, :n].copy()
    y[:, :f] = y[:, :f] * w + x[:, n:] * w[::-1]
    return y


def semis(grains, duree, par_seconde, gain=(0.3, 1), vitesse=(0.9, 1.1)):
    """Pluie de sons courts, en boucle et en stéréo : pas, coups lointains."""
    n = int(duree * SR)
    out = np.zeros((2, n))
    for _ in range(int(duree * par_seconde)):
        g = grains[rng.integers(len(grains))]
        r = rng.uniform(*vitesse)
        g = np.interp(np.arange(0, len(g) - 1, r), np.arange(len(g)), g)
        i = (rng.integers(n) + np.arange(len(g))) % n
        p, v = rng.uniform(0.1, 0.9), rng.uniform(*gain)
        out[0][i] += g * v * np.cos(p * np.pi / 2)
        out[1][i] += g * v * np.sin(p * np.pi / 2)
    return out


def filtre2(x, bas=None, haut=None, ordre=2):
    """Filtre d'une boucle : on la répète pour que le filtre soit déjà installé au raccord."""
    n = x.shape[1]
    return np.array([filtre(np.concatenate([c[-SR * 2:], c]), bas, haut, ordre)[-n:] for c in x])


def ecrire(nom, x, crete=None, rms=None, qualite=4):
    x = np.atleast_2d(x)
    if crete is not None:
        x = x / np.abs(x).max() * 10 ** (crete / 20)
    else:
        x = x / np.sqrt((x ** 2).mean()) * 10 ** (rms / 20)
        assert np.abs(x).max() < 1, (nom, np.abs(x).max())
    chemin = os.path.join(SORTIE, nom + ".ogg")
    os.makedirs(os.path.dirname(chemin), exist_ok=True)
    subprocess.run(["ffmpeg", "-v", "error", "-y", "-f", "f32le", "-ar", str(SR), "-ac", str(len(x)), "-i", "-", "-c:a", "libvorbis", "-q:a", str(qualite), "-map_metadata", "-1", chemin],
                   input=x.T.astype("<f4").tobytes(), check=True)
    raccord = "" if crete is not None else f"  raccord {np.abs(x[:, 0] - x[:, -1]).max():.3f}"
    print(f"{nom:26s} {x.shape[1] / SR:5.2f} s  crête {20 * np.log10(np.abs(x).max()):5.1f} dB{raccord}  {os.path.getsize(chemin) / 1024:5.0f} Ko")


def courts():
    atelier = "68-workshop-sounds/**/workshop - "
    bois = coups(lis(atelier + "wood hammering.wav"), 6, duree=0.22)
    beton = coups(lis(atelier + "wood on concrete.wav"), 5, duree=0.3)
    pierre = net(lis("75-cc0-breaking-falling-hit-sfx/**/bfh1_rock_hit_01.ogg"))
    eclats = [net(lis(f"75-cc0-breaking-falling-hit-sfx/**/bfh1_rock_falling_0{k}.ogg")) for k in (3, 4, 7, 8)] + [net(lis("80-cc0-rpg-sfx/**/stones_01.ogg"))]
    # Burin de cuivre sur calcaire : le maillet de bois, l'impact sec, puis quelques éclats qui tombent.
    for k in range(5):
        r = rng.uniform(0.62, 0.85)
        p = np.interp(np.arange(0, len(pierre) - 1, r), np.arange(len(pierre)), pierre)
        x = somme((net(bois[k]), 0, 0.45), (net(beton[k]), 0, 0.5), (p, 0.002, 0.6), (filtre(eclats[k], 700, 6000), rng.uniform(0.07, 0.13), 0.16))
        ecrire(f"chantier/burin_{k + 1}", fondu(filtre(x, 120, 9000), 0.001, 0.12), crete=-4)
    # Pic de silex dans la roche d'une tombe.
    for k, x in enumerate(coups(lis("mining-sample/*.ogg"), 5, duree=0.7, ecart=0.6)):
        ecrire(f"tombe/pic_{k + 1}", net(x), crete=-4)
    # Bloc qui se pose : le frottement des derniers centimètres, puis le choc sourd.
    chute, porte = net(lis("moving-boulder/boulder_drop_0.ogg")), net(lis("moving-boulder/move_boulder_0.ogg"))
    for k, r in enumerate((0.8, 0.68, 0.9)):
        c = np.interp(np.arange(0, len(chute) - 1, r), np.arange(len(chute)), chute)
        m = np.interp(np.arange(0, len(porte) - 1, r), np.arange(len(porte)), porte)
        x = somme((fondu(m, 0.15, 0.05), 0, 0.5), (c, len(m) / SR - 0.06, 0.9), (peau(48, 1, rng, 0.5), len(m) / SR - 0.05, 0.9), (filtre(eclats[k], 500, 5000), len(m) / SR + 0.08, 0.12))
        ecrire(f"chantier/pose_{k + 1}", fondu(filtre(x, 35, 7000), 0.01, 0.25), crete=-3)
    # Effort des haleurs : la même gorge, à des hauteurs différentes, légèrement décalée ; six à huit hommes.
    voix = [net(lis(f"15-vocal-male-strainhurtpainjump-sounds/**/slightscream-{k:02d}.flac")) for k in (1, 3, 6, 8, 11, 12)]
    for k in range(4):
        parts = []
        for _ in range(7):
            v = voix[rng.integers(len(voix))]
            r = rng.uniform(0.68, 0.92)
            parts.append((np.interp(np.arange(0, len(v) - 1, r), np.arange(len(v)), v), abs(rng.normal(0, 0.045)), rng.uniform(0.4, 1)))
        ecrire(f"chantier/effort_{k + 1}", fondu(filtre(somme(*parts), 110, 3200), 0.01, 0.2), crete=-5)
    # Gravats versés du panier, eau devant le patin.
    verse = [net(lis("80-cc0-rpg-sfx/**/stones_03.ogg")), net(lis("75-cc0-breaking-falling-hit-sfx/**/bfh1_rock_breaking_02.ogg")), net(lis("80-cc0-rpg-sfx/**/stones_02.ogg"))]
    for k, r in enumerate((0.75, 0.8, 0.7)):
        v = verse[k]
        ecrire(f"chantier/gravats_{k + 1}", fondu(filtre(np.interp(np.arange(0, len(v) - 1, r), np.arange(len(v)), v), 150, 5500), 0.03, 0.3), crete=-8)
    for k, f in enumerate(("splash1_0.wav", "splash2_0.wav")):
        x = net(lis("water-splash-and-sand-footsteps/" + f))
        ecrire(f"chantier/eau_{k + 1}", fondu(filtre(x, 250, 6500), 0.02, 0.4), crete=-9)
    # Accostage : la coque grince, l'eau clapote, une amarre tape.
    x = somme((net(lis("50-rpg-sound-effects/**/creak2.ogg", 0.55)), 0, 0.5), (net(lis("water-splash-and-sand-footsteps/splash2_0.wav", 0.7)), 0.5, 0.35),
              (net(lis(atelier + "wood on wood thuds.wav", 0.8, debut=0, duree=1.6)), 1.1, 0.6), (net(lis("50-rpg-sound-effects/**/creak1.ogg", 0.5)), 1.6, 0.35))
    ecrire("chantier/bateau", fondu(filtre(x, 60, 5000), 0.02, 0.6), crete=-6)
    for nom, f, r in (("boeuf", "Moo", 0.62), ("chevre", "Mwa", 0.9)):
        ecrire(f"chantier/{nom}", fondu(filtre(net(lis(f"baby-animals-sounds-pack/**/{f}.ogg", r)), 80, 3500), 0.05, 0.4), crete=-9)
    # Interface : bois et papyrus, comme les panneaux.
    ecrire("interface/clic", fondu(filtre(net(lis("100-cc0-metal-and-wood-sfx/**/wood_hit_03.ogg", 1.15)), 180, 7000), 0.001, 0.08)[:int(0.16 * SR)], crete=-10)
    ecrire("interface/ouvrir", fondu(net(lis("10-book-page-flips/**/book_flip.8.ogg")), 0.01, 0.15), crete=-11)
    ecrire("interface/fermer", fondu(net(lis("10-book-page-flips/**/book_flip.4.ogg", 0.85)), 0.01, 0.15), crete=-13)
    ecrire("interface/carte", fondu(net(lis("opening-and-closing-a-map-sounds/snd_use_map.wav")), 0.01, 0.2), crete=-10)
    # Polissage de l'atelier.
    for k in (1, 2):
        ecrire(f"chantier/polir_{k}", fondu(filtre(net(lis(f"scrapes/scrape-{k}.ogg", 1.1)), 300, 6000), 0.06, 0.2), crete=-10)


def boucles():
    # Vent du désert : deux vents superposés, sans le grondement qui fatigue sur de petites enceintes.
    v = np.array([lis("wind1/wind1.wav", duree=26), lis("wind1/wind3.wav", duree=26)])
    v = v + 0.35 * v[::-1]
    ecrire("ambiance/desert", filtre2(boucle(v, 3), 130, 2600), rms=-30, qualite=3)
    # Rive du Nil : vaguelettes de fleuve et oiseaux au loin.
    eau = lis("sea-and-river-wave-sounds/VistulaShort_0.mp3", stereo=True, debut=40, duree=31)
    oiseaux = lis("park-ambiences/park_ambience_birds.wav", stereo=True, debut=20, duree=31)
    m = min(eau.shape[1], oiseaux.shape[1])
    normal = lambda x: x / np.sqrt((x ** 2).mean())
    ecrire("ambiance/nil", boucle(filtre2(normal(eau)[:, :m], 180, 6500) + 0.4 * normal(filtre2(oiseaux[:, :m], 1500, 8000)), 3), rms=-28, qualite=3)
    # Rumeur du chantier : pas dans le sable, voix fondues au point d'être incompréhensibles, coups lointains.
    pas = coups(lis("water-splash-and-sand-footsteps/sand_footsteps_0.mp3"), 12, 0.03, 0.35, 0.3)
    d = 24
    foule = normal(filtre2(semis([net(p) for p in pas], d, 9), 200, 4500))
    c = lis("crowd-shoutingspeaking-ambience/*.ogg", 0.72)
    voix = np.zeros((2, d * SR))
    for k in range(6):
        i = rng.integers(len(c))
        morceau = np.roll(c, i)[:d * SR][:: 1 if k % 2 else -1]  # à l'envers une fois sur deux : plus aucun mot
        voix[k % 2] += boucle(np.concatenate([morceau, np.roll(c, i)[d * SR:d * SR + SR] if len(c) > (d + 1) * SR else morceau[:SR]]), 1)[0][:d * SR]
    voix = normal(filtre2(voix, 180, 850, 3))
    bois = [net(x) for x in coups(lis("68-workshop-sounds/**/workshop - wood hammering.wav"), 8, duree=0.25)]
    beton = [net(x) for x in coups(lis("68-workshop-sounds/**/workshop - wood on concrete.wav"), 5, duree=0.3)]
    loin = normal(filtre2(semis(bois + beton, d, 3.2, (0.1, 0.7), (0.8, 1.3)), 250, 2600))
    ecrire("ambiance/chantier", foule * 0.6 + voix * 0.9 + loin * 0.5, rms=-28, qualite=3)
    # Traîneau chargé : le patin sur le limon mouillé.
    racle = [fondu(net(lis(f"scrapes/scrape-{k}.ogg", r)), 0.25, 0.45) for k in (1, 2) for r in (0.5, 0.6)]
    x = filtre2(semis(racle, 9, 3.2, (0.6, 1), (0.85, 1.1)), 60, 2200)
    roule = np.array([np.tile(fondu(net(lis("moving-boulder/move_boulder_0.ogg", 0.5)), 0.4, 0.4), 12)[:10 * SR] for _ in range(2)])
    x = normal(x) + 0.35 * normal(filtre2(boucle(roule, 1), 50, 400))[:, :x.shape[1]]
    ecrire("ambiance/traineau", x, rms=-26, qualite=3)
    # Dans la tombe : les lampes, l'air immobile. Les craquements trop vifs sont adoucis.
    feu = lis("fireplace-sound-loop/fire.wav", stereo=True, duree=25)
    air = np.array([lis("wind1/wind2.wav", 0.6, duree=16)[:25 * SR], lis("wind1/wind4.wav", 0.6, duree=16)[:25 * SR]])
    m = min(feu.shape[1], air.shape[1])
    ecrire("ambiance/tombe", boucle(4 * np.tanh(normal(filtre2(feu[:, :m], 400, 4500)) / 4) * 0.4 + normal(filtre2(air[:, :m], 50, 240)) * 0.8, 2.5), rms=-30, qualite=3)


if __name__ == "__main__":
    courts()
    boucles()
