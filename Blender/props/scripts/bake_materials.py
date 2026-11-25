# Cuit chaque matériau BlenderKit téléchargé (bk/*.blend) en textures tuilables 1K :
# <nom>_albedo.png, _rough.png, _normal.png, _metal.png (si métal), sur un plan UV 0..1.
import bpy, os, sys, glob
argv = sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else []
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..'))
BK = os.path.join(ROOT, 'bk'); OUT = os.path.join(ROOT, 'textures'); os.makedirs(OUT, exist_ok=True)
RES = 1024
def gpu():
    p = bpy.context.preferences.addons['cycles'].preferences
    p.compute_device_type = 'OPTIX'; p.get_devices()
    for d in p.devices: d.use = d.type == 'OPTIX'
    sc = bpy.context.scene; sc.render.engine = 'CYCLES'; sc.cycles.device = 'GPU'
    sc.cycles.samples = 8; sc.render.bake.margin = 0
gpu()
files = sorted(glob.glob(os.path.join(BK, '*.blend')))
if argv: files = [f for f in files if os.path.splitext(os.path.basename(f))[0] in argv]
for f in files:
    name = os.path.splitext(os.path.basename(f))[0]
    if os.path.exists(os.path.join(OUT, name + '_albedo.png')) and not argv: continue
    bpy.ops.wm.read_factory_settings(use_empty=True); gpu()
    with bpy.data.libraries.load(f, link=False) as (src, dst):
        dst.materials = src.materials
    mats = [m for m in dst.materials if m and m.use_nodes]
    if not mats: print('NOMAT', name); continue
    # le matériau principal = celui qui a le plus de nœuds
    mat = max(mats, key=lambda m: len(m.node_tree.nodes))
    bpy.ops.mesh.primitive_plane_add(size=1)
    ob = bpy.context.active_object; ob.data.materials.append(mat)
    nt = mat.node_tree
    # images manquantes : on débranche le nœud (sinon normal magenta / noir)
    for n in list(nt.nodes):
        if n.type == 'TEX_IMAGE' and (n.image is None or n.image.size[0] == 0):
            for o in n.outputs:
                for l in list(o.links):
                    to = l.to_node
                    nt.links.remove(l)
                    if to.type == 'NORMAL_MAP':
                        for l2 in list(to.outputs[0].links): nt.links.remove(l2)
    # relief : le déplacement n'est pas cuit dans la normale -> on l'ajoute en bump
    outn = [n for n in nt.nodes if n.type == 'OUTPUT_MATERIAL' and n.inputs['Displacement'].is_linked]
    if outn:
        dn = outn[0].inputs['Displacement'].links[0].from_node
        hsrc = None
        if dn.type == 'DISPLACEMENT' and dn.inputs['Height'].is_linked:
            hsrc = dn.inputs['Height'].links[0].from_socket
        if hsrc is not None:
            for p in [n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED']:
                bump = nt.nodes.new('ShaderNodeBump'); bump.inputs['Strength'].default_value = 0.6
                bump.inputs['Distance'].default_value = 0.02
                if p.inputs['Normal'].is_linked:
                    nt.links.new(p.inputs['Normal'].links[0].from_socket, bump.inputs['Normal'])
                nt.links.new(hsrc, bump.inputs['Height'])
                nt.links.new(bump.outputs['Normal'], p.inputs['Normal'])
    img_node = nt.nodes.new('ShaderNodeTexImage'); nt.nodes.active = img_node
    def bake(kind, suffix, colorspace='sRGB', **kw):
        im = bpy.data.images.new(name + suffix, RES, RES, float_buffer=False)
        im.colorspace_settings.name = colorspace
        img_node.image = im
        nt.nodes.active = img_node
        bpy.ops.object.bake(type=kind, use_clear=True, margin=0, **kw)
        im.filepath_raw = os.path.join(OUT, name + suffix + '.png'); im.file_format = 'PNG'; im.save()
        return im
    principled = [n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED']
    # metal : on branche la source de Metallic dans Base Color, Metallic=0, et on cuit la couleur diffuse
    saved = []
    has_metal = False
    for p in principled:
        mi = p.inputs['Metallic']; bi = p.inputs['Base Color']
        src_link = mi.links[0].from_socket if mi.is_linked else None
        bsrc = bi.links[0].from_socket if bi.is_linked else None
        saved.append((p, src_link, mi.default_value, bsrc, tuple(bi.default_value)))
        if src_link is not None or mi.default_value > 0.01: has_metal = True
    if has_metal:
        for p, sl, mv, bs, bv in saved:
            for l in list(p.inputs['Base Color'].links): nt.links.remove(l)
            if sl is not None:
                for l in list(p.inputs['Metallic'].links): nt.links.remove(l)
                nt.links.new(sl, p.inputs['Base Color'])
            else:
                p.inputs['Base Color'].default_value = (mv, mv, mv, 1)
            p.inputs['Metallic'].default_value = 0
        bake('DIFFUSE', '_metal', 'Non-Color', pass_filter={'COLOR'})
        for p, sl, mv, bs, bv in saved:
            for l in list(p.inputs['Base Color'].links): nt.links.remove(l)
            if bs is not None: nt.links.new(bs, p.inputs['Base Color'])
            else: p.inputs['Base Color'].default_value = bv
    else:
        for p in principled: p.inputs['Metallic'].default_value = 0
    for p in principled:
        for l in list(p.inputs['Metallic'].links): nt.links.remove(l)
        p.inputs['Metallic'].default_value = 0
    bake('DIFFUSE', '_albedo', 'sRGB', pass_filter={'COLOR'})
    bake('ROUGHNESS', '_rough', 'Non-Color')
    bake('NORMAL', '_normal', 'Non-Color', normal_space='TANGENT')
    print('BAKED', name, 'metal' if has_metal else '')
