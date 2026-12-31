"""Tableaux du récit de Djéser, calculés avec Blender (module Python « bpy », gratuit) : aucune image extérieure, sauf le sable
(polyhaven.org, coast_sand_01, CC0) et les découpes du jeu.
Usage : python3 tableaux3d.py SCENE SORTIE.png [largeur] [échantillons]   (TEXTURES=dossier des textures)
"""
import bpy, math, os, random, sys
from mathutils import Vector

ICI = os.path.dirname(os.path.abspath(__file__))
JEU = os.path.join(ICI, "..", "..", "game", "assets")
TEX = os.environ.get("TEXTURES", "/tmp/bl/t")
random.seed(5)


def vide():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def mat(nom, couleur, blocs=None, rugueux=0.9, bosse=0.25, grain=9.0, usure=0.25, image=None, echelle=1.0, cube=False):
    """Pierre : teinte irrégulière, assises de blocs (longueur, hauteur en mètres), piqûres."""
    m = bpy.data.materials.new(nom); m.use_nodes = True
    n, l = m.node_tree.nodes, m.node_tree.links
    b = n["Principled BSDF"]; b.inputs["Roughness"].default_value = rugueux
    co = n.new("ShaderNodeNewGeometry").outputs["Position"]
    big = n.new("ShaderNodeTexNoise"); big.inputs["Scale"].default_value = 0.6; big.inputs["Detail"].default_value = 8
    fin = n.new("ShaderNodeTexNoise"); fin.inputs["Scale"].default_value = grain; fin.inputs["Detail"].default_value = 10; fin.inputs["Roughness"].default_value = 0.7
    for t in (big, fin): l.new(co, t.inputs["Vector"])
    c = couleur
    r = n.new("ShaderNodeValToRGB"); l.new(big.outputs["Fac"], r.inputs[0])
    r.color_ramp.elements[0].position, r.color_ramp.elements[1].position = 0.3, 0.7
    r.color_ramp.elements[0].color = (c[0] * (1 - usure), c[1] * (1 - usure * 1.15), c[2] * (1 - usure * 1.4), 1); r.color_ramp.elements[1].color = (*c, 1)
    teinte = r.outputs[0]
    haut = n.new("ShaderNodeMath"); haut.operation = "MULTIPLY"; l.new(fin.outputs["Fac"], haut.inputs[0]); haut.inputs[1].default_value = 0.35
    h = haut.outputs[0]
    if blocs:
        # Les briques se lisent en abscisse le long du mur (x + y) et en hauteur.
        sep = n.new("ShaderNodeSeparateXYZ"); l.new(co, sep.inputs[0])
        add = n.new("ShaderNodeMath"); l.new(sep.outputs[0], add.inputs[0]); l.new(sep.outputs[1], add.inputs[1])
        comb = n.new("ShaderNodeCombineXYZ"); l.new(add.outputs[0], comb.inputs[0]); l.new(sep.outputs[2], comb.inputs[1])
        br = n.new("ShaderNodeTexBrick"); l.new(comb.outputs[0], br.inputs["Vector"])
        br.inputs["Scale"].default_value = 1; br.inputs["Brick Width"].default_value, br.inputs["Row Height"].default_value = blocs
        br.inputs["Mortar Size"].default_value = 0.007; br.inputs["Mortar Smooth"].default_value = 0.6
        br.inputs["Color1"].default_value, br.inputs["Color2"].default_value, br.inputs["Mortar"].default_value = (1, 1, 1, 1), (0.84, 0.82, 0.78, 1), (0.42, 0.38, 0.32, 1)
        mul = n.new("ShaderNodeMix"); mul.data_type = "RGBA"; mul.blend_type = "MULTIPLY"; mul.inputs[0].default_value = 1
        l.new(teinte, mul.inputs[6]); l.new(br.outputs["Color"], mul.inputs[7]); teinte = mul.outputs[2]
        j = n.new("ShaderNodeMath"); j.operation = "SUBTRACT"; l.new(h, j.inputs[0]); l.new(br.outputs["Fac"], j.inputs[1]); h = j.outputs[0]
    if image:
        im = n.new("ShaderNodeTexImage"); im.image = bpy.data.images.load(image)
        if cube: im.projection, im.projection_blend = "BOX", 0.15
        mp = n.new("ShaderNodeMapping"); mp.inputs["Scale"].default_value = (echelle,) * 3; l.new(co, mp.inputs[0]); l.new(mp.outputs[0], im.inputs[0])
        g = n.new("ShaderNodeMix"); g.data_type = "RGBA"; g.blend_type = "MULTIPLY"; g.inputs[0].default_value = 1
        l.new(im.outputs[0], g.inputs[6]); g.inputs[7].default_value = (*c, 1); teinte = g.outputs[2]
    bo = n.new("ShaderNodeBump"); bo.inputs["Strength"].default_value = bosse; bo.inputs["Distance"].default_value = 0.03; l.new(h, bo.inputs["Height"])
    l.new(bo.outputs[0], b.inputs["Normal"]); l.new(teinte, b.inputs["Base Color"])
    return m


def boite(x0, y0, z0, x1, y1, z1, m, biseau=0.012, tourne=None):
    me = bpy.data.meshes.new("b"); o = bpy.data.objects.new("b", me); bpy.context.collection.objects.link(o)
    c = Vector(((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2)); d = Vector(((x1 - x0) / 2, (y1 - y0) / 2, (z1 - z0) / 2))
    v = [(sx * d.x, sy * d.y, sz * d.z) for sz in (-1, 1) for sy in (-1, 1) for sx in (-1, 1)]
    me.from_pydata(v, [], [(0, 2, 3, 1), (4, 5, 7, 6), (0, 1, 5, 4), (2, 6, 7, 3), (0, 4, 6, 2), (1, 3, 7, 5)]); me.materials.append(m)
    o.location = c
    if tourne: o.rotation_euler = tourne
    if biseau:
        k = o.modifiers.new("b", "BEVEL"); k.width = biseau; k.segments = 2
    return o


def tour(profil, x, y, m, cotes=17, creux=0.09, n=204):
    """Colonne fasciculée : profil [(z, rayon)], tiges de roseau arrondies autour."""
    v, f = [], []
    for z, r in profil:
        for i in range(n):
            a = i / n * math.tau
            t = (a * cotes / math.tau) % 1
            rr = r * (1 - creux + creux * math.sqrt(max(0, 1 - (2 * t - 1) ** 2)))
            v.append((x + rr * math.cos(a), y + rr * math.sin(a), z))
    for k in range(len(profil) - 1):
        for i in range(n): f.append((k * n + i, k * n + (i + 1) % n, (k + 1) * n + (i + 1) % n, (k + 1) * n + i))
    f.append(tuple((len(profil) - 1) * n + i for i in range(n)))
    me = bpy.data.meshes.new("c"); me.from_pydata(v, [], f); me.materials.append(m)
    me.polygons.foreach_set("use_smooth", [True] * len(me.polygons))
    o = bpy.data.objects.new("c", me); bpy.context.collection.objects.link(o); return o


def rondin(x0, x1, y, z, r, m, axe="x"):
    bpy.ops.mesh.primitive_cylinder_add(vertices=40, radius=r, depth=abs(x1 - x0), location=((x0 + x1) / 2, y, z) if axe == "x" else (y, (x0 + x1) / 2, z), rotation=(0, math.pi / 2, 0) if axe == "x" else (math.pi / 2, 0, 0))
    o = bpy.context.object; o.data.materials.append(m); bpy.ops.object.shade_smooth(); return o


def granit_rose():
    """Granit d'Assouan : grains roses, gris et noirs."""
    m = bpy.data.materials.new("granit"); m.use_nodes = True; n, l = m.node_tree.nodes, m.node_tree.links; b = n["Principled BSDF"]
    co = n.new("ShaderNodeNewGeometry").outputs["Position"]
    v = n.new("ShaderNodeTexVoronoi"); v.inputs["Scale"].default_value = 44; l.new(co, v.inputs["Vector"])
    sp = n.new("ShaderNodeSeparateColor"); l.new(v.outputs["Color"], sp.inputs[0]); r = n.new("ShaderNodeValToRGB"); l.new(sp.outputs[0], r.inputs[0]); r.color_ramp.interpolation = "CONSTANT"
    for k, (p, c) in enumerate(((0, (0.10, 0.06, 0.055)), (0.14, (0.42, 0.19, 0.145)), (0.45, (0.55, 0.27, 0.20)), (0.74, (0.62, 0.38, 0.30)), (0.92, (0.45, 0.36, 0.33)))):
        e = r.color_ramp.elements[k] if k < 2 else r.color_ramp.elements.new(p); e.position = p; e.color = (*c, 1)
    g = n.new("ShaderNodeTexNoise"); g.inputs["Scale"].default_value = 1.3; g.inputs["Detail"].default_value = 6; l.new(co, g.inputs["Vector"])
    w = n.new("ShaderNodeMapRange"); l.new(g.outputs["Fac"], w.inputs[0]); w.inputs[1].default_value, w.inputs[2].default_value, w.inputs[3].default_value, w.inputs[4].default_value = 0.3, 0.7, 0.62, 1.1
    mu = n.new("ShaderNodeVectorMath"); mu.operation = "SCALE"; l.new(r.outputs[0], mu.inputs[0]); l.new(w.outputs[0], mu.inputs["Scale"]); l.new(mu.outputs[0], b.inputs["Base Color"])
    f = n.new("ShaderNodeTexNoise"); f.inputs["Scale"].default_value = 14; f.inputs["Detail"].default_value = 8; l.new(co, f.inputs["Vector"])
    bo = n.new("ShaderNodeBump"); bo.inputs["Strength"].default_value = 0.35; bo.inputs["Distance"].default_value = 0.03; l.new(f.outputs["Fac"], bo.inputs["Height"]); l.new(bo.outputs[0], b.inputs["Normal"]); b.inputs["Roughness"].default_value = 0.6
    return m


def terrain(taille, m, haut=0.12, freq=0.25, pas=0.35, creux=None, centre=(0, 0)):
    n = min(400, int(taille / pas)); from mathutils import noise
    v, f = [], []
    for j in range(n + 1):
        for i in range(n + 1):
            x, y = centre[0] + (i / n - 0.5) * taille, centre[1] + (j / n - 0.5) * taille
            z = noise.fractal((x * freq, y * freq, 3.3), 1.0, 2.0, 4) * haut
            if creux: z += creux(x, y)
            v.append((x, y, z))
    for j in range(n):
        for i in range(n): a = j * (n + 1) + i; f.append((a, a + 1, a + n + 2, a + n + 1))
    me = bpy.data.meshes.new("t"); me.from_pydata(v, [], f); me.materials.append(m); me.polygons.foreach_set("use_smooth", [True] * len(me.polygons))
    o = bpy.data.objects.new("t", me); bpy.context.collection.objects.link(o); return o


def decoupe(chemin, x, y, z, haut, vers, m_nom="p", lumiere=0.0):
    """Une image détourée debout, tournée vers la caméra."""
    im = bpy.data.images.load(chemin); w, h = im.size; larg = haut * w / h
    me = bpy.data.meshes.new("i"); me.from_pydata([(-larg / 2, 0, 0), (larg / 2, 0, 0), (larg / 2, 0, haut), (-larg / 2, 0, haut)], [], [(0, 1, 2, 3)])
    uv = me.uv_layers.new(); 
    for k, c in enumerate([(0, 0), (1, 0), (1, 1), (0, 1)]): uv.data[k].uv = c
    m = bpy.data.materials.new(m_nom); m.use_nodes = True; n, l = m.node_tree.nodes, m.node_tree.links
    t = n.new("ShaderNodeTexImage"); t.image = im; b = n["Principled BSDF"]; b.inputs["Roughness"].default_value = 0.95
    l.new(t.outputs[0], b.inputs["Base Color"]); l.new(t.outputs[1], b.inputs["Alpha"])
    if lumiere: l.new(t.outputs[0], b.inputs["Emission Color"]); b.inputs["Emission Strength"].default_value = lumiere
    me.materials.append(m); o = bpy.data.objects.new("i", me); bpy.context.collection.objects.link(o); o.location = (x, y, z)
    o.rotation_euler = (0, 0, math.atan2(vers[1] - y, vers[0] - x) + math.pi / 2); return o


def camera(ou, vers, focale=28):
    c = bpy.data.cameras.new("c"); c.lens = focale; c.clip_end = 20000; o = bpy.data.objects.new("c", c); bpy.context.collection.objects.link(o)
    o.location = ou; o.rotation_euler = (Vector(vers) - Vector(ou)).to_track_quat("-Z", "Y").to_euler(); bpy.context.scene.camera = o; return o


def soleil(vers, force=5, couleur=(1, 0.86, 0.66), angle=0.6):
    s = bpy.data.lights.new("s", "SUN"); s.energy = force; s.color = couleur; s.angle = math.radians(angle); o = bpy.data.objects.new("s", s)
    bpy.context.collection.objects.link(o); o.rotation_euler = Vector(vers).to_track_quat("-Z", "Y").to_euler()


def lampe(ou, watts, couleur=(1, 0.62, 0.28), taille=0.08):
    s = bpy.data.lights.new("l", "POINT"); s.energy = watts; s.color = couleur; s.shadow_soft_size = taille
    o = bpy.data.objects.new("l", s); o.location = ou; bpy.context.collection.objects.link(o)


def ciel(haut, bas, force=1.0):
    w = bpy.data.worlds.new("w"); bpy.context.scene.world = w; w.use_nodes = True; n, l = w.node_tree.nodes, w.node_tree.links
    t = n.new("ShaderNodeTexCoord"); s = n.new("ShaderNodeSeparateXYZ"); r = n.new("ShaderNodeValToRGB")
    l.new(t.outputs["Generated"], s.inputs[0]); l.new(s.outputs[2], r.inputs[0])
    r.color_ramp.elements[0].color, r.color_ramp.elements[1].color = (*bas, 1), (*haut, 1); r.color_ramp.elements[1].position = 0.45
    l.new(r.outputs[0], n["Background"].inputs[0]); n["Background"].inputs[1].default_value = force


def rendre(sortie, large=1920, ech=96, expo=0.0):
    s = bpy.context.scene; s.render.engine = "CYCLES"; s.cycles.samples = ech; s.cycles.use_denoising = True; s.cycles.max_bounces = 6
    s.render.resolution_x, s.render.resolution_y = large, large * 9 // 16; s.view_settings.view_transform = "AgX"; s.view_settings.look = "AgX - Medium High Contrast"
    s.view_settings.exposure = expo; s.render.threads_mode = "FIXED"; s.render.threads = int(os.environ.get("FILS", "4"))
    s.render.filepath = sortie; s.render.image_settings.file_format = "PNG"; bpy.ops.render.render(write_still=True)


CALC = (0.80, 0.70, 0.54); VIEUX = (0.62, 0.50, 0.35)
SABLE = lambda c=(1.75, 1.45, 1.05): mat("sable", c, image=os.path.join(TEX, "coast_sand_01_Diffuse.jpg"), echelle=0.22, bosse=0.4, grain=14)


def colonnade():
    p = mat("calcaire", CALC, (0.62, 0.26)); col = mat("colonne", (0.84, 0.75, 0.60), bosse=0.15); sol = mat("dalles", (0.70, 0.60, 0.45), bosse=0.3); toit = mat("toit", (0.70, 0.42, 0.28), bosse=0.2)
    L, H = 54, 6.6
    boite(-9, -4, -0.3, 9, L + 4, 0, sol, 0)
    for k in range(14):
        for j in range(4): boite(-3 + j * 1.5 + 0.006, k * 4 - 2 + 0.006 + j % 2, -0.05, -1.5 + j * 1.5 - 0.006, k * 4 + 2 - 0.006 + j % 2, 0.02 + random.random() * 0.008, sol, 0.015)
    pas = 2.65
    for c in (-1, 1):
        # Mur du fond, percé en haut de fentes par où entre le soleil.
        boite(min(c * 5.4, c * 6.2), -4, 0, max(c * 5.4, c * 6.2), L, H - 1.5, p, 0)
        boite(min(c * 5.4, c * 6.2), -4, H - 0.35, max(c * 5.4, c * 6.2), L, H, p, 0)
        for k in range(20):
            y = 1.2 + k * pas
            boite(min(c * 5.4, c * 6.2), y + 0.55, H - 1.5, max(c * 5.4, c * 6.2), y + pas - 0.55 - 0.45, H - 0.35, p, 0)
            boite(min(c * 2.35, c * 5.5), y - 0.42, 0, max(c * 2.35, c * 5.5), y + 0.42, H, p, 0.01)
            tour([(0, 0.62), (0.18, 0.62), (0.2, 0.55), (1.5, 0.54), (4.5, 0.47), (H - 0.62, 0.43), (H - 0.6, 0.43)], c * 2.2, y, col)
            boite(c * 2.2 - 0.52, y - 0.52, H - 0.6, c * 2.2 + 0.52, y + 0.52, H, col, 0.02)
    y = -3
    while y < L + 1:
        rondin(-6, 6, y, H + 0.16, 0.2, toit); y += 0.4
    boite(-9, -4, H + 0.2, 9, L + 2, H + 0.7, p, 0)
    ciel((0.25, 0.45, 0.85), (0.9, 0.8, 0.62), 1.3); soleil((0.80, 0.18, -0.62), 9)
    lampe((0, 0.5, 5.2), 130, (1, 0.85, 0.65), 1.2)
    for y in (9, 17, 26, 36): lampe((0, y, 5.0), 60, (1, 0.83, 0.62), 1.0)
    cam = (0.45, 2.5, 1.7); camera(cam, (-0.25, 16, 3.1), 24)
    decoupe(os.path.join(JEU, "recit/djeser/carnet/pretre.png"), -0.9, 6.5, 0.02, 1.72, cam) if os.path.exists(os.path.join(JEU, "recit/djeser/carnet/pretre.png")) else None
    return 0.55


def coffre_serdab(p, trous=True):
    """Le coffre de pierre penché contre la face nord ; deux trous ronds à hauteur des yeux."""
    pente = math.radians(-13)
    o = boite(-1.35, 0, 0, 1.35, 2.6, 2.75, p, 0.02)
    if trous:
        for x in (-0.21, 0.21):
            bpy.ops.mesh.primitive_cylinder_add(vertices=48, radius=0.085, depth=1.2, location=(x, 0, 1.62), rotation=(math.pi / 2, 0, 0)); t = bpy.context.object
            k = o.modifiers.new("t", "BOOLEAN"); k.object = t; k.operation = "DIFFERENCE"; k.solver = "EXACT"; t.hide_render = True
        bpy.ops.mesh.primitive_cube_add(size=1, location=(0, 1.45, 1.35)); t = bpy.context.object; t.scale = (1.5, 2.0, 2.2)
        k = o.modifiers.new("s", "BOOLEAN"); k.object = t; k.operation = "DIFFERENCE"; k.solver = "EXACT"; t.hide_render = True
    return o


def face_nord(p, ruine=0):
    """Pied de la pyramide : assises en retrait, penchées de 16 degrés environ, irrégulières quand elle est en ruine."""
    for k in range(34):
        z = k * 0.42; y = 2.3 + z * 0.29
        x = -16
        while x < 16:
            l = random.uniform(0.7, 1.4); d = random.uniform(0, ruine) if ruine else 0
            if not (ruine and random.random() < 0.10 * ruine): boite(x + 0.008, y + d, z, x + l - 0.008, y + 3, z + 0.415, p, 0.012 + 0.05 * bool(ruine))
            x += l


def serdab(ruine=0, sable=None):
    p = mat("calcaire", VIEUX if ruine else CALC, None, bosse=0.6 + 0.3 * bool(ruine), usure=0.4); q = mat("fin", (0.72, 0.6, 0.44) if ruine else (0.86, 0.77, 0.62), usure=0.35, bosse=0.4 + 0.2 * bool(ruine))
    face_nord(p, 0.35 if ruine else 0); coffre_serdab(q)
    if not ruine:
        for c in (-1, 1): boite(c * 1.95 - 0.35, -0.55, 0, c * 1.95 + 0.35, 2.6, 2.3, q, 0.02)
        boite(-10, -9, -0.2, 10, 3, 0.02, mat("dalles", (0.74, 0.64, 0.48), bosse=0.3), 0)
    s = SABLE()
    if sable is not None:
        terrain(40, s, 0.16, 0.5, 0.14, lambda x, y: sable * math.exp(-((x) / 9) ** 2) * min(1, max(0, (y + 9) / 9)) + (0.25 if sable < 1 else 0.3) - (0 if sable > 1 else 0.5 * math.exp(-(x / 2.6) ** 2 - ((y + 1.2) / 2.2) ** 2)))
        for k in range(46):
            x, y = random.uniform(-8, 8), random.uniform(-6, 0.5); t = random.uniform(0.12, 0.42)
            if abs(x) < 2.2 and y > -4: continue
            boite(x - t, y - t * 0.7, 0.15, x + t, y + t * 0.7, 0.2 + t, p, 0.04, (random.uniform(-0.4, 0.4), random.uniform(-0.4, 0.4), random.uniform(0, 3)))
    else: terrain(120, s, 0.1, 0.2, 0.4, lambda x, y: -0.18)
    ciel((0.18, 0.38, 0.80), (0.86, 0.78, 0.62), 0.9); soleil((-0.72, 0.62, -0.62), 6)
    camera((2.1, -5.6, 1.7), (0.0, 1.2, 1.75), 32)
    return -0.75


def statue():
    """Dans le serdab : le roi assis, éclairé par les deux trous."""
    p = mat("fin", (0.66, 0.55, 0.40), (0.9, 0.5), bosse=0.3)
    boite(-1.4, 2.0, -0.2, 1.4, 2.4, 3, p, 0); boite(-1.4, -2, -0.2, 1.4, 2.4, 0, p, 0); boite(-1.4, -2, 2.5, 1.4, 2.4, 2.8, p, 0)
    for c in (-1, 1): boite(c * 1.3 - 0.2, -2, 0, c * 1.3 + 0.2, 2.4, 2.6, p, 0)
    cam = (0.32, -1.55, 1.52); decoupe(os.path.join(JEU, "recit/djeser/carnet/djeser.webp"), 0, 1.0, 0, 1.46, cam)
    ciel((0.05, 0.05, 0.06), (0.05, 0.05, 0.06), 0.4)
    for x in (-0.21, 0.21):
        s = bpy.data.lights.new("r", "SPOT"); s.energy = 260; s.color = (1, 0.84, 0.6); s.spot_size = math.radians(15); s.spot_blend = 0.5; s.shadow_soft_size = 0.02
        o = bpy.data.objects.new("r", s); o.location = (x * 1.8, -1.9, 2.2); bpy.context.collection.objects.link(o)
        o.rotation_euler = (Vector((x * 0.55, 1.0, 1.08)) - o.location).to_track_quat("-Z", "Y").to_euler()
    lampe((0.9, -1.0, 2.2), 5, (0.7, 0.8, 1), 0.4)
    camera(cam, (0, 1, 0.98), 34); return 0.3


def mur_graffiti():
    p = mat("calcaire", (0.80, 0.69, 0.52), (1.35, 0.52), bosse=0.35, usure=0.32)
    boite(-6, 0, -1, 6, 0.6, 5, p, 0); boite(-6, -6, -0.3, 6, 0.6, 0, p, 0)
    ciel((0.3, 0.4, 0.6), (0.5, 0.45, 0.4), 0.35); lampe((-2.2, -0.9, 2.5), 95, (1, 0.70, 0.40), 0.05); lampe((3.2, -2.4, 2.8), 60, (1, 0.82, 0.62), 0.6)
    camera((0.25, -3.1, 1.75), (0, 0, 1.75), 30); return 0.4


def socle():
    """Socle de la statue du roi : deux pieds brisés, inscriptions gravées à l'avant (textes en creux, image faite par images.py)."""
    q = mat("calcaire", (0.78, 0.67, 0.50), bosse=0.3); n, l = q.node_tree.nodes, q.node_tree.links
    im = n.new("ShaderNodeTexImage"); im.image = bpy.data.images.load("/tmp/bl/socle_texte.png"); im.extension = "CLIP"
    co = n.new("ShaderNodeNewGeometry").outputs["Position"]; sep = n.new("ShaderNodeSeparateXYZ"); l.new(co, sep.inputs[0])
    def lin(s, a, b):
        m = n.new("ShaderNodeMapRange"); m.clamp = False; l.new(s, m.inputs[0]); m.inputs[1].default_value, m.inputs[2].default_value = a, b; return m.outputs[0]
    cb = n.new("ShaderNodeCombineXYZ"); l.new(lin(sep.outputs[0], -1.0, 1.0), cb.inputs[0]); l.new(lin(sep.outputs[2], 0.12, 0.62), cb.inputs[1]); l.new(cb.outputs[0], im.inputs[0])
    av = n.new("ShaderNodeMath"); av.operation = "LESS_THAN"; l.new(sep.outputs[1], av.inputs[0]); av.inputs[1].default_value = -0.44
    f = n.new("ShaderNodeMath"); f.operation = "MULTIPLY"; l.new(im.outputs[0], f.inputs[0]); l.new(av.outputs[0], f.inputs[1])
    b = n["Principled BSDF"]; old = b.inputs["Base Color"].links[0].from_socket; mx = n.new("ShaderNodeMix"); mx.data_type = "RGBA"; l.new(f.outputs[0], mx.inputs[0]); l.new(old, mx.inputs[6]); mx.inputs[7].default_value = (0.27, 0.17, 0.09, 1); l.new(mx.outputs[2], b.inputs["Base Color"])
    bo = n.new("ShaderNodeBump"); bo.invert = True; bo.inputs["Strength"].default_value = 1; bo.inputs["Distance"].default_value = 0.03; l.new(f.outputs[0], bo.inputs["Height"]); l.new(b.inputs["Normal"].links[0].from_socket, bo.inputs["Normal"]); l.new(bo.outputs[0], b.inputs["Normal"])
    boite(-1.0, -0.45, 0, 1.0, 1.0, 0.72, q, 0.02)
    # Il ne reste des pieds que deux arrachements de pierre.
    for c in (-1, 1):
        o = boite(c * 0.27 - 0.13, -0.28, 0.70, c * 0.27 + 0.13, 0.42, 0.84, q, 0.0); a = o.modifiers.new("d", "SUBSURF"); a.levels = a.render_levels = 5
        t = bpy.data.textures.new("n", "CLOUDS"); t.noise_scale = 0.12; e = o.modifiers.new("e", "DISPLACE"); e.texture = t; e.texture_coords = "GLOBAL"; e.strength = 0.09; e.mid_level = 0.5
    p = mat("ruine", VIEUX, bosse=0.6)
    for k in range(26):
        x, y, t = random.uniform(-5, 5), random.uniform(1.8, 7), random.uniform(0.15, 0.5); boite(x - t, y - t, 0, x + t, y + t, t * 1.3, p, 0.05, (random.uniform(-0.3, 0.3), random.uniform(-0.3, 0.3), random.uniform(0, 3)))
    terrain(60, SABLE(), 0.12, 0.6, 0.16, lambda x, y: 0.02)
    ciel((0.18, 0.38, 0.8), (0.88, 0.78, 0.6), 0.8); soleil((0.85, 0.42, -0.6), 6); camera((0.35, -2.9, 1.05), (0, 0, 0.47), 36); return 0.0


def entree(part):
    """L'entrée de l'enceinte vue du sud-est : éboulée (0), puis relevée (1)."""
    p = mat("calcaire", (0.74, 0.62, 0.45), (0.55, 0.26), bosse=0.4); nu = mat("bloc", (0.70, 0.58, 0.41), bosse=0.5)
    H = 10.5
    def pan(x0, x1, y0, y1, h):
        if h > 0.2: boite(x0, y0, -0.3, x1, y1, h, p, 0.02)
    x = -34
    while x < 34:
        h = H if part else max(0.3, 1.6 + 1.5 * math.sin(x * 0.5) + random.uniform(-0.7, 0.9)); 
        if part and x < -22: h = max(2, H - (-22 - x) * 0.9)
        porte = -1.0 <= x < 1.0
        if porte:
            if part: boite(x, 0, 6.2, x + 1, 3, H, p, 0.02)
        else:
            bast = -5 <= x < 5; k = int((x + 34) // 1) % 4
            pan(x, x + 1.0, (-1.6 if bast else 0) + (0 if k < 2 else 0.55 if k == 2 else 0.55), 4, h)
        x += 1
    if not part:
        for k in range(170):
            t = random.uniform(0.14, 0.42); a, y = random.uniform(-24, 24), -abs(random.gauss(1.5, 4)) - 0.6
            boite(a - t * 1.4, y - t, 0.0, a + t * 1.4, y + t, t * 1.5, nu, 0.04, (random.uniform(-0.5, 0.5), random.uniform(-0.5, 0.5), random.uniform(0, 3)))
    # La pyramide usée, derrière.
    r = mat("pyr", (0.66, 0.53, 0.36), (2.6, 1.0), bosse=1.0)
    for k, (w, d, h0, h1) in enumerate(((121, 109, 0, 11), (104, 92, 11, 21.5), (86, 75, 21.5, 31.5), (68, 57, 31.5, 41.5), (50, 40, 41.5, 51), (31, 22, 51, 60))):
        o = boite(-75 - w / 2, 175 - d / 2, h0, -75 + w / 2, 175 + d / 2, h1, r, 0); m = o.modifiers.new("d", "SUBSURF"); m.subdivision_type = "SIMPLE"; m.levels = m.render_levels = 5
        t = bpy.data.textures.new("n", "CLOUDS"); t.noise_scale = 4; e = o.modifiers.new("e", "DISPLACE"); e.texture = t; e.texture_coords = "GLOBAL"; e.strength = 5; e.mid_level = 0.72
    terrain(460, SABLE(), 1.0, 0.05, 1.2, lambda x, y: -0.6)
    terrain(60, SABLE(), 0.25, 0.3, 0.18, lambda x, y: 0.0, (0, -14))
    ciel((0.16, 0.36, 0.8), (0.88, 0.8, 0.66), 0.85); soleil((-0.55, 0.7, -0.62), 5.5)
    cam = (11, -26, 2.6); camera(cam, (-4, 6, 6.2), 25); return 0.0


def echafaudages():
    r = mat("pyr", (0.70, 0.56, 0.38), (1.9, 0.8), bosse=1.0); bois = mat("tube", (0.36, 0.24, 0.13), bosse=0.1); plan = mat("planche", (0.55, 0.38, 0.2), bosse=0.2)
    gr = ((121, 109, 0, 11), (104, 92, 11, 21.5), (86, 75, 21.5, 31.5), (68, 57, 31.5, 41.5), (50, 40, 41.5, 51), (31, 22, 51, 60))
    for w, d, h0, h1 in gr:
        o = boite(-w / 2, -d / 2, h0, w / 2, d / 2, h1, r, 0); m = o.modifiers.new("d", "SUBSURF"); m.subdivision_type = "SIMPLE"; m.levels = m.render_levels = 6
        t = bpy.data.textures.new("n", "CLOUDS"); t.noise_scale = 3.5; e = o.modifiers.new("e", "DISPLACE"); e.texture = t; e.texture_coords = "GLOBAL"; e.strength = 5; e.mid_level = 0.75
    V, F = [], []
    def tige(a, b, r0=0.07):
        a, b = Vector(a), Vector(b); d = (b - a).normalized(); u = d.orthogonal().normalized() * r0; w = d.cross(u); k = len(V)
        for q in (a, b): V.extend([q + u, q + w, q - u, q - w])
        for i in range(4): F.append((k + i, k + (i + 1) % 4, k + 4 + (i + 1) % 4, k + 4 + i))
    for (w, d, h0, h1), (x0, x1) in zip(gr[:5], ((-52, 20), (-44, 30), (-36, 34), (-18, 32), (-10, 24))):
        y = -d / 2 - 1.2; x = x0; n = 0
        while x <= x1:
            for q in (y, y - 1.6): tige((x, q, h0 - 0.5), (x, q, h1 + 1.5))
            z = h0 + 2
            while z < h1 + 1.5:
                tige((x, y, z), (x, y - 1.6, z))
                if x + 2.4 <= x1:
                    for q in (y, y - 1.6): tige((x, q, z), (x + 2.4, q, z), 0.055)
                    if n % 3 == 0: tige((x, y - 1.6, z - 2), (x + 2.4, y - 1.6, z), 0.05)
                    if int(z) % 4 == 0 or z < h0 + 3: boite(x, y - 1.55, z, x + 2.4, y - 0.05, z + 0.08, plan, 0)
                z += 2
            x += 2.4; n += 1
    me = bpy.data.meshes.new("e"); me.from_pydata([tuple(v) for v in V], [], F); me.materials.append(bois); bpy.context.collection.objects.link(bpy.data.objects.new("e", me))
    for k in range(260):
        t = random.uniform(0.3, 1.1); x, y = random.uniform(-80, 80), -58 - abs(random.gauss(0, 14)); boite(x - t, y - t, -0.3, x + t, y + t, t, r, 0.08, (random.uniform(-0.4, 0.4), random.uniform(-0.4, 0.4), random.uniform(0, 3)))
    terrain(700, SABLE(), 1.4, 0.03, 1.8, lambda x, y: -0.4)
    ciel((0.16, 0.36, 0.8), (0.88, 0.8, 0.66), 0.85); soleil((0.75, 0.75, -0.6), 5.5); camera((-52, -128, 9), (-2, 0, 26), 26); return 0.0


def suite():
    """Djéser, Meïdoum, la rhomboïdale, la rouge et Khéops, à la même échelle, au couchant."""
    c = mat("pyr", (0.78, 0.62, 0.42), (3.5, 1.4), bosse=0.5); W = 0
    def pyr(x, base, niveaux):
        v, f = [], []
        for z, r in niveaux: v += [(x - r, -r, z), (x + r, -r, z), (x + r, r, z), (x - r, r, z)]
        for k in range(len(niveaux) - 1):
            for i in range(4): f.append((k * 4 + i, k * 4 + (i + 1) % 4, k * 4 + 4 + (i + 1) % 4, k * 4 + 4 + i))
        f.append(tuple((len(niveaux) - 1) * 4 + i for i in range(4)))
        me = bpy.data.meshes.new("p"); me.from_pydata(v, [], f); me.materials.append(c); bpy.context.collection.objects.link(bpy.data.objects.new("p", me))
    n = []
    for w, h0, h1 in ((115, 0, 11), (98, 11, 21.5), (81, 21.5, 31.5), (64, 31.5, 41.5), (47, 41.5, 51.5), (30, 51.5, 62)): n += [(h0, w / 2), (h1, w / 2 - 2.6)]
    X = [-430, -262, -72, 140, 385]
    pyr(X[0], 0, n); pyr(X[1], 0, [(0, 72), (92, 0.6)]); pyr(X[2], 0, [(0, 94.5), (47, 62), (105, 0.6)]); pyr(X[3], 0, [(0, 110), (105, 0.6)]); pyr(X[4], 0, [(0, 115.2), (146.6, 0.6)])
    terrain(2600, SABLE((1.7, 1.25, 0.85)), 10, 0.006, 7, lambda x, y: -4)
    ciel((0.10, 0.20, 0.48), (1.0, 0.50, 0.20), 1.0); soleil((0.86, 0.42, -0.20), 5, (1, 0.62, 0.34), 1.2)
    camera((0, -1250, 60), (0, 0, 120), 36); return 0.2


def lisse(o):
    bpy.context.view_layer.objects.active = o; o.select_set(True); bpy.ops.object.shade_smooth(); return o


def momie(m, bande, couche):
    """Le corps du roi, enveloppé de lin : pieds en bas quand il descend, puis allongé sur une natte. Origine aux pieds."""
    pieces = []
    n = 96; v, f = [], []
    # (hauteur, demi-largeur, demi-épaisseur) des pieds à la tête.
    profil = [(0.0, 0.09, 0.13), (0.05, 0.12, 0.16), (0.12, 0.115, 0.12), (0.30, 0.13, 0.11), (0.48, 0.15, 0.12), (0.75, 0.185, 0.14), (0.92, 0.20, 0.145), (1.08, 0.195, 0.14), (1.28, 0.235, 0.15), (1.40, 0.235, 0.14), (1.47, 0.17, 0.12), (1.51, 0.095, 0.095), (1.56, 0.10, 0.11), (1.64, 0.115, 0.125), (1.71, 0.105, 0.115), (1.76, 0.06, 0.07), (1.775, 0.01, 0.01)]
    for k in range(len(profil) - 1):
        for t in range(6):
            u = t / 6; (z0, a0, b0), (z1, a1, b1) = profil[k], profil[k + 1]; w = u * u * (3 - 2 * u)
            z, a, b = z0 + (z1 - z0) * u, a0 + (a1 - a0) * w, b0 + (b1 - b0) * w
            for i in range(n):
                q = i / n * math.tau; plis = 1 + 0.018 * (((z * 11 + math.sin(q) * 0.55 * (1 if int(z * 5.5) % 2 else -1)) % 1) - 0.5)
                v.append((a * plis * math.cos(q), b * plis * math.sin(q), z))
    r = len(v) // n
    for k in range(r - 1):
        for i in range(n): f.append((k * n + i, k * n + (i + 1) % n, (k + 1) * n + (i + 1) % n, (k + 1) * n + i))
    f.append(tuple(range(n))); f.append(tuple((r - 1) * n + i for i in range(n)))
    me = bpy.data.meshes.new("m"); me.from_pydata(v, [], f); me.materials.append(m); o = bpy.data.objects.new("m", me); bpy.context.collection.objects.link(o); pieces.append(lisse(o))
    for z, a, b in ((0.34, 0.138, 0.116), (0.72, 0.184, 0.142), (1.12, 0.206, 0.146), (1.36, 0.24, 0.15)):
        bpy.ops.mesh.primitive_torus_add(major_radius=1, minor_radius=0.016 / a, major_segments=64, location=(0, 0, z)); t = bpy.context.object; t.scale = (a, b, a); t.data.materials.append(bande); pieces.append(lisse(t))
    base = bpy.data.objects.new("corps", None); bpy.context.collection.objects.link(base)
    for x in pieces: x.parent = base
    if couche: base.rotation_euler = (0, -math.pi / 2, 0)
    return base


HAUT_TROU, OU_TROU, RAYON = 3.15, 0.62, 0.52


def caveau(mode):
    """Fond du grand puits, coupé par le milieu : le caveau de granit, son ouverture ronde, la salle de manœuvre et les cordes.
    « a » : caveau vide ; « b » : le roi y repose ; « corps » et « bouchon » : la pièce seule, à sa place finale (fond transparent)."""
    lin = mat("lin", (0.86, 0.79, 0.64), bosse=0.25, grain=60, usure=0.10); bande = mat("bande", (0.66, 0.50, 0.30), bosse=0.2, grain=40)
    corde = mat("corde", (0.50, 0.36, 0.20), bosse=0.6, grain=60)
    gr = granit_rose()
    s = bpy.context.scene
    if mode == "corps":
        momie(lin, bande, False).location = (OU_TROU, 0, 0.62)
    elif mode == "bouchon":
        bpy.ops.mesh.primitive_cylinder_add(vertices=96, radius=RAYON - 0.03, depth=1.55, location=(OU_TROU, 0, HAUT_TROU - 0.95 + 1.55 / 2)); o = bpy.context.object; o.data.materials.append(gr)
        k = o.modifiers.new("b", "BEVEL"); k.width = 0.05; k.segments = 4; lisse(o)
        for z in (2.65 + 0.75, 2.65 + 0.9):
            bpy.ops.mesh.primitive_torus_add(major_radius=RAYON - 0.02, minor_radius=0.032, major_segments=96, location=(OU_TROU, 0, z)); t = bpy.context.object; t.data.materials.append(corde); lisse(t)
    else:
        taille = mat("coupe", (0.50, 0.33, 0.19), bosse=1.0, grain=3.2, usure=0.75)
        mur = mat("mur", (1.0, 0.80, 0.56), image=os.path.join(TEX, "beige_wall_001_Diffuse.jpg"), echelle=0.3, cube=True, bosse=0.9, grain=7); bois = mat("bois", (0.42, 0.24, 0.12), bosse=0.5, grain=16, usure=0.4)
        calc = mat("calcaire", CALC, (0.9, 0.42), bosse=0.4)
        # Le rocher coupé, de part et d'autre du puits de sept mètres, et le fond du puits.
        boite(-14, 0, -4, -3.5, 7, 14, taille, 0); boite(3.5, 0, -4, 14, 7, 14, taille, 0); boite(-3.5, 0, -4, 3.5, 7, -0.02, taille, 0)
        boite(-3.5, 3.5, 0, 3.5, 7, 14, mur, 0)
        for x in (-3.5, 3.5): boite(x - 0.03, 0.02, 0, x + 0.03, 3.5, 14, mur, 0)
        # Caveau : assises de gros blocs, dalles de couverture d'un mètre.
        j = 0.012
        def rang(x0, x1, y0, y1, z0, z1, n):
            for i in range(n): a = x0 + (x1 - x0) * i / n; boite(a + j / 2, y0, z0 + j / 2, a + (x1 - x0) / n - j / 2, y1, z1 - j / 2, gr, 0.025)
        rang(-2.75, 2.75, 0, 2.6, 0, 0.5, 4)
        for k in range(4):
            z0, z1 = 0.5 + k * 0.4125, 0.5 + (k + 1) * 0.4125
            boite(-2.75, 0, z0 + j / 2, -1.5, 1.7, z1 - j / 2, gr, 0.025); boite(1.5, 0, z0 + j / 2, 2.75, 1.7, z1 - j / 2, gr, 0.025)
            rang(-2.75 + (k % 2) * 0.3, 2.45 + (k % 2) * 0.3, 1.0, 2.6, z0, z1, 3)
        toits = []
        for a, b in ((-2.75, -1.0), (-1.0, 1.75), (1.75, 2.75)): toits.append(boite(a + j / 2, 0, 2.15 + j / 2, b - j / 2, 2.6, HAUT_TROU, gr, 0.025))
        bpy.ops.mesh.primitive_cylinder_add(vertices=96, radius=RAYON, depth=3, location=(OU_TROU, 0, 2.7)); t = bpy.context.object; t.hide_render = True
        k = toits[1].modifiers.new("t", "BOOLEAN"); k.object = t; k.operation = "DIFFERENCE"; k.solver = "EXACT"
        # Calage de moellons de chaque côté, plancher de bois, deux montants et la poutre où passent les cordes.
        for c in (-1, 1):
            for k in range(7): boite(min(c * 2.78, c * 3.46), 0.02, k * 0.44 + 0.01, max(c * 2.78, c * 3.46), 2.8, k * 0.44 + 0.43, calc, 0.03)
        for k in range(9): boite(-3.45, 0.02 + k * 0.38, HAUT_TROU, OU_TROU - 0.75, 0.37 + k * 0.38, HAUT_TROU + 0.09, bois, 0.01)
        for k in range(9): boite(OU_TROU + 0.75, 0.02 + k * 0.38, HAUT_TROU, 3.45, 0.37 + k * 0.38, HAUT_TROU + 0.09, bois, 0.01)
        for x in (OU_TROU - 1.15, OU_TROU + 1.15): boite(x - 0.10, 0.30, HAUT_TROU, x + 0.10, 0.52, 5.65, bois, 0.02)
        rondin(-3.5, 3.5, 0.40, 5.76, 0.15, bois)
        for x in (OU_TROU - 0.24, OU_TROU + 0.24):
            for d in (-0.035, 0.035):
                bpy.ops.mesh.primitive_torus_add(major_radius=0.17, minor_radius=0.03, location=(x + d, 0.40, 5.76), rotation=(0, math.pi / 2, 0)); t = bpy.context.object; t.data.materials.append(corde); lisse(t)
        # Natte et vases au fond du caveau.
        natte = mat("natte", (0.55, 0.42, 0.20), bosse=0.8, grain=50); boite(-1.35, 0.06, 0.5, 0.75, 0.72, 0.53, natte, 0.005)
        alb = mat("albatre", (0.88, 0.78, 0.60), rugueux=0.35, bosse=0.05, usure=0.12)
        for x, y, e in ((1.18, 0.55, 1), (1.32, 0.25, 0.75), (0.98, 0.80, 0.8), (-1.38, 0.86, 0.9)):
            tour([(z * e + 0.5, r * e) for z, r in ((0, 0.07), (0.02, 0.09), (0.16, 0.135), (0.27, 0.13), (0.36, 0.075), (0.40, 0.07), (0.43, 0.10), (0.44, 0.10))], x, y, alb, 1, 0)
        if mode == "b":
            o = momie(lin, bande, True); o.location = (0.62, 0.36, 0.69)
        cam = (0, -30, 6)
        def homme(nom, x, y, haut, gauche):
            o = decoupe(os.path.join(os.environ["BIBLE"], "habitants", nom + ".png"), x, y, HAUT_TROU + 0.09, haut, (x, -30), "h" + nom + str(x), 0.12)
            if gauche: o.scale.x = -1
        # Les haleurs retiennent les cordes ; un prêtre se tient de l'autre côté.
        for x, y in ((-1.15, 0.55), (-1.95, 0.35), (-2.65, 0.65)): homme("potier_2", x, y, 1.70, False)
        homme("pretre_1", 2.35, 0.9, 1.72, False); homme("ancien_2", 2.95, 0.5, 1.6, True)
        lampe((-3.15, 1.2, 5.2), 210, (1, 0.60, 0.27), 0.08); lampe((3.15, 1.2, 5.0), 150, (1, 0.60, 0.27), 0.08); lampe((-0.9, 0.2, 1.75), 16, (1, 0.66, 0.34), 0.06)
    ciel((0.10, 0.10, 0.13), (0.10, 0.09, 0.08), 0.35)
    s0 = bpy.data.lights.new("face", "AREA"); s0.energy = 330; s0.size = 2.5; s0.color = (1, 0.80, 0.58); o = bpy.data.objects.new("face", s0); o.location = (-4, -9, 8); o.rotation_euler = (Vector((0, 0, 2.4)) - o.location).to_track_quat("-Z", "Y").to_euler(); bpy.context.collection.objects.link(o)
    o = camera((0, -30, 2.35 + 30 * math.tan(math.radians(11))), (0, 0, 2.35), 50); o.data.type = "ORTHO"; o.data.ortho_scale = 14.2
    s.render.film_transparent = mode in ("corps", "bouchon")
    return 0.35


SCENES = {"colonnade": colonnade, "serdab": serdab, "statue": statue, "graffiti": mur_graffiti, "socle": socle, "echafaudages": echafaudages, "suite": suite,
          "fouille_a": lambda: serdab(1, 2.6), "fouille_b": lambda: serdab(1, 0.35), "lauer_a": lambda: entree(0), "lauer_b": lambda: entree(1),
          **{"caveau_" + m: (lambda m=m: caveau(m)) for m in ("a", "b", "corps", "bouchon")}}

if __name__ == "__main__":
    nom, sortie = sys.argv[1:3]; large = int(sys.argv[3]) if len(sys.argv) > 3 else 1920; ech = int(sys.argv[4]) if len(sys.argv) > 4 else 96
    vide(); expo = SCENES[nom](); rendre(sortie, large, ech, expo)
