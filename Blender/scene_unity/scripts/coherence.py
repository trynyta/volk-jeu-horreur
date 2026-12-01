"""Phase cohérence : contrôle géométrique de tout ce qui a été posé (triangles réels, pas des boîtes).
- un objet qui traverse un mur, un meuble d'origine, une cachette ou un objet déjà validé est retiré
- un objet au sol qui flotte est posé, un objet enfoncé est remonté
Les éléments plaqués au mur exprès (cadres, papier peint arraché, toiles, planches de fenêtre) ne sont pas testés.
"""
import bmesh
from mathutils.bvhtree import BVHTree
from commun import *
import habillage

MURAUX = {n for liste in list(habillage.CATALOGUE.values()) + list(habillage.EXTRA.values()) for n, mo, _ in liste if mo.startswith("mural")}
MURAUX |= {"Toile_Araignee", "Papier_Peint_Lambeaux", "Griffures_Mur", "Fenetre_Condamnee", "Dessins_Mur"}


def bvh(objs):
    bm = bmesh.new()
    dg = bpy.context.evaluated_depsgraph_get()
    for o in objs:
        if o.type != "MESH":
            continue
        me = o.evaluated_get(dg).to_mesh()
        tmp = bmesh.new()
        tmp.from_mesh(me)
        tmp.transform(o.matrix_world)
        m2 = bpy.data.meshes.new("tmp")
        tmp.to_mesh(m2)
        tmp.free()
        bm.from_mesh(m2)
        bpy.data.meshes.remove(m2)
        o.evaluated_get(dg).to_mesh_clear()
    arbre = BVHTree.FromBMesh(bm) if len(bm.faces) else None
    bm.free()
    return arbre


def chevauche(a, b, seuil=6):
    return a is not None and b is not None and len(a.overlap(b)) > seuil


def run():
    sc = bpy.context.scene
    poses = [o for o in bpy.data.objects if o.type == "MESH" and o.get("prop") and not o.get("modele_source")
             and o["prop"] not in MURAUX and not any(o.name.startswith(m) for m in MURAUX)]
    poses.sort(key=lambda o: -(lambda d: d.x * d.y * d.z)(bbox([o])[1] - bbox([o])[0]))
    structure = bvh([o for o in desc(obj("Maison_Structure")) if o.type == "MESH" and not o.get("unity_path", "").endswith(("Sol", "Dalle"))
                     and "/Sol/" not in o.get("unity_path", "")])
    fixes = []
    for zn in ("Zone_Entree", "Zone_Salon", "Zone_Cuisine", "Zone_SalleAManger", "Zone_Etage1", "Zone_Etage2", "Zone_SousSol"):
        for g in obj(zn).children:
            if nom_unity(g) in ("Mobilier", "Cachettes"):
                fixes += [x for x in desc(g) if x.type == "MESH" and not nom_unity(x).startswith(("Miroir", "PH_Fenetre"))]
    originaux = bvh(fixes)
    # passages à garder libres : escaliers (+ 1 m autour pour les paliers) et points d'apparition des objets du jeu
    libres = []
    for g in [x for x in bpy.data.objects if x.type == "EMPTY" and x.get("unity_path", "").startswith("Maison_Structure/Escaliers/")]:
        el, eh = bbox(desc(g))
        if el:
            libres.append((el - V((1.0, 1.0, 0.1)), eh + V((1.0, 1.0, 2.2))))
    for sp in bpy.data.objects:
        if "/PointsApparition/" in sp.get("unity_path", "") and sp.type == "EMPTY" and not sp.children:
            q = sp.matrix_world.translation
            libres.append((q - V((0.45, 0.45, 0.05)), q + V((0.45, 0.45, 1.0))))
    # devant chaque porte : passage de 1,4 m des deux côtés, sur la largeur du battant
    portes = []
    for bat in bpy.data.objects:
        if bat.type == "MESH" and bat.get("unity_path", "").endswith("/Charniere/Battant") and "/Portes/" in bat["unity_path"]:
            bl, bh = bbox([bat])
            mince_x = (bh.x - bl.x) < (bh.y - bl.y)
            m = V((1.4, 0.15, 0)) if mince_x else V((0.15, 1.4, 0))
            portes.append((bl - m - V((0, 0, 0.05)), bh + m + V((0, 0, -0.2))))
    libres += portes
    # décor du jardin (clôture du potager, pierres...) qui condamne l'accès à une porte : retiré
    for o in list(bpy.data.objects):
        up = o.get("unity_path", "")
        if o.type != "MESH" or not up.startswith("Zone_Jardin/Environnement/") or "/Abri/" in up or "/Portails/" in up:
            continue
        lo, hi = bbox([o])
        if any(not (hi.x < a.x or lo.x > b_.x or hi.y < a.y or lo.y > b_.y or hi.z < a.z or lo.z > b_.z) for a, b_ in portes):
            print("PASSAGE_PORTE retire", up)
            bpy.data.objects.remove(o, do_unlink=True)
    retires, poses_ok, deplaces, degages = 0, [], 0, 0
    for o in poses:
        lo, hi = bbox([o])
        if any(not (hi.x < a.x or lo.x > b_.x or hi.y < a.y or lo.y > b_.y or hi.z < a.z or lo.z > b_.z) for a, b_ in libres):
            bpy.data.objects.remove(o, do_unlink=True)
            degages += 1
            continue
        b = bvh([o])
        voisins = [(q, bq) for q, bq, lq, hq in poses_ok
                   if not (hq.x < lo.x or lq.x > hi.x or hq.y < lo.y or lq.y > hi.y or hq.z < lo.z or lq.z > hi.z)]
        if chevauche(b, structure) or chevauche(b, originaux) or any(chevauche(b, bq, 3) for q, bq in voisins):
            bpy.data.objects.remove(o, do_unlink=True)
            retires += 1
            continue
        # appui au sol : sauf objets posés sur un meuble (ils sont déjà sur leur surface)
        if o["prop"] not in habillage.DESSUS:
            dg = bpy.context.evaluated_depsgraph_get()
            c = V(((lo.x + hi.x) / 2, (lo.y + hi.y) / 2, lo.z + 0.05))
            o.hide_set(True) if False else None
            hit, loc, nor, _, ob, _ = sc.ray_cast(dg, c, V((0, 0, -1)), distance=2.0)
            # le rayon part de l'objet lui-même : on ignore ses propres faces
            while hit and ob == o:
                hit, loc, nor, _, ob, _ = sc.ray_cast(dg, loc - V((0, 0, 0.002)), V((0, 0, -1)), distance=2.0)
            if hit:
                ecart = lo.z - loc.z
                if abs(ecart) > 0.015:
                    deplacer_monde(o, V((0, 0, -ecart)))
                    bpy.context.view_layer.update()
                    deplaces += 1
        lo, hi = bbox([o])
        poses_ok.append((o, bvh([o]), lo, hi))
    print("COHERENCE_OK testes=%d retires=%d recales=%d passages_degages=%d" % (len(poses), retires, deplaces, degages))
    originaux_dans_murs(structure)


def originaux_dans_murs(structure):
    """Meubles d'origine (agrandis à leur taille réelle) qui entrent dans un mur : on les décale du minimum nécessaire."""
    pas = [V((dx, dy, 0)) * k for k in (0.04, 0.08, 0.12, 0.18, 0.25, 0.35) for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1))]
    corriges, bloques = 0, []
    for zn in ("Zone_Entree", "Zone_Salon", "Zone_Cuisine", "Zone_SalleAManger", "Zone_Etage1", "Zone_Etage2", "Zone_SousSol"):
        for g in obj(zn).children:
            if nom_unity(g) != "Mobilier":
                continue
            import pieces
            meubles = []
            for m in g.children:   # les groupes « Cuisine », « Chambre1 »... contiennent les meubles de la pièce
                meubles += list(m.children) if nom_unity(m) in pieces.TYPES else [m]
            for meuble in meubles:
                corps = [x for x in desc(meuble) if x.type == "MESH"]
                if not corps or nom_unity(meuble).startswith(("Miroir", "PH_Fenetre", "Modele_PH_Tableau")):
                    continue
                if not chevauche(bvh(corps), structure):
                    continue
                for d in pas:
                    deplacer_monde(meuble, d)
                    bpy.context.view_layer.update()
                    if not chevauche(bvh(corps), structure):
                        corriges += 1
                        break
                    deplacer_monde(meuble, -d)
                else:
                    bloques.append(nom_unity(meuble))
                bpy.context.view_layer.update()
    print("ORIGINAUX_OK decales=%d dans_le_mur_restants=%s" % (corriges, bloques[:8]))
