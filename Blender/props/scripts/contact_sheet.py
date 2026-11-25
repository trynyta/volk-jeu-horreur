# Planche contact des vignettes : rangées = clés de l'index (ordre), colonnes = candidats.
import bpy, json, sys, os, numpy as np
argv = sys.argv[sys.argv.index('--')+1:]
idx = json.load(open(argv[0])); out = argv[1]; keys = argv[2].split(',') if len(argv) > 2 else list(idx)
S = 160; cols = max(len(idx[k]) for k in keys)
H = S*len(keys); W = S*cols
canvas = np.zeros((H, W, 4), np.float32); canvas[..., 3] = 1
for r, k in enumerate(keys):
    for c, it in enumerate(idx[k]):
        if not os.path.exists(os.path.abspath(it['thumb'])): continue
        try: im = bpy.data.images.load(os.path.abspath(it['thumb']))
        except Exception: continue
        im.scale(S, S)
        px = np.array(im.pixels[:], np.float32).reshape(S, S, 4)
        y0 = H - (r+1)*S
        canvas[y0:y0+S, c*S:(c+1)*S] = px
        canvas[y0:y0+S, c*S:c*S+2] = [1, 0, 0, 1]
img = bpy.data.images.new('sheet', W, H); img.pixels = canvas.ravel()
img.filepath_raw = out; img.file_format = 'PNG'; img.save()
print('SHEET', out, keys)
