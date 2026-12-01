"""Phase éclairage (rendus de contrôle dans Blender) : nuit, lune froide, brume, lampes chaudes et faibles.
Les lumières créées ici portent « controle_seulement » : le jeu garde ses propres lumières (scripts Unity).
"""
import math
from commun import *


def lampe(nom, loc, puissance, couleur=(1.0, 0.62, 0.32), rayon=0.04, type_="POINT"):
    l = bpy.data.lights.new(nom, type_)
    l.energy = puissance
    l.color = couleur
    l.shadow_soft_size = rayon
    o = bpy.data.objects.new(nom, l)
    collection("Eclairage_Controle").objects.link(o)
    o.location = V(loc)
    o["controle_seulement"] = True
    return o


def run():
    sc = bpy.context.scene
    w = sc.world or bpy.data.worlds.new("Nuit")
    sc.world = w
    w.use_nodes = True
    nt = w.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputWorld")
    bg = nt.nodes.new("ShaderNodeBackground")
    bg.inputs["Color"].default_value = (0.02, 0.03, 0.06, 1)   # ciel de nuit, bleu très sombre
    bg.inputs["Strength"].default_value = 1.0
    nt.links.new(bg.outputs[0], out.inputs["Surface"])
    # Brume nocturne dans un volume fini : une brume « monde » infinie arrêterait la lumière de la lune
    me = bpy.data.meshes.new("Brume_Controle")
    import bmesh
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bm.to_mesh(me)
    bm.free()
    brume = bpy.data.objects.new("Brume_Controle", me)
    collection("Eclairage_Controle").objects.link(brume)
    brume.scale = (120, 120, 34)
    brume.location = (0, 0, 13)
    brume["controle_seulement"] = True
    mb = bpy.data.materials.new("Brume_Controle")
    mb.use_nodes = True
    mnt = mb.node_tree
    mnt.nodes.remove(mnt.nodes["Principled BSDF"])
    vol = mnt.nodes.new("ShaderNodeVolumePrincipled")
    vol.inputs["Density"].default_value = 0.012
    vol.inputs["Anisotropy"].default_value = 0.35
    vol.inputs["Color"].default_value = (0.55, 0.62, 0.75, 1)
    mnt.links.new(vol.outputs[0], mnt.nodes["Material Output"].inputs["Volume"])
    me.materials.append(mb)

    # Lune : lumière froide rasante
    lune = lampe("Lune_Controle", (0, 0, 30), 1.6, (0.55, 0.66, 1.0), 0, "SUN")
    lune.data.angle = math.radians(1.5)
    lune.rotation_euler = (math.radians(62), 0, math.radians(155))   # éclaire la façade avant (+Y)

    # Lampes de la maison : une par objet « Lumieres » (ampoules, appliques), chaudes et faibles
    n = 0
    for zn in ("Zone_Entree", "Zone_Salon", "Zone_Cuisine", "Zone_SalleAManger", "Zone_Etage1", "Zone_Etage2", "Zone_SousSol", "Zone_Jardin"):
        z = obj(zn)
        if not z:
            continue
        for g in z.children:
            if nom_unity(g) != "Lumieres":
                continue
            for m in desc(g):
                if m.type != "MESH":
                    continue
                lo, hi = bbox([m])
                c = (lo + hi) / 2
                lampe(f"Lampe_{n:02d}", (c.x, c.y, lo.z - 0.06), 45.0 if zn != "Zone_SousSol" else 30.0)
                n += 1
    # Lampadaires et lanternes du jardin : flamme / ampoule chaude, faible
    for o in bpy.data.objects:
        nu = o.get("unity_path", "")
        if o.type == "MESH" and ("Lamppost" in nu or "Lanterne" in nu) and any(
                s.material and s.material.name.startswith(("Verre", "V_verre")) for s in o.material_slots):
            lo, hi = bbox([o])
            c = (lo + hi) / 2
            lampe(f"Lampe_Jardin_{n:02d}", c, 60.0, (1.0, 0.55, 0.25), 0.08)
            n += 1
    print("ECLAIRAGE_OK lampes=%d" % n)
