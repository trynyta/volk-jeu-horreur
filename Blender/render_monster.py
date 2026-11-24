"""Rendus studio du monstre : vue 3/4 face + profil, eclairage low-key.
blender -b Monster.blend --python render_monster.py -- <largeur> <hauteur> <samples> <game|sculpt>
"""
import bpy, os, sys, math
from mathutils import Vector as V

args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
W = int(args[0]) if len(args) > 0 else 3840
H = int(args[1]) if len(args) > 1 else 2160
SPP = int(args[2]) if len(args) > 2 else 128
WHICH = args[3] if len(args) > 3 else "game"
OUT = os.path.join(os.path.dirname(bpy.data.filepath), "renders")
os.makedirs(OUT, exist_ok=True)

scene = bpy.context.scene
vl = bpy.context.view_layer
for lc in vl.layer_collection.children:
    if lc.name == "Monster_Sculpt_HighPoly":
        lc.exclude = WHICH != "sculpt"
    if lc.name == "Environment":
        lc.exclude = True   # les rendus studio n'utilisent pas la piece
    if lc.name == "Monster_Game":
        lc.exclude = False
        for o in lc.collection.objects:
            if o.type == 'MESH':
                o.hide_render = WHICH == "sculpt"

prefs = bpy.context.preferences.addons['cycles'].preferences
for t in ('OPTIX', 'CUDA', 'HIP'):
    try:
        prefs.compute_device_type = t; prefs.get_devices()
        if any(d.type == t for d in prefs.devices):
            for d in prefs.devices: d.use = d.type == t
            scene.cycles.device = 'GPU'; break
    except Exception:
        pass

scene.render.engine = 'CYCLES'
scene.cycles.samples = SPP
scene.cycles.use_denoising = True
scene.render.resolution_x, scene.render.resolution_y = W, H
scene.render.film_transparent = False
scene.view_settings.view_transform = 'AgX'
scene.view_settings.look = 'AgX - Medium High Contrast'
scene.frame_set(0)

col = bpy.data.collections.new("Studio"); scene.collection.children.link(col)
def link(o): col.objects.link(o); return o

# fond : sol + mur courbe gris neutre
bpy.ops.mesh.primitive_plane_add(size=1)
cyc = bpy.context.active_object
for c in cyc.users_collection: c.objects.unlink(cyc)
link(cyc)
me = cyc.data
import bmesh
bm = bmesh.new()
prof = []
for i in range(25):
    a = i / 24 * (math.pi / 2)
    prof.append((4.0 - 1.5 * math.sin(a), 1.5 - 1.5 * math.cos(a))) if False else None
pts = [(-10.0, 0.0)] + [(3.0 + 1.5 * math.sin(i / 24 * math.pi / 2), 1.5 - 1.5 * math.cos(i / 24 * math.pi / 2)) for i in range(25)] + [(4.5, 8.0)]
rows = []
for x in (-10.0, 10.0):
    rows.append([bm.verts.new((x, y, z)) for y, z in pts])
for i in range(len(pts) - 1):
    bm.faces.new((rows[0][i], rows[1][i], rows[1][i + 1], rows[0][i + 1]))
bm.to_mesh(me); bm.free()
for p in me.polygons: p.use_smooth = True
cyc.location = (0, 0, 0)
cyc.rotation_euler = (0, 0, math.radians(-35))
bg = bpy.data.materials.new("Studio_Grey")
bsdf = bg.node_tree.nodes.get("Principled BSDF")
bsdf.inputs["Base Color"].default_value = (0.09, 0.09, 0.09, 1); bsdf.inputs["Roughness"].default_value = 0.85
me.materials.append(bg)

w = scene.world or bpy.data.worlds.new("World"); scene.world = w
bgn = w.node_tree.nodes.get("Background")
bgn.inputs[0].default_value = (0.01, 0.01, 0.012, 1); bgn.inputs[1].default_value = 1.0

def area(name, loc, target, power, size, color):
    ld = bpy.data.lights.new(name, 'AREA'); ld.energy = power; ld.size = size; ld.color = color
    o = link(bpy.data.objects.new(name, ld)); o.location = loc
    o.rotation_euler = (V(target) - V(loc)).to_track_quat('-Z', 'Y').to_euler()
    return o
S = 1.8   # la creature fait ~1,8x la taille de la v2
tgt = (0, -0.3, 0.55 * S)
area("Key", (-1.4 * S, -1.7 * S, 2.3 * S), tgt, 75 * S * S, 0.7 * S, (1.0, 0.92, 0.82))
area("Rim", (1.3 * S, 1.5 * S, 1.7 * S), tgt, 170 * S * S, 0.5 * S, (0.75, 0.85, 1.0))
area("Rim2", (-1.4 * S, 1.3 * S, 1.1 * S), tgt, 60 * S * S, 0.4 * S, (0.8, 0.85, 1.0))
area("Fill", (2.5 * S, -1.5 * S, 0.5 * S), tgt, 4 * S * S, 2.0 * S, (0.8, 0.85, 1.0))

# fourrure : poils reels (rendu uniquement, le jeu utilise les textures) ; pas de poils sur les yeux
body = bpy.data.objects.get("MonsterBody")
if body and WHICH == "game" and "--nofur" not in sys.argv:
    bm2 = bmesh.new(); bm2.from_mesh(body.data); bm2.verts.ensure_lookup_table()
    seen, islands = set(), []
    for v0 in bm2.verts:
        if v0.index in seen: continue
        stack, isl = [v0], []; seen.add(v0.index)
        while stack:
            v = stack.pop(); isl.append(v.index)
            for e in v.link_edges:
                w = e.other_vert(v)
                if w.index not in seen: seen.add(w.index); stack.append(w)
        islands.append(isl)
    bm2.free()
    big = max(islands, key=len)
    vg = body.vertex_groups.new(name="FurMask"); vg.add(big, 1.0, 'REPLACE')
    hm = bpy.data.materials.new("Fur_Hair"); hm.use_nodes = True
    hb = hm.node_tree.nodes.get("Principled BSDF")
    hb.inputs["Base Color"].default_value = (0.006, 0.006, 0.008, 1); hb.inputs["Roughness"].default_value = 0.45
    hb.inputs["Sheen Weight"].default_value = 0.5
    body.data.materials.append(hm)
    ps_mod = body.modifiers.new("Fur", 'PARTICLE_SYSTEM'); ps = ps_mod.particle_system.settings
    ps.type = 'HAIR'; ps.count = 20000; ps.hair_length = 0.022
    for k, v in (('child_type', 'INTERPOLATED'), ('child_percent', 6), ('rendered_child_count', 14),
                 ('child_radius', 0.01), ('roughness_1', 0.0), ('roughness_2', 0.0), ('roughness_endpoint', 0.0),
                 ('radius_scale', 0.0015), ('clump_factor', 0.5), ('child_length', 0.9),
                 ('normal_factor', 0.12),
                 ('material_slot', hm.name), ('hair_step', 3), ('use_hair_bspline', True), ('display_step', 2)):
        try: setattr(ps, k, v)
        except Exception as e: print("PS_SKIP", k, e)
    ps_mod.particle_system.vertex_group_density = "FurMask"

# lueur des yeux (compositeur)
try:
    scene.use_nodes = True
    nt = scene.node_tree; nt.nodes.clear()
    rl = nt.nodes.new('CompositorNodeRLayers'); gl = nt.nodes.new('CompositorNodeGlare'); out = nt.nodes.new('CompositorNodeComposite')
    gl.glare_type = 'FOG_GLOW'; gl.quality = 'HIGH'; gl.threshold = 1.5; gl.size = 7
    nt.links.new(rl.outputs['Image'], gl.inputs['Image']); nt.links.new(gl.outputs['Image'], out.inputs['Image'])
except Exception as e:
    print("GLARE_SKIPPED", e)

cd = bpy.data.cameras.new("Cam"); cam = link(bpy.data.objects.new("Cam", cd)); scene.camera = cam
def shot(name, loc, look, lens):
    cam.location = loc; cd.lens = lens
    cam.rotation_euler = (V(look) - V(loc)).to_track_quat('-Z', 'Y').to_euler()
    scene.render.filepath = os.path.join(OUT, "%s_%s.png" % (name, WHICH))
    bpy.ops.render.render(write_still=True)
    print("RENDERED", scene.render.filepath)

shot("trois_quarts", (1.75 * S, -2.45 * S, 1.0 * S), (0.0, -0.32, 0.48 * S), 50)
shot("profil", (3.3 * S, -0.25, 0.62 * S), (0.0, -0.2, 0.48 * S), 50)
shot("visage", (0.9, -1.7, 1.8), (0.0, -0.6, 1.15), 70)
