"""Les vraies inscriptions gravées sur les volumes calculés (façade d'Abou Simbel, pylônes, obélisques, socles).

u et v se comptent en cadrats, v vers le haut ; « haut » est la valeur de v où le texte commence. Rend vrai dans le creux d'un signe.
"""
from functools import lru_cache
import numpy as np
from PIL import Image
import signes as H
import textes as T

P = 40                                       # pixels par cadrat


def suite(roi):
    return T.titulature(roi) + [f"{T.PAROLES}-{T.DIEUX['amon']}", T.DONNE, f"{T.SANTE}-{T.JOIE}-{T.DJET}"]


@lru_cache(None)
def _colonnes(roi):
    t = suite(roi)
    c = [np.asarray(H.colonnes(t, P, 48 * P, P * .74, "plein", None, teinte="000000", debut=d))[..., 3] > 110 for d in (0, 1, 2, 3)]
    return np.hstack(c)


@lru_cache(None)
def _ligne(roi):
    a = H.ligne("-".join(["S34"] + T.titulature(roi)[1:] + [T.VIE]), P * .84, "plein", "000000")
    c = Image.new("L", (a.width + P // 6, P), 0)
    c.paste(a.getchannel("A"), (0, (P - a.height) // 2))
    return np.asarray(c) > 110


def signes(u, v, graine=0, roi="ramses_ii", haut=48.0, rang=False):
    """« rang » : une seule ligne horizontale, haute d'un cadrat ; sinon des colonnes larges d'un cadrat."""
    if rang:
        a = _ligne(roi)
        ou = (v >= 0) & (v < 1)
        return ou & a[np.clip(((1 - v) * P).astype(int), 0, P - 1), np.mod((u * P).astype(int) + graine * 97, a.shape[1])]
    a = _colonnes(roi)
    return a[np.mod(((haut - v) * P).astype(int), a.shape[0]), np.mod(((u + graine) * P).astype(int), a.shape[1])]


@lru_cache(None)
def _nom(texte, forme):
    return np.asarray(H.cartouche(texte, 60, True, "plein", None, "000000", "000000", long=round(90 * forme)))[..., 3] > 110


def cartouche(u, v, roi="ramses_ii", forme=1.9, lequel=1):
    """Un nom de roi dans son anneau, u et v entre 0 et 1, « forme » fois plus haut que large."""
    a = _nom(T.noms(roi)[lequel], forme)
    ou = (u >= 0) & (u < 1) & (v >= 0) & (v < 1)
    return ou & a[np.clip(((1 - v) * a.shape[0]).astype(int), 0, a.shape[0] - 1), np.clip((u * a.shape[1]).astype(int), 0, a.shape[1] - 1)]
