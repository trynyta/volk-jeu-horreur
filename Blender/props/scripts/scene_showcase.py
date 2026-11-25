# -*- coding: utf-8 -*-
"""Scènes de démonstration : pièces meublées avec les props, éclairage nuit + lampe torche.
blender -b --factory-startup --python scene_showcase.py -- <scene> <out.png> [samples]"""
import bpy, sys, os, math, random
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from mathutils import Vector, Euler
import lib
from lib import Asset
import salon, chambre, cuisine, annexes, petits, divers, items, jardin, extras

def place(fn, loc, rotz=0, *a, **k):
    n = len(Asset.registry)
    fn(*a, **k)
    r = Asset.registry[-1].root
    r.location = loc; r.rotation_euler.z = math.radians(rotz)
    return r

def room(W, D, H, wall='wallpaper', floor='wood_floor', window=None):
    lib._ctx['coll'] = lib.collection('PIECE'); lib._ctx['root'] = None
    f = lib.plane('sol', (W, D), (0, 0, 0), lib.mat(floor)); lib.finish(f)
    c = lib.plane('plafond', (W, D), (0, 0, H), lib.mat('plaster', stains=2.5), rot=(180, 0, 0)); lib.finish(c)
    for nm, sz, lc in [('mur_n', (W, 0.1, H), (0, D / 2 + 0.05, H / 2)), ('mur_s', (W, 0.1, H), (0, -D / 2 - 0.05, H / 2)),
                       ('mur_o', (0.1, D, H), (-W / 2 - 0.05, 0, H / 2)), ('mur_e', (0.1, D, H), (W / 2 + 0.05, 0, H / 2))]:
        o = lib.box(nm, sz, lc, lib.mat(wall, stains=1.6), bevel=0); lib.finish(o)
    for nm, sz, lc in [('pl_n', (W, 0.02, 0.12), (0, D / 2 - 0.01, 0.06)), ('pl_o', (0.02, D, 0.12), (-W / 2 + 0.01, 0, 0.06)), ('pl_e', (0.02, D, 0.12), (W / 2 - 0.01, 0, 0.06))]:
        o = lib.box(nm, sz, lc, lib.mat('wood_dark'), bevel=0.003); lib.finish(o)
    lib._ctx['coll'] = None

def setup_render(samples, res=(1600, 900)):
    sc = lib.gpu_cycles(samples)
    sc.render.resolution_x, sc.render.resolution_y = res
    vs = sc.view_settings
    try: vs.view_transform = 'AgX'; vs.look = 'AgX - Medium High Contrast'
    except Exception: pass
    w = bpy.data.worlds.new('nuit'); sc.world = w
    try: w.use_nodes = True
    except Exception: pass
    w.node_tree.nodes['Background'].inputs['Color'].default_value = (0.006, 0.008, 0.014, 1)
    sc.cycles.max_bounces = 6
    return sc

def light(kind, loc, rot, energy, color, size=0.1, spot=None, blend=0.5):
    d = bpy.data.lights.new('L', kind); d.energy = energy; d.color = color
    if kind == 'AREA': d.size = size
    else: d.shadow_soft_size = size
    if spot: d.spot_size = math.radians(spot); d.spot_blend = blend
    o = bpy.data.objects.new('L', d); bpy.context.scene.collection.objects.link(o)
    o.location = loc; o.rotation_euler = [math.radians(a) for a in rot]
    return o

def fog(W, D, H, density=0.02):
    lib._ctx['coll'] = lib.collection('PIECE')
    v = lib.box('brouillard', (W - 0.1, D - 0.1, H - 0.1), (0, 0, H / 2), None, bevel=0)
    m = bpy.data.materials.new('fog')
    try: m.use_nodes = True
    except Exception: pass
    nt = m.node_tree; nt.nodes.clear()
    out = nt.nodes.new('ShaderNodeOutputMaterial'); vol = nt.nodes.new('ShaderNodeVolumePrincipled')
    vol.inputs['Density'].default_value = density; vol.inputs['Color'].default_value = (0.8, 0.82, 0.85, 1)
    nt.links.new(vol.outputs[0], out.inputs['Volume'])
    v.data.materials.append(m)
    lib._ctx['coll'] = None

def camera(loc, target, lens=26):
    cd = bpy.data.cameras.new('cam'); cd.lens = lens
    c = bpy.data.objects.new('cam', cd); bpy.context.scene.collection.objects.link(c)
    c.location = loc
    c.rotation_euler = (Vector(target) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
    bpy.context.scene.camera = c
    return c

def flashlight_from(cam, target, energy=900, cone=34):
    right = cam.matrix_world.to_3x3() @ Vector((1, 0, 0))
    p = cam.location + right * 0.25 - Vector((0, 0, 0.25))
    o = light('SPOT', p, (0, 0, 0), energy, (1.0, 0.92, 0.78), 0.02, cone, 0.35)
    o.rotation_euler = (Vector(target) - p).to_track_quat('-Z', 'Y').to_euler()
    return o

def scene_salon():
    random.seed(1)
    W, D, H = 6.0, 5.0, 2.7
    room(W, D, H)
    place(salon.canape, (-0.6, 2.05, 0), 0)
    place(salon.fauteuil, (-2.3, 0.6, 0), -110)
    place(salon.table_basse, (-0.6, 0.9, 0), 4)
    place(salon.tele, (-0.4, -0.9, 0), 180)
    place(salon.horloge, (2.6, 2.3, 0), 0)
    place(salon.tapis_sol, (-0.6, 0.9, 0), 3)
    place(salon.tapis_mural, (-0.6, 2.49, 0.1), 0)
    place(salon.lampadaire, (1.0, 2.1, 0), 0)
    place(salon.tableau, (2.97, 0.3, 0), -90, 'Tableau_Femme', 'tableau_femme', 0.45, 0.56, 'gilt', -4)
    place(annexes.cadres_photos, (-2.99, -0.8, 0), 90)
    place(salon.chaise, (1.5, 0.2, 0), 0, 'Chaise_Renversee', fallen=True)
    place(salon.icone_coin, (-2.97, 2.47, 0), 0)
    place(petits.gravats, (1.6, -0.6, 0), 0)
    place(petits.papier_peint_arrache, (1.4, 2.49, 0), 0)
    place(petits.journaux, (0.6, 0.6, 0), 20)
    place(annexes.drap_meuble, (-2.3, -1.7, 0), 15, 'Fauteuil_Drape', 0.85, 0.85, 1.0, 'chair')
    place(petits.toile_araignee, (2.95, 2.48, 0.2), 0)
    place(salon.miroir_mural, (2.97, 1.5, 0), -90)
    fog(W, D, H, 0.012)
    cam = camera((2.3, -2.2, 1.55), (-0.8, 1.2, 0.8), 22)
    flashlight_from(cam, (-0.6, 1.6, 0.6), 800, 28)
    light('AREA', (-0.4, -0.55, 0.75), (-90, 0, 180), 25, (0.6, 0.75, 1.0), 0.45)   # lueur de la télé
    light('AREA', (-3.2, 0.5, 1.6), (0, -70, 0), 40, (0.45, 0.55, 1.0), 1.2)       # lune par la fenêtre
    light('POINT', (1.0, 2.1, 1.5), (0, 0, 0), 8, (1.0, 0.55, 0.25), 0.05)        # lampadaire faible

def scene_chambre():
    random.seed(2)
    W, D, H = 4.5, 4.0, 2.6
    room(W, D, H, 'wallpaper_red')
    place(chambre.lit_metal, (-0.8, 0.8, 0), 0)
    place(chambre.armoire, (1.6, 1.68, 0), 0)
    place(chambre.chevet, (0.15, 1.78, 0), 0)
    place(chambre.commode, (-1.98, -1.0, 0), 90)
    place(chambre.berceau, (1.4, -0.6, 0), 30)
    place(chambre.poupee, (0.6, -0.3, 0), 200)
    place(chambre.cheval_bascule, (-0.3, -1.1, 0), 140)
    place(annexes.peau_loup, (-0.8, 1.99, 0), 0)
    place(petits.dessins_mur, (2.24, -0.5, 0), -90)
    place(chambre.jouets, (0.7, -1.2, 0), 0)
    place(annexes.ampoule_nue, (0.0, 0.0, 0.2), 0)
    place(petits.toile_araignee, (-1.6, 1.98, 0.2), 0)
    fog(W, D, H, 0.015)
    cam = camera((1.7, -1.75, 1.6), (-0.6, 0.8, 0.6), 22)
    flashlight_from(cam, (-0.4, 0.6, 0.5), 900, 30)
    light('POINT', (0, 0, 1.75), (0, 0, 0), 12, (1.0, 0.5, 0.2), 0.03)
    light('AREA', (-2.4, 0, 1.8), (0, -70, 0), 30, (0.45, 0.55, 1.0), 1.0)

def scene_cuisine():
    random.seed(3)
    W, D, H = 4.5, 3.6, 2.6
    room(W, D, H, 'tiles_floral', 'tiles_beige')
    place(cuisine.frigo, (1.8, 1.48, 0), 0)
    place(cuisine.cuisiniere, (1.05, 1.48, 0), 0)
    place(cuisine.evier, (-0.2, 1.48, 0), 0)
    place(cuisine.placard_mural, (-0.2, 1.63, 0), 0)
    place(cuisine.etagere_cuisine, (1.0, 1.7, 0.2), 0)
    place(salon.table, (-0.8, -0.3, 0), 8, 'Table_Cuisine', 1.2, 0.75, 0.75, False)
    place(cuisine.table_cuisine_objets, (-0.8, -0.3, 0.752), 8)
    place(salon.tabouret, (-1.6, -0.1, 0), 20)
    place(salon.chaise, (0.1, -0.6, 0), -70, 'Chaise_Cassee', broken=True)
    place(cuisine.samovar, (-2.0, 1.4, 0.0), 0)
    place(cuisine.horloge_murale, (-1.5, 1.8, 0), 0)
    place(cuisine.calendrier, (2.25, 0.3, 0), -90)
    place(cuisine.poubelle, (2.0, -1.2, 0), 0)
    place(divers.tresses_ail, (-2.25, 0.2, 0), 90)
    place(petits.pile_assiettes, (1.0, -0.8, 0), 0)
    fog(W, D, H, 0.012)
    cam = camera((-1.9, -1.6, 1.6), (0.8, 1.2, 0.8), 22)
    flashlight_from(cam, (0.6, 1.2, 0.8), 900, 30)
    light('AREA', (0, 0, 2.5), (0, 0, 0), 15, (0.45, 0.55, 1.0), 1.5)
    light('POINT', (1.0, 1.4, 1.05), (0, 0, 0), 3, (1.0, 0.35, 0.1), 0.05)

def scene_cave():
    random.seed(4)
    W, D, H = 5.0, 4.0, 2.3
    room(W, D, H, 'concrete', 'concrete')
    place(annexes.chaudiere, (1.6, 1.35, 0), 0)
    place(annexes.etabli, (-1.2, 1.6, 0), 0)
    place(annexes.etagere_metal, (-2.25, -0.3, 0), 90)
    place(divers.cercueil, (0.4, -0.2, 0), 75)
    place(annexes.tonneau, (2.1, -1.4, 0), 0)
    place(divers.bocal_formol, (-1.6, 1.62, 0.91), 0)
    place(extras.tas_charbon, (1.9, 0.2, 0), 0)
    place(annexes.ampoule_nue, (0.0, 0.4, -0.1), 0)
    place(petits.toile_araignee, (-0.5, 1.98, -0.15), 0)
    place(petits.rats, (-0.6, 0.6, 0), 30)
    place(annexes.bidon, (-0.2, 1.75, 0), 10)
    fog(W, D, H, 0.008)
    cam = camera((-2.35, -1.85, 1.75), (0.8, 0.9, 0.55), 19)
    flashlight_from(cam, (0.6, 0.4, 0.4), 420, 42)
    light('POINT', (0.0, 0.4, 1.4), (0, 0, 0), 45, (1.0, 0.5, 0.2), 0.03)
    light('AREA', (-1.0, -1.9, 2.1), (60, 0, 0), 25, (0.45, 0.55, 1.0), 1.5)
    light('POINT', (1.6, 0.85, 0.45), (0, 0, 0), 4, (1.0, 0.3, 0.05), 0.05)

SCENES = {'cave': scene_cave, 'salon': scene_salon, 'chambre': scene_chambre, 'cuisine': scene_cuisine}

if __name__ == '__main__':
    argv = sys.argv[sys.argv.index('--') + 1:]
    lib.clear_scene()
    setup_render(int(argv[2]) if len(argv) > 2 else 128)
    SCENES[argv[0]]()
    sc = bpy.context.scene
    sc.render.filepath = argv[1]
    bpy.ops.render.render(write_still=True)
    print('SCENE', argv[1])
