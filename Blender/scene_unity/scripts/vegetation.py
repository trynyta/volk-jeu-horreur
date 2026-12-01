"""Phase végétation : arbres, forêt autour, clôtures, séparation avant / arrière, sous-bois.
Utilise ../bibliotheque.blend (construit par bibliotheque.py).
"""
import math, random
import bmesh
from commun import *
import jardin
import materiaux

N = jardin.NOUVEAU          # 23.09 : limite du jardin
SEP_Y = jardin.SEP_Y        # séparation avant / arrière
MUR_X, MUR_Y = 10.15, 7.15  # murs extérieurs de la maison
rnd = random.Random(42)


# ---------------------------------------------------------------- modèles
def charger_bibliotheque():
    chemin = os.path.join(SCENE_DIR, "bibliotheque.blend")
    with bpy.data.libraries.load(chemin, link=False) as (src, dst):
        dst.objects = list(src.objects)
    modeles = collection("Modeles_Sources")
    modeles.hide_render = True
    modeles.hide_viewport = True
    bib = {}
    for o in dst.objects:
        if o is None or o.type != "MESH":
            continue
        modeles.objects.link(o)
        o["modele_source"] = True
        bib[o.name] = o
    return bib


def famille(bib, prefixe):
    return [o for n, o in sorted(bib.items()) if n.startswith(prefixe)]


def collision_de(nom):
    if nom.startswith(("I_", "P_Arbre_Mort")):
        return "tronc"
    if nom.startswith(("P_Cloture", "P_Grillage", "P_Haie", "P_Portail", "P_Tombe")):
        return "boite"
    if nom.startswith(("V_rock", "V_tree_stump", "V_root", "P_Rochers", "P_Souche")):
        return "sol"   # tas de débris : une boîte englobante ferait un mur invisible autour du tas
    return "aucune"


def instance(modele, parent, loc, rz=0.0, ech=1.0, tilt=0.0, nom=None):
    o = bpy.data.objects.new(nom or modele.name[2:], modele.data)   # maillage partagé
    o["collision"] = collision_de(modele.name)
    parent.users_collection[0].objects.link(o)
    o.parent = parent
    o.location = V(loc)
    o.rotation_euler = (rnd.uniform(-tilt, tilt), rnd.uniform(-tilt, tilt), rz)
    o.scale = (ech, ech, ech)
    return o


# ---------------------------------------------------------------- zones interdites
class Libre:
    def __init__(self):
        self.rects = []    # (x0, y0, x1, y1)
        self.cercles = []  # (x, y, r)

    def rect(self, lo, hi, marge=0.0):
        self.rects.append((lo.x - marge, lo.y - marge, hi.x + marge, hi.y + marge))

    def ok(self, x, y, r=0.0):
        for x0, y0, x1, y1 in self.rects:
            if x0 - r < x < x1 + r and y0 - r < y < y1 + r:
                return False
        for cx, cy, cr in self.cercles:
            if (x - cx) ** 2 + (y - cy) ** 2 < (cr + r) ** 2:
                return False
        return True


def zones_interdites():
    L = Libre()
    L.rect(V((-MUR_X, -MUR_Y, 0)), V((MUR_X, MUR_Y, 0)), 0.6)        # maison
    L.rect(V((-1.0, MUR_Y, 0)), V((1.0, N + 1, 0)), 0.5)               # allée
    for g in ("Decor", "Portails"):
        for o in obj(g).children:
            lo, hi = bbox(desc(o))
            if lo:
                L.rect(lo, hi, 0.8)
    lo, hi = bbox(desc(obj("Abri")))
    L.rect(lo, hi, 1.5)
    for p in obj("PointsApparition").children:                         # points d'apparition du jardin
        t = p.matrix_world.translation
        L.cercles.append((t.x, t.y, 0.9))
    # portes donnant sur l'extérieur
    for zn in ("Zone_Entree", "Zone_Salon", "Zone_Cuisine", "Zone_SalleAManger", "Zone_SousSol"):
        for g in obj(zn).children:
            if nom_unity(g) == "Portes":
                lo, hi = bbox(desc(g))
                if lo:
                    c = (lo + hi) / 2
                    if abs(c.x) > MUR_X - 0.6 or abs(c.y) > MUR_Y - 0.6:
                        L.cercles.append((c.x, c.y, 2.2))
    return L


# ---------------------------------------------------------------- éléments
def sol_foret(parent):
    R = 46.0
    for nom, (x0, x1, y0, y1) in {"Foret_Avant": (-R, R, N, R), "Foret_Arriere": (-R, R, -R, -N),
                                   "Foret_Est": (-R, -N, -N, N), "Foret_Ouest": (N, R, -N, N)}.items():
        o = jardin.sol(nom, x0, x1, y0, y1, parent, pas=6.0)
        o.data.materials.append(materiaux.materiau("sol_foret"))
        uv_monde(o, materiaux.BIB["sol_foret"][2])


def ligne(modeles, parent, a, b, longueur, trous=(), rot_extra=0.0, tilt=0.03, nom="Cloture"):
    """Pose des segments de longueur fixe de a vers b, en sautant les trous [(t0, t1)] (en mètres depuis a)."""
    d = (b - a)
    L = d.length
    u = d.normalized()
    rz = math.atan2(u.y, u.x) + rot_extra
    t = 0.0
    k = 0
    while t + longueur * 0.5 < L:
        milieu = t + longueur / 2
        if not any(t0 - longueur / 2 < milieu < t1 + longueur / 2 for t0, t1 in trous):
            p = a + u * milieu
            m = modeles[k % len(modeles)]
            instance(m, parent, (p.x, p.y, -0.03), rz + rnd.uniform(-0.02, 0.02), 1.0, tilt, nom=f"{nom}_{k:02d}")
        t += longueur
        k += 1


def clotures(bib, parent):
    bois, grill = famille(bib, "P_Cloture_Bois"), famille(bib, "P_Grillage")
    B = N - 0.15
    # trous laissés aux portails existants (mesurés après la phase jardin)
    trous = {"avant": [], "arriere": [], "est": [], "ouest": []}
    for o in obj("Portails").children:
        lo, hi = bbox(desc(o))
        if not lo:
            continue
        c = (lo + hi) / 2
        if c.y > N - 2:
            trous["avant"].append((lo.x + B - 0.3, hi.x + B + 0.3))
        elif c.y < -N + 2:
            trous["arriere"].append((lo.x + B - 0.3, hi.x + B + 0.3))
        elif c.x < -N + 2:
            trous["est"].append((lo.y + B - 0.3, hi.y + B + 0.3))
        elif c.x > N - 2:
            trous["ouest"].append((lo.y + B - 0.3, hi.y + B + 0.3))
    ligne(bois, parent, V((-B, B, 0)), V((B, B, 0)), 3.2, trous["avant"], nom="Cloture_Avant")
    ligne(grill, parent, V((-B, -B, 0)), V((B, -B, 0)), 3.1, trous["arriere"], nom="Grillage_Arriere")
    ligne(grill, parent, V((-B, -B, 0)), V((-B, B, 0)), 3.1, trous["est"], nom="Grillage_Est")
    ligne(grill, parent, V((B, -B, 0)), V((B, B, 0)), 3.1, trous["ouest"], nom="Grillage_Ouest")


def separation(bib, parent):
    """Haie + portail ouvert de chaque côté de la maison, à y = SEP_Y : avant / arrière."""
    haie = famille(bib, "P_Haie")
    portail = famille(bib, "P_Portail")[0]
    for cote in (-1, 1):
        x0, x1 = cote * (MUR_X + 0.05), cote * (N - 0.2)
        a, b = V((x0, SEP_Y, 0)), V((x1, SEP_Y, 0))
        L = (b - a).length
        ouverture = (5.0, 6.8)                       # passage de 1,8 m à ~5 m du mur
        ligne(haie, parent, a, b, 3.1, [ouverture], tilt=0.0, nom=f"Haie_Separation_{'E' if cote < 0 else 'O'}")
        # portail ouvert, battant le long de la haie côté arrière
        gond = a + (b - a).normalized() * ouverture[0]
        p = instance(portail, parent, (gond.x, gond.y - 0.25, 0), 0.0, 0.85, 0.0, nom=f"Portail_Separation_{'E' if cote < 0 else 'O'}")
        p.rotation_euler.z = math.atan2((b - a).y, (b - a).x) - math.radians(78) * cote


def arbres_jardin(bib, parent, L):
    morts = famille(bib, "P_Arbre_Mort")
    jeunes = famille(bib, "I_fir_sapling")
    places = []
    for o in list(obj("Arbres").children):
        noms = {nom_unity(c) for c in o.children}
        if {"Tronc", "Feuillage"} & noms:
            c = o.matrix_world.translation.copy()
            supprimer(desc(o))
            places.append(c)
    n = 0
    for c in places:
        if not L.ok(c.x, c.y, 1.6) or abs(c.x) > N - 1 or abs(c.y) > N - 1:
            continue
        if rnd.random() < 0.62:
            instance(rnd.choice(morts), parent, (c.x, c.y, -0.05), rnd.uniform(0, 6.28), rnd.uniform(0.9, 1.35), 0.06, nom=f"Arbre_Mort_{n:02d}")
        else:
            instance(rnd.choice(jeunes), parent, (c.x, c.y, 0), rnd.uniform(0, 6.28), rnd.uniform(0.45, 0.7), 0.0, nom=f"Sapin_Jeune_{n:02d}")
        L.cercles.append((c.x, c.y, 1.2))
        n += 1
    return n


def buissons(bib, parent, L):
    """Les bouts de haie du blockout éparpillés deviennent de vrais buissons (Poly Haven)."""
    f = famille(bib, "V_shrub_02")
    g = obj("Buissons")
    if not g or not f:
        return
    for k, o in enumerate(list(g.children)):
        c = o.matrix_world.translation.copy()
        supprimer(desc(o))
        if abs(c.x) < N - 0.8 and abs(c.y) < N - 0.8 and L.ok(c.x, c.y, 0.6):
            instance(rnd.choice(f), parent, (c.x, c.y, -0.03), rnd.uniform(0, 6.28), rnd.uniform(0.8, 1.2), 0.05, nom=f"Buisson_{k:02d}")


def foret(bib, parent):
    grands = famille(bib, "I_fir_tree_01") + famille(bib, "I_pine_tree_01")
    morts = famille(bib, "P_Arbre_Mort")
    pts = []
    for _ in range(4000):
        x, y = rnd.uniform(-40, 40), rnd.uniform(-40, 40)
        if max(abs(x), abs(y)) < N + 1.2:
            continue
        if any((x - a) ** 2 + (y - b) ** 2 < 3.3 ** 2 for a, b in pts):
            continue
        pts.append((x, y))
    for i, (x, y) in enumerate(pts):
        if rnd.random() < 0.85:
            instance(rnd.choice(grands), parent, (x, y, 0), rnd.uniform(0, 6.28), rnd.uniform(0.55, 0.95), 0.0, nom=f"Foret_Sapin_{i:03d}")
        else:
            instance(rnd.choice(morts), parent, (x, y, -0.05), rnd.uniform(0, 6.28), rnd.uniform(1.1, 1.6), 0.05, nom=f"Foret_Mort_{i:03d}")
    return len(pts)


def sous_bois(bib, parent, L):
    # (préfixe, poids, échelle min, échelle max) : les plantes Poly Haven sont petites, on les fait pousser
    # l'herbe est désormais modélisée (herbe.py) : ici seulement orties, mauvaises herbes, fougères, buissons
    poids = [("V_nettle_plant", 12, 2.6, 4.0),
             ("V_weed_plant_02", 12, 2.6, 3.8), ("V_fern_02", 10, 1.1, 1.7), ("V_shrub_02", 6, 0.7, 1.1)]
    tirage = []
    for pref, w, e0, e1 in poids:
        f = [o for o in famille(bib, pref)
             if sum(len(p.vertices) - 2 for p in o.data.polygons) > 250 and bbox([o])[1].z - bbox([o])[0].z > 0.08]
        if f:
            tirage += [(f, e0, e1)] * w
    # touffes : centres le long des clôtures, des murs, puis un peu partout
    centres = []
    for _ in range(70):
        cote = rnd.choice(("cloture", "mur", "libre"))
        if cote == "cloture":
            t = rnd.uniform(-N + 1, N - 1)
            x, y = rnd.choice(((t, N - 1.2), (t, -N + 1.2), (N - 1.2, t), (-N + 1.2, t)))
        elif cote == "mur":
            t = rnd.uniform(-1, 1)
            x, y = rnd.choice(((t * MUR_X, MUR_Y + 1.0), (t * MUR_X, -MUR_Y - 1.0), (MUR_X + 1.0, t * MUR_Y), (-MUR_X - 1.0, t * MUR_Y)))
        else:
            x, y = rnd.uniform(-N + 1, N - 1), rnd.uniform(-N + 1, N - 1)
        centres.append((x, y))
    n = 0
    for cx, cy in centres:
        for _ in range(rnd.randint(3, 7)):
            x, y = cx + rnd.gauss(0, 1.1), cy + rnd.gauss(0, 1.1)
            if abs(x) > N - 0.4 or abs(y) > N - 0.4 or not L.ok(x, y, 0.3):
                continue
            f, e0, e1 = rnd.choice(tirage)
            instance(rnd.choice(f), parent, (x, y, -0.02), rnd.uniform(0, 6.28), rnd.uniform(e0, e1), 0.08, nom=f"Plante_{n:03d}")
            n += 1
    # lisière de la forêt, juste derrière la clôture
    for _ in range(160):
        t = rnd.uniform(-N, N)
        e = rnd.uniform(0.4, 4.0)
        x, y = rnd.choice(((t, N + e), (t, -N - e), (N + e, t), (-N - e, t)))
        f, e0, e1 = rnd.choice(tirage)
        instance(rnd.choice(f), parent, (x, y, -0.02), rnd.uniform(0, 6.28), rnd.uniform(e0, e1) * 1.2, 0.08, nom=f"Plante_{n:03d}")
        n += 1
    return n


def debris(bib, parent, L):
    choix = (famille(bib, "V_tree_stump") + famille(bib, "V_rock_moss") + famille(bib, "V_root_cluster")
             + famille(bib, "V_dead_tree_trunk") + famille(bib, "V_dry_branches") + famille(bib, "P_Souche"))
    n = 0
    for _ in range(400):
        if n >= 34:
            break
        x, y = rnd.uniform(-N + 1.5, N - 1.5), rnd.uniform(-N + 1.5, N - 1.5)
        if not L.ok(x, y, 1.0):
            continue
        instance(rnd.choice(choix), parent, (x, y, -0.04), rnd.uniform(0, 6.28), rnd.uniform(0.7, 1.1), 0.04, nom=f"Debris_{n:02d}")
        L.cercles.append((x, y, 0.8))
        n += 1
    for i in range(26):    # aussi dans la forêt
        t = rnd.uniform(-N - 8, N + 8)
        e = rnd.uniform(1.5, 12)
        x, y = rnd.choice(((t, N + e), (t, -N - e), (N + e, t), (-N - e, t)))
        instance(rnd.choice(choix), parent, (x, y, -0.04), rnd.uniform(0, 6.28), rnd.uniform(0.8, 1.3), 0.04, nom=f"Debris_Foret_{i:02d}")
    return n


def run():
    bib = charger_bibliotheque()
    env = obj("Environnement")
    racine = empty("Vegetation_Refonte", env)
    groupes = {k: empty(k, racine) for k in ("Clotures", "Separation", "Arbres_Jardin", "Foret", "Sous_Bois", "Debris", "Sol_Foret")}
    L = zones_interdites()
    sol_foret(groupes["Sol_Foret"])
    clotures(bib, groupes["Clotures"])
    separation(bib, groupes["Separation"])
    na = arbres_jardin(bib, groupes["Arbres_Jardin"], L)
    buissons(bib, groupes["Sous_Bois"], L)
    nf = foret(bib, groupes["Foret"])
    nd = debris(bib, groupes["Debris"], L)
    ns = sous_bois(bib, groupes["Sous_Bois"], L)
    print("VEGETATION_OK arbres_jardin=%d foret=%d debris=%d plantes=%d" % (na, nf, nd, ns))
