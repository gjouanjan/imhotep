"""Ce qui porte le roi dans les cortèges, vu comme dans le jeu (axonométrie 2:1). Usage : python3 funerailles3d.py DOSSIER [nom…]   (TEXTURES=textures)
Neuf pixels d'image pour un pixel de jeu au grossissement 1 (quatre pour la barque). Le sens de la marche est dans le nom : o, n ou s.
Pas de cercueil doré ni de sarcophage en forme de corps : ils viendront plus de mille ans après Djéser.
  djeser_o   : lit bas sur un traîneau, un drap blanc sur le corps
  boeufs_n   : cercueil de cèdre sous une natte à losanges (Snéfrou, pyramide rhomboïdale)
  dais_o     : naos léger à toit courbe et rideaux rouges et blancs (Snéfrou, pyramide rouge)
  kheops_s/o : lit et dais à colonnettes dorées, d'après le mobilier de la reine Hétephérès, mère de Khéops
  civiere_o  : lit à pattes de lion, porté à l'épaule sur deux longues perches (Khéphren)
  barque_s   : la barque de Khéops, 43 m, à quai
Les repères (milieu du sol dans l'image) vont dans game/data/recit/cortege_vehicules.json.
"""
import json, math, os, sys
import bpy
from mathutils import Matrix
from PIL import Image, ImageDraw
import enceinte3d as e, tableaux3d as t
import tableaux_kheops as kh

ICI = os.path.dirname(os.path.abspath(__file__)); JEU = os.path.join(ICI, "..", "..", "game")
BOIS = lambda: t.mat("bois", (0.40, 0.22, 0.11), bosse=0.4, grain=18, usure=0.35)
CEDRE = lambda: t.mat("cedre", (0.56, 0.28, 0.13), bosse=0.5, grain=13, usure=0.35)
LIN = lambda c=(0.92, 0.86, 0.72): t.mat("lin%s" % c[0], c, bosse=0.25, grain=60, usure=0.08)


def dore():
    m = t.mat("or", (0.86, 0.55, 0.16), bosse=0.05, rugueux=0.34, usure=0.12); m.node_tree.nodes["Principled BSDF"].inputs["Metallic"].default_value = 0.55; return m


def patins(bois, l=1.4, large=0.48):
    for y in (-large, large):
        t.boite(-l + 0.05, y - 0.07, 0, l, y + 0.07, 0.17, bois, 0.03); t.boite(-l - 0.28, y - 0.07, 0.05, -l + 0.18, y + 0.07, 0.21, bois, 0.03, (0, 0.55, 0))
    n = 5
    for k in range(n): x = -l + 0.35 + k * (2 * l - 0.7) / (n - 1); t.boite(x - 0.07, -large - 0.1, 0.17, x + 0.07, large + 0.1, 0.27, bois, 0.02)


def drap(m, x0, x1, large, z, creux, pli=0.02, n=60):
    """Une étoffe posée : elle suit le corps au milieu et retombe de chaque côté."""
    v, f = [], []
    for i in range(n + 1):
        x = x0 + (x1 - x0) * i / n
        for j in range(n + 1):
            u = -1 + 2 * j / n; y = u * large; a = abs(u); bord = max(0, (a - 0.72) / 0.28)
            v.append((x, y * (1 - 0.12 * bord), z + creux(x) * math.sqrt(max(0, 1 - min(1, a / 0.72) ** 2)) - 0.34 * bord + pli * math.sin(x * 23 + u * 2) * (0.3 + bord)))
    for i in range(n):
        for j in range(n): q = i * (n + 1) + j; f.append((q, q + 1, q + n + 2, q + n + 1))
    return kh.maille(v, f, m, True)


def corps(z, x=0.92):
    o = t.momie(LIN(), t.mat("bande", (0.70, 0.52, 0.32), bosse=0.2, grain=40), True); o.location = (x, 0, z)
    # Le large collier de perles de faïence, sur la poitrine.
    for k, c in enumerate(((0.05, 0.36, 0.36), (0.78, 0.55, 0.2), (0.06, 0.22, 0.42))):
        bpy.ops.mesh.primitive_torus_add(major_radius=0.13 + 0.035 * k, minor_radius=0.018, major_segments=48, location=(x - 1.44 + 0.05 * k, 0, z + 0.07), rotation=(0, math.pi / 2 - 0.35, 0)); p = bpy.context.object; p.scale = (0.9, 1.25, 1); p.data.materials.append(t.mat("perle%d" % k, c, bosse=0)); t.lisse(p)


def djeser():
    b = BOIS(); patins(b)
    for x in (-0.98, 0.98):
        for y in (-0.36, 0.36): t.boite(x - 0.05, y - 0.05, 0.27, x + 0.05, y + 0.05, 0.78, b, 0.015)
    t.boite(-1.1, -0.42, 0.62, 1.1, 0.42, 0.72, b, 0.02); t.boite(1.06, -0.42, 0.62, 1.12, 0.42, 1.15, b, 0.02)
    corps(0.90); drap(LIN((0.95, 0.92, 0.84)), -0.28, 1.0, 0.62, 0.74, lambda x: 0.34 + 0.05 * math.sin(x * 4))


def natte():
    f = os.path.join(t.TEX, "natte_losanges.png")
    if not os.path.exists(f):
        im = Image.new("RGB", (480, 480), (226, 205, 158)); d = ImageDraw.Draw(im)
        for i in range(-1, 5):
            for j in range(-1, 9):
                x, y = i * 120 + (j % 2) * 60, j * 60
                for r, c in ((58, (150, 44, 30)), (42, (226, 205, 158)), (28, (52, 104, 84))): d.polygon([(x - r, y), (x, y - r), (x + r, y), (x, y + r)], fill=c)
        im.save(f)
    return t.mat("natte", (1, 1, 1), image=f, echelle=1.0, cube=True, bosse=0.7, grain=50)


def boeufs():
    b, c = BOIS(), CEDRE(); patins(b, 1.6, 0.52)
    for k in range(3): t.boite(-1.2, -0.45, 0.27 + k * 0.26 + 0.004, 1.2, 0.45, 0.27 + (k + 1) * 0.26 - 0.004, c, 0.012)
    t.boite(-1.24, -0.49, 1.05, 1.24, 0.49, 1.14, c, 0.015)
    drap(natte(), -0.95, 0.95, 0.66, 1.16, lambda x: 0.015, 0.006)
    corde = t.mat("corde", (0.66, 0.52, 0.32), bosse=0.6, grain=60)
    for x in (-1.08, 1.08):
        for a in (-0.505, 0.505): t.boite(x - 0.03, a - 0.012, 0.2, x + 0.03, a + 0.012, 1.15, corde, 0.008)
        t.boite(x - 0.03, -0.5, 1.14, x + 0.03, 0.5, 1.165, corde, 0.008)


def rideau(m, x0, x1, y, z0, z1, ouvert=0.0):
    n = 60; v, f = [], []
    for i in range(n + 1):
        u = i / n; x = x0 + (x1 - x0) * u
        for z in (z0, z1): v.append((x, y + 0.035 * math.sin(u * 34), z + (ouvert * u * u if z == z0 else 0)))
    for i in range(n): f.append((2 * i, 2 * i + 2, 2 * i + 3, 2 * i + 1))
    o = kh.maille(v, f, m, True); k = o.modifiers.new("s", "SOLIDIFY"); k.thickness = 0.012


def dais():
    b, c = BOIS(), CEDRE(); rouge, blanc, bleu = t.mat("rouge", (0.52, 0.10, 0.06), bosse=0.2, grain=50), LIN((0.95, 0.91, 0.82)), t.mat("bleu", (0.05, 0.27, 0.33), bosse=0.1); patins(b, 1.75, 0.6)
    t.boite(-1.5, -0.66, 0.27, 1.5, 0.66, 0.37, b, 0.02)
    for k in range(2): t.boite(-1.1, -0.38, 0.37 + k * 0.27 + 0.004, 1.15, 0.38, 0.37 + (k + 1) * 0.27 - 0.004, c, 0.012)
    t.boite(-1.14, -0.42, 0.91, 1.19, 0.42, 0.99, c, 0.015)
    for x in (-1.38, 1.38):
        for y in (-0.58, 0.58): t.tour([(0.37, 0.07), (0.47, 0.05), (1.95, 0.045), (2.05, 0.08), (2.12, 0.08)], x, y, rouge, 1, 0, 24)
    t.boite(-1.5, -0.68, 2.12, 1.5, 0.68, 2.22, bleu, 0.015); t.boite(-1.46, -0.64, 2.22, 1.46, 0.64, 2.27, blanc, 0.01)
    # Toit en carène : plus haut à l'avant, comme les sanctuaires de l'Ancien Empire.
    n = 30; v, f = [], []
    for i in range(n + 1):
        u = i / n; x = -1.55 + 3.1 * u; z = 2.27 + 0.50 * math.sin(math.pi * (0.16 + 0.84 * u) ** 0.62)
        for y in (-0.70, 0.70): v += [(x, y, z), (x, y, 2.24)]
    for i in range(n):
        q = i * 4; f += [(q, q + 2, q + 6, q + 4), (q, q + 4, q + 5, q + 1), (q + 2, q + 3, q + 7, q + 6)]
    f += [(0, 1, 3, 2), (n * 4, n * 4 + 2, n * 4 + 3, n * 4 + 1)]; kh.maille(v, f, blanc)
    for y in (-0.6, 0.6): rideau(rouge, -1.34, -0.62, y, 0.42, 2.1, 0.25); rideau(blanc, 1.34, 0.45, y, 0.42, 2.1, 0.30)


def lit(or_, z, pieds=0.42):
    for x in (-1.0, 1.0):
        for y in (-0.36, 0.36): t.tour([(z - pieds, 0.055), (z - pieds + 0.07, 0.06), (z - pieds + 0.12, 0.035), (z - 0.08, 0.05), (z, 0.06)], x, y, or_, 1, 0, 20)
    t.boite(-1.12, -0.42, z, 1.12, 0.42, z + 0.07, or_, 0.02); t.boite(-1.06, -0.37, z + 0.07, 1.06, 0.37, z + 0.11, LIN(), 0.015); t.boite(1.08, -0.40, z, 1.13, 0.40, z + 0.42, or_, 0.02)


def kheops():
    b, o = BOIS(), dore(); patins(b, 1.75, 0.66); t.boite(-1.55, -0.74, 0.27, 1.55, 0.74, 0.35, b, 0.02)
    lit(o, 0.78); corps(1.0)
    for x in (-1.42, -0.47, 0.47, 1.42):
        for y in (-0.66, 0.66): t.tour([(0.35, 0.05), (0.45, 0.03), (2.2, 0.03), (2.28, 0.05), (2.36, 0.05)], x, y, o, 1, 0, 20)
    for y in (-0.66, 0.66): t.boite(-1.5, y - 0.04, 2.34, 1.5, y + 0.04, 2.42, o, 0.012)
    for x in (-1.46, -0.47, 0.47, 1.46): t.boite(x - 0.03, -0.7, 2.36, x + 0.03, 0.7, 2.42, o, 0.012)
    # Un voile clair, tendu sur la moitié arrière.
    v = LIN((0.97, 0.95, 0.90)); t.boite(0.44, -0.69, 2.42, 1.5, 0.69, 2.44, v, 0.005)
    for y in (-0.68, 0.68): rideau(v, 1.40, 0.95, y, 0.5, 2.38, 0.5)


def civiere():
    b, o = CEDRE(), dore(); z = 1.38
    for y in (-0.52, 0.52): t.rondin(-3.3, 3.3, y, z, 0.055, b)
    for x in (-1.0, 0, 1.0): t.boite(x - 0.05, -0.56, z + 0.03, x + 0.05, 0.56, z + 0.10, b, 0.015)
    lit(o, z + 0.44, 0.34); corps(z + 0.66); drap(LIN((0.97, 0.95, 0.90)), -0.35, 1.0, 0.56, z + 0.52, lambda x: 0.33)


def barque():
    kh.bateau()
    v = LIN((0.97, 0.95, 0.90)); o = dore()
    for x in (4.2, 9.2):
        for y in (-1.5, 1.5): t.tour([(1.7, 0.07), (4.5, 0.06), (4.7, 0.10)], x, y, o, 1, 0, 16)
    t.boite(4.0, -1.7, 4.7, 9.4, 1.7, 4.8, v, 0.02); t.boite(5.4, -0.5, 1.9, 7.9, 0.5, 2.35, o, 0.03)
    c = t.momie(LIN(), LIN((0.7, 0.55, 0.3)), True); c.location = (7.6, 0, 2.55); c.scale = (1.2, 1.2, 1.2)


SENS = {"o": 0, "n": -math.pi / 2, "s": math.pi / 2}
# nom : (construction, sens, pixels par pixel de jeu, côté de l'image)
TOUT = {"djeser_o": (djeser, "o", 9, 520), "boeufs_n": (boeufs, "n", 9, 520), "dais_o": (dais, "o", 9, 560), "kheops_s": (kheops, "s", 9, 560), "kheops_o": (kheops, "o", 9, 560), "civiere_o": (civiere, "o", 9, 760), "barque_s": (barque, "s", 4, 1700)}

if __name__ == "__main__":
    ou = sys.argv[1]; os.makedirs(ou, exist_ok=True); fiche = os.path.join(JEU, "data/recit/cortege_vehicules.json")
    for nom in sys.argv[2:] or TOUT:
        faire, sens, k, cote = TOUT[nom]; e.PX = 128 / (10 * math.sqrt(2)) * k; e.COTE = cote; e.VISE = 1.0
        def construire(_):
            faire(); bpy.context.view_layer.update(); tour = Matrix.Rotation(SENS[sens] + (math.pi if nom.startswith("barque") else 0), 4, "Z")
            for o in list(bpy.context.collection.objects):
                if o.parent is None: o.matrix_world = tour @ o.matrix_world
            if nom.startswith("barque"):
                eau = t.boite(-60, -60, -3, 60, 60, 0.75, t.mat("eau", (0, 0, 0), bosse=0), 0); eau.is_holdout = True
        brut = os.path.join(ou, nom + ".png"); e.image(brut, construire)
        im = Image.open(brut).convert("RGBA"); box = im.getchannel("A").point(lambda a: 255 * (a > 3)).getbbox(); im.crop(box).save(os.path.join(JEU, "assets/recit/cortege", nom + ".webp"), quality=92, method=6)
        d = json.load(open(fiche)) if os.path.exists(fiche) else {}
        d[nom] = [round(im.width / 2 - box[0], 1), round(im.height / 2 + e.VISE * math.cos(math.radians(30)) * e.PX - box[1], 1), k]
        json.dump(dict(sorted(d.items())), open(fiche, "w"), indent=0); print(nom, im.crop(box).size, d[nom], flush=True)
