"""Génère les images de la carte de campagne à partir de données géographiques réelles.

Usage (depuis n'importe où) : python3 outils/carte/generer_carte.py
Dépendances gratuites : numpy, scipy, pillow (et curl pour le premier téléchargement).

Écrit dans game/assets/carte/ :
  carte_couleur.png   Égypte peinte (régions « éveillées » par la campagne)
  carte_papyrus.png   la même, esquissée à l'encre sur papyrus (régions pas encore atteintes)
  carte_eau.png       masque : rouge = mer et lac, vert = Nil (reflets animés)
  vignettes.png       atlas découpé dans les planches Gemini (voir vignettes.py)
et game/data/campagne/carte.json : positions en pixels des sites, repères, tracé du Nil, index de l'atlas.
"""
import json
import re
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage

import geographie as geo
import terrain as ter
import vignettes as vig

RACINE = Path(__file__).resolve().parents[2]
ASSETS = RACINE / "game/assets/carte"
DONNEES = RACINE / "game/data/campagne"
MARGE = 60                       # cadre décoré autour de la zone géographique
ZH = geo.HAUT - 60               # hauteur utile
PAPYRUS = ter.rampe("B99A66", "CBAE79", "D9C08D", "E6D5B8", "EFE2C6")
SEPIA = ter.rampe("4A3728", "7A5C40", "A98A60", "CBAE79", "E6D5B8")


def fond_papyrus(h, w):
    """Fibres croisées du papyrus."""
    rng = np.random.default_rng(4)
    fh = ndimage.gaussian_filter(rng.random((h, w)), (0.6, 26)); fv = ndimage.gaussian_filter(rng.random((h, w)), (26, 0.6))
    n = lambda a: (a - a.mean()) / a.std()
    v = .66 + .055 * n(fh) + .045 * n(fv) + .30 * (ter.bruit((h, w), 220, 31) - .5)
    return ter.tramer(np.clip(v, 0, 1), PAPYRUS, .7)


def esquisse(t):
    """Version à l'encre : côtes, Nil, hachures de relief, dunes en pointillé."""
    H, W = t["dy"].shape
    im = fond_papyrus(H, W); encre, lavis = np.array([0x4A, 0x37, 0x28]), np.array([0xA9, 0x8A, 0x60])
    yy, xx = np.mgrid[0:H, 0:W]
    b = np.tile(ter.BAYER, (H // 4 + 1, W // 4 + 1))[:H, :W]
    mer, eau, vert, o = t["mer"], t["eau"], t["vert"], t["ombre"]
    d = ndimage.distance_transform_edt(mer)
    for k in (5, 10, 16):                                                  # lignes de rivage, comme sur les cartes gravées
        im[mer & (np.abs(d - k) < .6) & ((xx + yy) % (k // 2 + 3) > 0)] = lavis
    im[(o < -.30) & ~eau & ((xx - yy) % 4 == 0)] = lavis
    im[(o < -.55) & ~eau & ((xx - yy) % 4 < 2)] = encre
    im[vert & (b < .22)] = lavis
    for m in (mer, t["nil"], vert):
        bord = m & ~ndimage.binary_erosion(m); im[bord] = encre if m is not vert else lavis
    im[t["nil"] & ndimage.binary_erosion(t["nil"])] = ter.PAPYRUS_NIL
    return im


ter.PAPYRUS_NIL = np.array([0xB9, 0xB0, 0x90], np.uint8)


def cadre(zone):
    """Entoure la zone d'une bordure égyptienne : filets, damier de lotus stylisés, coins au disque solaire."""
    h, w = zone.shape[:2]; H, W = h + 2 * MARGE, w + 2 * MARGE
    im = Image.fromarray(fond_papyrus(H, W)); d = ImageDraw.Draw(im)
    encre, lapis, turq, ocre, or_, lin = "#4A3728", "#1F3F6D", "#2C9C98", "#A95B3D", "#D8982C", "#F2EAD8"
    d.rectangle([0, 0, W - 1, H - 1], outline=encre, width=3); d.rectangle([5, 5, W - 6, H - 6], outline=ocre, width=2)
    d.rectangle([MARGE - 5, MARGE - 5, W - MARGE + 4, H - MARGE + 4], fill=encre); d.rectangle([MARGE - 3, MARGE - 3, W - MARGE + 2, H - MARGE + 2], outline=or_, width=1)
    # Frise (motif de 24 px) dessinée une fois puis tournée sur les quatre côtés
    m = Image.new("RGB", (24, 34), lin); q = ImageDraw.Draw(m)
    q.rectangle([0, 0, 23, 4], fill=lapis); q.rectangle([0, 29, 23, 33], fill=lapis)
    for i, c in enumerate((ocre, lin, turq, lin)): q.rectangle([i * 6, 1, i * 6 + 4, 3], fill=c); q.rectangle([i * 6, 30, i * 6 + 4, 32], fill=c)
    q.polygon([(12, 25), (4, 10), (8, 13), (12, 7), (16, 13), (20, 10)], fill=turq, outline=encre); q.polygon([(12, 24), (9, 13), (12, 8), (15, 13)], fill=lapis)
    q.line([(12, 25), (12, 28)], fill=encre); q.arc([-8, 14, 8, 28], 0, 90, fill=ocre); q.arc([16, 14, 32, 28], 90, 180, fill=ocre); q.ellipse([-3, 9, 2, 14], fill=or_, outline=encre); q.ellipse([21, 9, 26, 14], fill=or_, outline=encre)
    def bande(long):
        n = max(1, round(long / 24)); b = Image.new("RGB", (n * 24, 34))
        for i in range(n): b.paste(m, (i * 24, 0))
        return b.crop(((n * 24 - long) // 2, 0, (n * 24 - long) // 2 + long, 34)) if n * 24 >= long else b.resize((long, 34), 0)
    bh, bv = bande(W - 2 * MARGE), bande(H - 2 * MARGE)
    im.paste(bh, (MARGE, 13)); im.paste(bh.transpose(Image.FLIP_TOP_BOTTOM), (MARGE, H - 47))
    im.paste(bv.transpose(Image.ROTATE_90), (13, MARGE)); im.paste(bv.transpose(Image.ROTATE_270), (W - 47, MARGE))
    for x in (30, W - 31):
        for y in (30, H - 31):
            d.rectangle([x - 20, y - 20, x + 20, y + 20], fill=lapis, outline=encre); d.ellipse([x - 13, y - 13, x + 13, y + 13], fill=or_, outline=encre); d.ellipse([x - 7, y - 7, x + 7, y + 7], fill=ocre)
    a = np.asarray(im).copy(); a[MARGE:MARGE + h, MARGE:MARGE + w] = zone
    return a


def a_l_encre(v):
    """Vignette -> esquisse sépia (site verrouillé)."""
    a = np.asarray(v).copy(); g = a[..., :3] @ np.array([.3, .59, .11]) / 255
    a[..., :3] = np.where(a[..., 3:] > 0, SEPIA[np.clip((g * 5.2).astype(int), 0, 4)], 0)
    return Image.fromarray(a)


def principal():
    ASSETS.mkdir(parents=True, exist_ok=True)
    campagne = json.loads(re.sub(r"^\s*//.*$", "", (DONNEES / "egypte.json").read_text("utf-8"), flags=re.M))
    t = ter.peindre()
    pap = esquisse(t)
    eau = np.zeros(t["couleur"].shape, np.uint8); eau[t["eau"] & ~t["nil"], 0] = 255; eau[t["nil"], 1] = 255
    couleur, pap, eau = (a[:ZH] for a in ter.projeter([t["couleur"], pap, eau], t["dy"], t["eau"]))
    Image.fromarray(cadre(couleur)).save(ASSETS / "carte_couleur.png")
    Image.fromarray(cadre(pap)).save(ASSETS / "carte_papyrus.png")
    masque = np.zeros((ZH + 2 * MARGE, geo.LARG + 2 * MARGE, 3), np.uint8); masque[MARGE:-MARGE, MARGE:-MARGE] = eau
    Image.fromarray(masque).save(ASSETS / "carte_eau.png")

    # Atlas : sites en couleur, les mêmes à l'encre, bateau et repères, puis décors (couleur et encre)
    vs = vig.sites(); y_bateau = 2 * vig.H; y_decors = y_bateau + max(vig.HB, vig.HR); x_reperes = 5 * vig.LB
    decors = vig.decors(); h_decors = max(d.height for d in decors.values())
    largeur = max(len(vs) * vig.L, sum(d.width for d in decors.values()))
    atlas = Image.new("RGBA", (largeur, y_decors + 2 * h_decors))
    for i, v in enumerate(vs.values()): atlas.paste(v, (i * vig.L, 0)); atlas.paste(a_l_encre(v), (i * vig.L, vig.H))
    for i, v in enumerate(vig.bateaux()): atlas.paste(v, (i * vig.LB, y_bateau))
    for i, v in enumerate(vig.reperes()): atlas.paste(v, (x_reperes + i * vig.LR, y_bateau))
    x, lignes_d = 0, []
    for nom, _, position, _ in vig.DECORS:
        d = decors[nom]; atlas.paste(d, (x, y_decors)); atlas.paste(a_l_encre(d), (x, y_decors + h_decors))
        lignes_d.append(json.dumps({"id": nom, "x": position[0], "y": position[1], "couleur": [x, y_decors, d.width, d.height], "encre": [x, y_decors + h_decors, d.width, d.height]}))
        x += d.width
    atlas.save(ASSETS / "vignettes.png")

    def place(s):
        x, y = geo.geo_vers_carte(s["lon"], s["lat"]); dx, dy = s.get("decalage", [0, 0]); H, W = t["dy"].shape
        z = lambda a, b: float(t["dy"][min(H - 1, max(0, round(b))), min(W - 1, max(0, round(a)))])
        vx, vy = float(x + dx), float(y + dy)
        return {"x": round(vx) + MARGE, "y": round(vy - z(vx, vy)) + MARGE, "sol": [round(float(x)) + MARGE, round(float(y) - z(x, y)) + MARGE]}

    nx, ny = t["ligne_nil"]; k = (ny < ZH) & (ny > 0)
    pts = [[round(float(a) + MARGE, 1), round(float(b) + MARGE, 1)] for a, b in zip(nx[k][::6], ny[k][::6])]
    lignes = ",\n".join(f'    "{s["id"]}": {json.dumps(place(s))}' for s in campagne["sites"])
    lignes_r = ",\n".join(f'    "{s["id"]}": {json.dumps(place(s))}' for s in campagne["reperes"])
    (DONNEES / "carte.json").write_text("{\n"
        '  "note": "Fichier généré par outils/carte/generer_carte.py : ne pas modifier à la main.",\n'
        f'  "largeur": {geo.LARG + 2 * MARGE}, "hauteur": {ZH + 2 * MARGE}, "marge": {MARGE},\n'
        f'  "densite": {vig.DENSITE}, "case": {vig.L}, "ancre": [{vig.CX}, {vig.BAS}],\n'
        f'  "bateau": [0, {y_bateau}, {vig.LB}, {vig.HB}], "repere": [{x_reperes}, {y_bateau}, {vig.LR}, {vig.HR}],\n'
        f'  "vignettes": {json.dumps(list(vs))},\n  "genres_reperes": {json.dumps(vig.REPERES)},\n'
        f'  "decors": [\n    {(","+chr(10)+"    ").join(lignes_d)}\n  ],\n'
        f'  "sites": {{\n{lignes}\n  }},\n  "reperes": {{\n{lignes_r}\n  }},\n'
        f'  "nil": {json.dumps(pts)}\n}}\n', "utf-8")
    print(f"Carte écrite dans {ASSETS} : {len(campagne['sites'])} sites, {len(pts)} points du Nil")


if __name__ == "__main__":
    principal()
