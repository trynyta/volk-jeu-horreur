# -*- coding: utf-8 -*-
"""Vérifie un export : ré-importe <Nom>.fbx, rebranche ses textures cuites et rend une vignette.
blender -b --factory-startup --python verify_export.py -- <Categorie/Nom>[,...] <dossier_sortie>"""
import bpy, sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import lib, studio
from export_unity import UNITY

argv = sys.argv[sys.argv.index('--') + 1:]
items = argv[0].split(','); out = argv[1]
lib.clear_scene()
roots = []
for it in items:
    d = os.path.join(UNITY, it); name = os.path.basename(it)
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=os.path.join(d, name + '.fbx'))
    new = [o for o in bpy.data.objects if o not in before]
    root = [o for o in new if o.parent is None][0]
    root.name = 'A_' + name + '_import'
    m = bpy.data.materials.new('chk_' + name)
    try: m.use_nodes = True
    except Exception: pass
    nt = m.node_tree; bs = nt.nodes['Principled BSDF']
    def img(sfx, cs):
        t = nt.nodes.new('ShaderNodeTexImage'); t.image = bpy.data.images.load(os.path.join(d, f'{name}_{sfx}.png')); t.image.colorspace_settings.name = cs; return t
    b = img('BaseMap', 'sRGB'); nt.links.new(b.outputs[0], bs.inputs['Base Color'])
    ms = img('MetallicSmooth', 'Non-Color'); ms.image.alpha_mode = 'CHANNEL_PACKED'
    nt.links.new(ms.outputs[0], bs.inputs['Metallic'])
    inv = nt.nodes.new('ShaderNodeMath'); inv.operation = 'SUBTRACT'; inv.inputs[0].default_value = 1
    nt.links.new(ms.outputs['Alpha'], inv.inputs[1]); nt.links.new(inv.outputs[0], bs.inputs['Roughness'])
    n = img('Normal', 'Non-Color'); nm = nt.nodes.new('ShaderNodeNormalMap')
    nt.links.new(n.outputs[0], nm.inputs['Color']); nt.links.new(nm.outputs[0], bs.inputs['Normal'])
    glass = lib.mat_glass()
    for o in new:
        if o.type == 'MESH':
            for s in o.material_slots:
                s.material = glass if (s.material and 'Verre' in s.material.name) else m
    roots.append(root)
studio.render_all(roots, out, samples=48, res=600)
