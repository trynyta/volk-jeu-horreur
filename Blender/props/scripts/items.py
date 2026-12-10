# -*- coding: utf-8 -*-
"""Objets utilisables du jeu (section 5 et 7 des consignes)."""
import bpy, math, random, os
from mathutils import Vector
from lib import *
import lib
IMG = os.path.join(lib.TEX, 'images')

def lampe_torche():
    with Asset('Lampe_Torche', 'Items'):
        body = mat('enamel_green', tile=0.3)
        rub = mat('plastic_black', tile=0.2)
        # corps couché sur le côté (axe X), origine au sol
        g = empty('g', (0, 0, 0.022))
        lathe('corps', [(0.018, 0), (0.019, 0.005), (0.019, 0.15), (0.021, 0.155), (0.021, 0.16), (0.03, 0.2), (0.032, 0.205),
                        (0.032, 0.225), (0.029, 0.228), (0.0, 0.228)], (-0.11, 0, 0), body, segs=28, rot=(0, 90, 0), parent=g)
        for i in range(6):  # bagues anti-dérapantes
            cyl(f'bague{i}', 0.0195, 0.006, (-0.09 + i * 0.012, 0, 0), rub, verts=24, rot=(0, 90, 0), origin='center', parent=g)
        cyl('verre', 0.027, 0.002, (0.118, 0, 0), mat_glass('glass_lens', (0.9, 0.9, 0.85), 0.05), verts=28, rot=(0, 90, 0), origin='center', bevel=0, parent=g)
        lathe('reflecteur', [(0.006, 0), (0.026, 0.03), (0.0265, 0.031)], (0.085, 0, 0), mat('chrome'), segs=24, rot=(0, 90, 0), close_top=False, parent=g)
        box('bouton', (0.018, 0.01, 0.008), (0.03, 0, 0.021), mat('plastic_black'), bevel=0.002, parent=g)
        cyl('culot', 0.0185, 0.01, (-0.115, 0, 0), mat('chrome'), verts=24, rot=(0, 90, 0), origin='center', parent=g)
        tube('dragonne', [(-0.125, 0, 0), (-0.14, 0.0, 0.01), (-0.16, 0.02, 0), (-0.15, 0.04, -0.012), (-0.13, 0.03, -0.018)], 0.002, mat('rope'), parent=g)

def pile():
    with Asset('Pile', 'Items'):
        lab = mat_image('etiquette_pile', os.path.join(IMG, 'etiquette_pile.png'), 0.5)
        b = cyl('corps', 0.017, 0.058, (0, 0, 0), lab, verts=24, bevel=0.0015, rot=(0, 0, 0))
        cyl('plot', 0.005, 0.0025, (0, 0, 0.058), mat('chrome'), verts=12, bevel=0.0005)
        cyl('bas', 0.0165, 0.0012, (0, 0, -0.0005), mat('chrome'), verts=24, bevel=0.0004)
        after(lambda: _cyl_uv(b))

def _cyl_uv(ob):
    """UV cylindrique pour les étiquettes (après finish)."""
    me = ob.data
    uvl = me.uv_layers.active
    for p in me.polygons:
        for li in p.loop_indices:
            co = me.vertices[me.loops[li].vertex_index].co
            a = (math.atan2(co.y, co.x) / (2 * math.pi)) % 1.0
            uvl.data[li].uv = (a, co.z / max(ob.dimensions.z, 1e-4))
    # correction couture
    for p in me.polygons:
        us = [uvl.data[li].uv.x for li in p.loop_indices]
        if max(us) - min(us) > 0.5:
            for li in p.loop_indices:
                if uvl.data[li].uv.x < 0.5: uvl.data[li].uv.x += 1

def cle(name='Cle', variant=0):
    with Asset(name, 'Items'):
        m = mat('brass') if variant != 1 else mat('iron')
        g = empty('g', (0, 0, 0.004))
        if variant == 2:  # tête en trèfle
            for a in (0, 120, 240):
                tube(f'anneau{a}', [(0.012 * math.cos(math.radians(a + t)) - 0.05 + 0.008 * math.cos(math.radians(a)),
                                    0.012 * math.sin(math.radians(a + t)) + 0.008 * math.sin(math.radians(a)), 0) for t in range(0, 361, 30)],
                     0.0025, m, closed=True, parent=g)
        else:
            tube('anneau', [(0.014 * math.cos(math.radians(t)) - 0.045, 0.014 * math.sin(math.radians(t)) * (1.2 if variant else 1), 0)
                            for t in range(0, 360, 20)], 0.003, m, closed=True, parent=g)
        cyl('tige', 0.0028, 0.075, (-0.03, 0, 0), m, verts=10, rot=(0, 90, 0), origin='bottom', parent=g)
        cyl('col', 0.0045, 0.006, (-0.032, 0, 0), m, verts=12, rot=(0, 90, 0), origin='center', parent=g)
        box('panneton', (0.014, 0.002 + 0.002, 0.016), (0.035, 0, -0.008), m, bevel=0.0007, parent=g)
        box('dent1', (0.004, 0.004, 0.006), (0.031, 0, -0.019), m, bevel=0.0005, parent=g)
        box('dent2', (0.004, 0.004, 0.004), (0.039, 0, -0.018), m, bevel=0.0005, parent=g)
        if variant == 0:  # étiquette en carton attachée
            tube('ficelle', [(-0.058, 0, 0), (-0.07, 0.006, 0.0), (-0.085, 0.01, 0)], 0.0007, mat('rope'), parent=g)
            box('etiquette', (0.03, 0.018, 0.0008), (-0.1, 0.012, -0.002), mat('cardboard', tile=0.1), bevel=0.0002, rot=(0, 0, 15), parent=g)

def allumettes():
    with Asset('Boite_Allumettes', 'Items'):
        lab = mat_image('etiquette_allumettes', os.path.join(IMG, 'etiquette_allumettes.png'), 0.7)
        cb = mat('cardboard', tile=0.15)
        w, d, h = 0.052, 0.036, 0.015
        s = box('etui', (w, d, h), (0, 0, h / 2), cb, bevel=0.0008)
        top = plane('etiquette', (w * 0.98, d * 0.98), (0, 0, h + 0.0003), lab)
        # tiroir sorti
        t = box('tiroir', (w * 0.95, d * 0.93, h * 0.85), (0.022, 0, h * 0.45), mat('cardboard', tile=0.1, tint=(0.8, 0.7, 0.5), tint_mix=0.5), bevel=0.0005)
        wood = mat('wood_raw', tile=0.05)
        red = mat_color('allumette_tete', (0.35, 0.05, 0.03), 0.7)
        for i in range(9):
            y = -0.013 + i * 0.0032
            cyl(f'all{i}', 0.0011, 0.046, (0.003, y, h * 0.8), wood, verts=6, rot=(0, 90, random.uniform(-3, 3)), origin='bottom', bevel=0)
            sphere(f'tete{i}', 0.0017, (0.049, y, h * 0.8), red, segs=8, rings=5, scale=(1.3, 1, 1))
        # deux allumettes dehors, une brûlée
        cyl('dehors', 0.0011, 0.046, (-0.02, 0.035, 0.0011), wood, verts=6, rot=(0, 90, 30), origin='bottom', bevel=0)
        cyl('brulee', 0.0011, 0.03, (0.02, -0.04, 0.0011), mat_color('charbon', (0.02, 0.02, 0.02), 0.9), verts=6, rot=(0, 90, -60), origin='bottom', bevel=0)

def bougie(name='Bougie', h=0.14, r=0.02, holder=True, burnt=0.3, lit=False):
    with Asset(name, 'Items'):
        wax = mat('wax')
        z0 = 0.0
        if holder:
            # bougeoir à plateau en laiton terni avec anse
            b = mat('brass')
            lathe('bougeoir', [(0.0, 0), (0.055, 0), (0.058, 0.004), (0.056, 0.012), (0.05, 0.014), (0.02, 0.015), (0.017, 0.02),
                               (0.022, 0.03), (0.024, 0.045), (0.021, 0.047), (0.021, 0.04), (0.0, 0.04)], (0, 0, 0), b, segs=32, close_top=False)
            tube('anse', [(0.05, 0, 0.012), (0.075, 0, 0.018), (0.082, 0, 0.035), (0.072, 0, 0.045), (0.062, 0, 0.04)], 0.0035, b)
            z0 = 0.04
        hh = h * (1 - burnt)
        prof = [(0, 0), (r, 0), (r, hh * 0.6)]
        # haut fondu irrégulier, creusé
        prof += [(r * 1.02, hh * 0.85), (r * 0.98, hh), (r * 0.8, hh * 0.985), (r * 0.3, hh * 0.96), (0.0, hh * 0.955)]
        c = lathe('cire', prof, (0, 0, z0), wax, segs=24)
        random.seed(3)
        for v in c.data.vertices:
            if v.co.z > hh * 0.8:
                v.co.z += random.uniform(-0.006, 0.004)
        # coulures
        for i in range(5):
            a = random.uniform(0, 2 * math.pi); L = random.uniform(0.02, hh * 0.7)
            x, y = math.cos(a) * r, math.sin(a) * r
            pts = [(x * 1.0, y * 1.0, z0 + hh * 0.97), (x * 1.08, y * 1.08, z0 + hh * 0.9), (x * 1.06, y * 1.06, z0 + hh * 0.97 - L * 0.6), (x * 1.04, y * 1.04, z0 + hh * 0.97 - L)]
            tube(f'coulure{i}', pts, random.uniform(0.0025, 0.004), wax)
        # flaque de cire au pied
        if holder:
            lathe('flaque', [(0, 0), (0.035, 0), (0.033, 0.003), (0.0, 0.004)], (0.005, 0.003, 0.015), wax, segs=20)
        cyl('meche', 0.0009, 0.012, (0, 0, z0 + hh * 0.955), mat_color('meche', (0.02, 0.02, 0.02), 0.9), verts=6, bevel=0)
        if lit:
            f = sphere('flamme', 0.005, (0, 0, z0 + hh * 0.955 + 0.017), mat_emit('flamme', (1.0, 0.55, 0.15), 30), segs=12, rings=8, scale=(1, 1, 2.6))

def boisson():
    with Asset('Boisson_Endurance', 'Items'):
        glass = mat_glass('verre_brun', (0.35, 0.18, 0.06), 0.15)
        prof = [(0.0, 0), (0.03, 0), (0.032, 0.004), (0.032, 0.11), (0.028, 0.14), (0.014, 0.17), (0.012, 0.2), (0.0135, 0.205), (0.0135, 0.21), (0.0, 0.21)]
        lathe('bouteille', prof, (0, 0, 0), glass, segs=32)
        # liquide
        lathe('liquide', [(0, 0.004), (0.029, 0.004), (0.029, 0.12), (0.0, 0.12)], (0, 0, 0), mat_color('liquide', (0.25, 0.08, 0.02), 0.1), segs=24)
        cap = mat_color('capsule', (0.55, 0.1, 0.06), 0.35, 0.8)
        lathe('capsule', [(0, 0.209), (0.0145, 0.209), (0.0148, 0.218), (0.0, 0.219)], (0, 0, 0), cap, segs=20)
        lab = mat_image('etiquette_boisson', os.path.join(IMG, 'etiquette_boisson.png'), 0.6)
        l = cyl('etiquette', 0.0325, 0.06, (0, 0, 0.03), lab, verts=32, bevel=0, cap=False)
        after(lambda: _cyl_uv(l))

def piege_loup():
    """Piège à mâchoires armé : mâchoires ouvertes à plat, dents, plaque de déclenchement, ressorts en V, chaîne."""
    with Asset('Piege_Loup', 'Items'):
        m = mat('rust_iron', tile=0.3)
        R = 0.15
        box('barre', (0.42, 0.05, 0.014), (0, 0, 0.007), m, bevel=0.003)
        cyl('plaque', 0.055, 0.008, (0, 0, 0.014), m, verts=24, bevel=0.002)
        box('gachette', (0.012, 0.11, 0.006), (0, 0.06, 0.02), m, bevel=0.002)
        for s_ in (-1, 1):
            # mâchoire = arc plat épais
            pts = [(R * math.cos(math.radians(a_)), s_ * R * math.sin(math.radians(a_)), 0.02) for a_ in range(0, 181, 10)]
            j = tube(f'machoire{s_}', pts, 0.01, m, smooth=False)
            j.scale.z = 0.55
            # dents triangulaires dressées vers le centre
            for a_ in range(12, 172, 12):
                ca, sa = math.cos(math.radians(a_)), s_ * math.sin(math.radians(a_))
                t = extrude_shape(f'dent{s_}_{a_}', [(-0.011, 0), (0.011, 0), (0.0, 0.03)], 0.006, (R * ca * 0.97, R * sa * 0.97, 0.022), m, rot=(90, 0, 0), bevel=0.001)
                t.rotation_euler = (math.radians(90 - 35), 0, math.atan2(sa, ca) + math.pi / 2)
            # oreilles de pivot
            box(f'pivot{s_}', (0.03, 0.03, 0.03), (s_ * R, 0, 0.015), m, bevel=0.004)
        # ressorts en V (lame repliée) de chaque côté
        for s_ in (-1, 1):
            x0 = s_ * (R + 0.02)
            box(f'lame_h{s_}', (0.22, 0.03, 0.008), (x0 + s_ * 0.11, 0, 0.04), m, bevel=0.002, rot=(0, s_ * 6, 0))
            box(f'lame_b{s_}', (0.22, 0.03, 0.008), (x0 + s_ * 0.11, 0, 0.008), m, bevel=0.002)
            tube(f'boucle{s_}', [(x0 + s_ * 0.22, 0, 0.008), (x0 + s_ * 0.24, 0, 0.024), (x0 + s_ * 0.22, 0, 0.044)], 0.006, m)
            box(f'collier{s_}', (0.02, 0.045, 0.06), (x0, 0, 0.03), m, bevel=0.004)
        # chaîne : maillons alternés
        for i in range(9):
            g = empty(f'maillon{i}', (-0.03 - i * 0.026, 0.05 + i * 0.022, 0.006))
            g.rotation_euler = (math.radians(90 if i % 2 else 0), 0, math.radians(-40))
            tube(f'maillon_m{i}', [(0.016 * math.cos(math.radians(t_)), 0.009 * math.sin(math.radians(t_)), 0) for t_ in range(0, 360, 30)], 0.003, m, closed=True, parent=g)
        cyl('piquet', 0.007, 0.2, (-0.28, 0.25, 0.007), m, verts=8, rot=(0, 90, -40), r2=0.002)
        tube('anneau_piquet', [(-0.27 + 0.015 * math.cos(t_), 0.24 + 0.015 * math.sin(t_), 0.01) for t_ in [i_ * 0.5 for i_ in range(13)]], 0.003, m, closed=True)

def mine():
    with Asset('Mine', 'Items'):
        paint = mat('enamel_green', tile=0.3, tint=(0.25, 0.3, 0.18), tint_mix=0.6)
        lathe('corps', [(0, 0), (0.14, 0), (0.15, 0.01), (0.15, 0.06), (0.14, 0.075), (0.06, 0.08), (0.0, 0.08)], (0, 0, 0), paint, segs=40)
        lathe('detonateur', [(0, 0.078), (0.045, 0.078), (0.047, 0.09), (0.04, 0.095), (0.0, 0.096)], (0, 0, 0), mat('rust_iron'), segs=24)
        cyl('goupille', 0.004, 0.03, (0.03, 0, 0.09), mat('brass'), verts=8, rot=(90, 0, 0), origin='center')
        tube('anneau', [(0.03 + 0.012 * math.cos(math.radians(t)), -0.03, 0.09 + 0.012 * math.sin(math.radians(t))) for t in range(0, 360, 30)], 0.0018, mat('brass'), closed=True)
        for i in range(8):  # rivets
            a = 2 * math.pi * i / 8
            sphere(f'rivet{i}', 0.005, (0.15 * math.cos(a), 0.15 * math.sin(a), 0.035), mat('rust_iron'), segs=8, rings=4)
        tube('poignee', [(-0.15, -0.03, 0.04), (-0.18, -0.03, 0.04), (-0.18, 0.03, 0.04), (-0.15, 0.03, 0.04)], 0.004, mat('rust_iron'), smooth=False)

def croix():
    with Asset('Croix', 'Items'):
        w = mat('wood_dark', tile=0.3)
        b = mat('brass')
        g = empty('g', (0, 0, 0.012))
        # croix orthodoxe à huit branches couchée
        box('montant', (0.03, 0.30, 0.018), (0, 0, 0), w, bevel=0.003, parent=g)
        box('traverse_haute', (0.07, 0.022, 0.018), (0, 0.11, 0), w, bevel=0.003, parent=g)
        box('traverse', (0.16, 0.03, 0.018), (0, 0.06, 0), w, bevel=0.003, parent=g)
        box('traverse_basse', (0.1, 0.022, 0.018), (0, -0.08, 0), w, bevel=0.003, rot=(0, 0, -18), parent=g)
        for x, y in [(0, 0.06), (0.07, 0.06), (-0.07, 0.06), (0, 0.13), (0, -0.14)]:
            cyl(f'clou{x}{y}', 0.006, 0.004, (x, y, 0.009), b, verts=12, bevel=0.001, parent=g)
        # plaque de laiton gravée au centre
        box('plaque', (0.02, 0.05, 0.002), (0, 0.0, 0.01), b, bevel=0.0007, parent=g)
        tube('cordon', [(0, 0.15, 0), (0.02, 0.17, 0.005), (0.0, 0.19, 0.0), (-0.02, 0.17, -0.003), (0, 0.15, 0)], 0.0015, mat('rope'), parent=g)

FAMILLE = ['grand_mere', 'grand_pere', 'mere', 'pere', 'fille_1', 'fille_2']

def photo(who, frame='wood'):
    with Asset('Photo_' + who, 'Items_Rituel'):
        fm = {'wood': mat('wood_dark', tile=0.2), 'brass': mat('brass'), 'black': mat('wood_black', tile=0.2)}[frame]
        W, H, T = 0.13, 0.17, 0.012
        g = empty('g', (0, 0, 0))
        # cadre debout avec chevalet arrière, origine au sol
        g.rotation_euler.x = math.radians(-12)
        fw = 0.018
        for nm, sz, lc in [('h', (W, T, fw), (0, 0, H - fw / 2)), ('b', (W, T, fw), (0, 0, fw / 2)),
                           ('g', (fw, T, H), (-W / 2 + fw / 2, 0, H / 2)), ('d', (fw, T, H), (W / 2 - fw / 2, 0, H / 2))]:
            box('cadre_' + nm, sz, lc, fm, bevel=0.003, parent=g)
        im = mat_image('photo_' + who, os.path.join(IMG, f'photo_{who}.png'), 0.4)
        p = plane('photo', (W - 2 * fw + 0.004, H - 2 * fw + 0.004), (0, -0.001, H / 2), im, rot=(90, 0, 0), parent=g)
        plane('verre', (W - 2 * fw + 0.004, H - 2 * fw + 0.004), (0, -0.003, H / 2), mat_glass('verre_photo', (0.9, 0.9, 0.88), 0.03, dirt=0.12), rot=(90, 0, 0), parent=g)
        box('dos', (W - 0.01, 0.003, H - 0.01), (0, 0.004, H / 2), mat('cardboard', tile=0.2), bevel=0.0005, parent=g)
        box('chevalet', (0.03, 0.004, H * 0.8), (0, 0.04, H * 0.38), mat('cardboard', tile=0.2), rot=(-25, 0, 0), bevel=0.001)
        # UV de la photo plein cadre
        after(lambda: _plane_uv_full(p))

def _plane_uv_full(ob):
    me = ob.data; uvl = me.uv_layers.active
    xs = [v.co.x for v in me.vertices]; ys = [v.co.y for v in me.vertices]
    for l in me.loops:
        co = me.vertices[l.vertex_index].co
        uvl.data[l.index].uv = ((co.x - min(xs)) / (max(xs) - min(xs)), (co.y - min(ys)) / (max(ys) - min(ys)))

def receptacle():
    """Réceptacle du rituel : coffret-reliquaire en bois sculpté, support de photo, couvercle à charnière."""
    with Asset('Receptacle', 'Items_Rituel'):
        w = mat('wood_walnut', tile=0.4); b = mat('brass')
        W, D, H = 0.32, 0.22, 0.16
        box('caisse', (W, D, H), (0, 0, H / 2 + 0.02), w, bevel=0.004)
        # pieds boules
        for sx in (-1, 1):
            for sy in (-1, 1):
                sphere(f'pied{sx}{sy}', 0.018, (sx * (W / 2 - 0.02), sy * (D / 2 - 0.02), 0.018), b, segs=12, rings=8)
        # moulures + coins en laiton
        box('moulure_bas', (W + 0.016, D + 0.016, 0.02), (0, 0, 0.03), w, bevel=0.006)
        box('moulure_haut', (W + 0.01, D + 0.01, 0.012), (0, 0, H + 0.014), w, bevel=0.004)
        for sx in (-1, 1):
            for sy in (-1, 1):
                box(f'coin{sx}{sy}', (0.03, 0.03, H * 0.95), (sx * (W / 2 - 0.012), sy * (D / 2 - 0.012), H / 2 + 0.02), b, bevel=0.003)
        # couvercle (pivot charnière arrière)
        lid = empty('couvercle', (0, D / 2, H + 0.02))
        box('couvercle_plateau', (W + 0.012, D + 0.012, 0.03), (0, -D / 2, 0.015), w, bevel=0.006, parent=lid)
        box('couvercle_bombe', (W - 0.04, D - 0.04, 0.025), (0, -D / 2, 0.04), w, bevel=0.01, parent=lid)
        # motif loup / soleil en laiton sur le couvercle
        cyl('medaillon', 0.04, 0.004, (0, -D / 2, 0.052), b, verts=32, bevel=0.0015, parent=lid)
        for i in range(12):
            a = 2 * math.pi * i / 12
            box(f'rayon{i}', (0.008, 0.03, 0.003), (0.055 * math.cos(a), -D / 2 + 0.055 * math.sin(a), 0.051), b, bevel=0.001, rot=(0, 0, math.degrees(a) + 90), parent=lid)
        # serrure façade
        box('serrure', (0.04, 0.006, 0.05), (0, -D / 2 - 0.003, H - 0.02), b, bevel=0.002)
        cyl('trou_serrure', 0.004, 0.004, (0, -D / 2 - 0.006, H - 0.015), mat_color('noir', (0.01, 0.01, 0.01), 0.9), verts=8, rot=(90, 0, 0), origin='center', bevel=0)
        # support de photo (petit chevalet en laiton devant)
        tube('support_photo', [(-0.05, -D / 2 - 0.03, 0.02), (-0.05, -D / 2 - 0.04, 0.06), (0.05, -D / 2 - 0.04, 0.06), (0.05, -D / 2 - 0.03, 0.02)], 0.003, b, smooth=False)
        box('rebord_photo', (0.14, 0.03, 0.008), (0, -D / 2 - 0.03, 0.024), w, bevel=0.002)
        # emplacement du morceau de miroir (velours à l'intérieur)
        box('velours', (W - 0.03, D - 0.03, 0.01), (0, 0, H + 0.012), mat('velvet', tile=0.2), bevel=0.002)
        hang_point('photo', (0, -D / 2 - 0.035, 0.03))

def morceau_miroir(i):
    random.seed(100 + i)
    with Asset(f'Morceau_Miroir_{i + 1}', 'Items_Rituel'):
        # forme d'éclat irrégulière (secteur d'un ovale découpé en 6)
        a0 = 2 * math.pi * i / 6; a1 = 2 * math.pi * (i + 1) / 6
        pts = [(random.uniform(-0.006, 0.006), random.uniform(-0.006, 0.006))]
        n = 6
        for k in range(n + 1):
            a = a0 + (a1 - a0) * k / n
            rr = random.uniform(0.92, 1.0)
            pts.append((0.11 * rr * math.cos(a), 0.15 * rr * math.sin(a)))
        # recentrer
        cx = sum(p[0] for p in pts) / len(pts); cy = sum(p[1] for p in pts) / len(pts)
        pts = [(x - cx, y - cy) for x, y in pts]
        mir = mat_color('miroir', (0.85, 0.85, 0.85), 0.04, 1.0, dust=0.4, dirt=0.4, edge=0.0)
        extrude_shape('eclat', pts, 0.004, (0, 0, 0.002), mir, bevel=0.0008)
        extrude_shape('dos', [(x * 0.99, y * 0.99) for x, y in pts], 0.0015, (0, 0, -0.0005 + 0.0008), mat_color('tain', (0.08, 0.07, 0.06), 0.9), bevel=0)

def socle_miroir():
    """Socle du miroir : pied en bois sculpté portant un cadre ovale vide avec 6 empreintes."""
    with Asset('Socle_Miroir', 'Items_Rituel'):
        w = mat('wood_black', tile=0.4); b = mat('brass')
        lathe('pied', [(0, 0), (0.18, 0), (0.18, 0.03), (0.15, 0.05), (0.06, 0.07), (0.045, 0.12), (0.06, 0.2), (0.04, 0.35),
                       (0.05, 0.6), (0.07, 0.65), (0.07, 0.68), (0.0, 0.68)], (0, 0, 0), w, segs=24)
        # berceau du miroir : cadre ovale
        pts = [(0.15 * math.cos(math.radians(t)), 0, 0.88 + 0.21 * math.sin(math.radians(t))) for t in range(0, 360, 10)]
        tube('cadre', pts, 0.018, w, closed=True)
        tube('liseré', [(0.13 * math.cos(math.radians(t)), -0.012, 0.88 + 0.19 * math.sin(math.radians(t))) for t in range(0, 360, 10)], 0.004, b, closed=True)
        box('fond', (0.27, 0.01, 0.39), (0, 0.012, 0.88), mat('velvet', tile=0.3), bevel=0.003)
        # lignes des 6 emplacements
        for i in range(6):
            a = 2 * math.pi * i / 6
            box(f'sep{i}', (0.004, 0.006, 0.2), (0.07 * math.cos(a), 0.004, 0.88 + 0.095 * math.sin(a)), b, bevel=0.001, rot=(0, -math.degrees(a) + 90, 0))
        box('attache', (0.12, 0.04, 0.04), (0, 0, 0.68), w, bevel=0.008)
        # cire et bougies fondues au pied (rituel)
        for i, (x, y) in enumerate([(0.12, -0.1), (-0.13, -0.08)]):
            lathe(f'bougie_fondue{i}', [(0, 0), (0.02, 0), (0.019, 0.03 + i * 0.02), (0.012, 0.035 + i * 0.02), (0, 0.033 + i * 0.02)], (x, y, 0.03), mat('wax'), segs=16)

def miroir_complet():
    with Asset('Miroir_Complet', 'Items_Rituel'):
        w = mat('wood_black', tile=0.3); b = mat('brass')
        g = empty('g', (0, 0, 0.02))
        # miroir à main : ovale + manche, couché
        pts = [(0.12 * math.cos(math.radians(t)), 0.16 * math.sin(math.radians(t)) + 0.1, 0) for t in range(0, 360, 10)]
        tube('cadre', pts, 0.014, w, closed=True, parent=g)
        sh = [(0.11 * math.cos(math.radians(t)), 0.15 * math.sin(math.radians(t))) for t in range(0, 360, 10)]
        extrude_shape('glace', sh, 0.004, (0, 0.1, 0.002), mat_color('miroir', (0.85, 0.85, 0.85), 0.04, 1.0, dust=0.4, dirt=0.4, edge=0.0), bevel=0, parent=g)
        extrude_shape('dos', sh, 0.01, (0, 0.1, -0.006), w, bevel=0.002, parent=g)
        # fissures (6 morceaux recollés) : fines lignes sombres
        for i in range(6):
            a = 2 * math.pi * i / 6
            box(f'fissure{i}', (0.0012, 0.15, 0.001), (0.055 * math.cos(a), 0.1 + 0.075 * math.sin(a), 0.0045), mat_color('fissure', (0.05, 0.05, 0.05), 0.8), bevel=0, rot=(0, 0, math.degrees(a) - 90), parent=g)
        lathe('manche', [(0.012, 0), (0.016, 0.02), (0.013, 0.08), (0.016, 0.12), (0.02, 0.13), (0.0, 0.135)], (0, -0.06, 0), w, segs=16, rot=(90, 0, 0), parent=g)
        cyl('virole', 0.017, 0.012, (0, -0.06, 0), b, verts=16, rot=(90, 0, 0), origin='center', parent=g)

def lampe_uv():
    """Lampe UV portative : boîtier à tube fluorescent violet derrière une grille, poignée, câble enroulé."""
    with Asset('Lampe_UV', 'Items'):
        body = mat('enamel_green', tile=0.2, tint=(0.18, 0.18, 0.17), tint_mix=0.9)
        g = empty('g', (0, 0, 0.035))
        box('boitier', (0.26, 0.07, 0.06), (0, 0, 0), body, bevel=0.012, segs=3, parent=g)
        box('reflecteur', (0.22, 0.03, 0.045), (0, -0.026, 0.0), mat('chrome'), bevel=0.006, parent=g)
        cyl('tube', 0.009, 0.2, (-0.1, -0.03, 0.0), mat_emit('uv_tube', (0.45, 0.08, 1.0), 6.0), verts=12, rot=(0, 90, 0), parent=g, bevel=0)
        for k in range(9):
            box(f'grille{k}', (0.004, 0.006, 0.05), (-0.096 + k * 0.024, -0.042, 0), mat('chrome'), bevel=0.001, parent=g)
        for s_ in (-1, 1):
            box(f'embout{s_}', (0.02, 0.075, 0.065), (s_ * 0.125, 0, 0), mat('plastic_black', tile=0.1), bevel=0.008, parent=g)
        tube('poignee', [(-0.08, 0.01, 0.03), (-0.07, 0.01, 0.075), (0.07, 0.01, 0.075), (0.08, 0.01, 0.03)], 0.01, mat('plastic_black', tile=0.1), parent=g)
        box('interrupteur', (0.02, 0.012, 0.012), (0.03, 0.01, 0.087), mat_color('rouge', (0.5, 0.05, 0.03), 0.4), bevel=0.003, parent=g)
        box('etiquette', (0.08, 0.002, 0.03), (0, 0.036, 0), mat('paper', tile=0.05), bevel=0, parent=g)
        cyl('pile_logement', 0.02, 0.06, (0.13, 0.0, 0.0), body, verts=12, rot=(0, 90, 0), origin='bottom', parent=g)

def coffre(name='Coffre', W=0.8, D=0.45, H=0.42):
    with Asset(name, 'Items'):
        w = mat('wood_dark', tile=0.8); i = mat('rust_iron', tile=0.4)
        box('caisse', (W, D, H), (0, 0, H / 2), w, bevel=0.006)
        # planches visibles : rainures
        for k in range(1, 4):
            box(f'rainure{k}', (W + 0.002, D + 0.002, 0.006), (0, 0, H * k / 4), mat('wood_dark', tile=0.8, tint=(0.3, 0.25, 0.2), tint_mix=0.5), bevel=0)
        for x in (-W / 2 + 0.08, W / 2 - 0.08):
            box(f'bande{x}', (0.04, D + 0.012, H + 0.004), (x, 0, H / 2), i, bevel=0.002)
        for sx in (-1, 1):
            for sy in (-1, 1):
                box(f'coin{sx}{sy}', (0.06, 0.06, 0.06), (sx * (W / 2 - 0.025), sy * (D / 2 - 0.025), 0.03), i, bevel=0.003)
        for sx in (-1, 1):  # poignées latérales
            tube(f'poignee{sx}', [(sx * (W / 2 + 0.005), -0.07, H * 0.65), (sx * (W / 2 + 0.03), -0.07, H * 0.6), (sx * (W / 2 + 0.03), 0.07, H * 0.6), (sx * (W / 2 + 0.005), 0.07, H * 0.65)], 0.007, i, smooth=False)
        lid = empty('couvercle', (0, D / 2, H))
        # couvercle bombé : profil (y,z) extrudé sur X
        arc = [(-D + D * (1 - math.cos(math.pi * k / 12)) / 2, 0.012 + 0.09 * math.sin(math.pi * k / 12)) for k in range(13)]
        extrude_shape('couvercle_bois', [(-D, 0.0)] + arc + [(0.0, 0.0)], W, (0, 0, 0), w, rot=(90, 0, 90), parent=lid, bevel=0.004)
        for x in (-W / 2 + 0.08, W / 2 - 0.08):
            tube(f'bande_c{x}', [(x, y, z + 0.004) for y, z in arc], 0.007, i, smooth=False, parent=lid)
        # moraillon
        box('moraillon', (0.05, 0.012, 0.09), (0, -D - 0.006, -0.02), i, bevel=0.003, parent=lid)
        box('serrure', (0.09, 0.012, 0.08), (0, -D / 2 - 0.006, H - 0.06), i, bevel=0.003)
        cyl('trou', 0.006, 0.004, (0, -D / 2 - 0.013, H - 0.065), mat_color('noir', (0.01, 0.01, 0.01), 0.9), verts=8, rot=(90, 0, 0), origin='center', bevel=0)

def papier_code():
    with Asset('Papier_Code', 'Items'):
        p = plane('papier', (0.1, 0.14), (0, 0, 0.001), mat('paper', tile=0.15), subdiv=8)
        random.seed(5)
        for v in p.data.vertices:
            v.co.z += random.uniform(0, 0.006) + 0.01 * (abs(v.co.x) / 0.05) ** 2 * 0.3
        solidify(p, 0.0006)

def interrupteur():
    with Asset('Interrupteur', 'Items', wall=True):
        bk = mat('plastic_bakelite', tile=0.1)
        g = empty('g', (0, 0, 1.2))
        g.rotation_euler.x = math.radians(90)  # posé contre un mur (face -Y)
        lathe('rosace', [(0, 0), (0.042, 0), (0.042, 0.008), (0.036, 0.018), (0.02, 0.022), (0.0, 0.022)], (0, 0, 0), bk, segs=32, parent=g)
        box('levier', (0.008, 0.024, 0.01), (0, 0.006, 0.026), bk, bevel=0.003, rot=(15, 0, 0), parent=g)
        sphere('voyant', 0.0035, (0, -0.026, 0.02), mat_emit('voyant', (1.0, 0.45, 0.1), 3.0), segs=10, rings=6, parent=g)
        for a in (45, 225):
            cyl(f'vis{a}', 0.003, 0.002, (0.031 * math.cos(math.radians(a)), 0.031 * math.sin(math.radians(a)), 0.012), mat('brass'), verts=8, bevel=0.0005, parent=g)

def cadenas_code():
    with Asset('Cadenas_Code', 'Items'):
        m = mat('iron', tile=0.1)
        box('corps', (0.07, 0.025, 0.06), (0, 0, 0.03), m, bevel=0.006)
        tube('anse', [(-0.022, 0, 0.055), (-0.022, 0, 0.09), (-0.012, 0, 0.105), (0.012, 0, 0.105), (0.022, 0, 0.09), (0.022, 0, 0.06)], 0.005, mat('chrome'))
        for k in range(4):
            cyl(f'molette{k}', 0.009, 0.012, (-0.024 + k * 0.016, -0.012, 0.028), mat('brass'), verts=10, rot=(0, 90, 0), origin='center', bevel=0.001)

def build_all():
    lampe_torche(); pile(); cle('Cle', 0); cle('Cle_Fer', 1); cle('Cle_Trefle', 2); allumettes()
    bougie('Bougie', holder=True); bougie('Bougie_Allumee', holder=True, lit=True); bougie('Bougie_Seule', holder=False, burnt=0.1)
    boisson(); piege_loup(); mine(); croix()
    for w, f in zip(FAMILLE, ['wood', 'brass', 'black', 'wood', 'brass', 'black']): photo(w, f)
    receptacle()
    for i in range(6): morceau_miroir(i)
    socle_miroir(); miroir_complet(); lampe_uv(); coffre(); coffre('Coffre_Petit', 0.5, 0.32, 0.3)
    papier_code(); interrupteur(); cadenas_code()


def cle_voiture():
    """Clé de voiture des années 70 (09/12/2026) : tête en bakélite noire, lame chromée crantée,
    anneau et porte-clés en cuir usé avec rivet en laiton. Matériaux BlenderKit du projet."""
    with Asset('Cle_Voiture', 'Items'):
        bake = mat('plastic_bakelite', tile=0.05, tint=(0.03, 0.025, 0.02), tint_mix=0.9)
        chrome = mat('chrome', tile=0.05)
        g = empty('g', (0, 0, 0.004))
        # tête : galet aplati, trou pour l'anneau, logo en relief
        head = cyl('tete', 0.014, 0.006, (-0.012, 0, -0.003), bake, verts=28, bevel=0.0018, parent=g)
        head.scale = (1.35, 1.0, 1.0)
        cyl('logo', 0.006, 0.0008, (-0.012, 0, 0.003), mat('brass', tile=0.03), verts=16, bevel=0.0003, parent=g)
        # lame : plate, crantée d'un côté, rainure, pointe biseautée
        box('epaulement', (0.006, 0.011, 0.003), (0.008, 0, 0), chrome, bevel=0.0006, parent=g)
        box('lame', (0.036, 0.0075, 0.0024), (0.029, 0.0005, 0), chrome, bevel=0.0004, parent=g)
        box('rainure', (0.03, 0.0015, 0.0006), (0.03, 0.0, 0.0013), mat('iron', tile=0.03), bevel=0.0001, parent=g)
        for k, (x, d) in enumerate(((0.016, 0.0022), (0.022, 0.0014), (0.028, 0.0026), (0.034, 0.0016), (0.040, 0.002))):
            box(f'cran{k}', (0.0035, d, 0.0025), (x, -0.0038 - d / 2 + 0.0008, 0), chrome, bevel=0.0003, rot=(0, 0, 35 if k % 2 else -35), parent=g)
        box('pointe', (0.006, 0.0055, 0.0024), (0.0485, 0.0012, 0), chrome, bevel=0.0004, rot=(0, 0, 28), parent=g)
        # anneau + porte-clés en cuir
        tube('anneau', [(-0.034 + 0.011 * math.cos(math.radians(t)), 0.011 * math.sin(math.radians(t)), 0) for t in range(0, 360, 15)],
             0.0011, chrome, closed=True, parent=g)
        box('cuir', (0.05, 0.016, 0.0025), (-0.068, 0.004, -0.001), mat('leather', tile=0.06, tint=(0.18, 0.09, 0.04), tint_mix=0.6), bevel=0.0012, rot=(0, 0, 8), parent=g)
        cyl('rivet', 0.0028, 0.0035, (-0.048, 0.0015, -0.0005), mat('brass', tile=0.03), verts=12, bevel=0.0005, parent=g)

BUILDERS = {k: v for k, v in globals().items() if callable(v) and not k.startswith('_') and k not in ('build_all',)}
