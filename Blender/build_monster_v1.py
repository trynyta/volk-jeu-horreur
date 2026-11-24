"""Genere le monstre (maillage + squelette + animations) et l'exporte en FBX pour Unity.
Lancer : blender -b --factory-startup --python build_monster.py -- <dossier_preview>
"""
import bpy, bmesh, math, json, os, sys
from mathutils import Vector as V, Matrix, Quaternion
from mathutils.bvhtree import BVHTree

HERE = os.path.dirname(os.path.abspath(__file__))
OUT_BLEND = os.path.join(HERE, "Monster.blend")
OUT_FBX = os.path.join(os.path.dirname(HERE), "My project", "Assets", "Monster", "Monster.fbx")
argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
PREV = argv[0] if argv else os.path.join(HERE, "preview")
os.makedirs(os.path.dirname(OUT_FBX), exist_ok=True)
os.makedirs(PREV, exist_ok=True)
log = {}

GUI = not bpy.app.background
if GUI:
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    for coll in (bpy.data.meshes, bpy.data.armatures, bpy.data.actions, bpy.data.materials, bpy.data.cameras, bpy.data.lights):
        for d in list(coll):
            coll.remove(d)
else:
    bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.render.fps = 30
vl = bpy.context.view_layer
pi = math.pi

# ---------------------------------------------------------------- articulations
J = {
    'P': V((0, 0.30, 0.70)), 'S1': V((0, 0.08, 0.86)), 'S2': V((0, -0.18, 0.98)),
    'C': V((0, -0.42, 0.98)), 'N': V((0, -0.58, 0.93)), 'H': V((0, -0.70, 0.88)),
    'HT': V((0, -0.95, 0.87)), 'J0': V((0, -0.72, 0.84)), 'J1': V((0, -0.91, 0.70)),
}
SIDES = (('L', 1), ('R', -1))
for s, sx in SIDES:
    J['Cl' + s] = V((0.03 * sx, -0.40, 0.96))
    J['Sh' + s] = V((0.18 * sx, -0.48, 0.93))
    J['E' + s] = V((0.46 * sx, -0.42, 0.70))
    J['W' + s] = V((0.40 * sx, -0.86, 0.10))
    J['HTp' + s] = V((0.42 * sx, -1.02, 0.04))
    J['Hp' + s] = V((0.14 * sx, 0.32, 0.66))
    J['K' + s] = V((0.30 * sx, 0.02, 0.50))
    J['A' + s] = V((0.24 * sx, 0.48, 0.14))
    J['T' + s] = V((0.26 * sx, 0.30, 0.03))

# ---------------------------------------------------------------- graphe pour le Skin modifier
verts, radii, edges, idx = [], [], [], {}

def addv(co, r):
    verts.append(V(co)); radii.append(r); return len(verts) - 1

def node(name, r):
    idx[name] = addv(J[name], r); return idx[name]

def link(a, b, n=2, k=1.0):
    ca, cb, ra, rb, prev = verts[a], verts[b], radii[a], radii[b], a
    for i in range(1, n + 1):
        s = i / (n + 1)
        r = (ra + (rb - ra) * s) * (1 - (1 - k) * math.sin(pi * s))
        v = addv(ca.lerp(cb, s), r); edges.append((prev, v)); prev = v
    edges.append((prev, b))

def digits(base_i, sx, angles, l1, l2, l3, r1, r2, z1, z2):
    base = verts[base_i]
    for ang in angles:
        d = Matrix.Rotation(math.radians(ang * sx), 3, 'Z') @ V((0, -1, 0))
        k = addv(base + d * l1 + V((0, 0, z1 - base.z)), r1)
        t = addv(base + d * l2 + V((0, 0, z2 - base.z)), r2)
        c = addv(base + d * l3 + V((0, 0, -base.z + 0.002)), 0.0025)
        edges.extend([(base_i, k), (k, t), (t, c)])

node('P', 0.10); node('S1', 0.068); node('S2', 0.105); node('C', 0.12)
node('N', 0.036); node('H', 0.068); node('HT', 0.042); node('J1', 0.028)
link(idx['P'], idx['S1'], 2, 0.97)
link(idx['S1'], idx['S2'], 2, 0.95)
link(idx['S2'], idx['C'], 2, 1.06)
link(idx['C'], idx['N'], 1, 0.8)
link(idx['N'], idx['H'], 1, 0.9)
link(idx['H'], idx['HT'], 3, 1.18)
link(idx['H'], idx['J1'], 2, 0.95)
for s, sx in SIDES:
    node('Sh' + s, 0.042); node('E' + s, 0.038); node('W' + s, 0.026); node('HTp' + s, 0.028)
    node('Hp' + s, 0.06); node('K' + s, 0.044); node('A' + s, 0.03); node('T' + s, 0.026)
    link(idx['C'], idx['Sh' + s], 1, 0.9)
    link(idx['Sh' + s], idx['E' + s], 3, 0.72)
    link(idx['E' + s], idx['W' + s], 5, 0.68)
    link(idx['W' + s], idx['HTp' + s], 1, 1.0)
    digits(idx['HTp' + s], sx, (-38, -13, 13, 38), 0.07, 0.15, 0.22, 0.012, 0.009, 0.03, 0.012)
    link(idx['P'], idx['Hp' + s], 0)
    link(idx['Hp' + s], idx['K' + s], 3, 0.72)
    link(idx['K' + s], idx['A' + s], 4, 0.68)
    link(idx['A' + s], idx['T' + s], 1, 1.0)
    digits(idx['T' + s], sx, (-22, 0, 22), 0.05, 0.09, 0.13, 0.012, 0.009, 0.02, 0.01)

me = bpy.data.meshes.new("MonsterBody")
me.from_pydata([tuple(v) for v in verts], edges, [])
body = bpy.data.objects.new("MonsterBody", me)
scene.collection.objects.link(body)
vl.objects.active = body; body.select_set(True)
sk = body.modifiers.new("Skin", 'SKIN'); sk.use_smooth_shade = True; sk.branch_smoothing = 0.3
for i, r in enumerate(radii):
    d = me.skin_vertices[0].data[i]; d.radius = (r, r); d.use_root = (i == idx['P'])
sub = body.modifiers.new("Sub", 'SUBSURF'); sub.levels = 2; sub.render_levels = 2
bpy.ops.object.modifier_apply(modifier="Skin")
bpy.ops.object.modifier_apply(modifier="Sub")

for name, typ, scale, strength in (("Lumps", 'CLOUDS', 0.06, 0.010), ("Bony", 'VORONOI', 0.10, -0.008)):
    tex = bpy.data.textures.new(name, typ); tex.noise_scale = scale
    m = body.modifiers.new(name, 'DISPLACE'); m.texture = tex; m.strength = strength; m.mid_level = 0.5
    bpy.ops.object.modifier_apply(modifier=name)
for p in me.polygons:
    p.use_smooth = True
log['body_faces'] = len(me.polygons)

# ---------------------------------------------------------------- materiaux
def make_mat(name, col, rough, emit=0.0):
    m = bpy.data.materials.new(name)
    try: m.use_nodes = True
    except Exception: pass
    b = m.node_tree.nodes.get("Principled BSDF")
    b.inputs["Base Color"].default_value = (*col, 1)
    b.inputs["Roughness"].default_value = rough
    if emit:
        b.inputs["Emission Color"].default_value = (*col, 1)
        b.inputs["Emission Strength"].default_value = emit
    m.diffuse_color = (*col, 1)
    return m

M_SKIN = make_mat("Monster_Skin", (0.17, 0.14, 0.11), 0.6)
M_EYE = make_mat("Monster_Eyes", (1.0, 0.78, 0.25), 0.3, 6.0)
M_TEETH = make_mat("Monster_Teeth", (0.72, 0.66, 0.50), 0.45)
for m in (M_SKIN, M_EYE, M_TEETH):
    body.data.materials.append(m)

# ---------------------------------------------------------------- squelette
arm_data = bpy.data.armatures.new("MonsterRig")
arm = bpy.data.objects.new("Monster", arm_data)
scene.collection.objects.link(arm)
arm_data.display_type = 'STICK'
bpy.ops.object.select_all(action='DESELECT')
vl.objects.active = arm; arm.select_set(True)
bpy.ops.object.mode_set(mode='EDIT')
eb = arm_data.edit_bones

def bone(name, h, t, parent=None, connect=False, deform=True):
    b = eb.new(name); b.head = h; b.tail = t; b.roll = 0
    if parent: b.parent = eb[parent]; b.use_connect = connect
    b.use_deform = deform
    return b

bone("Root", V((0, 0, 0)), V((0, 0.25, 0)), deform=False)
bone("Hips", J['P'], J['S1'], "Root")
bone("Spine", J['S1'], J['S2'], "Hips", True)
bone("Chest", J['S2'], J['C'], "Spine", True)
bone("Neck", J['C'], J['H'], "Chest", True)
bone("Head", J['H'], J['HT'], "Neck", True)
bone("Jaw", J['J0'], J['J1'], "Head")
for s, sx in SIDES:
    bone("Clavicle." + s, J['Cl' + s], J['Sh' + s], "Chest")
    bone("UpperArm." + s, J['Sh' + s], J['E' + s], "Clavicle." + s, True)
    bone("Forearm." + s, J['E' + s], J['W' + s], "UpperArm." + s, True)
    bone("Hand." + s, J['W' + s], J['HTp' + s], "Forearm." + s, True)
    bone("Thigh." + s, J['Hp' + s], J['K' + s], "Hips")
    bone("Shin." + s, J['K' + s], J['A' + s], "Thigh." + s, True)
    bone("Foot." + s, J['A' + s], J['T' + s], "Shin." + s, True)
    bone("IK_Foot." + s, J['A' + s], J['T' + s], "Root", deform=False)
    bone("IK_Hand." + s, J['W' + s], J['HTp' + s], "Root", deform=False)
bpy.ops.object.mode_set(mode='OBJECT')

PB = arm.pose.bones
for s, _ in SIDES:
    for chain_end, ctrl, end in (("Shin.", "IK_Foot.", "Foot."), ("Forearm.", "IK_Hand.", "Hand.")):
        c = PB[chain_end + s].constraints.new('IK')
        c.target = arm; c.subtarget = ctrl + s; c.chain_count = 2
        r = PB[end + s].constraints.new('COPY_ROTATION')
        r.target = arm; r.subtarget = ctrl + s

# ---------------------------------------------------------------- skinning
bpy.ops.object.select_all(action='DESELECT')
body.select_set(True); arm.select_set(True); vl.objects.active = arm
bpy.ops.object.parent_set(type='ARMATURE_AUTO')

deform_bones = [b for b in arm.data.bones if b.use_deform]
def seg_dist(p, a, b):
    ab = b - a; t = max(0.0, min(1.0, (p - a).dot(ab) / ab.length_squared))
    return (a + ab * t - p).length

unweighted = [v.index for v in me.vertices if not any(g.weight > 1e-4 for g in v.groups)]
log['unweighted_after_auto'] = len(unweighted)
if unweighted:
    for vi in unweighted:
        p = me.vertices[vi].co
        ds = sorted(((seg_dist(p, b.head_local, b.tail_local), b.name) for b in deform_bones))[:2]
        ws = [1.0 / (d ** 4 + 1e-9) for d, _ in ds]; tot = sum(ws)
        for (d, n), w in zip(ds, ws):
            vg = body.vertex_groups.get(n) or body.vertex_groups.new(name=n)
            vg.add([vi], w / tot, 'REPLACE')
arm.data.bones["Root"].use_deform = True  # exporte comme racine, sans poids

# ---------------------------------------------------------------- yeux et dents
bm = bmesh.new(); bm.from_mesh(me); bvh = BVHTree.FromBMesh(bm)

def surface(origin, direction):
    hit, n, _, _ = bvh.ray_cast(origin, direction.normalized())
    return hit, n

def add_part(builder, group, mat_index, name):
    pm = bpy.data.meshes.new(name); pbm = bmesh.new()
    builder(pbm)
    for f in pbm.faces:
        f.material_index = mat_index; f.smooth = True
    pbm.to_mesh(pm); pbm.free()
    o = bpy.data.objects.new(name, pm); scene.collection.objects.link(o)
    for m in (M_SKIN, M_EYE, M_TEETH): pm.materials.append(m)
    vg = o.vertex_groups.new(name=group); vg.add(list(range(len(pm.vertices))), 1.0, 'REPLACE')
    return o

parts = []
head_axis = lambda s: J['H'].lerp(J['HT'], s)
for s, sx in SIDES:
    hit, n = surface(head_axis(0.42) + V((0, 0, 0.012)), V((0.62 * sx, -0.42, 0.55)))
    if hit:
        c = hit - n * 0.005
        def eye(b, c=c):
            r = bmesh.ops.create_uvsphere(b, u_segments=14, v_segments=10, radius=0.022)
            bmesh.ops.translate(b, vec=c, verts=r['verts'])
        parts.append(add_part(eye, "Head", 1, "Eye." + s))

def tooth_builder(points):
    def build(b):
        for base, d, ln, rad in points:
            r = bmesh.ops.create_cone(b, cap_ends=True, segments=6, radius1=rad, radius2=0.0, depth=ln)
            rot = d.to_track_quat('Z', 'Y').to_matrix().to_4x4()
            bmesh.ops.transform(b, matrix=Matrix.Translation(base + d * (ln * 0.5 - 0.006)) @ rot, verts=r['verts'])
    return build

upper, lower = [], []
for i in range(6):
    t = i / 5.0
    for s, sx in SIDES:
        x = 0.028 * sx * (1 - 0.55 * t)
        hit, n = surface(head_axis(0.30 + 0.62 * t), V((x * 6, 0, -1)))
        if hit: upper.append((hit, V((0, 0.15, -1)).normalized(), 0.045 - 0.012 * abs(t - 0.5), 0.0065))
        o = J['H'].lerp(J['J1'], 0.35 + 0.6 * t)
        hit, n = surface(o, V((x * 6, 0, 1)))
        if hit: lower.append((hit, V((0, -0.1, 1)).normalized(), 0.032, 0.0055))
parts.append(add_part(tooth_builder(upper), "Head", 2, "TeethUpper"))
parts.append(add_part(tooth_builder(lower), "Jaw", 2, "TeethLower"))
bm.free()
log['eyes'] = sum(1 for p in parts if p.name.startswith("Eye")); log['teeth'] = len(upper) + len(lower)

bpy.ops.object.select_all(action='DESELECT')
for p in parts: p.select_set(True)
body.select_set(True); vl.objects.active = body
bpy.ops.object.join()
body.name = "MonsterBody"
log['total_tris'] = sum(len(p.vertices) - 2 for p in body.data.polygons)

# ---------------------------------------------------------------- animations
REST = {b.name: b.matrix_local.copy() for b in arm.data.bones}
AX = {'X': V((1, 0, 0)), 'Y': V((0, 1, 0)), 'Z': V((0, 0, 1))}
FK = ['Hips', 'Spine', 'Chest', 'Neck', 'Head', 'Jaw', 'Clavicle.L', 'Clavicle.R']
CTRL = ['IK_Foot.L', 'IK_Foot.R', 'IK_Hand.L', 'IK_Hand.R']

def set_fk(name, rots=(), loc=None):
    R = REST[name].to_3x3(); Ri = R.inverted(); q = Quaternion()
    for ax, ang in rots:
        if ang: q = q @ Quaternion(Ri @ AX[ax], ang)
    PB[name].rotation_quaternion = q
    PB[name].location = Ri @ V(loc) if loc is not None else V()

def set_ctrl(name, off, pitch=0.0):
    M = REST[name]
    PB[name].matrix = Matrix.Translation(M.translation + off) @ Matrix.Rotation(pitch, 4, 'X') @ M.to_3x3().to_4x4()

def limb(p, duty, L, h):
    p %= 1.0
    if p < duty:
        s = p / duty; return -L / 2 + L * s, 0.0, 0.0
    s = (p - duty) / (1 - duty); e = s * s * (3 - 2 * s)
    return L / 2 - L * e, h * math.sin(pi * s), math.sin(pi * s)

def stutter(p, a, n):
    return p + a * math.sin(2 * pi * n * p) / (2 * pi * n)

def twitch(t, c, w=0.012):
    d = min(abs(t - c), 1 - abs(t - c)); return math.exp(-(d / w) ** 2)

GAITS = {
    'Walk':  dict(T=36, duty=0.72, L=0.34, h=0.09, off={'IK_Foot.L': 0.0, 'IK_Hand.L': 0.25, 'IK_Foot.R': 0.5, 'IK_Hand.R': 0.75}),
    'Run':   dict(T=22, duty=0.42, L=0.62, h=0.15, off={'IK_Foot.L': 0.0, 'IK_Hand.R': 0.04, 'IK_Foot.R': 0.5, 'IK_Hand.L': 0.54}),
    'Sprint': dict(T=16, duty=0.30, L=0.85, h=0.18, off={'IK_Foot.L': 0.0, 'IK_Foot.R': 0.10, 'IK_Hand.L': 0.50, 'IK_Hand.R': 0.60}),
    'WallCrawl': dict(T=40, duty=0.78, L=0.30, h=0.08, spread=0.18, lower=0.20, st=(0.8, 2),
                      off={'IK_Foot.L': 0.0, 'IK_Hand.L': 0.25, 'IK_Foot.R': 0.5, 'IK_Hand.R': 0.75}),
    'CeilingCrawl': dict(T=48, duty=0.80, L=0.28, h=0.07, spread=0.24, lower=0.24, st=(0.9, 3),
                         off={'IK_Foot.L': 0.0, 'IK_Hand.R': 0.15, 'IK_Foot.R': 0.45, 'IK_Hand.L': 0.70}),
}

def pose_frame(anim, t):
    w = 2 * pi * t
    g = GAITS.get(anim)
    # membres
    for c in CTRL:
        sx = 1 if c.endswith('.L') else -1
        hand = c.startswith('IK_Hand')
        if g is None:  # Idle
            dz = 0.0; pitch = 0.0
            if c == 'IK_Hand.L':
                k = max(0.0, math.sin(pi * (t - 0.38) / 0.16)) if 0.38 < t < 0.54 else 0.0
                dz = 0.05 * k; pitch = 0.5 * k
            set_ctrl(c, V((0, 0, dz)), pitch)
            continue
        p = t + g['off'][c]
        if 'st' in g: p = stutter(p % 1.0, *g['st'])
        dy, dz, sw = limb(p, g['duty'], g['L'], g['h'])
        spread = g.get('spread', 0.0) * sx
        set_ctrl(c, V((spread, dy, dz)), (0.7 if hand else 0.5) * sw)
    # corps
    if anim == 'Idle':
        set_fk('Hips', [('X', 0.02 * math.sin(w))], (0, 0, 0.012 * math.sin(w)))
        set_fk('Spine', [('X', -0.03 * math.sin(w))])
        set_fk('Chest', [('X', -0.04 * math.sin(w))])
        set_fk('Neck', [('Z', 0.25 * twitch(t, 0.2) - 0.18 * twitch(t, 0.62, 0.02)), ('X', -0.1)])
        set_fk('Head', [('Y', 0.55 * twitch(t, 0.22, 0.03) - 0.4 * twitch(t, 0.66, 0.02) + 0.15 * math.sin(w)),
                        ('Z', 0.2 * math.sin(w + 1))])
        set_fk('Jaw', [('X', 0.12 + 0.08 * math.sin(w * 2) + 0.35 * twitch(t, 0.8, 0.04))])
    elif anim == 'Walk':
        set_fk('Hips', [('Y', 0.05 * math.sin(w)), ('Z', 0.04 * math.sin(w))], (0, 0, 0.012 * math.cos(2 * w)))
        set_fk('Spine', [('Z', -0.05 * math.sin(w))])
        set_fk('Chest', [('Z', -0.05 * math.sin(w)), ('Y', -0.04 * math.sin(w))])
        set_fk('Neck', [('X', -0.08), ('Z', 0.06 * math.sin(w))])
        set_fk('Head', [('Y', 0.25 * math.sin(w * 0.5 + 0.3) + 0.4 * twitch(t, 0.7, 0.02)), ('Z', 0.05 * math.sin(w))])
        set_fk('Jaw', [('X', 0.12 + 0.05 * math.sin(2 * w))])
    elif anim == 'Run':
        set_fk('Hips', [('X', 0.06 * math.sin(2 * w)), ('Z', 0.05 * math.sin(w))], (0, 0, -0.04 + 0.03 * math.cos(2 * w)))
        set_fk('Spine', [('X', 0.06 + 0.05 * math.sin(2 * w + 0.5))])
        set_fk('Chest', [('X', 0.06), ('Z', -0.06 * math.sin(w))])
        set_fk('Neck', [('X', -0.22)])
        set_fk('Head', [('X', -0.1), ('Y', 0.06 * math.sin(w))])
        set_fk('Jaw', [('X', 0.25 + 0.08 * math.sin(2 * w))])
    elif anim == 'Sprint':
        set_fk('Hips', [('X', -0.14 * math.sin(w))], (0, 0, -0.02 + 0.06 * math.sin(w + 0.6)))
        set_fk('Spine', [('X', 0.16 * math.sin(w))])
        set_fk('Chest', [('X', 0.12 * math.sin(w + 0.4))])
        set_fk('Neck', [('X', -0.3 - 0.1 * math.sin(w + 1.0))])
        set_fk('Head', [('X', -0.1 * math.sin(w + 1.6))])
        set_fk('Jaw', [('X', 0.45 + 0.1 * math.sin(w))])
    else:  # WallCrawl / CeilingCrawl : corps plaque contre la surface
        ceil = anim == 'CeilingCrawl'
        p = stutter(t, *g['st']); w2 = 2 * pi * p
        set_fk('Hips', [('Z', 0.12 * math.sin(w2)), ('Y', 0.06 * math.sin(w2))], (0, 0, -g['lower']))
        set_fk('Spine', [('Z', -0.18 * math.sin(w2)), ('X', 0.08)])
        set_fk('Chest', [('Z', -0.16 * math.sin(w2)), ('X', 0.06)])
        set_fk('Neck', [('X', -0.42), ('Z', 0.2 * math.sin(w2) + 0.3 * twitch(t, 0.35, 0.015))])
        if ceil:
            set_fk('Head', [('Y', pi + 0.25 * math.sin(w * 0.5) + 0.5 * twitch(t, 0.6, 0.02)), ('X', -0.15)])
            set_fk('Jaw', [('X', 0.45 + 0.12 * math.sin(3 * w))])
        else:
            set_fk('Head', [('X', -0.2), ('Y', 0.3 * math.sin(w * 0.5) + 0.4 * twitch(t, 0.8, 0.02))])
            set_fk('Jaw', [('X', 0.2 + 0.06 * math.sin(2 * w))])
    for s, sx in SIDES:
        sh = 0.0
        if g is not None and anim not in ('Run',):
            sh = 0.06 * math.sin(w + (0 if s == 'L' else pi))
        set_fk('Clavicle.' + s, [('X', sh)])

arm.animation_data_create()
ANIMS = {'Idle': 72}
ANIMS.update({k: v['T'] for k, v in GAITS.items()})
actions = {}
for anim, T in ANIMS.items():
    for pb in PB:
        pb.location = V(); pb.rotation_quaternion = Quaternion(); pb.scale = V((1, 1, 1))
    act = bpy.data.actions.new(anim); act.use_fake_user = True
    arm.animation_data.action = act
    for f in range(T + 1):
        pose_frame(anim, f / T)
        for n in FK + CTRL:
            PB[n].keyframe_insert("location", frame=f, group=n)
            PB[n].keyframe_insert("rotation_quaternion", frame=f, group=n)
    act.use_frame_range = True; act.frame_start = 0; act.frame_end = T; act.use_cyclic = True
    actions[anim] = act
log['actions'] = {k: [a.frame_start, a.frame_end] for k, a in actions.items()}

arm.animation_data.action = actions['Idle']
scene.frame_start, scene.frame_end = 0, 72

# ---------------------------------------------------------------- export
bpy.ops.object.select_all(action='DESELECT')
bpy.ops.export_scene.fbx(
    filepath=OUT_FBX, use_selection=False, object_types={'ARMATURE', 'MESH'},
    apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y',
    use_armature_deform_only=True, add_leaf_bones=False, primary_bone_axis='Y', secondary_bone_axis='X',
    bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False,
    bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0,
    mesh_smooth_type='FACE', use_mesh_modifiers=True)
bpy.ops.wm.save_as_mainfile(filepath=OUT_BLEND)
log['fbx'] = OUT_FBX; log['blend'] = OUT_BLEND

if GUI:
    # Dans l'interface : on laisse la scene ouverte, animation Walk en lecture.
    arm.animation_data.action = actions['Walk']
    scene.frame_start, scene.frame_end = 0, ANIMS['Walk']
    scene.frame_set(0)
    for area in bpy.context.screen.areas if bpy.context.screen else []:
        if area.type == 'VIEW_3D':
            area.spaces[0].shading.type = 'MATERIAL'
    print("MONSTER_LOG", json.dumps(log))


def render_previews():
  bpy.ops.mesh.primitive_plane_add(size=6)
  cam_d = bpy.data.cameras.new("Cam"); cam = bpy.data.objects.new("Cam", cam_d); scene.collection.objects.link(cam)
  cam.location = (2.1, -2.3, 1.25); scene.camera = cam
  tgt = V((0, -0.25, 0.45)); cam.rotation_euler = (tgt - cam.location).to_track_quat('-Z', 'Y').to_euler()
  cam_d.lens = 40
  scene.render.engine = 'BLENDER_WORKBENCH'
  scene.display.shading.color_type = 'MATERIAL'
  scene.display.shading.show_shadows = True
  scene.display.shading.show_cavity = True
  scene.render.resolution_x, scene.render.resolution_y = 640, 480
  renders = []
  for anim, frac in (('Idle', 0.0), ('Walk', 0.3), ('Run', 0.3), ('Sprint', 0.3), ('WallCrawl', 0.4), ('CeilingCrawl', 0.4)):
      arm.animation_data.action = actions[anim]
      scene.frame_set(int(ANIMS[anim] * frac))
      scene.render.filepath = os.path.join(PREV, anim + ".png")
      bpy.ops.render.render(write_still=True)
      renders.append(scene.render.filepath)
  log['renders'] = renders
  with open(os.path.join(PREV, "log.json"), "w") as fh:
      json.dump(log, fh, indent=1)
  print("MONSTER_LOG", json.dumps(log))


if not GUI:
    render_previews()
