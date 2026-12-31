#!/usr/bin/env python3
"""Images de Khéops : carnet, feuille de papyrus et table des fragments.
Usage : python3 images_kheops.py CHEMIN/imhotep-images/inspiration/decoupes DOSSIER_DES_RENDUS   (rendus de tableaux_kheops.py)
"""
import glob, os, random, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont, ImageOps
D, R = sys.argv[1:3]
JEU = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "game", "assets"); K = os.path.join(JEU, "recit", "kheops"); random.seed(4); hasard = np.random.default_rng(4)
for d in ("carnet", "tableaux"): os.makedirs(os.path.join(K, d), exist_ok=True)
def bible(n): return Image.open(glob.glob(f"{D}/bible/*/{n}.png")[0]).convert("RGBA")
def garder(nom, im, cote=420):
    im = im.crop(im.getbbox()); im.thumbnail((cote, cote), Image.LANCZOS); im.save(os.path.join(K, "carnet", nom + ".webp"), quality=90)
def teinter(im, sombre, clair, milieu):
    r = ImageOps.colorize(ImageOps.autocontrast(im.convert("L"), cutoff=2), sombre, clair, milieu).convert("RGBA"); r.putalpha(im.getchannel("A")); return r
def tirage(im): t = Image.new("RGB", (im.width + 24, im.height + 24), (241, 234, 217)); t.paste(im.convert("RGB"), (12, 12)); return t.convert("RGBA")

for nom, b in dict(fil="equerre_plomb", levier="cales_leviers", herse="herses_levees", equipe="rampe_halage", arpenteur="merkhet", medecin="trousse_medecin").items(): garder(nom, bible(b))
for nom, m in dict(boulanger="boulanger", tailleur="tailleur", hemiounou="contremaitre").items(): garder(nom, Image.open(os.path.join(JEU, "tutoriel", f"metier_{m}.png")).convert("RGBA"))
garder("kheops", teinter(bible("roi_assis_so"), "#4a3018", "#fff4dc", "#d9b98a"))  # la statuette est en ivoire

# ---------------------------------------------------------------- le papyrus
def grain(w, h, force, flou): return np.asarray(Image.fromarray(np.clip(hasard.normal(128, force, (h, w)), 0, 255).astype("uint8")).filter(ImageFilter.GaussianBlur(flou))).astype(float) - 128
W, H = 1500, 780
a = np.zeros((H, W, 3)); a[:] = (205, 170, 112)
fv = np.repeat(hasard.normal(0, 7, (1, W)), H, 0); fh = np.repeat(hasard.normal(0, 7, (H, 1)), W, 1); taches = grain(W, H, 90, 60) * 3 + grain(W, H, 60, 12)
a += (fv + fh + taches)[..., None] * np.array([1, 0.95, 0.8]); page = Image.fromarray(a.clip(0, 255).astype("uint8")).filter(ImageFilter.GaussianBlur(0.7)); d = ImageDraw.Draw(page)
noir, rouge = (52, 34, 22), (150, 44, 24); font = lambda t: ImageFont.truetype(os.path.join(JEU, "..", "fonts", "NotoSansEgyptianHieroglyphs-Regular.ttf"), t)
def ecrire(x, y, t, taille, c):
    # L'encre du roseau : trait un peu irrégulier, plus pâle par endroits.
    f = font(taille); i = Image.new("L", (taille * 2, taille * 2)); ImageDraw.Draw(i).text((taille // 3, 0), t, font=f, fill=255); i = i.rotate(random.uniform(-5, 5), Image.BICUBIC).filter(ImageFilter.MaxFilter(3)).filter(ImageFilter.GaussianBlur(0.8)).point(lambda v: min(255, int(v * 1.25)))
    page.paste(Image.new("RGB", i.size, c), (int(x), int(y)), i.point(lambda v, k=random.uniform(0.7, 0.95): int(v * k)))
# En haut, l'an de règne ; puis une colonne par jour, matin et soir : la disposition du vrai journal, avec des signes d'exemple.
for k, s in enumerate("𓆳𓏏𓏤𓎆𓎆𓏿𓐍𓅱𓆑𓅱"): ecrire(1360 - k * 54, 26, s, 46, rouge if k < 6 else noir)
d.line([(24, 108), (W - 24, 108)], fill=noir, width=3); d.line([(24, 178), (W - 24, 178)], fill=noir, width=3)
signes = "𓇋𓈖𓂋𓊃𓅓𓊪𓏏𓉐𓂝𓈙𓊖𓇳𓅱𓎡𓃀𓆑𓌳𓊛𓉻𓈘𓀀𓂧𓍿𓏤"
for j in range(9):
    x = W - 24 - (j + 1) * 161; d.line([(x, 108), (x, H - 22)], fill=noir, width=2)
    ecrire(x + 86, 116, "𓇳", 40, rouge); ecrire(x + 34, 116, random.choice("𓎆𓏺𓏻𓏼"), 40, rouge)
    for c in range(2):
        y = 190
        while y < H - 80 - random.randint(0, 150) * c: s = random.choice(signes); ecrire(x + 84 - c * 76, y, s, 44, noir); y += 46
page.save(os.path.join(K, "tableaux", "papyrus_feuille.webp"), quality=92, method=6)
i = page.crop((560, 90, 1080, 560)).convert("RGBA"); m = Image.new("L", i.size, 0); ImageDraw.Draw(m).polygon([(14, 40), (120, 12), (260, 34), (420, 8), (508, 70), (486, 210), (512, 330), (400, 452), (300, 420), (190, 462), (60, 400), (30, 260)], fill=255); i.putalpha(m.filter(ImageFilter.GaussianBlur(1))); garder("papyrus", i)
# La table de travail, sous une lampe.
w, h = 1600, 900; bois = np.zeros((h, w, 3)); bois[:] = (74, 47, 30); veines = np.asarray(Image.fromarray(np.clip(hasard.normal(128, 80, (h, w // 40)), 0, 255).astype("uint8")).resize((w, h), Image.BICUBIC)).astype(float) - 128
bois += veines[..., None] * np.array([0.13, 0.10, 0.07]) + grain(w, h, 40, 1)[..., None] * 0.25
for y in range(0, h, 180): bois[y:y + 3] *= 0.45
yy, xx = np.mgrid[0:h, 0:w]; bois *= np.clip(1.5 - 1.25 * np.hypot((xx - w * 0.5) / w, (yy - h * 0.42) / h * 0.8), 0.25, 1.5)[..., None]
Image.fromarray(bois.clip(0, 255).astype("uint8")).filter(ImageFilter.GaussianBlur(0.6)).save(os.path.join(K, "tableaux", "papyrus_b.webp"), quality=88, method=6)

# ---------------------------------------------------------------- les rendus
for f in sorted(glob.glob(os.path.join(R, "*.png"))):
    nom = os.path.basename(f)[:-4]; im = Image.open(f)
    if nom.startswith("carnet_"): garder({"cuve": "sarcophage", "lanterne": "vyse"}.get(nom[7:], nom[7:]), im.convert("RGBA")); continue
    if nom.split("_")[-1] in ("corps", "devant", "couvercle"): im.convert("RGBA").save(os.path.join(K, "tableaux", nom + ".webp"), quality=92, method=6); continue
    if nom.startswith("puits"): garder("puits", tirage(im)); continue
    im.convert("RGB").save(os.path.join(K, "tableaux", nom + ".webp"), quality=88, method=6)
    if nom == "galerie": garder("galerie", tirage(im.crop((im.width // 2 - im.height * 3 // 8, 0, im.width // 2 + im.height * 3 // 8, im.height)).resize((315, 420), Image.LANCZOS)))
print(sorted(os.listdir(os.path.join(K, "carnet"))), sorted(os.listdir(os.path.join(K, "tableaux"))))
