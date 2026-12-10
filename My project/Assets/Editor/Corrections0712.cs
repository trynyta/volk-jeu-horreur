using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Retours joueur du 07/12/2026 : salon surchargé, meubles dos à la pièce ou décollés du mur, murs invisibles (collisions
// du blockout restées en place après le déplacement ou le retrait d'un meuble, dont la clôture du potager qui coupait le
// cabanon), meubles traversables, lumières +15 %. Appelé à la fin de AmenagementPieces.Appliquer (rejoué à chaque
// régénération de Maison.unity). Chaque correction est idempotente.
// Ligne de commande, sur la scène existante : Unity.exe -batchmode -quit -projectPath ... -executeMethod Corrections0712.SurSceneMaison
public static class Corrections0712
{
    static List<string> journal = new List<string>();
    static void Note(string s) => journal.Add(s);

    [MenuItem("Horreur/Refonte/Corrections du 07-12 (scène ouverte)")]
    public static void Menu()
    {
        var j = new List<string>();
        Appliquer(j);
        EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        Debug.Log("[07-12] " + j.Count + " corrections :\n" + string.Join("\n", j));
    }

    /// <summary>Ouvre Maison.unity, applique les corrections, recalcule le NavMesh, sauvegarde.</summary>
    public static void SurSceneMaison()
    {
        bool ok = true;
        try
        {
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/Maison.unity");
            var j = new List<string>();
            Appliquer(j);
            CuireNavMesh();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[07-12] " + j.Count + " corrections :\n" + string.Join("\n", j));
        }
        catch (Exception e) { Debug.LogError("[07-12] " + e); ok = false; }
        if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
    }

    public static void CuireNavMesh()
    {
        Physics.SyncTransforms();
        foreach (var s in UnityEngine.Object.FindObjectsByType<Unity.AI.Navigation.NavMeshSurface>(FindObjectsInactive.Exclude))
            s.BuildNavMesh();
    }

    public static void Appliquer(List<string> sortie)
    {
        journal = sortie;
        Physics.SyncTransforms();
        Salon();
        Physics.SyncTransforms();
        Retourner();
        Physics.SyncTransforms();
        Coller();
        Physics.SyncTransforms();
        Invisibles();
        Physics.SyncTransforms();
        Traversables();
        Physics.SyncTransforms();
        PointsAuSol();
        Tombes();
        Lumieres();
        FeuDeCamp();
    }

    // ---------- Feu de camp (consignes du 25/11/2026, ajouté le 07/12/2026) ----------
    // Jardin de devant, à gauche du chemin, à 4,5 m du point de départ : visible dès le début, toujours allumé.
    static readonly Vector3 FeuPosition = new Vector3(-4.5f, 0f, -15f);

    static void FeuDeCamp()
    {
        // refait à chaque passage (la forme peut évoluer)
        foreach (var ancien in UnityEngine.Object.FindObjectsByType<Campfire>(FindObjectsInactive.Include)) if (ancien.IsMainFire) UnityEngine.Object.DestroyImmediate(ancien.gameObject);   // garde la chaudière
        Vector3 p = FeuPosition;
        if (Physics.Raycast(p + Vector3.up * 5f, Vector3.down, out var hit, 10f, ~0, QueryTriggerInteraction.Ignore)) p.y = hit.point.y;
        var jardin = GameObject.Find("Zone_Jardin");
        Campfire.Create(p, jardin != null ? jardin.transform : null);
        Note("Feu de camp posé au jardin (" + p.ToString("F1") + ")");
    }

    // ---------- 7. Salon : un canapé, une table, les objets muraux ; télé et objets de jeu gardés ----------
    static readonly Rect SalonR = new Rect(-9.98f, -6.98f, 7.45f, 7.91f);
    static readonly string[] SalonGarde =
    {
        "Canape", "TableBasse", "PH_Tele", "Television", "Glace", "Miroir", "Cachette", "Interrupteur", "Lustre", "Toile_Araignee",
        "Tableau", "Fusil_Mural", "Horloge_Coucou", "Coin_Icones", "Fenetre", "Applique", "Rideau", "Papier_Peint", "Griffure",
        "Cadre", "Lambeaux", "Planche", "Lumiere", "SP_", "Zone", "Points",
    };
    static readonly Type[] Jeu =
    {
        typeof(HidingSpot), typeof(LightSwitch), typeof(TvStatic), typeof(MirrorSurface), typeof(PhotoReceptacle), typeof(FamilyPhoto),
        typeof(MirrorPedestal), typeof(PickupItem), typeof(KeyPickup), typeof(Chest), typeof(CodeChest), typeof(CodeNote),
        typeof(CreakyBoard), typeof(Door), typeof(Zone), typeof(Light),
    };

    static void Salon()
    {
        foreach (var t in Unites(SalonR, 0f).ToList())
        {
            if (SalonGarde.Any(k => t.name.Contains(k))) continue;
            if (Jeu.Where(ty => typeof(Component).IsAssignableFrom(ty)).Any(ty => t.GetComponentInChildren(ty, true) != null)) continue;
            t.gameObject.SetActive(false);
            Note("Salon : " + t.name + " retiré (pièce surchargée)");
        }
        // coussins jetés au sol (copies de la refonte, hors des unités de l'audit)
        foreach (var t in UnityEngine.Object.FindObjectsByType<Transform>().Where(x => x.name.StartsWith("Coussin") && x.gameObject.activeInHierarchy).ToList())
        {
            var b = B(t);
            if (!SalonR.Contains(new Vector2(b.center.x, b.center.z)) || b.min.y > .15f || b.min.y < -.3f) continue;
            if (t.GetComponentInParent<Transform>().name.Contains("Canape") || (t.parent != null && t.parent.name.Contains("Canape"))) continue;
            t.gameObject.SetActive(false);
            Note("Salon : " + t.name + " retiré (coussin au sol)");
        }
    }

    // ---------- 4. Meubles montés dos à la pièce (vérifiés à l'image) : établis, bibliothèques ----------
    // Modèles Blender : façade vers -Y local du corps. Si -Y regarde le mur le plus proche, demi-tour puis dos au mur.
    static void Retourner()
    {
        foreach (var t in Racines().Where(t => t.name.Contains("Etabli") || t.name.Contains("Bibliotheque")).ToList())
        {
            var b = B(t);
            var mur = MurProche(t, b, .4f, out _);
            if (mur == Vector3.zero) continue;
            var corps = t.GetComponentsInChildren<Renderer>().Where(r => r.enabled).OrderByDescending(r => r.bounds.size.sqrMagnitude).First().transform;
            var avant = Plat(-corps.up);
            if (Vector3.Dot(avant, mur) <= .5f) continue;
            t.RotateAround(b.center, Vector3.up, 180f);
            Note(t.name + " (" + Piece(b.center) + ") : retourné, façade vers la pièce");
        }
    }

    // ---------- 8. Meubles et armoires collés au mur, sans espace ----------
    static readonly string[] MeublesMuraux =
    {
        "Armoire", "Cachette_Lit", "Etagere", "Bibliotheque", "Commode", "Buffet", "Vaisselier", "Enfilade", "Desserte", "Console", "Coiffeuse",
        "Lavabo", "Toilettes", "WC", "Baignoire", "Etabli", "Machine_Laver", "Frigo", "Cuisiniere", "Chaudiere", "PlanDeTravail", "Evier",
        "Coffre", "Bureau", "Lit_", "Berceau", "Chevet", "TableDeNuit", "Chauffe_Eau", "Horloge_Comtoise", "Placard", "Malle", "Banc",
        "MeubleDrape", "Meuble_Drape", "Landau", "Machine_Coudre",
    };

    static List<(Transform t, Bounds b)> cache;

    static void Coller()
    {
        var faits = new HashSet<Transform>();
        cache = Racines().Select(x => (x, B(x))).ToList();
        foreach (var r0 in cache.Select(x => x.t).ToList())
        {
            if (!MeublesMuraux.Any(k => r0.name.Contains(k)) || r0.name.Contains("Verre") || r0.name.Contains("Lampe")) continue;
            var t = r0.GetComponentInParent<HidingSpot>() != null ? r0.GetComponentInParent<HidingSpot>().transform : r0;
            if (!faits.Add(t)) continue;
            var b = B(r0);
            if (b.size.y < .3f) continue;
            var mur = MurProche(r0, b, .6f, out float ecart);
            if (mur == Vector3.zero || ecart <= .01f) continue;
            float d = ecart - .005f;
            var nb = new Bounds(b.center + mur * d, b.size - new Vector3(.04f, .04f, .04f));
            // quelque chose entre le meuble et le mur (tuyau, autre meuble) : on ne pousse pas
            var gene = cache.Where(o => o.t != r0 && !o.t.IsChildOf(t) && !t.IsChildOf(o.t))
                .FirstOrDefault(x => x.b.size.y > .2f && x.b.Intersects(nb) && !x.b.Intersects(b));
            if (gene.t != null) { Note(t.name + " : non collé au mur (" + gene.t.name + " entre les deux)"); continue; }
            var charge = Charge(r0, b, t);
            t.position += mur * d;
            foreach (var c in charge) c.position += mur * d;
            Note(t.name + " (" + Piece(b.center) + ") : collé au mur (écart " + ecart.ToString("F2") + " m" + (charge.Count > 0 ? ", avec " + charge.Count + " objets posés" : "") + ")");
        }
    }

    // objets posés sur ou dans le meuble (bibelots, bocaux) et points d'apparition dans son emprise
    static List<Transform> Charge(Transform meuble, Bounds b, Transform racine)
    {
        var l = new List<Transform>();
        foreach (var (o, ob) in cache)
        {
            if (o == meuble || o.IsChildOf(racine) || racine.IsChildOf(o)) continue;
            if (ob.size.x > b.size.x + .05f && ob.size.z > b.size.z + .05f) continue;
            if (ob.center.x < b.min.x || ob.center.x > b.max.x || ob.center.z < b.min.z || ob.center.z > b.max.z) continue;
            if (ob.min.y < b.min.y + .03f || ob.min.y > b.max.y + .05f) continue;
            l.Add(o);
        }
        foreach (var sp in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include).Where(x => x.name.StartsWith("SP_")))
        {
            var p = sp.position;
            if (p.x > b.min.x && p.x < b.max.x && p.z > b.min.z && p.z < b.max.z && p.y > b.min.y + .03f && p.y < b.max.y + .05f) l.Add(sp);
        }
        return l;
    }

    // ---------- 6 + 9. Murs invisibles : collisions solides sans rien de visible à leur place ----------
    // Collisions du blockout restées en place quand le meuble a été déplacé ou retiré (chaises, fauteuil, table basse, horloge...)
    // et anciens éléments du jardin remplacés par la refonte (dont la clôture nord du potager, qui traversait le cabanon).
    static void Invisibles()
    {
        var rendus = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude)
            .Where(r => r.enabled && !(r is ParticleSystemRenderer)).Select(r => r.bounds).ToList();
        rendus.AddRange(Racines().Select(B));   // un objet en plusieurs morceaux (tombe, meuble) couvre sa collision
        foreach (var c in UnityEngine.Object.FindObjectsByType<Collider>(FindObjectsInactive.Exclude))
        {
            if (c.isTrigger || !c.enabled || c is TerrainCollider || c is CharacterController) continue;
            var b = c.bounds;
            // groupes du blockout (Zone_...) : même les collisions basses (cartons, valises, table basse) ; ailleurs, dès 50 cm
            if (b.size.y < (c.transform.root.name.StartsWith("Zone_") ? .25f : .5f)) continue;
            string n = c.name;
            if (n.StartsWith("Mur") || n.StartsWith("Allege") || n.StartsWith("Sol") || n.StartsWith("Dalle") || n.StartsWith("Plafond") || n.StartsWith("Marche")
                || n.StartsWith("Raccord") || n.StartsWith("Plancher") || n.StartsWith("Seuil") || n == "TeteDeLit" || n.StartsWith("Collision_0712")
                || n.StartsWith("Limite") || n.StartsWith("Bord") || n.StartsWith("Vitre")) continue;   // vitres : verre transparent de la serre
            if (c.GetComponentInParent<PlayerController>() != null || c.GetComponentInParent<Monster>() != null || c.GetComponentInParent<Door>() != null
                || c.GetComponentInParent<HidingSpot>() != null) continue;
            if (c.transform.root.name == "Maison_Structure" || c.transform.root.name == "Refonte_Visuels") continue;
            var r = c.GetComponent<Renderer>();
            if (r != null && r.enabled) continue;
            // clôture du potager : aucun grillage visible (le groupe Vegetables « couvre » ses côtés sans rien montrer)
            bool grillagePotager = n.StartsWith("Grillage") && c.transform.parent != null && c.transform.parent.name == "Vegetables";
            if (!grillagePotager && rendus.Any(rb => Recouvre(b, rb) > .5f && rb.size.magnitude < b.size.magnitude * 3f)) continue;
            c.enabled = false;
            Note("Collision invisible retirée : " + c.transform.parent?.name + "/" + n + " (" + Piece(b.center) + ", " + b.center.ToString("F1") + ")");
        }
    }

    // ---------- 9. Meubles traversables (leur collision était celle du blockout, restée ailleurs) ----------
    static void Traversables()
    {
        var solides = UnityEngine.Object.FindObjectsByType<Collider>(FindObjectsInactive.Exclude).Where(c => c.enabled && !c.isTrigger).ToList();
        foreach (var t in Racines().ToList())
        {
            if (t.Find("Collision_0712") != null) continue;
            var b = B(t);
            // meubles seulement : les petits objets (poupées, bocaux, seaux...) restent franchissables
            if (b.size.y < .45f || b.size.y > 2.6f || Mathf.Min(b.size.x, b.size.z) < .3f || Mathf.Max(b.size.x, b.size.z) > 3f) continue;
            string n = t.name;
            if (n.Contains("Toile") || n.Contains("Lustre") || n.Contains("Tableau") || n.Contains("Fenetre") || n.Contains("Lambeaux") || n.Contains("Rideau")
                || n.Contains("Lampadaire") || n.Contains("LampeSurPied") || n.Contains("Lampe_") || n.Contains("Applique") || n.Contains("Griffure")
                || n.Contains("Papier") || n.Contains("Chaines") || n.Contains("Haie") || n.Contains("Arbre") || n.Contains("Herbe")
                || n.Contains("Poupee") || n.Contains("Peluche") || n.Contains("Bocal") || n.Contains("Cage_Oiseau") || n.Contains("Seau")
                || n.Contains("Valenki") || n.Contains("Vegetables")) continue;
            if (t.GetComponentInParent<HidingSpot>() != null || t.GetComponentInParent<Door>() != null) continue;
            // posé au sol
            if (!Physics.Raycast(new Vector3(b.center.x, b.min.y + .1f, b.center.z), Vector3.down, .35f, ~0, QueryTriggerInteraction.Ignore)) continue;
            var propres = t.GetComponentsInChildren<Collider>().Where(c => c.enabled && !c.isTrigger).ToList();
            if (propres.Any(c => c.bounds.size.y > .3f)) continue;
            var dedans = new Bounds(b.center, b.size * .8f);
            if (solides.Any(c => !c.transform.IsChildOf(t) && Recouvre(dedans, c.bounds) > .3f && c.bounds.size.y > .3f)) continue;
            var go = new GameObject("Collision_0712");
            go.transform.position = b.center;
            go.transform.SetParent(t, true);
            go.transform.rotation = Quaternion.identity;
            var bc = go.AddComponent<BoxCollider>();
            var s = go.transform.lossyScale;
            bc.size = new Vector3(b.size.x / Mathf.Max(1e-4f, Mathf.Abs(s.x)), b.size.y / Mathf.Max(1e-4f, Mathf.Abs(s.y)), b.size.z / Mathf.Max(1e-4f, Mathf.Abs(s.z)));
            solides.Add(bc);
            Note(n + " (" + Piece(b.center) + ") : collision ajoutée (on le traversait)");
        }
    }

    // ---------- points d'apparition laissés en l'air par un meuble retiré ----------
    static void PointsAuSol()
    {
        foreach (var sp in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include).Where(x => x.name.StartsWith("SP_")))
        {
            var p = sp.position;
            if (!SalonR.Contains(new Vector2(p.x, p.z)) || p.y < -.5f || p.y > 2.5f) continue;
            if (Physics.Raycast(p + Vector3.up * .05f, Vector3.down, .25f, ~0, QueryTriggerInteraction.Ignore)) continue;
            if (!Physics.Raycast(p + Vector3.up * .05f, Vector3.down, out var h, 3f, ~0, QueryTriggerInteraction.Ignore)) continue;
            sp.position = h.point;
            Note(sp.name + " : point d'apparition reposé au sol (son meuble a été retiré)");
        }
    }

    // ---------- 08/12 : tombes du cimetière ----------
    // Les boîtes de collision du blockout (Tombe_0..5) sont restées au milieu des tombes Blender, à 50 cm de la vraie stèle :
    // sur les tombes basses (dalle de 40 cm), le joueur butait sur un « caillou invisible ». La collision passe sur la stèle.
    static void Tombes()
    {
        var steles = UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude)
            .Where(r => r.enabled && r.name.StartsWith("g") && r.name.EndsWith("_Mesh") && r.bounds.size.y > .6f && r.bounds.size.y < 2f).ToList();
        foreach (var c in UnityEngine.Object.FindObjectsByType<BoxCollider>(FindObjectsInactive.Exclude))
        {
            if (!c.enabled || !c.name.StartsWith("Tombe_")) continue;
            var r = c.GetComponent<Renderer>();
            if (r != null && r.enabled) continue;
            Vector3 p = c.bounds.center;
            var stele = steles.OrderBy(s => Vector2.Distance(new Vector2(s.bounds.center.x, s.bounds.center.z), new Vector2(p.x, p.z))).FirstOrDefault();
            if (stele == null || Vector2.Distance(new Vector2(stele.bounds.center.x, stele.bounds.center.z), new Vector2(p.x, p.z)) > 1.2f) continue;
            c.enabled = false;
            if (stele.GetComponent<Collider>() == null) stele.gameObject.AddComponent<BoxCollider>();   // se cale sur le maillage
            Note($"Tombe : collision de {c.name} déplacée sur sa stèle {stele.name} ({stele.bounds.center:F1})");
        }
    }

    // ---------- 10. Lumières +15 % (toutes sauf la lampe torche et la bougie du joueur, réglée dans son prefab) ----------
    static void Lumieres()
    {
        if (GameObject.Find("Lumieres_Plus15") != null) return;
        int n = 0;
        foreach (var l in UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Include))
        {
            if (l.GetComponentInParent<PlayerController>(true) != null || l.GetComponentInParent<Flashlight>(true) != null) continue;
            l.intensity *= 1.15f; n++;
        }
        foreach (var tv in UnityEngine.Object.FindObjectsByType<TvStatic>(FindObjectsInactive.Include))
        {
            var so = new SerializedObject(tv);
            var p = so.FindProperty("baseIntensity");
            p.floatValue *= 1.15f;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        new GameObject("Lumieres_Plus15");
        Note(n + " lumières : +15 %");
    }

    // ---------- outils ----------

    // racines d'objets visibles (un prop, un meuble), hors structure de la maison
    static IEnumerable<Transform> Racines()
    {
        var faits = new HashSet<GameObject>();
        foreach (var r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude))
        {
            if (!r.enabled || r is ParticleSystemRenderer) continue;
            var go = PrefabUtility.GetOutermostPrefabInstanceRoot(r.gameObject);
            if (go == null || !faits.Add(go)) continue;
            var t = go.transform;
            if (t.root.name == "Refonte_Visuels" || t.root.name == "Maison_Structure" || t.root.name.StartsWith("AUDIT")) continue;
            if (t.GetComponentInParent<PlayerController>() != null || t.GetComponentInParent<Monster>() != null) continue;
            yield return t;
        }
    }

    // unités visibles d'une pièce (même découpage que l'audit des pièces) : enfants de Refonte_Props / Mobilier / groupe de la pièce
    static IEnumerable<Transform> Unites(Rect r, float sol)
    {
        var d = new HashSet<Transform>();
        foreach (var rd in UnityEngine.Object.FindObjectsByType<Renderer>())
        {
            if (!rd.enabled || !rd.gameObject.activeInHierarchy || rd is ParticleSystemRenderer) continue;
            var c = rd.bounds.center;
            if (c.y < sol - .3f || c.y > sol + 2.95f || !r.Contains(new Vector2(c.x, c.z))) continue;
            var t = rd.transform;
            while (t.parent != null && t.parent.name != "Refonte_Props" && t.parent.name != "Mobilier"
                   && !(t.parent.parent != null && t.parent.parent.name == "Mobilier") && t.parent.parent != null) t = t.parent;
            if (t.root.name == "Refonte_Visuels" || t.root.name == "Maison_Structure" || t.name == "PlanchesQuiCraquent") continue;
            d.Add(t);
        }
        return d;
    }

    static string Piece(Vector3 c)
    {
        foreach (var kv in AuditPieces.Pieces)
            if (kv.Value.r.Contains(new Vector2(c.x, c.z)) && c.y > kv.Value.sol - .3f && c.y < kv.Value.sol + 2.9f) return kv.Key;
        return "dehors";
    }

    static bool EstMur(Collider c) => c.name.StartsWith("Mur") || c.name.StartsWith("Allege");

    static float MurDir(Transform soi, Vector3 p, Vector3 d)
    {
        float best = 99f;
        foreach (var h in Physics.RaycastAll(p, d, 3f, ~0, QueryTriggerInteraction.Ignore))
            if (EstMur(h.collider) && !h.collider.transform.IsChildOf(soi)) best = Mathf.Min(best, h.distance);
        return best;
    }

    // mur le plus proche (à moins de « max ») : direction vers le mur, et écart meuble / mur
    static Vector3 MurProche(Transform t, Bounds b, float max, out float ecart)
    {
        Vector3 mur = Vector3.zero; ecart = max;
        foreach (var d in new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right })
        {
            var p = new Vector3(b.center.x, b.min.y + Mathf.Min(.5f, b.size.y * .5f), b.center.z);
            float g = MurDir(t, p, d) - Mathf.Abs(Vector3.Dot(b.extents, new Vector3(Mathf.Abs(d.x), 0, Mathf.Abs(d.z))));
            if (g < ecart) { ecart = g; mur = d; }
        }
        return mur;
    }

    static Bounds B(Transform t)
    {
        var rs = t.GetComponentsInChildren<Renderer>().Where(r => r.enabled && !(r is ParticleSystemRenderer)).ToArray();
        if (rs.Length == 0) return new Bounds(t.position, Vector3.zero);
        var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    static float Recouvre(Bounds a, Bounds b) => AuditPieces.Recouvre(a, b);
    static Vector3 Plat(Vector3 v) => new Vector3(v.x, 0f, v.z).normalized;
}
