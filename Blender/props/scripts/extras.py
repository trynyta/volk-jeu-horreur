# -*- coding: utf-8 -*-
"""Objets complémentaires : entrée, abri de jardin, chaufferie, chambre d'enfant."""
import bpy, math, random, os
from mathutils import Vector
from lib import *
import lib
from salon import _cushion, _plane_uv

def landau():
    """Landau ancien (grenier) : nacelle capote relevée, grandes roues à rayons."""
    with Asset('Landau', 'Grenier'):
        fe = mat('chrome'); cuir = mat('leather_black', tile=0.3)
        nac = lathe('nacelle', [(0.0, 0.0), (0.3, 0.0), (0.33, 0.12), (0.34, 0.28), (0.0, 0.28)], (0, 0, 0.45), cuir, segs=28, close_top=False)
        for v in nac.data.vertices: v.co.y *= 1.7
        # capote (demi-coque) relevée côté tête
        cap = lathe('capote', [(0.34, 0.0), (0.32, 0.12), (0.22, 0.26), (0.0, 0.3)], (0, 0.25, 0.73), mat('fabric_brown', tile=0.3, stains=2.0), segs=28, close_top=False, close_bot=False)
        for v in cap.data.vertices:
            if v.co.y < 0: v.co.y = 0
        solidify(cap, 0.006)
        for sx in (-1, 1):
            for sy in (-1, 1):
                r = 0.26 if sy > 0 else 0.2
                c = (sx * 0.3, sy * 0.38, r)
                tube(f'roue{sx}{sy}', [(c[0], c[1] + r * math.cos(a), r + r * math.sin(a)) for a in [i * math.pi / 12 for i in range(25)]], 0.01, mat('plastic_black', tile=0.1), closed=True)
                for k in range(8):
                    a = k * math.pi / 4
                    tube(f'rayon{sx}{sy}{k}', [c, (c[0], c[1] + r * math.cos(a), r + r * math.sin(a))], 0.002, fe, smooth=False)
            tube(f'ressort{sx}', [(sx * 0.3, -0.38, 0.2), (sx * 0.28, -0.2, 0.45), (sx * 0.28, 0.2, 0.45), (sx * 0.3, 0.38, 0.26)], 0.01, fe)
        tube('guidon', [(-0.28, 0.5, 0.7), (-0.28, 0.75, 1.0), (0.28, 0.75, 1.0), (0.28, 0.5, 0.7)], 0.012, fe, smooth=False)
        cloth_drape('couverture', (0.5, 0.55), (0, -0.05, 0.75), mat('wool', tile=0.1), sag=0.03, subdivs=12, seed=9)

def bureau_ecolier():
    with Asset('Bureau_Ecolier', 'Chambre_Enfant'):
        w = mat('wood_peel_green', tile=0.6); fe = mat('iron', tile=0.3)
        g = empty('plateau_pivot', (0, 0.22, 0.75)); g.rotation_euler.x = math.radians(10)
        box('plateau', (0.7, 0.45, 0.025), (0, -0.22, 0), w, bevel=0.004, parent=g)
        box('casier', (0.66, 0.4, 0.12), (0, 0.0, 0.62), w, bevel=0.003)
        box('rainure_crayon', (0.5, 0.03, 0.01), (0, 0.18, 0.735), mat('wood_dark', tile=0.2), bevel=0.002)
        for s in (-1, 1):
            tube(f'pied{s}', [(s * 0.32, -0.2, 0.0), (s * 0.32, -0.2, 0.56), (s * 0.32, 0.2, 0.56), (s * 0.32, 0.2, 0.0)], 0.015, fe, smooth=False)
            tube(f'patin{s}', [(s * 0.32, -0.25, 0.01), (s * 0.32, 0.25, 0.01)], 0.015, fe, smooth=False)
        # banc attaché
        box('banc', (0.7, 0.28, 0.03), (0, -0.48, 0.42), w, bevel=0.004)
        box('dossier_banc', (0.7, 0.03, 0.2), (0, -0.62, 0.62), w, bevel=0.004)
        # cahier, encrier renversé, gravure « VOLK »
        box('cahier', (0.17, 0.22, 0.008), (-0.1, 0.0, 0.75), mat('paper', tile=0.1, tint=(0.25, 0.35, 0.5), tint_mix=0.6), bevel=0.001, rot=(-12, 0, 14))
        lathe('encrier', [(0, 0), (0.025, 0), (0.025, 0.04), (0.01, 0.05), (0, 0.05)], (0.2, 0.1, 0.74), mat_glass('verre', (0.6, 0.6, 0.65), 0.1), segs=12, rot=(90, 0, 40))
        for k in range(4):
            box(f'gravure{k}', (0.004, 0.05, 0.002), (0.05 + k * 0.03, -0.12, 0.742), mat_color('bois_clair', (0.45, 0.35, 0.22), 0.9), bevel=0, rot=(-12, 0, 20 * (1 if k % 2 else -1)))

def banc_entree():
    with Asset('Banc_Entree', 'Entree'):
        w = mat('wood_dark', tile=0.6)
        box('assise', (1.0, 0.35, 0.04), (0, 0, 0.45), w, bevel=0.006)
        box('tablette', (0.95, 0.3, 0.02), (0, 0, 0.15), w, bevel=0.003)
        for s in (-1, 1):
            box(f'flanc{s}', (0.04, 0.35, 0.45), (s * 0.48, 0, 0.225), w, bevel=0.005)
        # chaussures d'enfant et de vieux
        for k, (x, sc_, m) in enumerate([(-0.3, 1.0, 'leather_black'), (-0.15, 1.0, 'leather_black'), (0.15, 0.6, 'leather'), (0.27, 0.6, 'leather')]):
            sphere(f'chaussure{k}', 0.06 * sc_, (x, -0.02, 0.19), mat(m, tile=0.1), segs=12, rings=6, scale=(0.65, 1.8, 0.6))
        cloth_drape('foulard', (0.35, 0.6), (0.25, 0.05, 0.48), mat('floral', tile=0.2), sag=0.03, subdivs=12, seed=10)

def boite_lettres():
    with Asset('Boite_Lettres', 'Jardin'):
        m = mat('enamel_green', tile=0.3, tint=(0.35, 0.12, 0.06), tint_mix=0.7)
        box('poteau', (0.08, 0.08, 1.1), (0, 0, 0.55), mat('wood_peel_dark', tile=0.4), bevel=0.006)
        box('boite', (0.32, 0.22, 0.38), (0, -0.05, 1.25), m, bevel=0.015)
        box('fente', (0.22, 0.01, 0.02), (0, -0.161, 1.36), mat_color('noir', (0.01, 0.01, 0.01), 0.9), bevel=0)
        pv = empty('porte', (-0.16, -0.16, 1.12)); pv.rotation_euler.z = math.radians(30)
        box('porte_m', (0.32, 0.01, 0.15), (0.16, 0, 0), m, bevel=0.004, parent=pv)
        for k in range(3):  # lettres jamais relevées qui débordent
            box(f'lettre{k}', (0.16, 0.002, 0.11), (random.uniform(-0.05, 0.05), -0.12 - k * 0.006, 1.2), mat('paper', tile=0.1, tint=(0.75, 0.68, 0.5), tint_mix=0.5), bevel=0, rot=(random.uniform(-20, 20), 0, random.uniform(-10, 10)))

def tas_charbon():
    with Asset('Tas_Charbon', 'Sous_Sol'):
        ch = mat_color('charbon', (0.006, 0.006, 0.007), 0.85, dust=0.05, dirt=0.1, edge=0)
        # demi-dôme posé au sol (une sphère entière montrait son dessous arrondi : tas « en ballon »), surface bosselée
        random.seed(51)
        RX, RY, H = 0.33, 0.33, 0.25   # l'import Unity recale la hauteur sur le layout (0,99 m) : tas ~2,4 m de large
        t = sphere('tas', 1.0, (0, 0, 0), ch, segs=64, rings=32, scale=(RX, RY, H))
        for v in t.data.vertices:  # surface en gravats : chaque sommet poussé ou creusé
            v.co *= 1 + random.uniform(-0.09, 0.09)
            v.co.z = max(0.0, v.co.z)
        def haut(x, y): return H * math.sqrt(max(0.0, 1 - (x / RX) ** 2 - (y / RY) ** 2))
        for k in range(420):  # morceaux posés sur la pente
            a = random.uniform(0, 2 * math.pi); d = math.sqrt(random.uniform(0.0, 1.0)) * 0.95
            x, y = d * math.cos(a) * RX, d * math.sin(a) * RY
            r = random.uniform(0.008, 0.02)
            o = sphere(f'morceau{k}', r, (x, y, max(r * 0.6, haut(x, y))), ch, segs=5, rings=3)
            for v in o.data.vertices: v.co *= 1 + random.uniform(-0.35, 0.35)
        for k in range(25):  # boulets roulés au pied du tas
            a = random.uniform(0, 2 * math.pi); d = random.uniform(0.95, 1.12)
            r = random.uniform(0.008, 0.018)
            o = sphere(f'boulet{k}', r, (d * math.cos(a) * RX, d * math.sin(a) * RY, r * 0.7), ch, segs=6, rings=4)
            for v in o.data.vertices: v.co *= 1 + random.uniform(-0.3, 0.3)
        # pas de pelle : agrandie ~x3,7 par l'import elle devenait géante (une pelle est déjà posée dans la cave)

def arrosoir():
    with Asset('Arrosoir', 'Jardin'):
        m = mat('rust', tile=0.3)
        lathe('corps', [(0, 0), (0.13, 0), (0.14, 0.02), (0.13, 0.3), (0.06, 0.34), (0.0, 0.34)], (0, 0, 0), m, segs=28)
        tube('bec', [(0.11, 0, 0.05), (0.3, 0, 0.25), (0.4, 0, 0.35)], 0.018, m, taper=0.6)
        lathe('pomme', [(0.0, 0), (0.025, 0), (0.05, 0.03), (0.0, 0.032)], (0.42, 0, 0.36), m, segs=16, rot=(0, 60, 0))
        tube('anse', [(-0.12, 0, 0.1), (-0.2, 0, 0.25), (-0.1, 0, 0.42), (0.05, 0, 0.36)], 0.012, m)

def outils_abri():
    with Asset('Outils_Abri', 'Jardin', wall=True):
        wd = mat('wood_raw', tile=0.4); r = mat('rust_iron', tile=0.3)
        box('planche_murale', (1.6, 0.03, 0.12), (0, -0.015, 1.6), mat('wood_peel_dark', tile=0.6), bevel=0.004)
        for k, kind in enumerate(['rateau', 'binette', 'faux', 'cisaille', 'scie']):
            x = -0.6 + k * 0.3
            cyl(f'clou{k}', 0.005, 0.05, (x, -0.03, 1.6), r, verts=6, rot=(90, 0, 0), origin='center', bevel=0)
            if kind in ('rateau', 'binette'):
                cyl(f'manche{k}', 0.015, 1.3, (x, -0.06, 0.25), wd, verts=8)
                if kind == 'rateau':
                    box('tete_rateau', (0.35, 0.03, 0.03), (x, -0.06, 0.25), r, bevel=0.004)
                    for t in range(10):
                        cyl(f'dent{t}', 0.004, 0.08, (x - 0.16 + t * 0.035, -0.08, 0.17), r, verts=6, bevel=0)
                else:
                    box('lame_binette', (0.14, 0.12, 0.01), (x, -0.1, 0.25), r, bevel=0.002, rot=(60, 0, 0))
            elif kind == 'faux':
                cyl('manche_faux', 0.015, 1.4, (x, -0.06, 0.2), wd, verts=8, rot=(0, 8, 0))
                lame = tube('lame_faux', [(x, -0.07, 1.55), (x + 0.25, -0.08, 1.62), (x + 0.5, -0.08, 1.58), (x + 0.65, -0.07, 1.45)], 0.02, r, taper=0.2)
                lame.scale.y = 0.2
            elif kind == 'cisaille':
                for s in (-1, 1):
                    tube(f'cisaille{s}', [(x, -0.05, 1.55), (x + s * 0.06, -0.05, 1.3), (x + s * 0.08, -0.05, 1.0)], 0.012, wd if s < 0 else r, smooth=False)
            else:
                box('lame_scie2', (0.12, 0.004, 0.5), (x, -0.05, 1.3), r, bevel=0.001)

def sacs_jute():
    with Asset('Sacs_Jute', 'Jardin'):
        j = mat('fabric_dirty', tile=0.3, tint=(0.5, 0.4, 0.25), tint_mix=0.85, stains=2.2)
        random.seed(52)
        for k, (x, y, z, rz) in enumerate([(0, 0, 0.0, 0), (0.55, 0.05, 0.0, 15), (0.25, 0.0, 0.3, -10)]):
            o = box(f'sac{k}', (0.55, 0.38, 0.32), (x, y, z + 0.16), j, bevel=0.12, segs=4, rot=(0, 0, rz))
            subdiv(o, 1); lib._apply_mods(o)
            for v in o.data.vertices: v.co += Vector((random.uniform(-1, 1), random.uniform(-1, 1), random.uniform(-1, 1))) * 0.01
            box(f'etiquette{k}', (0.2, 0.002, 0.1), (x, y - 0.19, z + 0.18), mat('paper', tile=0.1), bevel=0, rot=(0, 0, rz))

def paillasson():
    with Asset('Paillasson', 'Entree'):
        p = plane('paillasson', (0.75, 0.45), (0, 0, 0.012), mat('grass_dry', tile=0.3, tint=(0.4, 0.3, 0.18), tint_mix=0.8), subdiv=16)
        for v in p.data.vertices:  # coin retourné
            if v.co.x > 0.2 and v.co.y < -0.08:
                f = (v.co.x - 0.2) + (-0.08 - v.co.y); v.co.z += f * f * 0.8
        solidify(p, 0.02)

def parapluie():
    with Asset('Parapluie', 'Entree'):
        g = empty('g', (0, 0, 0)); g.rotation_euler = (math.radians(-18), 0, 0)
        cyl('tige', 0.007, 0.9, (0, 0, 0.0), mat('chrome'), verts=6, parent=g)
        tube('poignee', [(0, 0, 0.9), (0, 0, 0.98), (0.04, 0, 1.02), (0.07, 0, 0.98)], 0.012, mat('wood_dark', tile=0.1), parent=g)
        cl = lathe('toile', [(0.0, 0.12), (0.06, 0.2), (0.09, 0.45), (0.05, 0.8), (0.008, 0.85)], (0, 0, 0), mat('fabric_grey', tile=0.2, tint=(0.05, 0.05, 0.05), tint_mix=0.9), segs=8, parent=g, close_top=False, close_bot=False)
        for v in cl.data.vertices:
            a = math.atan2(v.co.y, v.co.x); f = 1 + 0.35 * abs(math.sin(a * 4))
            v.co.x *= f; v.co.y *= f
        solidify(cl, 0.003)

def build_all():
    landau(); bureau_ecolier(); banc_entree(); boite_lettres(); tas_charbon(); arrosoir(); outils_abri(); sacs_jute(); paillasson(); parapluie()

BUILDERS = {k: v for k, v in globals().items() if callable(v) and not k.startswith('_') and k not in ('build_all',)}
