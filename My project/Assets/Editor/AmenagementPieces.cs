using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Aménagement pièce par pièce (audit du 02/12/2026, outil Editor/Tests/AuditPieces.cs) : objets retournés, encastrés,
// écrasés, mal placés, miroirs qui ne reflètent pas. Appelé à la fin de RefonteImport.Corriger(), donc rejoué à chaque
// régénération de Maison.unity. Chaque correction est idempotente : relancer le menu ne déplace rien une deuxième fois.
// Les objets sont retrouvés par nom au plus près de leur position d'origine OU de leur position corrigée.
public static class AmenagementPieces
{
    static readonly List<string> journal = new List<string>();

    [MenuItem("Horreur/Refonte/Aménager les pièces (scène ouverte)")]
    public static void Appliquer()
    {
        journal.Clear();
        // Pas de ciel la nuit, mais les reflets restaient en mode « Skybox » : toutes les surfaces lisses (miroirs des portes
        // d'armoire, vernis) reflétaient un ciel de jour clair en pleine maison sombre. Reflet d'environnement noir.
        if (RenderSettings.defaultReflectionMode != UnityEngine.Rendering.DefaultReflectionMode.Custom || RenderSettings.customReflectionTexture != null)
        {
            RenderSettings.defaultReflectionMode = UnityEngine.Rendering.DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = null;
            Note("Éclairage : reflets du ciel de jour supprimés (surfaces brillantes)");
        }
        RetablirEchelle();
        Physics.SyncTransforms();
        Lits();
        Armoires();
        Miroirs();
        Entree();
        Abri();
        Jardin();
        // Planches qui craquent : bande unie du blockout (sans texture) posée sur les parquets modélisés, visible comme un
        // reste de prototype. Le craquement (CreakyBoard) ne dépend pas du rendu : on garde le piège, invisible.
        int planches = 0;
        foreach (var cb in Object.FindObjectsByType<CreakyBoard>(FindObjectsInactive.Include))
            if (cb.TryGetComponent<MeshRenderer>(out var mr) && mr.enabled) { mr.enabled = false; planches++; }
        if (planches > 0) Note("Planches qui craquent : " + planches + " bandes du blockout masquées (le craquement reste)");
        // Toiles d'araignée d'angle : posées pour un plafond à sol+3 alors que la dalle commence à sol+2,8. Le haut dépassait
        // de 8 cm dans le sol de l'étage du dessus (coins de l'entrée, des chambres...). On les colle sous la dalle.
        int toiles = 0;
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
        {
            if (!t.name.StartsWith("Toile_Araignee") || t.parent == null || t.parent.name != "Refonte_Props") continue;
            var rs = t.GetComponentsInChildren<Renderer>(true);
            if (rs.Length == 0) continue;
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            float plafond = Mathf.Round((b.max.y + .2f) / 3f) * 3f - .2f;   // dessous de dalle : -0,2 / 2,8 / 5,8 / 8,8
            float dy = plafond + .01f - b.max.y;
            if (dy < -.02f) { t.position += Vector3.up * dy; toiles++; }
        }
        if (toiles > 0) Note("Toiles d'araignée : " + toiles + " collées sous la dalle (dépassaient dans l'étage du dessus)");
        Salon();
        Muraux();
        SalleAManger();
        Cuisine();
        Chambres();
        Rangements();
        SortirPortes();
        Physics.SyncTransforms();
        Facades();
        Coiffeuses();
        Griffures();
        PeauDeLoup();
        PlancherEventre();
        SeuilEntree();
        Lustres();
        Lambeaux();
        Voiles();
        ModelesDeJeu();
        HerbeAbri();
        PointsLibres();   // en dernier : les meubles sont à leur place
        Physics.SyncTransforms();
        Decoller();
        Physics.SyncTransforms();
        Reposer();
        Physics.SyncTransforms();
        Corrections0712.Appliquer(journal);   // retours joueur du 07/12/2026
        Physics.SyncTransforms();
        EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        Lumieres();
        Debug.Log("[Aménagement] " + journal.Count + " corrections :\n" + string.Join("\n", journal));
    }

    // La peau de loup rend comme une découpe en carton collée au plafond (retour joueur du 04/12/2026) : masquée.
    public static void PeauDeLoup()
    {
        foreach (var r in Object.FindObjectsByType<MeshRenderer>())
            if (r.name == "Peau_Loup_Mesh" && r.enabled) { r.enabled = false; Note("Peau de loup masquée"); }
    }

    // Planchers éventrés : un rectangle noir avec des lattes qui flottent dessus (retour joueur du 04/12/2026) : masqués.
    public static void PlancherEventre()
    {
        foreach (var t in Object.FindObjectsByType<Transform>())
        {
            if (t.name != "Plancher_Trous" && t.name != "Plancher_Lattes") continue;
            foreach (var r in t.GetComponentsInChildren<Renderer>()) r.enabled = false;
            foreach (var c in t.GetComponentsInChildren<Collider>()) c.enabled = false;
            Note(t.name + " masqué");
        }
    }

    // Fente entre le plancher de l'entrée et le porche : on voyait le ciel sous la porte. Planche de seuil juste sous le sol.
    public static void SeuilEntree()
    {
        if (GameObject.Find("Seuil_Entree") != null) return;
        var bois = Object.FindObjectsByType<MeshRenderer>().FirstOrDefault(r => r.name == "Auvent_Bois");
        var seuil = GameObject.CreatePrimitive(PrimitiveType.Cube);
        seuil.name = "Seuil_Entree";
        seuil.transform.position = new Vector3(.09f, -.13f, -7.25f);
        seuil.transform.localScale = new Vector3(1.4f, .2f, 1f);
        if (bois != null) seuil.GetComponent<Renderer>().sharedMaterial = bois.sharedMaterial;
        Note("Entrée : fente sous la porte bouchée");
    }

    // Lumières de la maison trop faibles (retour joueur du 04/12/2026) : puissance x3, portée x1,4. Une seule fois.
    public static void Lumieres()
    {
        if (GameObject.Find("Lumieres_Renforcees") != null) return;
        int n = 0;
        foreach (var l in Object.FindObjectsByType<Light>(FindObjectsInactive.Include))
        {
            if (l.type == LightType.Directional || l.GetComponentInParent<PlayerController>(true) != null) continue;
            l.intensity *= 3f; l.range *= 1.4f; n++;
        }
        new GameObject("Lumieres_Renforcees");
        Note(n + " lumières renforcées");
    }

    // ---------- Toutes les pièces ----------

    // Les 5 lits-cachettes : le modèle 3D était tourné à l'envers (oreillers au milieu de la pièce, pied contre le mur).
    // La tête de lit du blockout (TeteDeLit, contre le mur) donne le bon sens.
    static void Lits()
    {
        foreach (var lit in Object.FindObjectsByType<HidingSpot>(FindObjectsInactive.Include).Select(h => h.transform).Where(t => t.name.StartsWith("Cachette_Lit")))
        {
            var tete = lit.Find("TeteDeLit");
            var modele = lit.Cast<Transform>().FirstOrDefault(c => c.name.StartsWith("Modele_Cachette_Lit"));
            if (tete == null || modele == null) continue;
            var c = B(modele).center;
            // côté le plus haut du modèle (tête de lit, oreillers) : il doit être du côté de TeteDeLit
            var haut = CoteHaut(modele, .75f);
            if (Vector3.Dot(Plat(haut), Plat(tete.position - c)) < 0f)
            {
                modele.RotateAround(c, Vector3.up, 180f);
                Note(lit.name + " : lit remis à l'endroit (tête contre le mur)");
            }
        }
    }

    // Les 12 armoires-cachettes : le modèle 3D avait les portes contre le mur (dos de l'armoire vers la pièce)
    static void Armoires()
    {
        foreach (var h in Object.FindObjectsByType<HidingSpot>(FindObjectsInactive.Include).Where(h => h.name.StartsWith("Cachette_Armoire")))
        {
            var rs = h.GetComponentsInChildren<Renderer>(true);
            var corps = rs.FirstOrDefault(r => r.name.StartsWith("Armoire"));
            var portes = rs.Where(r => r.name.StartsWith("porte")).ToList();
            if (corps == null || portes.Count == 0) continue;
            var c = corps.bounds.center;
            var d = Plat(portes.Aggregate(Vector3.zero, (s, r) => s + r.bounds.center) / portes.Count - c).normalized;
            if (Mur(h.transform, c, d) < Mur(h.transform, c, -d))
            {
                // on tourne le modèle seulement : le point de cachette et les collisions du blockout restent en place
                var modele = h.transform.Cast<Transform>().First(t => t.name.StartsWith("Modele_Cachette_Armoire"));
                modele.RotateAround(c, Vector3.up, 180f);
                Note(h.name + " : armoire retournée, portes vers la pièce");
            }
        }
    }

    // distance du premier obstacle (hors l'objet lui-même) dans la direction d, à mi-hauteur
    static float Mur(Transform soi, Vector3 c, Vector3 d)
    {
        float best = 99f;
        foreach (var hit in Physics.RaycastAll(c + Vector3.up * .5f, d, 3f, ~0, QueryTriggerInteraction.Ignore))
            if (!hit.collider.transform.IsChildOf(soi)) best = Mathf.Min(best, hit.distance);
        return best;
    }

    // Miroirs : le miroir ovale décoratif (prop Miroir_Mural) n'avait pas de glace qui reflète ; le miroir de la salle de bain
    // chevauchait la fenêtre condamnée, au-dessus de la baignoire : déplacé au-dessus du lavabo.
    static void Miroirs()
    {
        var modeleGlace = Object.FindObjectsByType<MirrorSurface>(FindObjectsInactive.Include).FirstOrDefault();
        foreach (Transform p in Racine("Refonte_Props"))
        {
            if (!p.name.StartsWith("Miroir_Mural") || p.Find("Glace_Ovale") != null || modeleGlace == null) continue;
            var b = B(p);
            // axe mince = perpendiculaire au mur ; côté mur = celui où un rayon touche la structure tout de suite
            var axe = b.size.x < b.size.z ? Vector3.right : Vector3.forward;
            var versMur = Physics.Raycast(b.center, axe, .25f, ~0, QueryTriggerInteraction.Ignore) ? axe : -axe;
            var g = new GameObject("Glace_Ovale");
            g.transform.SetParent(p, false);
            g.transform.position = b.center - versMur * (Vector3.Dot(b.extents, Abs(versMur)) + .002f);
            g.transform.rotation = Quaternion.LookRotation(versMur, Vector3.up);   // face visible (-Z local) côté pièce
            float larg = Vector3.Dot(b.size, Abs(Vector3.Cross(versMur, Vector3.up)));
            g.transform.localScale = Vector3.one;
            g.transform.localScale = new Vector3(larg * .78f / p.lossyScale.x, b.size.y * .82f / p.lossyScale.y, 1f / p.lossyScale.z);
            // l'échelle d'un enfant du FBX (rotation 90° en X) : on la fixe en monde
            var monde = new Vector3(larg * .78f, b.size.y * .82f, 1f);
            g.transform.SetParent(null, true);
            g.transform.localScale = monde;
            g.transform.SetParent(p, true);
            g.AddComponent<MeshFilter>().sharedMesh = modeleGlace.GetComponent<MeshFilter>().sharedMesh;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = MateriauOvale(modeleGlace.GetComponent<Renderer>().sharedMaterial);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            g.AddComponent<MirrorSurface>();
            GameObjectUtility.SetStaticEditorFlags(g, 0);
            Note(p.name + " : glace ovale qui reflète ajoutée");
        }

        // Salle de bain : mur nord (au-dessus de la baignoire, sur la fenêtre condamnée) -> mur ouest, au-dessus du lavabo
        var sdb = T("Miroir_SalleDeBain", new Vector3(.7f, 4.5f, 6.82f), new Vector3(-2.38f, 4.85f, 5.98f), racineExclue: "Refonte_Visuels");
        var glace = sdb ? sdb.Find("Glace") : null;
        if (glace != null && Vector3.Dot(-glace.forward, Vector3.back) > .7f)
        {
            var c = glace.position;
            var cible = new Vector3(-2.38f, 4.85f, 5.98f);
            var lot = new List<Transform> { sdb };
            // cadre et dos du miroir venus de la refonte (maillages au pivot à l'origine), et la copie masquée
            foreach (var t in Object.FindObjectsByType<Transform>().Where(t => t.root.name == "Refonte_Visuels" && t.GetComponent<Renderer>()
                         && (t.name.StartsWith("Miroir_") || t.name.StartsWith("Glace")) && (t.GetComponent<Renderer>().bounds.center - c).magnitude < .4f))
                lot.Add(t);
            foreach (var t in lot)
            {
                t.RotateAround(c, Vector3.up, -90f);
                t.position += cible - c;
            }
            Note("Miroir_SalleDeBain : déplacé au-dessus du lavabo (" + lot.Count + " pièces)");
        }
    }

    // ---------- Entrée ----------
    static void Entree()
    {
        // Les deux porte-manteaux rentraient de 20 cm dans le mur
        Poser("Modele_PorteManteau", new Vector3(-2.03f, 0f, .65f), new Vector3(-2.03f, 0f, .42f));
        Poser("Portemanteau_0", new Vector3(-2.10f, 0f, -4.85f), new Vector3(-1.88f, 0f, -4.85f));
        Masquer(T("Modele_Parapluie", new Vector3(-.35f, 0f, -3.65f)), "parapluie debout tout seul au milieu du tapis, doublon de celui près de la porte");
        // Couloir presque vide (tapis, porte-manteaux) : banc à chaussures sous le miroir ovale, mur est
        Ajouter("Assets/Props/Entree/Banc_Entree/Banc_Entree.fbx", "Banc_Entree_0", new Vector3(.6f, 0f, -3.25f), 90f, true);
        // Paire de valenki seule au milieu du couloir, sur le passage : rangée contre le mur, au bout du banc
        Poser("Valenki_1", new Vector3(-.25f, 0f, -1.14f), new Vector3(.72f, 0f, -4.05f));
        // Griffures sur papier peint damassé vert : posées dans la cave contre le flanc de l'escalier (béton, aucun papier
        // peint). Même papier que l'entrée : on les met au mur est, au bout du couloir, face au joueur qui entre.
        var griffes = T("Griffures_Mur_0.003", new Vector3(7.45f, -2.9f, 5.42f), new Vector3(.75f, 0f, -1f));
        if (griffes)
        {
            griffes.rotation = Quaternion.Euler(90f, 90f, 0f);   // comme celles du palier : face vers l'ouest
            PoserA(griffes, new Vector3(.93f - B(griffes).extents.x, .1f, -1f));
            Note(griffes.name + " : déplacé de la cave (flanc d'escalier) au mur est de l'entrée");
        }
    }

    // ---------- Abri de jardin ----------
    // Il ne contenait que l'armoire-cachette (mur ouest). Porte au mur est : on laisse le passage et l'armoire dégagés.
    static void Abri()
    {
        var etabli = Ajouter("Assets/Props/Sous_Sol/Etabli/Etabli.fbx", "Etabli_Abri", new Vector3(-19.6f, 0f, 18.3f), 0f, true);
        // panneau du fond (partie haute) contre le mur sud
        if (etabli && CoteHaut(etabli, .7f).z > 0f) etabli.RotateAround(B(etabli).center, Vector3.up, 180f);
        if (etabli) PoserA(etabli, new Vector3(-19.6f, 0f, 17.8f + B(etabli).extents.z + .02f));
        var outils = Ajouter("Assets/Props/Jardin/Outils_Abri/Outils_Abri.fbx", "Outils_Abri_0", new Vector3(-19.5f, .55f, 21.12f), 180f, false);
        Ajouter("Assets/Props/Jardin/Sacs_Jute/Sacs_Jute.fbx", "Sacs_Jute_Abri", new Vector3(-21.08f, 0f, 18.12f), 0f, true);
        Poser("Sacs_Jute_Abri", new Vector3(-21.08f, 0f, 18.12f), new Vector3(-20.86f, 0f, 19.7f));   // sinon coincés entre le mur et l'établi
        Ajouter("Assets/Props/Jardin/Arrosoir/Arrosoir.fbx", "Arrosoir_Abri", new Vector3(-17.95f, 0f, 20.85f), 35f, false);
        Ajouter("Assets/Props/Sous_Sol/Bidon_Essence/Bidon_Essence.fbx", "Bidon_Essence_Abri", new Vector3(-18.35f, 0f, 18.05f), 10f, false);
    }

    // ---------- Jardin ----------
    const float BordJardin = 22.95f;   // clôtures ; le terrain (Sol_Jardin) s'arrête à 23,1 m, au-delà c'est le vide

    static void Jardin()
    {
        // Voiture abandonnée : modèle à moitié taille (2,2 m de long dans une collision de 4,2 m) et en l'air de 30 cm
        var voiture = GameObject.Find("Zone_Jardin/Environnement/Decor/Car/Modele_Car");
        if (voiture)
        {
            var car = voiture.transform.parent;
            // boîte réelle dans le repère de « Car » (sommets : la boîte du rendu de la vitre est fausse, elle descend au sol)
            Bounds Vraie()
            {
                var bb = new Bounds(); bool f = false;
                foreach (var mf in voiture.GetComponentsInChildren<MeshFilter>())
                    foreach (var v in mf.sharedMesh.vertices)
                    {
                        var p = car.InverseTransformPoint(mf.transform.TransformPoint(v));
                        if (f) bb.Encapsulate(p); else { bb = new Bounds(p, Vector3.zero); f = true; }
                    }
                return bb;
            }
            var b = Vraie();
            float k = 4.2f / b.size.z;
            if (Mathf.Abs(k - 1f) > .02f) { voiture.transform.localScale *= k; Note("Voiture : taille réelle (" + b.size.z.ToString("F1") + " → 4,2 m de long)"); b = Vraie(); }
            var ecart = new Vector3(b.center.x, b.min.y, b.center.z);
            if (ecart.magnitude > .02f) { voiture.transform.position -= car.TransformVector(ecart); Note("Voiture : posée au sol, dans sa collision"); }
        }
        // Clôtures : trous à côté des portails (segments jamais créés dans Blender) → segment voisin copié et ajusté
        Boucher("Grillage_Est", true, "Est");
        Boucher("Grillage_Ouest", true, null);
        Boucher("Grillage_Arriere", false, "Arriere");
        Boucher("Cloture_Avant", false, "Avant");
        // Limites : les clôtures n'ont aucune collision et le terrain s'arrête juste derrière → murs invisibles (portails compris)
        var env = GameObject.Find("Zone_Jardin/Environnement");
        if (env && !env.transform.Find("Limites_Jardin"))
        {
            var lim = new GameObject("Limites_Jardin");
            lim.transform.SetParent(env.transform, false);
            for (int i = 0; i < 4; i++)
            {
                var m = new GameObject("Limite_" + i);
                m.transform.SetParent(lim.transform, false);
                bool nordSud = i < 2;
                float s = i % 2 == 0 ? 1f : -1f;
                m.transform.position = nordSud ? new Vector3(0f, 2f, s * (BordJardin + .15f)) : new Vector3(s * (BordJardin + .15f), 2f, 0f);
                m.AddComponent<BoxCollider>().size = nordSud ? new Vector3(2f * BordJardin + .6f, 4f, .3f) : new Vector3(.3f, 4f, 2f * BordJardin + .6f);
                GameObjectUtility.SetStaticEditorFlags(m, StaticEditorFlags.NavigationStatic);
            }
            Note("Jardin : limites invisibles le long des 4 clôtures (on pouvait sortir et tomber dans le vide)");
        }
    }

    // comble les trous d'un côté du jardin (segments + piliers + battants de portail) avec des copies d'un segment
    static void Boucher(string prefixe, bool selonZ, string portail)
    {
        var props = Racine("Refonte_Props");
        var segs = props.Cast<Transform>().Where(t => t.gameObject.activeSelf && t.name.StartsWith(prefixe)).ToList();
        if (segs.Count == 0) return;
        float Axe(Vector3 v) => selonZ ? v.z : v.x;
        var pleins = segs.Select(t => { var b = B(t); return (Axe(b.min), Axe(b.max)); }).ToList();
        if (portail != null)
        {
            foreach (var t in props.Cast<Transform>().Where(t => t.gameObject.activeSelf && t.name.StartsWith("Pilier_Pierre_Portail_" + portail)))
            { var b = B(t); pleins.Add((Axe(b.min), Axe(b.max))); }
            var p = GameObject.Find("Zone_Jardin/Environnement/Portails/Portail_" + portail);
            if (p) foreach (var r in p.GetComponentsInChildren<Renderer>()) if (r.enabled) pleins.Add((Axe(r.bounds.min), Axe(r.bounds.max)));
        }
        pleins.Sort((a, c) => a.Item1.CompareTo(c.Item1));
        float fin = -BordJardin;
        var trous = new List<(float, float)>();
        // les jours de 30 à 50 cm entre panneaux font partie de la palissade abîmée : seuls les vrais trous sont comblés
        foreach (var (a, c) in pleins) { if (a - fin > .7f) trous.Add((fin, a)); fin = Mathf.Max(fin, c); }
        if (BordJardin - fin > .7f) trous.Add((fin, BordJardin));
        foreach (var (a, c) in trous)
        {
            float m = (a + c) / 2f;
            var src = segs.OrderBy(t => Mathf.Abs(Axe(B(t).center) - m)).First();
            var copie = Object.Instantiate(src.gameObject, props).transform;
            copie.name = prefixe + "_Comble_" + m.ToString("F0");
            var bs = B(src);
            float l = Axe(bs.size);
            // axe local de la longueur du segment
            int ax = Enumerable.Range(0, 3).OrderByDescending(i => Mathf.Abs(Axe(src.TransformVector(new Vector3(i == 0 ? 1 : 0, i == 1 ? 1 : 0, i == 2 ? 1 : 0))))).First();
            var sc = copie.localScale; sc[ax] *= (c - a + .1f) / l; copie.localScale = sc;
            var bc = B(copie);
            var d = new Vector3(0f, bs.min.y - bc.min.y, 0f);
            if (selonZ) d.z = m - bc.center.z; else d.x = m - bc.center.x;
            d += selonZ ? new Vector3(bs.center.x - bc.center.x, 0f, 0f) : new Vector3(0f, 0f, bs.center.z - bc.center.z);
            copie.position += d;
            Note(copie.name + " : clôture complétée (trou de " + (c - a).ToString("F1") + " m)");
        }
    }

    // ajoute un prop (une seule fois) sous Refonte_Props, pied posé en « pied », tourné de « angleY » degrés
    static Transform Ajouter(string fbx, string nom, Vector3 pied, float angleY, bool collision)
    {
        var props = Racine("Refonte_Props");
        if (props.Find(nom)) return null;
        var modele = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
        if (modele == null) { Debug.LogWarning("[Aménagement] modèle introuvable : " + fbx); return null; }
        var go = RefonteImport.InstancierProp(modele, props, nom, pied, Quaternion.Euler(0f, angleY, 0f), 1f, 0f);
        if (collision) RefonteImport.AjouterCollision(go, "boite");
        Note(nom + " : ajouté");
        return go.transform;
    }

    // ---------- Salon ----------
    static void Salon()
    {
        // Lampadaire d'angle : son abat-jour mordait sur le miroir du rituel (mur ouest) -> poussé dans le coin
        // (tourné d'un quart de tour : son bras le rend plus large que profond)
        var lamp = T("Lampadaire_0", new Vector3(-9.46f, 0f, -6.22f), new Vector3(-9.4f, 0f, -6.45f));
        if (lamp && B(lamp).size.z > B(lamp).size.x)
        {
            lamp.RotateAround(B(lamp).center, Vector3.up, 90f);
            PoserA(lamp, new Vector3(-9.85f + B(lamp).extents.x, 0f, -6.45f));
            Note("Lampadaire_0 : tourné et poussé dans le coin (cachait le miroir du salon)");
        }
        // Horloge comtoise contre le mur sud : elle montrait son dos (cadran et porte côté mur)
        var horloge = T("Horloge_Comtoise_0", new Vector3(-4.05f, .21f, -6.6f));
        if (horloge)
        {
            var porte = horloge.GetComponentsInChildren<Transform>().FirstOrDefault(x => x.name == "porte_Mesh");
            var c = B(horloge).center;
            if (porte && Vector3.Dot(Plat(R(porte).center - c), Vector3.forward) < 0f)
            {
                horloge.RotateAround(c, Vector3.up, 180f);
                Note("Horloge_Comtoise_0 : retournée, cadran vers la pièce");
            }
        }
        // Deuxième horloge comtoise, enfoncée de 11 cm dans le plancher à côté de la porte : doublon retiré
        Masquer(T("Modele_HorlogeComtoise", new Vector3(-7.86f, .12f, .64f)), "doublon de l'horloge, enfoncé dans le sol");

        // Fauteuil planté devant la télé, dos à l'écran : déplacé sur le côté et tourné vers la télé
        var tele = new Vector3(-6f, 0f, -6.4f);
        var f1 = T("Modele_Fauteuil", new Vector3(-6.23f, 0f, -5.14f), new Vector3(-4.05f, 0f, -4.75f));
        if (f1) { Orienter(f1, tele); PoserA(f1, new Vector3(-4.05f, 0f, -4.75f)); Note("Modele_Fauteuil : sorti de devant la télé, tourné vers elle"); }
        var f2 = T("Modele_Fauteuil", new Vector3(-7.96f, 0f, -3.65f));
        if (f2) { Orienter(f2, tele); Note("Modele_Fauteuil (ouest) : tourné vers la télé"); }
        var coussin = T("Coussin_Sol_Coussin.001", new Vector3(-4.63f, 0f, -4.59f), new Vector3(-7.4f, 0f, -.9f), racineExclue: "");
        if (coussin) PoserA(coussin, new Vector3(-7.4f, 0f, -.9f));

        // Table basse collée au mur ouest, loin du canapé : devant le canapé, avec ce qui est posé dessus
        var tb = T("Modele_TableBasse", new Vector3(-8.99f, 0f, -2.61f), new Vector3(-5.75f, 0f, -3.55f));
        if (tb) { DeplacerAvecCharge(tb, new Vector3(-5.75f, 0f, -3.55f)); Note("Modele_TableBasse : devant le canapé"); }

        // Télé : le modèle était penché de 25° et l'écran qui grésille (TvStatic) était masqué -> télé droite, écran visible
        Tele();
    }

    static void Tele()
    {
        var m = T("Modele_PH_Tele", new Vector3(-6f, .11f, -6.41f));
        var mesh = m ? m.Find("Television_Mesh") : null;
        var ecran = GameObject.Find("PH_Tele_Ecran");
        if (mesh == null || ecran == null) return;
        // Pose du FBX (racine -90° X, maillage (25, 10, 0)) = télé droite, façade vers -Z : juste un demi-tour vers la pièce.
        var fbx = PrefabUtility.GetCorrespondingObjectFromOriginalSource(m.gameObject);
        var droit = Quaternion.Euler(25f, 10f, 0f);
        var face = Quaternion.Euler(0f, 180f, 0f) * (fbx != null ? fbx.transform.rotation : Quaternion.Euler(90f, 0f, 0f));
        if (Quaternion.Angle(m.rotation, face) > .5f || Quaternion.Angle(mesh.localRotation, droit) > .5f)
        {
            m.rotation = face;
            mesh.localRotation = droit;
            var vase = m.Find("Television_Verre");
            if (vase) vase.gameObject.SetActive(true);
            PoserA(m, new Vector3(-6f, 0f, -6.42f));
            Note("Télévision : droite, écran face à la pièce");
        }
        // Le cube « écran » du blockout reste masqué : c'est l'image du modèle qui grésille (TvStatic).
        var r = ecran.GetComponent<Renderer>();
        r.enabled = false;
        var tv = UnityEngine.Object.FindFirstObjectByType<TvStatic>();
        if (tv != null)
        {
            var so = new SerializedObject(tv);
            so.FindProperty("screen").objectReferenceValue = mesh.GetComponent<Renderer>();
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    // ---------- Objets muraux devant les fenêtres ----------
    static void Muraux()
    {
        // tableaux du blockout accrochés pile au milieu d'une fenêtre (chambre 3, chambre d'enfant)
        Masquer(T("Modele_PH_Tableau_4", new Vector3(-6f, 4.15f, 6.82f)), "tableau accroché devant la fenêtre");
        Masquer(T("Modele_PH_Tableau_5", new Vector3(6f, 7.15f, 6.82f)), "tableau accroché devant la fenêtre");
        // salon, mur sud : un tableau mordait sur la fenêtre, un autre était caché derrière la peau de loup
        Masquer(T("Tableau_Cerf_0.003", new Vector3(-8.65f, 1.3f, -6.82f)), "caché derrière la peau de loup");
        Glisser("Tableau_Femme_0.004", new Vector3(-6.75f, 1.23f, -6.82f), new Vector3(-7.55f, 1.6f, -6.82f));
        // salon, mur ouest : fusil accroché devant la fenêtre -> au-dessus de la commode
        Glisser("Fusil_Mural_0", new Vector3(-9.78f, 1.5f, -3.25f), new Vector3(-9.78f, 1.8f, -1.45f));
        // chambre d'enfant : débordait de 7 cm sur la fenêtre
        Glisser("Tableau_Femme_0.002", new Vector3(5.05f, 7.23f, 6.82f), new Vector3(4.92f, 7.6f, 6.82f));
    }

    // place le centre d'un objet mural en « centre » (position d'origine ou déjà corrigée)
    static void Glisser(string nom, Vector3 origine, Vector3 centre)
    {
        var t = T(nom, origine, new Vector3(centre.x, origine.y, centre.z));
        if (t == null) return;
        var d = centre - B(t).center;
        if (d.sqrMagnitude < 1e-4f) return;
        t.position += d;
        Note(nom + " : déplacé en " + centre.ToString("F2"));
    }

    // ---------- Salle à manger ----------
    static void SalleAManger()
    {
        // Deux chaises du blockout écrasées à mi-hauteur (52 cm) : retirées
        Masquer(T("Modele_Chaise", new Vector3(.75f, 0f, 5.48f)), "chaise écrasée (52 cm)");
        Masquer(T("Modele_Chaise", new Vector3(.94f, 0f, 4.77f)), "chaise écrasée (52 cm)");
        // Table dressée (6 assiettes) sans aucune chaise : les chaises alignées contre le mur viennent autour de la table
        var table = new Vector3(-5.5f, 0f, 4f);
        Chaise("Chaise_1", new Vector3(-2.35f, 0f, 6.58f), new Vector3(-6.05f, 0f, 3.05f), table, 4f);
        Chaise("Chaise_0.002", new Vector3(1.58f, 0f, 6.58f), new Vector3(-4.95f, 0f, 2.95f), table, -7f);
        Chaise("Chaise_2", new Vector3(3.42f, 0f, 6.58f), new Vector3(-6.05f, 0f, 5.0f), table, -3f);
        Chaise("Modele_Chaise", new Vector3(-2.29f, 0f, 5.92f), new Vector3(-4.85f, 0f, 5.15f), table, 18f);   // reculée, de travers
        // une chaise renversée au bout de la table (dispute, départ précipité) ; une autre renversée de trop retirée
        var rv = T("Chaise_Renversee_3", new Vector3(-3.35f, 0f, 2.65f), new Vector3(-3.95f, 0f, 3.65f));
        if (rv) PoserA(rv, new Vector3(-3.95f, 0f, 3.65f));
        Masquer(T("Chaise_Renversee_1.001", new Vector3(-.45f, 0f, 3.25f)), "troisième chaise renversée au même endroit");
        // Lambeaux de papier peint pendus devant le miroir du rituel (mur nord) : glissés à droite, sur le mur nu
        Poser("Papier_Peint_Lambeaux_2.001", new Vector3(-5.05f, .15f, 6.69f), new Vector3(-2.85f, .15f, 6.69f));
    }

    // ---------- Cuisine ----------
    static void Cuisine()
    {
        // Tabourets et chaises éparpillés au milieu de la pièce, loin de toute table : rangés autour des deux tables
        var tc = new Vector3(7.96f, 0f, -3.5f);   // table de cuisine (bocaux)
        var tt = new Vector3(6.04f, 0f, -5.07f);  // table de travail (hachoir, marmite)
        Chaise("Tabouret_0", new Vector3(4.15f, 0f, -2.65f), new Vector3(7.3f, 0f, -3.15f), tc, 0f);
        Chaise("Tabouret_3", new Vector3(3.95f, 0f, -3.75f), new Vector3(7.28f, 0f, -3.95f), tc, 0f);
        Chaise("Tabouret_2", new Vector3(4.85f, 0f, -1.55f), new Vector3(7.96f, 0f, -4.55f), tc, 0f);   // bout de la table (avant 8,65 ; -3,3 : bouchait la porte du jardin)
        Chaise("Tabouret_1", new Vector3(4.25f, 0f, -5.25f), new Vector3(5.35f, 0f, -5.3f), tt, 0f);
        Chaise("Modele_Chaise", new Vector3(6f, 0f, -1.25f), new Vector3(6.75f, 0f, -4.85f), tt, 10f);
        Chaise("Modele_Chaise", new Vector3(4.8f, 0f, -3.23f), new Vector3(6.1f, 0f, -3.95f), tt, -12f);
        // Placard mural du blockout accroché seul sur le mur ouest (doublon des placards de la refonte, cachait la fenêtre une fois déplacé)
        Masquer(T("Modele_PlacardHaut", new Vector3(2.86f, 1.5f, -3.48f), new Vector3(6.0f, 1.5f, -6.8f)), "placard mural en double");
        // Cuisinière dans l'angle nord-est, four contre le mur nord : dos au mur est (les autres meubles : passe Facades)
        Facade("Modele_Cuisiniere", new Vector3(9.17f, 0f, .49f), Vector3.left);
    }

    static void Facade(string nom, Vector3 origine, Vector3 avant)
    {
        var t = T(nom, origine);
        if (t != null) Facade(t, avant);
    }

    // tourne un meuble pour que ses portes / tiroirs regardent « avant », puis colle son dos au mur derrière lui
    static void Facade(Transform t, Vector3 avant)
    {
        var rs = t.GetComponentsInChildren<Renderer>().Where(r => r.enabled).ToList();
        var corps = rs.OrderByDescending(r => r.bounds.size.sqrMagnitude).First();
        var portes = rs.Where(r => r.name.StartsWith("porte") || r.name.StartsWith("tiroir")).ToList();
        if (portes.Count == 0) { Debug.LogWarning("[Aménagement] " + t.name + " : pas de porte"); return; }
        var c = corps.bounds.center;
        var d = Plat(portes.Aggregate(Vector3.zero, (s, r) => s + r.bounds.center) / portes.Count - c);
        if (d.sqrMagnitude < 1e-4f) return;
        float a = Mathf.Round(Vector3.SignedAngle(d, avant, Vector3.up) / 90f) * 90f;   // façades alignées sur les murs
        if (Mathf.Abs(a) > .5f) { t.RotateAround(c, Vector3.up, a); Note(t.name + " : façade tournée vers la pièce"); }
        // dos au mur
        var b = B(t);
        float mur = MurSeul(t, b.center, -avant);
        float ecart = mur - Mathf.Abs(Vector3.Dot(b.extents, Abs(avant))) - .01f;
        if (mur < 3f && Mathf.Abs(ecart) > .02f) t.position -= avant * ecart;
    }

    // Tous les meubles à portes / tiroirs collés à un mur : façade vers la pièce (une dizaine montés à l'envers : commodes,
    // chevets, console, enfilade, frigo, boîte à fusibles...). Les armoires-cachettes ont leur propre passe (Armoires).
    static void Facades()
    {
        var faits = new HashSet<GameObject>();
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude))
        {
            if (!(r.name.StartsWith("porte") || r.name.StartsWith("tiroir"))) continue;
            var go = PrefabUtility.GetOutermostPrefabInstanceRoot(r.gameObject);
            if (go == null || !faits.Add(go)) continue;
            var t = go.transform;
            if (t.root.name == "Refonte_Visuels" || t.root.name.StartsWith("AUDIT") || t.GetComponentInParent<HidingSpot>() != null) continue;
            if (t.name == "Modele_Coiffeuse") continue;   // passe Coiffeuses (le tabouret fausse le centre du meuble)
            var b = B(t);
            Vector3 mur = Vector3.zero; float best = .3f;   // mur à moins de 30 cm du meuble
            foreach (var d in new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right })
            {
                float ecart = MurSeul(t, b.center, d) - Mathf.Abs(Vector3.Dot(b.extents, Abs(d)));
                if (ecart < best) { best = ecart; mur = d; }
            }
            if (mur != Vector3.zero) Facade(t, -mur);
        }
    }

    // Coiffeuses des 3 chambres : montées triptyque et tabouret contre le mur, on ne voyait que le dos des miroirs.
    // Facades ne le voit pas (le tabouret décale le centre du meuble) : on se fie aux volets du triptyque, qui vont côté mur.
    static void Coiffeuses()
    {
        foreach (var t in Object.FindObjectsByType<Transform>().Where(x => x.name == "Modele_Coiffeuse").ToList())
        {
            var volets = t.GetComponentsInChildren<Renderer>().Where(r => r.name.StartsWith("volet")).ToList();
            if (volets.Count == 0) continue;
            var b = B(t);
            Vector3 mur = Vector3.zero; float best = .3f;
            foreach (var d in new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right })
            {
                float e = MurSeul(t, b.center, d) - Mathf.Abs(Vector3.Dot(b.extents, Abs(d)));
                if (e < best) { best = e; mur = d; }
            }
            if (mur == Vector3.zero) continue;
            var v = volets.Aggregate(Vector3.zero, (s, r) => s + r.bounds.center) / volets.Count;
            if (Vector3.Dot(v - b.center, mur) >= 0f) continue;
            t.RotateAround(b.center, Vector3.up, 180f);
            b = B(t);
            float ecart = MurSeul(t, b.center, mur) - Mathf.Abs(Vector3.Dot(b.extents, Abs(mur))) - .01f;
            if (Mathf.Abs(ecart) > .02f && ecart < 1f) t.position += mur * ecart;
            Note(t.name + " (" + t.parent.name + ") : coiffeuse retournée, miroirs et tabouret vers la pièce");
        }
        // Chambre 1 : le miroir mural (celui du rituel, où le vrai loup se reflète) était derrière la coiffeuse, caché par le
        // triptyque. Mur ouest plein (armoire, tableau, machine à coudre) : déplacé au mur est, entre la commode et le chevet.
        DeplacerMiroir("Miroir_Chambre1", new Vector3(-9.82f, 4.5f, -4.5f), new Vector3(-2.6f, 4.5f, -1.75f), 180f);
    }

    // déplace un miroir du blockout avec son cadre et son dos venus de la refonte (maillages proches de la glace)
    static void DeplacerMiroir(string nom, Vector3 origine, Vector3 cible, float angle)
    {
        var m = T(nom, origine, cible, racineExclue: "Refonte_Visuels");
        var glace = m ? m.Find("Glace") : null;
        if (glace == null || (glace.position - origine).magnitude > .3f) return;
        var c = glace.position;
        // collé au mur : 3 cm devant la face du mur trouvé du côté opposé à la glace
        var dos = Quaternion.Euler(0f, angle, 0f) * glace.forward;
        if (Physics.Raycast(cible - dos * .5f, dos, out var hit, 1.5f, ~0, QueryTriggerInteraction.Ignore))
            cible = new Vector3(hit.point.x, cible.y, hit.point.z) - dos * .03f;
        var lot = new List<Transform> { m };
        foreach (var t in Object.FindObjectsByType<Transform>().Where(t => t.root.name == "Refonte_Visuels" && t.GetComponent<Renderer>()
                     && (t.name.StartsWith("Miroir_") || t.name.StartsWith("Glace")) && (t.GetComponent<Renderer>().bounds.center - c).magnitude < .4f))
            lot.Add(t);
        foreach (var t in lot)
        {
            t.RotateAround(c, Vector3.up, angle);
            t.position += cible - c;
        }
        Note(nom + " : déplacé en " + cible.ToString("F2") + " (" + lot.Count + " pièces)");
    }

    // Sous un lustre, l'ampoule nue du blockout faisait une boule par-dessus : masquée (la lumière reste).
    static void Lustres()
    {
        var ampoules = UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).Where(r => r.name == "Ampoule").ToList();
        foreach (var l in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).Where(r => r.name == "Lustre_Mesh"))
            foreach (var a in ampoules)
                if (a.enabled && Plat(a.bounds.center - l.bounds.center).magnitude < .5f && Mathf.Abs(a.bounds.center.y - l.bounds.center.y) < .6f)
                { a.enabled = false; Note(l.transform.parent.name + " : ampoule nue en double masquée"); }
    }

    // Points d'apparition enfouis dans un meuble ou un buisson (objets et coffres au travers) : déplacés
    // à l'endroit libre le plus proche, sur le même sol et sans mur entre les deux.
    static void PointsLibres()
    {
        Physics.SyncTransforms();
        var rendus = UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)
            .Where(r => r.enabled && r.bounds.size.x <= 4f && r.bounds.size.z <= 4f && !r.name.StartsWith("Salissure"))
            .Select(r => r.bounds).ToList();
        var points = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t => t.name.StartsWith("SP_")).OrderBy(t => t.name).ToList();
        // herbe haute (grandes tuiles fusionnées) : un objet posé dedans est invisible
        var herbe = new HashSet<Vector2Int>();
        foreach (var mf in UnityEngine.Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None).Where(m => m.name.StartsWith("Herbe_")))
            foreach (var v in mf.sharedMesh.vertices) { var w = mf.transform.TransformPoint(v); if (w.y > .3f) herbe.Add(Case(w)); }
        bool Degage(Vector3 p) => Libre(p, rendus) && (p.y > 1f || p.y < -1f || !Enumerable.Range(-1, 3).Any(i => Enumerable.Range(-1, 3).Any(j => herbe.Contains(Case(p) + new Vector2Int(i, j)))));
        foreach (var sp in points)
        {
            if (Degage(sp.position)) continue;
            var o = sp.position;
            bool trouve = false;
            for (float d = .25f; d <= (sp.name.Contains("Jardin") ? 16f : 5f) && !trouve; d += .25f)
                for (int a = 0; a < 360 && !trouve; a += 15)
                {
                    var c = o + Quaternion.Euler(0f, a, 0f) * Vector3.forward * d;
                    if (!Degage(c) || points.Any(x => x != sp && (x.position - c).magnitude < 1f)) continue;
                    if (!Physics.Raycast(c + Vector3.up * .5f, Vector3.down, out var sol, .9f, ~0, QueryTriggerInteraction.Ignore) || Mathf.Abs(sol.point.y - (o.y - .1f)) > .2f) continue;
                    var de = o + Vector3.up * 1.2f; var vers = c + Vector3.up * 1.2f;
                    if (Physics.RaycastAll(de, vers - de, d, ~0, QueryTriggerInteraction.Ignore).Any(h => EstMur(h.collider))) continue;
                    sp.position = c; trouve = true;
                }
            Note(sp.name + (trouve ? " : sorti d'un meuble, en " + sp.position.ToString("F2") : " : ENCORE OCCUPÉ"));
        }
    }

    // L'abri n'a pas de plancher : les touffes d'herbe du jardin poussaient au travers, entre les meubles.
    // Copie des tuiles d'herbe sans les brins dont le pied est dans l'abri (murs : 4 x 3 m autour de la charpente).
    static void HerbeAbri()
    {
        var ch = UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).FirstOrDefault(r => r.name == "Abri_Charpente");
        if (ch == null) return;
        var c = ch.bounds.center;
        bool Dedans(Vector3 w) => Mathf.Abs(w.x - c.x) < 2.1f && Mathf.Abs(w.z - c.z) < 1.6f;
        foreach (var mf in UnityEngine.Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None).Where(m => m.name.StartsWith("Herbe_")))
        {
            var src = mf.sharedMesh;
            if (src == null || !src.isReadable || src.name.EndsWith("_sans_abri")) continue;
            var b = mf.GetComponent<Renderer>().bounds;
            if (b.max.x < c.x - 2.1f || b.min.x > c.x + 2.1f || b.max.z < c.z - 1.6f || b.min.z > c.z + 1.6f) continue;
            var v = src.vertices; var m = new Mesh { name = src.name + "_sans_abri", indexFormat = src.indexFormat };
            m.vertices = v; m.normals = src.normals; m.tangents = src.tangents; m.uv = src.uv; m.colors = src.colors;
            m.subMeshCount = src.subMeshCount;
            int retires = 0;
            for (int s = 0; s < src.subMeshCount; s++)
            {
                var t = src.GetTriangles(s); var garde = new List<int>(t.Length);
                for (int i = 0; i < t.Length; i += 3)
                {
                    var w = mf.transform.TransformPoint((v[t[i]] + v[t[i + 1]] + v[t[i + 2]]) / 3f);
                    if (Dedans(w)) { retires++; continue; }
                    garde.Add(t[i]); garde.Add(t[i + 1]); garde.Add(t[i + 2]);
                }
                m.SetTriangles(garde, s);
            }
            if (retires == 0) continue;
            m.RecalculateBounds();
            string chemin = "Assets/Refonte/" + mf.name + "_sans_abri.asset";
            AssetDatabase.DeleteAsset(chemin);
            AssetDatabase.CreateAsset(m, chemin);
            mf.sharedMesh = m;
            Note(mf.name + " : " + retires + " triangles d'herbe retirés de l'abri");
        }
    }

    static Vector2Int Case(Vector3 p) =>new Vector2Int(Mathf.FloorToInt(p.x / .2f), Mathf.FloorToInt(p.z / .2f));

    // place libre pour un coffre (0,8 x 0,5) posé au point
    static bool Libre(Vector3 p, List<Bounds> rendus)
    {
        var boite = new Bounds(p + Vector3.up * .3f, new Vector3(.9f, .46f, .9f));
        if (Physics.CheckBox(boite.center, boite.extents, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore)) return false;
        return !rendus.Any(b => !(b.size.y < .08f && b.max.y < p.y + .1f) && b.Intersects(boite));
    }

    // Lambeaux de papier peint : rectangles d'un autre motif que le mur, lus comme des panneaux flottants.
    // Les murs ont déjà leur papier décollé et leurs trous : retirés.
    static void Lambeaux()
    {
        foreach (var t in Racine("Refonte_Props").Cast<Transform>().Where(x => x.name.StartsWith("Papier_Peint_Lambeaux") && x.gameObject.activeSelf).ToList())
            Masquer(t, "panneau flottant");
    }

    // Calques d'humidité et de coulures : coques posées devant les murs, vues en aplats noirs à bords en escalier
    // (façade) et en voiles translucides (intérieur). Retirés ; auréoles, moisissures et sang restent.
    static void Voiles()
    {
        foreach (var r in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            if (r.enabled && (r.name.StartsWith("Salissure_humidite") || r.name.StartsWith("Salissure_coulure") || r.name == "Salissure_facade"))
            { r.enabled = false; Note(r.name + " : calque masqué"); }
        // serviette de la salle de bain : simple plan blanc à plat, lu comme une feuille de papier posée au sol
        foreach (var r in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            if (r.enabled && r.name == "Serviette_Sol") { r.enabled = false; Note("Serviette_Sol : masquée"); }
        // papier peint : luisant et très plissé, la lampe y dessinait des panneaux gris. Copie mate des matériaux.
        var mats = new Dictionary<Material, Material>();
        foreach (var r in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
        {
            var tab = r.sharedMaterials;
            if (!tab.Any(m => m != null && m.name.StartsWith("V_papier_"))) continue;
            for (int i = 0; i < tab.Length; i++)
            {
                var m = tab[i];
                if (m == null || !m.name.StartsWith("V_papier_") || m.name.EndsWith("_mat")) continue;
                if (!mats.TryGetValue(m, out var mat))
                {
                    string chemin = "Assets/Refonte/" + m.name + "_mat.mat";
                    mat = AssetDatabase.LoadAssetAtPath<Material>(chemin);
                    if (mat == null) { mat = new Material(m); AssetDatabase.CreateAsset(mat, chemin); }
                    else mat.CopyPropertiesFromMaterial(m);
                    mat.SetTexture("metallicRoughnessTexture", null);
                    mat.SetFloat("roughnessFactor", 1f);
                    mat.SetFloat("normalScale", .25f);
                    EditorUtility.SetDirty(mat);
                    mats[m] = mat;
                }
                tab[i] = mat;
            }
            r.sharedMaterials = tab;
        }
        // vitres : le reflet net de la lampe dessinait une « lune » ronde sur chaque carreau
        var verre = AssetDatabase.LoadAssetAtPath<Material>("Assets/Refonte/Verre_Sale_Transparent.mat");
        if (verre != null && verre.HasProperty("_Smoothness")) { verre.SetFloat("_Smoothness", .45f); EditorUtility.SetDirty(verre); }
    }

    // Modèles et bois du socle et des réceptacles (créés en jeu par SpawnManager).
    static void ModelesDeJeu()
    {
        var sm = UnityEngine.Object.FindFirstObjectByType<SpawnManager>();
        if (sm == null) return;
        var so = new SerializedObject(sm);
        so.FindProperty("woodMaterial").objectReferenceValue = AssetDatabase.LoadAllAssetsAtPath("Assets/Refonte/Maison_Refonte.gltf").OfType<Material>().First(m => m.name == "V_bois_sombre");
        so.FindProperty("receptacleModel").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Props/Items_Rituel/Receptacle/Receptacle.fbx");
        var noms = new[] { "grand_mere", "grand_pere", "mere", "pere", "fille_1", "fille_2" }; // ordre de FamilyMember
        var photos = so.FindProperty("photoModels");
        photos.arraySize = noms.Length;
        for (int i = 0; i < noms.Length; i++)
            photos.GetArrayElementAtIndex(i).objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Props/Items_Rituel/Photo_{noms[i]}/Photo_{noms[i]}.fbx");
        so.FindProperty("heldMirrorModel").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Props/Items_Rituel/Miroir_Complet/Miroir_Complet.fbx");
        so.FindProperty("shardModel").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Props/Items_Rituel/Morceau_Miroir_1/Morceau_Miroir_1.fbx");
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // Panneaux de griffures (papier peint lacéré) : montés face griffée contre le mur, on ne voyait que leur dos gris.
    // Retournés vers la pièce et plaqués au mur le plus proche (celui de la cave est sur le flanc de l'escalier).
    static void Griffures()
    {
        foreach (var g in Racine("Refonte_Props").Cast<Transform>().Where(x => x.name.StartsWith("Griffures_Mur") && x.gameObject.activeSelf).ToList())
        {
            var mf = g.GetComponentInChildren<MeshFilter>();
            var r = mf.GetComponent<Renderer>();
            var n = Vector3.zero; foreach (var v in mf.sharedMesh.normals) n += mf.transform.TransformDirection(v);
            n = Plat(n).normalized;
            Vector3 mur = Vector3.zero; float best = 3f;
            foreach (var d in new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right })
            {
                float m = Support(g, r.bounds.center, d);
                if (m < best) { best = m; mur = d; }
            }
            if (mur == Vector3.zero) continue;
            if (Vector3.Dot(n, mur) > .5f) { g.RotateAround(r.bounds.center, Vector3.up, 180f); Note(g.name + " : face griffée tournée vers la pièce"); }
            float ecart = Support(g, r.bounds.center, mur) - Mathf.Abs(Vector3.Dot(r.bounds.extents, Abs(mur))) - .005f;
            if (Mathf.Abs(ecart) > .02f) { g.position += mur * ecart; Note(g.name + " : plaqué au mur (" + ecart.ToString("F2") + " m)"); }
        }
    }

    // mur ou flanc d'escalier le plus proche dans la direction d
    static float Support(Transform soi, Vector3 p, Vector3 d)
    {
        float best = 99f;
        foreach (var hit in Physics.RaycastAll(p, d, 3f, ~0, QueryTriggerInteraction.Ignore))
            if ((EstMur(hit.collider) || hit.collider.name.StartsWith("Marche")) && !hit.collider.transform.IsChildOf(soi)) best = Mathf.Min(best, hit.distance);
        return best;
    }

    // murs de la maison : pans pleins (« Mur ») et allèges sous les fenêtres
    static bool EstMur(Collider c) => c.name.StartsWith("Mur") || c.name.StartsWith("Allege");

    // distance du mur (collisions « Mur » de la maison seulement) dans la direction d
    static float MurSeul(Transform soi, Vector3 p, Vector3 d)
    {
        float best = 99f;
        foreach (var hit in Physics.RaycastAll(p, d, 3f, ~0, QueryTriggerInteraction.Ignore))
            if (EstMur(hit.collider) && !hit.collider.transform.IsChildOf(soi)) best = Mathf.Min(best, hit.distance);
        return best;
    }

    // Objets enfoncés dans un mur (escabeau, peau de loup, meuble drapé, tableaux, lampadaire...) : ressortis au ras du mur.
    // Toiles d'araignée (posées en travers des coins) et fenêtres condamnées (dans l'ouverture) sont voulues.
    static void Decoller()
    {
        var murs = Object.FindObjectsByType<Collider>(FindObjectsInactive.Exclude).Where(c => EstMur(c) && !c.isTrigger).ToList();
        var faits = new HashSet<GameObject>();
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude))
        {
            var go = PrefabUtility.GetOutermostPrefabInstanceRoot(r.gameObject);
            if (go == null || !faits.Add(go)) continue;
            var t = go.transform;
            if (t.root.name == "Refonte_Visuels" || t.root.name == "Maison_Structure" || t.root.name.StartsWith("AUDIT")) continue;
            if (t.name.StartsWith("Toile_Araignee") || t.name.StartsWith("Fenetre") || t.name == "Modele_PH_Tele" || t.GetComponentInParent<HidingSpot>() != null) continue;   // télé : placée par Tele() (maillage penché, boîte faussée)
            foreach (var m in murs)
            {
                var b = B(t); var mb = m.bounds;
                if (b.size.y > 4f || !mb.Intersects(b)) continue;
                if (Mathf.Min(b.max.y, mb.max.y) - Mathf.Max(b.min.y, mb.min.y) < .1f) continue;
                bool x = mb.size.x < mb.size.z;   // épaisseur du mur selon x (sinon z)
                float pen = x ? Mathf.Min(b.max.x, mb.max.x) - Mathf.Max(b.min.x, mb.min.x) : Mathf.Min(b.max.z, mb.max.z) - Mathf.Max(b.min.z, mb.min.z);
                float large = x ? Mathf.Min(b.max.z, mb.max.z) - Mathf.Max(b.min.z, mb.min.z) : Mathf.Min(b.max.x, mb.max.x) - Mathf.Max(b.min.x, mb.min.x);
                if (pen < .03f || large < .05f) continue;
                // sortir du côté où se trouve le centre de l'objet
                var n = x ? new Vector3(Mathf.Sign(b.center.x - mb.center.x), 0f, 0f) : new Vector3(0f, 0f, Mathf.Sign(b.center.z - mb.center.z));
                float face = x ? (n.x > 0 ? mb.max.x : mb.min.x) : (n.z > 0 ? mb.max.z : mb.min.z);
                float bord = x ? (n.x > 0 ? b.min.x : b.max.x) : (n.z > 0 ? b.min.z : b.max.z);
                float d = (face - bord) * (x ? n.x : n.z) + .005f;
                if (d <= .03f) continue;
                t.position += n * d;
                Note(t.name + " : sorti du mur (" + d.ToString("F2") + " m)");
            }
        }
    }

    // Bibelots enfoncés dans le plateau d'un meuble (lampe dans la commode, cage à oiseau...) : posés dessus.
    // Arrive quand le meuble a été remis à sa vraie taille (RetablirEchelle) : son plateau est monté.
    static void Reposer()
    {
        string[] plateaux = { "Commode", "Chevet", "TableDeNuit", "Table_", "Enfilade", "Desserte", "Console", "Bureau", "Modele_Meuble" };
        var meubles = new List<Transform>(); var petits = new List<Transform>();
        var faits = new HashSet<GameObject>();
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude))
        {
            var go = PrefabUtility.GetOutermostPrefabInstanceRoot(r.gameObject);
            if (go == null || !faits.Add(go) || go.transform.root.name == "Refonte_Visuels" || go.transform.root.name.StartsWith("AUDIT")) continue;
            var b = B(go.transform);
            if (plateaux.Any(k => go.name.Contains(k)) && !go.name.StartsWith("Lampe") && b.size.y > .3f) meubles.Add(go.transform);   // « Lampe_Chevet » n'est pas un meuble
            else if (b.size.x < .6f && b.size.z < .6f && b.size.y < .7f) petits.Add(go.transform);
        }
        foreach (var p in petits)
        {
            var pb = B(p);
            foreach (var m in meubles)
            {
                var mb = B(m);
                if (pb.center.x < mb.min.x || pb.center.x > mb.max.x || pb.center.z < mb.min.z || pb.center.z > mb.max.z) continue;
                float enfonce = mb.max.y - pb.min.y;
                if (enfonce < .03f || enfonce > .25f) continue;
                p.position += Vector3.up * enfonce;
                Note(p.name + " : reposé sur " + m.name + " (était enfoncé de " + enfonce.ToString("F2") + " m)");
                break;
            }
        }
    }

    // FBX de l'enfilade et du meuble d'évier : portes 1 à 3 cm en retrait derrière la façade pleine du corps, donc invisibles
    static void SortirPortes()
    {
        foreach (var corps in Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include).Where(m => (m.name == "Enfilade_Mesh" || m.name == "Evier_Mesh") && m.transform.root.name != "Refonte_Visuels"))
        {
            var bm = corps.sharedMesh.bounds;
            foreach (var p in corps.transform.parent.GetComponentsInChildren<MeshFilter>(true).Where(m => m.name.StartsWith("porte")))
            {
                var dm = p.sharedMesh.bounds;
                float avant = float.MaxValue;   // face avant de la porte dans le repère du corps (avant = -Y)
                for (int i = 0; i < 8; i++)
                {
                    var c = dm.center + Vector3.Scale(dm.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    avant = Mathf.Min(avant, corps.transform.InverseTransformPoint(p.transform.TransformPoint(c)).y);
                }
                float retrait = avant - bm.min.y;
                if (retrait < -.001f) continue;
                p.transform.position += corps.transform.TransformVector(new Vector3(0f, -(retrait + .004f), 0f));
                Note(corps.transform.parent.name + " : " + p.name + " sortie de la façade");
            }
        }
    }

    // ---------- Chambres ----------
    static void Chambres()
    {
        // Tables de chevet loin du lit (contre un autre mur) : rapprochées de la tête de lit
        Poser("Table_Chevet_0.001", new Vector3(-7.95f, 3f, -6.61f), new Vector3(-7.25f, 3f, -6.62f));     // chambre 1 (étage, sol à 3 m)
        Poser("Modele_TableDeNuit", new Vector3(-4.14f, 3f, -6.64f), new Vector3(-4.75f, 3f, -6.66f));
        Poser("Table_Chevet_0", new Vector3(7.75f, 3f, -6.61f), new Vector3(7.25f, 3f, -6.62f));            // chambre 2
        Poser("Table_Chevet_1", new Vector3(9.61f, 3f, -6.35f), new Vector3(4.75f, 3f, -6.62f));
        Poser("Modele_TableDeNuit", new Vector3(-9.64f, 3f, 5.61f), new Vector3(-7.25f, 3f, 6.66f));       // chambre 3
        Poser("Modele_TableDeNuit", new Vector3(-9.64f, 3f, 4.77f), new Vector3(-4.75f, 3f, 6.66f));
        // Chambre 3 : chaise encastrée dans la coiffeuse (77 %), en trop : la coiffeuse a son propre tabouret
        Masquer(T("Modele_Chaise", new Vector3(-8.77f, 3f, 4.22f)), "chambre 3 : chaise dans la coiffeuse, qui a son tabouret");
        // Chambre d'enfant : bibliothèque montée dos à la pièce, plantée devant le miroir du rituel (il ne reflétait que
        // son dos). Retournée, glissée le long du mur est entre le miroir et la commode, avec sa boîte de collision.
        var bib = T("Modele_EtagerePeluches", new Vector3(9.33f, 6f, -3.55f), new Vector3(9.4f, 6f, -5.25f));
        if (bib && B(bib).center.z > -4.5f)
        {
            var c = B(bib).center;
            bib.RotateAround(c, Vector3.up, 180f);
            PoserA(bib, new Vector3(9.84f - B(bib).extents.x, 6f, -5.25f));
            var bloc = T("EtagerePeluches", new Vector3(9.68f, 6f, -3.55f));
            if (bloc) bloc.position += new Vector3(0f, 0f, B(bib).center.z - c.z);
            Note("Chambre d'enfant : bibliothèque retournée et décalée (cachait le miroir)");
        }
    }

    // ---------- Grenier, débarras, cave : cartons et objets encastrés les uns dans les autres ----------
    static void Rangements()
    {
        Masquer(T("Modele_Carton", new Vector3(6.84f, 3f, 2.11f)), "débarras : pile de cartons fondue dans une autre (92 %)");
        Masquer(T("Modele_Carton", new Vector3(-8.71f, 6f, 1.1f)), "grenier : cartons encastrés dans un meuble drapé");
        Masquer(T("Modele_Carton", new Vector3(-7.94f, 6f, -1.02f)), "grenier : cartons encastrés dans une malle");
        Masquer(T("Modele_Bocal", new Vector3(3.53f, -3f, -5.84f)), "cave : bocal à l'intérieur d'une pile de cartons");
        Masquer(T("Modele_Carton", new Vector3(6.73f, 3f, 2.89f)), "débarras : carton fondu dans la grande pile (92 %)");
        Poser("Valise_1.004", new Vector3(-4.85f, 3f, 3.85f), new Vector3(-4.95f, 3f, 4.2f));            // chambre 3 : dans la caisse en bois
        Poser("Chauffe_Eau_0", new Vector3(2.35f, 3f, 6.59f), new Vector3(2.19f, 3f, 6.59f));           // salle de bain : 15 cm dans la cloison du débarras
        Glisser("Griffures_Mur_0.001", new Vector3(-8.45f, 3.1f, 6.67f), new Vector3(-3.85f, 4.4f, 6.67f));   // chambre 3 : cachées derrière l'armoire -> en hauteur, à droite de la fenêtre
        Poser("Modele_Sac", new Vector3(5.09f, 0f, 3.2f), new Vector3(5.5f, 0f, 3.2f));                // cellier : deux sacs fondus l'un dans l'autre
        Poser("Modele_Poupee", new Vector3(4.40f, 6f, -1.17f), new Vector3(4.2f, 6f, -1.3f));           // chambre d'enfant : à moitié dans la chaise
        // Tas de journaux au sol : 9 dans la cave, 5 dans la chaufferie, 6 dans la chambre d'enfant -> on garde les plus espacés
        foreach (var j in new[] {
            ("Journaux_5.002", new Vector3(.55f, -3f, -1.85f)), ("Journaux_6", new Vector3(6.65f, -3f, -2.25f)), ("Journaux_8", new Vector3(6.35f, -3f, .65f)),
            ("Journaux_9", new Vector3(1.75f, -3f, -3.85f)), ("Journaux_1.020", new Vector3(-8.25f, -3f, 3.55f)), ("Journaux_5.003", new Vector3(-4.25f, -3f, .45f)),
            ("Journaux_4", new Vector3(5.15f, 6f, 5.15f)), ("Journaux_5", new Vector3(5.05f, 6f, -.15f)), ("Journaux_2.003", new Vector3(7.65f, 6f, -.75f)) })
            Masquer(T(j.Item1, j.Item2), "trop de tas de journaux dans la pièce");
        var rc = T("Modele_RockingChair", new Vector3(-7.79f, 6f, 2.32f), new Vector3(-7.25f, 6f, 2.45f));
        if (rc) { PoserA(rc, new Vector3(-7.25f, 6f, 2.45f)); Note("grenier : rocking-chair sorti du meuble drapé"); }
        Poser("Valise_2.001", new Vector3(-6.85f, 6f, 2.35f), new Vector3(-6.1f, 6f, 2.35f));   // la valise était sous le rocking-chair
        // Passe 7 : trop de valises (4 en chambre 3, 3 en chambre 2), et un chevet avec sa lampe de chevet dans la salle de bain
        Masquer(T("Valise_1.004", new Vector3(-4.95f, 3f, 4.2f)), "chambre 3 : quatrième valise");
        Masquer(T("Valise_3", new Vector3(-7.55f, 3f, 2.65f)), "chambre 3 : valise en trop au pied du lit");
        Masquer(T("Valise_0.002", new Vector3(7.15f, 3f, -2.85f)), "chambre 2 : valise en trop au milieu de la pièce");
        Masquer(T("Modele_Meuble", new Vector3(-2.16f, 3f, 4.8f)), "salle de bain : table de chevet avec lampe de chevet");
        // points d'apparition : un coffre au milieu du couloir du palier 1 coupait tout l'étage ; deux points du grenier
        // étaient derrière le mur de cartons et de meubles drapés (bougie ou photo tirée là = partie impossible à finir)
        DeplacerSP("SP_Palier1_01", new Vector3(.5f, 0f, -3f), "contre la rambarde (un coffre au milieu bloquait le couloir)");
        DeplacerSP("SP_Grenier_02", new Vector3(-6.5f, 0f, -3f), "inaccessible derrière le fouillis du grenier");
        DeplacerSP("SP_Grenier_03", new Vector3(-3.6f, 0f, .8f), "inaccessible derrière le fouillis du grenier");
        // Escalier de la cave : la texture des marches, étirée sur les flancs visibles, donnait de grandes lattes orange vif
        var esc = Racine("Refonte_Visuels").GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Escalier_Cave_RDC");
        var bois = AssetDatabase.LoadAllAssetsAtPath("Assets/Refonte/Maison_Refonte.gltf").OfType<Material>().FirstOrDefault(m => m.name == "V_bois_sombre");
        if (esc && bois)
        {
            int n = 0;
            foreach (var r in esc.GetComponentsInChildren<Renderer>(true)) if (r.sharedMaterial != bois) { r.sharedMaterial = bois; n++; }
            if (n > 0) Note("Escalier de la cave : " + n + " marches en bois sombre (flancs orange vif)");
        }
    }

    // ---------- Meubles mal assemblés (cause : facteur « mult » du layout Blender appliqué au seul corps du meuble) ----------
    // Le corps est agrandi, ses portes / tiroirs / vitres non : portes noyées dans le meuble, verre décalé.
    // On remet le corps aux valeurs du FBX et on reporte le facteur sur la racine, au même endroit (bas-centre du corps).
    static void RetablirEchelle()
    {
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude))
        {
            if (!t.name.StartsWith("Modele_") || t.name == "Modele_PH_Tele" || !PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject)) continue;
            var rs = t.GetComponentsInChildren<Renderer>(true).Where(r => r.transform != t).ToList();
            if (rs.Count < 2 && t.childCount < 2) continue;   // maillage seul : le facteur ne casse rien
            var faux = rs.Select(r => r.transform).Where(c =>
            {
                var s = PrefabUtility.GetCorrespondingObjectFromSource(c);
                return s != null && (c.localScale - s.localScale).sqrMagnitude > 1e-6f;
            }).ToList();
            if (faux.Count != 1) continue;
            var corps = faux[0];
            var src = PrefabUtility.GetCorrespondingObjectFromSource(corps);
            var f = new Vector3(corps.localScale.x / src.localScale.x, corps.localScale.y / src.localScale.y, corps.localScale.z / src.localScale.z);
            var avant = R(corps);
            // facteur exprimé dans les axes de la racine (le corps peut être tourné dans le FBX)
            var m = Matrix4x4.Rotate(src.localRotation);
            var fr = new Vector3(   // racine carrée des carrés : un facteur uniforme reste uniforme quel que soit l'angle
                Mathf.Sqrt(m.m00 * m.m00 * f.x * f.x + m.m01 * m.m01 * f.y * f.y + m.m02 * m.m02 * f.z * f.z),
                Mathf.Sqrt(m.m10 * m.m10 * f.x * f.x + m.m11 * m.m11 * f.y * f.y + m.m12 * m.m12 * f.z * f.z),
                Mathf.Sqrt(m.m20 * m.m20 * f.x * f.x + m.m21 * m.m21 * f.y * f.y + m.m22 * m.m22 * f.z * f.z));
            corps.localPosition = src.localPosition; corps.localRotation = src.localRotation; corps.localScale = src.localScale;
            t.localScale = Vector3.Scale(t.localScale, fr);
            var apres = R(corps);
            t.position += new Vector3(avant.center.x - apres.center.x, avant.min.y - apres.min.y, avant.center.z - apres.center.z);
            Note(t.name + " (" + corps.name + ") : portes et tiroirs remis à la taille du meuble");
        }
    }

    // ---------- Outils ----------

    static void Chaise(string nom, Vector3 origine, Vector3 cible, Vector3 regarde, float decalage)
    {
        var t = T(nom, origine, cible);
        if (t == null) return;
        // les tabourets n'ont pas de dossier : orientation sans importance ; tourner avant de poser (le centre bouge en tournant)
        if (!nom.StartsWith("Tabouret")) Orienter(t, regarde, decalage);
        PoserA(t, cible);
        Note(nom + " : placée en " + cible.ToString("F1"));
    }

    static void Poser(string nom, Vector3 origine, Vector3 cible)
    {
        var t = T(nom, origine, cible);
        if (t == null) return;
        PoserA(t, cible);
        Note(nom + " : déplacé en " + cible.ToString("F1"));
    }

    // déplace un point d'apparition (même hauteur) ; x, z seulement
    static void DeplacerSP(string nom, Vector3 xz, string pourquoi)
    {
        var sp = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include).FirstOrDefault(t => t.name == nom);
        if (!sp || Plat(sp.position - xz).magnitude < .05f) return;
        sp.position = new Vector3(xz.x, sp.position.y, xz.z);
        Note(nom + " : point d'apparition déplacé, " + pourquoi);
    }

    static void Masquer(Transform t, string pourquoi)
    {
        if (t == null || !t.gameObject.activeSelf) return;
        t.gameObject.SetActive(false);
        Note(t.name + " : retiré (" + pourquoi + ")");
    }

    static void Note(string s) => journal.Add(s);

    static Transform Racine(string nom) => UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects().First(g => g.name == nom).transform;

    // objet nommé « nom » le plus proche de sa position d'origine ou de sa position corrigée (2 m max), hors copies de la refonte
    static Transform T(string nom, Vector3 a, Vector3? b = null, string racineExclue = "Refonte_Visuels")
    {
        Transform mieux = null; float d = 2f;
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
        {
            if (t.name != nom || t.root.name == racineExclue || t.root.name.StartsWith("AUDIT")) continue;
            var c = Centre(t);
            float dt = Mathf.Min(Plat(c - a).magnitude + Mathf.Abs(c.y - a.y) * .3f, b.HasValue ? Plat(c - b.Value).magnitude + Mathf.Abs(c.y - b.Value.y) * .3f : 99f);
            if (dt < d) { d = dt; mieux = t; }
        }
        if (mieux == null) Debug.LogWarning("[Aménagement] introuvable : " + nom + " près de " + a);
        return mieux;
    }

    static Vector3 Centre(Transform t)
    {
        var rs = t.GetComponentsInChildren<Renderer>(true);
        if (rs.Length == 0) return t.position;
        var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
        return new Vector3(b.center.x, b.min.y, b.center.z);
    }

    // englobante des rendus visibles (sinon de tous)
    static Bounds B(Transform t)
    {
        var rs = t.GetComponentsInChildren<Renderer>().Where(r => r.enabled && !(r is ParticleSystemRenderer)).ToArray();
        if (rs.Length == 0) rs = t.GetComponentsInChildren<Renderer>(true);
        if (rs.Length == 0) return new Bounds(t.position, Vector3.zero);
        var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    static Bounds R(Transform t) => t.GetComponent<Renderer>() ? t.GetComponent<Renderer>().bounds : new Bounds(t.position, Vector3.zero);

    // pose le milieu du bas de l'objet sur « basCentre »
    static void PoserA(Transform t, Vector3 basCentre)
    {
        var b = B(t);
        t.position += basCentre - new Vector3(b.center.x, b.min.y, b.center.z);
    }

    // déplace un meuble et tout ce qui est posé dessus (petits objets dont le bas touche son plateau)
    static void DeplacerAvecCharge(Transform t, Vector3 basCentre)
    {
        var b = B(t);
        var dessus = Racine("Refonte_Props").Cast<Transform>().Where(p => p.gameObject.activeSelf && p != t).Where(p =>
        {
            var pb = B(p);
            return Mathf.Abs(pb.min.y - b.max.y) < .08f && pb.center.x > b.min.x && pb.center.x < b.max.x && pb.center.z > b.min.z && pb.center.z < b.max.z;
        }).ToList();
        var delta = basCentre - new Vector3(b.center.x, b.min.y, b.center.z);
        if (delta.sqrMagnitude < 1e-4f) return;
        t.position += delta;
        foreach (var p in dessus) p.position += delta;
    }

    // Avant d'un siège : à l'opposé du dossier (partie la plus haute du maillage)
    static void Orienter(Transform t, Vector3 cible, float decalage = 0f)
    {
        var c = B(t).center;
        var dos = CoteHaut(t, .7f);
        if (dos.sqrMagnitude < 1e-4f) return;
        var voulu = Plat(cible - c);
        float a = Vector3.SignedAngle(-Plat(dos), voulu, Vector3.up) + decalage;
        if (Mathf.Abs(a) > .5f) t.RotateAround(c, Vector3.up, a);
    }

    // direction (horizontale) du centre vers la partie haute du maillage (dossier d'une chaise, tête d'un lit)
    static Vector3 CoteHaut(Transform t, float seuil)
    {
        var pts = new List<Vector3>();
        foreach (var mf in t.GetComponentsInChildren<MeshFilter>())
        {
            var r = mf.GetComponent<Renderer>();
            if (mf.sharedMesh == null || r == null || !r.enabled) continue;
            var v = mf.sharedMesh.vertices;
            for (int i = 0; i < v.Length; i += Mathf.Max(1, v.Length / 4000)) pts.Add(mf.transform.TransformPoint(v[i]));
        }
        if (pts.Count == 0) return Vector3.zero;
        float y0 = pts.Min(p => p.y), y1 = pts.Max(p => p.y);
        var tous = Moy(pts);
        var hauts = pts.Where(p => p.y > y0 + (y1 - y0) * seuil).ToList();
        return hauts.Count == 0 ? Vector3.zero : Plat(Moy(hauts) - tous);
    }

    static Vector3 Moy(List<Vector3> l) { var s = Vector3.zero; foreach (var p in l) s += p; return s / l.Count; }
    static Vector3 Plat(Vector3 v) => new Vector3(v.x, 0f, v.z);
    static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

    // matériau du miroir ovale (copie du miroir du blockout, coupe hors de l'ellipse)
    static Material MateriauOvale(Material source)
    {
        const string chemin = "Assets/Refonte/Miroir_Ovale.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(chemin);
        if (m != null) return m;
        m = new Material(source) { name = "Miroir_Ovale" };
        m.SetFloat("_Ovale", 1f);
        AssetDatabase.CreateAsset(m, chemin);
        return m;
    }
}
