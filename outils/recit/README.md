# Fabriquer un récit

1. `texte_djeser.py` : le texte dit par Imhotep, chapitre par chapitre, et la voix de chaque étape (Supertonic 3, voix M5, sur l'ordinateur, gratuit).
2. `scene_djeser.py` : la mise en scène de chaque étape (caméra, avancement du chantier, croquis, tableau, trouvailles du carnet).
3. `assembler.py` : réunit les deux dans `game/data/recit/djeser.json`, avec les temps des sous-titres.
4. `images.py` : vignettes du carnet et croquis. `images_p.py CHEMIN/imhotep-images` : planches P219 à P221 de Guillaume (colonnade, serdab, visages d'Imhotep).
5. `tableaux3d.py` et `enceinte3d.py` : tableaux et enceinte calculés avec Blender (`pip install bpy`), textures de Poly Haven (CC0).
   `ranger3d.py TABLEAUX ENCEINTE` met ces rendus à la taille du jeu.

Contrôle : `-- --recit djeser --planche DOSSIER --etapes 2.3@0.5,3.4@0.2` écrit une image par étape et par instant.
Essai complet, sans écran, en une minute environ : `godot --headless --fixed-fps 12 --path game -- --recit djeser --visite-essai`
(toutes les étapes s'enchaînent et chaque trouvaille est cliquée ; le journal finit par « Visite finie : 18 trouvailles sur 18 »).
