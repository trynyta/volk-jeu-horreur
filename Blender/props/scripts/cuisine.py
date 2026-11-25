# -*- coding: utf-8 -*-
"""Cuisine : frigo arrondi, cuisinière émaillée, évier, placards, samovar, vaisselle, bocaux..."""
import bpy, math, random, os
from mathutils import Vector
from lib import *
import lib
IMG = os.path.join(lib.TEX, 'images')

def frigo():
    """Réfrigérateur arrondi des années 60-70 (porte à charnière droite)."""
    with Asset('Frigo', 'Cuisine'):
        e = mat('enamel_cream', tile=0.8, tint=(0.82, 0.8, 0.72), stains=1.8)
        W, D, H = 0.6, 0.6, 1.45
        box('corps', (W, D, H), (0, 0, H / 2 + 0.06), e, bevel=0.07, segs=5)
        box('socle', (W - 0.04, D - 0.06, 0.07), (0, 0.02, 0.035), mat('rust_iron', tile=0.4), bevel=0.01)
        for k in range(6):
            box(f'grille{k}', (W - 0.1, 0.01, 0.008), (0, -D / 2 + 0.02, 0.025 + k * 0.007), mat('chrome'), bevel=0.001)
        door = empty('porte', (W / 2, -D / 2, H / 2 + 0.06))
        box('porte_panneau', (W - 0.02, 0.06, H - 0.04), (-W / 2 + 0.01, -0.025, 0), e, bevel=0.06, segs=5, parent=door)
        box('joint', (W - 0.06, 0.012, H - 0.08), (-W / 2 + 0.01, 0.008, 0), mat('plastic_black', tile=0.2), bevel=0.01, parent=door)
        # poignée chromée à levier
        tube('poignee', [(-0.04, -0.06, 0.25), (-0.04, -0.09, 0.22), (-0.04, -0.09, 0.02), (-0.04, -0.06, -0.02)], 0.012, mat('chrome'), smooth=True, parent=door)
        box('logo', (0.12, 0.005, 0.03), (-W / 2, -0.056, H / 2 - 0.12), mat('chrome'), bevel=0.002, parent=door)
        # traces de rouille / coulures sous la poignée : gérées par le matériau ; aimant/dessin d'enfant collé
        d = plane('dessin', (0.18, 0.13), (-W / 2 - 0.05, -0.057, 0.05), mat_image('dessin_loup_0', os.path.join(IMG, 'dessin_loup_0.png'), 0.8), rot=(90, 0, 4), parent=door)
        lib.after(lambda: _uv_full(d, 'xz'))
        sphere('aimant', 0.01, (-W / 2 - 0.05, -0.06, 0.11), mat_color('aimant_rouge', (0.5, 0.05, 0.03), 0.4), segs=8, rings=4, scale=(1, 0.5, 1), parent=door)

def _uv_full(ob, axes='xy'):
    me = ob.data; uvl = me.uv_layers.active
    i0, i1 = {'xy': (0, 1), 'xz': (0, 2), 'yz': (1, 2)}[axes]
    # coordonnées locales (avant rotation)
    a = [v.co[0] for v in me.vertices]; b = [v.co[1] for v in me.vertices]
    for l in me.loops:
        co = me.vertices[l.vertex_index].co
        uvl.data[l.index].uv = ((co[0] - min(a)) / (max(a) - min(a) + 1e-9), (co[1] - min(b)) / (max(b) - min(b) + 1e-9))

def cuisiniere():
    with Asset('Cuisiniere', 'Cuisine'):
        e = mat('enamel_cream', tile=0.6)
        W, D, H = 0.6, 0.6, 0.85
        box('corps', (W, D, H), (0, 0, H / 2), e, bevel=0.015, segs=3)
        box('dessus', (W, D, 0.02), (0, 0, H + 0.01), mat('enamel_white', tile=0.5, tint=(0.25, 0.25, 0.25), tint_mix=0.8), bevel=0.005)
        iron = mat('rust_iron', tile=0.3)
        for i, (x, y) in enumerate([(-0.14, -0.13), (0.14, -0.13), (-0.14, 0.13), (0.14, 0.13)]):
            cyl(f'feu{i}', 0.06, 0.012, (x, y, H + 0.02), iron, verts=20)
            for k in range(4):
                a = k * math.pi / 2 + math.pi / 4
                box(f'grille{i}_{k}', (0.12, 0.012, 0.012), (x + 0.05 * math.cos(a), y + 0.05 * math.sin(a), H + 0.04), iron, bevel=0.002, rot=(0, 0, math.degrees(a)))
        # dosseret
        box('dosseret', (W, 0.03, 0.12), (0, D / 2 - 0.015, H + 0.08), e, bevel=0.008)
        for k in range(4):
            cyl(f'manette{k}', 0.02, 0.025, (-0.21 + k * 0.14, -D / 2 - 0.01, H - 0.06), mat('plastic_black', tile=0.1), verts=16, rot=(90, 0, 0), origin='center', bevel=0.004)
        # four : porte à abattant (charnière en bas)
        door = empty('porte_four', (0, -D / 2, 0.12))
        box('porte_four_panneau', (W - 0.06, 0.04, 0.5), (0, -0.02, 0.25), e, bevel=0.01, parent=door)
        box('hublot', (0.3, 0.006, 0.18), (0, -0.041, 0.3), mat_glass('verre_four', (0.15, 0.12, 0.1), 0.2, dirt=0.9), bevel=0.01, parent=door)
        tube('poignee_four', [(-0.2, -0.04, 0.46), (-0.2, -0.07, 0.46), (0.2, -0.07, 0.46), (0.2, -0.04, 0.46)], 0.008, mat('chrome'), smooth=False, parent=door)
        box('tiroir', (W - 0.06, 0.03, 0.08), (0, -D / 2 - 0.01, 0.06), e, bevel=0.006)
        # casserole et bouilloire posées
        lathe('casserole', [(0, 0), (0.09, 0), (0.095, 0.09), (0.092, 0.09), (0.087, 0.005), (0, 0.005)], (-0.14, -0.13, H + 0.05), mat('enamel_white', tile=0.3), segs=24, close_top=False)
        tube('manche_casserole', [(-0.05, -0.13, H + 0.13), (0.12, -0.15, H + 0.15)], 0.009, mat('plastic_black', tile=0.1), smooth=False)
        bouilloire_geo((0.14, 0.13, H + 0.05))

def bouilloire_geo(loc):
    e = mat('enamel_green', tile=0.3)
    lathe('bouilloire', [(0, 0), (0.09, 0), (0.1, 0.03), (0.095, 0.11), (0.06, 0.16), (0.045, 0.17), (0.0, 0.17)], loc, e, segs=28)
    x, y, z = loc
    tube('bec', [(x + 0.08, y, z + 0.05), (x + 0.14, y, z + 0.11), (x + 0.16, y, z + 0.15)], 0.012, e)
    tube('anse', [(x - 0.06, y, z + 0.14), (x - 0.03, y, z + 0.24), (x + 0.03, y, z + 0.24), (x + 0.06, y, z + 0.14)], 0.008, mat('plastic_black', tile=0.1))

def evier():
    with Asset('Evier', 'Cuisine'):
        w = mat('wood_peel_green', tile=0.8)
        W, D = 1.2, 0.6
        box('meuble', (W, D - 0.05, 0.82), (0, 0.025, 0.41), w, bevel=0.004)
        for k, sx in enumerate((-1, 1)):
            panel_door(f'porte{k}', W / 2 - 0.02, 0.68, 0.022, (sx * W / 4, -D / 2 + 0.03, 0.43), w, hinge='L' if sx < 0 else 'R')
            knob(f'bouton{k}', (sx * 0.06, -D / 2 + 0.005, 0.6), axis='-Y')
        # cuve émaillée avec égouttoir
        por = mat('porcelain', tile=0.5, stains=2.0)
        box('plan', (W + 0.02, D, 0.05), (0, 0, 0.845), por, bevel=0.01)
        cuve = box('cuve_vide', (0.48, 0.38, 0.2), (-0.25, -0.02, 0.8), por, bevel=0.03, segs=3)
        cut(obj('plan'), cuve)
        box('fond_cuve', (0.48, 0.38, 0.02), (-0.25, -0.02, 0.71), por, bevel=0.005)
        for k in range(8):
            box(f'rainure{k}', (0.008, 0.36, 0.004), (0.1 + k * 0.05, -0.02, 0.871), por, bevel=0.002)
        cyl('bonde', 0.025, 0.005, (-0.25, -0.02, 0.721), mat('chrome'), verts=16, bevel=0.001)
        # robinet mélangeur ancien
        c = mat('chrome')
        cyl('robinet_pied', 0.025, 0.05, (-0.25, D / 2 - 0.06, 0.87), c, verts=16)
        tube('col_cygne', [(-0.25, D / 2 - 0.06, 0.9), (-0.25, D / 2 - 0.06, 1.1), (-0.25, D / 2 - 0.15, 1.12), (-0.25, D / 2 - 0.25, 1.05)], 0.012, c)
        for s in (-1, 1):
            cyl(f'tete{s}', 0.02, 0.06, (-0.25 + s * 0.1, D / 2 - 0.06, 0.87), c, verts=12)
            box(f'croisillon{s}', (0.06, 0.012, 0.01), (-0.25 + s * 0.1, D / 2 - 0.06, 0.935), c, bevel=0.003)
        # vaisselle sale empilée dans la cuve
        for k in range(4):
            lathe(f'assiette{k}', [(0, 0), (0.1, 0), (0.12, 0.014), (0.115, 0.016), (0.09, 0.005), (0, 0.005)], (-0.26 + 0.01 * k, -0.03, 0.73 + k * 0.016), mat('porcelain', tile=0.2), segs=24, rot=(random.uniform(-6, 6), random.uniform(-6, 6), 0))
        cloth_drape('torchon', (0.25, 0.45), (0.45, -0.32, 0.8), mat('fabric_dirty', tile=0.3, tint=(0.6, 0.5, 0.4), tint_mix=0.5), sag=0.01, rot=(90, 0, 0), subdivs=10)

def placard_mural(name='Placard_Mural', W=0.9, H=0.65, D=0.32, glass=False):
    with Asset(name, 'Cuisine', wall=True):
        w = mat('wood_peel_green', tile=0.8)
        z0 = 1.45
        box('caisson', (W, D, H), (0, 0, z0 + H / 2), w, bevel=0.004)
        n = 2
        for k in range(n):
            sx = -1 if k == 0 else 1
            pv, _ = panel_door(f'porte{k}', W / 2 - 0.01, H - 0.02, 0.022, (sx * W / 4, -D / 2 - 0.011, z0 + H / 2), w, glass=glass, hinge='L' if sx < 0 else 'R')
            knob(f'bouton{k}', (sx * 0.05, -D / 2 - 0.03, z0 + 0.12), axis='-Y')
        # une porte entrouverte
        obj('porte1').rotation_euler.z = math.radians(-35)
        box('etagere', (W - 0.04, D - 0.04, 0.015), (0, 0, z0 + H / 2), w, bevel=0.002)
        for i in range(4):
            bocal_geo(f'bocal{i}', (-0.3 + i * 0.17, 0.0, z0 + H / 2 + 0.008), i)

def bocal_geo(name, loc, i=0):
    random.seed(i)
    h = random.uniform(0.12, 0.2); r = random.uniform(0.045, 0.06)
    lathe(name, [(0, 0), (r, 0), (r, h * 0.85), (r * 0.8, h * 0.92), (r * 0.8, h), (0, h)], loc, mat_glass('verre_bocal', (0.75, 0.82, 0.7), 0.1, dirt=0.5), segs=20)
    cont = [(0.35, 0.08, 0.05), (0.3, 0.25, 0.05), (0.15, 0.2, 0.08), (0.08, 0.06, 0.04)][i % 4]
    lathe(name + '_contenu', [(0, 0.003), (r * 0.93, 0.003), (r * 0.93, h * 0.7 * random.uniform(0.5, 1)), (0, h * 0.7 * random.uniform(0.5, 1))], loc, mat_color('conserve', cont, 0.4, dust=0.0, dirt=0.3), segs=16)
    x, y, z = loc
    cyl(name + '_couvercle', r * 0.85, 0.015, (x, y, z + h), mat('rust', tile=0.1), verts=16, bevel=0.002)
    cyl(name + '_etiquette', r * 1.005, h * 0.3, (x, y, z + h * 0.3), mat_image('etiquette_bocal', os.path.join(IMG, 'etiquette_bocal.png'), 0.8), verts=20, bevel=0, cap=False)

def bocaux():
    with Asset('Bocaux', 'Cuisine'):
        for i in range(5):
            bocal_geo(f'bocal{i}', ((i % 3) * 0.14 - 0.14, (i // 3) * 0.14, 0), i + 3)

def samovar():
    with Asset('Samovar', 'Cuisine'):
        b = mat('brass')
        lathe('corps', [(0, 0), (0.1, 0), (0.1, 0.03), (0.06, 0.06), (0.05, 0.1), (0.14, 0.14), (0.16, 0.25), (0.15, 0.36), (0.1, 0.4),
                        (0.06, 0.42), (0.065, 0.46), (0.03, 0.5), (0.0, 0.5)], (0, 0, 0), b, segs=36)
        for k in range(4):
            a = k * math.pi / 2
            box(f'pied{k}', (0.03, 0.03, 0.04), (0.08 * math.cos(a), 0.08 * math.sin(a), 0.02), b, bevel=0.005)
        for s in (-1, 1):
            tube(f'anse{s}', [(s * 0.15, 0, 0.34), (s * 0.2, 0, 0.36), (s * 0.2, 0, 0.28), (s * 0.16, 0, 0.27)], 0.01, mat('wood_black', tile=0.1))
        tube('robinet', [(0, -0.15, 0.18), (0, -0.21, 0.17), (0, -0.23, 0.13)], 0.01, b)
        box('cle_robinet', (0.05, 0.01, 0.015), (0, -0.2, 0.2), b, bevel=0.003)
        lathe('theiere', [(0, 0), (0.05, 0), (0.065, 0.05), (0.05, 0.1), (0.02, 0.11), (0.025, 0.13), (0, 0.13)], (0, 0, 0.5), mat('porcelain', tile=0.1), segs=20)

def table_cuisine_objets():
    """Toile cirée + objets du quotidien abandonnés : pain moisi, tasses, radio, cendrier."""
    with Asset('Nature_Morte_Cuisine', 'Cuisine'):
        p = plane('toile_ciree', (1.0, 0.7), (0, 0, 0.002), mat('tiles_floral', tile=0.4), subdiv=6)
        sphere('pain', 0.1, (-0.2, 0, 0.04), mat_color('pain_moisi', (0.35, 0.28, 0.15), 0.9, stains=3.0), segs=16, rings=10, scale=(1.6, 0.8, 0.5))
        for k in range(3):
            sphere(f'moisissure{k}', 0.03, (-0.2 + k * 0.06 - 0.06, 0.02, 0.07), mat_color('moisi', (0.2, 0.25, 0.12), 0.95, dust=0.0), segs=8, rings=5, scale=(1, 1, 0.3))
        for k in range(3):
            lathe(f'tasse{k}', [(0, 0), (0.032, 0), (0.04, 0.07), (0.037, 0.072), (0.03, 0.01), (0, 0.01)], (0.1 + k * 0.1, 0.15 - k * 0.07, 0.002), mat('enamel_white', tile=0.1), segs=20)
        cyl('conserve', 0.04, 0.1, (0.3, -0.18, 0.002), mat_image('etiquette_conserve', os.path.join(IMG, 'etiquette_conserve.png'), 0.6), verts=20, bevel=0.002)
        box('couteau', (0.2, 0.02, 0.004), (0.0, -0.22, 0.004), mat('chrome'), bevel=0.001, rot=(0, 0, 25))
        box('planche', (0.35, 0.22, 0.02), (-0.2, -0.05, 0.003 + 0.01), mat('wood_raw', tile=0.3, blood=1.0), bevel=0.004)

def poubelle():
    with Asset('Poubelle', 'Cuisine'):
        lathe('seau', [(0, 0), (0.14, 0), (0.17, 0.42), (0.165, 0.42), (0.135, 0.01), (0, 0.01)], (0, 0, 0), mat('rust', tile=0.4), segs=32, close_top=False)
        for k in range(4):
            tube(f'cercle{k}', [(0.15 * math.cos(t) * (1 + k * 0.04), 0.15 * math.sin(t) * (1 + k * 0.04), 0.06 + k * 0.11) for t in [i * math.pi / 12 for i in range(25)]], 0.004, mat('rust', tile=0.2), closed=True)
        lid = empty('couvercle', (0.0, 0.18, 0.42))
        lathe('couvercle_m', [(0, 0), (0.18, 0), (0.17, 0.02), (0.0, 0.04)], (0, -0.18, 0), mat('rust', tile=0.4), segs=32, parent=lid)
        lid.rotation_euler.x = math.radians(-60)
        # détritus
        for k in range(5):
            sphere(f'dechet{k}', 0.05, (random.uniform(-0.08, 0.08), random.uniform(-0.08, 0.08), 0.38), mat('paper', tile=0.2), segs=8, rings=5, scale=(1, 0.8, 0.6))
        sphere('sac', 0.12, (0.32, -0.1, 0.1), mat('plastic_black', tile=0.3), segs=16, rings=10, scale=(1, 0.9, 0.85))

def horloge_murale():
    with Asset('Horloge_Murale', 'Cuisine', wall=True):
        g = empty('g', (0, 0, 1.9))
        g.rotation_euler.x = math.radians(90)
        lathe('boitier', [(0, 0), (0.15, 0), (0.15, 0.04), (0.14, 0.045), (0.0, 0.045)], (0, 0, 0), mat('enamel_green', tile=0.2), segs=40, parent=g)
        cyl('cadran', 0.135, 0.004, (0, 0, 0.045), mat('enamel_cream', tile=0.15), verts=40, parent=g)
        for k in range(12):
            a = math.radians(k * 30)
            box(f'h{k}', (0.006, 0.02, 0.002), (0.11 * math.sin(a), 0.11 * math.cos(a), 0.05), mat_color('noir', (0.02, 0.02, 0.02), 0.6), bevel=0, rot=(0, 0, -math.degrees(a)), parent=g)
        box('aig_h', (0.006, 0.06, 0.002), (0.01, 0.025, 0.053), mat_color('noir', (0.02, 0.02, 0.02), 0.6), bevel=0, rot=(0, 0, -20), parent=g)
        box('aig_m', (0.004, 0.09, 0.002), (-0.03, 0.03, 0.055), mat_color('noir', (0.02, 0.02, 0.02), 0.6), bevel=0, rot=(0, 0, 50), parent=g)
        cyl('verre', 0.14, 0.003, (0, 0, 0.062), mat_glass('verre_horloge', (0.9, 0.9, 0.88), 0.05, dirt=0.4), verts=40, parent=g, bevel=0)

def calendrier():
    with Asset('Calendrier', 'Cuisine', wall=True):
        p = plane('feuilles', (0.3, 0.42), (0, -0.003, 1.5), mat_image('calendrier_1979', os.path.join(IMG, 'calendrier_1979.png'), 0.8), rot=(90, 0, 0), subdiv=6)
        lib.after(lambda: _uv_full(p))
        for v in p.data.vertices:
            v.co.z += 0.01 * (v.co.y + 0.21) ** 2 * 3 * (1 if v.co.x > 0 else 0.3)
        sphere('clou', 0.005, (0, -0.005, 1.73), mat('rust_iron'), segs=8, rings=4)

def etagere_cuisine():
    with Asset('Etagere_Cuisine', 'Cuisine', wall=True):
        w = mat('wood_dark', tile=0.6)
        box('planche', (0.9, 0.2, 0.025), (0, 0, 1.6), w, bevel=0.004)
        for s in (-1, 1):
            extrude_shape(f'console{s}', [(0, 0), (0.18, 0), (0, -0.18)], 0.02, (s * 0.35, 0.0, 1.587), w, rot=(90, 0, 90), bevel=0.002)
        for k in range(4):  # casseroles suspendues
            x = -0.35 + k * 0.23
            cyl(f'crochet{k}', 0.003, 0.05, (x, -0.06, 1.54), mat('iron'), verts=6, bevel=0)
            lathe(f'casserole{k}', [(0, 0), (0.07 + k * 0.01, 0), (0.075 + k * 0.01, 0.07), (0.072 + k * 0.01, 0.07), (0.067 + k * 0.01, 0.005), (0, 0.005)],
                  (x, -0.06 - 0.08 - k * 0.01, 1.32 - k * 0.02), mat('enamel_white' if k % 2 else 'rust', tile=0.3), segs=24, rot=(90, 0, 0), close_top=False)
        for k in range(3):
            bocal_geo(f'pot{k}', (-0.3 + k * 0.2, 0.0, 1.613), k + 10)

def chaudron():
    with Asset('Marmite', 'Cuisine'):
        lathe('marmite', [(0, 0), (0.15, 0), (0.18, 0.08), (0.18, 0.22), (0.175, 0.225), (0.168, 0.01), (0, 0.01)], (0, 0, 0), mat('iron', tile=0.3), segs=32, close_top=False)
        lathe('contenu', [(0, 0.12), (0.172, 0.12), (0, 0.13)], (0, 0, 0), mat_color('soupe_pourrie', (0.12, 0.1, 0.04), 0.3, dust=0.0, dirt=0.2), segs=24)
        for s in (-1, 1):
            tube(f'oreille{s}', [(s * 0.18, -0.04, 0.2), (s * 0.22, -0.03, 0.2), (s * 0.22, 0.03, 0.2), (s * 0.18, 0.04, 0.2)], 0.008, mat('iron', tile=0.1), smooth=False)

def build_all():
    frigo(); cuisiniere(); evier(); placard_mural(); placard_mural('Placard_Mural_Vitre', glass=True); bocaux(); samovar()
    table_cuisine_objets(); poubelle(); horloge_murale(); calendrier(); etagere_cuisine(); chaudron()

BUILDERS = {k: v for k, v in globals().items() if callable(v) and not k.startswith('_') and k not in ('build_all',)}
