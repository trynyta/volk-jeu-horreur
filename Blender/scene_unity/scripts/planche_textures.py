"""Planche de vignettes pour comparer des textures.
blender -b --python planche_textures.py -- sortie.png chemin1 chemin2 ...
"""
import bpy, os, sys, numpy as np
BASE = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))  # dossier Blender/
a = sys.argv[sys.argv.index("--") + 1:]
out, chemins = os.path.join(BASE, a[0]), [os.path.join(BASE, p) for p in a[1:]]
TW, TH, cols = int(os.environ.get('TW', 256)), int(os.environ.get('TH', 256)), int(os.environ.get('COLS', 6))
rows = (len(chemins) + cols - 1) // cols
planche = np.zeros((rows * TH, cols * TW, 4), dtype=np.float32)
planche[..., 3] = 1
for i, p in enumerate(chemins):
    im = bpy.data.images.load(p)
    im.scale(TW, TH)
    px = np.array(im.pixels[:], dtype=np.float32).reshape(TH, TW, 4)
    r, c = i // cols, i % cols
    planche[(rows - 1 - r) * TH:(rows - r) * TH, c * TW:(c + 1) * TW] = px
img = bpy.data.images.new("planche", cols * TW, rows * TH)
img.pixels = planche.ravel()
img.filepath_raw = out
img.file_format = "PNG"
img.save()
print("PLANCHE", out)
