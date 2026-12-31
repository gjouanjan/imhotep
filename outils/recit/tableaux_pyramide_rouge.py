"""Tableaux du récit de la pyramide rouge, calculés avec Blender. Mêmes outils et mêmes textures que tableaux3d.py.
Usage : python3 tableaux_pyramide_rouge.py SCENE SORTIE.png [largeur] [échantillons]   (TEXTURES=textures, BIBLE=decoupes/bible du dépôt privé)
Mesures : Perring et Petrie, reprises dans docs/conception/pyramide_rouge.md. La mise au tombeau reprend les images de la rhomboïdale (rouge, cercueil).
"""
import bpy, math, random, sys
from mathutils import Vector
import tableaux3d as t
from tableaux3d import mat, boite, camera, soleil, lampe, ciel, terrain, SABLE
from tableaux_kheops import maille, pyramide
from tableaux_rhomboidale import dallage
random.seed(21)
CALC = (0.80, 0.62, 0.43)
ROUGE = (0.66, 0.39, 0.22)


def poutre(a, b, q, m, h=None):
    a, b = Vector(a), Vector(b); bpy.ops.mesh.primitive_cube_add(size=1, location=(a + b) / 2); o = bpy.context.object; o.scale = (q, h or q, (b - a).length); o.rotation_euler = (b - a).to_track_quat("Z", "Y").to_euler(); o.data.materials.append(m)


def salle(larg, long, droit, haut, rangs, avance, m, portes=(), fond=1.2, bas=0.0):
    """Une salle dont seuls les deux longs murs avancent. « portes » : (x0, x1, z0, z1) dans le mur du bout (y = long)."""
    j = 0.006; n0 = max(1, round((droit - bas) / 0.98)); pas = (haut - droit) / rangs
    etages = [(bas + (droit - bas) * k / n0, bas + (droit - bas) * (k + 1) / n0, 0) for k in range(n0)] + [(droit + pas * k, droit + pas * (k + 1), k + 1) for k in range(rangs)]
    for r, (z0, z1, c) in enumerate(etages):
        x = larg / 2 - avance * c
        for s in (-1, 1):
            y = -1.2 - (r % 2) * 0.8; n = 0
            while y < long + 0.2:
                l = 1.5 + (n * 37 + r * 53 + s) % 7 * 0.16; e = ((n * 29 + r * 17) % 5) * 0.005; a, b = sorted((s * (x + e), s * (larg / 2 + fond))); boite(a, y + j / 2, z0 + j / 2, b, y + l - j / 2, z1 - j / 2, m, 0.012); y += l; n += 1
        u = -larg / 2 - 0.4 - (r % 2) * 0.7; n = 0
        while u < larg / 2 + 0.4:
            l = 1.25 + (n * 31 + r * 43) % 6 * 0.15; p, q = u + j / 2, u + l - j / 2; u += l; n += 1; morceaux = [(p, q, z0 + j / 2, z1 - j / 2)]
            for (a, b, c0, c1) in portes:
                suite = []
                for (p1, q1, v0, v1) in morceaux:
                    if q1 <= a or p1 >= b or v1 <= c0 or v0 >= c1: suite.append((p1, q1, v0, v1)); continue
                    if p1 < a - 0.04: suite.append((p1, a, v0, v1))
                    if q1 > b + 0.04: suite.append((b, q1, v0, v1))
                    if v0 < c0 - 0.02: suite.append((max(p1, a), min(q1, b), v0, c0))
                    if v1 > c1 + 0.02: suite.append((max(p1, a), min(q1, b), c1, v1))
                morceaux = suite
            for (p1, q1, v0, v1) in morceaux: boite(p1, long + ((n * 7 + r) % 4) * 0.004, v0, q1, long + fond, v1, m, 0.012)
    noir = mat("noir", (0.012, 0.009, 0.006), bosse=0)
    for (a, b, c0, c1) in portes: boite(a - 0.4, long + fond + 0.02, c0 - 0.4, b + 0.4, long + fond + 0.4, c1 + 0.4, noir, 0)
    boite(-larg, -2, haut, larg, long + 2, haut + 1, m, 0); return pas


def nuit(f=0.3): ciel((0.05, 0.05, 0.06), (0.05, 0.05, 0.06), f)


def antichambre():
    """La première salle : 3,65 m sur 8,36 m, 12,31 m de haut, onze rangs. Vue du sol, vers le plafond."""
    p = mat("calcaire", CALC, bosse=0.40, usure=0.32, grain=7); salle(3.65, 8.36, 4.0, 12.31, 11, 0.145, p, ((0.55, 1.6, 0.0, 1.32),)); dallage(p, -1.9, 1.9, -1, 8.4)
    for x, y, z, w in ((-1.5, 1.0, 0.3, 80), (1.45, 5.6, 0.3, 95), (-1.4, 7.4, 0.3, 45), (0.2, 3.0, 5.4, 80), (0.0, 4.6, 9.6, 45)): lampe((x, y, z), w, (1, 0.78, 0.54), 0.2)
    nuit(); camera((0.25, -0.6, 1.45), (0, 6.2, 5.9), 15.5); return 0.75


def porte_haute():
    """La deuxième salle aujourd'hui : un escalier de bois monte jusqu'à la porte percée à 7,60 m dans le mur du sud."""
    p = mat("calcaire", CALC, bosse=0.45, usure=0.34, grain=7); b = mat("bois", (0.42, 0.26, 0.13), bosse=0.35, grain=16, usure=0.3); D = 7.6; salle(3.65, 8.33, 4.0, 12.3, 11, 0.145, p, ((-0.53, 0.53, D, D + 1.31),)); dallage(p, -1.9, 1.9, -1, 8.4)
    # Trois volées et deux paliers, contre les murs ; la dernière marche est au seuil de la porte.
    def garde(a, c, cote):
        for z in (0.5, 0.95): poutre(Vector(a) + Vector((0, 0, z)), Vector(c) + Vector((0, 0, z)), 0.042, b)
        a, c = Vector(a), Vector(c); n = max(2, round((c - a).length / 0.9))
        for k in range(n + 1): q = a.lerp(c, k / n); poutre(q, q + Vector((0, 0, 0.98)), 0.058, b)
    def palier(x0, x1, y0, y1, z):
        y = y0
        while y < y1 - 0.05: boite(x0, y, z - 0.05, x1, min(y + 0.19, y1), z, b, 0.004); y += 0.2
        for x in (x0 + 0.08, x1 - 0.08): boite(x - 0.05, y0, z - 0.17, x + 0.05, y1, z - 0.055, b, 0.006); [boite(x - 0.05, y - 0.05, 0, x + 0.05, y + 0.05, z - 0.17, b, 0.006) for y in (y0 + 0.08, y1 - 0.08)]
    def volee(x0, x1, ya, za, yb, zb):
        n = round((zb - za) / 0.2)
        for x in (x0 + 0.04, x1 - 0.04): poutre((x, ya, za - 0.08), (x, yb, zb - 0.08), 0.05, b, 0.22)
        for k in range(1, n): u = k / n; y = ya + (yb - ya) * u; z = za + (zb - za) * u; boite(x0, y - 0.13, z - 0.02, x1, y + 0.13, z + 0.02, b, 0.004)
        for x in (x0 + 0.03, x1 - 0.03): garde((x, ya, za), (x, yb, zb), 0)
    volee(-1.66, -0.76, 3.2, 0.0, 6.9, 2.9); palier(-1.66, 1.66, 6.95, 8.2, 2.9)
    volee(0.76, 1.66, 6.9, 2.9, 3.9, 5.25); palier(-0.50, 1.66, 2.9, 3.85, 5.25)
    volee(-0.50, 0.40, 3.9, 5.25, 7.4, D); palier(-0.62, 0.62, 7.45, 8.3, D)
    garde((-1.6, 7.0, 2.9), (-1.6, 8.1, 2.9), 0); garde((-0.72, 6.98, 2.9), (0.72, 6.98, 2.9), 0); garde((-0.47, 2.95, 5.25), (1.63, 2.95, 5.25), 0); garde((-0.6, 7.5, D), (-0.6, 8.2, D), 0); garde((0.6, 7.5, D), (0.6, 8.2, D), 0)
    for x, y, z, w in ((1.4, 0.8, 0.3, 90), (-1.4, 7.9, 0.3, 40), (1.5, 6.4, 3.3, 45), (0.3, 6.6, 8.1, 50), (-0.9, 1.0, 5.0, 70), (0.0, 4.0, 11.0, 30)): lampe((x, y, z), w, (1, 0.78, 0.54), 0.15)
    lampe((0, 8.9, D + 0.7), 12, (1, 0.70, 0.40), 0.1)
    nuit(); camera((-1.05, -1.0, 4.9), (0.12, 7.6, 5.9), 17); return 0.75


def sol_arrache():
    """La chambre du roi : 4,18 m sur 8,35 m, 14,67 m de haut ; le dallage et les blocs du dessous sont arrachés sur plus de quatre mètres."""
    p = mat("calcaire", CALC, bosse=0.45, usure=0.34, grain=7); g = mat("coeur", (0.60, 0.41, 0.25), bosse=1.0, usure=0.5, grain=4); b = mat("bois", (0.42, 0.26, 0.13), bosse=0.35, grain=16, usure=0.3)
    salle(4.18, 8.35, 4.0, 14.67, 11, 0.165, p); r = random.Random(5)
    # La fosse : gradins de blocs bruts, plus serrés vers le fond.
    for k in range(6):
        z1 = -0.02 - k * 0.72; z0 = z1 - 0.70; recul = 0.10 + k * 0.17
        for s in (-1, 1):
            y = 0.9
            while y < 8.35: l = r.uniform(0.7, 1.5); x = 2.09 - recul - r.uniform(0, 0.42); boite(*(lambda a, c: (a, y, z0, c, y + l - 0.03, z1 - r.uniform(0, 0.10)))(*sorted((s * x, s * 3.4))), g, 0.05, (r.uniform(-0.03, 0.03), r.uniform(-0.03, 0.03), r.uniform(-0.05, 0.05))); y += l
        x = -2.3
        while x < 2.3: l = r.uniform(0.7, 1.3); d = recul + r.uniform(0, 0.5); boite(x, 8.35 - d, z0, x + l - 0.03, 9.5, z1 - r.uniform(0, 0.10), g, 0.05, (0, 0, r.uniform(-0.05, 0.05))); x += l
    boite(-3, 0, -5, 3, 9, -4.3, g, 0)
    for k in range(95): q = r.uniform(0.06, 0.34) * (1.5 if r.random() < 0.15 else 1); boite(*(lambda x, y: (x - q, y - q, -4.35, x + q * 1.2, y + q, -4.35 + q * 1.3))(r.gauss(0, 0.65), r.uniform(1.4, 7.6)), g, 0.04, tuple(r.uniform(-0.5, 0.5) for _ in range(3)))
    # Quelques dalles du premier sol, restées au bord.
    for x0, x1, y0, y1 in ((-2.08, -1.55, 5.2, 6.5), (1.6, 2.08, 6.6, 7.9), (1.72, 2.08, 3.0, 4.2)): boite(x0, y0, -0.3, x1, y1, 0.0, p, 0.02)
    # La passerelle des visiteurs.
    for k in range(9): boite(-2.05, -1.0 + k * 0.2, -0.06, 2.05, -0.82 + k * 0.2, 0.0, b, 0.004)
    for z in (0.5, 0.95): poutre((-2.0, 0.72, z), (2.0, 0.72, z), 0.048, b)
    for x in (-2.0, -0.7, 0.7, 2.0): poutre((x, 0.72, 0), (x, 0.72, 0.98), 0.055, b)
    for x, y, z, w in ((-1.2, 3.2, -3.7, 70), (1.1, 6.4, -3.7, 80), (-1.7, 0.2, 2.3, 65), (0.2, 4.5, 5.5, 90), (0, 4.4, 11.5, 50)): lampe((x, y, z), w, (1, 0.77, 0.52), 0.2)
    nuit(); camera((0.35, -1.1, 2.35), (-0.05, 6.4, 0.55), 15); return 0.75


def hyene():
    """Le couloir du nord, encombré de sable et de pierres, vu vers le bas à la bougie ; les yeux, eux, sont dessinés par le jeu."""
    p = mat("calcaire", (0.70, 0.53, 0.36), bosse=0.6, usure=0.42, grain=6); g = mat("gravats", (0.62, 0.48, 0.32), bosse=0.9, usure=0.4, grain=5); a = math.radians(27); ta = math.tan(a)
    def pan(x0, x1, z0, z1, blocs, d=0.0):
        y = -2 - d
        while y < 26:
            q = y + blocs; e = 0.007; w = [(x, yy, z - yy * ta) for z in (z0, z1) for yy in (y + e, q - e) for x in (x0, x1)]; o = maille(w, [(0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)], p); k = o.modifiers.new("b", "BEVEL"); k.width = 0.016; k.segments = 1; y = q
    for s in (-1, 1):
        for r in range(2): pan(*sorted((s * 0.53, s * 1.4)), r * 0.60, (r + 1) * 0.60 - 0.005, 1.9, r * 0.9)
    pan(-1.4, 1.4, 1.20, 2.2, 1.6, 0.4); pan(-1.4, 1.4, -0.8, 0, 1.7)
    for k in range(800):
        q = random.uniform(0.012, 0.09) * (1.7 if random.random() < 0.12 else 1); y = random.uniform(1.2, 15); x = random.choice((-1, 1)) * max(0.0, 0.52 - abs(random.gauss(0, 0.17))); boite(x - q, y - q, -y * ta - q * 0.3, x + q, y + q, -y * ta + q * 1.1, g, 0.012, tuple(random.uniform(-0.6, 0.6) for _ in range(3)))
    os_ = mat("os", (0.86, 0.80, 0.68), bosse=0.15, usure=0.15)
    for x, y, r in ((-0.22, 2.7, 0.7), (0.24, 3.6, -0.4), (0.02, 4.6, 1.2)):
        z = -y * ta + 0.05; d = Vector((math.cos(r) * 0.13, math.sin(r) * 0.13, -math.sin(r) * 0.13 * ta)); c = Vector((x, y, z)); poutre(c - d, c + d, 0.028, os_)
        for s in (-1, 1): bpy.ops.mesh.primitive_uv_sphere_add(radius=0.028, location=c + d * s); bpy.context.object.data.materials.append(os_)
    lampe((0.28, 0.2, 0.55), 12, (1, 0.66, 0.34), 0.05); lampe((-0.1, 2.6, -1.0), 5, (1, 0.62, 0.32), 0.2)
    boite(-2, 23, -30, 2, 23.2, 5, mat("noir", (0.004, 0.003, 0.003), bosse=0), 0)
    nuit(0.12); camera((0.04, -0.55, 0.66 + 0.55 * ta), (0, 7, 0.42 - 7 * ta), 25); return 0.7


# ---------------------------------------------------------------- la face nord aujourd'hui
PENTE = math.radians(43.4)


def gradins(poser, u0, u1, k0, k1, r, trou=None, rang=0.72):
    """Le cœur de calcaire rouge, dépouillé de son parement : un gradin de blocs par assise. « poser » place un bloc (u, recul, z) dans le monde."""
    m = [mat("rouge%d" % k, c, bosse=0.8, usure=0.42, grain=4) for k, c in enumerate(((0.68, 0.42, 0.25), (0.62, 0.37, 0.22), (0.74, 0.50, 0.32)))]; ta = math.tan(PENTE)
    for k in range(k0, k1):
        z = k * rang; d = z / ta; u = u0 + r.uniform(0, 1)
        while u < u1:
            l = r.uniform(0.9, 2.1); e = abs(r.gauss(0, 0.16)); pres = trou is not None and abs(u + l / 2) < 1.1
            if not (trou is not None and abs(u + l / 2) < 0.62 + l / 2 and trou - 0.1 < z + rang / 2 < trou + 1.3): boite(*poser(u + 0.01, u + l - 0.01, d + (0 if pres else e), d + 3.2, z, z + rang - (0 if pres else r.uniform(0, 0.10))), r.choice(m), 0.05, (0, 0, 0 if pres else r.uniform(-0.03, 0.03)))
            u += l
    return m


def entree_rouge():
    """La face nord aujourd'hui : les gradins de calcaire rouge, l'escalier des visiteurs, et l'ouverture à 28,65 m du sol."""
    r = random.Random(9); H = 28.65; ta = math.tan(PENTE); rang = 0.72; m = gradins(lambda a, b, d0, d1, z0, z1: (a, d0, z0, b, d1, z1), -46, 40, -1, 76, r, H)
    # L'ouverture : deux montants, un linteau, le noir derrière.
    y = H / ta; boite(-0.52, y + 1.6, H - 0.3, 0.52, y + 1.8, H + 1.6, mat("noir", (0.01, 0.008, 0.005), bosse=0), 0); c = mat("calc", (0.78, 0.57, 0.38), bosse=0.6, usure=0.35)
    for s in (-1, 1): boite(*sorted((s * 0.52, s * 1.25))[:1], y + 0.15, H - 0.1, sorted((s * 0.52, s * 1.25))[1], y + 3.2, H + 1.22, c, 0.03)
    boite(-1.35, y + 0.22, H + 1.22, 1.35, y + 3.2, H + 1.75, c, 0.03); boite(-1.7, y - 0.9, H - 0.34, 1.7, y + 1.6, H - 0.1, c, 0.03)
    # L'escalier : des marches de pierre claire, une main courante en bois.
    b = mat("bois", (0.46, 0.30, 0.16), bosse=0.3, grain=16, usure=0.3); n = 150
    for k in range(n): z = H - 0.35 - k * 0.19; yy = (z - rang) / ta - 0.1; boite(-0.8, yy - 0.12, z - 0.8, 0.8, yy + 1.1, z, c, 0.015) if z > -0.5 else None
    for s in (-0.95, 0.95):
        haut, bas = Vector((s, (H - 0.4 - rang) / ta - 0.2, H + 0.55)), Vector((s, -rang / ta - 0.2, 0.95)); poutre(bas, haut, 0.06, b)
        for k in range(26): q = bas.lerp(haut, k / 25); poutre(q - Vector((0, 0, 1.0)), q, 0.05, b)
    for k in range(120): q = r.uniform(0.2, 0.8); x = r.uniform(-40, 34); boite(x - q, -abs(r.gauss(0, 3)) - q, -0.2, x + q, q, q, r.choice(m), 0.08, tuple(r.uniform(-0.4, 0.4) for _ in range(3)))
    terrain(500, SABLE(), 2.2, 0.02, 1.8, lambda x, y: -0.3, (0, -140))
    ciel((0.16, 0.36, 0.80), (0.88, 0.79, 0.62), 0.95); soleil((0.72, 0.42, -0.60), 4.8, (1, 0.90, 0.76)); camera((9.5, y - 15, H - 3.2), (-1.4, y + 2, H + 0.4), 27); return -0.2


def pyramidion():
    """Au pied de la face est : le pyramidion recomposé (1,57 m de base), ses morceaux recollés, et la pyramide derrière."""
    m = gradins(lambda a, b, d0, d1, z0, z1: (110 - d1, a, z0, 110 - d0, b, z1), -48, 62, 0, 90, random.Random(3))[0]
    c = mat("blanc", (0.70, 0.60, 0.46), bosse=0.35, usure=0.30, grain=9); jnt = mat("joint", (0.62, 0.55, 0.45), bosse=0.6, usure=0.2, grain=12); X, Y = 131.0, -7.0; h = 1.03; d = 0.785
    def pyr(e, mm, z=0.62):
        q = d + e; return maille([(X - q, Y - q, z), (X + q, Y - q, z), (X + q, Y + q, z), (X - q, Y + q, z), (X, Y, z + h * q / d)], [(0, 1, 4), (1, 2, 4), (2, 3, 4), (3, 0, 4), (3, 2, 1, 0)], mm)
    # Le corps de ciment, et par-dessus les fragments, légèrement en relief, séparés par de vrais vides.
    pyr(-0.02, jnt); r = random.Random(4); o = pyr(0.0, c)
    def coupe(p, n, ep):
        bpy.ops.mesh.primitive_cube_add(size=1, location=p); q = bpy.context.object; q.scale = (4, 4, ep); q.rotation_euler = Vector(n).to_track_quat("Z", "Y").to_euler(); q.hide_render = True; q.hide_viewport = False; k = o.modifiers.new("c", "BOOLEAN"); k.object = q; k.solver = "EXACT"
    for p, n in (((X, Y, 1.02), (0.25, 0.12, 1)), ((X + 0.1, Y, 1.0), (1, 0.45, 0.35)), ((X - 0.25, Y, 1.2), (0.8, -0.7, -0.3)), ((X, Y + 0.1, 1.33), (-0.3, 0.2, 1)), ((X, Y - 0.2, 0.9), (0.2, 1, 0.5))): coupe(p, n, 0.034)
    s = mat("socle", (0.66, 0.52, 0.36), bosse=0.7, usure=0.35); boite(X - 1.15, Y - 1.15, 0, X + 1.15, Y + 1.15, 0.30, s, 0.03); boite(X - 0.92, Y - 0.92, 0.30, X + 0.92, Y + 0.92, 0.62, s, 0.03)
    for k in range(26): q = r.uniform(0.05, 0.22); a, l = r.uniform(0, math.tau), r.uniform(1.7, 4.5); boite(X + math.cos(a) * l - q, Y + math.sin(a) * l - q, -0.05, X + math.cos(a) * l + q, Y + math.sin(a) * l + q, q * 1.1, r.choice((c, s)), 0.02, tuple(r.uniform(-0.5, 0.5) for _ in range(3)))
    # Les restes du temple : quelques assises basses.
    for x0, x1, y0, y1 in ((114, 126, 8, 9.2), (124.8, 126, 9.2, 19), (114, 122, -22, -20.8), (113, 120, 18, 19.2)):
        x = x0
        while x < x1: l = min(1.4, x1 - x); boite(x, y0, -0.1, x + l - 0.03, y1, r.uniform(0.35, 0.7), s, 0.04); x += l
    for k in range(140): q = r.uniform(0.3, 1.3); boite(*(lambda x, y: (x - q, y - q, -0.3, x + q, y + q, q * 1.1))(111 + abs(r.gauss(0, 4)), r.uniform(-90, 90)), m, 0.1, tuple(r.uniform(-0.4, 0.4) for _ in range(3)))
    terrain(1400, SABLE(), 2.0, 0.02, 3.2, lambda x, y: -1.2); terrain(44, SABLE(), 0.10, 0.4, 0.12, lambda x, y: 0.0, (X + 6, Y - 4))
    ciel((0.16, 0.34, 0.76), (0.95, 0.80, 0.60), 0.95); soleil((-0.42, 0.70, -0.52), 4.6, (1, 0.88, 0.70)); camera((X + 4.0, Y - 3.6, 1.95), (X - 3.4, Y + 2.1, 2.15), 27); return -0.1


def soir():
    """La pyramide aujourd'hui, au coucher du soleil, vue du sud-ouest ; deux silhouettes donnent l'échelle."""
    m = mat("pyr", (0.72, 0.37, 0.20), (2.4, 1.1), bosse=1.0); pyramide(0, 0, 219, 104.7, m, pointe=0.985, degres=140); r = random.Random(8)
    for k in range(420): q = r.uniform(0.3, 1.5); c = r.choice((0, 1)); u, d = r.uniform(-112, 112), -110 - abs(r.gauss(0, 7)); x, y = (u, d) if c else (d, u); boite(x - q, y - q, -0.4, x + q, y + q, q * 1.1, m, 0.12, tuple(r.uniform(-0.4, 0.4) for _ in range(3)))
    terrain(2600, SABLE((1.9, 1.35, 0.95)), 3.4, 0.008, 5, lambda x, y: -1.2, (0, -200))
    ciel((0.16, 0.22, 0.50), (1.0, 0.56, 0.30), 0.75); soleil((0.90, 0.20, -0.17), 5.2, (1, 0.56, 0.28), 1.4); camera((-205, -330, 5), (-8, 0, 36), 30); return 0.0


def vignette(quoi):
    """Petites images du carnet, sur fond transparent."""
    if quoi == "date":
        # Un bloc d'angle ; images_pyramide_rouge.py y trace les signes à l'encre rouge.
        p = mat("calc", (0.88, 0.78, 0.60), bosse=0.5, usure=0.25, grain=5); boite(-1.0, -0.45, 0, 1.0, 0.55, 0.92, p, 0.045); cam, vise, foc = (1.7, -4.4, 1.7), (0, 0, 0.44), 50
    else:
        c = mat("blanc", (0.90, 0.83, 0.69), bosse=0.3, usure=0.22, grain=9); d = 0.785; maille([(-d, -d, 0), (d, -d, 0), (d, d, 0), (-d, d, 0), (0, 0, 1.03)], [(0, 1, 4), (1, 2, 4), (2, 3, 4), (3, 0, 4), (3, 2, 1, 0)], c); cam, vise, foc = (1.9, -3.2, 1.35), (0, 0, 0.42), 40
    ciel((0.5, 0.55, 0.65), (0.6, 0.55, 0.48), 0.9); soleil((0.45, 0.75, -0.75), 3.6); camera(cam, vise, foc); bpy.context.scene.render.film_transparent = True; return 0.0


SCENES = {"antichambre": antichambre, "porte_haute": porte_haute, "sol_arrache": sol_arrache, "hyene": hyene, "entree_rouge": entree_rouge, "pyramidion": pyramidion, "soir": soir, **{"carnet_" + v: (lambda v=v: vignette(v)) for v in ("date", "pyramidion")}}

if __name__ == "__main__":
    nom, sortie = sys.argv[1:3]; large = int(sys.argv[3]) if len(sys.argv) > 3 else 1920; ech = int(sys.argv[4]) if len(sys.argv) > 4 else 96
    t.vide(); expo = SCENES[nom](); t.rendre(sortie, large, ech, expo)
