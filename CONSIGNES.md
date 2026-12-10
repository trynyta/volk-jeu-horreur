> **Copie locale.** La référence est le doc en ligne (épinglé sur claude.ai) : https://claude.ai/artifact/HzMFhMidDt27FPfyhjyZc4. Synchronisé le 07/12/2026 (décisions du 03/12 et du 04/12 reprises).

# Volk — dossier de consigne du jeu d'horreur (Unity)

2026-11-23 · 

## 0. Titre et lore

Le jeu s'appelle **Volk** (« loup » en russe). Folklore slave, maison de grands-parents, années 70.

Histoire :

1. Le joueur, adulte, revient de nuit dans la maison de campagne de ses grands-parents, morts cet hiver. La maison est abandonnée depuis.
2. Enfant, grand-mère lui chantait une berceuse : « Dors, sinon le petit loup gris viendra te mordre le côté. »
3. Grand-père, garde forestier, a un jour abattu un loup qui n'en était pas un : un esprit, Volk. Grand-mère l'a lié à la maison avec ses rituels et sa berceuse. Tant qu'elle chantait, il dormait.
4. Depuis sa mort, plus personne ne chante. Volk se réveille, affamé, et attend le dernier de la famille encore vivant : le joueur.
5. Le joueur doit refaire le rituel de grand-mère pour l'enfermer à nouveau (le rituel du miroir, section 7).

Le monstre : grand loup maigre, debout sur ses pattes arrière, trop de dents, rampe aux murs et au plafond. Il projette des doubles de lui-même pour tromper sa proie. Ces doubles ne sont pas vraiment là : ils n'ont **ni ombre ni reflet**.

Lore dans le décor (proposition, simple déco) : lettres de grand-mère, carnet de chasse de grand-père, vieilles photos de famille, dessins d'enfant avec un loup, berceau vide, peaux et trophées de chasse.

## 1. Consigne pour l'IA

Tu dois créer un jeu d'horreur à la première personne, jouable seul ou en coop en ligne à 2 joueurs, sous **Unity (C#)**. Ce dossier est la référence unique : en cas de doute, tu suis ce dossier et tu ne rajoutes pas de mécanique non demandée.

Règles de travail :

- Avance par étapes (section 11). Chaque étape doit être jouable et testable avant de passer à la suite.
- Code propre, un script par système (inventaire, monstre, rituels, spawn, son...). Commente en français.
- Toutes les valeurs de réglage (durées, vitesses, nombre d'items) sont exposées dans l'Inspector ou dans un ScriptableObject, jamais en dur.
- Utilise des formes simples (cubes, capsules) comme placeholders si les modèles 3D ne sont pas fournis.
- Si une règle te semble floue ou contradictoire, pose la question au lieu de deviner.
- Pas de système de sauvegarde. Une partie = un essai.

## 2. Pitch et boucle de jeu

La nuit, le joueur apparaît dans le jardin d'une maison abandonnée et délabrée. Il doit brûler **6 ****rituel****s** (brûler 6 photos de famille) pour reconstituer un miroir, puis montrer au monstre son reflet pour le vaincre.

Boucle de jeu :

1. Explorer, trouver des clés et des codes à 4 chiffres pour ouvrir de nouvelles zones.
2. Ramasser des bougies et les allumer au feu de camp du jardin (plus d'allumettes, 25/11/2026).
3. Poser une photo sur son réceptacle, allumer une bougie au feu de camp, puis brûler la photo = 1 rituel. Le réceptacle s'ouvre et donne un morceau de miroir.
4. Après chaque rituel, une nouvelle photo (et son réceptacle) apparaît ailleurs et le monstre devient plus dangereux. Les 6 morceaux se placent sur le socle du miroir ; une fois complet, le joueur le prend et le montre au monstre pour le faire tomber.
5. Survivre : se cacher, poser des pièges, utiliser les croix.

Victoire : miroir complet montré au monstre (puis tête arrachée, section 9). Défaite : le monstre attrape le joueur (mort instantanée en solo ; en coop, voir « Coop en ligne » plus bas).

## 3. Map, zones et apparitions aléatoires

**La map actuelle n'est qu'un essai provisoire (blockout Unity), elle sera perfectionnée plus tard.** L'ordre de déverrouillage ci-dessous et la pièce de chaque membre de la famille (section 7) seront à revoir avec la map définitive.

Jardin (25/11/2026) : réduit d'au moins 75 %. Des barrières infranchissables empêchent de faire le tour de la maison. Le jardin n'est accessible que par **2 portes** de la maison, chacune menant à une partie différente ; les deux parties ne communiquent pas. Un **feu de camp toujours allumé** se trouve dans la partie la plus proche du départ.

La map est grande : un jardin, une maison sur 2 étages et un sous-sol. Elle est découpée en **zones** (jardin, salon, cuisine, salle à manger, étage 1, étage 2, sous-sol...), chacune avec plusieurs points d'apparition.

Déco : maison de personnes âgées, délabrée. Canapés, vieille tapisserie abîmée, planches qui craquent, télé allumée, tableaux flippants, salle à manger délabrée. Armoires et lits pour se cacher, répartis dans toute la maison. Toutes les pièces sont remplies (meubles, objets, jouets, cartons...). Jardin complet : forêt, pierres, haies, portails, grillage, puits, balançoire, serre, potager, petit cimetière, voiture abandonnée (formes simples en attendant Blender).

Règles d'apparition (à respecter strictement) :

- Photos, réceptacles et codes apparaissent à des endroits aléatoires, **uniquement dans les zones déjà ouvertes** par le joueur.
- Quand le joueur déverrouille une zone, elle s'ajoute à la liste des zones possibles pour les prochaines photos, réceptacles et codes.
- Pas plus de 1 photo dehors (jardin, abri) en même temps.
- Le code d'une porte n'apparaît **jamais derrière cette même porte**.
- Le joueur ne doit jamais être bloqué. Plus il ouvre la maison, plus les photos et réceptacles peuvent être loin.
- Bougies (décidé le 07/12/2026, **3 depuis le 08/12/2026**, +50 %) : **3 au départ dans la maison**, puis une nouvelle apparaît ailleurs à chaque bougie utilisée ou éteinte (section 5). Plus de bougie placée dans les pièces fermées (les bougies citées dans l'ordre de déverrouillage ci-dessous ne sont plus posées).
- Il doit vraiment y avoir des croix : 2 dès le départ, une chance à chaque zone ouverte, puis au fil de la partie (10 max). Elles brillent un peu pour qu'on les repère.

Ouverture des zones : par clé ou par code à 4 chiffres. Certaines clés sont elles-mêmes derrière un code.

Ordre de déverrouillage (validé le 24/11/2026, d'après le blockout Unity) :

1. Ouvert au départ : Jardin, Entrée, Salon (place pour les 2 premières photos et leurs réceptacles).
2. Cuisine : code (trouvé jardin, entrée ou salon).
3. Salle à manger : clé (trouvée salon ou cuisine).
4. Abri de jardin : clé, contient une bougie.
5. Étage 1 (porte de la cage d'escalier) : code. Chambres 1, 2 et salle de bain ouvertes avec lui. Chambre 3 et débarras : clé, une bougie chacun.
6. Sous-sol (porte du cellier) : clé elle-même derrière un code (ex. coffre à code dans la chambre 2). Chaufferie : clé, une bougie.
7. Étage 2 : code. Grenier et placard : clé, une bougie chacun.

Chaque code ou clé apparaît uniquement dans les zones déjà ouvertes, jamais derrière sa propre porte.

Parties variées : à chaque partie, la position des clés et des objets de rituel est tirée au hasard parmi les emplacements autorisés (zones déjà ouvertes, jamais derrière leur propre porte). Deux parties ne se ressemblent jamais.

## 4. Joueur et inventaire

Vue à la première personne. Actions : marcher, courir, s'accroupir, sauter,interagir, se cacher dans une armoire ou sous un lit.

- Inventaire : **2**** emplacements**. La lampe torche et les clés ne comptent pas dans ces 2 emplacements.
- Lampe torche : item de base, impossible à lâcher. **Autonomie illimitée** : pas de batterie, pas de piles (décidé le 03/12/2026). Éclaire plus fort et plus loin.
- Course illimitée, sans jauge d'endurance (décidé le 03/12/2026). La boisson énergisante donne seulement un boost de vitesse.
- Chaque déplacement fait du bruit : accroupi<marche < course. Pas de sprint pour le joueur (réservé au monstre). Ouvrir certains objets et utiliser certains items fait aussi du bruit (voir section 10).

## 5. Items

| Item | Effet | Notes |
| --- | --- | --- |
| Lampe torche | Éclaire | Item de base, autonomie illimitée, impossible à lâcher, hors inventaire |
| Clé | Ouvre une porte précise | Hors inventaire. Modèle Blender (plus de cube). Posée **sur un meuble** ; plus tard rangée dans un meuble (tiroir, armoire, commode), animations faites par l'auteur |
| Bougie | S'allume au feu de camp, brûle une photo | Allumée : s'éteint après 2 min (flamme qui faiblit et vacille les 15 dernières s), une bougie éteinte est perdue. 3 au départ dans la maison ; à chaque bougie utilisée (photo brûlée ou éteinte), une nouvelle apparaît ailleurs, comme les photos |
| Boisson énergisante | Ajoute un boost de vitesse 20 % pendant 10 s | |
| Piège à loup | Posé au sol, ralentit le monstre  | Si le joueur marche dessus : bloqué, 5 s pour le réouvrir |
| Mine explosive | Posée au sol, étourdit le monstre étourdit le monstre avec une explosion | Si le joueur marche dessus : plus de course pendant 20 s |
| Croix | Le joueur l'utilise pour étourdir le monstre | Brûle après 1 utilisation. Apparaît au hasard, en nombre suffisant |

Ajouts du rituel miroir (24/11/2026) :

- **Photo de famille** : se pose sur son réceptacle puis se brûle. 6 en tout (grand-mère, grand-père, mère, père, 2 petites filles), chacune dans la pièce de la personne. Prend 1 emplacement.
- **Morceau de miroir** : donné par un réceptacle ouvert, se pose sur le socle. 6 en tout, hors inventaire. **Aucun compteur permanent** (25/11/2026) : la progression (1/6, 2/6…) s'affiche quelques secondes quand le joueur brûle une photo et récupère un morceau, puis disparaît en fondu.
- Allumettes : **supprimées** (25/11/2026), objet, ramassage et affichage.
- **Lampe UV** : révèle des secrets invisibles : tags sur les murs, dessins effrayants (loup, enfant), taches de sang, traces. Décor et ambiance uniquement pour l'instant (pas d'indice de jeu). Proposition : objet à trouver dans la maison, hors inventaire, touche U, autonomie illimitée ; secrets placés au hasard dans toutes les zones, même fermées. À confirmer.

Pièges, mines et croix perdent en efficacité à chaque rituel accompli (tableau en section 8). Ils restent toujours un peu efficaces, jamais à zéro.

## 6. Coffres

Certains coffres sont normaux, d'autres piégés. Le contenu est tiré au hasard parmi les items de la section 5 (sauf lampe torche et clés de progression), ou un piège malveillant.

| Piège malveillant | Effet |
| --- | --- |
| Lampe coupée | Plus de lampe torche pendant 10 s |
| Jambes lourdes | Impossible de courir pendant 10 s |
| Chauves-souris | Des chauves-souris sortent du coffre : gros screamer (son fort + animation face caméra) |

Question ouverte : proportion de coffres piégés (proposition par défaut : 20 %, réglable).

## 7. Rituel du miroir (photos, réceptacles, miroir)

Décidé le 24/11/2026. Remplace le système allumette + bougie + livre (trop proche de Devour). Un rituel = brûler 1 photo de famille. **6 rituels** = 6 morceaux de miroir.

Déroulé d'un rituel :

1. Trouver la photo d'un membre de la famille. Les 6 membres : grand-mère, grand-père, mère, père et 2 petites filles. Chaque photo se trouve dans la pièce de la personne (la photo de la grand-mère est dans la chambre de la grand-mère, etc.).
2. La poser sur **son** réceptacle (6 réceptacles, un par photo). Une mauvaise photo est refusée.
3. Trouver une bougie, l'allumer au feu de camp du jardin (elle tient 2 min).
4. Utiliser la bougie allumée sur la photo posée : elle brûle (bruit très fort). Le réceptacle s'ouvre et donne **un morceau de miroir**.

Le miroir :

- Un **socle** est posé dès le début dans la maison (proposition : salon, zone ouverte au départ). On y pose les morceaux au fur et à mesure.
- Il faut **6 morceaux** pour assembler le miroir. Une fois complet, le joueur le prend.
- **Fin** : trouver le monstre et lui **montrer son reflet** (miroir levé face à lui, à portée et en ligne de vue) : il tombe, puis victoire (section 9). Cohérent avec le lore : seul le vrai loup a un reflet, les clones n'en ont pas, donc le miroir n'a aucun effet sur un clone.

Apparition :

- **Chaque photo est liée à sa pièce** : elle apparaît toujours dans la pièce de la personne (position précise tirée au hasard dans cette pièce). Ce n'est plus un tirage au hasard parmi toutes les zones ouvertes.
- Une photo n'apparaît que quand sa pièce est accessible (zone ouverte), pour que le joueur ne soit jamais bloqué. Les 2 premières photos sont donc celles de pièces ouvertes au départ ; les suivantes viennent avec les zones qui s'ouvrent.
- À chaque rituel accompli, la photo d'une autre pièce devient disponible. On arrête quand les 6 sont apparues.
- Les réceptacles sont dans la maison (pas dehors), placement à définir (proposition : au hasard dans une zone ouverte, ou fixe dans la pièce de la personne).
- Le joueur ne doit jamais connaître tous les emplacements à l'avance.

Le monstre est présent dès le début de la partie (section 8, 25/11/2026).

Essai en cours (25/11/2026, sûrement à changer avec la map définitive) : chaque photo est dans la **chambre** de la personne. Grands-parents → chambre 1, parents → chambre 2, les 2 petites filles → chambre d'enfant (étage 2). Chambre 3 libre. Le réceptacle est dans la même chambre. Conséquence : aucune photo n'est disponible au départ (les chambres sont à l'étage), il faut d'abord ouvrir l'étage 1.

À régler (propositions) : quelle pièce de la maison pour chaque membre (grand-mère, grand-père, mère, père, 2 petites filles), distance et durée pour montrer le reflet (ex. 10 m, 1,5 s), animation de chute du monstre.

Côté code (24/11/2026) : l'ancien système livres est encore en place dans Unity. Les étapes 4, 5 et 9 de la section 11 sont à refaire pour ce rituel ; étapes ajoutées : 5 bis (lampe UV et secrets), 5 ter (fin par le reflet).

## 8. Monstre et clones

Changé le 25/11/2026 : le monstre apparaît **dès le début de la partie** et est présent en permanence. Il est **inoffensif** mais doit inquiéter (changé le 25/11/2026, soir) : au début il **passe en courant devant le joueur** puis s'éloigne et « fait sa vie » ; il ne reste jamais près de lui (il s'enfuit si le joueur s'approche). Il court plus souvent qu'il ne marche, repasse parfois en travers du champ de vision et s'arrête de temps en temps au loin pour fixer le joueur, sans jamais l'attaquer. Si le joueur reste à moins de **5 m** de lui pendant plus de **8 s**, il déclenche un **screamer violent** (décidé le 10/12/2026, remplace 2 m et 3 s). Ses bruits de grincement forts sont supprimés. (Interprétation appliquée, à confirmer : inoffensif tant qu'aucune photo n'est brûlée ; ensuite, règles de chasse ci-dessous.)

Ancienne règle (remplacée) : il apparaissait au premier rituel.

Début beaucoup plus faible (décidé le 24/11/2026, valeurs réglables) :

- Il apparaît **dans la maison** (jamais au jardin ni dans l'abri), à plus de 20 m du joueur.
- Réveil de 25 s après son apparition : il erre, n'entend pas le rituel et ne poursuit pas, sauf si le joueur est tout près.
- Quand il voit le joueur, il ne le poursuit pas forcément : 25 % de chance au rituel 1, 45 % au 2, 70 % au 3, 90 % au 4, 100 % au 5. S'il ne le poursuit pas, il ne retente pas avant 6 s. Tout près, il attrape toujours.
- Ses pas sont lourds et s'entendent jusqu'à 35 m : on sait où il est. (07/12/2026 : pas plus discrets, audibles jusqu'à 15 m environ.)
- Premiers rituels encore plus faibles (08/12/2026) : vitesse x0,6 puis x0,8 ; chance de poursuite à vue 15 %, 30 %, 60 % aux rituels 1-3 ; il **abandonne** une poursuite après 5 s, 8 s, 14 s sans te voir (ensuite il ne lâche plus) ; il entend la course de moins loin (50 %, 70 %, 85 %).
- Détection (07/12/2026) : ouïe et vue à **35 %** au premier niveau, puis **x1,3 par rituel** (35 %, 46 %, 59 %, 77 %), et bien plus forte au dernier rituel (180 %).

Déplacements : marche, court, sprinte, au sol, sur les murs et au plafond. Il est attiré par le bruit : course, ouverture de coffre, ouverture de porte et rituels l'attirent vers le joueur (section 10). Un joueur caché (armoire ou lit) est en sécurité, mais pas longtemps : s'il reste caché plus de **1 minute** d'affilée, le monstre le trouve et l'attrape (mort, section 9). Le chrono repart à zéro quand il sort de la cachette avec un cooldown de 10s

Poursuite (décidé le 24/11/2026, valeurs réglables) :

- **Courir déclenche la poursuite** : s'il entend le joueur courir, il se lance directement à sa poursuite. Il entend la course jusqu'à 16 m au minimum, et jamais un bruit plus loin que 30 m. Pas pendant son réveil de 25 s.
- Une fois lancé, **il ne lâche plus** : il suit la piste du joueur même hors de vue. Seuls moyens de lui échapper : l'étourdissement (mine, croix) ou une cachette où il ne t'a pas vu entrer.
- S'il te poursuit à moins de 14 m quand tu te caches, il a entendu où tu vas : il va à cette cachette précise, la fouille environ 1 s, puis t'attrape. Si tu sors avant son arrivée, il reprend la poursuite. Plus loin, il perd ta trace et fouille autour de ta dernière position.

Étourdissement : le monstre est étourdi s'il marche sur une mine, ou si le joueur utilise une croix sur lui. Le piège à loup le ralentit (proposition : vitesse -50 %, réglable).

Clones (leurres inefficaces) :

- Le monstre crée des clones pour tromper le joueur.
- Un clone court **plus vite** que le monstre et des déplacement completement aléatoire et disparaissent au bout d'une certaine duré selon le nombre de livre brulés et **n'a pas d'ombre**. C'est le seul moyen de le reconnaître.
- Un clone ne fait aucun dégât. Il disparaît quand il passe à travers le joueur ou lorsqu'il reste trop longtemps( ils restent de plus en plus longtemps selon le nombre de rituels).
- **Lancers en groupe** : il lance 2 à 3 clones d'un coup (dans la limite du maximum du niveau), pas un par un.
- **Feinte** : après un lancer, il a 35 % de chance de se mêler à ses clones et de jouer au clone lui-même pendant 6 à 10 s (même vitesse, déplacement au hasard, même animation). Seule son ombre (et son reflet) le trahit. Il sort de son rôle si le joueur passe à moins de 2 m ou court à portée de son oreille.

Progression selon le nombre de rituels accomplis (photos brûlées). Seules les durées de la croix (30 s au début, 5 s à la fin) viennent de l'auteur. Les autres valeurs sont des propositions à régler en test.

| Rituels accomplis | Comportement | Vitesse (proposition) | Clones max (proposition) | Durée de vie d'un clone (proposition) | Stun croix | Stun mine / ralenti piège (proposition) |
| --- | --- | --- | --- | --- | --- | --- |
| 0 | Présent, inoffensif (screamer si 8 s à moins de 5 m) |  |  |  |  |  |
| 1 | Calme, erre, attrape si proche | x0,75 | 3 | 6 s | 30 s | 20 s |
| 2 | Cherche plus souvent | x0,95 | 6 | 8 s | 24 s | 15 s |
| 3 | Agressif, suit les bruits | x1,15 | 9 | 10 s | 18 s | 10 s |
| 4 | Très agressif, chasse | x1,35 | 12 | 12 s | 11 s | 6 s |
| 5 | En pétard, chasse en permanence | x1,6 | 15 | 15 s | 5 s | 3 s |
| 6 | Vaincu : au sol, immobile |  |  |  |  |  |

Durée de vie d'un clone : temps max avant qu'il disparaisse tout seul, s'il n'a pas traversé le joueur avant.

La croix, les pièges et les mines étourdissent toujours un peu, même au livre 5.

Les clones, cœur du jeu : repérer le vrai loup.

- Lumière : dans une pièce éclairée (interrupteur allumé) et dans le faisceau de la lampe torche, le vrai loup projette une ombre nette. Les clones aucune.
- Miroirs : assez de miroirs dans la maison pour tromper le joueur régulièrement (salon, salle à manger, chambres 1 et 2, salle de bain, chambre d'enfant, entrée, couloirs, cuisine…). Le vrai loup s'y reflète, les clones non.
- Dilemme : allumer une pièce aide à repérer le vrai loup, mais le clic de l'interrupteur s'entend de près.

Humeur du monstre, tirée au hasard en début de partie (valeurs = propositions, réglables) :

| Humeur | Effet | Indices pour la deviner |
| --- | --- | --- |
| Chasseur | Vitesse +15 %, entend le bruit 30 % plus loin, 1 clone de moins | Hurlements fréquents, griffures profondes |
| Rôdeur | Vitesse -10 %, patrouille près des cachettes, temps de cachette max 40 s au lieu de 60 s | Respiration près des armoires et des lits |
| Trompeur | 2 clones de plus, durée de vie des clones +50 % | Sons doublés, ricanements |

## 9. Mort, victoire et menu

Mort (le monstre attrape le joueur) :

1. Mort instantanée , pas de points de vie.
2. Gros plan immédiat sur le visage du monstre qui mange le visage du joueur (screamer).
3. Animation de fin : le monstre dévore le cadavre entier.
4. Retour au menu principal.

Victoire (miroir complet montré au monstre) :

1. Le joueur a assemblé le miroir (6 morceaux sur le socle) et l'a pris.
2. Il trouve le vrai monstre et lui montre son reflet : le monstre tombe (animation à définir). Sans effet sur un clone.
3. Silence total : plus aucun son d'ambiance ni du monstre.
4. Le monstre est au sol, immobile, là où il est tombé.
5. Le joueur va jusqu'à lui et interagit pour lui arracher la tête. Fin de partie.

Menu (proposition) : Jouer, Options (volume, sensibilité souris), Quitter. Pas de sauvegarde, pas de chargement.

Menu en ligne et pause (décidé le 08/12/2026) : le menu principal a un bouton **En ligne (2 joueurs)** qui ouvre le salon (héberger, rejoindre avec le code). En jeu, **Échap** ouvre un menu pause : Reprendre, **Menu en ligne** (retour au menu, salon déjà ouvert) et **Retour au menu principal**. En solo la pause fige le jeu ; en coop le jeu continue. En coop, c'est l'hôte qui décide quand une bougie s'éteint (la même sur les deux PC).

Menu principal et salon (décidé le 08/12/2026, inspiré de Devour) : au lancement, le menu s'affiche sur une **vue 3D de la maison** de nuit (porche éclairé). Logo **Volk** : le V du logo de l'auteur + « olk » (police provisoire Georgia en attendant le fichier de police de l'auteur dans VOLK/LOGO). Liens : Solo, Héberger une partie, Rejoindre une partie, Options, Quitter. Le **salon** (avant la partie) montre les personnages devant la maison : choix du personnage (**Fille** ou **Homme**, modèles Blender de l'auteur, animés) et de la map (**La maison** ; La forêt, L'église, Le moulin affichées **verrouillées**, « bientôt »). L'hôte invite avec un code ; l'invité clique « Prêt » ; l'hôte lance quand l'ami est prêt. En coop, le coéquipier est visible avec son personnage et ses animations (marche, course, accroupi, à terre, sous le lit, objet en main, gestes). Mort en coop : vue spectateur sur le coéquipier.

## 10. Son et ambiance

Le son est une mécanique de jeu : le monstre est attiré par le bruit. Quand le joueur fait du bruit, le monstre se dirige vers l'endroit du bruit. Les actions les plus bruyantes : courir, ouvrir un coffre, ouvrir une porte, faire un rituel.

| Source de bruit | Volume | Le monstre l'entend |
| --- | --- | --- |
| Marche | Faible | De près |
| Course | Fort | De loin |
| Planche qui craque | Moyen | À distance moyenne |
| Ouvrir un coffre, une porte, une armoire | Moyen | À distance moyenne |
| Rituel (allumer la bougie, brûler la photo) | Très fort | De très loin |

Sons (25/11/2026) : plus de bruit de fond en boucle façon vague. Dehors, cris de corbeaux à faible volume, à intervalles irréguliers (20 à 60 s) et de directions différentes.

Ambiance : nuit, lampe torche comme source de lumière principale, télé allumée qui grésille, maison silencieuse et oppressante. Le monstre a ses propres sons. Les clones ont les mêmes sons que le monstre.

Sons du monstre (07/12/2026) : plus de souffle ni de murmure en boucle. Seulement ses **pas**, à faible volume, et des **rugissements** quand il est énervé (il repère quelque chose, il poursuit).

Télé (07/12/2026) : grésillement beaucoup plus faible, audible seulement tout près, jamais depuis le sous-sol ou l'étage.

Signaux de danger (valeurs = propositions, réglables) :

- Approche (vrai loup à moins de 15 m) : lumières de la pièce qui faiblissent et clignotent, télé qui grésille plus fort, lampe torche qui vacille. Plus il est près, plus c'est fort.
- Poursuite (le loup a repéré le joueur et le chasse) : musique de poursuite, battements de cœur, bords de l'écran sombres qui pulsent, léger tremblement de caméra. S'arrête quand il perd la trace.
- Les clones ont les mêmes sons (pas), mais ne font ni faiblir les lumières ni vaciller la lampe : indice discret pour les reconnaître.

## 10 bis. Direction artistique

Inspire-toi du style graphique de l'image de référence ci-dessous, mais en version **délabrée** : la maison est abandonnée depuis longtemps.

À garder du style de référence :

- 3D stylisée, formes simples et arrondies, pas de réalisme photo.
- Mobilier et déco rétro années 70 : papier peint à motifs ondulés, carrelage en damier, frigo arrondi, placards en bois, suspensions.
- Éclairage de nuit bleuté et froid, vignettage sombre sur les bords de l'écran, léger grain.
- Interface dessinée à la main : cadres au pinceau, icônes noir et blanc façon craie ou encre, horloge en haut à gauche.

À changer pour le thème délabré :

- Papier peint déchiré, décollé, avec des taches d'humidité et de moisissure.
- Couleurs plus ternes et délavées, poussière et toiles d'araignée partout.
- Planchers et carrelages cassés, meubles renversés ou abîmés, vitres fendues ou condamnées par des planches.
- Ajoute des lumières dans la maison (vieilles lampes, ampoules nues, appliques), assez faibles mais qui laissent la pièce légèrement visible, même sans lampe torche. Le joueur devine les formes et les meubles, mais a besoin de la lampe torche pour voir les détails, les objets et les codes. S'y ajoutent la lampe torche, les bougies et la télé qui grésille.
- Lumière des pièces renforcée (25/11/2026) : on doit y voir un minimum. Encore +15 % le 07/12/2026 (toutes les lumières sauf la lampe torche).
- Meubles (07/12/2026) : tous dans le bon sens (face à la pièce), collés au mur sans espace, aucun mur invisible. Les petits objets au sol (livres, bibelots, moins de 35 cm) se franchissent. Salon épuré : canapé, table basse, télé, objets accrochés aux murs et objets de jeu seulement.
- Grain de caméra (07/12/2026) : style « caméscope », grain moyen bien visible et coins sombres (choisi parmi 4 propositions).
- Objets Blender : mis à l'échelle réelle de l'environnement dans Unity.
- Police des écrits du monde (tags muraux, lettres trouvées) : style « sang qui coule », rouge irrégulier qui dégouline (Nosifer, libre de droits, sauf si l'auteur fournit le .ttf d'Homicide Effect). La police du tutoriel ne change pas.
- Système d'interrupteurs : chaque pièce a un interrupteur mural qui allume ou éteint ses lumières faibles. Le joueur interagit avec pour basculer. La maison est sombre de base : lumières éteintes au départ, il faut trouver les interrupteurs (petit voyant lumineux) pour mieux y voir. Un interrupteur fait un petit clic audible par le monstre de près.
- Fusible (25/11/2026) : la boîte à fusible est au **sous-sol** (cube provisoire, modèle Blender à faire par l'auteur). Quand **5 lumières** sont allumées en même temps, le fusible saute : tout s'éteint et les interrupteurs ne marchent plus tant que le joueur n'est pas allé réarmer le fusible. Le fusible ne s'active que lorsqu'il a sauté.
- Aménagement (25/11/2026) : pièces cohérentes (cuisine bien remplie, chambres avec des vides possibles et des jouets), passages toujours libres, tous les modèles Blender du décor utilisés, cubes pour ce qui manque. Tableaux effrayants et tapisseries terrifiantes aux murs, beaucoup de tags écrits comme par un enfant (grandes lettres espacées, mal formées). Lumières réalistes (luminaire, lumière renvoyée, halo, ombres douces).

Image de référence :

## 10 ter. Décisions du 09/12/2026

- Compteur électrique (sous-sol) : 5 lumières allumées en même temps = tout s'éteint jusqu'au réarmement. **Au dernier rituel, plus de limite** (le fusible ne saute jamais).
- Lampe torche : petites pannes aléatoires, plus fréquentes au fil des rituels.
- Pièges : se désamorcent en 5 s en les regardant de près, puis vont dans l'inventaire ; ils peuvent être reposés.
- Joueur à terre (coop) : il rampe à 4 pattes en attendant d'être relevé.
- Voiture : la clé de voiture (première pièce) ouvre le coffre de la voiture, qui contient la première clé.
- Armoires, placards, coffre de voiture : s'ouvrent avec une animation et on peut y ranger des objets.
- Objets à leur taille réelle ; le socle du miroir est plus petit et se porte.
- **Fin alternative** : le collier rouge (chambre des petites filles), passé au cou du monstre étourdi, le transforme en petit chien.
- **Chaufferie** : la vieille chaudière brûle encore ; on peut y allumer sa bougie (2e feu, au fond du sous-sol), en plus du feu de camp.
- Sons : vrais enregistrements libres de droits (CC0) pour les pas, portes, coffres, armoires, pièges, interrupteur, fusible, feu, chiot (Assets/Resources/Sons, crédits dans CREDITS_SONS.txt). Les rugissements, la mort du monstre et le screamer restent synthétisés.

## 11. Ordre de développement et validation

Construis le jeu dans cet ordre. Ne passe pas à l'étape suivante tant que la validation n'est pas OK.

| Étape | Contenu | Validation |
| --- | --- | --- |
| 1 | Contrôleur joueur FPS, course illimitée, lampe torche illimitée | Le joueur marche, court sans limite, s'accroupit ; la lampe ne s'éteint jamais d'elle-même |
| 2 | Inventaire 2 emplacements, items, boisson | Lampe et clés hors inventaire, 3e item refusé |
| 3 | Zones, portes à clé, portes à code 4 chiffres | Une zone ouverte s'ajoute aux zones de spawn |
| 4 | Spawn aléatoire photos, réceptacles, codes, croix, coffres (à adapter au rituel miroir) | Jamais de code derrière sa propre porte, jamais bloqué |
| 5 | Rituels : photo sur réceptacle, allumette, bougie, morceau de miroir, socle (à refaire) | 2 photos au départ, 1 nouvelle par rituel, 6 au total ; 6 morceaux assemblent le miroir |
| 6 | Monstre : déplacement sol, murs, plafond, détection des bruits | Présent dès le début, screamer si 8 s à moins de 5 m (décidé le 10/12/2026), suit le joueur au bruit |
| 7 | Clones, pièges, mines, croix, cachettes | Clone sans ombre, plus rapide, disparaît au contact. Caché plus de 1 min = attrapé |
| 8 | Progression par rituel (table section 8) | Valeurs chargées depuis un ScriptableObject |
| 9 | Mort, victoire, menu | Screamer + dévoration + retour menu ; silence + arracher la tête |
| 10 | Son, ambiance, déco de la maison | Tous les bruits de la section 10 sont branchés |

Questions encore ouvertes à trancher avec l'auteur :

- Proportion de coffres piégés.
- Valeurs finales de vitesse, clones et stun piège/mine.

Décisions à venir :

- Rituel miroir : lampe UV (où la trouve-t-on ? proposition : objet à trouver, hors inventaire, touche U, autonomie illimitée) ; morceaux de miroir hors inventaire ou 1 emplacement chacun ? ; reflet (distance, durée, animation de chute, clic droit pour lever le miroir ?) ; quelle pièce pour chaque membre (à décider avec la map définitive, la map actuelle étant un essai, puis à faire correspondre à l'ordre de déverrouillage, sinon une photo serait derrière une porte fermée trop tôt), où sont les réceptacles, lieu du socle. Étapes à ajouter en section 11 : 5 bis lampe UV et secrets, 5 ter fin par le reflet ; la victoire de l'étape 9 est à rebrancher sur le reflet.
- Coop en ligne à 2 joueurs (décidé le 04/12/2026), développée dès maintenant ; le solo reste jouable. Joueur attrapé : à terre, relevable par son coéquipier avant un délai (à régler) ; les 2 à terre = partie perdue. Les 2 joueurs peuvent porter et brûler les photos. Connexion par code de partie (Unity Relay). Fait (05/12/2026) : tout est synchronisé (portes, codes, clés, coffres, objets, photos, réceptacles, miroir, pièges, croix, interrupteurs, cachettes, monstre, clones, sons). Réglages : délai pour relever **90 s** (08/12/2026, avant 30 s), maintenir E 3 s, clés partagées, une cachette = un joueur.
- Valeurs des humeurs et des signaux de danger, à régler en test.
