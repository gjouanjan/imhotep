#!/bin/sh
# Illustrations des tombes pour la carte et la vallée : chambre funéraire achevée, photographiée dans le jeu.
# Usage, depuis la racine du dépôt : GODOT=/chemin/vers/godot sh tools/vallee/illustrations.sh   (Python avec pillow)
set -e
tmp=$(mktemp -d)
for t in kv20:J2:0.62 kv34:J:0.42 kv35:J:0.42 wv22:J:0.42 kv62:J:0.7 kv57:J:0.42 kv17:J:0.42 kv7:J:0.42 kv11:J:0.42 kv9:J:0.45; do
  id=${t%%:*}; reste=${t#*:}
  "${GODOT:-godot}" --path game --resolution 1600x900 res://scenes/Tombe.tscn -- --monument "$id" --advance 6000 --nohud \
    --focus "${reste%%:*}" --zoom "${reste##*:}" --screenshot "$tmp/$id.png"
done
python3 "$(dirname "$0")/recadrer.py" "$tmp" game/assets/carte/monuments
