# -*- coding: utf-8 -*-
"""Génère les images de décor : portraits de famille (sépia, abîmés), dessins d'enfant au loup,
tableaux sombres, icône, étiquettes (piles, boisson, allumettes), calendrier.
Lancer : blender -b --factory-startup --python gen_images.py"""
import bpy, numpy as np, os, math, random
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..'))
OUT = os.path.join(ROOT, 'textures', 'images'); os.makedirs(OUT, exist_ok=True)
rng = np.random.default_rng(7)

def save(a, name):
    h, w = a.shape[:2]
    if a.shape[2] == 3: a = np.concatenate([a, np.ones((h, w, 1))], 2)
    im = bpy.data.images.new(name, w, h, alpha=True)
    im.pixels = np.clip(a[::-1], 0, 1).astype(np.float32).ravel()
    im.filepath_raw = os.path.join(OUT, name + '.png'); im.file_format = 'PNG'; im.save()
    print('IMG', name)

def grid(h, w):
    y, x = np.mgrid[0:h, 0:w].astype(np.float32)
    return x / w, y / h

def blur(a, r=3):
    k = np.ones(2 * r + 1) / (2 * r + 1)
    for ax in (0, 1):
        a = np.apply_along_axis(lambda m: np.convolve(m, k, mode='same'), ax, a)
    return a

def noise(h, w, scale=8, octaves=5, seed=0):
    r = np.random.default_rng(seed); out = np.zeros((h, w)); amp = 1; tot = 0
    for o in range(octaves):
        s = int(scale * 2 ** o)
        g = r.random((s + 2, s + 2))
        yi = np.linspace(0, s, h); xi = np.linspace(0, s, w)
        y0 = yi.astype(int); x0 = xi.astype(int); fy = (yi - y0)[:, None]; fx = (xi - x0)[None, :]
        fy = fy * fy * (3 - 2 * fy); fx = fx * fx * (3 - 2 * fx)
        a = g[y0][:, x0]; b = g[y0][:, x0 + 1]; c = g[y0 + 1][:, x0]; d = g[y0 + 1][:, x0 + 1]
        out += amp * (a * (1 - fx) * (1 - fy) + b * fx * (1 - fy) + c * (1 - fx) * fy + d * fx * fy)
        tot += amp; amp *= 0.5
    return out / tot

def ellipse(x, y, cx, cy, rx, ry, soft=0.01):
    d = ((x - cx) / rx) ** 2 + ((y - cy) / ry) ** 2
    return np.clip((1 - d) / (soft * 20 / max(rx, 0.01)) + 0.5, 0, 1)

def stroke(img, pts, width, color, alpha=1.0, wobble=0.004, seed=0):
    """Trait de crayon gras le long de points normalisés (x,y), y vers le bas."""
    h, w = img.shape[:2]; r = np.random.default_rng(seed)
    yy, xx = np.mgrid[0:h, 0:w]
    for (x0, y0), (x1, y1) in zip(pts[:-1], pts[1:]):
        n = int(max(abs(x1 - x0) * w, abs(y1 - y0) * h) / 2) + 2
        for t in np.linspace(0, 1, n):
            cx = (x0 + (x1 - x0) * t + r.normal(0, wobble)) * w
            cy = (y0 + (y1 - y0) * t + r.normal(0, wobble)) * h
            rr = width * w * r.uniform(0.7, 1.1)
            x0i, x1i = int(max(cx - rr - 1, 0)), int(min(cx + rr + 2, w))
            y0i, y1i = int(max(cy - rr - 1, 0)), int(min(cy + rr + 2, h))
            if x1i <= x0i or y1i <= y0i: continue
            sub = ((xx[y0i:y1i, x0i:x1i] - cx) ** 2 + (yy[y0i:y1i, x0i:x1i] - cy) ** 2) < rr * rr
            grain = r.random(sub.shape) > 0.25
            m = (sub & grain)[..., None] * alpha
            img[y0i:y1i, x0i:x1i] = img[y0i:y1i, x0i:x1i] * (1 - m) + np.array(color) * m

def age(img, seed=0, stains=0.5, scratches=40, vign=0.6):
    h, w = img.shape[:2]; x, y = grid(h, w)
    n = noise(h, w, 4, 6, seed)
    img = img * (1 - stains * np.clip((n - 0.55) * 4, 0, 1))[..., None] * np.array([1, 0.95, 0.85]) \
        + stains * np.clip((n - 0.55) * 4, 0, 1)[..., None] * np.array([0.3, 0.2, 0.08])
    v = 1 - vign * np.clip(((x - 0.5) ** 2 + (y - 0.5) ** 2) * 2.2, 0, 1)
    img = img * v[..., None]
    r = np.random.default_rng(seed)
    for i in range(scratches):
        x0, y0 = r.random(), r.random(); a = r.uniform(0, math.pi); L = r.uniform(0.03, 0.3)
        stroke(img, [(x0, y0), (x0 + math.cos(a) * L, y0 + math.sin(a) * L)], 0.0015, [0.85, 0.8, 0.7], 0.6, 0.001, seed + i)
    img = img + (r.random(img.shape[:2])[..., None] - 0.5) * 0.06
    return np.clip(img, 0, 1)

def sepia(gray):
    return np.stack([gray * 1.0, gray * 0.82, gray * 0.6], -1)

def portrait(name, kind, seed, scratched=False):
    H, W = 512, 384; x, y = grid(H, W); y = 1 - y  # y vers le haut
    bg = 0.55 + 0.25 * noise(H, W, 3, 4, seed) - 0.25 * y
    g = bg.copy()
    # personnages : (cx, taille, cheveux)
    figs = {'grand_mere': [(0.5, 1.0, 'scarf')], 'grand_pere': [(0.5, 1.0, 'beard')],
            'mere': [(0.5, 1.0, 'long')], 'pere': [(0.5, 1.0, 'short')],
            'fille_1': [(0.5, 0.8, 'braids')], 'fille_2': [(0.5, 0.75, 'bow')]}[kind]
    for cx, s, hair in figs:
        body = ellipse(x, y, cx, 0.05, 0.42 * s, 0.38 * s, 0.02)
        neck = ellipse(x, y, cx, 0.36 * s + 0.02, 0.07 * s, 0.08, 0.02)
        head = ellipse(x, y, cx, 0.52 * s + 0.08, 0.15 * s, 0.19 * s, 0.015)
        skin = 0.62 + 0.1 * noise(H, W, 10, 3, seed + 1)
        g = g * (1 - body) + body * 0.18
        g = g * (1 - neck) + neck * skin * 0.9
        g = g * (1 - head) + head * skin
        hy = 0.52 * s + 0.08
        if hair == 'scarf':
            sc = np.clip(ellipse(x, y, cx, hy + 0.05, 0.2 * s, 0.2 * s) - ellipse(x, y, cx, hy - 0.02, 0.13 * s, 0.16 * s), 0, 1)
            g = g * (1 - sc) + sc * 0.3
        elif hair == 'beard':
            bd = ellipse(x, y, cx, hy - 0.1 * s, 0.12 * s, 0.1 * s) * (y < hy - 0.04)
            g = g * (1 - bd) + bd * 0.75
            cap = ellipse(x, y, cx, hy + 0.15 * s, 0.17 * s, 0.07 * s); g = g * (1 - cap) + cap * 0.15
        elif hair in ('long', 'braids', 'bow'):
            hr = np.clip(ellipse(x, y, cx, hy + 0.02, 0.19 * s, 0.24 * s) - ellipse(x, y, cx, hy - 0.04, 0.13 * s, 0.16 * s), 0, 1)
            g = g * (1 - hr) + hr * 0.12
            if hair == 'braids':
                for sx in (-1, 1):
                    b = ellipse(x, y, cx + sx * 0.17 * s, hy - 0.2 * s, 0.035, 0.13); g = g * (1 - b) + b * 0.12
            if hair == 'bow':
                b = ellipse(x, y, cx + 0.1, hy + 0.2 * s, 0.08, 0.04); g = g * (1 - b) + b * 0.9
        else:
            hr = ellipse(x, y, cx, hy + 0.08 * s, 0.16 * s, 0.1 * s); g = g * (1 - hr) + hr * 0.1
        # yeux : creux sombres (dérangeant)
        for sx in (-1, 1):
            e = ellipse(x, y, cx + sx * 0.055 * s, hy + 0.02 * s, 0.028 * s, 0.018 * s, 0.03)
            g = g * (1 - e) + e * 0.08
        m = ellipse(x, y, cx, hy - 0.08 * s, 0.04 * s, 0.008, 0.03); g = g * (1 - m) + m * 0.25
    g = blur(g, 2)
    img = sepia(g)
    if scratched:  # visage gratté
        r = np.random.default_rng(seed)
        for i in range(60):
            x0 = 0.5 + r.normal(0, 0.06); y0 = 0.38 + r.normal(0, 0.06)
            stroke(img, [(x0, y0), (x0 + r.normal(0, 0.08), y0 + r.normal(0, 0.03))], 0.003, [0.9, 0.86, 0.78], 0.9, 0.002, i)
    img = age(img, seed, 0.6, 50, 0.8)
    # bord blanc photo ancienne
    bx = (x < 0.05) | (x > 0.95) | (y < 0.05) | (y > 0.95)
    img[bx] = np.array([0.82, 0.77, 0.66]) * (0.85 + 0.15 * rng.random((bx.sum(), 1)))
    save(img, name)

def child_drawing(name, seed, variant=0):
    H, W = 512, 700
    img = np.ones((H, W, 3)) * np.array([0.92, 0.9, 0.84])
    img *= (0.94 + 0.06 * noise(H, W, 6, 4, seed))[..., None]
    r = np.random.default_rng(seed)
    # maison
    stroke(img, [(0.1, 0.85), (0.1, 0.55), (0.3, 0.55), (0.3, 0.85), (0.1, 0.85)], 0.004, [0.3, 0.2, 0.1], 1, 0.003, seed)
    stroke(img, [(0.08, 0.56), (0.2, 0.4), (0.32, 0.56)], 0.004, [0.6, 0.1, 0.08], 1, 0.003, seed + 1)
    stroke(img, [(0.17, 0.85), (0.17, 0.72), (0.23, 0.72), (0.23, 0.85)], 0.003, [0.2, 0.2, 0.2], 1, 0.003, seed + 2)
    # bonhommes (famille)
    fam = [(0.4, 1.0), (0.48, 1.0), (0.55, 0.7), (0.6, 0.7)] if variant == 0 else [(0.45, 0.7)]
    for i, (fx, s) in enumerate(fam):
        hy = 0.85 - 0.25 * s
        ang = np.linspace(0, 2 * math.pi, 14)
        stroke(img, [(fx + 0.022 * s * math.cos(a), hy - 0.04 * s + 0.03 * s * math.sin(a)) for a in ang], 0.003, [0.1, 0.1, 0.3], 1, 0.002, seed + 10 + i)
        stroke(img, [(fx, hy - 0.01), (fx, 0.78)], 0.003, [0.1, 0.1, 0.3], 1, 0.002, seed + 20 + i)
        stroke(img, [(fx - 0.03, 0.85), (fx, 0.78), (fx + 0.03, 0.85)], 0.003, [0.1, 0.1, 0.3], 1, 0.002, seed + 30 + i)
        stroke(img, [(fx - 0.035, hy + 0.04), (fx + 0.035, hy + 0.04)], 0.003, [0.1, 0.1, 0.3], 1, 0.002, seed + 40 + i)
    # LE loup : grand, noir, debout, trop de dents, yeux rouges
    lx = 0.8 if variant == 0 else 0.7
    body = [(lx - 0.05, 0.9), (lx - 0.04, 0.55), (lx - 0.06, 0.35), (lx - 0.02, 0.2), (lx + 0.04, 0.12), (lx + 0.09, 0.18),
            (lx + 0.06, 0.35), (lx + 0.07, 0.55), (lx + 0.05, 0.9)]
    for k in range(5):
        stroke(img, [(px + r.normal(0, 0.006), py + r.normal(0, 0.006)) for px, py in body], 0.007, [0.05, 0.05, 0.05], 1, 0.004, seed + 50 + k)
    # remplissage gribouillé
    for k in range(70):
        yy = r.uniform(0.2, 0.88); stroke(img, [(lx - 0.045, yy), (lx + 0.055, yy + r.normal(0, 0.02))], 0.005, [0.06, 0.06, 0.06], 0.9, 0.004, seed + 100 + k)
    stroke(img, [(lx - 0.02, 0.16), (lx - 0.04, 0.05), (lx + 0.01, 0.13)], 0.005, [0.05, 0.05, 0.05], 1, 0.003, seed + 200)
    stroke(img, [(lx + 0.05, 0.13), (lx + 0.08, 0.04), (lx + 0.08, 0.15)], 0.005, [0.05, 0.05, 0.05], 1, 0.003, seed + 201)
    for ex in (lx + 0.0, lx + 0.05):
        stroke(img, [(ex, 0.2), (ex + 0.01, 0.2)], 0.008, [0.85, 0.05, 0.03], 1, 0.001, seed + 202)
    # dents
    teeth = [(lx - 0.03 + 0.012 * i, 0.27 + (0.02 if i % 2 else 0)) for i in range(9)]
    stroke(img, teeth, 0.003, [0.95, 0.95, 0.95], 1, 0.001, seed + 203)
    stroke(img, [(lx - 0.035, 0.26), (lx + 0.075, 0.26)], 0.004, [0.7, 0.03, 0.03], 1, 0.002, seed + 204)
    # bras trop longs vers la famille
    stroke(img, [(lx - 0.04, 0.4), (lx - 0.12, 0.5), (lx - 0.2, 0.62), (lx - 0.22, 0.66)], 0.006, [0.05, 0.05, 0.05], 1, 0.004, seed + 205)
    # lune, sang
    ang = np.linspace(0, 2 * math.pi, 20)
    stroke(img, [(0.9 + 0.04 * math.cos(a), 0.1 + 0.05 * math.sin(a)) for a in ang], 0.004, [0.9, 0.75, 0.1], 1, 0.002, seed + 206)
    for k in range(8):
        x0 = r.uniform(0.35, 0.65); stroke(img, [(x0, 0.86), (x0 + r.normal(0, 0.01), 0.95)], 0.004, [0.6, 0.02, 0.02], 0.9, 0.002, seed + 300 + k)
    img = age(img, seed, 0.35, 10, 0.25)
    save(img, name)

def painting(name, kind, seed):
    H, W = 640, 512 if kind != 'forest' else 820
    if kind == 'forest': H, W = 512, 820
    x, y = grid(H, W); y = 1 - y; r = np.random.default_rng(seed)
    if kind == 'forest':
        sky = np.stack([0.12 + 0.1 * y, 0.14 + 0.1 * y, 0.12 + 0.08 * y], -1)
        img = sky * (0.8 + 0.4 * noise(H, W, 5, 5, seed))[..., None]
        moon = ellipse(x, y, 0.75, 0.78, 0.05, 0.08); img = img * (1 - moon[..., None]) + moon[..., None] * np.array([0.75, 0.7, 0.5])
        for i in range(70):
            tx = r.random(); th = r.uniform(0.35, 0.8); tw = r.uniform(0.02, 0.05)
            tri = (np.abs(x - tx) < tw * (1 - (y - 0.15) / th)) & (y > 0.12) & (y < 0.15 + th)
            img[tri] = img[tri] * 0.25 + np.array([0.02, 0.04, 0.03]) * 0.75
        ground = y < 0.16; img[ground] = np.array([0.05, 0.05, 0.04])
        # silhouette du loup debout entre les arbres
        wolf = ellipse(x, y, 0.45, 0.3, 0.025, 0.14) + ellipse(x, y, 0.455, 0.45, 0.022, 0.03)
        wolf = np.clip(wolf, 0, 1)
        img = img * (1 - wolf[..., None]) + wolf[..., None] * 0.01
        for ex in (0.448, 0.462):
            e = ellipse(x, y, ex, 0.452, 0.003, 0.002, 0.05); img = img * (1 - e[..., None]) + e[..., None] * np.array([0.9, 0.7, 0.2])
    elif kind == 'woman':
        img = np.stack([0.15 + 0.1 * noise(H, W, 4, 5, seed)] * 3, -1) * np.array([0.9, 0.75, 0.55])
        body = ellipse(x, y, 0.5, 0.05, 0.45, 0.42); head = ellipse(x, y, 0.5, 0.58, 0.16, 0.2)
        img = img * (1 - body[..., None]) + body[..., None] * np.array([0.08, 0.06, 0.05])
        skin = np.array([0.55, 0.45, 0.35]) * (0.85 + 0.3 * noise(H, W, 8, 3, seed))[..., None]
        img = img * (1 - head[..., None]) + head[..., None] * skin
        hair = np.clip(ellipse(x, y, 0.5, 0.62, 0.2, 0.25) - ellipse(x, y, 0.5, 0.56, 0.15, 0.19), 0, 1)
        img = img * (1 - hair[..., None]) + hair[..., None] * np.array([0.05, 0.04, 0.03])
        for ex in (0.44, 0.56):  # yeux noirs qui suivent
            e = ellipse(x, y, ex, 0.6, 0.03, 0.02); img = img * (1 - e[..., None]) + e[..., None] * 0.0
            p = ellipse(x, y, ex + 0.005, 0.6, 0.006, 0.006); img = img * (1 - p[..., None]) + p[..., None] * np.array([0.8, 0.75, 0.6])
        mo = ellipse(x, y, 0.5, 0.48, 0.05, 0.012); img = img * (1 - mo[..., None]) + mo[..., None] * np.array([0.2, 0.05, 0.04])
    elif kind == 'stag':
        img = np.stack([0.1 + 0.12 * noise(H, W, 4, 5, seed)] * 3, -1) * np.array([0.7, 0.8, 0.7])
        snow = y < 0.25; img[snow] = np.array([0.6, 0.62, 0.65]) * 0.8
        body = ellipse(x, y, 0.5, 0.35, 0.18, 0.09) + ellipse(x, y, 0.65, 0.48, 0.04, 0.08)
        body = np.clip(body, 0, 1)
        img = img * (1 - body[..., None]) + body[..., None] * np.array([0.2, 0.12, 0.07])
        red = ellipse(x, y, 0.45, 0.27, 0.15, 0.05) * (y < 0.27)  # sang sur la neige
        img = img * (1 - red[..., None] * 0.8) + red[..., None] * 0.8 * np.array([0.45, 0.03, 0.02])
    else:  # icône orthodoxe
        img = np.ones((H, W, 3)) * np.array([0.65, 0.48, 0.18]) * (0.7 + 0.5 * noise(H, W, 6, 5, seed))[..., None]
        halo = np.clip(ellipse(x, y, 0.5, 0.68, 0.2, 0.17) - ellipse(x, y, 0.5, 0.68, 0.18, 0.15), 0, 1)
        img = img * (1 - halo[..., None]) + halo[..., None] * np.array([0.9, 0.75, 0.3])
        robe = ellipse(x, y, 0.5, 0.15, 0.32, 0.5) * (y < 0.55)
        img = img * (1 - robe[..., None]) + robe[..., None] * np.array([0.35, 0.06, 0.05])
        head = ellipse(x, y, 0.5, 0.66, 0.11, 0.13)
        img = img * (1 - head[..., None]) + head[..., None] * np.array([0.5, 0.35, 0.22])
        for ex in (0.46, 0.54):
            e = ellipse(x, y, ex, 0.67, 0.02, 0.01); img = img * (1 - e[..., None]) + e[..., None] * 0.05
        fr = (x < 0.06) | (x > 0.94) | (y < 0.05) | (y > 0.95)
        img[fr] = np.array([0.25, 0.1, 0.05])
    img = age(img, seed, 0.5, 30, 0.6)
    # craquelures
    cr = noise(H, W, 30, 2, seed + 5); crack = np.abs(cr - 0.5) < 0.008
    img[crack] *= 0.4
    save(img, name)

def label(name, W, H, bg, bands, seed=0):
    img = np.ones((H, W, 3)) * np.array(bg)
    x, y = grid(H, W)
    for (y0, y1, c) in bands:
        m = (y >= y0) & (y < y1); img[m] = np.array(c)
    img = age(img, seed, 0.5, 15, 0.2)
    save(img, name)

def tv_static(name):
    H, W = 240, 320
    g = rng.random((H, W)) * 0.9
    g = g * (0.8 + 0.2 * np.sin(np.linspace(0, 80, H))[:, None])
    img = np.stack([g * 0.85, g * 0.9, g], -1)
    save(img, name)

def calendar(name):
    H, W = 640, 450
    img = np.ones((H, W, 3)) * np.array([0.88, 0.86, 0.8])
    x, y = grid(H, W)
    img[y < 0.42] = np.array([0.5, 0.15, 0.12])
    for i in range(6):
        for j in range(7):
            cx = 0.1 + j * 0.13; cy = 0.5 + i * 0.075
            m = (np.abs(x - cx) < 0.04) & (np.abs(y - cy) < 0.025)
            img[m] = np.array([0.2, 0.2, 0.2]) if (i * 7 + j) % 7 != 6 else np.array([0.7, 0.1, 0.1])
    r = np.random.default_rng(3)
    for k in range(14):  # jours barrés
        i, j = divmod(k, 7); cx = 0.1 + j * 0.13; cy = 0.5 + i * 0.075
        stroke(img, [(cx - 0.05, cy - 0.03), (cx + 0.05, cy + 0.03)], 0.004, [0.5, 0.05, 0.05], 1, 0.002, k)
    img = age(img, 3, 0.5, 20, 0.3)
    save(img, name)

if __name__ == '__main__':
    for i, k in enumerate(['grand_mere', 'grand_pere', 'mere', 'pere', 'fille_1', 'fille_2']):
        portrait('photo_' + k, k, 10 + i)
        portrait('photo_' + k + '_gratte', k, 20 + i, scratched=True)
    for i in range(3): child_drawing(f'dessin_loup_{i}', 40 + i, i % 2)
    painting('tableau_foret', 'forest', 50); painting('tableau_femme', 'woman', 51)
    painting('tableau_cerf', 'stag', 52); painting('icone', 'icon', 53)
    label('etiquette_pile', 512, 256, [0.15, 0.35, 0.2], [(0.0, 0.18, [0.1, 0.1, 0.1]), (0.82, 1.0, [0.1, 0.1, 0.1]), (0.4, 0.6, [0.85, 0.7, 0.2])], 1)
    label('etiquette_boisson', 512, 256, [0.75, 0.68, 0.45], [(0.0, 0.12, [0.55, 0.1, 0.08]), (0.88, 1.0, [0.55, 0.1, 0.08]), (0.35, 0.65, [0.2, 0.35, 0.15])], 2)
    label('etiquette_allumettes', 512, 320, [0.75, 0.2, 0.12], [(0.3, 0.7, [0.92, 0.85, 0.6]), (0.42, 0.58, [0.1, 0.1, 0.1])], 3)
    label('etiquette_bocal', 256, 256, [0.85, 0.8, 0.65], [(0.4, 0.6, [0.3, 0.25, 0.2])], 4)
    label('etiquette_conserve', 512, 256, [0.6, 0.15, 0.1], [(0.3, 0.7, [0.85, 0.8, 0.6])], 5)
    label('livre_dos', 256, 512, [0.3, 0.08, 0.06], [(0.1, 0.13, [0.7, 0.55, 0.2]), (0.87, 0.9, [0.7, 0.55, 0.2])], 6)
    tv_static('tv_neige'); calendar('calendrier_1979')
