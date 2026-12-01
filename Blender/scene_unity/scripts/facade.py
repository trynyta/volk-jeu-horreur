"""Phase façade : moins de fenêtres sur la face avant (rebouchées par un vrai mur), rives et bandeaux de toit,
gouttière cassée, cheminée en briques. Inspiration : maisons de Resident Evil 7 et Visage (façade sombre, peu d'ouvertures).
"""
import math, random
import bmesh
from commun import *
import materiaux

rnd = random.Random(13)
# fenêtres de la face avant (y ≈ 7) à reboucher : centres (x, z) des vitres
A_REBOUCHER = [(-6.0, 4.55), (6.0, 4.55), (6.0, 7.55)]
MUR_Y0, MUR_Y1 = 6.85, 7.15


def boite_bm(bm, lo, hi):
    res = bmesh.ops.create_cube(bm, size=1.0)
    c, s = (lo + hi) / 2, hi - lo
    bmesh.ops.transform(bm, matrix=mathutils.Matrix.Translation(c) @ mathutils.Matrix.Diagonal((*s, 1)), verts=res["verts"])


def reboucher(plan, racine):
    mur_ext = bpy.data.materials.get("BO_MurExt")
    n = 0
    for o in list(bpy.data.objects):
        if o.type != "MESH" or not o.get("unity_path", "").startswith("Maison_Structure"):
            continue
        if not any(s.material and s.material.name.startswith(("Verre", "V_verre", "BO_Vitre")) for s in o.material_slots):
            continue
        lo, hi = bbox([o])
        c = (lo + hi) / 2
        if hi.y < 6.8 or not any(abs(c.x - x) < 0.3 and abs(c.z - z) < 0.3 for x, z in A_REBOUCHER):
            continue
        bm = bmesh.new()
        boite_bm(bm, V((lo.x - 0.01, MUR_Y0, lo.z - 0.01)), V((hi.x + 0.01, MUR_Y1, hi.z + 0.01)))
        me = bpy.data.meshes.new("Mur_Rebouche")
        bm.to_mesh(me)
        bm.free()
        me.materials.append(mur_ext)            # retraité face par face : façade dehors, papier peint dedans
        m = bpy.data.objects.new(f"Mur_Rebouche_{n}", me)
        racine.users_collection[0].objects.link(m)
        m.parent = racine
        materiaux.traiter_objet(m, plan)
        m["collision"] = "boite"
        supprimer([o])                          # la vitre disparaît (Unity la désactive)
        n += 1
    return n


def toiture(racine):
    toit = obj("Toit")
    lo, hi = bbox(desc(toit))
    bois, rouille, bm_b, bm_r = materiaux.materiau("bois_sombre"), materiaux.materiau("rouille"), bmesh.new(), bmesh.new()
    ze = lo.z + 0.02                             # bas des pans (égout)
    for s in (-1, 1):
        y = hi.y if s > 0 else lo.y
        boite_bm(bm_b, V((lo.x, y - 0.03, ze - 0.12)), V((hi.x, y + 0.03, ze + 0.12)))      # planche de rive
        # gouttière : une demi-section en U, un morceau décroché qui pend côté avant
        x0 = lo.x
        while x0 < hi.x - 0.1:
            x1 = min(hi.x, x0 + 3.0)
            pend = s > 0 and 2.0 < x0 < 6.0
            bm = bmesh.new()
            boite_bm(bm, V((x0, -0.07, -0.07)), V((x1 - 0.05, 0.07, -0.05)))
            boite_bm(bm, V((x0, 0.05, -0.07)), V((x1 - 0.05, 0.07, 0.04)))
            boite_bm(bm, V((x0, -0.07, -0.07)), V((x1 - 0.05, -0.05, 0.02)))
            m = mathutils.Matrix.Translation(V((0, y + s * 0.1, ze - 0.08)))
            if pend:
                m = m @ mathutils.Matrix.Translation(V((x0, 0, 0))) @ mathutils.Matrix.Rotation(math.radians(-28), 4, "Y") @ mathutils.Matrix.Translation(V((-x0, 0, 0)))
            bmesh.ops.transform(bm, matrix=m, verts=bm.verts)
            me = bpy.data.meshes.new("t"); bm.to_mesh(me); bm.free(); bm_r.from_mesh(me); bpy.data.meshes.remove(me)
            x0 = x1
    # descente d'eau sur l'angle avant gauche
    boite_bm(bm_r, V((lo.x + 0.15, hi.y + 0.03, 0.0)), V((lo.x + 0.25, hi.y + 0.13, ze - 0.1)))
    for nom, bm, mat in (("Toit_Rives", bm_b, bois), ("Toit_Gouttieres", bm_r, rouille)):
        o = mesh_obj(nom, bm, racine, mat)
        uv_monde(o, 1.5)
        o["collision"] = "aucune"
    # cheminée en briques qui traverse le pan arrière
    bm = bmesh.new()
    boite_bm(bm, V((-5.2, 1.4, lo.z + 0.5)), V((-4.3, 2.1, hi.z + 1.3)))
    boite_bm(bm, V((-5.3, 1.3, hi.z + 1.15)), V((-4.2, 2.2, hi.z + 1.3)))      # couronnement
    o = mesh_obj("Cheminee", bm, racine, materiaux.materiau("brique"))
    uv_monde(o, 2.0)
    o["collision"] = "aucune"


def run():
    plan = bpy.app.driver_namespace.get("plan_pieces")
    racine = empty("Facade_Refonte")
    n = reboucher(plan, racine)
    toiture(racine)
    print("FACADE_OK fenetres_rebouchees=%d" % n)
