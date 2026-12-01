"""Construit ../bibliotheque.blend : modèles prêts à placer (légers, compatibles glTF / Unity).
blender -b --factory-startup --python bibliotheque.py
- Imposteurs de sapins / pins (3 plans croisés + texture rendue depuis le modèle Poly Haven)
- Modèles Poly Haven pleins simplifiés (souches, rochers, racines, tronc mort, branches)
- Plantes Poly Haven gardées telles quelles (herbes, orties, fougères, buissons)
- Props du projet (FBX exportés dans Unity) avec leurs textures rebranchées
"""
import bpy, bmesh, glob, math, os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from commun import *

MODELES = os.path.join(PH, "modeles")
IMPOST = os.path.join(SCENE_DIR, "imposteurs")
PROPS = os.path.normpath(os.path.join(BLENDER_DIR, "..", "My project", "Assets", "Props"))
os.makedirs(IMPOST, exist_ok=True)
sc = bpy.context.scene


def vider():
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    bpy.ops.outliner.orphans_purge(do_recursive=True)   # les arbres sources pèsent des millions de triangles


def gpu():
    prefs = bpy.context.preferences.addons["cycles"].preferences
    for t in ("OPTIX", "CUDA"):
        try:
            prefs.compute_device_type = t
            prefs.get_devices()
            for d in prefs.devices:
                d.use = True
            sc.cycles.device = "GPU"
            return
        except Exception:
            pass


def importer_gltf(aid):
    f = glob.glob(os.path.join(MODELES, aid, "*.gltf"))[0]
    avant = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=f)
    return [o for o in bpy.data.objects if o not in avant]


def fusionner(objs, nom):
    meshes = [o for o in objs if o.type == "MESH"]
    for o in objs:
        if o.type != "MESH":
            o.name = "_tmp"
    bpy.ops.object.select_all(action="DESELECT")
    for o in meshes:
        o.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    # transformations appliquées (y compris celles des parents glTF)
    for o in meshes:
        mw = o.matrix_world.copy()
        o.parent = None
        o.matrix_world = mw
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    if len(meshes) > 1:
        bpy.ops.object.join()
    o = bpy.context.view_layer.objects.active
    o.name = o.data.name = nom
    supprimer([x for x in bpy.data.objects if x.name.startswith("_tmp")])
    # origine au pied, centrée
    lo, hi = bbox([o])
    pied = V(((lo.x + hi.x) / 2, (lo.y + hi.y) / 2, lo.z))
    o.data.transform(mathutils.Matrix.Translation(-(o.matrix_world.inverted() @ pied)))
    o.location = (0, 0, 0)
    return o


def simplifier(o, cible):
    tris = sum(len(p.vertices) - 2 for p in o.data.polygons)
    if tris <= cible:
        return
    m = o.modifiers.new("dec", "DECIMATE")
    m.ratio = cible / tris
    bpy.context.view_layer.objects.active = o
    bpy.ops.object.modifier_apply(modifier="dec")


def mat_alpha(nom, image):
    m = bpy.data.materials.new(nom)
    m.use_nodes = True
    nt = m.node_tree
    b = nt.nodes["Principled BSDF"]
    t = nt.nodes.new("ShaderNodeTexImage")
    t.image = image
    nt.links.new(t.outputs["Color"], b.inputs["Base Color"])
    seuil = nt.nodes.new("ShaderNodeMath")
    seuil.operation = "GREATER_THAN"   # export glTF en alphaMode MASK (découpe nette)
    seuil.inputs[1].default_value = 0.5
    nt.links.new(t.outputs["Alpha"], seuil.inputs[0])
    nt.links.new(seuil.outputs[0], b.inputs["Alpha"])
    b.inputs["Roughness"].default_value = 0.9
    return m


def imposteurs_modele(aid, angles=(0.0, 2.1, 4.2), res=1024):
    """Chaque objet du fichier est un arbre : on les photographie un par un, sous 3 angles.
    Retourne [(chemins, hauteur, largeur)] par arbre."""
    objs = importer_gltf(aid)
    arbres = [o for o in objs if o.type == "MESH"]
    for o in arbres:
        mw = o.matrix_world.copy()
        o.parent = None
        o.matrix_world = mw
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    sc.collection.objects.link(cam)
    cam.data.type = "ORTHO"
    sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN"))
    sc.collection.objects.link(sun)
    sun.data.energy = 3.0
    sun.rotation_euler = (math.radians(55), 0, math.radians(-30))
    if not sc.world:
        sc.world = bpy.data.worlds.new("w")
    sc.world.use_nodes = True
    sc.world.node_tree.nodes["Background"].inputs["Strength"].default_value = 0.6
    sc.render.engine = "CYCLES"
    gpu()
    sc.cycles.samples = 64
    sc.render.film_transparent = True
    sc.render.image_settings.color_mode = "RGBA"
    sc.camera = cam
    res_arbres = []
    for i, arbre in enumerate(arbres):
        for o in arbres:
            o.hide_render = o is not arbre
        lo, hi = bbox([arbre])
        pied = V(((lo.x + hi.x) / 2, (lo.y + hi.y) / 2, lo.z))
        chemins = []
        larg = 0.0
        for k, ang in enumerate(angles):
            # rotation autour du pied de l'arbre
            arbre.matrix_world = (mathutils.Matrix.Translation(pied) @ mathutils.Matrix.Rotation(ang, 4, "Z")
                                  @ mathutils.Matrix.Translation(-pied)) @ arbre.matrix_world
            bpy.context.view_layer.update()
            lo2, hi2 = bbox([arbre])
            h, w = hi2.z - lo2.z, hi2.x - lo2.x
            larg = max(larg, w)
            cam.data.ortho_scale = max(h, w) * 1.02
            cam.location = ((lo2.x + hi2.x) / 2, pied.y - 60, (lo2.z + hi2.z) / 2)
            cam.rotation_euler = (math.radians(90), 0, 0)
            sc.render.resolution_x = max(64, int(res * w / h)) if w < h else res
            sc.render.resolution_y = res if w < h else max(64, int(res * h / w))
            ch = os.path.join(IMPOST, f"{aid}_{i}_{k}.png")
            sc.render.filepath = ch
            if not os.path.exists(ch):
                bpy.ops.render.render(write_still=True)
            chemins.append((ch, h, w))
            arbre.matrix_world = (mathutils.Matrix.Translation(pied) @ mathutils.Matrix.Rotation(-ang, 4, "Z")
                                  @ mathutils.Matrix.Translation(-pied)) @ arbre.matrix_world
        res_arbres.append(chemins)
    supprimer(objs + [cam, sun])                       # pas vider() : garder les cartes déjà créées
    bpy.ops.outliner.orphans_purge(do_recursive=True)
    return res_arbres


def carte_croisee(nom, vues):
    """3 plans croisés à 60°, chacun avec une vue différente de l'arbre. vues = [(image, hauteur, largeur)]"""
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new()
    me = bpy.data.meshes.new(nom)
    o = bpy.data.objects.new(nom, me)
    sc.collection.objects.link(o)
    for i, (chemin, h, w) in enumerate(vues):
        a = math.radians(60 * i)
        w = max(w, 0.1) * 1.02
        h = h * 1.02 if w < h else h
        dx, dy = math.cos(a) * w / 2, math.sin(a) * w / 2
        vs = [bm.verts.new(p) for p in ((-dx, -dy, 0), (dx, dy, 0), (dx, dy, h), (-dx, -dy, h))]
        f = bm.faces.new(vs)
        f.material_index = i
        for l, (u, v) in zip(f.loops, ((0, 0), (1, 0), (1, 1), (0, 1))):
            l[uv].uv = (u, v)
        img = bpy.data.images.load(chemin, check_existing=True)
        me.materials.append(mat_alpha(f"{nom}_{i}", img))
    bm.to_mesh(me)
    bm.free()
    return o


def prop_fbx(cat, nom):
    f = os.path.join(PROPS, cat, nom, nom + ".fbx")
    avant = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=f)
    objs = [o for o in bpy.data.objects if o not in avant]
    o = fusionner(objs, "P_" + nom)
    base = os.path.join(PROPS, cat, nom, nom)
    m = bpy.data.materials.new("P_" + nom)
    m.use_nodes = True
    nt = m.node_tree
    b = nt.nodes["Principled BSDF"]
    if os.path.exists(base + "_BaseMap.png"):
        t = nt.nodes.new("ShaderNodeTexImage")
        t.image = bpy.data.images.load(base + "_BaseMap.png")
        nt.links.new(t.outputs["Color"], b.inputs["Base Color"])
    if os.path.exists(base + "_Normal.png"):
        t = nt.nodes.new("ShaderNodeTexImage")
        t.image = bpy.data.images.load(base + "_Normal.png")
        t.image.colorspace_settings.name = "Non-Color"
        nm = nt.nodes.new("ShaderNodeNormalMap")
        nt.links.new(t.outputs["Color"], nm.inputs["Color"])
        nt.links.new(nm.outputs["Normal"], b.inputs["Normal"])
    ms = base + "_MetallicSmooth.png"
    if os.path.exists(ms):
        # Unity : R = métal, A = lissé  ->  carte de rugosité (1 - A) pour glTF
        # cache hors du projet Unity (sinon Unity importerait ces fichiers)
        rough = os.path.join(SCENE_DIR, "cache_rough", cat, nom, nom + "_Rough_gltf.png")
        os.makedirs(os.path.dirname(rough), exist_ok=True)
        if not os.path.exists(rough):
            im = bpy.data.images.load(ms)
            px = np.array(im.pixels[:], dtype=np.float32).reshape(-1, 4)
            r = 1.0 - px[:, 3]
            out = np.stack([r, r, r, np.ones_like(r)], 1)
            ri = bpy.data.images.new("r", im.size[0], im.size[1])
            ri.pixels = out.ravel()
            ri.filepath_raw = rough
            ri.file_format = "PNG"
            ri.save()
        t = nt.nodes.new("ShaderNodeTexImage")
        t.image = bpy.data.images.load(rough)
        t.image.colorspace_settings.name = "Non-Color"
        nt.links.new(t.outputs["Color"], b.inputs["Roughness"])
    o.data.materials.clear()
    o.data.materials.append(m)
    return o


def main():
    vider()
    biblio = []
    # 1) Imposteurs (un modèle par arbre du fichier Poly Haven)
    for aid in ("fir_tree_01", "pine_tree_01", "fir_sapling_medium"):
        for i, vues in enumerate(imposteurs_modele(aid)):
            biblio.append(carte_croisee(f"I_{aid}_{i}", vues))
    # 2) Modèles pleins simplifiés / plantes
    cibles = {"tree_stump_01": 4000, "tree_stump_02": 4000, "rock_moss_set_01": 9000, "rock_moss_set_02": 9000,
              "root_cluster_01": 6000, "dead_tree_trunk": 6000, "dry_branches_medium_01": 4000}
    plantes = ["grass_medium_01", "grass_medium_02", "nettle_plant", "weed_plant_02", "fern_02", "shrub_02", "shrub_04"]
    for aid in list(cibles) + plantes:
        objs = importer_gltf(aid)
        if aid in plantes or aid.startswith("rock_moss"):
            # ensembles de plusieurs éléments : chaque élément devient un modèle séparé
            meshes = [o for o in objs if o.type == "MESH"]
            for i, m in enumerate(meshes):
                mw = m.matrix_world.copy()
                m.parent = None
                m.matrix_world = mw
            supprimer([o for o in objs if o.type != "MESH"])
            for i, m in enumerate(meshes):
                o = fusionner([m], f"V_{aid}_{i}")
                if aid in cibles:
                    simplifier(o, cibles[aid] // max(1, len(meshes)) * 2)
                biblio.append(o)
        else:
            o = fusionner(objs, "V_" + aid)
            simplifier(o, cibles[aid])
            biblio.append(o)
    # 3) Props du projet
    for cat, nom in (("Jardin", "Cloture_Bois"), ("Jardin", "Grillage"), ("Jardin", "Haie"), ("Jardin", "Portail"),
                     ("Jardin", "Arbre_Mort"), ("Jardin", "Arbre_Mort_2"), ("Jardin", "Souche"), ("Jardin", "Rochers"),
                     ("Jardin", "Epouvantail"), ("Jardin", "Sacs_Jute"), ("Jardin", "Arrosoir"), ("Jardin", "Tombe_Croix"),
                     ("Jardin", "Tombe_Croix_2"), ("Jardin", "Tombe_Stele"), ("Jardin", "Boite_Lettres")):
        try:
            biblio.append(prop_fbx(cat, nom))
        except Exception as e:
            print("PROP_ECHEC", nom, e)
    c = collection("Bibliotheque")
    for o in biblio:
        for uc in o.users_collection:
            uc.objects.unlink(o)
        c.objects.link(o)
        o.location = (0, 0, 0)
        tris = sum(len(p.vertices) - 2 for p in o.data.polygons)
        lo, hi = bbox([o])
        print("BIB %-32s tris=%-7d dims=(%.1f,%.1f,%.1f)" % (o.name, tris, *(hi - lo)))
    for im in bpy.data.images:
        if im.filepath:
            im.filepath = bpy.path.relpath(im.filepath) if False else im.filepath
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(SCENE_DIR, "bibliotheque.blend"))
    print("BIBLIOTHEQUE_OK", len(biblio))


main()
