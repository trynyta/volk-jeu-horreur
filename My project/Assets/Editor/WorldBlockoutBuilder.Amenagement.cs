using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

// Aménagement cohérent des pièces (consigne 25/11/2026) :
// - chaque pièce a son mobilier logique, rangé contre les murs (les meubles se suivent, pas d'îlots au hasard) ;
// - ensembles composés : salon (canapé / télé / table basse / fauteuils), tables avec leurs chaises, chevets du lit ;
// - petits objets posés SUR les meubles (bocaux sur le plan de travail, lampe sur le chevet...) ;
// - jouets au sol dans la chambre d'enfant (les vides y sont permis) ;
// - déco murale : tableaux (modèles Blender + tableaux effrayants en cubes texturés), tapisseries,
//   papier peint en lambeaux, griffures, icônes, horloges... jamais sur une fenêtre, une porte ou derrière un meuble ;
// - passages toujours libres : rien devant les portes, les cachettes, les escaliers ; les meubles « libres »
//   gardent au moins 0,8 m de passage autour d'eux.
// Les cubes nommés « P_<Catégorie>-<Modèle> » ont la taille réelle du modèle Blender et sont remplacés
// par ce modèle (PropsDressing). Les autres cubes restent des cubes (à modéliser plus tard dans Blender).
public static partial class WorldBlockoutBuilder
{
    enum Mode { Mur, Libre, Sol, Dessus, Deco, Coin }

    struct Furn
    {
        public string name, model, mat; public Vector3 size; public Mode mode; public int count; public float lift;
    }

    // Raccourcis : modèle Blender (taille lue sur le FBX)
    static Furn W(string model, int c = 1) => new Furn { model = model, mode = Mode.Mur, count = c };
    static Furn L(string model, int c = 1) => new Furn { model = model, mode = Mode.Libre, count = c };
    static Furn S(string model, int c = 1) => new Furn { model = model, mode = Mode.Sol, count = c };
    static Furn T(string model, int c = 1) => new Furn { model = model, mode = Mode.Dessus, count = c };
    static Furn K(string model, float lift = 1.6f, int c = 1) => new Furn { model = model, mode = Mode.Deco, count = c, lift = lift };
    static Furn Toiles(int c) => new Furn { model = "Habillage/Toile_Araignee", mode = Mode.Coin, count = c };
    // Cubes (pas encore de modèle Blender)
    static Furn Cube(string name, Mode m, float w, float h, float d, string mat, int c = 1, float lift = 0f)
        => new Furn { name = name, mode = m, size = new Vector3(w, h, d), mat = mat, count = c, lift = lift };
    // Tableaux effrayants et tapisseries (cubes texturés)
    static Furn Art(string kind, int c = 1, float lift = 1.65f)
    {
        bool tap = kind == "Tapisserie";
        return new Furn { name = tap ? "Tapisserie" : "TableauEffrayant_" + kind, mode = Mode.Deco, count = c, lift = tap ? 1.45f : lift,
                          size = tap ? new Vector3(1.3f, 1.8f, .03f) : new Vector3(.6f, .8f, .05f), mat = "Art_" + kind };
    }

    // Contenu de chaque pièce, du plus important au moins important
    static Dictionary<string, Furn[]> Amenagement() => new Dictionary<string, Furn[]>
    {
        ["Entree"] = new[] {
            W("Divers/Portemanteau"), W("Entree/Banc_Entree"), W("Structure/Radiateur"), W("Divers/Plante_Morte"), W("Entree/Parapluie"),
            T("Divers/Telephone_Cadran"), T("Petits/Journaux"), T("Eclairage/Lampe_Petrole"),
            K("Deco/Mur_Photos"), K("Deco/Horloge_Coucou", 1.9f), K("Deco/Trophee_Cerf", 2f), Art("Portrait"),
            S("Divers/Valenki"), S("Habillage/Gravats"), Toiles(2) },
        ["Salon"] = new[] {
            W("Salon/Bibliotheque"), W("Structure/Poele_Faience"), W("Salon/Canape_Velours"),
            W("Salon/Enfilade"), W("Structure/Radiateur"), L("Salon/Fauteuil_Bascule"),
            T("Salon/Radio"), T("Divers/Gramophone"), T("Deco/Hibou_Empaille"), T("Petits/Pile_Livres", 2), T("Divers/Lettres_Carnet"), T("Eclairage/Lampe_Petrole"),
            K("Salon/Tapis_Mural", 1.5f), K("Deco/Fusil_Mural", 1.9f), K("Deco/Peau_Loup", 1.6f), K("Deco/Tableau_Femme"), K("Deco/Tableau_Cerf"),
            Art("Portrait"), Art("Famille"), Art("Tapisserie"), K("Lore/Griffures_Mur", 1.2f),
            S("Habillage/Gravats"), S("Habillage/Rat_Mort"), S("Petits/Journaux"), Toiles(2) },
        ["Cuisine"] = new[] {
            W("Cuisine/Cuisiniere"), Cube("PlanDeTravail", Mode.Mur, 1.2f, .9f, .6f, "Bois", 4), Cube("MeubleBas", Mode.Mur, .8f, .9f, .6f, "BoisFonce", 2),
            W("Cuisine/Etagere_Cuisine"), Cube("Buffet", Mode.Mur, 1.2f, 1.8f, .5f, "Bois"), Cube("VieuxFrigo", Mode.Mur, .7f, 1.6f, .65f, "Ceramique"),
            W("Salon/Vaisselier"), W("Cuisine/Poubelle"), W("Structure/Radiateur"),
            T("Cuisine/Bocaux", 2), T("Cuisine/Marmite"), T("Cuisine/Samovar"), T("Cuisine/Hachoir_Viande"), T("Petits/Pile_Assiettes"),
            T("Petits/Couverts"), T("Petits/Theiere_Tasses"), T("Divers/Bassine"), T("Cuisine/Bocaux"), T("Petits/Pile_Assiettes"),
            Cube("Bouteille", Mode.Dessus, .08f, .3f, .08f, "Verre", 4), Cube("Casserole", Mode.Dessus, .3f, .15f, .3f, "Metal", 2), Cube("Torchon", Mode.Dessus, .4f, .03f, .3f, "Drap", 2),
            K("Cuisine/Placard_Mural", 1.8f, 2), K("Cuisine/Placard_Mural_Vitre", 1.8f), K("Cuisine/Horloge_Murale", 2f), K("Cuisine/Calendrier", 1.5f),
            K("Cuisine/Tresses_Ail_Oignons", 1.7f), K("Cuisine/Nature_Morte_Cuisine"), Art("Loup"),
            S("Divers/Bouteilles_Vides"), S("Habillage/Rat_Mort"), Toiles(2) },
        ["SalleAManger"] = new[] {
            W("Salon/Piano"), W("Salon/Horloge_Comtoise"), W("Salon/Vaisselier"), W("Salon/Enfilade"), W("Structure/Radiateur", 2), W("Divers/Plante_Morte"), W("Salon/Fauteuil_Floral"),
            L("Divers/Fauteuil_Roulant"),
            T("Petits/Pile_Assiettes"), T("Petits/Theiere_Tasses"), T("Eclairage/Lampe_Petrole"), T("Divers/Matriochkas"), T("Divers/Cage_Oiseau"),
            K("Deco/Coin_Icones", 1.8f), K("Deco/Tableau_Foret"), K("Salon/Tapis_Mural", 1.5f), Art("Tapisserie"), Art("Famille"), Art("Portrait"),
            S("Habillage/Gravats"), Toiles(3) },
        ["Cellier"] = new[] {
            W("Sous_Sol/Etagere_Metal"), W("Sous_Sol/Sac_Pommes_Terre"), W("Sous_Sol/Tonneau"), W("Sous_Sol/Machine_Laver"),
            T("Sous_Sol/Bocal_Formol", 2), Toiles(2) },
        ["Palier1"] = new[] {
            W("Chambre/Commode"), W("Divers/Portemanteau"), W("Entree/Banc_Entree"), W("Divers/Plante_Morte"), T("Eclairage/Lampe_Petrole"),
            K("Deco/Mur_Photos"), Art("Portrait"), S("Habillage/Gravats"), Toiles(1) },
        ["Chambre1"] = new[] {
            W("Chambre/Coiffeuse"), W("Chambre/Commode"), W("Structure/Radiateur"), L("Salle_Manger/Chaise"),
            T("Salle_Bain/Broc_Cuvette"), T("Divers/Lettres_Carnet"), T("Chambre/Lampe_Chevet", 2),
            K("Deco/Coin_Icones", 1.8f), K("Deco/Tableau_Femme"), Art("Tapisserie"), Art("Portrait"),
            S("Divers/Valenki"), Toiles(2) },
        ["Chambre2"] = new[] {
            W("Chambre/Commode_Peinte"), W("Chambre/Machine_Coudre"), W("Structure/Radiateur"), L("Grenier/Mannequin_Couture"),
            T("Chambre/Lampe_Chevet", 2), T("Divers/Fer_Repasser"), T("Petits/Pile_Livres"), T("Divers/Ventilateur"),
            K("Deco/Tableau_Foret"), K("Salon/Tapis_Mural", 1.5f), Art("Famille"), K("Lore/Griffures_Mur", 1.2f),
            S("Divers/Bassine"), Toiles(2) },
        ["Chambre3"] = new[] {
            W("Chambre/Commode_Peinte"), W("Structure/Radiateur"), W("Divers/Plante_Morte"), L("Divers/Fauteuil_Roulant"),
            T("Divers/Cage_Oiseau"), T("Divers/Accordeon"), T("Chambre/Lampe_Chevet"),
            K("Deco/Tableau_Cerf"), Art("Portrait"), Art("Loup"), K("Lore/Griffures_Mur", 1.2f),
            S("Habillage/Rat_Mort"), Toiles(3) },
        ["SalleDeBain"] = new[] {
            W("Salle_Bain/Baignoire"), W("Salle_Bain/Lavabo"), W("Salle_Bain/WC"), W("Salle_Bain/Chauffe_Eau"), W("Structure/Radiateur"),
            T("Salle_Bain/Broc_Cuvette"), K("Salle_Bain/Armoire_Pharmacie", 1.6f), K("Lore/Griffures_Mur", 1.2f),
            S("Salle_Bain/Seau_Serpilliere"), S("Divers/Bassine"), Toiles(2) },
        ["Debarras"] = new[] {
            W("Sous_Sol/Etagere_Metal", 2), W("Jardin/Outils_Abri"), W("Structure/Escabeau"), W("Grenier/Cartons", 2), W("Grenier/Caisse_Bois"),
            T("Divers/Ventilateur"), T("Divers/Fer_Repasser"), S("Habillage/Gravats"), Toiles(3) },
        ["Palier2"] = new[] {
            W("Grenier/Chaises_Empilees"), W("Grenier/Cartons"), K("Lore/Griffures_Mur", 1.2f), Art("Loup"), Toiles(2) },
        ["Grenier"] = new[] {
            W("Grenier/Luge_Skis"), W("Salon/Canape_Velours"), W("Grenier/Meuble_Drape", 2), W("Grenier/Malle"), W("Grenier/Caisse_Bois", 2), W("Grenier/Cartons", 3),
            W("Grenier/Chaises_Empilees"), W("Grenier/Valise"), L("Grenier/Mannequin_Couture"), L("Grenier/Fauteuil_Drape"),
            L("Grenier/Landau"), L("Salon/Fauteuil_Bascule"),
            T("Divers/Gramophone"), T("Divers/Accordeon"), T("Lore/Crane_Loup"),
            K("Deco/Peau_Loup", 1.6f), Art("Tapisserie"), Art("Famille"), S("Habillage/Gravats", 2), S("Habillage/Rat_Mort"), Toiles(4) },
        ["ChambreEnfant"] = new[] {
            W("Chambre_Enfant/Lit_Enfant"), W("Chambre_Enfant/Bureau_Ecolier"), W("Chambre_Enfant/Berceau"),
            Cube("EtagerePeluches", Mode.Mur, 1f, 1.5f, .3f, "Bois"), Cube("MaisonDePoupee", Mode.Mur, .8f, .9f, .4f, "JouetRouge"),
            Cube("CoffreAJouets", Mode.Mur, .9f, .5f, .5f, "JouetRouge"), L("Chambre_Enfant/Cheval_Bascule"),
            T("Chambre_Enfant/Boite_Musique"), T("Divers/Matriochkas"), T("Chambre/Lampe_Chevet"),
            K("Chambre_Enfant/Dessins_Mur", 1.3f, 2), Art("Dessin", 3, 1.25f), Art("Tapisserie"),
            S("Chambre_Enfant/Jouets_Sol", 2), S("Chambre_Enfant/Peluche_Loup"), S("Chambre_Enfant/Poupee", 2),
            Cube("Cube", Mode.Sol, .15f, .15f, .15f, "JouetBleu", 3), Cube("Cube", Mode.Sol, .15f, .15f, .15f, "JouetJaune", 2),
            Cube("Ballon", Mode.Sol, .25f, .25f, .25f, "JouetRouge"), Cube("Train", Mode.Sol, .4f, .12f, .15f, "JouetBleu"), Toiles(2) },
        ["Placard"] = new[] {
            Cube("Etagere", Mode.Mur, 1.6f, 2f, .45f, "Bois", 2), W("Grenier/Valise"), W("Grenier/Cartons"), Toiles(2) },
        ["Cave"] = new[] {
            W("Sous_Sol/Etabli"), W("Sous_Sol/Etagere_Metal", 2), W("Cuisine/Frigo"), W("Sous_Sol/Machine_Laver"), W("Sous_Sol/Outils_Appuyes"),
            W("Sous_Sol/Cage_Animal"), W("Sous_Sol/Tas_Charbon"), W("Sous_Sol/Bidon_Essence"),
            L("Sous_Sol/Cercueil"), L("Lore/Billot_Boucher"), L("Sous_Sol/Tonneau", 2),
            T("Sous_Sol/Bocal_Formol", 2), T("Eclairage/Lampe_Petrole"),
            K("Lore/Chaines_Mur", 1.5f), K("Lore/Griffures_Mur", 1.2f), Art("Loup"),
            S("Divers/Bouteilles_Vides"), S("Habillage/Rat_Mort"), S("Sous_Sol/Sac_Pommes_Terre"), Toiles(4) },
        ["Chaufferie"] = new[] {
            W("Sous_Sol/Etagere_Metal"), W("Structure/Escabeau"), W("Sous_Sol/Tas_Charbon"), W("Sous_Sol/Bidon_Essence"), W("Sous_Sol/Tonneau"),
            L("Lore/Autel_Rituel"), T("Lore/Crane_Loup"), T("Sous_Sol/Bocal_Formol"),
            K("Lore/Chaines_Mur", 1.5f), K("Lore/Griffures_Mur", 1.2f), Art("Portrait"), S("Habillage/Gravats"), Toiles(4) },
        ["Abri"] = new[] { W("Jardin/Outils_Abri"), W("Jardin/Sacs_Jute"), S("Jardin/Arrosoir"), Toiles(2) },
    };

    // ------------------------------------------------------------------------------------------------ taille des modèles

    static readonly Dictionary<string, Vector3?> modelSizes = new Dictionary<string, Vector3?>();

    /// <summary>Taille réelle (boîte englobante, rotation 0) d'un modèle Blender, ou null s'il n'existe pas.</summary>
    static Vector3? ModelSize(string model)
    {
        if (model == null) return null;
        if (modelSizes.TryGetValue(model, out var s)) return s;
        string n = model.Substring(model.LastIndexOf('/') + 1);
        var fbx = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Props/{model}/{n}.fbx");
        Vector3? res = null;
        if (fbx != null)
        {
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
            inst.transform.SetPositionAndRotation(Vector3.zero, fbx.transform.localRotation);
            var rs = inst.GetComponentsInChildren<Renderer>();
            if (rs.Length > 0)
            {
                var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                res = new Vector3(Mathf.Max(b.size.x, .04f), Mathf.Max(b.size.y, .02f), Mathf.Max(b.size.z, .02f));
            }
            Object.DestroyImmediate(inst);
        }
        else Debug.LogWarning("[Aménagement] Modèle introuvable : " + model);
        modelSizes[model] = res;
        return res;
    }

    static string FurnName(Furn f) => f.model != null ? "P_" + f.model.Replace('/', '-') : f.name;

    // ------------------------------------------------------------------------------------------------ placement

    // Surfaces où poser les petits objets, par pièce (meubles bas : tables, commodes, plans de travail...)
    static readonly Dictionary<string, List<Transform>> surfaces = new Dictionary<string, List<Transform>>();
    // Déco murale déjà posée (tableaux, miroirs, tags) : pour ne pas les superposer
    static readonly List<Bounds> wallDeco = new List<Bounds>();
    // Petits objets posés (pas de collider) : pour ne pas les superposer
    static readonly List<Bounds> smallItems = new List<Bounds>();

    static void BuildRoomFurniture()
    {
        modelSizes.Clear(); surfaces.Clear(); smallItems.Clear();
        Physics.SyncTransforms();
        var plan = Amenagement();
        var keep = KeepFreePoints();
        var rng = new System.Random(2024);
        int placed = 0, skipped = 0;
        var missing = new List<string>();

        foreach (var r in Rooms())
        {
            if (!plan.TryGetValue(r.piece, out var items)) continue;
            var parent = Group(Group(zones[r.zone], "Mobilier"), r.piece);
            surfaces[r.piece] = new List<Transform>();
            // meubles déjà là (repères PH_ du blockout) qui servent de surfaces
            foreach (var ph in new[] { "PH_Table", "PH_PlanDeTravail" })
            {
                var go = GameObject.Find(ph);
                if (go != null && InRoom(r, go.transform.position)) surfaces[r.piece].Add(go.transform);
            }
            Compose(r, parent, rng, keep, ref placed);

            // ordre : grands meubles, puis meubles libres, déco murale, objets posés, objets au sol, toiles
            foreach (var mode in new[] { Mode.Mur, Mode.Libre, Mode.Deco, Mode.Dessus, Mode.Sol, Mode.Coin })
                foreach (var it0 in items.Where(i => i.mode == mode))
                {
                    var it = it0;
                    if (it.model != null)
                    {
                        var size = ModelSize(it.model);
                        if (size == null) { missing.Add(it.model); continue; }
                        it.size = size.Value;
                    }
                    for (int c = 0; c < it.count; c++)
                    {
                        bool ok = PlaceItem(r, it, parent, rng, keep);
                        if (ok) placed++; else skipped++;
                        Physics.SyncTransforms();
                    }
                }
        }
        Debug.Log($"[Aménagement] {placed} objets posés, {skipped} sans place." + (missing.Count > 0 ? " Modèles absents : " + string.Join(", ", missing.Distinct()) : ""));
    }

    static bool InRoom(Room r, Vector3 p) => p.x > r.x0 && p.x < r.x1 && p.z > r.z0 && p.z < r.z1 && Mathf.Abs(p.y - r.y) < 2.5f;

    static bool PlaceItem(Room r, Furn it, Transform parent, System.Random rng, List<Vector3> keep)
    {
        switch (it.mode)
        {
            case Mode.Mur: return PlaceAgainstWall(r, it, parent, rng, keep);
            case Mode.Libre: return PlaceFree(r, it, parent, rng, keep, .8f);
            case Mode.Deco: return PlaceOnWall(r, it, parent, rng, it.lift) != null;
            case Mode.Dessus: return PlaceOnSurface(r, it, parent, rng) || PlaceFloorSmall(r, it, parent, rng, keep);
            case Mode.Sol: return PlaceFloorSmall(r, it, parent, rng, keep);
            case Mode.Coin: return PlaceCorner(r, it, parent, rng);
        }
        return false;
    }

    // Les 4 murs : (yaw du meuble, direction vers le mur)
    static readonly (float yaw, Vector3 toWall)[] Walls =
    {
        (0f, Vector3.back), (180f, Vector3.forward), (90f, Vector3.left), (-90f, Vector3.right)
    };

    // Point du mur intérieur pour un côté et une abscisse t (0..1)
    static Vector3 WallPoint(Room r, int side, float s)
    {
        switch (side)
        {
            case 0: return new Vector3(s, r.y, r.z0);
            case 1: return new Vector3(s, r.y, r.z1);
            case 2: return new Vector3(r.x0, r.y, s);
            default: return new Vector3(r.x1, r.y, s);
        }
    }
    static (float a, float b) WallRange(Room r, int side) => side < 2 ? (r.x0, r.x1) : (r.z0, r.z1);

    /// <summary>
    /// Surface réelle du mur (les murs extérieurs sont plus épais que les cloisons) : rayon tiré depuis
    /// la pièce vers le mur à la hauteur h. Faux si ce n'est pas un mur plein (porte, fenêtre, meuble...).
    /// </summary>
    static bool WallSurface(Room r, int side, float s, float h, out Vector3 surface)
    {
        var toWall = Walls[side].toWall;
        var o = WallPoint(r, side, s) - toWall * 1.2f; o.y = r.y + h;
        surface = default;
        if (!Physics.Raycast(o, toWall, out var hit, 2f, ~0, QueryTriggerInteraction.Ignore)) return false;
        string n = hit.collider.name;
        if (!(n.StartsWith("Mur_") || (n.StartsWith("Allege_") && h < WIN_B - .02f))) return false;
        surface = hit.point; surface.y = r.y;
        return true;
    }

    /// <summary>
    /// Vérifie qu'un vrai mur plein est derrière la zone (ni porte, ni fenêtre, ni meuble, ni escalier) :
    /// rayons tirés depuis la pièce vers le mur, sur la largeur et la hauteur de l'objet.
    /// </summary>
    static bool SolidWallBehind(Vector3 frontCenter, Vector3 toWall, Vector3 along, float width, float y0, float y1, float maxDist, float floorY)
    {
        int nLat = Mathf.Max(3, Mathf.CeilToInt(width / .3f) + 1);   // un rayon tous les 30 cm : aucune fenêtre ne passe entre deux
        for (int i = 0; i < nLat; i++)
        {
            float lat = Mathf.Lerp(-1f, 1f, i / (float)(nLat - 1)) * Mathf.Max(width / 2f - .05f, 0f);
            for (float h = y0; h <= y1 + .001f; h += Mathf.Max((y1 - y0) / 3f, .05f))
            {
                var o = frontCenter + along * lat; o.y = h;
                if (!Physics.Raycast(o, toWall, out var hit, maxDist, ~0, QueryTriggerInteraction.Ignore)) return false;
                string n = hit.collider.name;
                bool wall = n.StartsWith("Mur_") || (n.StartsWith("Allege_") && h < floorY + WIN_B - .02f);
                if (!wall) return false;
                if (y1 - y0 < .01f) break;
            }
        }
        return true;
    }

    // Pas devant une porte, ni sur un point d'apparition / une cachette / un escalier
    static bool AwayFromAccess(Room r, Vector3 c, float radius, bool small, List<Vector3> keep)
    {
        var flat = new Vector2(c.x, c.z);
        foreach (var (dgo, _, _) in doorRecords)
        {
            var dp = dgo.transform.position;
            if (Mathf.Abs(dp.y - r.y) < 1.5f && Vector2.Distance(new Vector2(dp.x, dp.z), flat) < 1.35f + radius * .6f) return false;
        }
        foreach (var kv in spawnPos)
            if (Mathf.Abs(kv.Value.y - r.y) < 1.5f && Vector2.Distance(new Vector2(kv.Value.x, kv.Value.z), flat) < (small ? .45f : .8f) + radius) return false;
        if (keep != null)
            foreach (var k in keep)
                if (Mathf.Abs(k.y - r.y) < 1.5f && Vector2.Distance(new Vector2(k.x, k.z), flat) < .75f + radius) return false;
        if (InStairArea(c, radius, r.y)) return false;
        if (!Physics.Raycast(new Vector3(c.x, r.y + .3f, c.z), Vector3.down, .6f)) return false; // trémie
        return true;
    }

    static GameObject Spawn(Transform parent, Furn it, Vector3 center, float yaw, bool collider)
    {
        var go = Box(parent, FurnName(it), Vector3.zero, it.size, it.mat != null && mats.ContainsKey(it.mat) ? it.mat : "Mobilier", collider);
        go.transform.position = center;
        go.transform.rotation = Quaternion.Euler(0, yaw, 0);
        if (it.mat != null && it.mat.StartsWith("Art_")) go.GetComponent<Renderer>().sharedMaterial = ArtMaterial(it.mat.Substring(4));
        return go;
    }

    static void RegisterSurface(Room r, Furn it, GameObject go)
    {
        if (it.size.y >= .35f && it.size.y <= 1.3f && it.size.x >= .35f && it.size.z >= .3f && surfaces.TryGetValue(r.piece, out var l)) l.Add(go.transform);
    }

    /// <summary>Meuble contre un mur : les meubles se suivent le long des murs (rangement logique), dos au mur.</summary>
    static bool PlaceAgainstWall(Room r, Furn it, Transform parent, System.Random rng, List<Vector3> keep)
    {
        int start = rng.Next(4);
        for (int k = 0; k < 4; k++)
        {
            int side = (start + k) % 4;
            var (yaw, toWall) = Walls[side];
            var along = side < 2 ? Vector3.right : Vector3.forward;
            var (a, b) = WallRange(r, side);
            // modèle plus profond que large (dessiné de côté) : on le tourne pour que son grand côté longe le mur
            float extra = it.size.z > it.size.x * 1.25f ? 90f : 0f;
            float half = (extra != 0f ? it.size.z : it.size.x) / 2f, depth = extra != 0f ? it.size.x : it.size.z;
            bool rev = rng.Next(2) == 0;
            // on part d'un coin et on avance : les meubles se collent les uns aux autres
            for (float s = a + half + .12f; s <= b - half - .12f; s += .1f)
            {
                float ss = rev ? a + b - s : s;
                if (!WallSurface(r, side, ss, .3f, out var wp)) continue;
                var c = wp - toWall * (.03f + depth / 2f);
                c.y = r.y + it.lift + it.size.y / 2f;
                var rot = Quaternion.Euler(0, yaw, 0);
                if (!AwayFromAccess(r, c, Mathf.Max(half, depth / 2f), false, keep)) continue;
                if (Physics.CheckBox(c + Vector3.up * .02f, it.size / 2f * .98f, Quaternion.Euler(0, yaw + extra, 0), ~0, QueryTriggerInteraction.Ignore)) continue;
                // devant le meuble : 0,7 m libre pour passer / l'ouvrir
                var front = c - toWall * (depth / 2f + .37f); front.y = r.y + .9f;
                if (Physics.CheckBox(front, new Vector3(half * .9f, .7f, .32f), rot, ~0, QueryTriggerInteraction.Ignore)) continue;
                var fc = c - toWall * (depth / 2f - .02f);
                if (!SolidWallBehind(fc, toWall, along, half * 2f, r.y + .25f, r.y + Mathf.Min(it.size.y + it.lift, 2.3f) - .05f, depth + .5f, r.y)) continue;
                var go = Spawn(parent, it, c, yaw + extra, true);
                RegisterSurface(r, it, go);
                return true;
            }
        }
        return false;
    }

    /// <summary>Meuble libre dans la pièce : garde un passage (margin) autour de lui.</summary>
    static bool PlaceFree(Room r, Furn it, Transform parent, System.Random rng, List<Vector3> keep, float margin)
    {
        for (int attempt = 0; attempt < 80; attempt++)
        {
            float m = Mathf.Max(it.size.x, it.size.z) / 2f + margin;
            var c = new Vector3(Lerp(r.x0 + m, r.x1 - m, rng), r.y + it.size.y / 2f, Lerp(r.z0 + m, r.z1 - m, rng));
            float yaw = rng.Next(4) * 90f + (float)(rng.NextDouble() * 30 - 15);
            if (TryFree(r, it, parent, c, yaw, keep, margin, out var go)) { RegisterSurface(r, it, go); return true; }
        }
        return false;
    }

    static bool TryFree(Room r, Furn it, Transform parent, Vector3 c, float yaw, List<Vector3> keep, float margin, out GameObject go, bool collider = true)
    {
        go = null;
        var rot = Quaternion.Euler(0, yaw, 0);
        if (collider && !AwayFromAccess(r, c, Mathf.Max(it.size.x, it.size.z) / 2f, false, keep)) return false;
        if (collider && Physics.CheckBox(c + Vector3.up * .02f, it.size / 2f * .98f, rot, ~0, QueryTriggerInteraction.Ignore)) return false;
        if (margin > 0f)
        {
            var clear = new Vector3(it.size.x / 2f + margin, .5f, it.size.z / 2f + margin);
            if (Physics.CheckBox(new Vector3(c.x, r.y + .6f, c.z), clear, rot, ~0, QueryTriggerInteraction.Ignore)) return false;
        }
        go = Spawn(parent, it, c, yaw, collider);
        return true;
    }

    /// <summary>Petit objet posé sur un meuble bas de la pièce.</summary>
    static bool PlaceOnSurface(Room r, Furn it, Transform parent, System.Random rng)
    {
        if (!surfaces.TryGetValue(r.piece, out var list) || list.Count == 0) return false;
        for (int attempt = 0; attempt < 30; attempt++)
        {
            var s = list[rng.Next(list.Count)];
            if (s == null) continue;
            var rend = s.GetComponent<Renderer>();
            if (rend == null) continue;
            var b = rend.bounds;
            float ex = b.extents.x - it.size.x / 2f - .03f, ez = b.extents.z - it.size.z / 2f - .03f;
            if (ex < 0f || ez < 0f) continue;
            var c = new Vector3(b.center.x + (float)(rng.NextDouble() * 2 - 1) * ex, b.max.y + it.size.y / 2f + .002f, b.center.z + (float)(rng.NextDouble() * 2 - 1) * ez);
            var nb = new Bounds(c, it.size + Vector3.one * .04f);
            if (smallItems.Any(x => x.Intersects(nb))) continue;
            if (Physics.CheckBox(c + Vector3.up * .01f, it.size / 2f * .95f, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore)) continue;
            Spawn(parent, it, c, s.eulerAngles.y + (float)(rng.NextDouble() * 40 - 20), false);
            smallItems.Add(nb);
            return true;
        }
        return false;
    }

    /// <summary>Petit objet au sol (jouets, gravats, bouteilles...) : sans collider, jamais devant une porte.</summary>
    static bool PlaceFloorSmall(Room r, Furn it, Transform parent, System.Random rng, List<Vector3> keep)
    {
        for (int attempt = 0; attempt < 60; attempt++)
        {
            float m = Mathf.Max(it.size.x, it.size.z) / 2f + .3f;
            var c = new Vector3(Lerp(r.x0 + m, r.x1 - m, rng), r.y + it.size.y / 2f + .002f, Lerp(r.z0 + m, r.z1 - m, rng));
            if (!AwayFromAccess(r, c, Mathf.Max(it.size.x, it.size.z) / 2f, true, keep)) continue;
            var nb = new Bounds(c, it.size + Vector3.one * .1f);
            if (smallItems.Any(x => x.Intersects(nb))) continue;
            if (Physics.CheckBox(c + Vector3.up * .01f, it.size / 2f, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore)) continue;
            Spawn(parent, it, c, rng.Next(360), false);
            smallItems.Add(nb);
            return true;
        }
        return false;
    }

    /// <summary>
    /// Objet accroché au mur (tableau, tapisserie, horloge, placard mural...) à la hauteur lift (centre).
    /// Mur plein derrière (pas de fenêtre ni de porte), rien devant, pas sur une autre déco.
    /// Renvoie la position / rotation choisies (rotation : dos au mur, face à la pièce = +Z local).
    /// </summary>
    static GameObject PlaceOnWall(Room r, Furn it, Transform parent, System.Random rng, float lift)
    {
        if (TryWallSpot(r, it.size, lift, rng, out var c, out var yaw))
            return Spawn(parent, it, c, yaw, false);
        return null;
    }

    static bool TryWallSpot(Room r, Vector3 size, float lift, System.Random rng, out Vector3 center, out float yaw)
    {
        center = default; yaw = 0f;
        float ceil = r.piece == "Abri" ? 2.4f : 2.6f;
        float cy = Mathf.Min(r.y + lift, r.y + ceil - size.y / 2f - .08f);
        for (int attempt = 0; attempt < 60; attempt++)
        {
            int side = rng.Next(4);
            var (yw, toWall) = Walls[side];
            var along = side < 2 ? Vector3.right : Vector3.forward;
            var (a, b) = WallRange(r, side);
            float half = size.x / 2f;
            if (b - a < size.x + .4f) continue;
            float s = Lerp(a + half + .2f, b - half - .2f, rng);
            if (!WallSurface(r, side, s, cy - r.y, out var wp)) continue;
            var c = wp - toWall * (.012f + size.z / 2f);
            c.y = cy;
            var fc = c - toWall * (size.z / 2f + .25f);
            // vrai mur derrière, sur toute la surface, et rien entre la pièce et l'objet (meuble haut, armoire...)
            if (!SolidWallBehind(fc, toWall, along, size.x, cy - size.y / 2f + .02f, cy + size.y / 2f - .02f, size.z + 1f, r.y)) continue;
            var nb = new Bounds(c, new Vector3(Mathf.Abs(along.x) * size.x + .25f, size.y + .2f, Mathf.Abs(along.z) * size.x + .25f));
            if (wallDeco.Any(x => x.Intersects(nb))) continue;
            // pas au-dessus d'une porte proche (battant ouvert)
            bool nearDoor = false;
            foreach (var (dgo, _, _) in doorRecords)
            {
                var dp = dgo.transform.position;
                if (Mathf.Abs(dp.y - r.y) < 1.5f && Vector2.Distance(new Vector2(dp.x, dp.z), new Vector2(c.x, c.z)) < .9f + half) nearDoor = true;
            }
            if (nearDoor) continue;
            wallDeco.Add(nb);
            center = c; yaw = yw;
            return true;
        }
        return false;
    }

    /// <summary>Toile d'araignée dans un coin du plafond.</summary>
    static bool PlaceCorner(Room r, Furn it, Transform parent, System.Random rng)
    {
        float ceil = r.piece == "Abri" ? 2.4f : 2.6f;
        for (int attempt = 0; attempt < 8; attempt++)
        {
            int k = rng.Next(4);
            float x = k % 2 == 0 ? r.x0 + .35f : r.x1 - .35f, z = k < 2 ? r.z0 + .35f : r.z1 - .35f;
            var c = new Vector3(x, r.y + ceil - it.size.y / 2f - .02f, z);
            var nb = new Bounds(c, it.size);
            if (smallItems.Any(b => b.Intersects(nb))) continue;
            float yaw = Mathf.Atan2((r.x0 + r.x1) / 2f - x, (r.z0 + r.z1) / 2f - z) * Mathf.Rad2Deg;
            Spawn(parent, it, c, yaw, false);
            smallItems.Add(nb);
            return true;
        }
        return false;
    }

    // ------------------------------------------------------------------------------------------------ ensembles composés

    static Furn Model(string model) { var f = new Furn { model = model, mode = Mode.Libre }; var s = ModelSize(model); f.size = s ?? new Vector3(.5f, .9f, .5f); if (s == null) f.model = null; f.name = model.Replace('/', '-'); f.mat = "Bois"; return f; }

    // Pose à un endroit précis (petits décalages si la place est prise)
    static GameObject At(Room r, Transform parent, Furn it, Vector3 p, float yaw, List<Vector3> keep, bool collider = true, float margin = 0f)
    {
        foreach (var d in new[] { Vector3.zero, new Vector3(.15f, 0, 0), new Vector3(-.15f, 0, 0), new Vector3(0, 0, .15f), new Vector3(0, 0, -.15f), new Vector3(.3f, 0, 0), new Vector3(-.3f, 0, 0) })
        {
            var c = p + d; c.y = r.y + it.size.y / 2f + (collider ? 0f : .003f);
            if (TryFree(r, it, parent, c, yaw, keep, margin, out var go, collider)) return go;
        }
        return null;
    }

    static void Compose(Room r, Transform parent, System.Random rng, List<Vector3> keep, ref int placed)
    {
        GameObject Find(string n) { var g = GameObject.Find(n); return g != null && InRoom(r, g.transform.position) ? g : null; }

        switch (r.piece)
        {
            case "Salon":
            {
                // Coin télé : tapis, table basse entre le canapé et la télé, fauteuils de part et d'autre
                var sofa = Find("PH_Canape"); var tv = Find("PH_Tele");
                if (sofa == null || tv == null) break;
                var mid = (sofa.transform.position + tv.transform.position) / 2f;
                var rug = Model("Salon/Tapis_Sol"); if (At(r, parent, rug, mid, 0f, null, false) != null) placed++;
                var table = At(r, parent, Model("Salon/Table_Basse"), mid, 0f, keep);
                if (table != null) { placed++; surfaces[r.piece].Add(table.transform); }
                if (At(r, parent, Model("Salon/Fauteuil"), mid + new Vector3(-2f, 0, 0), 90f, keep) != null) placed++;
                if (At(r, parent, Model("Salon/Fauteuil_Floral"), mid + new Vector3(2f, 0, -.4f), -90f, keep) != null) placed++;
                // lampadaire au bout du canapé
                var sb = sofa.GetComponent<Renderer>().bounds;
                if (At(r, parent, Model("Salon/Lampadaire"), new Vector3(sb.min.x - .35f, r.y, sb.center.z + .2f), 0f, keep) != null
                    || At(r, parent, Model("Salon/Lampadaire"), new Vector3(sb.max.x + .35f, r.y, sb.center.z + .2f), 0f, keep) != null) placed++;
                break;
            }
            case "SalleAManger":
            {
                // 6 chaises autour de la grande table (une cassée, une renversée à côté)
                var t = Find("PH_Table"); if (t == null) break;
                var p = t.transform.position; var sz = t.GetComponent<Renderer>().bounds.size;
                string[] chairs = { "Salle_Manger/Chaise", "Salle_Manger/Chaise", "Salle_Manger/Chaise_Cassee", "Salle_Manger/Chaise", "Salle_Manger/Chaise", "Salle_Manger/Chaise" };
                int i = 0;
                foreach (float dx in new[] { -.75f, 0f, .75f })
                    foreach (int side in new[] { -1, 1 })
                    {
                        var f = Model(chairs[i++ % chairs.Length]);
                        var c = p + new Vector3(dx * sz.x / 2.6f * 1.6f, 0, side * (sz.z / 2f + f.size.z / 2f - .05f));
                        if (At(r, parent, f, c, side > 0 ? 180f : 0f, keep) != null) placed++;
                    }
                if (At(r, parent, Model("Salle_Manger/Chaise_Renversee"), p + new Vector3(sz.x / 2f + .9f, 0, .3f), 70f, keep) != null) placed++;
                var rug = Model("Salon/Tapis_Sol"); if (At(r, parent, rug, p, 90f, null, false) != null) placed++;
                break;
            }
            case "Cuisine":
            {
                // Table de cuisine au centre avec tabourets / chaises
                var c = new Vector3((r.x0 + r.x1) / 2f + .3f, r.y, (r.z0 + r.z1) / 2f - .3f);
                var tf = Model("Salle_Manger/Table_Cuisine");
                var table = At(r, parent, tf, c, 0f, keep, true, .9f) ?? At(r, parent, tf, c + new Vector3(0, 0, -1f), 0f, keep, true, .9f);
                if (table == null) break;
                placed++; surfaces[r.piece].Add(table.transform);
                var p = table.transform.position;
                if (At(r, parent, Model("Cuisine/Tabouret"), p + new Vector3(0, 0, -(tf.size.z / 2f + .3f)), 0f, keep) != null) placed++;
                if (At(r, parent, Model("Cuisine/Tabouret"), p + new Vector3(0, 0, tf.size.z / 2f + .3f), 0f, keep) != null) placed++;
                if (At(r, parent, Model("Salle_Manger/Chaise"), p + new Vector3(-(tf.size.x / 2f + .3f), 0, 0), 90f, keep) != null) placed++;
                if (At(r, parent, Model("Salle_Manger/Chaise_Renversee"), p + new Vector3(tf.size.x / 2f + .7f, 0, .4f), -110f, keep) != null) placed++;
                break;
            }
            case "Chambre1": case "Chambre2": case "Chambre3": case "Grenier": case "ChambreEnfant":
            {
                // Chevets de part et d'autre de la tête du lit, tapis au pied du lit
                var bed = Find("Cachette_Lit_" + r.piece); if (bed == null) break;
                var bt = bed.transform;
                var head = bt.position + bt.forward * .8f;   // tête de lit côté +Z local du blockout
                if (r.piece != "Grenier")
                    foreach (int s in new[] { -1, 1 })
                    {
                        var ch = At(r, parent, Model("Chambre/Table_Chevet"), head + bt.right * s * 1.05f, bt.eulerAngles.y + 180f, null);
                        if (ch != null) { placed++; surfaces[r.piece].Add(ch.transform); }
                    }
                if (r.piece != "Grenier" && At(r, parent, Model("Salon/Tapis_Sol"), bt.position - bt.forward * 1.6f, bt.eulerAngles.y + 90f, null, false) != null) placed++;
                break;
            }
            case "Entree":
            {
                // Paillasson devant la porte d'entrée
                if (At(r, parent, Model("Entree/Paillasson"), new Vector3(0f, r.y, -6.3f), 0f, null, false) != null) placed++;
                break;
            }
        }
    }

    // ------------------------------------------------------------------------------------------------ tags d'enfant

    // Tags écrits comme par un enfant (consigne 25/11/2026) : grands, lettres espacées et mal formées
    static readonly string[] TagTexts =
    {
        "DORS", "IL T'ATTEND", "LE PETIT LOUP GRIS", "NE CHANTE PLUS", "IL MORD LE COTE", "SANS REFLET", "MAMIE CHANTE PAS",
        "IL EST DANS LE MUR", "REGARDE PAS", "CACHE TOI", "IL A FAIM", "VOLK", "IL VOIT TOUT", "NE COURS PAS",
        "J'AI PEUR", "OU EST MAMAN", "IL MANGE", "TROP DE DENTS", "AU PLAFOND", "FERME LES YEUX", "PAS DE BRUIT",
        "IL REVIENT", "DERRIERE TOI", "AIDEZ MOI", "1 2 3 LOUP", "IL COMPTE", "IL EST LA", "CHUT",
    };

    static void BuildTags()
    {
        var rng = new System.Random(666);
        int n = 0, ti = 0;
        foreach (var r in Rooms())
        {
            if (r.piece == "Abri" || r.piece == "Placard") continue;
            int want = r.piece.StartsWith("Palier") || r.piece == "Cellier" ? 1 : 2;
            if (r.piece == "ChambreEnfant" || r.piece == "Cave") want = 3;
            for (int k = 0; k < want; k++)
            {
                string txt = TagTexts[ti % TagTexts.Length];
                float letter = .5f;   // espacement des lettres (m)
                int longest = txt.Split(' ').Max(w => w.Length);
                // une ligne si ça tient, sinon un mot par ligne
                float wLine = txt.Length * letter, lines = 1;
                if (wLine > Mathf.Min(r.x1 - r.x0, r.z1 - r.z0) - 1f) { wLine = longest * letter; lines = txt.Split(' ').Length; }
                var size = new Vector3(wLine * 1.1f + .2f, lines * .62f + .1f, .02f);
                if (!TryWallSpot(r, size, Mathf.Min(1.5f + (lines - 1) * .25f, 1.9f), rng, out var c, out var yaw)) continue;
                ti++;
                // le texte se lit vers -Z local : on le retourne vers la pièce
                var w = WorldWriting.Create(lines > 1 ? txt.Replace(" ", "\n") : txt, c + Quaternion.Euler(0, yaw, 0) * Vector3.forward * .01f, Quaternion.Euler(0f, yaw + 180f, 0f), 4.2f, Group(zones[r.zone], "Mobilier"));
                w.childish = true;
                w.letterSpacing = letter;
                w.seed = ti * 31 + k;
                if (rng.NextDouble() < .3) w.color = new Color(.08f, .06f, .06f, .92f);   // fusain
                w.Refresh();
                n++;
            }
        }
        Debug.Log($"[Aménagement] {n} tags d'enfant sur les murs.");
    }

    // ------------------------------------------------------------------------------------------------ tableaux effrayants (textures générées)

    static readonly Dictionary<string, Material> artMats = new Dictionary<string, Material>();

    static Material ArtMaterial(string kind)
    {
        if (artMats.TryGetValue(kind, out var m) && m != null) return m;
        const string dir = "Assets/World/Textures";
        if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder("Assets/World", "Textures");
        string png = $"{dir}/Art_{kind}.png";
        if (!System.IO.File.Exists(png))
        {
            var tex = CreepyArt.Generate(kind);
            System.IO.File.WriteAllBytes(png, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(png);
        }
        string matPath = $"{MatFolder}/BO_Art_{kind}.mat";
        m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, matPath); }
        m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(png));
        m.SetColor("_BaseColor", Color.white);
        m.SetFloat("_Smoothness", kind == "Tapisserie" ? .05f : .35f);
        EditorUtility.SetDirty(m);
        artMats[kind] = m;
        return m;
    }

    // ------------------------------------------------------------------------------------------------ fusible

    /// <summary>Boîte à fusible au sous-sol (cube provisoire, modèle Blender à venir).</summary>
    static void BuildFuseBox()
    {
        var parent = Group(zones["SousSol"], "Mobilier");
        var root = new GameObject("BoiteAFusible").transform;
        root.SetParent(parent, false);
        // mur nord de la cave, à l'ouest du bas de l'escalier (jamais sur les marches) ; la face regarde vers la pièce (-Z)
        root.position = new Vector3(.6f, Y_SS + 1.45f, HZ - EXT / 2f - .1f);
        root.rotation = Quaternion.Euler(0, 180f, 0);
        var body = Box(root, "Boitier", Vector3.zero, new Vector3(.45f, .6f, .18f), "Metal", true);
        var leverPivot = new GameObject("Levier").transform;
        leverPivot.SetParent(root, false);
        leverPivot.localPosition = new Vector3(0, -.05f, .1f);
        Box(leverPivot, "Poignee", new Vector3(0, .1f, 0), new Vector3(.05f, .2f, .05f), "Rouille", false);
        var led = Box(root, "Voyant", new Vector3(.15f, .22f, .095f), new Vector3(.05f, .05f, .02f), "Serrure", false);
        var fb = root.gameObject.AddComponent<FuseBox>();
        var col = root.gameObject.AddComponent<BoxCollider>(); col.size = new Vector3(.6f, .8f, .4f); col.center = new Vector3(0, 0, .12f);
        var so = new SerializedObject(fb);
        so.FindProperty("indicator").objectReferenceValue = led.GetComponent<Renderer>();
        so.FindProperty("lever").objectReferenceValue = leverPivot;
        so.ApplyModifiedPropertiesWithoutUndo();
        Physics.SyncTransforms();
    }
}
