# -*- coding: utf-8 -*-
"""Petits objets à disperser et habillage des pièces (toiles d'araignée, gravats, papier peint arraché...)."""
import bpy, math, random, os
from mathutils import Vector
from lib import *
import lib
from salon import _cushion, _plane_uv
IMG = os.path.join(lib.TEX, 'images')

def assiette_geo(name, loc, m=None, rot=(0, 0, 0)):
    return lathe(name, [(0, 0), (0.1, 0), (0.12, 0.014), (0.115, 0.016), (0.09, 0.005), (0, 0.005)], loc, m or mat('porcelain', tile=0.2), segs=28, rot=rot)

def pile_assiettes():
    with Asset('Pile_Assiettes', 'Petits'):
        for k in range(7):
            assiette_geo(f'assiette{k}', (random.uniform(-0.004, 0.004), random.uniform(-0.004, 0.004), k * 0.011))
        assiette_geo('assiette_cassee', (0.25, 0.05, 0.0))
        cut(obj('assiette_cassee'), broken_cutter('c', (0.14, 0.14, 0.08), (0.32, 0.1, 0), 0.3, 2))
        for k in range(4):
            extrude_shape(f'tesson{k}', [(0, 0), (0.04, 0.005), (0.015, 0.03)], 0.005, (0.35 + random.uniform(-0.08, 0.08), -0.05 + random.uniform(-0.08, 0.08), 0.0025), mat('porcelain', tile=0.2), rot=(0, 0, random.uniform(0, 180)), bevel=0.001)

def vaisselle_set():
    with Asset('Theiere_Tasses', 'Petits'):
        por = mat('porcelain', tile=0.15, tint=(0.85, 0.8, 0.7), tint_mix=0.5)
        lathe('theiere', [(0, 0), (0.06, 0), (0.08, 0.04), (0.08, 0.08), (0.05, 0.12), (0.03, 0.125), (0.035, 0.14), (0.0, 0.15)], (0, 0, 0), por, segs=28)
        tube('bec', [(0.07, 0, 0.05), (0.11, 0, 0.09), (0.13, 0, 0.12)], 0.01, por)
        tube('anse', [(-0.07, 0, 0.1), (-0.11, 0, 0.09), (-0.11, 0, 0.04), (-0.075, 0, 0.03)], 0.008, por)
        for k in range(3):
            x, y = 0.2 + k * 0.1, -0.05 + (k % 2) * 0.1
            assiette_geo(f'soucoupe{k}', (x, y, 0), por).scale = (0.6, 0.6, 0.8)
            lathe(f'tasse{k}', [(0, 0), (0.025, 0), (0.035, 0.055), (0.033, 0.057), (0.024, 0.006), (0, 0.006)], (x, y, 0.007), por, segs=20, close_top=False)
            lathe(f'the{k}', [(0, 0.03), (0.029, 0.03), (0, 0.031)], (x, y, 0.007), mat_color('the_croupi', (0.08, 0.04, 0.01), 0.05, dust=0, dirt=0.2), segs=12)

def couverts():
    with Asset('Couverts', 'Petits'):
        c = mat('chrome')
        for k in range(4):
            g = empty(f'c{k}', (k * 0.03 - 0.05, 0, 0.004)); g.rotation_euler.z = math.radians(random.uniform(-10, 10))
            cyl(f'manche{k}', 0.004, 0.11, (0, -0.05, 0), c, verts=6, rot=(-90, 0, 0), parent=g, bevel=0)
            if k % 2:
                for t in range(3): box(f'dent{k}{t}', (0.002, 0.04, 0.002), (-0.006 + t * 0.006, 0.08, 0), c, bevel=0, parent=g)
            else:
                sphere(f'cuillere{k}', 0.018, (0, 0.08, 0.0), c, segs=10, rings=6, scale=(0.8, 1.4, 0.25), parent=g)

def pile_livres():
    with Asset('Pile_Livres', 'Petits'):
        cols = [(0.3, 0.08, 0.06), (0.12, 0.18, 0.1), (0.15, 0.12, 0.22), (0.35, 0.25, 0.12), (0.08, 0.08, 0.08)]
        z = 0
        for k in range(6):
            t = random.uniform(0.025, 0.05); w = random.uniform(0.15, 0.2); d = random.uniform(0.21, 0.27)
            box(f'livre{k}', (w, d, t), (random.uniform(-0.01, 0.01), random.uniform(-0.01, 0.01), z + t / 2), mat('leather', tile=0.2, tint=cols[k % 5], tint_mix=0.7), bevel=0.004, rot=(0, 0, random.uniform(-12, 12)))
            box(f'pages{k}', (w - 0.01, d - 0.012, t - 0.006), (random.uniform(-0.002, 0.002) + 0.006, 0, z + t / 2), mat('paper', tile=0.1), bevel=0.001, rot=(0, 0, 0))
            z += t
        # livre ouvert à côté
        for s in (-1, 1):
            box(f'ouvert{s}', (0.15, 0.22, 0.012), (0.3 + s * 0.076, 0.05, 0.006), mat('paper', tile=0.2), bevel=0.003, rot=(0, -s * 4, 0))

def journaux():
    with Asset('Journaux', 'Petits'):
        for k in range(8):
            box(f'journal{k}', (0.3, 0.42, 0.006), (random.uniform(-0.03, 0.03), random.uniform(-0.03, 0.03), 0.003 + k * 0.006), mat('paper', tile=0.3, tint=(0.75, 0.68, 0.5), tint_mix=0.5), bevel=0.001, rot=(0, 0, random.uniform(-8, 8)))
        tube('ficelle', [(-0.16, 0, 0.05), (0.16, 0, 0.05)], 0.002, mat('rope', tile=0.02), smooth=False)
        for k in range(3):
            p = plane(f'feuille{k}', (0.3, 0.42), (0.4 + k * 0.15, -0.2 + k * 0.2, 0.003), mat('paper', tile=0.3, tint=(0.75, 0.68, 0.5), tint_mix=0.5), rot=(0, 0, random.uniform(0, 90)), subdiv=6)
            for v in p.data.vertices: v.co.z += random.uniform(0, 0.02) * (abs(v.co.x) + abs(v.co.y))

def gravats():
    with Asset('Gravats', 'Habillage'):
        pl = mat('plaster', tile=0.5)
        random.seed(31)
        for k in range(25):
            s = random.uniform(0.02, 0.09)
            o = sphere(f'morceau{k}', s, (random.gauss(0, 0.3), random.gauss(0, 0.25), s * 0.3), pl, segs=6, rings=4, scale=(1.4, 1, 0.4))
            for v in o.data.vertices: v.co *= 1 + random.uniform(-0.3, 0.3)
            o.rotation_euler.z = random.uniform(0, 6)
        for k in range(4):
            box(f'latte{k}', (random.uniform(0.3, 0.7), 0.03, 0.01), (random.gauss(0, 0.3), random.gauss(0, 0.2), 0.008 + k * 0.01), mat('wood_raw', tile=0.4), bevel=0.002, rot=(0, random.uniform(-6, 6), random.uniform(0, 180)))
        # poussière/plâtre en tas
        sphere('tas', 0.25, (0, 0, -0.02), mat('plaster', tile=0.5, tint=(0.55, 0.52, 0.48), tint_mix=0.6), segs=20, rings=10, scale=(1.3, 1, 0.18))

def papier_peint_arrache():
    """Lambeaux de papier peint qui se décollent du mur (à plaquer sur les murs)."""
    with Asset('Papier_Peint_Lambeaux', 'Habillage', wall=True):
        random.seed(32)
        for k in range(5):
            w = random.uniform(0.25, 0.5); h = random.uniform(0.5, 1.2)
            p = plane(f'lambeau{k}', (w, h), (-0.8 + k * 0.4, -0.005, 2.2 - h / 2 - random.uniform(0, 0.3)), mat('wallpaper', tile=1.0), rot=(90, 0, 0), subdiv=12)
            # le bas se recourbe vers l'avant
            for v in p.data.vertices:
                t = max(0.0, (-v.co.y) / (h / 2))  # 0 en haut, 1 en bas
                v.co.z -= (t ** 2) * 0.25 * random.uniform(0.8, 1.2)
                v.co.y += (t ** 2) * 0.1
                v.co.x += 0.02 * math.sin(v.co.y * 10 + k)
            solidify(p, 0.001)
        # revers clair (dos du papier) : petits morceaux tombés
        for k in range(6):
            p = plane(f'morceau_sol{k}', (0.12, 0.09), (random.uniform(-0.9, 0.9), -0.3 - random.uniform(0, 0.4), -2.2 + 2.2 + 0.002 - 2.2 + 2.2), mat('wallpaper', tile=1.0), rot=(0, 0, random.uniform(0, 180)), subdiv=3)
            p.location.z = 0.002
            for v in p.data.vertices: v.co.z += random.uniform(0, 0.02)

def toile_araignee():
    """Toile d'araignée d'angle (fils fins)."""
    with Asset('Toile_Araignee', 'Habillage', wall=True):
        m = mat_color('soie', (0.75, 0.75, 0.72), 0.6, dust=0.8, dirt=0.0, edge=0)
        c = Vector((0, 0, 2.4))
        n = 9
        ends = []
        for k in range(n):
            a = math.radians(-90 + k * (90 / (n - 1)))
            L = random.uniform(0.5, 0.75)
            e = Vector((math.cos(a) * L * 0.0 + (-0.0), 0, 0)) + Vector((L * math.cos(a + math.pi), -0.002, 2.4 + L * math.sin(a)))
            ends.append(e)
            tube(f'rayon{k}', [tuple(c), tuple(c + (e - c) * 0.5 + Vector((0, -0.01, -0.02))), tuple(e)], 0.0008, m, res=4)
        for ring in range(1, 9):
            t = ring / 9
            pts = [tuple(c + (e - c) * t + Vector((0, -0.005, -0.015 * math.sin(t * 3)))) for e in ends]
            tube(f'spirale{ring}', pts, 0.0006, m, smooth=False, res=4)
        # filaments pendants
        for k in range(4):
            p = c + (ends[k * 2] - c) * random.uniform(0.3, 0.8)
            tube(f'pendant{k}', [tuple(p), tuple(p + Vector((0.01, -0.01, -random.uniform(0.1, 0.3))))], 0.0007, m, smooth=False, res=4)

def rats():
    with Asset('Rat_Mort', 'Habillage'):
        fur = mat('wool', tile=0.03, tint=(0.12, 0.1, 0.09), tint_mix=1.0, stains=2.0)
        g = empty('g', (0, 0, 0.025)); g.rotation_euler = (math.radians(170), 0, math.radians(20))  # sur le dos
        sphere('corps', 0.04, (0, 0, 0), fur, segs=14, rings=8, scale=(0.8, 1.7, 0.7), parent=g)
        sphere('tete', 0.025, (0, -0.075, 0.0), fur, segs=12, rings=8, scale=(0.8, 1.5, 0.7), parent=g)
        tube('queue', [(0, 0.06, 0), (0.02, 0.12, 0.0), (0.06, 0.16, 0.0), (0.1, 0.17, 0.0)], 0.004, mat_color('queue_rat', (0.35, 0.22, 0.2), 0.6), parent=g)
        for sx in (-1, 1):
            for sy in (-0.03, 0.04):
                cyl(f'patte{sx}{sy}', 0.004, 0.03, (sx * 0.025, sy, -0.02), mat_color('queue_rat', (0.35, 0.22, 0.2), 0.6), verts=6, rot=(0, 180 + sx * 20, 0), parent=g, bevel=0)
        # tapette à rats
        box('tapette', (0.08, 0.17, 0.01), (0.2, 0.05, 0.005), mat('wood_raw', tile=0.1), bevel=0.002)
        tube('ressort', [(0.16, 0.0, 0.015), (0.24, 0.0, 0.015), (0.24, 0.1, 0.015), (0.16, 0.1, 0.015), (0.16, 0.0, 0.015)], 0.0015, mat('rust_iron', tile=0.03), smooth=False)

def machine_laver():
    """Machine à laver soviétique à cuve ronde et essoreuse à rouleaux."""
    with Asset('Machine_Laver', 'Sous_Sol'):
        e = mat('enamel_white', tile=0.4)
        lathe('cuve', [(0, 0.1), (0.25, 0.1), (0.27, 0.15), (0.27, 0.8), (0.28, 0.82), (0.26, 0.83), (0.25, 0.8), (0.24, 0.12), (0, 0.12)], (0, 0, 0), e, segs=32)
        for k in range(3):
            a = k * 2 * math.pi / 3
            cyl(f'pied{k}', 0.02, 0.12, (0.2 * math.cos(a), 0.2 * math.sin(a), 0), mat('rust_iron', tile=0.1), verts=8)
        lid = empty('couvercle', (0, 0.27, 0.83)); lid.rotation_euler.x = math.radians(-100)
        lathe('couvercle_m', [(0, 0), (0.27, 0), (0.25, 0.03), (0, 0.04)], (0, -0.27, 0), e, segs=32, parent=lid)
        # essoreuse
        for s in (-1, 1):
            box(f'montant{s}', (0.03, 0.04, 0.3), (s * 0.18, -0.05, 0.97), mat('rust_iron', tile=0.1), bevel=0.004)
        for z in (0.92, 0.98):
            cyl(f'rouleau{z}', 0.03, 0.34, (-0.17, -0.05, z), mat('plastic_black', tile=0.1), verts=16, rot=(0, 90, 0))
        tube('manivelle', [(0.2, -0.05, 0.98), (0.27, -0.05, 0.98), (0.27, -0.05, 0.9), (0.3, -0.05, 0.9)], 0.008, mat('rust_iron', tile=0.05), smooth=False)
        cloth_drape('linge', (0.3, 0.4), (0.0, 0.0, 0.84), mat('fabric_grey', tile=0.3, stains=2.5), sag=0.05, subdivs=12, seed=7)

def fer_repasser():
    with Asset('Fer_Repasser', 'Divers'):
        w = mat('wood_raw', tile=0.4)
        box('planche', (0.35, 1.2, 0.025), (0, 0, 0.85), mat('fabric_dirty', tile=0.4, stains=2.0), bevel=0.012)
        for s in (-1, 1):
            tube(f'pied{s}', [(-0.15, s * 0.3, 0.0), (0.15, -s * 0.3, 0.84)], 0.012, mat('rust_iron', tile=0.1), smooth=False)
        g = empty('fer', (0, -0.3, 0.862))
        extrude_shape('semelle', [(-0.06, -0.12), (0.06, -0.12), (0.06, 0.06), (0.0, 0.13), (-0.06, 0.06)], 0.02, (0, 0, 0.01), mat('chrome'), parent=g, bevel=0.003)
        extrude_shape('corps', [(-0.055, -0.11), (0.055, -0.11), (0.055, 0.04), (0.0, 0.1), (-0.055, 0.04)], 0.05, (0, 0, 0.045), mat('enamel_white', tile=0.1, tint=(0.4, 0.1, 0.08), tint_mix=0.8), parent=g, bevel=0.015)
        tube('poignee', [(0, -0.09, 0.07), (0, -0.07, 0.12), (0, 0.04, 0.12), (0, 0.06, 0.07)], 0.012, mat('plastic_bakelite', tile=0.05), parent=g)
        tube('cordon', [(0, -0.12, 0.08), (0.1, -0.2, 0.0), (0.2, -0.2, -0.4), (0.3, -0.1, -0.84)], 0.005, mat('fabric_brown', tile=0.02), smooth=True)

def ventilateur():
    with Asset('Ventilateur', 'Divers'):
        m = mat('enamel_green', tile=0.2)
        lathe('socle', [(0, 0), (0.12, 0), (0.11, 0.03), (0.03, 0.05), (0.02, 0.3), (0, 0.3)], (0, 0, 0), m, segs=24)
        sphere('moteur', 0.07, (0, 0.04, 0.33), m, segs=16, rings=10, scale=(1, 1.4, 1))
        for k in range(3):
            a = k * 2 * math.pi / 3
            p = sphere(f'pale{k}', 0.08, (0.08 * math.cos(a), -0.06, 0.33 + 0.08 * math.sin(a)), mat('chrome'), segs=10, rings=6, scale=(1.2, 0.08, 0.6))
            p.rotation_euler.y = -a
        for k in range(6):
            a = k * math.pi / 6
            tube(f'grille{k}', [(0.16 * math.cos(a + t), -0.08 + 0.03 * abs(math.sin(t * 0.5)), 0.33 + 0.16 * math.sin(a + t)) for t in [0, math.pi / 2, math.pi]], 0.002, mat('chrome'), smooth=True)
        tube('cercle', [(0.16 * math.cos(t), -0.06, 0.33 + 0.16 * math.sin(t)) for t in [i * math.pi / 12 for i in range(25)]], 0.003, mat('chrome'), closed=True)

def enfilade():
    """Buffet bas années 70 (pieds compas), portes coulissantes."""
    with Asset('Enfilade', 'Salon'):
        w = mat('wood_walnut', tile=0.8)
        box('corps', (1.6, 0.45, 0.6), (0, 0, 0.55), w, bevel=0.006)
        for s in (-1, 1):
            for t in (-1, 1):
                l = cyl(f'pied{s}{t}', 0.02, 0.27, (s * 0.7, t * 0.17, 0), mat('wood_dark', tile=0.2), verts=8, r2=0.012)
                l.rotation_euler = (math.radians(-t * 8), math.radians(s * 8), 0)
        for k in range(3):
            panel_door(f'porte{k}', 0.52, 0.5, 0.018, (-0.53 + k * 0.53, -0.23, 0.55), w, frame=0.03, hinge='L')
            box(f'poignee{k}', (0.12, 0.012, 0.015), (-0.53 + k * 0.53, -0.245, 0.75), mat('brass'), bevel=0.004)
        # bibelots : vase, photo, napperon, bonbonnière
        cloth_drape('napperon', (0.8, 0.3), (0, 0, 0.852), mat('wool', tile=0.1), sag=0.003, subdivs=8)
        lathe('vase', [(0, 0), (0.05, 0), (0.08, 0.1), (0.04, 0.25), (0.06, 0.3), (0, 0.28)], (0.5, 0.05, 0.855), mat('porcelain', tile=0.1, tint=(0.2, 0.3, 0.45), tint_mix=0.8), segs=20, close_top=False)
        lathe('bonbonniere', [(0, 0), (0.06, 0), (0.07, 0.05), (0.05, 0.08), (0.01, 0.1), (0, 0.11)], (-0.4, 0.0, 0.855), mat_glass('cristal', (0.9, 0.9, 0.9), 0.05), segs=20)

def dessins_mur():
    with Asset('Dessins_Mur', 'Chambre_Enfant', wall=True):
        for k in range(4):
            img = f'dessin_loup_{k % 3}'
            p = plane(f'dessin{k}', (0.3, 0.22), (-0.45 + k * 0.32, -0.004, 1.3 + 0.12 * (k % 2)), mat_image(img, os.path.join(IMG, img + '.png'), 0.8), rot=(90, random.uniform(-6, 6), 0), subdiv=4)
            lib.after(lambda p=p: _plane_uv(p))
            for v in p.data.vertices: v.co.z -= 0.01 * (v.co.y + 0.11) ** 2 * 10 * (1 if k % 2 else 0)
            sphere(f'punaise{k}', 0.006, (-0.45 + k * 0.32, -0.008, 1.3 + 0.12 * (k % 2) + 0.1), mat_color('punaise', (0.5, 0.05, 0.03), 0.4), segs=8, rings=4)

def bassine():
    with Asset('Bassine', 'Divers'):
        lathe('bassine', [(0, 0), (0.2, 0), (0.3, 0.14), (0.32, 0.15), (0.31, 0.155), (0.29, 0.145), (0.19, 0.01), (0, 0.01)], (0, 0, 0), mat('rust', tile=0.4), segs=36)
        lathe('eau', [(0, 0.07), (0.25, 0.07), (0, 0.071)], (0, 0, 0), mat_color('eau_sale', (0.05, 0.04, 0.02), 0.03, dust=0, dirt=0.2, blood=0.5), segs=24)

def build_all():
    pile_assiettes(); vaisselle_set(); couverts(); pile_livres(); journaux(); gravats(); papier_peint_arrache(); toile_araignee(); rats()
    machine_laver(); fer_repasser(); ventilateur(); enfilade(); dessins_mur(); bassine()

BUILDERS = {k: v for k, v in globals().items() if callable(v) and not k.startswith('_') and k not in ('build_all',)}
