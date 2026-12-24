# Le Nil sur chaque chantier

Relecture du 24 décembre 2026 : rive, côté de l'écran, distance, sens du courant et des bateaux, pour les dix-neuf monuments.

À l'écran, le nord est en haut à droite sur les chantiers de pyramides et au Sphinx. À Karnak il est en haut à gauche, à Abou Simbel en bas à droite. Le fleuve coule toujours vers le nord : on le descend à la rame, on le remonte à la voile, vent dans le dos.

| Monuments | Vraie rive | Le Nil est | Dans le jeu |
|---|---|---|---|
| Djéser | ouest | à l'est | à l'est, à 800 m |
| Rhomboïdale, pyramide rouge | ouest | à l'est | à l'est, à 850 et 910 m |
| Khéops, Khéphren, Mykérinos | ouest | à l'est | à l'est, à 360, 700 et 990 m |
| Sphinx | ouest | à l'est, devant les temples | à l'est, à 142 m du milieu de la statue |
| Abou Simbel | ouest | à l'est, devant la façade | devant la façade, à 50 m |
| Grande salle de Karnak | est | à l'ouest, au bout de l'allée | à l'ouest, à 98 m de la porte |
| Temple de Louxor | est | à l'ouest, le long du temple | à l'ouest, à 101 m du milieu de la porte |
| Dix tombes de la Vallée des Rois | ouest | à l'est, à quelques kilomètres, derrière la montagne | invisible, comme en vrai |

## Sources

- Un bras du Nil aujourd'hui disparu coulait au pied du plateau, à l'est des pyramides : [Ghoneim et al., 2024](https://www.nature.com/articles/s43247-024-01379-7.pdf), et à Gizeh [Sheisha et al., 2022](https://pmc.ncbi.nlm.nih.gov/articles/PMC9477388). Il mesurait de 200 à 700 m de large.
- À Karnak, le bras principal passait à l'ouest du temple au Nouvel Empire et s'est encore éloigné depuis : [Pennington et al.](https://eprints.soton.ac.uk/504924/1/Pennington_et_al_Karnak_SOTON.docx). Un bras coulait aussi à l'est ; le jeu ne le montre pas.

## Les distances

Mesurées de la face est de la pyramide jusqu'au bord de la vallée, sur le relief actuel (tuiles d'altitude Terrarium), en marchant vers l'est : c'est là que commence la plaine inondable, et l'ancien bras du fleuve longeait ce bord.

| Pyramide | Bord de la vallée aujourd'hui | Avant, dans le jeu | Maintenant |
|---|---|---|---|
| Djéser | environ 800 m | 140 m | 800 m |
| Rhomboïdale | environ 1 600 m | 240 m | 850 m |
| Pyramide rouge | environ 2 000 m | 240 m | 910 m |
| Khéops | environ 500 m | 210 m | 360 m |
| Khéphren | environ 800 m | 500 m | 700 m |
| Mykérinos | environ 800 m | 800 m | 990 m |

- **Gizeh** : la rive est une seule ligne droite, la même dans la scène du Sphinx et sur les trois chantiers, placée d'après le temple de la vallée de Khéphren. La vraie vallée est sinueuse, d'où l'écart avec la colonne de gauche.
- **Dahchour** : le relief met la plaine bien plus loin, mais un bras du fleuve remontait vers les pyramides (Ghoneim et al., « Dahshur Inlet ») jusqu'au bassin du temple bas. Le jeu met la rive à ce bassin ; sa distance exacte est une **estimation**. La pyramide rouge partage la même rive : aucun port n'y est fouillé.
- **Le trajet est plus long**, les années promises au roi restent tenables : voir les chantiers complets ci-dessous.

Un chantier complet par ligne, bien conduit, avec le fleuve à sa nouvelle place :

| Pyramide | Attendue par le roi | Finie |
|---|---|---|
| Djéser | an 19 | an 18 |
| Rhomboïdale, pente adoucie | an 30 | an 29 |
| Pyramide rouge, petites équipes au loin, temple de brique | an 41 | an 40 |
| Pyramide rouge, grandes équipes au loin, temple de calcaire | an 41 | an 42 |
| Khéops | an 27 | an 24 |
| Khéphren | an 22 | an 22 |
| Mykérinos | an 20 | an 20 |

À la pyramide rouge, trois autres conduites (moyenne, demandes refusées, grandes équipes et temple de brique) finissent aussi en l'an 40. La dernière pierre s'y pose la même année qu'avant : c'est le temple de calcaire qui coûte les deux ans, pas le fleuve.

Une partie commencée avant ce changement garde le fleuve là où il était ; les quartiers qui tomberaient dans l'eau ne sont pas dessinés.

## Simplifications voulues

- Le bras de Gizeh et celui de Dahchour sont dessinés comme le fleuve lui-même, sans bassin ni canal séparé, et droits.

## Corrigé lors de cette relecture

- **Abou Simbel** : le courant et les bateaux allaient à l'envers, vers le sud.
- **Gizeh** : les bateaux de pierre arrivaient du nord. Tourah et Assouan sont en amont : ils viennent maintenant du sud (`bateaux_du` dans le JSON). À Saqqarah et Dahchour, plus au sud que Tourah, ils viennent bien du nord. Partout, ils repartent par où ils sont venus.
- Des voiliers descendaient le courant voile gonflée, contre le vent : ce sont maintenant des rameurs.
- **Carte d'Égypte** : le temple de Dendérah était dessiné sur la rive nord. Un test vérifie désormais la rive de chaque site.
