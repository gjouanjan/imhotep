"""Tableaux du récit de Khéphren, calculés avec Blender. Mêmes outils et mêmes textures que tableaux3d.py.
Usage : python3 tableaux_khephren.py SCENE SORTIE.png [largeur] [échantillons]   (TEXTURES=textures, BIBLE=decoupes/bible du dépôt privé)
Mesures : Petrie (chap. 8), Hölscher, Harvard ; voir docs/conception/khephren.md. La mise au tombeau reprend le corps et le couvercle de Khéops.
"""
import bpy, math, os, random, sys
from mathutils import Vector
import tableaux3d as t
from tableaux3d import mat, boite, camera, soleil, lampe, ciel, terrain, decoupe, granit_rose, tour, rondin, SABLE
import tableaux_kheops as k
from tableaux_kheops import maille, cuve, face, sol_granit
from tableaux_pyramide_rouge import poutre, nuit
random.seed(33)
CALC = (0.80, 0.64, 0.46); PENTE = math.radians(53.13)


def fin(m, e=80):
    """Un grain plus serré, pour les murs vus de près."""
    for n in m.node_tree.nodes:
        if n.type == "TEX_VORONOI": n.inputs["Scale"].default_value = e
    return m


def statue(x, y, z, haut, oeil, droite=False, lumiere=0.0):
    """Le roi assis de la bible (roi_assis_granit), passé en pierre sombre, tourné vers la caméra. « droite » : il regarde vers la droite."""
    f = os.path.join(t.TEX, "roi_sombre%d.png" % droite)
    if not os.path.exists(f):
        from PIL import Image, ImageOps
        im = Image.open(os.path.join(os.environ["BIBLE"], "statues/roi_assis_granit.png")).convert("RGBA"); a = im.getchannel("A"); g = ImageOps.autocontrast(im.convert("L"), 2)
        im = ImageOps.colorize(g, (6, 8, 10), (142, 154, 153), (44, 53, 55)).convert("RGBA"); im.putalpha(a); (ImageOps.mirror(im) if droite else im).save(f)
    return decoupe(f, x, y, z, haut, oeil, "roi%s%s" % (x, y), lumiere)


def rangs(m, x0, y0, x1, y1, z0, z1, rang, lng, r, j=0.008, b=0.01):
    """Un mur droit, en blocs serrés. Le côté le plus long porte les joints."""
    enx = x1 - x0 > y1 - y0; n = max(1, round((z1 - z0) / rang)); p = (z1 - z0) / n
    for q in range(n):
        u, fin = (x0, x1) if enx else (y0, y1); u -= (q % 2) * lng * 0.45
        while u < fin:
            l = lng * r.uniform(0.8, 1.25); a, c = max(u, x0 if enx else y0), min(u + l, fin)
            if c - a > 0.05: e = r.uniform(0, 0.004); boite(*((a + j / 2, y0 + e, z0 + q * p + j / 2, c - j / 2, y1 - e, z0 + (q + 1) * p - j / 2) if enx else (x0 + e, a + j / 2, z0 + q * p + j / 2, x1 - e, c - j / 2, z0 + (q + 1) * p - j / 2)), m, b)
            u += l


# ---------------------------------------------------------------- la mise au tombeau
SOL = 0.6   # le sarcophage est en partie enfoncé : le sol passe à 60 cm au-dessus de son fond


def sarcophage(mode):
    """« fond » : la chambre, les hommes, la cuve dans le sol ; « devant » : le sol et la paroi avant, qui passent devant le corps."""
    gr = granit_rose(); s = bpy.context.scene; r = random.Random(4); roc = mat("roc", (0.74, 0.57, 0.40), bosse=0.8, usure=0.35, grain=5); dal = mat("dalle", CALC, bosse=0.45, usure=0.3, grain=7); bois = mat("bois", (0.42, 0.24, 0.12), bosse=0.5, grain=16, usure=0.4)
    def sol(y0, y1, x0=-3.6, x1=3.6):
        y = y0; q = 0
        while y < y1 - 0.01:
            x = x0 - (q % 2) * 0.5; y2 = min(y + 1.02, y1)
            while x < x1: boite(max(x, x0) + 0.005, y + 0.005, SOL - 0.4, min(x + 1.35, x1) - 0.005, y2 - 0.005, SOL, dal, 0.01); x += 1.35
            y = y2; q += 1
    if mode == "devant": cuve(gr, devant=True); sol(-8.2, -0.01)
    else:
        cuve(gr); sol(-8.2, -0.01); sol(0.99, 2.4); sol(-0.01, 0.99, -3.6, -1.15); sol(-0.01, 0.99, 1.15, 3.6)
        boite(-4, 2.4, 0, 4, 3.4, 6, roc, 0)   # le mur du fond : la roche, dressée au ciseau
        for x in (-1.42, 1.42):
            for y in (0.12, 0.86): boite(x - 0.06, y - 0.06, SOL, x + 0.06, y + 0.06, 2.62, bois, 0.012)
            boite(x - 0.05, 0.02, 2.5, x + 0.05, 0.96, 2.66, bois, 0.012)
        rondin(-1.62, 1.62, 0.49, 2.76, 0.10, bois)
        for q in range(2):
            if q: [boite(-1.14, y - 0.11, SOL + 0.225, 1.14, y + 0.11, SOL + 0.445, bois, 0.012) for y in (1.16, 1.52, 1.88)]
            else: [boite(x - 0.11, 1.04, SOL, x + 0.11, 2.0, SOL + 0.22, bois, 0.012) for x in (-0.95, -0.35, 0.35, 0.95)]
        def homme(nom, x, y, haut, gauche):
            o = decoupe(os.path.join(os.environ["BIBLE"], "habitants", nom + ".png"), x, y, SOL, haut / math.cos(math.radians(k.PLONGE)), (x, -30), "h" + nom + str(x), 0.12)
            if gauche: o.scale.x = -1
        homme("potier_2", -1.80, 0.55, 1.70, False); homme("potier_2", -2.25, 0.15, 1.70, False); homme("potier_2", 1.80, 0.55, 1.70, True); homme("pretre_1", 2.22, 0.0, 1.72, True)
        for x in (-2.3, 2.3):
            lampe((x, 1.9, 2.9), 60, (1, 0.60, 0.27), 0.08); boite(x - 0.02, 2.0, SOL, x + 0.02, 2.04, 1.95, bois, 0.004); tour([(1.95, 0.03), (2.0, 0.10), (2.06, 0.12)], x, 2.02, mat("terre", (0.5, 0.28, 0.16)), 1, 0, 40)
            fl = bpy.data.materials.new("fl"); fl.use_nodes = True; e = fl.node_tree.nodes["Principled BSDF"]; e.inputs["Emission Color"].default_value = (1, 0.5, 0.14, 1); e.inputs["Emission Strength"].default_value = 14
            tour([(2.06, 0.05), (2.12, 0.07), (2.22, 0.045), (2.35, 0.004)], x, 2.02, fl, 1, 0, 24)
    ciel((0.10, 0.10, 0.13), (0.10, 0.09, 0.08), 0.35); face((-1.5, -11, 9), (0, 0.4, 1), 620)
    a = math.radians(k.PLONGE); o = camera((0, -20 * math.cos(a), k.CENTRE + 20 * math.sin(a)), (0, 0, k.CENTRE), 50); o.data.type = "ORTHO"; o.data.ortho_scale = k.LARGE
    s.render.film_transparent = mode != "fond"; return 0.45


# ---------------------------------------------------------------- la chambre, aujourd'hui
def texte3d(mots, ou, haut, m, rot):
    c = bpy.data.curves.new("i", "FONT"); c.body = mots; c.size = haut; c.extrude = 0.0; c.materials.append(m)
    f = "/usr/share/fonts/truetype/dejavu/DejaVuSerif.ttf"
    if os.path.exists(f): c.font = bpy.data.fonts.load(f)
    o = bpy.data.objects.new("i", c); o.location = ou; o.rotation_euler = rot; bpy.context.collection.objects.link(o); return o


def chambre():
    """14,15 m sur 5 m, 6,83 m sous le faîte ; murs de roche, chevrons de calcaire. Vue vers l'ouest : le sud est à gauche."""
    roc = mat("roc", (0.80, 0.65, 0.47), bosse=0.75, usure=0.30, grain=5); dal = mat("dalle", (0.78, 0.63, 0.46), bosse=0.5, usure=0.32, grain=7); gr = granit_rose(); L, D, F = 14.15, 5.24, 6.83; r = random.Random(6)
    for s in (-1, 1):
        boite(*sorted((s * 2.5, s * 3.5))[:1], -1.5, 0, sorted((s * 2.5, s * 3.5))[1], L + 1, D, roc, 0)
        y = -1.5   # les chevrons : une dalle après l'autre, posées sur la roche
        while y < L:
            l = r.uniform(1.25, 1.6); a, b = y + 0.012, min(y + l, L) - 0.012; e = r.uniform(0, 0.025)
            maille([(s * 2.75, a, D - 0.16 + e), (s * 2.75, b, D - 0.16 + e), (0, b, F + e), (0, a, F + e), (s * 2.75, a, D + 0.9), (s * 2.75, b, D + 0.9), (0, b, F + 1.1), (0, a, F + 1.1)], [(0, 1, 2, 3), (4, 7, 6, 5), (0, 3, 7, 4), (1, 5, 6, 2), (0, 4, 5, 1)], dal); y += l
    boite(-3.6, L, 0, 3.6, L + 1, F + 1, roc, 0)
    sx0, sx1, sy0, sy1 = -1.75, 0.90, L - 2.0, L - 0.94    # le sarcophage, près du mur de l'ouest, dans le sens nord-sud
    y, q = -1.5, 0
    while y < L:
        x = -2.5 - (q % 2) * 0.6; y2 = y + 1.12
        while x < 2.5:
            a, b = max(x, -2.5) + 0.006, min(x + 1.4, 2.5) - 0.006; x += 1.4
            if b - a > 0.05 and not (b > sx0 - 0.02 and a < sx1 + 0.02 and y2 > sy0 - 0.02 and y < sy1 + 0.02): boite(a, y + 0.006, -0.3, b, y2 - 0.006, r.uniform(-0.012, 0), dal, 0.02)
        y = y2; q += 1
    for a, b, c, d in ((-2.5, sy0 - 1.2, sx0, L), (sx1, sy0 - 1.2, 2.5, L), (sx0, sy1, sx1, L), (sx0, sy0 - 1.2, sx1, sy0)): boite(a + 0.006, b, -0.3, c - 0.006, d, 0, dal, 0.015)
    o = boite(sx0, sy0, -0.62, sx1, sy1, 0.36, gr, 0.015); bpy.ops.mesh.primitive_cube_add(size=1, location=((sx0 + sx1) / 2, (sy0 + sy1) / 2, 0.1)); c = bpy.context.object; c.scale = (sx1 - sx0 - 0.38, sy1 - sy0 - 0.36, 1.05); c.hide_render = True; w = o.modifiers.new("c", "BOOLEAN"); w.object = c; w.solver = "EXACT"
    # Le couvercle, en deux morceaux, contre le mur et sur le bord.
    boite(sx1 + 0.12, sy0 + 0.05, 0.0, sx1 + 1.25, sy1 - 0.02, 0.22, gr, 0.02, (0, 0, 0.06)); boite(sx0 + 0.35, sy0 + 0.02, 0.62, sx0 + 2.15, sy1 + 0.30, 0.82, gr, 0.02, (0.22, -0.10, 0.05))
    encre = mat("encre", (0.028, 0.022, 0.018), bosse=0, usure=0.1); texte3d("Scoperta da G. Belzoni. 2. mar. 1818", (-2.493, 3.1, 2.55), 0.62, encre, (math.pi / 2, 0, math.pi / 2))
    for x, y, z, w in ((2.2, 1.6, 0.3, 26), (-2.2, 6.4, 0.3, 14), (2.2, 9.6, 0.3, 24), (-2.2, 13.4, 0.3, 18), (0.4, 3.0, 4.2, 26), (0, 9.5, 4.4, 34)): lampe((x, y, z), w, (1, 0.78, 0.54), 0.2)
    nuit(); camera((1.7, 0.0, 1.75), (-0.80, 9.0, 1.85), 22); return 1.25


# ---------------------------------------------------------------- le temple de la vallée
def temple(jour):
    """La grande salle : piliers de granit d'un seul bloc (4,15 m), sol d'albâtre. « jour » : aujourd'hui, sans toit ni statues."""
    gr = granit_rose(); r = random.Random(2); alb = mat("albatre", (0.90, 0.82, 0.68), bosse=0.05, usure=0.13, grain=3, rugueux=0.30 if not jour else 0.62); cal = mat("calc", CALC, bosse=0.8, usure=0.4, grain=5); fin(gr, 62); H = 4.15; L = 21.0; X = 4.9; Y0 = -5.0
    y = Y0; q = 0
    while y < L:   # le sol, en dalles d'albâtre inégales
        x = -X - r.uniform(0, 0.8); p = r.uniform(0.8, 1.2)
        while x < X: l = r.uniform(0.9, 1.7); boite(max(x, -X) + 0.004, y + 0.004, -0.2, min(x + l, X) - 0.004, y + p - 0.004, r.uniform(-0.006, 0) * (3 if jour else 1), alb, 0.008) if min(x + l, X) - max(x, -X) > 0.05 else None; x += l
        y += p
    for s in (-1, 1): rangs(gr, *((-X - 1.1, Y0, -X, L + 1) if s < 0 else (X, Y0, X + 1.1, L + 1)), 0, H + (0 if not jour else -0.4), 1.36, 2.5, r)
    rangs(gr, -X, L, X, L + 1, 0, H + 0.6, 1.36, 2.4, r); boite(-1.0, L - 0.02, 0, 1.0, L + 0.01, 3.0, mat("noir", (0.012, 0.01, 0.008), bosse=0), 0)
    ys = [Y0 + 1.8 + 3.1 * n for n in range(8)]
    for s in (-1, 1):
        for y in ys: boite(s * 1.95 - 0.52, y - 0.52, 0, s * 1.95 + 0.52, y + 0.52, H, gr, 0.018)
        for n in range(7):
            if jour and n in ((2, 3) if s > 0 else (5,)): continue
            boite(s * 1.95 - 0.55, ys[n] + 0.01, H, s * 1.95 + 0.55, ys[n + 1] - 0.01, H + 1.0, gr, 0.018)
    oeil = (-3.0, -3.9)
    for s in (-1, 1):
        for n in range(7):
            y = ys[n] + 1.55
            if jour: boite(s * (X - 0.62) - 0.42, y - 0.34, -0.1, s * (X - 0.62) + 0.42, y + 0.34, 0.008, mat("creux%d%d" % (s, n), (0.14, 0.10, 0.07), bosse=0.3), 0.01)
            else: statue(s * (X - 0.62), y, 0, 2.0, oeil, s < 0, 0.05)
    if jour:
        # Au-dessus du granit, le gros œuvre de calcaire, rongé par le vent.
        for s in (-1, 1): rangs(cal, *((-X - 4, Y0, -X - 1.15, L + 5) if s < 0 else (X + 1.15, Y0, X + 4, L + 5)), 0, 6.6, 1.65, 3.4, r, 0.03, 0.12)
        rangs(cal, -X - 4, L + 1.1, X + 4, L + 4, 0, 6.8, 1.7, 3.6, r, 0.03, 0.12)
        ciel((0.16, 0.36, 0.80), (0.86, 0.78, 0.64), 0.9); soleil((-0.62, 0.34, -0.72), 4.6, (1, 0.90, 0.74)); camera((-0.4, Y0 - 0.3, 1.65), (0.35, 9, 2.0), 20); return -0.15
    # Le toit, et les fentes par où tombe le jour : un pinceau de lumière pour chaque statue.
    boite(-X - 1.2, Y0 - 1, H + 1.0, X + 1.2, L + 1, H + 1.6, gr, 0)
    for s in (-1, 1):
        for n in range(7):
            y = ys[n] + 1.55; q = bpy.data.lights.new("f", "SPOT"); q.energy = 2600; q.spot_size = math.radians(34); q.spot_blend = 0.7; q.color = (1, 0.93, 0.80); q.shadow_soft_size = 0.06; p = bpy.data.objects.new("f", q); a = Vector((s * 1.35, y - 0.35, H + 0.85)); p.location = a; p.rotation_euler = (Vector((s * (X - 0.7), y, 0.95)) - a).to_track_quat("-Z", "Y").to_euler(); bpy.context.collection.objects.link(p)
            boite(*sorted((s * X, s * (X - 0.03)))[:1], y - 0.4, H - 0.05, sorted((s * X, s * (X - 0.03)))[1], y + 0.4, H + 0.12, eclat(), 0)
    for y in (-2, 5, 12, 18): lampe((0, y, 4.6), 230, (1, 0.88, 0.70), 0.6)
    [lampe((-3.2, y, 4.6), 120, (1, 0.88, 0.70), 0.6) for y in (-3.5, 3, 10)]; nuit(0.5); camera((*oeil, 1.75), (-3.0, 6, 1.6), 20); return 0.8


def eclat(c=(1, 0.93, 0.78), f=5):
    m = bpy.data.materials.new("e"); m.use_nodes = True; e = m.node_tree.nodes["Principled BSDF"]; e.inputs["Emission Color"].default_value = (*c, 1); e.inputs["Emission Strength"].default_value = f; return m


# ---------------------------------------------------------------- Belzoni sous la herse
def herse():
    """Le couloir haut, revêtu de granit (1,05 m de large). La dalle de granit est soulevée ; des pierres la calent de chaque côté."""
    gr = fin(granit_rose()); r = random.Random(8); g = mat("gravats", (0.62, 0.50, 0.36), bosse=0.9, usure=0.4, grain=5); bois = mat("bois", (0.42, 0.27, 0.14), bosse=0.5, grain=16, usure=0.35); Z = 1.75
    for s in (-1, 1):
        a = lambda y0, y1: rangs(gr, *((-1.6, y0, -0.53, y1) if s < 0 else (0.53, y0, 1.6, y1)), 0, Z, 0.9, 1.5, r)
        a(-2, 3.2); a(3.68, 14); boite(*((-1.6, 3.2, 0, -0.78, 3.68, 3) if s < 0 else (0.78, 3.2, 0, 1.6, 3.68, 3)), gr, 0)   # la rainure
    y = -2
    for l in (1.6, 1.5, 2.1, 1.8, 1.9, 2.0, 2.2, 2.9):
        z1 = y + l
        if y < 3.2 < z1: boite(-1.4, y, Z, 1.4, 3.19, Z + 1, gr, 0.012); boite(-1.4, 3.69, Z, 1.4, z1, Z + 1, gr, 0.012)
        else: boite(-1.4, y + 0.004, Z, 1.4, z1 - 0.004, Z + 1, gr, 0.012)
        boite(-0.6, y + 0.004, -0.4, 0.6, z1 - 0.004, 0, gr, 0.012); y = z1
    boite(-0.76, 3.25, 0.62, 0.76, 3.63, 2.7, gr, 0.02); boite(-2, 12.5, -1, 2, 13, 4, mat("noir", (0.006, 0.005, 0.004), bosse=0), 0)
    for s in (-1, 1):   # les cales
        z = 0.0
        for n in range(3): q = r.uniform(0.13, 0.16); boite(s * 0.41 - q, 3.22, z, s * 0.41 + q, 3.22 + 0.36, z + 0.205, g, 0.025, (0, 0, r.uniform(-0.12, 0.12))); z += 0.207
    poutre((-0.12, 1.55, 0.50), (-0.02, 3.5, 0.57), 0.085, bois); poutre((0.18, 1.75, 0.07), (0.33, 3.0, 0.06), 0.08, bois); boite(-0.22, 2.55, 0, 0.12, 2.85, 0.44, g, 0.03)
    for q in range(170): e = r.uniform(0.012, 0.075); y = r.uniform(0.2, 3.1); x = r.choice((-1, 1)) * max(0, 0.50 - abs(r.gauss(0, 0.13))); boite(x - e, y - e, -0.01, x + e, y + e, e * 1.3, g, 0.01, tuple(r.uniform(-0.5, 0.5) for _ in range(3)))
    # Une lanterne posée au sol, l'autre déjà passée de l'autre côté.
    def lant(x, y, w):
        f = mat("fer%s" % y, (0.10, 0.08, 0.06), bosse=0.1, rugueux=0.5); tour([(0.0, 0.075), (0.02, 0.075), (0.021, 0.06)], x, y, f, 1, 0, 32); tour([(0.24, 0.075), (0.27, 0.06), (0.31, 0.015)], x, y, f, 1, 0, 32)
        for a in range(4): u = math.pi / 4 + a * math.pi / 2; boite(x + math.cos(u) * 0.066 - 0.005, y + math.sin(u) * 0.066 - 0.005, 0, x + math.cos(u) * 0.066 + 0.005, y + math.sin(u) * 0.066 + 0.005, 0.25, f, 0)
        tour([(0.02, 0.022), (0.11, 0.022)], x, y, mat("cire%s" % y, (0.9, 0.84, 0.68), bosse=0), 1, 0, 24); tour([(0.115, 0.006), (0.14, 0.016), (0.165, 0.010), (0.20, 0.001)], x, y, eclat((1, 0.55, 0.18), 30), 1, 0, 16); lampe((x + 0.0, y - 0.0, 0.16), w, (1, 0.62, 0.30), 0.02)
    lant(0.34, 1.95, 24); lant(0.05, 5.6, 40); lampe((-0.3, -0.6, 1.4), 34, (1, 0.72, 0.44), 0.2)
    nuit(0.12); camera((0.10, -0.75, 0.98), (-0.02, 3.4, 0.80), 24); return 0.85


# ---------------------------------------------------------------- Mariette, 1860
def puits():
    """Dans le vestibule du temple de la vallée : la statue du roi remonte du puits, tenue par des cordes."""
    gr = fin(granit_rose(), 70); r = random.Random(12); s_ = SABLE(); alb = mat("albatre", (0.86, 0.77, 0.62), bosse=0.2, usure=0.25, grain=4); bois = mat("bois", (0.42, 0.27, 0.14), bosse=0.5, grain=16, usure=0.35); corde = mat("corde", (0.60, 0.44, 0.25), bosse=0.8, grain=60)
    rangs(gr, -6, 4.4, 6, 5.4, 0, 4.3, 1.4, 2.4, r); rangs(gr, 4.2, -4, 5.2, 4.4, 0, 4.3, 1.4, 2.3, r); boite(-4.9, 0.9, 0, -3.85, 1.95, 4.15, gr, 0.02)
    y = -4.0
    while y < 4.4:
        x = -7 - r.uniform(0, 0.7)
        while x < 4.2:
            l = r.uniform(1.0, 1.6)
            if not (x + l > -1.0 and x < 1.0 and y + 1.05 > -0.8 and y < 0.95): boite(x + 0.005, y + 0.005, -0.25, x + l - 0.005, y + 1.045, r.uniform(-0.015, 0), alb, 0.012)
            x += l
        y += 1.05
    for a in ((-2.3, -1.2, -1.0, 1.4), (1.0, -1.2, 2.4, 1.4), (-1.0, 0.95, 1.0, 1.6), (-1.0, -1.9, 1.0, -0.8)): boite(a[0], a[1], -3, a[2], a[3], -0.012, alb, 0.02)
    boite(-1.0, -0.8, -3.2, 1.0, 0.95, -2.6, s_, 0)
    statue(0.05, 0.15, -0.42, 1.9, (-1.9, -4.3), False, 0.04).rotation_euler.y = 0.07
    # Un chevalet de poutres au-dessus du puits, et les cordes.
    for x in (-1.45, 1.5): poutre((x, -0.95, 0), (x, 0.22, 2.9), 0.13, bois); poutre((x, 1.35, 0), (x, 0.22, 2.9), 0.13, bois)
    rondin(-1.8, 1.85, 0.22, 2.96, 0.085, bois)
    for x, z in ((-0.30, 0.62), (0.40, 0.62)): poutre((x, 0.12, z), (x * 0.5, 0.22, 2.9), 0.032, corde)
    for z in (0.50, 0.55): pass
    for x in (-0.15, 0.2):
        bpy.ops.mesh.primitive_torus_add(major_radius=0.10, minor_radius=0.022, location=(x, 0.22, 2.96), rotation=(0, math.pi / 2, 0)); bpy.context.object.data.materials.append(corde)
    poutre((0.2, 0.32, 2.95), (3.2, 2.9, 0.4), 0.030, corde)
    def tas(cx, cy, h, l):
        from mathutils import noise
        n = 60; v = []; f = []
        for j in range(n + 1):
            for i in range(n + 1): x, y = (i / n - 0.5) * 2 * l, (j / n - 0.5) * 2 * l; d = math.hypot(x, y) / l; v.append((cx + x, cy + y, h * max(0, 1 - d) ** 1.1 + noise.noise((x * 2, y * 2, cx)) * 0.10 * max(0, 1 - d) - 0.03))
        for j in range(n):
            for i in range(n): a = j * (n + 1) + i; f.append((a, a + 1, a + n + 2, a + n + 1))
        maille(v, f, s_, True)
    tas(-2.9, 2.9, 1.4, 2.5); tas(3.3, 3.2, 1.0, 1.9); tas(2.6, -1.9, 0.5, 1.2)
    for q in range(60): e = r.uniform(0.03, 0.13); x, y = r.uniform(-3.6, 3.8), r.uniform(-2.3, 3.6); boite(x - e, y - e, -0.01, x + e, y + e, e * 1.2, r.choice((alb, gr)), 0.015, tuple(r.uniform(-0.5, 0.5) for _ in range(3))) if abs(x) > 1.2 or y > 1.2 else None
    for x, y in ((-2.2, -0.7), (2.05, 0.3)): tour([(0, 0.17), (0.12, 0.23), (0.26, 0.26), (0.27, 0.23), (0.2, 0.20)], x, y, corde, 24, 0.06, 120)
    ciel((0.20, 0.38, 0.78), (0.88, 0.78, 0.62), 0.8); soleil((0.62, 0.62, -0.62), 4.6, (1, 0.88, 0.70)); camera((-1.9, -4.3, 1.75), (0.15, 0.6, 0.95), 28); return -0.05


# ---------------------------------------------------------------- la face nord aujourd'hui
def coeur(): return [mat("coeur%d" % n, c, bosse=0.9, usure=0.42, grain=4) for n, c in enumerate(((0.72, 0.56, 0.38), (0.66, 0.50, 0.33), (0.79, 0.64, 0.45)))]


def entree():
    """Les deux entrées, à douze mètres à l'est de l'axe : l'une à 11,54 m dans la face, l'autre au ras du sol, devant la pyramide."""
    r = random.Random(9); m = coeur(); gr = granit_rose(); ta = math.tan(PENTE); rang = 0.96; H = 11.54; noir = mat("noir", (0.01, 0.008, 0.005), bosse=0)
    for n in range(0, 36):
        z = n * rang; d = z / ta; u = -34 + r.uniform(0, 1)
        while u < 36:
            l = r.uniform(1.0, 2.4); e = abs(r.gauss(0, 0.30)); pres = abs(u + l / 2) < 2.6 and H - 2 < z < H + 2.4; c = u + l / 2
            if not (abs(c) < 0.62 + l / 2 and z + rang > H - 0.2 and z < H + 1.55): boite(u + 0.012, d + (0 if pres else e), z, u + l - 0.012, d + 3.6, z + rang - (0 if pres else r.uniform(0, 0.16)), r.choice(m), r.uniform(0.04, 0.10), (0, 0, 0 if pres else r.uniform(-0.04, 0.04)))
            u += l
    y = H / ta; boite(-1.0, y + 1.3, H - 0.4, 1.0, y + 1.5, H + 2.0, noir, 0)
    for s in (-1, 1): boite(*((-1.35, y + 0.05, H - 0.2, -0.53, y + 3, H + 1.25) if s < 0 else (0.53, y + 0.05, H - 0.2, 1.35, y + 3, H + 1.25)), gr, 0.025)
    boite(-1.6, y + 0.12, H + 1.25, 1.6, y + 3, H + 2.05, gr, 0.03); boite(-1.7, y - 0.55, H - 0.55, 1.7, y + 1.4, H - 0.2, m[2], 0.04)
    # L'entrée du bas : une tranchée en pente, bordée de blocs, qui plonge sous la pyramide.
    for s in (-1, 1): rangs(m[0], *((-1.7, -11.5, -0.62, -3.6) if s < 0 else (0.62, -11.5, 1.7, -3.6)), -3.4, 0.45, 0.9, 1.7, r, 0.02, 0.05)
    maille([(-0.62, -11.6, 0.0), (0.62, -11.6, 0.0), (0.62, -3.4, -3.1), (-0.62, -3.4, -3.1)], [(0, 1, 2, 3)], m[2]); boite(-1.6, -3.7, -0.75, 1.6, -2.4, 0.55, gr, 0.04); boite(-0.62, -3.3, -3.6, 0.62, -3.2, 0.0, noir, 0)
    for u0, u1 in ((-30, -16), (-14.5, -7), (5, 9), (15, 27)):   # ce qui reste de la première assise de granit
        u = u0
        while u < u1: l = r.uniform(1.4, 2.4); boite(u, -0.55, -0.3, u + l - 0.02, 1.2, r.uniform(0.85, 1.05), gr, 0.04); u += l
    for n in range(230): q = abs(r.gauss(0, 0.34)) + 0.08; x, yy = r.uniform(-34, 34), -1 - abs(r.gauss(0, 5)); boite(x - q, yy - q, -0.12, x + q, yy + q, q * 1.1, r.choice(m), 0.07, tuple(r.uniform(-0.4, 0.4) for _ in range(3))) if abs(x) > 2.4 or yy < -13.5 else None
    s_ = SABLE(); 
    for a in ((-260, -14, 0), (0, 0, 0)): pass
    for x0, x1, y0, y1 in ((-300, -1.68, -300, 3), (1.68, 300, -300, 3), (-1.7, 1.7, -300, -11.5)): maille([(x0, y0, -0.03), (x1, y0, -0.03), (x1, y1, -0.03), (x0, y1, -0.03)], [(0, 1, 2, 3)], s_)
    ciel((0.16, 0.36, 0.80), (0.88, 0.79, 0.62), 0.95); soleil((0.80, 0.42, -0.55), 4.8, (1, 0.90, 0.76)); camera((5.4, -23.5, 9.4), (-0.4, 0.5, 4.9), 27); return -0.2


def coiffe():
    """Le haut de la pyramide : au-dessous, le cœur en gradins ; au-dessus de 101 m, le parement encore en place."""
    r = random.Random(14); m = coeur(); ta = math.tan(PENTE); B = 107.65; rang = 1.0; w = lambda z: B - z / ta
    lis = [mat("lis%d" % n, c, bosse=0.35, usure=0.30, grain=2.2) for n, c in enumerate(((0.83, 0.70, 0.52), (0.77, 0.63, 0.45), (0.88, 0.76, 0.58), (0.72, 0.57, 0.40)))]
    v = [[], [], []]; f = [[], [], []]
    def bloc(q, p): n = len(v[q]); v[q].extend(p); f[q].extend([tuple(n + i for i in a) for a in ((0, 2, 3, 1), (4, 5, 7, 6), (0, 1, 5, 4), (2, 6, 7, 3), (0, 4, 6, 2), (1, 3, 7, 5))])
    for n in range(62, 103):
        for cote in (0, 1):
            z = n * rang; d = w(z) - 1.5; u = -d
            while u < d:
                l = min(r.uniform(0.9, 1.9), d - u); e = r.uniform(0, 0.55); a, b = -d + e, -d + 4; h = rang - r.uniform(0, 0.14); p = [(x, y, zz) for zz in (z, z + h) for y in (a, b) for x in (u + 0.03, u + l - 0.03)]
                bloc(r.randrange(3), p if cote == 0 else [(-y, x, zz) for (x, y, zz) in p]); u += l
    for q in range(3): maille(v[q], f[q], m[q])
    boite(-w(62) + 4, -w(62) + 4, 40, w(62) - 4, w(62) - 4, 63, m[0], 0)
    pyr = w(62) - 4.5; top = 62 + pyr * ta; maille([(-pyr, -pyr, 62), (pyr, -pyr, 62), (pyr, pyr, 62), (-pyr, pyr, 62), (0, 0, top)], [(0, 1, 4), (1, 2, 4), (2, 3, 4), (3, 0, 4)], m[0])
    # Le parement, bloc par bloc, au bord inférieur déchiqueté ; il dépasse le cœur d'un mètre et demi.
    vv = [[], [], [], []]; ff = [[], [], [], []]; rg = 0.72; n = 0
    bord = [[101 + 1.7 * math.sin(u * 0.35 + c * 2) + 1.2 * math.sin(u * 0.9 + 1 + c) for u in range(-60, 61)] for c in (0, 1)]
    z = 96.0
    while z < 136.4:
        for cote in (0, 1):
            z1 = z + rg - 0.018; u = -w(z)
            while u < w(z) - 0.02:
                l = min(r.uniform(0.8, 1.7), w(z) - u); c = u + l / 2; lim = bord[cote][int(max(-60, min(60, c))) + 60] + r.uniform(-0.6, 0.6); usure = r.random() < 0.010 and z < 128
                if z > lim and not usure and not (z > 135 and r.random() < 0.4):
                    g = 0.012; e = r.uniform(0, 0.035); a0, a1 = -w(z) + e, -w(z1) + e; q = r.choices((0, 1, 2, 3), (5, 4, 2, 2))[0]; lb = lambda zz, x: max(-w(zz), min(w(zz), x))
                    p = [(lb(z, u + g), a0, z), (lb(z, u + l - g), a0, z), (lb(z, u + g), a0 + 2.4, z), (lb(z, u + l - g), a0 + 2.4, z), (lb(z1, u + g), a1, z1), (lb(z1, u + l - g), a1, z1), (lb(z1, u + g), a1 + 2.4, z1), (lb(z1, u + l - g), a1 + 2.4, z1)]
                    if cote: p = [(-y, x, zz) for (x, y, zz) in p]
                    b = len(vv[q]); vv[q].extend(p); ff[q].extend([tuple(b + i for i in a) for a in ((0, 2, 3, 1), (4, 5, 7, 6), (0, 1, 5, 4), (2, 6, 7, 3), (0, 4, 6, 2), (1, 3, 7, 5))])
                u += l
        z += rg
    for q in range(4): maille(vv[q], ff[q], lis[q])
    ciel((0.13, 0.33, 0.80), (0.62, 0.74, 0.88), 0.9); soleil((0.10, 0.74, -0.52), 4.6, (1, 0.90, 0.74)); camera((165, -250, 40), (1, 0, 112), 125); return -0.2


def vignette(quoi):
    """Petites images du carnet, sur fond transparent."""
    if quoi == "herse":
        gr = granit_rose(); boite(-0.95, -0.2, 0, -0.62, 0.3, 1.9, gr, 0.02); boite(0.62, -0.2, 0, 0.95, 0.3, 1.9, gr, 0.02); boite(-0.95, -0.2, 1.9, 0.95, 0.3, 2.25, gr, 0.02); boite(-0.66, -0.04, 0.72, 0.66, 0.16, 1.95, gr, 0.02); boite(-0.95, -0.45, -0.12, 0.95, 0.5, 0, gr, 0.02); cam, vise, foc = (-2.0, -5.4, 2.0), (0, 0, 1.06), 48
    elif quoi == "boules":
        d = mat("dolerite", (0.16, 0.165, 0.16), bosse=0.9, usure=0.4, grain=12); gr = granit_rose(); boite(-0.55, -0.4, -0.3, 0.55, 0.4, 0, gr, 0.04)
        for x, y, q in ((-0.22, -0.08, 0.15), (0.17, 0.05, 0.13), (0.02, -0.25, 0.09)): bpy.ops.mesh.primitive_uv_sphere_add(segments=48, ring_count=32, radius=q, location=(x, y, q * 0.96)); bpy.context.object.scale = (1, 1.06, 0.95); bpy.context.object.data.materials.append(d); bpy.ops.object.shade_smooth()
        cam, vise, foc = (0.7, -1.9, 1.0), (0, 0, -0.02), 45
    ciel((0.5, 0.55, 0.65), (0.6, 0.55, 0.48), 0.9); soleil((0.45, 0.75, -0.75), 3.6); camera(cam, vise, foc); bpy.context.scene.render.film_transparent = True; return 0.0


SCENES = {"fond": lambda: sarcophage("fond"), "devant": lambda: sarcophage("devant"), "chambre": chambre, "temple": lambda: temple(False), "temple_jour": lambda: temple(True), "herse": herse, "puits": puits, "entree": entree, "coiffe": coiffe, **{"carnet_" + v: (lambda v=v: vignette(v)) for v in ("herse", "boules")}}

if __name__ == "__main__":
    nom, sortie = sys.argv[1:3]; large = int(sys.argv[3]) if len(sys.argv) > 3 else 1920; ech = int(sys.argv[4]) if len(sys.argv) > 4 else 96
    t.vide(); expo = SCENES[nom](); t.rendre(sortie, large, ech, expo)
