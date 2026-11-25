# Props de la maison (Blender → Unity)

Tous les meubles, objets et objets utilisables sont **générés par scripts** (Blender 5.3, Cycles GPU).
Style : maison abandonnée réaliste et sale, inspirée de Devour / Outlast (crasse dans les creux, poussière sur les dessus,
arêtes usées, taches d'humidité, sang séché sur certains objets, draps et nappes en simulation de tissu).

## Dossiers

| Dossier | Contenu |
| --- | --- |
| `scripts/lib.py` | Bibliothèque : formes, matériaux sales (`mat()`), verre, tissu simulé, finition, UV |
| `scripts/items.py` | Objets utilisables : lampe torche, pile, clés, allumettes, bougies, boisson, piège à loup, mine, croix, coffres, interrupteur, cadenas, lampe UV, papier code |
| `scripts/items.py` (rituel) | Photos de famille ×6, réceptacle, morceaux de miroir ×6, socle du miroir, miroir complet |
| `scripts/salon.py` | Salon / salle à manger |
| `scripts/chambre.py` | Chambres, chambre d'enfant (lits et armoires = cachettes) |
| `scripts/cuisine.py` | Cuisine |
| `scripts/annexes.py` | Salle de bain, sous-sol / chaufferie, grenier, éclairage, trophées |
| `scripts/jardin.py` | Jardin (puits, balançoire, tombes, voiture...) et structure (portes, fenêtre condamnée, radiateur, poêle) |
| `scripts/divers.py`, `scripts/petits.py` | Objets supplémentaires et petits objets d'habillage |
| `textures/` | Textures tuilables cuites depuis BlenderKit (matériaux gratuits) + `images/` (photos, dessins, tableaux, étiquettes) |
| `bk/` | Matériaux BlenderKit téléchargés (.blend) |
| `blend/Props_<module>.blend` | Scènes Blender sources (avant cuisson), pour retouches à la main |
| `renders/` | Vignettes de contrôle (`_sheet_<module>.png`) et scènes de démonstration (`scene_*.png`) |

## Commandes

```
blender -b --factory-startup --python scripts/run_build.py -- <module> <dossier_rendu> [builder1,builder2]
blender -b --factory-startup --python scripts/export_unity.py -- <module>[,<module>] [builder1,builder2]
blender -b --factory-startup --python scripts/scene_showcase.py -- salon|chambre|cuisine <out.png> [samples]
```

## Export Unity (URP)

`export_unity.py` écrit dans `My project/Assets/Props/<Catégorie>/<Nom>/` :
`<Nom>.fbx` + `<Nom>_BaseMap.png`, `<Nom>_MetallicSmooth.png` (R = métal, A = lissé), `<Nom>_Normal.png`, `<Nom>_Emission.png` (si besoin).

- Un atlas de textures par objet (crasse, poussière, usure cuites dedans), 512 / 1024 / 2048 px selon la taille.
- Hiérarchie conservée : les portes, couvercles, tiroirs sont des nœuds séparés dont l'origine est sur la charnière
  (exportés en position fermée) → on les anime par rotation / translation dans Unity.
- Le verre est un mesh `*_Verre` séparé avec le matériau commun `Verre_Sale`.

Dans Unity : menu **Horreur > Props > Importer les props (URP)** (matériaux URP, remap, colliders),
puis **Horreur > Props > Créer la scène vitrine** pour tout voir d'un coup (`Assets/Props/_Commun/Vitrine.unity`).
