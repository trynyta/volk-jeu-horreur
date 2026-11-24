"""Apercus des animations dans la piece : blender -b Monster.blend --python preview_anims.py
Ecrit renders/anim_<clip>_<frame>.png"""
import bpy, os, math, sys
from mathutils import Vector as V

OUT = os.path.join(os.path.dirname(bpy.data.filepath), "renders"); os.makedirs(OUT, exist_ok=True)
scene = bpy.context.scene
scene.render.engine = 'CYCLES'; scene.cycles.samples = 24; scene.cycles.use_denoising = True
scene.render.resolution_x, scene.render.resolution_y = 960, 720
try:
    prefs = bpy.context.preferences.addons['cycles'].preferences
    for t in ('OPTIX', 'CUDA', 'HIP'):
        prefs.compute_device_type = t; prefs.get_devices()
        if any(d.type == t for d in prefs.devices):
            for d in prefs.devices: d.use = d.type == t
            scene.cycles.device = 'GPU'; break
except Exception:
    pass
scene.view_settings.view_transform = 'AgX'
w = scene.world or bpy.data.worlds.new("World"); scene.world = w
w.use_nodes = True; w.node_tree.nodes["Background"].inputs[0].default_value = (0.02, 0.02, 0.025, 1)
vl = bpy.context.view_layer
for lc in vl.layer_collection.children:
    if lc.name == "Monster_Sculpt_HighPoly": lc.exclude = True
arm = bpy.data.objects["Monster"]
cd = bpy.data.cameras.new("PCam"); cam = bpy.data.objects.new("PCam", cd); scene.collection.objects.link(cam); scene.camera = cam
# lueur des yeux rouges
try:
    scene.use_nodes = True; nt = scene.node_tree; nt.nodes.clear()
    rl = nt.nodes.new('CompositorNodeRLayers'); gl = nt.nodes.new('CompositorNodeGlare'); out = nt.nodes.new('CompositorNodeComposite')
    gl.glare_type = 'FOG_GLOW'; gl.threshold = 1.5; gl.size = 7
    nt.links.new(rl.outputs['Image'], gl.inputs['Image']); nt.links.new(gl.outputs['Image'], out.inputs['Image'])
except Exception as e:
    print("GLARE_SKIPPED", e)

def shot(name, action, frame, loc, look, lens=35):
    arm.animation_data.action = bpy.data.actions[action]
    scene.frame_set(frame)
    cam.location = loc; cd.lens = lens
    cam.rotation_euler = (V(look) - V(loc)).to_track_quat('-Z', 'Y').to_euler()
    scene.render.filepath = os.path.join(OUT, "anim_%s.png" % name)
    bpy.ops.render.render(write_still=True); print("RENDERED", name)

wanted = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else ["all"]
S = {
 "visage_idle": ("Idle", 0, (0.55, -1.7, 1.45), (0, -0.5, 1.2), 85),
 "visage_chase": ("Chase_Floor", 3, (0.7, -2.0, 1.4), (0, -0.55, 1.1), 70),
 "yeux": ("Idle", 0, (0.28, -1.15, 1.46), (0, -0.58, 1.44), 120),
 "tete_cote":("Chase_Floor", 3, (1.4, -0.5, 1.3), (0, -0.5, 1.3), 70),
 "tete_face": ("Chase_Floor", 3, (0.45, -1.5, 1.35), (0, -0.52, 1.35), 70),
 "tete_idle": ("Idle", 0, (0.4, -1.4, 1.4), (0, -0.52, 1.35), 70),
 "tete_dessous": ("Chase_Floor", 3, (0.8, -1.0, 0.55), (0, -0.5, 1.1), 60),
 "chase_floor":("Chase_Floor", 3, (4.0, -3.5, 1.6), (0, -0.2, 0.9), 35),
 "walk_wall": ("Walk_Wall", 10, (3.5, -4.5, 1.9), (-2.5, -0.2, 1.7), 35),
 "chase_ceiling": ("Chase_Ceiling", 3, (4.0, -3.8, 1.2), (0, -0.2, 2.2), 35),
 "run_floor": ("Run_Floor", 5, (4.0, -3.5, 1.6), (0, -0.2, 0.9), 35),
}
for k, v in S.items():
    if "all" in wanted or k in wanted: shot(k, *v)
