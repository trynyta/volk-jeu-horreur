using UnityEditor;
using UnityEngine;

// Crée les fiches d'items des consignes (section 5) et leurs prefabs ramassables (placeholders).
// Fiches : Assets/World/Items/*.asset — Prefabs : Assets/World/Prefabs/Items/*.prefab
// La lampe torche et les clés ne sont pas des items d'inventaire (Flashlight / KeyRing).
public static class ItemAssetsBuilder
{
    const string ItemFolder = "Assets/World/Items";
    const string PrefabFolder = "Assets/World/Prefabs/Items";
    const string MatFolder = "Assets/World/Materials";

    struct Def
    {
        public string id, name, desc; public ItemType type; public float value, duration;
        public PrimitiveType shape; public Vector3 size; public Color color;
    }

    static Def[] Defs() => new[]
    {
        // Pile : recharge de la lampe (proposition : 150 s = moitié de l'autonomie, réglable)
        new Def { id = "Pile", name = "Pile", desc = "Recharge la lampe torche.", type = ItemType.Battery, value = 150f,
                  shape = PrimitiveType.Cylinder, size = new Vector3(.08f, .1f, .08f), color = new Color(.9f, .75f, .2f) },
        // Boisson endurance : recharge l'endurance + vitesse +20 % pendant 10 s
        new Def { id = "BoissonEndurance", name = "Boisson endurance", desc = "Vitesse +20 % pendant 10 s.",
                  type = ItemType.SpeedBoost, value = 1.2f, duration = 10f,
                  shape = PrimitiveType.Cylinder, size = new Vector3(.1f, .14f, .1f), color = new Color(.2f, .8f, .9f) },
        new Def { id = "Allumette", name = "Allumette", desc = "Allume une bougie.", type = ItemType.Match,
                  shape = PrimitiveType.Cube, size = new Vector3(.12f, .04f, .08f), color = new Color(.85f, .3f, .2f) },
        new Def { id = "Bougie", name = "Bougie", desc = "S'allume au feu de camp du jardin. Brûle une photo.", type = ItemType.Candle,
                  shape = PrimitiveType.Cylinder, size = new Vector3(.07f, .12f, .07f), color = new Color(.95f, .93f, .85f) },
        new Def { id = "PiegeALoup", name = "Piège à loup", desc = "Posé au sol, ralentit le monstre.", type = ItemType.WolfTrap,
                  shape = PrimitiveType.Cylinder, size = new Vector3(.4f, .04f, .4f), color = new Color(.45f, .45f, .5f) },
        new Def { id = "Mine", name = "Mine explosive", desc = "Posée au sol, étourdit le monstre.", type = ItemType.Mine,
                  shape = PrimitiveType.Cylinder, size = new Vector3(.3f, .05f, .3f), color = new Color(.3f, .35f, .2f) },
        new Def { id = "Croix", name = "Croix", desc = "Étourdit le monstre. Brûle après 1 utilisation.", type = ItemType.Cross,
                  shape = PrimitiveType.Cube, size = new Vector3(.06f, .3f, .04f), color = new Color(.75f, .65f, .4f) },
        // Bougie allumée : bougie allumée au feu de camp (rituel). Ne se trouve pas telle quelle.
        // (Allumette : plus utilisée depuis le 25/11/2026, gardée pour ne pas casser les anciennes références)
        new Def { id = "BougieAllumee", name = "Bougie allumée", desc = "S'éteint au bout de 2 min. Brûle une photo posée (E).", type = ItemType.LitCandle,
                  shape = PrimitiveType.Cylinder, size = new Vector3(.07f, .12f, .07f), color = new Color(1f, .8f, .5f) },
    };

    [MenuItem("Horreur/Items/Créer les items")]
    public static void Build()
    {
        Folder("Assets", "World"); Folder("Assets/World", "Items"); Folder("Assets/World", "Prefabs");
        Folder("Assets/World/Prefabs", "Items"); Folder("Assets/World", "Materials");

        foreach (var d in Defs())
        {
            // Fiche
            string itemPath = $"{ItemFolder}/{d.id}.asset";
            var data = AssetDatabase.LoadAssetAtPath<ItemData>(itemPath);
            if (data == null) { data = ScriptableObject.CreateInstance<ItemData>(); AssetDatabase.CreateAsset(data, itemPath); }
            data.displayName = d.name; data.description = d.desc; data.type = d.type;
            data.value = d.value; data.duration = d.duration; data.isFake = false;

            // Matériau
            string matPath = $"{MatFolder}/IT_{d.id}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(mat, matPath); }
            mat.SetColor("_BaseColor", d.color);
            // Halo léger pour voir les objets dans le noir ; la croix brille plus (elle doit se trouver)
            mat.SetColor("_EmissionColor", d.color * (d.type == ItemType.Cross ? .7f : .15f));
            mat.EnableKeyword("_EMISSION");
            EditorUtility.SetDirty(mat);

            // Prefab ramassable (léger halo émissif pour le voir dans le noir)
            var go = GameObject.CreatePrimitive(d.shape);
            go.name = d.id;
            go.transform.localScale = d.size;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            if (d.shape == PrimitiveType.Cylinder)
            {
                Object.DestroyImmediate(go.GetComponent<Collider>());
                go.AddComponent<BoxCollider>().size = new Vector3(1f, 2f, 1f);
            }
            if (d.type == ItemType.LitCandle)
            {
                // Petite flamme + lumière (si on la lâche)
                var flame = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Object.DestroyImmediate(flame.GetComponent<Collider>());
                flame.name = "Flamme";
                flame.transform.SetParent(go.transform, false);
                flame.transform.localPosition = new Vector3(0, 1.4f, 0);
                flame.transform.localScale = new Vector3(.5f, .8f, .5f);
                flame.GetComponent<Renderer>().sharedMaterial = Mat("Flamme", new Color(1f, .6f, .2f), 3f);
                var fl = flame.AddComponent<Light>();
                fl.type = LightType.Point; fl.range = 3f; fl.intensity = 1f; fl.color = new Color(1f, .7f, .4f);
            }
            var rb = go.AddComponent<Rigidbody>();
            rb.mass = .3f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            var pickup = go.AddComponent<PickupItem>();
            var so = new SerializedObject(pickup);
            so.FindProperty("data").objectReferenceValue = data;
            so.ApplyModifiedPropertiesWithoutUndo();

            var prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{PrefabFolder}/{d.id}.prefab");
            Object.DestroyImmediate(go);

            data.worldPrefab = prefab;
            EditorUtility.SetDirty(data);
        }
        BuildWorldObjects();
        AssetDatabase.SaveAssets();
        // apparence : modèles Blender (Assets/Props) à la place des formes simples, s'ils existent
        PropsImporter.HookItemModels();
        Debug.Log("[Items] Fiches et prefabs créés.");
    }

    // ---------------------------------------------------------------- Objets du monde (étape 4)

    public const string WorldFolder = "Assets/World/Prefabs";

    static Material Mat(string id, Color c, float emission = 0f)
    {
        string path = $"{MatFolder}/OB_{id}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
        m.SetColor("_BaseColor", c);
        if (emission > 0f) { m.SetColor("_EmissionColor", c * emission); m.EnableKeyword("_EMISSION"); }
        EditorUtility.SetDirty(m);
        return m;
    }

    static GameObject Cube(Transform parent, string name, Vector3 pos, Vector3 size, Material m, bool collider = false)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        if (parent != null) go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = size;
        go.GetComponent<Renderer>().sharedMaterial = m;
        if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
        return go;
    }

    static void Save(GameObject go, string name)
    {
        PrefabUtility.SaveAsPrefabAsset(go, $"{WorldFolder}/{name}.prefab");
        Object.DestroyImmediate(go);
    }

    public static GameObject World(string name) => AssetDatabase.LoadAssetAtPath<GameObject>($"{WorldFolder}/{name}.prefab");

    static void BuildWorldObjects()
    {
        // Clé (dorée, légèrement lumineuse)
        var key = new GameObject("Cle");
        // Consigne 25/11/2026 : les clés utilisent les modèles Blender (plus de cubes). Une variante par prefab enfant,
        // KeyPickup en garde une au hasard.
        bool any = false;
        foreach (var v in new[] { "Cle", "Cle_Fer", "Cle_Trefle" })
        {
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Props/Items/{v}/{v}.fbx");
            if (fbx == null) continue;
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
            inst.name = "Modele_" + v;
            inst.transform.SetParent(key.transform, false);
            foreach (var col in inst.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(col);
            any = true;
        }
        if (!any)
        {   // modèles absents : placeholder
            Cube(key.transform, "Tige", new Vector3(0, .02f, 0), new Vector3(.18f, .03f, .04f), Mat("Cle", new Color(.95f, .78f, .3f), .3f));
            Cube(key.transform, "Anneau", new Vector3(-.1f, .02f, 0), new Vector3(.06f, .03f, .08f), Mat("Cle", new Color(.95f, .78f, .3f), .3f));
        }
        var kc = key.AddComponent<BoxCollider>();
        kc.size = new Vector3(.3f, .12f, .3f); kc.center = new Vector3(0, .05f, 0);
        key.AddComponent<KeyPickup>();
        Save(key, "Cle");

        // Note de code (papier)
        var note = new GameObject("NoteCode");
        Cube(note.transform, "Papier", new Vector3(0, .005f, 0), new Vector3(.2f, .01f, .28f), Mat("Papier", new Color(.9f, .88f, .8f), .15f));
        note.AddComponent<BoxCollider>().size = new Vector3(.25f, .1f, .32f);
        note.AddComponent<CodeNote>();
        Save(note, "NoteCode");

        // Livre maudit
        var book = new GameObject("Livre");
        Cube(book.transform, "Couverture", new Vector3(0, .03f, 0), new Vector3(.22f, .06f, .3f), Mat("Livre", new Color(.45f, .05f, .05f), .25f));
        Cube(book.transform, "Pages", new Vector3(.01f, .03f, 0), new Vector3(.2f, .05f, .29f), Mat("Papier", new Color(.9f, .88f, .8f), .15f));
        book.AddComponent<BoxCollider>().size = new Vector3(.3f, .15f, .35f);
        book.AddComponent<Book>();
        Save(book, "Livre");

        // Coffre (normal ou piégé, tiré au hasard)
        var chest = ChestBase("Coffre", Mat("Coffre", new Color(.4f, .25f, .12f)), out var lid, out var top, false);
        var c = chest.AddComponent<Chest>();
        var so = new SerializedObject(c);
        so.FindProperty("lid").objectReferenceValue = lid;
        so.FindProperty("spawnPoint").objectReferenceValue = top;
        var table = so.FindProperty("lootTable");
        var loot = new (string id, float w)[] { ("Pile", 3f), ("BoissonEndurance", 2f), ("PiegeALoup", 1.5f), ("Mine", 1f), ("Bougie", .5f), ("Croix", .3f) };
        table.arraySize = loot.Length;
        for (int i = 0; i < loot.Length; i++)
        {
            var e = table.GetArrayElementAtIndex(i);
            e.FindPropertyRelative("item").objectReferenceValue = AssetDatabase.LoadAssetAtPath<ItemData>($"{ItemFolder}/{loot[i].id}.asset");
            e.FindPropertyRelative("weight").floatValue = loot[i].w;
        }
        so.ApplyModifiedPropertiesWithoutUndo();
        Save(chest, "Coffre");

        // Coffre à code (contient une clé)
        var cchest = ChestBase("CoffreACode", Mat("CoffreACode", new Color(.25f, .28f, .32f)), out lid, out top, true);
        cchest.AddComponent<CodeChest>();
        Save(cchest, "CoffreACode");
    }

    static GameObject ChestBase(string name, Material m, out Transform lid, out Transform top, bool padlock)
    {
        var root = new GameObject(name);
        Cube(root.transform, "Corps", new Vector3(0, .2f, 0), new Vector3(.8f, .4f, .5f), m);
        lid = new GameObject("Couvercle").transform;
        lid.SetParent(root.transform, false);
        lid.localPosition = new Vector3(0, .4f, -.25f);
        Cube(lid, "Planche", new Vector3(0, .04f, .25f), new Vector3(.82f, .08f, .52f), m);
        if (padlock) Cube(root.transform, "Cadenas", new Vector3(0, .32f, .27f), new Vector3(.1f, .12f, .04f), Mat("Cadenas", new Color(.8f, .8f, .75f), .2f));
        top = new GameObject("PointObjet").transform;
        top.SetParent(root.transform, false);
        top.localPosition = new Vector3(0, .75f, .2f);
        var col = root.AddComponent<BoxCollider>();
        col.center = new Vector3(0, .24f, 0); col.size = new Vector3(.82f, .48f, .52f);
        // Le monstre contourne les coffres
        var obs = root.AddComponent<UnityEngine.AI.NavMeshObstacle>();
        obs.shape = UnityEngine.AI.NavMeshObstacleShape.Box;
        obs.center = col.center; obs.size = col.size; obs.carving = true;
        return root;
    }

    public static GameObject Prefab(string id) => AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabFolder}/{id}.prefab");

    static void Folder(string parent, string name)
    {
        if (!AssetDatabase.IsValidFolder($"{parent}/{name}")) AssetDatabase.CreateFolder(parent, name);
    }
}
