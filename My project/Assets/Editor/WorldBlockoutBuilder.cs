using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

// Construit le blockout du monde dans Assets/Scenes/Maison.unity :
// jardin de nuit + maison (sous-sol, RDC, étage 1, étage 2/grenier) + escaliers,
// portes entre zones (emplacement de serrure), cachettes, points d'apparition,
// interrupteurs et lumières (éteintes) par pièce.
// Formes simples uniquement : meubles et déco viendront de Blender (FBX).
// Aucune mécanique de gameplay ici. Menu : Horreur > Monde > Construire le blockout.
public static partial class WorldBlockoutBuilder
{
    const string ScenePath = "Assets/Scenes/Maison.unity";
    const string MatFolder = "Assets/World/Materials";

    // Niveaux (hauteur du dessus du sol)
    const float Y_SS = -3f, Y_RDC = 0f, Y_E1 = 3f, Y_E2 = 6f, Y_TOP = 9f;
    const float H = 3f;          // hauteur d'étage
    const float SLAB = 0.2f;     // épaisseur des dalles
    const float EXT = 0.3f;      // épaisseur murs extérieurs
    const float INT = 0.15f;     // épaisseur cloisons
    const float DOOR_H = 2.2f;
    const float WIN_B = 1.0f, WIN_T = 2.1f;
    const float HX = 10f, HZ = 7f; // demi-emprise de la maison (20 m x 14 m)
    const float CAGE_Z = -5.2f;    // mur + porte des cages d'escalier (1re marche à z = -4.4)
    const float SP_DOOR_CLEARANCE = 1.6f; // pas de point d'apparition à moins de 1,6 m d'une porte
    const float GARDEN = 18f;      // demi-taille du jardin (consigne 25/11/2026 : réduit de plus de 75 %)
    const float ABRI_DX = 10f;     // décalage de l'abri vers la maison (jardin réduit)
    const float GATE_N_X = 6f;     // portail arrière (condamné)
    static readonly Vector3 CAMPFIRE_POS = new Vector3(5f, 0f, -12.5f); // feu de camp, partie A (départ)

    static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
    static readonly Dictionary<string, Transform> zones = new Dictionary<string, Transform>();
    static Transform structure;

    struct Opening
    {
        public float c, w, b, t;
        public Opening(float c, float w, float b, float t) { this.c = c; this.w = w; this.b = b; this.t = t; }
    }
    static Opening Door(float c, float w = 1.1f) => new Opening(c, w, 0f, DOOR_H);
    static Opening Win(float c, float w = 1.4f) => new Opening(c, w, WIN_B, WIN_T);

    // Pièce : zone de rattachement, nom, rectangle XZ, niveau
    struct Room
    {
        public string zone, piece; public float x0, z0, x1, z1, y; public Vector2[] spawns;
        public Room(string zone, string piece, float x0, float z0, float x1, float z1, float y, params Vector2[] spawns)
        { this.zone = zone; this.piece = piece; this.x0 = x0; this.z0 = z0; this.x1 = x1; this.z1 = z1; this.y = y; this.spawns = spawns; }
    }

    // Porte : zone dans laquelle elle donne (celle qu'elle verrouille), position, orientation du mur
    struct DoorDef
    {
        public string name, zone, piece; public float x, z, y, w; public bool alongX, ext; public int into;
    }
    static DoorDef D(string name, string zone, string piece, float x, float z, float y, bool alongX, int into, float w = 1.1f, bool ext = false)
        => new DoorDef { name = name, zone = zone, piece = piece, x = x, z = z, y = y, alongX = alongX, into = into, w = w, ext = ext };

    [MenuItem("Horreur/Monde/Construire le blockout (Maison.unity)")]
    static void MenuBuild()
    {
        if (System.IO.File.Exists(ScenePath) &&
            !EditorUtility.DisplayDialog("Blockout", "Maison.unity existe déjà. La reconstruire (la scène sera écrasée) ?", "Oui", "Non"))
            return;
        Build();
    }

    public static void Build()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        mats.Clear(); zones.Clear(); doorRecords.Clear(); spawnPos.Clear(); wallDeco.Clear(); modelSizes.Clear();
        if (ItemAssetsBuilder.World("Coffre") == null) ItemAssetsBuilder.Build();

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        CreateMaterials();
        SetupLighting();

        structure = new GameObject("Maison_Structure").transform;
        foreach (var z in new[] { "Jardin", "Entree", "Salon", "Cuisine", "SalleAManger", "Etage1", "Etage2", "SousSol" })
        {
            var t = new GameObject("Zone_" + z).transform;
            foreach (var sub in new[] { "Environnement", "Portes", "Cachettes", "PointsApparition", "Interrupteurs", "Lumieres", "Mobilier" })
                new GameObject(sub).transform.SetParent(t, false);
            zones[z] = t;
        }

        BuildGarden();
        BuildSlabs();
        BuildWalls();
        BuildStairs();
        BuildRoof();
        BuildDoors();
        BuildRooms();
        BuildHidingSpots();
        BuildFurniture();
        BuildManualSwitches();
        EnsureSwitches();       // chaque pièce a son interrupteur

        BuildDeco();            // fenêtres condamnées
        BuildMirrors();         // miroirs (avant les meubles : rien ne les cache)
        BuildFuseBox();         // fusible du sous-sol (WorldBlockoutBuilder.Amenagement.cs)
        BuildRoomFurniture();   // pièces meublées de façon cohérente (WorldBlockoutBuilder.Amenagement.cs)
        BuildGardenDecor();     // jardin complet
        WireSwitches();
        BuildTv();
        BuildCreakyBoards();
        BuildTags();            // tags d'enfant sur les murs
        SetupZonesAndDoors();
        BuildTestPlayer();
        PropsDressing.Dress();  // modèles Blender à la place des cubes de décor (PropsDressing.cs)

        // Supprime les sous-groupes vides
        foreach (var z in zones.Values)
            for (int i = z.childCount - 1; i >= 0; i--)
                if (z.GetChild(i).childCount == 0 && z.GetChild(i).GetComponents<Component>().Length == 1)
                    Object.DestroyImmediate(z.GetChild(i).gameObject);

        MarkStatic(structure);
        var env = zones["Jardin"].Find("Environnement");
        if (env != null) MarkStatic(env);
        BakeNavMesh();

        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.SaveAssets();
        Debug.Log("[Blockout] Scène construite : " + ScenePath);
    }

    // ---------------------------------------------------------------- Matériaux / lumière

    static void CreateMaterials()
    {
        if (!AssetDatabase.IsValidFolder("Assets/World")) AssetDatabase.CreateFolder("Assets", "World");
        if (!AssetDatabase.IsValidFolder(MatFolder)) AssetDatabase.CreateFolder("Assets/World", "Materials");
        var shader = Shader.Find("Universal Render Pipeline/Lit");

        void M(string n, float r, float g, float b)
        {
            string path = MatFolder + "/BO_" + n + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
            var c = new Color(r, g, b);
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", 0.15f);
            EditorUtility.SetDirty(m);
            mats[n] = m;
        }
        M("Sol", .36f, .30f, .24f); M("SolCave", .25f, .25f, .25f); M("Plafond", .50f, .48f, .44f);
        M("Mur", .55f, .50f, .40f); M("MurExt", .42f, .40f, .38f); M("MurCave", .30f, .30f, .32f);
        M("Escalier", .40f, .30f, .22f); M("Rambarde", .30f, .22f, .15f); M("Toit", .22f, .18f, .18f);
        M("Vitre", .25f, .35f, .45f); M("Porte", .45f, .30f, .18f); M("Serrure", .90f, .15f, .10f);
        M("Cachette", .20f, .45f, .25f); M("Interrupteur", .95f, .85f, .30f); M("Ampoule", 1f, .90f, .60f);
        M("Mobilier", .50f, .50f, .55f); M("Tele", .10f, .10f, .12f); M("Herbe", .16f, .22f, .12f);
        M("Chemin", .35f, .32f, .28f); M("Cloture", .18f, .14f, .10f); M("Tronc", .25f, .18f, .12f);
        M("Feuillage", .10f, .16f, .10f); M("Bois", .38f, .28f, .18f);
        // Interrupteurs : petit voyant lumineux pour les retrouver dans le noir
        mats["Interrupteur"].EnableKeyword("_EMISSION");
        mats["Interrupteur"].SetColor("_EmissionColor", new Color(.9f, .55f, .15f) * .8f);
        // Couleurs des meubles et du jardin (WorldBlockoutBuilder.Decor.cs)
        M("BoisFonce", .22f, .15f, .1f); M("Tissu", .35f, .2f, .18f); M("TissuVert", .2f, .28f, .22f);
        M("Metal", .45f, .46f, .5f); M("Drap", .78f, .76f, .72f); M("Ceramique", .82f, .82f, .78f);
        M("Carton", .5f, .38f, .24f); M("JouetRouge", .7f, .12f, .1f); M("JouetBleu", .15f, .25f, .65f);
        M("JouetJaune", .85f, .7f, .15f); M("Peluche", .55f, .42f, .3f); M("Pierre", .38f, .38f, .4f);
        M("Grillage", .3f, .32f, .3f); M("Terre", .2f, .14f, .09f); M("Rouille", .4f, .2f, .1f);
        M("Verre", .3f, .4f, .45f); M("Haie", .08f, .14f, .07f); M("Tombe", .45f, .45f, .47f);
    }

    static void SetupLighting()
    {
        var ecl = new GameObject("Eclairage").transform;
        var moon = new GameObject("Lune");
        moon.transform.SetParent(ecl, false);
        moon.transform.rotation = Quaternion.Euler(40f, -35f, 0f);
        var l = moon.AddComponent<Light>();
        l.type = LightType.Directional;
        l.color = new Color(.55f, .65f, .95f);
        l.intensity = .25f; // lune faible : la maison est sombre, il faut trouver les interrupteurs
        l.shadows = LightShadows.Soft;

        RenderSettings.sun = l;
        RenderSettings.skybox = null;
        RenderSettings.ambientMode = AmbientMode.Flat;
        // Consigne 25/11/2026 : on doit voir un minimum même sans lumière allumée
        RenderSettings.ambientLight = new Color(.07f, .08f, .11f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogDensity = .03f;
        RenderSettings.fogColor = new Color(.03f, .04f, .07f);
    }

    // ---------------------------------------------------------------- Helpers géométrie

    static Transform Group(Transform parent, string name)
    {
        var t = parent.Find(name);
        if (t == null) { t = new GameObject(name).transform; t.SetParent(parent, false); }
        return t;
    }

    static GameObject Box(Transform parent, string name, Vector3 center, Vector3 size, string mat, bool collider = true)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = center;
        go.transform.localScale = size;
        go.GetComponent<Renderer>().sharedMaterial = mats[mat];
        if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
        return go;
    }

    // Boîte depuis min/max ; ignorée si une dimension est nulle ou négative
    static GameObject BoxMM(Transform p, string n, Vector3 min, Vector3 max, string mat)
    {
        var s = max - min;
        if (s.x <= .001f || s.y <= .001f || s.z <= .001f) return null;
        return Box(p, n, (min + max) / 2f, s, mat);
    }

    static GameObject Empty(Transform parent, string name, Vector3 pos, string icon = null)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        if (icon != null)
        {
            var tex = EditorGUIUtility.IconContent(icon).image as Texture2D;
            if (tex != null) EditorGUIUtility.SetIconForObject(go, tex);
        }
        return go;
    }

    // Mur le long de X (alongX, à z = f) ou de Z (à x = f), de a à b, avec ouvertures (portes, fenêtres vitrées).
    static void Wall(Transform p, string name, bool alongX, float f, float a, float b, float y, float h, float thick, string mat, params Opening[] ops)
    {
        var g = new GameObject(name).transform;
        g.SetParent(p, false);
        var list = new List<Opening>(ops);
        list.Sort((o1, o2) => o1.c.CompareTo(o2.c));
        float cur = a; int i = 0;
        foreach (var o in list)
        {
            float o0 = o.c - o.w / 2f, o1 = o.c + o.w / 2f;
            if (o0 > cur) Seg(g, "Mur_" + i++, alongX, f, cur, o0, y, y + h, thick, mat);
            if (o.b > 0f)
            {
                Seg(g, "Allege_" + i++, alongX, f, o0, o1, y, y + o.b, thick, mat);
                Seg(g, "Vitre_" + i++, alongX, f, o0, o1, y + o.b, y + o.t, .04f, "Vitre");
            }
            if (o.t < h) Seg(g, "Linteau_" + i++, alongX, f, o0, o1, y + o.t, y + h, thick, mat);
            cur = o1;
        }
        if (b > cur) Seg(g, "Mur_" + i, alongX, f, cur, b, y, y + h, thick, mat);
    }

    static void Seg(Transform g, string n, bool alongX, float f, float s0, float s1, float y0, float y1, float thick, string mat)
    {
        Vector3 min, max;
        if (alongX) { min = new Vector3(s0, y0, f - thick / 2f); max = new Vector3(s1, y1, f + thick / 2f); }
        else { min = new Vector3(f - thick / 2f, y0, s0); max = new Vector3(f + thick / 2f, y1, s1); }
        BoxMM(g, n, min, max, mat);
    }

    // Dalle de toute l'emprise, avec trémie optionnelle (rect XZ : x = X, y = Z)
    static void Slab(Transform p, string name, float yTop, Rect? hole, string mat)
    {
        // Dalle limitée à l'intérieur des murs extérieurs (pas de bande visible en façade)
        float x0 = -HX + EXT / 2f, x1 = HX - EXT / 2f, z0 = -HZ + EXT / 2f, z1 = HZ - EXT / 2f, yb = yTop - SLAB;
        var g = new GameObject(name).transform;
        g.SetParent(p, false);
        if (hole == null) { BoxMM(g, "Dalle", new Vector3(x0, yb, z0), new Vector3(x1, yTop, z1), mat); return; }
        var h = hole.Value;
        BoxMM(g, "Dalle_Sud", new Vector3(x0, yb, z0), new Vector3(x1, yTop, h.yMin), mat);
        BoxMM(g, "Dalle_Nord", new Vector3(x0, yb, h.yMax), new Vector3(x1, yTop, z1), mat);
        BoxMM(g, "Dalle_Ouest", new Vector3(x0, yb, h.yMin), new Vector3(h.xMin, yTop, h.yMax), mat);
        BoxMM(g, "Dalle_Est", new Vector3(h.xMax, yb, h.yMin), new Vector3(x1, yTop, h.yMax), mat);
    }

    static void ExtWalls(Transform p, float y, string mat, Opening[] s, Opening[] n, Opening[] w, Opening[] e)
    {
        float xa = -HX - EXT / 2f, xb = HX + EXT / 2f;
        Wall(p, "MurExt_Sud", true, -HZ, xa, xb, y, H, EXT, mat, s);
        Wall(p, "MurExt_Nord", true, HZ, xa, xb, y, H, EXT, mat, n);
        Wall(p, "MurExt_Ouest", false, -HX, -HZ + EXT / 2f, HZ - EXT / 2f, y, H, EXT, mat, w);
        Wall(p, "MurExt_Est", false, HX, -HZ + EXT / 2f, HZ - EXT / 2f, y, H, EXT, mat, e);
    }

    // Garde-corps bas (1 m) autour des trémies
    static void Rail(Transform p, string n, bool alongX, float f, float a, float b, float y)
        => Wall(p, n, alongX, f, a, b, y, 1f, .08f, "Rambarde");

    static Transform Level(string n) => Group(structure, n);

    // ---------------------------------------------------------------- Jardin

    static void BuildGarden()
    {
        var env = Group(zones["Jardin"], "Environnement");
        // Consigne 25/11/2026 : jardin réduit (80x80 m -> 36x36 m, soit -80 %), 2 parties séparées.
        const float G = GARDEN;
        float hx = HX + EXT / 2f, hz = HZ + EXT / 2f;

        // Terrain avec un trou à l'emprise de la maison (pour le sous-sol)
        var terrain = Group(env, "Terrain");
        BoxMM(terrain, "Sol_Sud", new Vector3(-G, -.3f, -G), new Vector3(G, 0, -hz), "Herbe");
        BoxMM(terrain, "Sol_Nord", new Vector3(-G, -.3f, hz), new Vector3(G, 0, G), "Herbe");
        BoxMM(terrain, "Sol_Ouest", new Vector3(-G, -.3f, -hz), new Vector3(-hx, 0, hz), "Herbe");
        BoxMM(terrain, "Sol_Est", new Vector3(hx, -.3f, -hz), new Vector3(G, 0, hz), "Herbe");
        BoxMM(env, "Chemin", new Vector3(-.8f, 0, -G + 2f), new Vector3(.8f, .03f, -hz), "Chemin");

        // Clôture fermée (portail condamné) : le joueur ne quitte pas la propriété
        var clo = Group(env, "Cloture");
        float c = G - .5f;
        // Devant : palissade en bois ; côtés et arrière : grillage. Ouvertures fermées par des portails (Decor).
        Wall(clo, "Cloture_Sud", true, -c, -c, c, 0, 2.6f, .3f, "Cloture", Door(0, 3f));
        Wall(clo, "Cloture_Nord", true, c, -c, c, 0, 2.6f, .05f, "Grillage", Door(GATE_N_X, 3f));
        Wall(clo, "Cloture_Ouest", false, -c, -c, c, 0, 2.6f, .05f, "Grillage");
        Wall(clo, "Cloture_Est", false, c, -c, c, 0, 2.6f, .05f, "Grillage", Door(0f, 2.4f));

        // Palissades infranchissables (consigne 25/11/2026) : impossible de faire le tour de la maison.
        // Partie A (devant, départ) : accès par la porte d'entrée. Partie B (côté est) : accès par la porte de la cuisine.
        // Le reste (ouest, arrière) est fermé ; A et B ne communiquent pas.
        var bar = Group(env, "Palissades");
        Wall(bar, "Palissade_Ouest", true, -hz - .15f, -c, -hx, 0, 3f, .3f, "Cloture");
        Wall(bar, "Palissade_AB", true, -hz - .15f, hx, c, 0, 3f, .3f, "Cloture");
        Wall(bar, "Palissade_Nord", false, hx + .15f, hz, c, 0, 3f, .3f, "Cloture");
        Wall(bar, "Palissade_NordOuest", false, -hx - .15f, -hz, hz, 0, 3f, .3f, "Cloture");
        Wall(bar, "Palissade_Arriere", true, hz + .15f, -c, hx, 0, 3f, .3f, "Cloture");

        // Arbres
        var arbres = Group(env, "Arbres");
        var pos = new[] { new Vector2(-15, -16), new Vector2(15, -16), new Vector2(-6, 13), new Vector2(-13, 4),
            new Vector2(16, 14), new Vector2(6, 15) };
        for (int i = 0; i < pos.Length; i++)
        {
            var t = new GameObject("Arbre_" + (i + 1).ToString("00")).transform;
            t.SetParent(arbres, false);
            t.position = new Vector3(pos[i].x, 0, pos[i].y);
            var tronc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            tronc.name = "Tronc"; tronc.transform.SetParent(t, false);
            tronc.transform.localPosition = new Vector3(0, 2f, 0);
            tronc.transform.localScale = new Vector3(.45f, 2f, .45f);
            tronc.GetComponent<Renderer>().sharedMaterial = mats["Tronc"];
            var f = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            f.name = "Feuillage"; f.transform.SetParent(t, false);
            f.transform.localPosition = new Vector3(0, 4.8f, 0);
            f.transform.localScale = Vector3.one * 3.5f;
            f.GetComponent<Renderer>().sharedMaterial = mats["Feuillage"];
            Object.DestroyImmediate(f.GetComponent<Collider>());
        }

        // Abri de jardin (4 x 3 m), porte côté est
        var abri = Group(env, "Abri");
        float ax = ABRI_DX;
        Wall(abri, "Mur_Ouest", false, -26f + ax, -15.5f, -12.5f, 0, 2.5f, INT, "Bois");
        Wall(abri, "Mur_Est", false, -22f + ax, -15.5f, -12.5f, 0, 2.5f, INT, "Bois", Door(-14f, 1f));
        Wall(abri, "Mur_Sud", true, -15.5f, -26f + ax, -22f + ax, 0, 2.5f, INT, "Bois");
        Wall(abri, "Mur_Nord", true, -12.5f, -26f + ax, -22f + ax, 0, 2.5f, INT, "Bois");
        Box(abri, "Toit", new Vector3(-24f + ax, 2.6f, -14f), new Vector3(4.4f, .2f, 3.4f), "Toit");

        // Point d'apparition du joueur
        var ps = Empty(zones["Jardin"], "PlayerSpawn", new Vector3(0, .05f, -G + 3f), "sv_label_3");
        ps.transform.rotation = Quaternion.identity; // regarde la maison (+Z)
        ps.transform.SetAsFirstSibling();
    }

    // ---------------------------------------------------------------- Maison

    static void BuildSlabs()
    {
        Slab(Level("Niveau_SousSol"), "Sol", Y_SS, null, "SolCave");
        Slab(Level("Niveau_RDC"), "Sol", Y_RDC, Rect.MinMaxRect(4.7f, 5.5f, 9.1f, HZ - EXT / 2f), "Sol");      // trémie escalier cave
        Slab(Level("Niveau_Etage1"), "Sol", Y_E1, Rect.MinMaxRect(1.0f, -4.5f, 2.4f, -.1f), "Sol");   // trémie escalier RDC->E1
        Slab(Level("Niveau_Etage2"), "Sol", Y_E2, Rect.MinMaxRect(-2.4f, -4.5f, -1.0f, -.1f), "Sol"); // trémie escalier E1->E2
        Slab(Level("Toit"), "Plafond", Y_TOP, null, "Plafond");
    }

    static void BuildWalls()
    {
        // --- Sous-sol
        var ss = Level("Niveau_SousSol");
        ExtWalls(ss, Y_SS, "MurCave", new Opening[0], new Opening[0], new Opening[0], new Opening[0]);
        Wall(ss, "Cloison_Cave_Chaufferie", false, -2f, -HZ, HZ, Y_SS, H, INT, "MurCave", Door(0f));

        // --- RDC
        var rdc = Level("Niveau_RDC");
        ExtWalls(rdc, Y_RDC, "MurExt",
            new[] { Door(0f, 1.2f), Win(-6f), Win(6f) },
            new[] { Win(-6f), Win(-1f) },
            new[] { Win(-3f), Win(4f) },
            new[] { Door(-3f, 1f) });
        Wall(rdc, "Cloison_Entree_Salon", false, -2.5f, -HZ, 1f, Y_RDC, H, INT, "Mur", Door(-3f));
        Wall(rdc, "Cloison_Entree_Cuisine", false, 2.5f, -HZ, 1f, Y_RDC, H, INT, "Mur", Door(-6f));
        Wall(rdc, "Cloison_Fond", true, 1f, -HX, HX, Y_RDC, H, INT, "Mur", Door(-6f), Door(0f), Door(3.25f, 1f), Door(7f));
        Wall(rdc, "Cloison_SAM_Cellier", false, 4f, 1f, HZ, Y_RDC, H, INT, "Mur");
        // Porte de cage à 0,8 m de la 1re marche : sinon la tête tape le linteau en montant
        Wall(rdc, "Cage_Escalier_Mur", false, 1f, CAGE_Z, 1f, Y_RDC, H, INT, "Mur");
        Wall(rdc, "Cage_Escalier_Porte", true, CAGE_Z, 1f, 2.5f, Y_RDC, H, INT, "Mur", Door(1.7f));
        Rail(rdc, "GardeCorps_Cave_Lat", true, 5.5f, 4.7f, 8.4f, Y_RDC);
        Rail(rdc, "GardeCorps_Cave_Bout", false, 4.7f, 5.5f, 6.9f, Y_RDC);

        // --- Étage 1
        var e1 = Level("Niveau_Etage1");
        ExtWalls(e1, Y_E1, "MurExt",
            new[] { Win(-6f), Win(6f), Win(0f, 1f) },
            new[] { Win(-6f), Win(0f), Win(7f) },
            new[] { Win(-3f), Win(4f) },
            new[] { Win(-3f), Win(4f) });
        Wall(e1, "Cloison_Palier_Chambre1", false, -2.5f, -HZ, 1f, Y_E1, H, INT, "Mur", Door(-6f));
        Wall(e1, "Cloison_Palier_Chambre2", false, 2.5f, -HZ, 1f, Y_E1, H, INT, "Mur", Door(-6f));
        Wall(e1, "Cloison_Fond", true, 1f, -HX, HX, Y_E1, H, INT, "Mur", Door(-6f), Door(0f, 1f));
        Wall(e1, "Cloison_Chambre3_SDB", false, -2.5f, 1f, HZ, Y_E1, H, INT, "Mur");
        Wall(e1, "Cloison_SDB_Debarras", false, 4f, 1f, HZ, Y_E1, H, INT, "Mur", Door(4f));
        Wall(e1, "Cage_Escalier_Mur", false, -1f, CAGE_Z, 1f, Y_E1, H, INT, "Mur");
        Wall(e1, "Cage_Escalier_Porte", true, CAGE_Z, -2.5f, -1f, Y_E1, H, INT, "Mur", Door(-1.7f));
        Rail(e1, "GardeCorps_Lat", false, 1f, -4.5f, -.1f, Y_E1);
        Rail(e1, "GardeCorps_Bout", true, -4.5f, 1f, 2.4f, Y_E1);

        // --- Étage 2 (grenier)
        var e2 = Level("Niveau_Etage2");
        ExtWalls(e2, Y_E2, "MurExt",
            new[] { Win(-6f), Win(6f) },
            new[] { Win(-6f), Win(6f) },
            new[] { Win(0f) },
            new[] { Win(0f) });
        Wall(e2, "Cloison_Palier_Grenier", false, -2.5f, -HZ, HZ, Y_E2, H, INT, "Mur", Door(-5.8f));
        Wall(e2, "Cloison_Palier_ChambreEnfant", false, 2.5f, -HZ, HZ, Y_E2, H, INT, "Mur", Door(-3f));
        Wall(e2, "Cloison_Palier_Placard", true, 1f, -2.5f, 2.5f, Y_E2, H, INT, "Mur", Door(1f, .9f));
        Rail(e2, "GardeCorps_Lat", false, -1f, -4.5f, -.1f, Y_E2);
        Rail(e2, "GardeCorps_Bout", true, -4.5f, -2.4f, -1f, Y_E2);
    }

    // Volée droite de marches pleines (15 x 0,2 m = 3 m)
    static void Flight(Transform p, string name, Vector3 start, Vector3 dir, float width, int steps = 15, float rise = .2f, float tread = .28f)
    {
        var g = new GameObject(name).transform;
        g.SetParent(p, false);
        var side = Vector3.Cross(Vector3.up, dir);
        for (int i = 0; i < steps; i++)
        {
            float h = (i + 1) * rise;
            var c = start + dir * ((i + .5f) * tread) + Vector3.up * (h / 2f);
            var size = Abs(dir) * tread + Abs(side) * width + Vector3.up * h;
            Box(g, "Marche_" + (i + 1).ToString("00"), c, size, "Escalier");
        }
    }
    static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

    static void BuildStairs()
    {
        var esc = Level("Escaliers");
        Flight(esc, "Escalier_Cave_RDC", new Vector3(4.8f, Y_SS, 6.2f), Vector3.right, 1.2f);
        Flight(esc, "Escalier_RDC_Etage1", new Vector3(1.7f, Y_RDC, -4.4f), Vector3.forward, 1.2f);
        Flight(esc, "Escalier_Etage1_Etage2", new Vector3(-1.7f, Y_E1, -4.4f), Vector3.forward, 1.2f);
    }

    static void BuildRoof()
    {
        var toit = Level("Toit");
        float run = HZ + .5f, rise = 3f;
        float len = Mathf.Sqrt(run * run + rise * rise), ang = Mathf.Atan2(rise, run) * Mathf.Rad2Deg;
        var a = Box(toit, "Pan_Avant", new Vector3(0, Y_TOP + rise / 2f, -run / 2f), new Vector3(2 * HX + 1f, .2f, len), "Toit");
        a.transform.localRotation = Quaternion.Euler(-ang, 0, 0);
        var b = Box(toit, "Pan_Arriere", new Vector3(0, Y_TOP + rise / 2f, run / 2f), new Vector3(2 * HX + 1f, .2f, len), "Toit");
        b.transform.localRotation = Quaternion.Euler(ang, 0, 0);
        Box(toit, "Cheminee", new Vector3(6f, Y_TOP + 2f, 2.5f), new Vector3(1f, 4f, 1f), "MurExt");
        Gable(toit, "Pignon_Ouest", -HX, run, rise);
        Gable(toit, "Pignon_Est", HX, run, rise);
    }

    // Pignon triangulaire (prisme fin) en bout de toit
    static void Gable(Transform p, string name, float x, float run, float rise)
    {
        var go = new GameObject(name);
        go.transform.SetParent(p, false);
        float t = EXT / 2f, y0 = Y_TOP, y1 = Y_TOP + rise - .1f, z = run - .3f;
        var v = new[]
        {
            new Vector3(x - t, y0, -z), new Vector3(x - t, y0, z), new Vector3(x - t, y1, 0),
            new Vector3(x + t, y0, -z), new Vector3(x + t, y0, z), new Vector3(x + t, y1, 0),
        };
        var mesh = new Mesh { name = name };
        mesh.vertices = v;
        mesh.triangles = new[] { 0, 1, 2, 3, 5, 4, 0, 4, 1, 0, 3, 4, 1, 5, 2, 1, 4, 5, 2, 3, 0, 2, 5, 3 };
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = mats["MurExt"];
    }

    // ---------------------------------------------------------------- Portes

    static void BuildDoors()
    {
        var doors = new[]
        {
            // RDC
            D("Porte_Jardin_vers_Entree", "Entree", "Entree", 0f, -HZ, Y_RDC, true, +1, 1.2f, true),
            D("Porte_Entree_vers_Salon", "Salon", "Salon", -2.5f, -3f, Y_RDC, false, -1),
            D("Porte_Entree_vers_Cuisine", "Cuisine", "Cuisine", 2.5f, -6f, Y_RDC, false, +1),
            D("Porte_Jardin_vers_Cuisine", "Cuisine", null, HX, -3f, Y_RDC, false, -1, 1f, true),
            D("Porte_Entree_vers_SalleAManger", "SalleAManger", "SalleAManger", 0f, 1f, Y_RDC, true, +1),
            D("Porte_Salon_vers_SalleAManger", "SalleAManger", null, -6f, 1f, Y_RDC, true, +1),
            D("Porte_Cuisine_vers_SalleAManger", "SalleAManger", null, 3.25f, 1f, Y_RDC, true, +1, 1f),
            D("Porte_Cuisine_vers_Cellier", "SousSol", "Cellier", 7f, 1f, Y_RDC, true, +1),
            D("Porte_Entree_vers_Etage1", "Etage1", null, 1.7f, CAGE_Z, Y_RDC, true, +1),
            // Étage 1
            D("Porte_Palier1_vers_Chambre1", "Etage1", "Chambre1", -2.5f, -6f, Y_E1, false, -1),
            D("Porte_Palier1_vers_Chambre2", "Etage1", "Chambre2", 2.5f, -6f, Y_E1, false, +1),
            D("Porte_Palier1_vers_SalleDeBain", "Etage1", "SalleDeBain", 0f, 1f, Y_E1, true, +1, 1f),
            D("Porte_Chambre1_vers_Chambre3", "Etage1", "Chambre3", -6f, 1f, Y_E1, true, +1),
            D("Porte_SalleDeBain_vers_Debarras", "Etage1", "Debarras", 4f, 4f, Y_E1, false, +1),
            D("Porte_Etage1_vers_Etage2", "Etage2", null, -1.7f, CAGE_Z, Y_E1, true, +1),
            // Étage 2
            D("Porte_Palier2_vers_Grenier", "Etage2", "Grenier", -2.5f, -5.8f, Y_E2, false, -1),
            D("Porte_Palier2_vers_ChambreEnfant", "Etage2", "ChambreEnfant", 2.5f, -3f, Y_E2, false, +1),
            D("Porte_Palier2_vers_Placard", "Etage2", "Placard", 1f, 1f, Y_E2, true, +1, .9f),
            // Sous-sol
            D("Porte_Cave_vers_Chaufferie", "SousSol", "Chaufferie", -2f, 0f, Y_SS, false, -1),
            // Jardin
            D("Porte_Jardin_vers_Abri", "Jardin", "Abri", -22f + ABRI_DX, -14f, 0f, false, -1, 1f),
        };
        foreach (var d in doors) MakeDoor(d);
    }

    static readonly List<(GameObject go, string zone, string piece)> doorRecords = new List<(GameObject, string, string)>();
    static readonly Dictionary<string, Vector3> spawnPos = new Dictionary<string, Vector3>();

    // Porte : pivot au centre de l'ouverture, Z local = vers la pièce qu'elle ferme.
    // Battant fermé avec collider ; le script Door l'ouvre (vers l'intérieur). "Serrure" = emplacement clé / code.
    static void MakeDoor(DoorDef d)
    {
        var root = new GameObject(d.name).transform;
        root.SetParent(Group(zones[d.zone], "Portes"), false);
        root.position = new Vector3(d.x, d.y, d.z);
        var normal = (d.alongX ? Vector3.forward : Vector3.right) * d.into;
        root.rotation = Quaternion.LookRotation(normal, Vector3.up);
        doorRecords.Add((root.gameObject, d.zone, d.piece));

        var hinge = new GameObject("Charniere").transform;
        hinge.SetParent(root, false);
        hinge.localPosition = new Vector3(-d.w / 2f, 0, 0);
        Box(hinge, "Battant", new Vector3((d.w - .05f) / 2f, (DOOR_H - .02f) / 2f, 0), new Vector3(d.w - .05f, DOOR_H - .02f, .05f), "Porte");

        var serrure = new GameObject("Serrure").transform;
        serrure.SetParent(root, false);
        serrure.localPosition = new Vector3(d.w / 2f + .12f, 1.05f, 0);
        Box(serrure, "Marqueur", Vector3.zero, new Vector3(.12f, .2f, (d.ext ? EXT : INT) + .04f), "Serrure", false);

        if (d.piece != null)
        {
            float thick = d.ext ? EXT : INT;
            var local = new Vector3(d.w / 2f + .45f, 1.2f, thick / 2f + .02f);
            var sw = Box(Group(zones[d.zone], "Interrupteurs"), "Interrupteur_" + d.piece, Vector3.zero, new Vector3(.08f, .12f, .03f), "Interrupteur", false);
            sw.transform.position = root.TransformPoint(local);
            sw.transform.rotation = root.rotation;
        }
    }

    static void BuildManualSwitches()
    {
        Switch("Etage1", "Palier1", new Vector3(2f, Y_E1 + 1.2f, 1f - INT / 2f - .02f), 180f);
        Switch("Etage2", "Palier2", new Vector3(-2f, Y_E2 + 1.2f, 1f - INT / 2f - .02f), 180f);
        Switch("SousSol", "Cave", new Vector3(4f, Y_SS + 1.2f, HZ - EXT / 2f - .02f), 180f);
    }

    static void Switch(string zone, string piece, Vector3 pos, float rotY)
    {
        var sw = Box(Group(zones[zone], "Interrupteurs"), "Interrupteur_" + piece, Vector3.zero, new Vector3(.08f, .12f, .03f), "Interrupteur", false);
        sw.transform.position = pos;
        sw.transform.rotation = Quaternion.Euler(0, rotY, 0);
    }

    // ---------------------------------------------------------------- Pièces : lumières + points d'apparition

    static Vector2 V(float x, float z) => new Vector2(x, z);

    static Room[] Rooms() => new[]
    {
        new Room("Jardin", "Abri", -26f + ABRI_DX, -15.5f, -22f + ABRI_DX, -12.5f, 0f, V(-23f + ABRI_DX, -13.2f), V(-23f + ABRI_DX, -14.8f)),
        new Room("Entree", "Entree", -2.5f, -7f, 2.5f, 1f, Y_RDC, V(-1.5f, -5.8f), V(1.5f, -6f), V(-1.5f, -.3f), V(0f, -3f)),
        new Room("Salon", "Salon", -10f, -7f, -2.5f, 1f, Y_RDC),
        new Room("Cuisine", "Cuisine", 2.5f, -7f, 10f, 1f, Y_RDC),
        new Room("SalleAManger", "SalleAManger", -10f, 1f, 4f, 7f, Y_RDC),
        new Room("SousSol", "Cellier", 4f, 1f, 10f, 7f, Y_RDC, V(5f, 2f), V(9f, 2f), V(5f, 4.5f), V(7f, 4f)),
        new Room("Etage1", "Palier1", -2.5f, -7f, 2.5f, 1f, Y_E1, V(-1.5f, -6f), V(1.5f, -6f), V(0f, .3f), V(0f, -3f)),
        new Room("Etage1", "Chambre1", -10f, -7f, -2.5f, 1f, Y_E1),
        new Room("Etage1", "Chambre2", 2.5f, -7f, 10f, 1f, Y_E1),
        new Room("Etage1", "Chambre3", -10f, 1f, -2.5f, 7f, Y_E1),
        new Room("Etage1", "SalleDeBain", -2.5f, 1f, 4f, 7f, Y_E1),
        new Room("Etage1", "Debarras", 4f, 1f, 10f, 7f, Y_E1),
        new Room("Etage2", "Palier2", -2.5f, -7f, 2.5f, 1f, Y_E2, V(-1.5f, -6f), V(1.5f, -6f), V(1.5f, -1f), V(0f, .3f)),
        new Room("Etage2", "Grenier", -10f, -7f, -2.5f, 7f, Y_E2),
        new Room("Etage2", "ChambreEnfant", 2.5f, -7f, 10f, 7f, Y_E2),
        new Room("Etage2", "Placard", -2.5f, 1f, 2.5f, 7f, Y_E2),
        new Room("SousSol", "Cave", -2f, -7f, 10f, 7f, Y_SS, V(-.8f, -5.8f), V(8.8f, -5.8f), V(-.8f, 5.8f), V(4f, 0f), V(8.8f, 2f)),
        new Room("SousSol", "Chaufferie", -10f, -7f, -2f, 7f, Y_SS),
    };

    static void BuildRooms()
    {
        foreach (var r in Rooms())
        {
            var zone = zones[r.zone];
            float cx = (r.x0 + r.x1) / 2f, cz = (r.z0 + r.z1) / 2f;
            float ceil = r.piece == "Abri" ? 2.4f : 2.6f;

            // Lumière faible de la pièce, éteinte au départ (interrupteur)
            BuildRoomLight(r, zone, cx, cz, ceil);

            // Points d'apparition (livres, codes, croix, coffres...)
            var pts = r.spawns != null && r.spawns.Length > 0 ? r.spawns : new[]
            {
                V(r.x0 + 1.5f, r.z0 + 1.5f), V(r.x1 - 1.5f, r.z0 + 1.5f),
                V(r.x0 + 1.5f, r.z1 - 1.5f), V(r.x1 - 1.5f, r.z1 - 1.5f), V(cx, cz)
            };
            var sp = Group(Group(zone, "PointsApparition"), r.piece);
            // Un objet (coffre...) posé devant une porte bloquerait le passage : on écarte ces points
            var kept = new List<Vector2>();
            foreach (var p in pts)
            {
                bool nearDoor = false;
                foreach (var (dgo, _, _) in doorRecords)
                {
                    var dp = dgo.transform.position;
                    if (Mathf.Abs(dp.y - r.y) < 1f && Vector2.Distance(new Vector2(dp.x, dp.z), p) < SP_DOOR_CLEARANCE) nearDoor = true;
                }
                if (!nearDoor) kept.Add(p);
            }
            if (kept.Count == 0) kept.Add(V(cx, cz));
            pts = kept.ToArray();
            for (int i = 0; i < pts.Length; i++)
            {
                string n = "SP_" + r.piece + "_" + (i + 1).ToString("00");
                var p = new Vector3(pts[i].x, r.y + .05f, pts[i].y);
                Empty(sp, n, p, "sv_icon_dot3_pix16_gizmo");
                spawnPos[n] = p;
            }
        }

        // Points d'apparition extérieurs du jardin
        var js = Group(Group(zones["Jardin"], "PointsApparition"), "Jardin");
        // Partie A (devant) et partie B (côté est, porte de la cuisine)
        var g = new[] { V(-7, -11), V(10, -15), V(-4, -16), V(14, -3), V(14, 6), V(14, 14) };
        for (int i = 0; i < g.Length; i++)
        {
            string n = "SP_Jardin_" + (i + 1).ToString("00");
            var p = new Vector3(g[i].x, .05f, g[i].y);
            Empty(js, n, p, "sv_icon_dot3_pix16_gizmo");
            spawnPos[n] = p;
        }
    }

    // Éclairage réaliste d'une pièce (consigne 25/11/2026 : « on ne voit qu'un point de lumière ») :
    // - un luminaire au plafond (modèle Blender Lustre / Ampoule nue / Applique) avec une ampoule lumineuse ;
    // - la lumière principale juste sous l'ampoule, chaude (≈ 2700 K), ombres douces, portée sur toute la pièce ;
    // - une lumière de remplissage sans ombre (simule la lumière renvoyée par les murs et le plafond),
    //   sinon tout ce qui n'est pas en face de l'ampoule reste noir ;
    // - un halo au plafond au-dessus de l'ampoule (le plafond s'éclaire comme dans la réalité).
    // Toutes ces lumières sont enfants de Lumiere_<pièce> : l'interrupteur les allume ensemble.
    static void BuildRoomLight(Room r, Transform zone, float cx, float cz, float ceil)
    {
        float w = r.x1 - r.x0, d = r.z1 - r.z0, diag = Mathf.Sqrt(w * w + d * d);
        bool cellar = r.y < 0f || r.piece == "Abri" || r.piece == "Cellier" || r.piece == "Debarras" || r.piece == "Placard";
        bool grand = r.piece == "Salon" || r.piece == "SalleAManger" || r.piece == "Chambre1" || r.piece == "Chambre2";
        string fixture = cellar ? "Eclairage/Ampoule_Nue" : grand ? "Eclairage/Lustre" : "Eclairage/Ampoule_Nue";
        var fs = ModelSize(fixture) ?? new Vector3(.3f, .5f, .3f);
        float drop = Mathf.Min(fs.y, .9f);                              // hauteur du luminaire sous le plafond
        float bulbY = r.y + ceil - drop * .8f;

        var lt = Empty(Group(zone, "Lumieres"), "Lumiere_" + r.piece, new Vector3(cx, bulbY - .05f, cz));
        var l = lt.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = cellar ? new Color(1f, .74f, .45f) : new Color(1f, .78f, .52f);
        l.intensity = cellar ? 6f : 7f;
        l.range = diag * .95f;
        l.shadows = LightShadows.Soft;
        l.shadowStrength = .9f;
        l.shadowNearPlane = .2f;
        l.enabled = false;

        // Remplissage (lumière renvoyée) : grande portée, faible, sans ombre
        var fill = new GameObject("Remplissage").AddComponent<Light>();
        fill.transform.SetParent(lt.transform, false);
        fill.transform.position = new Vector3(cx, r.y + 1.1f, cz);
        fill.type = LightType.Point; fill.color = new Color(.95f, .72f, .5f);
        fill.intensity = 2.2f; fill.range = diag * 1.15f; fill.shadows = LightShadows.None;

        // Halo du plafond (petite lumière tournée vers le haut)
        var up = new GameObject("HaloPlafond").AddComponent<Light>();
        up.transform.SetParent(lt.transform, false);
        up.transform.position = new Vector3(cx, bulbY + .05f, cz);
        up.transform.rotation = Quaternion.LookRotation(Vector3.up);
        up.type = LightType.Spot; up.spotAngle = 150f; up.innerSpotAngle = 60f;
        up.color = l.color; up.intensity = 2.5f; up.range = drop + 1.2f; up.shadows = LightShadows.None;

        // Luminaire (cube remplacé par le modèle Blender) + ampoule incandescente
        var fixtureCube = Box(lt.transform, "P_" + fixture.Replace('/', '-'), Vector3.zero, fs, "Metal", false);
        fixtureCube.transform.position = new Vector3(cx, r.y + ceil - fs.y / 2f - .01f, cz);
        var bulb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        bulb.name = "Ampoule";
        bulb.transform.SetParent(lt.transform, false);
        bulb.transform.position = new Vector3(cx, bulbY, cz);
        bulb.transform.localScale = new Vector3(.07f, .09f, .07f);
        bulb.GetComponent<Renderer>().sharedMaterial = mats["Ampoule"];
        bulb.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        Object.DestroyImmediate(bulb.GetComponent<Collider>());

        // Grandes pièces : appliques murales en plus (posées sur des murs pleins, pas de fenêtre)
        int sconces = r.piece == "Salon" || r.piece == "SalleAManger" || r.piece == "Grenier" || r.piece == "ChambreEnfant" || r.piece == "Cave" ? 2 : 0;
        var asz = ModelSize("Eclairage/Applique");
        var rng = new System.Random(r.piece.GetHashCode());
        Physics.SyncTransforms();
        for (int i = 0; i < sconces && asz != null; i++)
        {
            if (!TryWallSpot(r, asz.Value, 1.85f, rng, out var c, out var yaw)) continue;
            var a = Box(lt.transform, "P_Eclairage-Applique", Vector3.zero, asz.Value, "Metal", false);
            a.transform.SetPositionAndRotation(c, Quaternion.Euler(0, yaw, 0));
            var al = new GameObject("Applique_Lumiere").AddComponent<Light>();
            al.transform.SetParent(lt.transform, false);
            al.transform.position = c + Quaternion.Euler(0, yaw, 0) * Vector3.forward * (asz.Value.z / 2f + .12f);
            al.type = LightType.Point; al.color = new Color(1f, .7f, .45f); al.intensity = 2.4f; al.range = 3.8f;
            al.shadows = LightShadows.None;
            var g = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            g.name = "Ampoule_Applique";
            g.transform.SetParent(lt.transform, false);
            g.transform.position = al.transform.position;
            g.transform.localScale = Vector3.one * .06f;
            g.GetComponent<Renderer>().sharedMaterial = mats["Ampoule"];
            Object.DestroyImmediate(g.GetComponent<Collider>());
        }
    }

    // Chaque pièce doit avoir un interrupteur (consigne 25/11/2026) : on en ajoute un là où il manque,
    // sur un mur plein près d'une porte de la pièce.
    static void EnsureSwitches()
    {
        Physics.SyncTransforms();
        var have = new HashSet<string>();
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (t.name.StartsWith("Interrupteur_")) have.Add(t.name.Substring("Interrupteur_".Length));
        int added = 0;
        foreach (var r in Rooms())
        {
            if (have.Contains(r.piece)) continue;
            // à côté d'une porte qui donne dans la pièce, sinon sur n'importe quel mur plein
            var rng = new System.Random(r.piece.GetHashCode());
            Vector3 best = Vector3.zero; float bestYaw = 0f; float bestD = float.MaxValue; bool found = false;
            for (int k = 0; k < 25; k++)
            {
                if (!TryWallSpot(r, new Vector3(.1f, .14f, .03f), 1.2f, rng, out var c, out var yaw)) continue;
                wallDeco.RemoveAt(wallDeco.Count - 1);
                float dd = float.MaxValue;
                foreach (var (dgo, _, _) in doorRecords)
                    if (Mathf.Abs(dgo.transform.position.y - r.y) < 1.5f) dd = Mathf.Min(dd, Vector3.Distance(dgo.transform.position, c));
                if (dd < 1.1f) continue;
                if (dd < bestD) { bestD = dd; best = c; bestYaw = yaw; found = true; }
            }
            if (!found) { Debug.LogWarning("[Blockout] Pas de place pour l'interrupteur de " + r.piece); continue; }
            Switch(r.zone, r.piece, best, bestYaw);
            added++;
        }
        Debug.Log($"[Blockout] Interrupteurs ajoutés : {added}.");
    }

    // ---------------------------------------------------------------- Cachettes (placeholders)

    static void Armoire(string zone, string piece, float x, float y, float z, float rotY)
    {
        var parent = Group(zones[zone], "Cachettes");
        var t = new GameObject("Cachette_Armoire_" + piece).transform;
        t.SetParent(parent, false);
        t.position = new Vector3(x, y, z);
        t.rotation = Quaternion.Euler(0, rotY, 0);
        Box(t, "Corps", new Vector3(0, 1f, 0), new Vector3(1.2f, 2f, .6f), "Cachette");
        Empty(t, "PointCachette", t.TransformPoint(new Vector3(0, .05f, 0)));
        t.gameObject.AddComponent<HidingSpot>().kind = HidingSpot.Kind.Armoire;
    }

    // Lit surélevé : on se cache dessous
    static void Lit(string zone, string piece, float x, float y, float z, float rotY)
    {
        var parent = Group(zones[zone], "Cachettes");
        var t = new GameObject("Cachette_Lit_" + piece).transform;
        t.SetParent(parent, false);
        t.position = new Vector3(x, y, z);
        t.rotation = Quaternion.Euler(0, rotY, 0);
        Box(t, "Matelas", new Vector3(0, .58f, 0), new Vector3(1.4f, .25f, 2.1f), "Cachette");
        Box(t, "TeteDeLit", new Vector3(0, .6f, 1f), new Vector3(1.4f, 1.2f, .08f), "Cachette");
        foreach (var lx in new[] { -.62f, .62f })
            foreach (var lz in new[] { -.95f, .95f })
                Box(t, "Pied", new Vector3(lx, .23f, lz), new Vector3(.08f, .46f, .08f), "Cachette");
        Empty(t, "PointCachette", t.TransformPoint(new Vector3(0, .05f, 0)));
        t.gameObject.AddComponent<HidingSpot>().kind = HidingSpot.Kind.Lit;
    }

    static void BuildHidingSpots()
    {
        const float AX = HX - EXT / 2f - .32f; // armoire contre mur extérieur ouest/est
        Armoire("Jardin", "Abri", -25.55f + ABRI_DX, 0f, -14f, 90f);
        Armoire("Salon", "Salon", -AX, Y_RDC, -.2f, 90f);
        Armoire("SalleAManger", "SalleAManger", -AX, Y_RDC, 5f, 90f);
        Armoire("Cuisine", "Cuisine", 5.2f, Y_RDC, 1f - INT / 2f - .32f, 180f);
        Lit("Etage1", "Chambre1", -6f, Y_E1, -5.75f, 180f);
        Armoire("Etage1", "Chambre1", -AX, Y_E1, -1.5f, 90f);
        Lit("Etage1", "Chambre2", 6f, Y_E1, -5.75f, 180f);
        Armoire("Etage1", "Chambre2", AX, Y_E1, -1.5f, -90f);
        Lit("Etage1", "Chambre3", -6f, Y_E1, 5.75f, 0f);
        Armoire("Etage1", "Chambre3", -AX, Y_E1, 2.2f, 90f);
        Armoire("Etage1", "Debarras", 7f, Y_E1, HZ - EXT / 2f - .32f, 180f);
        Lit("Etage2", "Grenier", -6f, Y_E2, -5.75f, 180f);
        Armoire("Etage2", "Grenier", -AX, Y_E2, 4f, 90f);
        Lit("Etage2", "ChambreEnfant", 6f, Y_E2, -5.75f, 180f);
        Armoire("Etage2", "ChambreEnfant", AX, Y_E2, 4f, -90f);
        Armoire("SousSol", "Cave", AX, Y_SS, -3f, -90f);
        Armoire("SousSol", "Chaufferie", -AX, Y_SS, 4f, 90f);
    }

    // ---------------------------------------------------------------- Repères de mobilier (remplacés plus tard par les FBX Blender)

    static void BuildFurniture()
    {
        Box(Group(zones["Salon"], "Mobilier"), "PH_Canape", new Vector3(-6f, .4f, -2.2f), new Vector3(2.2f, .8f, .9f), "Mobilier");
        Box(Group(zones["Salon"], "Mobilier"), "PH_Tele", new Vector3(-6f, .5f, -6.4f), new Vector3(1.1f, 1f, .6f), "Tele");
        Box(Group(zones["SalleAManger"], "Mobilier"), "PH_Table", new Vector3(-5.5f, .38f, 4f), new Vector3(2.6f, .75f, 1.2f), "Mobilier");
        Box(Group(zones["Cuisine"], "Mobilier"), "PH_Frigo", new Vector3(9.3f, .9f, -6.3f), new Vector3(.8f, 1.8f, .7f), "Mobilier");
        Box(Group(zones["Cuisine"], "Mobilier"), "PH_PlanDeTravail", new Vector3(6f, .45f, -6.5f), new Vector3(3f, .9f, .6f), "Mobilier");
        Box(Group(zones["SousSol"], "Mobilier"), "PH_Chaudiere", new Vector3(-5f, Y_SS + .9f, -6.2f), new Vector3(1.2f, 1.8f, 1f), "Mobilier");
    }

    // ---------------------------------------------------------------- Étape 3 : zones et portes

    // Ordre de déverrouillage validé (consignes section 3).
    // (id, nom, parent (null = zone principale), ouverte au départ, verrou, id de clé, nom de clé)
    static readonly (string id, string name, string parent, bool open, LockType lk, string key, string keyName)[] ZoneTable =
    {
        ("Jardin", "Jardin", null, true, LockType.Aucun, null, null),
        ("Entree", "Entrée", null, true, LockType.Aucun, null, null),
        ("Salon", "Salon", null, true, LockType.Aucun, null, null),
        ("Cuisine", "Cuisine", null, false, LockType.Code, null, null),
        ("SalleAManger", "Salle à manger", null, false, LockType.Cle, "Cle_SalleAManger", "la clé de la salle à manger"),
        ("Abri", "Abri de jardin", "Jardin", false, LockType.Cle, "Cle_Abri", "la clé de l'abri"),
        ("Etage1", "Étage 1", null, false, LockType.Code, null, null),
        ("Chambre3", "Chambre 3", "Etage1", false, LockType.Cle, "Cle_Chambre3", "la clé de la chambre 3"),
        ("Debarras", "Débarras", "Etage1", false, LockType.Cle, "Cle_Debarras", "la clé du débarras"),
        ("SousSol", "Sous-sol", null, false, LockType.Cle, "Cle_SousSol", "la clé du sous-sol"),
        ("Chaufferie", "Chaufferie", "SousSol", false, LockType.Cle, "Cle_Chaufferie", "la clé de la chaufferie"),
        ("Etage2", "Étage 2", null, false, LockType.Code, null, null),
        ("Grenier", "Grenier", "Etage2", false, LockType.Cle, "Cle_Grenier", "la clé du grenier"),
        ("Placard", "Placard", "Etage2", false, LockType.Cle, "Cle_Placard", "la clé du placard"),
    };

    static void SetupZonesAndDoors()
    {
        var all = new Dictionary<string, Zone>();
        foreach (var e in ZoneTable)
        {
            GameObject host = e.parent == null ? zones[e.id].gameObject : Group(zones[e.parent], "SousZone_" + e.id).gameObject;
            var z = host.AddComponent<Zone>();
            z.zoneId = e.id; z.displayName = e.name; z.openAtStart = e.open; z.lockType = e.lk;
            z.keyId = e.key; z.keyName = e.keyName ?? "une clé"; z.code = string.Empty;
            all[e.id] = z;
        }

        // Points d'apparition : chaque groupe de pièce va à sa sous-zone si elle existe, sinon à la zone principale
        foreach (var kv in zones)
        {
            var pa = kv.Value.Find("PointsApparition");
            if (pa == null) continue;
            foreach (Transform group in pa)
            {
                var z = all.TryGetValue(group.name, out var sub) && sub.transform != kv.Value ? sub : all[kv.Key];
                foreach (Transform p in group) z.spawnPoints.Add(p);
            }
        }

        // Étape 4 : ordre d'apparition des clés/codes (prérequis), bougies, clé du sous-sol dans un coffre à code
        foreach (var (z, pre) in new[] { ("Abri", "Cuisine"), ("Etage1", "SalleAManger"), ("Chambre3", "Etage1"), ("Debarras", "Etage1"),
                                          ("SousSol", "Etage1"), ("Chaufferie", "SousSol"), ("Etage2", "SousSol"), ("Grenier", "Etage2"), ("Placard", "Etage2") })
            all[z].prerequisite = all[pre];
        foreach (var z in new[] { "Abri", "Chambre3", "Debarras", "Chaufferie", "Grenier", "Placard" }) all[z].candleInside = true;
        all["SousSol"].keyInCodeChest = true;

        // Pièce → zone (pour savoir de quelle zone on arrive devant chaque porte)
        var pieceZone = new Dictionary<string, Zone>();
        foreach (var r in Rooms()) pieceZone[r.piece] = all.TryGetValue(r.piece, out var s) && s.transform != zones[r.zone] ? s : all[r.zone];
        pieceZone["Jardin"] = all["Jardin"]; pieceZone["Etage1"] = all["Etage1"];

        // Portes
        foreach (var (go, zone, piece) in doorRecords)
        {
            var door = go.AddComponent<Door>();
            door.zone = piece != null && all.TryGetValue(piece, out var sub) && sub.transform != zones[zone] ? sub : all[zone];
            // Nom : Porte_<De>_vers_<Vers>
            string from = go.name.Substring("Porte_".Length).Split(new[] { "_vers_" }, System.StringSplitOptions.None)[0];
            if (pieceZone.TryGetValue(from, out var fz)) door.fromZone = fz;
            else Debug.LogWarning("[Blockout] Zone de départ inconnue pour " + go.name);
        }

        var sys = new GameObject("Systemes");
        sys.transform.SetSiblingIndex(1);
        new GameObject("ZoneManager", typeof(ZoneManager)).transform.SetParent(sys.transform, false);

        // Apparitions aléatoires (étape 4)
        var sm = new GameObject("SpawnManager", typeof(SpawnManager)).GetComponent<SpawnManager>();
        sm.transform.SetParent(sys.transform, false);
        var so = new SerializedObject(sm);
        so.FindProperty("keyPrefab").objectReferenceValue = ItemAssetsBuilder.World("Cle");
        so.FindProperty("codeNotePrefab").objectReferenceValue = ItemAssetsBuilder.World("NoteCode");
        so.FindProperty("bookPrefab").objectReferenceValue = ItemAssetsBuilder.World("Livre");
        so.FindProperty("chestPrefab").objectReferenceValue = ItemAssetsBuilder.World("Coffre");
        so.FindProperty("codeChestPrefab").objectReferenceValue = ItemAssetsBuilder.World("CoffreACode");
        so.FindProperty("matchItem").objectReferenceValue = AssetDatabase.LoadAssetAtPath<ItemData>("Assets/World/Items/Allumette.asset");
        so.FindProperty("candleItem").objectReferenceValue = AssetDatabase.LoadAssetAtPath<ItemData>("Assets/World/Items/Bougie.asset");
        so.FindProperty("crossItem").objectReferenceValue = AssetDatabase.LoadAssetAtPath<ItemData>("Assets/World/Items/Croix.asset");
        so.ApplyModifiedPropertiesWithoutUndo();

        // Rituels (étape 5)
        var rm = new GameObject("RitualManager", typeof(RitualManager)).GetComponent<RitualManager>();
        rm.transform.SetParent(sys.transform, false);
        var rso = new SerializedObject(rm);
        rso.FindProperty("litCandleItem").objectReferenceValue = AssetDatabase.LoadAssetAtPath<ItemData>("Assets/World/Items/BougieAllumee.asset");
        rso.ApplyModifiedPropertiesWithoutUndo();

        // Partie (capture du joueur, fin) et monstre (étape 6 : apparaît au 1er livre brûlé)
        new GameObject("GameManager", typeof(GameManager)).transform.SetParent(sys.transform, false);
        var md = new GameObject("MonsterDirector", typeof(MonsterDirector)).GetComponent<MonsterDirector>();
        md.transform.SetParent(sys.transform, false);
        var monsterPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MonsterPrefabBuilder.PrefabPath);
        if (monsterPrefab == null) monsterPrefab = MonsterPrefabBuilder.Build();
        var mso = new SerializedObject(md);
        mso.FindProperty("monsterPrefab").objectReferenceValue = monsterPrefab;
        mso.FindProperty("progression").objectReferenceValue = ProgressionAsset();
        mso.ApplyModifiedPropertiesWithoutUndo();

        // Clones (étape 7)
        var cs = new GameObject("CloneSpawner", typeof(CloneSpawner)).GetComponent<CloneSpawner>();
        cs.transform.SetParent(sys.transform, false);
        var cso = new SerializedObject(cs);
        cso.FindProperty("clonePrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(MonsterPrefabBuilder.ClonePath);
        cso.ApplyModifiedPropertiesWithoutUndo();

        // Ambiance (étape 10) : fond sonore, grincements, cœur qui bat près du monstre ; post-traitement de nuit
        new GameObject("Ambiance", typeof(AmbienceController)).transform.SetParent(sys.transform, false);
        BuildPostProcess(sys.transform);

        // Références pour le test automatique (SmokeTestRunner)
        var refs = new GameObject("SmokeTestRefs", typeof(SmokeTestRefs)).GetComponent<SmokeTestRefs>();
        refs.transform.SetParent(sys.transform, false);
        var guids = AssetDatabase.FindAssets("t:ItemData", new[] { "Assets/World/Items" });
        refs.items = new ItemData[guids.Length];
        for (int i = 0; i < guids.Length; i++) refs.items[i] = AssetDatabase.LoadAssetAtPath<ItemData>(AssetDatabase.GUIDToAssetPath(guids[i]));
        refs.chestPrefab = ItemAssetsBuilder.World("Coffre");
    }

    // Joueur (étape 1) : instance du prefab Joueur au point d'apparition du jardin.
    static void BuildTestPlayer()
    {
        var spawn = zones["Jardin"].Find("PlayerSpawn");
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabBuilder.PrefabPath);
        if (prefab == null) prefab = PlayerPrefabBuilder.Build();
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        go.transform.SetPositionAndRotation(spawn.position, spawn.rotation);
    }

    // ---------------------------------------------------------------- Étape 10 : ambiance et déco

    // Chaque interrupteur allume / éteint la lumière de sa pièce (Interrupteur_X ↔ Lumiere_X)
    static void WireSwitches()
    {
        var lightsByPiece = new Dictionary<string, Light>();
        foreach (var l in Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (l.name.StartsWith("Lumiere_")) lightsByPiece[l.name.Substring("Lumiere_".Length)] = l;
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (!t.name.StartsWith("Interrupteur_")) continue;
            string piece = t.name.Substring("Interrupteur_".Length);
            var col = t.gameObject.AddComponent<BoxCollider>();
            col.size = new Vector3(3f, 2.5f, 4f); // plus facile à viser que le petit boîtier
            var sw = t.gameObject.AddComponent<LightSwitch>();
            sw.lights = lightsByPiece.TryGetValue(piece, out var light) ? new[] { light } : new Light[0];
            if (sw.lights.Length == 0) Debug.LogWarning("[Blockout] Pas de lumière pour " + t.name);
        }
    }

    // Télé allumée qui grésille (salon)
    static void BuildTv()
    {
        var tv = GameObject.Find("PH_Tele");
        if (tv == null) return;
        if (!mats.ContainsKey("Ecran"))
        {
            string path = MatFolder + "/BO_Ecran.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_BaseColor", new Color(.5f, .55f, .65f));
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", new Color(.6f, .7f, 1f));
            EditorUtility.SetDirty(m);
            mats["Ecran"] = m;
        }
        // L'écran regarde vers la pièce (+Z)
        var screen = Box(tv.transform.parent, "PH_Tele_Ecran", tv.transform.position + new Vector3(0, .05f, .31f), new Vector3(.85f, .65f, .02f), "Ecran", false);
        var glowGo = new GameObject("PH_Tele_Lueur");
        glowGo.transform.SetParent(tv.transform.parent, false);
        glowGo.transform.position = tv.transform.position + new Vector3(0, .1f, .8f);
        var glow = glowGo.AddComponent<Light>();
        glow.type = LightType.Point; glow.color = new Color(.6f, .7f, 1f); glow.range = 5f; glow.intensity = 1.4f;
        var ts = tv.AddComponent<TvStatic>();
        var so = new SerializedObject(ts);
        so.FindProperty("screen").objectReferenceValue = screen.GetComponent<Renderer>();
        so.FindProperty("glow").objectReferenceValue = glow;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // Planches qui craquent : 2 par pièce de la maison, loin des portes et des meubles
    static void BuildCreakyBoards()
    {
        if (!mats.ContainsKey("PlancheCraque"))
        {
            string path = MatFolder + "/BO_PlancheCraque.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_BaseColor", new Color(.3f, .24f, .19f));
            EditorUtility.SetDirty(m);
            mats["PlancheCraque"] = m;
        }
        Physics.SyncTransforms();
        var rng = new System.Random(1234);
        int count = 0;
        foreach (var r in Rooms())
        {
            if (r.y < 0f || r.piece == "Abri") continue; // sous-sol en béton, abri au jardin
            var parent = Group(zones[r.zone], "PlanchesQuiCraquent");
            int placed = 0;
            for (int attempt = 0; attempt < 40 && placed < 2; attempt++)
            {
                float x = Mathf.Lerp(r.x0 + 1f, r.x1 - 1f, (float)rng.NextDouble());
                float z = Mathf.Lerp(r.z0 + 1f, r.z1 - 1f, (float)rng.NextDouble());
                var p = new Vector3(x, r.y, z);
                bool nearDoor = false;
                foreach (var (dgo, _, _) in doorRecords)
                {
                    var dp = dgo.transform.position;
                    if (Mathf.Abs(dp.y - r.y) < 1f && Vector2.Distance(new Vector2(dp.x, dp.z), new Vector2(x, z)) < 1.3f) nearDoor = true;
                }
                if (nearDoor || Physics.CheckBox(p + Vector3.up * .6f, new Vector3(.35f, .5f, .6f))) continue;
                var board = Box(parent, $"Planche_Craque_{r.piece}_{placed + 1}", p + Vector3.up * .006f, new Vector3(.22f, .012f, 1.1f), "PlancheCraque", false);
                board.AddComponent<CreakyBoard>();
                placed++; count++;
            }
        }
        Debug.Log($"[Blockout] {count} planches qui craquent.");
    }

    // Déco provisoire (sera remplacée par les modèles Blender) : tableaux, fenêtres condamnées
    static void BuildDeco()
    {
        if (!mats.ContainsKey("Tableau"))
        {
            string path = MatFolder + "/BO_Tableau.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_BaseColor", new Color(.16f, .12f, .1f));
            EditorUtility.SetDirty(m);
            mats["Tableau"] = m;
        }
        float inner = HZ - EXT / 2f - .03f;
        // Tableaux flippants (cadres sombres) sur les murs
        var paintings = new (string zone, Vector3 pos, bool alongX)[]
        {
            ("Salon", new Vector3(-8.5f, 1.6f, -inner), true),
            ("SalleAManger", new Vector3(-8f, 1.7f, inner), true),
            ("SalleAManger", new Vector3(1.5f, 1.6f, inner), true),
            ("Etage1", new Vector3(-6f, Y_E1 + 1.6f, inner), true),
            ("Etage2", new Vector3(6f, Y_E2 + 1.6f, inner), true),
        };
        // (les tableaux sont maintenant posés par l'aménagement des pièces, sur des murs pleins)
        _ = paintings;

        // Fenêtres condamnées par des planches (côté intérieur)
        float innerX = HX - EXT / 2f - .03f;
        var boarded = new (string zone, float x, float y, float z, bool alongX)[]
        {
            ("Salon", -innerX, Y_RDC, -3f, false),
            ("Etage1", -6f, Y_E1, -inner, true),
            ("Etage2", innerX, Y_E2, 0f, false),
        };
        foreach (var (zone, x, y, z, alongX) in boarded)
        {
            var g = Group(Group(zones[zone], "Mobilier"), "PH_FenetreCondamnee");
            for (int k = 0; k < 3; k++)
            {
                var plank = Box(g, "Planche_" + k, new Vector3(x, y + 1.25f + k * .35f, z), alongX ? new Vector3(1.6f, .14f, .03f) : new Vector3(.03f, .14f, 1.6f), "Bois", false);
                plank.transform.localRotation = alongX ? Quaternion.Euler(0, 0, k == 1 ? -6f : 4f) : Quaternion.Euler(k == 1 ? -6f : 4f, 0, 0);
            }
        }
    }

    // Miroirs (consignes section 8) : le vrai loup s'y reflète, les clones non.
    // Posés sur les murs extérieurs (côté intérieur), loin des portes et des tableaux.
    static void BuildMirrors()
    {
        string path = MatFolder + "/BO_Miroir.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        var shader = Shader.Find("Volk/Miroir");
        if (shader == null) { Debug.LogError("[Blockout] Shader Volk/Miroir introuvable : pas de miroirs."); return; }
        if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
        m.shader = shader;
        EditorUtility.SetDirty(m);

        float inner = HZ - EXT / 2f - .03f, innerX = HX - EXT / 2f - .03f;
        // rotY : le miroir regarde vers -Z local ; 0 = mur nord (+Z), 180 = mur sud, 90 = mur est, -90 = mur ouest
        var mirrors = new (string zone, string piece, Vector3 pos, float rotY)[]
        {
            ("Salon", "Salon", new Vector3(-innerX, Y_RDC + 1.5f, -5.6f), -90f),
            ("SalleAManger", "SalleAManger", new Vector3(-4.5f, Y_RDC + 1.5f, inner), 0f),
            ("Etage1", "Chambre1", new Vector3(-innerX, Y_E1 + 1.5f, -4.5f), -90f),
            ("Etage1", "SalleDeBain", new Vector3(.7f, Y_E1 + 1.5f, inner), 0f),
            ("Etage1", "Chambre2", new Vector3(innerX, Y_E1 + 1.5f, -3f), 90f),
            ("Etage2", "ChambreEnfant", new Vector3(innerX, Y_E2 + 1.5f, -4f), 90f),
            // Consigne 25/11/2026 : assez de miroirs pour tromper le joueur régulièrement
            ("Entree", "Entree", new Vector3(-1.6f, Y_RDC + 1.5f, -inner), 180f),
            ("Salon", "Salon2", new Vector3(-7f, Y_RDC + 1.5f, -inner), 180f),
            ("Cuisine", "Cuisine", new Vector3(innerX, Y_RDC + 1.5f, -5.8f), 90f),
            ("SalleAManger", "SalleAManger2", new Vector3(-innerX, Y_RDC + 1.5f, 4f), -90f),
            ("Etage1", "Palier1", new Vector3(-1.4f, Y_E1 + 1.5f, -inner), 180f),
            ("Etage1", "Chambre3", new Vector3(-innerX, Y_E1 + 1.5f, 4f), -90f),
            ("Etage2", "Palier2", new Vector3(1.4f, Y_E2 + 1.5f, -inner), 180f),
            ("Etage2", "Grenier", new Vector3(-innerX, Y_E2 + 1.5f, 2.5f), -90f),
            ("SousSol", "Cave", new Vector3(innerX, Y_SS + 1.5f, -3f), 90f),
        };
        foreach (var (zone, piece, pos, rotY) in mirrors)
        {
            var root = new GameObject("Miroir_" + piece).transform;
            root.SetParent(Group(zones[zone], "Mobilier"), false);
            root.SetPositionAndRotation(pos, Quaternion.Euler(0f, rotY, 0f));
            // Cadre en bois sombre, collé au mur
            // collider fin : aucun meuble ne vient se poser devant le miroir
            Box(root, "Cadre", new Vector3(0f, 0f, .025f), new Vector3(.9f, 1.3f, .04f), "BoisFonce", true);
            wallDeco.Add(new Bounds(pos, new Vector3(1.2f, 1.6f, 1.2f)));
            // Surface du miroir (Quad, face visible vers la pièce)
            var glass = GameObject.CreatePrimitive(PrimitiveType.Quad);
            glass.name = "Glace";
            glass.transform.SetParent(root, false);
            glass.transform.localPosition = Vector3.zero;
            glass.transform.localScale = new Vector3(.76f, 1.16f, 1f);
            Object.DestroyImmediate(glass.GetComponent<Collider>());
            var r = glass.GetComponent<Renderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            glass.AddComponent<MirrorSurface>();
        }
        Debug.Log($"[Blockout] {mirrors.Length} miroirs.");

        // Les tags sont posés après les meubles (BuildTags, WorldBlockoutBuilder.Amenagement.cs)
    }

    // Post-traitement de nuit : bleuté, vignettage sombre, léger grain (consignes 10 bis)
    static void BuildPostProcess(Transform parent)
    {
        const string path = "Assets/World/Data/PostNuit.asset";
        var profile = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.VolumeProfile>(path);
        if (profile == null)
        {
            if (!AssetDatabase.IsValidFolder("Assets/World/Data")) AssetDatabase.CreateFolder("Assets/World", "Data");
            profile = ScriptableObject.CreateInstance<UnityEngine.Rendering.VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);
            var vig = profile.Add<UnityEngine.Rendering.Universal.Vignette>(true);
            vig.intensity.Override(.42f); vig.smoothness.Override(.45f); vig.color.Override(new Color(.02f, .03f, .06f));
            var grain = profile.Add<UnityEngine.Rendering.Universal.FilmGrain>(true);
            grain.type.Override(UnityEngine.Rendering.Universal.FilmGrainLookup.Medium1); grain.intensity.Override(.35f);
            var col = profile.Add<UnityEngine.Rendering.Universal.ColorAdjustments>(true);
            col.saturation.Override(-25f); col.colorFilter.Override(new Color(.85f, .9f, 1.05f)); col.postExposure.Override(-.2f);
            var tone = profile.Add<UnityEngine.Rendering.Universal.Tonemapping>(true);
            tone.mode.Override(UnityEngine.Rendering.Universal.TonemappingMode.ACES);
            foreach (var c in profile.components) AssetDatabase.AddObjectToAsset(c, profile);
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
        }
        // Rendu réaliste des lumières (consigne 25/11/2026) : halo autour des ampoules (bloom),
        // exposition moins écrasée, contraste doux ; ajouté aussi aux profils déjà existants.
        if (!profile.TryGet<UnityEngine.Rendering.Universal.Bloom>(out var bloom))
        {
            bloom = profile.Add<UnityEngine.Rendering.Universal.Bloom>(true);
            AssetDatabase.AddObjectToAsset(bloom, profile);
        }
        bloom.active = true;
        bloom.threshold.Override(1.05f); bloom.intensity.Override(.55f); bloom.scatter.Override(.72f);
        bloom.tint.Override(new Color(1f, .85f, .7f));
        if (profile.TryGet<UnityEngine.Rendering.Universal.ColorAdjustments>(out var ca))
        { ca.postExposure.Override(.15f); ca.contrast.Override(12f); ca.saturation.Override(-22f); }
        if (!profile.TryGet<UnityEngine.Rendering.Universal.ShadowsMidtonesHighlights>(out var smh))
        {
            smh = profile.Add<UnityEngine.Rendering.Universal.ShadowsMidtonesHighlights>(true);
            AssetDatabase.AddObjectToAsset(smh, profile);
        }
        // ombres bleutées et froides, lumières chaudes : le contraste des vieilles ampoules dans la nuit
        smh.shadows.Override(new Vector4(.92f, .97f, 1.12f, -.04f));
        smh.highlights.Override(new Vector4(1.08f, 1f, .9f, 0f));
        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssets();

        var go = new GameObject("PostTraitement_Nuit");
        go.transform.SetParent(parent, false);
        var vol = go.AddComponent<UnityEngine.Rendering.Volume>();
        vol.isGlobal = true;
        vol.sharedProfile = profile;
    }

    // Table de progression (consignes section 8). Créée une seule fois : les réglages faits à la main sont gardés.
    static MonsterProgression ProgressionAsset()
    {
        const string path = "Assets/World/Data/ProgressionMonstre.asset";
        var a = AssetDatabase.LoadAssetAtPath<MonsterProgression>(path);
        if (a != null) return a;
        if (!AssetDatabase.IsValidFolder("Assets/World/Data")) AssetDatabase.CreateFolder("Assets/World", "Data");
        a = ScriptableObject.CreateInstance<MonsterProgression>();
        AssetDatabase.CreateAsset(a, path);
        AssetDatabase.SaveAssets();
        return a;
    }

    // NavMesh du monstre (étape 6). Portes et joueur ignorés : le monstre ouvre les portes ;
    // les portes verrouillées deviennent des obstacles à l'exécution (Door).
    static void BakeNavMesh()
    {
        var go = new GameObject("NavMesh");
        var sys = GameObject.Find("Systemes");
        if (sys != null) go.transform.SetParent(sys.transform, false);
        var surface = go.AddComponent<Unity.AI.Navigation.NavMeshSurface>();
        surface.collectObjects = Unity.AI.Navigation.CollectObjects.All;
        surface.useGeometry = UnityEngine.AI.NavMeshCollectGeometry.PhysicsColliders;
        foreach (var d in Object.FindObjectsByType<Door>(FindObjectsSortMode.None))
            d.gameObject.AddComponent<Unity.AI.Navigation.NavMeshModifier>().ignoreFromBuild = true;
        var player = Object.FindAnyObjectByType<PlayerController>();
        if (player != null) player.gameObject.AddComponent<Unity.AI.Navigation.NavMeshModifier>().ignoreFromBuild = true;
        surface.BuildNavMesh();
        // Haut des escaliers : la dernière marche et le palier ne se raccordent pas toujours au NavMesh
        // (jointure dalle / marche) : liens explicites pour que le monstre monte et descende partout.
        foreach (var (n, a, b) in new[]
        {
            ("Lien_Escalier_RDC_Etage1", new Vector3(1.7f, Y_E1 - .25f, -1.0f), new Vector3(1.7f, Y_E1, .45f)),
            ("Lien_Escalier_Etage1_Etage2", new Vector3(-1.7f, Y_E2 - .25f, -1.0f), new Vector3(-1.7f, Y_E2, .45f)),
        })
        {
            var lgo = new GameObject(n);
            lgo.transform.position = Vector3.zero;
            lgo.transform.SetParent(go.transform, true);
            var link = lgo.AddComponent<Unity.AI.Navigation.NavMeshLink>();
            link.startPoint = a; link.endPoint = b; link.width = 1f; link.bidirectional = true;
        }
        const string path = "Assets/Scenes/Maison_NavMesh.asset";
        AssetDatabase.DeleteAsset(path);
        if (surface.navMeshData != null) AssetDatabase.CreateAsset(surface.navMeshData, path);
        else Debug.LogWarning("[Blockout] NavMesh vide !");
    }

    static void MarkStatic(Transform root)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            GameObjectUtility.SetStaticEditorFlags(t.gameObject,
                StaticEditorFlags.ContributeGI | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic |
                StaticEditorFlags.BatchingStatic | StaticEditorFlags.ReflectionProbeStatic);
    }
}
