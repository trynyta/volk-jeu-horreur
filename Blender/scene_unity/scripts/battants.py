"""Phase battants : chaque battant de blockout (plaque de 5 cm) devient une vraie porte modélisée.
Styles :
- panneaux : porte intérieure peinte, deux panneaux à plate-bande moulurée (haut long, bas court)
- vitree   : bas plein, haut vitré à petits carreaux (6 carreaux, parfois un manquant)
- entree   : porte d'entrée lourde, 4 panneaux, peinture sang-de-bœuf
- planches : cave, cellier, abri, grenier, placard, débarras : planches verticales sur traverses et écharpes
Chaque porte a sa texture unique (textures_cuites/Porte_<nom>_*.png) : peinture vieillie qui s'écaille sur le bois,
crasse dans les moulures, autour de la poignée et en bas, coulures, parfois des griffures de loup.
Le battant d'origine reste dans Unity (collision, rotation par Door.cs) mais n'y est plus affiché ;
la nouvelle porte est rangée dessous (attacher_nom) et suit donc l'ouverture.
"""
import math, os
import bmesh
import numpy as np
from commun import *
import materiaux

CUIT = os.path.join(SCENE_DIR, "textures_cuites")
TW, TH = 512, 1024
BOIS_GRIS = np.array((0.40, 0.37, 0.33))
BOIS_NEUF = np.array((0.62, 0.50, 0.36))     # bois mis à nu par une griffure récente
CRASSE = np.array((0.10, 0.085, 0.06))


def style_de(nom):
    if "Jardin_vers_Entree" in nom:
        return "entree", (0.29, 0.12, 0.09)
    if any(k in nom for k in ("Chaufferie", "Cellier", "Abri", "Grenier", "Placard", "Debarras")):
        return "planches", (0.26, 0.36, 0.30)          # restes d'une vieille peinture verte
    if "Jardin_vers_Cuisine" in nom:
        return "vitree", (0.22, 0.34, 0.26)
    if any(k in nom for k in ("vers_Salon", "Salon_vers", "SalleAManger")):
        return "vitree", (0.76, 0.72, 0.60)
    if "Enfant" in nom:
        return "panneaux", (0.52, 0.64, 0.68)
    if "SalleDeBain" in nom:
        return "panneaux", (0.60, 0.70, 0.62)
    return "panneaux", (0.78, 0.75, 0.66)


def disposition(style, W, H):
    """Panneaux (s0, z0, s1, z1, genre) en mètres ; s part du côté des gonds."""
    m = 0.12
    if style == "entree":
        a, b = W / 2 - 0.035, W / 2 + 0.035
        return [(m, 0.26, a, 0.92, "plein"), (b, 0.26, W - m, 0.92, "plein"),
                (m, 1.12, a, H - m, "plein"), (b, 1.12, W - m, H - m, "plein")]
    if style == "vitree":
        return [(m, 0.24, W - m, 0.90, "plein"), (m, 1.08, W - m, H - m, "vitre")]
    return [(m, 0.24, W - m, 0.84, "plein"), (m, 1.06, W - m, H - m, "plein")]


# ---------- géométrie (repère local : x = s le long du battant, y = d épaisseur, z = hauteur) ----------
def boite(bm, s0, s1, d0, d1, z0, z1, rot=0.0):
    r = bmesh.ops.create_cube(bm, size=1.0)
    m = (mathutils.Matrix.Translation(((s0 + s1) / 2, (d0 + d1) / 2, (z0 + z1) / 2)) @ mathutils.Matrix.Rotation(rot, 4, "Y")
         @ mathutils.Matrix.Diagonal((s1 - s0, d1 - d0, z1 - z0, 1)))
    bmesh.ops.transform(bm, matrix=m, verts=r["verts"])
    return {f for v in r["verts"] for f in v.link_faces}


def plate_bande(bm, s0, z0, s1, z1, d0, d1, r):
    """Tronc de pyramide : base (s0..s1, z0..z1) en d0, dessus rétréci de r en d1 (panneau à plate-bande)."""
    b = [bm.verts.new((s, d0, z)) for s, z in ((s0, z0), (s1, z0), (s1, z1), (s0, z1))]
    t = [bm.verts.new((s, d1, z)) for s, z in ((s0 + r, z0 + r), (s1 - r, z0 + r), (s1 - r, z1 - r), (s0 + r, z1 - r))]
    bm.faces.new(t)
    bm.faces.new(b[::-1])
    for i in range(4):
        j = (i + 1) % 4
        bm.faces.new((b[i], b[j], t[j], t[i]))


def modele(style, W, H, T, panneaux, rng):
    """Renvoie (bmesh bois, bmesh verre, faces « en travers » dont le fil du bois suit s, planches)."""
    bm, verre = bmesh.new(), bmesh.new()
    travers, planches = set(), []
    e = T / 2
    if style == "planches":
        n = max(5, round(W / 0.16))
        lp = W / n
        for i in range(n):
            pourri = rng.random() < 0.3                       # bas de planche rongé par l'humidité
            zb = rng.uniform(0.03, 0.09) if pourri else rng.uniform(0.0, 0.012)
            zh = H - rng.uniform(0.0, 0.015)
            s0, s1 = i * lp + 0.003, (i + 1) * lp - 0.003
            boite(bm, s0, s1, -e + 0.016, e - rng.uniform(0.0, 0.003), zb, zh)
            planches.append((s0, s1))
        for zc in (0.22, 1.05, H - 0.22):                     # traverses côté intérieur
            travers |= boite(bm, 0.03, W - 0.03, -e, -e + 0.016, zc - 0.07, zc + 0.07)
        for za, zb_ in ((0.29, 0.98), (1.12, H - 0.29)):      # écharpes : pied côté gonds
            L = math.hypot(W - 0.24, zb_ - za)
            ang = math.atan2(zb_ - za, W - 0.24)
            sc, zc = W / 2, (za + zb_) / 2
            travers |= boite(bm, sc - L / 2, sc + L / 2, -e, -e + 0.016, zc - 0.06, zc + 0.06, -ang)
        return bm, verre, travers, planches
    # cadre : montants et traverses = tout ce qui n'est pas un panneau (découpage en grille)
    ss = sorted({0.0, W} | {p[0] for p in panneaux} | {p[2] for p in panneaux})
    zs = sorted({0.0, H} | {p[1] for p in panneaux} | {p[3] for p in panneaux})
    for a, b in zip(ss, ss[1:]):
        for c, d in zip(zs, zs[1:]):
            if not any(p[0] <= a + 1e-6 and b <= p[2] + 1e-6 and p[1] <= c + 1e-6 and d <= p[3] + 1e-6 for p in panneaux):
                boite(bm, a, b, -e, e, c, d)
    mw, rec = 0.016, 0.014                                    # moulure, retrait du panneau
    for s0, z0, s1, z1, genre in panneaux:
        for sg in (-1, 1):                                    # moulure en baguette sur les deux faces
            dd = sorted((sg * (e - rec), sg * (e - 0.003)))
            boite(bm, s0, s1, *dd, z0, z0 + mw)
            boite(bm, s0, s1, *dd, z1 - mw, z1)
            boite(bm, s0, s0 + mw, *dd, z0 + mw, z1 - mw)
            boite(bm, s1 - mw, s1, *dd, z0 + mw, z1 - mw)
        if genre == "plein":
            boite(bm, s0 + mw, s1 - mw, -(e - rec), e - rec, z0 + mw, z1 - mw)
            for sg in (-1, 1):
                plate_bande(bm, s0 + mw + 0.004, z0 + mw + 0.004, s1 - mw - 0.004, z1 - mw - 0.004,
                            sg * (e - rec), sg * (e - 0.006), 0.045)
        else:                                                  # vitrage 2 x 3 carreaux, petits bois
            a0, a1, b0, b1 = s0 + mw, s1 - mw, z0 + mw, z1 - mw
            cols, rangs = 2, 3
            pb = 0.026
            for k in range(1, cols):
                sc = a0 + (a1 - a0) * k / cols
                boite(bm, sc - pb / 2, sc + pb / 2, -e + 0.008, e - 0.008, b0, b1)
            for k in range(1, rangs):
                zc = b0 + (b1 - b0) * k / rangs
                boite(bm, a0, a1, -e + 0.008, e - 0.008, zc - pb / 2, zc + pb / 2)
            manquant = rng.integers(cols * rangs) if rng.random() < 0.35 else -1
            for i in range(cols):
                for j in range(rangs):
                    if i * rangs + j == manquant:
                        continue
                    boite(verre, a0 + (a1 - a0) * i / cols, a0 + (a1 - a0) * (i + 1) / cols, -0.002, 0.002,
                          b0 + (b1 - b0) * j / rangs, b0 + (b1 - b0) * (j + 1) / rangs)
    return bm, verre, travers, planches


def uv_local(bm, W, H, T, travers, decal=0.0):
    """UV dans le plan de la porte : la texture (W x H) recouvre la face exactement ; chants et traverses suivent le fil."""
    uv = bm.loops.layers.uv.verify()
    for f in bm.faces:
        n = f.normal
        for l in f.loops:
            s, d, z = l.vert.co
            if f in travers:
                u, v = 0.04 + (z % 0.3) / H + decal, s / W
            elif abs(n.y) >= max(abs(n.x), abs(n.z)):
                u, v = s / W, z / H
            elif abs(n.x) >= abs(n.z):
                u, v = (d + T / 2) / W + (0.0 if s < W / 2 else 0.9), z / H
            else:
                u, v = s / W, (d + T / 2) / H + (0.0 if z < H / 2 else 0.95)
            l[uv].uv = (u, v)


# ---------- texture ----------
def bruit(rng, h, w, beta=1.8, ax=1.0):
    """Bruit fractal 1/f^beta normalisé 0..1. ax > 1 : formes étirées en hauteur (fil du bois, coulures)."""
    fy = np.fft.fftfreq(h)[:, None] * ax
    fx = np.fft.fftfreq(w)[None, :]
    f = np.hypot(fx, fy)
    f[0, 0] = 1.0
    n = np.real(np.fft.ifft2(np.fft.fft2(rng.standard_normal((h, w))) / f ** beta))
    return (n - n.min()) / (n.max() - n.min())


def lisse01(x, a, b):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def griffures(rng, S, Z, W):
    """3 à 4 entailles parallèles en diagonale (le loup a gratté la porte)."""
    out = np.zeros_like(S)
    s0, z0 = rng.uniform(0.3 * W, 0.75 * W), rng.uniform(0.7, 1.6)
    ang = math.radians(rng.uniform(-115, -70))
    L = rng.uniform(0.28, 0.5)
    dx, dz = math.cos(ang), math.sin(ang)
    for k in range(rng.integers(3, 5)):
        ox, oz = s0 + k * 0.028 * -dz, z0 + k * 0.028 * dx
        t = np.clip((S - ox) * dx + (Z - oz) * dz, 0, L)
        dist = np.hypot(S - (ox + t * dx), Z - (oz + t * dz))
        larg = 0.0045 * np.clip(np.sin(np.pi * t / L), 0, 1) ** 0.5 + 0.0008
        out = np.maximum(out, lisse01(-dist, -larg, -larg * 0.3))
    return out


def main_zone(S, Z, W):
    """Zone que les mains touchent : autour de la poignée, côté opposé aux gonds."""
    return np.exp(-(((S - (W - 0.08)) / 0.09) ** 2 + ((Z - 1.0) / 0.2) ** 2))


def texture(nom, style, peinture, W, H, panneaux, planches, rng, ext):
    h, w = TH, TW
    Z, S = np.mgrid[0:H:h * 1j, 0:W:w * 1j]
    fil = bruit(rng, h, w, 1.5, 14)                              # veines du bois
    fin = bruit(rng, h, w, 1.0, 40)
    bois = BOIS_GRIS * (0.72 + 0.5 * fil[..., None]) * (0.9 + 0.2 * fin[..., None])
    var, age = bruit(rng, h, w, 2.2), bruit(rng, h, w, 2.4)
    coups = bruit(rng, h, w, 1.3, 25)                            # coups de pinceau verticaux
    col = np.array(peinture) * (0.9 + 0.2 * var[..., None]) * (1 + 0.05 * (coups[..., None] - 0.5))
    jaunit = np.array((1.0, 0.9, 0.66))
    col = col * (1 - 0.4 * age[..., None]) + col * jaunit * 0.4 * age[..., None]   # peinture jaunie par le temps
    col = col * (0.95 + 0.08 * fil[..., None])                                       # le fil du bois transparaît sous la peinture
    # rainures et poussière : bord intérieur des panneaux, dessus des traverses
    rainure = np.zeros((h, w))
    for s0, z0, s1, z1, genre in panneaux:
        dedans = (S > s0) & (S < s1) & (Z > z0) & (Z < z1)
        bord = np.minimum(np.minimum(S - s0, s1 - S), np.minimum(Z - z0, z1 - Z))
        rainure = np.maximum(rainure, dedans * (np.exp(-bord / 0.012) * 0.8 + np.exp(-np.abs(bord - 0.062) / 0.006) * 0.45))
        rainure = np.maximum(rainure, dedans * np.exp(-(Z - z0) / 0.03) * 0.9)          # poussière sur le bas du panneau
    for s0, s1 in planches:                                       # joints sombres, teinte par planche
        bord = np.minimum(np.abs(S - s0), np.abs(S - s1))
        rainure = np.maximum(rainure, np.exp(-bord / 0.006))
        bande = (S >= s0) & (S <= s1)
        bois = np.where(bande[..., None], bois * rng.uniform(0.8, 1.15), bois)
    # écaillage : plus fort en bas, sur les chants, dans les rainures ; une porte de planches n'a presque plus de peinture
    ec = 0.55 * bruit(rng, h, w, 1.7, 1.5) + 0.45 * bruit(rng, h, w, 1.05, 2.0)    # éclats : formes moyennes + bord déchiqueté
    seuil = (0.5 if style == "planches" else 0.72) - 0.12 * np.exp(-Z / 0.3) - 0.12 * np.exp(-np.minimum(S, W - S) / 0.025) \
        - 0.05 * rainure - 0.08 * main_zone(S, Z, W) - (0.03 if ext else 0.0)
    a_nu = lisse01(ec - seuil, 0.0, 0.025)
    liseré = np.exp(-((ec - seuil) / 0.012) ** 2)                 # bord du film de peinture qui se soulève
    alb = col * (1 - a_nu[..., None]) + bois * a_nu[..., None]
    alb = alb * (1 + 0.18 * liseré[..., None] * (1 - a_nu[..., None]))
    # craquelures du vieux film de peinture (allongées dans le fil), seulement par endroits
    cr = bruit(rng, h, w, 0.9, 4.0)
    craq = (1 - lisse01(np.abs(cr - 0.5), 0.003, 0.011)) * lisse01(age, 0.35, 0.6) * (1 - a_nu)
    alb = alb * (1 - 0.45 * craq[..., None])
    # crasse : bas de porte, main autour de la poignée (côté opposé aux gonds), coulures depuis le haut
    bas = np.exp(-Z / 0.18) * (0.55 + 0.45 * var) + (np.exp(-Z / 0.5) * 0.25 if ext else 0)
    main = main_zone(S, Z, W) * (0.5 + 0.5 * fin)
    coul = bruit(rng, h, w, 1.1, 80)
    coul = lisse01(coul, 0.72, 0.85) * lisse01(Z / H, 0.3, 1.0) * 0.5
    sale = np.clip(bas * 0.7 + rainure * 0.55 + main * 0.6 + coul + 0.12 * age, 0, 0.92)
    alb = alb * (1 - sale[..., None]) + CRASSE * sale[..., None]
    # clous rouillés des planches sur les traverses
    clous = np.zeros((h, w))
    for s0, s1 in planches:
        for zc in (0.22, 1.05, H - 0.22):
            for dz in (-0.035, 0.035):
                clous = np.maximum(clous, np.exp(-(((S - (s0 + s1) / 2) ** 2 + (Z - zc - dz) ** 2) / 0.006 ** 2)))
    alb = alb * (1 - clous[..., None]) + np.array((0.16, 0.07, 0.03)) * clous[..., None]
    gr = np.zeros((h, w))
    if rng.random() < 0.4 or "Enfant" in nom or "Entree" in nom:
        gr = griffures(rng, S, Z, W)
        alb = alb * (1 - gr[..., None]) + BOIS_NEUF * gr[..., None]
    # relief : épaisseur de la peinture, fil du bois mis à nu, entailles ; rugosité
    haut = (1 - a_nu) * 0.6 + a_nu * fil * 0.35 + coups * 0.04 * (1 - a_nu) - craq * 0.25 - gr * 0.9 + clous * 0.4
    gy, gx = np.gradient(haut)
    k = 6.0
    nrm = np.dstack([-gx * k, -gy * k, np.ones_like(haut)])
    nrm /= np.linalg.norm(nrm, axis=2, keepdims=True)
    rough = np.clip(0.52 + 0.12 * var + 0.33 * a_nu + 0.2 * sale - 0.25 * main, 0.25, 0.98)
    chemins = {}
    for cle, img, cs in (("diff", np.clip(alb, 0, 1), "sRGB"), ("nor", nrm * 0.5 + 0.5, "Non-Color"),
                         ("rough", np.repeat(rough[..., None], 3, 2), "Non-Color")):
        chemin = os.path.join(CUIT, f"{nom}_{cle}.png")
        im = bpy.data.images.new(f"{nom}_{cle}", w, h, alpha=False)
        im.colorspace_settings.name = cs
        im.pixels.foreach_set(np.dstack([img, np.ones((h, w))]).astype(np.float32).ravel())   # ligne 0 = bas de la porte
        im.filepath_raw = chemin
        im.file_format = "PNG"
        im.save()
        bpy.data.images.remove(im)
        chemins[cle] = chemin
    return chemins


def run():
    os.makedirs(CUIT, exist_ok=True)
    racine = empty("Portes_Modelees")
    verre = materiaux.materiau("verre")
    n = 0
    for p in bpy.data.objects:
        if p.type != "EMPTY" or not p.parent or nom_unity(p.parent) != "Portes":
            continue
        ch = next((c for c in p.children if nom_unity(c) == "Charniere"), None)
        bat = next((c for c in desc(p) if c.type == "MESH" and nom_unity(c) == "Battant"), None)
        if not ch or not bat:
            continue
        lo, hi = bbox([bat])
        dim = hi - lo
        if dim.z < 1.5:
            continue
        long_x = dim.x > dim.y
        axe = V((1, 0, 0)) if long_x else V((0, 1, 0))
        nrm = V((0, 1, 0)) if long_x else V((1, 0, 0))
        a0, a1 = (lo.x, hi.x) if long_x else (lo.y, hi.y)
        g = ch.matrix_world.translation.x if long_x else ch.matrix_world.translation.y
        cote_gond = a0 if abs(g - a0) < abs(g - a1) else a1
        sens = axe if cote_gond == a0 else -axe
        W, H, T = a1 - a0, dim.z, (dim.y if long_x else dim.x)
        mil = (lo + hi) / 2
        origine = mil + axe * (cote_gond - mil.dot(axe))
        origine.z = lo.z
        nom = nom_unity(p)
        style, peinture = style_de(nom)
        rng = np.random.default_rng(sum(map(ord, nom)))
        panneaux = [] if style == "planches" else disposition(style, W, H)
        bm, bmv, travers, planches = modele(style, W, H, T, panneaux, rng)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        uv_local(bm, W, H, T, travers)
        ext = "Jardin" in nom
        mat = materiaux.materiau_images(f"M_Porte_{nom}", texture(nom, style, peinture, W, H, panneaux, planches, rng, ext))
        M = mathutils.Matrix.Identity(4)
        for i, c in enumerate((sens, nrm, V((0, 0, 1)), origine)):
            M.col[i][:3] = c[:]
        for b in (bm, bmv):
            bmesh.ops.transform(b, matrix=M, verts=b.verts)
            bmesh.ops.recalc_face_normals(b, faces=b.faces)
        o = mesh_obj(f"PorteModele_{nom}", bm, racine, mat)
        objs = [o]
        if len(bmv.verts):
            objs.append(mesh_obj(f"PorteVerre_{nom}", bmv, racine, verre))
        else:
            bmv.free()
        for x in objs:
            x["attacher_nom"] = bat.name
            x["collision"] = "aucune"
            x["modifie"] = True
        # l'original garde collision et script dans Unity, mais n'y est plus affiché
        bat["masquer_unity"] = True
        bat.hide_render = True
        bat.hide_set(True)
        n += 1
    print("BATTANTS_OK %d" % n)
