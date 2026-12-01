"""Télécharge les textures et modèles Poly Haven (CC0) utilisés par la refonte de la scène.
Usage : python telecharger_polyhaven.py
Range chaque asset dans son propre dossier : ../assets_ph/textures/<id>/ et ../assets_ph/modeles/<id>/
Déjà téléchargé = ignoré (relançable).
"""
import json, os, urllib.request

ICI = os.path.dirname(os.path.abspath(__file__))
RACINE = os.path.join(ICI, "..", "assets_ph")
UA = {"User-Agent": "volk-scene-builder"}

TEXTURES = [
    # extérieur
    "weathered_plank_siding", "roof_slates_03", "worn_mossy_plasterwall", "forest_leaves_02",
    "brown_mud_leaves_01", "leaves_forest_ground", "gravel_road", "rock_pitted_mossy", "weathered_planks",
    # intérieur
    "old_wooden_floor_02", "wood_floor_worn", "worn_cracked_plaster", "worn_plaster_wall", "painted_plaster_wall",
    "dirty_tiles", "worn_tile_floor", "concrete_floor_damaged_01", "cracked_concrete_wall", "stair_planks",
    "wood_peeling_paint_weathered", "white_plaster_rough_01",
    # métal
    "rusty_metal_02", "rusty_painted_metal",
    # refonte 2 : cheminée
    "red_brick_plaster_patch_02",
]
CARTES = {"Diffuse": "diff", "nor_gl": "nor", "Rough": "rough", "AO": "ao"}

MODELES = [
    "fir_tree_01", "pine_tree_01", "fir_sapling_medium", "dead_tree_trunk", "tree_stump_01", "tree_stump_02",
    "grass_medium_01", "grass_medium_02", "nettle_plant", "weed_plant_02", "fern_02", "shrub_02", "shrub_04",
    "rock_moss_set_01", "rock_moss_set_02", "dry_branches_medium_01", "root_cluster_01",
]


def get(url, dest):
    if os.path.exists(dest):
        return
    os.makedirs(os.path.dirname(dest), exist_ok=True)
    with urllib.request.urlopen(urllib.request.Request(url, headers=UA), timeout=120) as r:
        data = r.read()
    with open(dest + ".part", "wb") as f:
        f.write(data)
    os.replace(dest + ".part", dest)


def infos(aid):
    with urllib.request.urlopen(urllib.request.Request("https://api.polyhaven.com/files/" + aid, headers=UA), timeout=60) as r:
        return json.load(r)


def texture(aid, res="2k"):
    d = infos(aid)
    for cle, court in CARTES.items():
        if cle in d and res in d[cle]:
            get(d[cle][res]["jpg"]["url"], os.path.join(RACINE, "textures", aid, f"{aid}_{court}.jpg"))


def modele(aid, res="1k"):
    g = infos(aid)["gltf"][res]["gltf"]
    base = os.path.join(RACINE, "modeles", aid)
    get(g["url"], os.path.join(base, os.path.basename(g["url"])))
    for chemin, f in g.get("include", {}).items():
        get(f["url"], os.path.join(base, chemin))


if __name__ == "__main__":
    for t in TEXTURES:
        try:
            texture(t); print("texture OK", t)
        except Exception as e:
            print("texture ECHEC", t, e)
    for m in MODELES:
        try:
            modele(m); print("modele OK", m)
        except Exception as e:
            print("modele ECHEC", m, e)
