"""Tests automatiques des animations.
blender -b anim_<x>.blend --python tests_auto.py -- props      -> chaque meuble × variante
blender -b Monster_irregulier.blend --python tests_auto.py -- monstre
Affiche une ligne par test (OK / ECHEC) et un bilan.
"""
import bpy, math, sys
import mathutils
V = mathutils.Vector
mode = sys.argv[sys.argv.index("--") + 1]
sc = bpy.context.scene
ok = echecs = 0


def verdict(nom, bon, detail=""):
    global ok, echecs
    ok += bon
    echecs += not bon
    if not bon:
        print("ECHEC", nom, detail)


def desc(o):
    r = [o]
    for c in o.children:
        r.extend(desc(c))
    return r


def boite(objs):
    dg = bpy.context.evaluated_depsgraph_get()
    pts = [o.evaluated_get(dg).matrix_world @ V(c) for o in objs if o.type == "MESH" for c in o.bound_box]
    if not pts:
        return None
    return V([min(p[i] for p in pts) for i in range(3)]), V([max(p[i] for p in pts) for i in range(3)])


def chevauchement(a, b):
    v = 1.0
    for i in range(3):
        d = min(a[1][i], b[1][i]) - max(a[0][i], b[0][i])
        if d <= 0:
            return 0.0
        v *= d
    return v


def volume(a):
    d = a[1] - a[0]
    return max(d.x, 1e-4) * max(d.y, 1e-4) * max(d.z, 1e-4)


if mode == "props":
    for act in bpy.data.actions:
        if act.name.count("|") != 2:
            continue
        prop, noeud, var = act.name.split("|")
        piece = bpy.data.objects.get(noeud)
        racine = bpy.data.objects.get("A_" + prop)
        if not piece or not racine:
            continue
        piece.animation_data.action = act
        if hasattr(piece.animation_data, "action_slot") and act.slots:
            piece.animation_data.action_slot = act.slots[0]
        f0, f1 = (int(x) for x in act.frame_range)
        mobile = set(desc(piece))
        # corps fixe = la carcasse du meuble (la plus grosse pièce non mobile) ; les autres pièces mobiles sont ignorées
        fixes = [o for o in desc(racine) if o not in mobile and o.type == "MESH" and not any(
            a.name.startswith(("porte", "tiroir", "couvercle", "abattant", "trappe")) for a in [o] + list(iter(lambda q=[o]: q[0].parent, None))[:0])]
        corps = max(fixes, key=lambda o: volume(boite([o]) or (V(), V((1e-4,) * 3))), default=None)
        prev = None
        saut_max = 0.0
        pire = 0.0
        for f in range(f0, f1 + 1, 2):
            sc.frame_set(f)
            m = piece.matrix_world.copy()
            if prev is not None:
                saut_max = max(saut_max, (m.translation - prev.translation).length,
                               m.to_quaternion().rotation_difference(prev.to_quaternion()).angle * 0.5)
            prev = m
            if corps:
                bm, bc = boite(list(mobile)), boite([corps])
                if bm and bc and f > f0 + 6:
                    pire = max(pire, chevauchement(bm, bc) / volume(bm))
        verdict(f"{act.name} sans_saut", saut_max < 0.12, f"saut={saut_max:.3f}")
        # tiroirs : ils restent dans le meuble à ~78 % ; portes : elles ne doivent pas rentrer dans la carcasse
        seuil = 0.85 if noeud.startswith("tiroir") else 0.35
        verdict(f"{act.name} sans_penetration", pire < seuil, f"recouvrement={pire:.2f}")
        piece.animation_data.action = None
else:
    arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    for act in bpy.data.actions:
        if not act.name.endswith("_Irregulier"):
            continue
        arm.animation_data.action = act
        if hasattr(arm.animation_data, "action_slot") and act.slots:
            arm.animation_data.action_slot = act.slots[0]
        f0, f1 = (int(x) for x in act.frame_range)
        poses = []
        for f in range(f0, f1 + 1):
            sc.frame_set(f)
            poses.append({b.name: b.matrix.copy() for b in arm.pose.bones})
        for os_ in poses[0]:
            sauts = [poses[i][os_].to_quaternion().rotation_difference(poses[i + 1][os_].to_quaternion()).angle for i in range(len(poses) - 1)]
            verdict(f"{act.name}/{os_} sans_pop", max(sauts) < 0.75, f"max={max(sauts):.2f} rad/image")
            d = (poses[0][os_].translation - poses[-1][os_].translation).length + \
                poses[0][os_].to_quaternion().rotation_difference(poses[-1][os_].to_quaternion()).angle
            verdict(f"{act.name}/{os_} boucle", d < 0.02, f"ecart={d:.3f}")
print("BILAN tests=%d ok=%d echecs=%d" % (ok + echecs, ok, echecs))
