using System.Collections.Generic;
using UnityEngine;

// Décor provisoire (formes simples, remplacées plus tard par les modèles Blender) :
// - toutes les pièces meublées (meubles, objets, jouets) ;
// - jardin complet (forêt, pierres, haies, portails, grillage, puits, balançoire, serre, potager,
//   petit cimetière, voiture abandonnée...).
// Placement contrôlé : jamais devant une porte, sur un point d'apparition, devant une cachette,
// au-dessus d'une trémie d'escalier, ni dans un autre objet.
public static partial class WorldBlockoutBuilder
{
    enum Mode { Mur, Libre, Petit }

    struct Furn
    {
        public string name, mat; public Vector3 size; public Mode mode; public int count; public float lift;
        public Furn(string name, float w, float h, float d, string mat, Mode mode, int count = 1, float lift = 0f)
        { this.name = name; size = new Vector3(w, h, d); this.mat = mat; this.mode = mode; this.count = count; this.lift = lift; }
    }

    static Furn F(string n, float w, float h, float d, string m, Mode mode, int c = 1, float lift = 0f) => new Furn(n, w, h, d, m, mode, c, lift);

    // Inspiré des maisons de jeux d'horreur (salon vieillot, chambre d'enfant pleine de jouets, grenier encombré...)
    static Dictionary<string, Furn[]> Catalog() => new Dictionary<string, Furn[]>
    {
        ["Salon"] = new[] {
            F("Fauteuil", .9f, .9f, .9f, "Tissu", Mode.Libre, 2), F("TableBasse", 1.1f, .45f, .6f, "Bois", Mode.Libre),
            F("Bibliotheque", 1.6f, 2f, .4f, "BoisFonce", Mode.Mur), F("Commode", 1.2f, .9f, .5f, "Bois", Mode.Mur),
            F("HorlogeComtoise", .5f, 2f, .35f, "BoisFonce", Mode.Mur), F("Cheminee", 1.6f, 1.2f, .5f, "Pierre", Mode.Mur),
            F("LampeSurPied", .3f, 1.6f, .3f, "Metal", Mode.Libre), F("Carton", .5f, .4f, .4f, "Carton", Mode.Libre, 2),
            F("Coussin", .4f, .12f, .4f, "TissuVert", Mode.Petit, 2), F("PileDeLivres", .3f, .25f, .22f, "BoisFonce", Mode.Petit, 2) },
        ["Cuisine"] = new[] {
            F("Table", 1.4f, .75f, .9f, "Bois", Mode.Libre), F("Chaise", .45f, .9f, .45f, "Bois", Mode.Libre, 3),
            F("Cuisiniere", .7f, .9f, .65f, "Metal", Mode.Mur), F("Buffet", 1.2f, 1.8f, .5f, "Bois", Mode.Mur),
            F("PlacardHaut", 1.4f, .7f, .35f, "Bois", Mode.Mur, 1, 1.5f), F("Poubelle", .4f, .6f, .4f, "Metal", Mode.Mur),
            F("Bouteille", .08f, .3f, .08f, "Verre", Mode.Petit, 3), F("Casserole", .3f, .15f, .3f, "Metal", Mode.Petit) },
        ["SalleAManger"] = new[] {
            F("Chaise", .45f, .9f, .45f, "Bois", Mode.Libre, 5), F("Vaisselier", 1.6f, 2f, .5f, "BoisFonce", Mode.Mur),
            F("Desserte", 1.2f, .9f, .45f, "Bois", Mode.Mur), F("PlanteMorte", .45f, 1f, .45f, "Terre", Mode.Libre),
            F("Assiette", .28f, .03f, .28f, "Ceramique", Mode.Petit, 3) },
        ["Entree"] = new[] {
            F("PorteManteau", .4f, 1.8f, .4f, "BoisFonce", Mode.Mur), F("MeubleChaussures", .9f, .5f, .35f, "Bois", Mode.Mur),
            F("Parapluie", .1f, .9f, .1f, "Metal", Mode.Petit), F("Bottes", .3f, .3f, .15f, "Rouille", Mode.Petit) },
        ["Chambre1"] = Bedroom(), ["Chambre2"] = Bedroom(), ["Chambre3"] = Bedroom(),
        ["ChambreEnfant"] = new[] {
            F("CoffreAJouets", .9f, .5f, .5f, "JouetRouge", Mode.Mur), F("Bureau", 1f, .75f, .5f, "JouetBleu", Mode.Mur),
            F("EtagerePeluches", 1f, 1.5f, .3f, "Bois", Mode.Mur), F("ChevalABascule", .9f, .8f, .35f, "Bois", Mode.Libre),
            F("ChaiseEnfant", .35f, .6f, .35f, "JouetJaune", Mode.Libre), F("MaisonDePoupee", .8f, .9f, .4f, "JouetRouge", Mode.Mur),
            F("Cube", .15f, .15f, .15f, "JouetRouge", Mode.Petit, 2), F("Cube", .15f, .15f, .15f, "JouetBleu", Mode.Petit, 2),
            F("Cube", .15f, .15f, .15f, "JouetJaune", Mode.Petit, 2), F("Poupee", .15f, .35f, .1f, "Peluche", Mode.Petit, 2),
            F("Peluche", .3f, .35f, .25f, "Peluche", Mode.Petit, 2), F("Train", .4f, .12f, .15f, "JouetBleu", Mode.Petit),
            F("Ballon", .25f, .25f, .25f, "JouetRouge", Mode.Petit) },
        ["SalleDeBain"] = new[] {
            F("Baignoire", 1.7f, .6f, .8f, "Ceramique", Mode.Mur), F("Lavabo", .6f, .85f, .45f, "Ceramique", Mode.Mur),
            F("Toilettes", .45f, .8f, .65f, "Ceramique", Mode.Mur), F("Meuble", .8f, .9f, .4f, "Bois", Mode.Mur),
            F("Serviette", .4f, .05f, .3f, "Drap", Mode.Petit) },
        ["Debarras"] = new[] {
            F("Etagere", 1.6f, 2f, .45f, "Metal", Mode.Mur, 2), F("Carton", .5f, .4f, .4f, "Carton", Mode.Libre, 4),
            F("Echelle", .5f, 2.1f, .12f, "Bois", Mode.Mur), F("Aspirateur", .35f, .3f, .35f, "Metal", Mode.Petit) },
        ["Grenier"] = new[] {
            F("Malle", 1f, .6f, .55f, "Bois", Mode.Libre, 2), F("MeubleDrape", 1.2f, 1.4f, .6f, "Drap", Mode.Libre, 3),
            F("Mannequin", .4f, 1.6f, .4f, "Drap", Mode.Libre), F("RockingChair", .7f, 1f, .9f, "BoisFonce", Mode.Libre),
            F("Carton", .5f, .4f, .4f, "Carton", Mode.Libre, 5), F("VieuxJouet", .25f, .2f, .2f, "JouetJaune", Mode.Petit, 2),
            F("CadreRetourne", .6f, .05f, .8f, "BoisFonce", Mode.Petit) },
        ["Placard"] = new[] { F("Etagere", 1.6f, 2f, .45f, "Bois", Mode.Mur, 2), F("Carton", .5f, .4f, .4f, "Carton", Mode.Libre, 2) },
        ["Palier1"] = new[] { F("Console", 1f, .8f, .35f, "BoisFonce", Mode.Mur), F("Vase", .25f, .3f, .25f, "Ceramique", Mode.Petit) },
        ["Palier2"] = new[] { F("Chaise", .45f, .9f, .45f, "Bois", Mode.Mur), F("Carton", .5f, .4f, .4f, "Carton", Mode.Mur) },
        ["Cave"] = new[] {
            F("EtagereBocaux", 1.6f, 1.8f, .45f, "Metal", Mode.Mur, 2), F("Etabli", 1.8f, .9f, .7f, "Bois", Mode.Mur),
            F("Tonneau", .6f, .9f, .6f, "BoisFonce", Mode.Libre, 3), F("Carton", .5f, .4f, .4f, "Carton", Mode.Libre, 3),
            F("VieuxFrigo", .7f, 1.6f, .65f, "Ceramique", Mode.Mur), F("Bocal", .15f, .2f, .15f, "Verre", Mode.Petit, 3) },
        ["Chaufferie"] = new[] {
            F("Cuve", 1.2f, 1.6f, 1.2f, "Rouille", Mode.Libre), F("EtagereOutils", 1.4f, 1.8f, .4f, "Metal", Mode.Mur),
            F("Carton", .5f, .4f, .4f, "Carton", Mode.Libre, 2), F("Seau", .3f, .3f, .3f, "Metal", Mode.Petit) },
        ["Cellier"] = new[] { F("EtagereConserves", 1.6f, 1.8f, .4f, "Bois", Mode.Mur, 2), F("Sac", .5f, .5f, .35f, "Carton", Mode.Libre, 2) },
    };

    static Furn[] Bedroom() => new[] {
        F("TableDeNuit", .45f, .55f, .4f, "Bois", Mode.Mur, 2), F("Commode", 1.2f, .9f, .5f, "Bois", Mode.Mur),
        F("Coiffeuse", 1f, .75f, .45f, "BoisFonce", Mode.Mur), F("Chaise", .45f, .9f, .45f, "Bois", Mode.Libre),
        F("Valise", .6f, .4f, .25f, "Rouille", Mode.Libre), F("Chausson", .25f, .08f, .12f, "Tissu", Mode.Petit, 2),
        F("Livre", .2f, .05f, .28f, "BoisFonce", Mode.Petit) };

    // Points à garder libres : cachettes (entrée / sortie)
    static List<Vector3> KeepFreePoints()
    {
        var pts = new List<Vector3>();
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (!t.name.StartsWith("Cachette_")) continue;
            pts.Add(t.position);
            bool bed = t.name.StartsWith("Cachette_Lit");
            pts.Add(bed ? t.position + t.right * 1.1f : t.position + t.forward * 1.1f);
            if (bed) pts.Add(t.position - t.right * 1.1f);
        }
        return pts;
    }

    static void BuildRoomFurniture()
    {
        Physics.SyncTransforms();
        var catalog = Catalog();
        var keep = KeepFreePoints();
        var rng = new System.Random(2024);
        int placed = 0, skipped = 0;
        foreach (var r in Rooms())
        {
            if (!catalog.TryGetValue(r.piece, out var items)) continue;
            var parent = Group(Group(zones[r.zone], "Mobilier"), r.piece);
            foreach (var it in items)
                for (int c = 0; c < it.count; c++)
                {
                    if (PlaceOne(r, it, parent, rng, keep)) placed++;
                    else skipped++;
                    Physics.SyncTransforms();
                }
        }
        Debug.Log($"[Blockout] Mobilier : {placed} objets posés ({skipped} sans place).");
    }

    static bool PlaceOne(Room r, Furn it, Transform parent, System.Random rng, List<Vector3> keep)
    {
        bool small = it.mode == Mode.Petit;
        float inset = small ? .5f : .25f;
        for (int attempt = 0; attempt < 50; attempt++)
        {
            float yaw; Vector3 c;
            if (it.mode == Mode.Mur)
            {
                int side = rng.Next(4);
                float halfW = it.size.x / 2f + .2f, off = it.size.z / 2f + .17f;
                if (side == 0) { c = new Vector3(Lerp(r.x0 + halfW, r.x1 - halfW, rng), 0, r.z0 + off); yaw = 0f; }
                else if (side == 1) { c = new Vector3(Lerp(r.x0 + halfW, r.x1 - halfW, rng), 0, r.z1 - off); yaw = 180f; }
                else if (side == 2) { c = new Vector3(r.x0 + off, 0, Lerp(r.z0 + halfW, r.z1 - halfW, rng)); yaw = 90f; }
                else { c = new Vector3(r.x1 - off, 0, Lerp(r.z0 + halfW, r.z1 - halfW, rng)); yaw = -90f; }
            }
            else
            {
                float m = Mathf.Max(it.size.x, it.size.z) / 2f + inset;
                c = new Vector3(Lerp(r.x0 + m, r.x1 - m, rng), 0, Lerp(r.z0 + m, r.z1 - m, rng));
                yaw = rng.Next(24) * 15f;
            }
            c.y = r.y + it.lift + it.size.y / 2f;
            var rot = Quaternion.Euler(0, yaw, 0);
            Vector2 flat = new Vector2(c.x, c.z);
            float radius = Mathf.Max(it.size.x, it.size.z) / 2f;

            // Pas devant une porte, ni sur un point d'apparition, ni devant une cachette
            bool bad = false;
            foreach (var (dgo, _, _) in doorRecords)
            {
                var dp = dgo.transform.position;
                if (Mathf.Abs(dp.y - r.y) < 1.5f && Vector2.Distance(new Vector2(dp.x, dp.z), flat) < 1.45f + radius * .6f) { bad = true; break; }
            }
            if (bad) continue;
            foreach (var kv in spawnPos)
                if (Mathf.Abs(kv.Value.y - r.y) < 1.5f && Vector2.Distance(new Vector2(kv.Value.x, kv.Value.z), flat) < (small ? .55f : .85f) + radius) { bad = true; break; }
            if (bad) continue;
            foreach (var k in keep)
                if (Mathf.Abs(k.y - r.y) < 1.5f && Vector2.Distance(new Vector2(k.x, k.z), flat) < .75f + radius) { bad = true; break; }
            if (bad) continue;
            // Sol présent sous l'objet (pas au-dessus d'une trémie) et place libre
            if (!Physics.Raycast(new Vector3(c.x, r.y + .3f, c.z), Vector3.down, .6f)) continue;
            if (InStairArea(c, radius, r.y)) continue;
            if (Physics.CheckBox(c + Vector3.up * .02f, it.size / 2f * .98f, rot, ~0, QueryTriggerInteraction.Ignore)) continue;

            var go = Box(parent, it.name, c, it.size, it.mat, !small);
            go.transform.localRotation = rot;
            return true;
        }
        return false;
    }

    // Abords des escaliers toujours libres (arrivées, départs, passage du cellier vers la cave)
    static readonly (float y, Rect r)[] StairAreas =
    {
        (Y_RDC, Rect.MinMaxRect(8.2f, 1f, 10f, 7f)),     // cellier : passage jusqu'au haut de l'escalier de la cave
        (Y_RDC, Rect.MinMaxRect(4.4f, 5.2f, 10f, 7f)),   // trémie de la cave
        (Y_SS, Rect.MinMaxRect(2.3f, 5f, 5.4f, 7f)),     // bas de l'escalier de la cave
        (Y_E1, Rect.MinMaxRect(.8f, -.6f, 2.5f, 1f)),     // arrivée RDC → étage 1
        (Y_E2, Rect.MinMaxRect(-2.5f, -.6f, -.8f, 1f)),   // arrivée étage 1 → étage 2
    };

    static bool InStairArea(Vector3 c, float radius, float levelY)
    {
        foreach (var (y, rect) in StairAreas)
        {
            if (Mathf.Abs(y - levelY) > .5f) continue;
            var grown = Rect.MinMaxRect(rect.xMin - radius, rect.yMin - radius, rect.xMax + radius, rect.yMax + radius);
            if (grown.Contains(new Vector2(c.x, c.z))) return true;
        }
        return false;
    }

    static float Lerp(float a, float b, System.Random rng) => b <= a ? (a + b) / 2f : Mathf.Lerp(a, b, (float)rng.NextDouble());

    // ---------------------------------------------------------------- Jardin complet

    static bool GardenFree(Vector3 p, float r)
    {
        if (Mathf.Abs(p.x) > 38.3f - r || Mathf.Abs(p.z) > 38.3f - r) return false;      // dans la clôture
        if (Mathf.Abs(p.x) < 12.5f + r && Mathf.Abs(p.z) < 9.5f + r) return false;        // autour de la maison
        if (p.z < -10.5f + r) return false;                                                 // pelouse de devant dégagée (chemin, arrivée)
        if (p.x > -29f - r && p.x < -18f + r && p.z > -19f - r && p.z < -9f + r) return false; // abri
        foreach (var kv in spawnPos)
            if (kv.Key.StartsWith("SP_Jardin") && Vector2.Distance(new Vector2(kv.Value.x, kv.Value.z), new Vector2(p.x, p.z)) < 2.5f + r) return false;
        return !Physics.CheckBox(p + Vector3.up * 1.2f, new Vector3(r, 1.1f, r), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
    }

    static Vector3 RandomGardenPoint(System.Random rng) =>
        new Vector3((float)rng.NextDouble() * 76f - 38f, 0, (float)rng.NextDouble() * 49f - 10.5f);

    static void BuildGardenDecor()
    {
        var env = Group(zones["Jardin"], "Environnement");
        var rng = new System.Random(77);
        Physics.SyncTransforms();

        // Portails : portail double à l'avant, portail latéral, portail arrière (tous fermés)
        var gates = Group(env, "Portails");
        Gate(gates, "Portail_Avant", new Vector3(0, 0, -39.5f), true, 3f);
        Gate(gates, "Portail_Est", new Vector3(39.5f, 0, 0), false, 2.4f);
        Gate(gates, "Portail_Arriere", new Vector3(12f, 0, 39.5f), true, 3f);
        Box(gates, "BoiteAuxLettres", new Vector3(2.6f, .6f, -40.3f), new Vector3(.35f, 1.2f, .35f), "Rouille");

        // Piquets du grillage (côtés et arrière)
        var mesh = Group(env, "Grillage");
        for (float s = -37.5f; s <= 37.5f; s += 3f)
            foreach (var (x, z) in new[] { (s, 39.5f), (-39.5f, s), (39.5f, s) })
            {
                if ((Mathf.Abs(x - 12f) < 2f && z > 39f) || (x > 39f && Mathf.Abs(z) < 1.8f)) continue; // ouvertures des portails
                Box(mesh, "Piquet", new Vector3(x, .95f, z), new Vector3(.1f, 1.9f, .1f), "Metal", false);
            }
        Physics.SyncTransforms();

        // Ensembles fixes (posés seulement si la place est libre)
        var sets = Group(env, "Decor");
        TrySet(sets, new Vector3(-8f, 0, 22f), 2f, Well);
        TrySet(sets, new Vector3(8f, 0, 26f), 2.5f, Swing);
        TrySet(sets, new Vector3(26f, 0, 24f), 4f, Greenhouse);
        TrySet(sets, new Vector3(-25f, 0, 24f), 4.5f, Vegetables);
        TrySet(sets, new Vector3(28f, 0, -2f), 3.5f, Graveyard);
        TrySet(sets, new Vector3(-28f, 0, -3f), 3f, Car);
        TrySet(sets, new Vector3(15f, 0, 13f), 1.6f, Woodpile);
        TrySet(sets, new Vector3(-15f, 0, 16f), 1.2f, Kennel);
        TrySet(sets, new Vector3(33f, 0, 12f), 1.6f, Tank);
        TrySet(sets, new Vector3(-6f, 0, 32f), 1.5f, Bench);
        TrySet(sets, new Vector3(20f, 0, 5f), 1.5f, Bench);
        foreach (var lp in new[] { new Vector3(-14f, 0, 10.5f), new Vector3(14f, 0, 10.5f), new Vector3(0f, 0, 30f) })
            TrySet(sets, lp, .6f, Lamppost);
        TrySet(sets, new Vector3(-20f, 0, 8f), 1.2f, Wheelbarrow);

        // Forêt, arbres morts, pierres, buissons
        var trees = Group(env, "Arbres");
        int n = 0;
        for (int i = 0; i < 400 && n < 45; i++)
        {
            var p = RandomGardenPoint(rng);
            if (!GardenFree(p, 1.6f)) continue;
            var t = new GameObject("Arbre_Foret_" + (++n)).transform;
            t.SetParent(trees, false);
            t.position = p;
            float h = 3.5f + (float)rng.NextDouble() * 3f;
            Box(t, "Tronc", new Vector3(0, h / 2f, 0), new Vector3(.45f, h, .45f), "Tronc");
            float f = 2f + (float)rng.NextDouble() * 1.8f;
            Box(t, "Feuillage", new Vector3(0, h + f * .3f, 0), new Vector3(f, f * 1.2f, f), "Feuillage", false);
            Physics.SyncTransforms();
        }
        int dead = 0;
        for (int i = 0; i < 200 && dead < 8; i++)
        {
            var p = RandomGardenPoint(rng);
            if (!GardenFree(p, 1f)) continue;
            var t = new GameObject("ArbreMort_" + (++dead)).transform;
            t.SetParent(trees, false);
            t.position = p;
            Box(t, "Tronc", new Vector3(0, 2.2f, 0), new Vector3(.35f, 4.4f, .35f), "Tronc");
            var b1 = Box(t, "Branche", new Vector3(.5f, 3.2f, 0), new Vector3(1.3f, .12f, .12f), "Tronc", false);
            b1.transform.localRotation = Quaternion.Euler(0, 0, 30f);
            var b2 = Box(t, "Branche", new Vector3(-.4f, 3.8f, .2f), new Vector3(1f, .1f, .1f), "Tronc", false);
            b2.transform.localRotation = Quaternion.Euler(0, 40f, -35f);
            Physics.SyncTransforms();
        }
        var rocks = Group(env, "Pierres");
        int rk = 0;
        for (int i = 0; i < 300 && rk < 30; i++)
        {
            var p = RandomGardenPoint(rng);
            float s = .3f + (float)rng.NextDouble() * 1.1f;
            if (!GardenFree(p, s)) continue;
            var go = Box(rocks, "Pierre_" + (++rk), p + Vector3.up * s * .35f, new Vector3(s, s * .7f, s * 1.2f), "Pierre", s > .5f);
            go.transform.localRotation = Quaternion.Euler(rng.Next(-15, 15), rng.Next(0, 360), rng.Next(-15, 15));
            Physics.SyncTransforms();
        }
        var bushes = Group(env, "Buissons");
        int bu = 0;
        for (int i = 0; i < 300 && bu < 20; i++)
        {
            var p = RandomGardenPoint(rng);
            float s = .9f + (float)rng.NextDouble() * 1.2f;
            if (!GardenFree(p, s / 2f + .2f)) continue;
            Box(bushes, "Buisson_" + (++bu), p + Vector3.up * .5f, new Vector3(s, 1f, s * .8f), "Haie");
            Physics.SyncTransforms();
        }
        Debug.Log($"[Blockout] Jardin : {n} arbres, {dead} arbres morts, {rk} pierres, {bu} buissons.");
    }

    static void TrySet(Transform parent, Vector3 p, float radius, System.Action<Transform> build)
    {
        // Place libre au point voulu, sinon on cherche autour (jusqu'à 10 m)
        if (!GardenFree(p, radius))
        {
            bool found = false;
            for (int ring = 1; ring <= 10 && !found; ring++)
                for (int k = 0; k < 12 && !found; k++)
                {
                    float a = k * 30f * Mathf.Deg2Rad;
                    var q = p + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * ring;
                    if (GardenFree(q, radius)) { p = q; found = true; }
                }
            if (!found) { Debug.LogWarning("[Blockout] Pas de place pour " + build.Method.Name + " près de " + p); return; }
        }
        var t = new GameObject(build.Method.Name).transform;
        t.SetParent(parent, false);
        t.position = p;
        build(t);
        Physics.SyncTransforms();
    }

    // Portail fermé (2 piliers + 2 battants) dans l'ouverture de la clôture
    static void Gate(Transform parent, string name, Vector3 p, bool alongX, float width)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent, false);
        t.position = p;
        Vector3 ax = alongX ? Vector3.right : Vector3.forward;
        Vector3 leaf = alongX ? new Vector3(width / 2f - .05f, 1.8f, .08f) : new Vector3(.08f, 1.8f, width / 2f - .05f);
        Box(t, "Pilier_G", -ax * (width / 2f + .2f) + Vector3.up * 1.1f, new Vector3(.4f, 2.2f, .4f), "Pierre");
        Box(t, "Pilier_D", ax * (width / 2f + .2f) + Vector3.up * 1.1f, new Vector3(.4f, 2.2f, .4f), "Pierre");
        Box(t, "Battant_G", -ax * (width / 4f) + Vector3.up * 1f, leaf, "Rouille");
        Box(t, "Battant_D", ax * (width / 4f) + Vector3.up * 1f, leaf, "Rouille");
        Box(t, "Chaine", Vector3.up * 1.1f, new Vector3(.12f, .25f, .12f), "Metal", false);
    }

    static void Well(Transform t)
    {
        Box(t, "Margelle", new Vector3(0, .4f, 0), new Vector3(1.6f, .8f, 1.6f), "Pierre");
        Box(t, "Trou", new Vector3(0, .81f, 0), new Vector3(1.1f, .02f, 1.1f), "Tele", false);
        Box(t, "Poteau_G", new Vector3(-.7f, 1.4f, 0), new Vector3(.12f, 1.6f, .12f), "Bois");
        Box(t, "Poteau_D", new Vector3(.7f, 1.4f, 0), new Vector3(.12f, 1.6f, .12f), "Bois");
        Box(t, "Toit", new Vector3(0, 2.25f, 0), new Vector3(1.8f, .12f, 1.2f), "Toit", false);
    }

    static void Swing(Transform t)
    {
        Box(t, "Montant_G", new Vector3(-1.2f, 1.2f, 0), new Vector3(.1f, 2.4f, .1f), "Rouille");
        Box(t, "Montant_D", new Vector3(1.2f, 1.2f, 0), new Vector3(.1f, 2.4f, .1f), "Rouille");
        Box(t, "Barre", new Vector3(0, 2.4f, 0), new Vector3(2.5f, .1f, .1f), "Rouille", false);
        var seat = Box(t, "Siege", new Vector3(.2f, .5f, 0), new Vector3(.5f, .05f, .25f), "Bois", false);
        seat.transform.localRotation = Quaternion.Euler(8f, 0, 4f);
        Box(t, "Corde_G", new Vector3(-.03f, 1.45f, 0), new Vector3(.02f, 1.9f, .02f), "Metal", false);
        Box(t, "Corde_D", new Vector3(.43f, 1.45f, 0), new Vector3(.02f, 1.9f, .02f), "Metal", false);
    }

    static void Greenhouse(Transform t)
    {
        // 4 x 6 m, porte côté sud
        Box(t, "Vitre_Nord", new Vector3(0, 1.1f, 3f), new Vector3(4f, 2.2f, .04f), "Verre");
        Box(t, "Vitre_Ouest", new Vector3(-2f, 1.1f, 0), new Vector3(.04f, 2.2f, 6f), "Verre");
        Box(t, "Vitre_Est", new Vector3(2f, 1.1f, 0), new Vector3(.04f, 2.2f, 6f), "Verre");
        Box(t, "Vitre_Sud_G", new Vector3(-1.25f, 1.1f, -3f), new Vector3(1.5f, 2.2f, .04f), "Verre");
        Box(t, "Vitre_Sud_D", new Vector3(1.25f, 1.1f, -3f), new Vector3(1.5f, 2.2f, .04f), "Verre");
        Box(t, "Toit", new Vector3(0, 2.3f, 0), new Vector3(4.1f, .05f, 6.1f), "Verre", false);
        Box(t, "Table", new Vector3(-1.2f, .45f, .8f), new Vector3(.7f, .9f, 3f), "Bois");
        Box(t, "Pots", new Vector3(-1.2f, 1f, .8f), new Vector3(.4f, .2f, 2.6f), "Terre", false);
    }

    static void Vegetables(Transform t)
    {
        // Potager entouré de grillage, avec un petit portail
        float w = 7f, d = 6f;
        Box(t, "Grillage_N", new Vector3(0, .6f, d / 2f), new Vector3(w, 1.2f, .03f), "Grillage");
        Box(t, "Grillage_O", new Vector3(-w / 2f, .6f, 0), new Vector3(.03f, 1.2f, d), "Grillage");
        Box(t, "Grillage_E", new Vector3(w / 2f, .6f, 0), new Vector3(.03f, 1.2f, d), "Grillage");
        Box(t, "Grillage_S_G", new Vector3(-2.25f, .6f, -d / 2f), new Vector3(2.5f, 1.2f, .03f), "Grillage");
        Box(t, "Grillage_S_D", new Vector3(2.25f, .6f, -d / 2f), new Vector3(2.5f, 1.2f, .03f), "Grillage");
        var gate = Box(t, "Portillon", new Vector3(-.4f, .6f, -d / 2f - .5f), new Vector3(.05f, 1.15f, 1f), "Rouille");
        gate.transform.localRotation = Quaternion.Euler(0, -30f, 0); // entrouvert
        for (int i = 0; i < 4; i++)
            Box(t, "Rang_" + i, new Vector3(-2.4f + i * 1.6f, .1f, .3f), new Vector3(.8f, .2f, 4.2f), "Terre", false);
        Box(t, "Epouvantail", new Vector3(2.4f, 1f, 2f), new Vector3(.3f, 2f, .3f), "Drap");
        Box(t, "Epouvantail_Bras", new Vector3(2.4f, 1.5f, 2f), new Vector3(1.2f, .1f, .1f), "Bois", false);
    }

    static void Graveyard(Transform t)
    {
        for (int i = 0; i < 6; i++)
        {
            var g = Box(t, "Tombe_" + i, new Vector3(-2f + (i % 3) * 2f, .45f, i < 3 ? -1f : 1.2f), new Vector3(.6f, .9f, .15f), "Tombe");
            g.transform.localRotation = Quaternion.Euler(rng2(i) * 8f, 0, rng2(i + 7) * 6f);
        }
        Box(t, "Croix_Pierre", new Vector3(0, 1f, 2.6f), new Vector3(.15f, 2f, .15f), "Tombe");
        Box(t, "Croix_Pierre_Bras", new Vector3(0, 1.5f, 2.6f), new Vector3(.8f, .15f, .15f), "Tombe", false);
        Box(t, "Muret_S", new Vector3(0, .25f, -2.3f), new Vector3(6.5f, .5f, .25f), "Pierre");
    }

    static float rng2(int i) => Mathf.Sin(i * 12.9898f) ;

    static void Car(Transform t)
    {
        t.rotation = Quaternion.Euler(0, 20f, 0);
        Box(t, "Carrosserie", new Vector3(0, .65f, 0), new Vector3(1.8f, .8f, 4.2f), "Rouille");
        Box(t, "Habitacle", new Vector3(0, 1.35f, -.2f), new Vector3(1.6f, .65f, 2.1f), "Rouille");
        Box(t, "PareBrise", new Vector3(0, 1.35f, .87f), new Vector3(1.5f, .55f, .04f), "Verre", false);
        foreach (var (x, z) in new[] { (-.9f, 1.3f), (.9f, 1.3f), (-.9f, -1.3f), (.9f, -1.3f) })
            Box(t, "Roue", new Vector3(x, .3f, z), new Vector3(.25f, .6f, .6f), "Tele", false);
    }

    static void Woodpile(Transform t)
    {
        for (int i = 0; i < 4; i++)
            Box(t, "Rondins_" + i, new Vector3(0, .2f + i * .35f, 0), new Vector3(2.4f - i * .3f, .35f, .9f), "BoisFonce");
        Box(t, "Hache", new Vector3(1.4f, .5f, .6f), new Vector3(.08f, .9f, .08f), "Bois", false);
    }

    static void Kennel(Transform t)
    {
        Box(t, "Niche", new Vector3(0, .5f, 0), new Vector3(1f, 1f, 1.2f), "Bois");
        Box(t, "Toit", new Vector3(0, 1.1f, 0), new Vector3(1.2f, .15f, 1.4f), "Toit", false);
        Box(t, "Entree", new Vector3(0, .35f, -.61f), new Vector3(.45f, .55f, .02f), "Tele", false);
        Box(t, "Gamelle", new Vector3(.4f, .05f, -1f), new Vector3(.3f, .1f, .3f), "Metal", false);
    }

    static void Tank(Transform t)
    {
        var c = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        c.name = "Citerne";
        c.transform.SetParent(t, false);
        c.transform.localPosition = new Vector3(0, 1f, 0);
        c.transform.localRotation = Quaternion.Euler(0, 0, 90f);
        c.transform.localScale = new Vector3(1.6f, 1.4f, 1.6f);
        c.GetComponent<Renderer>().sharedMaterial = mats["Rouille"];
    }

    static void Bench(Transform t)
    {
        Box(t, "Assise", new Vector3(0, .45f, 0), new Vector3(1.6f, .08f, .45f), "Bois");
        Box(t, "Dossier", new Vector3(0, .8f, .2f), new Vector3(1.6f, .5f, .06f), "Bois", false);
        Box(t, "Pied_G", new Vector3(-.7f, .22f, 0), new Vector3(.08f, .45f, .4f), "Metal", false);
        Box(t, "Pied_D", new Vector3(.7f, .22f, 0), new Vector3(.08f, .45f, .4f), "Metal", false);
    }

    static void Lamppost(Transform t)
    {
        Box(t, "Mat", new Vector3(0, 1.6f, 0), new Vector3(.12f, 3.2f, .12f), "Metal");
        Box(t, "Lanterne", new Vector3(0, 3.3f, 0), new Vector3(.35f, .45f, .35f), "Verre", false); // éteint
    }

    static void Wheelbarrow(Transform t)
    {
        t.rotation = Quaternion.Euler(0, 35f, 0);
        Box(t, "Benne", new Vector3(0, .45f, 0), new Vector3(.7f, .35f, 1f), "Rouille");
        Box(t, "Roue", new Vector3(0, .2f, .6f), new Vector3(.1f, .4f, .4f), "Tele", false);
        Box(t, "Brancards", new Vector3(0, .5f, -.8f), new Vector3(.6f, .06f, .9f), "Bois", false);
    }
}
