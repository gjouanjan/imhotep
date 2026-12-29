# Les vrais hiéroglyphes

Demande de Guillaume (25 décembre 2026) : employer ses planches de hiéroglyphes, de statues, d'obélisques et de décors de tombes, et reproduire si possible les vrais signes. Il a aussi voulu qu'un clic sur un cartouche donne le nom du roi et sa traduction.

## Ce qui est vrai, ce qui est composé

- **Vrai** : les signes (police Noto Sans Egyptian Hieroglyphs, licence OFL, jointe dans `outils/hieroglyphes`), les deux cartouches des onze rois, leurs noms d'Horus, les titres royaux, les noms et épithètes des dieux, les formules courantes (« doué de vie, comme Rê, éternellement », offrande que donne le roi…). Les titulatures suivent les articles de Wikipédia en français consacrés à chaque roi.
- **Composé** : l'ordre des textes et leur place sur chaque mur. Les scènes reprennent les sujets propres à chaque tombe, dessinés d'après les planches.
- **Non recopié** : les grands livres (Amdouat, Livre des Portes, Litanie de Rê…) comptent des centaines de colonnes. Leur titre est écrit, puis viennent des formules et des noms, pas le livre entier.
- **Séthi Ier** : dans sa tombe, Osiris remplace l'animal de Seth dans son nom. Les temples gardent Seth.
- **Pas de texte** dans les chambres des pyramides de la IVe dynastie : il n'y en avait pas.

## Qui signe quoi

| Monument | Roi |
|---|---|
| KV20, KV34, KV35, WV22 | Hatchepsout, Thoutmosis III, Amenhotep II, Amenhotep III |
| KV62, KV57, KV17 | Toutânkhamon et Aÿ, Horemheb, Séthi Ier |
| KV7, KV11, KV9 | Ramsès II, Ramsès III, Ramsès VI |
| Karnak | nord : Séthi Ier ; sud : Ramsès II ; deuxième pylône : Horemheb ; obélisque : Hatchepsout |
| Louxor, Ramesséum, Abou Simbel | Ramsès II |

## Le clic sur un cartouche

Un clic sur un cartouche ouvre une petite fiche : le roi, le nom de couronnement ou de naissance, le cartouche en grand, sa lecture, sa traduction, et ce que l'on reconnaît parmi les signes. La souris devient une main au-dessus d'un cartouche lisible. Échap ou un clic ailleurs ferme la fiche. Cela marche dès le dessin rouge dans les tombes, et dès que la pierre est sculptée dans les temples.

Où : parois et piliers des dix tombes et des salles d'Abou Simbel, colonnes de Karnak, pylônes de Louxor et du Ramesséum, leurs longs murs. Pas encore : obélisques, façade d'Abou Simbel, pylônes et dehors de Karnak, architraves.

- Textes : `game/data/cartouches.json`. Images et places : `game/assets/cartouches`, `game/assets/tombes/*_noms.json`.
- Code : `Cartouches.cs`, `CartoucheCard.cs`, et `CartoucheAt` dans `TombRenderer`, `HallView`, `GateView`.
- Pour une capture : `-- --monument kv17 --advance 40000 --focus J --cartouche`.

## Le mobilier des tombes

Quinze pièces des planches de Guillaume, à leur taille réelle : chacal sur son brancard, vases canopes, coffres, lit aux lions, char, bateaux modèles, statuettes. Taille d'un canope 42 cm, d'une statuette 80 cm, d'un bateau 1,30 m (KV62). Elles paraissent quand la tombe est achevée.

## Refaire les images

Le dépôt privé des planches est attendu à côté de celui-ci, ou dans `IMHOTEP_IMAGES`.

```
python3 outils/decors_tombes/generer.py        # parois des tombes et d'Abou Simbel, 15 s
python3 outils/decors_tombes/mobilier.py       # mobilier
python3 outils/karnak/generer.py               # puis louxor, ramesseum, abou_simbel : plusieurs minutes chacun
python3 outils/hieroglyphes/noms.py            # à relancer après tout changement de décor
```
