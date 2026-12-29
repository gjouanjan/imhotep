#!/usr/bin/env python3
"""Assemble les sprites découpés (dossier « sprites_generes ») en quelques images légères pour le jeu.

    python3 outils/sprites/assembler.py CHEMIN/VERS/sprites_generes

Produit dans game/assets/sprites/ :
- entites.png + entites.json : personnages, traîneaux, bateaux, bâtiments, végétation et effets, rognés et rangés
  dans une seule texture (un seul appel de dessin pour tout ce qui se mêle au tri en profondeur) ;
- blocs.png : blocs du monument et tronçons de rampe, au gabarit exact 64 × 64 (losange 64 × 32, hauteur 28) ;
- sols.png : tuiles de sol 128 × 64, prolongées dans les coins pour se répéter sans couture ;
- pistes.png : la piste seule (16 raccords N-E-S-O), sans son sable, à poser sur n'importe quel sol.
"""
import json
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageChops, ImageDraw, ImageFilter

import abords
import bible
from silhouettes import reformer

SRC = Path(sys.argv[1])
OUT = Path(__file__).resolve().parents[2] / "game/assets/sprites"
DIRS = ["s", "se", "e", "ne", "n"]


def load(rel):
    return Image.open(SRC / rel).convert("RGBA")


def find(cat, name):
    """Version la plus récente d'un sprite x3."""
    hits = sorted((SRC / "x3" / cat).glob(f"{name}_v[0-9][0-9].png"))
    if not hits:
        raise SystemExit(f"Sprite introuvable : x3/{cat}/{name}")
    return Image.open(hits[-1]).convert("RGBA")


# ---------------------------------------------------------------- entités
# métier : {animation: nombre d'images} (5 directions dessinées, les 3 autres par miroir)
ANIMS = {
    "ouvrier": {"walk": 6, "idle": 6, "lever": 6, "mortar": 4, "trowel": 4},
    "tailleur": {"chisel": 5, "pound": 6},
    "porteur": {"carry": 6, "load": 4, "unload": 4},
    "tireur": {"pull": 8},
    "excavateur": {"dig": 4, "scoop": 4},
    "contremaitre": {"order": 8},
    "scribe": {"write": 4, "count": 4},
    "architecte": {"walk": 6, "plan": 6},
    "porteur_eau": {"walk": 6, "pour": 6},
    "peintre": {"paint": 6},
    "charpentier": {"saw": 4, "lash": 4},
    "boulanger": {"knead": 4},
    "ane": {"pack_walk": 6},
    "chien": {"trot": 6},
}
STANDS = ["tailleur", "porteur", "tireur", "excavateur", "contremaitre", "scribe", "architecte", "porteur_eau",
          "peintre", "sculpteur", "artisan_deir", "pretre", "paysan", "batelier", "brasseuse", "garde"]
# animations dessinées dans quelques directions seulement
PARTIAL = [("ouvrier_eat", ["s", "se"], 6), ("ouvrier_sleep", ["s", "se"], 4), ("ouvrier_celebrate", ["se"], 4),
           ("duo_chat", ["se"], 6), ("chien_sit", ["se"], 2), ("chat_sleep", ["se"], 2), ("chevre_graze", ["se"], 6),
           ("mouton_graze", ["se"], 6), ("oie_walk", ["se"], 4), ("ibis_wade", ["se"], 6), ("canard_swim", ["se"], 4),
           ("boeuf_pull", ["se", "ne"], 8), ("chevre_walk", ["se"], 6), ("boulanger_oven", ["se"], 4)]
FX = {"campfire": 6, "smoke": 6, "dust": 6, "chips": 6, "sandtrail": 6, "torch_stand": 6, "brazier": 6, "sparkle": 6,
      "bird_ibis": 6, "bird_heron": 6, "bird_kite": 6, "lamp_niche": 6, "bubble_sleep": 6, "splash": 6}
OBJ = [f"stock_{m}_1x1_lvl{k}" for m in ("limestone", "cedar", "rope", "rubble", "sand", "grain", "beer", "mudbrick", "breadmould") for k in (1, 2, 3, 4)]
OBJ += ["lever_idle", "beams_lashed", "rope_coils", "packing_stones", "wedges", "tool_basket", "tool_water_jar", "tool_mortar_trough",
        "tool_aframe_level", "balance_idle", "cradle_idle", "mudbrick_stack12"]
TER = [f"deco_{p}_f0{k}" for p in ("palm_small", "palm_medium", "palm_large", "doum", "acacia", "tamarisk", "papyrus", "reeds", "scrub") for k in (1, 2, 3)]
TER += ["deco_rock_small", "deco_rock_medium", "deco_rock_large", "deco_palm_trunk", "deco_palm_leaves",
        "quarry_1x1_wall_straight", "quarry_1x1_wall_corner", "quarry_1x1_rubble"] + [f"quarry_1x1_extract0{k}" for k in (1, 2, 3, 4)]
BLD = ["bakery_2x2_active", "brewery_2x2_active", "carpentry_2x2_active", "granary_2x2_idle", "kitchen_2x2_active", "physician_tent_2x2_idle",
       "rest_shelter_2x2_idle", "scribes_office_2x2_idle", "stone_workshop_2x2_active", "storehouse_3x3_idle", "ropewalk_3x1_active",
       "landing_stage_3x2_active"] + [f"house_lvl1_1x1_idle@{k}" for k in (1, 2, 3, 4)] + [f"house_lvl2_2x2_idle@{k}" for k in (1, 2, 3)] + [f"house_lvl3_2x2_idle@{k}" for k in (1, 2)] + ["house_lvl4_4x4_idle"]
MON = [f"djoser_{a}_{s}" for a in ("temple_north", "serdab", "south_tomb", "hebsed_chapels") for s in ("build02", "idle")]
STR = ["scaffold_1x1_ladder_full", "scaffold_1x1_walkway_full", "scaffold_1x1_straight_full"]
BOATS = [(b, d) for b in ("barge_stone", "cargo_sail", "cargo_rowing", "skiff") for d in DIRS]

# Mobilier funéraire, détouré dans les salles meublées de KV62 : (salle, contour, point d'appui, contour déjà exact).
TREASURE = {
    "sarcophage": ("burial_chamber", [(171, 190), (212, 173), (289, 206), (289, 243), (304, 266), (270, 292), (225, 292), (156, 256), (157, 246), (171, 232)], (231, 256)),
    "naos": ("burial_chamber", [(189, 98), (224, 83), (261, 98), (258, 108), (256, 112), (256, 151), (260, 155), (224, 175), (190, 156), (195, 150), (195, 112), (190, 108)], (224, 156), True),
    "lit": ("antechamber", [(42, 193), (50, 190), (68, 198), (109, 174), (108, 160), (116, 158), (146, 172), (142, 226), (131, 226), (128, 214), (82, 232), (80, 258), (66, 256), (66, 228), (52, 244), (40, 243)], (92, 228)),
    "vase": ("antechamber", [(250, 249), (258, 246), (268, 248), (270, 253), (265, 261), (273, 272), (273, 285), (268, 302), (252, 303), (247, 288), (246, 272), (256, 262)], (260, 297), True),
    "coffres": ("antechamber", [(304, 232), (340, 215), (340, 195), (372, 179), (400, 190), (406, 212), (406, 243), (366, 262), (357, 267), (328, 279), (305, 268)], (354, 250)),
    "coffrets": ("annex", [(32, 168), (73, 150), (94, 160), (94, 180), (110, 185), (128, 203), (145, 225), (145, 258), (115, 270), (90, 255), (62, 245), (34, 228)], (88, 236)),
    "jarre": ("annex", [(140, 140), (163, 140), (164, 180), (140, 180)], (152, 174)),
    "anubis": ("annex", [(262, 164), (281, 151), (281, 144), (290, 126), (301, 126), (304, 141), (317, 133), (353, 150), (353, 154), (349, 157), (349, 200), (364, 201), (366, 207), (355, 214), (355, 228), (344, 230), (338, 222), (306, 238), (306, 254), (298, 257), (286, 251), (286, 246), (264, 257), (260, 253), (262, 249), (290, 238), (268, 228), (268, 236), (258, 234), (258, 229), (234, 238), (229, 233), (262, 214), (266, 214), (266, 170), (262, 167)], (306, 232), True),
    "malle": ("annex", [(183, 262), (231, 238), (254, 248), (254, 282), (210, 303), (183, 294)], (218, 286)),
}
BUSTS = ["ouvrier", "tailleur", "porteur", "tireur", "sculpteur", "excavateur", "artisan_deir", "peintre"]

sprites = []  # (nom, image, ancre x, ancre y)


def add(name, im, ax, ay, shadow=None):
    """Ajoute un sprite ; « shadow » = (largeur, hauteur) de l'ombre douce au sol, incrustée dans l'image."""
    if shadow:
        pad = 16
        big = Image.new("RGBA", (im.width + pad * 2, im.height + pad * 2))
        w, h = shadow
        cx, cy = ax + pad + 3, ay + pad  # la lumière vient du nord-ouest : l'ombre glisse vers la droite
        d = ImageDraw.Draw(big)
        d.ellipse((cx - w / 2, cy - h / 2, cx + w / 2, cy + h / 2), fill=(58, 34, 28, 58))
        d.ellipse((cx - w * .36, cy - h * .34, cx + w * .36, cy + h * .34), fill=(58, 34, 28, 96))
        big.alpha_composite(im, (pad, pad))
        im, ax, ay = big, ax + pad, ay + pad
    box = im.getchannel("A").getbbox()
    sprites.append((name, im.crop(box), ax - box[0], ay - box[1]))


def without_water(im):
    """Retire le carré d'eau peint sous un ponton : le Nil du jeu passe dessous."""
    a = np.asarray(im).copy()
    c = a[..., :3].astype(int)
    a[(c[..., 2] > c[..., 0] + 12), 3] = 0
    return Image.fromarray(a)


def empty_barge():
    """Grand chaland qui repart à vide : la coque à voile, dont on ôte le pilote, dessiné pour un bateau bien plus petit."""
    im = find("veh", "veh_boat_cargo_sail_se")
    a = np.asarray(im).copy()
    x0, y0 = im.getchannel("A").getbbox()[0], im.getchannel("A").getbbox()[1] + 10
    for y in range(30, 82):
        for x in range(45, 74):
            if x < 64 and y >= 61:  # le bordage et le fond, à la place du pagne et des jambes
                if x >= 50 and y > 74 + (x - 50) * .55:
                    continue
                if x >= 50:
                    a[y0 + y, x0 + x] = (*((150, 98, 58) if y < 63 else (96, 56, 40) if (x + y // 2) % 5 else (74, 42, 34)), 255)
            elif y < 50 + (x - 36) * .55:
                a[y0 + y, x0 + x] = 0
    for y in range(46, 64):  # l'écoute que tenait sa main
        a[y0 + y, x0 + 75 - (y - 46) // 2] = (150, 92, 60, 255)
    return Image.fromarray(a), im.width // 2, int(im.height * .74)


def bottom(ims):
    return max(i.getchannel("A").getbbox()[3] for i in ims)


def people(names, key, shadow, foot=5, erase=None):
    """Les images d'une animation, ramenées à la carrure commune ; elle repart de la haute définition."""
    ims = [find("chr", n) for n in names]
    base = bottom(ims)
    for k, (n, im) in enumerate(zip(names, ims)):
        hd = Image.open(sorted((SRC / "hd/chr").glob(f"{n}_v[0-9][0-9].png"))[-1]).convert("RGBA")
        if erase:
            im = without_rope(im, im.width // 2, base - 5, *erase)
            keep = im.getchannel("A").resize(hd.size, Image.NEAREST)
            hd = Image.merge("RGBA", (*hd.split()[:3], ImageChops.multiply(hd.getchannel("A"), keep.point(lambda v: 255 if v > 0 else 0))))
        low = im.height - base
        im = reformer(im, hd, key, base)
        yield k, im, im.width // 2, im.height - low - foot, shadow


def without_rope(im, ax, ay, right, low):
    """Efface le bout de corde dessiné dans le vide derrière un haleur : le jeu trace la corde entière, de l'épaule au traîneau."""
    a = np.asarray(im).copy()
    top = a[: ay - 20, :, 3] > 60
    for x in range(ax):
        rows = np.nonzero(top[:, x])[0]
        if len(rows) and np.ptp(rows) > 7:
            break
        a[: ay - 20, x, 3] = 0
    a[: ay + low, : ax + right, 3] = 0
    return Image.fromarray(a)


def character(key, anim, dirs, n, shadow=(34, 13)):
    for d in dirs:
        erase = ((0, -49) if d == "e" else (2, -47)) if (key, anim) == ("tireur", "pull") and d in ("e", "ne") else None
        for k, *cell in people([f"chr_{key}_{anim}_{d}_f{k:02d}" for k in range(1, n + 1)], f"{key}_{anim}", shadow, erase=erase):
            add(f"{key}_{anim}_{d}_{k}", *cell)


def entities():
    for key, anims in ANIMS.items():
        wide = (62, 20) if key == "ane" else (40, 13) if key == "chien" else (34, 13)
        for anim, n in anims.items():
            character(key, anim, DIRS, n, (52, 17) if anim in ("chisel", "pound", "lever", "trowel", "mortar", "knead", "saw", "pull") else wide)
    for d in ("s", "se", "e"):
        im = find("chr", f"chr_boeuf_stand_{d}")
        add(f"boeuf_stand_{d}_0", im, im.width // 2, bottom([im]) - 5, (62, 20))
    for key in STANDS:
        for d in DIRS:
            if key in ("paysan", "batelier", "garde") and d in ("ne", "n"):
                continue  # non dessiné : le jeu prend la direction la plus proche
            for _, *cell in people([f"chr_{key}_stand_{d}"], f"{key}_stand", (34, 13)):
                add(f"{key}_stand_{d}_0", *cell)
    for full, dirs, n in PARTIAL:
        for d in dirs:
            wide = min(60, find("chr", f"chr_{full}_{d}_f01").width * .7)
            for k, *cell in people([f"chr_{full}_{d}_f{k:02d}" for k in range(1, n + 1)], full, None if "swim" in full or "wade" in full else (wide, 13), 4):
                add(f"{full}_{d}_{k}", *cell)
    for key, n in FX.items():
        for k in range(1, n + 1):
            im = find("fx", f"fx_{key}_f{k:02d}")
            add(f"fx_{key}_{k - 1}", im, im.width // 2, im.height - (im.height // 2 if key.startswith("bird") else 4))
    for name in OBJ:
        im = find("obj", f"obj_{name}")
        add(name, im, im.width // 2, im.height - min(14, im.height // 3), (im.width * .95, min(30, im.height * .5)))
    for name in TER:
        im = find("ter", f"ter_{name}")
        if name.startswith("quarry"):
            # Module posé sur un socle : on retire la tranche du socle pour que sa surface affleure le sol.
            a = np.asarray(im).copy()
            left = np.nonzero(a[:, 2:5, 3].max(1) > 0)[0][0]
            yy_, xx_ = np.mgrid[0:im.height, 0:im.width]
            a[yy_ > left + 33 - np.abs(xx_ - im.width / 2) / 2, 3] = 0
            add(name, Image.fromarray(a), im.width // 2, left)
            continue
        add(name.replace("deco_", ""), im, im.width // 2, im.height - 10)
    for name in BLD:
        base, _, v = name.partition("@")
        im = load(f"x3/bld/bld_{base}_v0{v}.png") if v else find("bld", f"bld_{base}")
        if base.startswith("landing_stage"):
            im = without_water(im)
        add(name.replace("@", ""), im, im.width // 2, im.height - im.width // 4)
    for name in MON:
        im = find("mon", f"mon_{name}")
        add(name, im, im.width // 2, im.height - im.width // 4)
    for name in STR:
        im = find("str", f"str_{name}")
        add(name, im, im.width // 2, im.height - 32)
    for b, d in BOATS:
        im = find("veh", f"veh_boat_{b}_{d}")
        add(f"boat_{b}_{d}", im, im.width // 2, int(im.height * .74))
    add("boat_barge_empty_se", *empty_barge())
    for name, im, ax, ay in abords.all_sprites():
        add(name, im, ax, ay)
    lignes = []
    for name, im, ax, ay, genre, ppm in bible.tous(SRC.parent):
        add(name, im, ax, ay, (im.width * .95, min(34, im.width * .4)) if genre in ("objet", "monument") else (34, 13) if genre == "homme" else None)
        lignes.append((name, genre, ppm))
    bible.proportions(lignes)
    for name, (room, outline, at, *exact) in TREASURE.items():
        im, x0, y0 = cutout(load(f"hd/ter/ter_kv62_{room}_furnished_v01.png"), outline, bool(exact))
        w = im.width
        add(f"tresor_{name}", im, at[0] - x0, at[1] - y0, (w * .95, min(46, w * .5)))
    for name in BUSTS:
        im = find("ref", f"ref_{name}_buste")
        add(f"buste_{name}", im, im.width // 2, im.height)
    # Traîneaux : repris en haute définition pour que le bloc arrimé ait la taille des blocs du chantier.
    for load_, h in (("empty", 53), ("block", 62)):
        im = shrink(load(f"hd/obj/obj_sledge_{load_}_se_v01.png"), (108, h), 40)
        add(f"sledge_{load_}", im, 54, h - 26, (104, 40))
    for k in range(4):
        for kind in ("rough", "dressed"):
            im = shrink(load(f"hd/obj/obj_block_limestone_1x1_{kind}_v0{k + 1}.png"), (62, 60), 32)
            add(f"block_{kind}_{k}", im, 31, 44, (66, 32))
    add("sable_mouille", wet_sand(), 46, 23)
    add("corde", rope(128), 0, 2)
    add("pixel", Image.new("RGBA", (8, 8), (255, 255, 255, 255)), 4, 4)


def wet_sand(w=92, h=46):
    """Tache de sable mouillé, au bord irrégulier et plus sombre au centre."""
    yy, xx = np.mgrid[0:h, 0:w]
    u, v = (xx - w / 2 + .5) / (w / 2), (yy - h / 2 + .5) / (h / 2)
    t = np.arctan2(v, u)
    r = np.hypot(u, v) / (.84 + .07 * np.sin(3 * t + 1) + .05 * np.sin(7 * t) + .03 * np.sin(13 * t + 2))
    a = np.zeros((h, w, 4), np.uint8)
    a[..., :3] = (96, 58, 34)
    a[..., 3] = np.select([r < .62, r < .84, r < 1], [118, 88, 48], 0)
    return Image.fromarray(a)


def rope(length):
    """Corde torsadée horizontale, aux teintes de celle que portent les haleurs."""
    im = Image.new("RGBA", (length, 4))
    dark, brown, light = (92, 54, 38, 255), (150, 104, 72, 255), (203, 160, 112, 255)
    for x in range(length):
        t = x % 4
        for y, c in enumerate((dark if t == 3 else brown, light if t < 2 else brown, brown if t != 1 else light, dark)):
            im.putpixel((x, y), c)
    return im


def cutout(im, outline, exact):
    """Détoure un objet cerné d'un trait sombre : le fond est inondé depuis le contour grossier jusqu'au trait."""
    mask = Image.new("L", im.size)
    ImageDraw.Draw(mask).polygon(outline, fill=255)
    a = np.asarray(im).copy()
    inside = (np.asarray(mask) > 0) & (a[..., 3] > 0)
    line = a[..., :3].astype(int).mean(-1) < 92
    out = ~inside
    while not exact:
        grown = out | np.roll(out, 1, 0) | np.roll(out, -1, 0) | np.roll(out, 1, 1) | np.roll(out, -1, 1)
        grown = out | (grown & ~line)
        if (grown == out).all():
            break
        out = grown
    # Une ouverture d'un pixel efface les bouts de traits du décor voisin.
    keep = Image.fromarray(np.where(out, 0, 255).astype("uint8")).filter(ImageFilter.MinFilter(3)).filter(ImageFilter.MaxFilter(3))
    a[..., 3] = np.where(out, 0, np.asarray(keep))
    x0, y0 = min(p[0] for p in outline), min(p[1] for p in outline)
    box = (x0, y0, max(p[0] for p in outline) + 1, max(p[1] for p in outline) + 1)
    return Image.fromarray(a).crop(box), x0, y0


def shrink(im, size, colors):
    """Réduction nette : moyenne par zones, transparence franche, palette réduite."""
    a = np.asarray(im).astype(float)
    a[..., :3] *= a[..., 3:] / 255
    pre = Image.fromarray(a.round().astype("uint8"), "RGBA").resize(size, Image.BOX)
    a = np.asarray(pre).astype(float)
    al = a[..., 3:]
    rgb = np.where(al > 0, a[..., :3] * 255 / np.maximum(al, 1), 0).clip(0, 255).astype("uint8")
    q = Image.fromarray(rgb).quantize(colors, dither=Image.NONE).convert("RGB")
    return Image.merge("RGBA", (*q.split(), Image.fromarray(np.where(al[..., 0] > 120, 255, 0).astype("uint8"))))


def pack(width=4096, gap=4):
    order = sorted(range(len(sprites)), key=lambda i: (-sprites[i][1].height, -sprites[i][1].width))
    x = y = gap
    row = 0
    pos = {}
    for i in order:
        im = sprites[i][1]
        if x + im.width + gap > width:
            x, y, row = gap, y + row + gap, 0
        pos[i] = (x, y)
        x += im.width + gap
        row = max(row, im.height)
    height = y + row + gap
    atlas = Image.new("RGBA", (width, height))
    index = {}
    for i, (name, im, ax, ay) in enumerate(sprites):
        atlas.paste(im, pos[i])
        assert name not in index, name
        index[name] = [*pos[i], im.width, im.height, int(ax), int(ay)]
    atlas.save(OUT / "entites.png")
    (OUT / "entites.json").write_text("{\n" + ",\n".join(f'"{k}":{json.dumps(v, separators=(",", ":"))}' for k, v in index.items()) + "\n}\n")
    print(f"entites.png : {atlas.size}, {len(index)} sprites")


# ---------------------------------------------------------------- blocs et rampe
BW, TOP, LAYER = 64, 32, 28
yy, xx = np.mgrid[0:64, 0:64] + 0.5
IN_TOP = np.abs(xx - 32) / 32 + np.abs(yy - 16) / 16 <= 1
EDGE = np.where(xx <= 32, 16 + xx / 2, 16 + (64 - xx) / 2)
HEX = IN_TOP | ((yy > 16) & (yy <= EDGE + LAYER))


def solid(rgb):
    """Impose la silhouette exacte du bloc et comble les trous du bord avec la couleur voisine."""
    out = np.zeros((64, 64, 4), "uint8")
    out[..., :3] = rgb.clip(0, 255)
    out[..., 3] = np.where(HEX, 255, 0)
    return out


def block_cell(name, warm, light, joint):
    im = load(f"hd/obj/{name}")
    a = np.asarray(im.crop(im.getchannel("A").getbbox()).resize((66, 66), Image.BOX))[1:65, 1:65].astype(float)
    # Le sprite est un cube ; ses faces verticales sont ramenées à la hauteur d'une assise.
    rows = np.where(yy > EDGE, EDGE + (yy - EDGE) * 32 / LAYER, yy)
    a = a[np.clip(rows.astype(int), 0, 63), np.arange(64)[None, :]]
    rgb = a[..., :3].copy()
    # Les traits d'équerre rouges et le contour noir du sprite isolé deviennent des joints discrets.
    lum = rgb.mean(-1)
    chroma = rgb[..., 0] - rgb[..., 1]
    face = np.where(IN_TOP, 0, np.where(xx <= 32, 1, 2))
    for f in range(3):
        m = face == f
        red = chroma > np.median(chroma[m]) + 9
        clean = m & ~red & (lum > 150)
        mean = np.median(rgb[clean], axis=0)
        rgb[m & (red | (lum < 118) | (a[..., 3] < 200))] = mean
        rgb[m] = mean + (rgb[m] - mean) * 1.1
    d = np.abs(xx - 32) / 32 + np.abs(yy - 16) / 16
    border = (IN_TOP & (d > .95)) | (~IN_TOP & ((yy > EDGE + LAYER - 1) | (xx < 1) | (xx > 63)))
    ridge = (~IN_TOP & (yy - EDGE < 1.2)) | (~IN_TOP & (np.abs(xx - 32) < .7))
    rgb = rgb * warm * light
    rgb[ridge] = rgb[ridge] * .4 + np.array([255, 246, 222]) * .6
    rgb[border] = rgb[border] * (1 - joint) + np.array([112, 78, 52]) * joint
    return solid(rgb)


BRICK = [np.array(c) for c in ((186, 104, 70), (172, 92, 60), (198, 118, 82), (160, 84, 56))]


def brick(u, v, seed, shade):
    """Appareil de briques crues : 11 × 6 px, joints sombres, une rangée sur deux décalée."""
    r = int(v // 6)
    u2 = u + (5 if r % 2 else 0)
    c = BRICK[(int(u2 // 11) * 7 + r * 5 + seed) % 4].astype(float)
    if v % 6 < 1 or u2 % 11 < 1:
        c = np.array([112, 62, 46.])
    elif v % 6 < 2:
        c = c * 1.1
    return c * shade


def ramp_cell(road, bx, by, i, run, width=4):
    """Tronçon de rampe : briques crues sur les côtés, piste à traverses dessus. i = position dans la pente, None = palier."""
    out = np.zeros((64, 64, 4), "uint8")
    h0, h1 = (1, 1) if i is None else (i / run, (i + 1) / run)
    for py in range(64):
        for px in range(64):
            x, y = px + .5, py + .5
            # dessus : on résout la position (gx, gy) dans le bloc en tenant compte de la pente le long de x
            a, b = (x - 32) / 32, (y - 16 - LAYER) / 16  # a = gx - gy, b = gx + gy - 1 - r h(gx)
            # b = 2 gx - a - 1 - r (h0 + (h1 - h0) gx)
            r = LAYER / 16
            k = 2 - r * (h1 - h0)
            gx = (b + a + 1 + r * h0) / k if k > 1e-6 else -1
            gy = gx - a
            if 0 <= gx <= 1 and 0 <= gy <= 1:
                curb = (by == 0 and gy < .22) or (by == width - 1 and gy > .78)
                if curb:
                    c = np.array([204, 126, 88.]) * (.86 if (gx * 32) % 11 < 1.2 else 1)
                else:
                    tx, ty = (bx % 2 + gx) / 2, (by % 2 + gy) / 2
                    ix, iy = int(64 + (tx - ty) * 64), int((tx + ty) * 32)
                    c = road[min(63, max(0, iy)), min(127, max(0, ix)), :3].astype(float)
                out[py, px] = (*c.clip(0, 255), 255)
                continue
            if x <= 32:  # face sud-ouest (le long de la pente)
                g, base = x / 32, 16 + x / 2 + LAYER
                top = base - (h0 + (h1 - h0) * g) * LAYER
                if top - 1 <= y <= base:
                    out[py, px] = (*brick(g * 32 + bx % 2 * 32, base - y, 0, 1.0).clip(0, 255), 255)
            else:
                base = 16 + (64 - x) / 2 + LAYER
                if base - h1 * LAYER - 1 <= y <= base:
                    out[py, px] = (*brick(x, base - y, 3, .74).clip(0, 255), 255)
    return out


def blocks():
    one = np.ones(3)
    cells = [block_cell(f"obj_block_limestone_1x1_finished_v0{k}.png", np.array([.98, .92, .82]), .96, .55) for k in (1, 2, 3, 4)]
    cells += [block_cell(f"obj_block_limestone_1x1_finished_v0{k}.png", np.array([1.0, .97, .91]), .99, .45) for k in (2, 1, 2, 3)]
    cells += [block_cell(f"obj_block_limestone_1x1_finished_v0{k}.png", np.array([1.0, .985, .945]), 1.03, .24) for k in (1, 4, 3, 1)]
    # On ne garde que la piste (partie centrale) de la tuile ; ses bords de sable donnent la terre tassée de la rampe.
    road = np.asarray(find("str", "str_road_dirt_1x1_0101")).copy()
    pieces = [(bx, by, i) for i in (0, 1, 2, None) for by in range(4) for bx in range(2)]
    cells += [ramp_cell(road, bx, by, i, 3) for bx, by, i in pieces]
    # contour de sélection
    d = np.abs(xx - 32) / 32 + np.abs(yy - 16) / 16
    line = (IN_TOP & (d > .86)) | (HEX & ~IN_TOP & ((yy > EDGE + LAYER - 2.5) | (xx < 2.5) | (xx > 61.5)))
    sel = np.zeros((64, 64, 4), "uint8")
    sel[line] = (255, 216, 74, 255)
    cells.append(sel)
    # Un liseré transparent d'un pixel entre les cellules évite les bavures.
    atlas = Image.new("RGBA", (16 * 66, 66 * ((len(cells) + 15) // 16)))
    for n, c in enumerate(cells):
        atlas.paste(Image.fromarray(c, "RGBA"), (n % 16 * 66 + 1, n // 16 * 66 + 1))
    atlas.save(OUT / "blocs.png")
    print(f"blocs.png : {atlas.size}, {len(cells)} cellules")


# ---------------------------------------------------------------- sols
def periodic(im):
    """Prolonge le losange dans les coins du rectangle : la tuile se répète alors sans couture."""
    a = np.asarray(im).copy()
    if a.shape[:2] != (64, 128):
        raise SystemExit(f"Tuile de sol au mauvais gabarit : {a.shape}")
    y, x = np.mgrid[0:64, 0:128]
    # L'arête du losange porte souvent un liseré sombre : on la remplace par ce qui se trouve 3 px plus à l'intérieur.
    dist = np.abs(x - 63.5) / 64 + np.abs(y - 31.5) / 32
    inner = a[np.clip(y - np.sign(y - 31.5).astype(int) * 3, 0, 63), x]
    a = np.where((dist > .93)[..., None], inner, a)
    inside = dist <= 1.0
    shifted = np.roll(np.roll(a, 32, 0), 64, 1)
    ok = inside & (a[..., 3] > 200)
    out = np.where(ok[..., None], a, shifted)
    # derniers pixels vides, sur l'arête du losange : on recopie le voisin
    for _ in range(4):
        hole = out[..., 3] < 200
        if not hole.any():
            break
        out = np.where(hole[..., None], np.roll(out, 1, 1), out)
    out[..., 3] = 255
    return Image.fromarray(out)


def paving():
    """Dallage de calcaire du quai, 4 variantes."""
    out = []
    for k in range(4):
        rng = np.random.default_rng(40 + k)
        im = np.zeros((64, 128, 4), "uint8")
        im[..., 3] = 255
        tone = rng.uniform(-7, 7, (4, 4))
        for y in range(64):
            for x in range(128):
                gx = ((x + .5 - 64) / 64 + (y + .5) / 32) / 2 % 1
                gy = ((y + .5) / 32 - (x + .5 - 64) / 64) / 2 % 1
                r = int(gy * 4)
                u = (gx * 2 + (.5 if r % 2 else 0)) % 2
                c = np.array([222, 204, 168.]) + tone[r, int(u)] + rng.uniform(-3, 3)
                if gy * 4 % 1 < .1 or u % 1 < .035:
                    c = np.array([172, 146, 110.])
                elif gy * 4 % 1 < .2:
                    c = c + 12
                im[y, x, :3] = c.clip(0, 255)
        out.append(Image.fromarray(im))
    return out


def grounds():
    rows = []
    for name in ("sand_hot", "sand_ripple", "ground_site", "bedrock", "gravel", "silt", "field", "mud_dry"):
        rows.append([periodic(load(f"x3/ter/ter_{name}_1x1_idle_v0{k}.png")) for k in (1, 2, 3, 4)])
    for name in ("water_deep", "water_shallow"):
        rows.append([periodic(find("ter", f"ter_{name}_1x1_f0{k}")) for k in (1, 2, 3, 4)])
    rows.append(paving())
    atlas = Image.new("RGB", (512, 64 * len(rows)))
    for r, row in enumerate(rows):
        for c, im in enumerate(row):
            atlas.paste(im.convert("RGB"), (c * 128, r * 64))
    atlas.save(OUT / "sols.png")
    print(f"sols.png : {atlas.size}")
    # Pistes : ce qui s'écarte nettement du sable de la tuile.
    strip = Image.new("RGBA", (128 * 4, 64 * 4))
    for m in range(16):
        im = np.asarray(find("str", f"str_road_dirt_1x1_{m:04b}")).astype(float)
        opaque = im[..., 3] > 200
        dark = opaque & (im[..., :3].mean(-1) < 172)
        # On referme les petits trous entre les traverses et on efface les taches isolées.
        def grow(b): return b | np.roll(b, 1, 0) | np.roll(b, -1, 0) | np.roll(b, 1, 1) | np.roll(b, -1, 1)
        def erode(b): return ~grow(~b)
        core = erode(erode(grow(grow(dark))))
        big = np.zeros_like(core)
        seen = np.zeros_like(core)
        for sy, sx in zip(*np.nonzero(core)):
            if seen[sy, sx]:
                continue
            stack, comp = [(sy, sx)], []
            seen[sy, sx] = True
            while stack:
                cy, cx = stack.pop()
                comp.append((cy, cx))
                for ny, nx in ((cy + 1, cx), (cy - 1, cx), (cy, cx + 1), (cy, cx - 1)):
                    if 0 <= ny < 64 and 0 <= nx < 128 and core[ny, nx] and not seen[ny, nx]:
                        seen[ny, nx] = True
                        stack.append((ny, nx))
            if len(comp) > 130:
                for cy, cx in comp:
                    big[cy, cx] = True
        im[..., 3] = np.where(big & opaque, 255, 0)
        im[~(big & opaque), :3] = (150, 102, 66)  # couleur de la piste sous la transparence : pas de liseré clair en réduction
        strip.paste(Image.fromarray(im.astype("uint8"), "RGBA"), (m % 4 * 128, m // 4 * 64))
    strip.save(OUT / "pistes.png")
    print(f"pistes.png : {strip.size}")


OUT.mkdir(parents=True, exist_ok=True)
entities()
pack()
blocks()
grounds()
