"""Tableaux du récit de la pyramide rhomboïdale, calculés avec Blender. Mêmes outils et mêmes textures que tableaux3d.py.
Usage : python3 tableaux_rhomboidale.py SCENE SORTIE.png [largeur] [échantillons]   (TEXTURES=textures, BIBLE=decoupes/bible du dépôt privé)
"""
import bpy, math, os, random, sys
from mathutils import Vector
import tableaux3d as t
import tableaux_kheops as kh
from tableaux3d import mat, boite, decoupe, camera, soleil, lampe, ciel, terrain, tour, rondin, SABLE
from tableaux_kheops import maille, face, lanterne, cuve, PLONGE, LARGE, CENTRE
random.seed(12)
ARIDE = (0.78, 0.64, 0.45)


def cedre(c=(0.47, 0.26, 0.125)): return mat("cedre", c, bosse=0.8, grain=13, usure=0.5)


def flamme(x, y, z, force=14):
    fl = bpy.data.materials.new("fl"); fl.use_nodes = True; e = fl.node_tree.nodes["Principled BSDF"]; e.inputs["Emission Color"].default_value = (1, 0.5, 0.14, 1); e.inputs["Emission Strength"].default_value = force
    tour([(z, 0.05), (z + 0.06, 0.07), (z + 0.16, 0.045), (z + 0.29, 0.004)], x, y, fl, 1, 0, 24)


# ---------------------------------------------------------------- les chambres à encorbellement
def voute(lx, ly, droit, pas, rangs, avance, m, porte=None, fond=1.1, manque=0):
    """Quatre murs droits, puis des rangs qui avancent de tous côtés. « porte » : (x0, x1, z0, z1) dans le mur du fond (y = ly)."""
    j = 0.006; hauteurs = [(droit * k / 4, droit * (k + 1) / 4, 0) for k in range(4)] + [(droit + pas * k, droit + pas * (k + 1), k + 1) for k in range(rangs)]
    for r, (z0, z1, c) in enumerate(hauteurs):
        a = avance * c; x0, x1, y0, y1 = min(-0.15, -lx / 2 + a), max(0.15, lx / 2 - a), min(ly / 2 - 0.5, a), max(ly / 2 + 0.5, ly - a)
        def rang(de, vers, poser, graine):
            u = de - (r % 2) * 0.7; n = 0
            while u < vers:
                l = 1.25 + (n * 37 + r * 53 + graine) % 7 * 0.14; p, q = max(u, de), min(u + l, vers); u += l; n += 1
                if q - p > 0.05: poser(p + j / 2, q - j / 2, ((n * 29 + r * 17 + graine) % 5) * 0.006)
        def nord(p, q, e):
            # Le mur du fond laisse passer la porte.
            if porte and z0 < porte[3] - 0.01 and z1 > porte[2] + 0.01 and q > porte[0] and p < porte[1]:
                if p < porte[0] - 0.05: boite(p, y1 + e, z0 + j / 2, porte[0], y1 + fond, z1 - j / 2, m, 0.014)
                if q > porte[1] + 0.05: boite(porte[1], y1 + e, z0 + j / 2, q, y1 + fond, z1 - j / 2, m, 0.014)
                if z1 > porte[3]: boite(max(p, porte[0]), y1 + e, porte[3], min(q, porte[1]), y1 + fond, z1 - j / 2, m, 0.014)
                if z0 < porte[2]: boite(max(p, porte[0]), y1 + e, z0 + j / 2, min(q, porte[1]), y1 + fond, porte[2], m, 0.014)
                return
            boite(p, y1 + e, z0 + j / 2, q, y1 + fond, z1 - j / 2, m, 0.014)
        rang(x0 - fond, x1 + fond, nord, 0)
        rang(x0 - fond, x1 + fond, lambda p, q, e: boite(p, y0 - fond, z0 + j / 2, q, y0 - e, z1 - j / 2, m, 0.014), 3)
        rang(y0, y1, lambda p, q, e: boite(x0 - fond, p, z0 + j / 2, x0 - e, q, z1 - j / 2, m, 0.014), 1)
        rang(y0, y1, lambda p, q, e: boite(x1 + e, p, z0 + j / 2, x1 + fond, q, z1 - j / 2, m, 0.014), 2)
    if porte: boite(porte[0] - 0.5, ly + fond + 0.02, porte[2] - 0.5, porte[1] + 0.5, ly + fond + 0.4, porte[3] + 0.5, mat("noir", (0.012, 0.009, 0.006), bosse=0), 0)
    haut = hauteurs[-1][1]; boite(-lx, -1, haut, lx, ly + 1, haut + 1, m, 0)
    return haut


def dallage(m, x0, x1, y0, y1, z=0):
    y = y0; r = 0
    while y < y1:
        x = x0 - (r % 2) * 0.6
        while x < x1: boite(max(x, x0) + 0.004, y + 0.004, z - 0.4, min(x + 1.35, x1) - 0.004, min(y + 0.98, y1) - 0.004, z - 0.01 * ((r * 7 + int(x * 3)) % 3), m, 0.012); x += 1.35
        y += 0.98; r += 1


def chambre_basse():
    """La chambre basse : 6,30 m sur 4,96 m, 17,20 m de haut, les rangs avancent des quatre côtés. Vue du sol, vers le haut."""
    p = mat("calcaire", ARIDE, bosse=0.45, usure=0.34, grain=7); voute(4.96, 6.30, 5.6, 0.83, 14, 0.158, p, (-0.55, 0.55, 5.6, 7.2)); dallage(p, -2.6, 2.6, 0, 6.4)
    for x, y, z, w in ((-1.9, 0.6, 0.35, 90), (2.0, 5.5, 0.35, 110), (-1.6, 5.2, 5.3, 80), (1.2, 1.5, 9.0, 70), (0.0, 3.3, 13.5, 40)): lampe((x, y, z), w, (1, 0.78, 0.54), 0.2)
    ciel((0.05, 0.05, 0.06), (0.05, 0.05, 0.06), 0.3); camera((0.35, 0.35, 1.5), (-0.05, 4.7, 7.4), 14.5); return 0.75


def chambre_haute():
    """La chambre haute : 5,26 m sur 7,97 m, 16,50 m de haut ; les troncs de cèdre sont coincés entre les deux longs murs, des traces de plâtre dans les fentes."""
    p = mat("calcaire", (0.80, 0.63, 0.43), bosse=0.6, usure=0.38, grain=6); c = cedre((0.27, 0.165, 0.10)); pl = mat("platre", (0.93, 0.88, 0.78), bosse=0.35, usure=0.12)
    voute(5.26, 7.97, 4.4, 0.86, 14, 0.168, p, (0.6, 1.45, 0.9, 2.15)); dallage(p, -2.7, 2.7, 0, 8.1)
    def tronc(y, z, r, bosse=0):
        # Un tronc brut, un peu tordu, plus mince à un bout.
        pts = []; n = 26; k0 = random.uniform(0, 6)
        for i in range(n + 1): u = i / n; pts.append((-2.66 + 5.32 * u, y + 0.045 * math.sin(u * 4 + k0), z + 0.03 * math.sin(u * 6 + k0), r * (1.08 - 0.22 * u) * (1 + 0.035 * math.sin(u * 23 + k0))))
        v, f = [], []; m = 28
        for x, yy, zz, q in pts:
            for i in range(m): a = i / m * math.tau; e = q * (1 + 0.03 * math.sin(a * 5 + k0) + 0.018 * math.sin(a * 11 + x * 3)); v.append((x, yy + e * math.cos(a), zz + e * math.sin(a)))
        for i in range(n):
            for q in range(m): f.append((i * m + q, i * m + (q + 1) % m, (i + 1) * m + (q + 1) % m, (i + 1) * m + q))
        maille(v, f, c, True)
    for y, z, r in ((3.3, 2.75, 0.16), (3.75, 2.82, 0.15), (4.3, 2.72, 0.17), (5.6, 3.55, 0.15), (6.1, 3.5, 0.16), (6.75, 1.05, 0.15), (7.25, 1.1, 0.14)): tronc(y, z, r)
    for x in (-2.45, 2.45): boite(x - 0.12, 3.6, 0.0, x + 0.12, 3.85, 2.66, c, 0.03)
    # Les fentes, et le plâtre dont on les a bouchées.
    noir = mat("fente", (0.05, 0.03, 0.02), bosse=0)
    for x0, z0, y0, s in ((-2.63, 0.2, 5.1, 1), (2.63, 0.5, 6.4, -1)):
        def y(z): return y0 + 0.16 * math.sin(z * 2.3) + 0.05 * math.sin(z * 9)
        for m, demi, d in ((pl, 0.055, 0.004), (noir, 0.009, 0.007)):
            v = []; f = []; n = 60
            for q in range(n + 1): z = z0 + q * 0.066; e = demi * (0.7 + 0.3 * math.sin(q * 1.7) * math.sin(q * 0.6)); v += [(x0 + s * d, y(z) - e, z), (x0 + s * d, y(z) + e, z)]
            for q in range(n): f.append((q * 2, q * 2 + 1, q * 2 + 3, q * 2 + 2))
            maille(v, f, m)
    lampe((-2.1, 1.4, 0.35), 95, (1, 0.78, 0.54), 0.15); lampe((2.0, 5.3, 0.3), 110, (1, 0.76, 0.52), 0.12); lampe((-1.9, 7.3, 0.35), 60, (1, 0.76, 0.52), 0.1); lampe((0.4, 3.0, 7.5), 90, (1, 0.78, 0.55), 0.4)
    ciel((0.05, 0.05, 0.06), (0.05, 0.05, 0.06), 0.3); camera((-0.9, 0.35, 1.55), (0.35, 6.2, 3.1), 17); return 0.8


# ---------------------------------------------------------------- la mise au tombeau, dans la pyramide rouge
def rouge():
    """La troisième chambre de la pyramide rouge : 8,35 m sur 4,18 m, quinze mètres de haut ; onze rangs, sur les deux longs côtés."""
    p = mat("calcaire", (0.80, 0.62, 0.43), bosse=0.35, usure=0.30, grain=7); j = 0.006
    def mur(s, x, z0, z1, r):
        y = -1.0 - (r % 2) * 0.8; n = 0
        while y < 8.6: l = 1.5 + (n * 37 + r * 53) % 7 * 0.16; boite(*(lambda a, b: (a, y + j / 2, z0 + j / 2, b, y + l - j / 2, z1 - j / 2))(*sorted((s * x, s * 3.4))), p, 0.012); y += l; n += 1
    for r in range(4):
        for s in (-1, 1): mur(s, 2.09, r * 1.0, (r + 1) * 1.0, r)
    for r in range(11):
        for s in (-1, 1): mur(s, 2.09 - 0.165 * (r + 1), 4 + r, 5 + r, r + 4)
    for r in range(15): 
        x = -3 - (r % 2) * 0.7
        while x < 3: boite(x + 0.003, 8.35, r + 0.003, x + 1.45, 9.4, r + 0.997, p, 0.012); x += 1.453
    boite(-3, -2, 15, 3, 10, 16, p, 0); dallage(p, -2.1, 2.1, -1, 8.4); c = cedre(); o, creux = cuve(c)
    for q in (o, creux): q.location = (q.location.x, q.location.y + 5.0, q.location.z)
    for x in (-1.75, 1.75): boite(x - 0.02, 6.9, 1.0, x + 0.02, 6.94, 1.45, c, 0.004); boite(min(x, x * 1.2), 6.9, 1.12, max(x, x * 1.2), 6.94, 1.17, c, 0.004); tour([(1.45, 0.03), (1.5, 0.10), (1.56, 0.12)], x, 6.92, mat("terre", (0.5, 0.28, 0.16)), 1, 0, 40); flamme(x, 6.92, 1.56); lampe((x, 6.7, 1.95), 70, (1, 0.60, 0.27), 0.08)
    lampe((0, 2.0, 5.5), 120, (1, 0.80, 0.58), 0.4); lampe((0, 4.0, 11), 90, (1, 0.80, 0.58), 0.4)
    ciel((0.05, 0.05, 0.06), (0.05, 0.05, 0.06), 0.3); camera((0.2, -0.8, 1.5), (0, 7.2, 5.2), 15); return 0.75


def cercueil(mode):
    """Le cercueil de cèdre, vu comme le sarcophage de Khéops (mêmes repères : le corps et les cordes sont ceux du jeu)."""
    c = cedre(); s = bpy.context.scene; clair = mat("clair", (0.62, 0.38, 0.19), bosse=0.5, grain=14, usure=0.3)
    if mode == "devant":
        for k in range(3): boite(-1.14, 0.0, k * 0.35 + 0.004, 1.14, kh.CUIVRE, (k + 1) * 0.35 - 0.004, c, 0.012)
        for x in (-0.95, 0.95): boite(x - 0.07, -0.025, 0, x + 0.07, 0.01, 1.05, clair, 0.012)
    elif mode == "couvercle":
        for k in range(4): boite(-1.14, k * 0.245 + 0.003, 1.05, 1.14, (k + 1) * 0.245 - 0.003, 1.17, c, 0.012)
        for x in (-0.95, 0.95): boite(x - 0.08, -0.02, 1.165, x + 0.08, 1.0, 1.23, clair, 0.012)
    else:
        p = mat("calcaire", (0.76, 0.60, 0.42), bosse=0.4, usure=0.32, grain=7); kh.murs_granit(p, -4.17, 4.17, 2.4, 4.0, 4); dallage(p, -4.2, 4.2, -8, 2.4); cuve(c)
        for x in (-1.42, 1.42):
            for y in (0.12, 0.86): boite(x - 0.06, y - 0.06, 0, x + 0.06, y + 0.06, 2.62, clair, 0.012)
            boite(x - 0.05, 0.02, 2.5, x + 0.05, 0.96, 2.66, clair, 0.012)
        rondin(-1.62, 1.62, 0.49, 2.76, 0.10, clair)
        for k in range(4):
            if k % 2 == 0: [boite(x - 0.11, 1.04, k * 0.26, x + 0.11, 2.0, k * 0.26 + 0.255, clair, 0.012) for x in (-0.95, -0.35, 0.35, 0.95)]
            else: [boite(-1.14, y - 0.11, k * 0.26, 1.14, y + 0.11, k * 0.26 + 0.255, clair, 0.012) for y in (1.16, 1.52, 1.88)]
        def homme(nom, x, y, haut, gauche):
            o = decoupe(os.path.join(os.environ["BIBLE"], "habitants", nom + ".png"), x, y, 0.0, haut / math.cos(math.radians(PLONGE)), (x, -30), "h" + nom + str(x), 0.12)
            if gauche: o.scale.x = -1
        homme("potier_2", -1.76, 0.55, 1.70, False); homme("potier_2", 1.76, 0.55, 1.70, True); homme("pretre_1", 1.80, -0.75, 1.72, True)
        for x in (-1.85, 1.85): boite(x - 0.02, 2.0, 1.0, x + 0.02, 2.04, 1.45, clair, 0.004); boite(x - 0.02, 2.0, 1.12, x + 0.02, 2.42, 1.17, clair, 0.004); tour([(1.45, 0.03), (1.5, 0.10), (1.56, 0.12)], x, 2.02, mat("terre", (0.5, 0.28, 0.16)), 1, 0, 40); flamme(x, 2.02, 1.56); lampe((x, 1.9, 2.6), 60, (1, 0.60, 0.27), 0.08)
    ciel((0.10, 0.10, 0.13), (0.10, 0.09, 0.08), 0.35); face((-1.5, -11, 9), (0, 0.4, 1), 560)
    a = math.radians(PLONGE); o = camera((0, -20 * math.cos(a), CENTRE + 20 * math.sin(a)), (0, 0, CENTRE), 50); o.data.type = "ORTHO"; o.data.ortho_scale = LARGE
    s.render.film_transparent = mode != "fond"; return 0.45


# ---------------------------------------------------------------- les deux portes, dans le parement
A = math.radians(54.5)


def paroi(m, u0, u1, v0, v1, trou, rang=0.82, usure=0.0, graine=0):
    """Le parement en pente : u le long de la face, v le long de la pente. « trou » (u0, u1, v0, v1) reste ouvert."""
    c, s = math.cos(A), math.sin(A); r = 0; v = v0
    def pose(a, b, p, q, creux=0.0, m2=None, ep=1.4, biseau=0.010):
        n = Vector((0, -s, c)); k = Vector(((a + b) / 2, (p + q) / 2 * c, (p + q) / 2 * s)) - n * (ep / 2 + creux)
        boite(k.x - (b - a) / 2, k.y - (q - p) / 2, k.z - ep / 2, k.x + (b - a) / 2, k.y + (q - p) / 2, k.z + ep / 2, m2 or m, biseau, (A, 0, 0))
    while v < v1:
        u = u0 - (r % 3) * 0.6; n = 0
        while u < u1:
            l = 1.3 + (n * 37 + r * 53 + graine) % 9 * 0.16; a, b = u, u + l; u += l; n += 1; e = 0.004 * ((n * 31 + r * 7) % 4)
            if usure and random.random() < usure: e += random.uniform(0.05, 0.4)
            if b > trou[0] and a < trou[1] and v + rang > trou[2] and v < trou[3]:
                if a < trou[0] - 0.08: pose(a + 0.003, trou[0], v + 0.003, v + rang - 0.003, e)
                if b > trou[1] + 0.08: pose(trou[1], b - 0.003, v + 0.003, v + rang - 0.003, e)
                p, q = max(a, trou[0]), min(b, trou[1])
                if v < trou[2] - 0.05: pose(p, q, v + 0.003, trou[2], e)
                if v + rang > trou[3] + 0.05: pose(p, q, trou[3], v + rang - 0.003, e)
                continue
            pose(a + 0.003, b - 0.003, v + 0.003, v + rang - 0.003, e)
        v += rang; r += 1
    # Le fond noir du couloir, et ses parois.
    noir = mat("noir", (0.012, 0.009, 0.006), bosse=0); pose(trou[0] - 0.4, trou[1] + 0.4, trou[2] - 0.4, trou[3] + 0.4, 1.6, noir, 0.2, 0); pose(u0, u1, v0, v1, 1.42, m, 0.1, 0) if False else None
    return pose


def point(u, v, d=0.0):
    """Un point du parement, avancé de d mètres vers l'extérieur."""
    c, s = math.cos(A), math.sin(A); return Vector((u, v * c - d * s, v * s + d * c))


def porte_nord():
    """La face nord aujourd'hui : le parement lisse, l'ouverture à 11,80 m, l'escalier de bois."""
    p = mat("parement", (0.80, 0.62, 0.40), bosse=0.5, usure=0.42, grain=5); V = 11.8 / math.sin(A); paroi(p, -34, 16, V - 11, V + 22, (-0.55, 0.55, V, V + 1.25), usure=0.03)
    bois = mat("bois", (0.50, 0.33, 0.18), bosse=0.3, grain=16, usure=0.3)
    def poutre(a, b, q, m=bois):
        a, b = Vector(a), Vector(b); bpy.ops.mesh.primitive_cube_add(size=1, location=(a + b) / 2); o = bpy.context.object; o.scale = (q, q, (b - a).length); o.rotation_euler = (b - a).to_track_quat("Z", "Y").to_euler(); o.data.materials.append(m)
    # Un escalier droit, posé sur la pente, et un petit palier devant la porte.
    for s in (-0.75, 0.75):
        poutre(point(s, V - 12, 0.15), point(s, V - 0.6, 0.15), 0.14); poutre(point(s, V - 12, 0.15) + Vector((0, 0, 1.0)), point(s, V - 0.6, 0.15) + Vector((0, 0, 1.0)), 0.07)
        for k in range(9): q = point(s, V - 0.6 - k * 1.35, 0.15); poutre(q, q + Vector((0, 0, 1.0)), 0.07)
    for k in range(44): q = point(0, V - 0.7 - k * 0.26, 0.24); boite(-0.75, q.y - 0.16, q.z - 0.02, 0.75, q.y + 0.12, q.z + 0.025, bois, 0.004)
    q = point(0, V - 0.45, 0.2)
    for k in range(6): boite(-1.05, q.y - 1.0 + k * 0.2, q.z - 0.05, 1.05, q.y - 0.82 + k * 0.2, q.z + 0.0, bois, 0.004)
    sable = SABLE(); terrain(420, sable, 2.2, 0.02, 1.8, lambda x, y: -0.4, (0, -120))
    ciel((0.18, 0.38, 0.80), (0.88, 0.79, 0.62), 0.95); soleil((0.62, 0.55, -0.62), 4.8); camera((8.6, -3.0, 14.6), (-2.6, 8.0, 12.2), 24); return -0.25


def porte_ouest():
    """La face ouest, à 33 m du sol : une seule pierre du parement enlevée, et le couloir derrière. L'échafaudage est celui des fouilles."""
    p = mat("parement", (0.82, 0.65, 0.43), bosse=0.45, usure=0.36, grain=5); V = 33.3 / math.sin(A); pose = paroi(p, -26, 20, V - 9, V + 16, (-0.85, 0.85, V, V + 1.45), usure=0.012, graine=4)
    bois = mat("bois", (0.46, 0.29, 0.15), bosse=0.35, grain=16, usure=0.35); corde = mat("corde", (0.60, 0.46, 0.27), bosse=0.6, grain=60)
    # Le couloir : montants en retrait du trou, plus étroit que la pierre.
    pose(-0.85, -0.52, V, V + 1.45, 0.75); pose(0.52, 0.85, V, V + 1.45, 0.75); pose(-0.55, 0.55, V + 1.18, V + 1.45, 0.75)
    q = point(0, V - 0.25, 0.1)
    for k in range(9): boite(-3.4, q.y - 1.95 + k * 0.22, q.z - 0.05, 3.6, q.y - 1.75 + k * 0.22, q.z, bois, 0.006, (0, 0, random.uniform(-0.01, 0.01)))
    for x in (-3.1, 0.2, 3.3):
        boite(x - 0.06, q.y - 2.05, q.z - 0.18, x + 0.06, q.y + 0.2, q.z - 0.05, bois, 0.01); boite(x - 0.05, q.y - 1.92, q.z - 5, x + 0.05, q.y - 1.82, q.z + 1.05, bois, 0.012)
    boite(-3.4, q.y - 1.9, q.z + 0.92, 3.6, q.y - 1.84, q.z + 0.99, bois, 0.012)
    # La pierre elle-même, posée sur deux cales, sa face taillée en biais.
    X, Y, Z = 2.25, q.y - 0.95, q.z + 0.1; c0 = [(-0.82, -0.42), (0.82, -0.42), (0.82, 0.30), (-0.82, 0.30)]
    v = [(X + a, Y + b, Z) for a, b in c0] + [(X + a, Y + (b if b > 0 else 0.02), Z + 0.62) for a, b in c0]; o = maille(v, [(3, 2, 1, 0), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)], p); k = o.modifiers.new("b", "BEVEL"); k.width = 0.015; k.segments = 2
    for x in (X - 0.5, X + 0.5): boite(x - 0.08, Y - 0.45, q.z, x + 0.08, Y + 0.4, q.z + 0.1, bois, 0.01)
    for k in range(6): bpy.ops.mesh.primitive_torus_add(major_radius=0.20 - k % 3 * 0.025, minor_radius=0.018, location=(-1.9, Y - 0.1, q.z + 0.02 + k * 0.03)); bpy.context.object.data.materials.append(corde)
    lanterne(-0.98, q.y - 0.35, q.z)
    terrain(900, SABLE(), 3, 0.01, 3.2, lambda x, y: -1, (0, -320)); lampe((-0.98, q.y - 0.35, q.z + 0.4), 14, (1, 0.68, 0.36), 0.04)
    ciel((0.20, 0.36, 0.72), (1.0, 0.78, 0.52), 0.85); soleil((-0.62, 0.62, -0.40), 4.8, (1, 0.80, 0.56)); camera((-4.6, q.y - 6.6, q.z + 2.6), (0.45, q.y + 0.4, q.z + 0.55), 30); return -0.1


# ---------------------------------------------------------------- octobre 1839
def vent():
    """Le couloir du nord en 1839, vu vers le bas : à demi plein de gravats, la lanterne de Perring posée sur une pierre."""
    p = mat("calcaire", (0.74, 0.58, 0.39), bosse=0.55, usure=0.38, grain=6); g = mat("gravats", (0.66, 0.52, 0.35), bosse=0.9, usure=0.4, grain=5); a = math.radians(24); ta = math.tan(a)
    def pan(x0, x1, z0, z1, blocs, d=0.0):
        y = -2 - d
        while y < 30:
            q = y + blocs; e = 0.006; w = [(x, yy, z - yy * ta) for z in (z0, z1) for yy in (y + e, q - e) for x in (x0, x1)]; o = maille(w, [(0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)], p); k = o.modifiers.new("b", "BEVEL"); k.width = 0.014; k.segments = 1; y = q
    for s in (-1, 1):
        for r in range(2): pan(*sorted((s * 0.56, s * 1.4)), r * 0.64, (r + 1) * 0.64 - 0.005, 1.7, r * 0.8)
    pan(-1.4, 1.4, 1.28, 2.2, 1.45, 0.4); pan(-1.4, 1.4, -0.8, 0, 1.5)
    for k in range(520):
        q = random.uniform(0.012, 0.075) * (1.5 if random.random() < 0.12 else 1); y = random.uniform(1.6, 14); x = random.choice((-1, 1)) * (0.52 - abs(random.gauss(0, 0.13))); boite(x - q, y - q, -y * ta - q * 0.3, x + q, y + q, -y * ta + q * 1.1, g, 0.012, tuple(random.uniform(-0.6, 0.6) for _ in range(3)))
    boite(-0.40, 2.75, -2.9 * ta - 0.05, -0.02, 3.1, -2.75 * ta + 0.06, g, 0.03); X, Y, Z = -0.21, 2.92, -2.75 * ta + 0.06; lanterne(X, Y, Z)
    lampe((X, Y - 0.02, Z + 0.17), 26, (1, 0.66, 0.34), 0.03); lampe((0.1, 0.3, 0.8), 14, (1, 0.80, 0.60), 0.3); lampe((0, 7.5, -7.5 * ta + 0.8), 6, (1, 0.66, 0.36), 0.1)
    boite(-2, 27, -30, 2, 27.2, 5, mat("noir", (0.004, 0.003, 0.003), bosse=0), 0)
    boite(0.14, 2.3, -2.6 * ta - 0.02, 0.17, 3.3, -2.3 * ta + 0.02, mat("bois", (0.42, 0.24, 0.12), bosse=0.5, grain=16), 0.004, (-a, 0, 0.25))
    ciel((0.04, 0.04, 0.05), (0.04, 0.04, 0.05), 0.3); camera((0.06, -0.55, 0.72 + 0.55 * ta), (0, 7, 0.45 - 7 * ta), 25); return 0.7


def vignette(quoi):
    """Petites images du carnet, sur fond transparent."""
    c = cedre()
    if quoi == "tronc":
        for k, (x, z, r) in enumerate(((-0.34, 0.27, 0.27), (0.24, 0.25, 0.25), (-0.04, 0.72, 0.24))): rondin(-1.7 + k * 0.12, 1.6 + k * 0.1, x, z, r, c); 
        cam, vise, foc = (3.6, -4.2, 2.3), (0, 0, 0.42), 42
    elif quoi == "herse":
        p = mat("calc", (0.84, 0.72, 0.53), bosse=0.5, usure=0.25)
        # La rampe à 45°, la dalle retenue en haut, la cale de bois et l'embrasure du couloir.
        maille([(-1.9, -0.5, 0), (0.1, -0.5, 0), (-1.9, -0.5, 2.0), (-1.9, 0.6, 0), (0.1, 0.6, 0), (-1.9, 0.6, 2.0)], [(0, 1, 2), (3, 5, 4), (0, 3, 4, 1), (1, 4, 5, 2), (2, 5, 3, 0)], p)
        d = Vector((1, 0, -1)).normalized(); n = Vector((1, 0, 1)).normalized(); o = Vector((-1.75, 0.05, 1.85)) + d * 0.72 + n * 0.21; boite(o.x - 0.7, o.y - 0.45, o.z - 0.2, o.x + 0.7, o.y + 0.45, o.z + 0.2, mat("dalle", (0.93, 0.83, 0.66), bosse=0.4, usure=0.2), 0.02, (0, math.pi / 4, 0))
        q = Vector((-1.75, 0.05, 1.85)) + d * 1.52 + n * 0.12; boite(q.x - 0.09, q.y - 0.5, q.z - 0.14, q.x + 0.09, q.y + 0.5, q.z + 0.14, c, 0.015, (0, math.pi / 4, 0)); boite(0.1, -0.5, -0.02, 1.5, 0.6, 0.0, p, 0); boite(1.0, -0.5, 0, 1.6, 0.6, 1.5, p, 0.02)
        cam, vise, foc = (2.6, -5.2, 2.6), (-0.15, 0, 0.85), 45
    elif quoi == "petite":
        # 52,80 m de côté, 26 m de haut ; devant elle, deux stèles et une petite chapelle.
        p = mat("parement", (0.88, 0.76, 0.57), (2.4, 1.0), bosse=0.3, usure=0.2); maille([(-26.4, -26.4, 0), (26.4, -26.4, 0), (26.4, 26.4, 0), (-26.4, 26.4, 0), (0, 0, 26)], [(0, 1, 4), (1, 2, 4), (2, 3, 4), (3, 0, 4)], p)
        for y in (-3.2, 3.2): boite(30, y - 0.7, 0, 30.6, y + 0.7, 5, p, 0.2)
        boite(28.5, -1.4, 0, 31.5, 1.4, 1.8, p, 0.05); cam, vise, foc = (92, -88, 46), (1, -1, 9), 50
    ciel((0.5, 0.55, 0.65), (0.6, 0.55, 0.48), 0.9); soleil((0.45, 0.75, -0.75), 3.6); camera(cam, vise, foc); bpy.context.scene.render.film_transparent = True; return 0.0


SCENES = {"voute": chambre_basse, "troncs": chambre_haute, "rouge": rouge, "porte_nord": porte_nord, "porte_ouest": porte_ouest, "vent": vent, **{"cercueil_" + m: (lambda m=m: cercueil(m)) for m in ("fond", "devant", "couvercle")},
          **{"carnet_" + v: (lambda v=v: vignette(v)) for v in ("tronc", "herse", "petite")}}

if __name__ == "__main__":
    nom, sortie = sys.argv[1:3]; large = int(sys.argv[3]) if len(sys.argv) > 3 else 1920; ech = int(sys.argv[4]) if len(sys.argv) > 4 else 96
    t.vide(); expo = SCENES[nom](); t.rendre(sortie, large, ech, expo)
