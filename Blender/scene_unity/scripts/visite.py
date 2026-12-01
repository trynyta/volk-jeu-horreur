"""Fichier de visite : Blender/VOLK_Visite.blend, à ouvrir directement.
blender -b maison_refonte.blend --python visite.py
- scène « Maison » : la refonte entière, une caméra par pièce (flèches gauche/droite de la timeline = pièce suivante),
  une caméra « maquette », des collections par étage à masquer pour voir l'intérieur d'en haut
- scène « Animations » : tous les meubles animés, une porte, le monstre ; chaque variante est jouée à la suite (NLA)
Ne modifie aucun fichier source : tout est enregistré dans VOLK_Visite.blend.
"""
import os, sys, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from commun import *
import pieces, habillage

ANIM = os.path.join(SCENE_DIR, "animations")
sys.path.insert(0, ANIM)
import profils

SORTIE = os.path.join(BLENDER_DIR, "VOLK_Visite.blend")
NOMS = {"entree": "Entrée", "salon": "Salon", "salle_manger": "Salle à manger", "cuisine": "Cuisine", "cellier": "Cellier",
        "couloir": "Couloir", "palier": "Palier", "chambre1": "Chambre 1", "chambre2": "Chambre 2", "chambre3": "Chambre 3",
        "enfant": "Chambre d'enfant", "sdb": "Salle de bain", "debarras": "Débarras", "placard": "Placard",
        "grenier": "Grenier", "cave": "Cave", "chaufferie": "Chaufferie"}
NIV_NOMS = {"sous_sol": "Sous-sol", "rdc": "RDC", "etage1": "Étage 1", "etage2": "Étage 2"}


def camera(sc, coll, nom, loc, cible, lens):
    cam = bpy.data.objects.new(nom, bpy.data.cameras.new(nom))
    coll.objects.link(cam)
    cam.location = V(loc)
    cam.rotation_euler = (V(cible) - V(loc)).to_track_quat("-Z", "Y").to_euler()
    cam.data.lens = lens
    cam.data.clip_start = 0.05
    return cam


def texte(coll, corps, loc, taille=0.25):
    cu = bpy.data.curves.new("Etiquette", "FONT")
    cu.body = corps
    cu.size = taille
    cu.align_x = "CENTER"
    o = bpy.data.objects.new("Etiquette_" + corps[:20], cu)
    coll.objects.link(o)
    o.location = loc
    return o


# ---------------- scène Maison ----------------
def maison():
    sc = bpy.context.scene
    sc.name = "Maison"
    racine = bpy.data.collections.new("Visite_Cameras")
    sc.collection.children.link(racine)
    plan = pieces.construire()
    dg = bpy.context.evaluated_depsgraph_get()
    cams = []
    for (niv, pid), p in sorted(plan.pieces.items(), key=lambda kv: (list(pieces.NIVEAUX).index(kv[0][0]), kv[0][1])):
        if p["aire"] < 2.5 or p["type"] not in NOMS:
            continue
        P = habillage.Piece(plan, p, dg)
        pts = [V((*P.xy(c), 0)) for c in p["cellules"]]
        lo = V([min(q[i] for q in pts) for i in range(2)] + [0])
        hi = V([max(q[i] for q in pts) for i in range(2)] + [0])
        # caméra près d'un coin ou d'un mur, tournée vers l'opposé ; on garde la place la plus dégagée
        # (rien contre l'objectif, longue vue sur la pièce)
        c = (lo + hi) / 2
        z = P.z0 + 1.65
        def note(q):
            vers = (c - q).normalized()
            libres = []
            for k in range(8):
                d = mathutils.Matrix.Rotation(k * math.pi / 4, 3, "Z") @ V((1, 0, 0))
                hit, loc, *_ = sc.ray_cast(dg, V((q.x, q.y, z)), d, distance=3.0)
                libres.append((loc - V((q.x, q.y, z))).length if hit else 3.0)
            hit, loc, *_ = sc.ray_cast(dg, V((q.x, q.y, z)), vers, distance=30.0)
            vue = (loc - V((q.x, q.y, z))).length if hit else 30.0
            return min(min(libres), 0.6) * 10 + min(vue, (hi - lo).length)
        candidats = [q + (c - q).normalized() * 0.35 for q in pts if (q - c).length > 0.6 * max((p_ - c).length for p_ in pts)]
        coin = max(candidats or [c], key=note)
        oppose = c + (c - coin)
        nom = f"{NIV_NOMS.get(niv, niv)} - {NOMS[p['type']]}"
        if any(x.name.startswith(nom) for x in cams):
            nom += f" {pid}"
        cams.append(camera(sc, racine, nom, (coin.x, coin.y, z), (oppose.x, oppose.y, P.z0 + 0.9), 14))
    cams.append(camera(sc, racine, "Maquette (vue d'ensemble)", (24, 30, 26), (0, 0, 1), 28))
    cams.append(camera(sc, racine, "Façade", (7.5, 20.5, 1.7), (-1.0, 7.0, 3.6), 22))
    for i, cam in enumerate(cams):
        m = sc.timeline_markers.new(cam.name, frame=i + 1)
        m.camera = cam
    sc.frame_start, sc.frame_end = 1, len(cams)
    sc.frame_set(1)
    sc.camera = cams[0]
    # collections par étage : masquer les étages du dessus pour voir l'intérieur d'en haut
    niveaux = {}
    caches = {o for o in sc.objects if o.hide_get()}   # relier à une autre collection perd l'état masqué
    def coll_niveau(nom):
        if nom not in niveaux:
            niveaux[nom] = bpy.data.collections.new(nom)
            sc.collection.children.link(niveaux[nom])
        return niveaux[nom]
    for o in list(sc.objects):
        if o.type not in ("MESH", "LIGHT") or not o.visible_get() or o.get("modele_source"):
            continue   # modèles sources (posés à l'origine) et objets masqués : on ne les rend pas visibles
        lo_, hi_ = bbox([o]) if o.type == "MESH" else (o.matrix_world.translation, o.matrix_world.translation)
        if lo_ is None:
            continue
        cz = (lo_ + hi_) / 2
        dehors = abs(cz.x) > 10.4 or abs(cz.y) > 7.4
        if dehors:
            nom = "Étage 0 - Jardin et forêt"
        elif cz.z < -0.2:
            nom = "Étage 1 - Sous-sol"
        elif cz.z < 2.9:
            nom = "Étage 2 - RDC"
        elif cz.z < 5.9:
            nom = "Étage 3 - Étage 1"
        elif cz.z < 8.9:
            nom = "Étage 4 - Étage 2 (combles)"
        else:
            nom = "Étage 5 - Toit"
        cible = coll_niveau(nom)
        for c in list(o.users_collection):
            c.objects.unlink(o)
        cible.objects.link(o)
    for o in caches:
        o.hide_set(True)
    # l'ordre alphabétique des collections suit les étages
    for nom in sorted(niveaux):
        sc.collection.children.unlink(niveaux[nom])
        sc.collection.children.link(niveaux[nom])
    print("MAISON_OK cameras=%d etages=%s" % (len(cams), sorted(niveaux)))
    return cams


# ---------------- scène Animations ----------------
def sequence(o, actions, depart=1, pause=15, repeter=1):
    """Joue les actions l'une après l'autre sur l'objet (piste NLA) ; renvoie [(début, action)]."""
    o.animation_data_create()
    o.animation_data.action = None
    piste = o.animation_data.nla_tracks.new()
    t, debuts = depart, []
    for a in actions:
        s = piste.strips.new(a.name, int(t), a)
        if hasattr(s, "action_slot") and a.slots:
            s.action_slot = a.slots[0]
        s.repeat = repeter
        debuts.append((int(t), a))
        t = s.frame_end + pause
    return debuts, t


def charger(chemin, filtre_obj=None):
    with bpy.data.libraries.load(chemin, link=False) as (src, dst):
        noms = [n for n in src.objects if filtre_obj is None or filtre_obj(n)]
        dst.objects = list(noms)   # Blender remplace la liste donnée par les objets chargés
        dst.actions = list(src.actions)
    return dict(zip(noms, dst.objects)), [a for a in dst.actions if a]


def animations(sc_maison):
    sc = bpy.data.scenes.new("Animations")
    sc.render.fps = profils.FPS
    sc.render.engine = sc_maison.render.engine
    sc.world = sc_maison.world
    fin_max = 1
    y = 0.0
    largeur = 8.0
    fichiers = sorted(f for f in os.listdir(os.path.join(ANIM, "sortie")) if f.startswith("anim_") and f.endswith(".blend")
                      and f != "anim_Props_cuisine.blend")   # la cuisine vient de anim_src_ (frigo rempli)
    for f in fichiers:
        objs, acts = charger(os.path.join(ANIM, "sortie", f))
        par_prop = {}
        for a in acts:
            if a.name.count("|") == 2:
                prop, noeud, var = a.name.split("|")
                par_prop.setdefault(prop, {}).setdefault(noeud, []).append(a)
        if not par_prop:
            continue
        coll = bpy.data.collections.new(f[5:-6].replace("src_", ""))
        sc.collection.children.link(coll)
        x, prof = 0.0, 0.0
        for prop in sorted(par_prop):
            racine = objs.get("A_" + prop)
            if not racine:
                continue
            famille = desc(racine)
            for o in famille:
                coll.objects.link(o)
            bpy.context.view_layer.update()
            lo, hi = bbox([o for o in famille if o.type == "MESH"])
            if lo is None:
                continue
            racine.location += V((x - lo.x, y - (lo.y + hi.y) / 2, -lo.z))
            texte(coll, prop.replace("_", " "), V((x + (hi.x - lo.x) / 2, y - (hi.y - lo.y) / 2 - 0.3, 0.02)), 0.12)
            t = 1
            for noeud, liste in sorted(par_prop[prop].items()):
                # le nom du nœud dans le fichier d'origine -> l'objet chargé (renommé s'il existait déjà)
                o = objs.get(noeud)
                if o is None or o not in famille:
                    continue
                _, t2 = sequence(o, sorted(liste, key=lambda a: a.name), t)
                t = t2
            fin_max = max(fin_max, t)
            x += (hi.x - lo.x) + 0.6
            prof = max(prof, hi.y - lo.y)
        texte(coll, coll.name.replace("Props_", "Meubles : "), V((-1.2, y, 0.02)), 0.2)
        y -= prof + 1.2
        largeur = max(largeur, x)
    fin_max = max(fin_max, porte(sc, sc_maison, V((0, y - 1.0, 0))))
    fin_max = max(fin_max, monstre(sc, V((6, y - 1.5, 0))))
    sc.frame_start, sc.frame_end = 1, int(fin_max)
    # sol neutre pour mieux voir
    xmax = largeur + 1
    sol = bpy.data.objects.new("Sol_Presentation", bpy.data.meshes.new("Sol_Presentation"))
    sol.data.from_pydata([(-3, 2, 0), (xmax, 2, 0), (xmax, y - 6, 0), (-3, y - 6, 0)], [], [(0, 1, 2, 3)])
    sc.collection.objects.link(sol)
    soleil = bpy.data.objects.new("Lumiere_Presentation", bpy.data.lights.new("Lumiere_Presentation", "SUN"))
    soleil.data.energy = 3
    soleil.rotation_euler = (math.radians(50), 0, math.radians(30))
    sc.collection.objects.link(soleil)
    cx, cy, larg = (xmax - 3) / 2, (y - 4) / 2, max(xmax + 3, 6 - y)
    cam = camera(sc, sc.collection, "Camera_Animations", (cx, y - 4 - 0.45 * larg, 0.5 * larg), (cx, cy, 0), 30)
    sc.camera = cam
    print("ANIMATIONS_OK fichiers=%d fin=%d" % (len(fichiers), fin_max))
    return sc


def porte(sc, sc_maison, ou):
    """Une porte de la maison (modèle + quincaillerie) qui joue toutes les variantes d'ouverture de Door.cs."""
    coll = bpy.data.collections.new("Porte (variantes de Door.cs)")
    sc.collection.children.link(coll)
    nom = "Porte_Entree_vers_Etage1"
    modele = bpy.data.objects.get("PorteModele_" + nom)
    bat = next((o for o in bpy.data.objects if o.name == modele.get("attacher_nom")), None) if modele else None
    if not bat:
        return 1
    gond = bat.parent.matrix_world.translation.copy()      # la Charnière
    pieces_porte = [modele] + [x for x in bpy.data.objects if x.get("attacher_nom") == bat.name and x is not modele]
    lo, hi = bbox(pieces_porte)
    pivot = bpy.data.objects.new("Charniere_Demo", None)
    coll.objects.link(pivot)
    pivot.location = V((ou.x, ou.y, gond.z - lo.z))         # porte posée sur le sol de présentation
    inv = mathutils.Matrix.Translation(gond).inverted()
    for o in pieces_porte:
        c = o.copy()
        c.animation_data_clear()
        coll.objects.link(c)
        c.parent = pivot
        c.matrix_basis = inv @ o.matrix_world
    acts = []
    for var, (us, _) in profils.tout()["porte"].items():
        a = bpy.data.actions.new(f"Porte|charniere|{var}")
        pivot.animation_data_create()
        pivot.animation_data.action = a
        for i, u in enumerate(us):
            pivot.rotation_euler.z = math.radians(100) * u
            pivot.keyframe_insert("rotation_euler", index=2, frame=i)
        acts.append(a)
    pivot.animation_data.action = None
    debuts, fin = sequence(pivot, acts, 1, 30)
    for t, a in debuts:
        sc.timeline_markers.new("Porte : " + a.name.split("|")[2], frame=t)
    texte(coll, "Porte : " + ", ".join(a.name.split("|")[2] for a in acts), pivot.location + V((0.6, -0.5, 0.02)), 0.1)
    return fin


def monstre(sc, ou):
    """Le monstre et ses déplacements : course normale puis course irrégulière, au sol, au mur, au plafond."""
    chemin = os.path.join(ANIM, "sortie", "Monster_irregulier.blend")
    with bpy.data.libraries.load(chemin, link=False) as (src, dst):
        dst.collections = ["Monster_Game"]
        dst.actions = [a for a in src.actions if a.startswith(("Idle", "Walk", "Run", "Chase"))]
    coll = dst.collections[0]
    coll.name = "Monstre"
    sc.collection.children.link(coll)
    for o in list(coll.all_objects):
        if o.name.startswith("Room_"):
            coll.objects.unlink(o)
    arm = next(o for o in coll.all_objects if o.type == "ARMATURE")
    for o in coll.all_objects:
        if o.parent is None:
            o.location += ou
    acts = {a.name: a for a in dst.actions if a}
    ordre = ["Idle", "Walk_Floor", "Run_Floor", "Run_Floor_Irregulier", "Chase_Floor", "Chase_Floor_Irregulier",
             "Run_Wall_Irregulier", "Chase_Wall_Irregulier", "Run_Ceiling_Irregulier", "Chase_Ceiling_Irregulier"]
    debuts, fin = sequence(arm, [acts[n] for n in ordre if n in acts], 1, 10, repeter=2)
    for t, a in debuts:
        sc.timeline_markers.new("Monstre : " + a.name, frame=t)
    texte(coll, "Monstre (voir les marqueurs de la timeline)", ou + V((0, -1.5, 0.02)), 0.15)
    return fin


def vues(cams):
    """À l'ouverture : scène Maison, vue par la caméra de la première pièce, matériaux affichés."""
    for ecran in bpy.data.screens:
        for zone in ecran.areas:
            if zone.type == "VIEW_3D":
                for esp in zone.spaces:
                    if esp.type == "VIEW_3D":
                        esp.shading.type = "MATERIAL"
                        esp.clip_end = 1000
                        esp.region_3d.view_perspective = "CAMERA"
    for w in bpy.context.window_manager.windows:
        w.scene = bpy.data.scenes["Maison"]
    t = bpy.data.texts.new("LISEZMOI")
    t.write(
        "VOLK - fichier de visite\n\n"
        "Scène « Maison » (menu des scènes en haut à droite) :\n"
        "- Flèches gauche / droite (ou Haut / Bas pour sauter de marqueur en marqueur) : pièce suivante. Une caméra par pièce.\n"
        "- Pavé numérique 0 : regarder par la caméra ; molette / Maj+molette pour bouger hors caméra.\n"
        "- Collections « Étage ... » : décocher l'œil des étages du dessus pour voir l'intérieur d'en haut\n"
        "  (caméra « Maquette »).\n"
        "- Affichage Matériaux : éclairage neutre pour bien voir. Mode Rendu : ambiance de nuit du jeu (très sombre).\n\n"
        "Scène « Animations » : Espace = lecture. Chaque meuble joue toutes ses variantes à la suite\n"
        "(portes, tiroirs, couvercles, frigo...), une porte joue les variantes de Door.cs, le monstre ses courses.\n"
        "Les marqueurs de la timeline nomment les variantes de la porte et du monstre.\n")


if __name__ == "__main__":
    cams = maison()
    sc_anim = animations(bpy.data.scenes["Maison"])
    vues(cams)
    # chemins relatifs : le fichier s'ouvre avec ses textures sur n'importe quel PC qui clone le dépôt
    bpy.ops.file.make_paths_relative()
    bpy.ops.wm.save_as_mainfile(filepath=SORTIE, compress=True, copy=True, relative_remap=True)
    print("VISITE_OK", SORTIE)
