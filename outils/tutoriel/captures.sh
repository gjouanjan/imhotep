#!/bin/sh
# Captures du jeu pour le guide : ./outils/tutoriel/captures.sh GODOT DOSSIER
# À relancer quand l'interface change, puis outils/tutoriel/images.py INSPIRATION DOSSIER.
set -e
godot=$1; dossier=$(mkdir -p "$2" && cd "$2" && pwd)
cd "$(dirname "$0")/../.."
jeu() { "$godot" --path game --resolution 1600x900 -- "$@"; }
# Onze secondes d'attente : les annonces du haut de l'écran se sont effacées.
jeu --monument djeser --projet-rampe 3:4:1 --prebuilt 0.5 --advance 300 --focus monument --zoom 0.5 --shot-delay 11 --screenshot "$dossier/ecran.png"
jeu --monument djeser --projet-rampe 3:4:1 --prebuilt 0.3 --advance 300 --page ouvriers --focus entrepot --zoom 2 --shot-delay 11 --screenshot "$dossier/equipes.png"
jeu --monument djeser --rampe 1 --prebuilt 0.411 --advance 1 --screenshot "$dossier/rampe.png"
"$godot" --path game --resolution 1600x900 res://scenes/Tombe.tscn -- --monument kv17 --advance 472 --screenshot "$dossier/roche.png"
jeu --carte-capture "$dossier/carte.png"
