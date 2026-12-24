# Le Nil sur chaque chantier

Relecture du 24 décembre 2026 : rive, côté de l'écran, distance, sens du courant et des bateaux, pour les dix-neuf monuments.

À l'écran, le nord est en haut à droite sur les chantiers de pyramides et au Sphinx. À Karnak il est en haut à gauche, à Abou Simbel en bas à droite. Le fleuve coule toujours vers le nord : on le descend à la rame, on le remonte à la voile, vent dans le dos.

| Monuments | Vraie rive | Le Nil est | Dans le jeu |
|---|---|---|---|
| Djéser, rhomboïdale, pyramide rouge | ouest | à l'est | à l'est, à 140 m (Djéser) et 240 m |
| Khéops, Khéphren, Mykérinos | ouest | à l'est | à l'est, à 210, 500 et 800 m |
| Sphinx | ouest | à l'est, devant les temples | à l'est, à 142 m du milieu de la statue |
| Abou Simbel | ouest | à l'est, devant la façade | devant la façade, à 50 m |
| Grande salle de Karnak | est | à l'ouest, au bout de l'allée | à l'ouest, à 98 m de la porte |
| Temple de Louxor | est | à l'ouest, le long du temple | à l'ouest, à 101 m du milieu de la porte |
| Dix tombes de la Vallée des Rois | ouest | à l'est, à quelques kilomètres, derrière la montagne | invisible, comme en vrai |

## Sources

- Un bras du Nil aujourd'hui disparu coulait au pied du plateau, à l'est des pyramides : [Ghoneim et al., 2024](https://www.nature.com/articles/s43247-024-01379-7.pdf), et à Gizeh [Sheisha et al., 2022](https://pmc.ncbi.nlm.nih.gov/articles/PMC9477388). Il mesurait de 200 à 700 m de large.
- À Karnak, le bras principal passait à l'ouest du temple au Nouvel Empire et s'est encore éloigné depuis : [Pennington et al.](https://eprints.soton.ac.uk/504924/1/Pennington_et_al_Karnak_SOTON.docx). Un bras coulait aussi à l'est ; le jeu ne le montre pas.

## Simplifications voulues

- **Le fleuve est plus étroit et plus proche des pyramides qu'en vrai.** Le quai doit rester sur la carte. La scène du Sphinx, placée d'après les plans, met la rive à environ 360 m de Khéops et 690 m de Khéphren : 150 à 190 m de plus que sur leurs chantiers.
- Le bras de Gizeh et celui de Dahchour sont dessinés comme le fleuve lui-même, sans bassin ni canal séparé.

## Corrigé lors de cette relecture

- **Abou Simbel** : le courant et les bateaux allaient à l'envers, vers le sud.
- **Gizeh** : les bateaux de pierre arrivaient du nord. Tourah et Assouan sont en amont : ils viennent maintenant du sud (`bateaux_du` dans le JSON). À Saqqarah et Dahchour, plus au sud que Tourah, ils viennent bien du nord. Partout, ils repartent par où ils sont venus.
- Des voiliers descendaient le courant voile gonflée, contre le vent : ce sont maintenant des rameurs.
- **Carte d'Égypte** : le temple de Dendérah était dessiné sur la rive nord. Un test vérifie désormais la rive de chaque site.
