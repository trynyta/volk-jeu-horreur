# Volk — jeu d'horreur (Unity)

Un jeu d'horreur à la première personne. Tu reviens de nuit dans la maison de tes grands-parents. Un loup-esprit s'y réveille. Tu dois brûler 6 livres pour l'enfermer.

## Par où commencer ? (débutant)

1. **Lire** `CONSIGNES.md` : toutes les règles du jeu.
2. **Récupérer le projet** : GitHub Desktop → *File → Clone repository* → `volk-jeu-horreur` (compte `trynyta`).
3. **Ouvrir le jeu** : Unity Hub → *Add* → choisir le dossier `My project`. Version Unity : 6000.x. La première ouverture est lente, c'est normal.
4. **Lancer** : ouvrir la scène `Assets/Scenes/Menu` puis appuyer sur Play.
5. **Commandes** : voir `docs/GUIDE.md` (ZQSD, Maj = courir, E = interagir, F = lampe).

## Les dossiers, du plus important au moins important

| Dossier | À quoi il sert | Y toucher ? |
| --- | --- | --- |
| `My project/` | **Le jeu** (projet Unity) | Oui, c'est là qu'on travaille |
| `Blender/` | Les modèles 3D (le monstre) et leurs rendus | Oui, pour les modèles |
| `CONSIGNES.md` | Les règles du jeu | Lire, modifier seulement les règles |
| `docs/` | Guides : commandes, comment brancher Unity | Lire |
| `Archives/` | Vieilles versions, builds, captures, logs de test | Non, sauf pour retrouver quelque chose |
| `CLAUDE.md`, `.mcp.json` | Réglages de l'assistant Claude | Non |

## Dans `My project/Assets/` (le code et le contenu du jeu)

| Dossier | Contenu |
| --- | --- |
| `Scenes/` | Les niveaux : `Menu`, `Maison` |
| `Scripts/` | Le code C#, un dossier par sujet : `Player` (joueur), `Items` (objets), `Interaction` (portes, coffres), `Monster` (monstre et clones), `World` (zones, apparitions), `Audio` (sons), `UI` (menus), `Core` (base), `Tests` |
| `Monster/` | Le modèle 3D du monstre et ses animations |
| `World/` | Éléments du décor |

## Dans `Archives/`

| Dossier | Contenu |
| --- | --- |
| `Build/` | Versions jouables du jeu (`Jeu` et `Test`), à lancer avec `Maison.exe` |
| `Backup_6000.3.14f1/` | Copie de sécurité du projet avant mise à jour d'Unity |
| `Sauvegardes/` | Sauvegarde du 24/11/2026 |
| `Captures/` | Images du plan de la maison (jardin, rez-de-chaussée, étages, sous-sol) |
| `Tests/` | Test automatique du jeu et ses résultats |

## Où en est-on ?

- Étapes 1 à 3 : **validées** (joueur, inventaire, zones et portes).
- Étapes 4 à 10 : **faites**, le test automatique passe, mais il faut encore **les valider en jouant** : objets qui apparaissent, rituels, monstre, clones et pièges, mort et victoire, sons.
- À décider : le rituel final (photo du loup, peluche ou terriers).

## Travailler à deux sans tout casser

- Avant de commencer : **Fetch / Pull** dans GitHub Desktop.
- Quand tu as fini : **Commit** (avec un message court), puis **Push origin**.
- Ne modifiez pas la même scène Unity ou le même fichier `.blend` en même temps.

## Pas dans le dépôt

`Library`, `Temp`, `Logs`, `obj` : Unity les recrée tout seul à l'ouverture du projet.
