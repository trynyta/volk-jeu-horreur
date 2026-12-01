"""Détection des pièces : plan des murs par étage (grille 10 cm), remplissage, type deviné d'après les meubles."""
import collections
import numpy as np
from commun import *

PAS = 0.1
X0, X1, Y0, Y1 = -10.4, 10.4, -7.4, 7.4
NIVEAUX = {"sous_sol": -3.0, "rdc": 0.0, "etage1": 3.0, "etage2": 6.0}
NX, NY = int(round((X1 - X0) / PAS)), int(round((Y1 - Y0) / PAS))

# Les groupes de meubles portent le nom de leur pièce (habillage fait dans Unity)
TYPES = {"Cuisine": "cuisine", "Cellier": "cellier", "SalleAManger": "salle_manger", "Entree": "entree",
         "Salon": "salon", "Chambre1": "chambre1", "Chambre2": "chambre2", "Chambre3": "chambre3",
         "ChambreEnfant": "enfant", "SalleDeBain": "sdb", "Debarras": "debarras", "Palier1": "palier",
         "Palier2": "palier", "Placard": "placard", "Grenier": "grenier", "Cave": "cave", "Chaufferie": "chaufferie"}
DEFAUT = {"sous_sol": "cave", "rdc": "couloir", "etage1": "couloir", "etage2": "grenier"}


def type_meuble(nom):
    return TYPES.get(nom)


def cellule(x, y):
    return int((x - X0) / PAS), int((y - Y0) / PAS)


def niveau_de(z):
    best = None
    for n, z0 in NIVEAUX.items():
        if z >= z0 - 0.05:
            best = n if best is None or z0 > NIVEAUX[best] else best
    return best or "sous_sol"


class Plan:
    def __init__(self):
        self.grilles = {}   # niveau -> tableau d'étiquettes (-1 mur, 0 extérieur, >0 pièce)
        self.pieces = {}    # (niveau, id) -> dict(type, aire, centre, cellules)

    def piece_en(self, p):
        n = niveau_de(p.z)
        i, j = cellule(p.x, p.y)
        if not (0 <= i < NX and 0 <= j < NY):
            return n, 0
        return n, int(self.grilles[n][i, j])

    def type_en(self, p):
        n, pid = self.piece_en(p)
        if pid == 0:
            return "exterieur"
        if pid < 0:
            return None
        return self.pieces[(n, pid)]["type"]


def construire():
    plan = Plan()
    struct = obj("Maison_Structure")
    bloquants = [o for o in desc(struct) if o.type == "MESH" and "Toit" not in o.get("unity_path", "")]
    for zn in ("Zone_Entree", "Zone_Salon", "Zone_Cuisine", "Zone_SalleAManger", "Zone_Etage1", "Zone_Etage2", "Zone_SousSol"):
        for g in obj(zn).children:
            if nom_unity(g) == "Portes":
                bloquants += [o for o in desc(g) if o.type == "MESH"]
    boites = [bbox([o]) for o in bloquants]
    for n, z0 in NIVEAUX.items():
        g = np.zeros((NX, NY), dtype=np.int32)
        za, zb = z0 + 0.8, z0 + 1.6
        for lo, hi in boites:
            if lo is None or hi.z < za or lo.z > zb:
                continue
            if (hi.x - lo.x) > 3 and (hi.y - lo.y) > 3:
                continue  # dalle ou objet massif, pas un mur
            i0, j0 = cellule(lo.x - 0.03, lo.y - 0.03)
            i1, j1 = cellule(hi.x + 0.03, hi.y + 0.03)
            g[max(0, i0):min(NX, i1 + 1), max(0, j0):min(NY, j1 + 1)] = -1
        lab = np.full((NX, NY), -2, dtype=np.int32)   # -2 = pas encore vu
        lab[g == -1] = -1
        nid = 0
        for si in range(NX):
            for sj in range(NY):
                if lab[si, sj] != -2:
                    continue
                nid += 1
                pile, cells, bord = [(si, sj)], [], False
                lab[si, sj] = nid
                while pile:
                    i, j = pile.pop()
                    cells.append((i, j))
                    if i in (0, NX - 1) or j in (0, NY - 1):
                        bord = True
                    for a, b in ((i + 1, j), (i - 1, j), (i, j + 1), (i, j - 1)):
                        if 0 <= a < NX and 0 <= b < NY and lab[a, b] == -2:
                            lab[a, b] = nid
                            pile.append((a, b))
                if bord:
                    for i, j in cells:
                        lab[i, j] = 0
                    continue
                aire = len(cells) * PAS * PAS
                if aire < 1.0:
                    for i, j in cells:
                        lab[i, j] = -1
                    continue
                ci = sum(c[0] for c in cells) / len(cells)
                cj = sum(c[1] for c in cells) / len(cells)
                plan.pieces[(n, nid)] = {"type": None, "aire": aire, "votes": collections.Counter(),
                                         "centre": V((X0 + (ci + .5) * PAS, Y0 + (cj + .5) * PAS, z0)),
                                         "cellules": cells, "niveau": n, "id": nid}
        plan.grilles[n] = lab
    # Votes des meubles
    for zn in ("Zone_Entree", "Zone_Salon", "Zone_Cuisine", "Zone_SalleAManger", "Zone_Etage1", "Zone_Etage2", "Zone_SousSol"):
        for g in obj(zn).children:
            if nom_unity(g) not in ("Mobilier", "Cachettes"):
                continue
            for m in g.children:
                t = type_meuble(nom_unity(m))
                if not t:
                    continue
                lo, hi = bbox(desc(m))
                if lo is None:
                    continue
                c = (lo + hi) / 2
                c.z = lo.z + 0.1
                n, pid = plan.piece_en(c)
                if pid > 0:
                    plan.pieces[(n, pid)]["votes"][t] += 1
                    plan.pieces[(n, pid)].setdefault("groupes", []).append(m)
    for k, p in plan.pieces.items():
        p["type"] = p["votes"].most_common(1)[0][0] if p["votes"] else DEFAUT[p["niveau"]]
    return plan


if __name__ == "__main__":
    pass
