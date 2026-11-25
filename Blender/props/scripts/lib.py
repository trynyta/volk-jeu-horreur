# -*- coding: utf-8 -*-
"""Bibliothèque de modélisation des props de la maison (Volk).

Style visé : maison abandonnée réaliste et sale (crasse dans les creux,
poussière sur les dessus, arêtes usées, taches d'humidité), éclairée de nuit
à la lampe torche.

Unités : mètres. Chaque asset = un Empty racine "A_<Nom>" à l'origine, posé au sol (z=0),
avec ses meshes en enfants. Les pièces mobiles (portes, tiroirs, couvercles) restent
des objets séparés dont l'origine est sur la charnière.
"""
import bpy, bmesh, math, random, os
from mathutils import Vector, Matrix, Euler

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..'))
TEX = os.path.join(ROOT, 'textures')

# ---------------------------------------------------------------- scène
def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    sc.unit_settings.system = 'METRIC'
    return sc

def gpu_cycles(samples=96):
    sc = bpy.context.scene
    try:
        p = bpy.context.preferences.addons['cycles'].preferences
        p.compute_device_type = 'OPTIX'; p.get_devices()
        for d in p.devices: d.use = d.type == 'OPTIX'
        sc.cycles.device = 'GPU'
    except Exception as e:
        print('GPU?', e)
    sc.render.engine = 'CYCLES'
    sc.cycles.samples = samples
    sc.cycles.use_denoising = True
    try: sc.cycles.denoiser = 'OPTIX'
    except Exception: pass
    return sc

def collection(name, parent=None):
    c = bpy.data.collections.get(name) or bpy.data.collections.new(name)
    par = parent or bpy.context.scene.collection
    if c.name not in [x.name for x in par.children]:
        par.children.link(c)
    return c

# ---------------------------------------------------------------- matériaux
_img_cache = {}
def _img(name, colorspace):
    key = (name, colorspace)
    if key in _img_cache: return _img_cache[key]
    p = os.path.join(TEX, name + '.png')
    if not os.path.exists(p): return None
    im = bpy.data.images.load(p, check_existing=True)
    im.colorspace_settings.name = colorspace
    _img_cache[key] = im
    return im

def _mix(nt, a, b, fac, blend='MIX', x=0, y=0):
    n = nt.nodes.new('ShaderNodeMix'); n.data_type = 'RGBA'; n.blend_type = blend
    n.location = (x, y); n.clamp_result = True
    ins = [s for s in n.inputs if s.type == 'RGBA']
    def plug(sock, v):
        if isinstance(v, bpy.types.NodeSocket): nt.links.new(v, sock)
        else: sock.default_value = v
    plug(n.inputs[0], fac)
    plug(ins[0], a if not isinstance(a, tuple) or len(a) == 4 else (*a, 1))
    plug(ins[1], b if not isinstance(b, tuple) or len(b) == 4 else (*b, 1))
    out = [s for s in n.outputs if s.type == 'RGBA'][0]
    return out

def _math(nt, op, a, b=None, x=0, y=0, clamp=False):
    n = nt.nodes.new('ShaderNodeMath'); n.operation = op; n.location = (x, y); n.use_clamp = clamp
    for i, v in enumerate([a, b]):
        if v is None: continue
        if isinstance(v, bpy.types.NodeSocket): nt.links.new(v, n.inputs[i])
        else: n.inputs[i].default_value = v
    return n.outputs[0]

def _ramp(nt, src, p0, p1, x=0, y=0):
    n = nt.nodes.new('ShaderNodeMapRange'); n.location = (x, y); n.clamp = True
    nt.links.new(src, n.inputs['Value'])
    n.inputs['From Min'].default_value = p0; n.inputs['From Max'].default_value = p1
    return n.outputs['Result']

def _noise(nt, scale, detail=6, rough=0.6, coord='Object', x=0, y=0, dist=0.0):
    tc = nt.nodes.get('_tc') or nt.nodes.new('ShaderNodeTexCoord'); tc.name = '_tc'
    n = nt.nodes.new('ShaderNodeTexNoise'); n.location = (x, y)
    n.inputs['Scale'].default_value = scale; n.inputs['Detail'].default_value = detail
    n.inputs['Roughness'].default_value = rough
    if 'Distortion' in n.inputs: n.inputs['Distortion'].default_value = dist
    nt.links.new(tc.outputs[coord], n.inputs['Vector'])
    return n.outputs['Fac']

# préréglages : texture, taille de tuile (m), couleur d'usure des arêtes, etc.
P = {
 'wood_dark':      dict(tex='wood_dark', tile=1.2, wear=(0.32, 0.22, 0.14), edge=0.35),
 'wood_walnut':    dict(tex='wood_walnut', tile=1.5, wear=(0.30, 0.20, 0.12), edge=0.3),
 'wood_antique':   dict(tex='wood_antique', tile=1.2, wear=(0.35, 0.3, 0.25), edge=0.3),
 'wood_floor':     dict(tex='wood_floor', tile=2.0, wear=(0.3, 0.25, 0.2), edge=0.2),
 'wood_peel_dark': dict(tex='wood_peel_dark', tile=1.0, wear=(0.3, 0.22, 0.15), edge=0.25),
 'wood_peel_green':dict(tex='wood_peel_green', tile=1.0, wear=(0.35, 0.25, 0.16), edge=0.5),
 'wood_black':     dict(tex='wood_black_varnish', tile=1.0, wear=(0.3, 0.22, 0.14), edge=0.45),
 'wood_raw':       dict(tex='wood_antique', tile=1.0, tint=(0.85, 0.75, 0.6), tint_mix=0.35, wear=(0.45, 0.38, 0.3), edge=0.2),
 'rust':           dict(tex='metal_rust', tile=0.6, wear=(0.35, 0.3, 0.27), edge=0.3, metal_mul=0.7),
 'rust_iron':      dict(tex='metal_rust_iron', tile=0.6, metal_mul=0.8, wear=(0.4, 0.38, 0.36), edge=0.3),
 'enamel_green':   dict(tex='enamel_green', tile=0.8, wear=(0.25, 0.2, 0.17), edge=0.6),
 'enamel_white':   dict(tex='enamel_white', tile=0.8, wear=(0.2, 0.17, 0.15), edge=0.6, tint=(0.86, 0.82, 0.7), tint_mix=0.6, sat=0.12, stains=1.4),
 'enamel_cream':   dict(tex='porcelain', tile=0.8, tint=(0.86, 0.8, 0.62), tint_mix=0.8, wear=(0.22, 0.18, 0.15), edge=0.7, rough_add=0.15),
 'brass':          dict(tex='brass', tile=0.4, metal_mul=1.0, wear=(0.8, 0.65, 0.35), edge=0.4),
 'iron':           dict(tex='iron', tile=0.5, metal_mul=1.0, wear=(0.5, 0.5, 0.5), edge=0.4),
 'chrome':         dict(tex='chrome', tile=0.5, metal_mul=1.0, wear=(0.6, 0.6, 0.6), edge=0.2, dirt=0.8),
 'floral':         dict(tex='fabric_floral', tile=0.7, sat=0.55, tint=(0.75, 0.66, 0.5), tint_mix=1.0, wear=(0.4, 0.35, 0.28), edge=0.3, stains=1.4),
 'floral_pale':    dict(tex='fabric_floral_pale', tile=0.5, sat=0.55, tint=(0.62, 0.55, 0.42), tint_mix=1.0, wear=(0.4, 0.35, 0.28), edge=0.3, stains=1.5),
 'velvet':         dict(tex='velvet_red', tile=0.5, sat=0.8, tint=(0.3, 0.06, 0.05), tint_mix=0.7, wear=(0.28, 0.1, 0.08), edge=0.35),
 'velvet_green':   dict(tex='velvet_red', tile=0.5, sat=0.5, tint=(0.12, 0.2, 0.12), tint_mix=1.0, tint_blend='COLOR', wear=(0.3, 0.32, 0.25), edge=0.4),
 'fabric_dirty':   dict(tex='fabric_dirty', tile=0.6, tint=(0.85, 0.8, 0.68), tint_mix=0.5, wear=(0.5, 0.45, 0.38), edge=0.1),
 'fabric_grey':    dict(tex='fabric_grey', tile=0.6, wear=(0.5, 0.48, 0.45), edge=0.1),
 'fabric_brown':   dict(tex='fabric_grey', tile=0.6, tint=(0.35, 0.25, 0.16), tint_mix=1.0, tint_blend='COLOR', wear=(0.4, 0.33, 0.25), edge=0.2),
 'mattress':       dict(tex='fabric_dirty', tile=0.8, tint=(0.8, 0.72, 0.55), tint_mix=0.6, wear=(0.45, 0.35, 0.22), edge=0.1, stains=1.6, blood=0.8),
 'carpet':         dict(tex='carpet', tile=2.0, sat=0.6, wear=(0.4, 0.35, 0.3), edge=0.1),
 'leather':        dict(tex='leather', tile=0.5, wear=(0.4, 0.3, 0.22), edge=0.5),
 'leather_black':  dict(tex='leather', tile=0.5, tint=(0.05, 0.045, 0.04), tint_mix=0.85, wear=(0.25, 0.2, 0.16), edge=0.5),
 'paper':          dict(tex='paper_crumpled', tile=0.4, wear=(0.6, 0.55, 0.45), edge=0.1, dust=0.3),
 'cardboard':      dict(tex='cardboard', tile=0.8, wear=(0.5, 0.42, 0.3), edge=0.3, stains=1.4),
 'porcelain':      dict(tex='porcelain', tile=0.6, tint=(0.92, 0.9, 0.84), tint_mix=0.4, wear=(0.3, 0.28, 0.25), edge=0.2, stains=1.4),
 'tiles_floral':   dict(tex='tiles_floral', tile=1.0, wear=(0.4, 0.4, 0.4), edge=0.1),
 'tiles_beige':    dict(tex='tiles_beige', tile=1.0, wear=(0.4, 0.4, 0.4), edge=0.1),
 'wallpaper':      dict(tex='wallpaper_dark', tile=1.0, wear=(0.5, 0.45, 0.35), edge=0.1),
 'wallpaper_red':  dict(tex='wallpaper_red', tile=1.0, wear=(0.5, 0.45, 0.35), edge=0.1),
 'plaster':        dict(tex='plaster', tile=1.5, wear=(0.6, 0.58, 0.55), edge=0.2),
 'concrete':       dict(tex='concrete', tile=2.0, wear=(0.5, 0.5, 0.5), edge=0.2),
 'stone':          dict(tex='stone', tile=1.5, wear=(0.5, 0.5, 0.5), edge=0.1),
 'wax':            dict(tex='wax', tile=0.2, tint=(0.8, 0.68, 0.45), tint_mix=0.75, wear=(0.9, 0.85, 0.7), edge=0.1, dust=0.2, sss=0.6),
 'wicker':         dict(tex='wicker', tile=0.3, wear=(0.5, 0.42, 0.3), edge=0.2),
 'wool':           dict(tex='wool', tile=0.3, wear=(0.6, 0.55, 0.45), edge=0.1),
 'wool_red':       dict(tex='wool', tile=0.3, tint=(0.35, 0.06, 0.05), tint_mix=1.0, tint_blend='MULTIPLY', wear=(0.4, 0.2, 0.15), edge=0.1),
 'plastic_black':  dict(tex='plastic_black', tile=0.5, wear=(0.3, 0.3, 0.3), edge=0.4),
 'plastic_blue':   dict(tex='plastic_blue', tile=0.5, wear=(0.5, 0.5, 0.55), edge=0.4),
 'plastic_bakelite': dict(tex='plastic_black', tile=0.5, tint=(0.18, 0.09, 0.04), tint_mix=0.9, wear=(0.35, 0.22, 0.12), edge=0.4),
 'rope':           dict(tex='rope', tile=0.3, wear=(0.5, 0.45, 0.35), edge=0.1),
 'bark':           dict(tex='bark', tile=1.0, sat=0.6, wear=(0.3, 0.27, 0.22), edge=0.1, dust=0.15),
 'soil':           dict(tex='soil', tile=1.2, sat=0.6, edge=0.0, dust=0.0),
 'hedge':          dict(tex='hedge', tile=0.8, sat=0.5, tint=(0.45, 0.5, 0.35), tint_mix=0.8, edge=0.0, dust=0.1, normal=1.5),
 'moss':           dict(tex='moss', tile=0.6, sat=0.6, edge=0.0, dust=0.0),
 'grass_dry':      dict(tex='grass_dry', tile=0.8, sat=0.6, edge=0.0, dust=0.0),
 'rock_moss':      dict(tex='rock_moss', tile=1.2, sat=0.45, tint=(0.5, 0.52, 0.45), tint_mix=0.7, edge=0.1, dust=0.1),
}

def mat(key, **over):
    """Matériau sale et usé. key = préréglage de P, ou couleur via over (color=...)."""
    import hashlib
    sig = repr(sorted((k, v) for k, v in over.items()))
    name = 'M_' + key + ('_' + hashlib.md5(sig.encode()).hexdigest()[:6] if over else '')
    m = bpy.data.materials.get(name)
    if m: return m
    cfg = dict(tile=1.0, tint=(1, 1, 1), tint_mix=0.0, tint_blend='MULTIPLY', sat=0.8,
               wear=(0.4, 0.35, 0.3), edge=0.3, dirt=0.7, dust=0.55, stains=1.0,
               rough_add=0.0, metal_mul=0.0, normal=1.0, sss=0.0, tex=None,
               color=None, rough=0.7, metal=0.0, emit=None, emit_str=0.0, blood=0.0)
    cfg.update(P.get(key, {})); cfg.update(over)
    m = bpy.data.materials.new(name)
    try: m.use_nodes = True
    except Exception: pass
    nt = m.node_tree; nt.nodes.clear()
    out = nt.nodes.new('ShaderNodeOutputMaterial'); out.location = (1400, 0)
    bs = nt.nodes.new('ShaderNodeBsdfPrincipled'); bs.location = (1100, 0)
    nt.links.new(bs.outputs[0], out.inputs[0])
    tc = nt.nodes.new('ShaderNodeTexCoord'); tc.name = '_tc'; tc.location = (-1200, 0)
    base = rough = metal = nrm = None
    if cfg['tex']:
        mp = nt.nodes.new('ShaderNodeMapping'); mp.location = (-1000, 0)
        s = 1.0 / cfg['tile']; mp.inputs['Scale'].default_value = (s, s, s)
        nt.links.new(tc.outputs['UV'], mp.inputs['Vector'])
        def tex(sfx, cs, y):
            im = _img(cfg['tex'] + sfx, cs)
            if im is None: return None
            t = nt.nodes.new('ShaderNodeTexImage'); t.image = im; t.location = (-800, y)
            nt.links.new(mp.outputs[0], t.inputs[0]); return t.outputs['Color']
        base = tex('_albedo', 'sRGB', 300); rough = tex('_rough', 'Non-Color', 0)
        metal = tex('_metal', 'Non-Color', -300); nrm = tex('_normal', 'Non-Color', -600)
    if base is None:
        base = cfg['color'] or (0.5, 0.5, 0.5)
        base = (*base, 1) if len(base) == 3 else base
    # teinte / désaturation
    col = base
    if cfg['tint_mix'] > 0:
        col = _mix(nt, col, (*cfg['tint'], 1), cfg['tint_mix'], cfg['tint_blend'], -500, 300)
    if isinstance(col, bpy.types.NodeSocket):
        hsv = nt.nodes.new('ShaderNodeHueSaturation'); hsv.location = (-300, 300)
        hsv.inputs['Saturation'].default_value = cfg['sat']
        nt.links.new(col, hsv.inputs['Color']); col = hsv.outputs[0]
    # usure des arêtes (bevel vs normale géométrique)
    bev = nt.nodes.new('ShaderNodeBevel'); bev.inputs['Radius'].default_value = 0.004; bev.location = (-500, -100)
    geo = nt.nodes.new('ShaderNodeNewGeometry'); geo.location = (-700, -200)
    dot = nt.nodes.new('ShaderNodeVectorMath'); dot.operation = 'DOT_PRODUCT'; dot.location = (-300, -100)
    nt.links.new(bev.outputs[0], dot.inputs[0]); nt.links.new(geo.outputs['Normal'], dot.inputs[1])
    edge = _ramp(nt, dot.outputs['Value'], 0.985, 0.86, -100, -100)
    en = _noise(nt, 18, 8, 0.7, x=-300, y=-300)
    edge = _math(nt, 'MULTIPLY', edge, _ramp(nt, en, 0.4, 0.6), clamp=True)
    edge = _math(nt, 'MULTIPLY', edge, cfg['edge'], clamp=True)
    col = _mix(nt, col, (*cfg['wear'], 1), edge, 'MIX', 0, 300)
    # taches d'humidité / crasse à grande échelle
    st = _noise(nt, 2.5, 10, 0.65, x=-300, y=500, dist=0.4)
    stm = _math(nt, 'MULTIPLY', _ramp(nt, st, 0.5, 0.7), 0.45 * cfg['stains'], clamp=True)
    col = _mix(nt, col, (0.16, 0.12, 0.08, 1), stm, 'MULTIPLY', 150, 400)
    # crasse dans les creux (AO)
    ao = nt.nodes.new('ShaderNodeAmbientOcclusion'); ao.location = (-300, 700)
    ao.inputs['Distance'].default_value = 0.08; ao.samples = 8
    cav = _math(nt, 'MULTIPLY', _ramp(nt, ao.outputs['AO'], 1.0, 0.35), cfg['dirt'], clamp=True)
    dn = _noise(nt, 30, 6, 0.6, x=-300, y=900)
    cav = _math(nt, 'MULTIPLY', cav, _ramp(nt, dn, 0.25, 0.65), clamp=True)
    col = _mix(nt, col, (0.05, 0.04, 0.03, 1), cav, 'MIX', 300, 400)
    # poussière sur les surfaces tournées vers le haut
    sep = nt.nodes.new('ShaderNodeSeparateXYZ'); sep.location = (-500, 1100)
    nt.links.new(geo.outputs['Normal'], sep.inputs[0])
    up = _ramp(nt, sep.outputs['Z'], 0.55, 0.95)
    dustn = _noise(nt, 6, 8, 0.7, x=-300, y=1200)
    dust = _math(nt, 'MULTIPLY', up, _ramp(nt, dustn, 0.35, 0.75), clamp=True)
    dust = _math(nt, 'MULTIPLY', dust, cfg['dust'], clamp=True)
    col = _mix(nt, col, (0.42, 0.40, 0.36, 1), dust, 'MIX', 500, 400)
    # sang séché (éclaboussures et coulures sombres)
    bl = None
    if cfg['blood'] > 0:
        bn = _noise(nt, 3.5, 12, 0.7, x=-300, y=1500, dist=1.2)
        bl = _ramp(nt, bn, 0.7 - 0.12 * cfg['blood'], 0.74 - 0.12 * cfg['blood'])
        bn2 = _noise(nt, 22, 6, 0.6, x=-300, y=1700)
        bl = _math(nt, 'MAXIMUM', bl, _math(nt, 'MULTIPLY', _ramp(nt, bn2, 0.74, 0.76), _ramp(nt, bn, 0.55, 0.62), clamp=True))
        bl = _math(nt, 'MULTIPLY', bl, cfg['blood'], clamp=True)
        col = _mix(nt, col, (0.055, 0.009, 0.005, 1), bl, 'MIX', 700, 400)
    nt.links.new(col, bs.inputs['Base Color'])
    # rugosité
    r = rough if rough is not None else cfg['rough']
    if isinstance(r, bpy.types.NodeSocket):
        r = _math(nt, 'ADD', r, cfg['rough_add'], clamp=True)
    else:
        r = _math(nt, 'ADD', r, cfg['rough_add'], clamp=True)
    r = _math(nt, 'MAXIMUM', r, _math(nt, 'MULTIPLY', dust, 1.2, clamp=True))
    r = _math(nt, 'MAXIMUM', r, _math(nt, 'MULTIPLY', stm, 1.5, clamp=True))
    if bl is not None:
        r = _math(nt, 'SUBTRACT', r, _math(nt, 'MULTIPLY', bl, 0.2), clamp=True)
    nt.links.new(r, bs.inputs['Roughness'])
    # métal
    if metal is not None:
        mv = _math(nt, 'MULTIPLY', metal, cfg['metal_mul'])
        mv = _math(nt, 'MULTIPLY', mv, _math(nt, 'SUBTRACT', 1.0, dust), clamp=True)
        nt.links.new(mv, bs.inputs['Metallic'])
    else:
        bs.inputs['Metallic'].default_value = cfg['metal']
    # normale + petites bosses
    bump = nt.nodes.new('ShaderNodeBump'); bump.location = (800, -400)
    bump.inputs['Strength'].default_value = 0.08; bump.inputs['Distance'].default_value = 0.01
    nt.links.new(_noise(nt, 40, 4, 0.5, x=500, y=-500), bump.inputs['Height'])
    if nrm is not None:
        nm = nt.nodes.new('ShaderNodeNormalMap'); nm.location = (500, -300)
        nm.inputs['Strength'].default_value = cfg['normal']
        nt.links.new(nrm, nm.inputs['Color']); nt.links.new(nm.outputs[0], bump.inputs['Normal'])
    nt.links.new(bump.outputs[0], bs.inputs['Normal'])
    if cfg['sss'] > 0:
        bs.inputs['Subsurface Weight'].default_value = cfg['sss']
        bs.inputs['Subsurface Radius'].default_value = (0.05, 0.03, 0.01)
    if cfg['emit']:
        bs.inputs['Emission Color'].default_value = (*cfg['emit'], 1)
        bs.inputs['Emission Strength'].default_value = cfg['emit_str']
    return m

def mat_color(name, color, rough=0.6, metal=0.0, **kw):
    """Matériau uni (peinture, plastique...) avec la même saleté."""
    return mat(name, color=color, rough=rough, metal=metal, tex=kw.pop('tex', None), **kw)

def mat_glass(name='glass_dirty', tint=(0.75, 0.8, 0.72), rough=0.25, opacity=1.0, dirt=0.4):
    """Verre sale : la crasse assombrit et rend mat (jamais de voile blanc)."""
    m = bpy.data.materials.get('M_' + name)
    if m: return m
    m = bpy.data.materials.new('M_' + name)
    try: m.use_nodes = True
    except Exception: pass
    nt = m.node_tree; bs = nt.nodes['Principled BSDF']
    bs.inputs['IOR'].default_value = 1.45
    n = _noise(nt, 6, 8, 0.7, dist=0.4)
    r = _math(nt, 'MULTIPLY', _ramp(nt, n, 0.45, 0.8), dirt, clamp=True)
    col = _mix(nt, (*tint, 1), (0.09, 0.08, 0.06, 1), r, 'MIX')
    nt.links.new(col, bs.inputs['Base Color'])
    nt.links.new(_math(nt, 'ADD', _math(nt, 'MULTIPLY', r, 0.5), rough, clamp=True), bs.inputs['Roughness'])
    nt.links.new(_math(nt, 'SUBTRACT', 0.97, _math(nt, 'MULTIPLY', r, 0.8), clamp=True), bs.inputs['Transmission Weight'])
    return m

def mat_emit(name, color, strength=5.0):
    m = bpy.data.materials.get('M_' + name)
    if m: return m
    m = bpy.data.materials.new('M_' + name)
    try: m.use_nodes = True
    except Exception: pass
    bs = m.node_tree.nodes['Principled BSDF']
    bs.inputs['Base Color'].default_value = (*color, 1)
    bs.inputs['Emission Color'].default_value = (*color, 1)
    bs.inputs['Emission Strength'].default_value = strength
    return m

def mat_image(name, path, rough=0.6, emit=0.0):
    """Matériau à partir d'une image (photo, tableau, étiquette...)."""
    m = bpy.data.materials.get('M_' + name)
    if m: return m
    m = bpy.data.materials.new('M_' + name)
    try: m.use_nodes = True
    except Exception: pass
    nt = m.node_tree; bs = nt.nodes['Principled BSDF']
    t = nt.nodes.new('ShaderNodeTexImage'); t.image = bpy.data.images.load(path, check_existing=True)
    hsv = nt.nodes.new('ShaderNodeHueSaturation'); hsv.inputs['Saturation'].default_value = 0.6
    hsv.inputs['Value'].default_value = 0.85
    nt.links.new(t.outputs[0], hsv.inputs['Color'])
    # vieillissement : taches
    st = _ramp(nt, _noise(nt, 4, 10, 0.7, dist=0.5), 0.55, 0.75)
    c = _mix(nt, hsv.outputs[0], (0.35, 0.25, 0.12, 1), _math(nt, 'MULTIPLY', st, 0.6), 'MULTIPLY')
    nt.links.new(c, bs.inputs['Base Color'])
    bs.inputs['Roughness'].default_value = rough
    if emit:
        nt.links.new(c, bs.inputs['Emission Color']); bs.inputs['Emission Strength'].default_value = emit
    return m

# ---------------------------------------------------------------- géométrie
_ctx = {'root': None, 'coll': None, 'after': []}

def after(fn):
    """Fonction appelée après la finition de l'asset (UV spéciales, etc.)."""
    _ctx['after'].append(fn)

class Asset:
    """with Asset('Armoire', 'Chambre'): ... -> crée Empty racine + collection."""
    registry = []
    def __init__(self, name, cat='Divers', seed=None, wall=False):
        self.name = name; self.cat = cat; self.wall = wall
        random.seed(seed if seed is not None else hash(name) & 0xffff)
    def __enter__(self):
        cat = collection('C_' + self.cat)
        self.coll = bpy.data.collections.new('A_' + self.name); cat.children.link(self.coll)
        e = bpy.data.objects.new('A_' + self.name, None); e.empty_display_size = 0.2
        self.coll.objects.link(e); self.root = e
        e['wall'] = self.wall
        _ctx['root'] = e; _ctx['coll'] = self.coll
        return self
    def __exit__(self, *a):
        bpy.context.view_layer.update()
        for o in list(self.coll.objects):
            if o.type == 'MESH': finish(o)
        for fn in _ctx['after']: fn()
        _ctx['after'] = []
        Asset.registry.append(self)
        _ctx['root'] = None; _ctx['coll'] = None

def _link(ob, parent=None):
    for c in ob.users_collection: c.objects.unlink(ob)
    (_ctx['coll'] or bpy.context.scene.collection).objects.link(ob)
    if parent is None: parent = _ctx['root']
    if parent is not None and parent != ob:
        ob.parent = parent  # location = coordonnées locales au parent
    return ob

def _obj_from_bm(name, bm, m=None, loc=(0, 0, 0), parent=None):
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    ob = bpy.data.objects.new(name, me); ob.location = loc
    bpy.context.scene.collection.objects.link(ob)
    if m: me.materials.append(m)
    return _link(ob, parent)

def box(name, size, loc=(0, 0, 0), m=None, bevel=0.004, segs=2, rot=(0, 0, 0), parent=None, origin='center'):
    """Boîte de dimensions size=(x,y,z). origin='bottom' => loc = centre du bas."""
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    sx, sy, sz = size
    for v in bm.verts: v.co = Vector((v.co.x * sx, v.co.y * sy, v.co.z * sz))
    if origin == 'bottom':
        for v in bm.verts: v.co.z += sz / 2
    ob = _obj_from_bm(name, bm, m, loc, parent)
    ob.rotation_euler = Euler([math.radians(a) for a in rot])
    if bevel > 0: add_bevel(ob, bevel, segs)
    return ob

def add_bevel(ob, w, segs=2, angle=40):
    md = ob.modifiers.new('bev', 'BEVEL'); md.width = w; md.segments = segs
    md.limit_method = 'ANGLE'; md.angle_limit = math.radians(angle)
    md.harden_normals = False
    return md

def cyl(name, r, h, loc=(0, 0, 0), m=None, verts=24, bevel=0.003, rot=(0, 0, 0), r2=None, parent=None, origin='bottom', cap=True):
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=cap, cap_tris=False, segments=verts, radius1=r, radius2=r if r2 is None else r2, depth=h)
    if origin == 'bottom':
        for v in bm.verts: v.co.z += h / 2
    ob = _obj_from_bm(name, bm, m, loc, parent)
    ob.rotation_euler = Euler([math.radians(a) for a in rot])
    if bevel > 0: add_bevel(ob, bevel, 2)
    return ob

def sphere(name, r, loc=(0, 0, 0), m=None, segs=24, rings=12, scale=(1, 1, 1), parent=None):
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=segs, v_segments=rings, radius=r)
    for v in bm.verts: v.co = Vector((v.co.x * scale[0], v.co.y * scale[1], v.co.z * scale[2]))
    return _obj_from_bm(name, bm, m, loc, parent)

def lathe(name, prof, loc=(0, 0, 0), m=None, segs=32, parent=None, close_top=True, close_bot=True, rot=(0, 0, 0)):
    """Révolution autour de Z d'un profil [(rayon, z), ...] de bas en haut."""
    bm = bmesh.new()
    rings = []
    for i in range(segs):
        a = 2 * math.pi * i / segs
        ring = [bm.verts.new((r * math.cos(a), r * math.sin(a), z)) for r, z in prof]
        rings.append(ring)
    for i in range(segs):
        A, B = rings[i], rings[(i + 1) % segs]
        for j in range(len(prof) - 1):
            bm.faces.new((A[j], B[j], B[j + 1], A[j + 1]))
    if close_bot and prof[0][0] > 1e-4:
        bm.faces.new([rings[i][0] for i in reversed(range(segs))])
    if close_top and prof[-1][0] > 1e-4:
        bm.faces.new([rings[i][-1] for i in range(segs)])
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    ob = _obj_from_bm(name, bm, m, loc, parent)
    ob.rotation_euler = Euler([math.radians(a) for a in rot])
    return ob

def tube(name, pts, r, m=None, closed=False, res=8, parent=None, loc=(0, 0, 0), smooth=True, taper=1.0):
    """Tube le long d'une polyligne (tuyaux, cadres en fer, poignées...)."""
    cu = bpy.data.curves.new(name, 'CURVE'); cu.dimensions = '3D'
    cu.bevel_depth = r; cu.bevel_resolution = max(1, res // 4); cu.use_fill_caps = True
    sp = cu.splines.new('POLY' if not smooth else 'NURBS')
    sp.points.add(len(pts) - 1)
    for i, (p, c) in enumerate(zip(sp.points, pts)):
        p.co = (*c, 1); p.radius = 1.0 - (1.0 - taper) * i / max(1, len(pts) - 1)
    sp.use_cyclic_u = closed
    if smooth: sp.use_endpoint_u = not closed; sp.order_u = 3
    ob = bpy.data.objects.new(name, cu); ob.location = loc
    bpy.context.scene.collection.objects.link(ob)
    bpy.context.view_layer.objects.active = ob
    dg = bpy.context.evaluated_depsgraph_get()
    me = bpy.data.meshes.new_from_object(ob.evaluated_get(dg))
    ob2 = bpy.data.objects.new(name, me); ob2.location = loc
    bpy.context.scene.collection.objects.link(ob2)
    bpy.data.objects.remove(ob); bpy.data.curves.remove(cu)
    if m: me.materials.append(m)
    return _link(ob2, parent)

def plane(name, size, loc=(0, 0, 0), m=None, rot=(0, 0, 0), parent=None, subdiv=0):
    bm = bmesh.new()
    bmesh.ops.create_grid(bm, x_segments=subdiv + 1, y_segments=subdiv + 1, size=0.5)
    for v in bm.verts: v.co.x *= size[0]; v.co.y *= size[1]
    ob = _obj_from_bm(name, bm, m, loc, parent)
    ob.rotation_euler = Euler([math.radians(a) for a in rot])
    return ob

def extrude_shape(name, pts2d, depth, loc=(0, 0, 0), m=None, rot=(0, 0, 0), parent=None, bevel=0.002):
    """Extrusion d'un contour 2D (x,y) sur Z (profondeur depth, centrée)."""
    bm = bmesh.new()
    vb = [bm.verts.new((x, y, -depth / 2)) for x, y in pts2d]
    f = bm.faces.new(vb)
    r = bmesh.ops.extrude_face_region(bm, geom=[f])
    for v in [e for e in r['geom'] if isinstance(e, bmesh.types.BMVert)]: v.co.z += depth
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    ob = _obj_from_bm(name, bm, m, loc, parent)
    ob.rotation_euler = Euler([math.radians(a) for a in rot])
    if bevel: add_bevel(ob, bevel, 1)
    return ob

def empty(name, loc=(0, 0, 0), parent=None):
    e = bpy.data.objects.new(name, None); e.location = loc; e.empty_display_size = 0.1
    e['rest_loc'] = list(loc)  # position fermée (portes, tiroirs) pour l'export
    bpy.context.scene.collection.objects.link(e)
    return _link(e, parent)

# ---------------------------------------------------------------- dégradations
def warp(ob, strength=0.01, scale=0.5, seed=None):
    """Déforme légèrement (bois gondolé, tissu affaissé)."""
    tx = bpy.data.textures.new(ob.name + '_w', 'CLOUDS'); tx.noise_scale = scale
    md = ob.modifiers.new('warp', 'DISPLACE'); md.texture = tx; md.strength = strength
    md.texture_coords = 'GLOBAL' if seed is None else 'LOCAL'
    md.mid_level = 0.5
    return md

def subdiv(ob, levels=1):
    md = ob.modifiers.new('sub', 'SUBSURF'); md.levels = levels; md.render_levels = levels
    return md

def solidify(ob, t):
    md = ob.modifiers.new('sol', 'SOLIDIFY'); md.thickness = t; md.offset = 0
    return md

def cut(ob, cutter, delete_cutter=True):
    """Booléen différence (trous, cassures)."""
    md = ob.modifiers.new('cut', 'BOOLEAN'); md.object = cutter; md.operation = 'DIFFERENCE'
    md.solver = 'EXACT'
    _apply_mods(ob)
    if delete_cutter: bpy.data.objects.remove(cutter)

def broken_cutter(name, size, loc, rough=0.3, seed=0):
    """Volume irrégulier pour casser un bord (morceau arraché)."""
    ob = sphere(name, 0.5, loc, segs=16, rings=8, scale=size)
    random.seed(seed)
    for v in ob.data.vertices:
        v.co *= 1 + random.uniform(-rough, rough)
    return ob

def jitter(ob, loc=0.0, rot=0.0):
    ob.location += Vector((random.uniform(-loc, loc), random.uniform(-loc, loc), 0))
    ob.rotation_euler.z += math.radians(random.uniform(-rot, rot))
    return ob

def _apply_mods(ob):
    dg = bpy.context.evaluated_depsgraph_get()
    oe = ob.evaluated_get(dg)
    me = bpy.data.meshes.new_from_object(oe, preserve_all_data_layers=True, depsgraph=dg)
    old = ob.data; ob.modifiers.clear(); ob.data = me
    if old.users == 0: bpy.data.meshes.remove(old)

def finish(ob, auto_smooth=35):
    """Applique les modificateurs, UV en projection cubique monde (1 unité = 1 m), lissage par angle."""
    if ob.type != 'MESH': return
    _apply_mods(ob)
    me = ob.data
    if len(me.polygons) == 0: return
    bm = bmesh.new(); bm.from_mesh(me)
    uv = bm.loops.layers.uv.verify()
    S = ob.matrix_world.to_3x3()
    # projection cubique dans l'espace objet mais à l'échelle monde
    for f in bm.faces:
        n = (S @ f.normal); ax = max(range(3), key=lambda i: abs(n[i]))
        for l in f.loops:
            c = S @ l.vert.co
            if ax == 0: u, v = c.y * (1 if n.x > 0 else -1), c.z
            elif ax == 1: u, v = c.x * (-1 if n.y > 0 else 1), c.z
            else: u, v = c.x, c.y * (1 if n.z > 0 else -1)
            l[uv].uv = (u + 0.37 * ax, v + 0.21 * ax)
    bm.to_mesh(me); bm.free()
    for p in me.polygons: p.use_smooth = True
    try:
        me.set_sharp_from_angle(angle=math.radians(auto_smooth))
    except Exception:
        pass

# ---------------------------------------------------------------- helpers de meubles
def legs4(prefix, w, d, h, r=0.022, m=None, inset=0.04, taper=0.7, turned=False):
    out = []
    for i, (sx, sy) in enumerate([(-1, -1), (1, -1), (1, 1), (-1, 1)]):
        x = sx * (w / 2 - inset); y = sy * (d / 2 - inset)
        if turned:
            prof = [(r * 0.7, 0), (r * 0.8, 0.02), (r * 0.6, 0.05), (r * 0.9, h * 0.35), (r * 1.2, h * 0.5),
                    (r * 0.8, h * 0.62), (r * 1.0, h * 0.8), (r * 1.1, h * 0.88), (r * 1.1, h)]
            out.append(lathe(f'{prefix}_leg{i}', prof, (x, y, 0), m, segs=12))
        else:
            out.append(cyl(f'{prefix}_leg{i}', r, h, (x, y, 0), m, verts=10, r2=None, bevel=0.002))
            # fuselage : rayon bas plus petit
            for v in out[-1].data.vertices:
                if v.co.z < h * 0.5: v.co.x *= taper + (1 - taper) * v.co.z / (h * 0.5); v.co.y *= taper + (1 - taper) * v.co.z / (h * 0.5)
    return out

def knob(name, loc, m=None, r=0.014, axis='Y', parent=None):
    prof = [(0.006, 0), (0.006, 0.01), (r, 0.016), (r * 0.9, 0.026), (0, 0.028)]
    rot = {'Y': (90, 0, 0), '-Y': (-90, 0, 0), 'X': (0, 90, 0), '-X': (0, -90, 0), 'Z': (0, 0, 0)}[axis]
    return lathe(name, prof, loc, m or mat('brass'), segs=12, rot=rot, parent=parent)

def panel_door(name, w, h, t, loc, m, frame=0.05, inset=0.008, parent=None, hinge='L', glass=False):
    """Porte à panneau (cadre + panneau en retrait). Origine sur la charnière."""
    hx = -w / 2 if hinge == 'L' else w / 2
    piv = empty(name, (loc[0] + hx, loc[1], loc[2]), parent=parent)
    parts = []
    cx = -hx  # centre de la porte relatif au pivot
    parts.append(box(name + '_fl', (frame, t, h), (cx - w / 2 + frame / 2, 0, 0), m, parent=piv))
    parts.append(box(name + '_fr', (frame, t, h), (cx + w / 2 - frame / 2, 0, 0), m, parent=piv))
    parts.append(box(name + '_ft', (w - 2 * frame, t, frame), (cx, 0, h / 2 - frame / 2), m, parent=piv))
    parts.append(box(name + '_fb', (w - 2 * frame, t, frame), (cx, 0, -h / 2 + frame / 2), m, parent=piv))
    if glass:
        parts.append(box(name + '_gl', (w - 2 * frame, 0.004, h - 2 * frame), (cx, 0, 0), mat_glass(), bevel=0, parent=piv))
    else:
        parts.append(box(name + '_pn', (w - 2 * frame + 0.004, t - 2 * inset, h - 2 * frame + 0.004), (cx, 0, 0), m, parent=piv))
        # moulure intérieure
        parts.append(box(name + '_mo', (w - 2 * frame - 0.04, t - inset, h - 2 * frame - 0.04), (cx, 0, 0), m, bevel=0.006, parent=piv))
    return piv, parts

def drawer(name, w, h, d, loc, m, front_m=None, parent=None, handle='knob'):
    """Tiroir (façade + caisson). Origine = centre de la façade."""
    piv = empty(name, loc, parent=parent)
    fm = front_m or m
    box(name + '_front', (w, 0.02, h), (0, 0, 0), fm, bevel=0.004, parent=piv)
    box(name + '_inner', (w - 0.03, d - 0.03, h - 0.03), (0, d / 2 + 0.005, -0.005), m, bevel=0.001, parent=piv)
    if handle == 'knob':
        knob(name + '_k', (0, -0.01, 0), axis='-Y', parent=piv)
    elif handle == 'bar':
        tube(name + '_h', [(-w * 0.15, -0.01, 0), (-w * 0.15, -0.035, 0), (w * 0.15, -0.035, 0), (w * 0.15, -0.01, 0)], 0.005, mat('brass'), smooth=False, parent=piv)
    return piv

def cloth_drape(name, size, loc, m, sag=0.08, subdivs=24, rot=(0, 0, 0), parent=None, seed=0):
    """Drap / tissu posé et froissé (déplacement bruité)."""
    ob = plane(name, size, loc, m, rot, parent=parent, subdiv=subdivs)
    random.seed(seed)
    for v in ob.data.vertices:
        x, y = v.co.x / size[0] * 2, v.co.y / size[1] * 2
        v.co.z += (math.sin(x * 7 + seed) * math.cos(y * 5) * 0.3 + random.uniform(-0.5, 0.5) * 0.2) * sag
    solidify(ob, 0.006)
    subdiv(ob, 1)
    return ob

def hang_point(name, loc):
    """Empty marqueur (ex : point de prise, cachette, interaction)."""
    return empty('P_' + name, loc)

def obj(name):
    """Objet de l'asset en cours par son nom de base (évite les collisions .001 entre assets)."""
    for o in (_ctx['coll'].objects if _ctx['coll'] else bpy.data.objects):
        if o.name == name or (o.name.startswith(name + '.') and o.name[len(name) + 1:].isdigit()):
            return o
    raise KeyError(name)

def cloth_sim(ob, colliders, frames=45, pin_group=None, stiff=8.0, mass=0.25):
    """Simule un tissu (drap, nappe) qui retombe sur des objets, puis fige le résultat."""
    sc = bpy.context.scene
    cols = []
    for c in colliders:
        md = c.modifiers.new('col', 'COLLISION'); cols.append((c, md))
        c.collision.thickness_outer = 0.01; c.collision.cloth_friction = 8
    cm = ob.modifiers.new('cloth', 'CLOTH')
    st = cm.settings
    st.quality = 6; st.mass = mass; st.tension_stiffness = stiff; st.compression_stiffness = stiff
    st.bending_stiffness = 0.6; st.air_damping = 1.0
    cm.collision_settings.use_self_collision = False
    cm.collision_settings.distance_min = 0.008
    cm.point_cache.frame_start = 1; cm.point_cache.frame_end = frames
    if pin_group: st.vertex_group_mass = pin_group
    sc.frame_start = 1; sc.frame_end = frames
    for f in range(1, frames + 1):
        sc.frame_set(f)
    _apply_mods(ob)
    sc.frame_set(1)
    for c, md in cols: c.modifiers.remove(md)
    return ob
