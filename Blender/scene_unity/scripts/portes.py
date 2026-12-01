"""Phase portes : quincaillerie sur chaque battant (béquilles, rosaces, entrées de serrure, gonds),
heurtoir et judas sur la porte d'entrée. Chaque ensemble porte « attacher_nom » : Unity le range sous le battant
(il suit l'ouverture de la porte).
"""
import math
import bmesh
from commun import *
import materiaux


def cyl(bm, centre, axe, r, h, segs=16):
    """Cylindre d'axe donné (vecteur unitaire)."""
    res = bmesh.ops.create_cone(bm, cap_ends=True, segments=segs, radius1=r, radius2=r, depth=h)
    rot = V((0, 0, 1)).rotation_difference(axe).to_matrix().to_4x4()
    bmesh.ops.transform(bm, matrix=mathutils.Matrix.Translation(centre) @ rot, verts=res["verts"])


def boite(bm, centre, taille, rot=None):
    res = bmesh.ops.create_cube(bm, size=1.0)
    m = mathutils.Matrix.Translation(centre) @ (rot or mathutils.Matrix.Identity(4)) @ mathutils.Matrix.Diagonal((*taille, 1))
    bmesh.ops.transform(bm, matrix=m, verts=res["verts"])


def anneau(bm, centre, normale, r, epais):
    res = bmesh.ops.create_circle(bm, segments=20, radius=r)
    geom = bmesh.ops.extrude_edge_only(bm, edges=[e for e in bm.edges if e.verts[0] in res["verts"]])
    for v in [x for x in geom["geom"] if isinstance(x, bmesh.types.BMVert)]:
        v.co *= (r - epais) / r
    rot = V((0, 0, 1)).rotation_difference(normale).to_matrix().to_4x4()
    bmesh.ops.transform(bm, matrix=mathutils.Matrix.Translation(centre) @ rot,
                        verts=res["verts"] + [x for x in geom["geom"] if isinstance(x, bmesh.types.BMVert)])


def run():
    racine = empty("Quincaillerie_Portes")
    laiton, fer = materiaux.materiau("laiton"), materiaux.materiau("rouille")
    n = 0
    for p in bpy.data.objects:
        if p.type != "EMPTY" or nom_unity(p.parent) != "Portes" if p.parent else True:
            continue
        ch = next((c for c in p.children if nom_unity(c) == "Charniere"), None)
        bat = next((c for c in desc(p) if c.type == "MESH" and nom_unity(c) == "Battant"), None)
        if not ch or not bat:
            continue
        lo, hi = bbox([bat])
        d = hi - lo
        if d.z < 1.5:
            continue
        le_long_x = d.x > d.y
        axe = V((1, 0, 0)) if le_long_x else V((0, 1, 0))
        nrm = V((0, 1, 0)) if le_long_x else V((1, 0, 0))
        gond = ch.matrix_world.translation
        a0, a1 = (lo.x, hi.x) if le_long_x else (lo.y, hi.y)
        g = gond.x if le_long_x else gond.y
        bout = a0 if abs(g - a1) < abs(g - a0) else a1           # bord opposé aux gonds
        vers_gond = math.copysign(1, g - bout)
        mil = (lo + hi) / 2
        ep = (d.y if le_long_x else d.x) / 2
        def pt(t_axe, z, cote):  # point sur la face du battant
            q = mil.copy()
            if le_long_x:
                q.x = t_axe
            else:
                q.y = t_axe
            q.z = z
            return q + nrm * cote * ep
        poignee, gonds = bmesh.new(), bmesh.new()
        tb = bout + vers_gond * 0.075
        for cote in (-1, 1):
            c = pt(tb, lo.z + 1.0, cote)
            cyl(poignee, c + nrm * cote * 0.004, nrm, 0.032, 0.008)                    # rosace
            cyl(poignee, c + nrm * cote * 0.03, nrm, 0.009, 0.05)                      # tige
            cyl(poignee, c + nrm * cote * 0.055 + axe * vers_gond * 0.055, axe, 0.011, 0.12)   # béquille
            boite(poignee, pt(tb, lo.z + 0.86, cote) + nrm * cote * 0.004, (0.045, 0.008, 0.11) if le_long_x else (0.008, 0.045, 0.11))  # entrée de serrure
        tg = (a1 if vers_gond > 0 else a0) - vers_gond * 0.01
        for z in (0.22, 1.1, 1.95):
            cyl(gonds, pt(tg, lo.z + z, 0) + V((0, 0, 0)), V((0, 0, 1)), 0.014, 0.13, 10)
        entree = "Porte_Jardin_vers_Entree" in p.name
        if entree:   # heurtoir en fer et judas côté jardin (+Y)
            ext = 1 if (mil + nrm).y > mil.y else -1
            anneau(poignee, pt((a0 + a1) / 2, lo.z + 1.42, ext) + nrm * ext * 0.03, nrm, 0.07, 0.014)
            cyl(poignee, pt((a0 + a1) / 2, lo.z + 1.5, ext) + nrm * ext * 0.01, nrm, 0.025, 0.02)
            cyl(poignee, pt((a0 + a1) / 2, lo.z + 1.62, ext) + nrm * ext * 0.008, nrm, 0.016, 0.03)   # judas
            boite(poignee, pt((a0 + a1) / 2, lo.z + 0.12, ext) + nrm * ext * 0.003, (d.x * 0.9, 0.004, 0.2) if le_long_x else (0.004, d.y * 0.9, 0.2))  # plaque de propreté
        for nom, bm, mat in ((f"Poignee_{p.name}", poignee, laiton), (f"Gonds_{p.name}", gonds, fer)):
            o = mesh_obj(nom, bm, racine, mat)
            uv_monde(o, 0.3)
            o["attacher_nom"] = bat.name
            o["collision"] = "aucune"
        n += 1
    print("PORTES_OK %d" % n)
