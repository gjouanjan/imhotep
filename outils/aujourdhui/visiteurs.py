#!/usr/bin/env python3
"""Les visiteurs de la vue « aujourd'hui » : la marche et la pose des ouvriers du jeu, rhabillées avec des vêtements d'aujourd'hui.

    python3 outils/aujourdhui/visiteurs.py

Écrit game/assets/aujourdhui/visiteurs.png : une ligne par direction et par tenue (s, se, e, ne, n), six images de marche puis six de pose.
Case de 48 × 88 px, point d'appui en (24, 80) : voir Visitors.cs.
"""
import colorsys
import json
from pathlib import Path

from PIL import Image

ICI = Path(__file__).resolve().parents[2] / "game/assets"
LARGE, HAUT, AX, AY = 48, 88, 24, 80
DIRECTIONS = "s se e ne n".split()
# haut, bas, chapeau (None : tête nue), jambes couvertes, chaussures, cheveux, manches longues
TENUES = [
    ("#e9e6dc", "#4d6076", "#d9c08c", True, "#e8e4da", "#4a3022", False),
    ("#c2483c", "#3d4654", None, True, "#3a3532", "#7b5230", False),
    ("#4f8fb0", "#b3a07a", "#f1ece0", False, "#efe9dc", "#3a2820", False),
    ("#e8b648", "#5b7f86", "#f4ead2", False, "#8a5a3c", "#a8743c", False),
    ("#6f8f5a", "#8a7a5c", "#5e6e48", True, "#5a4634", "#4a3022", True),
    ("#f2f2ee", "#f2f2ee", None, False, "#a8683c", "#2c201c", False),
    ("#a9c4d6", "#a9c4d6", "#f6f3ea", True, "#6d5138", "#2a1e18", True),   # galabeya et turban : un gardien du site
    ("#8c5a86", "#2f3b52", None, True, "#ddd6ca", "#c79a55", True),
]


def rgb(h):
    return tuple(int(h[k:k + 2], 16) for k in (1, 3, 5))


def teinte(couleur, clair):
    """La couleur du tissu, avec les ombres du dessin d'origine."""
    k = min(1.12, max(0.38, clair))
    return tuple(min(255, int(c * k)) for c in couleur)


def rhabiller(im, ax, ay, tenue):
    haut, bas, chapeau, couvert, souliers, cheveux, longues = tenue
    haut, bas, souliers, cheveux = map(rgb, (haut, bas, souliers, cheveux))
    robe = tenue[0] == tenue[1] and couvert
    out = im.copy()
    px, w, h = out.load(), im.width, im.height
    sommet = min(y for y in range(h) for x in range(w) if px[x, y][3] > 230)
    taille = ay - sommet
    for y in range(h):
        v = (y - sommet) / taille
        for x in range(w):
            r, g, b, a = px[x, y]
            if a < 200:
                continue
            _, s, l = colorsys.rgb_to_hsv(r / 255, g / 255, b / 255)
            contour = l < 0.30
            peau = r > g * 1.18 and s > 0.42 and not contour
            clair = not peau and l > 0.55 and s < 0.42
            if v < 0.235:                                    # la tête
                if chapeau and v < 0.105 or clair and chapeau:
                    k = 0.72 + 0.5 * l if not clair else 1.0
                    px[x, y] = teinte(rgb(chapeau), k * (1.05 if v < 0.06 else 0.95)) + (a,)
                elif clair or not peau and l < 0.5:
                    px[x, y] = teinte(cheveux, 0.55 + l) + (a,)
                continue
            if contour:
                continue
            bras = abs(x - ax) > 8 and v > (0.52 if longues else 0.40)
            if peau and v < 0.60:
                if not bras:
                    px[x, y] = teinte(haut, 0.34 + 0.78 * l) + (a,)
            elif v >= 0.95:
                px[x, y] = teinte(souliers, 0.5 + 0.5 * l) + (a,)
            elif peau and couvert and not (bras and v < 0.72):
                px[x, y] = teinte(bas, 0.34 + 0.72 * l) + (a,)
            elif not peau and v > 0.45:
                px[x, y] = teinte(haut if robe else bas, 0.30 + 0.75 * l if clair else 0.75) + (a,)
    if chapeau and tenue[0] != "#a9c4d6":                    # le bord du chapeau, posé sur le front
        y = sommet + int(taille * 0.105)
        xs = [x for x in range(w) if px[x, y][3] > 230 and abs(x - ax) < 13]
        for x in range(max(0, min(xs) - 2), min(w, max(xs) + 3)):
            px[x, y] = teinte(rgb(chapeau), 0.86) + (255,)
            px[x, y + 1] = teinte(rgb(chapeau), 0.62) + (255,)
    return out


def main():
    cases = json.loads((ICI / "sprites/entites.json").read_text())
    atlas = Image.open(ICI / "sprites/entites.png").convert("RGBA")
    planche = Image.new("RGBA", (LARGE * 12 * 4, HAUT * 5 * 2))
    for t, tenue in enumerate(TENUES):
        for d, nom in enumerate(DIRECTIONS):
            for geste, action in enumerate(("walk", "idle")):
                for f in range(6):
                    x, y, w, h, ax, ay = cases.get(f"ouvrier_{action}_{nom}_{f}") or cases[f"ouvrier_{action}_{nom}_0"]
                    im = rhabiller(atlas.crop((x, y, x + w, y + h)), ax, ay, tenue)
                    planche.alpha_composite(im, (LARGE * (t % 4 * 12 + geste * 6 + f) + AX - ax, HAUT * (t // 4 * 5 + d) + AY - ay))
    (ICI / "aujourdhui").mkdir(exist_ok=True)
    planche.save(ICI / "aujourdhui/visiteurs.png", optimize=True)


if __name__ == "__main__":
    main()
