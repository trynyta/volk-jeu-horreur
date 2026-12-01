"""Anime les pièces mobiles des props (portes, tiroirs, couvercles, frigo, four...) avec les profils simulés.
blender -b Props_<x>.blend --python anim_props.py -- <dossier_sortie>
- détecte chaque pièce mobile, son type, son axe et son sens d'ouverture (d'après sa géométrie)
- crée une action Blender par variante (60 i/s) et une carte JSON pour le jeu
- enregistre anim_<fichier>.blend dans le dossier de sortie (les sources ne sont jamais modifiées)
"""
import bpy, json, math, os, re, sys
import mathutils
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import profils

V = mathutils.Vector
SORTIE = sys.argv[sys.argv.index("--") + 1]
MOB = re.compile(r"^(porte\d?|porte_bas\d|porte_four|porte_foyer|porte_cendrier|porte_haut|tiroir-?\d*|couvercle|abattant|trappe)(\.\d+)?$")
EXCLUS = {"A_Cercueil", "A_Porte_Entree", "A_Porte_Interieure", "A_Porte_Bois_Sombre"}  # portes du jeu : profils « porte » appliqués par Door.cs ; cercueil : couvercle posé de travers (mise en scène)
ANGLES = {"porte": 100, "frigo": 105, "four": 85, "couvercle": 100, "abattant": 92, "trappe": 75}
PROFILS = profils.tout()


def desc(o):
    r = [o]
    for c in o.children:
        r.extend(desc(c))
    return r


def bbox_local(o):
    inv = o.matrix_world.inverted()
    pts = [inv @ (x.matrix_world @ V(c)) for x in desc(o) if x.type == "MESH" for c in x.bound_box]
    if not pts:
        return None, None
    return V([min(p[i] for p in pts) for i in range(3)]), V([max(p[i] for p in pts) for i in range(3)])


def centre_monde_apres(o, axe, angle):
    """Centre (repère du parent) de la pièce si on la tourne de 'angle' autour de l'axe local."""
    lo, hi = bbox_local(o)
    c = (lo + hi) / 2
    r = mathutils.Matrix.Rotation(angle, 3, "XYZ"[axe])
    return r @ c


def classer(o, racine):
    n = o.name.split(".")[0]
    lo, hi = bbox_local(o)
    if lo is None:
        return None
    if n.startswith("tiroir"):
        prof = hi.y - lo.y
        return {"type": "tiroir", "axe": 1, "signe": -1, "amplitude": round(max(0.08, prof * 0.78), 3), "profil": "tiroir"}
    d = hi - lo
    if n == "porte" and racine.name == "A_Frigo":
        fam, maxi = "frigo", ANGLES["frigo"]
    elif n in ("couvercle", "abattant", "trappe"):
        fam, maxi = "couvercle", ANGLES.get(n, 100)
    elif n == "porte_four":
        fam, maxi = "couvercle", ANGLES["four"]
    else:
        fam, maxi = "porte", ANGLES["porte"]
    # axe de rotation : la pièce s'étend loin de sa charnière selon une direction ; on tourne autour d'un axe qui
    # lui est perpendiculaire et qui n'est pas son épaisseur
    ext = [max(abs(lo[i]), abs(hi[i])) for i in range(3)]
    if fam in ("porte", "frigo") or (ext[0] > ext[1] and ext[0] > ext[2] and d.z > 0.3):
        axe = 2          # charnière verticale
    else:
        axe = 0          # charnière horizontale (couvercles, abattants, porte de four)
    best = None
    for s in (1, -1):
        c0, c1 = centre_monde_apres(o, axe, 0.0), centre_monde_apres(o, axe, s * math.radians(maxi))
        score = -(c1.y - c0.y) + (c1.z - c0.z)        # vers l'avant (-Y) ou vers le haut
        if best is None or score > best[0]:
            best = (score, s)
    return {"type": fam, "axe": axe, "signe": best[1], "amplitude": round(math.radians(maxi), 4), "profil": fam}


def run():
    carte = {}
    scene = bpy.context.scene
    scene.render.fps = profils.FPS
    for racine in [o for o in bpy.data.objects if o.parent is None and o.name.startswith("A_")]:
        if racine.name in EXCLUS:
            continue
        mobiles = [o for o in desc(racine)[1:] if MOB.match(o.name) and not (o.parent and MOB.match(o.parent.name))
                   and not o.name.startswith(("bocal", "pot"))]
        if not mobiles:
            continue
        entrees = []
        # tiroirs : la position fermée est la plus en retrait parmi les tiroirs de ce meuble
        tir = [o for o in mobiles if o.name.startswith("tiroir")]
        ferme_y = max((o.location.y for o in tir), default=0.0)
        for o in mobiles:
            info = classer(o, racine)
            if not info:
                continue
            if info["type"] == "tiroir":
                o.location.y = ferme_y
                info["ferme"] = round(ferme_y, 4)
            else:
                info["ferme"] = 0.0
                o.rotation_mode = "XYZ"
                o.rotation_euler = (0, 0, 0)          # pose de présentation annulée : fermé
            o.animation_data_create()
            variantes = PROFILS[info["profil"]]
            for nom_v, (us, sons) in variantes.items():
                act = bpy.data.actions.new(f"{racine.name[2:]}|{o.name}|{nom_v}")
                act.use_fake_user = True
                o.animation_data.action = act
                for i, u in enumerate(us):
                    if info["type"] == "tiroir":
                        o.location.y = info["ferme"] + info["signe"] * info["amplitude"] * u
                        o.keyframe_insert("location", index=1, frame=i)
                    else:
                        o.rotation_euler[info["axe"]] = info["signe"] * info["amplitude"] * u
                        o.keyframe_insert("rotation_euler", index=info["axe"], frame=i)
            o.animation_data.action = None
            if info["type"] == "tiroir":
                o.location.y = info["ferme"]
            else:
                o.rotation_euler = (0, 0, 0)
            info["noeud"] = o.name
            info["variantes"] = list(variantes)
            entrees.append(info)
        if entrees:
            carte[racine.name[2:]] = entrees
            print("ANIME %-22s %s" % (racine.name[2:], [(e["noeud"], e["type"], "XYZ"[e["axe"]], e["signe"]) for e in entrees]))
    nom = os.path.splitext(os.path.basename(bpy.data.filepath))[0]
    os.makedirs(SORTIE, exist_ok=True)
    with open(os.path.join(SORTIE, f"carte_{nom}.json"), "w", encoding="utf-8") as f:
        json.dump(carte, f, ensure_ascii=False, indent=1)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(SORTIE, f"anim_{nom}.blend"), copy=True)
    print("ANIM_PROPS_OK", nom, len(carte))


run()
