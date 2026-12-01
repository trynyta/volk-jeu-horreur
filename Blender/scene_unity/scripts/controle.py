"""Images de contrôle.
blender -b maison_refonte.blend --python controle.py -- <mode> <sortie_prefixe> [vues]
mode : plan (workbench, vue de dessus + 3/4) | rendu (Cycles, vues joueur)
"""
import bpy, math, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from commun import *

args = sys.argv[sys.argv.index("--") + 1:]
mode, prefixe = args[0], os.path.join(SCENE_DIR, "controle", args[1])
filtre = args[2].split(",") if len(args) > 2 else None
sc = bpy.context.scene

# Vues joueur (hauteur des yeux 1.65 m) : nom -> (position, cible)
VUES = {
    "facade":         ((7.5, 20.5, 1.7), (-1.0, 7.0, 3.6)),
    "jardin_avant":   ((-3.0, 20.0, 1.7), (-14.0, 12.0, 1.0)),
    "jardin_arriere": ((0.0, -9.5, 1.7), (-8.0, -20.0, 1.0)),
    "abri":           ((12.0, -12.0, 1.7), (19.5, -19.5, 1.2)),
    "cimetiere":      ((-12.0, -4.0, 1.7), (-19.0, 1.0, 0.8)),
    "entree":         ((0.5, 6.0, 1.65), (0.5, 0.0, 1.4)),
    "salon":          ((3.5, 0.5, 1.65), (8.5, 5.5, 1.0)),
    "cuisine":        ((-3.5, 0.5, 1.65), (-9.0, 6.0, 1.0)),
    "salle_manger":   ((-1.0, -1.8, 1.65), (8.0, -6.0, 1.0)),
    "cellier":        ((-4.5, -1.8, 1.65), (-9.5, -6.0, 0.8)),
    "chambre1":       ((3.5, 0.5, 4.65), (8.5, 5.5, 3.8)),
    "sdb":            ((-2.5, -1.5, 4.65), (1.0, -6.5, 3.6)),
    "enfant":         ((-3.4, -5.6, 7.65), (-8.5, 3.5, 6.8)),
    "grenier":        ((3.4, -5.6, 7.65), (8.5, 3.5, 6.8)),
    "cave":           ((0.0, -3.0, -1.35), (-8.0, 3.0, -2.2)),
    "chaufferie":     ((2.5, -3.0, -1.35), (9.0, 3.0, -2.2)),
    "porte_entree":   ((1.3, 9.4, 1.5), (-0.1, 7.0, 1.15)),
    "porte_salon":    ((1.1, 3.6, 1.55), (2.5, 2.9, 1.0)),
    "entree_sol":     ((0.5, 6.4, 1.6), (0.3, 2.5, 0.0)),
    "herbe_pres":     ((-6.5, 11.0, 1.1), (-7.5, 14.5, 0.1)),
    "facade_loin":    ((-4.0, 22.5, 2.0), (0.5, 0.0, 4.0)),
}


def camera(nom, loc, cible, lens=24, ortho=None):
    cam = bpy.data.objects.get(nom) or bpy.data.objects.new(nom, bpy.data.cameras.new(nom))
    if cam.name not in sc.collection.objects:
        sc.collection.objects.link(cam)
    cam.location = V(loc)
    cam.rotation_euler = (V(cible) - V(loc)).to_track_quat("-Z", "Y").to_euler()
    cam.data.lens = lens
    cam.data.clip_start, cam.data.clip_end = 0.05, 500
    if ortho:
        cam.data.type = "ORTHO"
        cam.data.ortho_scale = ortho
    sc.camera = cam
    return cam


def rendre(chemin):
    sc.render.filepath = chemin
    bpy.ops.render.render(write_still=True)
    print("IMAGE", chemin)


# Les caméras et le HUD importés depuis Unity ne doivent pas gêner
for o in bpy.data.objects:
    if o.get("unity_path", "").startswith("Joueur"):
        o.hide_render = True

if os.environ.get("PORTES"):   # une vue face à chaque porte modélisée, du côté le plus dégagé
    dg = bpy.context.evaluated_depsgraph_get()
    for o in bpy.data.objects:
        if not o.name.startswith("PorteModele_"):
            continue
        lo, hi = bbox([o])
        c = (lo + hi) / 2
        n = V((0, 1, 0)) if hi.x - lo.x > hi.y - lo.y else V((1, 0, 0))
        def libre(sg):
            hit, loc, *_ = sc.ray_cast(dg, c + n * sg * 0.1, n * sg, distance=2.2)
            return (loc - c).length if hit else 2.2
        sg = 1 if libre(1) >= libre(-1) else -1
        recul = min(libre(sg) - 0.15, 1.9)
        VUES["porte_" + o.name[12:]] = (tuple(c + n * sg * recul + V((0, 0, 1.6 - c.z + lo.z))),
                                        tuple(c + V((0, 0, 1.05 - c.z + lo.z))))

if mode in ("plan", "vues"):   # la brume et les lampes de contrôle ne s'affichent qu'en rendu Cycles
    for o in bpy.data.objects:
        if o.get("controle_seulement"):
            o.hide_render = True

if mode == "plan":
    sc.render.engine = "BLENDER_WORKBENCH"
    sc.display.shading.light = "STUDIO"
    sc.display.shading.color_type = "TEXTURE"
    sc.render.resolution_x, sc.render.resolution_y = 1400, 1400
    camera("CamPlan", (0, 0, 120), (0, 0, 0), ortho=56)
    rendre(prefixe + "_plan.png")
    sc.render.resolution_x, sc.render.resolution_y = 1600, 900
    camera("Cam34", (32, 38, 30), (0, 0, 0), lens=30)
    rendre(prefixe + "_34.png")
elif mode == "vues":
    sc.render.engine = "BLENDER_WORKBENCH"
    sc.display.shading.light = "FLAT"
    sc.display.shading.color_type = "TEXTURE"
    sc.render.resolution_x, sc.render.resolution_y = 960, 540
    for nom, (loc, cible) in VUES.items():
        if filtre and nom not in filtre:
            continue
        camera("CamVue", loc, cible, lens=20)
        rendre(prefixe + "_" + nom + ".png")
else:
    sc.render.engine = "CYCLES"
    prefs = bpy.context.preferences.addons["cycles"].preferences
    for t in ("OPTIX", "CUDA"):
        try:
            prefs.compute_device_type = t
            prefs.get_devices()
            for d in prefs.devices:
                d.use = True
            sc.cycles.device = "GPU"
            break
        except Exception:
            pass
    sc.cycles.samples = int(os.environ.get("SAMPLES", "96"))
    sc.cycles.use_denoising = True
    sc.view_settings.view_transform = "AgX"
    sc.view_settings.look = os.environ.get("LOOK", "AgX - Medium High Contrast")
    sc.render.resolution_x, sc.render.resolution_y = int(os.environ.get("RX", 1280)), int(os.environ.get("RY", 720))
    sc.cycles.volume_step_rate = 4.0
    sc.view_settings.exposure = float(os.environ.get("EXPO", 0.6))
    sc.cycles.max_bounces = 6
    # lampe torche portée par le joueur
    torche = bpy.data.objects.get("Torche") or bpy.data.objects.new("Torche", bpy.data.lights.new("Torche", "SPOT"))
    if torche.name not in sc.collection.objects:
        sc.collection.objects.link(torche)
    torche.data.energy = float(os.environ.get("TORCHE", 250))
    torche.data.spot_size = math.radians(48)
    torche.data.spot_blend = 0.45
    torche.data.color = (1.0, 0.93, 0.8)
    torche.data.shadow_soft_size = 0.02
    # vignettage (bords sombres comme dans les jeux de référence)
    sc.use_nodes = True
    nt = sc.node_tree if hasattr(sc, "node_tree") and sc.node_tree else None
    for nom, (loc, cible) in VUES.items():
        if filtre and nom not in filtre:
            continue
        cam = camera("CamVue", loc, cible, lens=22)
        torche.location = cam.location + (cam.matrix_world.to_3x3() @ V((0.18, -0.25, 0)))
        torche.rotation_euler = cam.rotation_euler
        rendre(prefixe + "_" + nom + ".png")
