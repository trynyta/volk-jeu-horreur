"""Profils de mouvement des pièces mobiles (portes, tiroirs, couvercles, frigo), par simulation physique simple.
Sortie normalisée : u(t) = 0 fermé, 1 ouvert (peut dépasser un peu : rebond en butée), échantillonné à 60 i/s,
plus les instants des sons (grincement, choc en butée, loquet). Utilisable tel quel par le jeu (courbe).

Modèle : x (ouverture), v (vitesse). Forces : main de l'utilisateur F(t), frottement sec (adhérence s / glissement k),
amortissement visqueux c, gravité éventuelle (couvercles), butée à x = 1 (restitution e), loquet à x = 0.
"""
import math, random

FPS = 60


def simuler(force, duree, masse=1.0, s=0.0, k=0.0, c=1.0, e=0.25, gravite=None, x0=0.0, v0=0.0, graine=0, bruit=0.0):
    """force(t, x, v) -> N ; gravite(x) -> N (couple ramené à x). Retourne (us, sons)."""
    rnd = random.Random(graine)
    dt = 1.0 / FPS
    sous = 20
    h = dt / sous
    x, v = x0, v0
    us, sons = [], []
    colle = abs(v0) < 1e-6
    grince = 0.0
    ferme = False
    for i in range(int(duree * FPS) + 1):
        t = i * dt
        flex = 0.0
        if colle and not ferme and 0.0 < x < 0.999:
            Fi = force(t, x, 0.0) + (gravite(x) if gravite else 0.0)
            flex = max(-0.02, min(0.02, Fi * 0.004))   # la pièce bloquée fléchit et tremble sous la poussée
        elif colle and not ferme and x == 0.0:
            Fi = force(t, x, 0.0)
            flex = max(0.0, min(0.02, Fi * 0.004)) * (1 + 0.3 * math.sin(t * 90))
        us.append(round(max(0.0, x + flex), 5))
        for _ in range(sous):
            F = force(t, x, v) + (gravite(x) if gravite else 0.0) + (rnd.gauss(0, bruit) if bruit else 0.0)
            if ferme:
                break
            if colle:
                if abs(F) > s:                      # l'adhérence cède : ça part d'un coup
                    colle = False
                    if t - grince > 0.25 and x < 0.97:
                        sons.append(("grincement", round(t, 3)))
                        grince = t
                else:
                    v = 0.0
                    continue
            frot = -math.copysign(k, v) if abs(v) > 1e-4 else 0.0
            a = (F + frot - c * v) / masse
            v_av = v
            v += a * h
            if v_av != 0 and (v_av > 0) != (v > 0) and abs(F) <= s:
                v, colle = 0.0, True                # le frottement l'arrête : il recolle (saccade)
            x += v * h
            if x > 1.0 and v > 0:
                if v > 0.6:
                    sons.append(("choc", round(t, 3)))
                x, v = 1.0, -v * e
            if x < 0.0 and v < 0:
                if v < -0.25:                       # le pêne s'enclenche : la pièce reste fermée
                    sons.append(("loquet", round(t, 3)))
                    x, v, colle = 0.0, 0.0, True
                    ferme = True
                else:
                    x, v = 0.0, 0.0
        t += dt
    return us, sons


def impulsion(t0, t1, F):
    return lambda t, x, v: F if t0 <= t < t1 else 0.0


def somme(*fs):
    return lambda t, x, v: sum(f(t, x, v) for f in fs)


def tenue(t0, t1, F, jusqua=1.0):
    """La main accompagne jusqu'à une ouverture donnée."""
    return lambda t, x, v: F if (t0 <= t < t1 and x < jusqua) else 0.0


# --------------------------------------------------------------- variantes
def portes():
    p = {}
    # lente qui grince : poussée faible et continue, frottement sec fort -> avance par à-coups
    p["lente_grincante"] = simuler(lambda t, x, v: (1.05 + 0.75 * math.sin(2 * math.pi * 1.4 * t)) if (t < 4.4 and x < 0.85) else 0.0,
                                   5.0, masse=1.2, s=1.0, k=0.75, c=0.6, e=0.15, graine=1, bruit=0.25)
    # normale : poussée franche, la porte finit sa course seule
    p["normale"] = simuler(impulsion(0.0, 0.35, 6.5), 2.4, masse=1.0, s=0.4, k=0.35, c=1.2, e=0.22, graine=2)
    # rapide : ouverte d'un coup, tape la butée, rebondit
    p["rapide"] = simuler(impulsion(0.0, 0.18, 22.0), 1.8, masse=1.0, s=0.6, k=0.8, c=1.6, e=0.34, graine=3)
    # coincée : deux poussées pour rien (elle tremble), la troisième la décoince brutalement
    p["coincee_forcee"] = simuler(somme(impulsion(0.0, 0.15, 3.5), impulsion(0.45, 0.6, 3.8), impulsion(0.95, 1.25, 14.0)),
                                  3.0, masse=1.1, s=3.9, k=0.9, c=1.0, e=0.3, graine=4)
    # hésitante : s'entrouvre toute seule (courant d'air ? autre chose ?) puis s'arrête à 30 %
    p["entrouverte_seule"] = simuler(lambda t, x, v: 1.05 if x < 0.3 and t < 6 else 0.0, 7.0, masse=1.5, s=1.0, k=0.8, c=1.5, graine=5, bruit=0.2)
    # fermetures
    p["fermeture_douce"] = simuler(lambda t, x, v: -2.0 if t < 0.6 else (-0.9 if x > 0.08 else -2.4), 3.2, masse=1.0, s=0.3, k=0.3, c=1.6, e=0.1, x0=1.0, graine=6)
    p["fermeture_claquee"] = simuler(impulsion(0.0, 0.2, -24.0), 1.2, masse=1.0, s=0.3, k=0.3, c=0.4, e=0.35, x0=1.0, graine=7)
    return p


def tiroirs():
    p = {}
    p["normal"] = simuler(tenue(0.0, 0.5, 5.0, 0.8), 1.4, masse=0.8, s=0.8, k=0.9, c=2.0, e=0.15, graine=11)
    p["coince"] = simuler(somme(impulsion(0.0, 0.2, 1.5), impulsion(0.35, 0.5, 1.8), tenue(0.7, 1.6, 4.5, 0.9)), 2.2,
                          masse=0.8, s=1.9, k=1.6, c=1.5, e=0.1, graine=12, bruit=0.6)
    p["rapide"] = simuler(impulsion(0.0, 0.12, 16.0), 1.0, masse=0.8, s=0.6, k=0.8, c=1.2, e=0.3, graine=13)
    p["fermeture"] = simuler(tenue(0.0, 0.9, -5.5, 2.0), 1.1, masse=0.8, s=0.6, k=0.8, c=1.5, e=0.1, x0=1.0, graine=14)
    return p


def couvercles():
    """Couvercles à charnière horizontale : la gravité les ramène tant qu'ils ne sont pas passés la verticale."""
    g = lambda x: -3.2 * math.cos(x * math.pi * 0.58)       # nul vers x ≈ 0,86 (couvercle d'aplomb)
    p = {}
    p["lourd"] = simuler(tenue(0.0, 1.8, 4.6, 1.0), 2.6, masse=2.2, s=0.6, k=0.4, c=1.2, e=0.2, gravite=g, graine=21)
    p["grince"] = simuler(tenue(0.0, 2.6, 5.1, 1.0), 3.2, masse=1.4, s=1.2, k=0.7, c=0.8, e=0.15, gravite=g, graine=22, bruit=0.3)
    p["claque"] = simuler(lambda t, x, v: 0.0, 1.4, masse=1.2, s=0.0, k=0.1, c=0.15, e=0.3, gravite=lambda x: -6.0, x0=0.75, graine=23)
    return p


def frigo():
    p = {}
    # joint qui ventouse : l'effort monte, la porte reste collée, puis décolle d'un coup et part
    p["ventouse"] = simuler(lambda t, x, v: (2.0 + 6 * t) if t < 0.6 else (1.0 if x < 0.75 else 0.0), 2.6,
                            masse=1.1, s=4.6, k=0.35, c=1.1, e=0.25, graine=31)
    p["fermeture"] = simuler(impulsion(0.0, 0.25, -9.0), 1.3, masse=1.1, s=0.3, k=0.3, c=0.9, e=0.05, x0=1.0, graine=32)
    return p


TOUS = {"porte": portes, "tiroir": tiroirs, "couvercle": couvercles, "frigo": frigo}


def tout():
    return {k: f() for k, f in TOUS.items()}


if __name__ == "__main__":
    import os
    # auto-vérification : bornes, départ/arrivée cohérents, pas de saut d'une image à l'autre
    for fam, variantes in tout().items():
        for nom, (us, sons) in variantes.items():
            saut = max(abs(a - b) for a, b in zip(us, us[1:]))
            assert -0.05 <= min(us) and max(us) <= 1.0001, (fam, nom, min(us), max(us))
            assert saut < 0.2, (fam, nom, saut)
            print("%-10s %-18s %4.1fs  fin=%.2f  max=%.2f  saut=%.3f  sons=%s" % (fam, nom, len(us) / FPS, us[-1], max(us), saut, sons[:4]))
