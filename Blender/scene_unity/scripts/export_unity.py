"""Export de la refonte vers Unity (allégé).
blender -b maison_refonte.blend --python export_unity.py
Écrit My project/Assets/Refonte/ :
  Maison_Refonte.gltf (+ .bin + textures/)  uniquement le NOUVEAU : structure retexturée, sols, végétation Poly Haven,
                                             imposteurs, plinthes, détails d'architecture
  refonte_layout.json                        - originaux : objets de la scène Unity à déplacer / à masquer (remplacés)
                                             - supprimes : objets du blockout retirés (arbres, clôtures, sols du jardin)
                                             - props     : props du projet à poser (modèles FBX déjà dans Assets/Props)
                                             - collisions: collisions à ajouter aux nouveaux objets du glTF
Coordonnées : Unity (x, y, z) = (-X, Z, -Y) Blender (UnityGLTF retourne X, glTF est Y-haut).
"""
import bpy, json, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from commun import *

SORTIE = os.path.join(SCENE_DIR, "pour_unity", "Refonte")   # attente : copier dans My project/Assets quand ce sera validé
GAMEPLAY = {"Portes", "Cachettes", "Interrupteurs", "Lumieres", "PointsApparition"}
RACINES_GAMEPLAY = {"Systemes", "Joueur", "Eclairage"}
C = mathutils.Matrix(((-1, 0, 0), (0, 0, 1), (0, -1, 0)))
CAT_JARDIN = "Jardin"   # props de bibliotheque.blend (clôtures, haies, arbres morts...) : tous dans Assets/Props/Jardin


def vers_unity(m):
    pos = C @ m.translation
    r = m.to_3x3()
    ech = r.to_scale()
    ru = C @ r.normalized() @ C.inverted()
    fwd, up = ru @ V((0, 0, 1)), ru @ V((0, 1, 0))
    return [round(v, 4) for v in pos], [round(v, 5) for v in fwd], [round(v, 5) for v in up], round(sum(ech) / 3, 4)


def gameplay(o):
    q = o
    while q is not None:
        p = q.get("unity_path", "")
        parts = p.split("/") if p else []
        if parts and (parts[0] in RACINES_GAMEPLAY or any(x in GAMEPLAY or x.startswith("SousZone_") for x in parts)):
            return True
        q = q.parent
    return False


def est_prop(o):
    return o.type == "MESH" and o.data and o.data.name.startswith("P_") and not o.get("modele_source")


def a_exporter(o):
    if o.get("modele_source") or o.get("controle_seulement") or o.get("masquer_unity") or o.type in ("CAMERA", "LIGHT"):
        return False
    if any(c.name in ("Modeles_Sources", "Eclairage_Controle") for c in o.users_collection):
        return False
    if gameplay(o) or est_prop(o):
        return False
    if "unity_path" in o:
        return bool(o.get("modifie"))       # original : seulement s'il a été retexturé / modifié
    return True                               # nouvel objet


def main():
    os.makedirs(SORTIE, exist_ok=True)
    exporte = [o for o in bpy.data.objects if a_exporter(o)]
    # les parents vides des objets exportés suivent (hiérarchie lisible dans Unity)
    for o in list(exporte):
        q = o.parent
        while q is not None and q not in exporte and not gameplay(q):
            exporte.append(q)
            q = q.parent
    ens = set(exporte)
    bpy.ops.object.select_all(action="DESELECT")
    for o in exporte:
        o.hide_set(False)
        o.select_set(True)
    bpy.ops.export_scene.gltf(filepath=os.path.join(SORTIE, "Maison_Refonte.gltf"), export_format="GLTF_SEPARATE",
                              use_selection=True, export_extras=False, export_lights=False, export_cameras=False,
                              export_texture_dir="textures", export_image_format="AUTO", export_yup=True, export_apply=False)

    origine = bpy.data.texts.get("unity_paths_original")
    pos0_par_chemin = {}
    layout = {"originaux": [], "supprimes": [], "props": [], "collisions": [], "attaches": []}
    for o in bpy.data.objects:
        p = o.get("unity_path")
        if p:
            mw0 = mathutils.Matrix([o["mw0"][i * 4:(i + 1) * 4] for i in range(4)])
            pos0_par_chemin[p] = vers_unity(mw0)[0]
            e = {"path": p, "pos0": vers_unity(mw0)[0], "remplace": (o in ens or bool(o.get("masquer_unity"))) and o.type == "MESH", "nom": o.name,
                 "pos": [], "fwd": [], "up": []}
            if any(abs(a - b) > 1e-4 for a, b in zip([v for l in o.matrix_world for v in l], o["mw0"])):
                e["pos"], e["fwd"], e["up"], _ = vers_unity(o.matrix_world)
            if o.get("mult_echelle"):      # échelle par axe local, ordre Unity (x, y, z) = Blender (x, z, y)
                m = list(o["mult_echelle"])
                e["mult"] = [round(m[0], 4), round(m[2], 4), round(m[1], 4)]
            if e["remplace"] or e["pos"] or e.get("mult"):
                layout["originaux"].append(e)
        elif est_prop(o):
            src = o.data.name[2:]
            cat = None
            for m in bpy.data.objects:
                if m.get("modele_source") and m.data == o.data:
                    cat = m.get("categorie")
                    break
            pos, fwd, up, ech = vers_unity(o.matrix_world)
            lo, hi = bbox([o])
            layout["props"].append({"fbx": f"Assets/Props/{cat or CAT_JARDIN}/{src}/{src}.fbx", "nom": o.name,
                                    "pos": pos, "fwd": fwd, "up": up, "echelle": ech,
                                    "hauteur": round(hi.z - lo.z, 4),          # hauteur réelle dans Blender (contrôle d'échelle)
                                    "collision": o.get("collision", "aucune")})
        elif o in ens and o.get("attacher_nom"):          # poignées / gonds : rangés sous leur battant dans Unity
            bat = bpy.data.objects.get(o["attacher_nom"])
            if bat and bat.get("unity_path"):
                mw0 = mathutils.Matrix([bat["mw0"][i * 4:(i + 1) * 4] for i in range(4)])
                layout["attaches"].append({"nom": o.name, "path": bat["unity_path"], "pos0": vers_unity(mw0)[0]})
        elif o in ens and o.get("collision") in ("boite", "tronc", "sol"):
            layout["collisions"].append({"nom": o.name, "type": o["collision"]})
    # contrôle : boîte englobante attendue (repère Unity) de chaque objet d'origine visible, pour vérifier l'import
    layout["controle"] = []
    for o in bpy.data.objects:
        if o.type == "MESH" and o.get("unity_path") and o.visible_get() and not o.hide_render and not o.get("masquer_unity"):
            lo, hi = bbox([o])
            a, b = C @ lo, C @ hi
            layout["controle"].append({"path": o["unity_path"], "nom": o.name, "pos0": vers_unity(mathutils.Matrix(
                [o["mw0"][i * 4:(i + 1) * 4] for i in range(4)]))[0],
                "bmin": [round(min(a[i], b[i]), 3) for i in range(3)], "bmax": [round(max(a[i], b[i]), 3) for i in range(3)]})
    # objets d'origine supprimés (tous les objets de ce chemin ont disparu : Unity les désactive tous)
    if origine:
        disparus = set(origine.as_string().splitlines()) - {o.get("unity_path") for o in bpy.data.objects}
        layout["supprimes"] = sorted(p for p in disparus if p)
    with open(os.path.join(SORTIE, "refonte_layout.json"), "w", encoding="utf-8") as f:
        json.dump(layout, f, ensure_ascii=False, indent=0)
    print("EXPORT_OK gltf=%d originaux=%d supprimes=%d props=%d collisions=%d" % (
        len(exporte), len(layout["originaux"]), len(layout["supprimes"]), len(layout["props"]), len(layout["collisions"])))


main()
