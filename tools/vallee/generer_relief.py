"""Fabrique la carte de la Vallée des Rois à partir du relief réel.

Entrées : relief_copernicus.csv (altitudes Copernicus DEM GLO-30) et tombes.csv (positions).
Sorties : game/assets/vallee/relief.png et game/data/vallee_des_rois.json.
Usage   : pip install numpy scipy numba pillow ; python tools/vallee/generer_relief.py

Le relief mesuré a un pas de 30 m. En dessous, strates, ravines et éboulis sont inventés (bruit à graine fixe).
La vue est prise du nord-est : la Cime thébaine (el-Qurn) ferme le fond, comme pour un visiteur.
"""
import csv, json, re
from pathlib import Path
import numpy as np
from numba import njit
from PIL import Image
from scipy import ndimage as nd

ICI = Path(__file__).parent
JEU = ICI.parent.parent / "game"
SUD, NORD, OUEST, EST = 25.7350, 25.7454, 32.5895, 32.6072
M_LAT, M_LON = 110_775.0, 100_340.0       # mètres par degré à 25,74° N
PAS = 1.0                                 # mètres par case du relief affiné
KX = 0.69                                 # pixels par mètre
KY, KZ = KX / 2, KX * 1.2247              # projection 2:1, hauteurs à la même échelle (sans exagération)

entete = (ICI / "relief_copernicus.csv").read_text().splitlines()[0]
lat0, lon0, pas_deg = (float(re.search(k + r"=([\d.]+)", entete)[1]) for k in ("lat_nord", "lon_ouest", "pas_deg"))
brut = np.loadtxt(ICI / "relief_copernicus.csv", delimiter=",")

# Axe a = vers le nord (droite-bas à l'écran), axe b = vers l'est (gauche-bas).
na, nb = int((NORD - SUD) * M_LAT / PAS), int((EST - OUEST) * M_LON / PAS)
a, b = np.meshgrid(np.arange(na) * PAS, np.arange(nb) * PAS, indexing="ij")
lignes, colonnes = (lat0 - (SUD + a / M_LAT)) / pas_deg, ((OUEST + b / M_LON) - lon0) / pas_deg
z = nd.map_coordinates(brut, [lignes, colonnes], order=3, mode="nearest")
z = nd.gaussian_filter(z, 5)
z_mesure = z.copy()

rng = np.random.default_rng(62)
def bruit(echelle, etire=(1, 1)):
    n = rng.standard_normal((int(na / echelle / etire[0]) + 4, int(nb / echelle / etire[1]) + 4))
    g = nd.map_coordinates(n, [a / PAS / echelle / etire[0] + 1, b / PAS / echelle / etire[1] + 1], order=3, mode="nearest")
    return g / g.std()

ga, gb = np.gradient(z, PAS)
pente = np.hypot(ga, gb)
raide = np.clip((pente - 0.28) / 0.45, 0, 1)
# Ravines : un bruit étiré le long de la ligne de plus grande pente, comme l'eau et les éboulis la suivent.
def coulees(echelle, longueur):
    src = nd.gaussian_filter(rng.standard_normal((na, nb)), echelle)
    src /= src.std()
    da, db = nd.gaussian_filter(ga, 10), nd.gaussian_filter(gb, 10)
    norme = np.hypot(da, db) + 1e-6
    da, db = da / norme, db / norme
    somme = src.copy()
    for sens in (1, -1):
        pa, pb = a / PAS, b / PAS
        for _ in range(longueur):
            va = nd.map_coordinates(da, [pa, pb], order=1, mode="nearest"); vb = nd.map_coordinates(db, [pa, pb], order=1, mode="nearest")
            pa, pb = pa + sens * va * 3, pb + sens * vb * 3
            somme += nd.map_coordinates(src, [pa, pb], order=1, mode="nearest")
    return somme / somme.std()
g1, g2 = coulees(8, 16), coulees(3, 9)
z += raide * (-10 * np.exp(-np.abs(g1) * 2.4) - 3.5 * np.exp(-np.abs(g2) * 2.2) + 2.5 * g1)
z += (1 - raide) * (0.5 * g1 + 0.2 * bruit(5))
# Strates : bancs de calcaire durs et tendres en gradins.
banc = 17.0
q = (z + 2.5 * bruit(90)) / banc
f = q - np.floor(q)
z += raide * 0.75 * banc * (np.where(f < .62, f * .35, .217 + (f - .62) * 2.06) - f)

def pos(dms):
    d, m, s = map(float, dms.split())
    return d + m / 60 + s / 3600
tombes = list(csv.DictReader(open(ICI / "tombes.csv", encoding="utf-8"), delimiter=";"))
for t in tombes:
    t["a"], t["b"] = (pos(t["lat"]) - SUD) * M_LAT, (pos(t["lon"]) - OUEST) * M_LON
par_id = {t["id"]: t for t in tombes}

# Sentiers (tracés simplifiés, d'une tombe à l'autre) : le fond du ouadi est battu par les pas.
SENTIERS = [["*nord", "kv1", "kv2", "kv65", "kv5", "kv55", "kv62", "kv56", "kv58", "kv57", "kv49", "kv35"],
            ["kv55", "kv16", "kv18", "kv54", "kv21", "kv60", "kv43"], ["kv21", "kv27", "kv45"], ["kv2", "kv3", "kv46"],
            ["kv49", "kv61", "kv29", "kv40", "kv26", "kv37", "kv34"], ["kv29", "kv47", "kv13"], ["kv47", "kv14", "kv15", "kv38"],
            ["*nord", "*ouest", "wva", "*coude", "wv25", "wv23"]]
REPERES = {"*nord": (1090, 1090), "*ouest": (1105, 860), "*coude": (930, 520)}
trace = np.zeros((na, nb), np.float32)
for s in SENTIERS:
    p = np.array([REPERES[n] if n in REPERES else (par_id[n]["a"], par_id[n]["b"]) for n in s], float)
    d = np.r_[0, np.cumsum(np.hypot(*np.diff(p, axis=0).T))]
    from scipy.interpolate import PchipInterpolator
    u = np.linspace(0, d[-1], int(d[-1] * 2))
    ia, ib = (np.clip(PchipInterpolator(d, p[:, k])(u) / PAS, 0, (na, nb)[k] - 1).astype(int) for k in (0, 1))
    trace[ia, ib] = 1
sentier = np.clip(nd.gaussian_filter(trace, 3.2) * 9, 0, 1)

# Lumière du nord-ouest de l'écran (fiche de calibration), ombres portées comprises.
ga, gb = np.gradient(z, PAS)
n = np.stack([-ga, -gb, np.ones_like(z)]); n /= np.linalg.norm(n, axis=0)
L = np.array([-0.72, 0.18, 0.62]); L /= np.linalg.norm(L)
lumiere = np.clip((n * L[:, None, None]).sum(0), 0, 1)
@njit
def ombres(z, da, db, dz):
    na, nb = z.shape
    o = np.zeros((na, nb), np.float32)
    for i in range(na):
        for j in range(nb):
            x, y, h = float(i), float(j), z[i, j] + 1.5
            for _ in range(130):
                x += da * 2; y += db * 2; h += dz * 2
                p, r = int(x), int(y)
                if p < 0 or r < 0 or p >= na or r >= nb: break
                if z[p, r] > h: o[i, j] = 1; break
    return o
hz = np.hypot(L[0], L[1])
ombre = nd.gaussian_filter(ombres(z, L[0] / hz, L[1] / hz, L[2] / hz * PAS), 1.2)
creux = np.clip((nd.gaussian_filter(z, 9) - z) / 7, -1, 1)

def teinte(h): return np.array([int(h[i:i + 2], 16) for i in (0, 2, 4)], float)
rampe = np.array([teinte(h) for h in ("3a2a2c", "5d4038", "86604a", "ad8259", "cda470", "e3c28c", "f1dcae", "fbf0d2")])
v = 0.10 + 0.95 * lumiere * (1 - 0.62 * ombre) - 0.13 * creux + 0.028 * bruit(3)
v += raide * 0.055 * np.sin(z / banc * 2 * np.pi * 3)         # fins lits de calcaire
plat = np.clip(1 - pente / 0.30, 0, 1)
v = v + 0.07 * plat * (1 - ombre)
i = np.clip(v, 0, 1) * (len(rampe) - 1); k = np.minimum(i.astype(int), len(rampe) - 2)
c = rampe[k] + (rampe[k + 1] - rampe[k]) * (i - k)[..., None]
c = c * (1 - .16 * plat[..., None]) + teinte("e9cd98") * (.16 * plat[..., None])
c = c * (1 - .55 * sentier[..., None]) + (teinte("fff3d8") * (.55 + .45 * (1 - ombre[..., None]))) * (.55 * sentier[..., None])

# Projection : d'arrière en avant, chaque case couvre sa hauteur à l'écran.
MARGE = 6
larg = int((na + nb) * PAS * KX) + 2 * MARGE
haut_max = z.max() * KZ
bas = z.min() - 24
ox, oy = nb * PAS * KX + MARGE, haut_max - 0 * KY + MARGE
hauteur = int(oy + (na + nb) * PAS * KY - bas * KZ) + MARGE
@njit
def projeter(z, c, ox, oy, KX, KY, KZ, PAS, larg, hauteur, bas):
    na, nb = z.shape
    img = np.zeros((hauteur, larg, 4), np.uint8)
    for d in range(na + nb - 1):
        for i in range(max(0, d - nb + 1), min(na, d + 1)):
            j = d - i
            x = ox + (i - j) * PAS * KX
            y = oy + (i + j) * PAS * KY - z[i, j] * KZ
            bord = i == na - 1 or j == nb - 1
            y1 = oy + (i + j + 2) * PAS * KY - (bas if bord else min(z[i + 1, j], z[i, j + 1])) * KZ
            for py in range(int(y), max(int(y) + 2, int(y1) + 1)):
                if py < 0 or py >= hauteur: continue
                for px in range(int(x), int(x) + 2):
                    if 0 <= px < larg:
                        if bord and py > y + 2:          # tranche du socle : couches de roche
                            couche = 1 + .10 * np.sign(np.sin((py - (y + z[i, j] * KZ) + 900) * .33 + np.sin(px * .012) * 2))
                            f = (.80 if j == nb - 1 else .55) * couche
                            img[py, px, 0] = 128 * f; img[py, px, 1] = 92 * f; img[py, px, 2] = 66 * f
                        else:
                            for q in range(3): img[py, px, q] = min(255, max(0, c[i, j, q]))
                        img[py, px, 3] = 255
    return img
img = projeter(z, c, ox, oy, KX, KY, KZ, PAS, larg, hauteur, bas)

# Pixel art : palette réduite et tramage ordonné.
bayer = np.array([[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]]) / 16 - .47
rgb = img[..., :3].astype(float) + np.tile(bayer, (hauteur // 4 + 1, larg // 4 + 1))[:hauteur, :larg, None] * 9
pal = Image.fromarray(np.clip(rgb[img[..., 3] > 0], 0, 255).astype(np.uint8)[None]).quantize(56, dither=0)
rvb = np.array(Image.fromarray(np.clip(rgb, 0, 255).astype(np.uint8)).quantize(palette=pal, dither=0).convert("RGB"))
haut = np.argmax(img[..., 3].any(1))
sortie = np.dstack([rvb, img[..., 3]])[haut:]
assert sortie.shape[0] <= 2048 and sortie.shape[1] <= 2048, sortie.shape
(JEU / "assets/vallee").mkdir(parents=True, exist_ok=True)
Image.fromarray(sortie).save(JEU / "assets/vallee/relief.png", optimize=True)
print("image", sortie.shape)

# Une entrée est-elle cachée par une crête placée devant elle ?
def ecran(pa, pb, alt): return ox + (pa - pb) * KX, oy + (pa + pb) * KY - alt * KZ - haut
def cachee(pa, pb, alt):
    y0 = ecran(pa, pb, alt)[1]
    for t in range(3, 700, 2):
        i, j = int((pa + t) / PAS), int((pb + t) / PAS)
        if i >= na or j >= nb: return False
        if ecran(pa + t, pb + t, z[i, j])[1] < y0 - 2: return True
    return False
liste = []
for t in tombes:
    alt = float(z[int(t["a"] / PAS), int(t["b"] / PAS)])
    x, y = ecran(t["a"], t["b"], alt)
    r = {"id": t["id"], "numero": t["numero"], "occupant": t["occupant"], "dynastie": t["dynastie"], "note": t["note"],
         "lat": round(pos(t["lat"]), 6), "lon": round(pos(t["lon"]), 6), "altitude_m": round(float(z_mesure[int(t["a"]), int(t["b"])])),
         "position": t["position"], "ecran": [round(x, 1), round(y, 1)], "cachee": cachee(t["a"], t["b"], alt)}
    if t["azimut"]: r["azimut"] = float(t["azimut"]); r["constructible"] = True
    liste.append(r)
print("cachées :", [r["id"] for r in liste if r["cachee"]])
doc = {"format": 1, "id": "vallee_des_rois", "nom": "Vallée des Rois", "image": "res://assets/vallee/relief.png",
       "echelle": {"px_par_m_x": KX, "px_par_m_y": KY, "px_par_m_z": round(KZ, 4)},
       "sources": ["Relief : Copernicus DEM GLO-30, © DLR e.V. 2010-2014 et © Airbus Defence and Space GmbH 2014-2018, fourni par l'Union européenne et l'ESA dans le cadre de Copernicus ; tous droits réservés.",
                   "Positions des tombes : Wikipédia (en), page de chaque tombe. Orientations : Theban Mapping Project."],
       "precision": "Relief mesuré au pas de 30 m ; strates, ravines et sentiers sont dessinés. « position » : releve, corrige (faute de frappe évidente dans la source), approchee (située d'après ses voisines) ou douteuse.",
       "tombes": liste}
txt = json.dumps({k: v for k, v in doc.items() if k != "tombes"}, ensure_ascii=False, indent=2)[:-2]
txt += ',\n  "tombes": [\n    ' + ",\n    ".join(json.dumps(r, ensure_ascii=False) for r in liste) + "\n  ]\n}\n"
(JEU / "data/vallee_des_rois.json").write_text(txt, encoding="utf-8")
