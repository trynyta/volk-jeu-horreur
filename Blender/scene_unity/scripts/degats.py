"""Phase dégâts : planchers éventrés (lattes arrachées / soulevées au-dessus d'un trou noir), plâtre éclaté montrant
les lattes du mur, mise en scène du porche (poupée, fauteuil à bascule, lanterne).
"""
import math, os, random
import bmesh
import numpy as np
from commun import *
import decals
import habillage
import materiaux
import pieces

rnd = random.Random(31)
BOIS_SOL = {"entree", "salon", "salle_manger", "chambre1", "chambre2", "chambre3", "enfant", "palier", "debarras", "grenier", "couloir"}


def texture_trou():
    """Plâtre éclaté : bord irrégulier clair, lattes de bois horizontales derrière, ombre au fond."""
    R = decals.R
    y, x = np.mgrid[0:1:R * 1j, 0:1:R * 1j]
    n = decals.fbm()
    r = np.hypot((x - 0.5) * 1.3, y - 0.5) * 2 + 0.45 * (n - 0.5)
    trou = r < 0.75
    bord = (r >= 0.75) & (r < 0.9)
    lattes = (np.sin(y * 2 * math.pi * 11) > -0.35)
    bois = np.dstack([0.26 + 0.1 * n, 0.17 + 0.06 * n, 0.09 + 0.03 * n]) * lattes[..., None]
    ombre = np.dstack([0.02 + 0 * n] * 3)
    platre = np.dstack([0.55 + 0.1 * n, 0.52 + 0.1 * n, 0.45 + 0.08 * n])
    rgb = np.where(trou[..., None], np.where(lattes[..., None], bois, ombre), platre)
    a = np.where(trou | bord, 1.0, 0.0) * np.clip((1.0 - r) * 30, 0, 1)
    a = np.maximum(a, trou.astype(float))
    return decals.ecrire("D_trou_platre", rgb, a)


def boite(bm, centre, taille, rz=0.0, rx=0.0):
    r = bmesh.ops.create_cube(bm, size=1.0)
    m = (mathutils.Matrix.Translation(centre) @ mathutils.Matrix.Rotation(rz, 4, "Z") @ mathutils.Matrix.Rotation(rx, 4, "X")
         @ mathutils.Matrix.Diagonal((*taille, 1.0)))
    bmesh.ops.transform(bm, matrix=m, verts=r["verts"])


def planchers(plan, racine):
    noir = bpy.data.materials.new("V_vide")
    noir.use_nodes = True
    noir.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.005, 0.004, 0.003, 1)
    noir.node_tree.nodes["Principled BSDF"].inputs["Roughness"].default_value = 1.0
    lattes_bm, trous_bm = bmesh.new(), bmesh.new()
    n = 0
    dg = bpy.context.evaluated_depsgraph_get()
    for (niv, pid), p in sorted(plan.pieces.items()):
        if p["type"] not in BOIS_SOL or p["aire"] < 8:
            continue
        P = habillage.Piece(plan, p, dg)
        for _ in range(1 if p["aire"] < 40 else 2):
            c = rnd.choice(p["cellules"])
            x, y = P.xy(c)
            # le trou doit tomber au sol, loin des murs et des meubles (on vise le centre des grandes pièces)
            if any(((c[0] + a, c[1] + b) not in P.cells) for a in (-8, 8) for b in (-8, 8)):
                continue
            rz = rnd.choice((0, math.pi / 2))
            L, W = rnd.uniform(0.9, 1.5), rnd.uniform(0.35, 0.55)
            boite(trous_bm, V((x, y, P.z0 + 0.004)), (L, W, 0.004), rz)                       # le vide sous le plancher
            for k in range(3):                                                                # lattes arrachées
                off = (k - 1) * 0.16
                ox, oy = (-math.sin(rz) * off, math.cos(rz) * off)
                lev = rnd.uniform(0.0, 0.35)
                boite(lattes_bm, V((x + ox + math.cos(rz) * L * 0.15, y + oy + math.sin(rz) * L * 0.15, P.z0 + 0.03 + lev * 0.4)),
                      (L * rnd.uniform(0.5, 0.9), 0.14, 0.022), rz + rnd.uniform(-0.25, 0.25), lev)
            n += 1
    for nom, bm, mat in (("Plancher_Trous", trous_bm, noir), ("Plancher_Lattes", lattes_bm, materiaux.materiau("planches_brutes"))):
        o = mesh_obj(nom, bm, racine, mat)
        uv_monde(o, 1.2)
        o["collision"] = "aucune"
    return n


def murs(plan, racine):
    m = decals.materiau("trou_platre", texture_trou())
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")
    dg = bpy.context.evaluated_depsgraph_get()
    n = 0
    for (niv, pid), p in sorted(plan.pieces.items()):
        if p["type"] in ("sdb", "cuisine") or p["aire"] < 8:
            continue
        P = habillage.Piece(plan, p, dg)
        segs = [s for s in P.segments_mur() if not s["fenetre"]]
        for s in rnd.sample(segs, min(len(segs), 1 if p["aire"] < 35 else 2)):
            z = P.z0 + rnd.uniform(0.6, 1.9)
            decals.quad(bm, uv, s["mur"] + s["n"] * 0.009 + V((0, 0, z - s["mur"].z)), s["n"], V((0, 0, 1)),
                        rnd.uniform(0.5, 1.0), rnd.uniform(0.45, 0.9), rot=rnd.uniform(-0.3, 0.3))
            n += 1
    o = mesh_obj("Murs_Platre_Eclate", bm, racine, m)
    o["collision"] = "aucune"
    return n


def porche(racine):
    """Mise en scène devant la porte : on n'a pas envie d'entrer."""
    src = {o.name[2:]: o for o in bpy.data.objects if o.get("modele_source")}
    places = [("Fauteuil_Bascule", (1.1, 7.75, 0.18), math.radians(200)), ("Poupee", (-0.9, 7.55, 0.18), math.radians(160)),
              ("Lampe_Petrole", (-1.15, 7.4, 0.18), 0.0), ("Paillasson", (0.0, 7.45, 0.181), 0.0)]
    for nom, loc, rz in places:
        if nom in src:
            habillage.instance(src[nom], f"Porche_{nom}", V(loc), rz, racine, "aucune" if nom != "Fauteuil_Bascule" else "boite")
    from eclairage import lampe
    lampe("Lampe_Porche_Lanterne", (-1.15, 7.4, 0.45), 6.0, (1.0, 0.5, 0.2), 0.03)


def run():
    plan = bpy.app.driver_namespace.get("plan_pieces") or pieces.construire()
    racine = empty("Degats_Refonte")
    a = planchers(plan, racine)
    b = murs(plan, racine)
    porche(racine)
    print("DEGATS_OK trous_plancher=%d platre_eclate=%d" % (a, b))
