#!/usr/bin/env python3
"""Fabrique game/data/recit/<monument>.json : texte dit, sous-titres calés sur la voix, mise en scène et trouvailles.

Usage : python3 outils/recit/assembler.py MONUMENT [DOSSIER_DES_VOIX]
Les voix r_<chapitre>_<étape>.mp3 sont copiées dans game/assets/recit/<monument>/. Demande ffmpeg.
"""
import importlib, json, os, re, shutil, subprocess, sys
sys.path.insert(0, os.path.dirname(__file__))
MONUMENT = sys.argv[1] if len(sys.argv) > 1 else "djeser"
TITRES = {"djeser": "La pyramide à degrés de Djéser", "rhomboidale": "La pyramide rhomboïdale de Snéfrou", "pyramide_rouge": "La pyramide rouge de Snéfrou", "kheops": "La Grande Pyramide de Khéops", "khephren": "La pyramide de Khéphren"}
C = importlib.import_module("texte_" + MONUMENT).C
scene = importlib.import_module("scene_" + MONUMENT)
SCENE, TROUVAILLES = scene.SCENE, scene.TROUVAILLES

ICI = os.path.dirname(os.path.abspath(__file__))
JEU = os.path.join(ICI, "..", "..", "game")
SON = os.path.join(JEU, "assets", "recit", MONUMENT)

def ecoute(f):
    r = subprocess.run(["ffmpeg", "-hide_banner", "-i", f, "-af", "silencedetect=noise=-38dB:d=0.22", "-f", "null", "-"], capture_output=True, text=True).stderr
    h, m, s = re.search(r"Duration: (\d+):(\d+):([\d.]+)", r).groups()
    fins = [float(x) for x in re.findall(r"silence_end: ([\d.]+)", r)]
    debuts = [float(x) for x in re.findall(r"silence_start: ([\d.]+)", r)]
    return int(h) * 3600 + int(m) * 60 + float(s), list(zip(debuts, fins))

def phrases(texte, duree, trous, dites=None):
    """Une phrase commence au silence le plus proche de l'endroit attendu d'après la longueur du texte."""
    p = [x.strip() for x in re.split(r"(?<=[.!?])\s+", texte)]
    # Les phrases très courtes restent avec la suivante.
    q = []
    for x in p:
        if q and (len(q[-1]) < 26 or len(x) < 12) and len(q[-1]) + len(x) < 110: q[-1] += " " + x
        else: q.append(x)
    # Début exact de chaque phrase, noté quand la voix a été montée.
    if dites and len(dites) == len(q): return [{"a": d["a"], "texte": x} for d, x in zip(dites, q)]
    debut = trous[0][1] if trous and trous[0][0] < 0.05 else 0
    total, vu, sortie, avant = sum(map(len, q)), 0, [], -1
    for k, x in enumerate(q):
        attendu = debut + (duree - debut) * vu / total
        if k == 0: a = debut
        else:
            pres = [f for d, f in trous if f > avant + 0.8 and abs(f - attendu) < 2.2]
            a = min(pres, key=lambda f: abs(f - attendu)) if pres else attendu
        sortie.append({"a": round(a, 2), "texte": x})
        avant = a
        vu += len(x)
    return sortie

def main(voix):
    os.makedirs(SON, exist_ok=True)
    chapitres, total, dit = [], 0, 0
    dites = json.load(open(os.path.join(ICI, f"voix_{MONUMENT}.json"), encoding="utf-8"))
    for c, (titre, etapes) in enumerate(C):
        liste = []
        for k, (nom, _, texte) in enumerate(etapes):
            f = f"r_{c}_{k}.mp3"
            source = os.path.join(voix, f)
            if os.path.abspath(source) != os.path.abspath(os.path.join(SON, f)): shutil.copy(source, SON)
            d, trous = ecoute(source)
            s = dict(SCENE[(c, k)])
            pause = s.pop("pause", 2.5)
            liste.append({"titre": nom, "voix": f"res://assets/recit/{MONUMENT}/{f}", "duree": round(d + pause, 1), "phrases": phrases(texte, d, trous, dites.get(f"{c}_{k}")), **s})
            total += d + pause; dit += d
        chapitres.append({"titre": titre, "etapes": liste})
    livre = {"monument": MONUMENT, "titre": TITRES[MONUMENT], "chapitres": chapitres, "trouvailles": TROUVAILLES, "acheve": scene.ACHEVE}
    sortie = os.path.join(JEU, "data", "recit", MONUMENT + ".json")
    os.makedirs(os.path.dirname(sortie), exist_ok=True)
    with open(sortie, "w", encoding="utf-8") as o: json.dump(livre, o, ensure_ascii=False, indent=1)
    for c in chapitres: print(f"{c['titre']} : {sum(e['duree'] for e in c['etapes']) / 60:.1f} min")
    print(f"Total {total / 60:.1f} min, dont {dit / 60:.1f} de parole")

main(sys.argv[2] if len(sys.argv) > 2 else SON)
