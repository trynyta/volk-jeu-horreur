"""Phase habillage : les pièces se remplissent comme dans les jeux d'horreur (meubles adossés, cadres, débris, toiles).
Utilise ../props.blend (bibliotheque_props.py) et le plan des pièces (pieces.py).
Chaque objet ajouté porte « collision » = "boite" (meuble) ou "aucune" (débris, déco murale) pour l'import Unity.
"""
import math, random
import bmesh
import numpy as np
from commun import *
import pieces
import materiaux

rnd = random.Random(1979)
PAS = pieces.PAS
HAUT_PLAFOND = 2.8

# (prop, mode, nombre)   modes : mur, coin, centre, sol, mural:<hauteur>, plafond
CATALOGUE = {
    "salon": [("Bibliotheque", "mur", 1), ("Horloge_Comtoise", "mur", 1), ("Fauteuil_Bascule", "mur", 1),
              ("Lampadaire", "coin", 1), ("Gramophone", "mur", 1), ("Plante_Morte", "coin", 1), ("Cage_Oiseau", "coin", 1),
              ("Table_Basse", "centre", 1), ("Radio", "mur", 1),
              ("Tableau_Cerf", "mural:1.6", 1), ("Tableau_Femme", "mural:1.6", 1), ("Horloge_Coucou", "mural:1.5", 1),
              ("Trophee_Cerf", "mural:1.9", 1), ("Coin_Icones", "mural:1.7", 1), ("Fusil_Mural", "mural:1.8", 1),
              ("Pile_Livres", "sol", 2), ("Journaux", "sol", 1), ("Bouteilles_Vides", "sol", 1), ("Gravats", "sol", 1)],
    "salle_manger": [("Vaisselier", "mur", 1), ("Enfilade", "mur", 1), ("Chaise_Renversee", "sol", 2), ("Chaise_Cassee", "mur", 1),
                     ("Samovar", "mur", 1), ("Horloge_Murale", "mural:1.8", 1), ("Tableau_Foret", "mural:1.6", 1),
                     ("Peau_Loup", "mural:1.4", 1), ("Pile_Assiettes", "sol", 1), ("Theiere_Tasses", "sol", 1),
                     ("Couverts", "sol", 2), ("Gravats", "sol", 1), ("Journaux", "sol", 1)],
    "cuisine": [("Etagere_Cuisine", "mur", 1), ("Poubelle", "mur", 1), ("Tabouret", "sol", 2), ("Bocaux", "mur", 1),
                ("Marmite", "sol", 1), ("Placard_Mural_Vitre", "mural:1.7", 1), ("Placard_Mural", "mural:1.7", 1),
                ("Tresses_Ail_Oignons", "mural:1.6", 1), ("Calendrier", "mural:1.5", 1), ("Horloge_Murale", "mural:1.9", 1),
                ("Hachoir_Viande", "sol", 1), ("Bouteilles_Vides", "sol", 2), ("Gravats", "sol", 1), ("Rat_Mort", "sol", 1)],
    "entree": [("Banc_Entree", "mur", 1), ("Portemanteau", "coin", 1), ("Parapluie", "coin", 1), ("Valenki", "sol", 1),
               ("Telephone_Cadran", "mur", 1), ("Tableau_Foret", "mural:1.6", 1), ("Journaux", "sol", 1), ("Gravats", "sol", 1)],
    "palier": [("Malle", "mur", 1), ("Fauteuil_Roulant", "coin", 1), ("Tableau_Femme", "mural:1.6", 1),
               ("Mur_Photos", "mur", 1), ("Journaux", "sol", 1), ("Gravats", "sol", 1)],
    "couloir": [("Gravats", "sol", 1)],
    "chambre1": [("Coiffeuse", "mur", 1), ("Commode", "mur", 1), ("Table_Chevet", "mur", 1), ("Lampe_Chevet", "sol", 1),
                 ("Machine_Coudre", "mur", 1), ("Valise", "sol", 1), ("Coin_Icones", "mural:1.7", 1),
                 ("Tableau_Femme", "mural:1.6", 1), ("Lettres_Carnet", "sol", 1), ("Gravats", "sol", 1), ("Bouteilles_Vides", "sol", 1)],
    "chambre2": [("Commode_Peinte", "mur", 1), ("Table_Chevet", "mur", 1), ("Fer_Repasser", "coin", 1), ("Valise", "sol", 1),
                 ("Ventilateur", "sol", 1), ("Tableau_Cerf", "mural:1.6", 1), ("Horloge_Murale", "mural:1.8", 1),
                 ("Journaux", "sol", 1), ("Gravats", "sol", 1)],
    "chambre3": [("Commode", "mur", 1), ("Machine_Coudre", "mur", 1), ("Mannequin_Couture", "coin", 1), ("Valise", "sol", 2),
                 ("Chaise_Renversee", "sol", 1), ("Tableau_Foret", "mural:1.6", 1), ("Gravats", "sol", 1)],
    "enfant": [("Berceau", "mur", 1), ("Cheval_Bascule", "sol", 1), ("Bureau_Ecolier", "mur", 1), ("Jouets_Sol", "sol", 1),
               ("Peluche_Loup", "sol", 1), ("Poupee", "sol", 2), ("Boite_Musique", "sol", 1), ("Matriochkas", "mur", 1),
               ("Dessins_Mur", "mural:1.3", 2), ("Gravats", "sol", 1)],
    "sdb": [("Chauffe_Eau", "mur", 1), ("Seau_Serpilliere", "coin", 1), ("Broc_Cuvette", "sol", 1),
            ("Armoire_Pharmacie", "mural:1.6", 1), ("Bassine", "sol", 1), ("Rat_Mort", "sol", 1)],
    "debarras": [("Cartons", "mur", 1), ("Caisse_Bois", "mur", 2), ("Escabeau", "mur", 1), ("Valise", "sol", 1),
                 ("Chaises_Empilees", "coin", 1), ("Gravats", "sol", 1)],
    "placard": [("Cartons", "mur", 1), ("Caisse_Bois", "sol", 1), ("Valise", "sol", 1)],
    "grenier": [("Meuble_Drape", "mur", 2), ("Fauteuil_Drape", "mur", 1), ("Landau", "sol", 1), ("Mannequin_Couture", "coin", 1),
                ("Luge_Skis", "mur", 1), ("Malle", "mur", 1), ("Cartons", "mur", 2), ("Caisse_Bois", "sol", 2),
                ("Chaises_Empilees", "coin", 1), ("Cage_Oiseau", "sol", 1), ("Accordeon", "sol", 1), ("Valise", "sol", 2)],
    "cellier": [("Etagere_Metal", "mur", 1), ("Sac_Pommes_Terre", "coin", 2), ("Tonneau", "coin", 1), ("Bocal_Formol", "mur", 1),
                ("Bidon_Essence", "sol", 1), ("Gravats", "sol", 1)],
    "cave": [("Etabli", "mur", 1), ("Etagere_Metal", "mur", 2), ("Tonneau", "coin", 2), ("Cage_Animal", "mur", 1),
             ("Cercueil", "sol", 1), ("Billot_Boucher", "sol", 1), ("Chaines_Mur", "mural:1.5", 2), ("Machine_Laver", "mur", 1),
             ("Outils_Appuyes", "mur", 1), ("Bocal_Formol", "sol", 2), ("Crane_Loup", "sol", 1), ("Bidon_Essence", "sol", 1),
             ("Griffures_Mur", "mural:1.1", 1), ("Gravats", "sol", 2), ("Rat_Mort", "sol", 1)],
    "chaufferie": [("Tas_Charbon", "coin", 1), ("Etagere_Metal", "mur", 1), ("Bidon_Essence", "sol", 2), ("Outils_Appuyes", "mur", 1),
                   ("Boite_Fusibles", "mural:1.5", 1), ("Gravats", "sol", 1)],
}
SANS_COLLISION = {"Gravats", "Journaux", "Couverts", "Pile_Assiettes", "Theiere_Tasses", "Lettres_Carnet", "Rat_Mort",
                  "Bouteilles_Vides", "Pile_Livres", "Toile_Araignee", "Papier_Peint_Lambeaux", "Jouets_Sol", "Boite_Musique",
                  "Poupee", "Peluche_Loup", "Crane_Loup", "Valenki", "Marmite", "Hachoir_Viande", "Broc_Cuvette", "Bassine"}
MUR_PAPIER = {"entree", "salon", "salle_manger", "palier", "chambre1", "chambre2"}
PLINTHES = {"entree", "salon", "salle_manger", "palier", "chambre1", "chambre2", "chambre3", "enfant", "debarras", "couloir"}


UNIQUES = {'Bouteilles_Vides', 'Gravats', 'Placard_Mural_Vitre', 'Cheval_Bascule', 'Chauffe_Eau', 'Horloge_Comtoise', 'Tas_Charbon', 'Telephone_Cadran', 'Bureau_Ecolier', 'Samovar', 'Horloge_Coucou', 'Piano', 'Fauteuil_Roulant', 'Enfilade', 'Griffures_Mur', 'Gramophone', 'Banc_Entree', 'Portemanteau', 'Lampadaire', 'Coin_Icones', 'Etagere_Cuisine', 'Machine_Laver', 'Peau_Loup', 'Boite_Fusibles', 'Armoire_Pharmacie', 'Etabli', 'Table_Basse', 'Trophee_Cerf', 'Berceau', 'Cercueil', 'Fusil_Mural', 'Vaisselier', 'Horloge_Murale', 'Placard_Mural', 'Mur_Photos', 'Calendrier', 'Landau', 'Coiffeuse'}
EXTRA = {  # ajouts pour atteindre la densité des jeux de référence (pièces du blockout très grandes)
    "salon": [("Fauteuil", "mur", 1), ("Canape_Velours", "mur", 1), ("Tapis_Mural", "mural:1.5", 1), ("Hibou_Empaille", "mur", 1),
              ("Chaise_Renversee", "sol", 1), ("Matriochkas", "mur", 1), ("Cartons", "mur", 1), ("Valise", "sol", 1)],
    "salle_manger": [("Table_Cuisine", "centre", 1), ("Chaise", "mur", 3), ("Cartons", "mur", 1), ("Caisse_Bois", "sol", 1),
                     ("Bouteilles_Vides", "sol", 2), ("Plante_Morte", "coin", 1)],
    "cuisine": [("Table_Cuisine", "centre", 1), ("Chaise_Renversee", "sol", 1), ("Caisse_Bois", "sol", 1), ("Sacs_Jute", "coin", 1),
                ("Pile_Assiettes", "sol", 1), ("Samovar", "mur", 1)],
    "chambre1": [("Armoire_Une_Porte", "mur", 1), ("Chaise", "mur", 1), ("Fauteuil_Floral", "coin", 1), ("Cartons", "mur", 1),
                 ("Horloge_Murale", "mural:1.8", 1), ("Pile_Livres", "sol", 1)],
    "chambre2": [("Armoire_Sculptee", "mur", 1), ("Chaise_Cassee", "mur", 1), ("Malle", "mur", 1), ("Lampe_Chevet", "sol", 1),
                 ("Tableau_Foret", "mural:1.6", 1), ("Pile_Livres", "sol", 1), ("Bouteilles_Vides", "sol", 1)],
    "chambre3": [("Armoire_Une_Porte", "mur", 1), ("Lit_Metal", "mur", 1), ("Cartons", "mur", 2), ("Caisse_Bois", "sol", 1)],
    "enfant": [("Lit_Enfant", "mur", 1), ("Commode_Peinte", "mur", 1), ("Chaise", "mur", 1), ("Landau", "coin", 1),
               ("Cartons", "mur", 1), ("Boite_Musique", "sol", 1), ("Tableau_Femme", "mural:1.6", 1)],
    "grenier": [("Valise", "sol", 2), ("Cartons", "mur", 2), ("Caisse_Bois", "sol", 2), ("Fauteuil_Roulant", "coin", 1),
                ("Cage_Oiseau", "sol", 1), ("Lampe_Petrole", "sol", 1)],
    "cave": [("Etagere_Metal", "mur", 2), ("Caisse_Bois", "sol", 3), ("Sac_Pommes_Terre", "coin", 2), ("Tonneau", "coin", 2),
             ("Escabeau", "mur", 1), ("Lampe_Petrole", "sol", 1)],
    "chaufferie": [("Caisse_Bois", "sol", 2), ("Tonneau", "coin", 2), ("Escabeau", "mur", 1), ("Etabli", "mur", 1)],
    "entree": [("Chaise", "mur", 1), ("Commode_Peinte", "mur", 1), ("Miroir_Mural", "mural:1.55", 1)],
    "palier": [("Cartons", "mur", 1), ("Chaise_Cassee", "mur", 1), ("Commode", "mur", 1), ("Tableau_Cerf", "mural:1.6", 1)],
    "debarras": [("Cartons", "mur", 2), ("Valise", "sol", 2), ("Meuble_Drape", "mur", 1), ("Lampe_Petrole", "sol", 1)],
    "sdb": [("Seau_Serpilliere", "sol", 1), ("Bouteilles_Vides", "sol", 1)],
}
DEBRIS = [("Journaux", 2), ("Pile_Livres", 0.7), ("Gravats", 0.4), ("Couverts", 0.5)]
DESSUS = {"Radio", "Telephone_Cadran", "Lampe_Chevet", "Samovar", "Bocaux", "Matriochkas", "Hibou_Empaille", "Lampe_Petrole",
          "Boite_Musique", "Theiere_Tasses", "Pile_Assiettes", "Couverts", "Hachoir_Viande", "Marmite", "Bocal_Formol",
          "Cage_Oiseau", "Accordeon", "Gramophone"}
LUMINEUX = {"Lampe_Chevet": 18.0, "Lampadaire": 25.0, "Lampe_Petrole": 12.0}


def charger_props():
    with bpy.data.libraries.load(os.path.join(SCENE_DIR, "props.blend"), link=False) as (src, dst):
        dst.objects = list(src.objects)
    c = collection("Modeles_Sources")
    c.hide_render = c.hide_viewport = True
    bib = {}
    for o in dst.objects:
        if o and o.type == "MESH":
            c.objects.link(o)
            o["modele_source"] = True
            bib[o.name[2:]] = o
    return bib


def dims(m):
    lo, hi = bbox([m]) if m.matrix_world else (None, None)
    d = m.get("dims")
    return V(d) if d else (hi - lo)


class Piece:
    def __init__(self, plan, p, dg):
        self.p = p
        self.n = p["niveau"]
        self.z0 = pieces.NIVEAUX[self.n]
        self.type = p["type"]
        self.cells = set(p["cellules"])
        self.lab = plan.grilles[self.n]
        self.occ = set()        # cellules occupées au sol
        self.res = set()        # réservées (portes, points d'apparition)
        self.mur_occ = []       # (cellule, z0, z1) déjà pris sur les murs
        self.dg = dg

    def xy(self, c):
        return pieces.X0 + (c[0] + 0.5) * PAS, pieces.Y0 + (c[1] + 0.5) * PAS

    def cell(self, x, y):
        return pieces.cellule(x, y)

    def libre(self, cs):
        return all(c in self.cells and c not in self.occ and c not in self.res for c in cs)

    def empreinte(self, centre, rz, w, d, marge=0.04):
        """Cellules couvertes par un rectangle w × d tourné de rz autour de centre."""
        cs = set()
        ca, sa = math.cos(rz), math.sin(rz)
        hw, hd = w / 2 + marge, d / 2 + marge
        r = math.hypot(hw, hd)
        i0, j0 = self.cell(centre.x - r, centre.y - r)
        i1, j1 = self.cell(centre.x + r, centre.y + r)
        for i in range(i0, i1 + 1):
            for j in range(j0, j1 + 1):
                x, y = self.xy((i, j))
                dx, dy = x - centre.x, y - centre.y
                u, v = dx * ca + dy * sa, -dx * sa + dy * ca
                if abs(u) <= hw and abs(v) <= hd:
                    cs.add((i, j))
        return cs

    def rayon(self, o, d, dist):
        hit, loc, nor, idx, ob, mw = bpy.context.scene.ray_cast(self.dg, o, d, distance=dist)
        return (loc, ob) if hit else (None, None)

    def segments_mur(self):
        """Cellules de la pièce collées à un mur, avec la normale vers la pièce et la position exacte du mur."""
        segs = []
        for c in self.cells:
            for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                derriere = (c[0] - dx, c[1] - dy)
                if derriere in self.cells:
                    continue
                n = V((dx, dy, 0))
                x, y = self.xy(c)
                o = V((x, y, self.z0 + 1.0))
                loc, ob = self.rayon(o, -n, 0.5)
                if loc is None or not ob.get("unity_path", "").startswith("Maison_Structure"):
                    continue   # pas de mur (ouverture) ou un meuble devant
                haut, obh = self.rayon(V((x, y, self.z0 + 1.55)), -n, 0.5)
                fenetre = haut is None or (obh and obh.material_slots and any(
                    s.material and s.material.name.startswith(("Verre", "V_verre")) for s in obh.material_slots))
                segs.append({"c": c, "n": n, "mur": loc, "fenetre": fenetre})
        return segs


def instance(m, nom, loc, rz, parent, collision):
    o = bpy.data.objects.new(nom, m.data)
    parent.users_collection[0].objects.link(o)
    o.parent = parent
    o.location = loc
    o.rotation_euler = (0, 0, rz)
    o["collision"] = collision
    o["prop"] = nom.rsplit("_", 1)[0]
    return o


def placer_mur(P, m, nom, parent, segs, coin=False):
    d = dims(m)
    w, prof, h = d.x, d.y, d.z
    essais = segs[:]
    rnd.shuffle(essais)
    if coin:   # cellules dont un voisin latéral est aussi hors pièce : coins
        essais.sort(key=lambda s: -sum(((s["c"][0] + a, s["c"][1] + b) not in P.cells) for a, b in ((1, 0), (-1, 0), (0, 1), (0, -1))))
    for s in essais[:120]:
        if s["fenetre"] and h > 0.95:
            continue
        n = s["n"]
        t = V((-n.y, n.x, 0))
        base = s["mur"] + n * (prof / 2 + 0.03)
        for decal in (0.0, w / 2, -w / 2):
            centre = base + t * decal
            centre.z = P.z0
            rz = math.atan2(n.y, n.x) + math.pi / 2
            # la grille marque le mur avec ~10 cm de marge : on teste l'empreinte sans la bande collée au mur
            cs = P.empreinte(centre + n * 0.09, rz, w, max(0.05, prof - 0.18), 0.02)
            if cs and P.libre(cs):
                o = instance(m, nom, centre, rz, parent, "aucune" if m.name[2:] in SANS_COLLISION else "boite")
                P.occ |= cs | P.empreinte(centre, rz, w, prof, 0.03)   # toute l'empreinte, bande murale comprise
                # devant le meuble, un passage de 0,5 m reste libre
                P.res |= P.empreinte(centre + n * (prof / 2 + 0.25), rz, w * 0.8, 0.4, 0)
                return o
    return None


def placer_centre(P, m, nom, parent):
    d = dims(m)
    cx, cy = P.p["centre"].x, P.p["centre"].y
    for _ in range(60):
        centre = V((cx + rnd.gauss(0, 0.6), cy + rnd.gauss(0, 0.6), P.z0))
        rz = rnd.choice((0, math.pi / 2)) + rnd.uniform(-0.15, 0.15)
        cs = P.empreinte(centre, rz, d.x, d.y)
        if cs and P.libre(cs):
            P.occ |= cs
            return instance(m, nom, centre, rz, parent, "boite")
    return None


def placer_sol(P, m, nom, parent):
    d = dims(m)
    plat = m.name[2:] in SANS_COLLISION          # débris plats : autorisés dans les passages, jamais sur un meuble
    libres = [c for c in P.cells if c not in P.occ and (plat or c not in P.res)]
    rnd.shuffle(libres)
    for c in libres[:200]:
        x, y = P.xy(c)
        centre = V((x, y, P.z0))
        rz = rnd.uniform(0, 6.28)
        cs = P.empreinte(centre, rz, d.x, d.y, 0.0)
        if cs and (all(c in P.cells and c not in P.occ for c in cs) if plat else P.libre(cs)):
            P.occ |= cs
            return instance(m, nom, centre, rz, parent, "aucune" if plat else "boite")
    return None


def placer_mural(P, m, nom, parent, segs, hauteur):
    d = dims(m)
    essais = [s for s in segs if not s["fenetre"]]
    rnd.shuffle(essais)
    for s in essais[:150]:
        n = s["n"]
        z0, z1 = P.z0 + hauteur - d.z / 2, P.z0 + hauteur + d.z / 2
        if z1 > P.z0 + HAUT_PLAFOND - 0.05:
            continue
        t = V((-n.y, n.x, 0))
        centre = s["mur"] + n * (d.y / 2 + 0.005)
        # la cellule et ses voisines le long du mur ne doivent pas déjà porter un cadre à cette hauteur
        cs = [(s["c"][0] + round(t.x * k), s["c"][1] + round(t.y * k)) for k in range(-int(d.x / PAS / 2) - 2, int(d.x / PAS / 2) + 3)]
        if sum(c not in P.cells for c in cs) > 2 or any(c in P.res for c in cs):
            continue
        if any(c in cs and not (z1 < a or z0 > b) for c, a, b in P.mur_occ for _ in [0]):
            continue
        # vérifier que le mur est continu sur toute la largeur (pas d'ouverture)
        ok = True
        for k in (-d.x / 2 + 0.05, d.x / 2 - 0.05):
            p = s["mur"] + n * 0.1 + t * k
            p.z = P.z0 + hauteur
            loc, _ = P.rayon(p, -n, 0.3)
            if loc is None:
                ok = False
        if not ok:
            continue
        centre.z = P.z0 + hauteur - d.z / 2
        o = instance(m, nom, centre, math.atan2(n.y, n.x) + math.pi / 2, parent, "aucune")
        P.mur_occ += [(c, z0 - 0.1, z1 + 0.1) for c in cs]
        return o
    return None


def surfaces(P):
    """Meubles de la pièce dont le dessus peut porter un objet (tables, commodes, buffets, chevets...)."""
    res = []
    for o in bpy.data.objects:
        if o.type != "MESH" or o.get("modele_source") or o.get("controle_seulement"):
            continue
        p = o.get("unity_path", "")
        if p.startswith("Maison_Structure") or o.name.startswith(("Salissure", "Plinthe", "Herbe", "Plancher", "Murs_")):
            continue
        lo, hi = bbox([o])
        if lo is None or not (P.z0 + 0.35 < hi.z < P.z0 + 1.35) or lo.z > P.z0 + 0.3:
            continue
        d = hi - lo
        if d.x * d.y < 0.12 or min(d.x, d.y) < 0.28:
            continue
        c = P.cell((lo.x + hi.x) / 2, (lo.y + hi.y) / 2)
        if c in P.cells:
            res.append((o, lo, hi))
    return res


def placer_dessus(P, m, nom, parent, supports, pris):
    d = dims(m)
    sc = bpy.context.scene
    dg = bpy.context.evaluated_depsgraph_get()
    essais = supports[:]
    rnd.shuffle(essais)
    for o, lo, hi in essais:
        for _ in range(6):
            mx, my = d.x / 2 + 0.03, d.y / 2 + 0.03
            if hi.x - lo.x < 2 * mx or hi.y - lo.y < 2 * my:
                break
            x, y = rnd.uniform(lo.x + mx, hi.x - mx), rnd.uniform(lo.y + my, hi.y - my)
            if any((x - a) ** 2 + (y - b) ** 2 < (r + max(mx, my)) ** 2 for a, b, r in pris):
                continue
            hits = []
            for dx, dy in ((0, 0), (-mx, -my), (mx, -my), (mx, my), (-mx, my)):
                h, loc, nor, _, ob, _ = sc.ray_cast(dg, V((x + dx, y + dy, hi.z + 0.4)), V((0, 0, -1)), distance=1.0)
                hits.append((h and nor.z > 0.9 and abs(loc.z - hi.z) < 0.25, loc.z if h else 0))
            if all(h for h, _ in hits) and max(z for _, z in hits) - min(z for _, z in hits) < 0.015:
                pris.append((x, y, max(mx, my)))
                return instance(m, nom, V((x, y, hits[0][1] + 0.001)), rnd.uniform(0, 6.28), parent, "aucune")
    return None


def toiles(P, m, parent, nb):
    """Toiles d'araignée dans les coins hauts."""
    coins = []
    for c in P.cells:
        voisins_hors = [(a, b) for a, b in ((1, 0), (-1, 0), (0, 1), (0, -1)) if (c[0] + a, c[1] + b) not in P.cells]
        if len(voisins_hors) >= 2 and voisins_hors[0][0] != -voisins_hors[1][0] if len(voisins_hors) == 2 else False:
            coins.append((c, voisins_hors))
    rnd.shuffle(coins)
    for k, (c, vh) in enumerate(coins[:nb]):
        x, y = P.xy(c)
        dir_coin = V((vh[0][0] + vh[1][0], vh[0][1] + vh[1][1], 0)).normalized()
        o = instance(m, f"Toile_Araignee_{k}", V((x, y, P.z0 + HAUT_PLAFOND - 0.45)) + dir_coin * 0.08,
                     math.atan2(-dir_coin.y, -dir_coin.x) + math.pi / 2, parent, "aucune")
        o.rotation_euler.x = math.radians(rnd.uniform(-25, 10))


def plinthes(P, segs, parent, mat):
    """Plinthe en bois sombre au pied des murs (hors portes)."""
    bm = bmesh.new()
    for s in segs:
        if s["c"] in P.res:
            continue
        n = s["n"]
        t = V((-n.y, n.x, 0))
        p = s["mur"] + n * 0.009
        p.z = P.z0
        a, b = p - t * (PAS / 2 + 0.001), p + t * (PAS / 2 + 0.001)
        h = 0.12
        q = [a, b, b + V((0, 0, h)), a + V((0, 0, h))]
        dn = n * 0.016
        vs = [bm.verts.new(v) for v in q] + [bm.verts.new(v + dn) for v in q]
        for f in ((4, 5, 6, 7), (7, 6, 2, 3), (0, 1, 5, 4)):
            bm.faces.new([vs[i] for i in f])
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.002)
    o = mesh_obj(f"Plinthe_{P.n}_{P.p['id']}", bm, parent, mat)
    uv_monde(o, 1.5)
    o["collision"] = "aucune"
    return o


def run():
    plan = bpy.app.driver_namespace.get("plan_pieces") or pieces.construire()
    bib = charger_props()
    dg = bpy.context.evaluated_depsgraph_get()
    racine = empty("Habillage_Refonte")
    mat_plinthe = materiaux.materiau("bois_sombre")
    total = 0
    # éléments réservés : portes (débattement), points d'apparition, cachettes (accès)
    reserve = []
    for zn in ("Zone_Entree", "Zone_Salon", "Zone_Cuisine", "Zone_SalleAManger", "Zone_Etage1", "Zone_Etage2", "Zone_SousSol"):
        for g in obj(zn).children:
            k = nom_unity(g)
            if k == "Portes":
                for d in g.children:
                    lo, hi = bbox(desc(d))
                    if lo:
                        reserve.append((lo, hi, 0.8))
            elif k == "PointsApparition":
                for p in desc(g):
                    t = p.matrix_world.translation
                    reserve.append((t, t, 0.6))
    existants = []
    for zn in ("Zone_Entree", "Zone_Salon", "Zone_Cuisine", "Zone_SalleAManger", "Zone_Etage1", "Zone_Etage2", "Zone_SousSol"):
        for g in obj(zn).children:
            if nom_unity(g) in ("Mobilier", "Cachettes", "Interrupteurs"):
                for m in g.children:
                    for x in desc(m):
                        if x.type == "MESH":
                            lo, hi = bbox([x])
                            existants.append((lo, hi, nom_unity(g) == "Cachettes"))
    for (niv, pid), p in sorted(plan.pieces.items()):
        if p["type"] not in CATALOGUE:
            continue
        P = Piece(plan, p, dg)
        groupe = empty(f"Habillage_{p['type']}_{niv}_{pid}", racine)
        for lo, hi, r in reserve:
            if lo.z - 0.5 <= P.z0 + 1.0 <= hi.z + 2.5:
                i0, j0 = pieces.cellule(lo.x - r, lo.y - r)
                i1, j1 = pieces.cellule(hi.x + r, hi.y + r)
                P.res |= {(i, j) for i in range(i0, i1 + 1) for j in range(j0, j1 + 1)} & P.cells
        for lo, hi, cachette in existants:
            if hi.z < P.z0 + 0.05 or lo.z > P.z0 + 1.6:
                continue
            marge = 0.7 if cachette else 0.05      # on garde l'accès aux cachettes
            i0, j0 = pieces.cellule(lo.x - 0.05, lo.y - 0.05)
            i1, j1 = pieces.cellule(hi.x + 0.05, hi.y + 0.05)
            cs = {(i, j) for i in range(i0, i1 + 1) for j in range(j0, j1 + 1)} & P.cells
            P.occ |= cs
            if cachette:
                i0, j0 = pieces.cellule(lo.x - marge, lo.y - marge)
                i1, j1 = pieces.cellule(hi.x + marge, hi.y + marge)
                P.res |= ({(i, j) for i in range(i0, i1 + 1) for j in range(j0, j1 + 1)} & P.cells) - cs
        segs = P.segments_mur()
        rates = []
        if p["type"] in PLINTHES and segs:
            plinthes(P, segs, groupe, mat_plinthe)
        liste = [(n, m, nb if (n in UNIQUES or m.startswith("mural")) else nb * 2) for n, m, nb in CATALOGUE[p["type"]]]
        liste += EXTRA.get(p["type"], [])
        if p["type"] not in ("sdb", "placard"):
            liste += [(n, "sol", max(1, round(k * p["aire"] / 30))) for n, k in DEBRIS]
        dessus = [(n, nb) for n, mo, nb in liste if n in DESSUS]
        liste = [x for x in liste if x[0] not in DESSUS]
        for nom, mode, nb in liste:
            m = bib.get(nom)
            if not m:
                continue
            for k in range(nb):
                ident = f"{nom}_{k}"
                if mode in ("mur", "coin"):
                    o = placer_mur(P, m, ident, groupe, segs, coin=(mode == "coin"))
                elif mode == "centre":
                    o = placer_centre(P, m, ident, groupe)
                elif mode == "sol":
                    o = placer_sol(P, m, ident, groupe)
                else:
                    o = placer_mural(P, m, ident, groupe, segs, float(mode.split(":")[1]))
                total += o is not None
                if o is None:
                    rates.append(nom)
                elif nom in LUMINEUX:
                    lo_, hi_ = bbox([o])
                    from eclairage import lampe
                    lampe(f"Lampe_{o.name}", ((lo_.x + hi_.x) / 2, (lo_.y + hi_.y) / 2, hi_.z - 0.12), LUMINEUX[nom])
        bpy.context.view_layer.update()
        supports, pris = surfaces(P), []
        for nom, nb in dessus:          # deuxième passe : sur les meubles (tables, commodes, buffets)
            if nom not in bib:
                continue
            for k in range(min(nb, 2)):
                o = placer_dessus(P, bib[nom], f"{nom}_{k}", groupe, supports, pris)
                total += o is not None
                if o is None:
                    rates.append(nom + "(dessus)")
                elif nom in LUMINEUX:
                    lo_, hi_ = bbox([o])
                    from eclairage import lampe
                    lampe(f"Lampe_{o.name}", ((lo_.x + hi_.x) / 2, (lo_.y + hi_.y) / 2, hi_.z - 0.12), LUMINEUX[nom])
        print("PIECE_HAB %-12s %-8s cellules=%d occ=%d res=%d segs=%d (fenetres %d) rates=%s" % (
            p["type"], niv, len(P.cells), len(P.occ & P.cells), len(P.res), len(segs), sum(x["fenetre"] for x in segs), rates))
        if "Toile_Araignee" in bib:
            toiles(P, bib["Toile_Araignee"], groupe, 2 if p["aire"] < 30 else 4)
        if p["type"] in MUR_PAPIER and "Papier_Peint_Lambeaux" in bib:
            for k in range(2 if p["aire"] < 40 else 3):
                placer_mural(P, bib["Papier_Peint_Lambeaux"], f"Papier_Peint_Lambeaux_{k}", groupe, segs, rnd.uniform(1.15, 1.35))
        if p["type"] in ("palier", "chambre3", "debarras", "enfant", "cellier") and "Griffures_Mur" in bib and rnd.random() < 0.7:
            placer_mural(P, bib["Griffures_Mur"], "Griffures_Mur_0", groupe, segs, 1.1)
    total += fenetres_condamnees(plan, bib, racine)
    print("HABILLAGE_OK objets=%d" % total)


def fenetres_condamnees(plan, bib, racine):
    """Planches clouées sur une partie des fenêtres, côté pièce."""
    m = bib.get("Fenetre_Condamnee")
    if not m:
        return 0
    g = empty("Fenetres_Condamnees", racine)
    n = 0
    for o in list(bpy.data.objects):
        if o.type != "MESH" or not o.get("unity_path", "").startswith("Maison_Structure"):
            continue
        if not any(s.material and s.material.name.startswith(("Verre", "V_verre")) for s in o.material_slots):
            continue
        lo, hi = bbox([o])
        d = hi - lo
        if d.z < 0.5:
            continue
        c = (lo + hi) / 2
        axes = [V((1, 0, 0)), V((-1, 0, 0))] if d.x < d.y else [V((0, 1, 0)), V((0, -1, 0))]
        for nrm in axes:
            t = plan.type_en(c + nrm * 0.45)
            if t and t != "exterieur":
                if rnd.random() < 0.45:
                    pos = c + nrm * 0.14
                    pos.z = c.z - m["dims"][2] / 2
                    instance(m, f"Fenetre_Condamnee_{n}", pos, math.atan2(nrm.y, nrm.x) + math.pi / 2, g, "aucune")
                    n += 1
                break
    return n
