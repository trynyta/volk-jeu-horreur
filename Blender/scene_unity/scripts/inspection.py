"""Inspection visuelle : chaque pièce vue depuis deux coins opposés, matériaux en éclairage neutre (workbench).
blender -b maison_refonte.blend --python inspection.py -- <prefixe>
"""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from commun import *
import visite

pref = sys.argv[sys.argv.index("--") + 1]
sc = bpy.context.scene
for o in sc.objects:
    if o.get("controle_seulement") or o.get("unity_path", "").startswith("Joueur"):
        o.hide_render = True
cams = visite.maison()
# comme l'affichage « Matériaux » de Blender : EEVEE, ciel gris neutre, sans les lampes de nuit ni la brume
sc.render.engine = "CYCLES"          # Cycles : aucune fenêtre ne s'ouvre (EEVEE en ouvre une sous Windows)
prefs = bpy.context.preferences.addons["cycles"].preferences
for t in ("OPTIX", "CUDA"):
    try:
        prefs.compute_device_type = t
        prefs.get_devices()
        for d in prefs.devices:
            d.use = True
        sc.cycles.device = "GPU"
        break
    except Exception:
        pass
sc.cycles.samples = 24
sc.cycles.use_denoising = True
monde = bpy.data.worlds.new("Inspection")
monde.use_nodes = True
monde.node_tree.nodes["Background"].inputs[0].default_value = (0.8, 0.8, 0.8, 1)
monde.node_tree.nodes["Background"].inputs[1].default_value = 1.0
sc.world = monde
sc.view_settings.view_transform = "Standard"
sc.view_settings.exposure = 0.0
for o in sc.objects:
    if o.type == "LIGHT":
        o.hide_render = True
soleil = bpy.data.objects.new("SoleilInspection", bpy.data.lights.new("SoleilInspection", "SUN"))
soleil.data.energy = 2.0
soleil.rotation_euler = (0.6, 0.2, 0.8)
sc.collection.objects.link(soleil)
lampe = bpy.data.objects.new("LampeInspection", bpy.data.lights.new("LampeInspection", "POINT"))
lampe.data.energy = 900
lampe.data.shadow_soft_size = 1.5
sc.collection.objects.link(lampe)
sc.render.resolution_x, sc.render.resolution_y = 800, 500
sc.timeline_markers.clear()          # sinon les marqueurs imposent la caméra de l'image courante
bpy.context.view_layer.update()
dg = bpy.context.evaluated_depsgraph_get()
inverse = bpy.data.objects.new("CamInverse", bpy.data.cameras.new("CamInverse"))
sc.collection.objects.link(inverse)
inverse.data.lens = 14
for i, cam in enumerate(cams):
    for sens in (0, 1):
        c = cam
        if sens:   # vue retournée : depuis l'autre bout de la pièce vers la caméra
            loc = cam.matrix_world.translation.copy()
            d = cam.matrix_world.to_3x3() @ V((0, 0, -1))
            d.z = 0
            d.normalize()
            hit, l2, *_ = sc.ray_cast(dg, loc, d, distance=30)
            pos = (l2 - d * 0.4) if hit else loc + d * 4
            pos.z = loc.z
            inverse.location = pos
            inverse.rotation_euler = (loc - V((0, 0, 0.7)) - pos).to_track_quat("-Z", "Y").to_euler()
            c = inverse
        sc.camera = c
        lampe.location = c.matrix_world.translation if not sens else c.location   # éclairage neutre porté par la caméra
        sc.render.filepath = os.path.join(SCENE_DIR, "controle", f"{pref}_{i:02d}_{sens}.png")
        bpy.ops.render.render(write_still=True)
print("INSPECTION_OK", len(cams))
