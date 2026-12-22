# IMHOTEP : micro-prototype technique

Prototype de validation du choix **Godot 4.7 + C#** (section 16.3 du cahier des charges).
Il ne s'agit pas encore du jeu : il mesure si le moteur tient la charge visée
(60 FPS, 300 à 500 personnages animés, 5 000 à 15 000 blocs individualisés) sur un PC réel.

![Monument de 15 000 blocs, zoom intermédiaire](docs/captures/monument_zoom_0.5.png)

## Ce que le prototype contient

| Fonction testée | Implémentation |
| --- | --- |
| Rendu isométrique 2:1, tuile 128 × 64 | `TileMapLayer` en losange, projection unique dans `game/scripts/Iso.cs` |
| Caméra et zoom multi-niveaux | `IsoCamera` : zoom de 0,12 à 3, déplacement clavier et clic milieu |
| 500 personnages animés | `Sprite2D` sur une planche commune, interpolés entre deux ticks, culling hors écran, animation allégée en vue éloignée |
| 15 000 blocs individualisés | Données compactes (`BlockStore`), dessin par lots `MultiMeshInstance2D` (un lot par chunk de 8 × 8 blocs) |
| Pathfinding | Champs de flux partagés pour les porteurs, A* multi-niveaux pour les creuseurs, budget de calculs par tick |
| Plusieurs couches | Surface et souterrain reliés par un puits ; la galerie se creuse case par case |
| Simulation indépendante du rendu | Bibliothèque C# pure (`src/Imhotep.Simulation`), tick fixe 20 Hz, graine aléatoire |
| Sauvegarde | Binaire versionné, compressé, SHA-256, écriture atomique, 3 sauvegardes auto tournantes |
| Mesures | Panneau de mesures en jeu et mode benchmark qui écrit un rapport |

Les images sont des **placeholders générés par code** : ils respectent les gabarits de la fiche de calibration
(128 × 64, lumière nord-ouest) mais pas encore la direction artistique, qui viendra de la bible graphique.

## Arborescence

```
src/Imhotep.Simulation/        Simulation C# pure, sans Godot (grille, blocs, ouvriers, pathfinding, sauvegarde)
tests/Imhotep.Simulation.Tests xUnit : pathfinding, déterminisme, sauvegarde, performance
game/                          Projet Godot 4.7 (.NET) : rendu, caméra, HUD, benchmark
docs/captures/                 Captures du prototype
```

## Installer et lancer (Windows, tout est gratuit)

1. **Installer le SDK .NET 8** : https://dotnet.microsoft.com/download/dotnet/8.0 (« SDK x64 »).
   Sur un PC professionnel sans droits administrateur : `winget install Microsoft.DotNet.SDK.8` ou demander l'installation au support.
2. **Télécharger Godot 4.7.2 .NET** : https://godotengine.org/download/windows/ , version **.NET**.
   C'est un zip portable : le décompresser, par exemple dans `C:\Outils\Godot`. Aucune installation.
3. **Récupérer le dépôt** : `git clone https://github.com/gjouanjan/imhotep` (ou GitHub Desktop).
4. **Ouvrir le projet** : lancer `Godot_v4.7.2-stable_mono_win64.exe`, « Importer », choisir `game/project.godot`.
5. Cliquer sur **Build** (marteau, en haut à droite), puis **F5** pour lancer.

### Commandes en jeu

| Touche | Action |
| --- | --- |
| Molette | Zoom |
| ZQSD, WASD ou flèches, clic milieu | Déplacer la caméra |
| Tab | Vue surface ou souterrain |
| Espace, 1, 2, 3 | Pause et vitesses |
| F5 et F9 | Sauvegarde et chargement rapides (temps affichés) |
| F3 | Masquer le panneau de mesures |

## Le panthéon du savoir

Touche **P**, ou le bouton en haut à gauche. Trois vues : la frise du temps, les familles et les fiches des monuments.

![Frise du temps](docs/captures/pantheon_frise.png)

- **Avant la construction**, un écran présente le contexte : pourquoi ce monument, à ce moment-là, et quel défi attend le joueur.
- **Une fois le monument achevé**, sa découverte, son histoire et ses personnages se révèlent. La progression est enregistrée
  dans `user://pantheon.json`, à part des parties : elle survit à une nouvelle partie.
- **« Tout révéler »** ouvre tout le savoir sans toucher à la progression.

Tout est en données, dans `game/data/savoir/` :

| Fichier | Contenu |
| --- | --- |
| `chronologie.json` | Périodes de l'histoire égyptienne |
| `catalogue.json` | Tous les monuments : dates, lieu, personnages, numéros du cahier des charges |
| `personnages.json` | Rois, reines, bâtisseurs et explorateurs, avec leurs liens de famille et la certitude de chaque lien |
| `familles.json` | Place de chacun dans les arbres |
| `images.json` | Images d'archives : auteur, source et licence obligatoires (domaine public ou CC0 seulement) |
| `monuments/<id>.json` | Fiche complète, reliée à `data/monuments/<id>.json` par le même identifiant |

Pour ajouter une fiche : écrire `monuments/<id>.json`, puis mettre `"fiche": true` dans le catalogue. Les tests refusent un
personnage inconnu, une date hors d'ordre, une image sans licence libre ou un monument jouable sans fiche.

Pour brancher une nouvelle scène de chantier : implémenter `IMonumentScene`, puis ajouter un `KnowledgeLayer`.

Captures et démonstration : `-- --savoir contexte|frise|familles|monuments[:id] --unlock all` (rien n'est alors enregistré).

Polices : Marcellus et Alegreya, licence SIL OFL (`game/fonts`).

## Mesurer les performances

Depuis le dossier `game`, dans un terminal :

```
"C:\Outils\Godot\Godot_v4.7.2-stable_mono_win64.exe" --path . -- --bench 40
```

Le benchmark enchaîne 4 plans de caméra (vue d'ensemble, monument, porteurs en gros plan, souterrain),
désactive la synchro verticale pour mesurer la marge réelle, puis écrit un rapport Markdown dans :
`%APPDATA%\Godot\app_userdata\Imhotep - prototype technique\bench\`.

Options : `--workers 500 --blocks 15000 --placed 0.8 --seed 1234`.

**Important :** lancé depuis l'éditeur, le jeu tourne en build *debug*, plus lent. Pour la mesure de référence,
exporter le jeu (menu Projet > Exporter > Windows Desktop ; Godot propose de télécharger les modèles d'export,
gratuits) et lancer `build/windows/Imhotep.exe -- --bench 40`.

## Tests

```
dotnet test tests/Imhotep.Simulation.Tests
```

12 tests : contournement d'obstacles, passage surface/souterrain par le puits, champs de flux, pose des blocs,
creusement, déterminisme (même graine, même partie), sauvegarde exacte, reprise identique après chargement,
refus d'un fichier corrompu, écriture atomique, et budget de performance (500 personnages, 15 000 blocs).
Ils tournent aussi automatiquement sur GitHub à chaque push.

## Résultats sur le PC de référence (20/12/2026)

HP EliteBook 850 G8 : i5-1145G7, Intel Iris Xe intégrée, 16 Go, Windows 11. Build release exportée,
OpenGL Compatibility, fenêtre 1600 × 900, 500 personnages et 15 000 blocs, 40 s.

| Plan | FPS moyen | FPS 1 % bas | Image max (ms) | Appels de dessin | Tick simu (ms) |
| --- | --- | --- | --- | --- | --- |
| Vue d'ensemble (zoom 0,15) | 247 | 176 | 7,4 | 131 | 0,14 |
| Monument (zoom 0,5) | 354 | 270 | 5,4 | 40 | 0,12 |
| Porteurs (zoom 2,0) | 480 | 330 | 5,0 | 8 | 0,13 |
| Souterrain (zoom 0,8) | 428 | 330 | 4,5 | 4 | 0,15 |

Sauvegarde : 37 ms pour 116 Ko. Chargement : 11 ms. **Objectif 60 FPS tenu sur tous les plans, avec environ 3 fois de marge au pire cas.**
Un seul passage de mesure : les écarts de quelques dizaines de FPS d'un passage à l'autre sont du bruit.

## Premières mesures (machine de développement cloud, sans carte graphique)

Ces chiffres valident la partie processeur ; les FPS doivent être mesurés sur ton PC.

| Mesure | Résultat |
| --- | --- |
| Tick de simulation, 500 personnages et 15 000 blocs | 0,07 à 0,1 ms en moyenne (budget : 50 ms à 20 Hz) |
| Appels de dessin, 12 000 blocs posés, zoom intermédiaire | 41 |
| Appels de dessin, vue d'ensemble avec 493 personnages visibles | 125 |
| Mémoire vidéo | 19 Mo |
| Sauvegarde complète | 114 Ko, environ 25 ms |
| Chargement | environ 20 ms |

## Limites connues et suites prévues

- Tri de profondeur blocs/personnages au niveau du chunk : un personnage collé à un flanc du monument peut
  être mal ordonné sur quelques pixels. À affiner si le défaut se voit avec les vrais sprites.
- Les porteurs ne s'évitent pas encore (pas de collisions entre personnages) et posent les blocs depuis le pied du monument :
  rampes et montée des blocs viendront avec le système de construction.
- Pathfinding hiérarchique (HPA*) à ajouter quand la carte grandira ; le A* actuel suffit à 128 × 128.
- Sauvegarde écrite à la main pour rester sans dépendance ; passage prévu à MessagePack-CSharp (MIT).
