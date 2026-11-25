# -*- coding: utf-8 -*-
"""Chambres : lits (cachettes), armoires (cachettes), commode, chevet, coiffeuse, berceau, jouets..."""
import bpy, math, random, os
from mathutils import Vector
from lib import *
import lib
from salon import _cushion, _plane_uv
IMG = os.path.join(lib.TEX, 'images')

def lit_metal(name='Lit_Metal', W=1.4, L=2.0, messy=True):
    """Lit en fer forgé. Dessous dégagé (0,38 m) pour s'y cacher."""
    with Asset(name, 'Chambre'):
        fe = mat('enamel_white', tile=0.4, tint=(0.75, 0.72, 0.65), tint_mix=0.5)
        # têtes de lit en tubes
        for side, hh in ((1, 1.25), (-1, 0.95)):
            y = side * L / 2
            for s in (-1, 1):
                cyl(f'montant{side}{s}', 0.022, hh, (s * W / 2, y, 0), fe, verts=12)
                sphere(f'boule{side}{s}', 0.035, (s * W / 2, y, hh + 0.02), mat('brass'), segs=12, rings=8)
            tube(f'barre_haute{side}', [(-W / 2, y, hh - 0.04), (W / 2, y, hh - 0.04)], 0.016, fe, smooth=False)
            tube(f'barre_basse{side}', [(-W / 2, y, 0.42), (W / 2, y, 0.42)], 0.016, fe, smooth=False)
            n = 9
            for k in range(n):
                x = -W / 2 + W * (k + 1) / (n + 1)
                top = hh - 0.04 - (0.12 * math.sin(math.pi * (k + 1) / (n + 1)) if side > 0 else 0)
                tube(f'barreau{side}{k}', [(x, y, 0.42), (x, y, top)], 0.008, fe, smooth=False)
            # arc décoratif
            tube(f'arc{side}', [(-W / 2, y, hh - 0.04)] + [(-W / 2 + W * t / 10, y, hh - 0.04 + 0.15 * math.sin(math.pi * t / 10)) for t in range(1, 10)] + [(W / 2, y, hh - 0.04)], 0.012, fe)
        for s in (-1, 1):
            box(f'longeron{s}', (0.04, L, 0.1), (s * (W / 2 - 0.02), 0, 0.4), mat('rust_iron', tile=0.6), bevel=0.003)
        # sommier à ressorts visible
        box('sommier', (W - 0.06, L - 0.06, 0.05), (0, 0, 0.42), mat('rust', tile=0.5), bevel=0.003)
        # matelas taché, affaissé
        _cushion('matelas', (W - 0.08, L - 0.1, 0.18), (0, 0, 0.53), mat('mattress'), 0.08, sag=0.06)
        if messy:
            # drap froissé qui pend sur un côté (cache partiellement le dessous)
            c = plane('drap', (W + 0.9, L - 0.1), (0.25, -0.05, 0.75), mat('fabric_dirty', tile=0.6, stains=1.6), subdiv=60, rot=(0, 0, 6))
            floor = plane('sol_tmp', (6, 6), (0, 0, 0), None)
            cloth_sim(c, [obj('matelas'), floor], frames=45)
            bpy.data.objects.remove(floor)
            solidify(c, 0.005)
            _cushion('oreiller', (0.6, 0.38, 0.14), (-0.25, L / 2 - 0.3, 0.68), mat('fabric_dirty', tile=0.4, stains=1.5), 0.4, rot=(0, 0, 8))
            _cushion('oreiller2', (0.6, 0.38, 0.14), (0.35, L / 2 - 0.35, 0.67), mat('fabric_dirty', tile=0.4, stains=2.2), 0.4, rot=(0, 10, -12))
        # pot de chambre dessous
        lathe('pot', [(0, 0), (0.1, 0), (0.12, 0.12), (0.135, 0.13), (0.13, 0.135), (0.11, 0.125), (0.09, 0.01), (0, 0.01)], (0.3, 0.6, 0), mat('enamel_white', tile=0.3), segs=24)
        hang_point('cachette', (0, 0, 0.18))

def lit_bois(name='Lit_Bois', W=1.6, L=2.05):
    with Asset(name, 'Chambre'):
        w = mat('wood_walnut', tile=1.0)
        box('tete', (W + 0.06, 0.06, 1.1), (0, L / 2, 0.55), w, bevel=0.008)
        box('tete_panneau', (W - 0.1, 0.07, 0.6), (0, L / 2, 0.7), w, bevel=0.02)
        box('pied_lit', (W + 0.06, 0.06, 0.65), (0, -L / 2, 0.325), w, bevel=0.008)
        for s in (-1, 1):
            box(f'cote{s}', (0.05, L, 0.18), (s * W / 2, 0, 0.42), w, bevel=0.005)
        box('sommier', (W - 0.04, L - 0.04, 0.04), (0, 0, 0.42), mat('wood_raw', tile=0.6), bevel=0.002)
        _cushion('matelas', (W - 0.06, L - 0.08, 0.2), (0, 0, 0.54), mat('mattress'), 0.08, sag=0.05)
        # couverture en laine et édredon
        c = plane('edredon', (W + 0.3, L * 0.6), (0, -L * 0.15, 0.66), mat('floral_pale', tile=0.5), subdiv=30)
        for v in c.data.vertices:
            ox = abs(v.co.x) - W / 2
            if ox > 0: v.co.z -= ox * 1.4; v.co.x = math.copysign(W / 2 + 0.04, v.co.x)
            v.co.z += 0.05 * max(0, math.sin(v.co.x * 3 + v.co.y * 4))
        solidify(c, 0.03); subdiv(c, 1)
        _cushion('oreiller', (0.65, 0.4, 0.15), (-0.35, L / 2 - 0.3, 0.7), mat('fabric_dirty', tile=0.4), 0.4)
        _cushion('oreiller2', (0.65, 0.4, 0.15), (0.35, L / 2 - 0.3, 0.7), mat('fabric_dirty', tile=0.4), 0.4)
        hang_point('cachette', (0, 0, 0.15))

def lit_enfant():
    with Asset('Lit_Enfant', 'Chambre_Enfant'):
        w = mat('wood_peel_green', tile=0.6)
        W, L = 0.8, 1.6
        for side, hh in ((1, 0.95), (-1, 0.8)):
            box(f'tete{side}', (W + 0.06, 0.04, hh), (0, side * L / 2, hh / 2), w, bevel=0.006)
        for s in (-1, 1):
            box(f'cote{s}', (0.04, L, 0.14), (s * W / 2, 0, 0.38), w, bevel=0.004)
        _cushion('matelas', (W - 0.04, L - 0.06, 0.14), (0, 0, 0.48), mat('mattress'), 0.08, sag=0.03)
        cloth_drape('couverture', (W + 0.1, L * 0.5), (0, -0.2, 0.56), mat('wool_red'), sag=0.05, subdivs=20)
        _cushion('oreiller', (0.5, 0.3, 0.1), (0, L / 2 - 0.25, 0.6), mat('fabric_dirty', tile=0.3), 0.4)
        peluche_geo('peluche_lit', (0.15, 0.3, 0.6))
        hang_point('cachette', (0, 0, 0.12))

def berceau():
    """Berceau en bois à barreaux, vide (lore)."""
    with Asset('Berceau', 'Chambre_Enfant'):
        w = mat('wood_raw', tile=0.4, tint=(0.75, 0.7, 0.6), tint_mix=0.4)
        W, L, H = 0.6, 1.0, 0.95
        for s in (-1, 1):
            tube(f'patin{s}', [(s * W / 2, -L / 2 - 0.08, 0.06), (s * W / 2, -L / 4, 0.01), (s * W / 2, L / 4, 0.01), (s * W / 2, L / 2 + 0.08, 0.06)], 0.02, w)
        for sx in (-1, 1):
            for sy in (-1, 1):
                cyl(f'poteau{sx}{sy}', 0.022, H, (sx * W / 2, sy * L / 2, 0.02), w, verts=12)
                sphere(f'pomme{sx}{sy}', 0.03, (sx * W / 2, sy * L / 2, H + 0.03), w, segs=12, rings=8)
        for s in (-1, 1):
            for z in (0.3, H - 0.04):
                box(f'lisse{s}{z}', (0.03, L, 0.04), (s * W / 2, 0, z), w, bevel=0.004)
                box(f'lisse_b{s}{z}', (W, 0.03, 0.04), (0, s * L / 2, z), w, bevel=0.004)
            for k in range(11):
                cyl(f'barreau{s}{k}', 0.01, H - 0.34, (s * W / 2, -L / 2 + L * (k + 1) / 12, 0.32), w, verts=8, bevel=0)
            for k in range(5):
                cyl(f'barreau_b{s}{k}', 0.01, H - 0.34, (-W / 2 + W * (k + 1) / 6, s * L / 2, 0.32), w, verts=8, bevel=0)
        _cushion('matelas', (W - 0.04, L - 0.04, 0.08), (0, 0, 0.36), mat('mattress', stains=2.5), 0.1)
        # couverture repoussée et mobile cassé
        cloth_drape('couverture', (0.45, 0.4), (0.05, -0.25, 0.41), mat('wool', tile=0.2), sag=0.03, subdivs=12)
        tube('mobile_tige', [(W / 2, L / 2, H), (W / 2 - 0.05, L / 2 - 0.1, H + 0.35), (0, 0.2, H + 0.4)], 0.006, w)
        for k in range(4):
            a = k * math.pi / 2
            tube(f'fil{k}', [(0.1 * math.cos(a), 0.2 + 0.1 * math.sin(a), H + 0.38), (0.1 * math.cos(a), 0.2 + 0.1 * math.sin(a), H + 0.2 + 0.03 * k)], 0.001, mat('rope', tile=0.05), smooth=False)
            sphere(f'figurine{k}', 0.025, (0.1 * math.cos(a), 0.2 + 0.1 * math.sin(a), H + 0.18 + 0.03 * k), mat_color('bois_peint', [(0.5, 0.1, 0.08), (0.1, 0.2, 0.4), (0.6, 0.5, 0.1), (0.15, 0.3, 0.1)][k], 0.6), segs=10, rings=6)

def armoire(name='Armoire', W=1.2, H=2.0, D=0.6, m=None, mirror=True):
    """Grande armoire à deux portes (cachette) : intérieur creux, penderie, vêtements."""
    with Asset(name, 'Chambre'):
        w = m or mat('wood_dark', tile=1.0)
        t = 0.025
        box('fond', (W, t, H - 0.1), (0, D / 2 - t / 2, 0.1 + (H - 0.1) / 2), w, bevel=0.002)
        for s in (-1, 1):
            box(f'cote{s}', (t, D, H - 0.1), (s * (W / 2 - t / 2), 0, 0.1 + (H - 0.1) / 2), w, bevel=0.003)
        box('dessus', (W, D, t), (0, 0, H - t / 2), w, bevel=0.003)
        box('plancher', (W, D, t), (0, 0, 0.1 + t / 2), w, bevel=0.003)
        box('socle', (W + 0.04, D + 0.03, 0.1), (0, 0, 0.05), w, bevel=0.006)
        box('corniche', (W + 0.08, D + 0.06, 0.08), (0, 0, H + 0.04), w, bevel=0.012)
        box('fronton', (W * 0.5, 0.04, 0.12), (0, -D / 2 - 0.01, H + 0.14), w, bevel=0.01)
        dh = H - 0.16
        for k, sx in enumerate((-1, 1)):
            pv, parts = panel_door(f'porte{k}', W / 2 - 0.005, dh, 0.028, (sx * W / 4, -D / 2 - 0.014, 0.1 + 0.03 + dh / 2), w,
                                   frame=0.08, hinge='L' if sx < 0 else 'R')
            knob(f'bouton{k}', (-sx * (W / 2 - 0.05) * 0 + (W / 2 - 0.04) * (1 if sx < 0 else -1), -0.03, 0.05), axis='-Y', parent=pv)
            if mirror and k == 1:
                gl = box('miroir_porte', (W / 2 - 0.2, 0.006, dh - 0.3), (-(W / 4), -0.02, 0), mat_color('miroir_sale', (0.75, 0.75, 0.72), 0.1, 1.0, dust=0.25, dirt=0.6, stains=0.5, edge=0), bevel=0.003, parent=pv)
        # porte gauche entrouverte (on voit l'intérieur sombre)
        obj('porte0').rotation_euler.z = math.radians(25)
        # penderie : tringle + cintres + vêtements
        tube('tringle', [(-W / 2 + 0.03, 0, H - 0.2), (W / 2 - 0.03, 0, H - 0.2)], 0.01, mat('brass'), smooth=False)
        cols = ['fabric_brown', 'fabric_grey', 'velvet', 'floral_pale', 'wool_red']
        for i in range(5):
            x = -W / 2 + 0.15 + i * (W - 0.3) / 4
            tube(f'cintre{i}', [(x - 0.2, 0, H - 0.27), (x, 0, H - 0.23), (x + 0.2, 0, H - 0.27)], 0.005, mat('wood_raw', tile=0.1), smooth=False)
            v = plane(f'vetement{i}', (0.42, 0.9 + 0.2 * (i % 2)), (x, 0, H - 0.27 - (0.45 + 0.1 * (i % 2))), mat(cols[i], tile=0.4), rot=(90, 0, 90 + random.uniform(-10, 10)), subdiv=12)
            for vv in v.data.vertices:
                vv.co.z += 0.03 * math.sin(vv.co.x * 12 + i) * (0.5 - vv.co.y)
            solidify(v, 0.06)
        box('etagere_haute', (W - 0.06, D - 0.04, 0.02), (0, 0, H - 0.12), w, bevel=0.002)
        # chaussures au fond
        for i in range(2):
            sphere(f'chaussure{i}', 0.06, (-0.2 + i * 0.12, 0.05, 0.16), mat('leather_black', tile=0.2), segs=12, rings=6, scale=(0.6, 1.7, 0.6))
        hang_point('cachette', (0, 0, 0.95))

def armoire_petite():
    armoire('Armoire_Une_Porte', 0.75, 1.9, 0.55, mat('wood_peel_dark'), mirror=False)

def commode(name='Commode', W=1.0, H=0.85, D=0.5, m=None):
    with Asset(name, 'Chambre'):
        w = m or mat('wood_walnut', tile=0.8)
        box('corps', (W, D, H - 0.08), (0, 0, 0.08 + (H - 0.08) / 2), w, bevel=0.004)
        box('plateau', (W + 0.03, D + 0.02, 0.03), (0, 0, H + 0.015), w, bevel=0.008)
        legs4('pied', W - 0.04, D - 0.04, 0.1, 0.025, w, inset=0.02, taper=0.6)
        n = 4; dh = (H - 0.12) / n
        for k in range(n):
            z = 0.1 + dh * (k + 0.5)
            d = drawer(f'tiroir{k}', W - 0.06, dh - 0.02, D - 0.04, (0, -D / 2 - 0.01, z), w, handle='bar')
            if k == 1: d.location.y -= 0.18  # tiroir tiré
        # objets sur la commode
        cloth_drape('napperon', (0.6, 0.35), (0, 0, H + 0.032), mat('wool', tile=0.1), sag=0.003, subdivs=8)
        lathe('boite_bijoux', [(0, 0), (0.06, 0), (0.06, 0.05), (0.0, 0.05)], (0.3, 0.05, H + 0.035), mat('velvet', tile=0.1), segs=6)
        photo_cadre_geo('photo_commode', (-0.25, 0.08, H + 0.03), 'photo_grand_mere_gratte')

def photo_cadre_geo(name, loc, img, W=0.1, H=0.14):
    g = empty(name, loc)
    g.rotation_euler.x = math.radians(-12)
    box(name + '_cadre', (W, 0.012, H), (0, 0, H / 2), mat('brass'), bevel=0.003, parent=g)
    p = plane(name + '_img', (W - 0.02, H - 0.02), (0, -0.007, H / 2), mat_image(img, os.path.join(IMG, img + '.png'), 0.4), rot=(90, 0, 0), parent=g)
    lib.after(lambda: _plane_uv(p))
    box(name + '_pied', (0.02, 0.004, H * 0.8), (0, 0.035, H * 0.38), mat('cardboard', tile=0.1), rot=(-25, 0, 0), bevel=0.001, parent=g)

def chevet(name='Table_Chevet'):
    with Asset(name, 'Chambre'):
        w = mat('wood_walnut', tile=0.5)
        box('corps', (0.45, 0.38, 0.5), (0, 0, 0.15 + 0.25), w, bevel=0.004)
        box('plateau', (0.48, 0.4, 0.025), (0, 0, 0.66), w, bevel=0.006)
        legs4('pied', 0.42, 0.34, 0.15, 0.018, w, inset=0.02, taper=0.6)
        drawer('tiroir', 0.4, 0.12, 0.34, (0, -0.2, 0.56), w)
        panel_door('porte', 0.4, 0.3, 0.02, (0, -0.2, 0.32), w, frame=0.04)
        # lampe de chevet, verre d'eau, médicaments, bible
        lampe_chevet_geo((-0.08, 0.05, 0.672))
        lathe('verre', [(0, 0), (0.03, 0), (0.035, 0.1), (0.032, 0.1), (0.027, 0.004), (0, 0.004)], (0.14, -0.05, 0.672), mat_glass('verre', (0.9, 0.9, 0.9), 0.1, dirt=0.8), segs=16, close_top=False)
        for k in range(3):
            lathe(f'fiole{k}', [(0, 0), (0.015, 0), (0.016, 0.06), (0.008, 0.07), (0.008, 0.08), (0, 0.08)], (0.13 + k * 0.03, 0.1, 0.672), mat_glass('verre_brun', (0.35, 0.18, 0.06), 0.15), segs=12)
        box('bible', (0.12, 0.18, 0.04), (0.1, -0.08, 0.692), mat('leather_black', tile=0.2), bevel=0.004, rot=(0, 0, 15))

def lampe_chevet_geo(loc):
    x, y, z = loc
    lathe('lampe_pied', [(0, 0), (0.07, 0), (0.065, 0.02), (0.02, 0.03), (0.05, 0.12), (0.045, 0.2), (0.012, 0.22), (0.01, 0.3), (0, 0.3)], loc, mat('porcelain', tile=0.2), segs=24)
    sh = lathe('abat_jour', [(0.16, 0), (0.09, 0.16)], (x, y, z + 0.24), mat('fabric_dirty', tile=0.3, tint=(0.75, 0.55, 0.35), tint_mix=0.6, stains=2.0), segs=32, close_top=False, close_bot=False)
    solidify(sh, 0.003)
    sh.rotation_euler = (math.radians(6), 0, 0)
    lathe('ampoule', [(0, 0), (0.01, 0.01), (0.025, 0.04), (0.02, 0.065), (0, 0.07)], (x, y, z + 0.27), mat_emit('ampoule_chaude', (1.0, 0.6, 0.25), 3.0), segs=12)

def lampe_chevet():
    with Asset('Lampe_Chevet', 'Chambre'):
        lampe_chevet_geo((0, 0, 0))

def coiffeuse():
    with Asset('Coiffeuse', 'Chambre'):
        w = mat('wood_walnut', tile=0.6)
        box('plateau', (1.0, 0.45, 0.03), (0, 0, 0.75), w, bevel=0.006)
        for s in (-1, 1):
            box(f'caisson{s}', (0.3, 0.42, 0.6), (s * 0.34, 0, 0.44), w, bevel=0.004)
            for k in range(3):
                drawer(f'tiroir{s}{k}', 0.26, 0.17, 0.38, (s * 0.34, -0.22, 0.65 - k * 0.19), w)
            legs4(f'pied{s}', 0.26, 0.38, 0.14, 0.015, w, inset=0.02)
            for o in list(lib._ctx['coll'].objects):
                if o.name.startswith(f'pied{s}_leg'): o.location.x += s * 0.34
        # triple miroir
        g = mat_color('miroir_sale', (0.75, 0.75, 0.72), 0.1, 1.0, dust=0.25, dirt=0.6, stains=0.5, edge=0)
        box('miroir_centre_cadre', (0.5, 0.03, 0.7), (0, 0.18, 1.12), w, bevel=0.01)
        box('miroir_centre', (0.44, 0.006, 0.64), (0, 0.163, 1.12), g, bevel=0.003)
        for s in (-1, 1):
            pv = empty(f'volet{s}', (s * 0.25, 0.18, 1.1))
            pv.rotation_euler.z = math.radians(-s * 35)
            box(f'volet_cadre{s}', (0.25, 0.03, 0.55), (s * 0.125, 0, 0), w, bevel=0.008, parent=pv)
            box(f'volet_glace{s}', (0.2, 0.006, 0.5), (s * 0.125, -0.017, 0), g, bevel=0.002, parent=pv)
        # flacons, brosse, poudrier
        for k in range(4):
            lathe(f'flacon{k}', [(0, 0), (0.025, 0), (0.03, 0.05), (0.012, 0.09), (0.012, 0.11), (0, 0.11)], (-0.3 + k * 0.07, 0.05, 0.765), mat_glass('verre_parfum', [(0.8, 0.5, 0.6), (0.5, 0.7, 0.8), (0.9, 0.8, 0.5), (0.6, 0.8, 0.6)][k], 0.1), segs=16)
        box('brosse', (0.06, 0.2, 0.025), (0.25, -0.05, 0.778), mat('wood_dark', tile=0.1), bevel=0.01, rot=(0, 0, 30))
        cyl('poudrier', 0.04, 0.02, (0.1, -0.1, 0.765), mat('brass'), verts=20, bevel=0.004)
        # tabouret capitonné
        _cushion('pouf', (0.4, 0.32, 0.12), (0, -0.55, 0.45), mat('velvet', tile=0.3), 0.3)
        legs4('pouf_pied', 0.36, 0.28, 0.4, 0.015, w, inset=0.02)
        for o in list(lib._ctx['coll'].objects):
            if o.name.startswith('pouf_pied_leg'): o.location.y -= 0.55

def machine_coudre():
    with Asset('Machine_Coudre', 'Chambre'):
        fe = mat('iron', tile=0.5)
        # pied en fonte à pédale (style Singer générique)
        for s in (-1, 1):
            extrude_shape(f'pied{s}', [(-0.22, 0), (0.22, 0), (0.15, 0.1), (0.05, 0.65), (-0.05, 0.65), (-0.15, 0.1)], 0.03, (s * 0.38, 0, 0), fe, rot=(90, 0, 90), bevel=0.004)
        box('pedale', (0.6, 0.3, 0.02), (0, -0.02, 0.12), fe, bevel=0.004, rot=(8, 0, 0))
        cyl('volant', 0.15, 0.02, (0.36, 0.05, 0.35), fe, verts=24, rot=(0, 90, 0), origin='center')
        box('plateau', (0.9, 0.45, 0.03), (0, 0, 0.75), mat('wood_dark', tile=0.6), bevel=0.006)
        # machine
        b = mat_color('peinture_noire', (0.02, 0.02, 0.02), 0.35, edge=0.6, wear=(0.4, 0.35, 0.25))
        box('socle_machine', (0.38, 0.18, 0.05), (0, 0, 0.79), b, bevel=0.01)
        box('colonne', (0.09, 0.12, 0.25), (0.13, 0, 0.94), b, bevel=0.03)
        box('bras', (0.35, 0.1, 0.09), (-0.0, 0, 1.03), b, bevel=0.035)
        box('tete', (0.08, 0.1, 0.16), (-0.16, 0, 0.96), b, bevel=0.025)
        cyl('aiguille', 0.002, 0.06, (-0.17, -0.02, 0.82), mat('chrome'), verts=6, bevel=0)
        cyl('volant_main', 0.06, 0.03, (0.2, 0, 1.02), mat('chrome'), verts=20, rot=(0, 90, 0), origin='center')
        cyl('bobine', 0.015, 0.04, (0.0, 0, 1.075), mat_color('fil_rouge', (0.5, 0.03, 0.02), 0.8), verts=12)
        box('motif_or', (0.12, 0.002, 0.03), (0, -0.051, 1.03), mat('brass'), bevel=0)
        # tissu en cours de couture
        cloth_drape('tissu', (0.4, 0.5), (-0.2, -0.05, 0.775), mat('floral', tile=0.3), sag=0.02, subdivs=12)

def cheval_bascule():
    with Asset('Cheval_Bascule', 'Chambre_Enfant'):
        w = mat('wood_peel_dark', tile=0.4)
        paint = mat_color('peinture_blanche', (0.62, 0.57, 0.47), 0.6, edge=0.8, wear=(0.3, 0.2, 0.12), stains=2.2)
        for s in (-1, 1):
            tube(f'patin{s}', [(s * 0.16, -0.55 + i * 0.1, 0.03 + 0.08 * ((i - 5) / 5) ** 2) for i in range(11)], 0.02, w)
        for sx in (-1, 1):
            for sy in (-1, 1):
                c = cyl(f'patte{sx}{sy}', 0.025, 0.36, (sx * 0.1, sy * 0.25, 0.05), paint, verts=10)
                c.rotation_euler = (math.radians(sy * 12), math.radians(-sx * 10), 0)
        sphere('corps', 0.2, (0, 0, 0.5), paint, segs=24, rings=14, scale=(0.72, 1.55, 0.72))
        nk = tube('cou', [(0, -0.2, 0.55), (0, -0.28, 0.68), (0, -0.33, 0.8)], 0.075, paint, taper=0.75)
        hd = lathe('tete', [(0.0, 0.0), (0.045, 0.01), (0.07, 0.06), (0.075, 0.12), (0.06, 0.18), (0.04, 0.2), (0.0, 0.205)], (0, -0.33, 0.86), paint, segs=16, rot=(118, 0, 0))
        for v in hd.data.vertices: v.co.x *= 0.75
        for s_ in (-1, 1):
            sphere(f'oeil{s_}', 0.016, (s_ * 0.05, -0.4, 0.86), mat_color('oeil_noir', (0.01, 0.01, 0.01), 0.15), segs=10, rings=6)
            sphere(f'naseau{s_}', 0.01, (s_ * 0.025, -0.53, 0.77), mat_color('trou', (0.0, 0.0, 0.0), 1.0, dust=0, dirt=0), segs=8, rings=5)
            cyl(f'oreille{s_}', 0.022, 0.07, (s_ * 0.035, -0.32, 0.9), paint, verts=8, r2=0.004, rot=(-15, s_ * 15, 0))
        box('bride', (0.13, 0.012, 0.03), (0, -0.46, 0.83), mat('leather', tile=0.1), bevel=0.004, rot=(25, 0, 0))
        # crinière en laine, selle en cuir, rênes
        for k in range(10):
            sphere(f'criniere{k}', 0.03, (0, -0.22 - k * 0.018, 0.72 + k * 0.012), mat('wool', tile=0.1, tint=(0.1, 0.08, 0.06), tint_mix=0.9), segs=8, rings=5, scale=(0.6, 1, 1.2))
        box('selle', (0.3, 0.3, 0.04), (0, 0.02, 0.66), mat('leather', tile=0.2), bevel=0.015)
        tube('renes', [(-0.07, -0.5, 0.8), (-0.12, -0.3, 0.7), (0, -0.15, 0.7), (0.12, -0.3, 0.7), (0.07, -0.5, 0.8)], 0.005, mat('leather', tile=0.1))
        tube('queue', [(0, 0.3, 0.55), (0, 0.38, 0.5), (0, 0.42, 0.35)], 0.025, mat('wool', tile=0.1, tint=(0.1, 0.08, 0.06), tint_mix=0.9))

def poupee():
    """Poupée de porcelaine assise, tête penchée, un œil manquant, visage fêlé."""
    with Asset('Poupee', 'Chambre_Enfant'):
        skin = mat('porcelain', tile=0.08, tint=(0.8, 0.66, 0.56), tint_mix=0.85, stains=2.2, dirt=0.9)
        dress = mat('velvet_green', tile=0.15)
        lace = mat('fabric_dirty', tile=0.06, tint=(0.8, 0.75, 0.62), tint_mix=0.5, stains=2.0)
        hair = mat('wool', tile=0.05, tint=(0.22, 0.12, 0.05), tint_mix=1.0, tint_blend='MULTIPLY')
        # jupe évasée posée au sol, plissée
        sk = lathe('jupe', [(0.0, 0.0), (0.16, 0.0), (0.155, 0.02), (0.1, 0.09), (0.055, 0.15), (0.0, 0.155)], (0, 0, 0), dress, segs=40)
        for v in sk.data.vertices:
            ang = math.atan2(v.co.y, v.co.x); f = 1 + 0.07 * math.sin(ang * 9) * (1 - v.co.z / 0.155)
            v.co.x *= f; v.co.y *= f * 1.15
        lathe('jupon', [(0.0, 0.0), (0.165, 0.0), (0.168, 0.012), (0.0, 0.012)], (0, -0.01, 0.0), lace, segs=40)
        # buste
        lathe('buste', [(0.0, 0.13), (0.055, 0.14), (0.06, 0.2), (0.045, 0.25), (0.02, 0.27), (0.0, 0.27)], (0, 0.01, 0), dress, segs=20)
        lathe('col', [(0.018, 0.255), (0.06, 0.25), (0.055, 0.262), (0.015, 0.27)], (0, 0.01, 0), lace, segs=20)
        # jambes tendues vers l'avant, chaussures noires
        for s in (-1, 1):
            cyl(f'jambe{s}', 0.016, 0.16, (s * 0.04, -0.06, 0.02), skin, verts=10, rot=(90, 0, s * 8))
            sphere(f'chaussure{s}', 0.024, (s * 0.04 - s * 0.02, -0.225, 0.022), mat('leather_black', tile=0.05), segs=12, rings=8, scale=(0.8, 1.4, 0.8))
            # bras le long du corps, mains sur la jupe
            arm = cyl(f'bras{s}', 0.013, 0.13, (s * 0.065, 0.0, 0.24), skin, verts=10, rot=(165, s * -18, 0))
            sphere(f'main{s}', 0.016, (s * 0.085, -0.04, 0.115), skin, segs=10, rings=6, scale=(0.8, 1.2, 0.6))
            cyl(f'manche{s}', 0.024, 0.05, (s * 0.062, 0.0, 0.245), dress, verts=12, rot=(165, s * -18, 0))
        # tête penchée (pivot au cou)
        hd = empty('tete_pivot', (0, 0.01, 0.27)); hd.rotation_euler = (math.radians(14), math.radians(-18), math.radians(8))
        sphere('tete', 0.07, (0, 0, 0.065), skin, segs=24, rings=16, scale=(0.92, 0.9, 1.0), parent=hd)
        # œil de verre bleu + orbite vide
        sphere('oeil', 0.015, (0.026, -0.058, 0.072), mat_color('oeil_verre', (0.12, 0.25, 0.38), 0.05), segs=12, rings=8, parent=hd)
        sphere('pupille', 0.006, (0.027, -0.072, 0.072), mat_color('pupille', (0.0, 0.0, 0.0), 0.1), segs=8, rings=6, parent=hd)
        sphere('orbite', 0.015, (-0.026, -0.057, 0.072), mat_color('trou', (0.0, 0.0, 0.0), 1.0, dust=0, dirt=0), segs=12, rings=8, parent=hd)
        for s in (-1, 1):  # paupières lourdes
            sphere(f'paupiere{s}', 0.017, (s * 0.026, -0.054, 0.081), skin, segs=10, rings=6, scale=(1.1, 0.8, 0.5), parent=hd)
            sphere(f'joue{s}', 0.014, (s * 0.04, -0.05, 0.045), mat('porcelain', tile=0.05, tint=(0.75, 0.4, 0.35), tint_mix=0.6), segs=10, rings=6, scale=(1, 0.5, 0.7), parent=hd)
        sphere('bouche', 0.009, (0, -0.064, 0.037), mat_color('levres', (0.35, 0.04, 0.04), 0.4), segs=8, rings=4, scale=(1.4, 0.5, 0.6), parent=hd)
        for k, (ang, L, x) in enumerate([(25, 0.05, -0.02), (-40, 0.035, -0.01), (70, 0.03, -0.035)]):
            box(f'fel{k}', (0.0015, 0.004, L), (x, -0.064 + 0.002 * k, 0.09 - 0.01 * k), mat_color('fissure', (0.04, 0.03, 0.03), 0.8), bevel=0, rot=(0, ang, 0), parent=hd)
        # perruque : calotte + anglaises
        sphere('calotte', 0.072, (0, 0.022, 0.092), hair, segs=20, rings=12, scale=(1.0, 0.92, 0.85), parent=hd)
        for k in range(9):
            a = math.radians(-120 + k * 30) if k < 9 else 0
            if -60 < math.degrees(a) < 60 and k not in (0, 8): pass
            x, y = 0.07 * math.sin(a + math.pi), 0.07 * math.cos(a + math.pi) * 0.6 + 0.02
            pts = [(x + 0.012 * math.cos(t * 2.2), y + 0.012 * math.sin(t * 2.2), 0.06 - t * 0.022) for t in range(7)]
            tube(f'anglaise{k}', pts, 0.008, hair, parent=hd)
        lathe('noeud', [(0, 0), (0.02, 0.0), (0.0, 0.015)], (0.04, 0.03, 0.13), mat_color('ruban', (0.35, 0.05, 0.04), 0.5), segs=6, parent=hd)

def peluche_geo(name, loc, scale=1.0):
    """Peluche-loup recousue (objet de lore / rituel possible)."""
    f = mat('wool', tile=0.08, tint=(0.16, 0.15, 0.14), tint_mix=1.0, stains=1.8)
    x, y, z = loc; s = scale
    sphere(name + '_corps', 0.08 * s, (x, y, z + 0.08 * s), f, segs=14, rings=10, scale=(1, 0.85, 1.1))
    sphere(name + '_tete', 0.065 * s, (x, y - 0.02 * s, z + 0.2 * s), f, segs=14, rings=10)
    sphere(name + '_museau', 0.035 * s, (x, y - 0.085 * s, z + 0.185 * s), f, segs=12, rings=8, scale=(0.75, 1.9, 0.65))
    sphere(name + '_truffe', 0.012 * s, (x, y - 0.15 * s, z + 0.195 * s), mat_color('truffe', (0.02, 0.02, 0.02), 0.3), segs=8, rings=5)
    for k in (-1, 1):
        cyl(name + f'_oreille{k}', 0.022 * s, 0.07 * s, (x + k * 0.035 * s, y + 0.01 * s, z + 0.24 * s), f, verts=8, r2=0.002 * s, rot=(-10, k * 12, 0))
        sphere(name + f'_patte{k}', 0.03 * s, (x + k * 0.07 * s, y - 0.03 * s, z + 0.1 * s), f, segs=10, rings=6, scale=(0.8, 0.8, 1.4))
        sphere(name + f'_pied{k}', 0.032 * s, (x + k * 0.045 * s, y - 0.05 * s, z + 0.025 * s), f, segs=10, rings=6, scale=(0.9, 1.3, 0.8))
    # yeux-boutons dépareillés, couture
    cyl(name + '_oeil1', 0.012 * s, 0.006 * s, (x - 0.025 * s, y - 0.062 * s, z + 0.215 * s), mat_color('bouton_noir', (0.02, 0.02, 0.02), 0.3), verts=12, rot=(90, 0, 0), origin='center')
    cyl(name + '_oeil2', 0.016 * s, 0.006 * s, (x + 0.025 * s, y - 0.06 * s, z + 0.215 * s), mat_color('bouton_rouge', (0.4, 0.04, 0.03), 0.3), verts=12, rot=(90, 0, 0), origin='center')
    for k in range(6):
        box(name + f'_point{k}', (0.002 * s, 0.003 * s, 0.012 * s), (x - 0.03 * s + k * 0.012 * s, y - 0.07 * s, z + 0.1 * s + 0.005 * s * (k % 2)), mat_color('fil_rouge', (0.5, 0.03, 0.02), 0.8), bevel=0, rot=(0, 30 if k % 2 else -30, 0))
    for o in list(lib._ctx['coll'].objects):
        if o.type == 'MESH' and o.name.startswith(name + '_') and '_point' not in o.name and '_oeil' not in o.name:
            subdiv(o, 1)
    sphere(name + '_rembourrage', 0.02 * s, (x + 0.05 * s, y - 0.05 * s, z + 0.12 * s), mat_color('rembourrage', (0.6, 0.55, 0.45), 0.95, dust=0.3), segs=8, rings=5)

def peluche_loup():
    with Asset('Peluche_Loup', 'Chambre_Enfant'):
        peluche_geo('peluche', (0, 0, 0), 1.3)

def jouets():
    with Asset('Jouets_Sol', 'Chambre_Enfant'):
        cols = [(0.5, 0.08, 0.06), (0.1, 0.2, 0.45), (0.6, 0.5, 0.08), (0.12, 0.35, 0.12)]
        random.seed(4)
        for k in range(7):  # cubes alphabet
            box(f'cube{k}', (0.06, 0.06, 0.06), (random.uniform(-0.3, 0.3), random.uniform(-0.2, 0.2), 0.03), mat_color('bois_peint', cols[k % 4], 0.6, edge=0.8, wear=(0.5, 0.4, 0.28)), bevel=0.006, rot=(0, 0, random.uniform(0, 90)))
        # toupie et petite voiture en fer blanc
        lathe('toupie', [(0, 0), (0.01, 0.01), (0.07, 0.06), (0.06, 0.09), (0.015, 0.1), (0.008, 0.16), (0, 0.16)], (0.35, 0.15, 0), mat('enamel_green', tile=0.1), segs=24, rot=(0, 70, 0))
        box('voiture', (0.16, 0.07, 0.05), (-0.35, 0.15, 0.04), mat('enamel_white', tile=0.1, tint=(0.5, 0.08, 0.06), tint_mix=0.8), bevel=0.012)
        box('voiture_toit', (0.08, 0.06, 0.04), (-0.36, 0.15, 0.08), mat('enamel_white', tile=0.1, tint=(0.5, 0.08, 0.06), tint_mix=0.8), bevel=0.012)
        for sx in (-1, 1):
            for sy in (-1, 1):
                cyl(f'roue{sx}{sy}', 0.018, 0.012, (-0.35 + sx * 0.05, 0.15 + sy * 0.04, 0.018), mat('plastic_black', tile=0.05), verts=12, rot=(90, 0, 0), origin='center')
        # dessins d'enfant au sol
        for k in range(2):
            p = plane(f'dessin{k}', (0.3, 0.21), (0.05 + k * 0.25, -0.35 + k * 0.08, 0.002), mat_image(f'dessin_loup_{k + 1}', os.path.join(IMG, f'dessin_loup_{k + 1}.png'), 0.8), rot=(0, 0, 10 - k * 25), subdiv=3)
            lib.after(lambda p=p: _plane_uv(p))
        for k in range(4):  # crayons
            cyl(f'crayon{k}', 0.004, 0.1, (0.15 + k * 0.02, -0.15, 0.004), mat_color('crayon', cols[k], 0.5), verts=6, rot=(0, 90, 20 + k * 30), origin='center', bevel=0)

def valise():
    with Asset('Valise', 'Grenier'):
        l = mat('leather', tile=0.4)
        box('valise', (0.7, 0.22, 0.48), (0, 0, 0.24), l, bevel=0.02, segs=3)
        for s in (-1, 1):
            box(f'sangle{s}', (0.04, 0.23, 0.49), (s * 0.2, 0, 0.24), mat('leather_black', tile=0.2), bevel=0.003)
            box(f'fermoir{s}', (0.04, 0.02, 0.03), (s * 0.15, -0.115, 0.46), mat('brass'), bevel=0.003)
        tube('poignee', [(-0.08, 0, 0.48), (-0.07, 0, 0.53), (0.07, 0, 0.53), (0.08, 0, 0.48)], 0.012, l)
        for sx in (-1, 1):
            for sz in (0, 1):
                box(f'coin{sx}{sz}', (0.05, 0.225, 0.05), (sx * 0.33, 0, 0.02 + sz * 0.44), mat('brass'), bevel=0.008)

def mannequin():
    with Asset('Mannequin_Couture', 'Grenier'):
        lathe('pied', [(0, 0), (0.2, 0), (0.18, 0.03), (0.02, 0.05), (0.015, 0.8), (0, 0.8)], (0, 0, 0), mat('wood_black', tile=0.3), segs=20)
        tor = lathe('buste', [(0.0, 0.75), (0.11, 0.76), (0.15, 0.85), (0.13, 1.0), (0.16, 1.15), (0.17, 1.25), (0.14, 1.35), (0.06, 1.42), (0.04, 1.48), (0.05, 1.5), (0.0, 1.5)], (0, 0, 0), mat('fabric_grey', tile=0.2, stains=2.0), segs=24)
        for v in tor.data.vertices:
            v.co.y *= 0.72
        # tissu épinglé
        cloth_drape('tissu', (0.4, 0.5), (0.05, -0.1, 1.15), mat('velvet', tile=0.2), sag=0.03, rot=(80, 0, 15), subdivs=12)

def build_all():
    lit_metal(); lit_bois(); lit_enfant(); berceau(); armoire(); armoire_petite(); commode(); commode('Commode_Peinte', 0.9, 0.8, 0.45, mat('wood_peel_green'))
    chevet(); lampe_chevet(); coiffeuse(); machine_coudre(); cheval_bascule(); poupee(); peluche_loup(); jouets(); valise(); mannequin()

BUILDERS = {k: v for k, v in globals().items() if callable(v) and not k.startswith('_') and k not in ('build_all',)}
