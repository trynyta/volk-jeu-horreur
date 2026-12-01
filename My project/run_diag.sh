#!/bin/bash
# Diagnostic / réparation NavMesh sans fenêtre (éditeur fermé obligatoire). Usage : ./run_diag.sh [Run|Reparer]
P="C:/projet jeu horreur/VOLK/volk-jeu-horreur/My project"
rm -f "$P/../Tests/diag_navmesh.txt"
"C:/Program Files/Unity/Hub/Editor/6000.6.10f1/Editor/Unity.exe" -batchmode -nographics -silent-crashes -projectpath "$P" -executeMethod NavDiag.${1:-Run} -logFile "$P/Logs/diag_batch.log"
