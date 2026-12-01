"""Phase matériaux : textures réalistes cohérentes, attribuées face par face selon la pièce.
Matériaux « compatibles glTF » (image -> Principled) pour un retour direct dans Unity.
"""
import os
import bmesh
from commun import *
import pieces

# clé -> (source, id, taille du motif en m, teinte facultative)
#   source "ph" : assets_ph/textures/<id>/<id>_{diff,nor,rough}.jpg
#   source "pr" : props/textures/<id>_{albedo,normal,rough}.png (BlenderKit cuit)
BIB = {
    "facade":        ("ph", "weathered_plank_siding", 3.0),
    "fondation":     ("ph", "worn_mossy_plasterwall", 3.0),
    "toit":          ("ph", "roof_slates_03", 3.0),
    "plafond_ext":   ("ph", "weathered_planks", 2.5),
    "sol_jardin":    ("ph", "forest_leaves_02", 4.0),
    "sol_foret":     ("ph", "leaves_forest_ground", 4.0),
    "allee":         ("ph", "brown_mud_leaves_01", 3.0),
    "papier_sombre": ("pr", "wallpaper_dark", 1.6),
    "papier_rouge":  ("pr", "wallpaper_red", 2.8),
    "carrelage_mur": ("pr", "tiles_beige", 1.6),
    "carrelage_sdb": ("ph", "worn_tile_floor", 2.0),
    "platre_ecaille": ("ph", "cracked_concrete_wall", 3.0),
    "platre_arrache": ("ph", "worn_plaster_wall", 3.0),
    "platre_fissure": ("ph", "worn_cracked_plaster", 2.5),
    "planches_brutes": ("ph", "weathered_planks", 2.5),
    "parquet":       ("ph", "old_wooden_floor_02", 2.5),
    "plancher":      ("pr", "wood_floor", 2.5),
    "tomettes":      ("ph", "dirty_tiles", 2.0),
    "beton_sol":     ("ph", "concrete_floor_damaged_01", 3.0),
    "marches":       ("ph", "stair_planks", 1.5),
    "porte":         ("ph", "wood_peeling_paint_weathered", 2.2),
    "bois_sombre":   ("pr", "wood_dark", 1.5),
    "rouille":       ("ph", "rusty_metal_02", 1.5),
    "rouille_peinte": ("ph", "rusty_painted_metal", 1.5),
    "pierre_mousse": ("ph", "rock_pitted_mossy", 1.5),
    "tissu_sale":    ("pr", "fabric_dirty", 1.0),
    "laiton":        ("pr", "brass", 0.3),
    "brique":        ("ph", "red_brick_plaster_patch_02", 2.0),
    # matériaux sans texture répétée (couleur / verre / émission)
    "verre":         ("special", None, 1.0),
    "miroir":        ("special", None, 1.0),
    "ampoule":       ("special", None, 1.0),
    "bakelite":      ("special", None, 1.0),
}

# type de pièce -> (mur, sol, plafond)
PIECES = {
    "entree":       ("papier_sombre", "plancher", "platre_ecaille"),
    "salon":        ("papier_sombre", "parquet", "platre_ecaille"),
    "salle_manger": ("papier_rouge", "parquet", "platre_ecaille"),
    "cuisine":      ("carrelage_mur", "tomettes", "platre_fissure"),
    "cellier":      ("platre_arrache", "beton_sol", "platre_fissure"),
    "couloir":      ("platre_arrache", "plancher", "platre_ecaille"),
    "palier":       ("papier_sombre", "plancher", "platre_ecaille"),
    "chambre1":     ("papier_rouge", "parquet", "platre_ecaille"),
    "chambre2":     ("papier_sombre", "parquet", "platre_ecaille"),
    "chambre3":     ("platre_ecaille", "plancher", "platre_fissure"),
    "enfant":       ("platre_fissure", "plancher", "platre_ecaille"),
    "sdb":          ("carrelage_sdb", "carrelage_sdb", "platre_fissure"),
    "debarras":     ("platre_arrache", "plancher", "platre_fissure"),
    "placard":      ("planches_brutes", "plancher", "planches_brutes"),
    "grenier":      ("planches_brutes", "planches_brutes", "planches_brutes"),
    "cave":         ("platre_arrache", "beton_sol", "platre_arrache"),
    "chaufferie":   ("platre_arrache", "beton_sol", "platre_arrache"),
}

# Matériaux de blockout remplacés tels quels (pas de choix par pièce)
SIMPLE = {
    "BO_Toit": "toit", "BO_Escalier": "marches", "BO_Porte": "porte", "BO_Bois": "planches_brutes",
    "BO_BoisFonce": "bois_sombre", "BO_Rambarde": "bois_sombre", "BO_Metal": "rouille",
    "BO_Rouille": "rouille_peinte", "BO_Pierre": "pierre_mousse", "BO_Tombe": "pierre_mousse",
    "BO_Cloture": "planches_brutes", "BO_Chemin": "allee", "BO_Herbe": "sol_jardin",
    "BO_PlancheCraque": "plancher", "BO_Serrure": "rouille",
    "BO_Vitre": "verre", "BO_Verre": "verre", "BO_Miroir": "miroir", "BO_Ampoule": "ampoule",
    "BO_Interrupteur": "bakelite", "BO_Tissu": "tissu_sale",
}
PAR_PIECE = {"BO_Mur", "BO_MurExt", "BO_Sol", "BO_MurCave", "BO_SolCave"}

_cache = {}


def materiau(cle):
    if cle in _cache:
        return _cache[cle]
    src, tid, _ = BIB[cle]
    if src == "special":
        _cache[cle] = materiau_special(cle)
        return _cache[cle]
    if src == "ph":
        base = os.path.join(PH, "textures", tid, tid)
        cartes = {"diff": base + "_diff.jpg", "nor": base + "_nor.jpg", "rough": base + "_rough.jpg"}
    else:
        base = os.path.join(TEX_PROPS, tid)
        cartes = {"diff": base + "_albedo.png", "nor": base + "_normal.png", "rough": base + "_rough.png"}
    m = materiau_images("V_" + cle, cartes)
    m["taille"] = BIB[cle][2]
    _cache[cle] = m
    return m


def materiau_images(nom, cartes):
    """Principled alimenté par des images (diff / rough / nor) : forme que l'export glTF sait relire."""
    m = bpy.data.materials.new(nom)
    m.use_nodes = True
    nt = m.node_tree
    bsdf = nt.nodes["Principled BSDF"]
    def image(chemin, x, y, couleur):
        n = nt.nodes.new("ShaderNodeTexImage")
        n.image = bpy.data.images.load(chemin, check_existing=True)
        n.image.colorspace_settings.name = "sRGB" if couleur else "Non-Color"
        n.location = (x, y)
        return n
    d = image(cartes["diff"], -600, 300, True)
    nt.links.new(d.outputs["Color"], bsdf.inputs["Base Color"])
    if os.path.exists(cartes["rough"]):
        r = image(cartes["rough"], -600, 0, False)
        nt.links.new(r.outputs["Color"], bsdf.inputs["Roughness"])
    if os.path.exists(cartes["nor"]):
        n = image(cartes["nor"], -600, -300, False)
        nm = nt.nodes.new("ShaderNodeNormalMap")
        nm.location = (-300, -300)
        nt.links.new(n.outputs["Color"], nm.inputs["Color"])
        nt.links.new(nm.outputs["Normal"], bsdf.inputs["Normal"])
    return m


def materiau_special(cle):
    if cle == "verre" and bpy.data.materials.get("Verre_Sale"):
        return bpy.data.materials["Verre_Sale"]          # verre sale déjà fait pour les props
    m = bpy.data.materials.new("V_" + cle)
    m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    if cle == "verre":
        b.inputs["Base Color"].default_value = (0.35, 0.38, 0.33, 1)
        b.inputs["Roughness"].default_value = 0.35
        b.inputs["Alpha"].default_value = 0.35
    elif cle == "miroir":       # vieux miroir piqué : métal sombre, un peu flou
        b.inputs["Base Color"].default_value = (0.42, 0.42, 0.38, 1)
        b.inputs["Metallic"].default_value = 1.0
        b.inputs["Roughness"].default_value = 0.12
    elif cle == "ampoule":      # ampoule à filament, lumière chaude
        b.inputs["Base Color"].default_value = (1.0, 0.75, 0.45, 1)
        b.inputs["Emission Color"].default_value = (1.0, 0.62, 0.3, 1)
        b.inputs["Emission Strength"].default_value = 4.0
    elif cle == "bakelite":
        b.inputs["Base Color"].default_value = (0.08, 0.05, 0.035, 1)
        b.inputs["Roughness"].default_value = 0.45
    return m


def _type_par_echantillon(plan, pts, n, dists=(0.2, 0.4, 0.7)):
    """Vote sur plusieurs points de la face (les murs importés sont triangulés)."""
    votes = {}
    for p in pts:
        for d in dists:
            t = plan.type_en(p + n * d)
            if t is not None:
                votes[t] = votes.get(t, 0) + 1
                break
    if not votes:
        return None
    # une pièce l'emporte sur l'extérieur à égalité (faces au bord des fenêtres)
    return max(votes, key=lambda t: (votes[t], t != "exterieur"))


def _uv_face(f, uvl, mw, n, taille, z0):
    ax = max(range(3), key=lambda i: abs(n[i]))
    for l in f.loops:
        p = mw @ l.vert.co
        if ax == 2:
            u, v = p.x, p.y
        elif ax == 0:
            u, v = p.y * (1 if n.x > 0 else -1), p.z - z0
        else:
            u, v = p.x * (-1 if n.y > 0 else 1), p.z - z0
        l[uvl].uv = (u / taille, v / taille)


def coupes_cloisons():
    """Abscisses / ordonnées des faces de cloisons : on y découpe sols, plafonds et longs murs."""
    xs, ys = set(), set()
    for o in desc(obj("Maison_Structure")):
        if o.type != "MESH":
            continue
        lo, hi = bbox([o])
        d = hi - lo
        if d.z < 1.0:
            continue
        if d.x < 0.5 and d.y > 0.8:
            xs.update((round(lo.x, 3), round(hi.x, 3)))
        elif d.y < 0.5 and d.x > 0.8:
            ys.update((round(lo.y, 3), round(hi.y, 3)))
    return sorted(xs), sorted(ys)


def decouper(o, bm, xs, ys):
    lo, hi = bbox([o])
    inv = o.matrix_world.inverted()
    t3 = o.matrix_world.to_3x3().transposed()
    for vals, axe in ((xs, V((1, 0, 0))), (ys, V((0, 1, 0)))):
        for v in vals:
            p = V((v, 0, 0)) if axe.x else V((0, v, 0))
            a = p.x if axe.x else p.y
            mn, mx = (lo.x, hi.x) if axe.x else (lo.y, hi.y)
            if not (mn + 0.05 < a < mx - 0.05):
                continue
            co = inv @ (p + V((0, 0, (lo.z + hi.z) / 2)) if axe.x else inv @ (p + V((0, 0, (lo.z + hi.z) / 2))))
            no = (t3 @ axe).normalized()
            geom = bm.verts[:] + bm.edges[:] + bm.faces[:]
            bmesh.ops.bisect_plane(bm, geom=geom, plane_co=co, plane_no=no)


def abaisser_cloisons_cave():
    """Le haut des murs de la cave affleure le sol du RDC (z = 0) : z-fighting. On l'arrête sous la dalle."""
    for o in desc(obj("Niveau_SousSol")):
        if o.type != "MESH":
            continue
        lo, hi = bbox([o])
        if hi.z > -0.05 and lo.z < -1.0:
            if o.data.users > 1:
                o.data = o.data.copy()
            o["modifie"] = True
            mw, inv = o.matrix_world, o.matrix_world.inverted()
            for v in o.data.vertices:
                w = mw @ v.co
                if w.z > -0.2:
                    w.z = -0.21
                    v.co = inv @ w


def traiter_objet(o, plan, coupes=None):
    noms = [s.material.name if s.material else "" for s in o.material_slots]
    if not any(nm in PAR_PIECE or nm in SIMPLE for nm in noms):
        return False
    if o.data.users > 1:
        o.data = o.data.copy()
    me = o.data
    bm = bmesh.new()
    bm.from_mesh(me)
    uvl = bm.loops.layers.uv.active or bm.loops.layers.uv.new()
    mw = o.matrix_world
    n3 = mw.to_3x3().inverted().transposed()
    if coupes and any(nm in PAR_PIECE for nm in noms):
        decouper(o, bm, *coupes)
    cles = []
    lo, hi = bbox([o])
    oc = (lo + hi) / 2
    for f in bm.faces:
        ancien = noms[f.material_index] if f.material_index < len(noms) else ""
        n = (n3 @ f.normal).normalized()
        c = mw @ f.calc_center_median()
        if n.dot(c - oc) < 0:
            n = -n   # pièces convexes : la face regarde à l'opposé du centre (échelles négatives venues d'Unity)
        pts = [c] + [c + ((mw @ v.co) - c) * 0.85 for v in f.verts]
        if ancien in PAR_PIECE:
            if n.z > 0.7:
                t = _type_par_echantillon(plan, pts, V((0, 0, 1)))
                cle = PIECES[t][1] if t in PIECES else ("beton_sol" if c.z < -0.5 else "plancher")
            elif n.z < -0.7:
                t = _type_par_echantillon(plan, pts, V((0, 0, -1)))
                cle = PIECES[t][2] if t in PIECES else "plafond_ext"
            else:
                nh = V((n.x, n.y, 0)).normalized()
                t = _type_par_echantillon(plan, pts, nh)
                if t == "exterieur" or t is None:
                    cle = "facade" if c.z > 0.3 else "fondation"
                else:
                    cle = PIECES[t][0]
        elif ancien == "BO_Toit" and n.z < -0.2:
            cle = "planches_brutes"   # dessous du toit, vu depuis le grenier
        elif ancien in SIMPLE:
            cle = SIMPLE[ancien]
        else:
            cle = None
        if cle is None:
            k = ("garder", ancien)
        else:
            k = cle
        if k not in cles:
            cles.append(k)
        f.material_index = cles.index(k)
        if cle and BIB[cle][0] != "special":
            z0 = pieces.NIVEAUX[pieces.niveau_de(c.z + 0.05)] if cle == "papier_rouge" else 0.0
            _uv_face(f, uvl, mw, n, BIB[cle][2], z0)
    # la liste des matériaux d'abord : materials.clear() remet les index de faces à zéro
    me.materials.clear()
    for k in cles:
        me.materials.append(bpy.data.materials.get(k[1]) if isinstance(k, tuple) else materiau(k))
    bm.to_mesh(me)
    bm.free()
    o["modifie"] = True      # retexturé : exporté vers Unity, l'original y sera masqué
    return True


def run():
    plan = pieces.construire()
    bpy.app.driver_namespace["plan_pieces"] = plan
    abaisser_cloisons_cave()
    coupes = coupes_cloisons()
    n = 0
    for o in list(bpy.data.objects):
        if o.type == "MESH" and o.material_slots:
            if traiter_objet(o, plan, coupes):
                n += 1
    # Sols du jardin recréés par la phase jardin (sans matériau)
    for o in desc(obj("Terrain"))[1:] + [obj("Allee")]:
        if o and o.type == "MESH":
            cle = "allee" if o.name.startswith("Allee") else "sol_jardin"
            o.data.materials.clear()
            o.data.materials.append(materiau(cle))
            uv_monde(o, BIB[cle][2])
    print("MATERIAUX_OK objets=%d" % n)
