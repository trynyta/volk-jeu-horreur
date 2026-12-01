"""Phase jardin : surface divisée par 3, deux parties (avant / arrière), objets replacés.
Repère Blender (après import glTF) : l'avant de la maison est vers +Y (portail, allée).
"""
import math, random
import bmesh
from commun import *

ANCIEN = 40.0
NOUVEAU = ANCIEN / math.sqrt(3)          # 23.09 m : surface / 3
HX, HY = 11.0, 8.0                        # emprise de la maison + marge (ne bouge pas)
SEP_Y = 6.0                               # ligne de séparation avant / arrière
ABRI_CIBLE = V((19.5, -19.5, 0.0))


def remap(v, h):
    a = abs(v)
    if a <= h:
        return v
    return math.copysign(h + (a - h) * (NOUVEAU - h) / (ANCIEN - h), v)


def remap_xy(p):
    return V((remap(p.x, HX), remap(p.y, HY), p.z))


def centre(o):
    lo, hi = bbox(desc(o))
    return (lo + hi) / 2 if lo else o.matrix_world.translation.copy()


def deplacer_vers(o, cible_xy):
    c = centre(o)
    deplacer_monde(o, V((cible_xy[0] - c.x, cible_xy[1] - c.y, 0)))


def sol(nom, x0, x1, y0, y1, parent, pas=4.0):
    bm = bmesh.new()
    nx, ny = max(1, round((x1 - x0) / pas)), max(1, round((y1 - y0) / pas))
    bmesh.ops.create_grid(bm, x_segments=nx, y_segments=ny, size=0.5)
    for v in bm.verts:
        v.co.x = x0 + (v.co.x + 0.5) * (x1 - x0)
        v.co.y = y0 + (v.co.y + 0.5) * (y1 - y0)
    return mesh_obj(nom, bm, parent)


def run():
    env = obj("Environnement")
    zone = obj("Zone_Jardin")

    # 1) Groupe de l'abri (décor + gameplay) déplacé en bloc à l'arrière
    abri = obj("Abri")
    lo, hi = bbox(desc(abri))
    c_abri = (lo + hi) / 2
    delta_abri = V((ABRI_CIBLE.x - c_abri.x, ABRI_CIBLE.y - c_abri.y, 0))
    groupe_abri = [abri]
    for gnom in ("Cachettes", "Interrupteurs", "Lumieres", "Portes", "SousZone_Abri"):
        g = obj(gnom)
        if g and g.parent == zone:
            groupe_abri += list(g.children) if gnom != "SousZone_Abri" else [g]
    # points d'apparition eux-mêmes (SP_*), pas leurs dossiers par pièce qui restent à l'origine
    for p in [o for o in bpy.data.objects if o.name.startswith("SP_")]:
        t = p.matrix_world.translation
        if lo.x - 1 <= t.x <= hi.x + 1 and lo.y - 1 <= t.y <= hi.y + 1:
            groupe_abri.append(p)
    for o in groupe_abri:
        deplacer_monde(o, delta_abri)
        o["deja_place"] = True
    # points du jardin restés dans l'ancien grand jardin, hors de la nouvelle clôture : ramenés à 1,5 m à l'intérieur
    lim = NOUVEAU - 1.5
    for p in [o for o in bpy.data.objects if o.name.startswith("SP_Jardin_")]:
        t = p.matrix_world.translation
        if abs(t.x) > lim or abs(t.y) > lim:
            deplacer_monde(p, V((max(-lim, min(lim, t.x)) - t.x, max(-lim, min(lim, t.y)) - t.y, 0)))

    # 2) Terrain, clôtures et chemin : reconstruits plus tard aux nouvelles limites
    for gnom in ("Terrain", "Cloture", "Grillage", "Chemin"):
        g = obj(gnom)
        if g:
            supprimer(desc(g)[1:] if gnom != "Chemin" else desc(g))
    terrain = obj("Terrain")
    N = NOUVEAU
    sol("Sol_Avant", -N, N, 7.2, N, terrain)
    sol("Sol_Arriere", -N, N, -N, -7.2, terrain)
    sol("Sol_Cote_Est", -N, -10.2, -7.2, 7.2, terrain)
    sol("Sol_Cote_Ouest", 10.2, N, -7.2, 7.2, terrain)
    allee = sol("Allee", -0.9, 0.9, 7.2, N + 0.3, env, pas=1.0)
    allee.location.z = 0.005

    # 3) Tous les autres objets du jardin : rapprochés de la maison
    for gnom in ("Arbres", "Buissons", "Decor", "Pierres", "Portails"):
        g = obj(gnom)
        for o in list(g.children):
            if o.get("deja_place"):
                continue
            c = centre(o)
            n = remap_xy(c)
            deplacer_monde(o, V((n.x - c.x, n.y - c.y, 0)))
    for p in list(pts.children):
        if not p.get("deja_place"):
            t = p.matrix_world.translation
            n = remap_xy(t)
            deplacer_monde(p, V((n.x - t.x, n.y - t.y, 0)))
    # Le joueur apparaissait à 33 m : hors du nouveau jardin, on le ramène dans le jardin avant
    j = obj("Joueur")
    t = j.matrix_world.translation.copy()
    n = remap_xy(t)
    deplacer_monde(j, V((n.x - t.x, n.y - t.y, 0)))

    # 4) Avant / arrière : voiture devant, cimetière et le reste derrière
    obj("Car").rotation_euler.z += math.radians(18)   # rotation d'abord : l'origine est loin de la géométrie
    bpy.context.view_layer.update()
    deplacer_vers(obj("Car"), (-13.0, 15.0))
    deplacer_vers(obj("Graveyard"), (-18.3, 0.5))
    deplacer_vers(obj("Bench.001"), (-13.5, -3.5))

    # 5) Densité : la surface est divisée par 3, on retire des arbres du blockout trop proches
    random.seed(7)
    arbres = [o for o in obj("Arbres").children]
    for o in arbres:
        c = centre(o)
        dans_maison = abs(c.x) < HX + 1.5 and abs(c.y) < HY + 1.5
        sur_allee = abs(c.x) < 2.5 and c.y > 7
        if dans_maison or sur_allee:
            supprimer(desc(o))
    print("JARDIN_OK nouvelle limite = %.2f m" % NOUVEAU)
