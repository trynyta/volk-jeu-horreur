"""Monstre realiste : sculpt anatomique procedural (high-poly), modele de jeu (low-poly) rigue et anime,
textures PBR cuites (albedo / roughness / normal / metallic-smoothness), export FBX pour Unity.
Lancer : blender -b --factory-startup --python build_monster.py
"""
import bpy, bmesh, math, json, os, sys, random
import numpy as np
from mathutils import Vector as V, Matrix, Quaternion
from mathutils.bvhtree import BVHTree

HERE = os.path.dirname(os.path.abspath(__file__))
ASSETS = os.path.join(os.path.dirname(HERE), "My project", "Assets", "Monster")
TEX = os.path.join(ASSETS, "Textures")
OUT_BLEND = os.path.join(HERE, "Monster.blend")
OUT_FBX = os.path.join(ASSETS, "Monster.fbx")
os.makedirs(TEX, exist_ok=True)
LOW_LEVEL, HIGH_LEVEL = 2, 4
random.seed(13)
log = {}
pi = math.pi

GUI = not bpy.app.background
if GUI:
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)
else:
    bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.render.fps = 30
vl = bpy.context.view_layer

# ------------------------------------------------------------------ GPU
def setup_gpu():
    try:
        prefs = bpy.context.preferences.addons['cycles'].preferences
        for t in ('OPTIX', 'CUDA', 'HIP', 'ONEAPI'):
            try:
                prefs.compute_device_type = t
            except Exception:
                continue
            prefs.get_devices()
            gpus = [d for d in prefs.devices if d.type == t]
            if gpus:
                for d in prefs.devices:
                    d.use = d.type == t
                scene.cycles.device = 'GPU'
                return t
    except Exception as e:
        return "CPU (%s)" % e
    return "CPU"

scene.render.engine = 'CYCLES'
log['device'] = setup_gpu()
TEX_RES = 4096 if not log['device'].startswith("CPU") else 2048

# ------------------------------------------------------------------ squelette de reference
J = {
    'P': V((0, 0.30, 0.70)), 'S1': V((0, 0.08, 0.86)), 'S2': V((0, -0.18, 0.98)),
    'C': V((0, -0.42, 0.98)), 'N': V((0, -0.58, 0.93)), 'H': V((0, -0.70, 0.88)),
    'HT': V((0, -0.95, 0.87)), 'J0': V((0, -0.72, 0.84)), 'J1': V((0, -0.91, 0.70)),
}
SIDES = (('L', 1), ('R', -1))
for s, sx in SIDES:
    J['Cl' + s] = V((0.03 * sx, -0.40, 0.96)); J['Sh' + s] = V((0.18 * sx, -0.48, 0.93))
    J['E' + s] = V((0.46 * sx, -0.42, 0.70)); J['W' + s] = V((0.40 * sx, -0.86, 0.10))
    J['HTp' + s] = V((0.42 * sx, -1.00, 0.05)); J['Hp' + s] = V((0.14 * sx, 0.32, 0.66))
    J['K' + s] = V((0.30 * sx, 0.02, 0.50)); J['A' + s] = V((0.24 * sx, 0.48, 0.14))
    J['T' + s] = V((0.26 * sx, 0.31, 0.04))

BONES = [  # nom, tete, queue, parent, connecte, deforme
    ("Root", V((0, 0, 0)), V((0, 0.25, 0)), None, False, False),
    ("Hips", J['P'], J['S1'], "Root", False, True),
    ("Spine", J['S1'], J['S2'], "Hips", True, True),
    ("Chest", J['S2'], J['C'], "Spine", True, True),
    ("Neck", J['C'], J['H'], "Chest", True, True),
    ("Head", J['H'], J['HT'], "Neck", True, True),
    ("Jaw", J['J0'], J['J1'], "Head", False, True),
]
for s, sx in SIDES:
    BONES += [
        ("Clavicle." + s, J['Cl' + s], J['Sh' + s], "Chest", False, True),
        ("UpperArm." + s, J['Sh' + s], J['E' + s], "Clavicle." + s, True, True),
        ("Forearm." + s, J['E' + s], J['W' + s], "UpperArm." + s, True, True),
        ("Hand." + s, J['W' + s], J['HTp' + s], "Forearm." + s, True, True),
        ("Thigh." + s, J['Hp' + s], J['K' + s], "Hips", False, True),
        ("Shin." + s, J['K' + s], J['A' + s], "Thigh." + s, True, True),
        ("Foot." + s, J['A' + s], J['T' + s], "Shin." + s, True, True),
        ("IK_Foot." + s, J['A' + s], J['T' + s], "Root", False, False),
        ("IK_Hand." + s, J['W' + s], J['HTp' + s], "Root", False, False),
    ]
DEF = [b for b in BONES if b[5]]
DEF_NAMES = [b[0] for b in DEF]
BA = np.array([list(b[1]) for b in DEF]); BB = np.array([list(b[2]) for b in DEF])

# ------------------------------------------------------------------ graphe du Skin modifier
verts, radii, edges, idx = [], [], [], {}
CLAWS, JOINTS = [], []   # (base, pointe) ; (centre, axe, sigma)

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

def digit(base_i, start, d, lengths, zs, rj, claw_len):
    """Doigt articule : phalanges fines, articulations noueuses, griffe."""
    prev_i, pos, cum = base_i, V(start), 0.0
    pts = []
    for L, z, r in zip(lengths, zs, rj):
        cum += L
        p = V(start) + d * cum; p.z = z
        i = addv(p, r)
        link(prev_i, i, 2, 0.72 if prev_i != base_i else 0.9)
        prev_i = i; pts.append(p)
        JOINTS.append((p, d.copy(), 0.012))
    tip = pts[-1] + d * claw_len; tip.z = 0.002
    t = addv(tip, 0.0012)
    link(prev_i, t, 2, 1.0)
    CLAWS.append((pts[-1], tip, rj[-1]))

node('P', 0.10); node('S1', 0.066); node('S2', 0.105); node('C', 0.12)
node('N', 0.036); node('H', 0.066); node('HT', 0.040); node('J1', 0.027)
link(idx['P'], idx['S1'], 3, 0.97); link(idx['S1'], idx['S2'], 3, 0.95)
link(idx['S2'], idx['C'], 3, 1.06); link(idx['C'], idx['N'], 2, 0.85)
link(idx['N'], idx['H'], 2, 0.9); link(idx['H'], idx['HT'], 4, 1.16); link(idx['H'], idx['J1'], 3, 0.95)

for s, sx in SIDES:
    node('Sh' + s, 0.042); node('E' + s, 0.036); node('W' + s, 0.024); node('HTp' + s, 0.026)
    node('Hp' + s, 0.06); node('K' + s, 0.044); node('A' + s, 0.028); node('T' + s, 0.024)
    link(idx['C'], idx['Sh' + s], 2, 0.9)
    link(idx['Sh' + s], idx['E' + s], 5, 0.78)
    link(idx['E' + s], idx['W' + s], 8, 0.72)
    link(idx['W' + s], idx['HTp' + s], 2, 1.0)
    link(idx['P'], idx['Hp' + s], 1)
    link(idx['Hp' + s], idx['K' + s], 5, 0.78)
    link(idx['K' + s], idx['A' + s], 6, 0.72)
    link(idx['A' + s], idx['T' + s], 2, 1.0)
    base = verts[idx['HTp' + s]]
    for ang, sc in ((-34, 0.92), (-11, 1.0), (11, 1.0), (34, 0.85)):
        d = Matrix.Rotation(math.radians(ang * sx), 3, 'Z') @ V((0, -1, 0))
        digit(idx['HTp' + s], base + d * 0.018, d, [0.02, 0.075 * sc, 0.055 * sc, 0.04 * sc],
              [0.045, 0.05, 0.035, 0.018], [0.012, 0.011, 0.0095, 0.0075], 0.045 * sc)
    d = Matrix.Rotation(math.radians(-62 * sx), 3, 'Z') @ V((0, -1, 0))
    tb = verts[idx['W' + s]].lerp(base, 0.55)
    digit(idx['HTp' + s], tb, d, [0.015, 0.05, 0.04], [0.04, 0.03, 0.015], [0.012, 0.01, 0.0075], 0.035)
    base = verts[idx['T' + s]]
    for ang in (-30, -10, 10, 30):
        d = Matrix.Rotation(math.radians(ang * sx), 3, 'Z') @ V((0, -1, 0))
        digit(idx['T' + s], base + d * 0.012, d, [0.015, 0.05, 0.035], [0.03, 0.028, 0.014],
              [0.012, 0.0105, 0.008], 0.035)

me = bpy.data.meshes.new("MonsterBase")
me.from_pydata([tuple(v) for v in verts], edges, [])
base_obj = bpy.data.objects.new("MonsterBase", me)
scene.collection.objects.link(base_obj)

def activate(o):
    bpy.ops.object.select_all(action='DESELECT') if bpy.context.mode == 'OBJECT' else None
    vl.objects.active = o; o.select_set(True)

activate(base_obj)
sk = base_obj.modifiers.new("Skin", 'SKIN'); sk.use_smooth_shade = True; sk.branch_smoothing = 0.3
for i, r in enumerate(radii):
    dd = me.skin_vertices[0].data[i]; dd.radius = (r, r); dd.use_root = (i == idx['P'])
bpy.ops.object.modifier_apply(modifier="Skin")
log['base_faces'] = len(me.polygons)

def subdivided(name, level):
    o = base_obj.copy(); o.data = base_obj.data.copy(); o.name = name; o.data.name = name
    scene.collection.objects.link(o); activate(o)
    m = o.modifiers.new("Sub", 'SUBSURF'); m.levels = level; m.render_levels = level
    bpy.ops.object.modifier_apply(modifier="Sub")
    return o

low = subdivided("MonsterBody", LOW_LEVEL)

# ------------------------------------------------------------------ outils numpy
def get_co(o):
    n = len(o.data.vertices); a = np.empty(n * 3)
    o.data.vertices.foreach_get('co', a); co = a.reshape(-1, 3)
    b = np.empty(n * 3); o.data.vertices.foreach_get('normal', b)
    return co, b.reshape(-1, 3)

def segdist(co, a, b):
    a = np.asarray(a, float); b = np.asarray(b, float); ab = b - a
    t = np.clip(((co - a) @ ab) / (ab @ ab), 0, 1)
    proj = a + t[:, None] * ab
    return np.linalg.norm(co - proj, axis=1), t, proj

def nearest_bone(co):
    D = np.stack([segdist(co, a, b)[0] for a, b in zip(BA, BB)], axis=1)
    return D, np.argmin(D, axis=1)

def smooth(x, a, b):
    t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)

# ------------------------------------------------------------------ points d'anatomie (accroches a la surface)
bm = bmesh.new(); bm.from_mesh(low.data); bvh0 = BVHTree.FromBMesh(bm)

def surf(origin, direction):
    hit, n, _, _ = bvh0.ray_cast(V(origin), V(direction).normalized())
    return (hit, n) if hit else (V(origin), V(direction).normalized())

FEAT = []
def pt(c, amp, s, bony=True, ring=None):
    FEAT.append(dict(k='pt', c=np.array(list(c)), amp=amp, s=s, bony=bony, ring=ring))
def seg(a, b, amp, s, bony=True):
    FEAT.append(dict(k='seg', a=np.array(list(a)), b=np.array(list(b)), amp=amp, s=s, bony=bony))

# colonne : apophyses epineuses
spine_pts = [J['P'], J['S1'], J['S2'], J['C'], J['N'], J['H']]
cum = [0.0]
for a, b in zip(spine_pts, spine_pts[1:]): cum.append(cum[-1] + (b - a).length)
def spine_at(u):
    for i in range(len(spine_pts) - 1):
        if u <= cum[i + 1] or i == len(spine_pts) - 2:
            t = (u - cum[i]) / (cum[i + 1] - cum[i]); a, b = spine_pts[i], spine_pts[i + 1]
            return a.lerp(b, max(0, min(1, t))), (b - a).normalized()
u = 0.04
while u < cum[-1] - 0.05:
    p, tg = spine_at(u)
    dors = tg.cross(V((1, 0, 0))).normalized()
    h, n = surf(p, dors)
    big = 1.0 if u < cum[3] else 0.7
    pt(h, 0.011 * big, 0.013)
    u += 0.042 if u < cum[3] else 0.036
log['vertebrae'] = sum(1 for f in FEAT)

EYES = []
for s, sx in SIDES:
    # omoplates
    h, n = surf(J['C'].lerp(J['S2'], 0.35), V((0.55 * sx, 0.1, 0.85)))
    FEAT.append(dict(k='pt', c=np.array(list(h)), amp=0.012, s=0.035, bony=True, plateau=True))
    h2, _ = surf(J['C'].lerp(J['S2'], 0.35) + V((0.02 * sx, 0, 0)), V((0.25 * sx, 0.1, 1)))
    seg(h2, h2 + V((0.01 * sx, 0.07, -0.01)), 0.006, 0.008)        # bord medial
    # bassin
    h, n = surf(J['P'].lerp(J['S1'], 0.2), V((0.8 * sx, 0, 0.55))); pt(h, 0.013, 0.022)
    h, n = surf(J['Hp' + s], V((1 * sx, 0.1, 0.1))); pt(h, 0.008, 0.02)        # trochanter
    # clavicule
    a, _ = surf(J['C'] + V((0.02 * sx, -0.04, 0)), V((0.2 * sx, -0.5, 0.8)))
    b, _ = surf(J['Sh' + s], V((0.1 * sx, -0.4, 1)))
    seg(a, b, 0.006, 0.009); pt(b, 0.007, 0.013)                    # acromion
    # coudes, genoux, poignets, chevilles
    for jn, p1, p2, amp in (('E', 'Sh', 'W', 0.011), ('K', 'Hp', 'A', 0.012)):
        jp = J[jn + s]; outv = (jp - (J[p1 + s] + J[p2 + s]) * 0.5).normalized()
        h, n = surf(jp, outv); pt(h, amp, 0.016)
        JOINTS.append((jp, ((J[p2 + s] - jp).normalized() + (jp - J[p1 + s]).normalized()).normalized(), 0.04))
    for jn, prv, nxt in (('W', 'E', 'HTp'), ('A', 'K', 'T')):
        jp = J[jn + s]; ax = (J[nxt + s] - J[prv + s]).normalized()
        side = ax.cross(V((0, 0, 1))).normalized()
        for sg in (1, -1):
            h, n = surf(jp, side * sg + V((0, 0, 0.3))); pt(h, 0.006, 0.009)
        JOINTS.append((jp, ax, 0.03))
    # cou : sterno-cleido-mastoidien
    a, _ = surf(J['H'] + V((0, 0.02, -0.01)), V((0.9 * sx, 0, -0.2)))
    b, _ = surf(J['C'] + V((0, -0.06, 0)), V((0.4 * sx, -0.6, -0.4)))
    seg(a, b, 0.007, 0.009, bony=False)
    # crane : orbites, arcades, pommettes, tempes, angle de machoire, narines
    eye_o = J['H'].lerp(J['HT'], 0.40) + V((0, 0, 0.014))
    h, n = surf(eye_o, V((0.62 * sx, -0.45, 0.5)))
    EYES.append((h.copy(), n.copy(), sx))
    pt(h, -0.013, 0.017, bony=False)
    pt(h, 0.004, 0.0045, bony=False, ring=0.019)                     # paupieres
    b, _ = surf(eye_o + V((0, 0.0, 0.03)), (h + V((0, 0.004, 0.022)) - eye_o)); pt(b, 0.008, 0.012)
    c, _ = surf(eye_o + V((0, 0.015, -0.02)), (h + V((0, 0.02, -0.024)) - eye_o)); pt(c, 0.007, 0.011)
    t, _ = surf(eye_o + V((0, 0.05, 0.0)), V((0.8 * sx, 0.1, 0.25))); pt(t, -0.006, 0.016, bony=False)
    jw, _ = surf(J['J0'] + V((0, -0.02, -0.02)), V((1 * sx, 0, -0.2))); pt(jw, 0.006, 0.012)
    ns, _ = surf(J['HT'] + V((0.008 * sx, 0.02, 0.0)), V((0.35 * sx, -0.25, 1.0)))
    seg(ns, ns + V((0.006 * sx, 0.014, 0.002)), -0.004, 0.0028, bony=False)          # narines en fente
    a, _ = surf(J['H'].lerp(J['HT'], 0.45), V((0.9 * sx, 0, -0.35)))
    b, _ = surf(J['H'].lerp(J['HT'], 0.92), V((0.9 * sx, -0.3, -0.35)))
    seg(a, b, 0.005, 0.007)                                                           # maxillaire
    a, _ = surf(J['H'].lerp(J['J1'], 0.35), V((0.9 * sx, 0, -0.5)))
    b, _ = surf(J['H'].lerp(J['J1'], 0.95), V((0.9 * sx, -0.2, -0.5)))
    seg(a, b, 0.005, 0.007)                                                           # mandibule
# crete sagittale + sternum + ventre creuse
a, _ = surf(J['H'], V((0, 0.1, 1))); b, _ = surf(J['H'].lerp(J['HT'], 0.5), V((0, 0, 1))); seg(a, b, 0.004, 0.006)
a, _ = surf(J['C'], V((0, -0.3, -1))); b, _ = surf(J['S2'], V((0, 0, -1))); seg(a, b, 0.005, 0.01)
h, _ = surf(J['S1'], V((0, 0, -1))); pt(h, -0.012, 0.045, bony=False)
bm.free()

# ------------------------------------------------------------------ sculpt (deplacement anatomique)
RIBM = None
def sculpt(o, high):
    global RIBM
    if high: RIBM = np.zeros(len(o.data.vertices))
    co, nr = get_co(o); n = len(co)
    disp = np.zeros(n); bony = np.zeros(n)
    for f in FEAT:
        d = np.linalg.norm(co - f['c'], axis=1) if f['k'] == 'pt' else segdist(co, f['a'], f['b'])[0]
        s, amp = f['s'], f['amp']
        if not high:
            s2 = max(s, 0.02); amp *= s / s2; s = s2
        if f.get('ring'):
            g = np.exp(-((d - f['ring']) / s) ** 2)
        else:
            g = np.exp(-(d / s) ** 2)
        if f.get('plateau'): g = np.clip(g * 1.7, 0, 1)
        disp += amp * g
        if f['bony'] and amp > 0: bony += amp * g
    D, nb = nearest_bone(co)
    bi = {nme: i for i, nme in enumerate(DEF_NAMES)}
    # muscles et tendons des membres
    for s, sx in SIDES:
        for bn, amp in (("UpperArm", 0.016), ("Forearm", 0.013), ("Thigh", 0.024), ("Shin", 0.015)):
            i = bi[bn + "." + s]; m = nb == i
            if not m.any(): continue
            a, b = BA[i], BB[i]; dd, t, proj = segdist(co[m], a, b)
            ax = (b - a) / np.linalg.norm(b - a)
            ref = np.cross(ax, [0, 0, 1.0]); ref /= np.linalg.norm(ref); ref2 = np.cross(ax, ref)
            v = co[m] - proj; phi = np.arctan2(v @ ref2, v @ ref)
            # deux chefs musculaires separes par un sillon
            h1 = np.exp(-((t - 0.28) / 0.17) ** 2) * (0.5 + 0.5 * np.cos(phi - 1.2)) ** 2
            h2 = np.exp(-((t - 0.36) / 0.2) ** 2) * (0.5 + 0.5 * np.cos(phi + 1.4)) ** 2
            belly = amp * (h1 + 0.8 * h2)
            belly -= 0.007 * np.exp(-((t - 0.9) / 0.08) ** 2) + 0.004 * np.exp(-((t - 0.06) / 0.05) ** 2)
            if high and bn in ("Forearm", "Shin", "UpperArm", "Thigh"):
                for pk in (0.35, 1.1, 1.9, -0.6, -1.5):
                    da = np.angle(np.exp(1j * (phi - pk)))
                    belly += 0.0042 * np.exp(-(da / 0.11) ** 2) * smooth(t, 0.45, 0.85)
            disp[m] += belly
    # cotes
    if high or True:
        ids = [bi["Spine"], bi["Chest"]]; L1 = np.linalg.norm(BB[ids[0]] - BA[ids[0]]); L2 = np.linalg.norm(BB[ids[1]] - BA[ids[1]])
        for k, i in enumerate(ids):
            m = nb == i
            a, b = BA[i], BB[i]; dd, t, proj = segdist(co[m], a, b)
            ax = (b - a) / np.linalg.norm(b - a); dors = np.cross(ax, [1.0, 0, 0]); dors /= np.linalg.norm(dors)
            v = co[m] - proj; vn = v / np.maximum(np.linalg.norm(v, axis=1)[:, None], 1e-6)
            cphi = vn @ dors
            uu = t * (L1 if k == 0 else L2) + (0 if k == 0 else L1)
            side = np.exp(-((cphi + 0.15) / 0.62) ** 4)
            rmask = smooth(uu, 0.07, 0.14) * (1 - smooth(uu, L1 + L2 - 0.05, L1 + L2 - 0.01))
            phase = (uu + 0.055 * (1 - cphi)) / 0.031
            ridge = (0.5 + 0.5 * np.cos(2 * pi * phase)) ** 5
            r = 0.0065 * (ridge - 0.22) * side * rmask * (1.0 if high else 0.35)
            disp[m] += r; bony[m] += np.clip(r, 0, None)
            if high: RIBM[np.where(m)[0]] = np.maximum(RIBM[np.where(m)[0]], side * rmask)
    co2 = co + nr * disp[:, None]
    o.data.vertices.foreach_set('co', co2.ravel()); o.data.update()
    return co2, nr, nb, np.clip(bony / 0.008, 0, 1)

sculpt(low, False)

# ------------------------------------------------------------------ yeux et dents (sur le low sculpte)
bm = bmesh.new(); bm.from_mesh(low.data); bvh1 = BVHTree.FromBMesh(bm)
def surf1(origin, direction):
    hit, n, _, _ = bvh1.ray_cast(V(origin), V(direction).normalized())
    return hit, n

PARTS = []
def make_part(name, build, mat_index, group):
    pm = bpy.data.meshes.new(name); pbm = bmesh.new()
    extra = build(pbm)
    for f in pbm.faces:
        f.material_index = mat_index; f.smooth = True
    pbm.to_mesh(pm); pbm.free()
    o = bpy.data.objects.new(name, pm); scene.collection.objects.link(o)
    PARTS.append((o, group, extra))
    return o

for (h, n, sx) in EYES:
    gaze = (n * 0.55 + V((0, -1, 0)) * 0.45 + V((0.0, 0, 0.05))).normalized()
    c = h - n * 0.016
    def build_eye(b, c=c, gaze=gaze):
        r = bmesh.ops.create_uvsphere(b, u_segments=40, v_segments=24, radius=0.0165)
        rot = gaze.to_track_quat('Z', 'Y').to_matrix().to_4x4()
        bmesh.ops.transform(b, matrix=Matrix.Translation(c) @ rot, verts=r['verts'])
        return dict(center=c, gaze=gaze)
    make_part("Eye", build_eye, 1, "Head")

def build_teeth(specs):
    def b(pbm):
        lay = pbm.verts.layers.float.new("toothgrad")
        for base, d, ln, r1, r2 in specs:
            r = bmesh.ops.create_cone(pbm, cap_ends=True, segments=8, radius1=r1, radius2=r2, depth=ln)
            rot = d.to_track_quat('Z', 'Y').to_matrix().to_4x4()
            M = Matrix.Translation(base + d * (ln * 0.5 - 0.008)) @ rot
            vs = [v for v in r['verts'] if v.is_valid]
            for v in vs:
                v[lay] = min(1.0, max(0.0, (v.co.z + ln / 2) / ln))
            bmesh.ops.transform(pbm, matrix=M, verts=vs)
        return None
    return b

def head_axis(t): return J['H'].lerp(J['HT'], t)
upper, lower = [], []
for s, sx in SIDES:
    for i in range(10):
        t = (i + random.uniform(-0.25, 0.25)) / 9.0
        x = 0.027 * sx * (1 - 0.5 * t)
        hit, n = surf1(head_axis(0.27 + 0.66 * t), V((x * 6, 0, -1)))
        if not hit or random.random() < 0.1: continue
        canine = math.exp(-((t - 0.25) / 0.08) ** 2)
        ln = random.uniform(0.022, 0.036) + 0.02 * canine
        d = (V((0, 0.15, -1)) + V((random.uniform(-.25, .25), random.uniform(-.2, .2), 0))).normalized()
        broken = random.random() < 0.18
        upper.append((hit, d, ln * (0.6 if broken else 1), random.uniform(0.0042, 0.0068) + 0.0015 * canine,
                      0.0018 if broken else 0.0003))
    for i in range(8):
        t = (i + random.uniform(-0.25, 0.25)) / 7.0
        x = 0.022 * sx * (1 - 0.4 * t)
        hit, n = surf1(J['H'].lerp(J['J1'], 0.38 + 0.58 * t), V((x * 6, 0, 1)))
        if not hit or random.random() < 0.12: continue
        d = (V((0, -0.12, 1)) + V((random.uniform(-.3, .3), random.uniform(-.2, .2), 0))).normalized()
        broken = random.random() < 0.2
        lower.append((hit, d, random.uniform(0.018, 0.032) * (0.6 if broken else 1),
                      random.uniform(0.0038, 0.006), 0.0018 if broken else 0.0003))
bm.free()
make_part("TeethUpper", build_teeth(upper), 2, "Head")
make_part("TeethLower", build_teeth(lower), 2, "Jaw")
log['teeth'] = len(upper) + len(lower)

# ------------------------------------------------------------------ high-poly + masques pour les materiaux
high = subdivided("Monster_HighPoly", HIGH_LEVEL)
co, nr, nb, bony = sculpt(high, True)
activate(high)
m = high.modifiers.new("Micro", 'DISPLACE'); tx = bpy.data.textures.new("micro", 'CLOUDS')
tx.noise_scale = 0.025; m.texture = tx; m.strength = 0.0025; m.mid_level = 0.5
bpy.ops.object.modifier_apply(modifier="Micro")
log['high_faces'] = len(high.data.polygons)

bi = {nme: i for i, nme in enumerate(DEF_NAMES)}
# gencives / levres
gum = np.zeros(len(co))
hm = nb == bi["Head"]
ht = np.clip((co[:, 1] - J['H'].y) / (J['HT'].y - J['H'].y), 0, 1)
axz = J['H'].z + (J['HT'].z - J['H'].z) * ht
gum += hm * smooth(-nr[:, 2], 0.45, 0.75) * smooth(-co[:, 1], 0.745, 0.775) * smooth(axz - co[:, 2], 0.018, 0.03)
jm = nb == bi["Jaw"]
jt = np.clip((co[:, 1] - J['H'].y) / (J['J1'].y - J['H'].y), 0, 1)
jz = J['H'].z + (J['J1'].z - J['H'].z) * jt
gum += jm * smooth(nr[:, 2], 0.5, 0.8) * smooth(-co[:, 1], 0.73, 0.76) * smooth(co[:, 2] - jz, 0.008, 0.018)
gum = np.clip(gum, 0, 1)
# griffes
claw = np.zeros(len(co))
for a, b, r in CLAWS:
    d, t, _ = segdist(co, a, b)
    claw = np.maximum(claw, smooth(t, 0.0, 0.18) * (d < r + 0.006))
# articulations : masque + coordonnee axiale (rides)
jmask = np.zeros(len(co)); axial = np.zeros(len(co)); best = np.full(len(co), 1e9)
for c, ax, sg in JOINTS:
    c = np.array(list(c)); ax = np.array(list(ax))
    d = np.linalg.norm(co - c, axis=1); nd = d / sg
    jmask = np.maximum(jmask, np.exp(-nd ** 2))
    sel = nd < best; best[sel] = nd[sel]; axial[sel] = ((co - c) @ ax)[sel]
for c, sg in ((J['S1'], 0.06), (J['N'], 0.05)):
    c = np.array(list(c)); d = np.linalg.norm(co - c, axis=1)
    e = np.exp(-(d / sg) ** 2); jmask = np.maximum(jmask, e * 0.8)
    sel = d / sg < best; best[sel] = d[sel] / sg; axial[sel] = co[sel, 1]

def set_attr(mesh, name, arr, vec=False):
    a = mesh.attributes.new(name, 'FLOAT_VECTOR' if vec else 'FLOAT', 'POINT')
    a.data.foreach_set('vector' if vec else 'value', np.asarray(arr, np.float32).ravel())

# cavites (creux) calculees sur la geometrie : remplace l'AO, faussee par le low-poly pendant le bake
hco, hnr = get_co(high)
ne = len(high.data.edges); ev = np.empty(ne * 2, np.int64); high.data.edges.foreach_get('vertices', ev); ev = ev.reshape(-1, 2)
cavity = np.zeros(len(hco))
lap_src = hco.copy()
for it in range(3):
    acc = np.zeros_like(lap_src); deg = np.zeros(len(lap_src))
    np.add.at(acc, ev[:, 0], lap_src[ev[:, 1]]); np.add.at(acc, ev[:, 1], lap_src[ev[:, 0]])
    np.add.at(deg, ev[:, 0], 1); np.add.at(deg, ev[:, 1], 1)
    lap_src = acc / np.maximum(deg, 1)[:, None]
conc = np.einsum('ij,ij->i', lap_src - hco, hnr)
cavity = np.clip(conc / max(np.percentile(np.abs(conc), 97), 1e-6), 0, 1)
cavity = cavity * (1 - 0.85 * RIBM)  # pas de saleté en traînées dans les creux des côtes
set_attr(high.data, "cavity", cavity)
set_attr(high.data, "rest", co, True)
for nme, arr in (("bony", bony), ("gum", gum), ("claw", claw), ("joint", jmask), ("axial", axial)):
    set_attr(high.data, nme, arr)

# yeux : coordonnee iris ; pieces : coordonnees de repos
for o, grp, extra in PARTS:
    pc, _ = get_co(o)
    set_attr(o.data, "rest", pc, True)
    if extra:
        c = np.array(list(extra['center'])); g = np.array(list(extra['gaze']))
        v = pc - c; v /= np.linalg.norm(v, axis=1)[:, None]
        set_attr(o.data, "iris", (1 - v @ g) / 2)

# ------------------------------------------------------------------ materiaux proceduraux
class NB:
    def __init__(self, mat):
        self.nt = mat.node_tree; self.nt.nodes.clear(); self.x = 0
    def n(self, typ, **kw):
        nd = self.nt.nodes.new(typ)
        for k, v in kw.items():
            setattr(nd, k, v)
        return nd
    def L(self, a, b): self.nt.links.new(a, b)
    def attr(self, name):
        return self.n('ShaderNodeAttribute', attribute_name=name)
    def noise(self, vec, scale, detail=4.0, rough=0.5):
        nd = self.n('ShaderNodeTexNoise'); self.L(vec, nd.inputs['Vector'])
        nd.inputs['Scale'].default_value = scale; nd.inputs['Detail'].default_value = detail
        nd.inputs['Roughness'].default_value = rough
        return nd
    def vor(self, vec, scale, feature='F1', rand=1.0):
        nd = self.n('ShaderNodeTexVoronoi', feature=feature); self.L(vec, nd.inputs['Vector'])
        nd.inputs['Scale'].default_value = scale; nd.inputs['Randomness'].default_value = rand
        return nd
    def mr(self, val, a, b, c=0.0, d=1.0):
        nd = self.n('ShaderNodeMapRange', clamp=True); self.inp(nd.inputs['Value'], val)
        nd.inputs['From Min'].default_value = a; nd.inputs['From Max'].default_value = b
        nd.inputs['To Min'].default_value = c; nd.inputs['To Max'].default_value = d
        return nd.outputs['Result']
    def math(self, op, a, b=0.0, clamp=False):
        nd = self.n('ShaderNodeMath', operation=op, use_clamp=clamp)
        self.inp(nd.inputs[0], a); self.inp(nd.inputs[1], b); return nd.outputs[0]
    def inp(self, sock, v):
        if isinstance(v, bpy.types.NodeSocket): self.L(v, sock)
        else: sock.default_value = v
    def mixc(self, fac, a, b):
        nd = self.n('ShaderNodeMix', data_type='RGBA'); self.inp(nd.inputs[0], fac)
        self.inp(nd.inputs[6], a if isinstance(a, bpy.types.NodeSocket) else (*a, 1))
        self.inp(nd.inputs[7], b if isinstance(b, bpy.types.NodeSocket) else (*b, 1))
        return nd.outputs[2]
    def mixf(self, fac, a, b):
        nd = self.n('ShaderNodeMix', data_type='FLOAT'); self.inp(nd.inputs[0], fac)
        self.inp(nd.inputs[2], a); self.inp(nd.inputs[3], b); return nd.outputs[0]
    def bump(self, height, strength, dist, normal=None):
        nd = self.n('ShaderNodeBump'); self.inp(nd.inputs['Height'], height)
        nd.inputs['Strength'].default_value = strength; nd.inputs['Distance'].default_value = dist
        if normal is not None: self.L(normal, nd.inputs['Normal'])
        return nd.outputs['Normal']
    def vadd_scaled(self, base, vec, scale, sub=0.5):
        s = self.n('ShaderNodeVectorMath', operation='SUBTRACT'); self.L(vec, s.inputs[0]); s.inputs[1].default_value = (sub,) * 3
        m = self.n('ShaderNodeVectorMath', operation='SCALE'); self.L(s.outputs[0], m.inputs[0]); m.inputs['Scale'].default_value = scale
        a = self.n('ShaderNodeVectorMath', operation='ADD'); self.L(base, a.inputs[0]); self.L(m.outputs[0], a.inputs[1])
        return a.outputs[0]
    def bsdf(self):
        b = self.n('ShaderNodeBsdfPrincipled'); o = self.n('ShaderNodeOutputMaterial')
        self.L(b.outputs[0], o.inputs['Surface']); return b

def new_mat(name):
    m = bpy.data.materials.new(name)
    try: m.use_nodes = True
    except Exception: pass
    return m

def skin_material():
    mat = new_mat("Monster_Skin_Procedural"); g = NB(mat); b = g.bsdf()
    rest = g.attr("rest").outputs['Vector']
    A = lambda n: g.attr(n).outputs['Fac']
    bony, gum, claw, joint, axial = A("bony"), A("gum"), A("claw"), A("joint"), A("axial")
    mott = g.noise(rest, 7, 6, 0.55).outputs['Fac']
    col = g.mixc(g.mr(mott, 0.35, 0.65), (0.27, 0.235, 0.235), (0.47, 0.39, 0.37))
    blot = g.noise(rest, 2.5, 3).outputs['Fac']
    col = g.mixc(g.mr(blot, 0.42, 0.7, 0, 0.7), col, (0.40, 0.22, 0.24))
    col = g.mixc(g.mr(g.noise(rest, 1.6, 2).outputs['Fac'], 0.45, 0.68, 0, 0.75), col, (0.20, 0.20, 0.22))
    col = g.mixc(g.mr(g.noise(rest, 22, 5).outputs['Fac'], 0.5, 0.75, 0, 0.35), col, (0.25, 0.18, 0.17))
    # veines : lignes de niveau d'un bruit deforme -> traces sinueux et ramifies
    def isoline(scale, width, detail, distort, strength=1.0):
        nd = g.noise(rest, scale, detail, 0.45); nd.inputs['Distortion'].default_value = distort
        d = g.math('ABSOLUTE', g.math('SUBTRACT', nd.outputs['Fac'], 0.5))
        return g.mr(d, 0.0, width, strength, 0)
    v1 = isoline(2.4, 0.010, 2.5, 0.8)
    v2 = isoline(6.0, 0.007, 2.0, 1.2, 0.55)
    vmask = g.math('MULTIPLY', g.mr(g.noise(rest, 1.8).outputs['Fac'], 0.42, 0.6),
                   g.math('SUBTRACT', 1.0, g.math('MULTIPLY', bony, 0.8)))
    vein = g.math('MULTIPLY', g.math('ADD', v1, g.math('MULTIPLY', v2, g.mr(g.noise(rest, 3.0).outputs['Fac'], 0.45, 0.6)), True), vmask)
    col = g.mixc(g.math('MULTIPLY', vein, 0.8), col, (0.22, 0.22, 0.36))
    col = g.mixc(g.math('MULTIPLY', joint, 0.35), col, (0.52, 0.28, 0.28))
    col = g.mixc(g.math('MULTIPLY', bony, 0.4), col, (0.58, 0.52, 0.46))
    scl = isoline(1.1, 0.005, 1.0, 0.3)
    scar = g.math('MULTIPLY', scl, g.mr(g.noise(rest, 1.1).outputs['Fac'], 0.6, 0.65))
    col = g.mixc(g.math('MULTIPLY', scar, 0.75), col, (0.66, 0.43, 0.43))
    cav = g.mr(A("cavity"), 0.05, 0.6)
    sep = g.n('ShaderNodeSeparateXYZ'); g.L(rest, sep.inputs[0])
    lowz = g.mr(sep.outputs['Z'], 0.0, 0.4, 1, 0)
    patch = g.mr(g.noise(rest, 3.5, 8).outputs['Fac'], 0.44, 0.66)
    dirt = g.math('ADD', g.math('MULTIPLY', cav, 0.9), g.math('MULTIPLY', patch, g.math('ADD', g.math('MULTIPLY', lowz, 0.7), 0.2)), True)
    col = g.mixc(g.math('MULTIPLY', dirt, 0.85), col, (0.09, 0.07, 0.05))
    gcol = g.mixc(g.mr(gum, 0.25, 0.85), (0.27, 0.13, 0.14), (0.33, 0.055, 0.06))
    col = g.mixc(g.mr(gum, 0.0, 0.3), col, gcol)
    ccol = g.mixc(g.noise(rest, 40, 3).outputs['Fac'], (0.04, 0.035, 0.03), (0.17, 0.13, 0.09))
    col = g.mixc(claw, col, ccol)
    g.L(col, b.inputs['Base Color'])
    rough = g.mr(g.noise(rest, 5).outputs['Fac'], 0.3, 0.7, 0.42, 0.66)
    rough = g.mixf(g.math('MULTIPLY', g.mr(g.noise(rest, 2.2).outputs['Fac'], 0.55, 0.7), 0.6), rough, 0.22)
    rough = g.mixf(g.math('MULTIPLY', dirt, 0.6), rough, 0.85)
    rough = g.mixf(gum, rough, 0.1); rough = g.mixf(claw, rough, 0.32)
    g.L(rough, b.inputs['Roughness'])
    sss = g.mixf(gum, 0.18, 0.35); sss = g.mixf(claw, sss, 0.0)
    g.L(sss, b.inputs['Subsurface Weight'])
    b.inputs['Subsurface Radius'].default_value = (1.0, 0.35, 0.2); b.inputs['Subsurface Scale'].default_value = 0.005
    g.L(g.math('MULTIPLY', gum, 0.8), b.inputs['Coat Weight']); b.inputs['Coat Roughness'].default_value = 0.05
    nrm = g.bump(g.vor(rest, 350).outputs['Distance'], 0.12, 0.0004)
    nrm = g.bump(g.noise(rest, 120, 6).outputs['Fac'], 0.15, 0.0005, nrm)
    wr = g.math('SINE', g.math('ADD', g.math('MULTIPLY', axial, 330), g.math('MULTIPLY', g.noise(rest, 30).outputs['Fac'], 4)))
    nrm = g.bump(g.math('MULTIPLY', g.mr(wr, -1, 1), joint), 0.55, 0.0008, nrm)
    nrm = g.bump(vein, 0.3, 0.0006, nrm)
    nrm = g.bump(g.math('SUBTRACT', 1.0, scar), 0.5, 0.0006, nrm)
    crack = g.mr(g.vor(rest, 110, 'DISTANCE_TO_EDGE').outputs['Distance'], 0, 0.02, 0, 1)
    nrm = g.bump(g.math('MULTIPLY', crack, claw), 0.6, 0.0004, nrm)
    g.L(nrm, b.inputs['Normal'])
    return mat

def eye_material():
    mat = new_mat("Monster_Eye_Procedural"); g = NB(mat); b = g.bsdf()
    rest = g.attr("rest").outputs['Vector']; iris = g.attr("iris").outputs['Fac']
    ramp = g.n('ShaderNodeValToRGB'); g.L(iris, ramp.inputs[0]); el = ramp.color_ramp.elements
    stops = [(0.0, (0.10, 0.11, 0.11)), (0.022, (0.13, 0.14, 0.14)), (0.03, (0.60, 0.64, 0.64)),
             (0.10, (0.48, 0.53, 0.54)), (0.13, (0.22, 0.22, 0.20)), (0.15, (0.78, 0.70, 0.57)), (1.0, (0.66, 0.50, 0.42))]
    el[0].position, el[0].color = stops[0][0], (*stops[0][1], 1)
    el[1].position, el[1].color = stops[-1][0], (*stops[-1][1], 1)
    for p, c in stops[1:-1]:
        e = el.new(p); e.color = (*c, 1)
    col = g.mixc(g.math('MULTIPLY', g.mr(g.noise(rest, 300, 4).outputs['Fac'], 0.4, 0.7), g.mr(iris, 0.0, 0.14, 0.5, 0.2)),
                 ramp.outputs['Color'], (0.75, 0.78, 0.78))
    veins = g.mr(g.vor(g.vadd_scaled(rest, g.noise(rest, 150, 2).outputs['Color'], 0.01), 90, 'DISTANCE_TO_EDGE').outputs['Distance'], 0, 0.006, 1, 0)
    col = g.mixc(g.math('MULTIPLY', veins, g.mr(iris, 0.16, 0.45, 0, 0.85)), col, (0.55, 0.05, 0.04))
    col = g.mixc(g.mr(iris, 0.3, 0.7, 0, 0.5), col, (0.62, 0.28, 0.24))
    g.L(col, b.inputs['Base Color'])
    b.inputs['Roughness'].default_value = 0.04; b.inputs['Coat Weight'].default_value = 1.0
    b.inputs['Coat Roughness'].default_value = 0.02; b.inputs['Subsurface Weight'].default_value = 0.2
    b.inputs['Subsurface Scale'].default_value = 0.004
    return mat

def teeth_material():
    mat = new_mat("Monster_Teeth_Procedural"); g = NB(mat); b = g.bsdf()
    rest = g.attr("rest").outputs['Vector']; tg = g.attr("toothgrad").outputs['Fac']
    ramp = g.n('ShaderNodeValToRGB'); g.L(tg, ramp.inputs[0]); el = ramp.color_ramp.elements
    el[0].position, el[0].color = 0.0, (0.22, 0.10, 0.07, 1)
    el[1].position, el[1].color = 1.0, (0.78, 0.70, 0.52, 1)
    e = el.new(0.28); e.color = (0.52, 0.40, 0.24, 1)
    col = g.mixc(g.mr(g.noise(rest, 60, 5).outputs['Fac'], 0.45, 0.75, 0, 0.5), ramp.outputs['Color'], (0.38, 0.28, 0.14))
    g.L(col, b.inputs['Base Color'])
    b.inputs['Roughness'].default_value = 0.3; b.inputs['Coat Weight'].default_value = 0.6
    b.inputs['Subsurface Weight'].default_value = 0.1; b.inputs['Subsurface Scale'].default_value = 0.003
    return mat

M_SKIN, M_EYE, M_TEETH = skin_material(), eye_material(), teeth_material()

# pieces : une copie pour le high (objet separe pendant le bake), les originales pour le low
def join_into(target, objs):
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs: o.select_set(True)
    target.select_set(True); vl.objects.active = target
    bpy.ops.object.join()

for m_ in (M_SKIN, M_EYE, M_TEETH): high.data.materials.append(m_)
high_parts = []
for o, grp, extra in PARTS:
    for m_ in (M_SKIN, M_EYE, M_TEETH): o.data.materials.append(m_)
    c = o.copy(); c.data = o.data.copy(); scene.collection.objects.link(c)
    high_parts.append(c)
hp = high_parts[0]
if len(high_parts) > 1: join_into(hp, high_parts[1:])
hp.name = "Monster_HighPoly_Parts"

# ------------------------------------------------------------------ low-poly : poids, pieces, UV
def weight(o):
    co, _ = get_co(o); D, _ = nearest_bone(co)
    order = np.argsort(D, axis=1)[:, :3]
    d3 = np.take_along_axis(D, order, axis=1)
    w = 1.0 / (d3 ** 5 + 1e-12); w /= w.sum(axis=1, keepdims=True)
    w[w < 0.03] = 0; w /= w.sum(axis=1, keepdims=True)
    groups = {n: o.vertex_groups.new(name=n) for n in DEF_NAMES}
    for vi in range(len(co)):
        for k in range(3):
            if w[vi, k] > 0:
                groups[DEF_NAMES[order[vi, k]]].add([vi], float(w[vi, k]), 'REPLACE')

weight(low)
for m_ in (M_SKIN, M_EYE, M_TEETH): low.data.materials.append(m_)
n_body = len(low.data.vertices)
for o, grp, extra in PARTS:
    vg = o.vertex_groups.new(name=grp); vg.add(list(range(len(o.data.vertices))), 1.0, 'REPLACE')
join_into(low, [p[0] for p in PARTS])
log['low_tris'] = sum(len(p.vertices) - 2 for p in low.data.polygons)
log['high_tris'] = sum(len(p.vertices) - 2 for p in high.data.polygons)

activate(low)
bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
bpy.ops.uv.smart_project(angle_limit=math.radians(60), island_margin=0.003, scale_to_bounds=True)
bpy.ops.mesh.select_all(action='DESELECT')
bpy.ops.object.mode_set(mode='OBJECT')
for p in low.data.polygons:
    p.select = p.vertices[0] >= n_body
bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.separate(type='SELECTED'); bpy.ops.object.mode_set(mode='OBJECT')
low_parts = [o for o in bpy.context.selected_objects if o is not low][0]
low_parts.name = "MonsterParts_tmp"

# ------------------------------------------------------------------ bake
def new_img(name, noncolor, alpha=False):
    im = bpy.data.images.new(name, TEX_RES, TEX_RES, alpha=alpha)
    if noncolor: im.colorspace_settings.name = 'Non-Color'
    return im

bake_mat = new_mat("Bake_Target"); g = NB(bake_mat); g.bsdf()
img_node = g.n('ShaderNodeTexImage'); bake_mat.node_tree.nodes.active = img_node
for i in range(len(low.data.materials)): low.data.materials[i] = bake_mat
part_nodes = []
for m_ in (M_EYE, M_TEETH):
    t = m_.node_tree.nodes.new('ShaderNodeTexImage'); m_.node_tree.nodes.active = t; part_nodes.append(t)

scene.render.bake.cage_extrusion = 0.012
scene.render.bake.max_ray_distance = 0.05
IMG = {}
for key, typ, nc, kw in (("Albedo", 'DIFFUSE', False, dict(pass_filter={'COLOR'})),
                         ("Roughness", 'ROUGHNESS', True, {}),
                         ("Normal", 'NORMAL', True, dict(normal_space='TANGENT'))):
    scene.cycles.samples = 4 if key == "Albedo" else 1
    im = new_img("Monster_" + key, nc); img_node.image = im
    bpy.ops.object.select_all(action='DESELECT')
    high.select_set(True); low.select_set(True); vl.objects.active = low
    scene.render.bake.use_selected_to_active = True; scene.render.bake.margin = 16
    bpy.ops.object.bake(type=typ, **kw)
    pim = new_img("parts_" + key, nc, alpha=True); pim.generated_color = (0, 0, 0, 0)
    for t in part_nodes: t.image = pim
    bpy.ops.object.select_all(action='DESELECT')
    low_parts.select_set(True); vl.objects.active = low_parts
    scene.render.bake.use_selected_to_active = False; scene.render.bake.margin = 3
    bpy.ops.object.bake(type=typ, **kw)
    A_ = np.array(im.pixels[:], np.float32).reshape(-1, 4)
    P_ = np.array(pim.pixels[:], np.float32).reshape(-1, 4)
    m = P_[:, 3] > 0.5; A_[m, :3] = P_[m, :3]; A_[:, 3] = 1.0
    im.pixels.foreach_set(A_.ravel())
    im.filepath_raw = os.path.join(TEX, "Monster_%s.png" % key); im.file_format = 'PNG'; im.save()
    bpy.data.images.remove(pim)
    IMG[key] = im
for m_, t in zip((M_EYE, M_TEETH), part_nodes): m_.node_tree.nodes.remove(t)
r = np.array(IMG["Roughness"].pixels[:], dtype=np.float32).reshape(-1, 4)
ms = np.zeros_like(r); ms[:, 3] = 1.0 - r[:, 0]
msi = new_img("Monster_MetallicSmoothness", True, alpha=True); msi.pixels.foreach_set(ms.ravel())
msi.filepath_raw = os.path.join(TEX, "Monster_MetallicSmoothness.png"); msi.file_format = 'PNG'; msi.save()
log['textures'] = TEX_RES

join_into(low, [low_parts])
join_into(high, [hp])

# materiau final (jeu) utilisant les textures cuites
fin = new_mat("Monster_Baked"); g = NB(fin); b = g.bsdf()
def tex(im):
    t = g.n('ShaderNodeTexImage'); t.image = im; return t
g.L(tex(IMG["Albedo"]).outputs['Color'], b.inputs['Base Color'])
g.L(tex(IMG["Roughness"]).outputs['Color'], b.inputs['Roughness'])
nm = g.n('ShaderNodeNormalMap'); g.L(tex(IMG["Normal"]).outputs['Color'], nm.inputs['Color']); g.L(nm.outputs[0], b.inputs['Normal'])
nm.inputs['Strength'].default_value = 1.6
b.inputs['Subsurface Weight'].default_value = 0.15
b.inputs['Subsurface Radius'].default_value = (1.0, 0.35, 0.2); b.inputs['Subsurface Scale'].default_value = 0.005
low.data.materials.clear(); low.data.materials.append(fin)
for p in low.data.polygons: p.material_index = 0
bpy.data.materials.remove(bake_mat)

# ------------------------------------------------------------------ collections
def coll(name):
    c = bpy.data.collections.new(name); scene.collection.children.link(c); return c
c_game, c_sculpt = coll("Monster_Game"), coll("Monster_Sculpt_HighPoly")
def move(o, c):
    for uc in list(o.users_collection): uc.objects.unlink(o)
    c.objects.link(o)
move(high, c_sculpt)
bpy.data.objects.remove(base_obj, do_unlink=True)

# ------------------------------------------------------------------ armature
arm_data = bpy.data.armatures.new("MonsterRig")
arm = bpy.data.objects.new("Monster", arm_data); c_game.objects.link(arm)
move(low, c_game)
arm_data.display_type = 'STICK'
bpy.ops.object.select_all(action='DESELECT'); activate(arm)
bpy.ops.object.mode_set(mode='EDIT')
for name, h, t, par, con, dfm in BONES:
    eb = arm_data.edit_bones.new(name); eb.head = h; eb.tail = t; eb.roll = 0
    if par: eb.parent = arm_data.edit_bones[par]; eb.use_connect = con
    eb.use_deform = dfm
bpy.ops.object.mode_set(mode='OBJECT')
arm_data.bones["Root"].use_deform = True
PB = arm.pose.bones
for s, _ in SIDES:
    for chain_end, ctrl, end in (("Shin.", "IK_Foot.", "Foot."), ("Forearm.", "IK_Hand.", "Hand.")):
        c = PB[chain_end + s].constraints.new('IK'); c.target = arm; c.subtarget = ctrl + s; c.chain_count = 2
        rc = PB[end + s].constraints.new('COPY_ROTATION'); rc.target = arm; rc.subtarget = ctrl + s
low.parent = arm
am = low.modifiers.new("Armature", 'ARMATURE'); am.object = arm

# ------------------------------------------------------------------ animations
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

def stutter(p, a, n): return p + a * math.sin(2 * pi * n * p) / (2 * pi * n)

def twitch(t, c, w=0.012):
    d = min(abs(t - c), 1 - abs(t - c)); return math.exp(-(d / w) ** 2)

GAITS = {
    'Walk': dict(T=36, duty=0.72, L=0.34, h=0.09, off={'IK_Foot.L': 0.0, 'IK_Hand.L': 0.25, 'IK_Foot.R': 0.5, 'IK_Hand.R': 0.75}),
    'Run': dict(T=22, duty=0.42, L=0.62, h=0.15, off={'IK_Foot.L': 0.0, 'IK_Hand.R': 0.04, 'IK_Foot.R': 0.5, 'IK_Hand.L': 0.54}),
    'Sprint': dict(T=16, duty=0.30, L=0.85, h=0.18, off={'IK_Foot.L': 0.0, 'IK_Foot.R': 0.10, 'IK_Hand.L': 0.50, 'IK_Hand.R': 0.60}),
    'WallCrawl': dict(T=40, duty=0.78, L=0.30, h=0.08, spread=0.18, lower=0.20, st=(0.8, 2),
                      off={'IK_Foot.L': 0.0, 'IK_Hand.L': 0.25, 'IK_Foot.R': 0.5, 'IK_Hand.R': 0.75}),
    'CeilingCrawl': dict(T=48, duty=0.80, L=0.28, h=0.07, spread=0.24, lower=0.24, st=(0.9, 3),
                         off={'IK_Foot.L': 0.0, 'IK_Hand.R': 0.15, 'IK_Foot.R': 0.45, 'IK_Hand.L': 0.70}),
}

def pose_frame(anim, t):
    w = 2 * pi * t; g_ = GAITS.get(anim)
    for c in CTRL:
        sx = 1 if c.endswith('.L') else -1; hand = c.startswith('IK_Hand')
        if g_ is None:
            dz = pitch = 0.0
            if c == 'IK_Hand.L' and 0.38 < t < 0.54:
                k = max(0.0, math.sin(pi * (t - 0.38) / 0.16)); dz = 0.05 * k; pitch = 0.5 * k
            set_ctrl(c, V((0, 0, dz)), pitch); continue
        p = t + g_['off'][c]
        if 'st' in g_: p = stutter(p % 1.0, *g_['st'])
        dy, dz, sw = limb(p, g_['duty'], g_['L'], g_['h'])
        set_ctrl(c, V((g_.get('spread', 0.0) * sx, dy, dz)), (0.7 if hand else 0.5) * sw)
    if anim == 'Idle':
        set_fk('Hips', [('X', 0.02 * math.sin(w))], (0, 0, 0.012 * math.sin(w)))
        set_fk('Spine', [('X', -0.03 * math.sin(w))]); set_fk('Chest', [('X', -0.04 * math.sin(w))])
        set_fk('Neck', [('Z', 0.25 * twitch(t, 0.2) - 0.18 * twitch(t, 0.62, 0.02)), ('X', -0.1)])
        set_fk('Head', [('Y', 0.55 * twitch(t, 0.22, 0.03) - 0.4 * twitch(t, 0.66, 0.02) + 0.15 * math.sin(w)), ('Z', 0.2 * math.sin(w + 1))])
        set_fk('Jaw', [('X', 0.12 + 0.08 * math.sin(w * 2) + 0.35 * twitch(t, 0.8, 0.04))])
    elif anim == 'Walk':
        set_fk('Hips', [('Y', 0.05 * math.sin(w)), ('Z', 0.04 * math.sin(w))], (0, 0, 0.012 * math.cos(2 * w)))
        set_fk('Spine', [('Z', -0.05 * math.sin(w))]); set_fk('Chest', [('Z', -0.05 * math.sin(w)), ('Y', -0.04 * math.sin(w))])
        set_fk('Neck', [('X', -0.08), ('Z', 0.06 * math.sin(w))])
        set_fk('Head', [('Y', 0.25 * math.sin(w * 0.5 + 0.3) + 0.4 * twitch(t, 0.7, 0.02)), ('Z', 0.05 * math.sin(w))])
        set_fk('Jaw', [('X', 0.12 + 0.05 * math.sin(2 * w))])
    elif anim == 'Run':
        set_fk('Hips', [('X', 0.06 * math.sin(2 * w)), ('Z', 0.05 * math.sin(w))], (0, 0, -0.04 + 0.03 * math.cos(2 * w)))
        set_fk('Spine', [('X', 0.06 + 0.05 * math.sin(2 * w + 0.5))]); set_fk('Chest', [('X', 0.06), ('Z', -0.06 * math.sin(w))])
        set_fk('Neck', [('X', -0.22)]); set_fk('Head', [('X', -0.1), ('Y', 0.06 * math.sin(w))])
        set_fk('Jaw', [('X', 0.25 + 0.08 * math.sin(2 * w))])
    elif anim == 'Sprint':
        set_fk('Hips', [('X', -0.14 * math.sin(w))], (0, 0, -0.02 + 0.06 * math.sin(w + 0.6)))
        set_fk('Spine', [('X', 0.16 * math.sin(w))]); set_fk('Chest', [('X', 0.12 * math.sin(w + 0.4))])
        set_fk('Neck', [('X', -0.3 - 0.1 * math.sin(w + 1.0))]); set_fk('Head', [('X', -0.1 * math.sin(w + 1.6))])
        set_fk('Jaw', [('X', 0.45 + 0.1 * math.sin(w))])
    else:
        ceil = anim == 'CeilingCrawl'; p = stutter(t, *g_['st']); w2 = 2 * pi * p
        set_fk('Hips', [('Z', 0.12 * math.sin(w2)), ('Y', 0.06 * math.sin(w2))], (0, 0, -g_['lower']))
        set_fk('Spine', [('Z', -0.18 * math.sin(w2)), ('X', 0.08)]); set_fk('Chest', [('Z', -0.16 * math.sin(w2)), ('X', 0.06)])
        set_fk('Neck', [('X', -0.42), ('Z', 0.2 * math.sin(w2) + 0.3 * twitch(t, 0.35, 0.015))])
        if ceil:
            set_fk('Head', [('Y', pi + 0.25 * math.sin(w * 0.5) + 0.5 * twitch(t, 0.6, 0.02)), ('X', -0.15)])
            set_fk('Jaw', [('X', 0.45 + 0.12 * math.sin(3 * w))])
        else:
            set_fk('Head', [('X', -0.2), ('Y', 0.3 * math.sin(w * 0.5) + 0.4 * twitch(t, 0.8, 0.02))])
            set_fk('Jaw', [('X', 0.2 + 0.06 * math.sin(2 * w))])
    for s, sx in SIDES:
        sh = 0.06 * math.sin(w + (0 if s == 'L' else pi)) if (g_ is not None and anim != 'Run') else 0.0
        set_fk('Clavicle.' + s, [('X', sh)])

arm.animation_data_create()
ANIMS = {'Idle': 72}; ANIMS.update({k: v['T'] for k, v in GAITS.items()})
actions = {}
for anim, T in ANIMS.items():
    for pb in PB:
        pb.location = V(); pb.rotation_quaternion = Quaternion(); pb.scale = V((1, 1, 1))
    act = bpy.data.actions.new(anim); act.use_fake_user = True
    arm.animation_data.action = act
    for f in range(T + 1):
        pose_frame(anim, f / T)
        for n_ in FK + CTRL:
            PB[n_].keyframe_insert("location", frame=f, group=n_)
            PB[n_].keyframe_insert("rotation_quaternion", frame=f, group=n_)
    act.use_frame_range = True; act.frame_start = 0; act.frame_end = T; act.use_cyclic = True
    actions[anim] = act
arm.animation_data.action = actions['Idle']
scene.frame_start, scene.frame_end = 0, 72
scene.frame_set(0)

# ------------------------------------------------------------------ export + sauvegarde
for lc in vl.layer_collection.children:
    if lc.name == "Monster_Sculpt_HighPoly": lc.exclude = True
bpy.ops.object.select_all(action='DESELECT')
bpy.ops.export_scene.fbx(
    filepath=OUT_FBX, use_selection=False, use_visible=True, object_types={'ARMATURE', 'MESH'},
    apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y',
    use_armature_deform_only=True, add_leaf_bones=False, primary_bone_axis='Y', secondary_bone_axis='X',
    bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False,
    bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0,
    mesh_smooth_type='FACE', use_mesh_modifiers=False, path_mode='AUTO')
bpy.ops.wm.save_as_mainfile(filepath=OUT_BLEND)
log['fbx'] = OUT_FBX; log['blend'] = OUT_BLEND
print("MONSTER_LOG", json.dumps(log))
