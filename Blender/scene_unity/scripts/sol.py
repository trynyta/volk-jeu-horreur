"""Phase sol : un seul terrain de jardin avec une texture unique cuite (4096², ~1 cm/px), sans répétition visible.
Mélange de 3 textures Poly Haven selon un bruit large ; le relief fin reste une carte répétée (texture transform glTF).
"""
import os
import bmesh
from commun import *
import jardin

N = jardin.NOUVEAU
RES = 4096
CUIT = os.path.join(SCENE_DIR, "textures_cuites")


def tex(nt, aid, carte, echelle, x, y, couleur=True):
    pos = nt.nodes.new("ShaderNodeNewGeometry")
    sep = nt.nodes.new("ShaderNodeVectorMath")
    sep.operation = "SCALE"
    sep.inputs["Scale"].default_value = 1.0 / echelle
    nt.links.new(pos.outputs["Position"], sep.inputs[0])
    t = nt.nodes.new("ShaderNodeTexImage")
    t.image = bpy.data.images.load(os.path.join(PH, "textures", aid, f"{aid}_{carte}.jpg"), check_existing=True)
    t.image.colorspace_settings.name = "sRGB" if couleur else "Non-Color"
    nt.links.new(sep.outputs["Vector"], t.inputs["Vector"])
    t.location = (x, y)
    return t


def bruit(nt, echelle, detail=4):
    n = nt.nodes.new("ShaderNodeTexNoise")
    n.inputs["Scale"].default_value = echelle
    n.inputs["Detail"].default_value = detail
    geo = nt.nodes.new("ShaderNodeNewGeometry")
    nt.links.new(geo.outputs["Position"], n.inputs["Vector"])
    r = nt.nodes.new("ShaderNodeValToRGB")
    r.color_ramp.elements[0].position = 0.42
    r.color_ramp.elements[1].position = 0.58
    nt.links.new(n.outputs["Fac"], r.inputs["Fac"])
    return r


def run():
    terrain = obj("Terrain")
    parts = [o for o in desc(terrain)[1:] if o.type == "MESH"]
    bm = bmesh.new()
    for o in parts:
        tmp = o.data.copy()
        tmp.transform(o.matrix_world)
        bm.from_mesh(tmp)
        bpy.data.meshes.remove(tmp)
    supprimer(parts)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.01)
    for ancien in list(bm.loops.layers.uv.values()):      # un seul jeu d'UV (sinon cuisson et matériau lisent le mauvais)
        bm.loops.layers.uv.remove(ancien)
    for attr in list(bm.loops.layers.float_vector.values()) if hasattr(bm.loops.layers, "float_vector") else []:
        bm.loops.layers.float_vector.remove(attr)
    uv = bm.loops.layers.uv.new("UVMap")
    for f in bm.faces:
        for l in f.loops:
            l[uv].uv = ((l.vert.co.x + N) / (2 * N), (l.vert.co.y + N) / (2 * N))
    sol = mesh_obj("Sol_Jardin", bm, terrain)
    sol["collision"] = "sol"      # l'ancien sol du blockout est désactivé dans Unity : celui-ci porte la collision

    os.makedirs(CUIT, exist_ok=True)
    chemin = os.path.join(CUIT, "Sol_Jardin_Base.png")
    if not os.path.exists(chemin):
        # matériau de cuisson : mélange par bruit large, sortie en émission
        mb = bpy.data.materials.new("cuisson_sol")
        mb.use_nodes = True
        nt = mb.node_tree
        nt.nodes.clear()
        out = nt.nodes.new("ShaderNodeOutputMaterial")
        em = nt.nodes.new("ShaderNodeEmission")
        a = tex(nt, "forest_leaves_02", "diff", 4.0, -900, 300)
        b = tex(nt, "brown_mud_leaves_01", "diff", 3.0, -900, 0)
        c = tex(nt, "leaves_forest_ground", "diff", 3.5, -900, -300)
        m1 = nt.nodes.new("ShaderNodeMix"); m1.data_type = "RGBA"
        m2 = nt.nodes.new("ShaderNodeMix"); m2.data_type = "RGBA"
        nt.links.new(bruit(nt, 0.09).outputs["Color"], m1.inputs["Factor"])
        nt.links.new(a.outputs["Color"], m1.inputs["A"]); nt.links.new(b.outputs["Color"], m1.inputs["B"])
        nt.links.new(bruit(nt, 0.05, 2).outputs["Color"], m2.inputs["Factor"])
        nt.links.new(m1.outputs["Result"], m2.inputs["A"]); nt.links.new(c.outputs["Color"], m2.inputs["B"])
        # légère baisse de saturation : le jardin est mort, la nuit est froide
        hsv = nt.nodes.new("ShaderNodeHueSaturation")
        hsv.inputs["Saturation"].default_value = 0.75
        hsv.inputs["Value"].default_value = 0.9
        nt.links.new(m2.outputs["Result"], hsv.inputs["Color"])
        nt.links.new(hsv.outputs["Color"], em.inputs["Color"])
        nt.links.new(em.outputs[0], out.inputs["Surface"])
        img = bpy.data.images.new("Sol_Jardin_Base", RES, RES)
        cible = nt.nodes.new("ShaderNodeTexImage")
        cible.image = img
        nt.nodes.active = cible
        sol.data.materials.append(mb)
        sc = bpy.context.scene
        moteur = sc.render.engine
        sc.render.engine = "CYCLES"
        sc.cycles.samples = 4
        prefs = bpy.context.preferences.addons["cycles"].preferences
        for t in ("OPTIX", "CUDA"):
            try:
                prefs.compute_device_type = t; prefs.get_devices()
                for d in prefs.devices: d.use = True
                sc.cycles.device = "GPU"; break
            except Exception:
                pass
        bpy.ops.object.select_all(action="DESELECT")
        sol.select_set(True)
        bpy.context.view_layer.objects.active = sol
        bpy.ops.object.bake(type="EMIT", margin=4)
        img.filepath_raw = chemin
        img.file_format = "PNG"
        img.save()
        sc.render.engine = moteur
        sol.data.materials.clear()
    # matériau final (compatible glTF) : couleur unique + relief répété
    m = bpy.data.materials.new("V_sol_jardin_unique")
    m.use_nodes = True
    nt = m.node_tree
    b = nt.nodes["Principled BSDF"]
    t = nt.nodes.new("ShaderNodeTexImage")
    t.image = bpy.data.images.load(chemin, check_existing=True)
    nt.links.new(t.outputs["Color"], b.inputs["Base Color"])
    b.inputs["Roughness"].default_value = 0.92
    uvn = nt.nodes.new("ShaderNodeUVMap")
    mp = nt.nodes.new("ShaderNodeMapping")
    mp.inputs["Scale"].default_value = (2 * N / 4.0, 2 * N / 4.0, 1)
    nt.links.new(uvn.outputs["UV"], mp.inputs["Vector"])
    tn = nt.nodes.new("ShaderNodeTexImage")
    tn.image = bpy.data.images.load(os.path.join(PH, "textures", "forest_leaves_02", "forest_leaves_02_nor.jpg"), check_existing=True)
    tn.image.colorspace_settings.name = "Non-Color"
    nt.links.new(mp.outputs["Vector"], tn.inputs["Vector"])
    nm = nt.nodes.new("ShaderNodeNormalMap")
    nt.links.new(tn.outputs["Color"], nm.inputs["Color"])
    nt.links.new(nm.outputs["Normal"], b.inputs["Normal"])
    sol.data.materials.append(m)
    print("SOL_OK")
