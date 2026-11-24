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
FUR = True   # design v3 : creature noire a fourrure, membres tres longs en aiguilles, yeux blancs, sans gueule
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
    'P': V((0, 0.35, 1.45)), 'S1': V((0, 0.15, 1.52)), 'S2': V((0, -0.05, 1.58)),
    'C': V((0, -0.25, 1.55)), 'N': V((0, -0.38, 1.45)), 'H': V((0, -0.46, 1.34)),
    'HT': V((0, -0.50, 1.17)), 'J0': V((0, -0.442, 1.264)), 'J1': V((0, -0.541, 1.051)),
}
SIDES = (('L', 1), ('R', -1))
for s, sx in SIDES:
    J['Cl' + s] = V((0.03 * sx, -0.22, 1.55)); J['Sh' + s] = V((0.14 * sx, -0.28, 1.50))
    J['E' + s] = V((0.34 * sx, -0.52, 0.80)); J['W' + s] = V((0.55 * sx, -0.95, 0.12))
    J['HTp' + s] = V((0.60 * sx, -1.08, 0.0)); J['Hp' + s] = V((0.12 * sx, 0.38, 1.40))
    J['K' + s] = V((0.36 * sx, 0.0, 0.95)); J['A' + s] = V((0.40 * sx, 0.50, 0.12))
    J['T' + s] = V((0.42 * sx, 0.58, 0.0))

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

node('P', 0.12); node('S1', 0.10); node('S2', 0.13); node('C', 0.13)
node('N', 0.055); node('H', 0.085); node('HT', 0.055)
if not FUR: node('J1', 0.02)
link(idx['P'], idx['S1'], 3, 0.97); link(idx['S1'], idx['S2'], 3, 0.95)
link(idx['S2'], idx['C'], 3, 1.06); link(idx['C'], idx['N'], 2, 0.85)
link(idx['N'], idx['H'], 2, 0.9); link(idx['H'], idx['HT'], 4, 1.16)
if not FUR: link(idx['H'], idx['J1'], 3, 0.95)

for s, sx in SIDES:
    node('Sh' + s, 0.055); node('E' + s, 0.03); node('W' + s, 0.011); node('HTp' + s, 0.004)
    node('Hp' + s, 0.07); node('K' + s, 0.042); node('A' + s, 0.012); node('T' + s, 0.004)
    link(idx['C'], idx['Sh' + s], 2, 0.9)
    link(idx['Sh' + s], idx['E' + s], 7, 1.0)
    link(idx['E' + s], idx['W' + s], 9, 1.0)
    link(idx['W' + s], idx['HTp' + s], 2, 1.0)
    link(idx['P'], idx['Hp' + s], 1)
    link(idx['Hp' + s], idx['K' + s], 6, 1.0)
    link(idx['K' + s], idx['A' + s], 8, 1.0)
    link(idx['A' + s], idx['T' + s], 2, 1.0)
    base = verts[idx['HTp' + s]]
    if FUR: continue   # pas de doigts : membres en aiguilles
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
    if FUR: D[:, DEF_NAMES.index("Jaw")] += 1e3   # la machoire est une piece a part : le crane ne bouge pas avec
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
FACE_F = []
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
    if FUR:   # joues creuses, arcades, narines (re-ajoutes apres le nettoyage des reliefs)
        hh, _ = surf(J['H'].lerp(J['HT'], 0.55), V((0.9 * sx, -0.5, -0.1))); FACE_F.append((hh, -0.014, 0.03))
        hh, _ = surf(eye_o + V((0, 0, 0.025)), V((0.3 * sx, -1, 0.8))); FACE_F.append((hh, 0.009, 0.022))
        hh, _ = surf(J['H'].lerp(J['HT'], 0.5), V((0.12 * sx, -1, -0.05))); FACE_F.append((hh, -0.009, 0.006))
    h, n = surf(eye_o, V((0.85 * sx, -1.0, 0.1)) if FUR else V((0.62 * sx, -0.45, 0.5)))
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
if FUR:   # silhouette lisse : pas d'os, de muscles ni de rides articulaires ; seulement les orbites creusees
    FEAT.clear(); JOINTS.clear()
    for (h_, n_, sx_) in EYES: pt(h_, -0.018, 0.032, bony=False)
    for (h_, amp_, s_) in FACE_F: pt(h_, amp_, s_, bony=False)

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
    for s, sx in (() if FUR else SIDES):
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
    if not FUR:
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
EYE_C = {}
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
    c = h - n * (0.016 if FUR else 0.016)
    EYE_C['L' if sx > 0 else 'R'] = c.copy()
    def build_eye(b, c=c, gaze=gaze):
        r = bmesh.ops.create_uvsphere(b, u_segments=40, v_segments=24, radius=0.025 if FUR else 0.0165)
        rot = gaze.to_track_quat('Z', 'Y').to_matrix().to_4x4()
        bmesh.ops.transform(b, matrix=Matrix.Translation(c) @ rot, verts=r['verts'])
        return dict(center=c, gaze=gaze)
    make_part("Eye", build_eye, 1, ("Eye." + ('L' if sx > 0 else 'R')) if FUR else "Head")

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
TP = [None, None, None]   # points de la langue

def build_tube(pts, rads, NV=8):
    def b(pbm):
        vr = []
        for k, (pos, r) in enumerate(zip(pts, rads)):
            tg = (pts[min(k + 1, len(pts) - 1)] - pts[max(k - 1, 0)]).normalized()
            u = tg.cross(V((1, 0.3, 0.1))).normalized(); w = tg.cross(u).normalized()
            vr.append([pbm.verts.new(pos + (u * math.cos(2 * pi * i / NV) + w * math.sin(2 * pi * i / NV)) * r) for i in range(NV)])
        for k in range(len(pts) - 1):
            for i in range(NV):
                j = (i + 1) % NV
                pbm.faces.new((vr[k][i], vr[k][j], vr[k + 1][j], vr[k + 1][i]))
        pbm.faces.new(vr[-1][::-1]); pbm.faces.new(vr[0])
        bmesh.ops.recalc_face_normals(pbm, faces=pbm.faces[:])
        return None
    return b

# filaments / piques pendants (fourrure effrayante, geometrie reelle accrochee aux os)
def build_strands(specs):
    def b(pbm):
        for root, n, ln, r0 in specs:
            sway = V((random.uniform(-1, 1), random.uniform(-1, 1), 0)).normalized()
            NS, NV = 6, 5
            rings = []
            for k in range(NS + 1):
                t = k / NS
                pos = root + n * ln * 0.22 * (1 - (1 - t) ** 2) + V((0, 0.05, -1)) * ln * t + sway * ln * 0.06 * t * t
                rings.append((pos, r0 * (1 - t) ** 0.9 + 0.0005))
            vr = []
            for k, (pos, r) in enumerate(rings):
                tg = (rings[min(k + 1, NS)][0] - rings[max(k - 1, 0)][0]).normalized()
                u = tg.cross(V((1, 0.3, 0))).normalized(); w = tg.cross(u).normalized()
                vr.append([pbm.verts.new(pos + (u * math.cos(2 * pi * i / NV) + w * math.sin(2 * pi * i / NV)) * r) for i in range(NV)])
            for k in range(NS):
                for i in range(NV):
                    j = (i + 1) % NV
                    pbm.faces.new((vr[k][i], vr[k][j], vr[k + 1][j], vr[k + 1][i]))
            pbm.faces.new(vr[NS][::-1])
        bmesh.ops.recalc_face_normals(pbm, faces=pbm.faces[:])
        return None
    return b

if FUR:
    STR = {}
    for grp, cnt, lmin, lmax, r0 in (("Neck", 8, 0.2, 0.4, 0.0055),
                                     ("Chest", 22, 0.25, 0.55, 0.0065), ("Spine", 14, 0.25, 0.5, 0.0065),
                                     ("Hips", 14, 0.2, 0.45, 0.0065), ("UpperArm.L", 7, 0.12, 0.3, 0.005),
                                     ("UpperArm.R", 7, 0.12, 0.3, 0.005), ("Thigh.L", 8, 0.15, 0.35, 0.005),
                                     ("Thigh.R", 8, 0.15, 0.35, 0.005), ("Forearm.L", 4, 0.1, 0.22, 0.0035),
                                     ("Forearm.R", 4, 0.1, 0.22, 0.0035), ("Shin.L", 4, 0.1, 0.22, 0.0035),
                                     ("Shin.R", 4, 0.1, 0.22, 0.0035)):
        bidx = DEF_NAMES.index(grp); a_, b_ = V(list(BA[bidx])), V(list(BB[bidx]))
        for _ in range(cnt):
            o_ = a_.lerp(b_, random.uniform(0.05, 0.95))
            d_ = V((random.uniform(-1, 1), random.uniform(-0.3, 0.3), -random.uniform(0.15, 1.0)))
            hit, n = surf1(o_, d_)
            if hit: STR.setdefault(grp, []).append((hit - n * 0.004, n, random.uniform(lmin, lmax), r0 * random.uniform(0.7, 1.2)))
    for grp, specs in STR.items():
        make_part("Strands_" + grp, build_strands(specs), 0, grp)
    log['strands'] = sum(len(s) for s in STR.values())

    # ---- visage : cheveux blancs, machoire articulee, palais, dents, langue
    dh = (J['HT'] - J['H']).normalized(); upp = dh.cross(V((1, 0, 0))).normalized()
    def ax(t, off=0.0): return J['H'] + dh * t + upp * off
    def build_hair(specs):
        # meches epaisses, ondulees, effilees : plus de realisme que des fils droits
        def b(pbm):
            for root, n, ln, r0, ph, amp in specs:
                NS, NV = 10, 4
                sway = V((random.uniform(-1, 1), random.uniform(-1, 1), 0)).normalized()
                side = sway.cross(V((0, 0, 1))).normalized()
                rings = []
                for k in range(NS + 1):
                    t = k / NS
                    wave = math.sin(t * pi * 2.2 + ph) * amp * ln * t
                    pos = root + n * ln * 0.2 * (1 - (1 - t) ** 2) + V((0, 0.04, -1)) * ln * t + sway * ln * 0.07 * t * t + side * wave
                    rings.append((pos, r0 * (1 - t) ** 0.75 + 0.0004))
                vr = []
                for k, (pos, r) in enumerate(rings):
                    tg = (rings[min(k + 1, NS)][0] - rings[max(k - 1, 0)][0]).normalized()
                    u = tg.cross(V((1, 0.3, 0))).normalized(); w = tg.cross(u).normalized()
                    vr.append([pbm.verts.new(pos + (u * math.cos(2 * pi * i / NV) + w * math.sin(2 * pi * i / NV)) * r) for i in range(NV)])
                for k in range(NS):
                    for i in range(NV):
                        j = (i + 1) % NV
                        pbm.faces.new((vr[k][i], vr[k][j], vr[k + 1][j], vr[k + 1][i]))
                pbm.faces.new(vr[NS][::-1])
            bmesh.ops.recalc_face_normals(pbm, faces=pbm.faces[:])
            return None
        return b
    hair = []
    for _ in range(170):
        o_ = ax(random.uniform(-0.04, 0.1), -0.01)
        # racines sur les cotes et l'arriere du crane : le visage reste degage entre deux rideaux de cheveux
        d_ = V((random.choice((-1, 1)) * random.uniform(0.5, 1.0), random.uniform(0.0, 0.9), random.uniform(0.1, 0.9)))
        hit, n = surf1(o_, d_)
        if hit:
            long_ = random.random() < 0.6
            hair.append((hit - n * 0.004, n, random.uniform(0.45, 0.95) if long_ else random.uniform(0.2, 0.4),
                         random.uniform(0.0035, 0.0062), random.uniform(0, 6.28), random.uniform(0.02, 0.09)))
    make_part("HairWhite", build_hair(hair), 4, "Head")
    jp = [J['J0'], ax(0.15, 0.028), ax(0.21, 0.03), ax(0.27, 0.022), J['J1']]
    make_part("Jaw", build_tube(jp, [0.016, 0.038, 0.042, 0.032, 0.014], 10), 0, "Jaw")   # haut fin : ne sort pas de la gorge
    make_part("Mouth", build_tube([ax(0.15, 0.0), ax(0.205, 0.0)], [0.047, 0.05], 12), 3, "Head")
    upper, lower = [], []
    for row in (0, 1):   # deux rangees : dents plus nombreuses, irregulieres, certaines cassees
        for k in range(-8, 9):
            phi = k / 8 * 1.25 + random.uniform(-0.05, 0.05); cf = abs(k) in (4, 5)
            for lst, tt, off, rr, dirv, lo in ((upper, 0.205 - 0.012 * row, 0.0, 0.05 - 0.008 * row, dh, 0.02),
                                               (lower, 0.215 - 0.012 * row, 0.028, 0.038 - 0.007 * row, -dh, 0.016)):
                if random.random() < 0.08: continue
                c0 = ax(tt, off) + upp * (rr * math.cos(phi)) + V((1, 0, 0)) * (rr * math.sin(phi))
                d = (dirv + (upp * math.cos(phi) + V((1, 0, 0)) * math.sin(phi)) * 0.15 + V((random.uniform(-.25, .25), 0, random.uniform(-.25, .25)))).normalized()
                ln_ = random.uniform(lo, lo + 0.03) * (0.7 if row else 1.0) + (0.015 if cf else 0)
                lst.append((c0, d, ln_ * (0.45 if random.random() < 0.12 else 1.0), random.uniform(0.0032, 0.0055), 0.0003))
    # gencives rouges le long des dents
    def arc(tt, off, rr):
        pts = [ax(tt, off) + upp * (rr * math.cos(p)) + V((1, 0, 0)) * (rr * math.sin(p)) for p in [(-1.3 + 2.6 * i / 14) for i in range(15)]]
        return build_tube(pts, [0.0075] * 15, 6)
    make_part("GumUpper", arc(0.203, 0.0, 0.049), 3, "Head")
    make_part("GumLower", arc(0.213, 0.028, 0.037), 3, "Jaw")
    tdir = (upp * 0.5 + dh * 0.85).normalized(); P0 = ax(0.17, 0.016); P1 = P0 + tdir * 0.30; P2 = P1 + tdir * 0.35
    TP[:] = [P0, P1, P2]
    make_part("TongueA", build_tube([P0, P0.lerp(P1, 0.5), P1], [0.016, 0.015, 0.013], 8), 3, "Tongue1")
    make_part("TongueB", build_tube([P1, P1.lerp(P2, 0.5), P2], [0.013, 0.010, 0.004], 8), 3, "Tongue2")

    # sang qui degouline : filets fins avec une goutte au bout (langue, dents du bas et du haut)
    def build_drips(specs):
        def b(pbm):
            for root, ln in specs:
                NS = 6; pts = [root + V((0, 0, -1)) * ln * k / NS for k in range(NS + 1)]
                rads = [0.0017] * (NS - 1) + [0.0046, 0.0012]
                vr = []
                for k, (pos, r) in enumerate(zip(pts, rads)):
                    vr.append([pbm.verts.new(pos + V((math.cos(2 * pi * i / 6), math.sin(2 * pi * i / 6), 0)) * r) for i in range(6)])
                for k in range(NS):
                    for i in range(6):
                        j = (i + 1) % 6
                        pbm.faces.new((vr[k][i], vr[k][j], vr[k + 1][j], vr[k + 1][i]))
                pbm.faces.new(vr[-1][::-1]); pbm.faces.new(vr[0])
            bmesh.ops.recalc_face_normals(pbm, faces=pbm.faces[:])
            return None
        return b
    dr_t1, dr_t2, dr_jaw, dr_head = [], [], [], []
    for _ in range(14):
        u_ = random.uniform(0.25, 1.0); p_ = (P0.lerp(P1, u_ / 0.46) if u_ < 0.46 else P1.lerp(P2, (u_ - 0.46) / 0.54)) + V((0, 0, -0.011))
        (dr_t1 if u_ < 0.46 else dr_t2).append((p_, random.uniform(0.08, 0.32)))
    for _ in range(12):
        phi_ = random.uniform(-1.2, 1.2)
        dr_jaw.append((ax(0.22, 0.028) + upp * (0.038 * math.cos(phi_)) + V((1, 0, 0)) * (0.038 * math.sin(phi_)) + V((0, 0, -0.01)), random.uniform(0.08, 0.35)))
    for _ in range(8):
        phi_ = random.uniform(-1.2, 1.2)
        dr_head.append((ax(0.215, 0.0) + upp * (0.05 * math.cos(phi_)) + V((1, 0, 0)) * (0.05 * math.sin(phi_)), random.uniform(0.06, 0.22)))
    make_part("BloodTongueA", build_drips(dr_t1), 3, "Tongue1")
    make_part("BloodTongueB", build_drips(dr_t2), 3, "Tongue2")
    make_part("BloodJaw", build_drips(dr_jaw), 3, "Jaw")
    make_part("BloodHead", build_drips(dr_head), 3, "Head")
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
gum = np.clip(gum, 0, 1) * (0.0 if FUR else 1.0)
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
        ref = np.cross(g, [0, 0, 1.0])
        if np.linalg.norm(ref) < 1e-3: ref = np.cross(g, [1.0, 0, 0])
        ref /= np.linalg.norm(ref); ref2 = np.cross(g, ref)
        ang = np.arctan2(v @ ref2, v @ ref)
        set_attr(o.data, "irx", np.cos(ang)); set_attr(o.data, "iry", np.sin(ang))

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

def fur_material():
    """Fourrure noire : albedo quasi noir a reflets gris, poils fins et meches en normal map."""
    mat = new_mat("Monster_Skin_Procedural"); g = NB(mat); b = g.bsdf()
    rest = g.attr("rest").outputs['Vector']
    mott = g.noise(rest, 9, 5, 0.55).outputs['Fac']
    col = g.mixc(g.mr(mott, 0.35, 0.65), (0.004, 0.004, 0.005), (0.016, 0.016, 0.019))
    col = g.mixc(g.mr(g.noise(rest, 40, 4).outputs['Fac'], 0.5, 0.75, 0, 0.5), col, (0.03, 0.03, 0.035))
    # visage pale + orbites noires (distance dans l'espace de repos : marche aussi pour machoire et dents)
    def dist_to(p):
        nd = g.n('ShaderNodeVectorMath', operation='DISTANCE'); g.L(rest, nd.inputs[0]); nd.inputs[1].default_value = tuple(p)
        return nd.outputs['Value']
    fc = J['H'] + (J['HT'] - J['H']).normalized() * 0.19
    face = g.mr(dist_to(fc), 0.12, 0.2, 1, 0)
    pale = g.mixc(g.mr(g.noise(rest, 25, 4).outputs['Fac'], 0.4, 0.7), (0.46, 0.45, 0.43), (0.66, 0.64, 0.61))
    col = g.mixc(face, col, pale)
    sock = None
    for s_ in ('L', 'R'):
        e = g.mr(dist_to(EYE_C[s_]), 0.012, 0.034, 1, 0)
        sock = e if sock is None else g.math('MAXIMUM', sock, e)
    # cernes sombres, peau craquelee, veines, sang seche qui coule de la bouche
    sock2 = None
    for s_ in ('L', 'R'):
        e = g.mr(dist_to(EYE_C[s_]), 0.02, 0.07, 1, 0)
        sock2 = e if sock2 is None else g.math('MAXIMUM', sock2, e)
    col = g.mixc(g.math('MULTIPLY', g.math('MULTIPLY', sock2, face), 0.6), col, (0.05, 0.03, 0.035))
    crack = g.mr(g.vor(rest, 150, 'DISTANCE_TO_EDGE').outputs['Distance'], 0.0, 0.012, 1, 0)
    col = g.mixc(g.math('MULTIPLY', g.math('MULTIPLY', crack, face), 0.7), col, (0.05, 0.04, 0.04))
    vd = g.math('ABSOLUTE', g.math('SUBTRACT', g.noise(rest, 14, 4, 0.5).outputs['Fac'], 0.5))
    vein = g.mr(vd, 0.0, 0.018, 1, 0)
    col = g.mixc(g.math('MULTIPLY', g.math('MULTIPLY', vein, face), 0.75), col, (0.24, 0.17, 0.26))
    col = g.mixc(g.math('MULTIPLY', sock, 0.92), col, (0.008, 0.004, 0.004))
    dh_ = (J['HT'] - J['H']).normalized(); up_ = dh_.cross(V((1, 0, 0))).normalized()
    mc = J['H'] + dh_ * 0.21 + up_ * 0.02
    sep = g.n('ShaderNodeSeparateXYZ'); g.L(rest, sep.inputs[0])
    streak_in = g.n('ShaderNodeCombineXYZ'); g.L(g.math('MULTIPLY', sep.outputs['X'], 90), streak_in.inputs['X'])
    g.L(g.math('MULTIPLY', sep.outputs['Y'], 90), streak_in.inputs['Y']); g.L(g.math('MULTIPLY', sep.outputs['Z'], 5), streak_in.inputs['Z'])
    streak = g.mr(g.noise(streak_in.outputs['Vector'], 1.0, 3, 0.6).outputs['Fac'], 0.42, 0.62, 0, 1)
    below = g.mr(sep.outputs['Z'], mc.z - 0.55, mc.z + 0.02, 1, 0)
    near = g.mr(dist_to(mc), 0.06, 0.38, 1, 0)
    stain = g.math('MULTIPLY', g.math('MULTIPLY', near, below), streak)
    stain = g.math('MULTIPLY', g.math('MAXIMUM', stain, g.mr(dist_to(mc), 0.03, 0.12, 0.8, 0)), 1.0)
    col = g.mixc(stain, col, (0.17, 0.0, 0.004))
    g.L(col, b.inputs['Base Color'])
    rough = g.mr(g.noise(rest, 14, 4).outputs['Fac'], 0.3, 0.7, 0.55, 0.85)
    rough = g.mixf(face, rough, 0.42)
    rough = g.mixf(stain, rough, 0.12)   # sang humide = brillant
    g.L(rough, b.inputs['Roughness'])
    nrm = g.bump(g.vor(rest, 700).outputs['Distance'], 0.7, 0.0008)       # poils fins
    nrm = g.bump(g.noise(rest, 230, 6, 0.6).outputs['Fac'], 0.6, 0.0012, nrm)  # meches
    nrm = g.bump(g.noise(rest, 40, 4).outputs['Fac'], 0.3, 0.002, nrm)
    g.L(nrm, b.inputs['Normal'])
    b.inputs['Sheen Weight'].default_value = 0.6; b.inputs['Sheen Roughness'].default_value = 0.35
    return mat

def skin_material():
    if FUR: return fur_material()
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
    rest = g.attr("rest").outputs['Vector']
    if FUR:   # oeil rouge detaille : fibres radiales de l'iris, pupille noire, anneau clair, limbe sombre, sclere veinee
        r = g.attr("iris").outputs['Fac']; cx = g.attr("irx").outputs['Fac']; cy = g.attr("iry").outputs['Fac']
        comb = g.n('ShaderNodeCombineXYZ')
        g.L(g.math('MULTIPLY', cx, 30), comb.inputs['X']); g.L(g.math('MULTIPLY', cy, 30), comb.inputs['Y'])
        g.L(g.math('MULTIPLY', r, 40), comb.inputs['Z'])
        fib = g.mr(g.noise(comb.outputs['Vector'], 1.0, 6, 0.65).outputs['Fac'], 0.3, 0.7)
        col = g.mixc(fib, (0.22, 0.0, 0.002), (1.0, 0.06, 0.02))
        ring = g.math('MULTIPLY', g.mr(r, 0.016, 0.03, 0, 1), g.mr(r, 0.03, 0.09, 1, 0))
        col = g.mixc(g.math('MULTIPLY', ring, 0.85), col, (1.0, 0.38, 0.07))
        col = g.mixc(g.math('MULTIPLY', g.mr(r, 0.2, 0.28, 0, 1), 0.92), col, (0.04, 0.0, 0.0))
        vd = g.math('ABSOLUTE', g.math('SUBTRACT', g.noise(rest, 40, 4, 0.5).outputs['Fac'], 0.5))
        scl = g.mixc(g.mr(vd, 0.0, 0.03, 1, 0), (0.12, 0.0, 0.004), (0.7, 0.02, 0.02))
        col = g.mixc(g.mr(r, 0.27, 0.33, 0, 1), col, scl)
        col = g.mixc(g.mr(r, 0.024, 0.032, 1, 0), col, (0.0, 0.0, 0.0))   # pupille noire
        g.L(col, b.inputs['Base Color']); g.L(col, b.inputs['Emission Color']); b.inputs['Emission Strength'].default_value = 1.0
        b.inputs['Roughness'].default_value = 0.08; b.inputs['Coat Weight'].default_value = 1.0; b.inputs['Coat Roughness'].default_value = 0.02
        return mat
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

def mouth_material():
    mat = new_mat("Monster_Mouth_Procedural"); g = NB(mat); b = g.bsdf()
    rest = g.attr("rest").outputs['Vector']
    col = g.mixc(g.mr(g.noise(rest, 30, 4).outputs['Fac'], 0.4, 0.7), (0.20, 0.0, 0.003), (0.42, 0.004, 0.008))   # sang frais
    g.L(col, b.inputs['Base Color']); b.inputs['Roughness'].default_value = 0.08
    b.inputs['Coat Weight'].default_value = 1.0; b.inputs['Coat Roughness'].default_value = 0.03
    return mat

def hairw_material():
    mat = new_mat("Monster_HairWhite_Procedural"); g = NB(mat); b = g.bsdf()
    rest = g.attr("rest").outputs['Vector']
    col = g.mixc(g.mr(g.noise(rest, 60, 3).outputs['Fac'], 0.4, 0.7), (0.42, 0.40, 0.37), (0.85, 0.82, 0.78))
    col = g.mixc(g.mr(g.noise(rest, 9, 4).outputs['Fac'], 0.5, 0.75, 0, 0.6), col, (0.13, 0.11, 0.09))   # meches sales
    g.L(col, b.inputs['Base Color']); b.inputs['Roughness'].default_value = 0.42
    b.inputs['Sheen Weight'].default_value = 0.4
    return mat

M_SKIN, M_EYE, M_TEETH, M_MOUTH, M_HAIRW = skin_material(), eye_material(), teeth_material(), mouth_material(), hairw_material()
MATS = (M_SKIN, M_EYE, M_TEETH, M_MOUTH, M_HAIRW)

# pieces : une copie pour le high (objet separe pendant le bake), les originales pour le low
def join_into(target, objs):
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs: o.select_set(True)
    target.select_set(True); vl.objects.active = target
    bpy.ops.object.join()

for m_ in MATS: high.data.materials.append(m_)
high_parts = []
for o, grp, extra in PARTS:
    for m_ in MATS: o.data.materials.append(m_)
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
for m_ in MATS: low.data.materials.append(m_)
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
for m_ in MATS[1:]:
    t = m_.node_tree.nodes.new('ShaderNodeTexImage'); m_.node_tree.nodes.active = t; part_nodes.append(t)

scene.render.bake.cage_extrusion = 0.012
scene.render.bake.max_ray_distance = 0.05
IMG = {}
for key, typ, nc, kw in (("Albedo", 'DIFFUSE', False, dict(pass_filter={'COLOR'})),
                         ("Roughness", 'ROUGHNESS', True, {}),
                         ("Normal", 'NORMAL', True, dict(normal_space='TANGENT')),
                         ("Emission", 'EMIT', False, {})):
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
for m_, t in zip(MATS[1:], part_nodes): m_.node_tree.nodes.remove(t)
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
if FUR:   # yeux lumineux : carte d'emission cuite
    g.L(tex(IMG["Emission"]).outputs['Color'], b.inputs['Emission Color']); b.inputs['Emission Strength'].default_value = 1.3
if FUR:
    b.inputs['Sheen Weight'].default_value = 0.25; b.inputs['Sheen Roughness'].default_value = 0.4
else:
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
if FUR:   # os supplementaires : yeux (echelle) et langue (2 segments)
    for s_, sx_ in SIDES:
        BONES.append(("Eye." + s_, EYE_C[s_], EYE_C[s_] + V((0, -0.01, 0)), "Head", False, True))
    BONES += [("Tongue1", TP[0], TP[1], "Jaw", False, True), ("Tongue2", TP[1], TP[2], "Tongue1", True, True)]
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
if FUR: FK += ['Tongue1', 'Tongue2']
CTRL = ['IK_Foot.L', 'IK_Foot.R', 'IK_Hand.L', 'IK_Hand.R']
SCL = ['Eye.L', 'Eye.R', 'Tongue1'] if FUR else []     # os dont l'echelle est animee

def set_fk(name, rots=(), loc=None):
    R = REST[name].to_3x3(); Ri = R.inverted(); q = Quaternion()
    for ax, ang in rots:
        if ang: q = q @ Quaternion(Ri @ AX[ax], ang)
    PB[name].rotation_quaternion = q
    PB[name].location = Ri @ V(loc) if loc is not None else V()

def set_ctrl(name, off, pitch=0.0):
    # local au parent (Root) : reste juste meme quand Root est tourne sur mur / plafond
    M = REST[name]
    T = Matrix.Translation(M.translation + off) @ Matrix.Rotation(pitch, 4, 'X') @ M.to_3x3().to_4x4()
    PB[name].matrix_basis = M.inverted() @ T

# orientation du monstre sur sa surface : l'axe haut du monstre = normale de la surface.
# Sol : rien. Mur : haut -> +X (mur en x=-2.5). Plafond : haut -> -Z (plafond en z=3).
ROOM_OFFS = {'Floor': V((0, 0, 0)), 'Wall': V((-2.5, 0, 1.7)), 'Ceiling': V((0, 0, 3.0))}
def root_matrix(surf, offset):
    R = {'Floor': Matrix.Identity(4), 'Wall': Matrix.Rotation(math.radians(90), 4, 'Y'),
         'Ceiling': Matrix.Rotation(math.radians(180), 4, 'Y')}[surf]
    return Matrix.Translation(ROOM_OFFS[surf]) @ R if offset else R

def set_root(surf, offset):
    RR = REST['Root']; B = RR.inverted() @ root_matrix(surf, offset) @ RR
    loc, rot, _ = B.decompose()
    PB['Root'].location = loc; PB['Root'].rotation_quaternion = rot

def limb(p, duty, L, h):
    p %= 1.0
    if p < duty:
        s = p / duty; return -L / 2 + L * s, 0.0, 0.0
    s = (p - duty) / (1 - duty); e = s * s * (3 - 2 * s)
    return L / 2 - L * e, h * math.sin(pi * s), math.sin(pi * s)

def stutter(p, a, n): return p + a * math.sin(2 * pi * n * p) / (2 * pi * n)

def twitch(t, c, w=0.012):
    d = min(abs(t - c), 1 - abs(t - c)); return math.exp(-(d / w) ** 2)

LS = 1.7   # membres ~1.7x plus longs : foulee et hauteur de pas a l'echelle
BASE = {
    'Walk': dict(T=36, duty=0.72, L=0.34, h=0.09, off={'IK_Foot.L': 0.0, 'IK_Hand.L': 0.25, 'IK_Foot.R': 0.5, 'IK_Hand.R': 0.75}),
    'Run': dict(T=22, duty=0.42, L=0.62, h=0.15, off={'IK_Foot.L': 0.0, 'IK_Hand.R': 0.04, 'IK_Foot.R': 0.5, 'IK_Hand.L': 0.54}),
    'Chase': dict(T=14, duty=0.30, L=0.85, h=0.18, off={'IK_Foot.L': 0.0, 'IK_Foot.R': 0.10, 'IK_Hand.L': 0.50, 'IK_Hand.R': 0.60}),
}
SURFX = {'Floor': {}, 'Wall': dict(spread=0.18, lower=0.20), 'Ceiling': dict(spread=0.24, lower=0.24)}

def gait(mode, surf):
    g_ = dict(BASE[mode]); g_.update(SURFX[surf])
    if surf != 'Floor': g_['duty'] = min(0.82, g_['duty'] + 0.06)
    if mode == 'Walk' and surf == 'Wall': g_['st'] = (0.8, 2)
    if mode == 'Walk' and surf == 'Ceiling': g_['st'] = (0.9, 3)
    for k in ('L', 'h', 'spread', 'lower'):
        if k in g_: g_[k] *= LS
    return g_

HIDE = 0.02
def pose_frame(mode, surf, t, offset):
    w = 2 * pi * t; g_ = None if mode == 'Idle' else gait(mode, surf)
    low_ = g_.get('lower', 0.0) if g_ else 0.0
    set_root(surf, offset)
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
    jaw = 0.12; tongue = False
    if mode == 'Idle':
        set_fk('Hips', [('X', 0.02 * math.sin(w))], (0, 0, 0.012 * math.sin(w)))
        set_fk('Spine', [('X', -0.03 * math.sin(w))]); set_fk('Chest', [('X', -0.04 * math.sin(w))])
        set_fk('Neck', [('Z', 0.25 * twitch(t, 0.2) - 0.18 * twitch(t, 0.62, 0.02)), ('X', -0.1)])
        set_fk('Head', [('Y', 0.55 * twitch(t, 0.22, 0.03) - 0.4 * twitch(t, 0.66, 0.02) + 0.15 * math.sin(w)), ('Z', 0.2 * math.sin(w + 1))])
        jaw = 0.12 + 0.08 * math.sin(w * 2) + 0.35 * twitch(t, 0.8, 0.04)
    elif mode == 'Walk' and surf == 'Floor':
        set_fk('Hips', [('Y', 0.05 * math.sin(w)), ('Z', 0.04 * math.sin(w))], (0, 0, 0.012 * math.cos(2 * w)))
        set_fk('Spine', [('Z', -0.05 * math.sin(w))]); set_fk('Chest', [('Z', -0.05 * math.sin(w)), ('Y', -0.04 * math.sin(w))])
        set_fk('Neck', [('X', -0.08), ('Z', 0.06 * math.sin(w))])
        set_fk('Head', [('Y', 0.25 * math.sin(w * 0.5 + 0.3) + 0.4 * twitch(t, 0.7, 0.02)), ('Z', 0.05 * math.sin(w))])
        jaw = 0.14 + 0.05 * math.sin(2 * w)
    elif mode == 'Walk':   # marche sur mur / plafond : demarche rampante
        p = stutter(t, *g_['st']); w2 = 2 * pi * p
        set_fk('Hips', [('Z', 0.12 * math.sin(w2)), ('Y', 0.06 * math.sin(w2))], (0, 0, -low_))
        set_fk('Spine', [('Z', -0.18 * math.sin(w2)), ('X', 0.08)]); set_fk('Chest', [('Z', -0.16 * math.sin(w2)), ('X', 0.06)])
        set_fk('Neck', [('X', -0.42), ('Z', 0.2 * math.sin(w2) + 0.3 * twitch(t, 0.35, 0.015))])
        set_fk('Head', [('X', -0.2), ('Y', 0.3 * math.sin(w * 0.5) + 0.4 * twitch(t, 0.8, 0.02))])
        jaw = 0.16 + 0.06 * math.sin(2 * w)
    elif mode == 'Run':
        set_fk('Hips', [('X', 0.06 * math.sin(2 * w)), ('Z', 0.05 * math.sin(w))], (0, 0, -0.04 + 0.03 * math.cos(2 * w) - low_))
        set_fk('Spine', [('X', 0.06 + 0.05 * math.sin(2 * w + 0.5))]); set_fk('Chest', [('X', 0.06), ('Z', -0.06 * math.sin(w))])
        set_fk('Neck', [('X', -0.22)]); set_fk('Head', [('X', -0.1), ('Y', 0.06 * math.sin(w))])
        jaw = 0.28 + 0.08 * math.sin(2 * w)
    else:   # Chase : poursuite, bouche grande ouverte, langue deployee, yeux plus gros
        tongue = True
        set_fk('Hips', [('X', -0.14 * math.sin(w))], (0, 0, -0.02 + 0.06 * math.sin(w + 0.6) - low_))
        set_fk('Spine', [('X', 0.16 * math.sin(w))]); set_fk('Chest', [('X', 0.12 * math.sin(w + 0.4))])
        set_fk('Neck', [('X', -0.55 - 0.1 * math.sin(w + 1.0))])
        set_fk('Head', [('X', 0.35 + 0.1 * math.sin(w + 1.6)), ('Z', 0.08 * math.sin(2 * w))])
        jaw = 0.68 + 0.1 * math.sin(3 * w)   # limite : la machoire ne traverse pas la gorge
    if surf == 'Ceiling' and mode != 'Chase':
        pass
    set_fk('Jaw', [('X', jaw)])
    if FUR:
        if tongue:
            set_fk('Tongue1', [('X', -0.5 + 0.35 * math.sin(2 * w)), ('Z', 0.4 * math.sin(1.5 * w))])
            set_fk('Tongue2', [('X', 0.4 * math.sin(2 * w + 1.2)), ('Z', 0.6 * math.sin(1.5 * w + 1.0))])
            PB['Tongue1'].scale = V((1, 1, 1))
        else:
            set_fk('Tongue1'); set_fk('Tongue2'); PB['Tongue1'].scale = V((HIDE, HIDE, HIDE))
        es = 1.35 if mode == 'Chase' else 1.0
        for n_ in ('Eye.L', 'Eye.R'): PB[n_].scale = V((es, es, es))
    for s, sx in SIDES:
        sh = 0.06 * math.sin(w + (0 if s == 'L' else pi)) if (g_ is not None and mode != 'Run') else 0.0
        set_fk('Clavicle.' + s, [('X', sh)])

CLIPS = [('Idle', 'Idle', 'Floor', 72)]
for _m in ('Walk', 'Run', 'Chase'):
    for _s in ('Floor', 'Wall', 'Ceiling'):
        CLIPS.append(("%s_%s" % (_m, _s), _m, _s, BASE[_m]['T']))

def build_actions(offset):
    """offset=False : orientation seule (clips pour Unity, le jeu place le monstre sur la surface).
    offset=True : le monstre est place dans la piece de l'aperçu Blender."""
    arm.animation_data_create(); acts = {}
    for name, mode, surf, T in CLIPS:
        for pb in PB:
            pb.location = V(); pb.rotation_quaternion = Quaternion(); pb.scale = V((1, 1, 1))
        act = bpy.data.actions.new(name); act.use_fake_user = True
        arm.animation_data.action = act
        for f in range(T + 1):
            pose_frame(mode, surf, f / T, offset)
            for n_ in FK + CTRL + ['Root']:
                PB[n_].keyframe_insert("location", frame=f, group=n_)
                PB[n_].keyframe_insert("rotation_quaternion", frame=f, group=n_)
            for n_ in SCL:
                PB[n_].keyframe_insert("scale", frame=f, group=n_)
        act.use_frame_range = True; act.frame_start = 0; act.frame_end = T; act.use_cyclic = True
        acts[name] = act
    arm.animation_data.action = acts['Idle']
    return acts

actions = build_actions(False)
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

# apres l'export : clips replaces dans la piece (apercu Blender) + piece (sol, mur, plafond), non exportee
arm.animation_data.action = None
for a_ in list(bpy.data.actions): bpy.data.actions.remove(a_)
actions = build_actions(True)
scene.frame_set(0)

env = bpy.data.collections.new("Environment"); scene.collection.children.link(env)
def room_plane(name, pts):
    me_ = bpy.data.meshes.new(name); me_.from_pydata([tuple(p) for p in pts], [], [(0, 1, 2, 3)]); me_.update()
    o_ = bpy.data.objects.new(name, me_); env.objects.link(o_); return o_
rx0, rx1, ry0, ry1, rzc = -2.5, 5.0, -5.0, 5.0, 3.0
parts_room = [room_plane("Room_Floor", [(rx0, ry0, 0), (rx1, ry0, 0), (rx1, ry1, 0), (rx0, ry1, 0)]),
              room_plane("Room_Ceiling", [(rx0, ry1, rzc), (rx1, ry1, rzc), (rx1, ry0, rzc), (rx0, ry0, rzc)]),
              room_plane("Room_Wall", [(rx0, ry0, 0), (rx0, ry1, 0), (rx0, ry1, rzc), (rx0, ry0, rzc)])]
rm = new_mat("Room_Concrete"); g = NB(rm); b = g.bsdf()
pos = g.n('ShaderNewGeometry' if False else 'ShaderNodeNewGeometry').outputs['Position']
col = g.mixc(g.mr(g.noise(pos, 2.5, 6, 0.6).outputs['Fac'], 0.35, 0.65), (0.05, 0.05, 0.055), (0.17, 0.17, 0.18))
col = g.mixc(g.mr(g.noise(pos, 30, 4).outputs['Fac'], 0.45, 0.7, 0, 0.5), col, (0.02, 0.02, 0.02))
g.L(col, b.inputs['Base Color']); b.inputs['Roughness'].default_value = 0.85
g.L(g.bump(g.noise(pos, 60, 5).outputs['Fac'], 0.25, 0.01), b.inputs['Normal'])
for o_ in parts_room: o_.data.materials.append(rm)
ld_ = bpy.data.lights.new("Room_Light", 'POINT'); ld_.energy = 600; ld_.shadow_soft_size = 0.3
lo_ = bpy.data.objects.new("Room_Light", ld_); lo_.location = (1.5, 1.0, 2.6); env.objects.link(lo_)

bpy.ops.wm.save_as_mainfile(filepath=OUT_BLEND)
log['fbx'] = OUT_FBX; log['blend'] = OUT_BLEND; log['clips'] = [c[0] for c in CLIPS]
print("MONSTER_LOG", json.dumps(log))
