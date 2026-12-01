"""Écrit ../props_dims.json : dimensions réelles de chaque prop (tirées de props.blend)."""
import bpy, json, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from commun import SCENE_DIR
with bpy.data.libraries.load(os.path.join(SCENE_DIR, "props.blend"), link=False) as (src, dst):
    dst.objects = list(src.objects)
d = {o.name[2:]: list(o["dims"]) for o in dst.objects if o and o.get("dims")}
json.dump(d, open(os.path.join(SCENE_DIR, "props_dims.json"), "w"), indent=0)
print("DIMS_OK", len(d))
