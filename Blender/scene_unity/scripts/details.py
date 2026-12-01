"""Phase détails d'architecture : encadrements et volets de fenêtres, chambranles de portes, auvent, soubassement.
Tout est généré en boîtes simples (léger pour Unity), matériaux de la bibliothèque (materiaux.py).
"""
import math, random
import bmesh
from commun import *
import materiaux
import pieces

rnd = random.Random(70)
MUR_X, MUR_Y = 10.15, 7.15


def boite(bm, centre, taille, rz=0.0, rx=0.0):
    """Ajoute une boîte (centre, taille x/y/z, rotation z puis x) au bmesh."""
    r = bmesh.ops.create_cube(bm, size=1.0)
    m = (mathutils.Matrix.Translation(centre) @ mathutils.Matrix.Rotation(rz, 4, "Z")
         @ mathutils.Matrix.Rotation(rx, 4, "X") @ mathutils.Matrix.Diagonal((*taille, 1.0)))
    bmesh.ops.transform(bm, matrix=m, verts=r["verts"])


def objet(nom, bm, parent, cle, collision="aucune"):
    o = mesh_obj(nom, bm, parent, materiaux.materiau(cle))
    uv_monde(o, materiaux.BIB[cle][2])
    o["collision"] = collision
    return o


def verres_structure():
    for o in bpy.data.objects:
        if o.type == "MESH" and o.get("unity_path", "").startswith("Maison_Structure") and any(
                s.material and s.material.name.startswith(("Verre", "V_verre")) for s in o.material_slots):
            lo, hi = bbox([o])
            if hi.z - lo.z > 0.5:
                yield o, lo, hi


def fenetres(parent, plan):
    cadres, volets, appuis = bmesh.new(), bmesh.new(), bmesh.new()
    n = 0
    for o, lo, hi in verres_structure():
        c = (lo + hi) / 2
        d = hi - lo
        mince_x = d.x < d.y
        larg, haut = (d.y if mince_x else d.x), d.z
        for nrm in ((V((1, 0, 0)), V((-1, 0, 0))) if mince_x else (V((0, 1, 0)), V((0, -1, 0)))):
            if plan.type_en(c + nrm * 0.45) != "exterieur":
                continue
            # face extérieure du mur : on part de l'extérieur vers la vitre
            hit, loc, *_ = bpy.context.scene.ray_cast(bpy.context.evaluated_depsgraph_get(),
                                                      c + nrm * 0.6 + V((0, 0, haut / 2 + 0.15)), -nrm, distance=0.6)
            face = (loc if hit else c + nrm * 0.15).dot(nrm)
            base = c - nrm * c.dot(nrm) + nrm * face
            t = V((-nrm.y, nrm.x, 0))
            rz = math.atan2(nrm.y, nrm.x) + math.pi / 2
            ep, pr = 0.09, 0.07
            for s in (-1, 1):   # montants
                boite(cadres, base + t * s * (larg / 2 + ep / 2) + nrm * pr / 2, (ep, pr, haut + 2 * ep), rz)
            boite(cadres, base + V((0, 0, haut / 2 + ep / 2)) + nrm * pr / 2, (larg + 2 * ep, pr, ep), rz)   # linteau
            boite(appuis, base + V((0, 0, -haut / 2 - 0.035)) + nrm * 0.07, (larg + 0.3, 0.16, 0.05), rz)  # appui
            if rnd.random() < 0.7:   # volets, parfois de travers
                for s in (-1, 1):
                    w = larg / 2
                    ouverture = math.radians(rnd.choice((100, 105, 160, 170))) if rnd.random() < 0.85 else math.radians(rnd.uniform(40, 70))
                    gond = base + t * s * (larg / 2 + ep) + nrm * 0.02
                    centre = gond + (mathutils.Matrix.Rotation(-s * ouverture, 3, "Z") @ (t * s * w / 2))
                    rot = rz - s * ouverture
                    v = bmesh.new()
                    boite(v, V((0, 0, 0)), (w, 0.035, haut * 0.98))
                    for k in range(5):   # lames horizontales
                        boite(v, V((0, -0.022, -haut * 0.4 + k * haut * 0.2)), (w * 0.92, 0.012, 0.05))
                    m = mathutils.Matrix.Translation(centre) @ mathutils.Matrix.Rotation(rot + rnd.uniform(-0.04, 0.04), 4, "Z") \
                        @ mathutils.Matrix.Rotation(rnd.uniform(-0.05, 0.05) if rnd.random() < 0.2 else 0, 4, "Y")
                    bmesh.ops.transform(v, matrix=m, verts=v.verts)
                    me = bpy.data.meshes.new("tmp")
                    v.to_mesh(me)
                    v.free()
                    volets.from_mesh(me)
                    bpy.data.meshes.remove(me)
            n += 1
            break
    objet("Fenetres_Cadres", cadres, parent, "bois_sombre")
    objet("Fenetres_Appuis", appuis, parent, "planches_brutes")
    objet("Fenetres_Volets", volets, parent, "porte")
    return n


def rayon_structure(o, d, dist):
    """Premier impact sur la structure de la maison (traverse les meubles et les portes)."""
    sc, dg = bpy.context.scene, bpy.context.evaluated_depsgraph_get()
    while dist > 0:
        hit, loc, nor, _, ob, _ = sc.ray_cast(dg, o, d, distance=dist)
        if not hit:
            return None
        if ob.get("unity_path", "").startswith("Maison_Structure"):
            return loc
        dist -= (loc - o).length + 0.001
        o = loc + d * 0.001
    return None


def chambranles(parent):
    """Encadrement de chaque porte, calé sur l'ouverture réelle du mur (mesurée) :
    doublure qui habille l'épaisseur du mur + chambranle mouluré sur les deux faces."""
    doublure, moulure = bmesh.new(), bmesh.new()
    n = 0
    for p in bpy.data.objects:
        if p.type != "EMPTY" or not p.parent or nom_unity(p.parent) != "Portes":
            continue
        bat = next((c for c in desc(p) if c.type == "MESH" and nom_unity(c) == "Battant"), None)
        if not bat:
            continue
        lo, hi = bbox([bat])          # le battant seul (le bloc « serrure » est à côté, sur le mur)
        d = hi - lo
        if d.z < 1.6:
            continue
        c = (lo + hi) / 2
        mince_x = d.x < d.y
        t = V((0, 1, 0)) if mince_x else V((1, 0, 0))
        nrm = V((1, 0, 0)) if mince_x else V((0, 1, 0))
        larg = d.y if mince_x else d.x
        z1 = lo.z + d.z
        # largeur de l'ouverture : on cherche les tableaux du mur de part et d'autre (un peu hors du battant)
        cotes = []
        for s in (-1, 1):
            q = None
            for off in (0.08, -0.08):
                q = rayon_structure(V((c.x, c.y, lo.z + 1.0)) + nrm * off, t * s, larg)
                if q:
                    break
            cotes.append((q - c).dot(t) if q else s * (larg / 2 + 0.03))
        a0, a1 = min(cotes), max(cotes)
        if a1 - a0 > 2.2 or a1 - a0 < larg * 0.8:
            a0, a1 = -larg / 2 - 0.03, larg / 2 + 0.03
        # épaisseur du mur : faces des deux côtés, mesurées juste à côté de l'ouverture
        faces = []
        for s in (-1, 1):
            q = rayon_structure(V((c.x, c.y, lo.z + 1.0)) + t * (a1 + 0.12) + nrm * s * 1.2, -nrm * s, 1.2)
            faces.append((q - c).dot(nrm) if q else s * 0.17)
        f0, f1 = min(faces), max(faces)
        if not 0.06 < f1 - f0 < 0.7:
            f0, f1 = -0.17, 0.17
        mil = c + nrm * (f0 + f1) / 2
        ep = f1 - f0
        rz = math.atan2(nrm.y, nrm.x) + math.pi / 2
        mc = (a0 + a1) / 2
        lo_ = a1 - a0
        h = z1 + 0.02 - lo.z
        eb = 0.022                                     # doublure : planches qui habillent le tableau
        for a in (a0 + eb / 2, a1 - eb / 2):
            boite(doublure, V((mil.x, mil.y, lo.z + h / 2)) + t * a, (eb, ep + 0.004, h), rz)
        boite(doublure, V((mil.x, mil.y, lo.z + h + eb / 2)) + t * mc, (lo_, ep + 0.004, eb), rz)
        lw, lp = 0.075, 0.018                          # chambranle plat + baguette, sur chaque face
        for s, f in ((-1, f0), (1, f1)):
            base = V((mil.x, mil.y, 0)) + nrm * ((f - (f0 + f1) / 2) + s * lp / 2)
            for a in (a0 - lw / 2 + 0.008, a1 + lw / 2 - 0.008):
                boite(moulure, base + t * a + V((0, 0, lo.z + (h + lw) / 2)), (lw, lp, h + lw), rz)
                boite(moulure, base + nrm * s * 0.006 + t * (a + math.copysign(0.025, a - mc)) + V((0, 0, lo.z + (h + lw) / 2)), (0.018, lp, h + lw), rz)
            boite(moulure, base + t * mc + V((0, 0, lo.z + h + lw / 2)), (lo_ + 2 * lw - 0.016, lp, lw), rz)
            boite(moulure, base + nrm * s * 0.006 + t * mc + V((0, 0, lo.z + h + lw - 0.01)), (lo_ + 2 * lw - 0.016, lp, 0.018), rz)
            for a in (a0 - lw / 2 + 0.008, a1 + lw / 2 - 0.008):   # socles en pied de chambranle
                boite(moulure, base + nrm * s * 0.004 + t * a + V((0, 0, lo.z + 0.1)), (lw + 0.01, lp + 0.008, 0.2), rz)
        n += 1
    objet("Chambranles_Doublure", doublure, parent, "bois_sombre")
    objet("Chambranles", moulure, parent, "bois_sombre")
    return n


def auvent_et_soubassement(parent):
    # Soubassement : bande de pierre moussue au pied des murs extérieurs
    bm = bmesh.new()
    h, e = 0.55, 0.06
    for cx, cy, sx, sy in ((0, MUR_Y + e / 2, 2 * MUR_X + 2 * e, e), (0, -MUR_Y - e / 2, 2 * MUR_X + 2 * e, e),
                           (MUR_X + e / 2, 0, e, 2 * MUR_Y), (-MUR_X - e / 2, 0, e, 2 * MUR_Y)):
        boite(bm, V((cx, cy, h / 2 - 0.05)), (sx, sy, h))
    objet("Soubassement", bm, parent, "fondation")
    # Auvent au-dessus de la porte d'entrée (façade avant, +Y)
    porte = None
    for g in obj("Zone_Entree").children:
        if nom_unity(g) == "Portes":
            for p in g.children:
                lo, hi = bbox(desc(p))
                if lo and abs(hi.y - MUR_Y) < 0.5:
                    porte = (lo, hi)
    if not porte:
        return
    lo, hi = porte
    cx = (lo.x + hi.x) / 2
    toit, bois = bmesh.new(), bmesh.new()
    L, P, H = 2.8, 1.6, 2.75
    boite(toit, V((cx, MUR_Y + P / 2, H + 0.18)), (L, P + 0.2, 0.06), 0, math.radians(-12))
    for s in (-1, 1):
        boite(bois, V((cx + s * (L / 2 - 0.12), MUR_Y + P - 0.1, H / 2)), (0.12, 0.12, H))      # poteaux
        boite(bois, V((cx + s * (L / 2 - 0.12), MUR_Y + P / 2, H - 0.05)), (0.08, P, 0.12))      # traverses
    boite(bois, V((cx, MUR_Y + P - 0.1, H - 0.05)), (L, 0.12, 0.14))
    boite(bois, V((cx, MUR_Y + 0.55, 0.09)), (L, 1.1, 0.18))                                    # perron
    objet("Auvent_Toit", toit, parent, "toit")
    objet("Auvent_Bois", bois, parent, "planches_brutes", "sol")  # collision exacte : on passe sous l'auvent


def ampoules(parent, plan):
    """Chaque ampoule nue pend au bout d'un fil avec sa douille ; salon et salle à manger : un lustre poussiéreux."""
    fil, douille = bmesh.new(), bmesh.new()
    lustre = next((o for o in bpy.data.objects if o.get("modele_source") and o.name == "P_Lustre"), None)
    n = 0
    for zn in ("Zone_Entree", "Zone_Salon", "Zone_Cuisine", "Zone_SalleAManger", "Zone_Etage1", "Zone_Etage2", "Zone_SousSol"):
        for g in obj(zn).children:
            if nom_unity(g) != "Lumieres":
                continue
            for m in desc(g):
                if m.type != "MESH":
                    continue
                lo, hi = bbox([m])
                c = (lo + hi) / 2
                hit, loc, *_ = bpy.context.scene.ray_cast(bpy.context.evaluated_depsgraph_get(), V((c.x, c.y, hi.z + 0.01)), V((0, 0, 1)), distance=3.0)
                plafond = loc.z if hit else hi.z + 0.3
                if plafond - hi.z < 0.05:
                    continue
                boite(douille, V((c.x, c.y, hi.z + 0.035)), (0.035, 0.035, 0.07))
                boite(fil, V((c.x + 0.004, c.y, (hi.z + 0.07 + plafond) / 2)), (0.007, 0.007, plafond - hi.z - 0.07), 0, 0.015)
                boite(douille, V((c.x, c.y, plafond - 0.012)), (0.09, 0.09, 0.024))      # rosace au plafond
                t = plan.type_en(V((c.x, c.y, hi.z - 0.5)))
                if lustre and t in ("salon", "salle_manger"):
                    import habillage
                    l = habillage.instance(lustre, f"Lustre_{n}", V((c.x, c.y, plafond - lustre["dims"][2] - 0.02)), 0.3, parent, "aucune")
                n += 1
    o = objet("Ampoules_Fils", fil, parent, "bakelite")
    o2 = objet("Ampoules_Douilles", douille, parent, "bakelite")
    return n


def run():
    plan = bpy.app.driver_namespace.get("plan_pieces") or pieces.construire()
    g = empty("Details_Architecture")
    nf = fenetres(g, plan)
    nc = chambranles(g)
    auvent_et_soubassement(g)
    na = ampoules(g, plan)
    print("DETAILS_OK fenetres=%d portes=%d ampoules=%d" % (nf, nc, na))
