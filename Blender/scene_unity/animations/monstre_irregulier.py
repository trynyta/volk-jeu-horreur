"""Courses irrégulières du monstre (plus effrayantes) à partir des cycles existants de Monster.blend.
blender -b Monster.blend --python monstre_irregulier.py -- <sortie.blend> <sortie.json>
Pour chaque Run_* / Chase_* : clip de 3 cycles sans répétition visible
- vitesse variable (accélérations, deux hésitations), boucle propre (phase totale = 3 cycles exactement)
- secousses brusques tête / cou (attaque 2 images, retour lent), torsion de la colonne pendant les hésitations
- boiterie : la patte arrière droite lève moins et fait un pas plus court
Le profil de vitesse est exporté (JSON) pour que le jeu module la vitesse de déplacement (pas de pieds qui glissent).
"""
import bpy, json, math, random, sys
import mathutils
Q, V = mathutils.Quaternion, mathutils.Vector
a = sys.argv[sys.argv.index("--") + 1:]
SORTIE_BLEND, SORTIE_JSON = a[0], a[1]
CYCLES = 3
arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
sc = bpy.context.scene
PB = arm.pose.bones


def profil_vitesse(N, rnd):
    """Vitesse relative par image, périodique sur N, moyenne 1."""
    harm = [(k, rnd.uniform(0.05, 0.16), rnd.uniform(0, 6.28)) for k in (1, 2, 3, 5)]
    v = [1 + sum(A * math.sin(2 * math.pi * k * f / N + p) for k, A, p in harm) for f in range(N)]
    for _ in range(2):                                   # hésitations : presque à l'arrêt 4-6 images
        c, w = rnd.randint(6, N - 10), rnd.randint(4, 6)
        for f in range(N):
            d = min(abs(f - c), N - abs(f - c))
            if d < w:
                v[f] *= 0.2 + 0.8 * (d / w) ** 2
    for _ in range(2):                                   # bonds : accélération brève
        c = rnd.randint(4, N - 6)
        for f in range(N):
            d = min(abs(f - c), N - abs(f - c))
            v[f] *= 1 + 0.7 * math.exp(-(d / 2.5) ** 2)
    m = sum(v) / N
    return [x / m for x in v]


def secousses(N, rnd, n):
    """Liste d'événements (image, os, axe, amplitude) loin des raccords."""
    ev = []
    for _ in range(n):
        ev.append((rnd.randint(3, N - 8), rnd.choice(("Head", "Head", "Neck", "Chest")),
                   V((rnd.uniform(-1, 1), rnd.uniform(-1, 1), rnd.uniform(-1, 1))).normalized(), rnd.uniform(0.22, 0.5)))
    return ev


def poids_secousse(f, f0):
    d = f - f0
    if d < 0 or d > 9:
        return 0.0
    return d / 2 if d <= 2 else math.exp(-(d - 2) / 2.2)    # attaque 2 images, retour lent


def racine_jeu(nom):
    """Pose de l'os racine comme dans build_monster.py avec offset=False (mur : +90° Y, plafond : 180° Y)."""
    R = mathutils.Matrix.Identity(4)
    if "Wall" in nom:
        R = mathutils.Matrix.Rotation(math.radians(90), 4, "Y")
    elif "Ceiling" in nom:
        R = mathutils.Matrix.Rotation(math.radians(180), 4, "Y")
    RR = arm.data.bones["Root"].matrix_local
    loc, rot, _ = (RR.inverted() @ R @ RR).decompose()
    return (loc, rot, V((1, 1, 1)))


def run():
    rnd = random.Random(1013)
    bases = [act for act in bpy.data.actions if act.name.split(".")[0] in
             ("Run_Floor", "Run_Wall", "Run_Ceiling", "Chase_Floor", "Chase_Wall", "Chase_Ceiling")]
    vitesses = {}
    arm.animation_data_create()
    for base in bases:
        T = int(round(base.frame_range[1] - base.frame_range[0]))
        N = T * CYCLES
        v = profil_vitesse(N, rnd)
        ev = secousses(N, rnd, 5 if base.name.startswith("Chase") else 3)
        hesit = [f for f in range(N) if v[f] < 0.55]
        neuf = bpy.data.actions.new(base.name.split(".")[0] + "_Irregulier")
        neuf.use_fake_user = True
        phase = 0.0
        poses = []
        for f in range(N + 1):
            arm.animation_data.action = base
            if hasattr(arm.animation_data, "action_slot") and base.slots:
                arm.animation_data.action_slot = base.slots[0]
            p = phase % T
            sc.frame_set(int(p), subframe=p - int(p))
            pose = {b.name: (b.location.copy(), b.rotation_quaternion.copy(), b.scale.copy()) for b in PB}
            if "Root" in pose:   # clips d'aperçu : le monstre était déplacé dans la pièce ; le jeu veut l'orientation seule
                pose["Root"] = racine_jeu(base.name)
            # boiterie : patte arrière droite plus courte et plus basse
            if "IK_Foot.R" in pose:
                l, r, s = pose["IK_Foot.R"]
                pose["IK_Foot.R"] = (V((l.x, l.y * 0.82, l.z * 0.7)), r, s)
            # secousses tête / cou / poitrine
            for f0, os_, axe, amp in ev:
                w = poids_secousse(f % N, f0)
                if w and os_ in pose:
                    l, r, s = pose[os_]
                    pose[os_] = (l, Q(axe, amp * w) @ r, s)
            # hésitation : le corps s'affaisse et se tord, la tête se tourne vers la proie
            g = max((math.exp(-((f % N - h) / 3.0) ** 2) for h in hesit), default=0.0)
            if g > 0.01:
                for os_, axe, amp in (("Spine", "Z", 0.28), ("Chest", "Z", -0.22), ("Neck", "X", -0.25), ("Head", "Y", 0.35)):
                    if os_ in pose:
                        l, r, s = pose[os_]
                        pose[os_] = (l, Q(V((axe == "X", axe == "Y", axe == "Z")), amp * g) @ r, s)
                if "Hips" in pose:
                    l, r, s = pose["Hips"]
                    pose["Hips"] = (l + V((0, 0, -0.06 * g)), r, s)
            poses.append(pose)
            phase += v[f % N]
        # écriture (la dernière image = la première : boucle propre)
        arm.animation_data.action = neuf
        for f, pose in enumerate(poses[:-1] + [poses[0]]):
            for b in PB:
                l, r, s = pose[b.name]
                b.location, b.rotation_quaternion, b.scale = l, r, s
                b.keyframe_insert("location", frame=f, group=b.name)
                b.keyframe_insert("rotation_quaternion", frame=f, group=b.name)
                b.keyframe_insert("scale", frame=f, group=b.name)
        neuf.use_frame_range = True
        neuf.frame_start, neuf.frame_end = 0, N
        neuf.use_cyclic = True
        vitesses[neuf.name] = {"images": N, "fps": sc.render.fps, "vitesse_relative": [round(x, 3) for x in v],
                               "secousses": [e[0] for e in ev], "hesitations": hesit}
        print("IRREGULIER", neuf.name, "images", N, "hesitations", len(hesit), "secousses", len(ev))
    arm.animation_data.action = bpy.data.actions.get("Idle")
    with open(SORTIE_JSON, "w", encoding="utf-8") as fjs:
        json.dump(vitesses, fjs, indent=0)
    bpy.ops.wm.save_as_mainfile(filepath=SORTIE_BLEND, copy=True)
    print("MONSTRE_OK", len(vitesses))


run()
