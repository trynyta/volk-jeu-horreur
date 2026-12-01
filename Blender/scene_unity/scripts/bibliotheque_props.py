"""Importe tous les props du projet (FBX exportés vers Unity) dans ../props.blend, textures rebranchées.
blender -b --factory-startup --python bibliotheque_props.py
Chaque prop : objet « P_<Nom> », origine au sol centrée, face avant vers -Y, propriété « categorie ».
"""
import bpy, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import importlib.util
spec = importlib.util.spec_from_file_location("biblio", os.path.join(os.path.dirname(os.path.abspath(__file__)), "bibliotheque.py"))
from commun import *

# On réutilise prop_fbx / fusionner sans lancer main() de bibliotheque.py
src = open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "bibliotheque.py"), encoding="utf-8").read()
src = src.replace("\nmain()\n", "\n")
ns = {"__file__": os.path.join(os.path.dirname(os.path.abspath(__file__)), "bibliotheque.py")}
exec(compile(src, "bibliotheque.py", "exec"), ns)

PROPS = ns["PROPS"]
EXCLUS = {"Items", "Items_Rituel", "_Commun"}   # objets de gameplay : déjà gérés par le jeu


def main():
    ns["vider"]()
    c = collection("Props")
    n = 0
    for cat in sorted(os.listdir(PROPS)):
        d = os.path.join(PROPS, cat)
        if cat in EXCLUS or not os.path.isdir(d):
            continue
        for nom in sorted(os.listdir(d)):
            if not os.path.exists(os.path.join(d, nom, nom + ".fbx")):
                continue
            try:
                o = ns["prop_fbx"](cat, nom)
            except Exception as e:
                print("PROP_ECHEC", cat, nom, e)
                continue
            for uc in o.users_collection:
                uc.objects.unlink(o)
            c.objects.link(o)
            o["categorie"] = cat
            lo, hi = bbox([o])
            o["dims"] = list(hi - lo)
            n += 1
            print("PROP %-14s %-24s dims=(%.2f,%.2f,%.2f)" % (cat, nom, *(hi - lo)))
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(SCENE_DIR, "props.blend"))
    print("PROPS_OK", n)


main()
