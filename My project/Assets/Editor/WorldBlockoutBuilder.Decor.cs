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


    // Abords des escaliers toujours libres (arrivées, départs, passage du cellier vers la cave)
    static readonly (float y, Rect r)[] StairAreas =
    {
        (Y_RDC, Rect.MinMaxRect(8.2f, 1f, 10f, 7f)),     // cellier : passage jusqu'au haut de l'escalier de la cave
        (Y_RDC, Rect.MinMaxRect(4.4f, 5.2f, 10f, 7f)),   // trémie de la cave
        (Y_SS, Rect.MinMaxRect(2.3f, 5f, 5.4f, 7f)),     // bas de l'escalier de la cave
        (Y_E1, Rect.MinMaxRect(-.7f, -.6f, 2.5f, 1f)),    // arrivée RDC → étage 1 et sortie vers le palier
        (Y_E2, Rect.MinMaxRect(-2.5f, -.6f, .7f, 1f)),    // arrivée étage 1 → étage 2 et sortie vers le palier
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
        float lim = GARDEN - 1.7f;
        if (Mathf.Abs(p.x) > lim - r || Mathf.Abs(p.z) > lim - r) return false;           // dans la clôture
        if (Mathf.Abs(p.x) < 11.5f + r && Mathf.Abs(p.z) < 8.5f + r) return false;        // autour de la maison
        if (Mathf.Abs(p.x) < 2.5f + r && p.z < -6f) return false;                          // chemin d'arrivée dégagé
        if (Vector3.Distance(new Vector3(p.x, 0, p.z), CAMPFIRE_POS) < 3f + r) return false; // feu de camp
        if (Mathf.Abs(p.z + HZ + .15f) < 1f + r || Mathf.Abs(p.x - HX - .15f) < 1f + r && p.z > 0) return false; // palissades
        if (p.x > -19f - r && p.x < -8f + r && p.z > -19f - r && p.z < -9f + r) return false; // abri
        foreach (var kv in spawnPos)
            if (kv.Key.StartsWith("SP_Jardin") && Vector2.Distance(new Vector2(kv.Value.x, kv.Value.z), new Vector2(p.x, p.z)) < 2.5f + r) return false;
        return !Physics.CheckBox(p + Vector3.up * 1.2f, new Vector3(r, 1.1f, r), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
    }

    static Vector3 RandomGardenPoint(System.Random rng) =>
        new Vector3(((float)rng.NextDouble() * 2f - 1f) * GARDEN, 0, ((float)rng.NextDouble() * 2f - 1f) * GARDEN);

    static void BuildGardenDecor()
    {
        var env = Group(zones["Jardin"], "Environnement");
        var rng = new System.Random(77);
        Physics.SyncTransforms();

        // Portails : portail double à l'avant, portail latéral, portail arrière (tous fermés)
        var gates = Group(env, "Portails");
        float e = GARDEN - .5f;
        Gate(gates, "Portail_Avant", new Vector3(0, 0, -e), true, 3f);
        Gate(gates, "Portail_Est", new Vector3(e, 0, 0), false, 2.4f);
        Gate(gates, "Portail_Arriere", new Vector3(GATE_N_X, 0, e), true, 3f);
        Box(gates, "BoiteAuxLettres", new Vector3(2.6f, .6f, -e - .8f), new Vector3(.35f, 1.2f, .35f), "Rouille");

        // Piquets du grillage (côtés et arrière)
        var mesh = Group(env, "Grillage");
        for (float s = -e + 2f; s <= e - 2f; s += 3f)
            foreach (var (x, z) in new[] { (s, e), (-e, s), (e, s) })
            {
                if ((Mathf.Abs(x - GATE_N_X) < 2f && z > e - .5f) || (x > e - .5f && Mathf.Abs(z) < 1.8f)) continue; // ouvertures des portails
                Box(mesh, "Piquet", new Vector3(x, 1.3f, z), new Vector3(.1f, 2.6f, .1f), "Metal", false);
            }
        Physics.SyncTransforms();

        // Feu de camp toujours allumé (consigne 25/11/2026), partie A près du départ
        Campfire(env, CAMPFIRE_POS);
        Physics.SyncTransforms();

        // Ensembles fixes (posés seulement si la place est libre). Jardin réduit : certains sont abandonnés s'ils n'ont pas de place.
        var sets = Group(env, "Decor");
        TrySet(sets, new Vector3(15f, 0, -4f), 1.4f, Woodpile);    // partie B
        TrySet(sets, new Vector3(-12f, 0, -9.5f), 1.2f, Kennel);   // partie A
        TrySet(sets, new Vector3(12f, 0, -10f), 1.5f, Bench);      // partie A
        TrySet(sets, new Vector3(-6f, 0, 12f), 2f, Well);          // derrière (fermé, visible)
        TrySet(sets, new Vector3(4f, 0, 12f), 2.5f, Swing);        // derrière (fermé, visible)
        TrySet(sets, new Vector3(-14.2f, 0, 0f), 1.3f, Car);       // ouest (fermé, visible) ; rayon réduit : jardin réduit
        TrySet(sets, new Vector3(15.5f, 0, 2f), .6f, Lamppost);    // partie B
        TrySet(sets, new Vector3(-4f, 0, -10f), .6f, Lamppost);    // partie A
        // Modèles Blender du jardin encore inutilisés (consigne 25/11/2026 : un maximum de diversité)
        TrySet(sets, new Vector3(13f, 0, -16.5f), 1f, Wheelbarrow);  // partie A, coin est
        TrySet(sets, new Vector3(-13.5f, 0, 9f), 1.3f, SmallGraveyard); // ouest, derrière (le grand cimetière n'a plus la place)
        TrySet(sets, new Vector3(-14f, 0, -6f), .7f, Scarecrow);    // partie A
        TrySet(sets, new Vector3(8f, 0, -14f), .6f, Stump);         // partie A
        TrySet(sets, new Vector3(15f, 0, -12f), .9f, Sacks);        // partie A / B

        // Forêt, arbres morts, pierres, buissons
        var trees = Group(env, "Arbres");
        int n = 0;
        for (int i = 0; i < 400 && n < 12; i++)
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

    // Feu de camp toujours allumé (consigne 25/11/2026) : les bougies s'y allument.
    static void Campfire(Transform parent, Vector3 p)
    {
        var t = new GameObject("FeuDeCamp").transform;
        t.SetParent(parent, false);
        t.position = p;
        for (int i = 0; i < 8; i++)
        {
            float a = i * 45f * Mathf.Deg2Rad;
            Box(t, "Pierre_" + i, new Vector3(Mathf.Cos(a) * .7f, .12f, Mathf.Sin(a) * .7f), new Vector3(.3f, .24f, .3f), "Pierre", false);
        }
        for (int i = 0; i < 4; i++)
        {
            var b = Box(t, "Buche_" + i, new Vector3(0, .2f, 0), new Vector3(.12f, .12f, 1f), "BoisFonce", false);
            b.transform.localRotation = Quaternion.Euler(20f, i * 45f, 0);
        }
        var fire = Box(t, "Flammes", new Vector3(0, .45f, 0), new Vector3(.45f, .6f, .45f), "Ampoule", false);
        fire.transform.localRotation = Quaternion.Euler(0, 45f, 0);
        var mat = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
        mat.color = new Color(1f, .45f, .1f);
        mat.EnableKeyword("_EMISSION");
        mat.SetColor("_EmissionColor", new Color(4f, 1.6f, .3f));
        fire.GetComponent<Renderer>().sharedMaterial = mat;

        var lt = new GameObject("LumiereFeu").transform;
        lt.SetParent(t, false);
        lt.localPosition = new Vector3(0, 1f, 0);
        var l = lt.gameObject.AddComponent<Light>();
        l.type = LightType.Point; l.color = new Color(1f, .55f, .2f); l.intensity = 3f; l.range = 9f;
        l.shadows = LightShadows.Soft;

        var col = t.gameObject.AddComponent<SphereCollider>();
        col.center = new Vector3(0, .5f, 0); col.radius = .9f;
        t.gameObject.AddComponent<global::Campfire>();
        var obs = t.gameObject.AddComponent<UnityEngine.AI.NavMeshObstacle>();
        obs.shape = UnityEngine.AI.NavMeshObstacleShape.Capsule; obs.radius = .9f; obs.carving = true;
    }

    static void SmallGraveyard(Transform t)
    {
        for (int i = 0; i < 3; i++)
        {
            var g = Box(t, "Tombe_" + i, new Vector3(-1.2f + i * 1.2f, .45f, 0f), new Vector3(.6f, .9f, .15f), "Tombe");
            g.transform.localRotation = Quaternion.Euler(rng2(i) * 8f, 0, rng2(i + 7) * 6f);
        }
    }

    static void Scarecrow(Transform t) => Box(t, "Epouvantail", new Vector3(0, 1f, 0), new Vector3(.9f, 2f, .4f), "Drap");
    static void Stump(Transform t) => Box(t, "Souche", new Vector3(0, .25f, 0), new Vector3(.7f, .5f, .7f), "Tronc");
    static void Sacks(Transform t) => Box(t, "SacsJute", new Vector3(0, .35f, 0), new Vector3(1f, .7f, .7f), "Carton");

    static void Wheelbarrow(Transform t)
    {
        t.rotation = Quaternion.Euler(0, 35f, 0);
        Box(t, "Benne", new Vector3(0, .45f, 0), new Vector3(.7f, .35f, 1f), "Rouille");
        Box(t, "Roue", new Vector3(0, .2f, .6f), new Vector3(.1f, .4f, .4f), "Tele", false);
        Box(t, "Brancards", new Vector3(0, .5f, -.8f), new Vector3(.6f, .06f, .9f), "Bois", false);
    }
}
