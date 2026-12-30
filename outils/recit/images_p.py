"""Planches P219 à P221 de Guillaume (récit de Djéser) : colonnade, serdab ouvert, visages d'Imhotep.
Usage : python3 images_p.py CHEMIN/imhotep-images  (lit inspiration/generations/P, écrit la bible et le jeu)"""
import json, os, sys
import numpy as np
from PIL import Image, ImageFilter

R = sys.argv[1]; P = os.path.join(R, "inspiration/generations/P"); B = os.path.join(R, "inspiration/decoupes/bible")
JEU = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "game/assets/recit/djeser")
NOMS = ["repos", "entrouvert", "ouvert", "rond", "yeux_clos", "sourire"]


def magenta(im):
    """Retire le fond magenta et sa frange, sans toucher aux ors ni aux rouges."""
    a = np.asarray(im.convert("RGB")).astype(float); r, g, b = a[..., 0], a[..., 1], a[..., 2]
    vif = np.clip((np.minimum(r, b) - g) / 255, 0, 1); alpha = 1 - np.clip((vif - 0.12) / 0.6, 0, 1)
    out = a.copy(); k = np.clip(alpha, 0.05, 1)[..., None]; out = np.clip((a - np.array([255, 0, 255]) * (1 - k)) / k, 0, 255)
    # Un reste de violet au bord : ramener rouge et bleu vers le vert.
    trop = np.maximum(0, np.minimum(out[..., 0], out[..., 2]) - out[..., 1]) * (alpha < 0.98); out[..., 0] -= trop; out[..., 2] -= trop
    return Image.fromarray(np.dstack([out, alpha * 255]).round().clip(0, 255).astype("uint8"), "RGBA")


faces = Image.open(os.path.join(P, "gen_P221_visages_imhotep_v01.png")); w, h = faces.width // 3, faces.height // 2
planche = Image.new("RGBA", (w * 3, h * 2)); idx = json.load(open(os.path.join(B, "index.json"))); ref = None
os.makedirs(os.path.join(B, "personnages"), exist_ok=True)
for k, nom in enumerate(NOMS):
    x, y = k % 3 * w, k // 3 * h; t = magenta(faces.crop((x, y, x + w, y + h)))
    # Caler chaque visage sur le premier : le corps ne doit pas trembler quand la bouche bouge.
    c = np.asarray(t.convert("L")).astype(float) * (np.asarray(t)[..., 3] > 128); zone = c[200:400, 60:360]
    if ref is None: ref = zone; dx = dy = 0
    else:
        dx, dy = min(((i, j) for i in range(-8, 9) for j in range(-8, 9)), key=lambda d: np.abs(np.roll(c, (d[1], d[0]), (0, 1))[200:400, 60:360] - ref).mean())
        print(nom, "décalé de", dx, dy, "écart", round(np.abs(np.roll(c, (dy, dx), (0, 1))[200:400, 60:360] - ref).mean(), 1))
    cale = Image.new("RGBA", (w, h)); cale.paste(t, (dx, dy)); planche.paste(cale, (x, y))
    cale.save(os.path.join(B, "personnages", f"imhotep_{nom}.png"))
    idx[f"imhotep_{nom}"] = {"famille": "personnages", "planche": "P221_visages_imhotep", "x": x, "y": y, "l": w, "h": h, "largeur_m": 0.75, "px_par_m": round(w / 0.75, 1)}
planche.save(os.path.join(JEU, "visages.webp"), quality=94, method=6)
for n, f, nom in ((219, "colonnade_djeser", "tableau_colonnade_djeser"), (220, "serdab_djeser", "tableau_serdab_djeser")):
    im = Image.open(os.path.join(P, f"gen_P{n}_{f}_v01.png")).convert("RGB")
    im.crop((14, 10, im.width - 14, im.height - 10)).save(os.path.join(JEU, "tableaux", f"p{n}.webp"), quality=93, method=6)
    idx[nom] = {"famille": "tableaux", "planche": f"P{n}_{f}", "x": 0, "y": 0, "l": im.width, "h": im.height, "largeur_m": 10.0 if n == 219 else 9.0, "px_par_m": round(im.width / (10 if n == 219 else 9), 1)}
json.dump(idx, open(os.path.join(B, "index.json"), "w"), ensure_ascii=False, indent=1)
