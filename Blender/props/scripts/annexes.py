# -*- coding: utf-8 -*-
"""Salle de bain, sous-sol / chaufferie, grenier / débarras, éclairage, décor mural et trophées."""
import bpy, math, random, os
from mathutils import Vector
from lib import *
import lib
from salon import _cushion, _plane_uv
from cuisine import bocal_geo
IMG = os.path.join(lib.TEX, 'images')

# ------------------------------------------------------------ salle de bain
def baignoire():
    with Asset('Baignoire', 'Salle_Bain'):
        por = mat('porcelain', tile=0.6, stains=2.5, blood=0.9)
        L, W, H = 1.6, 0.75, 0.55
        prof = []
        outer = lathe('cuve', [(0, 0), (0.3, 0), (0.36, 0.05), (0.38, 0.3), (0.4, 0.42), (0.41, 0.44), (0.39, 0.445), (0.36, 0.43), (0.34, 0.3), (0.3, 0.1), (0.0, 0.1)],
                      (0, 0, 0.12), por, segs=40, close_top=False)
        for v in outer.data.vertices:
            v.co.x *= L / 0.8 * (1.0 if v.co.x > 0 else 0.95)
            v.co.y *= W / 0.8
        # eau croupie au fond
        lathe('eau', [(0, 0.24), (0.31, 0.24), (0.0, 0.241)], (0, 0, 0), mat_color('eau_croupie', (0.06, 0.07, 0.03), 0.05, dust=0.0, dirt=0.2), segs=32)
        for v in obj('eau').data.vertices:
            v.co.x *= L / 0.8 * 0.92; v.co.y *= W / 0.8 * 0.92
        # pieds griffes
        b = mat('rust_iron', tile=0.2)
        for sx in (-1, 1):
            for sy in (-1, 1):
                x, y = sx * L * 0.36, sy * W * 0.28
                lathe(f'pied{sx}{sy}', [(0, 0), (0.05, 0), (0.06, 0.03), (0.035, 0.08), (0.05, 0.13), (0.0, 0.14)], (x, y, 0), b, segs=12)
                for k in range(3):
                    a = math.radians(-40 + k * 40) + (0 if sx > 0 else math.pi)
                    sphere(f'griffe{sx}{sy}{k}', 0.018, (x + 0.05 * math.cos(a), y + 0.05 * math.sin(a), 0.012), b, segs=8, rings=5, scale=(1.6, 0.8, 0.6))
        c = mat('chrome')
        tube('robinet', [(-L / 2 + 0.05, 0, 0.6), (-L / 2 + 0.05, 0, 0.72), (-L / 2 + 0.15, 0, 0.74), (-L / 2 + 0.2, 0, 0.68)], 0.012, c)
        for s in (-1, 1):
            cyl(f'tete{s}', 0.02, 0.06, (-L / 2 + 0.05, s * 0.08, 0.6), c, verts=12)
        tube('chaine', [(-L / 2 + 0.2, 0, 0.55), (-L / 2 + 0.22, 0.02, 0.35), (-L / 2 + 0.28, 0, 0.23)], 0.002, c)

def lavabo():
    with Asset('Lavabo', 'Salle_Bain'):
        por = mat('porcelain', tile=0.4, stains=2.0, blood=0.5)
        lathe('colonne', [(0, 0), (0.12, 0), (0.1, 0.05), (0.08, 0.3), (0.1, 0.6), (0.14, 0.7), (0.0, 0.7)], (0, 0.05, 0), por, segs=24)
        v = box('vasque', (0.6, 0.45, 0.18), (0, 0, 0.8), por, bevel=0.06, segs=4)
        trou = box('trou', (0.48, 0.32, 0.2), (0, -0.02, 0.86), por, bevel=0.06, segs=3)
        cut(v, trou)
        c = mat('chrome')
        for s in (-1, 1):
            cyl(f'robinet{s}', 0.015, 0.08, (s * 0.12, 0.17, 0.89), c, verts=12)
            box(f'croisillon{s}', (0.05, 0.01, 0.01), (s * 0.12, 0.17, 0.97), c, bevel=0.003)
            tube(f'bec{s}', [(s * 0.12, 0.17, 0.95), (s * 0.12, 0.1, 0.95), (s * 0.12, 0.08, 0.92)], 0.008, c)
        # traces de rouille sous les robinets (matériau) + savon fondu, verre à dents
        box('savon', (0.08, 0.05, 0.025), (0.22, 0.12, 0.9), mat_color('savon', (0.6, 0.55, 0.4), 0.6), bevel=0.012)
        lathe('verre_dents', [(0, 0), (0.03, 0), (0.032, 0.1), (0.0, 0.004)], (-0.22, 0.13, 0.89), mat_glass('verre', (0.9, 0.9, 0.9), 0.1, dirt=0.9), segs=16, close_top=False)
        cyl('brosse', 0.005, 0.17, (-0.22, 0.13, 0.9), mat('plastic_blue', tile=0.05), verts=6, rot=(12, 0, 0), bevel=0)

def armoire_pharmacie():
    with Asset('Armoire_Pharmacie', 'Salle_Bain', wall=True):
        e = mat('enamel_white', tile=0.4)
        z = 1.45
        box('caisson', (0.5, 0.14, 0.65), (0, 0, z + 0.325), e, bevel=0.01)
        pv = empty('porte', (-0.25, -0.07, z + 0.325))
        pv.rotation_euler.z = math.radians(15)
        box('porte_cadre', (0.5, 0.02, 0.65), (0.25, -0.01, 0), e, bevel=0.008, parent=pv)
        box('miroir', (0.44, 0.005, 0.58), (0.25, -0.022, 0), mat_color('miroir_sale', (0.75, 0.75, 0.72), 0.1, 1.0, dust=0.25, dirt=0.6, stains=0.5, edge=0), bevel=0.002, parent=pv)
        for k in range(5):
            a = random.uniform(0, math.pi)
            box(f'fel{k}', (0.0015, 0.002, random.uniform(0.1, 0.3)), (0.3 + random.uniform(-0.05, 0.05), -0.026, 0.05), mat_color('fissure', (0.05, 0.05, 0.05), 0.8), bevel=0, rot=(0, math.degrees(a), 0), parent=pv)
        box('etagere', (0.46, 0.12, 0.01), (0, 0, z + 0.3), e, bevel=0.002)
        for k in range(4):
            lathe(f'fiole{k}', [(0, 0), (0.018, 0), (0.02, 0.07), (0.009, 0.09), (0.009, 0.1), (0, 0.1)], (-0.15 + k * 0.1, 0.0, z + 0.305), mat_glass('verre_brun', (0.35, 0.18, 0.06), 0.15), segs=12)
        box('lumiere', (0.5, 0.06, 0.04), (0, -0.04, z + 0.68), e, bevel=0.01)
        box('tube_neon', (0.4, 0.02, 0.02), (0, -0.06, z + 0.67), mat_emit('neon_froid', (0.7, 0.85, 1.0), 1.5), bevel=0.008)

def wc():
    with Asset('WC', 'Salle_Bain'):
        por = mat('porcelain', tile=0.4, stains=2.8)
        lathe('pied', [(0, 0), (0.12, 0), (0.1, 0.1), (0.13, 0.3), (0.18, 0.38), (0.0, 0.38)], (0, 0, 0), por, segs=24)
        for v in obj('pied').data.vertices: v.co.y *= 1.3
        cuv = lathe('cuvette', [(0.0, 0.25), (0.17, 0.28), (0.19, 0.4), (0.18, 0.41)], (0, -0.04, 0), por, segs=24, close_top=False, close_bot=False)
        for v in cuv.data.vertices: v.co.y *= 1.25
        solidify(cuv, 0.02)
        lid = empty('abattant', (0, 0.18, 0.42))
        lid.rotation_euler.x = math.radians(-100)
        a = lathe('abattant_m', [(0, 0), (0.19, 0), (0.185, 0.025), (0, 0.025)], (0, -0.22, 0), mat('wood_dark', tile=0.2), segs=24, parent=lid)
        for v in a.data.vertices: v.co.y *= 1.25
        # chasse d'eau haute à chaîne
        box('reservoir', (0.42, 0.2, 0.26), (0, 0.25, 1.9), mat('rust_iron', tile=0.4), bevel=0.02)
        tube('tuyau', [(0.12, 0.2, 1.77), (0.12, 0.2, 0.6), (0.08, 0.15, 0.45)], 0.018, mat('rust', tile=0.2), smooth=False)
        tube('chaine', [(-0.15, 0.2, 1.8), (-0.16, 0.18, 1.3)], 0.003, mat('iron', tile=0.05), smooth=False)
        lathe('poignee', [(0, 0), (0.015, 0.01), (0.017, 0.07), (0, 0.08)], (-0.16, 0.18, 1.22), mat('porcelain', tile=0.1), segs=12)

def chauffe_eau():
    with Asset('Chauffe_Eau', 'Salle_Bain', wall=True):
        cyl('ballon', 0.22, 0.85, (0, 0, 1.2), mat('enamel_white', tile=0.5, stains=2.0), verts=32, bevel=0.04)
        lathe('dome', [(0.22, 0), (0.15, 0.08), (0.0, 0.1)], (0, 0, 2.05), mat('enamel_white', tile=0.5), segs=32)
        for x in (-0.08, 0.08):
            tube(f'tuyau{x}', [(x, 0, 1.2), (x, 0, 0.9), (x, 0.15, 0.85), (x, 0.2, 0.2)], 0.015, mat('rust', tile=0.2), smooth=False)
        cyl('thermostat', 0.04, 0.03, (0, -0.22, 1.4), mat('plastic_black', tile=0.1), verts=16, rot=(90, 0, 0), origin='center')
        box('plaque', (0.1, 0.005, 0.06), (0, -0.222, 1.55), mat('brass'), bevel=0.001)

def seau_serpilliere():
    with Asset('Seau_Serpilliere', 'Salle_Bain'):
        lathe('seau', [(0, 0), (0.13, 0), (0.16, 0.3), (0.155, 0.3), (0.125, 0.01), (0, 0.01)], (0, 0, 0), mat('rust', tile=0.3), segs=28, close_top=False)
        lathe('eau', [(0, 0.15), (0.14, 0.15), (0, 0.151)], (0, 0, 0), mat_color('eau_sale', (0.08, 0.07, 0.04), 0.05, dust=0.0, dirt=0.2), segs=20)
        tube('anse', [(-0.16, 0, 0.28), (-0.1, 0, 0.42), (0.1, 0, 0.42), (0.16, 0, 0.28)], 0.004, mat('iron', tile=0.1))
        cyl('manche', 0.012, 1.3, (0.05, 0.05, 0.12), mat('wood_raw', tile=0.4), verts=8, rot=(14, 18, 0))
        for k in range(12):
            a = 2 * math.pi * k / 12
            tube(f'frange{k}', [(0.05, 0.05, 0.14), (0.05 + 0.06 * math.cos(a), 0.05 + 0.06 * math.sin(a), 0.15), (0.05 + 0.08 * math.cos(a), 0.05 + 0.08 * math.sin(a), 0.1)], 0.008, mat('fabric_grey', tile=0.1))

# ------------------------------------------------------------ sous-sol / chaufferie
def chaudiere():
    with Asset('Chaudiere', 'Sous_Sol'):
        iron = mat('iron', tile=0.6); rust = mat('rust', tile=0.6)
        box('corps', (0.8, 0.9, 1.3), (0, 0, 0.65), iron, bevel=0.03)
        box('socle', (0.9, 1.0, 0.1), (0, 0, 0.05), mat('concrete', tile=1.0), bevel=0.01)
        for k in range(5):
            box(f'section{k}', (0.84, 0.03, 1.25), (0, -0.4 + k * 0.2, 0.65), rust, bevel=0.01)
        # porte de foyer en fonte entrouverte, lueur rouge
        pv = empty('porte_foyer', (-0.15, -0.46, 0.45))
        pv.rotation_euler.z = math.radians(40)
        box('porte_f', (0.3, 0.04, 0.25), (0.15, -0.02, 0), iron, bevel=0.01, parent=pv)
        for k in range(3):
            box(f'event{k}', (0.03, 0.01, 0.15), (0.08 + k * 0.07, -0.042, 0), mat_color('noir', (0.01, 0.01, 0.01), 0.9), bevel=0.002, parent=pv)
        box('foyer', (0.28, 0.02, 0.22), (0, -0.455, 0.45), mat_emit('braises', (1.0, 0.25, 0.05), 3.0), bevel=0.0)
        box('porte_cendrier', (0.35, 0.04, 0.15), (0, -0.47, 0.15), iron, bevel=0.01)
        # manomètre, tuyaux, conduit
        cyl('manometre', 0.06, 0.03, (0.2, -0.46, 1.1), mat('brass'), verts=20, rot=(90, 0, 0), origin='center')
        cyl('cadran', 0.05, 0.005, (0.2, -0.478, 1.1), mat('enamel_cream', tile=0.1), verts=20, rot=(90, 0, 0), origin='center')
        tube('conduit', [(0, 0.2, 1.3), (0, 0.2, 1.8), (0, 0.6, 2.2), (0, 1.2, 2.3)], 0.1, rust, smooth=False)
        for x in (-0.3, 0.3):
            tube(f'tuyau{x}', [(x, 0.0, 1.3), (x, 0.0, 1.6), (x, 0.6, 1.9), (x + 0.8, 0.6, 1.95)], 0.03, rust, smooth=False)
            cyl(f'vanne{x}', 0.06, 0.015, (x, 0.0, 1.5), mat_color('vanne_rouge', (0.4, 0.05, 0.03), 0.6), verts=12, origin='center')

def etabli():
    with Asset('Etabli', 'Sous_Sol'):
        w = mat('wood_raw', tile=1.0, stains=2.0, blood=0.6)
        box('plateau', (1.8, 0.7, 0.06), (0, 0, 0.88), w, bevel=0.006)
        legs4('pied', 1.7, 0.6, 0.85, 0.04, w, inset=0.04, taper=1.0)
        box('etagere', (1.65, 0.55, 0.025), (0, 0, 0.2), w, bevel=0.003)
        box('panneau', (1.8, 0.04, 0.9), (0, 0.33, 1.36), mat('wood_raw', tile=0.8, tint=(0.6, 0.5, 0.4), tint_mix=0.4), bevel=0.003)
        # étau
        iron = mat('enamel_green', tile=0.2)
        box('etau', (0.2, 0.12, 0.12), (0.7, -0.3, 0.97), iron, bevel=0.01)
        cyl('vis_etau', 0.012, 0.25, (0.7, -0.36, 0.95), mat('rust_iron', tile=0.1), verts=8, rot=(90, 0, 0))
        # outils accrochés
        r = mat('rust_iron', tile=0.2); wd = mat('wood_dark', tile=0.2)
        for k, (name, L) in enumerate([('marteau', 0.32), ('scie', 0.5), ('tournevis', 0.22), ('cle_plate', 0.25), ('pince', 0.2)]):
            x = -0.7 + k * 0.3
            cyl(f'clou{k}', 0.004, 0.04, (x, 0.31, 1.6), r, verts=6, rot=(90, 0, 0), origin='bottom', bevel=0)
            if name == 'scie':
                box('lame_scie', (0.12, 0.004, 0.45), (x, 0.3, 1.35), mat('rust_iron', tile=0.3), bevel=0.001)
                box('poignee_scie', (0.1, 0.03, 0.12), (x, 0.3, 1.6), wd, bevel=0.01)
            elif name == 'marteau':
                cyl('manche_m', 0.014, L, (x, 0.3, 1.3), wd, verts=8)
                box('tete_m', (0.12, 0.03, 0.03), (x, 0.3, 1.6), r, bevel=0.005)
            else:
                cyl(f'outil{k}', 0.008, L, (x, 0.3, 1.58 - L), r, verts=8)
        # pots de clous, bidon, chiffons
        for k in range(3):
            lathe(f'pot{k}', [(0, 0), (0.05, 0), (0.05, 0.1), (0, 0.1)], (-0.6 + k * 0.12, 0.1, 0.91), mat('rust', tile=0.1), segs=16)
        box('bidon', (0.18, 0.1, 0.25), (0.3, 0.1, 1.035), mat('rust', tile=0.3), bevel=0.012)
        cloth_drape('chiffon', (0.3, 0.25), (-0.1, -0.15, 0.915), mat('fabric_dirty', tile=0.2, stains=3.0), sag=0.02, subdivs=8)

def etagere_metal(name='Etagere_Metal', H=1.8):
    with Asset(name, 'Sous_Sol'):
        m = mat('rust_iron', tile=0.6)
        W, D = 1.0, 0.4
        for sx in (-1, 1):
            for sy in (-1, 1):
                box(f'montant{sx}{sy}', (0.035, 0.035, H), (sx * W / 2, sy * D / 2, H / 2), m, bevel=0.002)
        for k in range(5):
            z = 0.1 + k * (H - 0.15) / 4
            box(f'tablette{k}', (W + 0.02, D + 0.02, 0.02), (0, 0, z), m, bevel=0.003)
            random.seed(k * 7)
            if k in (1, 3):
                for i in range(5):
                    bocal_geo(f'bocal{k}{i}', (-0.4 + i * 0.2, random.uniform(-0.08, 0.08), z + 0.01), i + k)
            elif k == 2:
                for i in range(3):
                    box(f'carton{k}{i}', (0.28, 0.3, 0.22), (-0.32 + i * 0.32, 0, z + 0.12), mat('cardboard', tile=0.5), bevel=0.01, rot=(0, 0, random.uniform(-6, 6)))
            elif k == 4:
                for i in range(2):
                    lathe(f'pot_peinture{i}', [(0, 0), (0.1, 0), (0.1, 0.2), (0, 0.2)], (-0.2 + i * 0.3, 0, z + 0.01), mat('rust', tile=0.2), segs=20)

def tonneau():
    with Asset('Tonneau', 'Sous_Sol'):
        prof = [(0.0, 0), (0.27, 0)] + [(0.27 + 0.06 * math.sin(math.pi * k / 10), 0.8 * k / 10) for k in range(11)] + [(0.0, 0.8)]
        t = lathe('douelles', prof, (0, 0, 0), mat('wood_dark', tile=0.6), segs=24)
        for z in (0.06, 0.25, 0.55, 0.74):
            rr = 0.27 + 0.06 * math.sin(math.pi * z / 0.8) + 0.008
            tube(f'cercle{z}', [(rr * math.cos(a), rr * math.sin(a), z) for a in [i * math.pi / 12 for i in range(25)]], 0.01, mat('rust_iron', tile=0.2), closed=True)

def bidon():
    with Asset('Bidon_Essence', 'Sous_Sol'):
        box('corps', (0.34, 0.16, 0.46), (0, 0, 0.23), mat('enamel_green', tile=0.3, tint=(0.4, 0.05, 0.03), tint_mix=0.7), bevel=0.02)
        for k in range(3):
            box(f'nervure{k}', (0.3, 0.17, 0.02), (0, 0, 0.1 + k * 0.13), mat('enamel_green', tile=0.3, tint=(0.4, 0.05, 0.03), tint_mix=0.7), bevel=0.006, rot=(0, 30 * (1 if k % 2 else -1), 0))
        tube('poignee', [(-0.12, 0, 0.46), (-0.12, 0, 0.53), (0.04, 0, 0.53), (0.04, 0, 0.46)], 0.012, mat('rust_iron', tile=0.1), smooth=False)
        cyl('bouchon', 0.025, 0.04, (0.12, 0, 0.46), mat('rust_iron', tile=0.1), verts=12)

def outils_jardin():
    with Asset('Outils_Appuyes', 'Sous_Sol', wall=True):
        wd = mat('wood_raw', tile=0.5); r = mat('rust_iron', tile=0.3)
        # pelle, hache, fourche appuyées contre le mur
        g1 = empty('pelle', (-0.3, -0.25, 0)); g1.rotation_euler.x = math.radians(-12)
        cyl('pelle_manche', 0.016, 1.1, (0, 0, 0.3), wd, verts=8, parent=g1)
        box('pelle_lame', (0.24, 0.02, 0.3), (0, 0, 0.15), r, bevel=0.004, parent=g1)
        g2 = empty('hache', (0.05, -0.18, 0)); g2.rotation_euler.x = math.radians(-8)
        cyl('hache_manche', 0.018, 0.8, (0, 0, 0), wd, verts=8, parent=g2)
        extrude_shape('hache_fer', [(0, -0.03), (0.16, -0.06), (0.17, 0.05), (0.0, 0.03)], 0.025, (0.0, 0, 0.75), r, rot=(90, 0, 0), parent=g2, bevel=0.002)
        g3 = empty('fourche', (0.35, -0.22, 0)); g3.rotation_euler.x = math.radians(-11)
        cyl('fourche_manche', 0.016, 1.2, (0, 0, 0.25), wd, verts=8, parent=g3)
        for k in range(4):
            cyl(f'dent{k}', 0.006, 0.28, (-0.06 + k * 0.04, 0, 0.0), r, verts=6, parent=g3)
        box('fourche_traverse', (0.16, 0.02, 0.03), (0, 0, 0.27), r, bevel=0.003, parent=g3)

def caisse_bois():
    with Asset('Caisse_Bois', 'Grenier'):
        w = mat('wood_raw', tile=0.6, stains=1.8)
        W, D, H = 0.6, 0.4, 0.4
        for k in range(4):
            box(f'latte_av{k}', (W, 0.018, 0.09), (0, -D / 2 + 0.009, 0.05 + k * 0.1), w, bevel=0.003)
            box(f'latte_ar{k}', (W, 0.018, 0.09), (0, D / 2 - 0.009, 0.05 + k * 0.1), w, bevel=0.003)
            box(f'latte_g{k}', (0.018, D, 0.09), (-W / 2 + 0.009, 0, 0.05 + k * 0.1), w, bevel=0.003)
            box(f'latte_d{k}', (0.018, D, 0.09), (W / 2 - 0.009, 0, 0.05 + k * 0.1), w, bevel=0.003)
        box('fond', (W, D, 0.018), (0, 0, 0.009), w, bevel=0.002)
        for x in (-W / 2 + 0.04, W / 2 - 0.04):
            box(f'montant{x}', (0.04, 0.025, H), (x, -D / 2 - 0.004, H / 2), w, bevel=0.003)
        # lit de paille sous les goulots (des brins isolés en l'air se lisaient comme des tiges plantées de travers)
        box('paille', (0.56, 0.36, 0.02), (0, 0, 0.17), mat_color('paille', (0.12, 0.09, 0.04), 0.95), bevel=0.004)
        for k in range(60):
            x, y, a = random.uniform(-0.23, 0.2), random.uniform(-0.14, 0.14), random.uniform(0, 6.28)
            tube(f'brin{k}', [(x, y, 0.183), (x + 0.05 * math.cos(a), y + 0.03 * math.sin(a), 0.19)], 0.002, mat_color('brin', (0.36, 0.29, 0.14), 0.9), smooth=False)
        for k in range(3):
            lathe(f'bouteille{k}', [(0, 0), (0.035, 0), (0.037, 0.2), (0.014, 0.26), (0.013, 0.3), (0, 0.3)], (-0.15 + k * 0.15, 0, 0.1), mat_glass('verre_vert', (0.3, 0.5, 0.35), 0.1), segs=16)

def cartons():
    with Asset('Cartons', 'Grenier'):
        cb = mat('cardboard', tile=0.6, stains=1.0, tint=(0.36, 0.21, 0.09), tint_mix=0.65)
        random.seed(11)
        specs = [((0.6, 0.45, 0.4), (0, 0, 0.2), 4), ((0.5, 0.4, 0.35), (0.05, 0.02, 0.575), -9), ((0.45, 0.35, 0.3), (0.7, -0.1, 0.15), 15),
                 ((0.4, 0.3, 0.3), (-0.65, 0.1, 0.15), -20)]
        for i, (s, l, r) in enumerate(specs):
            b = box(f'carton{i}', s, l, cb, bevel=0.008, rot=(0, 0, r))
            warp(b, 0.015, 0.3)
            box(f'scotch{i}', (0.06, s[1] + 0.004, 0.002), (l[0], l[1], l[2] + s[2] / 2 + 0.001), mat_color('scotch', (0.45, 0.35, 0.15), 0.4), bevel=0, rot=(0, 0, r))
        # carton ouvert, rabats
        o = specs[2]
        for k, sgn in enumerate((-1, 1)):
            pv = empty(f'rabat{k}', (o[1][0], o[1][1] + sgn * o[0][1] / 2, o[0][2]))
            pv.rotation_euler = (math.radians(sgn * 110), 0, math.radians(o[2]))
            box(f'rabat_m{k}', (o[0][0], o[0][1] / 2, 0.004), (0, sgn * o[0][1] / 4, 0), cb, bevel=0.001, parent=pv)

def drap_meuble(name='Meuble_Drape', W=1.0, D=0.55, H=1.2, shape='box'):
    """Meuble recouvert d'un drap (silhouette inquiétante) - drap simulé."""
    with Asset(name, 'Grenier'):
        w = mat('wood_dark', tile=0.6)
        if shape == 'box':
            m1 = box('meuble_dessous', (W - 0.04, D - 0.04, H - 0.02), (0, 0, H / 2), w, bevel=0.01)
            cols = [m1]
        else:  # fauteuil : assise + dossier + accoudoirs
            cols = [box('assise', (W, D, 0.45), (0, 0, 0.225), w, bevel=0.05),
                    box('dossier', (W, 0.2, H), (0, D / 2 - 0.1, H / 2), w, bevel=0.06),
                    box('acc_g', (0.15, D, 0.65), (-W / 2 + 0.075, 0, 0.325), w, bevel=0.05),
                    box('acc_d', (0.15, D, 0.65), (W / 2 - 0.075, 0, 0.325), w, bevel=0.05)]
        floor = plane('sol_tmp', (6, 6), (0, 0, 0), None)
        c = plane('drap', (W + 1.8 * H, D + 1.8 * H), (0.05, -0.05, H + 0.08), mat('fabric_dirty', tile=0.8, stains=1.5), subdiv=64, rot=(0, 0, 4))
        cloth_sim(c, cols + [floor], frames=50)
        bpy.data.objects.remove(floor)
        solidify(c, 0.005); subdiv(c, 1)

def malle():
    with Asset('Malle', 'Grenier'):
        l = mat('leather', tile=0.5); b = mat('brass')
        box('caisse', (0.9, 0.5, 0.5), (0, 0, 0.25), mat('wood_dark', tile=0.6), bevel=0.01)
        box('cuir', (0.92, 0.52, 0.3), (0, 0, 0.2), l, bevel=0.01)
        for x in (-0.3, 0.3):
            box(f'sangle{x}', (0.05, 0.53, 0.51), (x, 0, 0.255), mat('leather_black', tile=0.2), bevel=0.003)
        for sx in (-1, 1):
            for sy in (-1, 1):
                for z in (0.03, 0.47):
                    box(f'coin{sx}{sy}{z}', (0.06, 0.06, 0.06), (sx * 0.43, sy * 0.23, z), b, bevel=0.008)
        box('serrure', (0.08, 0.02, 0.08), (0, -0.26, 0.42), b, bevel=0.005)
        # étiquettes de voyage collées
        for k in range(3):
            box(f'etiquette{k}', (0.12, 0.002, 0.08), (-0.25 + k * 0.25, -0.262, 0.12 + 0.05 * (k % 2)), mat('paper', tile=0.1), bevel=0, rot=(0, random.uniform(-15, 15), 0))

def chaises_empilees():
    with Asset('Chaises_Empilees', 'Grenier'):
        w = mat('wood_dark', tile=0.5)
        for k in range(2):
            g = empty(f'chaise{k}', (0, 0, 0.0 if k == 0 else 0.98))
            g.rotation_euler = (math.radians(180) if k else 0, 0, math.radians(k * 9))
            for i, (sx, sy) in enumerate([(-1, -1), (1, -1), (1, 1), (-1, 1)]):
                box(f'pied{k}{i}', (0.035, 0.035, 0.46), (sx * 0.2, sy * 0.19, 0.23), w, bevel=0.003, parent=g)
            box(f'assise{k}', (0.46, 0.44, 0.04), (0, 0, 0.47), w, bevel=0.01, parent=g)

def luge_skis():
    with Asset('Luge_Skis', 'Grenier', wall=True):
        w = mat('wood_raw', tile=0.5); r = mat('rust_iron', tile=0.2)
        g = empty('luge', (-0.3, -0.2, 0)); g.rotation_euler.x = math.radians(-70)
        for s in (-1, 1):
            tube(f'patin{s}', [(s * 0.17, 0.0, 0.0), (s * 0.17, 0.8, 0.0), (s * 0.17, 0.95, 0.08), (s * 0.17, 0.9, 0.16)], 0.008, r, parent=g)
            for y in (0.15, 0.65):
                box(f'pied{s}{y}', (0.03, 0.03, 0.18), (s * 0.17, y, 0.09), w, bevel=0.003, parent=g)
        for k in range(5):
            box(f'latte{k}', (0.4, 0.08, 0.02), (0, 0.1 + k * 0.14, 0.19), w, bevel=0.003, parent=g)
        for k in range(2):
            gs = empty(f'ski{k}', (0.3 + k * 0.1, -0.15, 0)); gs.rotation_euler.x = math.radians(-8)
            box(f'ski_m{k}', (0.07, 0.015, 1.8), (0, 0, 0.9), mat('wood_peel_dark', tile=0.5), bevel=0.004, parent=gs)

# ------------------------------------------------------------ éclairage
def ampoule_nue():
    with Asset('Ampoule_Nue', 'Eclairage'):
        z = 2.4
        tube('fil', [(0, 0, z + 0.0), (0, 0, z - 0.7)], 0.004, mat('plastic_black', tile=0.1), smooth=False)
        cyl('douille', 0.018, 0.05, (0, 0, z - 0.75), mat('plastic_bakelite', tile=0.1), verts=12)
        lathe('ampoule', [(0, 0), (0.012, 0.005), (0.03, 0.04), (0.028, 0.07), (0.012, 0.09), (0, 0.095)], (0, 0, z - 0.84), mat_emit('ampoule_faible', (1.0, 0.55, 0.2), 4.0), segs=16, rot=(180, 0, 0))
        cyl('rosace', 0.05, 0.02, (0, 0, z - 0.02), mat('plastic_bakelite', tile=0.1), verts=16)

def lustre():
    with Asset('Lustre', 'Eclairage'):
        b = mat('brass'); z = 2.5
        tube('chaine', [(0, 0, z), (0, 0, z - 0.45)], 0.006, b, smooth=False)
        lathe('fut', [(0, 0), (0.06, 0.02), (0.04, 0.1), (0.02, 0.25), (0.03, 0.3), (0, 0.32)], (0, 0, z - 0.8), b, segs=16)
        for k in range(5):
            a = 2 * math.pi * k / 5
            x, y = 0.3 * math.cos(a), 0.3 * math.sin(a)
            tube(f'bras{k}', [(0, 0, z - 0.75), (x * 0.6, y * 0.6, z - 0.82), (x, y, z - 0.75), (x, y, z - 0.68)], 0.008, b)
            sh = lathe(f'tulipe{k}', [(0.02, 0), (0.06, 0.06), (0.07, 0.1)], (x, y, z - 0.7), mat_glass('verre_depoli', (0.9, 0.85, 0.75), 0.4, dirt=0.4), segs=16, close_top=False, close_bot=False)
            solidify(sh, 0.003)
            if k != 2:
                sphere(f'ampoule{k}', 0.025, (x, y, z - 0.65), mat_emit('ampoule_faible', (1.0, 0.55, 0.2), 4.0), segs=10, rings=6)
            else:  # tulipe cassée
                sh.scale.z = 0.5
        # toiles d'araignée
        cloth_drape('toile', (0.4, 0.3), (0.1, 0, z - 0.6), mat_glass('toile_araignee', (0.8, 0.8, 0.8), 0.6), sag=0.03, rot=(20, 0, 30), subdivs=6)

def applique():
    with Asset('Applique', 'Eclairage', wall=True):
        b = mat('brass')
        box('platine', (0.1, 0.02, 0.16), (0, 0, 1.8), b, bevel=0.01)
        tube('bras', [(0, -0.01, 1.78), (0, -0.12, 1.75), (0, -0.18, 1.82)], 0.008, b)
        sh = lathe('abat_jour', [(0.03, 0), (0.08, 0.1)], (0, -0.18, 1.82), mat('fabric_dirty', tile=0.2, tint=(0.75, 0.55, 0.35), tint_mix=0.6, stains=2.0), segs=24, close_top=False, close_bot=False)
        solidify(sh, 0.003)
        sphere('ampoule', 0.022, (0, -0.18, 1.86), mat_emit('ampoule_faible', (1.0, 0.55, 0.2), 4.0), segs=10, rings=6)

def lampe_petrole():
    with Asset('Lampe_Petrole', 'Eclairage'):
        lathe('reservoir', [(0, 0), (0.07, 0), (0.08, 0.02), (0.075, 0.08), (0.03, 0.11), (0.03, 0.13), (0, 0.13)], (0, 0, 0), mat_glass('verre_vert', (0.3, 0.5, 0.35), 0.1), segs=24)
        lathe('bruleur', [(0, 0), (0.035, 0), (0.04, 0.03), (0.03, 0.05), (0, 0.05)], (0, 0, 0.13), mat('brass'), segs=16)
        ch = lathe('cheminee', [(0.025, 0), (0.035, 0.03), (0.045, 0.07), (0.025, 0.14), (0.022, 0.2)], (0, 0, 0.17), mat_glass('verre_suie', (0.6, 0.55, 0.45), 0.2, dirt=0.9), segs=20, close_top=False, close_bot=False)
        solidify(ch, 0.002)
        sphere('flamme', 0.008, (0, 0, 0.21), mat_emit('flamme', (1.0, 0.55, 0.15), 15), segs=8, rings=6, scale=(1.4, 0.5, 2.2))
        tube('anse', [(-0.08, 0, 0.05), (-0.11, 0, 0.08), (-0.09, 0, 0.12)], 0.005, mat('brass'))

# ------------------------------------------------------------ trophées et décor
def tete_cerf():
    with Asset('Trophee_Cerf', 'Deco', wall=True):
        w = mat('wood_dark', tile=0.3); fur = mat('fabric_brown', tile=0.2)
        z = 1.9
        extrude_shape('ecusson', [(0.15 * math.cos(a), 0.2 * math.sin(a)) for a in [i * math.pi / 10 for i in range(20)]], 0.03, (0, 0, z), w, rot=(90, 0, 0), bevel=0.006)
        sphere('cou', 0.11, (0, -0.1, z - 0.02), fur, segs=16, rings=10, scale=(1, 1.1, 1.2))
        h = sphere('tete', 0.08, (0, -0.25, z + 0.02), fur, segs=16, rings=10, scale=(0.9, 1.6, 0.9))
        h.rotation_euler.x = math.radians(-20)
        sphere('museau', 0.04, (0, -0.37, z - 0.02), mat_color('truffe', (0.05, 0.04, 0.03), 0.4), segs=10, rings=6)
        for s in (-1, 1):
            sphere(f'oeil{s}', 0.014, (s * 0.06, -0.27, z + 0.05), mat_color('oeil_verre', (0.02, 0.015, 0.01), 0.05), segs=10, rings=6)
            cyl(f'oreille{s}', 0.03, 0.1, (s * 0.08, -0.18, z + 0.08), fur, verts=8, r2=0.008, rot=(0, s * 70, 0))
            pts = [(s * 0.04, -0.2, z + 0.08), (s * 0.15, -0.2, z + 0.25), (s * 0.22, -0.15, z + 0.45), (s * 0.2, -0.1, z + 0.6)]
            tube(f'bois{s}', pts, 0.014, mat('wood_antique', tile=0.1, tint=(0.6, 0.55, 0.45), tint_mix=0.5))
            for k, t in enumerate((0.3, 0.45)):
                tube(f'andouiller{s}{k}', [(s * (0.15 + k * 0.05), -0.18, z + t), (s * (0.1 + k * 0.05), -0.28, z + t + 0.12)], 0.009, mat('wood_antique', tile=0.1, tint=(0.6, 0.55, 0.45), tint_mix=0.5))

def peau_loup():
    """Peau de loup étendue au mur (le loup abattu par grand-père)."""
    with Asset('Peau_Loup', 'Deco', wall=True):
        fur = mat('wool', tile=0.15, tint=(0.13, 0.12, 0.11), tint_mix=1.0, stains=1.6)
        pts = [(0, 0.55), (0.12, 0.42), (0.35, 0.5), (0.3, 0.3), (0.2, 0.15), (0.22, -0.2), (0.42, -0.4), (0.3, -0.45), (0.12, -0.3),
               (0.06, -0.7), (0.0, -0.9), (-0.06, -0.7), (-0.12, -0.3), (-0.3, -0.45), (-0.42, -0.4), (-0.22, -0.2), (-0.2, 0.15), (-0.3, 0.3), (-0.35, 0.5), (-0.12, 0.42)]
        p = extrude_shape('peau', pts, 0.015, (0, 0, 1.5), fur, rot=(90, 0, 0), bevel=0.006)
        subdiv(p, 2)
        sphere('tete', 0.09, (0, -0.06, 2.12), fur, segs=16, rings=10, scale=(1, 1, 1.1))
        sphere('museau', 0.05, (0, -0.13, 2.08), fur, segs=12, rings=8, scale=(0.8, 1.4, 0.7))
        for s in (-1, 1):
            cyl(f'oreille{s}', 0.035, 0.08, (s * 0.06, -0.04, 2.2), fur, verts=8, r2=0.005)
            sphere(f'oeil{s}', 0.012, (s * 0.04, -0.13, 2.15), mat_color('oeil_jaune', (0.5, 0.35, 0.05), 0.05, emit=(0.4, 0.25, 0.02), emit_str=0.3), segs=8, rings=5)
        for k in range(10):  # crocs
            a = -0.5 + k * 0.11
            cyl(f'croc{k}', 0.004, 0.025, (a * 0.12, -0.19, 2.06 - (0.0 if k % 2 else 0.005)), mat('porcelain', tile=0.05, tint=(0.8, 0.7, 0.5), tint_mix=0.5), verts=6, r2=0.0005, rot=(180, 0, 0))
        for x, y in [(0.38, 1.1), (-0.38, 1.1), (0.32, 2.0), (-0.32, 2.0), (0, 0.6)]:
            sphere(f'clou{x}{y}', 0.008, (x, -0.015, y), mat('rust_iron', tile=0.05), segs=8, rings=4)

def fusil_mural():
    with Asset('Fusil_Mural', 'Deco', wall=True):
        w = mat('wood_walnut', tile=0.3); m = mat('iron', tile=0.3)
        z = 1.75
        for x in (-0.3, 0.3):
            box(f'crochet{x}', (0.03, 0.08, 0.05), (x, -0.04, z - 0.03), mat('wood_dark', tile=0.1), bevel=0.006)
        extrude_shape('crosse', [(-0.55, -0.02), (-0.2, 0.0), (-0.2, 0.04), (-0.55, 0.1), (-0.62, 0.08), (-0.6, -0.04)], 0.04, (0, -0.1, z), w, rot=(90, 0, 0), bevel=0.006)
        box('fut', (0.45, 0.04, 0.035), (0.03, -0.1, z + 0.02), w, bevel=0.006)
        for dy in (-0.012, 0.012):
            cyl(f'canon{dy}', 0.011, 0.7, (-0.15, -0.1 + dy, z + 0.045), m, verts=12, rot=(0, 90, 0))
        box('bascule', (0.1, 0.035, 0.05), (-0.18, -0.1, z + 0.02), m, bevel=0.006)
        tube('pontet', [(-0.22, -0.1, z - 0.0), (-0.2, -0.1, z - 0.04), (-0.15, -0.1, z - 0.04), (-0.13, -0.1, z - 0.0)], 0.004, m)
        tube('bretelle', [(-0.5, -0.12, z + 0.02), (-0.3, -0.13, z - 0.15), (0.0, -0.13, z - 0.2), (0.25, -0.12, z + 0.03)], 0.008, mat('leather', tile=0.1))

def horloge_coucou():
    with Asset('Horloge_Coucou', 'Deco', wall=True):
        w = mat('wood_dark', tile=0.3); z = 1.8
        box('boitier', (0.25, 0.14, 0.3), (0, -0.07, z), w, bevel=0.006)
        for s in (-1, 1):
            box(f'toit{s}', (0.2, 0.2, 0.02), (s * 0.08, -0.07, z + 0.2), w, bevel=0.003, rot=(0, -s * 40, 0))
        cyl('cadran', 0.08, 0.008, (0, -0.145, z - 0.02), mat('enamel_cream', tile=0.1), verts=24, rot=(90, 0, 0), origin='center')
        pv = empty('trappe', (-0.035, -0.145, z + 0.11))
        pv.rotation_euler.z = math.radians(70)
        box('trappe_m', (0.07, 0.008, 0.06), (0.035, 0, 0), w, bevel=0.002, parent=pv)
        sphere('oiseau', 0.02, (0, -0.16, z + 0.11), mat_color('bois_peint', (0.3, 0.25, 0.1), 0.6), segs=8, rings=6, scale=(0.8, 1.4, 0.9))
        for k, s in enumerate((-1, 1)):
            tube(f'chaine{k}', [(s * 0.04, -0.06, z - 0.15), (s * 0.04, -0.06, z - 0.6 - k * 0.2)], 0.0025, mat('brass'), smooth=False)
            lathe(f'pomme_pin{k}', [(0, 0), (0.02, 0.02), (0.022, 0.1), (0.01, 0.13), (0, 0.13)], (s * 0.04, -0.06, z - 0.75 - k * 0.2), mat('brass'), segs=12)
        box('balancier', (0.006, 0.004, 0.3), (0, -0.04, z - 0.3), mat('brass'), bevel=0.001)
        cyl('lentille', 0.03, 0.006, (0, -0.04, z - 0.45), mat('brass'), verts=16, rot=(90, 0, 0), origin='center')

def cadres_photos():
    """Mur de photos de famille (certaines tombées, visages grattés)."""
    with Asset('Mur_Photos', 'Deco', wall=True):
        imgs = ['photo_grand_pere', 'photo_mere_gratte', 'photo_fille_2', 'photo_pere_gratte', 'photo_fille_1_gratte', 'photo_grand_mere']
        pos = [(-0.35, 1.75, 0.22, 0.28), (0.0, 1.8, 0.18, 0.24), (0.3, 1.72, 0.2, 0.26), (-0.2, 1.45, 0.16, 0.2), (0.15, 1.42, 0.22, 0.18)]
        for i, (x, z, W, H) in enumerate(pos):
            g = empty(f'cadre{i}', (x, -0.015, z))
            g.rotation_euler.y = math.radians(random.uniform(-7, 7))
            fm = mat('wood_dark', tile=0.2) if i % 2 else mat('brass')
            box(f'cadre_m{i}', (W, 0.02, H), (0, 0, 0), fm, bevel=0.006, parent=g)
            p = plane(f'img{i}', (W - 0.04, H - 0.04), (0, -0.011, 0), mat_image(imgs[i], os.path.join(IMG, imgs[i] + '.png'), 0.4), rot=(90, 0, 0), parent=g)
            lib.after(lambda p=p: _plane_uv(p))
            sphere(f'clou{i}', 0.004, (0, 0.0, H / 2 + 0.03), mat('rust_iron', tile=0.05), segs=6, rings=4, parent=g)
        # un cadre tombé au sol, verre brisé
        g = empty('cadre_tombe', (0.2, -0.25, 0.01)); g.rotation_euler.x = math.radians(-90)
        box('cadre_tombe_m', (0.22, 0.02, 0.28), (0, 0, 0), mat('brass'), bevel=0.006, parent=g)
        p = plane('img_tombe', (0.18, 0.24), (0, -0.011, 0), mat_image('photo_grand_mere_gratte', os.path.join(IMG, 'photo_grand_mere_gratte.png'), 0.4), rot=(90, 0, 0), parent=g)
        lib.after(lambda: _plane_uv(p))
        random.seed(8)
        for k in range(9):
            pts = [(random.uniform(-0.03, 0.03), random.uniform(-0.03, 0.03)) for _ in range(3)]
            extrude_shape(f'eclat{k}', pts, 0.002, (0.2 + random.uniform(-0.25, 0.25), -0.3 + random.uniform(-0.15, 0.15), 0.001), mat_glass('verre', (0.9, 0.9, 0.9), 0.05, dirt=0.3), bevel=0)

def berceuse_boite_musique():
    with Asset('Boite_Musique', 'Chambre_Enfant'):
        w = mat('wood_walnut', tile=0.2)
        box('boite', (0.2, 0.14, 0.09), (0, 0, 0.045), w, bevel=0.006)
        pv = empty('couvercle', (0, 0.07, 0.09)); pv.rotation_euler.x = math.radians(-105)
        box('couvercle_m', (0.2, 0.14, 0.02), (0, -0.07, 0.01), w, bevel=0.006, parent=pv)
        box('miroir', (0.16, 0.1, 0.002), (0, -0.07, -0.001), mat_color('miroir_sale', (0.75, 0.75, 0.72), 0.1, 1.0, dust=0.25, dirt=0.6, stains=0.5, edge=0), bevel=0, parent=pv)
        box('velours', (0.18, 0.12, 0.004), (0, 0, 0.08), mat('velvet', tile=0.1), bevel=0.001)
        # petite danseuse... remplacée par un loup en porcelaine
        lathe('socle_fig', [(0, 0), (0.015, 0), (0.015, 0.01), (0, 0.01)], (0, 0, 0.082), mat('brass'), segs=12)
        sphere('loup_corps', 0.015, (0, 0, 0.11), mat('porcelain', tile=0.05), segs=10, rings=6, scale=(0.7, 0.7, 1.6))
        sphere('loup_tete', 0.011, (0, -0.005, 0.14), mat('porcelain', tile=0.05), segs=10, rings=6, scale=(0.8, 1.3, 0.9))
        cyl('cle_remontoir', 0.003, 0.03, (0.1, 0, 0.045), mat('brass'), verts=6, rot=(0, 90, 0), origin='bottom')
        box('cle_ailette', (0.004, 0.03, 0.015), (0.13, 0, 0.045), mat('brass'), bevel=0.002)

def build_all():
    baignoire(); lavabo(); armoire_pharmacie(); wc(); chauffe_eau(); seau_serpilliere()
    chaudiere(); etabli(); etagere_metal(); tonneau(); bidon(); outils_jardin()
    caisse_bois(); cartons(); drap_meuble(); drap_meuble('Fauteuil_Drape', 0.85, 0.85, 1.0, 'chair'); malle(); chaises_empilees(); luge_skis()
    ampoule_nue(); lustre(); applique(); lampe_petrole()
    tete_cerf(); peau_loup(); fusil_mural(); horloge_coucou(); cadres_photos(); berceuse_boite_musique()

BUILDERS = {k: v for k, v in globals().items() if callable(v) and not k.startswith('_') and k not in ('build_all',)}
