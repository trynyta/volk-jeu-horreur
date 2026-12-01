"""Audit de la scène refaite : liste tout ce qui cloche (rien n'est modifié).
blender -b maison_refonte.blend --python audit.py
- végétation dans la maison
- objets encore en matériau de blockout / sans matériau / matériau par défaut
- objets « non modélisés » : primitives de quelques faces
- UV étirées ou nulles sur les murs (textures « buggées »)
- faces doublées au même endroit (z-fighting)
"""
import sys, os, collections
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from commun import *
import bmesh

DEDANS = lambda c: abs(c.x) < 10.2 and abs(c.y) < 7.2 and c.z > -3.2
rapport = collections.defaultdict(list)
vis = [o for o in bpy.context.scene.objects if o.type == "MESH" and o.visible_get() and not o.hide_render
       and not o.get("modele_source") and not o.get("controle_seulement")]

for o in vis:
    lo, hi = bbox([o])
    c = (lo + hi) / 2
    nom = o.name
    mats = [s.material.name if s.material else None for s in o.material_slots]
    up = o.get("unity_path", "")
    # 1) végétation dans la maison
    veg = o.data.name.startswith(("I_", "V_")) or nom.startswith(("Herbe_", "Arbre", "Foret", "Buisson", "Haie")) or "Arbre" in o.data.name
    if veg and DEDANS(c):
        rapport["vegetation_dans_maison"].append((nom, up, tuple(round(v, 1) for v in c)))
    # 2) matériaux
    if not mats or None in mats:
        rapport["sans_materiau"].append((nom, up))
    for m in mats:
        if m and (m.startswith("BO_") or m in ("Material", "Default-Material", "Lit") or m.startswith("Material.")):
            rapport["materiau_blockout"].append((nom, up, m))
            break
    # 3) primitives non modélisées (petit nombre de faces, objet visible de taille notable)
    d = hi - lo
    if len(o.data.polygons) <= 12 and d.x * d.y * d.z > 0.004 and not o.get("collision") == "sol" \
            and not up.startswith("Maison_Structure") and not nom.startswith(("Salissure", "Trou", "Mur_Rebouche", "Soubassement", "Brume")):
        rapport["primitive"].append((nom, up, len(o.data.polygons), tuple(round(v, 2) for v in d), mats[:1]))

# 4) UV des murs : étirement (rapport aire UV / aire monde très différent de la normale de l'objet) et UV nulles
for o in vis:
    if not o.get("unity_path", "").startswith("Maison_Structure") or not o.data.uv_layers:
        continue
    me = o.data
    uv = me.uv_layers.active.data
    s3 = o.matrix_world.to_3x3()
    ratios = []
    for p in me.polygons:
        w = [o.matrix_world @ me.vertices[v].co for v in p.vertices]
        aire = sum(((w[i] - w[0]).cross(w[i + 1] - w[0])).length / 2 for i in range(1, len(w) - 1))
        if aire < 0.01:
            continue
        pts = [uv[i].uv for i in p.loop_indices]
        a = 0.0
        for i in range(1, len(pts) - 1):
            a += abs((pts[i] - pts[0]).cross(pts[i + 1] - pts[0])) / 2
        ratios.append((a / aire, p.index))
    if not ratios:
        continue
    med = sorted(r for r, _ in ratios)[len(ratios) // 2]
    mauvais = [i for r, i in ratios if med > 0 and (r < med * 0.25 or r > med * 4)]
    nuls = [i for r, i in ratios if r < 1e-6]
    if len(mauvais) + len(nuls) > 0:
        rapport["uv_etirees"].append((o.name, o["unity_path"], len(mauvais), len(nuls), len(ratios)))

# 5) faces doublées (même centre, même normale) dans la structure : clignotement
cle = collections.defaultdict(list)
for o in vis:
    if not o.get("unity_path", "").startswith("Maison_Structure") and not o.name.startswith(("Mur_Rebouche", "Plinthe")):
        continue
    mw = o.matrix_world
    n3 = mw.to_3x3()
    for p in o.data.polygons:
        if p.area < 0.05:
            continue
        cc = mw @ p.center
        nn = (n3 @ p.normal).normalized()
        cle[(round(cc.x, 2), round(cc.y, 2), round(cc.z, 2), round(nn.x, 1), round(nn.y, 1), round(nn.z, 1))].append(o.name)
for k, v in cle.items():
    if len(set(v)) > 1:
        rapport["faces_doublees"].append((k[:3], sorted(set(v))))

for k, v in rapport.items():
    print("== %s : %d" % (k, len(v)))
    for x in v[:400]:
        print("   ", x)
print("AUDIT_FIN")
