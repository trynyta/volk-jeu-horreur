"""Refonte complète de la scène, rejouable depuis l'import d'origine.
blender -b maison_unity_ORIGINAL.blend --python refonte.py -- [phases]   (défaut : toutes)
Écrit ../maison_refonte.blend
"""
import bpy, os, sys, importlib
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import commun
importlib.reload(commun)

PHASES = ["jardin", "materiaux", "sol", "echelles", "facade", "vegetation", "herbe", "habillage", "decals", "degats", "details", "battants", "remplacements", "portes", "coherence", "eclairage"]

args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
choix = args[0].split(",") if args and args[0] else PHASES

commun.tag_chemins_unity()
for ph in PHASES:
    if ph not in choix:
        continue
    chemin = os.path.join(commun.ICI, ph + ".py")
    if not os.path.exists(chemin):
        print("PHASE_ABSENTE", ph)
        continue
    m = importlib.import_module(ph)
    importlib.reload(m)
    m.run()
    print("PHASE_OK", ph)

sortie = os.path.join(commun.SCENE_DIR, "maison_refonte.blend")
bpy.ops.wm.save_as_mainfile(filepath=sortie, compress=False)
print("SAUVE", sortie)
