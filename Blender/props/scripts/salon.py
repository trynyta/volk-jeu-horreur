# -*- coding: utf-8 -*-
"""Salon et salle à manger : canapé, fauteuils, télé, buffet, horloge, piano, tables, chaises..."""
import bpy, math, random, os
from mathutils import Vector
from lib import *
import lib
IMG = os.path.join(lib.TEX, 'images')

def _cushion(name, size, loc, m, puff=0.25, sag=0.0, parent=None, rot=(0, 0, 0)):
    """Coussin rembourré : boîte subdivisée gonflée, affaissée au centre."""
    ob = box(name, size, loc, m, bevel=min(size) * 0.3, segs=3, parent=parent, rot=rot)
    subdiv(ob, 2)
    lib._apply_mods(ob)
    sx, sy, sz = size
    random.seed(len(name))
    for v in ob.data.vertices:
        nx, ny = v.co.x / (sx / 2), v.co.y / (sy / 2)
        bulge = max(0.0, 1 - nx * nx) * max(0.0, 1 - ny * ny)
        v.co.z += v.co.z / (sz / 2) * bulge * sz * puff
        if v.co.z > 0: v.co.z -= bulge * sag
        v.co += Vector((random.uniform(-1, 1), random.uniform(-1, 1), random.uniform(-1, 1))) * 0.002
    return ob

def canape(name='Canape', seats=3, m=None, torn=True, sheet=False):
    with Asset(name, 'Salon'):
        f = m or mat('floral')
        wood = mat('wood_dark', tile=0.6)
        W = 0.62 * seats + 0.3; D = 0.85; H = 0.85
        # pieds tournés
        for p in legs4('pied', W - 0.06, D - 0.1, 0.12, 0.022, wood, inset=0.02, turned=True): pass
        _cushion('base', (W, D, 0.22), (0, 0, 0.23), f, 0.1)
        _cushion('dossier', (W - 0.04, 0.22, 0.5), (0, D / 2 - 0.11, 0.58), f, 0.15, rot=(-8, 0, 0))
        for s in (-1, 1):
            _cushion(f'accoudoir{s}', (0.18, D, 0.3), (s * (W / 2 - 0.09), 0, 0.46), f, 0.2)
        sw = (W - 0.36) / seats
        for i in range(seats):
            x = -W / 2 + 0.18 + sw * (i + 0.5)
            _cushion(f'assise{i}', (sw - 0.01, D - 0.28, 0.14), (x, -0.08, 0.41), f, 0.3, sag=0.03 + 0.03 * (i % 2))
            c = _cushion(f'dos{i}', (sw - 0.02, 0.16, 0.36), (x, D / 2 - 0.25, 0.66), f, 0.35, rot=(-15, 0, random.uniform(-3, 3)))
        # coussin tombé par terre
        _cushion('coussin_sol', (0.4, 0.4, 0.12), (W / 2 + 0.25, -0.5, 0.06), mat('velvet'), 0.4, rot=(0, 8, 33))
        if torn:
            # déchirure : rembourrage qui sort
            fill = mat_color('rembourrage', (0.6, 0.55, 0.45), 0.95, dust=0.3)
            for k in range(5):
                sphere(f'mousse{k}', 0.03 + 0.01 * k % 2, (-W / 2 + 0.4 + k * 0.03, -0.25 + random.uniform(-0.03, 0.03), 0.49), fill, segs=10, rings=6, scale=(1.3, 1, 0.6))
            for k in range(4):  # ressort apparent
                tube(f'ressort{k}', [(0.3 + 0.03 * math.cos(t), -0.2 + 0.03 * math.sin(t), 0.45 + t * 0.006) for t in [i * 0.6 for i in range(14)]], 0.0018, mat('rust_iron'))
        if sheet:
            pass

def fauteuil(name='Fauteuil', m=None, tilt=0):
    with Asset(name, 'Salon'):
        f = m or mat('velvet')
        wood = mat('wood_dark', tile=0.6)
        W, D = 0.8, 0.82
        legs4('pied', W - 0.06, D - 0.1, 0.14, 0.022, wood, inset=0.02, turned=True)
        _cushion('base', (W, D, 0.22), (0, 0, 0.25), f, 0.12)
        _cushion('dossier', (W - 0.1, 0.2, 0.62), (0, D / 2 - 0.1, 0.7), f, 0.2, rot=(-10, 0, 0))
        # oreilles du fauteuil
        for s in (-1, 1):
            _cushion(f'oreille{s}', (0.12, 0.3, 0.42), (s * (W / 2 - 0.13), D / 2 - 0.2, 0.86), f, 0.2, rot=(-8, 0, s * 18))
            _cushion(f'accoudoir{s}', (0.14, D - 0.05, 0.28), (s * (W / 2 - 0.07), 0, 0.5), f, 0.25)
            box(f'manchette{s}', (0.16, 0.3, 0.005), (s * (W / 2 - 0.07), -0.2, 0.66), mat('fabric_dirty', tile=0.3), bevel=0.001)
        _cushion('assise', (W - 0.3, D - 0.25, 0.14), (0, -0.07, 0.43), f, 0.3, sag=0.05)
        # napperon au crochet sur le dossier
        cloth_drape('napperon', (0.4, 0.3), (0, D / 2 - 0.17, 1.03), mat('wool', tile=0.15), sag=0.01, rot=(-80, 0, 0), subdivs=10)

def fauteuil_bascule():
    with Asset('Fauteuil_Bascule', 'Salon'):
        w = mat('wood_dark', tile=0.5)
        for s in (-1, 1):
            pts = [(s * 0.28, -0.45 + i * 0.09, 0.02 + 0.06 * ((i - 5) / 5) ** 2 * 1.5) for i in range(11)]
            tube(f'patin{s}', pts, 0.018, w)
            for y, h in [(-0.25, 0.42), (0.22, 1.05)]:
                cyl(f'montant{s}{y}', 0.02, h, (s * 0.26, y, 0.05), w, verts=10)
            tube(f'accoudoir{s}', [(s * 0.27, -0.3, 0.62), (s * 0.27, 0.0, 0.64), (s * 0.27, 0.22, 0.66)], 0.022, w)
        box('assise', (0.54, 0.5, 0.03), (0, -0.02, 0.44), mat('wicker', tile=0.25), bevel=0.01)
        for k in range(7):
            box(f'barreau{k}', (0.022, 0.02, 0.55), (-0.21 + k * 0.07, 0.22, 0.78), w, bevel=0.003, rot=(-8, 0, 0))
        box('dossier_haut', (0.56, 0.05, 0.09), (0, 0.26, 1.08), w, bevel=0.01, rot=(-8, 0, 0))
        cloth_drape('plaid', (0.5, 0.9), (0.05, 0.05, 0.62), mat('wool_red'), sag=0.05, rot=(0, 0, 10), subdivs=16, seed=2)

def table_basse():
    with Asset('Table_Basse', 'Salon'):
        w = mat('wood_walnut', tile=0.8)
        box('plateau', (1.1, 0.6, 0.04), (0, 0, 0.45), w, bevel=0.008)
        box('ceinture', (1.0, 0.5, 0.06), (0, 0, 0.4), w, bevel=0.003)
        legs4('pied', 1.0, 0.5, 0.37, 0.022, w, inset=0.03, taper=0.6)
        box('tablette', (0.95, 0.45, 0.02), (0, 0, 0.12), w, bevel=0.003)
        cloth_drape('napperon', (0.5, 0.35), (0.1, 0, 0.472), mat('wool', tile=0.1), sag=0.003, subdivs=6)
        # objets posés : cendrier, journal, tasse
        lathe('cendrier', [(0, 0), (0.06, 0), (0.065, 0.025), (0.05, 0.026), (0.045, 0.01), (0, 0.01)], (-0.35, 0.1, 0.47), mat_glass('verre_cendrier', (0.5, 0.6, 0.5), 0.2), segs=24)
        for k in range(4):
            cyl(f'megot{k}', 0.004, 0.03, (-0.35 + random.uniform(-0.02, 0.02), 0.1 + random.uniform(-0.02, 0.02), 0.485), mat_color('megot', (0.6, 0.5, 0.35), 0.8), verts=6, rot=(0, 90, random.uniform(0, 180)), origin='center')
        p = box('journal', (0.3, 0.42, 0.01), (0.3, 0.05, 0.476), mat('paper', tile=0.3), bevel=0.002, rot=(0, 0, 12))
        lathe('tasse', [(0, 0), (0.032, 0), (0.04, 0.07), (0.037, 0.072), (0.03, 0.01), (0, 0.01)], (-0.05, -0.15, 0.47), mat('porcelain', tile=0.1), segs=20)

def tele():
    """Télé à tube années 70 sur pieds, écran qui grésille."""
    with Asset('Television', 'Salon'):
        w = mat('wood_walnut', tile=0.6)
        legs4('pied', 0.66, 0.42, 0.42, 0.016, mat('wood_dark', tile=0.3), inset=0.04, taper=0.5)
        box('caisse', (0.72, 0.48, 0.5), (0, 0, 0.67), w, bevel=0.015)
        box('arriere', (0.5, 0.25, 0.32), (0, 0.33, 0.66), mat('plastic_black', tile=0.3), bevel=0.04)
        box('facade', (0.7, 0.01, 0.48), (0, -0.24, 0.67), mat('plastic_black', tile=0.3), bevel=0.003)
        # écran cathodique bombé (verre sombre) + neige émissive derrière
        scr = box('ecran', (0.46, 0.03, 0.36), (-0.08, -0.245, 0.68), mat_image('tv_neige', os.path.join(IMG, 'tv_neige.png'), 0.2, emit=1.6), bevel=0.05, segs=4)
        lib._apply_mods(scr)
        for v in scr.data.vertices:  # bombé vers l'avant
            if v.co.y < 0:
                f = (1 - (v.co.x / 0.23) ** 2) * (1 - (v.co.z / 0.18) ** 2)
                v.co.y -= max(0.0, f) * 0.025
        lib.after(lambda: _front_uv(scr))
        cad = box('cadre_ecran', (0.54, 0.03, 0.44), (-0.08, -0.236, 0.68), mat('plastic_black', tile=0.2), bevel=0.012, segs=2)
        trou = box('trou_cadre', (0.44, 0.1, 0.34), (-0.08, -0.236, 0.68), None, bevel=0.05, segs=3)
        cut(cad, trou)
        box('liseré', (0.56, 0.02, 0.46), (-0.08, -0.226, 0.68), mat('chrome'), bevel=0.006)
        # panneau de boutons à droite
        box('panneau', (0.13, 0.012, 0.42), (0.27, -0.25, 0.68), mat('brass'), bevel=0.003)
        for k in range(3):
            cyl(f'bouton{k}', 0.018, 0.02, (0.27, -0.26, 0.82 - k * 0.09), mat('plastic_black', tile=0.1), verts=16, rot=(90, 0, 0), origin='center', bevel=0.003)
        for k in range(6):
            box(f'grille{k}', (0.09, 0.004, 0.006), (0.27, -0.258, 0.56 - k * 0.018), mat('plastic_black', tile=0.1), bevel=0.001)
        # antenne râteau
        cyl('antenne_pied', 0.03, 0.03, (0.1, 0.05, 0.92), mat('plastic_black', tile=0.1), verts=16)
        for s in (-1, 1):
            cyl(f'antenne{s}', 0.003, 0.5, (0.1, 0.05, 0.94), mat('chrome'), verts=6, rot=(s * 25, s * 10, 0), bevel=0)
        cloth_drape('napperon', (0.35, 0.25), (-0.15, 0, 0.922), mat('wool', tile=0.1), sag=0.003, subdivs=6)
        lathe('vase', [(0, 0), (0.03, 0), (0.05, 0.08), (0.025, 0.16), (0.03, 0.2), (0, 0.19)], (-0.2, 0.0, 0.925), mat_glass('verre_vert', (0.3, 0.5, 0.35), 0.1), segs=20, close_top=False)
        for k in range(3):  # fleurs séchées
            tube(f'tige{k}', [(-0.2, 0, 1.0), (-0.2 + 0.03 * (k - 1), 0.01, 1.15), (-0.2 + 0.06 * (k - 1), 0.02 * k, 1.25)], 0.0015, mat_color('fleur_sechee', (0.25, 0.2, 0.1), 0.9))
            sphere(f'fleur{k}', 0.012, (-0.2 + 0.06 * (k - 1), 0.02 * k, 1.25), mat_color('fleur_morte', (0.25, 0.08, 0.06), 0.9), segs=8, rings=5)

def _front_uv(ob):
    me = ob.data; uvl = me.uv_layers.active
    xs = [v.co.x for v in me.vertices]; zs = [v.co.z for v in me.vertices]
    for l in me.loops:
        co = me.vertices[l.vertex_index].co
        uvl.data[l.index].uv = ((co.x - min(xs)) / (max(xs) - min(xs)), (co.z - min(zs)) / (max(zs) - min(zs)))

def buffet_vitre(name='Vaisselier', W=1.4, H=1.9, D=0.48):
    """Vaisselier / buffet haut à portes vitrées (style années 60-70)."""
    with Asset(name, 'Salon'):
        w = mat('wood_walnut', tile=0.8)
        box('socle', (W, D, 0.08), (0, 0, 0.04), w, bevel=0.003)
        box('corps_bas', (W, D, 0.75), (0, 0, 0.455), w, bevel=0.004)
        box('plateau', (W + 0.04, D + 0.04, 0.03), (0, 0, 0.845), w, bevel=0.006)
        box('corps_haut', (W, D * 0.75, H - 0.86), (0, D * 0.125, 0.86 + (H - 0.86) / 2), w, bevel=0.004)
        box('corniche', (W + 0.06, D * 0.75 + 0.06, 0.06), (0, D * 0.125, H + 0.03), w, bevel=0.01)
        # portes bas (pleines), tiroirs
        for k, sx in enumerate((-1, 1)):
            panel_door(f'porte_bas{k}', W / 2 - 0.02, 0.5, 0.025, (sx * W / 4, -D / 2 - 0.012, 0.35), w, hinge='L' if sx < 0 else 'R')
            knob(f'bouton_bas{k}', (sx * 0.06, -D / 2 - 0.03, 0.4), axis='-Y')
            drawer(f'tiroir{k}', W / 2 - 0.03, 0.15, D - 0.05, (sx * W / 4, -D / 2 - 0.012, 0.73), w, handle='bar')
        # portes vitrées haut
        dh = H - 0.86 - 0.08
        for k, sx in enumerate((-1, 1)):
            panel_door(f'porte_haut{k}', W / 2 - 0.03, dh, 0.022, (sx * W / 4, D * 0.125 - D * 0.375 - 0.012, 0.86 + 0.04 + dh / 2), w,
                       frame=0.045, hinge='L' if sx < 0 else 'R', glass=True)
        # étagères + vaisselle
        for z in (1.25, 1.6):
            box(f'etagere{z}', (W - 0.04, D * 0.7, 0.02), (0, D * 0.125, z), w, bevel=0.002)
        por = mat('porcelain', tile=0.3)
        for i in range(6):  # assiettes debout
            lathe(f'assiette{i}', [(0, 0), (0.1, 0), (0.12, 0.012), (0.115, 0.014), (0.09, 0.004), (0, 0.004)],
                  (-0.45 + i * 0.03, D * 0.125 + 0.1, 1.38), por, segs=24, rot=(80, 0, 0))
        for i in range(5):  # tasses
            lathe(f'tasse{i}', [(0, 0), (0.028, 0), (0.036, 0.06), (0.033, 0.062), (0.026, 0.008), (0, 0.008)], (0.1 + i * 0.1, D * 0.125, 1.26), por, segs=16)
        for i in range(4):  # verres en cristal
            lathe(f'verre{i}', [(0, 0), (0.025, 0), (0.008, 0.01), (0.006, 0.07), (0.03, 0.09), (0.035, 0.15), (0.032, 0.15), (0, 0.08)],
                  (-0.45 + i * 0.12, D * 0.125, 1.61), mat_glass('cristal', (0.9, 0.9, 0.9), 0.05), segs=16, close_top=False)
        # une assiette cassée au sol
        lathe('assiette_cassee', [(0, 0), (0.1, 0), (0.12, 0.012), (0.115, 0.014), (0.09, 0.004), (0, 0.004)], (W / 2 + 0.2, -0.4, 0.0), por, segs=24)
        cut(obj('assiette_cassee'), broken_cutter('cutter', (0.16, 0.16, 0.08), (W / 2 + 0.28, -0.36, 0), 0.3, 4))

def horloge():
    """Horloge comtoise (balancier), arrêtée."""
    with Asset('Horloge_Comtoise', 'Salon'):
        w = mat('wood_walnut', tile=0.6)
        box('base', (0.5, 0.3, 0.45), (0, 0, 0.225), w, bevel=0.006)
        box('plinthe', (0.54, 0.34, 0.06), (0, 0, 0.03), w, bevel=0.008)
        box('tronc', (0.38, 0.24, 1.0), (0, 0, 0.95), w, bevel=0.004)
        box('tete', (0.5, 0.3, 0.5), (0, 0, 1.7), w, bevel=0.006)
        box('fronton', (0.56, 0.34, 0.08), (0, 0, 1.99), w, bevel=0.012)
        for s in (-1, 1):
            cyl(f'colonne{s}', 0.025, 0.46, (s * 0.21, -0.14, 1.47), w, verts=12)
            sphere(f'pomme{s}', 0.03, (s * 0.21, -0.12, 2.06), mat('brass'), segs=12, rings=8)
        # cadran
        cyl('cadran', 0.16, 0.01, (0, -0.15, 1.72), mat('enamel_cream', tile=0.2), verts=40, rot=(90, 0, 0), origin='center')
        tube('lunette', [(0.165 * math.cos(math.radians(t)), -0.16, 1.72 + 0.165 * math.sin(math.radians(t))) for t in range(0, 360, 12)], 0.008, mat('brass'), closed=True)
        for k in range(12):
            a = math.radians(k * 30)
            box(f'heure{k}', (0.008, 0.002, 0.022), (0.13 * math.sin(a), -0.157, 1.72 + 0.13 * math.cos(a)), mat_color('noir', (0.02, 0.02, 0.02), 0.6), bevel=0, rot=(0, math.degrees(a), 0))
        box('aiguille_h', (0.008, 0.003, 0.08), (0.02, -0.16, 1.75), mat_color('noir', (0.02, 0.02, 0.02), 0.6), bevel=0, rot=(0, 40, 0))
        box('aiguille_m', (0.006, 0.003, 0.12), (-0.03, -0.162, 1.76), mat_color('noir', (0.02, 0.02, 0.02), 0.6), bevel=0, rot=(0, -30, 0))
        # porte vitrée du tronc avec balancier visible
        panel_door('porte', 0.3, 0.8, 0.02, (0, -0.13, 0.95), w, frame=0.04, glass=True)
        cyl('balancier_tige', 0.004, 0.6, (0, -0.06, 0.95), mat('brass'), verts=6)
        cyl('balancier', 0.08, 0.01, (0, -0.06, 0.92), mat('brass'), verts=32, rot=(90, 0, 0), origin='center')
        for s in (-1, 1):
            cyl(f'poids{s}', 0.025, 0.2, (s * 0.07, -0.02, 1.05), mat('brass'), verts=12)
        # toile d'araignée dans le coin
        cloth_drape('toile', (0.2, 0.2), (0.17, -0.12, 1.97), mat_glass('toile_araignee', (0.8, 0.8, 0.8), 0.6), sag=0.01, rot=(60, 0, 45), subdivs=6)

def piano():
    with Asset('Piano', 'Salon'):
        w = mat('wood_black', tile=0.8)
        W = 1.45
        box('corps', (W, 0.55, 1.25), (0, 0.1, 0.625), w, bevel=0.008)
        box('couvercle', (W + 0.02, 0.58, 0.03), (0, 0.1, 1.265), w, bevel=0.006)
        box('caisse_clavier', (W, 0.28, 0.12), (0, -0.25, 0.72), w, bevel=0.008)
        box('fond_clavier', (W - 0.1, 0.24, 0.02), (0, -0.25, 0.77), mat('wood_dark', tile=0.5), bevel=0.002)
        ivory = mat('enamel_cream', tile=0.2)
        for k in range(52):
            box(f'touche{k}', (0.0235, 0.15, 0.02), (-0.61 + k * 0.0242, -0.29, 0.79 - (0.006 if k % 9 == 4 else 0)), ivory, bevel=0.001)
        for k in range(36):
            if k % 7 in (2, 6): continue
            box(f'noire{k}', (0.012, 0.09, 0.02), (-0.6 + k * 0.034, -0.26, 0.805), mat_color('ebene', (0.02, 0.02, 0.02), 0.4), bevel=0.001)
        box('pupitre', (W - 0.2, 0.03, 0.3), (0, -0.13, 1.0), w, bevel=0.004, rot=(-12, 0, 0))
        for s in (-1, 1):
            box(f'console{s}', (0.06, 0.3, 0.12), (s * (W / 2 - 0.03), -0.3, 0.6), w, bevel=0.006)
            cyl(f'pied{s}', 0.03, 0.55, (s * (W / 2 - 0.04), -0.32, 0.0), w, verts=12)
        for k in range(2):
            cyl(f'pedale{k}', 0.01, 0.12, (-0.05 + k * 0.1, -0.15, 0.06), mat('brass'), verts=8, rot=(90, 0, 0))
        # partition et chandeliers
        p = box('partition', (0.4, 0.01, 0.28), (0, -0.155, 1.03), mat('paper', tile=0.2), bevel=0.001, rot=(-12, 0, 0))
        for s in (-1, 1):
            tube(f'bras{s}', [(s * 0.55, -0.15, 1.0), (s * 0.6, -0.22, 1.02), (s * 0.62, -0.25, 1.05)], 0.006, mat('brass'))
            cyl(f'bobeche{s}', 0.025, 0.02, (s * 0.62, -0.25, 1.05), mat('brass'), verts=12)
            cyl(f'bougie{s}', 0.012, 0.08, (s * 0.62, -0.25, 1.07), mat('wax'), verts=12)
        # photos et bibelots sur le dessus
        lathe('buste', [(0, 0), (0.06, 0), (0.05, 0.03), (0.04, 0.12), (0.05, 0.15), (0.03, 0.2), (0.045, 0.24), (0.0, 0.29)], (0.4, 0.1, 1.28), mat('plaster', tile=0.2), segs=16)

def table(name='Table_Salle_Manger', W=1.8, D=0.9, H=0.76, cloth=True):
    with Asset(name, 'Salle_Manger'):
        w = mat('wood_dark', tile=1.0)
        box('plateau', (W, D, 0.045), (0, 0, H - 0.0225), w, bevel=0.008)
        box('ceinture', (W - 0.1, D - 0.1, 0.1), (0, 0, H - 0.095), w, bevel=0.003)
        legs4('pied', W - 0.1, D - 0.1, H - 0.045, 0.035, w, inset=0.04, turned=True)
        if cloth:
            # nappe sale qui retombe, de travers
            floor = plane('sol_tmp', (6, 6), (0, 0, 0), None)
            c = plane('nappe', (W + 0.7, D + 0.7), (0.12, 0.05, H + 0.05), mat('fabric_dirty', tile=0.6, stains=1.8, blood=0.7), subdiv=60, rot=(0, 0, 3))
            cloth_sim(c, [obj('plateau'), floor], frames=40)
            bpy.data.objects.remove(floor)
            solidify(c, 0.004)
            # vaisselle abandonnée
            por = mat('porcelain', tile=0.2)
            for i, (x, y) in enumerate([(-0.6, -0.25), (0.0, -0.25), (0.6, -0.25), (-0.3, 0.25), (0.4, 0.25)]):
                lathe(f'assiette{i}', [(0, 0), (0.1, 0), (0.12, 0.014), (0.115, 0.016), (0.09, 0.005), (0, 0.005)], (x, y, H + 0.006), por, segs=24)
                # restes moisis
                if i % 2 == 0:
                    sphere(f'reste{i}', 0.04, (x + 0.02, y, H + 0.012), mat_color('moisi', (0.18, 0.2, 0.1), 0.95, dust=0.0), segs=10, rings=6, scale=(1.2, 0.9, 0.4))
                cyl(f'fourchette{i}', 0.003, 0.18, (x + 0.15, y, H + 0.008), mat('chrome'), verts=6, rot=(90, 0, 0), origin='center', bevel=0)
            lathe('verre_renverse', [(0, 0), (0.03, 0), (0.035, 0.1), (0.032, 0.1), (0.027, 0.004), (0, 0.004)], (0.2, 0.05, H + 0.035), mat_glass('verre', (0.9, 0.9, 0.9), 0.1), segs=16, rot=(90, 0, 30), close_top=False)
            # chandelier central
            b = mat('brass')
            lathe('chandelier', [(0, 0), (0.08, 0), (0.07, 0.02), (0.02, 0.03), (0.015, 0.25), (0.03, 0.27), (0, 0.27)], (0, 0, H + 0.006), b, segs=20)
            for s in (-1, 0, 1):
                if s:
                    tube(f'bras{s}', [(0, 0, H + 0.2), (s * 0.08, 0, H + 0.22), (s * 0.12, 0, H + 0.3)], 0.006, b)
                cyl(f'bougie{s}', 0.012, 0.12 - abs(s) * 0.04, (s * 0.12, 0, H + 0.3 if s else H + 0.276), mat('wax'), verts=12)

def chaise(name='Chaise', broken=False, fallen=False, m=None):
    with Asset(name, 'Salle_Manger'):
        w = m or mat('wood_dark', tile=0.5)
        g = empty('g', (0, 0, 0))
        legs = []
        for i, (sx, sy) in enumerate([(-1, -1), (1, -1), (1, 1), (-1, 1)]):
            h = 0.46 if sy < 0 else 0.98
            l = box(f'pied{i}', (0.035, 0.035, h), (sx * 0.2, sy * 0.19, h / 2), w, bevel=0.003, parent=g)
            if sy > 0: l.rotation_euler.x = math.radians(-6)
            legs.append(l)
        box('assise', (0.46, 0.44, 0.04), (0, 0, 0.47), mat('velvet', tile=0.3) if not broken else w, bevel=0.01, parent=g)
        for s in (-1, 1):
            box(f'traverse{s}', (0.02, 0.38, 0.02), (s * 0.2, 0, 0.16), w, bevel=0.002, parent=g)
        box('traverse_av', (0.4, 0.02, 0.02), (0, -0.19, 0.2), w, bevel=0.002, parent=g)
        for k, z in enumerate((0.7, 0.92)):
            box(f'dossier{k}', (0.4, 0.025, 0.08 if k else 0.05), (0, 0.19 + (z - 0.5) * 0.1, z), w, bevel=0.004, rot=(-6, 0, 0), parent=g)
        for k in range(3):
            box(f'barreau{k}', (0.03, 0.02, 0.2), (-0.1 + k * 0.1, 0.22, 0.8), w, bevel=0.003, rot=(-6, 0, 0), parent=g)
        if broken:
            # pied cassé : raccourci, un barreau manquant
            legs[1].scale.z = 0.6; legs[1].location.z = 0.46 * 0.3
            bpy.data.objects.remove(obj('barreau1'))
            box('morceau', (0.035, 0.035, 0.18), (0.4, -0.3, 0.018), w, bevel=0.003, rot=(0, 90, 30))
            g.rotation_euler = (math.radians(4), math.radians(-14), 0); g.location.z = 0.03
        if fallen:
            g.rotation_euler = (math.radians(-95), 0, math.radians(20)); g.location = (0, -0.05, 0.02)

def tabouret():
    with Asset('Tabouret', 'Cuisine'):
        w = mat('wood_peel_green', tile=0.4)
        box('assise', (0.32, 0.32, 0.035), (0, 0, 0.47), w, bevel=0.006)
        for i, (sx, sy) in enumerate([(-1, -1), (1, -1), (1, 1), (-1, 1)]):
            l = box(f'pied{i}', (0.03, 0.03, 0.47), (sx * 0.12, sy * 0.12, 0.235), w, bevel=0.003)
            l.rotation_euler = (math.radians(sy * 5), math.radians(-sx * 5), 0)
        box('traverse', (0.26, 0.02, 0.02), (0, 0, 0.18), w, bevel=0.002)

def lampadaire():
    with Asset('Lampadaire', 'Salon'):
        b = mat('brass')
        lathe('pied', [(0, 0), (0.17, 0), (0.17, 0.02), (0.06, 0.05), (0.02, 0.06), (0.012, 1.5), (0.02, 1.52), (0.0, 1.52)], (0, 0, 0), b, segs=24)
        # abat-jour plissé en tissu taché, de travers
        sh = lathe('abat_jour', [(0.25, 0), (0.13, 0.3)], (0, 0, 1.38), mat('fabric_dirty', tile=0.3, tint=(0.7, 0.55, 0.35), tint_mix=0.6, stains=2.0), segs=40, close_top=False, close_bot=False)
        sh.rotation_euler = (math.radians(8), math.radians(-5), 0)
        for v in sh.data.vertices:
            a = math.atan2(v.co.y, v.co.x); f = 1 + 0.03 * math.sin(a * 20)
            v.co.x *= f; v.co.y *= f
        solidify(sh, 0.003)
        lathe('ampoule', [(0, 0), (0.015, 0.01), (0.03, 0.05), (0.025, 0.08), (0, 0.09)], (0, 0, 1.45), mat_emit('ampoule_chaude', (1.0, 0.6, 0.25), 3.0), segs=16)
        tube('fil', [(0, 0, 0.05), (0.2, 0.1, 0.01), (0.5, 0.2, 0.01), (0.8, 0.1, 0.01)], 0.004, mat('plastic_black', tile=0.1))

def bibliotheque(name='Bibliotheque', W=1.0, H=1.9, D=0.35):
    with Asset(name, 'Salon'):
        w = mat('wood_dark', tile=0.8)
        for s in (-1, 1):
            box(f'cote{s}', (0.025, D, H), (s * (W / 2 - 0.0125), 0, H / 2), w, bevel=0.003)
        box('fond', (W, 0.01, H), (0, D / 2 - 0.005, H / 2), w, bevel=0)
        box('dessus', (W + 0.03, D + 0.02, 0.03), (0, 0, H + 0.015), w, bevel=0.006)
        n = 5
        cols = [(0.35, 0.08, 0.06), (0.12, 0.2, 0.12), (0.15, 0.12, 0.25), (0.4, 0.3, 0.15), (0.1, 0.1, 0.1), (0.45, 0.4, 0.3)]
        for k in range(n):
            z = 0.06 + k * (H - 0.1) / n
            box(f'etagere{k}', (W - 0.05, D - 0.01, 0.022), (0, 0, z), w, bevel=0.002)
            if k == 4: continue
            x = -W / 2 + 0.04
            random.seed(k * 31)
            while x < W / 2 - 0.08:
                t = random.uniform(0.02, 0.05); h = random.uniform(0.2, 0.3); d = random.uniform(0.15, 0.22)
                if random.random() < 0.08: x += 0.08; continue
                c = cols[random.randint(0, len(cols) - 1)]
                bk = box(f'livre{k}_{x:.2f}', (t, d, h), (x + t / 2, 0.02, z + 0.011 + h / 2), mat_color('reliure', c, 0.7, tint=(1, 1, 1)), bevel=0.003)
                if random.random() < 0.15:
                    bk.rotation_euler.y = math.radians(random.choice([-18, 18])); bk.location.z -= 0.01
                x += t + 0.002
        # livres tombés
        for i in range(3):
            box(f'livre_sol{i}', (0.17, 0.24, 0.035), (0.3 + i * 0.05, -0.4 - i * 0.08, 0.0175 + i * 0.035), mat_color('reliure', cols[i], 0.7, tint=(1, 1, 1)), bevel=0.003, rot=(0, 0, 20 * i))

def tapis_mural():
    """Tapis accroché au mur (typique des maisons soviétiques)."""
    with Asset('Tapis_Mural', 'Salon', wall=True):
        t = plane('tapis', (2.0, 1.4), (0, 0, 1.4), mat('carpet', tile=2.0), rot=(90, 0, 0), subdiv=20)
        lib.after(lambda: _plane_uv(t))
        for v in t.data.vertices:
            v.co.z += 0.01 * math.sin(v.co.x * 8) * (1 - abs(v.co.y) / 0.7)
        solidify(t, 0.01)
        # coin décroché qui pend
        for v in t.data.vertices:
            if v.co.x > 0.6 and v.co.y > 0.4:
                f = (v.co.x - 0.6) * (v.co.y - 0.4) * 12
                v.co.y -= f * 0.25; v.co.z -= f * 0.15
        tube('tringle', [(-1.05, -0.02, 2.12), (1.05, -0.02, 2.12)], 0.008, mat('brass'), smooth=False)

def _plane_uv(ob):
    me = ob.data; uvl = me.uv_layers.active
    xs = [v.co.x for v in me.vertices]; ys = [v.co.y for v in me.vertices]
    for l in me.loops:
        co = me.vertices[l.vertex_index].co
        uvl.data[l.index].uv = ((co.x - min(xs)) / (max(xs) - min(xs)), (co.y - min(ys)) / (max(ys) - min(ys)))

def tapis_sol(name='Tapis_Sol', W=2.4, D=1.7):
    with Asset(name, 'Salon'):
        t = plane('tapis', (W, D), (0, 0, 0.005), mat('carpet', tile=2.0), subdiv=24)
        lib.after(lambda: _plane_uv(t))
        for v in t.data.vertices:  # coin retourné + plis
            if v.co.x > W / 2 - 0.4 and v.co.y < -D / 2 + 0.4:
                f = (v.co.x - (W / 2 - 0.4)) + (-D / 2 + 0.4 - v.co.y)
                v.co.z += f * f * 0.4
            v.co.z += 0.008 * max(0, math.sin(v.co.x * 5 + 1))
        solidify(t, 0.008)

def miroir_mural(name='Miroir_Mural', W=0.6, H=0.9, cracked=True):
    with Asset(name, 'Salon', wall=True):
        w = mat('wood_black', tile=0.4); b = mat('brass')
        g = empty('g', (0, 0, 1.5))
        pts = [(W / 2 * math.cos(math.radians(t)), 0, H / 2 * math.sin(math.radians(t))) for t in range(0, 360, 8)]
        tube('cadre', pts, 0.03, w, closed=True, parent=g)
        tube('liseré', [(W / 2 * 0.93 * math.cos(math.radians(t)), -0.02, H / 2 * 0.93 * math.sin(math.radians(t))) for t in range(0, 360, 8)], 0.006, b, closed=True, parent=g)
        sh = [(W / 2 * 0.97 * math.cos(math.radians(t)), H / 2 * 0.97 * math.sin(math.radians(t))) for t in range(0, 360, 8)]
        gl = extrude_shape('glace', sh, 0.006, (0, 0.0, 0), mat_color('miroir_sale', (0.75, 0.75, 0.72), 0.1, 1.0, dust=0.25, dirt=0.6, stains=0.5, edge=0), rot=(90, 0, 0), parent=g, bevel=0)
        if cracked:
            random.seed(9)
            for k in range(9):
                a = random.uniform(0, 2 * math.pi); L = random.uniform(0.12, 0.35)
                box(f'fel{k}', (0.0015, 0.002, L), (0.08 * math.cos(a) + L / 2 * math.sin(a) * 0.3, -0.004, 0.1 + 0.08 * math.sin(a)), mat_color('fissure', (0.05, 0.05, 0.05), 0.8), bevel=0, rot=(0, math.degrees(a), 0), parent=g)
        sphere('crochet', 0.012, (0, 0.02, H / 2 + 0.05), b, segs=10, rings=6, parent=g)
        tube('cordon', [(-0.2, 0.02, H / 2 - 0.1), (0, 0.02, H / 2 + 0.05), (0.2, 0.02, H / 2 - 0.1)], 0.003, mat('rope'), parent=g)

def tableau(name, img, W, H, frame='gilt', tilt=0):
    with Asset(name, 'Deco', wall=True):
        fm = mat('brass') if frame == 'gilt' else mat('wood_dark', tile=0.3)
        g = empty('g', (0, 0, 1.6))
        g.rotation_euler.y = math.radians(tilt)
        fw = 0.07
        for nm, sz, lc in [('h', (W + 2 * fw, 0.05, fw), (0, 0, H / 2 + fw / 2)), ('b', (W + 2 * fw, 0.05, fw), (0, 0, -H / 2 - fw / 2)),
                           ('g', (fw, 0.05, H), (-W / 2 - fw / 2, 0, 0)), ('d', (fw, 0.05, H), (W / 2 + fw / 2, 0, 0))]:
            o = box('cadre_' + nm, sz, lc, fm, bevel=0.015, segs=3, parent=g)
        cv = plane('toile', (W, H), (0, -0.005, 0), mat_image(name, os.path.join(IMG, img + '.png'), 0.55), rot=(90, 0, 0), parent=g, subdiv=4)
        lib.after(lambda: _plane_uv(cv))
        box('chassis', (W, 0.02, H), (0, 0.012, 0), mat('wood_raw', tile=0.4), bevel=0.002, parent=g)

def icone_coin():
    """Coin des icônes (krasny ugol) : étagère d'angle, icône, lampada rouge, serviette brodée."""
    with Asset('Coin_Icones', 'Deco', wall=True):
        w = mat('wood_dark', tile=0.4)
        extrude_shape('etagere', [(0, 0), (0.35, 0), (0.0, 0.35)], 0.025, (0, 0, 1.7), w, rot=(0, 0, 0), bevel=0.003)
        g = empty('g', (0.08, 0.08, 1.712))
        g.rotation_euler = (math.radians(80), 0, math.radians(-45))
        box('icone', (0.22, 0.28, 0.02), (0, 0.14, 0), w, bevel=0.003, parent=g, rot=(0, 0, 0))
        ic = plane('peinture', (0.18, 0.24), (0, 0.14, 0.0105), mat_image('icone', os.path.join(IMG, 'icone.png'), 0.3), parent=g)
        lib.after(lambda: _plane_uv(ic))
        for nm, sz, lc in [('h', (0.2, 0.012, 0.004), (0, 0.264, 0.012)), ('b', (0.2, 0.012, 0.004), (0, 0.016, 0.012)),
                           ('g', (0.012, 0.26, 0.004), (-0.094, 0.14, 0.012)), ('d', (0.012, 0.26, 0.004), (0.094, 0.14, 0.012))]:
            box('oklad_' + nm, sz, lc, mat('brass'), bevel=0.001, parent=g)
        # lampada
        tube('chainette', [(0.2, 0.2, 1.72), (0.2, 0.2, 1.55)], 0.002, mat('brass'), smooth=False)
        lathe('lampada', [(0, 0), (0.03, 0.01), (0.04, 0.05), (0.035, 0.07), (0, 0.06)], (0.2, 0.2, 1.48), mat_glass('verre_rouge', (0.7, 0.05, 0.03), 0.1), segs=16, close_top=False)
        sphere('flamme', 0.006, (0.2, 0.2, 1.54), mat_emit('flamme', (1.0, 0.55, 0.15), 20), segs=8, rings=6, scale=(1, 1, 2))
        # rouchnik (serviette brodée) drapée
        cloth_drape('rouchnik', (0.12, 0.8), (0.15, 0.15, 1.95), mat('fabric_dirty', tile=0.3), sag=0.01, rot=(90, 0, -45), subdivs=12)

def radio():
    with Asset('Radio', 'Salon'):
        w = mat('wood_walnut', tile=0.4)
        box('caisse', (0.5, 0.22, 0.32), (0, 0, 0.16), w, bevel=0.02, segs=3)
        box('tissu', (0.28, 0.01, 0.2), (-0.08, -0.11, 0.18), mat('fabric_brown', tile=0.1), bevel=0.002)
        box('cadran', (0.14, 0.01, 0.08), (0.15, -0.11, 0.22), mat_color('cadran', (0.7, 0.6, 0.35), 0.3, emit=(0.6, 0.4, 0.1), emit_str=0.2), bevel=0.002)
        for k in range(2):
            cyl(f'bouton{k}', 0.018, 0.02, (0.11 + k * 0.08, -0.115, 0.08), mat('plastic_bakelite', tile=0.1), verts=16, rot=(90, 0, 0), origin='center', bevel=0.003)
        for k in range(5):
            box(f'touche{k}', (0.03, 0.03, 0.015), (-0.18 + k * 0.035, -0.06, 0.325), mat('enamel_cream', tile=0.1), bevel=0.002)

def build_all():
    canape(); canape('Canape_Velours', 2, mat('velvet_green'), torn=False)
    fauteuil(); fauteuil('Fauteuil_Floral', mat('floral_pale')); fauteuil_bascule()
    table_basse(); tele(); buffet_vitre(); horloge(); piano(); lampadaire(); bibliotheque()
    tapis_mural(); tapis_sol(); miroir_mural(); icone_coin(); radio()
    tableau('Tableau_Foret', 'tableau_foret', 0.9, 0.56, 'gilt', 3); tableau('Tableau_Femme', 'tableau_femme', 0.45, 0.56, 'gilt', -4)
    tableau('Tableau_Cerf', 'tableau_cerf', 0.6, 0.45, 'wood', 0)
    table(); table('Table_Cuisine', 1.2, 0.75, 0.75, cloth=False)
    chaise(); chaise('Chaise_Cassee', broken=True); chaise('Chaise_Renversee', fallen=True); tabouret()

BUILDERS = {k: v for k, v in globals().items() if callable(v) and not k.startswith('_') and k not in ('build_all',)}
