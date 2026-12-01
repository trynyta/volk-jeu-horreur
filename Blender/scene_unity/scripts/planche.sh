#!/bin/sh
# Usage : sh planche.sh <sortie.png> <prefixe>   (assemble controle/<prefixe>_*.png en 3 colonnes)
cd "$(dirname "$0")/../.."
L=$(ls scene_unity/controle/$2_*.png | grep -v planche)
TW=480 TH=270 COLS=3 "/c/Program Files/Blender Foundation/Blender 5.3/blender.exe" -b --python scene_unity/scripts/planche_textures.py -- scene_unity/controle/$1 $L 2>&1 | grep PLANCHE
