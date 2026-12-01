"""Test visuel : 6 images d'une animation (meuble isolé, vue 3/4 avant), pour repérer pénétrations et sens faux.
blender -b anim_<x>.blend --python test_anim.py -- <dossier_png> Prop:noeud:variante [Prop:noeud:variante ...]
"""
import bpy, math, os, sys
import mathutils
V = mathutils.Vector
args = sys.argv[sys.argv.index("--") + 1:]
out, tests = args[0], args[1:]
sc = bpy.context.scene
sc.render.engine = "BLENDER_WORKBENCH"
sc.display.shading.light = "STUDIO"
sc.display.shading.color_type = "MATERIAL"
sc.display.shading.show_cavity = True
sc.render.resolution_x, sc.render.resolution_y = 400, 400
cam = bpy.data.objects.new("CamTest", bpy.data.cameras.new("CamTest"))
sc.collection.objects.link(cam)
sc.camera = cam


def desc(o):
    r = [o]
    for c in o.children:
        r.extend(desc(c))
    return r


for t in tests:
    prop, noeud, var = t.split(":")
    racine = bpy.data.objects["A_" + prop]
    garder = set(desc(racine))
    for o in bpy.data.objects:
        o.hide_render = o not in garder and o.type != "CAMERA"
    act = bpy.data.actions[f"{prop}|{noeud}|{var}"]
    piece = bpy.data.objects[noeud]
    piece.animation_data.action = act
    if hasattr(piece.animation_data, "action_slot") and act.slots:
        piece.animation_data.action_slot = act.slots[0]
    f0, f1 = act.frame_range
    pts = [x.matrix_world @ V(c) for x in garder if x.type == "MESH" for c in x.bound_box]
    lo = V([min(p[i] for p in pts) for i in range(3)]); hi = V([max(p[i] for p in pts) for i in range(3)])
    c, taille = (lo + hi) / 2, max(hi - lo)
    cam.location = c + V((taille * 1.1, -taille * 1.6, taille * 0.7))
    cam.rotation_euler = (c - cam.location).to_track_quat("-Z", "Y").to_euler()
    cam.data.lens = 40
    for k in range(6):
        f = f0 + (f1 - f0) * k / 5
        sc.frame_set(int(f))
        sc.render.filepath = os.path.join(out, f"{prop}_{noeud}_{var}_{k}.png")
        bpy.ops.render.render(write_still=True)
    piece.animation_data.action = None
    print("TEST_OK", t)
