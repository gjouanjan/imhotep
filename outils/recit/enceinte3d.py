"""Enceinte de Djéser en morceaux de 10 m, vus comme dans le jeu (axonométrie 2:1), calculés avec Blender.
Usage : python3 enceinte3d.py DOSSIER [morceau…]. Trois pixels d'image pour un pixel de jeu au grossissement 1.
Axes du jeu : x vers l'est, y vers le sud ; dans Blender, y est donc retourné.
"""
import math, os, random, sys
import bpy
from mathutils import Vector
import tableaux3d as t

K = 3; PX = 128 / (10 * math.sqrt(2)) * K  # pixels par mètre, en largeur
COTE = 720; VISE = 5.0  # hauteur visée, en mètres


def b(x0, y0, z0, x1, y1, z1, m, biseau=0.03):
    if z1 - z0 > 0.02: t.boite(min(x0, x1), min(-y0, -y1), z0, max(x0, x1), max(-y0, -y1), z1, m, biseau)


class Mur:
    """Un mur le long d'un axe ; « u » le long, « v » vers le dehors (0 au milieu de l'épaisseur)."""
    def __init__(s, axe, dehors): s.axe, s.d = axe, dehors
    def b(s, u0, v0, z0, u1, v1, z1, m):
        v0, v1 = v0 * s.d, v1 * s.d
        if s.axe == "x": b(u0, v0, z0, u1, v1, z1, m)
        else: b(v0, u0, z0, v1, u1, z1, m)


def pans(w, m, H, genre, hache=None):
    """10 m de mur : saillants et retraits tous les 5 m ; « porte » : grand saillant à fausse porte ; « entree » : passage ouvert."""
    r = random.Random(3)
    h = lambda: H if hache is None else max(0.4, H * r.uniform(0.55, 1.15))
    if genre == "ruine":
        for k in range(10):
            for j in range(5): w.b(-5 + k, -2.5 + j, 0, -4 + k, -1.5 + j, max(0.15, 1.5 + 0.9 * math.sin(k * 1.9 + j * 2.3) + r.uniform(-0.6, 0.6)), m)
        return
    w.b(-5, -2.5, 0, 5, 1.7, H, m)
    if genre == "plein":
        for k in (0, 1):
            w.b(-5 + k * 5, 1.7, 0, -2.6 + k * 5, 2.7, H, m)
            for a in (0.55, 1.45): w.b(-2.6 + k * 5 + a, 1.7, 0, -2.6 + k * 5 + a + 0.45, 2.15, H, m)
    elif genre in ("porte", "entree"):
        for s in (-1, 1): w.b(s * 5, 1.7, 0, s * 1.3, 4.6, H, m)
        if genre == "porte": w.b(-1.3, 1.7, 0, 1.3, 3.7, H, m); w.b(-0.06, 3.7, 0, 0.06, 3.85, min(H, 6), m)
        elif H > 6.4: w.b(-1.3, 1.7, 6.2, 1.3, 4.3, H, m)
        if genre == "entree": w.b(-1.05, 1.69, 0, 1.05, 1.72, min(H, 5.8), NOIR)
    if H > 10:  # couronnement en arrondi léger
        w.b(-5, -2.55, H - 0.35, 5, -2.5, H, m)


def colonnade(m, H):
    """Couloir couvert de 10 m, d'est en ouest, percé de fentes sous le toit."""
    b(-5, -5.6, 0, 5, 5.6, min(H, 5.3), m)
    if H < 7: return
    for k in range(4): b(-5 + k * 2.5, -5.6, 5.3, -5 + k * 2.5 + 1.7, 5.6, 6.6, m)
    b(-5, -5.0, 5.3, 5, 5.0, 6.5, NOIR); b(-5, -5.75, 6.6, 5, 5.75, 7.4, m)


def maison(m, H):
    """Maison du Nord ou du Sud : façade à quatre colonnes engagées sous une corniche en arc."""
    b(-9, -5, 0, 9, 4, min(H, 9), m)
    for x in (-7.4, -2.6, 2.6, 7.4):
        c = t.tour([(0, 0.5), (min(H, 9.3), 0.4)], x, -4.25, m, 16, 0.06, 64)
    b(-4.4, 4, 0, -3.2, 4.06, min(H, 3.2), NOIR)
    if H > 9:
        me = bpy.data.meshes.new("a"); V, F = [], []; n = 24
        for y in (5.4, -5):
            for i in range(n + 1): u = i / n * 2 - 1; V.append((u * 9.4, -y, 9.0 + 2.7 * math.sqrt(max(0, 1 - u * u * 0.93)) - 0.6))
            V += [(9.4, -y, 8.9), (-9.4, -y, 8.9)]
        q = n + 3
        F = [tuple(range(q)), tuple(range(2 * q - 1, q - 1, -1))] + [(i, q + i, q + (i + 1) % q, (i + 1) % q) for i in range(q)]
        me.from_pydata(V, [], F); me.materials.append(m); bpy.context.collection.objects.link(bpy.data.objects.new("a", me))


def image(sortie, construire):
    global NOIR
    t.vide(); random.seed(4)
    m = t.mat("calcaire", (0.86, 0.77, 0.61), (1.0, 0.42), bosse=0.5, usure=0.16); NOIR = t.mat("noir", (0.02, 0.015, 0.01), bosse=0)
    construire(m)
    sol = t.boite(-60, -60, -0.5, 60, 60, -0.02, t.mat("s", (0.62, 0.48, 0.3), bosse=0), 0); sol.visible_camera = False
    t.ciel((0.35, 0.50, 0.85), (0.85, 0.75, 0.6), 0.75); t.soleil((0.42, 0.80, -0.62), 6.5, (1, 0.90, 0.74))
    c = bpy.data.cameras.new("c"); c.type = "ORTHO"; c.ortho_scale = COTE / PX; c.clip_end = 900; o = bpy.data.objects.new("c", c); bpy.context.collection.objects.link(o)
    d = Vector((1, -1, math.sqrt(2) * math.tan(math.radians(30)))).normalized(); o.location = Vector((0, 0, VISE)) + d * 300
    o.rotation_euler = (-d).to_track_quat("-Z", "Y").to_euler(); s = bpy.context.scene; s.camera = o; s.render.film_transparent = True
    s.render.engine = "CYCLES"; s.cycles.samples = 24; s.cycles.use_denoising = True; s.render.resolution_x = s.render.resolution_y = COTE
    s.view_settings.view_transform = "AgX"; s.view_settings.look = "AgX - Medium High Contrast"; s.view_settings.exposure = 0.1
    s.render.threads_mode = "FIXED"; s.render.threads = int(os.environ.get("FILS", "2")); s.render.image_settings.file_format = "PNG"; s.render.image_settings.color_mode = "RGBA"
    s.render.filepath = sortie; bpy.ops.render.render(write_still=True)


HAUT = {"1": 3.6, "2": 7.1, "3": 10.5}
MUR = {"s": ("x", 1), "e": ("y", 1), "n": ("x", -1), "o": ("y", -1)}
P = {}
for cote, (axe, d) in MUR.items():
    for g, noms in (("plein", "123"), ("porte", "123") if cote in "se" else ("", ""), ("entree", "123") if cote == "e" else ("", "")):
        for n in noms: P[f"{g}_{cote}{n}"] = lambda m, axe=axe, d=d, g=g, n=n: pans(Mur(axe, d), m, HAUT[n], g)
    P[f"ruine_{cote}"] = lambda m, axe=axe, d=d: pans(Mur(axe, d), m, 1.5, "ruine")
for n in "123":
    P[f"colonnade{n}"] = lambda m, n=n: colonnade(m, {"1": 2.6, "2": 5.3, "3": 7.4}[n]); P[f"maison{n}"] = lambda m, n=n: maison(m, {"1": 3, "2": 6.5, "3": 12}[n])

if __name__ == "__main__":
    ou = sys.argv[1]; os.makedirs(ou, exist_ok=True)
    for nom in sys.argv[2:] or P: image(os.path.join(ou, nom + ".png"), P[nom])
