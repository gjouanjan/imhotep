"""Compose et enregistre la musique d'Imhotep : python3 outils/sons/musique.py [morceau ...] [--brut dossier]

Aucune partition ni aucun accord de l'Égypte ancienne ne nous est parvenu : ces morceaux sont des interprétations.
Ce qui est sourcé, ce sont les instruments de chaque époque (Sibylle Emerit, « Music and Musicians »,
UCLA Encyclopedia of Egyptology, 2013) :
  Djéser (IIIe dynastie)        longue flûte, claquoirs, sistre, grand tambour de la fête-sed, voix ; pas de harpe, attestée dès la IVe
  Khéops (IVe dynastie)         harpe arquée, longue flûte, claquoirs, sistre
  Vallée des Rois (N. Empire)   luth, lyre, hautbois double, tambourin rond, claquoirs, voix
L'accueil et la carte, hors du temps, mêlent les instruments.

Notation : « A4/1.5 » = la, un temps et demi ; « r/1 » silence ; « | » décoratif ;
suffixe ' appoggiature, « , » par en dessous, % mordant.
"""
import os
import subprocess
import sys

import numpy as np
import soundfile as sf
from scipy.signal import butter, sosfilt

import instruments as I
from instruments import SR, midi

SORTIE = os.path.join(os.path.dirname(__file__), "../../game/assets/sons/musique")

ENTIER = 3  # étapes d'un chantier : 1 les débuts, 2 le monument monte, 3 le morceau entier


def lire(texte, depart=0.0):
    """Texte -> (début, durée, midi, ornement), en temps."""
    t, notes = depart, []
    for mot in texte.replace("|", " ").split():
        orn = mot[-1] if mot[-1] in "',%" else ""
        nom, duree = mot.rstrip("',%").split("/")
        if nom != "r":
            notes.append((t, float(duree), midi(nom), orn))
        t += float(duree)
    return notes


def longueur(texte):
    return sum(float(m.rstrip("',%").split("/")[1]) for m in texte.replace("|", " ").split())


class Morceau:
    """Une table de mixage : on y pose des notes en temps, elle rend du stéréo. En boucle, la fin déborde sur le début."""

    def __init__(self, tempo, temps, boucle, salle=2.2, graine=7, queue=4.0):
        self.s = 60 / tempo
        self.boucle = boucle
        self.duree = temps * self.s + (0 if boucle else queue)
        self.n = int(self.duree * SR)
        self.couches = {}   # (première étape, dernière étape) -> son direct, envoi vers la salle
        self.etapes = (1, ENTIER)
        self.piste = np.zeros((2, self.n))
        self.rng = np.random.default_rng(graine)
        self.salle = salle

    def de(self, premiere, derniere=None):
        """Les lignes qui suivent ne jouent qu'entre ces étapes du chantier."""
        self.etapes = (premiere, derniere or ENTIER)

    def poser(self, x, debut_s, pan=0.5):
        """Ajoute un son à la piste en cours."""
        x = np.atleast_2d(x)
        if len(x) == 1:
            x = np.vstack([x[0] * np.cos(pan * np.pi / 2), x[0] * np.sin(pan * np.pi / 2)]) * 1.2
        a = int(debut_s * SR)
        if not self.boucle:
            a = max(0, a)
            x = x[:, :max(0, self.n - a)]
            self.piste[:, a:a + x.shape[1]] += x
        else:
            i = (a + np.arange(x.shape[1])) % self.n
            for c in (0, 1):
                np.add.at(self.piste[c], i, x[c])

    def fermer(self, db, reverb, bref=False):
        """Mélange la piste à un volume voulu : celui des passages joués (lignes), ou des coups (percussions, bref)."""
        k = sosfilt(butter(2, 100, "highpass", fs=SR, output="sos"), self.piste) * 1.12
        k = k + 0.58 * sosfilt(butter(1, 1700, "highpass", fs=SR, output="sos"), k)  # l'oreille entend mieux l'aigu
        pas = int((0.1 if bref else 0.4) * SR)
        e = (k ** 2).sum(0)
        e = e[:len(e) // pas * pas].reshape(-1, pas).mean(1)
        joue = np.percentile(e[e > e.max() / 30], 80) if bref else e[e > e.max() / 60].mean()
        self.piste *= 10 ** ((db + 0.7 - 10 * np.log10(joue + 1e-12)) / 20)
        sec, env = self.couches.setdefault(self.etapes, (np.zeros((2, self.n)), np.zeros((2, self.n))))
        sec += self.piste
        env += self.piste * reverb
        self.piste = np.zeros((2, self.n))

    def humain(self, t, flou=0.010):
        return t * self.s + self.rng.normal(0, flou)

    def chant(self, voix, notes, force=0.8, decale=0, octave=0, pan=0.5, db=-18, reverb=0.3, **opt):
        """Une ligne chantée ou soufflée, d'un seul tenant."""
        t0 = min(n[0] for n in notes) + decale
        fin = max(n[0] + n[1] for n in notes) + decale
        marge = 0.3
        serie, avant = [], None
        for d, l, m, o in notes:
            d2 = (d + decale - t0) * self.s + marge
            # Les notes hautes et longues portent, les courtes passent.
            v = force * (0.86 + 0.10 * min(l, 2) / 2 + 0.004 * (m - 69)) * self.rng.uniform(0.94, 1.04)
            jeu = self.rng.normal(0, 0.012) if avant is None or abs(avant - d) > 0.01 else 0
            serie.append((d2 + jeu, l * self.s - jeu, m + 12 * octave, float(np.clip(v, 0.05, 1)), o))
            avant = d + l
        self.poser(voix(serie, (fin - t0) * self.s + marge + 0.8, graine=int(self.rng.integers(1 << 30)), **opt), t0 * self.s - marge, pan)
        self.fermer(db, reverb)

    def pince(self, voix, notes, force=0.6, decale=0, octave=0, pan=0.5, db=-24, reverb=0.3, tenue=1.0, flou=0.010, **opt):
        """Cordes pincées, note à note."""
        notes = [(d, l, m + 12 * octave, o) for d, l, m, o in notes]
        if voix is I.harpe:
            I.preparer_harpe([m for _, _, m, _ in notes])
        for d, l, m, _ in notes:
            v = float(np.clip(force * self.rng.uniform(0.82, 1.12) * (1.08 if d % 2 == 0 else 0.95), 0.05, 1))
            self.poser(voix(m, v, l * self.s * tenue, self.rng, **opt), self.humain(d + decale, flou), pan + (m - 60) * 0.004)
        self.fermer(db, reverb)

    def frappe(self, son, temps, force=0.7, pan=0.5, db=-24, reverb=0.25, flou=0.008):
        """Percussion : son(force, rng), sur une liste de temps ou de (temps, force)."""
        for t in temps:
            t, v = t if isinstance(t, tuple) else (t, 1)
            self.poser(son(force * v * self.rng.uniform(0.85, 1.1), self.rng), self.humain(t, flou), pan)
        self.fermer(db, reverb, True)

    def rendre(self, nom, lufs=-18, evolue=False):
        """Écrit le morceau entier et, s'il évolue avec le chantier, ses deux versions plus dépouillées (nom_1, nom_2), un peu moins fortes."""
        for etape in (range(1, ENTIER + 1) if evolue else (ENTIER,)):
            jouees = [c for (a, b), c in self.couches.items() if a <= etape <= b]
            x = self.salle_et_fin(sum(c[0] for c in jouees), sum(c[1] for c in jouees))
            ecrire(x, nom if etape == ENTIER else f"{nom}_{etape}", lufs - (ENTIER - etape), 4 if etape == ENTIER else 3)

    def salle_et_fin(self, sec, env):
        # Réverbération : bruit qui s'éteint, plus vite dans l'aigu, précédé de quelques échos nets.
        rng = np.random.default_rng(99)
        m = int(self.salle * 1.3 * SR)
        t = np.arange(m) / SR
        ir = np.zeros((2, m))
        for c in (0, 1):
            for bas, haut, rt in ((120, 500, 1.0), (500, 2000, 0.85), (2000, 6500, 0.5)):
                b = sosfilt(butter(2, [bas, haut], "bandpass", fs=SR, output="sos"), rng.standard_normal(m))
                ir[c] += b * 10 ** (-3 * t / (self.salle * rt))
            ir[c] *= np.clip((t - 0.018) / 0.03, 0, 1)
            for k in range(6):
                ir[c, int(rng.uniform(0.012, 0.07) * SR)] += rng.choice((-1, 1)) * 2.5 / (k + 1)
            ir[c] /= np.sqrt((ir[c] ** 2).sum())
        long = self.n if self.boucle else self.n + m
        mouille = np.fft.irfft(np.fft.rfft(env, long) * np.fft.rfft(ir, long), long)[:, :self.n]
        x = sec + mouille
        # Passe-haut circulaire pour ne pas casser le raccord de la boucle.
        f = np.fft.rfftfreq(self.n, 1 / SR)
        x = np.fft.irfft(np.fft.rfft(x) * (f ** 2 / (f ** 2 + 38 ** 2)), self.n)
        if not self.boucle:
            x *= np.clip((self.n - np.arange(self.n)) / (2.5 * SR), 0, 1) ** 1.5
        return x


def volume(x):
    """Volume perçu (LUFS) et crête vraie, mesurés par ffmpeg."""
    r = subprocess.run(["ffmpeg", "-hide_banner", "-f", "f32le", "-ar", str(SR), "-ac", "2", "-i", "-", "-af", "ebur128=peak=true", "-f", "null", "-"],
                       input=x.T.astype("<f4").tobytes(), capture_output=True).stderr.decode()
    bilan = r[r.rindex("Summary"):]
    lire_ = lambda cle: float(bilan.split(cle)[1].split()[0].replace("-inf", "-99"))
    return lire_("I:"), lire_("Peak:")


def limiter(x, plafond=0.80):
    """Limiteur doux : seules les crêtes sont retenues."""
    from scipy.ndimage import minimum_filter1d, uniform_filter1d
    g = np.minimum(1, plafond / np.maximum(np.abs(x).max(0), 1e-9))
    return x * uniform_filter1d(minimum_filter1d(g, 441, mode="wrap"), 441, mode="wrap")


def ecrire(x, nom, lufs, qualite=4):
    for _ in range(2):
        x = x * 10 ** ((lufs - volume(x)[0]) / 20)
        x = limiter(x)
    os.makedirs(SORTIE, exist_ok=True)
    if "--brut" in sys.argv:
        sf.write(os.path.join(sys.argv[sys.argv.index("--brut") + 1], nom + ".wav"), x.T, SR)
    chemin = os.path.join(SORTIE, nom + ".ogg")
    subprocess.run(["ffmpeg", "-v", "error", "-y", "-f", "f32le", "-ar", str(SR), "-ac", "2", "-i", "-", "-c:a", "libvorbis", "-q:a", str(qualite), "-map_metadata", "-1", chemin],
                   input=x.T.astype("<f4").tobytes(), check=True)
    v, crete = volume(x)
    print(f"{nom:28s} {x.shape[1] / SR:6.1f} s  {v:6.1f} LUFS  crête {crete:5.1f} dB  {os.path.getsize(chemin) / 1024:6.0f} Ko", flush=True)


# ---------------------------------------------------------------- matériau commun

# Le motif d'Imhotep : une quinte qui s'élève comme une assise, puis redescend par degrés. Il revient dans tous les morceaux.
THEME_A = """D4/1.5 A4/.5 A4/1 G4/.5 A4/.5 | F4/1.5 E4/.5 D4/2 | F4/1 G4/1 A4/1.5 C5/.5 | A4/3 r/1 |
             D5/1.5' C5/.5 A4/1 G4/.5 A4/.5 | F4/1 G4/.5 F4/.5 E4/1 C4/1 | D4/1 E4/.5 F4/.5 G4/1 E4/1, | D4/3 r/1"""
BASSES_A = ["D", "D", "F", "A", "D", "C", "G", "D"]
THEME_B = """A4/1 C5/1 D5/2 | E5/1' D5/.5 C5/.5 D5/2 | F5/1.5 E5/.5 D5/1 C5/1 | A4/3 r/1 |
             G4/1 A4/1 C5/1.5 A4/.5 | G4/1 F4/1 E4/2 | F4/1 G4/1 A4/1 E4/1 | D4/3 r/1"""
BASSES_B = ["D", "A", "F", "A", "C", "C", "G", "D"]


def arpeges(basses, motif, depart=0, mesure=4, pas=0.5):
    """Fondamentales et quintes à vide, sans tierce : motif donne l'écart de chaque note à la fondamentale."""
    notes = []
    for k, b in enumerate(basses):
        r = midi(b + "2") if b in "FGA" else midi(b + "3")
        fig = motif[k % len(motif)]
        for j, e in enumerate(fig):
            if e is not None:
                notes.append((depart + k * mesure + j * pas, pas * 2.5, r + e, ""))
    return notes


VAGUES = [[0, 7, 12, 14, 19, 14, 12, 7], [0, 7, 12, 19, 14, 12, 7, 12], [0, 12, 7, 14, 12, 19, 14, 12]]
CALME = [[0, None, 7, None, 12, 14, 12, None], [0, None, 12, None, 7, None, 14, 12]]


def tenue(basses, depart=0, mesure=4, quinte=True, groupe=1):
    """Bourdon : fondamentale et quinte tenues."""
    lignes = [[], []]
    for k in range(0, len(basses), groupe):
        r = midi(basses[k] + "2")
        r += 12 if basses[k] in "CD" else 0
        lignes[0].append((depart + k * mesure, groupe * mesure, r, ""))
        lignes[1].append((depart + k * mesure, groupe * mesure, r + 7 if r < 50 else r - 5, ""))
    return lignes if quinte else lignes[:1]


grave = lambda f: lambda v, r: I.peau(f, v, r, 1.2)
bord = lambda f: lambda v, r: I.peau(f, v, r, 0.35, 0.5, True)


# ---------------------------------------------------------------- morceaux

def accueil():
    """Écran d'accueil, version ample : flûte, harpe, chœur d'hommes, tambours, sistre."""
    p = Morceau(72, 36 * 4, True, 2.8, 11)
    A, B = lire(THEME_A), lire(THEME_B)
    # Mesures 0-3 : le jour se lève. 4-11 flûte. 12-19 hautbois. 20-27 tous. 28-35 retour au calme.
    p.pince(I.harpe, arpeges(["D"] * 4, CALME), 0.45, 0, pan=0.36, reverb=0.4, db=-25)
    p.chant(I.flute, lire("r/8 A4/3 G4/1 | A4/3 r/1"), 0.5, 0, pan=0.6, reverb=0.6, db=-23)
    p.pince(I.harpe, arpeges(BASSES_A, VAGUES), 0.52, 16, pan=0.36, reverb=0.35, db=-25)
    p.chant(I.flute, A, 0.8, 16, pan=0.58, reverb=0.45, db=-18)
    p.pince(I.harpe, arpeges(BASSES_B, VAGUES), 0.58, 48, pan=0.36, reverb=0.35, db=-25)
    p.chant(I.anche, B, 0.75, 48, pan=0.44, reverb=0.45, doux=0.7, db=-19)
    p.pince(I.harpe, arpeges(BASSES_A, VAGUES), 0.72, 80, pan=0.34, reverb=0.35, db=-25)
    p.chant(I.flute, A, 0.95, 80, pan=0.6, reverb=0.45, octave=1, db=-23)
    p.chant(I.anche, A, 0.8, 80, pan=0.46, reverb=0.45, doux=0.7, db=-21)
    p.chant(I.choeur, A, 0.85, 80, octave=-1, reverb=0.45, chanteurs=12, voyelle="o", db=-18.5)
    p.pince(I.harpe, arpeges(["D", "C", "G", "D", "D", "D", "D", "D"], CALME), 0.45, 112, pan=0.36, reverb=0.45, db=-25)
    p.chant(I.flute, lire("D5/3 C5/1 | A4/2 G4/2 | F4/1 G4/1 E4/2 | D4/6 r/2"), 0.6, 112, pan=0.58, reverb=0.6, db=-18)
    for depart, basses, v in ((0, ["D"] * 4, 0.35), (48, BASSES_B, 0.45), (112, ["D"] * 8, 0.4)):
        for l in tenue(basses, depart, groupe=2):
            p.chant(I.choeur, l, v, chanteurs=8, voyelle="m", reverb=0.5, db=-28)
    p.frappe(grave(62), [t for m in range(0, 4) for t in (m * 4,)], 0.45, 0.5, reverb=0.4, db=-20)
    p.frappe(grave(66), [x for m in range(4, 12) for x in ((m * 4, 1), (m * 4 + 2.5, 0.55))], 0.5, 0.47, reverb=0.35, db=-20)
    p.frappe(grave(66), [x for m in range(12, 20) for x in ((m * 4, 1), (m * 4 + 1.5, 0.5), (m * 4 + 2.5, 0.7))], 0.6, 0.47, reverb=0.35, db=-20)
    p.frappe(grave(60), [x for m in range(20, 28) for x in ((m * 4, 1), (m * 4 + 1.5, 0.6), (m * 4 + 2, 0.85), (m * 4 + 3.5, 0.5))], 0.85, 0.5, reverb=0.4, db=-20)
    p.frappe(bord(170), [x for m in range(12, 28) for x in ((m * 4 + 1, 0.8), (m * 4 + 3, 0.9), (m * 4 + 3.5, 0.5))], 0.4, 0.66, db=-26)
    p.frappe(lambda v, r: I.sistre(v, r), [x for m in range(20, 28) for x in ((m * 4 + 1, 0.8), (m * 4 + 3, 1))], 0.6, 0.72, reverb=0.4, db=-29)
    p.frappe(grave(62), [m * 4 for m in range(28, 36, 2)], 0.45, 0.5, reverb=0.4, db=-20)
    p.rendre("accueil", -17)


def carte():
    """Carte d'Égypte : la harpe roule comme le fleuve, à six temps."""
    p = Morceau(160, 48 * 6, True, 2.6, 21)
    A = lire("""A4/3 C5/3 | D5/4' C5/2 | A4/3 G4/3 | A4/6 | F4/3 G4/3 | A4/2 C5/2 A4/2 | G4/5 r/1 | r/6 |
                C5/3 D5/3 | F5/4' D5/2 | C5/3 A4/3 | C5/6 | A4/3 G4/3 | F4/2 G4/2 A4/2% | F4/5 r/1 | r/6""")
    bA = ["F", "D", "F", "F", "D", "F", "C", "C", "F", "D", "F", "A", "D", "C", "F", "F"]
    B = lire("D5/3 C5/3 | A4/4 G4/2 | A4/3 F4/3 | D4/6 | F4/3 G4/3 | A4/2 G4/2 F4/2 | G4/5 r/1 | r/6")
    bB = ["D", "D", "F", "D", "D", "F", "C", "C"]
    onde = [[0, 7, 12, 14, 12, 7], [0, 7, 14, 19, 14, 7], [0, 12, 7, 14, 19, 12]]
    for d, b, v in ((0, ["F"] * 4, 0.42), (24, bA, 0.5), (120, bB, 0.45), (168, bA, 0.58), (264, ["F", "D", "C", "F"], 0.42)):
        p.pince(I.harpe, arpeges(b, onde, d, 6, 1), v, pan=0.38, reverb=0.38, tenue=1.3, db=-25)
    p.chant(I.flute, A, 0.72, 24, pan=0.6, reverb=0.45, db=-18)
    p.pince(I.corde, B, 0.75, 120, pan=0.6, reverb=0.4, tenue=1.4, genre="lyre", db=-19)
    p.chant(I.flute, lire("r/18 | A4/6 | r/12 | C5/5 r/1 | r/6"), 0.45, 120, pan=0.62, reverb=0.7, db=-23)
    p.chant(I.flute, A, 0.82, 168, pan=0.6, reverb=0.45, db=-18)
    p.pince(I.corde, A, 0.6, 168, octave=-1, pan=0.42, reverb=0.35, tenue=1.4, genre="lyre", db=-25)
    p.frappe(bord(150), [x for m in range(20, 44) for x in ((m * 6, 1), (m * 6 + 3, 0.6), (m * 6 + 5, 0.4))], 0.28, 0.64, reverb=0.4, db=-26)
    p.frappe(grave(72), [m * 6 for m in range(4, 44, 2)], 0.32, 0.5, reverb=0.4, db=-20)
    p.rendre("carte", -19)


def haleurs():
    """Chantier de l'Ancien Empire : la flûte lance, les hommes répondent, au pas du halage."""
    p = Morceau(58, 28 * 4, False, 1.8, 31)
    appels = ["D4/1.5 A4/.5 A4/1 G4/.5 A4/.5 | F4/1.5 G4/.5 A4/2", "A4/1 C5/.5 A4/.5 G4/1 A4/1 | F4/1 G4/1 A4/2",
              "D5/1.5' C5/.5 A4/1 G4/1 | A4/1 C5/1 A4/2", "A4/1 G4/.5 F4/.5 G4/1 A4/1 | G4/1 F4/1 D4/2"]
    reponses = ["D3/1 F3/1 G3/1.5 F3/.5 | D3/3 r/1", "D3/1 F3/1 G3/1 A3/1 | G3/1 F3/1 D3/1.5 r/.5", "A3/1 G3/1 F3/1 G3/1 | D3/3 r/1", "F3/1 G3/1 F3/1 D3/1 | C3/1 D3/2 r/1"]
    ordre = [0, 1, 2, 3, 1, 2]
    for k, o in enumerate(ordre):
        d = 8 + k * 16
        p.chant(I.flute, lire(appels[o]), 0.78 if k else 0.65, d, pan=0.62, reverb=0.4, db=-18)
        p.de(2)
        p.chant(I.choeur, lire(reponses[o]), 0.9, d + 8, reverb=0.35, chanteurs=12, voyelle="a" if k in (2, 5) else "o", ecart=0.06, db=-18.5)
        if k in (2, 5):
            p.de(3)
            p.chant(I.choeur, [(t, l, m - 7 if m > 53 else m, x) for t, l, m, x in lire(reponses[o])], 0.6, d + 8, reverb=0.35, chanteurs=6, voyelle="o", db=-22)
        p.de(1)
    pas = [m * 4 for m in range(27)]
    p.frappe(grave(56), [(t + e, f) for t in pas for e, f in ((0, 1), (2, 0.7))], 0.62, 0.48, reverb=0.3, db=-20)
    p.de(2)
    p.frappe(I.claquoirs, [(t + e, f) for t in pas[1:26] for e, f in ((1, 0.8), (3, 1))], 0.6, 0.66, reverb=0.35, db=-25)
    p.de(3)
    p.frappe(I.claquoirs, [t + 3.5 for t in pas[6:26:2]], 0.4, 0.66, reverb=0.35, db=-30)
    p.frappe(I.mains, [(t + e, f) for t in pas[10:26] for e, f in ((1, 0.8), (3, 1))], 0.6, 0.36, reverb=0.3, db=-25)
    p.frappe(I.sistre, [t + 3 for t in pas[18:26]], 0.45, 0.76, reverb=0.35, db=-29)
    p.de(1, 1)  # aux débuts, une poignée d'hommes répond
    for k, o in enumerate(ordre):
        p.chant(I.choeur, lire(reponses[o]), 0.7, 16 + k * 16, reverb=0.35, chanteurs=4, voyelle="o", ecart=0.06, db=-21)
    p.rendre("haleurs", -19, evolue=True)


def plateau():
    """Chantier de l'Ancien Empire, moment calme : la longue flûte seule sur le plateau, un bourdon de voix au loin."""
    p = Morceau(50, 21 * 4, False, 3.2, 41)
    phrases = """r/2 D4/2 | A4/4 G4/1 A4/.5 G4/.5 | F4/1.5 G4/.5 D4/3 r/2 |
                 F4/1 G4/1 A4/3' C5/1 | A4/3 r/2 G4/.5 A4/.5 | C5/2% A4/1 G4/1 | F4/1 G4/.5 F4/.5 D4/3 r/3 |
                 D5/3.5' C5/.5 A4/2 | C5/1 A4/.5 G4/.5 A4/3 r/2 | F4/1 G4/1 A4/1 G4/.5 F4/.5 | G4/2 F4/.5 D4/.5 C4/1 | D4/5, r/3 |
                 A4/2 G4/1 F4/1 | D4/6"""
    p.chant(I.flute, lire(phrases), 0.72, 4, pan=0.54, reverb=0.6, db=-18)
    bourdon = [(4 + k * 12, 10, m, "") for k, m in enumerate((38, 38, 41, 38, 38, 38))]
    p.de(2)
    p.chant(I.choeur, bourdon, 0.42, chanteurs=8, voyelle="m", reverb=0.7, ecart=0.3, db=-28)
    p.de(3)
    p.chant(I.choeur, [(t + 1, 8, m + 7, o) for t, _, m, o in bourdon[1:]], 0.3, chanteurs=6, voyelle="m", reverb=0.7, ecart=0.3, db=-28)
    p.de(1)
    p.frappe(I.claquoirs, [x for k in range(1, 7) for x in (k * 12 + 3, k * 12 + 3.5)], 0.3, 0.7, reverb=0.8, db=-25)
    p.de(2)
    p.frappe(grave(54), [4 + k * 12 for k in range(6)], 0.4, 0.45, reverb=0.7, db=-20)
    p.rendre("plateau", -21, evolue=True)


def harpe_de_kheops():
    """Chantier de Khéops : la harpe arquée, attestée à partir de la IVe dynastie, porte le thème."""
    p = Morceau(66, 32 * 4, False, 2.4, 51)
    ost = [[0, 12, 7, 12, 14, 12, 7, 12], [0, 12, 7, 12, 19, 14, 12, 7]]
    p.pince(I.harpe, arpeges(["D"] * 2, ost), 0.42, 0, pan=0.34, reverb=0.35, db=-25)
    p.pince(I.harpe, arpeges(BASSES_A, ost), 0.45, 8, pan=0.34, reverb=0.35, db=-25)
    p.pince(I.harpe, lire(THEME_A), 0.78, 8, pan=0.52, reverb=0.4, tenue=1.5, db=-19)
    p.pince(I.harpe, arpeges(BASSES_B, VAGUES), 0.48, 40, pan=0.34, reverb=0.35, db=-25)
    p.de(2)
    p.chant(I.flute, lire(THEME_B), 0.72, 40, pan=0.64, reverb=0.5, db=-18)
    p.de(1)
    solo = """D5/.5 C5/.5 A4/.5 G4/.5 A4/1 F4/1 | G4/.5 F4/.5 E4/.5 D4/.5 E4/2 | F4/.5 G4/.5 A4/.5 C5/.5 D5/1 C5/1 | A4/2 E4/2 |
              C5/.5 A4/.5 G4/.5 A4/.5 F4/1 D4/1 | E4/.5 F4/.5 G4/.5 E4/.5 C4/2 | D4/.5 E4/.5 F4/.5 G4/.5 A4/.5 G4/.5 E4/.5 C4/.5 | D4/4"""
    p.pince(I.harpe, lire(solo), 0.75, 72, pan=0.52, reverb=0.4, tenue=1.6, db=-19)
    p.pince(I.harpe, arpeges(["D", "A", "F", "A", "D", "C", "G", "D"], CALME), 0.42, 72, pan=0.34, reverb=0.35, db=-25)
    p.pince(I.harpe, arpeges(["D", "C", "G", "D"], CALME), 0.42, 104, pan=0.34, reverb=0.4, db=-25)
    fin = lire("D5/1.5' C5/.5 A4/1 G4/.5 A4/.5 | F4/1 G4/.5 F4/.5 E4/1 C4/1 | D4/1 E4/.5 F4/.5 G4/1 E4/1, | D4/5")
    p.de(2)
    p.chant(I.flute, fin, 0.66, 104, pan=0.64, reverb=0.55, db=-18)
    p.de(1)
    p.pince(I.harpe, [(120, 6, midi("D3"), ""), (120.08, 6, midi("A3"), ""), (120.16, 6, midi("D4"), ""), (120.26, 6, midi("A4"), "")], 0.5, pan=0.4, reverb=0.5, db=-19)
    p.de(3)
    p.frappe(I.claquoirs, [(m * 4 + e, f) for m in range(10, 26) for e, f in ((1, 0.7), (3, 1), (3.5, 0.5))], 0.42, 0.7, reverb=0.4, db=-25)
    p.frappe(I.sistre, [m * 4 for m in range(18, 27, 2)], 0.4, 0.3, reverb=0.5, db=-29)
    p.de(1, 1)  # aux débuts, la harpe est seule et tient aussi la partie de flûte
    p.pince(I.harpe, lire(THEME_B), 0.7, 40, pan=0.52, reverb=0.4, tenue=1.5, db=-19)
    p.pince(I.harpe, fin, 0.62, 104, pan=0.52, reverb=0.45, tenue=1.5, db=-19)
    p.rendre("harpe_de_kheops", -20, evolue=True)


def artisans():
    """Vallée des Rois : luth, hautbois double et tambourin rond, instruments du Nouvel Empire, sur sept temps."""
    p = Morceau(188, 34 * 7, False, 1.6, 61)
    riff = [lire("D3/1 D4/1 C4/1 A3/1 Bb3/1 A3/1 G3/1"), lire("D3/1 A3/1 Bb3/1 A3/1 G3/1 F3/1 Eb3/1"), lire("F3/1 C4/1 Bb3/1 A3/1 G3/1 A3/1 F3/1"), lire("D3/1 A3/1 G3/1 F3/1 Eb3/1 D3/2")]
    plan = [0, 0, 0, 1, 0, 0, 2, 3]
    for m in range(32):
        p.pince(I.corde, riff[plan[m % 8]], 0.62 if m < 4 or 20 <= m < 24 else 0.52, m * 7, pan=0.36, reverb=0.25, genre="luth", tenue=0.9, db=-25)
    p.pince(I.corde, [(224, 6, 50, ""), (224.1, 6, 57, ""), (224.2, 6, 62, "")], 0.6, pan=0.36, reverb=0.4, genre="luth", db=-19)
    A = lire("""A4/3' G4/2 F4/2 | G4/3 A4/4 | Bb4/2 A4/1 G4/2 A4/2 | F4/3 Eb4/2 D4/2 |
                A4/3' G4/2 F4/2 | G4/2 A4/1 C5/4 | Bb4/2 A4/1 G4/1 F4/1 Eb4/2 | D4/6 r/1""")
    B = lire("""D5/3% C5/2 Bb4/2 | C5/3 A4/4 | Bb4/2 C5/1 D5/2 C5/2 | A4/6 r/1 |
                C5/2 Bb4/1 A4/2 G4/2 | A4/2 G4/1 F4/4 | G4/1 A4/1 Bb4/1 A4/1 G4/1 F4/1 Eb4/1 | D4/6 r/1""")
    p.de(2)
    p.chant(I.anche, A, 0.68, 28, pan=0.6, reverb=0.35, doux=0.5, db=-19)
    p.chant(I.anche, B, 0.74, 84, pan=0.6, reverb=0.35, doux=0.5, db=-19)
    p.de(1)
    p.pince(I.corde, [(t, l, m, o) for t, l, m, o in A if t < 56], 0.8, 140, pan=0.5, reverb=0.3, genre="luth", tenue=1.2, db=-19)
    p.de(2)
    p.chant(I.anche, A[len(A) // 2:], 0.7, 168, pan=0.6, reverb=0.35, doux=0.5, db=-19)
    p.de(1)
    p.frappe(lambda v, r: I.peau(105, v, r, 0.6), [m * 7 for m in range(4, 32)], 0.5, 0.5, reverb=0.2, db=-21)
    p.de(2)
    p.frappe(lambda v, r: I.peau(105, v, r, 0.5, 0.3), [m * 7 + 3 for m in range(8, 32)], 0.32, 0.5, reverb=0.2, db=-21)
    p.de(3)
    p.frappe(bord(230), [(m * 7 + e, f) for m in range(8, 32) for e, f in ((2, 0.5), (4, 0.6), (5, 1), (6, 0.5))], 0.36, 0.56, reverb=0.2, db=-26)
    p.frappe(I.claquoirs, [m * 7 + 5 for m in range(12, 20)], 0.4, 0.75, reverb=0.3, db=-25)
    p.de(1, 1)  # aux débuts, un seul musicien : le luth joue aussi les airs du hautbois
    for notes, d in ((A, 28), (B, 84), (A[len(A) // 2:], 168)):
        p.pince(I.corde, notes, 0.72, d, pan=0.54, reverb=0.3, genre="luth", tenue=1.2, db=-19)
    p.rendre("artisans", -20, evolue=True)


def lampes():
    """Au fond de la tombe : lyre lente et voix graves, à la lueur des lampes."""
    p = Morceau(54, 25 * 4, False, 3.8, 71)
    b = ["D", "D", "A", "D", "F", "C", "G", "D"]
    motif = [[0, None, 12, 7, None, 14, 12, None], [0, None, 7, None, 12, None, None, 7], [0, None, 12, None, 17, 14, 7, None]]
    for d in (0, 32, 64):
        p.pince(I.corde, arpeges(b, motif, d), 0.55, pan=0.4, reverb=0.45, genre="lyre", tenue=1.6, db=-25)
    p.pince(I.corde, lire("r/8 | A4/1 G4/1 F4/2 | D4/4 | F4/1 G4/1 A4/2 | G4/1 E4/1 C4/2 | D4/1 F4/1 G4/1 E4/1 | D4/4"), 0.7, 0, pan=0.56, reverb=0.55, genre="lyre", tenue=1.8, db=-19)
    chant = lire("r/8 | A4/2 Bb4/1 A4/1 | G4/1 F4/1 D4/2 | F4/2 G4/1 A4/1 | G4/3 E4/1 | D4/1 F4/1 G4/1 E4/1 | D4/3 r/1")
    p.de(2)
    p.chant(I.anche, chant, 0.42, 32, pan=0.62, reverb=0.8, doux=1.0, double=False, db=-22)
    p.de(1)
    p.pince(I.corde, lire("D5/1.5 C5/.5 A4/2 | G4/1 A4/1 F4/2 | E4/2 A4/2 | D4/4 | F4/1 A4/1 C5/2 | G4/2 E4/2 | D4/1 F4/1 G4/1 E4/1 | D4/4"), 0.66, 64, pan=0.56, reverb=0.55, genre="lyre", tenue=1.8, db=-19)
    p.de(3)
    for d in (16, 32, 64):
        for l in tenue(b, d, groupe=2)[: 1 if d == 16 else 2]:
            if d == 16:
                l = l[:2]
            p.chant(I.choeur, [(t, x - 0.6, m, o) for t, x, m, o in l], 0.42, chanteurs=8, voyelle="m", reverb=0.8, ecart=0.15, db=-28)
    p.de(1)
    p.frappe(grave(50), [k * 16 for k in range(6)], 0.35, 0.5, reverb=0.9, db=-20)
    p.de(1, 1)  # aux débuts, la lyre est seule et reprend l'air du hautbois
    p.pince(I.corde, chant, 0.6, 32, pan=0.56, reverb=0.6, genre="lyre", tenue=1.8, db=-19)
    p.rendre("lampes", -21, evolue=True)


# ---------------------------------------------------------------- signaux courts

def signaux():
    p = Morceau(84, 12, False, 2.8, 81, 5)
    p.frappe(grave(58), [(0, 1), (1.5, 0.6), (2, 0.8), (3.5, 0.6), (4, 1), (5.5, 0.6), (6, 0.8), (7, 0.6), (7.5, 0.7), (8, 1.2)], 0.85, 0.5, reverb=0.4, db=-20)
    p.frappe(I.sistre, [1, 3, 5, 7, 8], 0.8, 0.7, reverb=0.45, db=-29)
    p.frappe(I.mains, [1, 3, 5, 7, 8], 0.6, 0.35, reverb=0.35, db=-25)
    fin = "D4/1.5 A4/.5 A4/1 G4/.5 A4/.5 | D5/1.5 C5/.5 A4/1 C5/1 | D5/4"
    p.chant(I.flute, lire(fin), 0.95, 0, octave=1, pan=0.6, reverb=0.5, db=-23)
    p.chant(I.flute, lire(fin), 0.9, 0, pan=0.56, reverb=0.5, db=-18)
    p.chant(I.choeur, lire(fin), 1.0, 0, octave=-1, chanteurs=14, voyelle="a", reverb=0.5, db=-18.5)
    p.chant(I.choeur, lire("D3/4 | D3/2 F3/1 G3/1 | A3/4"), 0.8, 0, chanteurs=8, voyelle="o", reverb=0.5, db=-18.5)
    p.pince(I.harpe, [(7 + k * 0.125, 3, m, "") for k, m in enumerate((50, 53, 55, 57, 60, 62, 65, 67, 69))], 0.6, pan=0.35, reverb=0.45, db=-19)
    p.pince(I.harpe, [(8.1 + k * 0.05, 4, m, "") for k, m in enumerate((50, 57, 62, 69, 74))], 0.8, pan=0.4, reverb=0.45, db=-19)
    p.rendre("monument_acheve", -16)

    p = Morceau(96, 4, False, 2.2, 82, 2.2)
    p.pince(I.harpe, lire("D4/.5 A4/.5 G4/.25 A4/.25 D5/2"), 0.75, pan=0.45, reverb=0.45, tenue=2, db=-19)
    p.pince(I.harpe, [(1.5, 3, 50, ""), (1.55, 3, 57, "")], 0.55, pan=0.4, reverb=0.45, db=-19)
    p.frappe(I.sistre, [1.5], 0.4, 0.65, reverb=0.4, db=-29)
    p.rendre("bonne_nouvelle", -19)

    p = Morceau(76, 4, False, 2.4, 83, 2.0)
    p.frappe(grave(52), [(0, 1), (0.5, 0.6)], 0.8, 0.5, reverb=0.45, db=-20)
    p.chant(I.flute, lire("A4/.75 F4/.5 E4/1.75,"), 0.7, 0.5, octave=0, pan=0.54, reverb=0.55, db=-18)
    p.rendre("mauvaise_nouvelle", -19)

    p = Morceau(80, 4, False, 2.4, 84, 1.8)
    p.pince(I.harpe, lire("D3/.5 A3/.5 D4/.5 E4/2"), 0.62, pan=0.45, reverb=0.45, tenue=2, db=-19)
    p.frappe(I.claquoirs, [0, 1.5], 0.4, 0.62, reverb=0.4, db=-25)
    p.rendre("decision", -20)


TOUS = [accueil, carte, haleurs, plateau, harpe_de_kheops, artisans, lampes, signaux]

if __name__ == "__main__":
    voulus = [a for k, a in enumerate(sys.argv[1:]) if not a.startswith("--") and sys.argv[k] != "--brut"]
    for m in TOUS:
        if not voulus or m.__name__ in voulus:
            m()
