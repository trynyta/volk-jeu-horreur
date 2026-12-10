# -*- coding: utf-8 -*-
"""Objets supplémentaires : quotidien des grands-parents, folklore slave, lore et objets inquiétants."""
import bpy, math, random, os
from mathutils import Vector
from lib import *
import lib
from salon import _cushion, _plane_uv
IMG = os.path.join(lib.TEX, 'images')

def telephone():
    with Asset('Telephone_Cadran', 'Divers'):
        b = mat('plastic_bakelite', tile=0.1)
        box('socle', (0.2, 0.24, 0.07), (0, 0, 0.035), b, bevel=0.025, segs=3)
        lathe('dome', [(0, 0.06), (0.09, 0.06), (0.08, 0.1), (0.04, 0.12), (0, 0.12)], (0, -0.02, 0), b, segs=24)
        cyl('cadran', 0.06, 0.01, (0, -0.06, 0.1), mat('chrome'), verts=24, rot=(-30, 0, 0), origin='center')
        cyl('disque', 0.055, 0.006, (0, -0.064, 0.106), mat('plastic_black', tile=0.05), verts=24, rot=(-30, 0, 0), origin='center')
        for k in range(10):
            a = math.radians(-60 + k * 30)
            cyl(f'trou{k}', 0.008, 0.008, (0.04 * math.cos(a), -0.064 - 0.04 * math.sin(a) * 0.86, 0.109 + 0.04 * math.sin(a) * 0.5), mat('enamel_cream', tile=0.02), verts=10, rot=(-30, 0, 0), origin='center', bevel=0)
        for s in (-1, 1):
            box(f'fourche{s}', (0.03, 0.03, 0.04), (s * 0.08, 0.03, 0.13), b, bevel=0.01)
        # combiné décroché, pendu par son fil
        g = empty('combine', (0.05, -0.15, 0.03)); g.rotation_euler = (0, math.radians(90), math.radians(25))
        box('combine_m', (0.22, 0.04, 0.03), (0, 0, 0), b, bevel=0.012, parent=g)
        for s in (-1, 1):
            cyl(f'ecouteur{s}', 0.03, 0.035, (s * 0.1, 0, -0.02), b, verts=16, origin='center', parent=g)
        tube('fil', [(0.0, 0.1, 0.03)] + [(0.03 * math.cos(t * 1.5) + 0.06, -0.02 * t, 0.02 + 0.02 * math.sin(t * 1.5)) for t in range(8)], 0.004, mat('plastic_black', tile=0.05))

def gramophone():
    with Asset('Gramophone', 'Divers'):
        w = mat('wood_walnut', tile=0.4)
        box('caisse', (0.4, 0.4, 0.16), (0, 0, 0.08), w, bevel=0.01)
        cyl('plateau', 0.15, 0.015, (0, 0, 0.16), mat('velvet_green', tile=0.1), verts=32, bevel=0.003)
        cyl('disque', 0.14, 0.004, (0, 0, 0.176), mat('plastic_black', tile=0.1), verts=32, bevel=0)
        cyl('etiquette', 0.04, 0.0045, (0, 0, 0.177), mat_color('etiquette_disque', (0.45, 0.05, 0.04), 0.6), verts=24, bevel=0)
        tube('bras', [(0.16, 0.16, 0.16), (0.16, 0.16, 0.25), (0.05, 0.08, 0.26), (0.0, 0.04, 0.2)], 0.012, mat('brass'))
        sh = lathe('pavillon', [(0.015, 0), (0.03, 0.15), (0.08, 0.3), (0.2, 0.42), (0.21, 0.43)], (0.16, 0.16, 0.26), mat('brass'), segs=32, close_top=False, close_bot=False, rot=(-60, 0, -45))
        solidify(sh, 0.003)
        cyl('manivelle', 0.006, 0.12, (0.2, 0, 0.08), mat('chrome'), verts=6, rot=(0, 90, 0))

def fauteuil_roulant():
    """Fauteuil roulant ancien de grand-mère."""
    with Asset('Fauteuil_Roulant', 'Divers'):
        fe = mat('chrome'); w = mat('wood_dark', tile=0.4); cuir = mat('leather', tile=0.3)
        for s in (-1, 1):
            # grandes roues
            tube(f'jante{s}', [(s * 0.3, 0.3 * math.cos(a), 0.3 + 0.3 * math.sin(a)) for a in [i * math.pi / 16 for i in range(33)]], 0.012, mat('plastic_black', tile=0.1), closed=True)
            tube(f'main_courante{s}', [(s * 0.33, 0.27 * math.cos(a), 0.3 + 0.27 * math.sin(a)) for a in [i * math.pi / 16 for i in range(33)]], 0.006, fe, closed=True)
            for k in range(12):
                a = k * math.pi / 6
                tube(f'rayon{s}{k}', [(s * 0.3, 0, 0.3), (s * 0.3, 0.29 * math.cos(a), 0.3 + 0.29 * math.sin(a))], 0.002, fe, smooth=False)
            cyl(f'moyeu{s}', 0.03, 0.05, (s * 0.3, 0, 0.3), fe, verts=12, rot=(0, 90, 0), origin='center')
            # petites roues avant
            cyl(f'roulette{s}', 0.07, 0.03, (s * 0.24, -0.45, 0.07), mat('plastic_black', tile=0.1), verts=16, rot=(0, 90, 0), origin='center')
            tube(f'cadre{s}', [(s * 0.24, -0.45, 0.07), (s * 0.24, -0.45, 0.25), (s * 0.24, -0.4, 0.5), (s * 0.24, 0.05, 0.5), (s * 0.24, 0.1, 0.95), (s * 0.24, 0.18, 1.0)], 0.012, fe, smooth=False)
            tube(f'accoudoir{s}', [(s * 0.25, -0.3, 0.5), (s * 0.25, -0.28, 0.7), (s * 0.25, 0.05, 0.72)], 0.012, fe, smooth=False)
            box(f'repose_pied{s}', (0.15, 0.12, 0.012), (s * 0.13, -0.55, 0.12), fe, bevel=0.002)
        box('assise', (0.46, 0.42, 0.03), (0, -0.18, 0.5), cuir, bevel=0.01)
        box('dossier', (0.46, 0.03, 0.42), (0, 0.08, 0.75), cuir, bevel=0.01, rot=(-10, 0, 0))
        cloth_drape('plaid', (0.45, 0.6), (0, -0.25, 0.52), mat('wool_red'), sag=0.04, rot=(-30, 0, 0), subdivs=12, seed=4)

def cercueil():
    """Cercueil ouvert au sous-sol (couvercle posé de travers)."""
    with Asset('Cercueil', 'Sous_Sol'):
        w = mat('wood_black', tile=0.8)
        pts = [(-0.22, -1.0), (0.22, -1.0), (0.32, 0.45), (0.25, 1.0), (-0.25, 1.0), (-0.32, 0.45)]
        outer = extrude_shape('caisse', pts, 0.45, (0, 0, 0.225), w, bevel=0.01)
        inner = extrude_shape('vide', [(x * 0.88, y * 0.96) for x, y in pts], 0.45, (0, 0, 0.3), w, bevel=0)
        cut(outer, inner)
        extrude_shape('capiton', [(x * 0.88, y * 0.96) for x, y in pts], 0.03, (0, 0, 0.09), mat('velvet', tile=0.3), bevel=0.01)
        _cushion('oreiller', (0.35, 0.22, 0.08), (0, 0.8, 0.13), mat('fabric_dirty', tile=0.2, stains=2.5), 0.4)
        for s in (-1, 1):
            for y in (-0.5, 0.0, 0.5):
                tube(f'poignee{s}{y}', [(s * 0.3, y - 0.07, 0.22), (s * 0.34, y - 0.05, 0.2), (s * 0.34, y + 0.05, 0.2), (s * 0.3, y + 0.07, 0.22)], 0.007, mat('brass'), smooth=False)
        lid = empty('couvercle', (0.15, 0.1, 0.45))
        lid.rotation_euler = (math.radians(4), math.radians(-12), math.radians(18))
        extrude_shape('couvercle_m', pts, 0.06, (0.2, 0, 0.05), w, bevel=0.01, parent=lid)
        box('croix_c1', (0.05, 0.6, 0.012), (0.2, 0.2, 0.085), mat('brass'), bevel=0.002, parent=lid)
        box('croix_c2', (0.3, 0.05, 0.012), (0.2, 0.35, 0.085), mat('brass'), bevel=0.002, parent=lid)
        for k in range(4):  # griffures intérieures
            box(f'griffure{k}', (0.01, 0.4, 0.004), (-0.1 + k * 0.03, -0.2, 0.106), mat_color('bois_clair', (0.45, 0.35, 0.22), 0.9), bevel=0, rot=(0, 0, 6))

def matriochkas():
    with Asset('Matriochkas', 'Divers'):
        cols = [(0.45, 0.05, 0.03), (0.1, 0.2, 0.4), (0.55, 0.4, 0.05), (0.12, 0.3, 0.1), (0.45, 0.05, 0.03)]
        for k in range(5):
            s = 1 - k * 0.17
            prof = [(0, 0), (0.05 * s, 0), (0.06 * s, 0.04 * s), (0.055 * s, 0.09 * s), (0.04 * s, 0.11 * s), (0.045 * s, 0.14 * s), (0.035 * s, 0.17 * s), (0, 0.18 * s)]
            x = -0.2 + k * 0.1
            lathe(f'poupee{k}', prof, (x, 0.02 * (k % 2), 0), mat_color('bois_peint', cols[k], 0.4, edge=0.7, wear=(0.55, 0.42, 0.25)), segs=24)
            cyl(f'visage{k}', 0.025 * s, 0.003, (x, -0.04 * s + 0.02 * (k % 2), 0.14 * s), mat('enamel_cream', tile=0.02), verts=16, rot=(90, 0, 0), origin='center', bevel=0)
            for e in (-1, 1):
                sphere(f'oeil{k}{e}', 0.003 * s + 0.001, (x + e * 0.009 * s, -0.043 * s + 0.02 * (k % 2), 0.145 * s), mat_color('oeil_noir', (0.01, 0.01, 0.01), 0.2), segs=6, rings=4)
        # la plus grande ouverte en deux, moitié haute renversée
        lathe('moitie_haute', [(0.0, 0.1), (0.06, 0.1), (0.055, 0.12), (0.045, 0.16), (0.035, 0.19), (0, 0.2)], (0.35, 0.05, -0.1 + 0.2), mat_color('bois_peint', cols[0], 0.4, edge=0.7, wear=(0.55, 0.42, 0.25)), segs=24, rot=(180, 0, 0))

def accordeon():
    with Asset('Accordeon', 'Divers'):
        r = mat_color('celluloid_rouge', (0.35, 0.04, 0.03), 0.3, edge=0.5, wear=(0.5, 0.4, 0.3))
        for s in (-1, 1):
            box(f'caisse{s}', (0.09, 0.3, 0.35), (s * 0.18, 0, 0.175), r, bevel=0.015)
        for k in range(12):
            box(f'soufflet{k}', (0.022, 0.29, 0.34), (-0.12 + k * 0.022, 0, 0.175), mat_color('soufflet', (0.15, 0.1, 0.08), 0.8) if k % 2 else mat('cardboard', tile=0.2), bevel=0.003)
        for k in range(14):
            box(f'touche{k}', (0.02, 0.035, 0.018), (0.235, -0.1 + (k % 2) * 0.03, 0.03 + k * 0.022), mat('enamel_cream', tile=0.03) if k % 3 else mat_color('ebene', (0.02, 0.02, 0.02), 0.4), bevel=0.003)
        for k in range(24):
            sphere(f'bouton{k}', 0.006, (-0.226, -0.08 + (k % 4) * 0.05, 0.06 + (k // 4) * 0.05), mat('porcelain', tile=0.02), segs=8, rings=5)
        tube('sangle', [(0.15, 0.15, 0.3), (0.0, 0.3, 0.45), (-0.15, 0.15, 0.3)], 0.012, mat('leather', tile=0.1))

def cage_oiseau():
    with Asset('Cage_Oiseau', 'Divers'):
        b = mat('brass')
        cyl('socle', 0.15, 0.04, (0, 0, 0), mat('wood_dark', tile=0.2), verts=24)
        n = 20
        for k in range(n):
            a = 2 * math.pi * k / n
            tube(f'barreau{k}', [(0.14 * math.cos(a), 0.14 * math.sin(a), 0.04), (0.14 * math.cos(a), 0.14 * math.sin(a), 0.35),
                                 (0.08 * math.cos(a), 0.08 * math.sin(a), 0.45), (0.0, 0.0, 0.48)], 0.0025, b)
        for z in (0.12, 0.35):
            tube(f'cerceau{z}', [(0.14 * math.cos(t), 0.14 * math.sin(t), z) for t in [i * math.pi / 16 for i in range(33)]], 0.003, b, closed=True)
        tube('anneau', [(0.025 * math.cos(t), 0, 0.5 + 0.025 * math.sin(t)) for t in [i * math.pi / 8 for i in range(17)]], 0.004, b, closed=True)
        cyl('perchoir', 0.005, 0.26, (-0.13, 0, 0.2), mat('wood_raw', tile=0.05), verts=6, rot=(0, 90, 0))
        # oiseau mort au fond, plumes
        sphere('oiseau', 0.035, (0.02, 0.03, 0.06), mat_color('plumes', (0.35, 0.3, 0.12), 0.9), segs=10, rings=6, scale=(1.5, 0.9, 0.7))
        for k in range(5):
            box(f'plume{k}', (0.03, 0.008, 0.001), (random.uniform(-0.1, 0.1), random.uniform(-0.1, 0.1), 0.042), mat_color('plumes', (0.35, 0.3, 0.12), 0.9), bevel=0, rot=(0, 0, random.uniform(0, 180)))
        # porte ouverte
        pv = empty('porte', (0.14, -0.04, 0.1)); pv.rotation_euler.z = math.radians(-70)
        for k in range(4):
            tube(f'porte_b{k}', [(0, 0.02 * k, 0.0), (0, 0.02 * k, 0.12)], 0.0025, b, smooth=False, parent=pv)

def hibou_empaille():
    with Asset('Hibou_Empaille', 'Deco'):
        f = mat('fabric_brown', tile=0.08, stains=1.5)
        lathe('socle', [(0, 0), (0.12, 0), (0.12, 0.03), (0, 0.03)], (0, 0, 0), mat('wood_walnut', tile=0.1), segs=24)
        cyl('branche', 0.02, 0.25, (-0.12, 0, 0.05), mat('wood_antique', tile=0.1), verts=8, rot=(0, 90, 0))
        sphere('corps', 0.09, (0, 0, 0.17), f, segs=20, rings=12, scale=(0.85, 0.75, 1.2))
        sphere('tete', 0.075, (0, -0.01, 0.31), f, segs=20, rings=12, scale=(1.05, 0.9, 0.9))
        for s in (-1, 1):
            cyl(f'disque{s}', 0.03, 0.006, (s * 0.03, -0.066, 0.315), mat('fabric_brown', tile=0.05, tint=(0.4, 0.32, 0.22), tint_mix=0.6), verts=16, rot=(80, 0, 0), origin='center')
            sphere(f'oeil{s}', 0.012, (s * 0.032, -0.07, 0.318), mat_color('oeil_ambre', (0.35, 0.18, 0.02), 0.05), segs=12, rings=8)
            sphere(f'pupille{s}', 0.007, (s * 0.032, -0.08, 0.318), mat_color('pupille', (0.0, 0.0, 0.0), 0.05), segs=8, rings=6)
            cyl(f'aigrette{s}', 0.015, 0.05, (s * 0.05, -0.0, 0.37), f, verts=6, r2=0.002, rot=(0, s * 20, 0))
            sphere(f'aile{s}', 0.06, (s * 0.07, 0.01, 0.17), f, segs=12, rings=8, scale=(0.35, 0.9, 1.4))
        cyl('bec', 0.01, 0.03, (0, -0.085, 0.29), mat_color('bec', (0.15, 0.12, 0.08), 0.4), verts=6, r2=0.001, rot=(110, 0, 0))

def bocal_formol():
    """Bocal de formol avec une chose pâle dedans (étagère du grenier / sous-sol)."""
    with Asset('Bocal_Formol', 'Sous_Sol'):
        lathe('bocal', [(0, 0), (0.09, 0), (0.095, 0.02), (0.095, 0.3), (0.07, 0.33), (0.07, 0.36), (0, 0.36)], (0, 0, 0), mat_glass('verre_bocal', (0.75, 0.82, 0.7), 0.1, dirt=0.5), segs=32)
        lathe('liquide', [(0, 0.01), (0.088, 0.01), (0.088, 0.28), (0, 0.28)], (0, 0, 0), mat_glass('formol', (0.75, 0.72, 0.4), 0.05, dirt=0.3), segs=24)
        cyl('couvercle', 0.075, 0.03, (0, 0, 0.36), mat('rust', tile=0.1), verts=24, bevel=0.004)
        # chose recroquevillée (petit animal / fœtus de louveteau)
        sphere('chose', 0.045, (0, 0, 0.12), mat('porcelain', tile=0.05, tint=(0.75, 0.6, 0.5), tint_mix=0.8, stains=3.0), segs=16, rings=10, scale=(1, 0.8, 1.3))
        sphere('chose_tete', 0.03, (0.01, -0.02, 0.19), mat('porcelain', tile=0.05, tint=(0.75, 0.6, 0.5), tint_mix=0.8, stains=3.0), segs=14, rings=8, scale=(0.9, 1.3, 0.9))
        for s in (-1, 1):
            cyl(f'patte{s}', 0.008, 0.06, (s * 0.03, -0.03, 0.1), mat('porcelain', tile=0.05, tint=(0.75, 0.6, 0.5), tint_mix=0.8), verts=6, rot=(60, s * 30, 0))
        box('etiquette', (0.07, 0.002, 0.05), (0, -0.096, 0.2), mat('paper', tile=0.05), bevel=0)

def patere_manteaux():
    """Portemanteau avec vieux manteaux : silhouette humaine dans le noir."""
    with Asset('Portemanteau', 'Divers'):
        w = mat('wood_dark', tile=0.4)
        lathe('pied', [(0, 0), (0.25, 0), (0.24, 0.03), (0.05, 0.05), (0.03, 1.75), (0.04, 1.8), (0, 1.82)], (0, 0, 0), w, segs=16)
        for k in range(6):
            a = k * math.pi / 3
            tube(f'crochet{k}', [(0.02 * math.cos(a), 0.02 * math.sin(a), 1.7), (0.12 * math.cos(a), 0.12 * math.sin(a), 1.68), (0.15 * math.cos(a), 0.15 * math.sin(a), 1.75)], 0.008, w)
        for k, (a, mt, L) in enumerate([(0.3, 'fabric_brown', 1.1), (2.4, 'fabric_grey', 0.95), (4.2, 'leather_black', 0.8)]):
            x, y = 0.18 * math.cos(a), 0.18 * math.sin(a)
            c = lathe(f'manteau{k}', [(0.0, 1.7 - L), (0.26, 1.7 - L), (0.24, 1.7 - L * 0.5), (0.18, 1.6), (0.06, 1.7), (0.0, 1.71)], (x * 0.6, y * 0.6, 0), mat(mt, tile=0.4, stains=1.8), segs=20)
            for v in c.data.vertices:
                v.co.y *= 0.45
                an = math.atan2(v.co.y, v.co.x); v.co.x += 0.02 * math.sin(an * 7 + k) * (1.7 - v.co.z)
            c.rotation_euler.z = a
        lathe('chapka', [(0, 0), (0.12, 0), (0.13, 0.05), (0.11, 0.12), (0, 0.14)], (0.12, 0.0, 1.74), mat('wool', tile=0.05, tint=(0.18, 0.14, 0.1), tint_mix=1.0), segs=16, rot=(10, 0, 0))

def valenki():
    """Paire de bottes de feutre (valenki) avec galoches, posées debout."""
    with Asset('Valenki', 'Divers'):
        f = mat('wool', tile=0.1, tint=(0.07, 0.065, 0.06), tint_mix=1.0, stains=2.0)
        for k, s_ in enumerate((-1, 1)):
            g = empty(f'botte{k}', (s_ * 0.075, 0, 0)); g.rotation_euler = (0, 0, math.radians(s_ * 6 + (8 if k else 0)))
            if k: g.rotation_euler.x = math.radians(3)
            sh = lathe(f'tige{k}', [(0.055, 0.08), (0.058, 0.25), (0.062, 0.42), (0.064, 0.44), (0.0, 0.44)], (0, 0.03, 0), f, segs=20, parent=g, close_bot=False)
            ft = box(f'pied{k}', (0.1, 0.26, 0.11), (0, -0.03, 0.055), f, bevel=0.045, segs=4, parent=g)
            box(f'galoche{k}', (0.105, 0.27, 0.035), (0, -0.03, 0.0175), mat('plastic_black', tile=0.1), bevel=0.015, segs=3, parent=g)
            if k == 1:  # tige affaissée
                for v in sh.data.vertices:
                    if v.co.z > 0.3: v.co.y += (v.co.z - 0.3) * 0.4; v.co.z -= (v.co.z - 0.3) * 0.3

def boite_fusibles():
    with Asset('Boite_Fusibles', 'Structure', wall=True):
        g = mat('enamel_green', tile=0.3, tint=(0.3, 0.3, 0.28), tint_mix=0.6)
        box('boitier', (0.4, 0.12, 0.5), (0, -0.06, 1.6), g, bevel=0.01)
        pv = empty('porte', (-0.2, -0.125, 1.6)); pv.rotation_euler.z = math.radians(70)
        box('porte_m', (0.4, 0.015, 0.5), (0.2, -0.008, 0), g, bevel=0.008, parent=pv)
        box('danger', (0.08, 0.002, 0.07), (0.2, -0.017, 0.12), mat_color('jaune_danger', (0.6, 0.45, 0.05), 0.5), bevel=0, parent=pv)
        for k in range(6):
            cyl(f'fusible{k}', 0.02, 0.04, (-0.12 + (k % 3) * 0.12, -0.12, 1.5 + (k // 3) * 0.2), mat('porcelain', tile=0.05), verts=12, rot=(90, 0, 0), origin='bottom')
        box('compteur', (0.18, 0.08, 0.2), (0, -0.04, 1.2), mat('plastic_black', tile=0.1), bevel=0.01)
        box('vitre_compteur', (0.12, 0.005, 0.08), (0, -0.083, 1.23), mat_glass('verre_compteur', (0.8, 0.8, 0.75), 0.1, dirt=0.6), bevel=0)
        for x in (-0.1, 0.0, 0.1):
            tube(f'cable{x}', [(x, -0.06, 1.35), (x, -0.06, 1.33), (x * 0.5, -0.04, 1.3)], 0.008, mat('plastic_black', tile=0.05), smooth=False)
        tube('cable_mur', [(0.0, -0.03, 1.85), (0.0, -0.03, 2.4)], 0.012, mat('plastic_black', tile=0.05), smooth=False)
        # disjoncteur général sur le flanc droit : le levier est un nœud séparé (origine = axe) animé dans Unity
        box('disjoncteur', (0.05, 0.09, 0.14), (0.225, -0.06, 1.6), mat('plastic_black', tile=0.1), bevel=0.008)
        lv = empty('Levier', (0.255, -0.06, 1.6))
        cyl('axe_levier', 0.012, 0.03, (0, 0, 0), mat('iron', tile=0.05), verts=12, rot=(0, 90, 0), origin='center', parent=lv)
        box('manche_levier', (0.018, 0.022, 0.13), (0.008, 0, 0.065), mat('iron', tile=0.05), bevel=0.004, parent=lv)
        sphere('pommeau_levier', 0.02, (0.008, 0, 0.135), mat_color('rouge_levier', (0.45, 0.03, 0.02), 0.4), segs=12, rings=8, parent=lv)

def lettres_carnet():
    """Lettres de grand-mère et carnet de chasse de grand-père (lore)."""
    with Asset('Lettres_Carnet', 'Divers'):
        random.seed(21)
        for k in range(6):
            box(f'enveloppe{k}', (0.16, 0.11, 0.003), (random.uniform(-0.12, 0.05), random.uniform(-0.05, 0.05), 0.002 + k * 0.003), mat('paper', tile=0.15, tint=(0.75, 0.65, 0.5), tint_mix=0.6), bevel=0.0005, rot=(0, 0, random.uniform(-25, 25)))
        tube('ficelle', [(-0.12, -0.06, 0.025), (-0.04, -0.06, 0.025), (-0.04, 0.06, 0.025)], 0.0015, mat('rope', tile=0.02), smooth=False)
        p = plane('lettre_ouverte', (0.15, 0.21), (0.15, 0.08, 0.003), mat('paper', tile=0.2), rot=(0, 0, 12), subdiv=6)
        for v in p.data.vertices: v.co.z += 0.01 * abs(math.sin(v.co.y * 18))
        # carnet de chasse en cuir avec élastique, plume
        box('carnet', (0.11, 0.17, 0.025), (0.05, -0.15, 0.0125), mat('leather', tile=0.1), bevel=0.004, rot=(0, 0, -20))
        box('elastique', (0.008, 0.172, 0.027), (0.08, -0.16, 0.0125), mat('plastic_black', tile=0.02), bevel=0.001, rot=(0, 0, -20))
        cyl('crayon', 0.004, 0.12, (-0.1, -0.15, 0.004), mat_color('crayon', (0.2, 0.3, 0.1), 0.5), verts=6, rot=(0, 90, 40), origin='center', bevel=0)
        sphere('douille', 0.007, (0.15, -0.1, 0.007), mat('brass'), segs=8, rings=6, scale=(1, 1, 3.5))

def plante_morte():
    with Asset('Plante_Morte', 'Divers'):
        lathe('pot', [(0, 0), (0.09, 0), (0.12, 0.2), (0.13, 0.21), (0.125, 0.22), (0.11, 0.2), (0, 0.19)], (0, 0, 0), mat('concrete', tile=0.3, tint=(0.45, 0.25, 0.15), tint_mix=0.8), segs=24, close_top=False)
        lathe('terre', [(0, 0.17), (0.115, 0.17), (0, 0.175)], (0, 0, 0), mat('concrete', tile=0.3, tint=(0.12, 0.09, 0.06), tint_mix=1.0), segs=20)
        random.seed(13)
        for k in range(9):
            a = random.uniform(0, 2 * math.pi); h = random.uniform(0.2, 0.5)
            pts = [(0, 0, 0.17), (0.05 * math.cos(a), 0.05 * math.sin(a), 0.17 + h * 0.5), (0.15 * math.cos(a), 0.15 * math.sin(a), 0.17 + h * 0.7), (0.22 * math.cos(a), 0.22 * math.sin(a), 0.17 + h * 0.4)]
            tube(f'tige{k}', pts, 0.004, mat_color('tige_seche', (0.2, 0.15, 0.08), 0.9))
            sphere(f'feuille{k}', 0.025, pts[-1], mat_color('feuille_morte', (0.22, 0.14, 0.05), 0.9), segs=6, rings=4, scale=(1.6, 0.6, 0.1))
        for k in range(5):
            sphere(f'tombee{k}', 0.025, (random.uniform(-0.25, 0.25), random.uniform(-0.25, 0.25), 0.003), mat_color('feuille_morte', (0.22, 0.14, 0.05), 0.9), segs=6, rings=4, scale=(1.6, 0.6, 0.08))

def bouteilles_vodka():
    with Asset('Bouteilles_Vides', 'Divers'):
        random.seed(14)
        for k in range(5):
            standing = k < 3
            lathe(f'bouteille{k}', [(0, 0), (0.035, 0), (0.037, 0.2), (0.015, 0.26), (0.014, 0.31), (0, 0.31)],
                  (-0.12 + k * 0.08 if standing else random.uniform(-0.2, 0.3), 0 if standing else -0.15 - k * 0.04, 0 if standing else 0.037),
                  mat_glass('verre_vodka', (0.85, 0.9, 0.85), 0.05, dirt=0.6), segs=16, rot=(0, 0, 0) if standing else (90, 0, random.uniform(0, 180)))
        lathe('verre_shot', [(0, 0), (0.022, 0), (0.026, 0.06), (0.024, 0.06), (0.02, 0.004), (0, 0.004)], (0.15, 0.08, 0), mat_glass('verre', (0.9, 0.9, 0.9), 0.05, dirt=0.4), segs=12, close_top=False)
        lathe('cornichons', [(0, 0), (0.06, 0), (0.06, 0.12), (0.05, 0.14), (0, 0.14)], (0.25, -0.05, 0), mat_glass('verre_bocal', (0.75, 0.82, 0.7), 0.1, dirt=0.5), segs=20)

def tresses_ail():
    with Asset('Tresses_Ail_Oignons', 'Cuisine', wall=True):
        for k, (col, x) in enumerate([((0.75, 0.7, 0.6), -0.12), ((0.45, 0.25, 0.1), 0.12)]):
            tube(f'tresse{k}', [(x, -0.03, 1.9), (x + 0.01, -0.04, 1.6), (x, -0.04, 1.3)], 0.012, mat('rope', tile=0.05))
            for i in range(8):
                z = 1.85 - i * 0.07
                lathe(f'bulbe{k}{i}', [(0, 0), (0.025, 0.01), (0.035, 0.035), (0.02, 0.06), (0.004, 0.075), (0, 0.08)],
                      (x + 0.03 * (1 if i % 2 else -1), -0.06, z - 0.06), mat_color('bulbe', col, 0.7, stains=2.0), segs=12)
        sphere('clou', 0.008, (0, -0.01, 1.92), mat('rust_iron', tile=0.05), segs=6, rings=4)
        tube('ficelle', [(-0.12, -0.03, 1.9), (0, -0.01, 1.92), (0.12, -0.03, 1.9)], 0.003, mat('rope', tile=0.02), smooth=False)

def sac_pommes_terre():
    with Asset('Sac_Pommes_Terre', 'Sous_Sol'):
        s = sphere('sac', 0.25, (0, 0, 0.28), mat('fabric_dirty', tile=0.2, tint=(0.55, 0.45, 0.3), tint_mix=0.8, stains=2.5), segs=20, rings=14, scale=(1.0, 0.85, 1.2))
        random.seed(15)
        for v in s.data.vertices:
            v.co *= 1 + random.uniform(-0.06, 0.06)
            if v.co.z < -0.15: v.co.z = -0.15 - (v.co.z + 0.15) * 0.1
        lathe('col', [(0.1, 0.5), (0.06, 0.56), (0.08, 0.62), (0.04, 0.62)], (0, 0, 0), mat('fabric_dirty', tile=0.2, tint=(0.55, 0.45, 0.3), tint_mix=0.8), segs=16, close_top=False, close_bot=False)
        for k in range(7):
            sphere(f'patate{k}', 0.035, (random.uniform(-0.4, 0.4), random.uniform(-0.4, -0.15), 0.025), mat_color('patate', (0.35, 0.25, 0.12), 0.85, stains=2.0), segs=10, rings=6, scale=(1.3, 1, 0.8))

def broc_cuvette():
    with Asset('Broc_Cuvette', 'Salle_Bain'):
        e = mat('enamel_white', tile=0.2, tint=(0.85, 0.82, 0.72), tint_mix=0.6)
        lathe('cuvette', [(0, 0), (0.12, 0), (0.2, 0.1), (0.22, 0.11), (0.21, 0.115), (0.19, 0.105), (0.11, 0.01), (0, 0.01)], (0, 0, 0), e, segs=32)
        lathe('broc', [(0, 0), (0.07, 0), (0.09, 0.08), (0.07, 0.2), (0.06, 0.24), (0.08, 0.27), (0.075, 0.275), (0.055, 0.24), (0, 0.24)], (0.02, 0, 0.012), e, segs=28)
        tube('anse', [(-0.06, 0, 0.23), (-0.11, 0, 0.2), (-0.1, 0, 0.1), (-0.06, 0, 0.08)], 0.01, e)

def build_all():
    telephone(); gramophone(); fauteuil_roulant(); cercueil(); matriochkas(); accordeon(); cage_oiseau(); hibou_empaille()
    bocal_formol(); patere_manteaux(); valenki(); boite_fusibles(); lettres_carnet(); plante_morte(); bouteilles_vodka()
    tresses_ail(); sac_pommes_terre(); broc_cuvette()

BUILDERS = {k: v for k, v in globals().items() if callable(v) and not k.startswith('_') and k not in ('build_all',)}
