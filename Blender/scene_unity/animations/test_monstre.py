"""Test visuel du monstre : N images d'une action, vue de profil (workbench).
blender -b Monster_irregulier.blend --python test_monstre.py -- <dossier> <N> Action [Action ...]
"""
import bpy, os, sys
import mathutils
V = mathutils.Vector
a = sys.argv[sys.argv.index("--") + 1:]
out, n, actions = a[0], int(a[1]), a[2:]
sc = bpy.context.scene
sc.render.engine = "BLENDER_WORKBENCH"
sc.display.shading.light = "STUDIO"
sc.display.shading.show_cavity = True
sc.render.resolution_x, sc.render.resolution_y = 360, 300
arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
corps = [o for o in bpy.data.objects if o.type == "MESH" and o.find_armature() == arm]
for o in bpy.data.objects:
    if o.type == "MESH" and o not in corps:
        o.hide_render = True     # pièce d'aperçu masquée : on ne garde que le monstre
cam = bpy.data.objects.new("CamTest", bpy.data.cameras.new("CamTest"))
sc.collection.objects.link(cam)
sc.camera = cam
for nom in actions:
    act = bpy.data.actions[nom]
    arm.animation_data.action = act
    if hasattr(arm.animation_data, "action_slot") and act.slots:
        arm.animation_data.action_slot = act.slots[0]
    f0, f1 = act.frame_range
    sc.frame_set(int(f0))
    dg = bpy.context.evaluated_depsgraph_get()
    pts = [o.evaluated_get(dg).matrix_world @ V(c) for o in corps for c in o.evaluated_get(dg).bound_box]
    lo = V([min(p[i] for p in pts) for i in range(3)]); hi = V([max(p[i] for p in pts) for i in range(3)])
    c, t = (lo + hi) / 2, max(hi - lo)
    cam.location = c + V((t * 2.2, 0, t * 0.25))
    cam.rotation_euler = (c - cam.location).to_track_quat("-Z", "Y").to_euler()
    for k in range(n):
        sc.frame_set(int(f0 + (f1 - f0) * k / n))
        sc.render.filepath = os.path.join(out, f"M_{nom}_{k:02d}.png")
        bpy.ops.render.render(write_still=True)
    print("TEST_MONSTRE_OK", nom)
