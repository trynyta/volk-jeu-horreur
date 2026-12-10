# État de session (dernier /MAJ : 2026-12-10, ~12:50)
- Dépôt de travail : VOLK/volk-jeu-horreur (origin trynyta/volk-jeu-horreur, branche main).
- Commit de ce /MAJ : fac1c25 « docs: consignes du 10/12 (monstre présent dès le début, screamer 8 s à 5 m) ».
- Contenu : sons d'objets cohérents, objets qui traversaient le sol, collier et bougie allumée en main, couteaux du monstre, clés posées sur un meuble (CONSIGNES §5, sûr en coop), points d'apparition épuisés sans empilement, ombres 4096, robot de test plus fiable, outils éditeur (Volk0912, JournalJeu).
- Nouveau en LFS : Blender/assets/bk_models/*.blend (voiture.blend 147 Mo).
- Vérifié : 6/6 tests Regles0912Tests ; 5 parties robot invincible VICTOIRE d'affilée, 0 anomalie, aucune exception du jeu.
- Release coop-2026-12-10 (latest) : build de fac1c25 (FlagBuild, Volk.exe) en 2 zips qui s extraient dans le dossier Volk ; vérifiée octet par octet. Le mode en ligne échoue sur le Wi-Fi etab.local (ports Relay bloqués), pas à cause du code.
- À faire : CONSIGNES dit maintenant partout « monstre présent dès le début, screamer si 8 s à moins de 5 m » (10/12) ; le code n est pas encore aligné (seuil 2 m / 3 s, apparition au 1er rituel à vérifier).
- Journal détaillé de la nuit : C:\projet jeu horreur\production\session-state\active.md (hors dépôt).
