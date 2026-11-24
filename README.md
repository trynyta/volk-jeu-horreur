# Volk — jeu d'horreur (Unity 6)

Jeu d'horreur FPS solo. Maison de grands-parents abandonnée, folklore slave, un loup-esprit (Volk).
Règles complètes : [CONSIGNES.md](CONSIGNES.md). Instructions pour Claude : [CLAUDE.md](CLAUDE.md).

## Reprendre le travail

1. Cloner ce dépôt (GitHub Desktop, compte `trynyta`).
2. Unity Hub → **Add** → dossier `My project` (Unity 6000.3.x / 6000.4.x). Première ouverture lente : Unity recrée `Library`.
3. Scènes : `My project/Assets/Scenes/` (`Menu`, `Maison`).
4. Ne pas travailler à deux sur la même scène ou le même `.blend` en même temps.

## Dossiers

| Dossier | Contenu |
| --- | --- |
| `My project/` | Projet Unity (Assets, Packages, ProjectSettings) |
| `My project/Assets/Scripts/` | Code C# : Core, Player, Items, Interaction, Monster, World, Audio, UI, Tests |
| `My project/Assets/Scenes/` | Scènes et NavMesh |
| `My project/Assets/Monster/` | Modèle FBX du monstre et animations |
| `Blender/` | Fichiers `.blend` (monstre), exports FBX, rendus, HDR |
| `Captures/` | Captures d'écran du blockout (extérieur, étages, sous-sol) |
| `Tests/` | Logs et scripts du test automatique (`GameSmokeTest`) |
| `Sauvegardes/` | Sauvegarde du projet Unity du 24/11/2026 |
| `docs/` | `GUIDE.md` (commandes, étape 1) et `CONNECTER_UNITY.md` |

## Avancement (étapes de CONSIGNES.md §11)

- Étapes 1 à 3 : validées (joueur, inventaire, zones et portes).
- Étapes 4 à 10 : faites, tests automatiques OK, **à valider en jeu** (spawn, rituels, monstre, clones/pièges/croix/cachettes, progression, mort/victoire/menu, son et ambiance).
- Rituel final à remplacer (photo, peluche ou terriers) : décision à prendre.

## Pas dans le dépôt (trop lourd ou régénérable)

`Library`, `Temp`, `Logs`, `build/`, `Build/` (builds jouables), `Backup_6000.3.14f1/`.
