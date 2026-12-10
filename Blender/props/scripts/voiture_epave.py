# Épave de voiture (BlenderKit gratuit « VW Beetle wreck », royalty free) préparée pour Unity :
# capot avant détaché (nœud « Capot », origine = charnière côté pare-brise), bac de coffre, textures 2K.
# blender -b Blender/assets/bk_models/voiture.blend --python voiture_epave.py -- [preview.png]
import bpy, bmesh, os, sys, math
from mathutils import Vector
args = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
OUT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..', '..', 'My project', 'Assets', 'Props', 'Jardin', 'Voiture_Epave'))
os.makedirs(OUT, exist_ok=True)
car = bpy.data.objects['VW Beetle wreck']; car.name = 'Carrosserie'
me = car.data
bpy.context.view_layer.objects.active = car; car.select_set(True)

# 1) capot : faces de la tôle devant le pare-brise, entre les ailes, au-dessus de la ligne des phares
body_idx = [i for i, m in enumerate(me.materials) if m.name in ('Bbody', 'Bmetal')]
bm = bmesh.new(); bm.from_mesh(me)
HY0, HY1, HX, HZ = -2.32, -1.02, 0.47, 0.58
sel = []
for f in bm.faces:
    c = f.calc_center_median(); n = f.normal
    if f.material_index in body_idx and HY0 < c.y < HY1 and abs(c.x) < HX and c.z > HZ and (n.z > 0.2 or n.y < -0.5):
        sel.append(f)
for f in bm.faces: f.select = False
for f in sel: f.select = True
print('faces capot', len(sel))
hinge = Vector((0, max(v.co.y for f in sel for v in f.verts), max(v.co.z for f in sel for v in f.verts)))
bm.to_mesh(me); bm.free()
bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.separate(type='SELECTED'); bpy.ops.object.mode_set(mode='OBJECT')
hood = [o for o in bpy.context.selected_objects if o != car][0]; hood.name = 'Capot_Mesh'
# tôle d'une seule face : ouvert, on voyait le capot par en dessous (face invisible) -> épaisseur réelle
hx = [v.co for v in hood.data.vertices]
HX0, HX1 = min(c.x for c in hx), max(c.x for c in hx); HYA, HYB = min(c.y for c in hx), max(c.y for c in hx)
sol = hood.modifiers.new('epaisseur', 'SOLIDIFY'); sol.thickness = 0.012; sol.offset = -1; sol.use_even_offset = True
bpy.context.view_layer.objects.active = hood; bpy.ops.object.modifier_apply(modifier=sol.name)
bpy.context.view_layer.objects.active = car
# pivot du capot = charnière (bord arrière, en haut)
piv = bpy.data.objects.new('Capot', None); bpy.context.scene.collection.objects.link(piv)
piv.location = hinge; piv.parent = car
# pas de matrice inverse de parenté (mal relue par l'import FBX d'Unity) : on garde la position monde du capot
bpy.context.view_layer.update()
keep = hood.matrix_world.copy()
hood.parent = piv; hood.matrix_parent_inverse.identity(); hood.matrix_world = keep
bpy.context.view_layer.update()

# 2) bac du coffre : caisse sombre sous le capot (on y pose la clé)
bpy.ops.mesh.primitive_cube_add(size=1)
tub = bpy.context.object; tub.name = 'Bac_Coffre'
# bac à la taille de l'ouverture du capot (avant : trop petit, on voyait le sol par les côtés)
TL = (HYB - HYA) * 0.9
# 10/12 : bac moins profond (fond à HZ-0,09) : au fond d'un bac de 26 cm, la clé était cachée par le rebord à hauteur d'yeux
tub.scale = ((HX1 - HX0) * 0.92, TL, 0.18); tub.location = ((HX0 + HX1) / 2, HYB - TL / 2 - 0.04, HZ)
bpy.ops.object.transform_apply(scale=True, location=False)
# l'avant de la caisse plonge : fond relevé et incliné côté nez (sinon il traverse la tôle avant ; trop court, on voyait le sol)
for v in tub.data.vertices:
    k = max(0.0, -v.co.y / (TL / 2))   # 0 au milieu, 1 tout à l'avant (-Y = nez)
    if v.co.z < 0: v.co.z += 0.09 * k
    if v.co.y < 0: v.co.y += 0.05 * k
bpy.ops.object.transform_apply(scale=True)
bm = bmesh.new(); bm.from_mesh(tub.data)
top = max(bm.faces, key=lambda f: f.calc_center_median().z); bmesh.ops.delete(bm, geom=[top], context='FACES')
bmesh.ops.reverse_faces(bm, faces=bm.faces[:])   # on voit l'intérieur
bm.to_mesh(tub.data); bm.free()
tub.data.materials.append(bpy.data.materials.new('Coffre_Tole'))   # tôle rouillée tuilable, affectée dans Unity
bpy.context.view_layer.objects.active = tub
bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.cube_project(cube_size=0.5); bpy.ops.object.mode_set(mode='OBJECT')
tub.parent = car
# point où poser la clé (lu par Unity)
kp = bpy.data.objects.new('Point_Cle', None); bpy.context.scene.collection.objects.link(kp)
kp.location = (0.1, tub.location.y, HZ - 0.04 - 0.13 + 0.01); kp.parent = car

# roue de secours couchée au fond du coffre avant (10/12 : la clé posée au fond était cachée par le rebord, on la pose sur la jante)
FLOOR = HZ - 0.09
WX = (HX0 + HX1) / 2                            # tub.location est remis à 0 par transform_apply : on recalcule
WY = HYB - TL / 2 - 0.04 + 0.15                 # côté pare-brise : le fond plonge côté nez
bpy.ops.mesh.primitive_torus_add(major_radius=0.2, minor_radius=0.075, major_segments=40, minor_segments=14)
tyre = bpy.context.object; tyre.name = 'Roue_Secours'
tyre.scale = (1, 1, 0.95); tyre.location = (WX, WY, FLOOR + 0.075 * 0.95)
tyre.data.materials.append(bpy.data.materials.new('Roue_Pneu'))
bpy.ops.object.transform_apply(scale=True)
bpy.ops.mesh.primitive_cylinder_add(radius=0.15, depth=0.09, vertices=32, location=(WX, WY, FLOOR + 0.045))
rim = bpy.context.object
rim.data.materials.append(bpy.data.materials.new('Roue_Jante'))
bpy.ops.object.select_all(action='DESELECT'); tyre.select_set(True); rim.select_set(True); bpy.context.view_layer.objects.active = tyre
bpy.ops.object.join()
bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.cube_project(cube_size=0.4); bpy.ops.object.mode_set(mode='OBJECT')
bpy.ops.object.shade_smooth()
tyre.parent = car
kp.location = (WX, WY + 0.2, FLOOR + 0.075 * 0.95 * 2 + 0.003)    # sur le pneu, côté pare-brise (le plus visible)

# 3) textures 2K à côté du FBX
for im in bpy.data.images:
    if im.size[0] > 2048: im.scale(2048, 2048)
    im.filepath_raw = os.path.join(OUT, im.name); im.file_format = 'PNG'; im.save()

if args:   # vignette de contrôle, capot ouvert
    piv.rotation_euler.x = math.radians(-65)
    sc = bpy.context.scene
    c = bpy.data.objects.new('cam', bpy.data.cameras.new('cam')); sc.collection.objects.link(c)
    c.location = (3.2, -5.2, 2.6); c.rotation_euler = (Vector((0, -1.2, 0.6)) - c.location).to_track_quat('-Z', 'Y').to_euler(); sc.camera = c
    s = bpy.data.objects.new('s', bpy.data.lights.new('s', 'SUN')); s.data.energy = 4; s.rotation_euler = (0.7, 0.2, 0.4); sc.collection.objects.link(s)
    sc.render.engine = 'BLENDER_EEVEE'; sc.render.resolution_x, sc.render.resolution_y = 900, 560
    sc.render.filepath = args[0]; bpy.ops.render.render(write_still=True)
    piv.rotation_euler.x = 0

for o in bpy.data.objects: o.select_set(o.name in ('Carrosserie', 'Capot', 'Capot_Mesh', 'Bac_Coffre', 'Point_Cle', 'Roue_Secours'))
bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, 'Voiture_Epave.fbx'), use_selection=True, apply_scale_options='FBX_SCALE_UNITS',
                         axis_forward='-Z', axis_up='Y', path_mode='STRIP', embed_textures=False, mesh_smooth_type='FACE', object_types={'MESH', 'EMPTY'})
print('EXPORT OK', OUT)
