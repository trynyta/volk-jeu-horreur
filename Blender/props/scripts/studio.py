# -*- coding: utf-8 -*-
"""Studio de rendu de contrôle : coin de pièce sale, nuit, lampe torche + lune froide.
Rend chaque asset (Empty racine A_*) seul, cadré automatiquement."""
import bpy, math, os
from mathutils import Vector
import lib

def build_studio(lit='flash'):
    sc = bpy.context.scene
    col = lib.collection('STUDIO')
    old = lib._ctx['coll']; lib._ctx['coll'] = col; lib._ctx['root'] = None
    fl = lib.plane('studio_floor', (12, 12), (0, 0, 0), lib.mat('wood_floor'))
    lib.finish(fl)
    w1 = lib.box('studio_wall_back', (12, 0.1, 6), (0, 2.2, 3), lib.mat('wallpaper'), bevel=0)
    w2 = lib.box('studio_wall_side', (0.1, 12, 6), (-2.6, 0, 3), lib.mat('wallpaper'), bevel=0)
    bb = lib.box('studio_plinth', (12, 0.03, 0.12), (0, 2.135, 0.06), lib.mat('wood_dark'), bevel=0.003)
    for o in (w1, w2, bb): lib.finish(o)
    lib._ctx['coll'] = old
    # monde : nuit bleutée très sombre
    w = bpy.data.worlds.new('night'); sc.world = w
    try: w.use_nodes = True
    except Exception: pass
    bg = w.node_tree.nodes['Background']
    bg.inputs['Color'].default_value = (0.012, 0.016, 0.028, 1); bg.inputs['Strength'].default_value = 1.0
    # lune froide par la fenêtre (gauche-haut)
    ld = bpy.data.lights.new('moon', 'AREA'); ld.energy = 60; ld.size = 2.0
    ld.color = (0.55, 0.65, 1.0)
    lo = bpy.data.objects.new('moon', ld); col.objects.link(lo)
    lo.location = (3.5, -2.0, 3.5); lo.rotation_euler = (math.radians(50), 0, math.radians(55))
    # lampe torche (spot chaud-blanc depuis la caméra)
    fd = bpy.data.lights.new('flash', 'SPOT'); fd.energy = 140; fd.spot_size = math.radians(48)
    fd.spot_blend = 0.6; fd.color = (1.0, 0.93, 0.8); fd.shadow_soft_size = 0.03
    fo = bpy.data.objects.new('flash', fd); col.objects.link(fo)
    # rebond chaud très faible (ampoule lointaine)
    bd = bpy.data.lights.new('bulb', 'POINT'); bd.energy = 15; bd.color = (1.0, 0.6, 0.3); bd.shadow_soft_size = 0.1
    bo = bpy.data.objects.new('bulb', bd); col.objects.link(bo); bo.location = (-2.0, 1.5, 2.6)
    cam_d = bpy.data.cameras.new('cam'); cam_d.lens = 35
    cam = bpy.data.objects.new('cam', cam_d); col.objects.link(cam); sc.camera = cam
    sc.render.resolution_x = 900; sc.render.resolution_y = 900
    vs = sc.view_settings
    try:
        vs.view_transform = 'AgX'; vs.look = 'AgX - Medium High Contrast'
    except Exception:
        try: vs.look = 'Medium High Contrast'
        except Exception: pass
    vs.exposure = 0.0
    sc.render.film_transparent = False
    return cam, fo

def asset_bounds(root):
    pts = []
    for o in [root] + list(root.children_recursive):
        if o.type == 'MESH':
            pts += [o.matrix_world @ Vector(c) for c in o.bound_box]
    if not pts: return Vector((0, 0, 0)), 0.5
    mn = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    mx = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    return (mn + mx) / 2, (mx - mn)

def frame(cam, flash, root, yaw=-35, pitch=18, margin=1.25):
    if root.get('wall'): yaw, pitch = -25, 8
    c, size = asset_bounds(root)
    r = max(size.length / 2, 0.05)
    fov = cam.data.angle
    dist = r * margin / math.sin(fov / 2)
    d = Vector((math.sin(math.radians(yaw)) * math.cos(math.radians(pitch)),
                -math.cos(math.radians(yaw)) * math.cos(math.radians(pitch)),
                math.sin(math.radians(pitch))))
    cam.location = c + d * dist
    cam.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler()
    cam.data.clip_start = max(0.005, dist * 0.02)
    sw = bpy.data.objects.get('studio_wall_side')
    if sw: sw.visible_camera = cam.location.x > -2.45
    # torche : légèrement décalée de la caméra (main droite, plus bas)
    right = cam.matrix_world.to_3x3() @ Vector((1, 0, 0))
    flash.location = cam.location + right * dist * 0.12 - Vector((0, 0, dist * 0.08))
    flash.rotation_euler = (c - flash.location).to_track_quat('-Z', 'Y').to_euler()
    flash.data.energy = 220 * (dist / 2.5) ** 2
    # l'arrière-plan suit la taille : on pousse les murs pour les petits objets
    return dist

def render_all(roots, outdir, samples=64, views=((-35, 18),), res=700):
    os.makedirs(outdir, exist_ok=True)
    sc = lib.gpu_cycles(samples)
    sc.render.resolution_x = res; sc.render.resolution_y = res
    cam, flash = build_studio()
    paths = []
    allroots = [o for o in bpy.data.objects if o.name.startswith('A_') and o.parent is None]
    wallp = None
    for r in roots:
        if wallp: bpy.data.objects.remove(wallp); wallp = None
        if r.get('wall'):
            c, size = asset_bounds(r)
            mx = max((o.matrix_world @ __import__('mathutils').Vector(b)).y for o in r.children_recursive if o.type == 'MESH' for b in o.bound_box)
            lib._ctx['coll'] = bpy.data.collections['STUDIO']; lib._ctx['root'] = None
            wallp = lib.box('studio_tmpwall', (6, 0.05, 6), (0, mx + 0.025, 3), lib.mat('wallpaper'), bevel=0)
            lib.finish(wallp); lib._ctx['coll'] = None
        for o in allroots:
            hide = o != r
            for ch in [o] + list(o.children_recursive):
                ch.hide_render = hide
        for vi, (yaw, pitch) in enumerate(views):
            frame(cam, flash, r, yaw, pitch)
            p = os.path.join(outdir, f'{r.name[2:]}' + (f'_{vi}' if len(views) > 1 else '') + '.png')
            sc.render.filepath = p
            bpy.ops.render.render(write_still=True)
            paths.append(p)
            print('RENDER', p)
    return paths
