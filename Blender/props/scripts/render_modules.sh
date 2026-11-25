#!/bin/bash
# Rend les modules passés en argument (vignettes de contrôle) puis une planche par module.
B="/c/Program Files/Blender Foundation/Blender 5.3/blender.exe"
ROOT="C:/projet jeu horreur/volk-jeu-horreur/Blender/props/renders"
cd "$(dirname "$0")"
for m in "$@"; do
  rm -f "$ROOT/$m"/*.png
  "$B" -b --factory-startup --python run_build.py -- $m "$ROOT/$m" 2>&1 | grep -E "Error|Traceback" | head -5
  F=(); for f in "$ROOT/$m"/*.png; do F+=("$f"); done
  "$B" -b --factory-startup --python grid.py -- "$ROOT/_sheet_$m.png" 5 280 "${F[@]}" > /dev/null 2>&1
  echo "DONE $m ${#F[@]}"
done
