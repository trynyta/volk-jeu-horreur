# -*- coding: utf-8 -*-
"""Jardin (suite) : serre, potager, rochers, arbres morts, haie, souche."""
import bpy, math, random, os
from mathutils import Vector
from lib import *
import lib

def serre():
    """Petite serre en bois aux vitres cassées, plantes mortes."""
    with Asset('Serre', 'Jardin'):
        w = mat('wood_peel_green', tile=0.8); gl = mat_glass('verre_serre', (0.6, 0.66, 0.6), 0.3, dirt=0.8)
        L, W, H = 3.0, 2.0, 1.8
        for x in [-L / 2 + i * L / 4 for i in range(5)]:
            for s_ in (-1, 1):
                box(f'poteau{x:.2f}{s_}', (0.06, 0.06, H), (x, s_ * W / 2, H / 2), w, bevel=0.005)
                box(f'chevron{x:.2f}{s_}', (0.05, W / 2 * 1.15, 0.05), (x, s_ * W / 4, H + 0.3), w, bevel=0.004, rot=(s_ * -31, 0, 0))
        for s_ in (-1, 1):
            box(f'sabliere{s_}', (L, 0.06, 0.06), (0, s_ * W / 2, H), w, bevel=0.005)
            box(f'muret{s_}', (L, 0.12, 0.4), (0, s_ * W / 2, 0.2), mat('stone', tile=0.8), bevel=0.01)
        box('faitage', (L, 0.06, 0.06), (0, 0, H + 0.6), w, bevel=0.005)
        random.seed(41)
        for i in range(4):
            x = -L / 2 + L / 8 + i * L / 4
            for s_ in (-1, 1):
                if random.random() > 0.35:
                    box(f'vitre{i}{s_}', (L / 4 - 0.08, 0.005, H - 0.45), (x, s_ * W / 2, 0.4 + (H - 0.4) / 2), gl, bevel=0)
                if random.random() > 0.4:
                    box(f'toit{i}{s_}', (L / 4 - 0.08, W / 2 * 1.1, 0.005), (x, s_ * W / 4, H + 0.31), gl, bevel=0, rot=(s_ * -31, 0, 0))
        for k in range(10):
            extrude_shape(f'eclat{k}', [(0, 0), (random.uniform(0.05, 0.15), 0), (random.uniform(0, 0.1), random.uniform(0.05, 0.15))], 0.004,
                          (random.uniform(-1.3, 1.3), random.uniform(-0.8, 0.8), 0.002), gl, rot=(0, 0, random.uniform(0, 180)), bevel=0)
        box('table', (2.0, 0.5, 0.04), (0, 0.6, 0.8), mat('wood_raw', tile=0.6), bevel=0.004)
        for x in (-0.9, 0.9):
            for y in (0.4, 0.8):
                box(f'pied{x}{y}', (0.05, 0.05, 0.8), (x, y, 0.4), mat('wood_raw', tile=0.4), bevel=0.003)
        for k in range(5):
            lathe(f'pot{k}', [(0, 0), (0.06, 0), (0.08, 0.13), (0.085, 0.14), (0, 0.13)], (-0.8 + k * 0.4, 0.6, 0.82),
                  mat('concrete', tile=0.3, tint=(0.45, 0.25, 0.15), tint_mix=0.8), segs=16)
            for t in range(3):
                tube(f'tige{k}{t}', [(-0.8 + k * 0.4, 0.6, 0.95), (-0.8 + k * 0.4 + random.uniform(-0.08, 0.08), 0.6 + random.uniform(-0.08, 0.08), 1.1 + random.uniform(0, 0.15))],
                     0.003, mat_color('tige_seche', (0.2, 0.15, 0.08), 0.9), smooth=False)

def potager():
    with Asset('Potager', 'Jardin'):
        w = mat('wood_peel_dark', tile=0.8)
        L, W = 2.4, 1.0
        for s_ in (-1, 1):
            box(f'planche_l{s_}', (L, 0.04, 0.3), (0, s_ * W / 2, 0.15), w, bevel=0.004)
            box(f'planche_c{s_}', (0.04, W, 0.3), (s_ * L / 2, 0, 0.15), w, bevel=0.004)
        t = plane('terre', (L - 0.04, W - 0.04), (0, 0, 0.24), mat('soil'), subdiv=20)
        random.seed(42)
        for v in t.data.vertices: v.co.z += random.uniform(-0.02, 0.03) + 0.03 * math.sin(v.co.y * 12)
        solidify(t, 0.02)
        for k in range(8):
            x = -L / 2 + 0.25 + k * 0.28
            c = sphere(f'chou{k}', 0.1, (x, 0.2 if k % 2 else -0.2, 0.3), mat('hedge', tile=0.2, tint=(0.25, 0.22, 0.1), tint_mix=0.7, stains=2.5), segs=12, rings=8, scale=(1, 1, 0.7))
            for v in c.data.vertices: v.co *= 1 + random.uniform(-0.15, 0.15)
        for k in range(6):
            cyl(f'tuteur{k}', 0.01, 0.9, (-1.0 + k * 0.4, 0.35, 0.25), mat('wood_raw', tile=0.2), verts=6, rot=(random.uniform(-12, 12), random.uniform(-12, 12), 0))
        tube('ficelle', [(-1.0, 0.35, 1.05), (1.0, 0.35, 0.95)], 0.002, mat('rope', tile=0.02), smooth=False)

def rochers():
    with Asset('Rochers', 'Jardin'):
        random.seed(43)
        for k, (x, y, r) in enumerate([(0, 0, 0.5), (0.7, 0.2, 0.3), (-0.5, 0.4, 0.25), (0.3, -0.5, 0.18)]):
            o = sphere(f'rocher{k}', r, (x, y, r * 0.35), mat('rock_moss'), segs=16, rings=10, scale=(1.2, 1.0, 0.75))
            for v in o.data.vertices:
                v.co *= 1 + 0.18 * math.sin(v.co.x * 9 + k) * math.cos(v.co.y * 7) + random.uniform(-0.04, 0.04)
            subdiv(o, 1)

def _branche(name, pts, r, m):
    """Branche effilée (rayon décroissant vers la pointe)."""
    return tube(name, pts, r, m, res=8, taper=0.35)

def arbre_mort(name='Arbre_Mort', H=5.0, seed=44):
    """Arbre mort tordu aux branches nues."""
    random.seed(seed)
    with Asset(name, 'Jardin'):
        bk = mat('bark', tile=1.0)
        def branch(p, d, L, r, depth, idx):
            pts = [tuple(p)]; q = Vector(p); dd = Vector(d).normalized()
            for i in range(4):
                dd = (dd + Vector((random.uniform(-0.35, 0.35), random.uniform(-0.35, 0.35), random.uniform(-0.1, 0.25)))).normalized()
                q = q + dd * (L / 4); pts.append(tuple(q))
            _branche(f'b{idx}', pts, r, bk)
            if depth > 0:
                for k in range(random.randint(2, 3)):
                    i = random.randint(2, 4)
                    a = random.uniform(0, 2 * math.pi)
                    nd = (dd + Vector((math.cos(a), math.sin(a), 0.2)) * 0.9).normalized()
                    branch(pts[i], nd, L * 0.6, r * 0.55, depth - 1, f'{idx}{k}')
        branch((0, 0, 0), (0.05, 0, 1), H * 0.55, 0.18, 3, '0')
        for k in range(5):
            a = k * 2 * math.pi / 5 + random.uniform(-0.3, 0.3)
            _branche(f'racine{k}', [(0, 0, 0.3), (0.4 * math.cos(a), 0.4 * math.sin(a), 0.05), (0.8 * math.cos(a), 0.8 * math.sin(a), -0.05)], 0.09, bk)

def haie(L=3.0):
    with Asset('Haie', 'Jardin'):
        random.seed(45)
        hm = mat('hedge', tile=0.8)
        for k in range(int(L / 0.45)):
            x = -L / 2 + 0.22 + k * 0.45
            o = sphere(f'touffe{k}', 0.55, (x, random.uniform(-0.08, 0.08), 0.75 + random.uniform(-0.1, 0.15)), hm, segs=16, rings=10, scale=(0.75, 0.6, 1.25))
            for v in o.data.vertices: v.co *= 1 + random.uniform(-0.12, 0.12)
        for k in range(4):
            tube(f'branche{k}', [(-L / 2 + k * 0.8, 0, 1.3), (-L / 2 + k * 0.8 + 0.1, -0.3, 1.7), (-L / 2 + k * 0.8 + 0.2, -0.35, 1.95)], 0.012, mat('bark', tile=0.3))

def souche():
    with Asset('Souche', 'Jardin'):
        bk = mat('bark', tile=0.8)
        o = lathe('souche', [(0, 0), (0.45, 0), (0.42, 0.08), (0.33, 0.2), (0.3, 0.5), (0.0, 0.5)], (0, 0, 0), bk, segs=20)
        random.seed(46)
        for v in o.data.vertices:
            if v.co.z > 0.4: v.co.z += random.uniform(-0.08, 0.05)
            v.co.x *= 1 + random.uniform(-0.06, 0.06)
        cyl('coeur', 0.29, 0.01, (0, 0, 0.49), mat('wood_antique', tile=0.3), verts=20, bevel=0)
        sphere('mousse', 0.2, (0.2, -0.1, 0.1), mat('moss'), segs=12, rings=8, scale=(1.3, 1, 0.4))

def build_all():
    serre(); potager(); rochers(); arbre_mort(); arbre_mort('Arbre_Mort_2', 4.0, 77); haie(); souche()

BUILDERS = {k: v for k, v in globals().items() if callable(v) and not k.startswith('_') and k not in ('build_all',)}
