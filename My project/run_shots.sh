#!/bin/bash
# Captures sans fenêtre (éditeur fermé obligatoire) : ./run_shots.sh  -> Tests/vues/*.png
P="C:/projet jeu horreur/VOLK/volk-jeu-horreur/My project"
"C:/Program Files/Unity/Hub/Editor/6000.6.10f1/Editor/Unity.exe" -batchmode -silent-crashes -force-d3d11 -projectpath "$P" -executeMethod ShotTool.Run -logFile "$P/Logs/shots_batch.log"
