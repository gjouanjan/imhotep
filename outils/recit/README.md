# Fabriquer un récit

1. `texte_djeser.py` : le texte dit par Imhotep, chapitre par chapitre, et la voix de chaque étape (Supertonic 3, voix M5, sur l'ordinateur, gratuit).
   `voix_djeser.json` : pour chaque phrase, l'orthographe donnée à la voix (« Djézère », « À l'èste »...) et l'instant où elle commence. Chaque phrase est dite à part, en plusieurs prises, et on garde celle qu'une reconnaissance vocale comprend exactement.
2. `scene_djeser.py` : la mise en scène de chaque étape (caméra, avancement du chantier, croquis, tableau, trouvailles du carnet).
3. `assembler.py` : réunit les deux dans `game/data/recit/djeser.json`, avec les temps des sous-titres.
4. `images.py` : vignettes du carnet et croquis. `images_p.py CHEMIN/imhotep-images` : planches P219 à P221 de Guillaume (colonnade, serdab, visages d'Imhotep).
5. `tableaux3d.py` et `enceinte3d.py` : tableaux et enceinte calculés avec Blender (`pip install bpy`), textures de Poly Haven (CC0).
   `ranger3d.py TABLEAUX ENCEINTE` met ces rendus à la taille du jeu.
6. `funerailles3d.py` : le traîneau funéraire du roi (Blender) ; la mise au tombeau elle-même est la scène « caveau » de `tableaux3d.py`.
7. `photos.py DOSSIER` : photos d'archives libres de droits, recadrées et jamais retouchées, avec auteur et licence dans `game/data/recit/djeser_photos.json`.
   Le récit saute celles qui manquent. Wikimedia refuse vite les téléchargements en série : les demander une à une et ne pas insister.

Dans `scene_djeser.py` : `cortege` (trajet du convoi), `reperes` (noms posés sur la scène), `coupe` (changement de plan sous un voile sombre), `photo:<id>` à la place d'un croquis ou d'un tableau.

Contrôle : `-- --recit djeser --planche DOSSIER --etapes 2.3@0.5,3.4@0.2` écrit une image par étape et par instant.
Essai complet, sans écran, en une minute environ : `godot --headless --fixed-fps 12 --path game -- --recit djeser --visite-essai`
(toutes les étapes s'enchaînent et le carnet se remplit ; le journal finit par « Visite finie : 18 trouvailles sur 18 »).

## Dans le code

- L'état du chantier à un instant du récit est calculé, jamais joué, ce qui permet de sauter d'une étape à l'autre : `src/Imhotep.Simulation/Story` et `Simulation.Story.cs`.
- Écran de visite, dans `game/scripts` : `StoryPlayer.cs` (voix, sous-titres, caméra, chapitres), `StoryPaper.cs` (croquis), `StoryTableau.cs` (tableaux plein écran), `Enclosure.cs` (enceinte).
- Après la visite : `StoryPlayer.Hub.cs` (monument achevé, tombeau en coupe, rideau du temps, chapitres, informations, photos). L'ouvrir : `-- --recit djeser --acheve` (ou `--acheve coupe`, `tombeau`, `rideau`, `chapitres`, `infos`, `photos`).
- Cortège du roi : `Funeral.cs`. Photos : `StoryPhotos.cs`.
- Carnet : `StoryNotebook.cs`. Frise du temps : `CampaignMap.cs` et `CampaignMapHud.cs`. Progression du visiteur : `StorySession.cs`.
- Ouvrir une étape précise : `-- --recit djeser --etape 2.7`. Les chapitres et les étapes se comptent à partir de 0.
- Voix, sons et licences : `outils/sons/SOURCES.md`.
