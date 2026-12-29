"""Les inscriptions du jeu, en codage de Gardiner. Rien n'est inventé : noms de rois attestés, et formules qui se lisent partout sur les monuments.

Noms : titulatures de Wikipédia en français, page de chaque roi (références de Beckerath). Les formules (« doué de vie comme Rê », « paroles dites par »…)
sont celles de la grammaire de Gardiner ; l'orthographe choisie est l'une des plus courantes. Les grands livres funéraires ne sont pas recopiés en entier :
le jeu écrit leur titre, puis la titulature et ces formules. Voir docs/conception/hieroglyphes.md.
"""

# Pour chaque roi : nom d'Horus, nom de roi de Haute et Basse-Égypte, nom de fils de Rê.
ROIS = {
    "hatchepsout": ("F12-S29-X1:D28-D28:D28", "N5-C10-D28", "M17-Y5:N35-W9-F4:X1-A51-X1:Z2"),
    "thoutmosis_iii": ("E2:D40-N28-G17-R19", "N5-Y5-L1", "G26-F31-S29-F35-L1:Z2"),
    "amenhotep_ii": ("E2:D40-G36:D21-F9:F9", "N5:O29-L1:Z2", "M17-Y5:N35-R4:X1*Q3-R8-S38-O28"),
    "amenhotep_iii": ("E2:D40-N28-G17-C10", "N5-C10-V30", "M17-Y5:N35-R4:X1*Q3-S38-R19"),
    "toutankhamon": ("E1:D44-X1-G43-X1-F31-S29-X1-G43-Z2", "N5-L1:Z2:V30", "M17-Y5:N35-X1-G43-X1-S34-S38-O28-M26"),
    "horemheb": ("E2:D40-M44-G43-G13-S29-P8-Z7", "N5-D45-L1:Z2-N5-U21:N35", "M17-Y5:N35-U6-G5-S3-Aa15:W3"),
    "sethi_ier": ("E2:D40-N28-G17-R19-S29-S34-N17:N17", "N5-C10-Y5", "Q3:X1-V28-C7-M17-M17-U6-N35"),
    "ramses_ii": ("E1:D44-C10-U6", "N5-F12-C10-N5-U21:N35", "M17-Y5:N35-N5-N36-F31-S29-S29"),
    "ramses_iii": ("E1:D44-O29-M23-M17-M17-X1:Z2", "N5-F12-C10-M17-Y5:N35:N36", "N5-F31-O34:O34-S38-O28"),
    "ramses_vi": ("E1:D44-O29:D36-N35:M3-Aa1*X1:D44-S29-S34-N19", "N5-V30-C10-M17-Y5:N35:N36", "N5-F31-O34:O34-C12-R8-S38-O28"),
    "ay": (None, "N5-L1-L1:Z2-D4:Aa11-C10", "R8-M17-X1:I9-M17-A2-M17-M17"),
    "djeser": ("R8-D21:F32", None, None),
    "khephren": (None, "N5-N28-I9", None),
    "mykerinos": (None, "N5-Y5-D28:D28*D28", None),
}
# Dans la tombe de Séthi Ier, l'animal de Seth est évité : Osiris prend sa place dans le nom du roi (ici Q1:D4-A40, orthographe simplifiée).
SETHI_TOMBE = "Q3:X1-V28-A40-M17-M17-U6-N35"

VIE = "X8-S34-W19-N5:Z1"                       # di ankh mi Râ : doué de vie comme Rê
DJET = "I10-X1:N17"                            # djet : à jamais
TOUT = "S34-R11-S40-V30"                       # toute vie, durée et force
DONNE = "X8:N35-N35:V31-S34-S40-V30"           # je t'ai donné toute vie et toute force
SANTE = "S29-N35:D58-V30"                      # toute santé
JOIE = "F40-X1:F34-V30"                        # toute joie
DEUX_TERRES = "V30:N16:N16"                    # maître des Deux Terres
COURONNES = "V30:N28:Z2"                       # maître des couronnes
FILS_RE = "G39-N5:Z1"
ROI = "M23:X1-L2:X1"                           # roi de Haute et Basse-Égypte
JUSTIFIE = "U1-Aa11:D36-P8"                    # juste de voix
OSIRIS_ROI = "Q1:D4-M23:X1"                    # l'Osiris, le roi
PAROLES = "I10-S43-M17-N35"                    # paroles dites par
AIME = "U6"                                    # aimé de

DIEUX = {
    "osiris": "Q1:D4-A40-W17-R14-X1:N25-R8-O29-V30-U23-D58-N26:X1*O49",          # Khentyimentiou, le grand dieu, maître d'Abydos
    "isis": "Q1-X1:H8-B1-G36:D21-X1-R8-G14-X1",                                    # Isis la grande, mère du dieu
    "anubis": "M17-N35:Q3-G43-E15-D1:Z1-N26:Z1-I9-R8-O29",                         # Anubis qui est sur sa montagne
    "horus": "G5-G39-Q1-X1:H8",                                                    # Horus fils d'Isis
    "re": "N5:Z1-G9-N19-R8-O29-V30:N1",                                           # Rê-Horakhty, le grand dieu, maître du ciel
    "thot": "G26-V30-R8-S43-Z2",                                                   # Thot, maître des paroles divines
    "hathor": "O10-V30:X1-N1-R14-X1:N25",                                          # Hathor, dame du ciel, à l'Occident
    "amon": "M17-Y5:N35-N5:Z1-V30-W11:W11:W11-N16:N16-W17-M17-Q3:X1-Q1-Q1-Q1-O49",  # Amon-Rê, maître des trônes des Deux Terres, à la tête de Karnak
    "mout": "G14-X1-V30:X1-N1",                                                    # Mout, dame du ciel
    "khonsou": "Aa1:N35-M23-G43-G17-R19-F35-R4:X1*Q3",                             # Khonsou dans Thèbes, Neferhotep
    "ptah": "Q3:X1-V28-C19-V30-C10",                                               # Ptah, maître de Maât
}
LITANIE = "G17-D46:X1-Y1-N35-N14-A30-N5:Z1-G17-R14-X1:N25-N14-A30-X1:U15-G17-G17-R14-X1:N25"   # Livre d'adorer Rê dans l'Occident, d'adorer Atoum dans l'Occident
AMDOUAT = "Z11-G17-X1-N15"                     # ce qui est dans la Douat
ENCENS = "D4:X1-S29-R8-N33:Z2-N35-M17-X1:I9-D4:I9-X8-S34"                          # encenser pour son père, qu'il fasse « doué de vie »
MAAT = "D37:X1-C10-N35-M17-X1:I9-D4:I9-X8-S34"                                     # donner Maât à son père


def noms(roi, tombe=False):
    h, t, n = ROIS[roi]
    if tombe and roi == "sethi_ier": n = SETHI_TOMBE
    return h, t, n


def titulature(roi, tombe=False):
    """Le roi vivant sur un temple ; l'Osiris roi, juste de voix, dans sa tombe."""
    h, t, n = noms(roi, tombe)
    if tombe:
        return [f"{OSIRIS_ROI}-{DEUX_TERRES}-<{t}>", f"{FILS_RE}-{COURONNES}-<{n}>-{JUSTIFIE}"]
    return [f"G5-{h}", f"{ROI}-{DEUX_TERRES}-<{t}>", f"{FILS_RE}-{COURONNES}-<{n}>-{VIE}-{DJET}"]


def dieu(qui, roi=None, tombe=False):
    r = [f"{PAROLES}-{DIEUX[qui]}", f"{DONNE}-{SANTE}-{JOIE}-W19-N5:Z1-{DJET}"]
    return r


def aime(qui, roi):
    """« Roi aimé d'Amon » : la fin des grandes bandes d'inscriptions."""
    return f"{DIEUX[qui].split('-V30')[0]}-{AIME}-{VIE}"


def cle(texte):
    """« roi:1 » pour un nom de couronnement, « roi:2 » pour un nom de naissance, d'après les signes d'un cartouche ; None si aucun roi ne le porte."""
    import signes as H
    global _CLES
    if _CLES is None:
        _CLES = {}
        for tombe in (True, False):
            for roi in ROIS:
                for k in (1, 2):
                    if (t := noms(roi, tombe)[k]): _CLES[H._dedans(("c", H.paires(H.lit(t))))] = _CLES[H._dedans(("c", H.lit(t)))] = f"{roi}:{k}"
    return _CLES.get(texte)


_CLES = None
