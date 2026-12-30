#!/usr/bin/env python3
"""Images du carnet de découvreur, tirées des dessins de la bible (dépôt privé) et du jeu.

Usage : python3 outils/recit/images.py CHEMIN/imhotep-images/inspiration/decoupes
"""
import glob, math, os, sys
from PIL import Image, ImageDraw, ImageFilter, ImageEnhance, ImageOps

D = sys.argv[1]
JEU = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "game", "assets")
OUT = os.path.join(JEU, "recit", "djeser", "carnet")
os.makedirs(OUT, exist_ok=True)

def bible(n): return Image.open(glob.glob(f"{D}/bible/*/{n}.png")[0]).convert("RGBA")
def planche(p, n): return Image.open(f"{D}/obj/{p}/{n}").convert("RGBA")
def jeu(n): return Image.open(os.path.join(JEU, n)).convert("RGBA")
def garder(nom, im, cote=420):
    b = im.getbbox()
    if b: im = im.crop(b)
    im.thumbnail((cote, cote), Image.LANCZOS)
    im.save(os.path.join(OUT, nom + ".webp"), quality=90)

def pierre_blanche(im):
    """Une statue de granit rendue en calcaire : on ne garde que son relief."""
    g = ImageOps.autocontrast(im.convert("L"), cutoff=2)
    r = ImageOps.colorize(g, "#4b3a26", "#fff3d6", "#cdb48a").convert("RGBA")
    r.putalpha(im.getchannel("A"))
    return r

def bouchon():
    """Le bouchon de granit : un cylindre un peu plus large en haut, avec ses rainures de cordes."""
    g = jeu("interieur/granit.png").convert("RGB"); W, H, k = 380, 460, 3
    im = Image.new("RGBA", (W, H)); px = im.load(); t = g.load(); tw, th = g.size
    cx, r0, r1, e = W / 2, 170, 150, 0.36
    for y in range(H):
        for x in range(W):
            dx = x - cx
            f = (y - 80) / 300
            r = r0 + (r1 - r0) * max(0, min(1, f))
            if (dx / r0) ** 2 + ((y - 80) / (r0 * e)) ** 2 <= 1:
                c = t[int(abs(x * .9)) % tw, int(y * 2.1) % (th // 3)]; l = 1.22 - 0.1 * dx / r0
            elif abs(dx) < r and y > 80 and y < 380 + math.sqrt(1 - (dx / r) ** 2) * r1 * e:
                a = math.asin(dx / r); c = t[int((a + 1.6) * 80) % tw, int(y) % (th // 3)]
                l = 0.45 + 0.65 * max(0, math.cos(a + 0.55))
                for q in (-0.55, 0.0, 0.55):
                    if abs(a - q) < 0.045: l *= 0.55
            else: continue
            px[x, y] = tuple(min(255, int(v * l)) for v in c) + (255,)
    return im.filter(ImageFilter.SMOOTH)

def carreau():
    """Un carreau de faïence bombé, vu de trois quarts, sur un fond transparent."""
    W, H = 420, 300; im = Image.new("RGBA", (W, H)); d = ImageDraw.Draw(im)
    for i in range(26, 0, -1): d.rounded_rectangle([40 + i * .5, 50 + i, 380 + i * .5, 230 + i], 30, fill=(20 + i, 78, 82, 255))
    base = Image.new("RGBA", (W, H)); b = ImageDraw.Draw(base)
    for k in range(90):
        f = k / 90
        b.rounded_rectangle([40 + k * .9, 50 + k * .75, 380 - k * .9, 230 - k * .75], max(4, 30 - k * .2), fill=(int(22 + 62 * f), int(120 + 78 * f), int(128 + 66 * f), 255))
    im.alpha_composite(base)
    s = Image.new("RGBA", (W, H)); ImageDraw.Draw(s).ellipse([90, 74, 240, 110], fill=(235, 255, 250, 150)); im.alpha_composite(s.filter(ImageFilter.GaussianBlur(9)))
    d = ImageDraw.Draw(im)
    for pts in ([(300, 60), (312, 96), (304, 128), (320, 160)], [(120, 226), (134, 190), (128, 170)]): d.line(pts, fill=(18, 92, 100, 150), width=2)
    return im

garder("cordeau", bible("cordeau")); garder("vase", bible("vases_albatre"))
B, P = "planche_materiaux_bois_cordes_outils", "planche_pierres_blocs_outils_chantier"
garder("ciseau", planche(B, "r05c02.png") if os.path.exists(f"{D}/obj/{B}/r05c02.png") else Image.open(glob.glob(f"{D}/obj/{B}/*r05c02.png")[0]).convert("RGBA"))
garder("regle", Image.open(glob.glob(f"{D}/obj/{B}/*r01c08.png")[0]).convert("RGBA"))
garder("bouchon", bouchon()); garder("faience", carreau())
for n, m in dict(carrier="carrier", haleur="haleur", macon="macon", batelier="batelier").items():
    garder(n, jeu(f"tutoriel/metier_{m}.png"))
garder("djeser", pierre_blanche(bible("roi_assis_granit"))); garder("imhotep", jeu("tutoriel/imhotep.png"))
garder("firth", bible("statue_niche")); garder("lauer", bible("colonne_chantier"))
garder("trous", jeu("tutoriel/porte.jpg")); garder("porte", bible("fausse_porte")); garder("traineau", planche("planche_blocs_formes_traineaux", "planche_blocs_formes_traineaux_r08c05.png"))
atlas, cases = None, __import__("json").load(open(os.path.join(JEU, "sprites", "entites.json")))
x, y, w, h = cases["porteur_eau_pour_se_2"][:4]
garder("verseur", jeu("sprites/entites.png").crop((x, y, x + w, y + h)).resize((w * 5, h * 5), Image.LANCZOS))
# Petites images des croquis d'Imhotep.
CARNET, OUT = OUT, os.path.join(os.path.dirname(OUT), "croquis")
os.makedirs(OUT, exist_ok=True)
for nom, (p, f) in dict(briques=(B, "r02c03"), bloc=(B, "r01c02"), maillet=(B, "r05c01"), dolerite=(P, "r02c04"), chantier=(P, "r06c02")).items():
    l = glob.glob(f"{D}/obj/{p}/*{f}.png")
    if l: garder(nom, Image.open(l[0]).convert("RGBA"), 300)
    else: print("absent", nom)

