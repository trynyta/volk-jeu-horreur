# Grille d'images : grid.py -- out.png cols size img1 img2 ...
import bpy, sys, numpy as np, os
a = sys.argv[sys.argv.index('--')+1:]; out, cols, S = a[0], int(a[1]), int(a[2]); ims = a[3:]
rows = (len(ims)+cols-1)//cols; H, W = rows*S, cols*S
cv = np.zeros((H, W, 4), np.float32); cv[..., 3] = 1
for i, p in enumerate(ims):
    if not os.path.exists(p): continue
    im = bpy.data.images.load(p); im.scale(S, S)
    px = np.array(im.pixels[:], np.float32).reshape(S, S, 4)
    r, c = divmod(i, cols); y0 = H-(r+1)*S
    cv[y0:y0+S, c*S:(c+1)*S] = px; cv[y0:y0+S, c*S:c*S+1] = [1,0,0,1]
img = bpy.data.images.new('g', W, H); img.pixels = cv.ravel(); img.filepath_raw = out; img.file_format = 'PNG'; img.save()
