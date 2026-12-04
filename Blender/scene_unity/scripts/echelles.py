"""Phase échelles : les meubles d'origine écrasés par l'habillage du blockout retrouvent leur taille réelle.
Chaque objet « <Nom>_Mesh » est comparé au prop <Nom> (props_dims.json). Rotation et base au sol conservées.
Les cachettes (objets de jeu) ne sont pas touchées.
Le facteur s'applique au meuble entier (l'Empty « Modele_* » parent) quand le corps a des frères (portes, tiroirs, vitres) :
agrandir le seul corps laissait les portes à l'ancienne taille, noyées dans le meuble (audit Unity du 02/12/2026).
"""
import json, itertools, math
from commun import *

TOLERANCE = 0.12


def run():
    ref = json.load(open(os.path.join(SCENE_DIR, "props_dims.json")))
    n = 0
    for o in list(bpy.data.objects):
        p = o.get("unity_path", "")
        if o.type != "MESH" or not p.startswith("Zone_") or "/Cachettes/" in p or not o.data.name.endswith("_Mesh"):
            continue
        nom = o.data.name[:-5].split(".")[0]
        if nom not in ref:
            continue
        r = V(ref[nom])
        # dimensions locales du maillage, multipliées par l'échelle de l'objet et de ses parents
        lo = V([min(c[i] for c in o.bound_box) for i in range(3)])
        hi = V([max(c[i] for c in o.bound_box) for i in range(3)])
        ml = hi - lo
        mw = o.matrix_world
        axes = [mw.to_3x3().col[i] for i in range(3)]
        reel = [ml[i] * axes[i].length for i in range(3)]
        haut = max(range(3), key=lambda i: abs(axes[i].normalized().z))
        horiz = [i for i in range(3) if i != haut]
        # même maillage que le prop : la bonne correspondance des axes donne le même facteur sur les 3 axes
        best = None
        for rx, ry in ((r.x, r.y), (r.y, r.x)):
            cible = {haut: r.z, horiz[0]: rx, horiz[1]: ry}
            f = [cible[i] / max(reel[i], 1e-4) for i in range(3)]
            ecart = max(f) / min(f)
            if best is None or ecart < best[0]:
                best = (ecart, f)
        f = best[1]
        if all(abs(x - 1) < TOLERANCE for x in f):
            continue
        agrandir(o, f)
        n += 1
    print("ECHELLES_OK corriges=%d" % n)


def meuble(o):
    """L'Empty parent qui porte tout le meuble, si le corps a des frères (portes, tiroirs, vitres), sinon None."""
    p = o.parent
    if p is None or p.type != "EMPTY" or not p.get("unity_path") or len(p.children) < 2:
        return None
    return p


def base_de(o):
    lo, hi = bbox([o])
    return V(((lo.x + hi.x) / 2, (lo.y + hi.y) / 2, lo.z))


def agrandir(o, f):
    """Facteur f (axes locaux du corps o) appliqué au meuble entier ; le bas-centre du corps ne bouge pas."""
    base = base_de(o)
    cible = meuble(o) or o
    if cible is o:
        fc = list(f)
    else:   # axes du corps exprimés dans ceux du meuble (identiques en pratique)
        r = o.matrix_local.to_3x3().normalized()
        fc = [math.sqrt(sum((r[i][j] * f[j]) ** 2 for j in range(3))) for i in range(3)]
    cible["mult_echelle"] = [cible.get("mult_echelle", [1, 1, 1])[i] * fc[i] for i in range(3)]
    cible.scale = (cible.scale.x * fc[0], cible.scale.y * fc[1], cible.scale.z * fc[2])
    bpy.context.view_layer.update()
    deplacer_monde(cible, base - base_de(o))     # même emplacement, posé au même niveau
    bpy.context.view_layer.update()


def migrer():
    """Scène déjà construite avec l'ancienne règle (corps seul agrandi) : on remet le corps à sa place d'origine
    dans le meuble et on reporte le facteur sur le meuble. Sans effet si rien n'est à migrer (rejouable)."""
    n = 0
    for o in list(bpy.data.objects):
        f = o.get("mult_echelle")
        p = meuble(o) if f and o.type == "MESH" else None
        if p is None or max(f) > 4:      # facteur absurde : ignoré par Unity, on n'y touche pas
            continue
        f = list(f)
        base = base_de(o)
        rot = o.matrix_world.to_3x3().normalized().to_quaternion()
        # place d'origine du corps dans le meuble (matrices d'import mw0)
        mw0 = lambda x: mathutils.Matrix([x["mw0"][i * 4:(i + 1) * 4] for i in range(4)])
        l0 = mw0(p).inverted() @ mw0(o)
        # le meuble prend la rotation actuelle du corps (si une phase l'a tourné seul)
        pm = p.matrix_world
        loc, _, sca = pm.decompose()
        nouvelle = rot @ l0.to_quaternion().inverted()
        p.matrix_world = mathutils.Matrix.LocRotScale(loc, nouvelle, sca)
        o.matrix_parent_inverse = mathutils.Matrix.Identity(4)
        o.matrix_basis = l0
        del o["mult_echelle"]
        bpy.context.view_layer.update()
        agrandir(o, f)
        deplacer_monde(p, base - base_de(o))   # le corps garde l'emplacement que les phases lui avaient donné
        bpy.context.view_layer.update()
        n += 1
        print("MIGRE", p.name, o.name, [round(x, 3) for x in f])
    print("MIGRATION_OK meubles=%d" % n)
