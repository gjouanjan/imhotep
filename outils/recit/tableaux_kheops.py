"""Tableaux du récit de Khéops, calculés avec Blender. Mêmes outils et mêmes textures que tableaux3d.py.
Usage : python3 tableaux_kheops.py SCENE SORTIE.png [largeur] [échantillons]   (TEXTURES=textures, BIBLE=decoupes/bible du dépôt privé)
"""
import bpy, math, os, random, sys
from mathutils import Vector
import tableaux3d as t
from tableaux3d import mat, boite, decoupe, camera, soleil, lampe, ciel, terrain, tour, rondin, lisse, granit_rose, momie, SABLE, CALC, VIEUX, TEX
random.seed(9)
PENTE = math.radians(26.3)
BLANC = (0.86, 0.79, 0.66)


def maille(v, f, m, doux=False):
    me = bpy.data.meshes.new("k"); me.from_pydata([tuple(p) for p in v], [], f); me.materials.append(m)
    if doux: me.polygons.foreach_set("use_smooth", [True] * len(me.polygons))
    o = bpy.data.objects.new("k", me); bpy.context.collection.objects.link(o); return o


def face(ou, vers, watts, taille=2.5, couleur=(1, 0.80, 0.58)):
    s = bpy.data.lights.new("face", "AREA"); s.energy = watts; s.size = taille; s.color = couleur; o = bpy.data.objects.new("face", s); o.location = ou
    o.rotation_euler = (Vector(vers) - o.location).to_track_quat("-Z", "Y").to_euler(); bpy.context.collection.objects.link(o)


# ---------------------------------------------------------------- la chambre du roi
# Sarcophage : 2,28 m sur 0,98 m, 1,05 m de haut, parois de 15 cm. Ici x va du sud au nord, y vers l'ouest.
CUVE = (-1.14, 0.0, 1.14, 0.98, 1.05); CUIVRE = 0.15


def cuve(gr, casse=False, devant=False):
    x0, y0, x1, y1, h = CUVE
    if devant: boite(x0, y0, 0, x1, y0 + CUIVRE, h, gr, 0.012); return
    # Un seul bloc creusé ; la paroi de l'ouest est plus basse, pour laisser passer le couvercle.
    e = CUIVRE; o = boite(x0, y0, 0, x1, y1, h, gr, 0.012); bpy.ops.mesh.primitive_cube_add(size=1, location=(0, (y0 + y1) / 2, 0.18 + h / 2)); c = bpy.context.object; c.scale = (x1 - x0 - 2 * e, y1 - y0 - 2 * e, h); c.hide_render = True
    k = o.modifiers.new("c", "BOOLEAN"); k.object = c; k.operation = "DIFFERENCE"; k.solver = "EXACT"; return o, c


def murs_granit(gr, x0, x1, fond, haut=5.84, rangs=5, cote=True, devant=-8):
    j = 0.008
    for k in range(rangs):
        z0, z1 = haut * k / rangs, haut * (k + 1) / rangs; x = x0 - (k % 2) * 0.7; n = 0
        while x < x1:
            l = 1.35 + (n * 37 + k * 53) % 7 * 0.13; boite(max(x, x0) + j / 2, fond, z0 + j / 2, min(x + l, x1) - j / 2, fond + 1, z1 - j / 2, gr, 0.008); x += l; n += 1
        if cote:
            for s, bord in ((-1, x0), (1, x1)):
                y = devant + (k % 2) * 0.6
                while y < fond:
                    l = 1.5 + (int(y * 10) + k * 31) % 5 * 0.15; a, b = (bord - 1, bord) if s < 0 else (bord, bord + 1); boite(a, y + j / 2, z0 + j / 2, b, min(y + l, fond) - j / 2, z1 - j / 2, gr, 0.008); y += l


def sol_granit(gr, x0, x1, y0, y1):
    y = y0; r = 0
    while y < y1:
        x = x0 - (r % 2) * 0.5
        while x < x1: boite(max(x, x0) + 0.004, y + 0.004, -0.3, min(x + 1.3, x1) - 0.004, y + 1.05 - 0.004, 0, gr, 0.008); x += 1.3
        y += 1.05; r += 1


PLONGE = 28; LARGE = 6.6; CENTRE = 1.62


def sarcophage(mode):
    """La mise au tombeau. « fond » : la chambre, les hommes, la cuve ; « corps », « devant » (paroi avant) et « couvercle » : pièces seules, fond transparent."""
    gr = granit_rose(); lin = mat("lin", (0.86, 0.79, 0.64), bosse=0.25, grain=60, usure=0.10); bande = mat("bande", (0.66, 0.50, 0.30), bosse=0.2, grain=40)
    bois = mat("bois", (0.42, 0.24, 0.12), bosse=0.5, grain=16, usure=0.4); s = bpy.context.scene
    if mode == "corps": o = momie(lin, bande, True); o.location = (0.885, 0.49, 0.32)
    elif mode == "devant": cuve(gr, devant=True)
    elif mode == "couvercle":
        boite(-1.14, 0.0, 1.05, 1.14, 0.98, 1.26, gr, 0.02)
        for x in (-0.55, 0.55): boite(x - 0.09, -0.03, 1.10, x + 0.09, 0.02, 1.20, gr, 0.012)
    else:
        murs_granit(gr, -2.62, 2.62, 2.4); sol_granit(gr, -2.62, 2.62, -8, 2.4); cuve(gr)
        # Deux tréteaux et une poutre au-dessus de la cuve ; derrière elle, les cales où attend le couvercle.
        for x in (-1.42, 1.42):
            for y in (0.12, 0.86): boite(x - 0.06, y - 0.06, 0, x + 0.06, y + 0.06, 2.62, bois, 0.012)
            boite(x - 0.05, 0.02, 2.5, x + 0.05, 0.96, 2.66, bois, 0.012)
        rondin(-1.62, 1.62, 0.49, 2.76, 0.10, bois)
        for k in range(4):
            if k % 2 == 0: [boite(x - 0.11, 1.04, k * 0.26, x + 0.11, 2.0, k * 0.26 + 0.255, bois, 0.012) for x in (-0.95, -0.35, 0.35, 0.95)]
            else: [boite(-1.14, y - 0.11, k * 0.26, 1.14, y + 0.11, k * 0.26 + 0.255, bois, 0.012) for y in (1.16, 1.52, 1.88)]
        def homme(nom, x, y, haut, gauche):
            o = decoupe(os.path.join(os.environ["BIBLE"], "habitants", nom + ".png"), x, y, 0.0, haut / math.cos(math.radians(PLONGE)), (x, -30), "h" + nom + str(x), 0.12)
            if gauche: o.scale.x = -1
        homme("potier_2", -1.80, 0.55, 1.70, False); homme("potier_2", -2.25, 0.15, 1.70, False); homme("potier_2", 1.80, 0.55, 1.70, True); homme("pretre_1", 2.22, 0.0, 1.72, True)
        lampe((-2.3, 1.9, 2.6), 60, (1, 0.60, 0.27), 0.08); lampe((2.3, 1.9, 2.6), 60, (1, 0.60, 0.27), 0.08)
        for x in (-2.3, 2.3):
            boite(x - 0.02, 2.0, 0, x + 0.02, 2.04, 1.45, bois, 0.004); tour([(1.45, 0.03), (1.5, 0.10), (1.56, 0.12)], x, 2.02, mat("terre", (0.5, 0.28, 0.16)), 1, 0, 40)
            fl = bpy.data.materials.new("fl"); fl.use_nodes = True; e = fl.node_tree.nodes["Principled BSDF"]; e.inputs["Emission Color"].default_value = (1, 0.5, 0.14, 1); e.inputs["Emission Strength"].default_value = 14
            tour([(1.56, 0.05), (1.62, 0.07), (1.72, 0.045), (1.85, 0.004)], x, 2.02, fl, 1, 0, 24)
    ciel((0.10, 0.10, 0.13), (0.10, 0.09, 0.08), 0.35); face((-1.5, -11, 9), (0, 0.4, 1), 620)
    a = math.radians(PLONGE); o = camera((0, -20 * math.cos(a), CENTRE + 20 * math.sin(a)), (0, 0, CENTRE), 50); o.data.type = "ORTHO"; o.data.ortho_scale = LARGE
    s.render.film_transparent = mode != "fond"; return 0.45


def chambre():
    """La chambre du roi aujourd'hui, vue de la porte : 10,5 m sur 5,2 m, et le sarcophage au coin cassé contre le fond."""
    gr = granit_rose(); murs_granit(gr, -2.62, 2.62, 10.0, devant=-1); sol_granit(gr, -2.62, 2.62, -1, 10)
    for k in range(9): boite(-3.4, -1.2 + k * 1.28, 5.84, 3.4, 0.07 + k * 1.28, 7, gr, 0.01)
    o, creux = cuve(gr, True); o.location.y += 7.4; creux.location.y += 7.4
    # Le coin sud-est a été brisé par des chasseurs de souvenirs.
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=4, radius=0.40, location=(1.16, 7.40, 1.08)); b = bpy.context.object; tx = bpy.data.textures.new("n", "CLOUDS"); tx.noise_scale = 0.22; d = b.modifiers.new("d", "DISPLACE"); d.texture = tx; d.strength = 0.4; d.texture_coords = "GLOBAL"; b.hide_render = True
    k = o.modifiers.new("d", "BOOLEAN"); k.object = b; k.operation = "DIFFERENCE"; k.solver = "EXACT"
    # Au bas des murs, les bouches des deux conduits.
    noir = mat("noir", (0.01, 0.01, 0.01), bosse=0)
    for x in (-2.63, 2.61): boite(x, 5.2, 0.95, x + 0.02, 5.41, 1.16, noir, 0)
    lampe((-2.2, 1.0, 0.4), 60, (1, 0.72, 0.42), 0.2); lampe((2.2, 5.5, 0.35), 42, (1, 0.70, 0.40), 0.15); lampe((-1.9, 9.2, 0.35), 55, (1, 0.70, 0.40), 0.12); lampe((0.9, 4.6, 3.6), 70, (1, 0.80, 0.58), 0.5)
    ciel((0.05, 0.05, 0.06), (0.05, 0.05, 0.06), 0.35); camera((-0.9, -0.7, 1.7), (0.25, 7.6, 1.55), 24); return 0.75


def galerie():
    """La Grande Galerie depuis le bas : 2,06 m de large entre les murs, sept rangs en surplomb de 7,5 cm, banquettes et encoches."""
    p = mat("calcaire", (0.72, 0.58, 0.40), bosse=0.22, usure=0.35); sol = mat("sol", (0.58, 0.47, 0.34), bosse=0.25)
    L, H = 47.0, 8.6; ta = math.tan(PENTE)
    def pan(x0, x1, z0, z1, m=p, a=-3.0, b=L, blocs=1.9, d=0.0):
        # Un rang de longues pierres qui suivent la pente ; joints fins.
        y = a - d
        while y < b:
            q = min(y + blocs, b); g = 0.006
            v = [(x, yy, z + yy * ta) for z in (z0 + g, z1 - g) for yy in (y + g, q - g) for x in (x0, x1)]
            o = maille(v, [(0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)], m); k = o.modifiers.new("b", "BEVEL"); k.width = 0.01; k.segments = 1; y += blocs
    pan(-0.53, 0.53, -0.4, 0, sol)
    for s in (-1, 1):
        # Banquette, percée d'encoches régulières.
        pan(*sorted((s * 0.525, s * 1.6)), -0.4, 0.52, sol, blocs=1.65)
        pan(*sorted((s * 1.03, s * 2.0)), 0.52, 2.35, blocs=2.3)
        for r in range(7):
            x = 1.03 - 0.0725 * (r + 1); z = 2.35 + r * 0.8; pan(*sorted((s * x, s * 2.0)), z, z + 0.8, blocs=2.1, d=(r * 0.7) % 2)
        noir = mat("encoche", (0.10, 0.07, 0.045), bosse=0.1)
        y = 0.6
        while y < L - 1:
            z = 0.525 + (y + 0.25) * ta; boite(min(s * 0.80, s * 1.0), y, z - 0.02, max(s * 0.80, s * 1.0), y + 0.5, z + 0.006, noir, 0, (PENTE, 0, 0)); y += 1.66
    pan(-1.4, 1.4, H - 0.65, H, blocs=1.25)
    # Le mur du haut, et la porte basse de l'antichambre sur la grande marche.
    boite(-2, L, L * ta - 1, 2, L + 1, L * ta + H + 2, p, 0); boite(-1.05, L - 1.55, L * ta - 1.6, 1.05, L, L * ta + 0.15, sol, 0.03); boite(-0.52, L - 0.03, L * ta + 0.15, 0.52, L + 0.02, L * ta + 1.26, mat("noir", (0.02, 0.015, 0.01), bosse=0), 0)
    for k in range(9):
        y = 3.2 + k * 5.0; lampe(((-1 if k % 2 else 1) * 0.72, y, y * ta + 0.75), 34 + k * 5, (1, 0.68, 0.36), 0.05)
    for y in (1.5, 9, 18, 28): lampe((0, y, y * ta + 5.0), 90, (1, 0.80, 0.58), 0.5)
    ciel((0.05, 0.05, 0.06), (0.05, 0.05, 0.06), 0.3); camera((0.12, -1.2, 1.35 - 1.2 * ta), (0, 12, 12 * ta + 3.7), 20); return 0.6


# ---------------------------------------------------------------- l'entrée, face nord
def entree():
    """L'entrée d'origine, dégagée de son parement : deux rangs de chevrons géants, et le couloir bas."""
    p = mat("bloc", (0.62, 0.47, 0.29), bosse=1.0, usure=0.55, grain=5); fin = mat("chevron", (0.70, 0.56, 0.37), bosse=0.7, usure=0.5, grain=6)
    for r in range(-4, 13):
        z = r * 0.95; y = r * 0.95 / 1.27; x = -17
        while x < 17:
            l = random.uniform(1.2, 2.3); d = random.uniform(-0.25, 0.2)
            if not (abs(x + l / 2) < 3.6 and 0 <= r < 6): boite(x + 0.02, y + d, z, x + l - 0.02, y + 4, z + 0.94, p, random.uniform(0.04, 0.10), (random.uniform(-0.012, 0.012), 0, random.uniform(-0.025, 0.025)))
            x += l
    # Le fond de la niche et les montants.
    boite(-4.2, 4.3, -1, 4.2, 7, 8, p, 0); boite(-4.4, 0.9, -1, -2.6, 5, 2.1, fin, 0.05); boite(2.6, 0.9, -1, 4.4, 5, 2.1, fin, 0.05)
    a = math.radians(40)
    for haut, avant, ep in ((0.0, 1.5, 1.05), (1.35, 2.3, 1.05)):
        for s in (-1, 1):
            # Une dalle de deux mètres d'épaisseur, penchée ; les deux se rejoignent au milieu.
            L = 4.1; c, q = math.cos(a), math.sin(a); top = Vector((0, 0, 5.0 + haut)); d = Vector((s * c, 0, -q)); n = Vector((s * q, 0, c))
            v = [top + d * u + n * w + Vector((0, y, 0)) for y in (avant, 5) for w in (0, ep) for u in (0.0 if w == 0 else -ep * math.tan(a) * 0 , L)]
            for i in (0, 2, 4, 6): v[i].x = 0.012 * s; v[i].z = (top.z if i in (0, 4) else top.z + ep / c)
            o = maille(v, [(0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (1, 5, 7, 3), (0, 2, 6, 4)], fin); k = o.modifiers.new("b", "BEVEL"); k.width = 0.05; k.segments = 2
    # Linteau, porte du couloir : un mètre cinq de large, un mètre vingt de haut.
    noir = mat("noir", (0.012, 0.009, 0.006), bosse=0)
    for s in (-1, 1):
        for k in range(3): boite(min(s * 0.53, s * 2.6), 2.6, -0.2 + k * 0.8, max(s * 0.53, s * 2.6), 5, 0.58 + k * 0.8, fin, 0.03)
    boite(-1.9, 2.35, 1.35, 1.9, 5, 2.55, fin, 0.05); boite(-0.6, 3.2, 0, 0.6, 3.3, 1.4, noir, 0); boite(-2.6, 0.4, -0.5, 2.6, 5, 0.0, fin, 0.04)
    for k in range(40):
        x, r = random.uniform(-12, 12), random.uniform(0.08, 0.26); y = random.uniform(-3, 0.4); boite(x - r, y - r, y * 1.27 * 0 - 0.1, x + r, y + r, r, p, 0.03, (random.uniform(-0.4, 0.4), random.uniform(-0.4, 0.4), random.uniform(0, 3)))
    o = decoupe(os.path.join(os.environ["BIBLE"], "habitants", "ancien_2.png"), -1.75, 0.95, 0.0, 1.62, (0, -14), "h", 0.0)
    ciel((0.18, 0.38, 0.80), (0.86, 0.78, 0.62), 0.95); soleil((0.75, 0.42, -0.72), 5.2); camera((2.6, -11.5, 2.6), (0, 2, 3.5), 30); return -0.35


# ---------------------------------------------------------------- redécouverte
def lanterne(X, Y, Z):
    """La lanterne de Vyse et de Perring."""
    fer = mat("fer", (0.16, 0.13, 0.10), bosse=0.1, rugueux=0.5)
    boite(X - 0.09, Y - 0.09, Z, X + 0.09, Y + 0.09, Z + 0.03, fer, 0.004); boite(X - 0.09, Y - 0.09, Z + 0.27, X + 0.09, Y + 0.09, Z + 0.30, fer, 0.004); tour([(Z + 0.30, 0.07), (Z + 0.37, 0.02), (Z + 0.38, 0.02)], X, Y, fer, 1, 0, 32)
    for a in (-0.085, 0.085):
        for b in (-0.085, 0.085): boite(X + a - 0.006, Y + b - 0.006, Z, X + a + 0.006, Y + b + 0.006, Z + 0.28, fer, 0)
    fl = bpy.data.materials.new("fl"); fl.use_nodes = True; e = fl.node_tree.nodes["Principled BSDF"]; e.inputs["Emission Color"].default_value = (1, 0.6, 0.2, 1); e.inputs["Emission Strength"].default_value = 20
    tour([(Z + 0.06, 0.012), (Z + 0.10, 0.022), (Z + 0.17, 0.003)], X, Y, fl, 1, 0, 20)


def marques():
    """Une chambre de décharge : un mètre de haut à peine, murs bruts ; les signes rouges sont peints par le jeu."""
    p = mat("brut", (0.80, 0.69, 0.52), bosse=0.9, grain=5, usure=0.35); gr = granit_rose()
    x = -9
    while x < 9:
        l = 2.0 + (int(x * 7) % 5) * 0.22; boite(x + 0.012, 0, 0, x + l - 0.012, 1, 2.0, p, 0.035); x += l
    for k in range(-7, 8): boite(k * 1.35 + 0.02, -6, -0.6 + (k * 5 % 3) * 0.05, k * 1.35 + 1.33, 0.2, 0.02 + (k * 7 % 4) * 0.045, gr, 0.07)
    for k in range(-5, 6): boite(k * 1.7 + 0.02, -6, 1.95, k * 1.7 + 1.68, 0.2, 2.8, gr, 0.05)
    ciel((0.09, 0.08, 0.07), (0.09, 0.08, 0.07), 0.3)
    X, Y, Z = 1.55, -0.75, 0.16; lanterne(X, Y, Z)
    lampe((X, Y, Z + 0.42), 46, (1, 0.68, 0.36), 0.04); lampe((-2.4, -2.8, 1.5), 34, (1, 0.80, 0.58), 0.5); camera((0.1, -3.9, 1.05), (0, 0, 1.0), 27); return 0.75


def pyramide(x, y, base, haut, m, z=0, pointe=1.0, degres=0):
    """Pyramide lisse, ou en gradins rongés par le temps."""
    if not degres:
        # Le pied descend un peu sous le sable, pour ne jamais flotter au-dessus d'un creux.
        r = base / 2 * (1 + 14 / haut); z -= 14; haut += 14; return maille([(x - r, y - r, z), (x + r, y - r, z), (x + r, y + r, z), (x - r, y + r, z), (x, y, z + haut)], [(0, 1, 4), (1, 2, 4), (2, 3, 4), (3, 0, 4)], m)
    v, f = [], []
    for k in range(degres):
        r, h0, h1 = base / 2 * (1 - k / degres), haut * k / degres, haut * (k + 1) / degres
        if h0 > haut * pointe: break
        i = len(v); n = 40
        for h in (h0, h1):
            for c in range(4):
                for u in range(n):
                    a = -1 + 2 * u / n; X, Y = ((a, -1), (1, a), (-a, 1), (-1, -a))[c]; e = random.gauss(0, 0.45) - (1.2 * random.random() if abs(a) > 0.96 else 0)
                    v.append((x + X * (r + e), y + Y * (r + e), z + h))
        m4 = 4 * n
        for u in range(m4): f.append((i + u, i + (u + 1) % m4, i + m4 + (u + 1) % m4, i + m4 + u))
        f.append(tuple(i + m4 + u for u in range(m4)))
    return maille(v, f, m)


def petrie():
    """Décembre 1880 : le théodolite de Petrie devant la pyramide, au lever du jour."""
    r = mat("pyr", (0.70, 0.55, 0.37), (2.4, 1.1), bosse=1.0); pyramide(0, 0, 228, 146.6, r, pointe=0.945, degres=130)
    bois = mat("bois", (0.36, 0.20, 0.09), bosse=0.2, grain=20, rugueux=0.5); lai = mat("laiton", (0.72, 0.48, 0.17), bosse=0.02, rugueux=0.28, usure=0.1); lai.node_tree.nodes["Principled BSDF"].inputs["Metallic"].default_value = 0.9
    noir = mat("noir", (0.03, 0.025, 0.02), bosse=0.02, rugueux=0.4)
    cam = Vector((-96, -262, 1.42)); vers = Vector((-14, 0, 42)); d = (vers - cam); d.z = 0; d.normalize(); c = Vector((d.y, -d.x, 0)); O = cam + d * 2.7 + c * 0.72; O.z = 0.05
    def tige(a, b, q, m):
        a, b = Vector(a), Vector(b); bpy.ops.mesh.primitive_cylinder_add(vertices=32, radius=q, depth=(b - a).length, location=(a + b) / 2); o = bpy.context.object; o.rotation_euler = (b - a).to_track_quat("Z", "Y").to_euler(); o.data.materials.append(m); lisse(o)
    H = 1.32
    for k in range(3):
        a = k / 3 * math.tau + 0.5; f = O + Vector((math.cos(a) * 0.52, math.sin(a) * 0.52, 0))
        for e in (-0.035, 0.035): tige(f, O + Vector((math.cos(a) * 0.07 - math.sin(a) * e, math.sin(a) * 0.07 + math.cos(a) * e, H)), 0.014, bois)
    def pose(z0, z1, q, m): tige(O + Vector((0, 0, z0)), O + Vector((0, 0, z1)), q, m)
    pose(H, H + 0.03, 0.09, bois); pose(H + 0.03, H + 0.07, 0.03, lai); pose(H + 0.07, H + 0.095, 0.115, lai); pose(H + 0.095, H + 0.105, 0.10, noir); pose(H + 0.105, H + 0.14, 0.05, lai)
    axe = (Vector((0, 0, 70)) - O).normalized(); T = O + Vector((0, 0, H + 0.30)); cote = Vector((axe.y, -axe.x, 0)).normalized()
    for s in (-1, 1): tige(O + cote * s * 0.075 + Vector((0, 0, H + 0.11)), T + cote * s * 0.075, 0.011, lai)
    tige(T - cote * 0.10, T + cote * 0.10, 0.012, lai); tige(T + cote * 0.085, T + cote * 0.095, 0.085, lai)
    tige(T - axe * 0.17, T + axe * 0.15, 0.021, lai); tige(T + axe * 0.15, T + axe * 0.20, 0.028, lai); tige(T - axe * 0.21, T - axe * 0.17, 0.014, noir)
    # Sa caisse et son carnet.
    B = O - c * 1.45 + d * 0.6; boite(B.x - 0.28, B.y - 0.2, 0.0, B.x + 0.28, B.y + 0.2, 0.32, bois, 0.012, (0, 0, 0.5)); boite(B.x - 0.12, B.y - 0.09, 0.32, B.x + 0.12, B.y + 0.09, 0.345, mat("carnet", (0.80, 0.72, 0.55), bosse=0.05), 0.003, (0, 0, 0.9))
    for k in range(170):
        q = random.uniform(0.4, 1.8); x, y = random.uniform(-130, 130), -117 - abs(random.gauss(0, 9)); boite(x - q, y - q, -0.3, x + q, y + q, q * 1.2, r, 0.12, (random.uniform(-0.4, 0.4), random.uniform(-0.4, 0.4), random.uniform(0, 3)))
    terrain(1400, SABLE(), 2.0, 0.02, 3.6, lambda x, y: -1.4); terrain(44, SABLE(), 0.10, 0.4, 0.12, lambda x, y: 0.0, (cam.x + d.x * 14, cam.y + d.y * 14))
    ciel((0.20, 0.32, 0.62), (1.0, 0.72, 0.46), 0.9); soleil((-0.86, 0.36, -0.30), 4.6, (1, 0.74, 0.48)); camera(cam, vers, 26); return 0.0


def bateau(L=43.4, B=5.7, planches=11):
    """La barque de Khéops : coque de cèdre cousue, proue et poupe en papyrus, cabine, dix grandes rames. Posée sur l'axe des x."""
    bois = mat("cedre", (0.50, 0.29, 0.14), bosse=0.35, grain=11, usure=0.35); clair = mat("cedre2", (0.62, 0.39, 0.20), bosse=0.3, grain=12, usure=0.3); corde = mat("corde", (0.60, 0.46, 0.27), bosse=0.6, grain=60)
    n = 150; v, f = [], []
    def quille(u):  # hauteur du fond, u de -1 (poupe) à 1 (proue)
        a = abs(u); return 0.25 + 5.6 * max(0, (a - 0.42) / 0.58) ** 2.3 * (1.0 if u > 0 else 1.12)
    def bord(u): a = abs(u); return max(0.10, B / 2 * (1 - a ** 2.6) ** 0.8)
    def lisse_haute(u): a = abs(u); return quille(u) + 1.78 * (1 - a ** 3.2) + 0.12
    for k in range(planches):
        # Chaque virure est une nappe à part : les joints se voient.
        i0 = len(v); s0, s1 = -1 + 2 * k / planches, -1 + 2 * (k + 1) / planches
        for i in range(n + 1):
            u = -1 + 2 * i / n; x = u * L / 2 * (0.97 if abs(u) > 0.9 else 1)
            for s in (s0 + 0.008, s1 - 0.008):
                y = bord(u) * math.sin(s * math.pi / 2 * 0.98); z = quille(u) + (lisse_haute(u) - quille(u)) * (abs(s) ** 2.1); v.append((x, y, z))
        for i in range(n): f.append((i0 + i * 2, i0 + i * 2 + 1, i0 + i * 2 + 3, i0 + i * 2 + 2))
    o = maille(v, f, bois, True); k = o.modifiers.new("s", "SOLIDIFY"); k.thickness = 0.13; k = o.modifiers.new("b", "BEVEL"); k.width = 0.02
    def tube(pts, q, m):
        c = bpy.data.curves.new("c", "CURVE"); c.dimensions = "3D"; c.bevel_depth = q; c.bevel_resolution = 4; sp = c.splines.new("NURBS"); sp.points.add(len(pts) - 1); sp.use_endpoint_u = True
        for a, b in zip(sp.points, pts): a.co = (*b, 1)
        c.materials.append(m); bpy.context.collection.objects.link(bpy.data.objects.new("c", c))
    for s in (-1, 1): tube([(u * L / 2, s * bord(u), lisse_haute(u) + 0.03) for u in [k / 20 for k in range(-19, 20)]], 0.075, clair)
    # Proue droite comme une tige de papyrus, poupe recourbée vers l'intérieur.
    zp, zq = quille(0.95), quille(-0.95)
    tour([(0, 0.17), (1.9, 0.14), (2.1, 0.17), (2.35, 0.26), (2.5, 0.28)], 0, 0, clair, 12, 0.12, 120); p = bpy.context.collection.objects[-1]; p.location = (L / 2 * 0.955, 0, zp + 0.3); p.rotation_euler = (0, 0.12, 0)
    tube([(-L / 2 * 0.95, 0, zq + 0.2), (-L / 2 * 0.985, 0, zq + 1.4), (-L / 2 * 0.95, 0, zq + 2.5), (-L / 2 * 0.90, 0, zq + 2.8)], 0.17, clair)
    for u in (0.90, 0.93, -0.90, -0.93):
        for q in range(3): bpy.ops.mesh.primitive_torus_add(major_radius=0.25, minor_radius=0.03, location=(u * L / 2 + q * 0.07, 0, quille(u) + 0.35), rotation=(0, math.pi / 2 - 0.9 * (1 if u > 0 else -1), 0)); bpy.context.object.data.materials.append(corde)
    # Pont, cabine de neuf mètres à la poupe, dais à l'avant.
    for k in range(60):
        x = -13.5 + k * 0.45; u = x / (L / 2); w = bord(u) * 0.93; boite(x + 0.01, -w, lisse_haute(u) - 0.17, x + 0.44, w, lisse_haute(u) - 0.10, clair, 0.006)
    z = lisse_haute(-0.15) - 0.1
    for s in (-1, 1):
        for k in range(12): boite(-8.4 + k * 0.75, s * 1.95 - 0.04, z, -7.68 + k * 0.75, s * 1.95 + 0.04, z + 2.3, bois if k % 2 else clair, 0.008)
        for k in range(13): rondin(z, z + 2.75, s * 2.35, 0, 0.05, clair) if False else boite(-8.5 + k * 0.76, s * 2.32 - 0.05, z, -8.4 + k * 0.76, s * 2.32 + 0.05, z + 2.6, clair, 0.02)
    boite(-8.45, -1.95, z, -8.37, 1.95, z + 2.3, bois, 0.01); boite(0.6, -1.95, z, 0.68, 1.95, z + 2.3, bois, 0.01); boite(-8.8, -2.5, z + 2.55, 1.0, 2.5, z + 2.68, clair, 0.02)
    for x in (11.0, 13.2):
        for s in (-1, 1): boite(x - 0.05, s * 0.8 - 0.05, lisse_haute(x / (L / 2)) - 0.1, x + 0.05, s * 0.8 + 0.05, lisse_haute(x / (L / 2)) + 1.9, clair, 0.02)
    boite(10.8, -0.95, lisse_haute(0.56) + 1.75, 13.4, 0.95, lisse_haute(0.56) + 1.85, clair, 0.02)
    for k in range(5):
        for s in (-1, 1):
            x = 3.0 + k * 1.75; w = bord(x / (L / 2)); h = lisse_haute(x / (L / 2)); a, b = Vector((x, s * (w - 0.5), h + 0.6)), Vector((x - 1.6, s * (w + 3.6), h - 1.9)); e = (b - a).normalized()
            for g0, g1, q in ((0, 1, 0.05), (0.72, 1.12, 0.13)):
                p0, p1 = a + (b - a) * g0, a + (b - a) * g1; bpy.ops.mesh.primitive_cylinder_add(vertices=20, radius=q, depth=(p1 - p0).length, location=(p0 + p1) / 2); o = bpy.context.object; o.rotation_euler = e.to_track_quat("Z", "Y").to_euler(); o.scale = (1, 0.35 if q > 0.1 else 1, 1); o.data.materials.append(clair); lisse(o)


def barque_b():
    """La barque remontée, exposée sur ses supports."""
    bateau(); g = mat("salle", (0.16, 0.13, 0.11), bosse=0.05); sol = mat("sol", (0.20, 0.16, 0.13), bosse=0.02, rugueux=0.6); fer = mat("fer", (0.08, 0.07, 0.07), bosse=0, rugueux=0.4)
    boite(-90, -60, -2.4, 60, 60, -2.2, sol, 0); boite(-90, 26, -2.4, 60, 27, 60, g, 0)
    for k in range(-5, 6): boite(k * 3 - 0.06, -0.5, -2.2, k * 3 + 0.06, 0.5, 0.35 + max(0, (abs(k * 3 / 21.7) - 0.42) / 0.58) ** 2.3 * 5.6, fer, 0)
    ciel((0.10, 0.11, 0.14), (0.10, 0.10, 0.11), 0.5)
    for x, w in ((-16, 2600), (0, 3400), (16, 2600)): face((x, -15, 17), (x * 0.8, 0, 1.5), w, 6, (1, 0.86, 0.68))
    face((0, 14, 16), (0, 0, 3), 1800, 8, (0.75, 0.85, 1)); face((0, -6, 26), (0, 26, 6), 900, 10, (1, 0.8, 0.6)); camera((24, -40, 8.5), (0.9, 0, 2.6), 33); return 0.3


def barque_a():
    """La fosse de 1954 : trente et un mètres de long, les planches rangées en couches, et le premier rayon de soleil."""
    roc = mat("roc", (0.74, 0.60, 0.41), bosse=0.9, grain=4, usure=0.4); dalle = mat("dalle", (0.82, 0.71, 0.53), bosse=0.5); bois = [mat(f"c{k}", c, bosse=0.35, grain=11, usure=0.4) for k, c in enumerate(((0.44, 0.26, 0.13), (0.52, 0.32, 0.17), (0.38, 0.22, 0.12)))]; corde = mat("corde", (0.60, 0.46, 0.27), bosse=0.8, grain=60)
    W, D, L = 2.6, 3.5, 31
    boite(-9, -4, -D - 1, 9, L, -D, roc, 0); boite(-12, -6, -D, -W / 2, L, 0, roc, 0.05); boite(W / 2, -6, -D, 12, L, 0, roc, 0.05); boite(-12, L, -D, 12, L + 4, 0, roc, 0); boite(-12, -9, -D, 12, -4, 0, roc, 0.05)
    # Treize couches de bois.
    for r in range(8):
        x = -W / 2 + 0.08; z = -D + 0.02 + r * 0.17
        while x < W / 2 - 0.2:
            w = random.uniform(0.16, 0.42); y = random.uniform(-3.2, 0.5)
            while y < L - 2:
                l = random.uniform(3.5, 11); boite(x, y, z, min(x + w, W / 2 - 0.04), min(y + l, L - 0.4), z + random.uniform(0.09, 0.15), random.choice(bois), 0.02, (random.uniform(-0.004, 0.004), random.uniform(-0.03, 0.03), random.uniform(-0.012, 0.012))); y += l + random.uniform(0.05, 0.6)
            x += w + 0.02
    # Des rames posées en travers, des rouleaux de cordes.
    for k in range(4): o = boite(-0.05 + k * 0.3 - 0.6, 1.0, -D + 1.5, 0.03 + k * 0.3 - 0.6, 8.5, -D + 1.58, bois[1], 0.03, (0, 0, random.uniform(-0.05, 0.05)))
    for x, y in ((0.75, 2.2), (-0.7, 5.6), (0.55, 9.5)):
        for q in range(7): bpy.ops.mesh.primitive_torus_add(major_radius=0.24 - q % 3 * 0.03, minor_radius=0.022, location=(x + random.uniform(-0.02, 0.02), y, -D + 1.44 + q * 0.035), rotation=(random.uniform(-0.1, 0.1), random.uniform(-0.1, 0.1), 0)); bpy.context.object.data.materials.append(corde)
    # Les dalles de couverture encore en place au fond.
    y = 13.0
    while y < L: boite(-2.4, y + 0.02, 0.0, 2.4, y + 0.83, 1.7, dalle, 0.04); y += 0.85
    for x, a in ((-4.6, 0.25), (4.9, -0.2)): boite(x - 0.45, 1, 0, x + 0.45, 5.6, 1.6, dalle, 0.05, (0, 0, a))
    terrain(80, SABLE(), 0.25, 0.3, 0.3, lambda x, y: -30 if abs(x) < 10 and -7 < y < 40 else -0.2)
    ciel((0.18, 0.38, 0.80), (0.86, 0.78, 0.62), 0.55); soleil((0.32, 0.40, -0.86), 6.5); face((0, 4, 3), (0, 9, -3), 60, 2, (1, 0.9, 0.75)); camera((0.35, -5.2, 2.1), (0, 5.4, -2.3), 26); return -0.1


def papyrus_a():
    """Ouadi el-Jarf, au bord de la mer Rouge : les galeries creusées dans la colline, où les papyrus attendaient."""
    roc = mat("roc", (0.66, 0.50, 0.33), bosse=1.0, grain=2.4, usure=0.5); bloc = mat("bloc", (0.74, 0.60, 0.42), bosse=0.7); noir = mat("noir", (0.015, 0.012, 0.01), bosse=0)
    def colline(x, y):
        a = max(0, (y - 1.5)); return (min(a * 1.15, 6.2 + 1.2 * math.sin(x * 0.23)) if y > 1.5 else 0) + 0.10
    terrain(90, roc, 0.75, 0.42, 0.26, colline, (0, 24)); terrain(120, SABLE(), 0.20, 0.3, 0.32, lambda x, y: -0.02 if y < 4 else -3, (0, -12))
    for k, x in enumerate((-11.5, -5.6, 0.4, 6.6, 12.8)):
        boite(x - 1.5, 1.2, -0.2, x - 0.62, 4.2, 2.0, roc, 0.16, (0, 0.05, 0)); boite(x + 0.62, 1.2, -0.2, x + 1.5, 4.2, 2.0, roc, 0.16, (0, -0.05, 0)); boite(x - 1.6, 1.0, 1.55, x + 1.6, 4.4, 2.35, roc, 0.10, (0, 0.03 * (k - 2), 0)); boite(x - 0.8, 2.6, 0, x + 0.8, 2.7, 1.9, noir, 0)
        for s in (-1, 1): boite(x + s * 1.35 - 0.5, -0.6, 0, x + s * 1.35 + 0.5, 0.95, 0.75, bloc, 0.06, (0, 0, 0.12 * s))
        if k in (1, 3): boite(x - 0.7, -1.6, 0.0, x + 0.9, -0.5, 1.0, bloc, 0.07, (0.05, 0.12, 0.35))
    for k in range(90):
        q = random.uniform(0.06, 0.34); x, y = random.uniform(-19, 19), random.uniform(-7, 1); boite(x - q, y - q, 0, x + q, y + q, q, bloc, 0.03, (random.uniform(-0.4, 0.4), random.uniform(-0.4, 0.4), random.uniform(0, 3)))
    bois = mat("bois", (0.45, 0.28, 0.14), bosse=0.3, grain=16)
    ciel((0.16, 0.36, 0.80), (0.86, 0.80, 0.68), 0.9); soleil((-0.70, 0.55, -0.62), 5.6); camera((-6.5, -11.5, 2.4), (1.4, 3, 2.5), 26); return -0.2


def suite():
    """Gizeh, une vie d'homme plus tard : Khéops, Khéphren et Mykérinos à leur vraie place, vues du sud-est."""
    c = mat("pyr", (0.90, 0.80, 0.64), (3.2, 1.2), bosse=0.15, usure=0.10); rouge = mat("granit", (0.52, 0.27, 0.20), (2.4, 1.1), bosse=0.4); brun = mat("reines", (0.80, 0.67, 0.48), (2.4, 1.0), bosse=0.4)
    pyramide(0, 0, 230.3, 146.6, c); pyramide(-334, -354, 215.3, 143.5, c, 10); pyramide(-573, -738, 104, 65, c, 10); pyramide(-573, -738, 104.8, 65.5, rouge, 9.6)
    o = bpy.context.collection.objects[-1]; k = o.modifiers.new("c", "BOOLEAN"); q = boite(-700, -900, 27, -400, -600, 200, rouge, 0); q.hide_render = True; k.object = q; k.solver = "EXACT"
    for y in (62, 8, -45): pyramide(168, y, 47, 30, brun)
    for x in (-608, -573, -538): pyramide(x, -838, 40, 27, brun, 8, degres=0)
    # Les temples hauts, au pied des faces est, et les chaussées vers la vallée.
    for x, y, a in ((140, 0, 40), (-200, -354, 60), (-496, -738, 40)): boite(x - 22, y - a / 2, -2, x + 22, y + a / 2, 16, c, 0.3)
    for x, y in ((-160, -354), (-470, -738)): boite(x, y - 4, -12, x + 620, y + 4, 2, c, 0.2, (0, 0.03, -0.12))
    terrain(3600, SABLE((2.3, 1.95, 1.45)), 7, 0.004, 9, lambda x, y: -5 if x < 60 else -5 - min(26, (x - 60) * 0.03), (-200, -200))
    ciel((0.08, 0.20, 0.55), (1.0, 0.62, 0.34), 0.7); soleil((-0.22, 0.86, -0.42), 6, (1, 0.74, 0.48), 1.2); camera((620, -1560, 62), (-290, -340, 84), 45); return 0.0


def vignette(quoi):
    """Petites images du carnet, sur fond transparent."""
    if quoi == "pyramidion":
        c = mat("calc", (0.86, 0.79, 0.66), bosse=0.35, usure=0.25); r = 0.78; maille([(-r, -r, 0.22), (r, -r, 0.22), (r, r, 0.22), (-r, r, 0.22), (0, 0, 0.22 + r * 1.27), (-r, -r, 0), (r, -r, 0), (r, r, 0), (-r, r, 0)], [(0, 1, 4), (1, 2, 4), (2, 3, 4), (3, 0, 4), (5, 6, 1, 0), (6, 7, 2, 1), (7, 8, 3, 2), (8, 5, 0, 3)], c)
        cam, vise, foc = (2.6, -4.6, 2.3), (0, 0, 0.5), 50
    elif quoi == "cuve":
        o, creux = cuve(granit_rose()); bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=4, radius=0.36, location=(1.16, 0.02, 1.08)); b = bpy.context.object; tx = bpy.data.textures.new("n", "CLOUDS"); tx.noise_scale = 0.22; d = b.modifiers.new("d", "DISPLACE"); d.texture = tx; d.strength = 0.4; b.hide_render = True
        k = o.modifiers.new("d", "BOOLEAN"); k.object = b; k.operation = "DIFFERENCE"; k.solver = "EXACT"; cam, vise, foc = (2.9, -4.4, 3.4), (0, 0.45, 0.45), 58
    elif quoi == "barque": bateau(); cam, vise, foc = (24, -40, 12), (0.9, 0, 2.6), 31
    else: lanterne(0, 0, 0); cam, vise, foc = (0.5, -1.1, 0.55), (0, 0, 0.18), 44
    ciel((0.5, 0.55, 0.65), (0.6, 0.55, 0.48), 0.9); soleil((0.45, 0.75, -0.75), 3.6); camera(cam, vise, foc); bpy.context.scene.render.film_transparent = True; return 0.0


SCENES = {**{"sarcophage_" + m: (lambda m=m: sarcophage(m)) for m in ("fond", "corps", "devant", "couvercle")}, "chambre": chambre, "galerie": galerie, "entree": entree, "marques": marques, "petrie": petrie,
          "barque_a": barque_a, "barque_b": barque_b, "papyrus_a": papyrus_a, "suite": suite, **{"carnet_" + v: (lambda v=v: vignette(v)) for v in ("pyramidion", "cuve", "barque", "lanterne")}}

if __name__ == "__main__":
    nom, sortie = sys.argv[1:3]; large = int(sys.argv[3]) if len(sys.argv) > 3 else 1920; ech = int(sys.argv[4]) if len(sys.argv) > 4 else 96
    t.vide(); expo = SCENES[nom](); t.rendre(sortie, large, ech, expo)
