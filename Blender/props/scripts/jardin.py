# -*- coding: utf-8 -*-
"""Jardin et structure : puits, balançoire, tombes, voiture, brouette, épouvantail, niche, portail,
clôture, tas de bois ; portes, fenêtre condamnée, radiateur, poêle en faïence, escabeau."""
import bpy, math, random, os
from mathutils import Vector
from lib import *
import lib
from salon import _cushion, _plane_uv
IMG = os.path.join(lib.TEX, 'images')

def puits():
    with Asset('Puits', 'Jardin'):
        st = mat('stone', tile=1.0)
        # margelle en pierres
        lathe('margelle', [(0.55, 0), (0.75, 0), (0.75, 0.8), (0.72, 0.85), (0.55, 0.85), (0.55, 0.0)], (0, 0, 0), st, segs=32, close_top=False, close_bot=False)
        lathe('fond_noir', [(0, 0.1), (0.56, 0.1), (0, 0.11)], (0, 0, 0), mat_color('vide', (0.0, 0.0, 0.0), 1.0, dust=0, dirt=0), segs=24)
        w = mat('wood_peel_dark', tile=0.8)
        for s in (-1, 1):
            box(f'poteau{s}', (0.12, 0.12, 1.9), (s * 0.68, 0, 0.95), w, bevel=0.01)
        cyl('treuil', 0.06, 1.3, (-0.65, 0, 1.55), w, verts=16, rot=(0, 90, 0))
        tube('manivelle', [(0.7, 0, 1.55), (0.78, 0, 1.55), (0.78, 0, 1.35), (0.86, 0, 1.35)], 0.014, mat('rust_iron'), smooth=False)
        for k in range(8):
            tube(f'corde{k}', [(-0.1 + k * 0.02, 0.06 * math.cos(t), 1.55 + 0.06 * math.sin(t)) for t in [i * 0.8 for i in range(9)]], 0.009, mat('rope', tile=0.2))
        tube('corde_pend', [(0.1, -0.06, 1.55), (0.1, -0.06, 0.9), (0.1, -0.05, 0.5)], 0.009, mat('rope', tile=0.2), smooth=False)
        lathe('seau', [(0, 0), (0.12, 0), (0.15, 0.25), (0.145, 0.25), (0.115, 0.01), (0, 0.01)], (0.1, -0.05, 0.25), mat('rust', tile=0.3), segs=20, close_top=False)
        # toit à deux pans
        for s in (-1, 1):
            box(f'toit{s}', (1.6, 0.6, 0.03), (0, s * 0.25, 2.05), mat('wood_peel_dark', tile=0.8), bevel=0.004, rot=(s * 35, 0, 0))
        box('faitage', (1.6, 0.08, 0.08), (0, 0, 2.2), w, bevel=0.006)

def balancoire():
    with Asset('Balancoire', 'Jardin'):
        r = mat('rust', tile=0.6)
        for s in (-1, 1):
            for t in (-1, 1):
                tube(f'pied{s}{t}', [(s * 1.0, t * 0.6, 0), (s * 0.95, 0, 2.1)], 0.03, r, smooth=False)
        tube('poutre', [(-1.0, 0, 2.1), (1.0, 0, 2.1)], 0.04, r, smooth=False)
        for k, x in enumerate((-0.4, 0.4)):
            g = empty(f'siege{k}', (x, 0, 2.08))
            g.rotation_euler.x = math.radians(8 if k else -4)
            for s in (-1, 1):
                tube(f'chaine{k}{s}', [(s * 0.2, 0, 0), (s * 0.2, 0, -1.65)], 0.005, mat('rust_iron', tile=0.1), smooth=False, parent=g)
            box(f'planche{k}', (0.5, 0.2, 0.03), (0, 0, -1.66), mat('wood_peel_green', tile=0.4), bevel=0.004, parent=g)
        # une chaîne cassée : siège qui pend
        obj('siege1').rotation_euler = (math.radians(8), math.radians(55), 0)

def tombe(name='Tombe_Croix', kind='cross', seed=0):
    random.seed(seed)
    with Asset(name, 'Jardin'):
        if kind == 'cross':
            # croix orthodoxe en bois pourri penchée + tertre
            g = empty('g', (0, 0, 0)); g.rotation_euler = (math.radians(random.uniform(-8, 8)), math.radians(random.uniform(-10, 10)), 0)
            w = mat('wood_peel_dark', tile=0.6)
            box('montant', (0.08, 0.06, 1.5), (0, 0, 0.6), w, bevel=0.006, parent=g)
            box('barre_h', (0.3, 0.05, 0.06), (0, 0, 1.25), w, bevel=0.005, parent=g)
            box('barre', (0.6, 0.05, 0.08), (0, 0, 1.05), w, bevel=0.005, parent=g)
            box('barre_b', (0.4, 0.05, 0.06), (0, 0, 0.55), w, bevel=0.005, rot=(0, -20, 0), parent=g)
            box('plaque', (0.12, 0.01, 0.16), (0, -0.035, 0.85), mat('rust_iron', tile=0.1), bevel=0.003, parent=g)
        else:
            st = mat('stone', tile=0.6)
            g = empty('g', (0, 0, 0)); g.rotation_euler = (math.radians(random.uniform(-5, 9)), math.radians(random.uniform(-6, 6)), 0)
            extrude_shape('stele', [(-0.3, 0), (0.3, 0), (0.3, 0.7)] + [(0.3 * math.cos(math.radians(a)), 0.7 + 0.2 * math.sin(math.radians(a))) for a in range(20, 161, 20)] + [(-0.3, 0.7)],
                          0.12, (0, 0, -0.1), st, rot=(90, 0, 0), parent=g, bevel=0.008)
            cut(obj('stele'), broken_cutter('c', (0.25, 0.3, 0.3), (0.3, 0, 0.8), 0.35, seed))
            # photo émaillée ovale
            cyl('medaillon', 0.06, 0.01, (0, -0.065, 0.55), mat_image('photo_grand_pere', os.path.join(IMG, 'photo_grand_pere.png'), 0.3), verts=24, rot=(90, 0, 0), origin='center', parent=g)
        tertre = sphere('tertre', 0.5, (0, 0.55, -0.08), mat('concrete', tile=1.0, tint=(0.22, 0.18, 0.12), tint_mix=0.9), segs=20, rings=10, scale=(1.0, 1.8, 0.35))
        # petite clôture en fer autour (certaines tombes)
        if seed % 2 == 0:
            fe = mat('rust_iron', tile=0.3)
            pts = [(-0.6, -0.3), (0.6, -0.3), (0.6, 1.5), (-0.6, 1.5)]
            for i, (x, y) in enumerate(pts):
                cyl(f'poteau{i}', 0.015, 0.5, (x, y, 0), fe, verts=8)
                sphere(f'pomme{i}', 0.025, (x, y, 0.52), fe, segs=8, rings=5)
            for i in range(4):
                (x0, y0), (x1, y1) = pts[i], pts[(i + 1) % 4]
                if i == 3: continue  # côté ouvert / tombé
                tube(f'lisse{i}', [(x0, y0, 0.42), (x1, y1, 0.42)], 0.008, fe, smooth=False)
                n = int(math.hypot(x1 - x0, y1 - y0) / 0.12)
                for k in range(1, n):
                    t = k / n
                    cyl(f'barreau{i}{k}', 0.005, 0.45, (x0 + (x1 - x0) * t, y0 + (y1 - y0) * t, 0), fe, verts=6, bevel=0)
        # fleurs fanées, bougie de tombe
        lathe('lampion', [(0, 0), (0.04, 0), (0.045, 0.12), (0, 0.11)], (0.2, -0.25, 0), mat_glass('verre_rouge', (0.7, 0.05, 0.03), 0.1), segs=12, close_top=False)
        for k in range(4):
            tube(f'fleur{k}', [(-0.15 + k * 0.03, -0.2, 0), (-0.2 + k * 0.05, -0.3, 0.05)], 0.004, mat_color('fleur_sechee', (0.25, 0.2, 0.1), 0.9))

def voiture():
    """Berline soviétique générique années 70, abandonnée (rouille, vitres cassées, pneus à plat)."""
    with Asset('Voiture_Abandonnee', 'Jardin'):
        paint = mat('enamel_green', tile=1.0, tint=(0.35, 0.38, 0.32), tint_mix=0.4)
        rust = mat('rust', tile=1.0)
        L, W = 4.1, 1.62
        g = empty('g', (0, 0, 0)); g.rotation_euler = (math.radians(2), math.radians(-1.5), 0)
        body = box('caisse', (W, L, 0.62), (0, 0, 0.62), paint, bevel=0.08, segs=4, parent=g)
        box('capot_av', (W - 0.02, 1.0, 0.1), (0, -L / 2 + 0.55, 0.92), paint, bevel=0.04, segs=3, parent=g)
        box('coffre_ar', (W - 0.02, 0.8, 0.08), (0, L / 2 - 0.45, 0.93), paint, bevel=0.04, segs=3, parent=g)
        hb = box('habitacle', (W - 0.12, 2.0, 0.55), (0, 0.15, 1.18), paint, bevel=0.08, segs=3, parent=g)
        lib._apply_mods(hb)
        for v in hb.data.vertices:  # toit plus étroit et plus court : pare-brise et lunette inclinés
            if v.co.z > 0.05:
                v.co.y *= 0.7; v.co.x *= 0.88
        # vitres (verre sale, une cassée = absente)
        gl = mat_glass('verre_auto', (0.55, 0.6, 0.55), 0.3, dirt=0.9)
        box('pare_brise', (W - 0.25, 0.02, 0.45), (0, -0.86, 1.2), gl, bevel=0.01, rot=(-35, 0, 0), parent=g)
        box('lunette', (W - 0.25, 0.02, 0.42), (0, 1.16, 1.2), gl, bevel=0.01, rot=(35, 0, 0), parent=g)
        for s in (-1, 1):
            box(f'vitre_av{s}', (0.02, 0.8, 0.38), (s * (W / 2 - 0.06), -0.3, 1.2), gl if s > 0 else mat_color('vide', (0.0, 0.0, 0.0), 1.0, dust=0, dirt=0), bevel=0.01, parent=g)
            box(f'vitre_ar{s}', (0.02, 0.75, 0.38), (s * (W / 2 - 0.06), 0.55, 1.2), gl, bevel=0.01, parent=g)
            # roues à plat
            for y in (-L / 2 + 0.75, L / 2 - 0.8):
                t = cyl(f'pneu{s}{y}', 0.32, 0.18, (s * (W / 2 - 0.12), y, 0.26), mat('plastic_black', tile=0.3), verts=24, rot=(0, 90, 0), origin='center', bevel=0.04, parent=g)
                t.scale.z = 1.0
                cyl(f'jante{s}{y}', 0.18, 0.19, (s * (W / 2 - 0.12), y, 0.26), mat('rust_iron', tile=0.2), verts=20, rot=(0, 90, 0), origin='center', parent=g)
            # rouille sur bas de caisse
            box(f'bas_caisse{s}', (0.04, L - 2.5, 0.2), (s * (W / 2 - 0.0), 0, 0.42), rust, bevel=0.02, parent=g)
        # passages de roue
        for s in (-1, 1):
            for y in (-L / 2 + 0.75, L / 2 - 0.8):
                c = cyl(f'arche{s}{y}', 0.37, 0.4, (s * (W / 2), y, 0.3), None, verts=24, rot=(0, 90, 0), origin='center', bevel=0, parent=g)
                cut(body, c)
        # calandre, phares, pare-chocs chromés
        box('calandre', (1.0, 0.04, 0.2), (0, -L / 2 + 0.005, 0.72), mat('chrome'), bevel=0.01, parent=g)
        for s in (-1, 1):
            cyl(f'phare{s}', 0.09, 0.05, (s * 0.62, -L / 2 - 0.01, 0.75), mat('chrome'), verts=20, rot=(90, 0, 0), origin='center', parent=g)
            cyl(f'optique{s}', 0.075, 0.02, (s * 0.62, -L / 2 - 0.035, 0.75), mat_glass('verre_phare', (0.8, 0.8, 0.7), 0.2, dirt=0.8), verts=20, rot=(90, 0, 0), origin='center', parent=g)
        for y in (-L / 2 - 0.02, L / 2 + 0.02):
            box(f'parechoc{y}', (W + 0.04, 0.08, 0.1), (0, y, 0.45), mat('chrome', tile=0.4), bevel=0.03, parent=g)
        # intérieur sombre : sièges
        for y in (-0.25, 0.6):
            _cushion(f'banquette{y}', (W - 0.3, 0.5, 0.15), (0, y, 0.95), mat('leather', tile=0.4), 0.2)
        # herbes et feuilles mortes sur le toit
        for k in range(12):
            sphere(f'feuille{k}', 0.05, (random.uniform(-0.6, 0.6), random.uniform(-0.6, 0.9), 1.46), mat_color('feuille_morte', (0.25, 0.15, 0.05), 0.9), segs=6, rings=4, scale=(1.4, 1, 0.15), parent=g)

def brouette():
    with Asset('Brouette', 'Jardin'):
        r = mat('rust', tile=0.5); w = mat('wood_raw', tile=0.5)
        g = empty('g', (0, 0, 0)); g.rotation_euler.x = math.radians(-6)
        b = lathe('benne', [(0, 0), (0.3, 0), (0.42, 0.3), (0.4, 0.3), (0.28, 0.02), (0, 0.02)], (0, 0, 0.38), r, segs=4, close_top=False, parent=g)
        b.rotation_euler.z = math.radians(45); b.scale = (1.0, 1.5, 1.0)
        cyl('roue', 0.18, 0.06, (0, -0.75, 0.18), mat('plastic_black', tile=0.2), verts=20, rot=(0, 90, 0), origin='center', parent=g)
        for s in (-1, 1):
            tube(f'bras{s}', [(s * 0.12, -0.75, 0.18), (s * 0.25, 0.0, 0.38), (s * 0.3, 0.9, 0.5)], 0.02, w, smooth=False, parent=g)
            tube(f'bequille{s}', [(s * 0.22, 0.25, 0.38), (s * 0.22, 0.3, 0.0)], 0.015, r, smooth=False, parent=g)
        for k in range(6):  # terre / feuilles
            sphere(f'terre{k}', 0.12, (random.uniform(-0.15, 0.15), random.uniform(-0.2, 0.3), 0.58), mat('concrete', tile=0.5, tint=(0.18, 0.13, 0.08), tint_mix=0.9), segs=10, rings=6, scale=(1.2, 1.2, 0.5), parent=g)

def epouvantail():
    with Asset('Epouvantail', 'Jardin'):
        w = mat('wood_raw', tile=0.6)
        box('pieu', (0.06, 0.06, 2.1), (0, 0, 1.05), w, bevel=0.005)
        box('traverse', (1.4, 0.05, 0.05), (0, 0, 1.55), w, bevel=0.005)
        # vieux manteau de grand-père
        c = lathe('manteau', [(0.0, 0.7), (0.25, 0.72), (0.3, 1.0), (0.26, 1.45), (0.18, 1.58), (0.0, 1.6)], (0, 0, 0), mat('fabric_brown', tile=0.4, stains=2.0), segs=20)
        for v in c.data.vertices:
            v.co.y *= 0.6
            a = math.atan2(v.co.y, v.co.x); v.co.z += 0.03 * math.sin(a * 9) * (1.2 - v.co.z)
        for s in (-1, 1):
            tube(f'manche{s}', [(s * 0.2, 0, 1.5), (s * 0.5, 0, 1.55), (s * 0.7, 0, 1.5)], 0.07, mat('fabric_brown', tile=0.3))
            for k in range(5):
                tube(f'paille{s}{k}', [(s * 0.72, 0, 1.5), (s * (0.78 + 0.03 * k), random.uniform(-0.05, 0.05), 1.4 - 0.03 * k)], 0.004, mat_color('paille', (0.45, 0.38, 0.2), 0.9), smooth=False)
        # tête en toile de jute avec bouche cousue
        sphere('tete', 0.15, (0, 0, 1.78), mat('fabric_dirty', tile=0.2, tint=(0.55, 0.45, 0.3), tint_mix=0.7, stains=2.0), segs=16, rings=10, scale=(0.9, 0.85, 1.1))
        for s in (-1, 1):
            cyl(f'oeil{s}', 0.022, 0.01, (s * 0.05, -0.125, 1.82), mat_color('bouton_noir', (0.02, 0.02, 0.02), 0.3), verts=12, rot=(90, 0, 0), origin='center')
        for k in range(7):
            box(f'point{k}', (0.004, 0.005, 0.03), (-0.06 + k * 0.02, -0.13, 1.72), mat_color('fil_rouge', (0.4, 0.03, 0.02), 0.8), bevel=0, rot=(0, 20 if k % 2 else -20, 0))
        lathe('chapeau', [(0, 0), (0.25, 0), (0.24, 0.02), (0.13, 0.03), (0.12, 0.17), (0, 0.18)], (0, 0, 1.9), mat('fabric_grey', tile=0.2, tint=(0.15, 0.13, 0.1), tint_mix=0.8), segs=20, rot=(6, -10, 0))

def niche():
    with Asset('Niche', 'Jardin'):
        w = mat('wood_peel_dark', tile=0.6)
        box('caisse', (0.8, 1.0, 0.7), (0, 0, 0.35), w, bevel=0.006)
        trou = box('trou', (0.4, 0.3, 0.5), (0, -0.5, 0.25), w, bevel=0.05)
        cut(obj('caisse'), trou)
        for s in (-1, 1):
            box(f'toit{s}', (0.6, 1.1, 0.03), (s * 0.23, 0, 0.88), mat('wood_dark', tile=0.6), bevel=0.004, rot=(0, s * 38, 0))
        # chaîne arrachée, gamelle, griffures
        for k in range(6):
            tube(f'maillon{k}', [(0.02 * math.cos(t), 0.012 * math.sin(t), 0) for t in [i * 0.5 for i in range(13)]], 0.004, mat('rust_iron', tile=0.05), closed=True, loc=(0.3 + k * 0.035, -0.6 - k * 0.02, 0.01))
        lathe('gamelle', [(0, 0), (0.1, 0), (0.12, 0.06), (0.11, 0.06), (0.09, 0.005), (0, 0.005)], (-0.3, -0.75, 0), mat('rust', tile=0.2), segs=20)
        for k in range(4):
            box(f'griffure{k}', (0.008, 0.01, 0.3), (-0.25 + k * 0.03, -0.505, 0.4), mat_color('bois_clair', (0.45, 0.35, 0.22), 0.9), bevel=0, rot=(0, 10, 0))

def portail():
    with Asset('Portail', 'Jardin'):
        fe = mat('rust_iron', tile=0.5); st = mat('stone', tile=0.8)
        for s in (-1, 1):
            box(f'pilier{s}', (0.4, 0.4, 1.9), (s * 1.8, 0, 0.95), st, bevel=0.01)
            box(f'chapeau{s}', (0.48, 0.48, 0.08), (s * 1.8, 0, 1.94), st, bevel=0.01)
            pv = empty(f'porte{0 if s < 0 else 1}', (s * 1.6, 0, 0))
            pv.rotation_euler.z = math.radians(-s * (20 if s < 0 else 65))
            d = -s
            tube(f'cadre{s}', [(0, 0, 0.1), (d * 1.58, 0, 0.1), (d * 1.58, 0, 1.6), (0, 0, 1.75), (0, 0, 0.1)], 0.02, fe, smooth=False, parent=pv)
            for k in range(1, 13):
                x = d * 1.58 * k / 13
                top = 1.6 + 0.15 * (1 - k / 13)
                tube(f'barreau{s}{k}', [(x, 0, 0.1), (x, 0, top + 0.08)], 0.009, fe, smooth=False, parent=pv)
                cyl(f'pique{s}{k}', 0.016, 0.06, (x, 0, top + 0.08), fe, verts=4, r2=0.001, parent=pv)
            tube(f'volute{s}', [(d * (0.3 + 0.1 * math.cos(t)), 0, 0.9 + 0.1 * math.sin(t)) for t in [i * 0.5 for i in range(14)]], 0.008, fe, parent=pv)
        # cadenas et chaîne cassée pendante
        tube('chaine', [(1.0, -0.02, 0.9), (1.05, -0.03, 0.7), (1.1, -0.02, 0.55)], 0.008, fe)

def cloture(name='Cloture_Bois', L=3.0):
    with Asset(name, 'Jardin'):
        w = mat('wood_peel_dark', tile=0.8)
        random.seed(5)
        for k in range(int(L / 0.14)):
            x = -L / 2 + k * 0.14
            if random.random() < 0.08: continue  # planche manquante
            h = random.uniform(1.0, 1.25)
            p = box(f'planche{k}', (0.1, 0.025, h), (x, 0, h / 2), w, bevel=0.003)
            p.rotation_euler.y = math.radians(random.uniform(-4, 4))
            cyl(f'pointe{k}', 0.07, 0.06, (x, 0, h), w, verts=4, r2=0.001, rot=(0, 0, 45))
        for z in (0.3, 0.85):
            box(f'traverse{z}', (L, 0.04, 0.08), (0, 0.03, z), w, bevel=0.005)
        for x in (-L / 2, 0, L / 2):
            box(f'poteau{x}', (0.1, 0.1, 1.3), (x, 0.08, 0.65), w, bevel=0.008)

def grillage(L=3.0):
    with Asset('Grillage', 'Jardin'):
        fe = mat('rust_iron', tile=0.3)
        for x in (-L / 2, 0, L / 2):
            cyl(f'poteau{x}', 0.03, 1.6, (x, 0, 0), fe, verts=10, rot=(random.uniform(-4, 4), random.uniform(-4, 4), 0))
        # maillage losange
        n = int(L / 0.08)
        for k in range(n + 1):
            x = -L / 2 + k * 0.08
            da = min(1.4, L / 2 - x); db = min(1.4, x + L / 2)
            if da > 0.02: tube(f'fil_a{k}', [(x, 0, 0.05), (x + da, 0, 0.05 + da)], 0.0018, fe, smooth=False)
            if db > 0.02: tube(f'fil_b{k}', [(x, 0, 0.05), (x - db, 0, 0.05 + db)], 0.0018, fe, smooth=False)
        for o in list(bpy.data.objects):
            pass
        tube('fil_haut', [(-L / 2, 0, 1.45), (L / 2, 0, 1.5)], 0.003, fe, smooth=False)

def tas_bois():
    with Asset('Tas_Bois', 'Jardin'):
        w = mat('wood_antique', tile=0.4)
        random.seed(6)
        for r in range(4):
            for k in range(6 - r):
                x = -0.5 + k * 0.2 + r * 0.1
                cyl(f'buche{r}{k}', random.uniform(0.07, 0.1), 0.9, (x, -0.45, 0.09 + r * 0.16), w, verts=10, rot=(90, 0, random.uniform(-4, 4)), bevel=0.01)
        # billot + hache plantée
        cyl('billot', 0.25, 0.45, (1.0, 0, 0), w, verts=20, bevel=0.02)
        g = empty('hache', (1.0, 0.05, 0.45)); g.rotation_euler = (math.radians(-35), 0, math.radians(20))
        cyl('manche', 0.018, 0.75, (0, 0, 0), mat('wood_raw', tile=0.2), verts=8, parent=g)
        extrude_shape('fer', [(0, -0.03), (0.16, -0.06), (0.17, 0.05), (0.0, 0.03)], 0.025, (0, 0, -0.02), mat('rust_iron', tile=0.1), rot=(90, 0, 0), parent=g, bevel=0.002)

# ------------------------------------------------------------ structure
def porte_interieure(name='Porte_Interieure', W=0.82, H=2.02, paint=True):
    """Porte intérieure à panneaux (pivot charnière gauche) + chambranle."""
    with Asset(name, 'Structure'):
        w = mat('wood_peel_green' if paint else 'wood_dark', tile=1.0)
        for s in (-1, 1):
            box(f'montant{s}', (0.08, 0.14, H + 0.06), (s * (W / 2 + 0.04), 0, (H + 0.06) / 2), w, bevel=0.006)
        box('linteau', (W + 0.16, 0.14, 0.08), (0, 0, H + 0.1), w, bevel=0.006)
        pv = empty('porte', (-W / 2, 0, 0))
        T = 0.04
        box('cadre_g', (0.12, T, H), (0.06, 0, H / 2), w, bevel=0.004, parent=pv)
        box('cadre_d', (0.12, T, H), (W - 0.06, 0, H / 2), w, bevel=0.004, parent=pv)
        for z in (0.06, H / 2, H - 0.06):
            box(f'traverse{z}', (W - 0.24, T, 0.12 if z != H / 2 else 0.16), (W / 2, 0, z), w, bevel=0.004, parent=pv)
        for z0, z1 in ((0.12, H / 2 - 0.08), (H / 2 + 0.08, H - 0.12)):
            box(f'panneau{z0}', (W - 0.24, T - 0.016, z1 - z0), (W / 2, 0, (z0 + z1) / 2), w, bevel=0.002, parent=pv)
            box(f'moulure{z0}', (W - 0.3, T - 0.008, z1 - z0 - 0.06), (W / 2, 0, (z0 + z1) / 2), w, bevel=0.01, parent=pv)
        b = mat('brass')
        for y in (-1, 1):
            box(f'plaque{y}', (0.05, 0.006, 0.2), (W - 0.08, y * (T / 2 + 0.003), 1.0), b, bevel=0.002, parent=pv)
            tube(f'poignee{y}', [(W - 0.08, y * 0.02, 1.05), (W - 0.08, y * 0.06, 1.05), (W - 0.2, y * 0.06, 1.05)], 0.009, b, smooth=False, parent=pv)
        cyl('serrure', 0.006, 0.05, (W - 0.08, 0, 0.97), mat_color('noir', (0.01, 0.01, 0.01), 0.9), verts=8, rot=(90, 0, 0), origin='center', parent=pv)
        for z in (0.25, H - 0.25):
            cyl(f'gond{z}', 0.012, 0.1, (0.0, 0, z), b, verts=10, parent=pv)
        # griffures profondes sur la porte
        for k in range(4):
            box(f'griffure{k}', (0.008, 0.01, 0.5), (0.3 + k * 0.04, -T / 2, 1.3), mat_color('bois_clair', (0.45, 0.35, 0.22), 0.9), bevel=0, rot=(0, 8, 0), parent=pv)

def fenetre_condamnee(W=1.0, H=1.3):
    with Asset('Fenetre_Condamnee', 'Structure', wall=True):
        w = mat('wood_peel_dark', tile=0.8)
        z0 = 0.9
        for s in (-1, 1):
            box(f'montant{s}', (0.08, 0.12, H), (s * (W / 2 - 0.04), 0, z0 + H / 2), w, bevel=0.006)
        box('appui', (W + 0.1, 0.2, 0.05), (0, -0.04, z0 - 0.02), w, bevel=0.008)
        box('linteau', (W, 0.12, 0.08), (0, 0, z0 + H - 0.04), w, bevel=0.006)
        box('meneau', (0.05, 0.08, H), (0, 0, z0 + H / 2), w, bevel=0.004)
        box('petit_bois', (W, 0.06, 0.04), (0, 0, z0 + H * 0.6), w, bevel=0.004)
        gl = mat_glass('verre_sale', (0.6, 0.65, 0.6), 0.3, dirt=0.9)
        box('vitre_g', (W / 2 - 0.08, 0.006, H - 0.1), (-W / 4, 0.0, z0 + H / 2), gl, bevel=0)
        # vitre droite cassée : éclats restants
        for k in range(4):
            extrude_shape(f'eclat{k}', [(0, 0), (0.15 + 0.05 * k, 0), (0.05, 0.2 + 0.05 * k)], 0.006, (0.06 + (k % 2) * 0.25, 0, z0 + 0.06 + (k // 2) * (H - 0.4)), gl, rot=(90, 0, 0 if k < 2 else 180), bevel=0)
        # planches clouées en travers
        random.seed(12)
        for k in range(4):
            p = box(f'planche{k}', (W + 0.3, 0.025, 0.16), (0, -0.08, z0 + 0.2 + k * 0.3), mat('wood_raw', tile=0.6, stains=1.8), bevel=0.004, rot=(0, random.uniform(-14, 14), 0))
            for s in (-1, 1):
                sphere(f'clou{k}{s}', 0.008, (s * (W / 2 + 0.05), -0.095, z0 + 0.2 + k * 0.3), mat('rust_iron', tile=0.05), segs=6, rings=4)
        # rideau en lambeaux
        for k in range(3):
            c = plane(f'rideau{k}', (0.25, 1.1 - 0.2 * k), (-W / 2 + 0.1 + k * 0.2, -0.12, z0 + H - 0.55 + 0.1 * k), mat('floral_pale', tile=0.4, stains=2.0), rot=(90, 0, random.uniform(-8, 8)), subdiv=10)
            for v in c.data.vertices: v.co.z += 0.03 * math.sin(v.co.x * 25 + k)
            solidify(c, 0.003)

def radiateur():
    with Asset('Radiateur', 'Structure', wall=True):
        fe = mat('enamel_white', tile=0.4, tint=(0.75, 0.72, 0.62), tint_mix=0.5)
        for k in range(12):
            box(f'element{k}', (0.06, 0.16, 0.65), (-0.36 + k * 0.065, -0.1, 0.45), fe, bevel=0.025, segs=3)
        for z in (0.18, 0.72):
            tube(f'collecteur{z}', [(-0.4, -0.1, z), (0.4, -0.1, z)], 0.025, fe, smooth=False)
        for s in (-1, 1):
            box(f'pied{s}', (0.06, 0.16, 0.12), (s * 0.33, -0.1, 0.06), fe, bevel=0.01)
        tube('tuyau', [(0.42, -0.1, 0.18), (0.5, -0.1, 0.18), (0.5, -0.05, 0.0)], 0.015, mat('rust', tile=0.2), smooth=False)
        cyl('robinet', 0.03, 0.04, (-0.42, -0.1, 0.72), mat('brass'), verts=12, rot=(0, 90, 0), origin='center')

def poele_faience():
    """Grand poêle en faïence d'angle (pétchka), carreaux fêlés."""
    with Asset('Poele_Faience', 'Structure'):
        t = mat('tiles_beige', tile=0.6)
        box('corps', (1.0, 0.8, 2.1), (0, 0, 1.05), t, bevel=0.01)
        box('corniche', (1.08, 0.88, 0.12), (0, 0, 2.16), mat('enamel_cream', tile=0.4), bevel=0.02)
        box('socle', (1.06, 0.86, 0.12), (0, 0, 0.06), mat('enamel_cream', tile=0.4), bevel=0.02)
        fe = mat('iron', tile=0.3)
        pv = empty('porte_foyer', (-0.17, -0.41, 0.5))
        box('porte_m', (0.34, 0.025, 0.28), (0.17, -0.012, 0), fe, bevel=0.006, parent=pv)
        sphere('bouton', 0.015, (0.3, -0.03, 0), mat('brass'), segs=8, rings=5, parent=pv)
        box('foyer_noir', (0.3, 0.01, 0.24), (0, -0.403, 0.5), mat_color('suie', (0.01, 0.01, 0.01), 1.0, dust=0, dirt=0), bevel=0)
        box('porte_haut', (0.3, 0.025, 0.2), (0, -0.412, 1.4), fe, bevel=0.006)
        for z in (0.95, 1.75):
            box(f'frise{z}', (1.02, 0.82, 0.06), (0, 0, z), mat('enamel_green', tile=0.4), bevel=0.008)
        # suie autour de la porte, tas de bûches
        for k in range(4):
            cyl(f'buche{k}', 0.06, 0.4, (0.6 + (k % 2) * 0.13, -0.3, 0.06 + (k // 2) * 0.11), mat('wood_antique', tile=0.3), verts=10, rot=(90, 0, 0), origin='center')
        cyl('tisonnier', 0.008, 0.8, (-0.55, -0.35, 0.02), fe, verts=6, rot=(-15, 10, 0))

def escabeau():
    with Asset('Escabeau', 'Structure'):
        w = mat('wood_peel_green', tile=0.4)
        for s in (-1, 1):
            box(f'montant_av{s}', (0.04, 0.03, 1.5), (s * 0.22, -0.3, 0.73), w, bevel=0.004, rot=(-12, 0, 0))
            box(f'montant_ar{s}', (0.04, 0.03, 1.5), (s * 0.22, 0.3, 0.73), w, bevel=0.004, rot=(12, 0, 0))
        for k in range(5):
            z = 0.25 + k * 0.28
            box(f'marche{k}', (0.48, 0.12, 0.025), (0, -0.3 + k * 0.06 + 0.04, z), w, bevel=0.004)
        box('plateau', (0.4, 0.2, 0.03), (0, 0, 1.48), w, bevel=0.005)

def build_all():
    puits(); balancoire(); tombe('Tombe_Croix', 'cross', 0); tombe('Tombe_Croix_2', 'cross', 3); tombe('Tombe_Stele', 'stele', 2)
    voiture(); brouette(); epouvantail(); niche(); portail(); cloture(); grillage(); tas_bois()
    porte_interieure(); porte_interieure('Porte_Bois_Sombre', paint=False); fenetre_condamnee(); radiateur(); poele_faience(); escabeau()

BUILDERS = {k: v for k, v in globals().items() if callable(v) and not k.startswith('_') and k not in ('build_all',)}
