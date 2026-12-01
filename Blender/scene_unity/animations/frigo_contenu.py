"""Frigo : charnière remise du côté opposé à la poignée, cavité creusée, clayettes, bac, balconnets et nourriture
avariée modélisée (lait tourné, bocaux étiquetés, conserve, œufs, pain moisi, pomme pourrie, viande, bocal à l'œil).
blender -b Props_cuisine.blend --python frigo_contenu.py -- <sortie.blend>
Le fichier source n'est pas modifié (on enregistre une copie).
"""
import bpy, bmesh, math, os, random, sys
import mathutils
import numpy as np
V = mathutils.Vector
ICI = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(ICI, "..", "scripts"))
SORTIE = sys.argv[sys.argv.index("--") + 1]
IMAGES = os.path.normpath(os.path.join(ICI, "..", "..", "props", "textures", "images"))
CUIT = os.path.normpath(os.path.join(ICI, "..", "textures_cuites"))
rnd = random.Random(5)
nrg = np.random.default_rng(5)
frigo = bpy.data.objects["A_Frigo"]
coll = frigo.users_collection[0]


def fbm(R=256, oct=5):
    out = np.zeros((R, R)); amp = 1.0
    for o in range(oct):
        k = max(1, R // (4 * 2 ** o))
        a = nrg.standard_normal((R // k + 2, R // k + 2))
        a = np.kron(a, np.ones((k, k)))[:R, :R]
        for ax in (0, 1):            # lissage : pas de blocs ni de rayures
            c = np.cumsum(np.pad(a, [(k, k) if i == ax else (0, 0) for i in range(2)], mode="edge"), axis=ax)
            a = (np.take(c, range(2 * k, c.shape[ax]), axis=ax) - np.take(c, range(0, c.shape[ax] - 2 * k), axis=ax)) / (2 * k)
        out += amp * a[:R, :R]; amp *= 0.5
    return (out - out.min()) / (out.max() - out.min())


def texture(nom, fonction):
    chemin = os.path.join(CUIT, nom + ".png")
    if not os.path.exists(chemin):
        rgb = fonction()
        R = rgb.shape[0]
        im = bpy.data.images.new(nom, R, R)
        im.pixels = np.dstack([rgb, np.ones((R, R))]).astype(np.float32)[::-1].ravel()
        im.filepath_raw = chemin; im.file_format = "PNG"; im.save()
    return bpy.data.images.load(chemin, check_existing=True)


def tex_viande():
    n, m = fbm(), fbm(oct=3)
    rgb = np.dstack([0.32 + 0.25 * n, 0.08 + 0.06 * n, 0.07 + 0.04 * n])
    moisi = (m > 0.62)[..., None]
    return np.where(moisi, np.dstack([0.22 + 0.1 * n, 0.27 + 0.1 * n, 0.12 + 0 * n]), rgb)


def tex_pain():
    n, m = fbm(), fbm(oct=4)
    rgb = np.dstack([0.55 + 0.15 * n, 0.38 + 0.1 * n, 0.18 + 0.05 * n])
    return np.where((m > 0.55)[..., None], np.dstack([0.16 + 0.1 * n, 0.2 + 0.12 * n, 0.12 + 0.05 * n]), rgb)


def tex_pomme():
    n = fbm()
    return np.dstack([0.25 + 0.15 * n, 0.12 + 0.06 * n, 0.05 + 0.03 * n])


def mat(nom, couleur=(0.8, 0.8, 0.8), rough=0.6, metal=0.0, image=None, alpha=1.0, emission=0.0):
    m = bpy.data.materials.new(nom)
    m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*couleur, 1)
    b.inputs["Roughness"].default_value = rough
    b.inputs["Metallic"].default_value = metal
    if image:
        t = m.node_tree.nodes.new("ShaderNodeTexImage")
        t.image = image
        m.node_tree.links.new(t.outputs["Color"], b.inputs["Base Color"])
    if alpha < 1:
        b.inputs["Alpha"].default_value = alpha
        b.inputs["Transmission Weight"].default_value = 0.6
    return m


def objet(nom, bm, m, parent=frigo, uv_cyl=False):
    if uv_cyl:   # UV cylindrique (étiquettes)
        uv = bm.loops.layers.uv.verify()
        for f in bm.faces:
            for l in f.loops:
                p = l.vert.co
                l[uv].uv = ((math.atan2(p.y, p.x) / (2 * math.pi)) % 1.0, p.z / 0.2)
    else:   # projection cubique (la texture garde ses proportions sur chaque face)
        uv = bm.loops.layers.uv.verify()
        for f in bm.faces:
            n = f.normal
            ax = max(range(3), key=lambda i: abs(n[i]))
            for l in f.loops:
                c = l.vert.co
                u, v = (c.x, c.y) if ax == 2 else ((c.y, c.z) if ax == 0 else (c.x, c.z))
                l[uv].uv = (u * 6, v * 6)
    me = bpy.data.meshes.new(nom)
    bm.to_mesh(me); bm.free()
    me.materials.append(m)
    o = bpy.data.objects.new(nom, me)
    coll.objects.link(o)
    o.parent = parent
    o.matrix_parent_inverse = parent.matrix_world.inverted()   # coordonnées du frigo, même sous la porte
    for p in me.polygons:
        p.use_smooth = True
    return o


def cyl(r, h, segs=20, r2=None):
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=segs, radius1=r, radius2=r2 if r2 is not None else r, depth=h)
    bmesh.ops.translate(bm, verts=bm.verts, vec=V((0, 0, h / 2)))
    return bm


def tour(profil, segs=24):
    """Objet de révolution : profil [(r, z)] du bas vers le haut."""
    bm = bmesh.new()
    anneaux = []
    for r, z in profil:
        anneaux.append([bm.verts.new((r * math.cos(2 * math.pi * k / segs), r * math.sin(2 * math.pi * k / segs), z)) for k in range(segs)])
    for a, b in zip(anneaux, anneaux[1:]):
        for k in range(segs):
            bm.faces.new((a[k], a[(k + 1) % segs], b[(k + 1) % segs], b[k]))
    bm.faces.new(list(reversed(anneaux[0])))
    return bm


def poser(o, x, y, z, rz=0.0, ech=1.0):
    o.location = (x, y, z)
    o.rotation_euler = (0, 0, rz)
    o.scale = (ech, ech, ech)
    return o


def boite(lo, hi):
    bm = bmesh.new()
    r = bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.transform(bm, matrix=mathutils.Matrix.Translation((V(lo) + V(hi)) / 2) @ mathutils.Matrix.Diagonal((*(V(hi) - V(lo)), 1)), verts=r["verts"])
    return bm


def run():
    # 1) charnière côté gauche (la poignée est à droite)
    porte = bpy.data.objects["porte"]
    delta = V((-0.6, 0, 0))
    porte.location += delta
    for c in porte.children:
        c.location -= delta
    # 2) cavité : le corps est creusé par un booléen (avant ouvert)
    corps = bpy.data.objects["corps"]
    coupe = bpy.data.objects.new("coupe", bpy.data.meshes.new("coupe"))
    coll.objects.link(coupe)
    bm = boite((-0.255, -0.4, 0.13), (0.255, 0.255, 1.44))
    bm.to_mesh(coupe.data); bm.free()
    coupe.matrix_world = frigo.matrix_world
    mod = corps.modifiers.new("cavite", "BOOLEAN")
    mod.operation = "DIFFERENCE"; mod.object = coupe; mod.solver = "EXACT"
    bpy.context.view_layer.objects.active = corps
    bpy.ops.object.modifier_apply(modifier="cavite")
    bpy.data.objects.remove(coupe, do_unlink=True)
    # 3) clayettes, bac à légumes, balconnets
    chrome = bpy.data.materials.get("M_chrome") or mat("chrome", (0.6, 0.6, 0.6), 0.25, 1.0)
    plast = mat("plastique_jauni", (0.62, 0.58, 0.42), 0.5, alpha=0.75)
    for z in (0.48, 0.82, 1.14):
        bm = bmesh.new()
        for k in range(14):
            x = -0.24 + k * 0.48 / 13
            r = bmesh.ops.create_cube(bm, size=1.0)
            bmesh.ops.transform(bm, matrix=mathutils.Matrix.Translation((x, -0.02, z)) @ mathutils.Matrix.Diagonal((0.004, 0.53, 0.004, 1)), verts=r["verts"])
        for y in (-0.28, 0.24):
            r = bmesh.ops.create_cube(bm, size=1.0)
            bmesh.ops.transform(bm, matrix=mathutils.Matrix.Translation((0, y, z)) @ mathutils.Matrix.Diagonal((0.5, 0.008, 0.008, 1)), verts=r["verts"])
        objet(f"clayette_{z}", bm, chrome)
    bm = boite((-0.24, -0.27, 0.14), (0.24, 0.24, 0.36))
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.normal.z > 0.9], context="FACES")
    objet("bac_legumes", bm, plast)
    for z in (0.55, 0.95, 1.3):    # balconnets dans la porte
        bm = boite((-0.27, -0.29, z), (0.27, -0.23, z + 0.09))
        bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.normal.z > 0.9], context="FACES")
        objet(f"balconnet_{z}", bm, plast, porte)
    # 4) nourriture
    verre = mat("verre_frigo", (0.8, 0.85, 0.8), 0.08, alpha=0.3)
    lait = mat("lait_tourne", (0.82, 0.78, 0.6), 0.35)
    etq_b = mat("etiquette_bocal", image=bpy.data.images.load(os.path.join(IMAGES, "etiquette_bocal.png"), check_existing=True))
    etq_c = mat("etiquette_conserve", image=bpy.data.images.load(os.path.join(IMAGES, "etiquette_conserve.png"), check_existing=True))
    cornichons = mat("cornichons", (0.25, 0.3, 0.08), 0.4)
    formol = mat("formol", (0.55, 0.45, 0.15), 0.1, alpha=0.5)
    oeil_b = mat("oeil_blanc", (0.85, 0.8, 0.72), 0.25)
    iris = mat("iris", (0.15, 0.25, 0.2), 0.2)
    viande = mat("viande_pourrie", image=texture("Viande_Pourrie", tex_viande), rough=0.45)
    pain = mat("pain_moisi", image=texture("Pain_Moisi", tex_pain), rough=0.9)
    pomme = mat("pomme_pourrie", image=texture("Pomme_Pourrie", tex_pomme), rough=0.6)
    assiette = mat("faience", (0.82, 0.8, 0.72), 0.3)
    coquille = mat("coquille", (0.78, 0.68, 0.52), 0.6)
    fer = mat("fer_blanc", (0.6, 0.6, 0.58), 0.35, 0.9)
    # lait (étagère du haut) : bouteille en verre, lait tourné dedans
    poser(objet("bouteille_lait", tour([(0.038, 0), (0.04, 0.01), (0.04, 0.17), (0.022, 0.21), (0.017, 0.24), (0.018, 0.245)]), verre), -0.15, 0.05, 1.145)
    poser(objet("lait", tour([(0.035, 0.0), (0.035, 0.15)]), lait), -0.15, 0.05, 1.15)
    # bocaux étiquetés
    for i, (x, y) in enumerate(((0.05, 0.1), (0.15, -0.05))):
        poser(objet(f"bocal_{i}", cyl(0.045, 0.14), verre), x, y, 1.145)
        poser(objet(f"bocal_{i}_contenu", cyl(0.04, 0.11), cornichons), x, y, 1.15)
        poser(objet(f"bocal_{i}_etiquette", cyl(0.0455, 0.06, 24), etq_b, uv_cyl=True), x, y, 1.18)
        poser(objet(f"bocal_{i}_couvercle", cyl(0.047, 0.018), fer), x, y, 1.285)
    # bocal à l'œil, au fond, à moitié caché
    poser(objet("bocal_oeil", cyl(0.05, 0.16), verre), 0.12, 0.1, 0.825)
    poser(objet("bocal_oeil_formol", cyl(0.046, 0.13), formol), 0.12, 0.1, 0.83)
    bm = bmesh.new(); bmesh.ops.create_uvsphere(bm, u_segments=16, v_segments=10, radius=0.028)
    o = poser(objet("oeil", bm, oeil_b), 0.115, 0.08, 0.9)
    bm = bmesh.new(); bmesh.ops.create_uvsphere(bm, u_segments=12, v_segments=6, radius=0.012)
    poser(objet("oeil_iris", bm, iris), 0.113, 0.054, 0.9)
    # assiette et viande avariée (étagère du milieu)
    poser(objet("assiette", cyl(0.11, 0.012, 28, 0.09), assiette), -0.08, -0.08, 0.825)
    bm = bmesh.new(); bmesh.ops.create_icosphere(bm, subdivisions=3, radius=0.07)
    for v in bm.verts:            # morceau de viande affaissé, bosselé, déchiré sur un bord
        v.co.z *= 0.42
        v.co *= 1 + 0.22 * math.sin(v.co.x * 61) * math.cos(v.co.y * 47) + 0.12 * math.sin(v.co.y * 113 + v.co.x * 37)
        if v.co.x > 0.04:
            v.co.z *= 0.6
    poser(objet("viande", bm, viande), -0.08, -0.08, 0.86, 0.4)
    # œufs dans un bol
    poser(objet("bol", tour([(0.05, 0), (0.08, 0.05), (0.075, 0.05), (0.045, 0.006)]), assiette), 0.12, -0.15, 0.485)
    for k in range(4):
        bm = bmesh.new(); bmesh.ops.create_uvsphere(bm, u_segments=12, v_segments=8, radius=0.022)
        for v in bm.verts:
            v.co.z *= 1.3
        poser(objet(f"oeuf_{k}", bm, coquille), 0.12 + 0.025 * math.cos(k * 1.6), -0.15 + 0.025 * math.sin(k * 1.6), 0.51, rnd.uniform(0, 3))
    # conserve entamée, pain moisi, pommes pourries
    poser(objet("conserve", cyl(0.037, 0.1), fer), -0.17, 0.12, 0.485)
    poser(objet("conserve_etiquette", cyl(0.0375, 0.07, 24), etq_c, uv_cyl=True), -0.17, 0.12, 0.5)
    bm = boite((-0.1, -0.045, 0), (0.1, 0.045, 0.07))
    bmesh.ops.bevel(bm, geom=bm.edges[:], offset=0.02, segments=3, affect="EDGES")
    poser(objet("pain", bm, pain), -0.05, 0.12, 0.485, 0.3)
    for k in range(3):
        bm = bmesh.new(); bmesh.ops.create_uvsphere(bm, u_segments=14, v_segments=10, radius=0.034)
        for v in bm.verts:
            v.co.z *= 0.8 - 0.15 * (v.co.x > 0.01)
        poser(objet(f"pomme_{k}", bm, pomme), -0.12 + k * 0.09, -0.05 + 0.04 * k, 0.15, rnd.uniform(0, 6))
    # bouteilles dans la porte
    for k in range(2):
        b = objet(f"bouteille_porte_{k}", tour([(0.03, 0), (0.03, 0.18), (0.012, 0.24), (0.012, 0.26)]), verre, porte)
        b.location = (-0.15 + k * 0.12, -0.26, 0.955)
    # 5) crasse de frigo abandonné : moisissure dans les coins, coulures au fond, auréole sous l'assiette
    cuit = os.path.normpath(os.path.join(ICI, "..", "textures_cuites"))
    for nom_t, quads in (("D_moisissure", [((-0.254, 0.0, 0.3), (1, 0, 0), 0.35), ((0.254, 0.1, 1.3), (-1, 0, 0), 0.3), ((0.15, 0.254, 0.7), (0, -1, 0), 0.4)]),
                         ("D_coulure", [((0.0, 0.254, 1.1), (0, -1, 0), 0.45), ((-0.1, 0.254, 0.6), (0, -1, 0), 0.4)]),
                         ("D_aureole", [((-0.08, -0.08, 0.486), (0, 0, 1), 0.3)])):
        chemin = os.path.join(cuit, nom_t + ".png")
        if not os.path.exists(chemin):
            continue
        m = bpy.data.materials.new("crasse_" + nom_t)
        m.use_nodes = True
        b = m.node_tree.nodes["Principled BSDF"]
        t = m.node_tree.nodes.new("ShaderNodeTexImage")
        t.image = bpy.data.images.load(chemin, check_existing=True)
        m.node_tree.links.new(t.outputs["Color"], b.inputs["Base Color"])
        m.node_tree.links.new(t.outputs["Alpha"], b.inputs["Alpha"])
        for k, (c, n, taille) in enumerate(quads):
            bm = bmesh.new()
            n = V(n)
            haut = V((0, 1, 0)) if abs(n.z) > 0.5 else V((0, 0, 1))
            tg = haut.cross(n).normalized(); up = n.cross(tg).normalized()
            vs = [bm.verts.new(V(c) + n * 0.002 + tg * a * taille / 2 + up * b_ * taille / 2) for a, b_ in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
            f = bm.faces.new(vs)
            uvl = bm.loops.layers.uv.new("UVMap")
            for l, uvv in zip(f.loops, ((0, 0), (1, 0), (1, 1), (0, 1))):
                l[uvl].uv = uvv
            me = bpy.data.meshes.new(f"crasse_{nom_t}_{k}")
            bm.to_mesh(me); bm.free()
            me.materials.append(m)
            o = bpy.data.objects.new(me.name, me)
            coll.objects.link(o)
            o.parent = frigo
    bpy.ops.wm.save_as_mainfile(filepath=SORTIE, copy=True)
    print("FRIGO_OK")


run()
