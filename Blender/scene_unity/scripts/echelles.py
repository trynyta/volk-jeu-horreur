"""Phase échelles : les meubles d'origine écrasés par l'habillage du blockout retrouvent leur taille réelle.
Chaque objet « <Nom>_Mesh » est comparé au prop <Nom> (props_dims.json). Rotation et base au sol conservées.
Les cachettes (objets de jeu) ne sont pas touchées.
"""
import json, itertools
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
        lo_w, hi_w = bbox([o])
        base = V(((lo_w.x + hi_w.x) / 2, (lo_w.y + hi_w.y) / 2, lo_w.z))
        o["mult_echelle"] = [o.get("mult_echelle", [1, 1, 1])[i] * f[i] for i in range(3)]
        o.scale = (o.scale.x * f[0], o.scale.y * f[1], o.scale.z * f[2])
        bpy.context.view_layer.update()
        lo2, hi2 = bbox([o])
        base2 = V(((lo2.x + hi2.x) / 2, (lo2.y + hi2.y) / 2, lo2.z))
        deplacer_monde(o, base - base2)     # même emplacement, posé au même niveau
        bpy.context.view_layer.update()
        n += 1
    print("ECHELLES_OK corriges=%d" % n)
