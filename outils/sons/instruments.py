"""Instruments de la musique d'Imhotep.

Tout est synthétisé ici (flûte, hautbois, luth, lyre, chœur, percussions), sauf la harpe, jouée avec les échantillons
de la banque libre FluidR3_GM (licence MIT, Frank Wen ; paquet Debian fluid-soundfont-gm).
Chaque fonction renvoie un signal mono à 44,1 kHz ; le placement et la réverbération sont dans musique.py.
"""
import os
import subprocess
import tempfile

import mido
import numpy as np
import soundfile as sf
from numba import njit, prange
from scipy.ndimage import gaussian_filter1d
from scipy.signal import butter, sosfilt, sosfiltfilt

SR = 44100
BANQUE = os.environ.get("BANQUE", "/usr/share/sounds/sf2/FluidR3_GM.sf2")
TABLE = np.sin(2 * np.pi * np.arange(8193) / 8192)
NOMS = {"C": 0, "D": 2, "E": 4, "F": 5, "G": 7, "A": 9, "B": 11}


def midi(nom):
    """« Eb4 » : 63."""
    return 12 * (int(nom[-1]) + 1) + NOMS[nom[0]] + nom.count("#") - nom[1:].count("b")


# Accord par quintes justes à partir de ré, comme on accorde des cordes à l'oreille : notre choix, l'accord ancien est inconnu.
QUINTES = {2: 0, 9: 2, 4: 4, 11: 6, 6: 8, 7: -2, 0: -4, 5: -6, 10: -8, 3: -10, 8: -12, 1: 10}


def hz(m):
    m = np.asarray(m, float)
    juste = np.vectorize(lambda x: QUINTES[int(round(x)) % 12])(m) / 100
    return 440 * 2 ** ((m + juste - 69) / 12)


def filtre(x, bas=None, haut=None, ordre=2):
    if bas:
        x = sosfilt(butter(ordre, bas, "highpass", fs=SR, output="sos"), x)
    if haut:
        x = sosfilt(butter(ordre, haut, "lowpass", fs=SR, output="sos"), x)
    return x


def lent(rng, n, hertz):
    """Bruit lent, d'écart type 1 : dérives de justesse et de souffle."""
    pas = max(1, int(SR / hertz / 8))
    m = n // pas + 16
    v = gaussian_filter1d(rng.standard_normal(m), 4)
    v /= v.std() + 1e-9
    return np.interp(np.arange(n) / pas, np.arange(m), v)


@njit(parallel=True, fastmath=True, cache=True)
def harmoniques(phase, f0, amps, freqs_env, env_db, table, sr):
    """Somme d'harmoniques. amps[k] : part propre du rang k ; env_db : enveloppe spectrale fixe (formants), en dB tous les 50 Hz."""
    n = len(phase)
    out = np.zeros(n)
    blocs = 64
    taille = n // blocs + 1
    for b in prange(blocs):
        for i in range(b * taille, min(n, (b + 1) * taille)):
            s = 0.0
            for k in range(len(amps)):
                f = f0[i] * (k + 1)
                if f > 0.42 * sr:
                    break
                g = amps[k]
                if len(env_db) > 1:
                    p = f / 50.0
                    j = int(p)
                    if j >= len(env_db) - 1:
                        break
                    g *= env_db[j] + (env_db[j + 1] - env_db[j]) * (p - j)
                x = phase[i] * (k + 1)
                x = (x - np.floor(x)) * 8192
                j = int(x)
                s += g * (table[j] + (table[j + 1] - table[j]) * (x - j))
            out[i] = s
    return out


def ligne(notes, duree, rng, glisse=0.035, vibrato=(5.1, 14), attaque=0.05, relache=0.09, derive=4):
    """Courbes continues d'une voix : fréquence et souffle. notes : (début s, durée s, midi, force, ornement)."""
    n = int(duree * SR)
    t = np.arange(n) / SR
    hauteur = np.zeros(n)
    force = np.zeros(n)
    vib = np.zeros(n)
    notes = sorted(notes)
    dernier = 0
    for k, (d, l, m, v, orn) in enumerate(notes):
        a, b = int(d * SR), min(n, int((d + l) * SR))
        if a >= n:
            break
        hauteur[dernier:b] = m
        dernier = b
        lie = k > 0 and abs(notes[k - 1][0] + notes[k - 1][1] - d) < 0.02
        # Appoggiature ou mordant : la voisine, très brève, avant la vraie note.
        if orn == "'":
            hauteur[a:a + int(0.07 * SR)] = m + 2
        elif orn == ",":
            hauteur[a:a + int(0.07 * SR)] = m - 2
        elif orn == "%":
            hauteur[a + int(0.08 * SR):a + int(0.16 * SR)] = m + 2
        x = np.arange(b - a) / SR
        if len(x) == 0:
            continue
        # La note enfle puis retombe un peu ; un coup de langue léger sépare deux notes liées.
        e = (0.82 + 0.18 * np.sin(np.pi * np.clip(x / max(l, 0.2), 0, 1) ** 0.8)) * v
        e *= np.clip(x / (0.018 if lie else attaque), 0.45 if lie else 0, 1)
        suite = k + 1 < len(notes) and abs(notes[k + 1][0] - d - l) < 0.02
        if not suite:
            e *= np.clip((l - x) / min(relache, l / 2), 0, 1)
        force[a:b] = np.maximum(force[a:b], e)
        vib[a:b] = np.clip((x - 0.25) / 0.6, 0, 1) * min(1, l / 0.8)
    hauteur[dernier:] = hauteur[max(0, dernier - 1)]
    premiers = np.flatnonzero(hauteur)
    if len(premiers):
        hauteur[:premiers[0]] = hauteur[premiers[0]]
    # Chaque degré garde l'accord par quintes, puis les passages glissent.
    degres = np.unique(hauteur)
    corr = np.zeros(n)
    for m in degres:
        if m > 0:
            corr[hauteur == m] = QUINTES[int(round(m)) % 12] / 100
    lisse = gaussian_filter1d((hauteur + corr)[::20], glisse * SR / 20 / 2.5)
    h = np.interp(np.arange(n), np.arange(len(lisse)) * 20, lisse)
    force = gaussian_filter1d(force[::20], 0.008 * SR / 20)
    force = np.interp(np.arange(n), np.arange(len(force)) * 20, force)
    v = gaussian_filter1d(vib[::200], 8)
    v = np.interp(np.arange(n), np.arange(len(v)) * 200, v)
    taux = vibrato[0] + 0.35 * lent(rng, n, 0.7)
    h = h + (v * vibrato[1] * np.sin(2 * np.pi * np.cumsum(taux) / SR) * (1 + 0.25 * lent(rng, n, 0.8)) + derive * lent(rng, n, 1.5)) / 100
    # L'attaque part un peu sous la note, comme un souffle qui se pose.
    f0 = 440 * 2 ** ((h - 69 - 0.35 * np.exp(-np.clip(force, 0, None) * 14)) / 12)
    return f0, np.clip(force * (1 + 0.05 * lent(rng, n, 4)), 0, None)


def flute(notes, duree, graine=1, souffle=1.0):
    """Longue flûte oblique de roseau, proche du ney : fondamentale ronde et beaucoup d'air."""
    rng = np.random.default_rng(graine)
    f0, a = ligne(notes, duree, rng, glisse=0.045, vibrato=(4.7, 17), attaque=0.09, relache=0.14, derive=5)
    ph = np.cumsum(f0) / SR + rng.random()
    rien = np.ones(1)
    pur = harmoniques(ph, f0, np.array([1, 0.30, 0.22, 0.06, 0.05, 0.02, 0.012]), rien, rien, TABLE, SR)
    vif = harmoniques(ph, f0, np.array([0.55, 0.62, 0.45, 0.24, 0.17, 0.09, 0.06, 0.03, 0.02]), rien, rien, TABLE, SR)
    n = len(f0)
    # Le souffle se colore autour des harmoniques : un bruit lent module chacun d'eux.
    b1 = filtre(rng.standard_normal(n), None, 140) * 9
    b2 = filtre(rng.standard_normal(n), None, 260) * 7
    air = b1 * np.sin(2 * np.pi * ph) + 0.8 * b2 * np.sin(4 * np.pi * ph) + 0.5 * b2 * np.sin(6 * np.pi * ph + 1)
    sifflement = filtre(rng.standard_normal(n), 1800, 6500) * 0.035
    pente = np.clip(np.gradient(gaussian_filter1d(a[::50], 6)) * 26, 0, 1)
    chiff = np.interp(np.arange(n), np.arange(len(pente)) * 50, pente)
    x = pur * a + vif * a ** 2.2 * 0.8
    x += souffle * (0.085 * air * a ** 0.8 + sifflement * (0.35 * a + 0.9 * chiff * np.minimum(1, a * 3)))
    return filtre(x, 150, 7500) * 0.30


def enveloppe(pics, pente=-9, coupe=5500):
    """Enveloppe de formants : (fréquence, largeur, dB) ; renvoie des gains tous les 50 Hz."""
    f = np.arange(0, 9000, 50.0)
    db = pente * np.log2(np.maximum(f, 200) / 200)
    g = 10 ** (db / 20)
    bosses = sum(10 ** (d / 20) / (1 + ((f - c) / l) ** 2) for c, l, d in pics)
    g = g * (0.12 + bosses)
    return g / (1 + (f / coupe) ** 6)


def anche(notes, duree, graine=2, double=True, doux=0.0):
    """Hautbois double du Nouvel Empire : deux tuyaux de roseau joués ensemble, jamais tout à fait d'accord."""
    rng = np.random.default_rng(graine)
    env = enveloppe([(950, 330, 6), (1900, 420, 0), (3000, 500, -4)], pente=-5, coupe=4200 - 1400 * doux)
    out = 0
    for tuyau in range(2 if double else 1):
        f0, a = ligne(notes, duree, rng, glisse=0.03, vibrato=(5.3, 12), attaque=0.035, relache=0.06, derive=4)
        f0 = f0 * 2 ** ((tuyau * 9 - 4) / 1200)
        ph = np.cumsum(f0) / SR + rng.random()
        k = np.arange(1, 25)
        amps = np.where(k % 2 == 1, 1.0, 0.55) * k ** -0.35
        x = harmoniques(ph, f0, amps, np.ones(1), env, TABLE, SR)
        bruit = filtre(rng.standard_normal(len(x)), 900, 4500) * 0.05
        out = out + (x * a ** 1.15 + bruit * a)
    return filtre(out, 200, 5500) * 0.10


VOYELLES = {
    "o": [(400, 70, 6), (780, 90, 2), (2500, 160, -16), (2900, 180, -18)],
    "a": [(620, 90, 5), (1050, 110, 3), (2450, 160, -11), (2900, 180, -13)],
    "e": [(470, 80, 5), (1650, 130, -4), (2450, 160, -10), (3200, 200, -16)],
    "m": [(250, 60, 7), (900, 200, -22), (2200, 300, -30)],
}


def choeur(notes, duree, graine=3, chanteurs=9, voyelle="o", ecart=0.045):
    """Voix d'hommes sans paroles. Chaque chanteur a sa justesse, son vibrato et son petit retard."""
    rng = np.random.default_rng(graine)
    n = int(duree * SR)
    out = np.zeros((2, n))
    k = np.arange(1, 36)
    for c in range(chanteurs):
        taille = 1 + rng.normal(0, 0.05)
        env = enveloppe([(f * taille, l, d) for f, l, d in VOYELLES[voyelle]], pente=-3.5, coupe=3800)
        retard = abs(rng.normal(0, ecart))
        siennes = [(d + retard + rng.normal(0, 0.012), l, m, v * rng.uniform(0.8, 1.1), o) for d, l, m, v, o in notes]
        siennes = [(max(0, d), l, m, v, o) for d, l, m, v, o in siennes]
        f0, a = ligne(siennes, duree, rng, glisse=0.07, vibrato=(rng.uniform(4.6, 5.8), rng.uniform(9, 22)), attaque=0.12, relache=0.2, derive=9)
        f0 = f0 * 2 ** (rng.normal(0, 7) / 1200) * (1 + 0.0035 * lent(rng, n, 45))
        x = harmoniques(np.cumsum(f0) / SR + rng.random(), f0, k ** -0.9, np.ones(1), env, TABLE, SR)
        x = x * a * (1 + 0.06 * lent(rng, n, 25)) + filtre(rng.standard_normal(n), 500, 3000) * a * 0.012
        p = rng.uniform(0.15, 0.85)
        out[0] += x * np.cos(p * np.pi / 2)
        out[1] += x * np.sin(p * np.pi / 2)
    return np.array([filtre(o, 90, 4200) for o in out]) * 0.55 / np.sqrt(chanteurs)


@njit(fastmath=True, cache=True)
def _corde(exc, periode, amorti, eclat, n):
    ligne_ = np.zeros(int(periode) + 3)
    m = len(ligne_)
    out = np.zeros(n)
    entier = int(periode - 0.5)
    frac = periode - 0.5 - entier
    prec = 0.0
    i = 0
    for t in range(n):
        a = ligne_[(i - entier) % m]
        b = ligne_[(i - entier - 1) % m]
        x = a + (b - a) * frac
        y = amorti * ((1 - eclat) * 0.5 * (x + prec) + eclat * x) if eclat > 0 else amorti * 0.5 * (x + prec)
        prec = x
        if t < len(exc):
            y += exc[t]
        ligne_[i % m] = y
        out[t] = y
        i = (i + 1) % m
    return out


def corde(m, v, duree, rng, genre="luth"):
    """Corde de boyau pincée (Karplus-Strong), avec une caisse à table de peau."""
    f = hz(m) * 2 ** (rng.normal(0, 2) / 1200)
    p = SR / f
    n = int((duree + 0.6) * SR)
    # Pincée au quart (luth, plectre) ou au milieu (lyre, doigts) : certains harmoniques s'effacent.
    exc = rng.uniform(-1, 1, int(p))
    exc = filtre(exc, None, (1500 + 4500 * v) if genre == "luth" else (900 + 2800 * v))
    ou = int(p * (0.17 if genre == "luth" else 0.4))
    exc = exc - np.roll(exc, ou) * 0.9
    exc -= exc.mean()
    exc /= np.abs(exc).max() + 1e-9
    t60 = (1.5 if genre == "luth" else 3.2) * (220 / f) ** 0.55
    x = _corde(exc, p, 10 ** (-3 / (t60 * f)), 0.0, n)
    fin = np.clip((duree + 0.45 - np.arange(n) / SR) / 0.4, 0, 1)
    x *= fin
    # Caisse : trois résonances larges, et le petit choc de la table.
    c = 0.6 * x
    for fr, q, g in ((190, 4, 0.8), (430, 5, 0.6), (900, 5, 0.35)) if genre == "luth" else ((140, 4, 0.9), (320, 4, 0.5)):
        c += g * sosfilt(butter(1, [fr * (1 - 0.5 / q), fr * (1 + 0.5 / q)], "bandpass", fs=SR, output="sos"), x)
    choc = np.exp(-np.arange(int(0.03 * SR)) / (0.005 * SR)) * filtre(rng.standard_normal(int(0.03 * SR)), 200, 1500)
    c[:len(choc)] += choc * 0.12 * v
    return c * v * 0.42


_harpe = {}


def preparer_harpe(hauteurs):
    """Enregistre une fois chaque note de harpe, à deux forces, avec fluidsynth."""
    a_faire = [(m, v) for m in sorted(set(hauteurs)) for v in (52, 88) if (m, v) not in _harpe]
    if not a_faire:
        return
    pas = 4.0
    mf = mido.MidiFile(ticks_per_beat=1000)
    tr = mido.MidiTrack()
    mf.tracks.append(tr)
    tr.append(mido.MetaMessage("set_tempo", tempo=1000000))
    tr.append(mido.Message("program_change", program=46))
    for m, v in a_faire:
        tr.append(mido.Message("note_on", note=int(m), velocity=v, time=0))
        tr.append(mido.Message("note_off", note=int(m), time=int(3.4 * 1000)))
        tr.append(mido.Message("note_on", note=0, velocity=0, time=600))
    with tempfile.TemporaryDirectory() as d:
        mf.save(f"{d}/h.mid")
        subprocess.run(["fluidsynth", "-ni", "-R", "0", "-C", "0", "-g", "0.8", "-r", str(SR), "-F", f"{d}/h.wav", BANQUE, f"{d}/h.mid"], check=True, capture_output=True)
        x, _ = sf.read(f"{d}/h.wav")
    x = x.mean(1)
    for k, cle in enumerate(a_faire):
        s = x[int(k * pas * SR):int((k + 1) * pas * SR)].copy()
        debut = np.argmax(np.abs(s) > 0.02 * np.abs(s).max())
        _harpe[cle] = s[max(0, debut - 40):] * np.clip((len(s) - debut - np.arange(len(s) - max(0, debut - 40))) / 2000, 0, 1)


def harpe(m, v, duree, rng):
    """Harpe arquée : échantillons de harpe assombris, car les cordes de boyau et la caisse de peau brillent moins."""
    base = _harpe[(m, 52 if v < 0.6 else 88)]
    r = 2 ** ((QUINTES[int(m) % 12] + rng.normal(0, 2)) / 1200)
    x = np.interp(np.arange(0, len(base) - 1, r), np.arange(len(base)), base)
    x = filtre(x, None, 1600 + 3600 * v, 1)
    x = x / (np.abs(x).max() + 1e-9) * v * 0.5
    n = min(len(x), int((duree + 0.9) * SR))
    return x[:n] * np.clip((n - np.arange(n)) / (0.7 * SR), 0, 1)


def peau(f, v, rng, duree=0.9, sec=0.0, doigt=False):
    """Tambour sur cadre : modes d'une membrane ronde ; grave au centre, claquant au bord."""
    n = int(duree * SR)
    t = np.arange(n) / SR
    x = np.zeros(n)
    modes = ((1, 1, 1), (1.594, 0.55, 0.6), (2.136, 0.4, 0.45), (2.296, 0.3, 0.4), (2.653, 0.25, 0.3), (2.918, 0.2, 0.28), (3.6, 0.14, 0.2))
    for r, a, d in modes:
        if doigt:
            a = a * r ** 0.9
        fr = f * r * (1 + rng.normal(0, 0.006))
        glisse = fr * t + fr * 0.05 * 0.03 * (1 - np.exp(-t / 0.03))
        x += a * np.sin(2 * np.pi * glisse + rng.uniform(0, 0.6)) * np.exp(-t / (0.32 * d * (1 - 0.6 * sec) * (90 / f) ** 0.4))
    main = filtre(rng.standard_normal(n), 250 if not doigt else 900, 1800 if not doigt else 5000) * np.exp(-t / (0.007 if doigt else 0.012))
    x += main * (0.5 if not doigt else 0.9)
    return x * np.clip(t / 0.0015, 0, 1) * v * 0.42


def claquoirs(v, rng):
    """Paire de claquoirs d'ivoire ou d'os : deux lames courbes frappées l'une contre l'autre."""
    n = int(0.16 * SR)
    t = np.arange(n) / SR
    x = np.zeros(n)
    for retard in (0, rng.uniform(0.0012, 0.004)):
        u = np.clip(t - retard, 0, None)
        ici = t >= retard
        for f, a, d in ((980, 1, 0.022), (1730, 0.8, 0.016), (2650, 0.55, 0.011), (3900, 0.35, 0.007)):
            f *= 1 + rng.normal(0, 0.02)
            x += ici * a * np.sin(2 * np.pi * f * u) * np.exp(-u / d)
        x += ici * filtre(rng.standard_normal(n), 1500, 6000) * np.exp(-u / 0.003) * 0.8
    return x * v * 0.22


def mains(v, rng, combien=7):
    """Battement de mains d'un petit groupe, jamais parfaitement ensemble."""
    n = int(0.3 * SR)
    x = np.zeros(n)
    for _ in range(combien):
        a = int(abs(rng.normal(0, 0.011)) * SR)
        m = int(0.09 * SR)
        c = rng.uniform(850, 1700)
        s = filtre(rng.standard_normal(m), c * 0.6, c * 2.2) * np.exp(-np.arange(m) / (rng.uniform(0.006, 0.012) * SR))
        x[a:a + m] += s * rng.uniform(0.5, 1)
    return x * v * 0.34 / np.sqrt(combien)


def sistre(v, rng, secousses=2, ecart=0.085):
    """Sistre : rondelles de métal qui glissent sur des tiges, un aller et un retour."""
    n = int((0.45 + secousses * ecart) * SR)
    x = np.zeros(n)
    t = np.arange(n) / SR
    for s in range(secousses):
        for _ in range(9):
            a = s * ecart + rng.uniform(0, 0.035)
            u = np.clip(t - a, 0, None)
            f = rng.uniform(3300, 8800)
            x += (t >= a) * np.sin(2 * np.pi * f * u) * np.exp(-u / rng.uniform(0.012, 0.06)) * rng.uniform(0.3, 1) * (1 if s == 0 else 0.7)
    x += filtre(rng.standard_normal(n), 5000, 11000) * np.exp(-t / 0.05) * 0.8
    return filtre(x, 2200, 11000) * v * 0.055
