# -*- coding: utf-8 -*-
"""Export Unity (URP) des props.

Pour chaque asset (Empty racine A_<Nom>) :
  1. remet portes / couvercles / tiroirs en position fermée,
  2. fusionne les meshes par nœud parent (moins de draw calls), le verre à part,
  3. déplie un UV d'atlas commun et cuit (Cycles GPU) :
       <Nom>_BaseMap.png, <Nom>_MetallicSmooth.png (R = métal, A = lissé), <Nom>_Normal.png,
       <Nom>_Emission.png (si l'objet éclaire),
  4. exporte <Nom>.fbx (Y vers le haut, échelle 1 = 1 m) dans My project/Assets/Props/<Catégorie>/<Nom>/.

blender -b --factory-startup --python export_unity.py -- <module,module...> [asset1,asset2]
"""
import bpy, bmesh, os, sys, math, importlib, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import lib

UNITY = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..', '..', 'My project', 'Assets', 'Props'))
MOVABLE = ('porte', 'couvercle', 'tiroir', 'abattant', 'volet', 'trappe')
SAMPLES = 12
MAX_TRIS = 25000

def is_glass(m):
    if m is None or not m.node_tree: return False
    for n in m.node_tree.nodes:
        if n.type == 'BSDF_PRINCIPLED':
            t = n.inputs['Transmission Weight']
            if t.is_linked or t.default_value > 0.5: return True
    return False

def has_emission(m):
    if m is None or not m.node_tree: return False
    for n in m.node_tree.nodes:
        if n.type == 'BSDF_PRINCIPLED':
            if n.inputs['Emission Strength'].default_value > 0.01: return True
    return False

def reset_movables(root):
    for o in root.children_recursive:
        if o.type == 'EMPTY' and o.name.split('.')[0].rstrip('0123456789-').startswith(MOVABLE):
            o.rotation_euler = (0, 0, 0)
            if 'rest_loc' in o: o.location = o['rest_loc']

def join_by_parent(root):
    """Fusionne les meshes enfants directs de chaque nœud (opaque d'un côté, verre de l'autre)."""
    bpy.context.view_layer.update()
    nodes = [root] + [o for o in root.children_recursive if o.type == 'EMPTY']
    out = []
    for nd in nodes:
        for glass in (False, True):
            kids = [c for c in nd.children if c.type == 'MESH' and len(c.data.polygons) and not c.get('_joined')]
            grp = [c for c in kids if any(is_glass(s.material) for s in c.material_slots) == glass]
            if not grp: continue
            for o in bpy.context.selected_objects: o.select_set(False)
            for c in grp: c.select_set(True)
            bpy.context.view_layer.objects.active = grp[0]
            if len(grp) > 1: bpy.ops.object.join()
            ob = bpy.context.view_layer.objects.active
            ob.name = (nd.name[2:] if nd == root else nd.name) + ('_Verre' if glass else '_Mesh')
            ob['glass'] = glass; ob['_joined'] = True
            out.append(ob)
    return out

def atlas_uv(meshes, margin=0.004):
    for o in bpy.context.selected_objects: o.select_set(False)
    for o in meshes:
        uv = o.data.uv_layers.get('Atlas') or o.data.uv_layers.new(name='Atlas')
        o.data.uv_layers.active = uv
        o.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=math.radians(60), island_margin=margin, area_weight=0.0, correct_aspect=True, scale_to_bounds=False)
    try:
        bpy.ops.uv.pack_islands(margin=margin, rotate=True, shape_method='CONCAVE')
    except Exception:
        bpy.ops.uv.pack_islands(margin=margin, rotate=True)
    bpy.ops.object.mode_set(mode='OBJECT')

def _bsdf(m):
    for n in m.node_tree.nodes:
        if n.type == 'BSDF_PRINCIPLED': return n
    return None

def _out(m):
    for n in m.node_tree.nodes:
        if n.type == 'OUTPUT_MATERIAL' and n.is_active_output: return n
    return [n for n in m.node_tree.nodes if n.type == 'OUTPUT_MATERIAL'][0]

def bake_pass(meshes, mats, img, kind, channel=None):
    """kind = 'NORMAL' (normale tangente) ou 'EMIT' avec channel parmi base/rough/metal/emit."""
    nodes_added = []
    saved = []
    for m in mats:
        nt = m.node_tree
        t = nt.nodes.new('ShaderNodeTexImage'); t.image = img; t.name = '_bake_img'
        nodes_added.append((m, t)); nt.nodes.active = t
        if kind == 'EMIT':
            bs = _bsdf(m); out = _out(m)
            em = nt.nodes.new('ShaderNodeEmission'); nodes_added.append((m, em))
            old = out.inputs['Surface'].links[0].from_socket if out.inputs['Surface'].is_linked else None
            saved.append((m, out, old))
            if bs is None:
                em.inputs['Color'].default_value = (0, 0, 0, 1)
            else:
                sock = {'base': 'Base Color', 'rough': 'Roughness', 'metal': 'Metallic', 'emit': 'Emission Color'}[channel]
                src = bs.inputs[sock]
                if src.is_linked:
                    nt.links.new(src.links[0].from_socket, em.inputs['Color'])
                else:
                    v = src.default_value
                    em.inputs['Color'].default_value = tuple(v) if hasattr(v, '__len__') else (v, v, v, 1)
                if channel == 'emit':
                    em.inputs['Strength'].default_value = min(1.0, bs.inputs['Emission Strength'].default_value)
            nt.links.new(em.outputs[0], out.inputs['Surface'])
    for o in bpy.context.selected_objects: o.select_set(False)
    for o in meshes: o.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    if kind == 'NORMAL':
        bpy.ops.object.bake(type='NORMAL', normal_space='TANGENT', margin=8, use_clear=True, uv_layer='Atlas')
    else:
        bpy.ops.object.bake(type='EMIT', margin=8, use_clear=True, uv_layer='Atlas')
    for m, out, old in saved:
        if old is not None: m.node_tree.links.new(old, out.inputs['Surface'])
    for m, n in nodes_added: m.node_tree.nodes.remove(n)

def px(img):
    a = np.empty(img.size[0] * img.size[1] * 4, np.float32); img.pixels.foreach_get(a)
    return a.reshape(img.size[1], img.size[0], 4)

def save_png(arr, path, colorspace='sRGB'):
    h, w = arr.shape[:2]
    im = bpy.data.images.new(os.path.basename(path), w, h, alpha=True, float_buffer=False)
    im.colorspace_settings.name = colorspace
    im.pixels.foreach_set(np.ascontiguousarray(arr, np.float32).ravel())
    im.filepath_raw = path; im.file_format = 'PNG'; im.save()
    bpy.data.images.remove(im)

def export_asset(root, cat):
    name = root.name[2:]
    outdir = os.path.join(UNITY, cat, name); os.makedirs(outdir, exist_ok=True)
    reset_movables(root)
    meshes = join_by_parent(root)
    # budget de triangles : on décime les gros meshes si l'asset dépasse MAX_TRIS
    def ntris(o): return sum(len(p.vertices) - 2 for p in o.data.polygons)
    total = sum(ntris(o) for o in meshes)
    if total > MAX_TRIS:
        ratio = max(0.3, MAX_TRIS / total)
        for o in meshes:
            if ntris(o) > 2000:
                md = o.modifiers.new('dec', 'DECIMATE'); md.ratio = ratio; md.use_collapse_triangulate = False
                lib._apply_mods(o)
    opaque = [o for o in meshes if not o.get('glass')]
    c, size = _bounds(meshes)
    dim = max(size)
    res = 512 if dim < 0.35 else 1024 if dim < 1.6 else 2048
    tris = sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for o in meshes)
    if opaque:
        atlas_uv(opaque, margin=2.0 / res * 2)
        mats = []
        for o in opaque:
            for s in o.material_slots:
                if s.material and s.material not in mats: mats.append(s.material)
        def new_img(nm, cs, f=False):
            im = bpy.data.images.new(nm, res, res, alpha=True, float_buffer=f); im.colorspace_settings.name = cs; return im
        base = new_img(name + '_base', 'sRGB'); bake_pass(opaque, mats, base, 'EMIT', 'base')
        rough = new_img(name + '_rough', 'Non-Color'); bake_pass(opaque, mats, rough, 'EMIT', 'rough')
        metal = new_img(name + '_metal', 'Non-Color'); bake_pass(opaque, mats, metal, 'EMIT', 'metal')
        nrm = new_img(name + '_nrm', 'Non-Color'); bake_pass(opaque, mats, nrm, 'NORMAL')
        emit_any = any(has_emission(m) for m in mats)
        B = px(base); R = px(rough); M = px(metal); N = px(nrm)
        B[..., 3] = 1
        save_png(B, os.path.join(outdir, name + '_BaseMap.png'))
        ms = np.zeros_like(B); ms[..., 0] = M[..., 0]; ms[..., 1] = M[..., 0]; ms[..., 2] = M[..., 0]; ms[..., 3] = 1 - R[..., 0]
        save_png(ms, os.path.join(outdir, name + '_MetallicSmooth.png'), 'Non-Color')
        N[..., 3] = 1
        save_png(N, os.path.join(outdir, name + '_Normal.png'), 'Non-Color')
        if emit_any:
            em = new_img(name + '_emit', 'sRGB'); bake_pass(opaque, mats, em, 'EMIT', 'emit')
            E = px(em); E[..., 3] = 1
            save_png(E, os.path.join(outdir, name + '_Emission.png'))
        # matériau unique de l'asset (Unity le remplace par le matériau URP créé par l'importeur)
        ma = bpy.data.materials.new('MA_' + name)
        for o in opaque:
            o.data.materials.clear(); o.data.materials.append(ma)
            # ne garder que l'UV d'atlas
            for uv in list(o.data.uv_layers):
                if uv.name != 'Atlas': o.data.uv_layers.remove(uv)
            o.data.uv_layers['Atlas'].name = 'UVMap'
    for o in meshes:
        if o.get('glass'):
            o.data.materials.clear(); o.data.materials.append(bpy.data.materials.get('MA_Verre') or bpy.data.materials.new('MA_Verre'))
    # export FBX : la racine et sa hiérarchie
    for o in bpy.context.selected_objects: o.select_set(False)
    root.select_set(True)
    for o in root.children_recursive: o.select_set(True)
    bpy.context.view_layer.objects.active = root
    loc = root.location.copy(); root.location = (0, 0, 0)
    bpy.ops.export_scene.fbx(filepath=os.path.join(outdir, name + '.fbx'), use_selection=True, object_types={'EMPTY', 'MESH'},
                             apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y', bake_space_transform=False,
                             use_mesh_modifiers=True, mesh_smooth_type='FACE', add_leaf_bones=False, bake_anim=False,
                             path_mode='STRIP', embed_textures=False, use_custom_props=False)
    root.location = loc
    print(f'EXPORT {cat}/{name} tris={tris} res={res}')
    return tris

def _bounds(objs):
    from mathutils import Vector
    pts = [o.matrix_world @ Vector(c) for o in objs for c in o.bound_box]
    mn = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    mx = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    return (mn + mx) / 2, mx - mn

if __name__ == '__main__':
    argv = sys.argv[sys.argv.index('--') + 1:]
    mods = argv[0].split(',')
    only = argv[1].split(',') if len(argv) > 1 and argv[1] else None
    for modname in mods:
        lib.clear_scene()
        sc = lib.gpu_cycles(SAMPLES)
        sc.render.bake.margin = 8
        mod = importlib.import_module(modname)
        if only:
            for n in only:
                if n in getattr(mod, 'BUILDERS', {}): mod.BUILDERS[n]()
        else:
            mod.build_all()
        # sauvegarde du .blend source (avant cuisson) pour retouches
        blend_dir = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', 'blend')); os.makedirs(blend_dir, exist_ok=True)
        if not only:
            bpy.ops.wm.save_as_mainfile(filepath=os.path.join(blend_dir, f'Props_{modname}.blend'), compress=True)
        roots = [o for o in bpy.data.objects if o.name.startswith('A_') and o.parent is None]
        total = 0
        for r in roots:
            cat = r.users_collection[0].name  # A_<Nom> -> parent C_<Cat>
            cat = next((c.name[2:] for c in bpy.data.collections if r.users_collection[0].name in [x.name for x in c.children]), 'Divers')
            try:
                total += export_asset(r, cat)
            except Exception as e:
                import traceback; traceback.print_exc(); print('FAIL', r.name, e)
        print('MODULE', modname, 'tris', total)
        # signal pour Unity : import automatique des props à la prochaine ouverture (PropsAutoSetup.cs)
        open(os.path.join(UNITY, '..', '..', 'props_a_importer.flag'), 'w').close()
