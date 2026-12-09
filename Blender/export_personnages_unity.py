"""
Exporte un personnage jouable (Fille / Homme) vers Unity : FBX + textures de couleur cuites.

Usage (Blender sans fenêtre) :
  blender -b Peronnage_Fille.blend --python export_personnages_unity.py -- <dossier_sortie> <Nom>

Ce que fait le script :
- détache la hiérarchie et applique les échelles (l'Empty racine est à 0,45 / 0,89) ;
- fige la forme « Gros » de l'homme dans le maillage (Unity n'applique pas les shape keys par défaut) ;
- cuit la couleur de chaque matériau procédural (nœuds MIX...) dans une texture, car le FBX ne garde
  que des matériaux simples ; les matériaux sans BSDF (sourcils, cheveux en cartes) prennent une couleur unie ;
- exporte seulement les os de déformation (le rig Auto-Rig Pro de l'homme a 344 os dont 68 utiles),
  en pose de repos, sans animation : les animations viennent d'Unity (Humanoid).
Écrit aussi <Nom>_materiaux.txt : matériau ; texture ; rugosité, lu par l'import Unity.
"""
import bpy, sys, os

argv = sys.argv[sys.argv.index('--') + 1:]
OUT, NAME = argv[0], argv[1]
TEX_RES = 2048
os.makedirs(OUT, exist_ok=True)
scene = bpy.context.scene

# Objets techniques de l'Auto-Rig Pro (formes des contrôleurs) : inutiles
for o in list(bpy.data.objects):
    if o.name.startswith('cs_'):
        bpy.data.objects.remove(o, do_unlink=True)

rig = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
meshes = [o for o in bpy.data.objects if o.type == 'MESH' and any(m.type == 'ARMATURE' for m in o.modifiers)]
for o in bpy.data.objects:
    o.hide_set(False); o.hide_viewport = False; o.hide_render = False

# 1) Hiérarchie à plat + échelles appliquées
bpy.ops.object.select_all(action='DESELECT')
for o in [rig] + meshes:
    o.select_set(True)
bpy.context.view_layer.objects.active = rig
bpy.ops.object.parent_clear(type='CLEAR_KEEP_TRANSFORM')   # les maillages restent déformés via leur modificateur
bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
rig.data.pose_position = 'REST'
for o in meshes:
    o.parent = rig
    o.matrix_parent_inverse = rig.matrix_world.inverted()

# 2) Shape keys figées (forme « Gros » de l'homme)
for o in meshes:
    sk = o.data.shape_keys
    if not sk:
        continue
    mix = o.shape_key_add(name='_mix', from_mix=True)
    coords = [k.co.copy() for k in mix.data]
    o.shape_key_clear()   # le maillage revient à la base...
    for v, c in zip(o.data.vertices, coords):   # ...puis prend la forme mélangée
        v.co = c

# 3) Cuisson des couleurs
scene.render.engine = 'CYCLES'
scene.cycles.samples = 4
scene.cycles.device = 'CPU'
bake = scene.render.bake
bake.use_pass_direct = False
bake.use_pass_indirect = False
bake.use_pass_color = True
bake.margin = 8

lines = []
done = {}
for o in meshes:
    if not o.data.uv_layers:
        bpy.context.view_layer.objects.active = o
        bpy.ops.object.select_all(action='DESELECT'); o.select_set(True)
        bpy.ops.object.mode_set(mode='EDIT')
        bpy.ops.mesh.select_all(action='SELECT')
        bpy.ops.uv.smart_project(angle_limit=1.15, island_margin=0.01)
        bpy.ops.object.mode_set(mode='OBJECT')
    for slot in o.material_slots:
        m = slot.material
        if m is None or m.name in done:
            continue
        bsdf = next((n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED'), None) if m.use_nodes else None
        rough = round(bsdf.inputs['Roughness'].default_value, 2) if bsdf else .8
        if bsdf is None:
            done[m.name] = ''
            lines.append(f"{m.name};;{rough};0.08,0.06,0.05")   # sourcils / cheveux en cartes : brun sombre
            continue
        safe = ''.join(c if c.isalnum() else '_' for c in m.name.strip())
        img = bpy.data.images.new(f"{NAME}_{safe}_couleur", TEX_RES, TEX_RES, alpha=False)
        node = m.node_tree.nodes.new('ShaderNodeTexImage')
        node.image = img
        m.node_tree.nodes.active = node
        # tous les objets qui partagent ce matériau sont cuits ensemble dans la même image
        users = [u for u in meshes if any(s.material == m for s in u.material_slots)]
        bpy.ops.object.select_all(action='DESELECT')
        for u in users:
            u.select_set(True)
            for s in u.material_slots:   # les autres matériaux de ces objets ne doivent pas viser cette image
                if s.material and s.material != m and s.material.use_nodes:
                    s.material.node_tree.nodes.active = None
        bpy.context.view_layer.objects.active = users[0]
        bpy.ops.object.bake(type='DIFFUSE')
        path = os.path.join(OUT, img.name + '.png')
        img.filepath_raw = path
        img.file_format = 'PNG'
        img.save()
        done[m.name] = path
        lines.append(f"{m.name};{os.path.basename(path)};{rough};")
        # matériau simple pour le FBX
        nt = m.node_tree
        for n in list(nt.nodes):
            if n not in (bsdf, node) and n.type != 'OUTPUT_MATERIAL':
                nt.nodes.remove(n)
        nt.links.new(node.outputs['Color'], bsdf.inputs['Base Color'])
        print('[Export] cuit', m.name, '->', path)

with open(os.path.join(OUT, f"{NAME}_materiaux.txt"), 'w', encoding='utf-8') as f:
    f.write('\n'.join(lines))

# 4) T-pose : les animations Humanoid d'Unity supposent des bras à l'horizontale au repos.
#    Les modèles sont en A-pose : on lève chaque bras (avec tous ses os enfants, doigts compris)
#    autour de l'épaule, puis cette pose devient la pose de repos.
import mathutils
for pb in rig.pose.bones:   # contraintes de l'Auto-Rig Pro : elles écraseraient la pose
    for c in list(pb.constraints):
        pb.constraints.remove(c)
rig.data.pose_position = 'POSE'
for pb in rig.pose.bones:
    pb.matrix_basis = mathutils.Matrix.Identity(4)
bpy.context.view_layer.update()

UPPER = {'l': ['arm.l', 'arm_stretch.l'], 'r': ['arm.r', 'arm_stretch.r']}
SKIP = ('thigh', 'leg', 'shin', 'foot', 'toes', 'shoulder', 'spine', 'neck', 'head', 'root', 'hips', 'chest')
for side, names in UPPER.items():
    upper = next((rig.pose.bones[n] for n in names if n in rig.pose.bones), None)
    if upper is None:
        continue
    pivot = upper.head.copy()
    v = (upper.tail - upper.head).normalized()
    target = mathutils.Vector((1 if side == 'l' else -1, 0, 0))
    rot = v.rotation_difference(target).to_matrix().to_4x4()
    M = mathutils.Matrix.Translation(pivot) @ rot @ mathutils.Matrix.Translation(-pivot)
    arm_bones = [pb for pb in rig.pose.bones if pb.name.endswith('.' + side)
                 and not any(s in pb.name for s in SKIP)]
    # parents d'abord : la matrice d'un os posé dépend de celle de son parent
    arm_bones.sort(key=lambda pb: len(pb.parent_recursive))
    targets = {pb.name: M @ pb.bone.matrix_local for pb in arm_bones}
    for pb in arm_bones:
        pb.matrix = targets[pb.name]
        bpy.context.view_layer.update()
    print('[Export] T-pose', side, len(arm_bones), 'os, angle', round(v.angle(target) * 57.3), '°')

for o in meshes:   # applique la pose aux maillages (modificateurs jusqu'à l'armature incluse)
    bpy.context.view_layer.objects.active = o
    bpy.ops.object.select_all(action='DESELECT'); o.select_set(True)
    while o.modifiers:
        m = o.modifiers[0]
        is_arm = m.type == 'ARMATURE'
        bpy.ops.object.modifier_apply(modifier=m.name)
        if is_arm:
            break
    mod = o.modifiers.new('rig', 'ARMATURE'); mod.object = rig
    while o.modifiers.find('rig') > 0:
        bpy.ops.object.modifier_move_up(modifier='rig')
bpy.context.view_layer.objects.active = rig
bpy.ops.object.select_all(action='DESELECT'); rig.select_set(True)
bpy.ops.object.mode_set(mode='POSE')
bpy.ops.pose.armature_apply(selected=False)
bpy.ops.object.mode_set(mode='OBJECT')
rig.data.pose_position = 'REST'

# 4 bis) Rig Auto-Rig Pro (homme) : ses os de déformation sont à plat sous « c_traj » et suivent les
#        contrôleurs par contraintes. Unity (Humanoid) veut une vraie chaîne : on la reconstruit
#        et on supprime tous les os de contrôle.
if 'root.x' in rig.data.bones:
    rig.animation_data_clear()
    P = {'spine_01.x': 'root.x', 'spine_02.x': 'spine_01.x', 'spine_03.x': 'spine_02.x',
         'neck.x': 'spine_03.x', 'head.x': 'neck.x'}
    for s in ('l', 'r'):
        P.update({
            f'shoulder.{s}': 'spine_03.x', f'arm_stretch.{s}': f'shoulder.{s}', f'arm_twist.{s}': f'arm_stretch.{s}',
            f'c_arm_twist_offset.{s}': f'arm_stretch.{s}',
            f'forearm_stretch.{s}': f'arm_stretch.{s}', f'forearm_twist.{s}': f'forearm_stretch.{s}',
            f'hand.{s}': f'forearm_stretch.{s}',
            f'thigh_stretch.{s}': 'root.x', f'thigh_twist.{s}': f'thigh_stretch.{s}',
            f'leg_stretch.{s}': f'thigh_stretch.{s}', f'leg_twist.{s}': f'leg_stretch.{s}',
            f'foot.{s}': f'leg_stretch.{s}', f'toes_01.{s}': f'foot.{s}',
            f'thumb1.{s}': f'hand.{s}', f'c_thumb2.{s}': f'thumb1.{s}', f'c_thumb3.{s}': f'c_thumb2.{s}',
        })
        for f in ('index', 'middle', 'ring', 'pinky'):
            P.update({f'c_{f}1_base.{s}': f'hand.{s}', f'{f}1.{s}': f'c_{f}1_base.{s}',
                      f'c_{f}2.{s}': f'{f}1.{s}', f'c_{f}3.{s}': f'c_{f}2.{s}'})
    keep = {b.name for b in rig.data.bones if b.use_deform}
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode='EDIT')
    eb = rig.data.edit_bones
    for name, parent in P.items():
        if name in eb and parent in eb:
            eb[name].use_connect = False
            eb[name].parent = eb[parent]
    eb['root.x'].parent = None
    for b in list(eb):
        if b.name not in keep:
            eb.remove(b)
    bpy.ops.object.mode_set(mode='OBJECT')
    print('[Export] chaîne Humanoid reconstruite,', len(rig.data.bones), 'os gardés')

# 5) FBX : os de déformation seulement, pas d'animation
bpy.ops.object.select_all(action='DESELECT')
for o in [rig] + meshes:
    o.select_set(True)
bpy.context.view_layer.objects.active = rig
bpy.ops.export_scene.fbx(
    filepath=os.path.join(OUT, f"{NAME}.fbx"), use_selection=True,
    apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y',
    object_types={'ARMATURE', 'MESH'}, use_mesh_modifiers=True, mesh_smooth_type='FACE',
    add_leaf_bones=False, use_armature_deform_only=True, bake_anim=False, path_mode='STRIP')
print('[Export] FBX ok', NAME)
