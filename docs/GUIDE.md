# Jeu d'horreur : étape 1 (joueur, lampe, inventaire, bruit)

Testé : les scripts compilent sans erreur avec Unity **6000.4.4f1**.

## Commandes

| Touche (AZERTY) | Action |
|---|---|
| Z Q S D | Se déplacer |
| Maj gauche | Courir (consomme l'endurance, **très bruyant**) |
| Espace | Sauter (consomme un peu d'endurance, la réception fait du bruit) |
| Ctrl gauche ou C | S'accroupir (**silencieux**) |
| F | Allumer / éteindre la lampe |
| E | Interagir / ramasser |
| & é " ' (touches 1 à 4) ou molette | Choisir une case d'inventaire |
| Clic gauche | Utiliser l'objet sélectionné |
| G | Lâcher l'objet sélectionné |
| Échap | Libérer / reprendre la souris |

Les scripts lisent la **position** des touches, donc ZQSD marche directement sur un clavier AZERTY.

## 1. Créer le projet

1. Ouvre **Unity Hub**, puis **New project**.
2. Choisis la version **6000.4.4f1** et le modèle **Universal 3D** (URP).
3. Donne-lui un nom (ex. `JeuHorreur`) et crée-le.
4. Copie le dossier `Assets/Scripts` de ce dossier dans le dossier `Assets` de ton projet.
5. Vérifie : **Edit > Project Settings > Player > Other Settings > Active Input Handling** doit être sur **Input System Package (New)** ou **Both**.

## 2. Une pièce de test

1. **GameObject > 3D Object > Plane** : c'est le sol (Scale 3, 1, 3).
2. Ajoute quelques **Cube** étirés pour faire des murs, et une table.
3. Supprime la **Main Camera** d'origine (le joueur aura la sienne).

### Ambiance sombre
- **Window > Rendering > Lighting > Environment** :
  - Skybox Material : **None**
  - Environment Lighting > Source : **Color**, couleur presque noire (ex. `#0A0A0F`)
- Dans le même onglet, coche **Fog** : mode **Exponential Squared**, couleur noire, densité `0.08`.
- Sélectionne la **Directional Light** et baisse son **Intensity** à `0` ou `0.05`.

## 3. Le joueur

1. **GameObject > Create Empty**, nomme-le `Player`, position `(0, 0, 0)`. Son origine est **aux pieds**.
2. Ajoute-lui ces composants (bouton **Add Component**) :
   - `Character Controller`
   - `Player Controller`
   - `Inventory`
   - `Player Interactor`
   - `Player Item User`
3. Clic droit sur `Player` > **Camera**, nomme-la `PlayerCamera`, position `(0, 1.6, 0)`, et mets son **Tag** sur **MainCamera**.
4. Clic droit sur `PlayerCamera` > **Light > Spot Light**, nomme-la `Lampe` :
   - Position `(0.25, -0.2, 0.3)`, Rotation `(0, 0, 0)`
   - Range `20`, Spot Angle `50`, Intensity `15`, couleur légèrement chaude
   - **Shadow Type : Soft Shadows** (indispensable pour l'ambiance)
5. Ajoute le composant `Flashlight` sur `PlayerCamera`, et glisse `Lampe` dans **Spot Light**.
6. Clic droit sur `PlayerCamera` > **Create Empty**, nomme-le `HandPoint`, position `(0, -0.1, 0.6)`.
7. Remplis les champs du `Player` :
   - Player Controller > **Camera Transform** = `PlayerCamera`
   - Player Interactor > **Camera Transform** = `PlayerCamera`
   - Inventory > **Drop Point** = `HandPoint`
   - Player Item User > **Throw Point** = `HandPoint`, **Flashlight** = `PlayerCamera`

Lance **Play** : tu dois pouvoir te déplacer, courir, t'accroupir et allumer la lampe.
Dans la vue **Scene**, chaque bruit dessine un cercle jaune. Plus le cercle est grand, plus le monstre t'entendra de loin.

## 4. L'interface (HUD)

1. **GameObject > UI > Canvas**. Dans **Canvas Scaler**, choisis **Scale With Screen Size** en 1920 x 1080.
   (Si Unity propose d'importer **TMP Essentials**, accepte.)
2. Sous le Canvas, crée :
   - **UI > Text - TextMeshPro** `PromptText` : centré, un peu sous le milieu de l'écran, taille 28.
   - **UI > Text - TextMeshPro** `MessageText` : en haut au centre, taille 32.
   - **UI > Image** `BatteryBar` : en bas à gauche, 200 x 12, couleur jaune. **Pivot X = 0**.
   - **UI > Image** `StaminaBar` : juste au-dessus, 200 x 8, couleur blanche. **Pivot X = 0**.
   - Un petit point blanc au centre de l'écran (Image 6 x 6) comme viseur.
3. Ajoute le composant `HUD` sur le Canvas et remplis ses champs (textes, barres, `PlayerCamera` pour Flashlight, `Player` pour Player).

### Les cases d'inventaire
1. Sous le Canvas : **Create Empty** `Inventaire`, ancré en bas au centre, avec un composant **Horizontal Layout Group** (Spacing 10).
2. Dedans, 4 **Image** `Case1` à `Case4` (80 x 80), chacune avec une **Image** enfant `Icone` (64 x 64).
3. Ajoute `Inventory UI` sur `Inventaire` :
   - Inventory = `Player`
   - Slot Frames = les 4 cases, Slot Icons = les 4 icônes
   - Selected Name Text : un texte TMP au-dessus des cases (optionnel)

## 5. Créer des objets

### La fiche
Dans la fenêtre **Project** : clic droit > **Create > Horreur > Item**. Exemples :

| Fiche | Type | Value | Duration |
|---|---|---|---|
| Pile | Battery | 60 (secondes) | – |
| Adrénaline | SpeedBoost | 1.6 (multiplicateur) | 6 |
| Bouteille | Distraction | 15 (rayon du bruit) | – |
| Croix | KillItem | – | – |
| **Croix (fausse)** | KillItem, **Is Fake coché** | – | – |

Pour un faux objet, garde **le même Display Name et la même icône** que le vrai : le joueur ne doit pas pouvoir les distinguer dans l'inventaire.

### L'objet dans la maison
1. Crée un petit **Cube** (Scale 0.2), nomme-le `Pile`.
2. Ajoute-lui **Rigidbody** et `Pickup Item`, et glisse la fiche `Pile` dans **Data**.
3. Glisse le cube dans la fenêtre Project pour en faire un **prefab**.
4. Ouvre la fiche `Pile` et mets ce prefab dans **World Prefab** (nécessaire pour lâcher et lancer l'objet).

Fais pareil pour chaque objet. Pour la fausse croix, duplique le prefab de la vraie et change seulement la fiche dans **Data**.

## Pour régler le jeu
Tout se règle dans l'Inspector, sans toucher au code :
- **Player Controller** : vitesses, durée d'endurance, rayon du bruit pour chaque allure.
- **Flashlight** : durée de batterie, seuil où elle grésille.
- **Inventory** : nombre de cases (4 par défaut).

---

# Étape 2 : le monstre

## Comment il se comporte
| État | Ce qu'il fait |
|---|---|
| **Patrouille** | Marche lentement entre ses points de passage (ou au hasard) |
| **Enquête** | A entendu un bruit : il va voir sur place, regarde, puis fouille autour |
| **Poursuite** | T'a vu : il te court après, un peu moins vite que ta course |
| **Recherche** | T'a perdu de vue : il fouille autour de ta dernière position pendant 10 s |

Sa **vue** dépend de toi :
- lampe allumée : il te voit à **22 m** ;
- normalement : à **12 m** ;
- accroupi, lampe éteinte : à **5 m** seulement ;
- à moins de **2 m**, il te sent même de dos.

Il ne voit pas à travers les murs. S'il arrive à moins de 1,4 m de toi, c'est fini : la caméra se tourne de force vers son visage, puis la partie recommence.

Pour le semer : cours (il est plus lent que toi tant que tu as de l'endurance), casse la ligne de vue, puis accroupis-toi lampe éteinte.

## 1. Le sol navigable (NavMesh)
1. **Window > Package Manager > Unity Registry**, puis installe **AI Navigation** (s'il n'est pas déjà installé).
2. **GameObject > Create Empty**, nomme-le `NavMesh`, puis ajoute-lui le composant **NavMesh Surface**.
3. Clique sur **Bake**. Une zone bleue apparaît sur le sol : c'est là que le monstre peut marcher.
   Refais **Bake** à chaque fois que tu modifies les murs ou les meubles.

## 2. Le monstre de test
1. **GameObject > 3D Object > Capsule**, nomme-la `Monster`, et donne-lui une matière sombre.
2. Ajoute-lui **Nav Mesh Agent** (Base Offset `1`, Radius `0.4`), puis le composant `Monster`.
3. Clic droit sur `Monster` > **3D Object > Sphere**, nomme-la `Head` :
   position `(0, 0.75, 0)`, scale `0.5`, et **supprime son Sphere Collider**.
4. Clic droit sur `Head` > **3D Object > Cube**, nomme-le `Visage` :
   position `(0, 0, 0.5)`, scale `(0.6, 0.3, 0.2)`, matière rouge, et **supprime son Box Collider**.
   Il sert à voir dans quelle direction la tête regarde.
5. Sur `Monster` :
   - Monster > **Eyes** = `Head`
   - Ajoute `Monster Head Look` avec **Head** = `Head` (Target vide = la caméra du joueur)
6. Facultatif : crée quelques objets vides dans les pièces et glisse-les dans **Patrol Points**.

Sélectionne le monstre dans la vue Scene : les cercles rouge et orange montrent sa distance de vue (normale / lampe allumée), et les lignes jaunes son champ de vision. Pendant le jeu, son état s'affiche dans **Debug > State**.

## 3. La fin de partie
1. **GameObject > Create Empty**, nomme-le `GameManager`, et ajoute-lui le composant `Game Manager`
   (il trouve le joueur et la caméra tout seul).
2. **File > Build Profiles > Scene List > Add Open Scenes** : obligatoire pour que la scène puisse redémarrer.

## 4. L'objet pour ralentir le monstre
Crée une fiche **Horreur > Item** :

| Fiche | Type | Value | Duration | Range |
|---|---|---|---|---|
| Sel | SlowMonster | 0.4 (garde 40 % de sa vitesse) | 5 | 8 |

Il ralentit le monstre s'il est à moins de *Range* mètres. Il est consommé même si le monstre est hors de portée : il faut choisir son moment.

## Pour régler le monstre
Tout se règle sur le composant `Monster` : distances de vue, finesse de l'ouïe (*Hearing Multiplier*), vitesses, durée de recherche.
Si tu le trouves trop dur, baisse **Chase Speed**. Pour lui donner une meilleure ouïe, monte **Hearing Multiplier** à 1.5.

---

# Étape 3 : coffres et rituel

## Comment on gagne
1. Trouve les **objets rituels** cachés dans la maison : certains sont posés à la vue, d'autres sont dans des coffres. Leur place change à chaque partie.
2. Sélectionne-en un dans ton inventaire, regarde l'**autel**, puis appuie sur **E** pour le déposer.
3. Chaque dépôt **fait un gros bruit** (le monstre vient vers l'autel) et le rend **plus rapide et plus attentif** (+5 % de vitesse par objet).
4. Un **faux objet** déposé tombe en poussière et fait encore plus de bruit : le dépôt ne compte pas.
5. Quand tous les objets sont déposés (5 par défaut), le monstre s'effondre et tu gagnes.

## Les coffres
- **Maintiens E** pour ouvrir. Le coffre grince dès que tu commences (petit bruit), puis fait un bruit plus fort en s'ouvrant. Si tu lâches E, l'ouverture est annulée.
- Il peut contenir un objet, être vide, ou être **piégé**. C'est tiré au hasard à chaque partie :

| Piège | Effet |
|---|---|
| Alarme | Un cri strident (35 m) : le monstre arrive |
| Batterie | Ta lampe perd 45 secondes de batterie |
| Morsure | Tu es à 25 % de ta vitesse pendant 2,5 s, et ça fait du bruit |

Un coffre piégé peut afficher un **indice** (le champ *Trap Tell* : griffures, bougie rouge...) que le joueur attentif peut repérer.

## 1. Un coffre
1. Crée un objet vide `Coffre` avec en enfants :
   - un **Cube** `Caisse` (scale `(1, 0.6, 0.6)`, position `(0, 0.3, 0)`)
   - un objet vide `Charnière` placé sur l'arête **arrière-haute** de la caisse (position `(0, 0.6, -0.3)`), avec en enfant un **Cube** `Couvercle` (scale `(1, 0.1, 0.6)`, position `(0, 0.05, 0.3)`)
   - un objet vide `SpawnPoint` à `(0, 0.9, 0)`
   - facultatif : un petit objet rouge `IndicePiege` (une bougie, des griffures)
2. Ajoute le composant `Chest` sur `Coffre` :
   - **Lid** = `Charnière` (c'est elle qui tourne)
   - **Spawn Point** = `SpawnPoint`, **Trap Tell** = `IndicePiege`
   - **Loot Table** : par exemple Pile (poids 3), Sel (poids 1), Adrénaline (poids 1)
3. Fais-en un **prefab** et place-en plusieurs dans la maison.

Si le couvercle s'ouvre du mauvais côté, change **Lid Open Rotation** (ex. `(100, 0, 0)`).

## 2. Une salle de coffres
1. Crée un objet vide `SalleDeCoffres` et place **plusieurs coffres en enfants** (6 par exemple).
2. Ajoute-lui le composant `Chest Room` :
   - **Guaranteed Loot** : par exemple 2 objets rituels
   - **Trap Chance** : `0.6`

À chaque partie, les bons objets changent de coffre. Les autres coffres sont vides, et 60 % d'entre eux sont piégés. C'est un pari : tu fouilles tout au risque de faire venir le monstre, ou tu repars ?

## 3. Les objets rituels dans la maison
1. Crée la fiche de l'objet rituel (si ce n'est pas déjà fait) : **Croix**, type **KillItem**, avec son prefab.
   Crée aussi sa fausse version **Croix (fausse)** avec **Is Fake** coché (même nom, même icône).
2. Place des objets vides `Spawn_xx` un peu partout : sur les tables, les étagères, dans les coins.
3. Crée un objet vide `ItemSpawner` et ajoute-lui le composant `Item Spawner` :
   - **Spawn Points** = tous les `Spawn_xx`
   - **Entries** :

| Item | Count | Chest Chance |
|---|---|---|
| Croix | 3 | 0.5 |
| Croix (fausse) | 2 | 0.5 |
| Pile | 3 | 0.3 |

   Laisse **Chests** vide : il utilise tous les coffres qui ne sont pas dans une salle de coffres.

Avec les 2 croix garanties dans la salle de coffres, ça fait **5 vraies croix** : autant que ce que demande l'autel. Pour laisser un peu de marge au joueur, mets-en 1 ou 2 de plus.

## 4. L'autel
1. Crée un **Cube** `Autel` (scale `(1.5, 1, 0.8)`), mets-lui une matière sombre et ajoute le composant `Ritual Altar`.
2. **Required Items** = `5`.
3. Facultatif : place 5 objets vides sur le dessus de l'autel et glisse-les dans **Item Slots**. Les croix déposées y apparaîtront.

## 5. L'interface
Sous le Canvas, ajoute un texte TMP `ObjectiveText` en haut à gauche, puis glisse-le dans **HUD > Objective Text**. Il affiche « Rituel : 2/5 ».

## Pour régler la difficulté
- **Ritual Altar > Required Items** : le nombre d'objets à déposer.
- **Monster > Rage Speed Bonus** : à quel point le monstre accélère à chaque dépôt.
- **Chest > Trap Chance / Empty Chance** : la proportion de coffres piégés et vides.
- **Item Spawner** : le nombre de vrais et de faux objets.

---

# Son, menu, saut, lampe

Tout est construit automatiquement par **Horreur > Créer la scène de test**. Ce menu crée deux scènes :
- `Assets/Scenes/Menu` : le menu de démarrage (c'est la première scène du jeu) ;
- `Assets/Scenes/MaisonTest` : la maison.

Ouvre **Menu**, puis appuie sur **Play**.

## Le menu de démarrage
- **Jouer** : fondu au noir, puis la maison.
- **Options** : volume général et sensibilité de la souris (enregistrés sur l'ordinateur), et rappel des commandes.
- **Quitter**.

Après une victoire, le jeu revient au menu. Après une mort, la partie recommence directement.
Le titre se change dans `MenuUI > Titre`.

## Les sons
Tous les sons sont **fabriqués par le code** (aucun fichier audio nécessaire) :

| Catégorie | Sons |
|---|---|
| Joueur | pas (plus forts en courant), saut, réception, clic de la lampe, ramasser, lâcher, lancer, utiliser un objet |
| Coffres et objets | grincement (pendant que tu maintiens E), ouverture, les 3 pièges, bouteille brisée |
| Autel | gong à chaque dépôt, poussière pour une fausse croix |
| Monstre | souffle (plus rapide quand il te poursuit), pas lourds, grognement quand il te repère, cri de mort |
| Ambiance | fond sonore grave, grincements au hasard dans la maison, **cœur qui bat de plus en plus vite quand le monstre approche**, coup de musique au début d'une poursuite |
| Fin | son de capture, musique de victoire |

**Mettre tes propres sons :** sélectionne l'objet `Audio` de la scène, puis dans **Sound Manager > Overrides**, ajoute une ligne : choisis le son (ex. `Footstep`) et glisse un ou plusieurs fichiers audio. Avec plusieurs fichiers, un est choisi au hasard à chaque fois.

**Régler l'ambiance :** composant `Ambience Controller` sur l'objet `Audio` (volume du fond, fréquence des grincements, distance où le cœur se met à battre).
**Régler le monstre :** composant `Monster Audio` sur `Monster`.

## Le saut
Réglages sur **Player Controller > Saut** : hauteur (1 m), coût en endurance, bruit au saut et à la réception.
On ne peut pas sauter accroupi ni quand l'endurance est épuisée.

## La lampe
La lampe est plus puissante : intensité 70, portée 30 m, faisceau de 65°.
Pour la régler : `Player > PlayerCamera > Lampe` (composant **Light**).

## Étape suivante
L'étape 4 ajoutera les **clones** du monstre (seulement visuels, mais effrayants) et l'**item révélateur** qui montre le vrai monstre.
