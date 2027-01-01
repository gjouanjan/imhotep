# Fabriquer un récit

1. `texte_djeser.py` : le texte dit par Imhotep, chapitre par chapitre, et la voix de chaque étape (Supertonic 3, voix M5, sur l'ordinateur, gratuit).
   `voix_djeser.json` : pour chaque phrase, l'orthographe donnée à la voix (« Djézère », « À l'èste »...) et l'instant où elle commence. Chaque phrase est dite à part, en plusieurs prises, et on garde celle qu'une reconnaissance vocale comprend exactement.
2. `scene_djeser.py` : la mise en scène de chaque étape (caméra, avancement du chantier, croquis, tableau, trouvailles du carnet).
3. `assembler.py MONUMENT [DOSSIER_DES_VOIX]` : réunit les deux dans `game/data/recit/<monument>.json`, avec les temps des sous-titres.
4. `images.py` : vignettes du carnet et croquis. `images_p.py CHEMIN/imhotep-images` : planches P219 à P221 de Guillaume (colonnade, serdab, visages d'Imhotep).
5. `tableaux3d.py` et `enceinte3d.py` : tableaux et enceinte calculés avec Blender (`pip install bpy`), textures de Poly Haven (CC0).
   `ranger3d.py TABLEAUX ENCEINTE` met ces rendus à la taille du jeu.
6. Cortèges du roi : `cortege.py CHEMIN/imhotep-images/inspiration` (les marcheurs : prêtres, famille, pleureuses, porteurs) et `funerailles3d.py` (Blender : ce qui porte le roi, traîneau, dais, lit ou barque).
   Chaque roi a le sien, composé dans `Form()` de `Funeral.cs`. Images peintes : `images_funerailles.py CHEMIN/generations/P` (planches P230 à P244) : `depose_a` et `depose_b`, même cadrage, avant et après la fermeture, et `convoi`.
   Flammes et fumée : places relevées dans `StoryTableau.Funerailles.cs`. Prévoir ces trois images, propres au roi, dès le début de chaque nouveau monument.
7. `photos.py DOSSIER [MONUMENT]` : photos d'archives libres de droits, recadrées et jamais retouchées, avec auteur et licence dans `game/data/recit/djeser_photos.json`.
   Le récit saute celles qui manquent. Wikimedia refuse vite les téléchargements en série : les demander une à une et ne pas insister.

8. Khéops : `texte_kheops.py`, `scene_kheops.py`, `voix_kheops.json`, `tableaux_kheops.py` (rendus Blender) et `images_kheops.py DECOUPES RENDUS` (carnet, papyrus, rangement des rendus).
9. Pyramide rhomboïdale : les mêmes fichiers, avec `rhomboidale` dans leur nom. Tranches de `pierres` : 1 pyramide aiguë, 2 enveloppe, 3 pente raide, 4 pointe.
10. Pyramide rouge : les mêmes fichiers, avec `pyramide_rouge` dans leur nom. Tranches de `pierres` : 1 grandes assises, 2 les trois salles, 3 cœur jusqu'à 70 m, 4 pointe. `enceinte` y élève le temple de l'est ; `fermeture` 1 montre le cercueil, 2 le sol arraché et l'escalier des visiteurs (`cercueil`, `escalier` et `en_long` dans la fiche du monument).
11. Khéphren : les mêmes fichiers, avec `khephren` dans leur nom. Tranches de `pierres` : 1 l'assise de granit et le toit de la chambre, 2 le cœur jusqu'à 76 m, 3 la pointe. `fermeture` 1 ferme le sarcophage et fait tomber la herse, 2 la relève à moitié et casse le couvercle (`sarcophage` et `herse` dans la fiche du monument). Images de contrôle : lancer Godot avec `--fixed-fps 30`, sinon les croquis n'ont pas le temps de s'ouvrir.
   De 2 à 2,05, le passage entre les deux chambres se perce ; de 2,85 à 3, les fissures s'ouvrent et les troncs de cèdre se calent (`ProfileView.cs`).

Dans `scene_djeser.py` et `scene_kheops.py` : `cortege` (trajet du convoi ; `vers` : ouest, nord, sud ou barque), `lumiere` (aube, couchant ou torches, pour le convoi), `reperes` (noms posés sur la scène), `coupe` (changement de plan sous un voile sombre), `photo:<id>` à la place d'un croquis ou d'un tableau.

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

## Raconter une autre pyramide lisse

Tout ce qui suit marche déjà pour Khéops et se règle dans `scene_<monument>.py` :

- `pierres` va de tranche en tranche, une par phase « assises » de la fiche du monument ; la rampe droite, puis la rampe tournante, suivent seules.
- `vue="interieur"` montre la coupe nord-sud ; `salle:<id>:dy,dz` vise une salle, en mètres vers le sud et vers le haut. `coupe` cadre la pyramide ouverte.
- `fermeture` : 0 ouvert, 1 scellé (herses, bouchons, sortie des hommes), 2 pillé, pour les chapitres d'après.
- `ACHEVE` : les trois vues du monument achevé et les noms posés sur la coupe.
- Une pyramide bâtie en deux projets (rhomboïdale) : `bande` à 1 prépare le terrain de l'enveloppe, puis `pierres` passe à la tranche suivante ; remettre `rampe` à 0 avant, à 1 après.
- Lieux en plus : `satellite` (petite pyramide) et `temple_bas`.
- La butte de roche gardée au centre reste sous le sable jusqu'à l'étape où `terrain` avance.

Reste à écrire pour chaque monument : ses croquis (`StoryPaper.<Monument>.cs`), ses tableaux (`StoryTableau.cs`), son nom dans `HomeScreen.cs` et des tests comme `StoryKheopsTests.cs`.
