"""Données géographiques réelles : relief, côtes et cours du Nil, puis projection de la carte illustrée.

Sources gratuites, téléchargées une fois dans .cache/ :
- relief : Terrain Tiles (AWS Open Data, SRTM/GMTED/ETOPO1), format « terrarium » ;
- côtes et fleuves : Natural Earth 1:10m (domaine public).
"""
import json
import math
import subprocess
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage

CACHE = Path(__file__).parent / ".cache"
NE = "https://raw.githubusercontent.com/nvkelso/natural-earth-vector/master/geojson/"
DEM = "https://elevation-tiles-prod.s3.amazonaws.com/terrarium"
Z = 9

# --- Projection : pixels de carte (avant relief) <-> longitude/latitude -------------------------
LARG, HAUT = 1680, 1740          # zone géographique, en pixels (60 lignes de marge au sud, rognées après la mise en relief)
PX_DEG = 165.0                   # pixels par degré de latitude (environ 670 m par pixel)
LON0, LAT1 = 24.75, 31.95        # coin nord-ouest
KX = PX_DEG * math.cos(math.radians(27))

# « Loupes » : les régions riches en monuments sont agrandies en douceur, comme sur une carte illustrée.
LOUPES = [
    {"lat": 29.72, "lon": 31.17, "rayon": 198.0, "zoom": 3.6},   # Memphis et Fayoum
    {"lat": 25.722, "lon": 32.625, "rayon": 202.0, "zoom": 7.0},  # Thèbes
]
PUISSANCE = 1.5


def _plan(lon, lat):
    return (lon - LON0) * KX, (LAT1 - lat) * PX_DEG


def _profil(t, zoom):
    return t / zoom + (1 - 1 / zoom) * t ** (PUISSANCE + 1)


def carte_vers_geo(x, y):
    """Pixels de carte -> lon, lat (tableaux numpy)."""
    x, y = np.array(x, float), np.array(y, float)
    for l in LOUPES:
        cx, cy = _plan(l["lon"], l["lat"])
        dx, dy = x - cx, y - cy
        r = np.hypot(dx, dy)
        t = np.clip(r / l["rayon"], 1e-9, 1)
        k = np.where(r < l["rayon"], _profil(t, l["zoom"]) / t, 1.0)
        x, y = cx + dx * k, cy + dy * k
    return LON0 + x / KX, LAT1 - y / PX_DEG


def geo_vers_carte(lon, lat):
    """lon, lat -> pixels de carte (réciproque exacte, les loupes ne se touchent pas)."""
    x, y = _plan(np.array(lon, float), np.array(lat, float))
    ts = np.linspace(0, 1, 4001)
    for l in LOUPES:
        cx, cy = _plan(l["lon"], l["lat"])
        dx, dy = x - cx, y - cy
        r = np.hypot(dx, dy)
        t = np.interp(np.clip(r / l["rayon"], 0, 1), _profil(ts, l["zoom"]), ts)
        k = np.where((r < l["rayon"]) & (r > 1e-9), t * l["rayon"] / np.maximum(r, 1e-9), 1.0)
        x, y = cx + dx * k, cy + dy * k
    return x, y


# --- Téléchargements ----------------------------------------------------------------------------
def _telecharger(url, dest):
    if dest.exists() and dest.stat().st_size:
        return
    dest.parent.mkdir(parents=True, exist_ok=True)
    tmp = dest.with_suffix(".part")
    subprocess.run(["curl", "-sSfL", "--retry", "3", "-o", str(tmp), url], check=True)
    tmp.rename(dest)


def _tx(lon): return (lon + 180) / 360 * 2 ** Z
def _ty(lat): return (1 - np.arcsinh(np.tan(np.radians(lat))) / math.pi) / 2 * 2 ** Z


def altitude(lon, lat):
    """Altitude (m) échantillonnée aux points donnés, mer comprise (valeurs négatives)."""
    x0, x1 = int(_tx(24.4)), int(_tx(36.5))
    y0, y1 = int(_ty(32.2)), int(_ty(21.4))
    tuiles = [(i, j) for i in range(x0, x1 + 1) for j in range(y0, y1 + 1)]
    with ThreadPoolExecutor(16) as ex:
        list(ex.map(lambda t: _telecharger(f"{DEM}/{Z}/{t[0]}/{t[1]}.png", CACHE / "dem" / f"{t[0]}_{t[1]}.png"), tuiles))
    mos = np.zeros(((y1 - y0 + 1) * 256, (x1 - x0 + 1) * 256), np.float32)
    for i, j in tuiles:
        a = np.asarray(Image.open(CACHE / "dem" / f"{i}_{j}.png").convert("RGB")).astype(np.float32)
        mos[(j - y0) * 256:(j - y0 + 1) * 256, (i - x0) * 256:(i - x0 + 1) * 256] = a[..., 0] * 256 + a[..., 1] + a[..., 2] / 256 - 32768
    return ndimage.map_coordinates(mos, [(_ty(lat) - y0) * 256, (_tx(lon) - x0) * 256], order=1, mode="nearest")


def _couche(nom):
    p = CACHE / f"{nom}.geojson"
    _telecharger(NE + p.name, p)
    return json.loads(p.read_text())["features"]


def masque_terre(lon, lat):
    """1 = terre ferme, 0 = mer (rasterisé finement puis échantillonné)."""
    k, lo, la = 400, 24.0, 32.6
    im = Image.new("L", (int(13 * k), int(11.4 * k)), 0)
    d = ImageDraw.Draw(im)
    for f in _couche("ne_10m_land"):
        g = f["geometry"]
        for poly in (g["coordinates"] if g["type"] == "MultiPolygon" else [g["coordinates"]]):
            xs = [p[0] for p in poly[0]]; ys = [p[1] for p in poly[0]]
            if max(xs) < 24 or min(xs) > 37 or max(ys) < 21 or min(ys) > 33:
                continue
            for n, anneau in enumerate(poly):
                d.polygon([((p[0] - lo) * k, (la - p[1]) * k) for p in anneau], fill=0 if n else 255)
    a = np.asarray(im)
    return ndimage.map_coordinates(a, [(la - lat) * k, (lon - lo) * k], order=1, mode="nearest") > 127


def fleuves():
    """Tracés (lon, lat) : { nom: [polylignes] } pour le Nil et ses deux branches du Delta."""
    out = {}
    for f in _couche("ne_10m_rivers_lake_centerlines"):
        nom = f["properties"]["name"]
        if nom not in ("Nile", "Rosetta Branch", "Damietta Branch"):
            continue
        g = f["geometry"]
        for l in (g["coordinates"] if g["type"] == "MultiLineString" else [g["coordinates"]]):
            l = [p[:2] for p in l if 21.0 < p[1] < 32 and 29 < p[0] < 34]
            if len(l) > 1:
                out.setdefault(nom, []).append(l)
    return out


def nil_principal():
    """Le Nil en une seule ligne, du sud vers le nord (jusqu'à la pointe du Delta)."""
    segs = [np.array(s) for s in fleuves()["Nile"]]
    segs = [s for s in segs if s[:, 1].max() > 21.3]
    # Chaînage : on part du point le plus au sud et on enchaîne le segment dont une extrémité est la plus proche.
    i = min(range(len(segs)), key=lambda n: segs[n][:, 1].min())
    ligne = segs.pop(i)
    if ligne[0, 1] > ligne[-1, 1]:
        ligne = ligne[::-1]
    while segs:
        fin = ligne[-1]
        c = [(min(np.hypot(*(s[0] - fin)), np.hypot(*(s[-1] - fin))), n) for n, s in enumerate(segs)]
        dist, n = min(c)
        if dist > 0.15:
            break
        s = segs.pop(n)
        ligne = np.vstack([ligne, s if np.hypot(*(s[0] - fin)) <= np.hypot(*(s[-1] - fin)) else s[::-1]])
    return ligne


def adoucir(xs, ys, pas=1.0, sigma=4.0):
    """Rééchantillonne une ligne à pas constant puis arrondit ses angles (extrémités fixes)."""
    xs, ys = np.asarray(xs, float), np.asarray(ys, float)
    d = np.concatenate([[0], np.cumsum(np.hypot(np.diff(xs), np.diff(ys)))])
    t = np.arange(0, d[-1], pas)
    a, b = np.interp(t, d, xs), np.interp(t, d, ys)
    a2, b2 = ndimage.gaussian_filter1d(a, sigma, mode="nearest"), ndimage.gaussian_filter1d(b, sigma, mode="nearest")
    a2[0], b2[0], a2[-1], b2[-1] = a[0], b[0], a[-1], b[-1]
    return a2, b2
