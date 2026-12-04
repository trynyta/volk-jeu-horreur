"""Phase salissures : décalcomanies générées ici (bruit fractal, bords irréguliers, transparence) et posées
au pied des murs (humidité), sous les fenêtres (coulures), au plafond (auréoles), dans les coins (moisissure),
et quelques traces de sang qui racontent une histoire (seuil d'entrée, cave). Une maille par pièce et par type.
"""
import math, os, random
import bmesh
import numpy as np
from commun import *
import habillage
import pieces

rnd = random.Random(666)
nrg = np.random.default_rng(666)
CUIT = os.path.join(SCENE_DIR, "textures_cuites")
R = 512


def lisse(a, k):
    for ax in (0, 1):
        c = np.cumsum(np.pad(a, [(k, k) if i == ax else (0, 0) for i in range(2)], mode="wrap"), axis=ax)
        a = (np.take(c, range(2 * k, c.shape[ax]), axis=ax) - np.take(c, range(0, c.shape[ax] - 2 * k), axis=ax)) / (2 * k)
    return a


def fbm(oct=5):
    out = np.zeros((R, R))
    amp = 1.0
    for o in range(oct):
        k = max(1, R // (4 * 2 ** o))
        out += amp * lisse(nrg.standard_normal((R, R)), k) * math.sqrt(k)
        amp *= 0.55
    return (out - out.min()) / (out.max() - out.min())


def ecrire(nom, rgb, a):
    chemin = os.path.join(CUIT, nom + ".png")
    img = np.dstack([rgb[..., 0], rgb[..., 1], rgb[..., 2], np.clip(a, 0, 1)]).astype(np.float32)
    im = bpy.data.images.new(nom, R, R, alpha=True)
    im.pixels = img[::-1].ravel()
    im.filepath_raw = chemin
    im.file_format = "PNG"
    im.save()
    return chemin


def generer():
    os.makedirs(CUIT, exist_ok=True)
    y, x = np.mgrid[0:1:R * 1j, 0:1:R * 1j]
    textures = {}
    # humidité qui remonte : bas sombre, bord supérieur déchiqueté, auréole plus claire au front
    n = fbm()
    # ecrire() retourne l'image : y = 0 est le HAUT du décalque, la hauteur depuis le sol est donc 1 - y
    hb = 1 - y
    front = 0.5 + 0.3 * (n - 0.5)
    a = np.clip((front - hb) * 4, 0, 1) * (0.35 + 0.3 * n) * np.clip(np.minimum(x, 1 - x) * 5, 0, 1)
    liseré = np.exp(-((hb - front) * 25) ** 2) * 0.35 * np.clip(np.minimum(x, 1 - x) * 5, 0, 1)
    col = np.dstack([0.20 + 0.06 * n, 0.16 + 0.05 * n, 0.09 + 0.03 * n])
    textures["humidite"] = ecrire("D_humidite", col, np.clip(a + liseré, 0, 0.7))
    # coulures verticales
    n = fbm(4)
    colonnes = lisse(nrg.random((R, R)) ** 8, 3)
    colonnes = np.repeat(colonnes[:1, :], R, axis=0) * (1 - y) ** 0.6
    a = np.clip(colonnes * 18 * (0.6 + 0.6 * n), 0, 0.9) * np.clip(np.minimum(x, 1 - x) * 6, 0, 1)
    textures["coulure"] = ecrire("D_coulure", np.dstack([0.18 + 0 * n, 0.14 + 0 * n, 0.09 + 0 * n]), a)
    # auréole de plafond : anneau irrégulier
    n = fbm()
    r = np.hypot(x - 0.5, y - 0.5) * 2 + 0.25 * (n - 0.5)
    a = np.clip(1 - r, 0, 1) * 0.45 + np.exp(-((r - 0.85) * 12) ** 2) * 0.7
    a *= np.clip((1 - r) * 4, 0, 1)
    textures["aureole"] = ecrire("D_aureole", np.dstack([0.22 + 0 * n, 0.15 + 0 * n, 0.07 + 0 * n]), np.clip(a * 1.3, 0, 0.95))
    # moisissure : taches noires-vertes piquetées, denses au coin (en bas à gauche)
    n, m = fbm(), fbm(3)
    coin = np.clip(1.3 - np.hypot(x, y) * 1.4, 0, 1)
    a = np.clip((n * 0.7 + coin * 0.8 - 0.55) * 4, 0, 1) * (0.6 + 0.4 * (nrg.random((R, R)) > 0.3))
    textures["moisissure"] = ecrire("D_moisissure", np.dstack([0.05 + 0.04 * m, 0.07 + 0.05 * m, 0.04 + 0.02 * m]), a)
    # sang séché : traînée allongée + gouttes
    n = fbm()
    trainee = np.exp(-((x - 0.5 - 0.08 * (n - 0.5)) * 7) ** 2) * np.clip((1 - y) * 1.5, 0, 1) * (0.5 + 0.7 * n)
    # gouttes éparses (~1 point sur 1500, épaissi) ; l'ancienne formule (bruit ** 30, lissé, x 400) saturait
    # partout : le décalque devenait un rectangle rouge plein (audit Unity du 03/12/2026)
    g = lisse(lisse((nrg.random((R, R)) > 0.99935).astype(float), 2), 2)     # deux flous de boîte : gouttes rondes
    gouttes = np.clip(g / g.max() * 3 - 0.5, 0, 1) * np.clip(1 - np.abs(x - 0.5) * 2.2, 0, 1)
    a = np.clip(trainee * 1.4 + gouttes, 0, 0.95)
    textures["sang"] = ecrire("D_sang", np.dstack([0.16 + 0.05 * n, 0.02 + 0 * n, 0.015 + 0 * n]), a)
    return textures


def materiau(nom, chemin):
    m = bpy.data.materials.new("V_" + nom)
    m.use_nodes = True
    nt = m.node_tree
    b = nt.nodes["Principled BSDF"]
    t = nt.nodes.new("ShaderNodeTexImage")
    t.image = bpy.data.images.load(chemin, check_existing=True)
    nt.links.new(t.outputs["Color"], b.inputs["Base Color"])
    nt.links.new(t.outputs["Alpha"], b.inputs["Alpha"])     # transparence progressive (glTF BLEND)
    b.inputs["Roughness"].default_value = 0.9 if nom != "sang" else 0.55
    m.surface_render_method = "BLENDED" if hasattr(m, "surface_render_method") else m.blend_method
    return m


def quad(bm, uv, centre, n, haut, w, h, ancrage_bas=False, rot=0.0):
    """Rectangle w × h tourné vers n ; 'haut' donne la verticale de la texture."""
    t = haut.cross(n).normalized()
    u = n.cross(t).normalized()
    if rot:
        q = mathutils.Matrix.Rotation(rot, 3, n)
        t, u = q @ t, q @ u
    c = centre + u * (h / 2 if ancrage_bas else 0)
    pts = [c - t * w / 2 - u * h / 2, c + t * w / 2 - u * h / 2, c + t * w / 2 + u * h / 2, c - t * w / 2 + u * h / 2]
    f = bm.faces.new([bm.verts.new(p) for p in pts])
    flip = rnd.random() < 0.5
    for l, (a, b) in zip(f.loops, ((0, 0), (1, 0), (1, 1), (0, 1))):
        l[uv].uv = (1 - a if flip else a, b)


def largeur_mur(P, s, z, voulue):
    """Largeur (centrée) où le mur est continu derrière le décalque : on ne déborde pas devant une porte ou une ouverture."""
    t = V((-s["n"].y, s["n"].x, 0))
    demi = 0.0
    while demi < voulue / 2:
        for sg in (-1, 1):
            loc, ob = P.rayon(s["mur"] + s["n"] * 0.05 + t * sg * (demi + 0.1) + V((0, 0, z - s["mur"].z)), -s["n"], 0.15)
            if loc is None or not ob.get("unity_path", "").startswith("Maison_Structure"):
                return demi * 2
        demi += 0.1
    return voulue


def run():
    tex = generer()
    mats = {k: materiau(k, v) for k, v in tex.items()}
    plan = bpy.app.driver_namespace.get("plan_pieces") or pieces.construire()
    dg = bpy.context.evaluated_depsgraph_get()
    racine = empty("Salissures")
    total = 0
    for (niv, pid), p in sorted(plan.pieces.items()):
        if p["aire"] < 3:
            continue
        P = habillage.Piece(plan, p, dg)
        segs = P.segments_mur()
        if not segs:
            continue
        bms = {k: bmesh.new() for k in mats}
        uvs = {k: bms[k].loops.layers.uv.new("UVMap") for k in mats}
        z0 = P.z0
        # humidité au pied d'environ un quart des murs
        for s in rnd.sample(segs, max(1, len(segs) // 14)):
            w = min(largeur_mur(P, s, z0 + 0.3, 2.8), largeur_mur(P, s, z0 + 1.2, 2.8), rnd.uniform(1.2, 2.8))
            if w < 0.5:
                continue
            quad(bms["humidite"], uvs["humidite"], s["mur"] + s["n"] * 0.006 + V((0, 0, z0 - s["mur"].z)), s["n"], V((0, 0, 1)),
                 w, rnd.uniform(0.7, 1.4), ancrage_bas=True)
        # coulures sous les fenêtres
        for s in [x for x in segs if x["fenetre"]][::6]:
            quad(bms["coulure"], uvs["coulure"], s["mur"] + s["n"] * 0.007 + V((0, 0, z0 + 0.95 - s["mur"].z)), s["n"], V((0, 0, 1)),
                 rnd.uniform(0.6, 1.1), rnd.uniform(0.6, 0.9))
        # auréoles au plafond
        for _ in range(max(1, int(p["aire"] / 18))):
            c = rnd.choice(p["cellules"])
            x, y = P.xy(c)
            quad(bms["aureole"], uvs["aureole"], V((x, y, z0 + habillage.HAUT_PLAFOND - 0.012)), V((0, 0, -1)), V((0, 1, 0)),
                 *(2 * [rnd.uniform(0.8, 2.2)]), rot=rnd.uniform(0, 6.28))
        # moisissure dans les coins (haut et bas)
        coins = [s for s in segs if sum(((s["c"][0] + a, s["c"][1] + b) not in P.cells) for a, b in ((1, 0), (-1, 0), (0, 1), (0, -1))) >= 2]
        for s in rnd.sample(coins, min(len(coins), 3)):
            for zz in (z0 + 0.35, z0 + habillage.HAUT_PLAFOND - 0.45):
                if largeur_mur(P, s, zz, 0.9) < 0.9:
                    continue
                quad(bms["moisissure"], uvs["moisissure"], s["mur"] + s["n"] * 0.008 + V((0, 0, zz - s["mur"].z)), s["n"], V((0, 0, 1)),
                     0.9, 0.9, rot=rnd.choice((0, math.pi / 2, math.pi, -math.pi / 2)))
        # sang : seuil de l'entrée (traînée vers l'intérieur) et cave
        if p["type"] == "entree":
            c = p["centre"]   # on traîne quelque chose depuis la porte du jardin vers le fond
            quad(bms["sang"], uvs["sang"], V((c.x, c.y + 1.2, z0 + 0.006)), V((0, 0, 1)), V((0, -1, 0)), 1.0, 4.2)
            s = rnd.choice(segs)
            quad(bms["sang"], uvs["sang"], s["mur"] + s["n"] * 0.006 + V((0, 0, z0 + 1.0 - s["mur"].z)), s["n"], V((0, 0, 1)), 0.5, 1.2)
        if p["type"] in ("cave", "chaufferie"):
            for _ in range(2):
                c = rnd.choice(p["cellules"]); x, y = P.xy(c)
                quad(bms["sang"], uvs["sang"], V((x, y, z0 + 0.006)), V((0, 0, 1)), V((0, 1, 0)), 0.8, 1.8, rot=rnd.uniform(0, 6.28))
        for k, bm in bms.items():
            if len(bm.faces):
                o = mesh_obj(f"Salissure_{k}_{niv}_{pid}", bm, racine, mats[k])
                o["collision"] = "aucune"
                total += len(o.data.polygons)
            else:
                bm.free()
    # façade : humidité et mousse au pied, coulures sous les fenêtres extérieures
    bm = bmesh.new(); uv = bm.loops.layers.uv.new("UVMap")
    MX, MY = 10.15, 7.15
    for nrm, y_ou_x, longueur in ((V((0, 1, 0)), MY, MX), (V((0, -1, 0)), -MY, MX), (V((1, 0, 0)), MX, MY), (V((-1, 0, 0)), -MX, MY)):
        t = -longueur + 1.0
        while t < longueur - 1.0:
            w = rnd.uniform(1.5, 3.0)
            pos = V((t + w / 2, y_ou_x + 0.07 * nrm.y, 0.5)) if nrm.y else V((y_ou_x + 0.07 * nrm.x, t + w / 2, 0.5))
            quad(bm, uv, pos, nrm, V((0, 0, 1)), w, rnd.uniform(0.8, 1.5), ancrage_bas=True)
            t += w * rnd.uniform(0.9, 1.6)
    o = mesh_obj("Salissure_facade", bm, racine, mats["humidite"])
    o["collision"] = "aucune"
    print("DECALS_OK faces=%d" % total)
