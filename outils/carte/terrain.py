"""Peinture du terrain en pixel art : rampes de couleurs limitées, tramage ordonné, lumière du nord-ouest."""
import numpy as np
from scipy import ndimage

import geographie as geo

BAYER = np.array([[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]]) / 16.0 + 1 / 32


def rampe(*hexas):
    return np.array([[int(h[i:i + 2], 16) for i in (0, 2, 4)] for h in hexas], np.uint8)


# Rampes sombres -> claires, dérivées de la palette officielle (bloc STYLE des prompts Gemini).
SABLE = rampe("A87A4E", "BF8F5E", "D0A46C", "DDB880", "E8CA98", "F2DDB6")
ROCHE = rampe("54301F", "74412A", "8A462B", "A95B3D", "C07B50", "D39C6C", "E6BE90")
CALCAIRE = rampe("8C7350", "AF946A", "C9B083", "DFCEA8", "EFE4D1", "F8F2E4")
VERT = rampe("2B4A2A", "3A6331", "527D38", "6F9641", "93AC4C", "BDBB5C")
MER = rampe("16294F", "1F3F6D", "25517A", "2B627D", "2C7F8C", "2C9C98", "62BFAE")
NIL = rampe("1F3F6D", "2B627D", "3A7F9C", "6FB3C4")
ENCRE = np.array([0x1C, 0x14, 0x12], np.uint8)
ECUME = np.array([0xE9, 0xF1, 0xE2], np.uint8)
RELIEF = 34.0   # pixels de carte pour 1000 m


def bruit(forme, echelle, graine, octaves=3):
    """Bruit lisse dans [0, 1]."""
    rng = np.random.default_rng(graine)
    out = np.zeros(forme, np.float32); amp = 1.0; tot = 0
    for o in range(octaves):
        e = max(echelle / 2 ** o, 1.5)
        g = rng.random((int(forme[0] / e) + 4, int(forme[1] / e) + 4)).astype(np.float32)
        yy = np.arange(forme[0]) / e + 1; xx = np.arange(forme[1]) / e + 1
        out += amp * ndimage.map_coordinates(g, np.meshgrid(yy, xx, indexing="ij"), order=1)
        tot += amp; amp *= 0.5
    out /= tot
    return np.clip((out - 0.5) * 1.7 + 0.5, 0, 1)


def tramer(v, ramp, force=0.8):
    """Valeur continue 0..1 -> couleur de rampe, avec tramage de Bayer 4x4."""
    h, w = v.shape
    b = np.tile(BAYER, (h // 4 + 1, w // 4 + 1))[:h, :w]
    i = np.clip(np.floor(v * (len(ramp) - 1) + 0.5 + (b - 0.5) * force), 0, len(ramp) - 1).astype(int)
    return ramp[i]


def tracer(forme, xs, ys, epaisseur):
    """Masque d'une polyligne (coordonnées de carte)."""
    from PIL import Image, ImageDraw
    k = 4
    im = Image.new("L", (forme[1] * k, forme[0] * k), 0)
    d = ImageDraw.Draw(im)
    pts = [(x * k, y * k) for x, y in zip(xs, ys)]
    d.line(pts, fill=255, width=int(epaisseur * k), joint="curve")
    r = epaisseur * k / 2
    for x, y in pts:
        d.ellipse([x - r, y - r, x + r, y + r], fill=255)
    return np.asarray(im.resize((forme[1], forme[0]), Image.BOX)) > 110


def peindre():
    """Renvoie un dictionnaire : couleur (H,W,3), masques eau/nil/vert, décalage vertical dû au relief."""
    H, W = geo.HAUT, geo.LARG
    f = (H, W)
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float64)
    lon, lat = geo.carte_vers_geo(xx, yy)
    alt = geo.altitude(lon, lat)
    terre = geo.masque_terre(lon, lat)
    terre = ndimage.binary_opening(terre, iterations=1) | (ndimage.uniform_filter(terre.astype(float), 5) > 0.75)
    h = np.where(terre, np.maximum(alt, 0), 0)

    # Cours d'eau
    nil = geo.nil_principal()
    nx, ny = geo.geo_vers_carte(nil[:, 0], nil[:, 1])
    nx, ny = geo.adoucir(nx, ny)
    m_nil = tracer(f, nx, ny, 7.0)
    branches = []
    for nom in ("Rosetta Branch", "Damietta Branch"):
        for l in geo.fleuves()[nom]:
            bx, by = geo.geo_vers_carte([p[0] for p in l], [p[1] for p in l])
            bx, by = geo.adoucir(bx, by)
            branches.append((bx, by)); m_nil |= tracer(f, bx, by, 4.6)
    m_nil &= terre
    d_nil, (iy, ix) = ndimage.distance_transform_edt(~m_nil, return_indices=True)

    # Plaine cultivée : terres basses proches du fleuve (altitude relative au Nil le plus proche).
    # Le profil du fleuve est lissé pour ne pas suivre les marches des barrages.
    alt_nil = ndimage.gaussian_filter(h, 2)[iy, ix]
    rel = h - alt_nil
    sud = lat < 24.0
    portee = np.where(sud, 8.0, 38 + 16 * bruit(f, 80, 5))
    vert = terre & (rel < 14) & (d_nil < portee)
    vert |= terre & (d_nil < 8)                                 # toujours une bande de limon
    # Delta : éventail entre les deux branches et leurs marges
    delta = terre & (lat > 30.08) & (h < 16) & (np.abs(lon - 31.15) < 0.30 + (lat - 30.08) * 0.95 + 0.55 * (bruit(f, 90, 8) - .5) + .15 * (bruit(f, 14, 9, 2) - .5))
    vert |= delta
    # Fayoum : dépression à l'ouest du fleuve, avec son lac (plus vaste dans l'Antiquité, tracé interprété)
    fay = (np.hypot((lon - 30.72) * .88, lat - 29.34) < 0.27 + .12 * bruit(f, 40, 14)) & terre
    lac = fay & (alt < -22) & (lat > 29.38)
    vert |= fay & (alt < 24) & ~lac
    # Oasis
    oasis = np.zeros(f, bool)
    for lo, la, rx, ry in [(30.56, 25.45, .13, .26), (30.6, 24.75, .09, .22), (29.0, 25.55, .26, .10), (28.0, 27.05, .15, .08), (28.87, 28.35, .10, .22), (25.52, 29.2, .20, .08)]:
        oasis |= np.hypot((lon - lo) / rx, (lat - la) / ry) + .5 * (bruit(f, 20, 21) - .5) < 0.8
    vert |= oasis
    vert = ndimage.binary_closing(vert, iterations=2) & terre
    vert = ndimage.binary_opening(vert, iterations=1) & ~m_nil & ~lac

    # --- Relief et ombrage (lumière au nord-ouest)
    hs = np.log1p(h / 350.0) * 520 + h * 0.45                      # accentue les petits plateaux
    g1 = ndimage.gaussian_filter(hs, 1.0); g2 = ndimage.gaussian_filter(hs, 6)
    def ombre(a, k):
        gy, gx = np.gradient(a); return np.tanh((gx * .7 + gy * .7) * k)
    o = 0.65 * ombre(g1, 1 / 29.) + 0.5 * ombre(g2, 1 / 11.)

    n1, n2, n3 = bruit(f, 130, 1), bruit(f, 32, 2), bruit(f, 6, 3, 2)
    # Dunes de la Grande Mer de sable : longues crêtes nord-sud, à l'ouest
    ond = xx * 0.92 - yy * 0.30 + 26 * n1 + 8 * n2
    dune = np.sin(ond * 2 * np.pi / 13)
    zone_dune = np.clip((29.6 - lon) / 2.2, 0, 1) * np.clip((n1 - .25) * 2.4, 0, 1) * np.clip((420 - h) / 120, 0, 1)
    v = 0.56 + 0.62 * o + 0.20 * (n2 - .5) + 0.12 * (n3 - .5) + 0.20 * dune * zone_dune
    col = tramer(np.clip(v, 0, 1), SABLE)

    # Désert oriental et Sinaï : roche ocre ; plateaux de part et d'autre de la vallée : calcaire
    est = 1 / (1 + np.exp(-(lon - (32.55 + .25 * (28 - lat).clip(0, 3) / 3)) * 5))
    p_roche = np.clip(est * (0.15 + h / 620) + (h - 520) / 420, 0, 1) + .35 * (n2 - .5)
    p_calc = np.clip(1.15 - d_nil / 112, 0, 1) * np.clip(rel / 60, 0, 1) * (lat > 24.9) + .3 * (n3 - .5)
    b = np.tile(BAYER, (H // 4 + 1, W // 4 + 1))[:H, :W]
    vr = 0.60 + 0.78 * o + 0.16 * (n3 - .5) + np.clip((h - 900) / 5000, 0, .2)
    m = (p_calc > .32 + .36 * b); col[m] = tramer(np.clip(v + .06, 0, 1), CALCAIRE)[m]
    m = (p_roche > .38 + .36 * b) & ~m; col[m] = tramer(np.clip(vr, 0, 1), ROCHE)[m]

    # Falaise encrée au bord des plateaux : liseré sombre là où la pente chute vers le sud-est
    fal = (o < -0.62) & terre & ~vert
    col[fal & (b < .75)] = (col[fal & (b < .75)] * 0.72).astype(np.uint8)

    # --- Cultures : damier irrégulier de parcelles
    rng = np.random.default_rng(12)
    px = (xx + 4 * n2 + .35 * yy) // 5; py = (yy + 4 * n1 - .25 * xx) // 4
    teinte = rng.random(4096)[((px * 73 + py * 151).astype(int)) % 4096]
    bord = (((xx + 4 * n2 + .35 * yy) % 5) < 1) | (((yy + 4 * n1 - .25 * xx) % 4) < 1)
    vv = 0.50 + 0.50 * (teinte - .5) + .22 * (n2 - .5) + .12 * o - .12 * bord
    d_bord = ndimage.distance_transform_edt(vert)
    vv = np.where(d_bord < 2.5, vv + .22, vv)                       # lisière plus sèche
    vv = np.where(d_nil < 3.2, vv - .30, vv)                      # papyrus sombres au bord de l'eau
    vv = np.where((lat > 31.0) & delta, vv - .10 * n2, vv)         # marais du nord du Delta
    col[vert] = tramer(np.clip(vv, 0, 1), VERT, .45)[vert]
    contour = ndimage.binary_dilation(vert) & ~vert & terre & ~m_nil
    col[contour] = (col[contour] * .80).astype(np.uint8)

    # --- Mer : bandes de profondeur tramées, houle, écume au rivage
    mer = ~terre
    d_cote = ndimage.distance_transform_edt(mer)
    houle = np.sin((yy + 5 * n2 + 2.5 * np.sin(xx / 9)) * 2 * np.pi / 9)
    prof = 1.0 - np.clip(d_cote / 125, 0, 1) ** .55
    vm = np.clip(prof * .98 + .05 * houle + .12 * (n1 - .5), 0, 1)
    col[mer] = tramer(vm, MER, .85)[mer]
    crete = mer & (houle > .985) & (n3 > .60) & (d_cote > 5)
    col[crete] = MER[np.clip((vm * 6).astype(int) + 2, 0, 6)][crete]
    col[mer & (d_cote <= 1.01)] = ECUME
    col[mer & (d_cote > 2) & (d_cote <= 3.2) & (n3 > .42)] = MER[6]
    rive = terre & (ndimage.distance_transform_edt(terre) <= 1.01)
    col[rive] = (col[rive] * .62).astype(np.uint8)

    # --- Nil et lac
    d_in = ndimage.distance_transform_edt(m_nil)
    cn = NIL[np.where(d_in <= 1.01, 1, 2)]
    cn[(d_in > 1.01) & (n3 > .66)] = NIL[3]
    col[m_nil] = cn[m_nil]
    dl = ndimage.distance_transform_edt(lac)
    col[lac] = tramer(np.clip(.95 - dl / 24, 0, 1), MER, .7)[lac]
    berge = ndimage.binary_dilation(m_nil | lac) & ~(m_nil | lac) & terre
    col[berge] = VERT[0]

    eau = mer | m_nil | lac
    dy = np.where(eau | vert, 0, h) / 1000 * RELIEF
    dy = np.minimum(dy, ndimage.gaussian_filter(dy, 1.6) + 2.5)
    # Aucun relief ne doit cacher l'eau située juste au nord : le Nil reste continu.
    libre = np.full((H, W), 1e3); n = np.full(W, 1e3)
    for y in range(H):
        n = np.where(eau[y], 0, n + 1); libre[y] = n
    dy = np.where(eau, 0, np.minimum(dy, np.maximum(libre - 2, 0)))
    return {"couleur": col, "eau": eau, "mer": mer, "nil": m_nil, "vert": vert, "dy": dy, "rel": rel, "terre": terre,
            "ligne_nil": (nx, ny), "branches": branches, "lat": lat, "lon": lon, "ombre": o}


def projeter(couches, dy, eau):
    """Vue plongeante : chaque point monte de dy pixels, les lignes du sud recouvrent celles du nord."""
    H, W = dy.shape
    sortie = [c.copy() for c in couches]
    haut = np.round(np.arange(H)[:, None] - dy).astype(int)
    cols = np.arange(W)
    for y in range(H):
        t = haut[y]
        n = np.full(W, y) - t
        for k in range(int(n.max()), -1, -1):                      # du sommet vers la base
            m = (n >= k) & (y - k >= 0)
            c = cols[m]
            for s, src in zip(sortie, couches):
                s[y - k, c] = src[y, c]
    return sortie
