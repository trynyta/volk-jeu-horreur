# Volk — consignes du jeu d'horreur (Unity)

> **Copie locale.** La référence est le doc en ligne (épinglé sur claude.ai) : https://claude.ai/artifact/HzMFhMidDt27FPfyhjyZc4. Modifie-le là-bas ; Claude synchronise ce fichier au début de chaque session.

---

## 0. Titre et lore

Le jeu s'appelle **Volk** (« loup » en russe). Folklore slave, maison de grands-parents, années 70.

Histoire :
1. Le joueur, adulte, revient de nuit dans la maison de campagne de ses grands-parents, morts cet hiver. Maison abandonnée depuis.
2. Enfant, grand-mère lui chantait : « Dors, sinon le petit loup gris viendra te mordre le côté. »
3. Grand-père, garde forestier, a abattu un loup qui n'en était pas un : un esprit, Volk. Grand-mère l'a lié à la maison avec ses rituels et sa berceuse. Tant qu'elle chantait, il dormait.
4. Depuis sa mort, plus personne ne chante. Volk se réveille, affamé, et attend le dernier de la famille : le joueur.
5. Le joueur doit refaire le rituel de grand-mère pour l'enfermer (rituel à choisir, section 7).

Monstre : grand loup maigre, debout, trop de dents, rampe aux murs et au plafond. Il projette des doubles de lui-même : ils ne sont pas vraiment là, donc **ni ombre ni reflet**.

Lore dans le décor (proposition, simple déco) : lettres de grand-mère, carnet de chasse de grand-père, photos de famille, dessins d'enfant avec un loup, berceau vide, trophées de chasse.

## 1. Consigne pour l'IA

Créer un jeu d'horreur à la première personne, solo, sous **Unity (C#)**. Ce dossier est la référence unique : en cas de doute, suivre ce dossier, ne pas ajouter de mécanique non demandée.

Règles de travail :
- Avancer par étapes (section 11). Chaque étape jouable et testable avant la suite.
- Code propre, un script par système (inventaire, monstre, rituels, spawn, son...). Commentaires en français.
- Toutes les valeurs de réglage (durées, vitesses, nombre d'items) exposées dans l'Inspector ou un ScriptableObject, jamais en dur.
- Formes simples (cubes, capsules) comme placeholders si pas de modèles 3D.
- Règle floue ou contradictoire → poser la question au lieu de deviner.
- Pas de sauvegarde. Une partie = un essai.

## 2. Pitch et boucle de jeu

La nuit, le joueur apparaît dans le jardin d'une maison abandonnée et délabrée. Il doit brûler **6 livres** (6 rituels) pour vaincre le monstre qui hante la maison.

Boucle :
1. Explorer, trouver clés et codes à 4 chiffres pour ouvrir de nouvelles zones.
2. Ramasser allumettes et bougies.
3. Allumer une bougie avec une allumette, puis brûler un livre avec la bougie = 1 rituel.
4. Après chaque livre brûlé, un nouveau livre apparaît ailleurs et le monstre devient plus dangereux.
5. Survivre : se cacher, poser des pièges, utiliser les croix.

Victoire : 6 livres brûlés. Défaite : le monstre attrape le joueur (mort instantanée).

## 3. Map, zones et apparitions aléatoires

Grande map : jardin, maison sur 2 étages, sous-sol. Découpée en **zones** (jardin, salon, cuisine, salle à manger, étage 1, étage 2, sous-sol...), chacune avec plusieurs points d'apparition.

Déco : maison de personnes âgées, délabrée. Canapés, vieille tapisserie abîmée, planches qui craquent, télé allumée, tableaux flippants, salle à manger délabrée. Armoires et lits pour se cacher, répartis partout. Toutes les pièces sont remplies (meubles, objets, jouets, cartons...). Jardin complet : forêt, pierres, haies, portails, grillage, puits, balançoire, serre, potager, petit cimetière, voiture abandonnée (formes simples en attendant les modèles Blender).

Règles d'apparition (strictes) :
- Livres et codes apparaissent au hasard, **uniquement dans les zones déjà ouvertes**.
- **Pas plus de 1 livre dehors** (jardin, abri) en même temps.
- Zone déverrouillée → ajoutée aux zones possibles pour les prochains livres et codes.
- Le code d'une porte n'apparaît **jamais derrière cette même porte**.
- Le joueur ne doit jamais être bloqué. Plus il ouvre la maison, plus les livres peuvent être loin.
- Bougies à des endroits stratégiques : pièces fermées à clé ou protégées par énigme/code.
- Croix : il doit vraiment y en avoir : 2 dès le départ, une chance à chaque zone ouverte, puis au fil de la partie (10 max). Elles brillent un peu pour qu'on les repère.

Ouverture des zones : clé ou code à 4 chiffres. Certaines clés sont elles-mêmes derrière un code.

Ordre de déverrouillage (validé le 24/11/2026, d'après le blockout Unity) :
1. Ouvert au départ : Jardin, Entrée, Salon (place pour les 2 premiers livres).
2. Cuisine : code (trouvé jardin, entrée ou salon).
3. Salle à manger : clé (trouvée salon ou cuisine).
4. Abri de jardin : clé, contient une bougie.
5. Étage 1 (porte de la cage d'escalier) : code. Chambres 1, 2 et salle de bain ouvertes avec lui. Chambre 3 et débarras : clé, une bougie chacun.
6. Sous-sol (porte du cellier) : clé elle-même derrière un code (ex. coffre à code dans la chambre 2). Chaufferie : clé, une bougie.
7. Étage 2 : code. Grenier et placard : clé, une bougie chacun.

Chaque code ou clé apparaît uniquement dans les zones déjà ouvertes, jamais derrière sa propre porte.

Parties variées : à chaque partie, position des clés et des objets de rituel tirée au hasard parmi les emplacements autorisés (zones déjà ouvertes, jamais derrière leur propre porte).

## 4. Joueur et inventaire

Vue première personne. Actions : marcher, courir, s'accroupir, sauter, interagir, se cacher dans une armoire ou sous un lit.
- Inventaire : **2 emplacements**. Lampe torche et clés hors de ces 2 emplacements.
- Lampe torche : item de base, impossible à lâcher. Autonomie de 5 minutes, rechargeable avec des piles.
- Course liée à une endurance (jauge), rechargée par la boisson endurance, sinon recharge automatique.
- Chaque déplacement fait du bruit : accroupi < marche < course. Pas de sprint pour le joueur (réservé au monstre). Ouvrir certains objets et utiliser certains items fait aussi du bruit (section 10).

## 5. Items

| Item | Effet | Notes |
| --- | --- | --- |
| Lampe torche | Éclaire | Item de base, 5 min d'autonomie, impossible à lâcher, hors inventaire |
| Pile | Recharge la lampe torche | Prend 1 emplacement |
| Clé | Ouvre une porte précise | Hors inventaire |
| Allumette | Allume une bougie | Nécessaire aux rituels |
| Bougie | Brûle un livre une fois allumée | Placée dans des pièces verrouillées |
| Boisson endurance | Recharge l'endurance de la course | + boost de vitesse 20 % pendant 10 s |
| Piège à loup | Posé au sol, ralentit le monstre | Si le joueur marche dessus : bloqué, 5 s pour le réouvrir |
| Mine explosive | Posée au sol, étourdit le monstre avec une explosion | Si le joueur marche dessus : plus de course pendant 20 s |
| Croix | Le joueur l'utilise pour étourdir le monstre | Brûle après 1 utilisation. Apparaît au hasard, en nombre suffisant |

Pièges, mines et croix perdent en efficacité à chaque livre brûlé (table section 8). Toujours un peu efficaces, jamais à zéro.

## 6. Coffres

Coffres normaux ou piégés. Contenu tiré au hasard parmi les items de la section 5 (sauf lampe torche et clés de progression), ou un piège malveillant.

| Piège malveillant | Effet |
| --- | --- |
| Lampe coupée | Plus de lampe torche pendant 10 s |
| Jambes lourdes | Impossible de courir pendant 10 s |
| Chauves-souris | Gros screamer (son fort + animation face caméra) |

Proportion de coffres piégés : 20 % par défaut, réglable.

## 7. Rituels et livres

Un rituel = brûler 1 livre. **6 rituels** pour gagner.
1. Ramasser une allumette.
2. Allumer une bougie avec l'allumette.
3. Utiliser la bougie allumée sur un livre : le livre brûle.

Apparition des livres :
- Au début, **2 livres** dans la maison, au hasard dans les zones ouvertes.
- À chaque livre brûlé, un nouveau livre apparaît ailleurs, au hasard, dans une zone ouverte. Stop quand 6 livres au total sont apparus.
- Le joueur ne doit jamais connaître tous les emplacements à l'avance.

Le premier livre brûlé fait apparaître le monstre.

**Rituel à remplacer.** Allumette + bougie + livre jugé trop proche de Devour. Candidats gardés : photographier le vrai loup, recoudre la peluche-loup, condamner les terriers. Décision plus tard. En attendant, le système actuel reste en place.

## 8. Monstre et clones

Le monstre apparaît **uniquement quand le premier livre est brûlé**. Avant, il n'est pas dans la maison. Calme au début mais peut déjà attraper le joueur.

Début beaucoup plus faible (décidé le 24/11/2026, valeurs réglables) :
- Il apparaît **dans la maison** (jamais au jardin ni dans l'abri), à plus de 20 m du joueur.
- Réveil de 25 s après son apparition : il erre, n'entend pas le rituel et ne poursuit pas, sauf si le joueur est tout près.
- Quand il voit le joueur, il ne le poursuit pas forcément : 25 % de chance au livre 1, 45 % au 2, 70 % au 3, 90 % au 4, 100 % au 5. S'il ne poursuit pas, il ne retente pas avant 6 s. Tout près, il attrape toujours.
- Ses pas sont lourds et s'entendent jusqu'à 35 m : on sait où il est.

Déplacements : marche, court, sprinte, au sol, sur les murs et au plafond. Attiré par le bruit : course, ouverture de coffre, de porte et rituels l'attirent vers le joueur (section 10).

Cachette (armoire ou lit) : sûre, mais pas longtemps. Caché plus de **1 minute** d'affilée → le monstre le trouve et l'attrape (mort). Le chrono repart à zéro en sortant de la cachette, avec un cooldown de 10 s.

Étourdissement : mine, ou croix utilisée par le joueur.
Ralentissement : piège à loup (force du ralentissement réglable, proposition : vitesse -50 %).

Clones (leurres inoffensifs) :
- Le monstre crée des clones pour tromper le joueur.
- Un clone court **plus vite** que le monstre, se déplace de façon complètement aléatoire et **n'a pas d'ombre** (seul moyen de le reconnaître).
- Aucun dégât. Disparaît quand il traverse le joueur ou au bout de sa durée de vie (de plus en plus longue selon le nombre de rituels).

Progression par livres brûlés. Seules les durées de la croix (30 s → 5 s) viennent de l'auteur ; le reste = propositions à régler en test.

| Livres brûlés | Comportement | Vitesse | Clones max | Durée de vie clone | Stun croix | Stun mine / ralenti piège |
| --- | --- | --- | --- | --- | --- | --- |
| 0 | Monstre absent | | | | | |
| 1 | Calme, erre, attrape si proche | x0,75 | 3 | 6 s | 30 s | 20 s |
| 2 | Cherche plus souvent | x0,95 | 6 | 8 s | 24 s | 15 s |
| 3 | Agressif, suit les bruits | x1,15 | 9 | 10 s | 18 s | 10 s |
| 4 | Très agressif, chasse | x1,35 | 12 | 12 s | 11 s | 6 s |
| 5 | En pétard, chasse en permanence | x1,6 | 15 | 15 s | 5 s | 3 s |
| 6 | Vaincu : au sol, immobile | | | | | |

Durée de vie d'un clone = temps max avant disparition s'il n'a pas traversé le joueur.

Les clones, cœur du jeu : repérer le vrai loup.
- Lumière : pièce éclairée (interrupteur) ou faisceau de lampe → le vrai loup projette une ombre nette. Les clones aucune.
- Miroirs (salon, salle à manger, chambres 1 et 2, salle de bain, chambre d'enfant) : le vrai loup s'y reflète, les clones non.
- Dilemme : allumer aide à repérer le vrai loup, mais le clic de l'interrupteur s'entend de près.

Humeur du monstre, tirée au hasard en début de partie (propositions, réglables) :

| Humeur | Effet | Indices |
| --- | --- | --- |
| Chasseur | Vitesse +15 %, entend 30 % plus loin, 1 clone de moins | Hurlements fréquents, griffures profondes |
| Rôdeur | Vitesse -10 %, patrouille près des cachettes, cachette max 40 s au lieu de 60 s | Respiration près des armoires et lits |
| Trompeur | 2 clones de plus, durée de vie des clones +50 % | Sons doublés, ricanements |

## 9. Mort, victoire et menu

Mort (le monstre attrape le joueur) :
1. Mort instantanée, pas de points de vie.
2. Gros plan immédiat : le monstre mange le visage du joueur (screamer).
3. Animation de fin : le monstre dévore le cadavre entier.
4. Retour au menu principal.

Victoire (6e livre brûlé) :
1. Silence total : plus aucun son d'ambiance ni du monstre.
2. Le monstre est au sol, immobile, quelque part dans la maison.
3. Le joueur va jusqu'à lui et interagit pour lui arracher la tête. Fin de partie.

Menu (proposition) : Jouer, Options (volume, sensibilité souris), Quitter. Pas de sauvegarde ni chargement.

## 10. Son et ambiance

Le son est une mécanique : le monstre se dirige vers l'endroit du bruit. Actions les plus bruyantes : course, coffre, porte, rituel.

| Source de bruit | Volume | Le monstre l'entend |
| --- | --- | --- |
| Marche | Faible | De près |
| Course | Fort | De loin |
| Planche qui craque | Moyen | À distance moyenne |
| Ouvrir coffre / porte / armoire | Moyen | À distance moyenne |
| Rituel (allumer bougie, brûler livre) | Très fort | De très loin |

Ambiance : nuit, lampe torche comme lumière principale, télé qui grésille, maison silencieuse et oppressante. Le monstre a ses propres sons (pas au mur et au plafond, respiration). Les clones ont les mêmes sons que le monstre.

Signaux de danger (propositions, réglables) :
- Approche (vrai loup à moins de 15 m) : respiration de plus en plus proche, lumières de la pièce qui faiblissent et clignotent, télé qui grésille plus fort, lampe torche qui vacille. Plus il est près, plus c'est fort.
- Poursuite (le loup a repéré le joueur et le chasse) : musique de poursuite, battements de cœur, bords d'écran sombres qui pulsent, léger tremblement caméra. S'arrête quand il perd la trace.
- Les clones ont les mêmes sons mais ne font ni faiblir les lumières ni vaciller la lampe : indice discret.

## 10 bis. Direction artistique

S'inspirer du style de l'image de référence (cuisine rétro stylisée, de nuit — voir le document source), en version **délabrée**.

À garder :
- 3D stylisée, formes simples et arrondies, pas de photoréalisme.
- Mobilier et déco rétro années 70 : papier peint ondulé, carrelage en damier, frigo arrondi, placards en bois, suspensions.
- Éclairage de nuit bleuté et froid, vignettage sombre, léger grain.
- Interface dessinée à la main : cadres au pinceau, icônes noir et blanc façon craie/encre, horloge en haut à gauche.

À changer (thème délabré) :
- Papier peint déchiré, décollé, taches d'humidité et moisissure.
- Couleurs ternes et délavées, poussière et toiles d'araignée partout.
- Planchers et carrelages cassés, meubles renversés ou abîmés, vitres fendues ou condamnées.
- Lumières faibles dans la maison (vieilles lampes, ampoules nues, appliques) : on devine formes et meubles, mais la lampe torche est nécessaire pour détails, objets et codes. + lampe torche, bougies, télé.
- Interrupteurs : chaque pièce a un interrupteur mural (allume/éteint ses lumières faibles). La maison est **sombre de base** : lumières éteintes au départ, il faut trouver les interrupteurs (petit voyant lumineux) pour mieux y voir. Petit clic audible par le monstre de près.

## 11. Ordre de développement et validation

Ne pas passer à l'étape suivante tant que la validation n'est pas OK.

| Étape | Contenu | Validation | Statut |
| --- | --- | --- | --- |
| 1 | Contrôleur joueur FPS, endurance, lampe torche 5 min | Marche, court, s'accroupit ; la lampe s'éteint après 5 min | Validé |
| 2 | Inventaire 2 emplacements, items, piles, boisson | Lampe et clés hors inventaire, 3e item refusé | Validé |
| 3 | Zones, portes à clé, portes à code 4 chiffres | Une zone ouverte s'ajoute aux zones de spawn | Validé |
| 4 | Spawn aléatoire livres, codes, croix, coffres | Jamais de code derrière sa propre porte, jamais bloqué | Fait — test auto OK, à valider en jeu |
| 5 | Rituels : allumette, bougie, livre | 2 livres au départ, 1 nouveau par livre brûlé, 6 au total | Fait — test auto OK, à valider en jeu |
| 6 | Monstre : sol, murs, plafond, détection des bruits | Absent avant le livre 1, suit le joueur au bruit | Fait — test auto OK, à valider en jeu |
| 7 | Clones, pièges, mines, croix, cachettes | Clone sans ombre, plus rapide, disparaît au contact. Caché > 1 min = attrapé | Fait — test auto OK, à valider en jeu |
| 8 | Progression par livre (table section 8) | Valeurs chargées depuis un ScriptableObject | Fait — test auto OK, à valider en jeu |
| 9 | Mort, victoire, menu | Screamer + dévoration + retour menu ; silence + arracher la tête | Fait — test auto OK, à valider en jeu |
| 10 | Son, ambiance, déco de la maison | Tous les bruits de la section 10 branchés | Fait — test auto OK, à valider en jeu |

## Questions ouvertes

- Valeurs finales de vitesse, clones et stun piège/mine.
- Piège à loup : force du ralentissement (proposition -50 %).
- Proportion de coffres piégés : 20 % retenu, à confirmer.
- Choix du nouveau rituel : photo, peluche ou terriers.
- Coop en réseau : plus tard, après une version solo finie.
- Valeurs des humeurs et des signaux de danger, à régler en test.
