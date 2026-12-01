#!/bin/bash
# Lance une partie du robot sans fenêtre (Unity en -batchmode). L'éditeur Unity doit être fermé.
P="C:/projet jeu horreur/VOLK/volk-jeu-horreur/My project"
rm -f "$P/../Tests/partie_bot.txt"
"C:/Program Files/Unity/Hub/Editor/6000.6.10f1/Editor/Unity.exe" -batchmode -nographics -silent-crashes -projectpath "$P" -executeMethod PlaythroughLauncher.RunBatch -logFile "$P/Logs/bot_batch.log"
