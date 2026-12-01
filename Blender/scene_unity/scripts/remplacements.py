"""Phase remplacements : les derniers objets du blockout encore en boîtes deviennent de vrais objets.
L'original est masqué (dans Unity : rendu coupé, collision et scripts gardés) et le nouveau visuel est posé à sa place.
Intérieur : jouets, coussins, chaussons, vase, serviette, aspirateur, cadre retourné, maison de poupée,
            cadres des miroirs, blocs « serrure » à côté des portes.
Jardin    : bancs, lampadaires, portails (grilles en fer forgé, piliers, chaîne), boîte aux lettres,
            tombes, croix orthodoxe, muret de pierres sèches, abri (poteaux, couvre-joints, toit à deux pans).
"""
import math, random
import bmesh
from commun import *
import materiaux
import habillage
from details import boite, objet
from portes import cyl

rnd = random.Random(31)


def par_chemin(fin):
    return [o for o in bpy.data.objects if o.get("unity_path", "").endswith(fin)]


def masquer(o):
    o["masquer_unity"] = True
    o.hide_render = True
    o.hide_set(True)


def modele(nom):
    return next((o for o in bpy.data.objects if o.get("modele_source") and o.name == "P_" + nom), None)


def poser(nom_modele, nom, loc, rz, parent, collision="aucune", echelle=1.0):
    m = modele(nom_modele)
    if not m:
        print("MODELE_ABSENT", nom_modele)
        return None
    o = habillage.instance(m, nom, V(loc), rz, parent, collision)
    o.scale = (echelle,) * 3
    return o


def coussin(bm, centre, a, b, c, carre=0.28, seg=14):
    """Superellipsoïde gonflé au centre, bords pincés (coussin, chausson)."""
    f = lambda w, m: math.copysign(abs(w) ** m, w)
    vs = []
    for i in range(seg + 1):
        ph = -math.pi / 2 + math.pi * i / seg
        ligne = []
        for j in range(2 * seg):
            th = 2 * math.pi * j / (2 * seg)
            x = a * f(math.cos(ph), 0.7) * f(math.cos(th), carre)
            y = b * f(math.cos(ph), 0.7) * f(math.sin(th), carre)
            r = max(abs(x) / a, abs(y) / b)
            z = c * f(math.sin(ph), 0.7) * (0.5 + 0.5 * (1 - r * r))
            ligne.append(bm.verts.new(centre + V((x, y, z))))
        vs.append(ligne)
    for i in range(seg):
        for j in range(2 * seg):
            k = (j + 1) % (2 * seg)
            try:
                bm.faces.new((vs[i][j], vs[i][k], vs[i + 1][k], vs[i + 1][j]))
            except ValueError:
                pass
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)


def dims_de(o):
    lo, hi = bbox([o])
    return lo, hi, (lo + hi) / 2, hi - lo


# ------------------------------------------------------------------ intérieur
def interieur(g):
    n = 0
    # jouets de la chambre d'enfant et du grenier : vrais modèles de la bibliothèque
    jouets = ["Jouets_Sol", "Matriochkas", "Jouets_Sol", "Peluche_Loup", "Jouets_Sol", "Matriochkas"]
    for i, o in enumerate(sorted(par_chemin("ChambreEnfant/Cube"), key=lambda x: x.name)):
        lo, hi, c, d = dims_de(o)
        masquer(o)
        poser(jouets[i % len(jouets)], f"{jouets[i % len(jouets)]}_jouet{i}", (c.x, c.y, lo.z), rnd.uniform(0, 6.28), g)
        n += 1
    for fin, mod in (("ChambreEnfant/Ballon", "Peluche_Loup"), ("ChambreEnfant/Train", "Jouets_Sol")):
        for o in par_chemin(fin):
            lo, hi, c, d = dims_de(o)
            masquer(o)
            poser(mod, f"{mod}_{o.name}", (c.x, c.y, lo.z), rnd.uniform(0, 6.28), g)
            n += 1
    for o, mod in zip(sorted(par_chemin("Grenier/VieuxJouet"), key=lambda x: x.name), ("Poupee", "Cheval_Bascule")):
        lo, hi, c, d = dims_de(o)
        masquer(o)
        poser(mod, f"{mod}_grenier", (c.x, c.y, lo.z), rnd.uniform(0, 6.28), g)
        n += 1
    for o in par_chemin("Palier1/Vase"):
        lo, hi, c, d = dims_de(o)
        masquer(o)
        poser("Plante_Morte", "Plante_Morte_palier", (c.x, c.y, lo.z), 0.4, g)
        n += 1
    # coussins posés au sol et chaussons : formes molles modélisées
    for o in par_chemin("Salon/Coussin"):
        lo, hi, c, d = dims_de(o)
        masquer(o)
        bm = bmesh.new()
        coussin(bm, V((c.x, c.y, lo.z + d.z * 0.5)), d.x / 2, d.y / 2, d.z / 2)
        bmesh.ops.rotate(bm, verts=bm.verts, cent=c, matrix=mathutils.Matrix.Rotation(rnd.uniform(-0.5, 0.5), 3, "Z"))
        objet(f"Coussin_Sol_{o.name}", bm, g, "tissu_sale")
        n += 1
    for o in par_chemin("/Chausson"):
        lo, hi, c, d = dims_de(o)
        masquer(o)
        long_x = d.x >= d.y
        bm = bmesh.new()
        for s in (-1, 1):   # une paire, un peu de travers
            dc = V((0, s * 0.065, 0)) if long_x else V((s * 0.065, 0, 0))
            a, b = (0.13, 0.05) if long_x else (0.05, 0.13)
            tmp = bmesh.new()
            coussin(tmp, V((c.x, c.y, lo.z + 0.035)) + dc, a, b, 0.035, carre=0.6, seg=10)
            bmesh.ops.rotate(tmp, verts=tmp.verts, cent=c + dc, matrix=mathutils.Matrix.Rotation(s * rnd.uniform(0.05, 0.3), 3, "Z"))
            me = bpy.data.meshes.new("tmp")
            tmp.to_mesh(me)
            tmp.free()
            bm.from_mesh(me)
            bpy.data.meshes.remove(me)
        objet(f"Chaussons_{o.name}", bm, g, "tissu_sale")
        n += 1
    # serviette tombée par terre : tissu froissé
    for o in par_chemin("SalleDeBain/Serviette"):
        lo, hi, c, d = dims_de(o)
        masquer(o)
        bm = bmesh.new()
        N = 14
        ph = [rnd.uniform(0, 6.28) for _ in range(4)]
        g_ = [[bm.verts.new((c.x + (i / N - 0.5) * d.x * 1.3, c.y + (j / N - 0.5) * d.y * 1.1,
                             lo.z + 0.004 + max(0.0, 0.035 * math.sin(i * 0.9 + ph[0]) * math.sin(j * 0.6 + ph[1])
                                                + 0.02 * math.sin(i * 0.4 + j * 0.7 + ph[2]))))
               for j in range(N + 1)] for i in range(N + 1)]
        for i in range(N):
            for j in range(N):
                bm.faces.new((g_[i][j], g_[i + 1][j], g_[i + 1][j + 1], g_[i][j + 1]))
        objet("Serviette_Sol", bm, g, "tissu_sale")
        n += 1
    # vieil aspirateur traîneau
    for o in par_chemin("Debarras/Aspirateur"):
        lo, hi, c, d = dims_de(o)
        masquer(o)
        bm = bmesh.new()
        cyl(bm, V((c.x, c.y, lo.z + 0.13)), V((1, 0, 0)), 0.11, 0.38, 20)                  # corps
        cyl(bm, V((c.x + 0.2, c.y, lo.z + 0.13)), V((1, 0, 0)), 0.085, 0.04, 20)           # embout
        for sx in (-0.12, 0.12):
            for sy in (-0.09, 0.09):
                cyl(bm, V((c.x + sx, c.y + sy, lo.z + 0.025)), V((0, 1, 0)), 0.025, 0.02, 10)   # roulettes
        boite(bm, V((c.x, c.y, lo.z + 0.255)), (0.18, 0.03, 0.03))                          # poignée
        pts = [V((c.x + 0.22 + 0.1 * math.sin(t), c.y + 0.25 * math.sin(t * 0.8), lo.z + 0.13 - 0.1 * math.sin(t / 2))) for t in
               [k * 0.35 for k in range(12)]]
        for p0, p1 in zip(pts, pts[1:]):                                                     # tuyau annelé couché
            cyl(bm, (p0 + p1) / 2, (p1 - p0).normalized(), 0.022, (p1 - p0).length * 1.05, 8)
        objet("Aspirateur_Ancien", bm, g, "rouille_peinte")
        n += 1
    # tableau retourné face contre le plancher
    for o in par_chemin("Grenier/CadreRetourne"):
        lo, hi, c, d = dims_de(o)
        masquer(o)
        bm, dos = bmesh.new(), bmesh.new()
        w = 0.07
        for s in (-1, 1):
            boite(bm, V((c.x + s * (d.x / 2 - w / 2), c.y, lo.z + 0.025)), (w, d.y, 0.05))
            boite(bm, V((c.x, c.y + s * (d.y / 2 - w / 2), lo.z + 0.025)), (d.x - 2 * w, w, 0.05))
        boite(dos, V((c.x, c.y, lo.z + 0.045)), (d.x - 0.06, d.y - 0.06, 0.008))
        objet("Cadre_Retourne", bm, g, "bois_sombre")
        objet("Cadre_Retourne_Dos", dos, g, "planches_brutes")
        n += 1
    # maison de poupée
    for o in par_chemin("ChambreEnfant/MaisonDePoupee"):
        lo, hi, c, d = dims_de(o)
        masquer(o)
        murs, toit, bois = bmesh.new(), bmesh.new(), bmesh.new()
        hm = d.z * 0.62
        boite(murs, V((c.x, c.y, lo.z + hm / 2)), (d.x, d.y, hm))
        pente = math.atan2(d.z - hm, d.y / 2)
        lp = math.hypot(d.z - hm, d.y / 2) + 0.04
        for s in (-1, 1):
            boite(toit, V((c.x, c.y + s * d.y / 4, lo.z + hm + (d.z - hm) / 2)), (d.x + 0.06, lp, 0.025), 0, -s * pente)
        # pignons
        for sx in (-1, 1):
            v = [murs.verts.new((c.x + sx * d.x / 2, c.y + yy, lo.z + zz)) for yy, zz in ((-d.y / 2, hm), (d.y / 2, hm), (0, d.z))]
            murs.faces.new(v if sx > 0 else v[::-1])
            for k in range(2):       # fenêtres sombres sur les deux faces
                for etage in (0.28, 0.62):
                    boite(bois, V((c.x + sx * (d.x / 2 + 0.004), c.y + (k - 0.5) * d.y * 0.45, lo.z + hm * etage)), (0.01, 0.1, 0.12))
        boite(bois, V((c.x + d.x / 2 + 0.005, c.y, lo.z + 0.09)), (0.01, 0.1, 0.17))      # porte
        objet("MaisonPoupee_Murs", murs, g, "porte")
        objet("MaisonPoupee_Toit", toit, g, "toit")
        objet("MaisonPoupee_Fenetres", bois, g, "bois_sombre")
        n += 1
    # miroirs : cadre mouluré autour de la glace (la glace et son script restent intacts)
    for cadre in par_chemin("/Cadre"):
        if "Miroir_" not in cadre["unity_path"]:
            continue
        glace = next((x for x in cadre.parent.children if nom_unity(x) == "Glace"), None) if cadre.parent else None
        if not glace:
            continue
        lo, hi, c, d = dims_de(cadre)
        _, _, cg, dg_ = dims_de(glace)
        masquer(cadre)
        mince_x = d.x < d.y
        nrm = V((math.copysign(1, cg.x - c.x), 0, 0)) if mince_x else V((0, math.copysign(1, cg.y - c.y), 0))
        t = V((0, 1, 0)) if mince_x else V((1, 0, 0))
        L, H = (dg_.y if mince_x else dg_.x), dg_.z
        mur = c - nrm * d.dot(V((abs(nrm.x), abs(nrm.y), 0))) / 2
        bm, dos = bmesh.new(), bmesh.new()
        rz = math.atan2(nrm.y, nrm.x) + math.pi / 2
        for k, (larg, prof) in enumerate(((0.11, 0.025), (0.08, 0.045), (0.04, 0.06))):     # moulure en gradins
            for s in (-1, 1):
                boite(bm, mur + nrm * prof / 2 + t * s * (L / 2 + larg / 2 - 0.01 * k) + V((0, 0, cg.z - mur.z)), (larg, prof, H + 2 * larg), rz)
                boite(bm, mur + nrm * prof / 2 + V((0, 0, cg.z - mur.z + s * (H / 2 + larg / 2 - 0.01 * k))), (L, prof, larg), rz)
        boite(bm, mur + nrm * 0.03 + V((0, 0, cg.z - mur.z + H / 2 + 0.16)), (L * 0.6, 0.05, 0.08), rz)     # fronton
        boite(bm, mur + nrm * 0.025 + V((0, 0, cg.z - mur.z + H / 2 + 0.21)), (L * 0.3, 0.04, 0.05), rz)
        boite(dos, mur + nrm * 0.006 + V((0, 0, cg.z - mur.z)), (L + 0.02, 0.012, H + 0.02), rz)
        objet(f"Miroir_CadreMoulure_{cadre.name}", bm, g, "bois_sombre")
        objet(f"Miroir_Dos_{cadre.name}", dos, g, "bois_sombre")
        n += 1
    # blocs rouges « serrure » du blockout à côté des portes : invisibles (la porte a déjà sa serrure)
    for o in bpy.data.objects:
        if o.type == "MESH" and o.get("unity_path", "").endswith("/Serrure/Marqueur"):
            masquer(o)
            n += 1
    return n


# ------------------------------------------------------------------ jardin
def jardin(g):
    n = 0
    # bancs de jardin : lattes de bois sur flancs en fonte
    for banc in [o for o in bpy.data.objects if o.type == "EMPTY" and o.get("unity_path", "").endswith("Decor/Bench")]:
        parts = [x for x in desc(banc) if x.type == "MESH"]
        assise = next((x for x in parts if nom_unity(x) == "Assise"), None)
        dossier = next((x for x in parts if nom_unity(x) == "Dossier"), None)
        if not assise or not dossier:
            continue
        lo, hi, c, d = dims_de(assise)
        arr = math.copysign(1, dims_de(dossier)[2].y - c.y)
        for x in parts:
            masquer(x)
        bois, fonte = bmesh.new(), bmesh.new()
        for k in range(5):
            if k == 3:
                continue                                       # une latte manquante
            boite(bois, V((c.x, c.y - arr * 0.2 + arr * k * 0.095, 0.45)), (1.6, 0.075, 0.03))
        for k in range(3):
            z = 0.62 + k * 0.11
            boite(bois, V((c.x, c.y + arr * (0.24 + (z - 0.5) * 0.25), z)), (1.6, 0.025, 0.08), 0, arr * math.radians(14))
        for sx in (-0.72, 0.72):
            boite(fonte, V((c.x + sx, c.y - arr * 0.19, 0.22)), (0.045, 0.045, 0.45), 0, -arr * math.radians(6))
            boite(fonte, V((c.x + sx, c.y + arr * 0.27, 0.48)), (0.045, 0.045, 0.98), 0, arr * math.radians(14))
            boite(fonte, V((c.x + sx, c.y + arr * 0.03, 0.42)), (0.04, 0.5, 0.04))
            boite(fonte, V((c.x + sx, c.y - arr * 0.02, 0.66)), (0.05, 0.42, 0.035))   # accoudoir
        objet(f"Banc_Lattes_{banc.name}", bois, g, "planches_brutes")
        objet(f"Banc_Fonte_{banc.name}", fonte, g, "rouille")
        n += 1
    # lampadaires anciens
    for lp in [o for o in bpy.data.objects if o.type == "EMPTY" and o.get("unity_path", "").endswith("Decor/Lamppost")]:
        p = lp.matrix_world.translation
        for x in desc(lp):
            if x.type == "MESH":
                masquer(x)
        fer, verre = bmesh.new(), bmesh.new()
        cyl(fer, V((p.x, p.y, 0.15)), V((0, 0, 1)), 0.17, 0.3, 16)
        cyl(fer, V((p.x, p.y, 0.38)), V((0, 0, 1)), 0.11, 0.16, 16)
        r = bmesh.ops.create_cone(fer, cap_ends=True, segments=12, radius1=0.065, radius2=0.04, depth=2.6)
        bmesh.ops.translate(fer, verts=r["verts"], vec=V((p.x, p.y, 1.76)))
        cyl(fer, V((p.x, p.y, 3.08)), V((0, 0, 1)), 0.075, 0.06, 16)                     # collier
        boite(fer, V((p.x, p.y, 3.13)), (0.3, 0.3, 0.03))
        for sx in (-1, 1):
            for sy in (-1, 1):
                boite(fer, V((p.x + sx * 0.14, p.y + sy * 0.14, 3.35)), (0.022, 0.022, 0.42))
        manque = rnd.randrange(4)
        for k, (dx, dy) in enumerate(((1, 0), (-1, 0), (0, 1), (0, -1))):
            if k != manque:
                boite(verre, V((p.x + dx * 0.14, p.y + dy * 0.14, 3.35)), (0.27 if dy else 0.004, 0.004 if dy else 0.27, 0.4))
        r = bmesh.ops.create_cone(fer, cap_ends=True, segments=4, radius1=0.26, radius2=0.02, depth=0.22)
        bmesh.ops.rotate(fer, verts=r["verts"], cent=V((0, 0, 0)), matrix=mathutils.Matrix.Rotation(math.pi / 4, 3, "Z"))
        bmesh.ops.translate(fer, verts=r["verts"], vec=V((p.x, p.y, 3.67)))
        cyl(fer, V((p.x, p.y, 3.82)), V((0, 0, 1)), 0.025, 0.1, 8)                         # fleuron
        objet(f"Lampadaire_Fer_{lp.name}", fer, g, "rouille")
        objet(f"Lampadaire_Verre_{lp.name}", verre, g, "verre")
        n += 1
    # portails : grilles en fer forgé, piliers en brique, chaîne et cadenas
    for pt in [o for o in bpy.data.objects if o.type == "EMPTY" and nom_unity(o).startswith("Portail_") and "Portails" in o.get("unity_path", "")]:
        for x in pt.children:
            if x.type != "MESH":
                continue
            nm = nom_unity(x)
            lo, hi, c, d = dims_de(x)
            long_x = d.x > d.y
            ax = V((1, 0, 0)) if long_x else V((0, 1, 0))
            if nm.startswith("Battant"):
                masquer(x)
                bm = bmesh.new()
                L = d.x if long_x else d.y
                rz = 0 if long_x else math.pi / 2
                for z in (0.12, 0.9, 1.55):
                    boite(bm, V((c.x, c.y, z)), (L, 0.03, 0.045), rz)
                for s in (-1, 1):
                    boite(bm, c + ax * s * (L / 2 - 0.02) + V((0, 0, 0.92 - c.z)), (0.045, 0.045, 1.84), rz)
                nb = int(L / 0.11)
                for k in range(nb):
                    q = c + ax * (-L / 2 + (k + 0.5) * L / nb)
                    haut = 1.62 + 0.12 * math.sin(math.pi * (k + 0.5) / nb)     # crête en arc
                    boite(bm, V((q.x, q.y, 0.06 + haut / 2)), (0.02, 0.02, haut), rz)
                    rr = bmesh.ops.create_cone(bm, cap_ends=True, segments=4, radius1=0.022, radius2=0.0, depth=0.08)
                    bmesh.ops.translate(bm, verts=rr["verts"], vec=V((q.x, q.y, 0.06 + haut + 0.04)))
                o = objet(f"Grille_{pt.name}_{nm}", bm, g, "rouille_peinte")
                o["attacher_nom"] = x.name
            elif nm.startswith("Pilier"):
                masquer(x)
                br, pi_ = bmesh.new(), bmesh.new()
                boite(pi_, V((c.x, c.y, 0.14)), (0.52, 0.52, 0.28))
                boite(br, V((c.x, c.y, 0.28 + 0.95)), (0.44, 0.44, 1.9))
                boite(pi_, V((c.x, c.y, 2.23)), (0.54, 0.54, 0.1))
                rr = bmesh.ops.create_cone(pi_, cap_ends=True, segments=4, radius1=0.33, radius2=0.04, depth=0.18)
                bmesh.ops.rotate(pi_, verts=rr["verts"], cent=V((0, 0, 0)), matrix=mathutils.Matrix.Rotation(math.pi / 4, 3, "Z"))
                bmesh.ops.translate(pi_, verts=rr["verts"], vec=V((c.x, c.y, 2.37)))
                objet(f"Pilier_Brique_{pt.name}_{nm}", br, g, "brique")
                objet(f"Pilier_Pierre_{pt.name}_{nm}", pi_, g, "fondation")
            elif nm.startswith("Chaine"):
                masquer(x)
                bm = bmesh.new()
                for k in range(8):                  # maillons enroulés autour des deux montants
                    z = c.z + 0.12 - k * 0.04
                    nrm = (V((0, 1, 0)) if long_x else V((1, 0, 0))) if k % 2 else ax
                    rot = V((0, 0, 1)).rotation_difference(nrm).to_matrix()
                    centre = V((c.x, c.y, z)) + ax * 0.03 * math.sin(k)
                    for a in range(8):          # maillon : anneau de 8 segments
                        p0 = rot @ V((0.024 * math.cos(a * math.pi / 4), 0.016 * math.sin(a * math.pi / 4), 0))
                        p1 = rot @ V((0.024 * math.cos((a + 1) * math.pi / 4), 0.016 * math.sin((a + 1) * math.pi / 4), 0))
                        cyl(bm, centre + (p0 + p1) / 2, (p1 - p0).normalized(), 0.006, (p1 - p0).length + 0.004, 6)
                boite(bm, V((c.x, c.y, c.z - 0.25)), (0.06, 0.03, 0.07))                    # cadenas
                objet(f"Chaine_Cadenas_{pt.name}", bm, g, "rouille")
            n += 1
    for x in par_chemin("Portails/BoiteAuxLettres"):
        lo, hi, c, d = dims_de(x)
        masquer(x)
        poser("Boite_Lettres", "Boite_Lettres_portail", (c.x, c.y, 0.0), 0.0, g, "boite")
        n += 1
    # cimetière : vraies tombes, croix orthodoxe, muret de pierres sèches
    tombes = ["Tombe_Croix", "Tombe_Stele", "Tombe_Croix_2"]
    for i, o in enumerate(sorted((x for x in bpy.data.objects if "Graveyard/Tombe_" in x.get("unity_path", "")), key=lambda x: x.name)):
        lo, hi, c, d = dims_de(o)
        masquer(o)
        poser(tombes[i % 3], f"{tombes[i % 3]}_cimetiere{i}", (c.x, c.y, 0.0), rnd.choice((0, math.pi)) + rnd.uniform(-0.08, 0.08), g, "boite")
        n += 1
    croix = par_chemin("Graveyard/Croix_Pierre") + par_chemin("Graveyard/Croix_Pierre_Bras")
    if croix:
        lo, hi, c, d = dims_de(croix[0])
        for x in croix:
            masquer(x)
        bm = bmesh.new()
        boite(bm, V((c.x, c.y, 0.1)), (0.7, 0.7, 0.2))
        boite(bm, V((c.x, c.y, 0.28)), (0.48, 0.48, 0.16))
        boite(bm, V((c.x, c.y, 1.18)), (0.16, 0.15, 1.65))
        boite(bm, V((c.x, c.y, 1.72)), (0.38, 0.13, 0.1))      # traverse du titre
        boite(bm, V((c.x, c.y, 1.48)), (0.8, 0.14, 0.13))       # traverse principale
        obl = bmesh.ops.create_cube(bm, size=1.0)["verts"]          # traverse oblique (pied de la croix orthodoxe)
        bmesh.ops.transform(bm, verts=obl, matrix=mathutils.Matrix.Translation(V((c.x, c.y, 0.78)))
                            @ mathutils.Matrix.Rotation(math.radians(22), 4, "Y") @ mathutils.Matrix.Diagonal((0.52, 0.13, 0.1, 1)))
        objet("Croix_Orthodoxe", bm, g, "pierre_mousse")
        n += 1
    for o in par_chemin("Graveyard/Muret_S"):
        lo, hi, c, d = dims_de(o)
        masquer(o)
        bm = bmesh.new()
        long_x = d.x > d.y
        L, P = (d.x, d.y) if long_x else (d.y, d.x)
        z = 0.0
        for rang in range(3):
            h = rnd.uniform(0.13, 0.17)
            s = -L / 2 + (rang % 2) * 0.12
            while s < L / 2 - 0.05:
                l = min(rnd.uniform(0.22, 0.48), L / 2 - s)
                q = V((c.x + s + l / 2, c.y + rnd.uniform(-0.02, 0.02), z + h / 2)) if long_x else V((c.x + rnd.uniform(-0.02, 0.02), c.y + s + l / 2, z + h / 2))
                boite(bm, q, ((l - 0.012, P, h - 0.01) if long_x else (P, l - 0.012, h - 0.01)), rnd.uniform(-0.04, 0.04), rnd.uniform(-0.03, 0.03))
                s += l
            z += h
        objet("Muret_Pierres_Seches", bm, g, "pierre_mousse")
        n += 1
    # abri de jardin : poteaux d'angle, couvre-joints, toit à deux pans
    murs = [o for o in bpy.data.objects if "Environnement/Abri/Mur_" in o.get("unity_path", "") and o.type == "MESH"]
    toit = par_chemin("Environnement/Abri/Toit")
    if murs and toit:
        lo, hi = bbox(murs)
        c = (lo + hi) / 2
        bois, couv = bmesh.new(), bmesh.new()
        for x in (lo.x, hi.x):
            for y in (lo.y, hi.y):
                boite(bois, V((x, y, 1.27)), (0.14, 0.14, 2.55))
        for m in murs:      # couvre-joints verticaux côté extérieur
            ml, mh = bbox([m])
            mc = (ml + mh) / 2
            md = mh - ml
            if md.x > md.y:
                ext = V((0, math.copysign(1, mc.y - c.y), 0))
                for k in range(int(md.x / 0.3)):
                    boite(bois, V((ml.x + 0.15 + k * 0.3, mc.y, mc.z)) + ext * (md.y / 2 + 0.012), (0.05, 0.024, md.z))
            else:
                ext = V((math.copysign(1, mc.x - c.x), 0, 0))
                for k in range(int(md.y / 0.3)):
                    boite(bois, V((mc.x, ml.y + 0.15 + k * 0.3, mc.z)) + ext * (md.x / 2 + 0.012), (0.024, 0.05, md.z))
        for t in toit:
            masquer(t)
        # toit : faîtage le long de x, débord 0,3 m
        Lx, Ly = hi.x - lo.x + 0.6, hi.y - lo.y + 0.6
        hf = 0.75
        pente = math.atan2(hf, Ly / 2)
        lp = math.hypot(hf, Ly / 2)
        for s in (-1, 1):
            boite(couv, V((c.x, c.y + s * Ly / 4, 2.5 + hf / 2)), (Lx, lp, 0.06), 0, -s * pente)
        boite(bois, V((c.x, c.y, 2.5 + hf + 0.03)), (Lx, 0.08, 0.1))                    # faîtière
        for x in (lo.x, hi.x):   # pignons en planches
            v = [bois.verts.new((x, c.y + yy, zz)) for yy, zz in ((-(hi.y - lo.y) / 2, 2.5), ((hi.y - lo.y) / 2, 2.5), (0, 2.5 + hf))]
            bois.faces.new(v)
        objet("Abri_Charpente", bois, g, "planches_brutes")
        objet("Abri_Toit", couv, g, "toit", "boite")
        n += 1
    return n


def blockout_restant():
    """Matériaux de blockout encore visibles (BO_*) : planches brutes (plafond sous le toit)."""
    n = 0
    for o in bpy.data.objects:
        if o.type == "MESH" and not o.get("masquer_unity") and any(s.material and s.material.name.startswith("BO_") for s in o.material_slots):
            for s in o.material_slots:
                if s.material and s.material.name.startswith("BO_"):
                    s.material = materiaux.materiau("planches_brutes")
            uv_monde(o, materiaux.BIB["planches_brutes"][2])
            o["modifie"] = True
            n += 1
    return n


def run():
    g = empty("Remplacements_Blockout")
    ni, nj = interieur(g), jardin(g)
    ni += blockout_restant()
    print("REMPLACEMENTS_OK interieur=%d jardin=%d" % (ni, nj))
