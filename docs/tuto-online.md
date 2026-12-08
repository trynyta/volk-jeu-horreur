# Jouer en ligne à deux

Il faut : deux PC Windows, Internet sur les deux, et le même build du jeu.

## A. Récupérer le jeu (sur les deux PC)

1. Va sur la page **Releases** du dépôt GitHub `trynyta/volk-jeu-horreur`.
2. Télécharge le ZIP de la dernière version (`Volk-coop-....zip`).
3. Clic droit sur le ZIP > **Extraire tout**.
4. Lance `Volk.exe` depuis le dossier extrait. Le `.exe` seul ne marche pas.

Si Windows affiche un avertissement, c'est à toi de décider de lancer le jeu.

## B. Une seule fois : activer Relay (PC qui a Unity)

Le code de partie passe par le service **Relay** d'Unity. Vérifié le 06/12/2026 : il est déjà actif, rien à faire.
Si un jour « Héberger en ligne » affiche `Échec : ...` :
1. Va sur https://cloud.unity.com et ouvre le projet **My project**.
2. Cherche le service **Relay** et active-le s'il ne l'est pas.

Sans Relay, le bouton « Héberger en ligne » affiche `Échec : ...`.

## C. Se connecter (dans le menu principal)

Le cadre **Coop à 2 joueurs** est en haut à gauche du menu.

**L'hôte**
1. Clique sur **Héberger en ligne** et attends quelques secondes.
2. Clique sur **Copier le code** et envoie-le à ton ami (Discord, SMS...).
3. Attends le message `L'autre joueur est là !`.
4. Clique sur **Lancer la partie à deux**.

**L'invité**
1. Écris le code dans la case **Code de l'hôte**.
2. Clique sur **Rejoindre avec le code**.
3. Attends : la partie se lance quand l'hôte clique sur Lancer.

Même box (même Wi-Fi) : tu peux aussi utiliser **Réseau local** avec l'adresse IP de l'hôte.

Le bouton **Jouer** du menu lance une partie solo.

## D. En partie

- Tout est partagé : portes, codes, clés, coffres, objets, photos, réceptacles, miroir, pièges, croix, interrupteurs, cachettes, monstre et clones.
- Les clés ramassées servent aux deux joueurs.
- Chacun a son inventaire (2 cases). Les deux peuvent porter et brûler les photos.
- Une cachette ne prend qu'un joueur.
- **Attrapé** : tu es à terre. Ton coéquipier a 30 s pour te relever : il te regarde et **maintient E** 3 s.
- Personne ne te relève à temps : tu es mort, l'autre continue seul.
- Les deux à terre : partie perdue.
- **Échap** affiche l'état de la connexion et **Quitter la partie**.

Pas de discussion vocale : utilisez Discord ou un appel.

## E. En cas de problème

| Problème | Que faire |
|---|---|
| Pas de cadre « Coop » dans le menu | Ancien build : retélécharge la dernière version. |
| `Échec : ...` | Vérifie Internet et Relay (partie B), puis note le message exact. |
| Code refusé ou « Pas de réponse de l'hôte » 3 fois | L'hôte doit rester dans le menu. Il annule, réhéberge et renvoie le nouveau code. L'invité réessaie déjà tout seul 3 fois. |
| « Connexion perdue » | Internet a coupé : l'hôte réhéberge, l'invité rejoint avec le nouveau code. |
| On ne peut pas rejoindre une partie commencée | Normal : rejoignez-vous dans le menu, avant de lancer. |
| L'autre quitte | L'hôte continue seul ; l'invité revient au menu. |
| Windows demande l'accès réseau | Nécessaire seulement pour « Réseau local ». Le mode en ligne (code) marche même si tu refuses. |
