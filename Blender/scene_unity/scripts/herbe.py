"""Phase herbe : brins modélisés (courbés, effilés, teintes variées) groupés en touffes, posés selon une carte de densité.
Fusion par dalles de 4 × 4 m (peu d'objets pour Unity). Texture dégradée générée ici (base sombre, pointe claire).
"""
import math, os, random
import numpy as np
from commun import *
import jardin
import vegetation

N = jardin.NOUVEAU
DALLE = 4.0
PAS = 0.34                     # espacement moyen des touffes
COULEURS = [(0.55, 0.47, 0.26), (0.34, 0.38, 0.17), (0.21, 0.29, 0.11), (0.43, 0.32, 0.17),
            (0.45, 0.44, 0.33), (0.28, 0.34, 0.14), (0.62, 0.54, 0.33), (0.25, 0.22, 0.13)]
rnd = random.Random(4)
nrnd = np.random.default_rng(4)
CHEMINS = [((0, 7.2), (0, N)), ((-10.4, 4.0), (-17.0, 6.0)), ((10.4, 4.0), (17.0, 6.0)),
           ((0, -7.2), (6.0, -16.0)), ((6.0, -16.0), (19.5, -19.5)), ((-9.0, -7.2), (-17.5, -14.0))]


def texture():
    chemin = os.path.join(SCENE_DIR, "textures_cuites", "Herbe_Brins.png")
    if not os.path.exists(chemin):
        W, H = 256, 512
        v = np.linspace(0, 1, H)[:, None]
        img = np.zeros((H, W, 4), np.float32)
        img[..., 3] = 1
        for k, c in enumerate(COULEURS):
            x0, x1 = k * W // 8, (k + 1) * W // 8
            for i in range(3):
                base = c[i] * (0.35 + 0.65 * v ** 0.7)                   # pied sombre, pointe claire
                img[:, x0:x1, i] = np.clip(base * (1 + 0.08 * nrnd.standard_normal((H, x1 - x0))), 0, 1)
        im = bpy.data.images.new("Herbe_Brins", W, H)
        im.pixels = img.ravel()
        im.filepath_raw = chemin
        im.file_format = "PNG"
        im.save()
    m = bpy.data.materials.new("V_herbe_brins")
    m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    t = m.node_tree.nodes.new("ShaderNodeTexImage")
    t.image = bpy.data.images.load(chemin, check_existing=True)
    m.node_tree.links.new(t.outputs["Color"], b.inputs["Base Color"])
    b.inputs["Roughness"].default_value = 0.85
    m.use_backface_culling = False
    return m


def touffe(nb, h0, h1, rayon, couleurs):
    """Une touffe : nb brins de 3 segments (7 sommets, 5 triangles). Retourne sommets, faces, uv."""
    V_, F_, UV_ = [], [], []
    for _ in range(nb):
        h = rnd.uniform(h0, h1)
        w = rnd.uniform(0.018, 0.034)
        a = rnd.uniform(0, 2 * math.pi)
        r = rnd.uniform(0, rayon)
        px, py = math.cos(a) * r, math.sin(a) * r
        ang = rnd.uniform(0, 2 * math.pi)                 # orientation de la lame
        pente = rnd.uniform(0.05, 0.45) * h               # le brin ploie vers l'extérieur
        dx, dy = math.cos(a) * pente, math.sin(a) * pente
        tx, ty = math.cos(ang) * w / 2, math.sin(ang) * w / 2
        u = (couleurs[rnd.randrange(len(couleurs))] + rnd.uniform(0.2, 0.8)) / 8
        i0 = len(V_)
        for s in range(3):                                 # 3 segments + pointe : 5 triangles par brin
            t = s / 3
            cx, cy, cz = px + dx * t * t, py + dy * t * t, h * t * (1 - 0.25 * t * t)
            k = 1 - t * 0.85
            V_ += [(cx - tx * k, cy - ty * k, cz), (cx + tx * k, cy + ty * k, cz)]
            UV_ += [(u, t), (u, t)]
        V_.append((px + dx, py + dy, h * 0.75))
        UV_.append((u, 1.0))
        for s in range(2):
            a0 = i0 + 2 * s
            F_.append((a0, a0 + 1, a0 + 3)); F_.append((a0, a0 + 3, a0 + 2))
        F_.append((i0 + 4, i0 + 5, i0 + 6))
    return np.array(V_, np.float32), np.array(F_, np.int32), np.array(UV_, np.float32)


def dist_segment(x, y, a, b):
    ax, ay = a; bx, by = b
    vx, vy = bx - ax, by - ay
    t = max(0, min(1, ((x - ax) * vx + (y - ay) * vy) / (vx * vx + vy * vy)))
    return math.hypot(x - ax - t * vx, y - ay - t * vy)


def run():
    mat = texture()
    # variantes : rase, moyenne verte, haute sèche, folle (très haute)
    variantes = {"rase": [touffe(14, 0.08, 0.2, 0.1, [1, 2, 5]) for _ in range(3)],
                 "moyenne": [touffe(22, 0.25, 0.5, 0.14, [1, 2, 5, 4]) for _ in range(4)],
                 "seche": [touffe(26, 0.35, 0.75, 0.16, [0, 3, 6, 4]) for _ in range(4)],
                 "folle": [touffe(30, 0.55, 1.0, 0.2, [0, 1, 3, 6, 7]) for _ in range(3)]}
    L = vegetation.zones_interdites()
    racine = empty("Herbe_Refonte", obj("Environnement"))
    MX, MY = vegetation.MUR_X, vegetation.MUR_Y
    lim = N + 6.0                                      # un peu d'herbe au-delà de la clôture, en lisière
    tris = 0
    n_dalles = 0
    xs = np.arange(-lim, lim, DALLE)
    for x0 in xs:
        for y0 in xs:
            Vs, Fs, UVs, off = [], [], [], 0
            for gx in np.arange(x0, x0 + DALLE, PAS):
                for gy in np.arange(y0, y0 + DALLE, PAS):
                    x, y = gx + rnd.uniform(0, PAS), gy + rnd.uniform(0, PAS)
                    if abs(x) < MX + 0.15 and abs(y) < MY + 0.15:
                        continue                       # dans la maison
                    bord = min(N - abs(x), N - abs(y))
                    dehors = bord < 0
                    d_mur = max(abs(x) - MX, abs(y) - MY)
                    d_chemin = min(dist_segment(x, y, a, b) for a, b in CHEMINS)
                    if dehors:
                        p, kind = (0.55 if -bord < 4 else 0.25), "folle" if rnd.random() < 0.6 else "seche"
                    elif d_chemin < 0.6:
                        p, kind = 0.12, "rase"         # piétiné
                    elif d_chemin < 1.3:
                        p, kind = 0.45, "rase" if rnd.random() < 0.6 else "moyenne"
                    elif bord < 2.0 or d_mur < 1.4:
                        p, kind = 0.95, "folle" if rnd.random() < 0.55 else "seche"
                    else:
                        p = 0.6
                        kind = rnd.choice(("moyenne", "moyenne", "seche", "rase", "folle"))
                    if not dehors and not L.ok(x, y, 0.0):
                        p *= 0.2
                    if rnd.random() > p:
                        continue
                    v, f, uv = rnd.choice(variantes[kind])
                    a = rnd.uniform(0, 2 * math.pi)
                    e = rnd.uniform(0.8, 1.25)
                    c, s = math.cos(a) * e, math.sin(a) * e
                    vv = np.empty_like(v)
                    vv[:, 0] = v[:, 0] * c - v[:, 1] * s + x
                    vv[:, 1] = v[:, 0] * s + v[:, 1] * c + y
                    vv[:, 2] = v[:, 2] * e - 0.01
                    Vs.append(vv); Fs.append(f + off); UVs.append(uv); off += len(v)
            if not Vs:
                continue
            Vt, Ft, Ut = np.concatenate(Vs), np.concatenate(Fs), np.concatenate(UVs)
            me = bpy.data.meshes.new(f"Herbe_{n_dalles:03d}")
            me.vertices.add(len(Vt)); me.vertices.foreach_set("co", Vt.ravel())
            me.loops.add(len(Ft) * 3); me.loops.foreach_set("vertex_index", Ft.ravel())
            me.polygons.add(len(Ft))
            me.polygons.foreach_set("loop_start", np.arange(0, len(Ft) * 3, 3, dtype=np.int32))
            me.polygons.foreach_set("loop_total", np.full(len(Ft), 3, np.int32))
            me.update()
            uvl = me.uv_layers.new(name="UVMap")
            uvl.data.foreach_set("uv", Ut[Ft.ravel()].ravel())
            # normales tournées vers le haut : éclairage doux, comme une vraie prairie
            me.normals_split_custom_set_from_vertices([(0.0, 0.0, 1.0)] * len(Vt))
            me.materials.append(mat)
            o = bpy.data.objects.new(me.name, me)
            racine.users_collection[0].objects.link(o)
            o.parent = racine
            o["collision"] = "aucune"
            tris += len(Ft)
            n_dalles += 1
    print("HERBE_OK dalles=%d triangles=%d" % (n_dalles, tris))
