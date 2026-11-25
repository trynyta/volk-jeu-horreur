# Exporte le monstre de Monster.blend vers Unity (Assets/Monster/Monster.fbx).
# - exporte seulement l'armature "Monster" et tout ce qui y est attaché (corps, tête, sang, couteaux) ;
# - copie les textures utilisées dans Assets/Monster/Textures (noms uniques : <Matériau>_<fichier>),
#   Unity les retrouve tout seul grâce à la recherche de textures du FBX ;
# - mêmes réglages d'export que build_monster.py (axes, échelle, animations).
# Lancer : blender -b Monster.blend --python export_monster_unity.py
import bpy, os, re, shutil

HERE = os.path.dirname(bpy.data.filepath)
ASSETS = os.path.normpath(os.path.join(HERE, "..", "My project", "Assets", "Monster"))
TEX = os.path.join(ASSETS, "Textures")
OUT_FBX = os.path.join(ASSETS, "Monster.fbx")
os.makedirs(TEX, exist_ok=True)

# Cartes inutiles dans Unity (relief Blender uniquement)
SKIP = re.compile(r"(displacement|height|disp|bump)", re.I)

arm = bpy.data.objects.get("Monster")
if arm is None or arm.type != 'ARMATURE':
    raise SystemExit("Armature 'Monster' introuvable")

def descendants(o):
    for c in o.children:
        yield c
        yield from descendants(c)

objs = [arm] + [o for o in descendants(arm) if o.type in {'MESH', 'ARMATURE'}]

# Rendre visibles / sélectionnables (l'export n'exporte que la sélection)
for o in objs:
    o.hide_set(False)
    o.hide_viewport = False
    o.hide_select = False
bpy.ops.object.select_all(action='DESELECT')
for o in objs:
    try:
        o.select_set(True)
    except RuntimeError:
        pass
bpy.context.view_layer.objects.active = arm

# Textures des matériaux exportés : copie avec un nom unique
copied = {}
safe = lambda s: re.sub(r"[^A-Za-z0-9_\-]+", "_", s).strip("_")
for o in objs:
    if o.type != 'MESH':
        continue
    for slot in o.material_slots:
        m = slot.material
        if m is None or not m.use_nodes:
            continue
        for n in m.node_tree.nodes:
            if n.type != 'TEX_IMAGE' or n.image is None or n.image in copied:
                continue
            img = n.image
            src = bpy.path.abspath(img.filepath)
            base = os.path.basename(src)
            if SKIP.search(base) or not os.path.isfile(src):
                continue
            name = "Monster_" + safe(m.name) + "_" + safe(os.path.splitext(base)[0]) + os.path.splitext(base)[1].lower()
            dst = os.path.join(TEX, name)
            shutil.copyfile(src, dst)
            img.filepath = dst          # le FBX référencera ce nom
            copied[img] = name

print("TEXTURES_COPIEES", len(copied))

bpy.ops.export_scene.fbx(
    filepath=OUT_FBX, use_selection=True, use_visible=False, object_types={'ARMATURE', 'MESH'},
    apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y',
    use_armature_deform_only=True, add_leaf_bones=False, primary_bone_axis='Y', secondary_bone_axis='X',
    bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False,
    bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0,
    mesh_smooth_type='FACE', use_mesh_modifiers=False, path_mode='STRIP', embed_textures=False)

print("EXPORT_OK", OUT_FBX, [o.name for o in objs])
