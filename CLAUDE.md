# Projet : jeu d'horreur « Maison abandonnée » (Unity)

Projet Unity : `My project/`. Assets Blender : `Blender/`.

## Consignes du jeu (référence unique, modifiable)

@CONSIGNES.md

- **Référence = le doc en ligne** (épinglé sur claude.ai, modifié par l'utilisateur) : https://claude.ai/artifact/HzMFhMidDt27FPfyhjyZc4 (doc id `89941854-4cd4-427c-8dce-7060d6df89d1`).
- `CONSIGNES.md` = copie locale. **Au début de chaque session** : lire le doc en ligne (outils docs), et si différent, mettre `CONSIGNES.md` à jour puis signaler les changements.
- Toujours suivre les consignes. En cas de doute ou contradiction : demander.
- Quand l'utilisateur tranche une question ouverte : mettre à jour le doc en ligne ET `CONSIGNES.md`.
- Quand une étape de la section 11 est validée : mettre à jour sa colonne « Statut » dans `CONSIGNES.md`.

## Pipeline
- Le monde (terrain, jardin, maison, pièces, zones, portes) est d'abord construit dans **Unity** (blockout).
- Les objets et détails de la map (meubles, déco, props) sont modélisés ensuite dans **Blender**, exportés en FBX vers `My project/Assets/`.

## graphify

This project has a knowledge graph at graphify-out/ with god nodes, community structure, and cross-file relationships.

Rules:
- When graphify-out/graph.json exists, run `graphify query "<question>"` before your first grep, search or source-file read for a codebase question, and put this rule in every subagent prompt that explores code. Read raw files only for lines the graph or an earlier read already located. Use `graphify path "<A>" "<B>"` for relationships and `graphify explain "<concept>"` for focused concepts. When the answer is under a Markdown heading, `graphify section "<heading>"` prints that section's text, so the .md need not be opened. These return a scoped subgraph, usually much smaller than GRAPH_REPORT.md or raw grep output.
- If graphify-out/wiki/index.md exists, use it for broad navigation instead of raw source browsing.
- Read graphify-out/GRAPH_REPORT.md only for broad architecture review or when query/path/explain do not surface enough context.
- After modifying code, run `graphify update .` to keep the graph current (AST-only, no API cost).
- A committed graphify-out/graph.json is rewritten whole on every build, so a large diff to it in a pull request is expected. Do not flag it as churn or suggest skipping the graph rebuild or its hooks.

## Façon de travailler (guide installation)
- Comprends les fichiers existants avant de modifier.
- Fonction importante : clarifie le besoin, propose un plan, attends ma validation avant la grosse implémentation.
- Une seule question à la fois si une info essentielle manque.
- Solution la plus simple qui marche. Pas de dépendance, abstraction ou fichier inutile. Ne réécris pas ce qui marche.
- Explique compromis et risques avant un gros changement.
- Utilise les skills disponibles seulement s'ils collent à la tâche. Petite tâche : reste direct. Gros changement : plan, tests, revue.
- Tâches indépendantes (recherche, audit) : sous-agents si dispo. Un seul responsable de l'intégration. Pas de sous-agent pour une tâche triviale.
- Jamais de clé API ou secret dans un fichier. Pas de commande destructive sans confirmation. Pas de plugin ou dépendance non vérifié sans mon accord.
- À la fin : fichiers modifiés, tests faits, limites restantes. Dis clairement ce qui n'a pas été vérifié.
