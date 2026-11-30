using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Habille la scène Maison avec les modèles Blender (Assets/Props) à la place des cubes du blockout.
// Pour chaque cube de décor reconnu par son nom, on pose le modèle à la même place (même orientation,
// ajusté à la taille du cube) et on masque le rendu du cube. Le collider du cube est gardé :
// cachettes, collisions et NavMesh ne changent pas.
// Appelé à la fin de WorldBlockoutBuilder.Build(), ou à la main : Horreur > Props > Habiller la maison.
public static class PropsDressing
{
    const string Root = "Assets/Props/";
    const string Prefix = "Modele_";

    // Nom du cube du blockout -> modèles possibles (pris tour à tour pour varier)
    static readonly Dictionary<string, string[]> Objets = new Dictionary<string, string[]>
    {
        // Salon / salle à manger / entrée
        ["PH_Canape"] = new[] { "Salon/Canape" },
        ["PH_Tele"] = new[] { "Salon/Television" },
        ["PH_Table"] = new[] { "Salle_Manger/Table_Salle_Manger" },
        ["Fauteuil"] = new[] { "Salon/Fauteuil", "Salon/Fauteuil_Floral" },
        ["TableBasse"] = new[] { "Salon/Table_Basse" },
        ["Bibliotheque"] = new[] { "Salon/Bibliotheque" },
        ["Commode"] = new[] { "Chambre/Commode", "Chambre/Commode_Peinte" },
        ["HorlogeComtoise"] = new[] { "Salon/Horloge_Comtoise" },
        ["Cheminee"] = new[] { "Structure/Poele_Faience" },
        ["LampeSurPied"] = new[] { "Salon/Lampadaire" },
        ["PileDeLivres"] = new[] { "Petits/Pile_Livres" },
        ["Vaisselier"] = new[] { "Salon/Vaisselier" },
        ["Desserte"] = new[] { "Salon/Enfilade" },
        ["Console"] = new[] { "Salon/Enfilade" },
        ["PlanteMorte"] = new[] { "Divers/Plante_Morte" },
        ["Assiette"] = new[] { "Petits/Pile_Assiettes" },
        ["Chaise"] = new[] { "Salle_Manger/Chaise", "Salle_Manger/Chaise", "Salle_Manger/Chaise_Cassee" },
        ["PorteManteau"] = new[] { "Divers/Portemanteau" },
        ["MeubleChaussures"] = new[] { "Entree/Banc_Entree" },
        ["Parapluie"] = new[] { "Entree/Parapluie" },
        ["Bottes"] = new[] { "Divers/Valenki" },
        // Cuisine
        ["PH_Frigo"] = new[] { "Cuisine/Frigo" },
        ["PH_PlanDeTravail"] = new[] { "Cuisine/Evier" },
        ["Table"] = new[] { "Salle_Manger/Table_Cuisine" },
        ["Cuisiniere"] = new[] { "Cuisine/Cuisiniere" },
        ["Buffet"] = new[] { "Salon/Vaisselier" },
        ["PlacardHaut"] = new[] { "Cuisine/Placard_Mural", "Cuisine/Placard_Mural_Vitre" },
        ["Poubelle"] = new[] { "Cuisine/Poubelle" },
        ["Casserole"] = new[] { "Cuisine/Marmite" },
        // Chambres
        ["TableDeNuit"] = new[] { "Chambre/Table_Chevet" },
        ["Coiffeuse"] = new[] { "Chambre/Coiffeuse" },
        ["Valise"] = new[] { "Grenier/Valise" },
        ["Livre"] = new[] { "Petits/Pile_Livres" },
        // Chambre d'enfant
        ["CoffreAJouets"] = new[] { "Items/Coffre_Petit" },
        ["Bureau"] = new[] { "Chambre_Enfant/Bureau_Ecolier" },
        ["EtagerePeluches"] = new[] { "Salon/Bibliotheque" },
        ["ChevalABascule"] = new[] { "Chambre_Enfant/Cheval_Bascule" },
        ["ChaiseEnfant"] = new[] { "Cuisine/Tabouret" },
        ["Poupee"] = new[] { "Chambre_Enfant/Poupee" },
        ["Peluche"] = new[] { "Chambre_Enfant/Peluche_Loup" },
        // Salle de bain
        ["Baignoire"] = new[] { "Salle_Bain/Baignoire" },
        ["Lavabo"] = new[] { "Salle_Bain/Lavabo" },
        ["Toilettes"] = new[] { "Salle_Bain/WC" },
        ["Meuble"] = new[] { "Chambre/Table_Chevet" },
        // Débarras, grenier, paliers
        ["Etagere"] = new[] { "Sous_Sol/Etagere_Metal" },
        ["Carton"] = new[] { "Grenier/Cartons", "Grenier/Caisse_Bois" },
        ["Echelle"] = new[] { "Structure/Escabeau" },
        ["Malle"] = new[] { "Grenier/Malle" },
        ["MeubleDrape"] = new[] { "Grenier/Meuble_Drape", "Grenier/Fauteuil_Drape" },
        ["Mannequin"] = new[] { "Grenier/Mannequin_Couture" },
        ["RockingChair"] = new[] { "Salon/Fauteuil_Bascule" },
        // Sous-sol
        ["PH_Chaudiere"] = new[] { "Sous_Sol/Chaudiere" },
        ["EtagereBocaux"] = new[] { "Sous_Sol/Etagere_Metal" },
        ["Etabli"] = new[] { "Sous_Sol/Etabli" },
        ["Tonneau"] = new[] { "Sous_Sol/Tonneau" },
        ["VieuxFrigo"] = new[] { "Cuisine/Frigo" },
        ["Bocal"] = new[] { "Sous_Sol/Bocal_Formol" },
        ["Cuve"] = new[] { "Sous_Sol/Chaudiere" },
        ["EtagereOutils"] = new[] { "Sous_Sol/Etagere_Metal" },
        ["Seau"] = new[] { "Salle_Bain/Seau_Serpilliere" },
        ["EtagereConserves"] = new[] { "Sous_Sol/Etagere_Metal" },
        ["Sac"] = new[] { "Sous_Sol/Sac_Pommes_Terre" },
        // Jardin (objets isolés)
        ["Buisson"] = new[] { "Jardin/Haie" },
        ["Pierre"] = new[] { "Jardin/Rochers" },
        ["Tombe"] = new[] { "Jardin/Tombe_Croix", "Jardin/Tombe_Stele", "Jardin/Tombe_Croix_2" },
        ["BoiteAuxLettres"] = new[] { "Jardin/Boite_Lettres" },
        ["Epouvantail"] = new[] { "Jardin/Epouvantail" },
        ["Souche"] = new[] { "Jardin/Souche" },
        ["SacsJute"] = new[] { "Jardin/Sacs_Jute" },
    };

    // Ensembles (plusieurs cubes sous un même parent) -> un modèle pour tout l'ensemble
    static readonly Dictionary<string, string[]> Ensembles = new Dictionary<string, string[]>
    {
        ["Cachette_Armoire"] = new[] { "Chambre/Armoire", "Chambre/Armoire_Une_Porte", "Chambre/Armoire_Sculptee" },
        ["Cachette_Lit"] = new[] { "Chambre/Lit_Metal", "Chambre/Lit_Bois" },
        ["Well"] = new[] { "Jardin/Puits" },
        ["Swing"] = new[] { "Jardin/Balancoire" },
        ["Greenhouse"] = new[] { "Jardin/Serre" },
        ["Vegetables"] = new[] { "Jardin/Potager" },
        ["Car"] = new[] { "Jardin/Voiture_Abandonnee" },
        ["Woodpile"] = new[] { "Jardin/Tas_Bois" },
        ["Kennel"] = new[] { "Jardin/Niche" },
        ["Wheelbarrow"] = new[] { "Jardin/Brouette" },
        ["ArbreMort"] = new[] { "Jardin/Arbre_Mort", "Jardin/Arbre_Mort_2" },
    };

    // Tableaux muraux (cubes plats) : orientés vers l'intérieur de la maison
    static readonly string[] Tableaux = { "Deco/Tableau_Femme", "Deco/Tableau_Foret", "Deco/Tableau_Cerf", "Deco/Mur_Photos", "Deco/Peau_Loup" };

    [MenuItem("Horreur/Props/Habiller la maison (modèles Blender)")]
    public static void DressMenu()
    {
        if (EditorApplication.isPlaying) { Debug.LogWarning("[Props] Quitte le mode Play avant d'habiller la maison."); return; }
        int n = Dress();
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log($"[Props] Maison habillée : {n} modèles posés, scène sauvegardée.");
    }

    /// <summary>
    /// Ligne de commande (éditeur avec fenêtre, pas -batchmode à cause de la licence) :
    /// Unity.exe -projectPath "..." -executeMethod PropsDressing.BatchDress
    /// Ouvre Maison.unity, l'habille, la sauvegarde et ferme Unity.
    /// </summary>
    public static void BatchDress()
    {
        int code = 0;
        try
        {
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/Maison.unity", OpenSceneMode.Single);
            int n = Dress();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Props] BatchDress : {n} modèles posés, Maison.unity sauvegardée.");
        }
        catch (System.Exception e) { Debug.LogException(e); code = 1; }
        EditorApplication.Exit(code);
    }

    /// <summary>Pose les modèles dans la scène ouverte. Renvoie le nombre de modèles posés.</summary>
    public static int Dress()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Props")) return 0;
        var cache = new Dictionary<string, GameObject>();
        var turn = new Dictionary<string, int>();
        int placed = 0;
        var all = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                        .OrderBy(t => GetPath(t)).ToList();

        foreach (var t in all)
        {
            if (t == null || t.name.StartsWith(Prefix)) continue;
            string key = BaseName(t.name);

            // 1) ensembles (cachettes, puits, balançoire, voiture...)
            if (Ensembles.TryGetValue(key, out var setModels) && t.GetComponent<Renderer>() == null)
            {
                var rends = t.GetComponentsInChildren<Renderer>().Where(r => !r.name.StartsWith(Prefix)).ToArray();
                if (rends.Length == 0 || HasModel(t)) continue;
                var b = rends[0].bounds; foreach (var r in rends) b.Encapsulate(r.bounds);
                // les lits du blockout ont la tête de lit côté +Z local, nos modèles côté -Z
                float yawOffset = key == "Cachette_Lit" ? 180f : 0f;
                if (Place(Pick(setModels, key, turn), t, t.rotation * Quaternion.Euler(0, yawOffset, 0), b, cache, 1.6f))
                {
                    foreach (var r in rends) r.enabled = false;
                    placed++;
                }
                continue;
            }

            // 2) cubes seuls
            var rend = t.GetComponent<MeshRenderer>();
            if (rend == null || !rend.enabled) continue;
            string[] models = null;
            Quaternion rot = t.rotation;
            if (Objets.TryGetValue(key, out var m)) models = m;
            else if (key == "PH_Tableau") { models = Tableaux; rot = FaceInside(t.position); }
            else if (key.StartsWith("P_")) models = new[] { key.Substring(2).Replace('-', '/') }; // aménagement : « P_<Catégorie>-<Modèle> », cube à la taille du modèle
            if (models == null) continue;
            // cube déjà habillé = rendu désactivé (testé plus haut) ; plusieurs cubes peuvent porter le même nom
            if (Place(Pick(models, key, turn), t, rot, rend.bounds, cache, key == "Pierre" || key == "Buisson" ? 2.5f : 1.6f))
            {
                rend.enabled = false;
                if (key == "PH_Tele")
                {   // l'écran provisoire est masqué : l'écran du modèle grésille déjà ; la lueur (lumière) est gardée
                    var ecran = t.parent != null ? t.parent.Find("PH_Tele_Ecran") : null;
                    if (ecran != null && ecran.GetComponent<Renderer>() != null) ecran.GetComponent<Renderer>().enabled = false;
                }
                placed++;
            }
        }
        Debug.Log($"[Props] Habillage : {placed} modèles posés.");
        return placed;
    }

    // Pose le modèle : même orientation que le cube, ajusté à sa boîte, posé sur son bas, centré dessus.
    static bool Place(string model, Transform target, Quaternion rot, Bounds box, Dictionary<string, GameObject> cache, float maxScale)
    {
        if (!cache.TryGetValue(model, out var fbx))
        {
            string name = model.Substring(model.LastIndexOf('/') + 1);
            fbx = AssetDatabase.LoadAssetAtPath<GameObject>($"{Root}{model}/{name}.fbx");
            cache[model] = fbx;
            if (fbx == null) Debug.LogWarning($"[Props] Modèle introuvable : {model}");
        }
        if (fbx == null) return false;

        var parent = target.GetComponent<Renderer>() != null ? target.parent : target;
        var inst = (GameObject)PrefabUtility.InstantiatePrefab(fbx, target.gameObject.scene);
        inst.name = Prefix + target.name;
        inst.transform.SetParent(parent, true);
        var yawRot = rot;
        rot = rot * fbx.transform.localRotation;   // garder la conversion d'axes Blender de la racine du FBX
        inst.transform.SetPositionAndRotation(target.position, rot);
        inst.transform.localScale = Vector3.one;
        foreach (var c in inst.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c); // le collider du cube suffit

        // taille du modèle dans son propre repère (orientation finale)
        var mb = LocalBounds(inst, yawRot);
        var bx = LocalSize(box, yawRot);
        // Consigne 25/11/2026 : échelle réelle. Les modèles Blender sont en mètres : on garde leur taille (x1)
        // quand elle est plausible pour l'emplacement ; sinon on ajuste sur la hauteur (pas sur l'axe le plus petit,
        // qui rétrécissait les objets).
        float sh = bx.y / Mathf.Max(mb.y, .001f);
        float s = sh > .5f && sh < 2f ? 1f : Mathf.Clamp(sh, .45f, maxScale);
        inst.transform.localScale = Vector3.one * s / Lossy(parent);

        var wb = WorldBounds(inst);
        inst.transform.position += new Vector3(box.center.x - wb.center.x, box.min.y - wb.min.y, box.center.z - wb.center.z);
        GameObjectUtility.SetStaticEditorFlags(inst, StaticEditorFlags.BatchingStatic | StaticEditorFlags.ContributeGI | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
        return true;
    }

    static float Lossy(Transform p) => p == null ? 1f : Mathf.Max(p.lossyScale.x, .0001f);

    static Vector3 LocalBounds(GameObject go, Quaternion rot)
    {
        var inv = Quaternion.Inverse(rot);
        Vector3 mn = Vector3.one * float.MaxValue, mx = Vector3.one * float.MinValue;
        foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
        {
            if (mf.sharedMesh == null) continue;
            var b = mf.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                var c = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                var p = inv * (mf.transform.TransformPoint(c) - go.transform.position);
                mn = Vector3.Min(mn, p); mx = Vector3.Max(mx, p);
            }
        }
        return mx - mn;
    }

    static Vector3 LocalSize(Bounds box, Quaternion rot)
    {
        // la boîte du cube est alignée sur les axes du monde ; ramenée au repère tourné (rotations par 90° ou quelconques)
        float yaw = rot.eulerAngles.y * Mathf.Deg2Rad;
        float c = Mathf.Abs(Mathf.Cos(yaw)), s = Mathf.Abs(Mathf.Sin(yaw));
        if (c > .9f) return box.size;
        if (s > .9f) return new Vector3(box.size.z, box.size.y, box.size.x);
        float m = Mathf.Min(box.size.x, box.size.z);   // orientation libre : on reste prudent
        return new Vector3(m, box.size.y, m) * 1.15f;
    }

    static Bounds WorldBounds(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
        var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds); return b;
    }

    // Tableau : face vers le centre de la maison (axes du monde, pas de 90°)
    static Quaternion FaceInside(Vector3 p)
    {
        var d = new Vector3(-p.x, 0, -p.z);
        float yaw = Mathf.Abs(d.x) > Mathf.Abs(d.z) ? (d.x > 0 ? 90f : -90f) : (d.z > 0 ? 0f : 180f);
        return Quaternion.Euler(0, yaw, 0);
    }

    static bool HasModel(Transform t)
    {
        var p = t.GetComponent<Renderer>() != null ? t.parent : t;
        return p != null && p.Find(Prefix + t.name) != null;
    }

    static string Pick(string[] models, string key, Dictionary<string, int> turn)
    {
        turn.TryGetValue(key, out int i); turn[key] = i + 1;
        return models[i % models.Length];
    }

    // "Pierre_12" -> "Pierre", "Cachette_Armoire_Salon" -> "Cachette_Armoire", "ArbreMort_3" -> "ArbreMort", "PH_Tableau_2" -> "PH_Tableau"
    static string BaseName(string n)
    {
        foreach (var k in new[] { "Cachette_Armoire", "Cachette_Lit", "PH_Tableau" })
            if (n.StartsWith(k)) return k;
        int u = n.LastIndexOf('_');
        if (u > 0 && int.TryParse(n.Substring(u + 1), out _)) return n.Substring(0, u);
        return n;
    }

    static string GetPath(Transform t) => t.parent == null ? t.name : GetPath(t.parent) + "/" + t.name;
}
