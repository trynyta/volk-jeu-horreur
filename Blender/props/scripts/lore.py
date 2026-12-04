# -*- coding: utf-8 -*-
"""Objets liés au lore de Volk : autel de grand-mère, crâne de loup, griffures, porte d'entrée, armoire sculptée."""
import bpy, math, random, os
from mathutils import Vector
from lib import *
import lib
from salon import _cushion, _plane_uv
IMG = os.path.join(lib.TEX, 'images')

def crane_geo(name, loc, s=1.0, rotz=0):
    """Crâne de loup : volumes fusionnés (remaillage voxel), orbites et nez creusés, os jauni et sale."""
    bone = mat('porcelain', tile=0.05, tint=(0.6, 0.52, 0.38), tint_mix=1.0, stains=3.0, dirt=1.0)
    g = empty(name, loc); g.rotation_euler.z = math.radians(rotz)
    parts = [sphere(name + '_boite', 0.05 * s, (0, 0.035 * s, 0.048 * s), bone, segs=24, rings=14, scale=(0.8, 1.45, 0.7), parent=g),
             sphere(name + '_museau', 0.033 * s, (0, -0.075 * s, 0.032 * s), bone, segs=20, rings=12, scale=(0.62, 2.3, 0.5), parent=g),
             box(name + '_crete', (0.008 * s, 0.1 * s, 0.02 * s), (0, 0.045 * s, 0.078 * s), bone, bevel=0, parent=g)]
    for k in (-1, 1):
        parts.append(tube(name + f'_arcade{k}', [(k * 0.02 * s, -0.06 * s, 0.03 * s), (k * 0.048 * s, -0.01 * s, 0.035 * s), (k * 0.04 * s, 0.04 * s, 0.03 * s)], 0.009 * s, bone, parent=g))
    for o in bpy.context.selected_objects: o.select_set(False)
    for o in parts: lib._apply_mods(o); o.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    bpy.ops.object.join()
    sk = parts[0]
    md = sk.modifiers.new('rm', 'REMESH'); md.mode = 'VOXEL'; md.voxel_size = 0.0025 * s
    lib._apply_mods(sk)
    for k in (-1, 1):  # orbites
        cut(sk, sphere('orb', 0.015 * s, (k * 0.03 * s, -0.022 * s, 0.062 * s), None, segs=12, rings=8, scale=(1.1, 1, 0.9)))
    cut(sk, sphere('nez', 0.01 * s, (0, -0.15 * s, 0.038 * s), None, segs=10, rings=6, scale=(1.0, 1.6, 1.2)))
    tx = bpy.data.textures.new('os_bruit', 'CLOUDS'); tx.noise_scale = 0.01 * s
    d = sk.modifiers.new('bruit', 'DISPLACE'); d.texture = tx; d.strength = 0.002 * s
    lib._apply_mods(sk)
    for k in (-1, 1):
        cyl(name + f'_croc{k}', 0.005 * s, 0.026 * s, (k * 0.016 * s, -0.115 * s, 0.03 * s), bone, verts=6, r2=0.0008, rot=(180, 0, 0), parent=g)
    for t in range(6):
        cyl(name + f'_dent{t}', 0.0028 * s, 0.01 * s, (-0.012 * s + t * 0.0048 * s, -0.128 * s, 0.022 * s), bone, verts=5, r2=0.0008, rot=(180, 0, 0), parent=g, bevel=0)
    mj = sphere(name + '_machoire', 0.03 * s, (0.004 * s, -0.045 * s, 0.006 * s), bone, segs=14, rings=6, scale=(0.7, 2.3, 0.28), parent=g)
    mj.rotation_euler.z = math.radians(6)
    return g

def crane_loup():
    with Asset('Crane_Loup', 'Lore'):
        crane_geo('crane', (0, 0, 0), 1.6)

def autel():
    """Autel de grand-mère : petite table couverte d'une nappe brodée, icône, bougies fondues, crâne de loup, cercle de sel."""
    with Asset('Autel_Rituel', 'Lore'):
        w = mat('wood_dark', tile=0.5)
        box('plateau', (0.8, 0.45, 0.03), (0, 0, 0.75), w, bevel=0.005)
        legs4('pied', 0.74, 0.4, 0.735, 0.02, w, inset=0.03, turned=True)
        floor = plane('sol_tmp', (4, 4), (0, 0, 0), None)
        c = plane('nappe', (0.95, 0.65), (0, 0, 0.82), mat('fabric_dirty', tile=0.3, tint=(0.85, 0.8, 0.7), tint_mix=0.6, stains=2.0), subdiv=36)
        cloth_sim(c, [obj('plateau'), floor], frames=35)
        bpy.data.objects.remove(floor)
        solidify(c, 0.003)
        # broderie rouge (bandes)
        for s in (-1, 1):
            box(f'broderie{s}', (0.9, 0.012, 0.002), (0, s * 0.2, 0.788), mat_color('fil_rouge', (0.45, 0.04, 0.03), 0.8), bevel=0)
        # icône debout au fond
        g = empty('icone', (0, 0.17, 0.79)); g.rotation_euler.x = math.radians(-10)
        box('icone_bois', (0.18, 0.02, 0.24), (0, 0, 0.12), w, bevel=0.004, parent=g)
        p = plane('icone_img', (0.15, 0.21), (0, -0.011, 0.12), mat_image('icone', os.path.join(IMG, 'icone.png'), 0.3), rot=(90, 0, 0), parent=g)
        lib.after(lambda: _plane_uv(p))
        # bougies fondues de tailles diverses
        random.seed(61)
        wax = mat('wax')
        for k, (x, y, h) in enumerate([(-0.3, 0.1, 0.12), (-0.22, 0.14, 0.06), (0.28, 0.12, 0.15), (0.33, 0.02, 0.05), (-0.32, -0.05, 0.03)]):
            lathe(f'bougie{k}', [(0, 0), (0.018, 0), (0.017, h * 0.8), (0.019, h), (0.008, h * 0.97), (0, h * 0.96)], (x, y, 0.79), wax, segs=14)
            lathe(f'flaque{k}', [(0, 0), (0.04, 0), (0.035, 0.004), (0, 0.005)], (x + 0.01, y, 0.789), wax, segs=14)
        crane_geo('crane', (0.05, -0.02, 0.792), 1.2, 20)
        # bol en bois, cercle de sel, cheveux tressés (berceuse), ruban
        lathe('bol', [(0, 0), (0.04, 0), (0.07, 0.04), (0.068, 0.045), (0.035, 0.008), (0, 0.008)], (-0.12, -0.12, 0.79), mat('wood_walnut', tile=0.1), segs=20)
        for k in range(40):
            a = 2 * math.pi * k / 40
            sphere(f'sel{k}', 0.006, (0.05 + 0.16 * math.cos(a), -0.02 + 0.12 * math.sin(a), 0.79), mat_color('sel', (0.7, 0.68, 0.62), 0.9, dust=0, dirt=0.2), segs=5, rings=3, scale=(1.5, 1.5, 0.5))
        tube('tresse', [(0.18, -0.15, 0.792), (0.24, -0.12, 0.792), (0.3, -0.16, 0.792)], 0.006, mat('wool', tile=0.03, tint=(0.4, 0.38, 0.35), tint_mix=1.0))
        box('carnet_berceuse', (0.1, 0.14, 0.015), (-0.12, 0.05, 0.795), mat('leather', tile=0.1), bevel=0.003, rot=(0, 0, -15))

def griffures_mur():
    """Griffures du monstre : entailles effilées posées à même le mur (plâtre arraché, fond sombre).
    Faces simples tournées vers la pièce (-Y) : AmenagementPieces.Griffures() s'oriente sur leur normale."""
    with Asset('Griffures_Mur', 'Lore', wall=True):
        platre = mat('plaster', tile=0.3, tint=(0.62, 0.56, 0.48), tint_mix=0.5)
        creux = mat_color('creux_griffure', (0.025, 0.012, 0.008), 0.95)
        random.seed(62)

        def entaille(name, x, z, ang, L, larg, y, m):
            # lame courbe : pointue aux deux bouts, bords irréguliers
            a = math.radians(ang); d = (math.sin(a), -math.cos(a)); n = (-d[1], d[0])
            N = 9; bord = ([], [])
            for i in range(N + 1):
                t = i / N
                w = larg * math.sin(math.pi * t) ** 0.7 * random.uniform(0.7, 1.15)
                c = 0.025 * math.sin(math.pi * t)
                for s, side in zip((1, -1), bord):
                    o = c + s * w / 2
                    side.append((x + d[0] * L * t + n[0] * o, y, z + d[1] * L * t + n[1] * o))
            verts = bord[0] + bord[1]
            faces = [(i, i + 1, N + 2 + i, N + 1 + i) for i in range(N)]
            me = bpy.data.meshes.new(name); me.from_pydata(verts, [], faces); me.update()
            if sum(p.normal.y for p in me.polygons) > 0: me.flip_normals()
            me.materials.append(m)
            lib._link(bpy.data.objects.new(name, me))

        for grp, (x0, z0, ang) in enumerate([(-0.3, 1.6, -20), (0.25, 1.1, 15), (-0.1, 0.7, -5)]):
            for k in range(4):
                L = random.uniform(0.45, 0.65); a = ang + random.uniform(-4, 4)
                x, z = x0 + k * 0.06, z0 - random.uniform(0, 0.05)
                st = random.getstate()
                entaille(f'bord{grp}{k}', x, z, a, L, 0.028, -0.004, platre)
                random.setstate(st)
                entaille(f'creux{grp}{k}', x, z, a, L, 0.012, -0.005, creux)

def porte_entree():
    """Porte d'entrée en bois massif avec imposte vitrée, heurtoir, verrous, planches clouées en travers."""
    with Asset('Porte_Entree', 'Structure'):
        w = mat('wood_peel_dark', tile=1.0); W, H = 0.95, 2.1
        for s in (-1, 1):
            box(f'montant{s}', (0.1, 0.16, H + 0.45), (s * (W / 2 + 0.05), 0, (H + 0.45) / 2), w, bevel=0.008)
        box('linteau', (W + 0.2, 0.16, 0.1), (0, 0, H + 0.5), w, bevel=0.008)
        box('traverse_imposte', (W, 0.12, 0.06), (0, 0, H + 0.03), w, bevel=0.005)
        box('imposte', (W - 0.04, 0.006, 0.35), (0, 0, H + 0.24), mat_glass('verre_sale', (0.6, 0.65, 0.6), 0.3, dirt=0.9), bevel=0)
        for k in range(3):
            box(f'barreau_imposte{k}', (0.02, 0.03, 0.35), (-W / 4 + k * W / 4, -0.02, H + 0.24), mat('rust_iron', tile=0.1), bevel=0.002)
        pv = empty('porte', (-W / 2, 0, 0))
        T = 0.06
        box('vantail', (W, T, H), (W / 2, 0, H / 2), w, bevel=0.006, parent=pv)
        for z in (0.4, 1.0, 1.6):
            box(f'traverse{z}', (W - 0.1, 0.02, 0.12), (W / 2, -T / 2 - 0.01, z), w, bevel=0.004, parent=pv)
        b = mat('rust_iron', tile=0.1)
        tube('heurtoir', [(W / 2 + 0.06 * math.cos(t), -T / 2 - 0.03, 1.45 + 0.06 * math.sin(t)) for t in [i * math.pi / 8 for i in range(17)]], 0.008, b, closed=True, parent=pv)
        sphere('tete_heurtoir', 0.025, (W / 2, -T / 2 - 0.02, 1.52), mat('brass'), segs=10, rings=6, parent=pv)
        for z in (0.9, 1.15):
            box(f'verrou{z}', (0.12, 0.02, 0.04), (W - 0.12, -T / 2 - 0.01, z), b, bevel=0.003, parent=pv)
        box('poignee', (0.03, 0.06, 0.12), (W - 0.08, -T / 2 - 0.03, 1.0), mat('brass'), bevel=0.008, parent=pv)
        cyl('serrure', 0.008, 0.02, (W - 0.08, -T / 2 - 0.005, 0.92), mat_color('noir', (0.01, 0.01, 0.01), 0.9), verts=8, rot=(90, 0, 0), origin='center', parent=pv)
        for z in (0.25, H - 0.25):
            box(f'penture{z}', (0.4, 0.008, 0.05), (0.2, -T / 2 - 0.004, z), b, bevel=0.002, parent=pv)
        # chaîne de sécurité pendante
        tube('chainette', [(W - 0.05, -T / 2 - 0.02, 1.3), (W + 0.04, -0.1, 1.2), (W + 0.1, -0.1, 1.28)], 0.003, b)

def armoire_sculptee():
    """Seconde armoire (cachette) : bois noir sculpté, fronton, une porte miroir fendue."""
    import chambre
    chambre.armoire('Armoire_Sculptee', 1.3, 2.15, 0.62, mat('wood_black', tile=1.0), mirror=True)


def billot_boucher():
    with Asset('Billot_Boucher', 'Lore'):
        w = mat('wood_raw', tile=0.5, stains=2.5, blood=1.0)
        cyl('billot', 0.3, 0.75, (0, 0, 0), w, verts=24, bevel=0.02)
        for k in range(3):
            tube(f'cercle{k}', [(0.305 * math.cos(t), 0.305 * math.sin(t), 0.1 + k * 0.28) for t in [i * math.pi / 12 for i in range(25)]], 0.008, mat('rust_iron', tile=0.1), closed=True)
        g = empty('couperet', (0.05, 0.0, 0.75)); g.rotation_euler = (math.radians(8), 0, math.radians(30))
        box('lame', (0.2, 0.004, 0.11), (0, 0, 0.03), mat('rust_iron', tile=0.1, blood=1.2), bevel=0.001, parent=g)
        cyl('manche', 0.014, 0.13, (-0.1, 0, 0.07), mat('wood_dark', tile=0.1), verts=8, rot=(0, -90, 0), parent=g)
        for k in range(5):  # entailles sur le dessus
            box(f'entaille{k}', (0.2, 0.003, 0.006), (random.uniform(-0.1, 0.1), random.uniform(-0.15, 0.15), 0.751), mat_color('entaille', (0.12, 0.05, 0.03), 0.8), bevel=0, rot=(0, 0, random.uniform(0, 180)))

def hachoir_viande():
    with Asset('Hachoir_Viande', 'Cuisine'):
        m = mat('iron', tile=0.1)
        lathe('corps', [(0, 0), (0.045, 0), (0.045, 0.16), (0, 0.16)], (0, 0, 0.06), m, segs=20, rot=(0, 90, 0))
        lathe('tremie', [(0.03, 0), (0.07, 0.08), (0.065, 0.085), (0.025, 0.005)], (0.02, 0, 0.1), m, segs=20, close_top=False, close_bot=False)
        cyl('grille', 0.047, 0.01, (0.165, 0, 0.06), mat('rust_iron', tile=0.05), verts=20, rot=(0, 90, 0), origin='center')
        tube('manivelle', [(-0.01, 0, 0.06), (-0.04, 0, 0.06), (-0.04, 0, 0.2), (-0.07, 0, 0.2)], 0.008, m, smooth=False)
        cyl('poignee', 0.012, 0.06, (-0.07, 0, 0.2), mat('wood_dark', tile=0.05), verts=8, rot=(0, 90, 0), origin='center')
        tube('pince', [(0.06, 0, 0.0), (0.06, 0, -0.06), (0.06, 0.0, -0.08)], 0.01, m, smooth=False)
        lathe('bol', [(0, 0), (0.08, 0), (0.1, 0.06), (0.095, 0.065), (0.075, 0.005), (0, 0.005)], (0.2, 0, -0.08), mat('enamel_white', tile=0.1, blood=1.0), segs=20)

def cage_animal():
    with Asset('Cage_Animal', 'Sous_Sol'):
        fe = mat('rust_iron', tile=0.3)
        W, D, H = 1.2, 0.8, 0.9
        for sx in (-1, 1):
            for sy in (-1, 1):
                box(f'coin{sx}{sy}', (0.03, 0.03, H), (sx * W / 2, sy * D / 2, H / 2), fe, bevel=0.003)
        for z in (0.02, H):
            for sy in (-1, 1):
                tube(f'lisse_x{z}{sy}', [(-W / 2, sy * D / 2, z), (W / 2, sy * D / 2, z)], 0.01, fe, smooth=False)
            for sx in (-1, 1):
                tube(f'lisse_y{z}{sx}', [(sx * W / 2, -D / 2, z), (sx * W / 2, D / 2, z)], 0.01, fe, smooth=False)
        for k in range(1, 12):
            x = -W / 2 + W * k / 12
            for sy in (-1, 1):
                if sy < 0 and 4 <= k <= 7: continue  # barreaux tordus / arrachés devant
                tube(f'barreau{k}{sy}', [(x, sy * D / 2, 0.02), (x, sy * D / 2, H)], 0.006, fe, smooth=False)
        for k in range(4, 8):
            x = -W / 2 + W * k / 12
            tube(f'tordu{k}', [(x, -D / 2, 0.02), (x - 0.05 * (k - 5.5), -D / 2 - 0.15, 0.45), (x, -D / 2, H)], 0.006, fe)
        for k in range(1, 8):
            y = -D / 2 + D * k / 8
            for sx in (-1, 1):
                tube(f'cote{k}{sx}', [(sx * W / 2, y, 0.02), (sx * W / 2, y, H)], 0.006, fe, smooth=False)
        box('fond', (W, D, 0.02), (0, 0, 0.01), mat('wood_raw', tile=0.5, stains=2.5, blood=0.7), bevel=0.003)
        for k in range(6):  # paille sale, os
            tube(f'paille{k}', [(random.uniform(-0.5, 0.5), random.uniform(-0.3, 0.3), 0.025), (random.uniform(-0.5, 0.5), random.uniform(-0.3, 0.3), 0.03)], 0.004, mat_color('paille', (0.4, 0.33, 0.18), 0.9), smooth=False)
        cyl('os', 0.012, 0.18, (0.2, 0.1, 0.035), mat('porcelain', tile=0.05, tint=(0.7, 0.62, 0.45), tint_mix=0.9), verts=8, rot=(0, 90, 30), origin='center')

def chaines_mur():
    with Asset('Chaines_Mur', 'Lore', wall=True):
        fe = mat('rust_iron', tile=0.1)
        for k, x in enumerate((-0.4, 0.4)):
            box(f'platine{k}', (0.1, 0.02, 0.1), (x, -0.01, 1.6), fe, bevel=0.004)
            tube(f'anneau{k}', [(x + 0.04 * math.cos(t), -0.04, 1.56 + 0.04 * math.sin(t)) for t in [i * math.pi / 8 for i in range(17)]], 0.007, fe, closed=True)
            for i in range(14):
                z = 1.5 - i * 0.045
                g = empty(f'maillon{k}{i}', (x + 0.02 * math.sin(i * 0.4), -0.05 - 0.01 * i * (0.3 if k else 0.6), z))
                g.rotation_euler = (0, 0, math.radians(90 if i % 2 else 0))
                tube(f'maillon_m{k}{i}', [(0.011 * math.cos(t), 0, 0.02 * math.sin(t)) for t in [j * math.pi / 6 for j in range(13)]], 0.004, fe, closed=True, parent=g)
        # traces de griffes et de sang sur le mur sous les chaînes

def build_all():
    crane_loup(); autel(); griffures_mur(); porte_entree(); armoire_sculptee(); billot_boucher(); hachoir_viande(); cage_animal(); chaines_mur()

BUILDERS = {k: v for k, v in globals().items() if callable(v) and not k.startswith('_') and k not in ('build_all',)}
