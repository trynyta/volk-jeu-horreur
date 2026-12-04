"""Migration unique de maison_refonte.blend vers la nouvelle règle d'échelles (meuble entier agrandi, pas le corps seul).
blender -b maison_refonte.blend --python migrer_echelles.py
Ne pas passer par refonte.py : il réécrit les positions d'origine (mw0) de tous les objets.
"""
import bpy, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import echelles

echelles.migrer()
bpy.ops.wm.save_mainfile(compress=False)
print("SAUVE", bpy.data.filepath)
