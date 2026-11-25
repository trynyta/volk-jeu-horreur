# Construit un module d'assets et rend les vignettes de contrôle.
# blender -b --factory-startup --python run_build.py -- <module> <outdir> [asset1,asset2] [--save fichier.blend]
import sys, os, importlib
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
argv = sys.argv[sys.argv.index('--') + 1:]
import lib, studio
lib.clear_scene()
mod = importlib.import_module(argv[0])
only = argv[2].split(',') if len(argv) > 2 and argv[2] and not argv[2].startswith('--') else None
if only and hasattr(mod, 'BUILDERS'):
    for n in only: mod.BUILDERS[n]()
else:
    mod.build_all()
roots = [o for o in __import__('bpy').data.objects if o.name.startswith('A_') and o.parent is None]
# (avec une liste, seuls ces builders ont été construits)
if '--save' in argv:
    import bpy; bpy.ops.wm.save_as_mainfile(filepath=argv[argv.index('--save') + 1])
if '--norender' not in argv:
    studio.render_all(roots, argv[1], samples=int(os.environ.get('SAMPLES', 48)), res=int(os.environ.get('RES', 600)))
