# Audit des pièces — Maison.unity (2026-12-02)

Méthode : outil `Assets/Editor/Tests/AuditPieces.cs` (inventaire + défauts détectés : taille, encastrement, flotte, enfoncé, dépasse dans le mur),
captures sous lumière d'inspection (`My project/Captures/audit/`, `My project/Assets/Screenshots/`), puis vérification en jeu (mode Play).
Corrections : `Assets/Editor/AmenagementPieces.cs`, appelé par `RefonteImport.Corriger()` (survit à la régénération de Maison.unity).
Contrôle final : régénération complète (`Horreur/Refonte/Appliquer`) → même résultat, 2e application sans aucun changement (idempotent).

## Pièces

| # | Pièce | Passe 1 | Passe 2 | Passe 3 | Passe 4 (03/12) | Passe 5 (03/12) | Passe 6 (03/12) | Passe 7 (03/12) |
|---|---|---|---|---|---|---|---|---|
| 1 | Entrée | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ |
| 2 | Salon | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ |
| 3 | Cuisine | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ |
| 4 | Salle à manger | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ |
| 5 | Cellier | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ |
| 6 | Palier étage 1 | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ |
| 7 | Chambre 1 (grands-parents) | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ |
| 8 | Chambre 2 (parents) | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ |
| 9 | Salle de bain | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ |
| 10 | Chambre 3 | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ |
| 11 | Débarras | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ |
| 12 | Palier étage 2 | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ |
| 13 | Grenier | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ |
| 14 | Chambre d'enfant | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ |
| 15 | Placard | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ |
| 16 | Cave | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ |
| 17 | Chaufferie | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ |
| 18 | Abri de jardin | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ | ✅ |
| 19 | Jardin | ⚠️ partiel | ⚠️ partiel | — | ✅ | NavMesh seul | vue d'ensemble (éclairage réel) | — |

Jardin : tour complet le 03/12 (façade, allée, portails, clôtures, cimetière, puits, niche, potager, abri, balançoire, serre, tas de bois, voiture, bancs, lampadaires, forêt).
Passe 4 : vue de dessus de chaque pièce (`Captures/audit/planche_passe4_*.png`) + rapport auto identique à la passe 3 (`rapports_passe4.txt`).

## Problèmes relevés et corrigés

### Toute la maison
- **Meubles mal assemblés (cause racine)** : le facteur « mult » du layout Blender n'était appliqué qu'au corps du meuble, pas à ses portes / tiroirs / vitres → portes noyées dans le corps, verres décalés. ~50 meubles remis d'aplomb (`RetablirEchelle`).
  **Corrigé à la source le 03/12** : `Blender/scene_unity/scripts/echelles.py` met désormais le facteur sur le meuble entier (Empty `Modele_*`) ;
  `maison_refonte.blend` migré (`scripts/migrer_echelles.py`, 51 meubles), layout réexporté. `RetablirEchelle` ne corrige plus rien (garde-fou).
  `RefonteImport.AppliquerMult` : échelle uniforme seulement si l'objet est penché ou contient une pièce penchée de plus de 15° (télé, horloge).
- **Meubles montés à l'envers** (portes / tiroirs contre le mur) : ~25 retournés et plaqués au mur (`Facades`) : commodes, chevets, console, enfilades, vaisselier, buffet, placards muraux, frigos, évier, boîte à fusibles, cuisinière…
- **Portes invisibles** : enfilade (×3) et meuble d'évier, portes 1 à 3 cm derrière la façade dans le FBX → sorties (`SortirPortes`).
- **Objets dans les murs** : escabeau (39 cm), peau de loup (38 cm), meuble drapé, tableaux, lampadaire, fusil, cartons, objets de l'abri → ressortis (`Decoller`).
- **Bibelots enfoncés dans un plateau** (lampe, cage à oiseau, boîte à musique, couverts) → reposés dessus (`Reposer`).
- **Griffures** : les 4 panneaux étaient montés face griffée contre le mur (on voyait un panneau gris) → retournés (`Griffures`).
- 5 lits à l'envers, 12 armoires-cachettes portes contre le mur, reflets de ciel de jour sur toutes les surfaces brillantes, miroir ovale sans glace.

### Passe 4 (03/12)
- **Jardin sans limites** : les clôtures n'avaient aucune collision et le terrain s'arrête à 23 m → on pouvait sortir (même par les portails cadenassés) et tomber dans le vide. Murs invisibles le long des 4 clôtures (`Limites_Jardin`).
- **Trous dans les clôtures** de chaque côté des portails est, arrière et avant (segments jamais créés) → comblés avec des copies ajustées.
- **Voiture abandonnée** : modèle à moitié taille (2,2 m dans une collision de 4,2 m), en l'air → taille réelle, posée au sol.
- **Planches qui craquent** : 30 bandes unies du blockout visibles sur les parquets → masquées, le craquement fonctionne toujours.
- Cachettes : les 17 sorties (armoires, lits) sont dégagées, sur le NavMesh, portes des armoires côté sortie.

### Passe 5 (03/12) : panorama 4 vues par pièce (`AuditPieces.Panorama`, `Captures/audit/pano_*.png`)
- **Décalque de sang** (entrée, seuil, cave) : rendu comme un rectangle rouge plein (gouttes saturées dans `decals.py`) → générateur corrigé, `D_sang.png` régénéré : traînée + gouttes rondes.
- **66 toiles d'araignée** d'angle : posées pour un plafond à sol+3 m (dalle à sol+2,8 m) → dépassaient de 8 cm dans le sol de l'étage du dessus (coins de l'entrée, des chambres, du grenier). Collées sous la dalle.
- **Griffures de la cave** : panneau de papier peint damassé collé contre le flanc de l'escalier en béton → déplacé au mur est de l'entrée (même papier peint).
- **Valenki** seules au milieu du couloir de l'entrée → rangées au bout du banc.
- Contrôles auto ajoutés : aucun objet ne traverse une dalle ; les 25 objets muraux ont tous un mur derrière eux.
- Faux positifs du panorama (caméra dans une armoire, une étagère vitrée, derrière une porte ouverte) vérifiés un par un : pas de défaut.

### Par pièce (corrections ponctuelles)
- Entrée : banc ajouté, porte-manteaux décalés, parapluie en double retiré.
- Salon : fauteuils tournés vers la télé, table basse devant le canapé, télé redressée + écran visible, horloge retournée, tableau qui mordait sur la fenêtre déplacé, tableau caché derrière la peau de loup retiré, fusil accroché devant la fenêtre déplacé au-dessus de la commode.
- Cuisine : tabourets/chaises rangés autour des tables, placard mural en double retiré.
- Salle à manger : 2 chaises écrasées retirées, 4 chaises autour de la table, 1 chaise renversée de trop retirée.
- Cellier : deux sacs fondus l'un dans l'autre séparés.
- Chambres 1/2/3 : chevets à côté de la tête de lit, chaise tirée devant la coiffeuse (ch. 3), valise sortie d'une caisse (ch. 3), griffures sorties de derrière l'armoire.
- Salle de bain : miroir déplacé au-dessus du lavabo, chauffe-eau sorti de la cloison.
- Débarras / grenier / placard / cave : cartons et bocal encastrés retirés, tas de journaux en trop retirés, rocking-chair et valise séparés.
- Chambre d'enfant : tableau du blockout devant la fenêtre retiré, poupée sortie de la chaise.
- Chambre 3 : tableau du blockout devant la fenêtre retiré.
- Abri : établi, outils, sacs, arrosoir, bidon placés.

## Restant / non vérifié
- Rapport auto : quelques « TAILLE » restent, ce sont des boîtes englobantes faussées (horloge comtoise, télé penchée), pas des défauts visibles.
- Chevets : le rapport auto donne 1,12 m, mais à l'œil ils arrivent juste au-dessus du matelas (boîte englobante faussée, comme télé et horloge).
- Haies de séparation jardin avant/arrière incomplètes de part et d'autre des portillons (ouverts) : laissé tel quel, ce sont les passages.
- La voiture garde un petit morceau de maillage (« Voiture_Abandonnee_Mesh ») auquel Blender avait mis un facteur absurde (×15, ignoré par Unity).
- Retouches manuelles du layout (4 points d'apparition, collisions « sol » des débris) : à reporter à la main après chaque export Blender.
- Portes et tiroirs des meubles : simple décor dans Unity (aucun script), rien à tester en jeu ; seules les cachettes sont interactives (vérifiées).

### Passe 6 (03/12) : les 7 miroirs du rituel contrôlés en mode Play (reflet + rien devant), jardin sous éclairage réel
- **Chambre 1** : coiffeuse montée à l'envers (triptyque et tabouret contre le mur, on voyait le dos des miroirs) et plantée devant le miroir du rituel. Les 3 coiffeuses (chambres 1, 2, 3) étaient retournées : passe `Coiffeuses()` (repère : volets du triptyque côté mur). Miroir de la chambre 1 déplacé au mur est (mur ouest plein).
- **Chambre 3** : chaise en trop retirée (la coiffeuse a son tabouret).
- **Chambre d'enfant** : bibliothèque montée dos à la pièce, devant le miroir → retournée, glissée le long du mur.
- **Salle à manger** : lambeaux de papier peint pendus sur le miroir → décalés sur le mur nu.
- **Salon** : abat-jour du lampadaire devant le miroir → tourné et poussé dans le coin.
- `Facades()` ignore désormais les coiffeuses (le tabouret faussait le centre du meuble → aller-retour à la 2e passe).
- Contrôles : régénération 177 notes, 2e application sans changement réel ; NavMesh 22/22 ; 17 cachettes ; 7 miroirs actifs et dégagés ; Play sans erreur.
- Captures : `Captures/audit/miroir_play_*.png` (avant), `p6b_*.png` (après), `p6_jardin_*.png`.

### Passe 7 (03/12) : panorama 4 vues des 18 pièces + rapport auto
- **Tas de charbon (chaufferie)** : modèle mal fait, sphère entière dont le dessous arrondi était visible (« ballon » hérissé de morceaux). Refait dans Blender (`Blender/props/scripts/extras.py`, `tas_charbon`) : demi-dôme posé au sol, surface en gravats, 420 morceaux sur la pente, boulets au pied ; pelle retirée (l'import la grossissait ×3,7). Réexporté (`Assets/Props/Sous_Sol/Tas_Charbon`). Piège : l'import recale chaque prop sur la hauteur du layout (0,99 m) → garder les proportions, pas la taille.
- **Escalier de la cave** : flancs en grandes lattes orange vif (texture des marches étirée) → marches en bois sombre.
- **Salle de bain** : table de chevet avec lampe de chevet retirée.
- **Valises** : 4 en chambre 3, 3 en chambre 2 → 2 par chambre.
- Vérifié sans défaut réel : lambeaux de papier peint des paliers (envers du papier), faux positifs habituels (caméra dans un meuble, boîtes englobantes faussées).
- Contrôles : régénération 182 notes, stables sur 3 régénérations ; NavMesh 99/99 chemins complets (`diag_navmesh.txt`).
- Captures : `Captures/audit/pano_*.png`, `p7_*.png` (avant), `p7b_*.png` (après).
- Mode Play : 0 erreur ; 17 cachettes, 7 miroirs. Porte d'entrée et sas devant la cuisine testés à la main (le joueur passe, 18 cm sous le linteau).
- **Robot de partie (`PlaythroughBot`)** : **partie complète vérifiée jusqu'à la VICTOIRE** (mode invincible, 13 min 30 de jeu, 13 zones, 6 rituels, miroir, monstre abattu par son reflet, 0 erreur console). Corrections du robot : NavMesh cuit aux mesures du joueur (marche 0,34 m, rayon 0,35 m ; celui du monstre lui faisait escalader chaises et caisses), traversée des portes sans va-et-vient, attente hors du balayage d'un battant qui s'ouvre vers lui, coins de chemin non sautés à travers un mur, objets posés sur un meuble, points d'approche occupés (battant ouvert). Nouveau mode « Horreur > Tests > Partie complète (robot invincible) » : les captures sont comptées sans tuer (le robot n'a pas d'IA de survie ; en mode normal il est dévoré après le 1er rituel).
- **Vrais défauts du niveau trouvés par le robot et corrigés** : point d'apparition `SP_Palier1_01` au milieu du couloir de l'étage 1 (un coffre tiré là coupait tout l'étage) ; `SP_Grenier_02` et `_03` inaccessibles derrière le fouillis du grenier (bougie ou photo tirée là = partie impossible) ; tabouret `Tabouret_2` devant la porte du jardin de la cuisine (coincé contre le battant ouvert). Contrôle : les 79 points d'apparition sont atteignables à pied et un coffre posé sur n'importe lequel ne coupe plus aucun passage.
- **Monstre** : erreur console « IsStopped » (agent coupé pendant l'image, passage au mur) corrigée ; apparition : si aucun point n'est à plus de 20 m (cas depuis les chambres de l'étage, maison trop petite), il prend désormais le plus éloigné au lieu d'un tirage qui pouvait tomber à 17 m.
- **Début de partie du monstre (tracé sur 3 parties)** : conforme aux consignes (réveil sans poursuite, poursuite seulement sur bruit ou joueur à moins de 2 m, vitesse ~2,5 m/s au rituel 1). Deux écarts corrigés : le tirage « poursuit-il quand il te voit ? » était fait à chaque image même hors de vue (tirages gâchés, attente de 6 s relancée) ; le réveil de 25 s s'arrêtait pendant les passages au mur (~33 s). Le robot meurt en mode normal parce qu'il ne court pas, ne se cache pas et passe à moins de 2 m du monstre, pas à cause du monstre. Ses points de patrouille sont les points d'apparition des objectifs : il rôde là où le joueur doit aller (voulu).

### Passe 8 (03/12) : captures en mode Play, caméra et lampe du joueur (`Editor/Tests/AuditJeu.cs`)
- **Endurance et piles retirées** (demande de l'utilisateur) : lampe illimitée, course illimitée, plus de barre d'endurance ni de piles (CONSIGNES.md et doc en ligne à jour).
- **Façade** : taches noires disparues ; **papier peint** du palier 2 et de la chambre 2 rendu mat (panneau gris luisant) ; serviette au sol (plan blanc) masquée ; rideau blanc derrière la baignoire supprimé dans Blender.
- **Abri de jardin** : herbe qui poussait à travers le plancher retirée (maillages `Herbe_*_sans_abri`).
- **Objets** : échelle corrigée dans `PropsImporter.HookItemModels` (piège de 4 m, mine aplatie, croix écrasée) ; piège et mine posés au sol avec leur vrai modèle (`PlacedTrap.BuildModel`).
- **Rituel** : photos, morceaux de miroir, papier de code et miroir tenu utilisent leurs vrais modèles au lieu de boîtes grises ; le miroir tenu ne projette plus d'ovale noir sur le mur.
- **Miroirs** : plus de trou noir la nuit, la glace accroche la lampe comme une glace poussiéreuse (`VolkMirror.shader`, `_Poussiere`).
- **Lampe de près** : plus de blanc brûlé à moins d'1 m (`Flashlight.UpdateCloseFactor`).
- Re-balayage des 17 pièces et du jardin : rien de nouveau. Volontaires : cadres ovales vides, tas de charbon, traînée de sang.
- Restent : socle du miroir en primitives, mâchoires du piège non animées avec le modèle.
