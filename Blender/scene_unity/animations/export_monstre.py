"""Exporte le monstre avec ses animations (dont les courses irrégulières) en FBX dans le dossier d'attente.
Mêmes réglages que build_monster.py, mais jamais dans le projet Unity."""
import bpy, sys
out = sys.argv[sys.argv.index("--") + 1]
for lc in bpy.context.view_layer.layer_collection.children:
    if lc.name == "Monster_Sculpt_HighPoly":
        lc.exclude = True
bpy.ops.object.select_all(action="DESELECT")
bpy.ops.export_scene.fbx(filepath=out, use_selection=False, use_visible=True, object_types={"ARMATURE", "MESH"},
    apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y", use_armature_deform_only=True, add_leaf_bones=False,
    primary_bone_axis="Y", secondary_bone_axis="X", bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False,
    bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0, mesh_smooth_type="FACE", use_mesh_modifiers=False, path_mode="AUTO")
print("EXPORT_MONSTRE_OK", out)
