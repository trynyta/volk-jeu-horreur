"""Outils communs de la refonte (Blender 5.3)."""
import bpy, bmesh, math, mathutils, os, re

ICI = os.path.dirname(os.path.abspath(__file__))
SCENE_DIR = os.path.normpath(os.path.join(ICI, ".."))
BLENDER_DIR = os.path.normpath(os.path.join(SCENE_DIR, ".."))
PH = os.path.join(SCENE_DIR, "assets_ph")
TEX_PROPS = os.path.join(BLENDER_DIR, "props", "textures")
V = mathutils.Vector

_SUFFIXE = re.compile(r"\.\d{3}$")


def nom_unity(o):
    return _SUFFIXE.sub("", o.name)


def desc(o):
    r = [o]
    for c in o.children:
        r.extend(desc(c))
    return r


def obj(name):
    return bpy.data.objects.get(name)


def bbox(objs):
    pts = [o.matrix_world @ V(c) for o in objs if o.type == "MESH" for c in o.bound_box]
    if not pts:
        return None, None
    return V([min(p[i] for p in pts) for i in range(3)]), V([max(p[i] for p in pts) for i in range(3)])


def tag_chemins_unity():
    """Mémorise le chemin Unity de chaque objet (avant toute modification), pour rebrancher dans Unity."""
    def rec(o, parent_path):
        p = (parent_path + "/" if parent_path else "") + nom_unity(o)
        o["unity_path"] = p
        o["mw0"] = [v for ligne in o.matrix_world for v in ligne]   # position d'origine (pour Unity)
        freres = {}
        for c in sorted(o.children, key=lambda x: x.name):
            k = nom_unity(c)
            freres[k] = freres.get(k, -1) + 1
            c["unity_index"] = freres[k]
            rec(c, p)
    for r in [o for o in bpy.data.objects if o.parent is None]:
        if "unity_path" not in r:
            rec(r, "")
    if "unity_paths_original" not in bpy.data.texts:   # liste d'origine : pour savoir ce qui a été supprimé
        t = bpy.data.texts.new("unity_paths_original")
        t.write("\n".join(sorted({o["unity_path"] for o in bpy.data.objects if "unity_path" in o})))


def supprimer(objs):
    for o in list(objs):
        if o and o.name in bpy.data.objects:
            bpy.data.objects.remove(o, do_unlink=True)


def deplacer_monde(o, delta):
    """Translate un objet (et donc ses enfants) en coordonnées monde."""
    mw = o.matrix_world.copy()
    mw.translation += delta
    o.matrix_world = mw


def placer_monde(o, loc, rot_z=None):
    mw = o.matrix_world.copy()
    mw.translation = V(loc)
    o.matrix_world = mw
    if rot_z is not None:
        o.rotation_euler.z += rot_z


def collection(nom):
    c = bpy.data.collections.get(nom)
    if not c:
        c = bpy.data.collections.new(nom)
        bpy.context.scene.collection.children.link(c)
    return c


def empty(nom, parent=None, loc=(0, 0, 0)):
    e = bpy.data.objects.new(nom, None)
    (parent.users_collection[0] if parent else bpy.context.scene.collection).objects.link(e)
    if parent:
        e.parent = parent
    e.matrix_world.translation = V(loc)
    return e


def lier(o, parent):
    for c in o.users_collection:
        c.objects.unlink(o)
    (parent.users_collection[0] if parent else bpy.context.scene.collection).objects.link(o)
    if parent:
        mw = o.matrix_world.copy()
        o.parent = parent
        o.matrix_world = mw


def mesh_obj(nom, bm, parent=None, mat=None):
    me = bpy.data.meshes.new(nom)
    bm.to_mesh(me)
    bm.free()
    o = bpy.data.objects.new(nom, me)
    (parent.users_collection[0] if parent else bpy.context.scene.collection).objects.link(o)
    if parent:
        o.parent = parent
    if mat:
        me.materials.append(mat)
    return o


def uv_monde(o, taille=1.0, decal=(0.0, 0.0)):
    """UV en projection cubique à l'échelle du monde : la texture garde sa taille réelle sur chaque face."""
    me = o.data
    bm = bmesh.new()
    bm.from_mesh(me)
    uv = bm.loops.layers.uv.active or bm.loops.layers.uv.new()
    mw = o.matrix_world
    n3 = mw.to_3x3().normalized()
    for f in bm.faces:
        n = (n3 @ f.normal).normalized()
        ax = max(range(3), key=lambda i: abs(n[i]))
        for l in f.loops:
            p = mw @ l.vert.co
            if ax == 2:
                u, v = p.x, p.y
            elif ax == 0:
                u, v = p.y * (1 if n.x > 0 else -1), p.z
            else:
                u, v = p.x * (-1 if n.y > 0 else 1), p.z
            l[uv].uv = ((u + decal[0]) / taille, (v + decal[1]) / taille)
    bm.to_mesh(me)
    bm.free()


def appliquer_echelle(o):
    """Applique rotation/échelle dans le mesh (utile avant uv_monde sur des cubes étirés)."""
    if o.type != "MESH" or o.data.users > 1:
        return
    m = o.matrix_basis.copy()
    loc = m.to_translation()
    lin = m.to_3x3().to_4x4()
    o.data.transform(lin)
    o.matrix_basis = mathutils.Matrix.Translation(loc)
