using System.Collections.Generic;
using System.IO;
using TMPro;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

/// <summary>
/// Menu "Horreur > Créer la scène de test" : construit une petite maison jouable
/// avec le joueur, le monstre, les coffres, les objets, l'autel et l'interface.
/// Peut être relancé : la scène et les objets de test sont recréés.
/// </summary>
public static class TestSceneBuilder
{
    private const string ContentDir = "Assets/TestContent";
    private const string ScenePath = "Assets/Scenes/MaisonTest.unity";
    private const string MenuScenePath = "Assets/Scenes/Menu.unity";
    private const string NavMeshPath = "Assets/Scenes/MaisonTest_NavMesh.asset";

    private const float WallHeight = 3f;
    private const float WallThickness = 0.3f;
    private const float DoorWidth = 1.6f;
    private const float DoorHeight = 2.2f;

    private static bool importingTmp;

    // Matières
    private static Material matFloor, matWall, matCeiling, matFurniture, matWood, matLid,
        matMonster, matMonsterHead, matEyes, matAltar, matTrap, matBulb;

    // ------------------------------------------------------------------ Entrées

    [MenuItem("Horreur/Créer la scène de test")]
    public static void BuildMenu()
    {
        if (!EnsureTmpResources()) return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Build();
        EditorUtility.DisplayDialog("Horreur",
            "Le menu (Assets/Scenes/Menu) et la maison de test (Assets/Scenes/MaisonTest) sont prêts.\n\n" +
            "La scène Menu est ouverte : appuie sur Play pour tester !", "OK");
    }

    /// <summary>Version ligne de commande (-executeMethod TestSceneBuilder.BuildBatch).</summary>
    public static void BuildBatch()
    {
        if (AssetDatabase.FindAssets("t:TMP_Settings").Length == 0)
        {
            string pkg = TmpEssentialsPath();
            if (pkg != null) AssetDatabase.ImportPackage(pkg, false);
            AssetDatabase.Refresh();
        }
        Build();
    }

    private static bool EnsureTmpResources()
    {
        if (AssetDatabase.FindAssets("t:TMP_Settings").Length > 0) return true;

        string pkg = TmpEssentialsPath();
        if (pkg == null || importingTmp)
        {
            EditorUtility.DisplayDialog("Horreur",
                "Importe d'abord les ressources TextMeshPro :\nWindow > TextMeshPro > Import TMP Essential Resources\npuis relance le menu.", "OK");
            return false;
        }

        // Import automatique, puis on relance la construction.
        importingTmp = true;
        AssetDatabase.importPackageCompleted += OnTmpImported;
        AssetDatabase.ImportPackage(pkg, false);
        return false;
    }

    private static void OnTmpImported(string packageName)
    {
        AssetDatabase.importPackageCompleted -= OnTmpImported;
        EditorApplication.delayCall += () =>
        {
            AssetDatabase.Refresh();
            BuildMenu();
            importingTmp = false;
        };
    }

    private static string TmpEssentialsPath()
    {
        var info = UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/com.unity.ugui");
        if (info == null) return null;
        string path = Path.Combine(info.resolvedPath, "Package Resources", "TMP Essential Resources.unitypackage");
        return File.Exists(path) ? path : null;
    }

    // ------------------------------------------------------------------ Construction

    public static void Build()
    {
        EnsureFolder("Assets/Scenes");
        EnsureFolder(ContentDir);
        EnsureFolder(ContentDir + "/Materials");
        EnsureFolder(ContentDir + "/Items");
        EnsureFolder(ContentDir + "/Prefabs");
        EnsureFolder(ContentDir + "/Icons");

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        CreateMaterials();
        SetupLighting();

        // --- Maison (tout ce qui est sous "Maison" sert au NavMesh)
        Transform house = new GameObject("Maison").transform;
        BuildWalls(house);
        List<Transform> spawnPoints = BuildFurniture(house);
        BuildLamps();

        // --- Objets
        Items items = CreateItems();
        GameObject chestPrefab = CreateChestPrefab(items);
        PlaceChests(house, chestPrefab, items);
        BuildAltar(house);

        // --- NavMesh (avant le plafond, le joueur et le monstre)
        BakeNavMesh(house);

        Box("Plafond", null, new Vector3(0f, WallHeight + 0.1f, 0f), new Vector3(30f, 0.2f, 20f), matCeiling);

        // --- Acteurs
        Transform patrol = BuildPatrolPoints();
        GameObject player = BuildPlayer(out Transform playerCamera, out Flashlight flashlight);
        BuildMonster(patrol, playerCamera);
        BuildHud(player, flashlight);
        BuildManagers(player, playerCamera, spawnPoints, items);
        BuildPostProcessing();
        BuildAudio();

        EditorSceneManager.SaveScene(scene, ScenePath);

        BuildMenuScene();

        AddSceneToBuild();
        AssetDatabase.SaveAssets();
        Debug.Log("Horreur : scènes créées (" + MenuScenePath + ", " + ScenePath + ")");
    }

    private static void BuildAudio()
    {
        var go = new GameObject("Audio");
        go.AddComponent<SoundManager>();
        go.AddComponent<AmbienceController>();
    }

    // ------------------------------------------------------------------ Ambiance

    private static void CreateMaterials()
    {
        matFloor = Mat("Sol", new Color(0.18f, 0.13f, 0.09f));
        matWall = Mat("Mur", new Color(0.32f, 0.3f, 0.27f));
        matCeiling = Mat("Plafond", new Color(0.15f, 0.15f, 0.15f));
        matFurniture = Mat("Meuble", new Color(0.22f, 0.15f, 0.1f));
        matWood = Mat("Coffre", new Color(0.35f, 0.22f, 0.12f));
        matLid = Mat("Couvercle", new Color(0.28f, 0.17f, 0.09f));
        matMonster = Mat("Monstre", new Color(0.03f, 0.03f, 0.03f));
        matMonsterHead = Mat("TeteMonstre", new Color(0.55f, 0.52f, 0.48f));
        matEyes = GlowMat("Yeux", new Color(1f, 0.06f, 0.03f));
        matAltar = Mat("Autel", new Color(0.2f, 0.03f, 0.03f));
        matTrap = Mat("IndicePiege", new Color(0.5f, 0f, 0f), new Color(1.5f, 0f, 0f));
        matBulb = GlowMat("Ampoule", new Color(1f, 0.8f, 0.55f));
    }

    private static void SetupLighting()
    {
        RenderSettings.skybox = null;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.02f, 0.02f, 0.028f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = new Color(0.005f, 0.005f, 0.008f);
        RenderSettings.fogDensity = 0.07f;
    }

    private static void BuildLamps()
    {
        Transform root = new GameObject("Lampes").transform;
        Lamp(root, "Lampe_Chambre", new Vector3(-10f, 2.7f, 5f), new Color(1f, 0.75f, 0.45f), 3f);
        Lamp(root, "Lampe_Cuisine", new Vector3(-10f, 2.7f, -5f), new Color(1f, 0.8f, 0.55f), 2f);
        Lamp(root, "Lampe_Hall", new Vector3(0f, 2.7f, -6f), new Color(1f, 0.75f, 0.45f), 2f);
        Lamp(root, "Lampe_SalleCoffres", new Vector3(10f, 2.7f, 4f), new Color(1f, 0.35f, 0.25f), 2.5f);
        // La cave (en bas à droite) reste dans le noir total.
    }

    private static void Lamp(Transform parent, string name, Vector3 pos, Color color, float intensity)
    {
        GameObject bulb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        bulb.name = name;
        bulb.transform.SetParent(parent, false);
        bulb.transform.position = pos;
        bulb.transform.localScale = Vector3.one * 0.15f;
        bulb.GetComponent<Renderer>().sharedMaterial = matBulb;
        Object.DestroyImmediate(bulb.GetComponent<Collider>());

        var lightGo = new GameObject("Lumiere");
        lightGo.transform.SetParent(bulb.transform, false);
        lightGo.transform.localPosition = Vector3.down * 1.5f;
        Light light = lightGo.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = color;
        light.intensity = intensity;
        light.range = 6f;
        light.shadows = LightShadows.None;
        lightGo.AddComponent<LightFlicker>();
    }

    private static void BuildPostProcessing()
    {
        string path = ContentDir + "/PostProcess.asset";
        AssetDatabase.DeleteAsset(path);
        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(profile, path);

        Vignette vignette = profile.Add<Vignette>(true);
        vignette.intensity.Override(0.45f);
        vignette.smoothness.Override(0.5f);

        FilmGrain grain = profile.Add<FilmGrain>(true);
        grain.type.Override(FilmGrainLookup.Medium3);
        grain.intensity.Override(0.4f);

        ColorAdjustments color = profile.Add<ColorAdjustments>(true);
        color.saturation.Override(-35f);
        color.contrast.Override(15f);

        Tonemapping tonemapping = profile.Add<Tonemapping>(true);
        tonemapping.mode.Override(TonemappingMode.ACES);

        foreach (VolumeComponent component in profile.components)
        {
            component.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
            AssetDatabase.AddObjectToAsset(component, profile);
        }
        EditorUtility.SetDirty(profile);

        var volumeGo = new GameObject("PostProcess");
        Volume volume = volumeGo.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.sharedProfile = profile;
    }

    // ------------------------------------------------------------------ Maison

    // Plan (vu de dessus, X vers la droite, Z vers le haut) :
    //   Chambre (-15..-5, 0..10)   | Hall (-5..5) | Salle des coffres (5..15, -2..10)
    //   Cuisine (-15..-5, -10..0)  |              | Cave (5..15, -10..-2)
    private static void BuildWalls(Transform house)
    {
        Box("Sol", house, new Vector3(0f, -0.1f, 0f), new Vector3(30f, 0.2f, 20f), matFloor);

        Transform walls = new GameObject("Murs").transform;
        walls.SetParent(house, false);

        WallAlongX(walls, -10f, -15f, 15f);
        WallAlongX(walls, 10f, -15f, 15f);
        WallAlongZ(walls, -15f, -10f, 10f);
        WallAlongZ(walls, 15f, -10f, 10f);

        WallAlongZ(walls, -5f, -10f, 10f, -5f, 5f);   // Hall <-> pièces de gauche
        WallAlongZ(walls, 5f, -10f, 10f, -6f, 4f);    // Hall <-> pièces de droite
        WallAlongX(walls, 0f, -15f, -5f, -10f);       // Chambre <-> Cuisine
        WallAlongX(walls, -2f, 5f, 15f, 10f);         // Salle des coffres <-> Cave
    }

    private static void WallAlongZ(Transform parent, float x, float z0, float z1, params float[] doors)
    {
        float current = z0;
        var sorted = new List<float>(doors);
        sorted.Sort();
        foreach (float door in sorted)
        {
            float end = door - DoorWidth / 2f;
            if (end > current)
                Box("Mur", parent, new Vector3(x, WallHeight / 2f, (current + end) / 2f), new Vector3(WallThickness, WallHeight, end - current), matWall);
            Box("Linteau", parent, new Vector3(x, (DoorHeight + WallHeight) / 2f, door), new Vector3(WallThickness, WallHeight - DoorHeight, DoorWidth), matWall);
            current = door + DoorWidth / 2f;
        }
        if (z1 > current)
            Box("Mur", parent, new Vector3(x, WallHeight / 2f, (current + z1) / 2f), new Vector3(WallThickness, WallHeight, z1 - current), matWall);
    }

    private static void WallAlongX(Transform parent, float z, float x0, float x1, params float[] doors)
    {
        float current = x0;
        var sorted = new List<float>(doors);
        sorted.Sort();
        foreach (float door in sorted)
        {
            float end = door - DoorWidth / 2f;
            if (end > current)
                Box("Mur", parent, new Vector3((current + end) / 2f, WallHeight / 2f, z), new Vector3(end - current, WallHeight, WallThickness), matWall);
            Box("Linteau", parent, new Vector3(door, (DoorHeight + WallHeight) / 2f, z), new Vector3(DoorWidth, WallHeight - DoorHeight, WallThickness), matWall);
            current = door + DoorWidth / 2f;
        }
        if (x1 > current)
            Box("Mur", parent, new Vector3((current + x1) / 2f, WallHeight / 2f, z), new Vector3(x1 - current, WallHeight, WallThickness), matWall);
    }

    /// <summary>Meubles + points d'apparition des objets. Renvoie les points.</summary>
    private static List<Transform> BuildFurniture(Transform house)
    {
        Transform furniture = new GameObject("Meubles").transform;
        furniture.SetParent(house, false);
        Transform spawnRoot = new GameObject("PointsObjets").transform;
        var points = new List<Transform>();

        Vector3[] tables =
        {
            new Vector3(-12f, 0f, 7f), new Vector3(-8f, 0f, 3f),      // Chambre
            new Vector3(-12f, 0f, -7f), new Vector3(-7.5f, 0f, -3f),  // Cuisine
            new Vector3(-3.5f, 0f, -8.5f), new Vector3(3.5f, 0f, -3f),// Hall
            new Vector3(12f, 0f, -4f), new Vector3(7.5f, 0f, -8.5f),  // Cave
        };
        for (int i = 0; i < tables.Length; i++)
        {
            Box("Table", furniture, tables[i] + Vector3.up * 0.375f, new Vector3(1.4f, 0.75f, 0.8f), matFurniture);
            points.Add(Point(spawnRoot, "Point_Table" + (i + 1), tables[i] + Vector3.up * 0.95f));
        }

        // Grandes armoires : de quoi se cacher derrière.
        Box("Armoire", furniture, new Vector3(-14.4f, 1f, 4f), new Vector3(0.7f, 2f, 1.4f), matFurniture);
        Box("Armoire", furniture, new Vector3(-6.2f, 1f, -9.3f), new Vector3(1.4f, 2f, 0.7f), matFurniture);
        Box("Armoire", furniture, new Vector3(14.4f, 1f, -6.5f), new Vector3(0.7f, 2f, 1.4f), matFurniture);
        Box("Armoire", furniture, new Vector3(-2.5f, 1f, 4.5f), new Vector3(1.4f, 2f, 0.7f), matFurniture);

        Vector3[] floor =
        {
            new Vector3(-10f, 0.3f, 9.3f), new Vector3(-14.3f, 0.3f, -1f), new Vector3(4.3f, 0.3f, -9.3f),
            new Vector3(-4.3f, 0.3f, 9.3f), new Vector3(14.3f, 0.3f, -9.3f), new Vector3(-14.3f, 0.3f, -9.3f),
        };
        for (int i = 0; i < floor.Length; i++) points.Add(Point(spawnRoot, "Point_Sol" + (i + 1), floor[i]));

        return points;
    }

    private static Transform BuildPatrolPoints()
    {
        Transform root = new GameObject("PointsPatrouille").transform;
        Point(root, "Patrouille_Cave", new Vector3(10f, 0f, -6f));
        Point(root, "Patrouille_Hall_Sud", new Vector3(0f, 0f, -6f));
        Point(root, "Patrouille_Cuisine", new Vector3(-10f, 0f, -5f));
        Point(root, "Patrouille_Chambre", new Vector3(-10f, 0f, 5f));
        Point(root, "Patrouille_Hall_Nord", new Vector3(0f, 0f, 6f));
        Point(root, "Patrouille_SalleCoffres", new Vector3(10f, 0f, 4f));
        return root;
    }

    private static void BakeNavMesh(Transform house)
    {
        NavMeshSurface surface = house.gameObject.AddComponent<NavMeshSurface>();
        surface.collectObjects = CollectObjects.Children;
        surface.BuildNavMesh();

        AssetDatabase.DeleteAsset(NavMeshPath);
        if (surface.navMeshData != null) AssetDatabase.CreateAsset(surface.navMeshData, NavMeshPath);
    }

    // ------------------------------------------------------------------ Objets

    private class Items
    {
        public ItemData Pile, Adrenaline, Bouteille, Sel, Croix, CroixFausse;
    }

    private static Items CreateItems()
    {
        Sprite iconPile = Icon("Pile", new Color(1f, 0.85f, 0.1f));
        Sprite iconAdre = Icon("Adrenaline", new Color(0.2f, 0.9f, 0.3f));
        Sprite iconBout = Icon("Bouteille", new Color(0.3f, 0.6f, 1f));
        Sprite iconSel = Icon("Sel", new Color(0.95f, 0.95f, 0.95f));
        Sprite iconCroix = Icon("Croix", new Color(0.75f, 0.55f, 0.15f));

        var items = new Items
        {
            Pile = Item("Pile", "Pile", ItemType.Battery, 60f, 0f, 0f, iconPile, false, "Recharge la lampe de 60 secondes."),
            Adrenaline = Item("Adrenaline", "Adrénaline", ItemType.SpeedBoost, 1.6f, 6f, 0f, iconAdre, false, "Tu cours plus vite pendant 6 secondes."),
            Bouteille = Item("Bouteille", "Bouteille", ItemType.Distraction, 15f, 0f, 0f, iconBout, false, "À lancer : fait du bruit là où elle se brise."),
            Sel = Item("Sel", "Sel", ItemType.SlowMonster, 0.4f, 5f, 8f, iconSel, false, "Ralentit le monstre s'il est proche."),
            Croix = Item("Croix", "Croix", ItemType.KillItem, 0f, 0f, 0f, iconCroix, false, "Objet rituel. À déposer sur l'autel."),
            CroixFausse = Item("Croix_Fausse", "Croix", ItemType.KillItem, 0f, 0f, 0f, iconCroix, true, "Objet rituel. À déposer sur l'autel."),
        };

        Material mPile = Mat("Item_Pile", new Color(1f, 0.85f, 0.1f), new Color(0.4f, 0.32f, 0f));
        Material mAdre = Mat("Item_Adrenaline", new Color(0.2f, 0.9f, 0.3f), new Color(0f, 0.4f, 0.1f));
        Material mBout = Mat("Item_Bouteille", new Color(0.3f, 0.6f, 1f), new Color(0f, 0.15f, 0.4f));
        Material mSel = Mat("Item_Sel", new Color(0.95f, 0.95f, 0.95f), new Color(0.3f, 0.3f, 0.3f));
        Material mCroix = Mat("Item_Croix", new Color(0.75f, 0.55f, 0.15f), new Color(0.35f, 0.22f, 0.02f));

        ItemPrefab("Pile", items.Pile, root => Part(root, PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.1f, 0.08f, 0.1f), mPile));
        ItemPrefab("Adrenaline", items.Adrenaline, root => Part(root, PrimitiveType.Capsule, Vector3.zero, new Vector3(0.1f, 0.12f, 0.1f), mAdre));
        ItemPrefab("Bouteille", items.Bouteille, root =>
        {
            Part(root, PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.12f, 0.15f, 0.12f), mBout);
            Part(root, PrimitiveType.Cylinder, new Vector3(0f, 0.2f, 0f), new Vector3(0.05f, 0.06f, 0.05f), mBout);
        });
        ItemPrefab("Sel", items.Sel, root => Part(root, PrimitiveType.Cube, Vector3.zero, new Vector3(0.18f, 0.22f, 0.12f), mSel));
        System.Action<Transform> cross = root =>
        {
            Part(root, PrimitiveType.Cube, Vector3.zero, new Vector3(0.06f, 0.4f, 0.06f), mCroix);
            Part(root, PrimitiveType.Cube, new Vector3(0f, 0.08f, 0f), new Vector3(0.24f, 0.06f, 0.06f), mCroix);
        };
        ItemPrefab("Croix", items.Croix, cross);
        ItemPrefab("Croix_Fausse", items.CroixFausse, cross);

        AssetDatabase.SaveAssets();
        return items;
    }

    private static ItemData Item(string file, string display, ItemType type, float value, float duration,
                                 float range, Sprite icon, bool fake, string description)
    {
        string path = $"{ContentDir}/Items/{file}.asset";
        ItemData data = AssetDatabase.LoadAssetAtPath<ItemData>(path);
        if (data == null)
        {
            data = ScriptableObject.CreateInstance<ItemData>();
            AssetDatabase.CreateAsset(data, path);
        }
        data.displayName = display;
        data.description = description;
        data.type = type;
        data.value = value;
        data.duration = duration;
        data.range = range;
        data.icon = icon;
        data.isFake = fake;
        EditorUtility.SetDirty(data);
        return data;
    }

    private static void ItemPrefab(string file, ItemData data, System.Action<Transform> buildVisual)
    {
        var root = new GameObject(file);
        buildVisual(root.transform);

        Rigidbody rb = root.AddComponent<Rigidbody>();
        rb.mass = 0.4f;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

        PickupItem pickup = root.AddComponent<PickupItem>();
        SetRef(pickup, "data", data);

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{ContentDir}/Prefabs/{file}.prefab");
        Object.DestroyImmediate(root);

        data.worldPrefab = prefab;
        EditorUtility.SetDirty(data);
    }

    private static GameObject Part(Transform parent, PrimitiveType type, Vector3 pos, Vector3 scale, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        return go;
    }

    private static Sprite Icon(string name, Color color)
    {
        string path = $"{ContentDir}/Icons/{name}.png";
        const int size = 64;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Color border = color * 0.45f;
        border.a = 1f;
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            bool edge = x < 6 || y < 6 || x >= size - 6 || y >= size - 6;
            tex.SetPixel(x, y, edge ? border : color);
        }
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);

        AssetDatabase.ImportAsset(path);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    // ------------------------------------------------------------------ Coffres et autel

    private static GameObject CreateChestPrefab(Items items)
    {
        var root = new GameObject("Coffre");
        Box("Caisse", root.transform, new Vector3(0f, 0.275f, 0f), new Vector3(0.9f, 0.55f, 0.55f), matWood);

        var hinge = new GameObject("Charniere").transform;
        hinge.SetParent(root.transform, false);
        hinge.localPosition = new Vector3(0f, 0.55f, -0.275f);
        Box("Couvercle", hinge, new Vector3(0f, 0.04f, 0.285f), new Vector3(0.92f, 0.08f, 0.57f), matLid);

        Transform spawn = Point(root.transform, "SpawnPoint", new Vector3(0f, 0.9f, 0f));

        // Indice de piège : une bougie rouge posée au pied du coffre.
        GameObject tell = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        tell.name = "IndicePiege";
        tell.transform.SetParent(root.transform, false);
        tell.transform.localPosition = new Vector3(0.6f, 0.08f, 0.15f);
        tell.transform.localScale = new Vector3(0.06f, 0.08f, 0.06f);
        tell.GetComponent<Renderer>().sharedMaterial = matTrap;
        Object.DestroyImmediate(tell.GetComponent<Collider>());
        var tellLight = new GameObject("Lueur").AddComponent<Light>();
        tellLight.transform.SetParent(tell.transform, false);
        tellLight.transform.localPosition = Vector3.up * 2f;
        tellLight.type = LightType.Point;
        tellLight.color = new Color(1f, 0.1f, 0.05f);
        tellLight.intensity = 0.6f;
        tellLight.range = 1.5f;
        tellLight.shadows = LightShadows.None;

        Chest chest = root.AddComponent<Chest>();
        var so = new SerializedObject(chest);
        so.FindProperty("lid").objectReferenceValue = hinge;
        so.FindProperty("spawnPoint").objectReferenceValue = spawn;
        so.FindProperty("trapTell").objectReferenceValue = tell;
        SetLoot(so, (items.Pile, 3f), (items.Bouteille, 2f), (items.Sel, 1f), (items.Adrenaline, 1f));
        so.ApplyModifiedPropertiesWithoutUndo();

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, ContentDir + "/Prefabs/Coffre.prefab");
        Object.DestroyImmediate(root);
        return prefab;
    }

    private static void SetLoot(SerializedObject so, params (ItemData item, float weight)[] entries)
    {
        SerializedProperty table = so.FindProperty("lootTable");
        table.arraySize = entries.Length;
        for (int i = 0; i < entries.Length; i++)
        {
            SerializedProperty element = table.GetArrayElementAtIndex(i);
            element.FindPropertyRelative("item").objectReferenceValue = entries[i].item;
            element.FindPropertyRelative("weight").floatValue = entries[i].weight;
        }
    }

    private static void PlaceChests(Transform house, GameObject chestPrefab, Items items)
    {
        Transform loose = new GameObject("Coffres").transform;
        loose.SetParent(house, false);
        ChestAt(chestPrefab, loose, new Vector3(-14.2f, 0f, 1f), new Vector3(-10f, 0f, 5f));
        ChestAt(chestPrefab, loose, new Vector3(-14.2f, 0f, -9.2f), new Vector3(-10f, 0f, -5f));
        ChestAt(chestPrefab, loose, new Vector3(-4.3f, 0f, 2f), new Vector3(0f, 0f, 0f));
        ChestAt(chestPrefab, loose, new Vector3(14.2f, 0f, -9.2f), new Vector3(10f, 0f, -6f));

        // Salle des coffres : 6 coffres, 2 croix garanties, le reste souvent piégé.
        Transform room = new GameObject("SalleDeCoffres").transform;
        room.SetParent(house, false);
        Vector3 center = new Vector3(10f, 0f, 4f);
        foreach (float x in new[] { 7f, 10f, 13f })
        {
            ChestAt(chestPrefab, room, new Vector3(x, 0f, 9.2f), center);
            ChestAt(chestPrefab, room, new Vector3(x, 0f, -1.2f), center);
        }
        ChestRoom chestRoom = room.gameObject.AddComponent<ChestRoom>();
        var so = new SerializedObject(chestRoom);
        SetRefArray(so, "guaranteedLoot", items.Croix, items.Croix);
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void ChestAt(GameObject prefab, Transform parent, Vector3 pos, Vector3 lookAt)
    {
        var chest = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        chest.transform.position = pos;
        Vector3 dir = lookAt - pos;
        dir.y = 0f;
        if (dir.sqrMagnitude > 0.01f) chest.transform.rotation = Quaternion.LookRotation(dir);
    }

    private static void BuildAltar(Transform house)
    {
        GameObject altar = Box("Autel", house, new Vector3(0f, 0.45f, 0f), new Vector3(1.6f, 0.9f, 0.8f), matAltar);

        Transform slotsRoot = new GameObject("Emplacements").transform;
        var slots = new List<Object>();
        for (int i = 0; i < 5; i++)
            slots.Add(Point(slotsRoot, "Emplacement" + (i + 1), new Vector3(-0.6f + i * 0.3f, 1.12f, 0f)));

        var lightGo = new GameObject("LumiereAutel");
        lightGo.transform.position = new Vector3(0f, 2f, 0f);
        Light light = lightGo.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = new Color(1f, 0.15f, 0.1f);
        light.intensity = 1.5f;
        light.range = 4f;
        light.shadows = LightShadows.None;

        RitualAltar ritual = altar.AddComponent<RitualAltar>();
        var so = new SerializedObject(ritual);
        so.FindProperty("requiredItems").intValue = 5;
        SetRefArray(so, "itemSlots", slots.ToArray());
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // ------------------------------------------------------------------ Joueur et monstre

    private static GameObject BuildPlayer(out Transform cameraTransform, out Flashlight flashlight)
    {
        var player = new GameObject("Player");
        player.transform.position = new Vector3(0f, 0f, 8f);
        player.transform.rotation = Quaternion.Euler(0f, 180f, 0f);

        CharacterController cc = player.AddComponent<CharacterController>();
        cc.height = 1.8f;
        cc.radius = 0.35f;
        cc.center = new Vector3(0f, 0.9f, 0f);

        var camGo = new GameObject("PlayerCamera");
        camGo.tag = "MainCamera";
        camGo.transform.SetParent(player.transform, false);
        camGo.transform.localPosition = new Vector3(0f, 1.6f, 0f);
        Camera cam = camGo.AddComponent<Camera>();
        cam.nearClipPlane = 0.05f;
        cam.fieldOfView = 70f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;
        camGo.AddComponent<AudioListener>();
        cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;
        cameraTransform = camGo.transform;

        var lampGo = new GameObject("Lampe");
        lampGo.transform.SetParent(camGo.transform, false);
        lampGo.transform.localPosition = new Vector3(0.25f, -0.2f, 0.2f);
        Light spot = lampGo.AddComponent<Light>();
        spot.type = LightType.Spot;
        spot.range = 30f;
        spot.spotAngle = 65f;
        spot.innerSpotAngle = 35f;
        spot.intensity = 70f;
        spot.color = new Color(1f, 0.95f, 0.85f);
        spot.shadows = LightShadows.Soft;

        Transform hand = Point(camGo.transform, "HandPoint", Vector3.zero);
        hand.localPosition = new Vector3(0f, -0.15f, 0.6f);

        flashlight = camGo.AddComponent<Flashlight>();
        SetRef(flashlight, "spotLight", spot);

        PlayerController controller = player.AddComponent<PlayerController>();
        SetRef(controller, "cameraTransform", camGo.transform);

        Inventory inventory = player.AddComponent<Inventory>();
        SetRef(inventory, "dropPoint", hand);

        PlayerInteractor interactor = player.AddComponent<PlayerInteractor>();
        SetRef(interactor, "cameraTransform", camGo.transform);

        PlayerItemUser user = player.AddComponent<PlayerItemUser>();
        var so = new SerializedObject(user);
        so.FindProperty("throwPoint").objectReferenceValue = hand;
        so.FindProperty("flashlight").objectReferenceValue = flashlight;
        so.FindProperty("player").objectReferenceValue = controller;
        so.ApplyModifiedPropertiesWithoutUndo();

        return player;
    }

    private static void BuildMonster(Transform patrolRoot, Transform playerCamera)
    {
        var fbx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Monster/Monster.fbx");
        var controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/Monster/MonsterAnimator.controller");
        if (fbx != null && controller != null)
        {
            BuildBlenderMonster(fbx, controller, patrolRoot);
            return;
        }

        GameObject monster = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        monster.name = "Monster";
        monster.transform.position = new Vector3(12f, 1f, -7f);
        monster.GetComponent<Renderer>().sharedMaterial = matMonster;

        GameObject head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        head.name = "Head";
        head.transform.SetParent(monster.transform, false);
        head.transform.localPosition = new Vector3(0f, 1.05f, 0f);
        head.transform.localScale = new Vector3(0.45f, 0.55f, 0.45f);
        head.GetComponent<Renderer>().sharedMaterial = matMonsterHead;
        Object.DestroyImmediate(head.GetComponent<Collider>());

        foreach (float side in new[] { -1f, 1f })
        {
            GameObject eye = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            eye.name = "Oeil";
            eye.transform.SetParent(head.transform, false);
            eye.transform.localPosition = new Vector3(0.2f * side, 0.1f, 0.47f);
            eye.transform.localScale = Vector3.one * 0.2f;
            eye.GetComponent<Renderer>().sharedMaterial = matEyes;
            Object.DestroyImmediate(eye.GetComponent<Collider>());
        }

        NavMeshAgent agent = monster.AddComponent<NavMeshAgent>();
        agent.baseOffset = 1f;
        agent.radius = 0.4f;
        agent.height = 2f;
        agent.angularSpeed = 360f;
        agent.acceleration = 12f;
        agent.stoppingDistance = 0.3f;

        Monster ai = monster.AddComponent<Monster>();
        var so = new SerializedObject(ai);
        so.FindProperty("eyes").objectReferenceValue = head.transform;
        var points = new List<Object>();
        foreach (Transform t in patrolRoot) points.Add(t);
        SetRefArray(so, "patrolPoints", points.ToArray());
        so.ApplyModifiedPropertiesWithoutUndo();

        MonsterHeadLook look = monster.AddComponent<MonsterHeadLook>();
        var lookSo = new SerializedObject(look);
        lookSo.FindProperty("head").objectReferenceValue = head.transform;
        lookSo.FindProperty("target").objectReferenceValue = playerCamera;
        lookSo.ApplyModifiedPropertiesWithoutUndo();

        monster.AddComponent<MonsterAudio>();
    }

    // Monstre fait sous Blender (Assets/Monster). Origine aux pieds, animations "sur place".
    private static void BuildBlenderMonster(GameObject fbx, RuntimeAnimatorController controller, Transform patrolRoot)
    {
        GameObject monster = new GameObject("Monster");
        monster.transform.position = new Vector3(12f, 0f, -7f);

        GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
        model.name = "Model";
        model.transform.SetParent(monster.transform, false);

        Animator anim = model.GetComponent<Animator>();
        if (anim == null) anim = model.AddComponent<Animator>();
        anim.runtimeAnimatorController = controller;
        anim.applyRootMotion = false;

        Transform head = null;
        foreach (Transform t in model.GetComponentsInChildren<Transform>())
            if (t.name == "Head") { head = t; break; }

        NavMeshAgent agent = monster.AddComponent<NavMeshAgent>();
        agent.baseOffset = 0f;
        agent.radius = 0.5f;
        agent.height = 1.8f;
        agent.angularSpeed = 360f;
        agent.acceleration = 12f;
        agent.stoppingDistance = 0.3f;

        Monster ai = monster.AddComponent<Monster>();
        var so = new SerializedObject(ai);
        so.FindProperty("eyes").objectReferenceValue = head != null ? head : monster.transform;
        so.FindProperty("animator").objectReferenceValue = anim;
        var points = new List<Object>();
        foreach (Transform t in patrolRoot) points.Add(t);
        SetRefArray(so, "patrolPoints", points.ToArray());
        so.ApplyModifiedPropertiesWithoutUndo();

        monster.AddComponent<MonsterAudio>();
        monster.AddComponent<MonsterSurfaceCrawler>();
        monster.AddComponent<MonsterDash>();
    }

    private static void BuildManagers(GameObject player, Transform playerCamera, List<Transform> spawnPoints, Items items)
    {
        GameManager gm = new GameObject("GameManager").AddComponent<GameManager>();
        var gmSo = new SerializedObject(gm);
        gmSo.FindProperty("player").objectReferenceValue = player.GetComponent<PlayerController>();
        gmSo.FindProperty("playerCamera").objectReferenceValue = playerCamera;
        gmSo.ApplyModifiedPropertiesWithoutUndo();

        ItemSpawner spawner = new GameObject("ItemSpawner").AddComponent<ItemSpawner>();
        var so = new SerializedObject(spawner);
        SetRefArray(so, "spawnPoints", spawnPoints.ToArray());
        SerializedProperty entries = so.FindProperty("entries");
        (ItemData item, int count, float chest)[] list =
        {
            (items.Croix, 4, 0.4f),
            (items.CroixFausse, 2, 0.5f),
            (items.Pile, 3, 0.3f),
            (items.Bouteille, 2, 0f),
            (items.Sel, 1, 0.5f),
            (items.Adrenaline, 1, 0.3f),
        };
        entries.arraySize = list.Length;
        for (int i = 0; i < list.Length; i++)
        {
            SerializedProperty e = entries.GetArrayElementAtIndex(i);
            e.FindPropertyRelative("item").objectReferenceValue = list[i].item;
            e.FindPropertyRelative("count").intValue = list[i].count;
            e.FindPropertyRelative("chestChance").floatValue = list[i].chest;
        }
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // ------------------------------------------------------------------ Interface

    private static void BuildHud(GameObject player, Flashlight flashlight)
    {
        var canvasGo = new GameObject("HUD");
        Canvas canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasGo.AddComponent<GraphicRaycaster>();
        Transform c = canvasGo.transform;

        Img(c, "Viseur", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(6f, 6f), new Color(1f, 1f, 1f, 0.6f));

        TextMeshProUGUI prompt = Txt(c, "PromptText", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 1f), new Vector2(0f, -40f),
            new Vector2(1000f, 50f), 28f, TextAlignmentOptions.Center, Color.white);
        TextMeshProUGUI message = Txt(c, "MessageText", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -60f),
            new Vector2(1400f, 60f), 32f, TextAlignmentOptions.Center, new Color(1f, 0.85f, 0.8f));
        TextMeshProUGUI objective = Txt(c, "ObjectiveText", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -30f),
            new Vector2(500f, 50f), 30f, TextAlignmentOptions.Left, new Color(0.9f, 0.2f, 0.2f));
        Txt(c, "Controles", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-30f, -30f), new Vector2(560f, 300f), 18f,
            TextAlignmentOptions.TopRight, new Color(1f, 1f, 1f, 0.45f),
            "ZQSD : bouger\nMaj : courir (bruyant)\nEspace : sauter\nCtrl ou C : s'accroupir (silencieux)\nF : lampe\n" +
            "E : interagir (maintenir pour les coffres)\n1-4 ou molette : choisir un objet\n" +
            "Clic gauche : utiliser\nG : lâcher\nÉchap : libérer la souris");

        Img(c, "FondBatterie", new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(30f, 30f), new Vector2(220f, 14f), new Color(0f, 0f, 0f, 0.6f));
        Image battery = Img(c, "BatteryBar", new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(30f, 30f), new Vector2(220f, 14f), new Color(1f, 0.85f, 0.2f, 0.9f));
        Txt(c, "LabelLampe", new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(30f, 46f), new Vector2(220f, 26f), 18f,
            TextAlignmentOptions.Left, new Color(1f, 1f, 1f, 0.6f), "Lampe");
        Image stamina = Img(c, "StaminaBar", new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(30f, 76f), new Vector2(220f, 8f), new Color(1f, 1f, 1f, 0.8f));

        // Inventaire
        var invGo = new GameObject("Inventaire", typeof(RectTransform));
        invGo.transform.SetParent(c, false);
        var invRt = (RectTransform)invGo.transform;
        invRt.anchorMin = invRt.anchorMax = new Vector2(0.5f, 0f);
        invRt.pivot = new Vector2(0.5f, 0f);
        invRt.anchoredPosition = new Vector2(0f, 30f);
        invRt.sizeDelta = new Vector2(380f, 90f);
        HorizontalLayoutGroup layout = invGo.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = 10f;
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = false;
        layout.childControlHeight = false;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;

        var frames = new Object[4];
        var icons = new Object[4];
        for (int i = 0; i < 4; i++)
        {
            Image frame = Img(invGo.transform, "Case" + (i + 1), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero,
                new Vector2(80f, 80f), new Color(1f, 1f, 1f, 0.2f));
            Image icon = Img(frame.transform, "Icone", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero,
                new Vector2(60f, 60f), Color.white);
            icon.preserveAspect = true;
            icon.enabled = false;
            Txt(frame.transform, "Numero", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(4f, -2f), new Vector2(30f, 24f), 16f,
                TextAlignmentOptions.TopLeft, new Color(1f, 1f, 1f, 0.7f), (i + 1).ToString());
            frames[i] = frame;
            icons[i] = icon;
        }
        TextMeshProUGUI selectedName = Txt(c, "NomObjet", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 130f),
            new Vector2(600f, 40f), 24f, TextAlignmentOptions.Center, Color.white);

        InventoryUI inventoryUi = invGo.AddComponent<InventoryUI>();
        var invSo = new SerializedObject(inventoryUi);
        invSo.FindProperty("inventory").objectReferenceValue = player.GetComponent<Inventory>();
        SetRefArray(invSo, "slotFrames", frames);
        SetRefArray(invSo, "slotIcons", icons);
        invSo.FindProperty("selectedNameText").objectReferenceValue = selectedName;
        invSo.ApplyModifiedPropertiesWithoutUndo();

        HUD hud = canvasGo.AddComponent<HUD>();
        var so = new SerializedObject(hud);
        so.FindProperty("promptText").objectReferenceValue = prompt;
        so.FindProperty("messageText").objectReferenceValue = message;
        so.FindProperty("objectiveText").objectReferenceValue = objective;
        so.FindProperty("batteryBar").objectReferenceValue = battery.rectTransform;
        so.FindProperty("staminaBar").objectReferenceValue = stamina.rectTransform;
        so.FindProperty("flashlight").objectReferenceValue = flashlight;
        so.FindProperty("player").objectReferenceValue = player.GetComponent<PlayerController>();
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static TextMeshProUGUI Txt(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size,
                                       float fontSize, TextAlignmentOptions align, Color color, string text = "")
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
        t.text = text;
        t.fontSize = fontSize;
        t.alignment = align;
        t.color = color;
        t.raycastTarget = false;
        Place((RectTransform)go.transform, anchor, pivot, pos, size);
        return t;
    }

    private static Image Img(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        Image img = go.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        Place((RectTransform)go.transform, anchor, pivot, pos, size);
        return img;
    }

    private static void Place(RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    // ------------------------------------------------------------------ Utilitaires

    private static GameObject Box(string name, Transform parent, Vector3 pos, Vector3 scale, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        if (parent != null) go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        return go;
    }

    private static Transform Point(Transform parent, string name, Vector3 position)
    {
        var go = new GameObject(name);
        if (parent != null) go.transform.SetParent(parent, false);
        go.transform.position = position;
        return go.transform;
    }

    private static Material Mat(string name, Color color, Color? emission = null)
    {
        string path = $"{ContentDir}/Materials/{name}.mat";
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");

        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.shader = shader;
        mat.color = color;
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.15f);
        if (emission.HasValue)
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emission.Value);
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        }
        EditorUtility.SetDirty(mat);
        return mat;
    }

    /// <summary>Matière qui brille toute seule (non éclairée) : yeux, ampoules.</summary>
    private static Material GlowMat(string name, Color color)
    {
        string path = $"{ContentDir}/Materials/{name}.mat";
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Unlit/Color");

        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.shader = shader;
        mat.color = color;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static void SetRef(Object target, string field, Object value)
    {
        var so = new SerializedObject(target);
        so.FindProperty(field).objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetRefArray(SerializedObject so, string field, params Object[] values)
    {
        SerializedProperty prop = so.FindProperty(field);
        prop.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++) prop.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }

    private static void AddSceneToBuild()
    {
        // Le menu en premier : c'est lui qui s'ouvre au lancement du jeu.
        var scenes = new List<EditorBuildSettingsScene>
        {
            new EditorBuildSettingsScene(MenuScenePath, true),
            new EditorBuildSettingsScene(ScenePath, true),
        };
        foreach (EditorBuildSettingsScene s in EditorBuildSettings.scenes)
            if (s.path != ScenePath && s.path != MenuScenePath) scenes.Add(s);
        EditorBuildSettings.scenes = scenes.ToArray();
    }

    // ------------------------------------------------------------------ Menu de démarrage

    private static void BuildMenuScene()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        RenderSettings.skybox = null;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.015f, 0.015f, 0.02f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = new Color(0.005f, 0.005f, 0.008f);
        RenderSettings.fogDensity = 0.08f;

        BuildMenuDecor();

        // Caméra
        var camGo = new GameObject("MenuCamera");
        camGo.tag = "MainCamera";
        camGo.transform.position = new Vector3(0f, 1.5f, 0f);
        camGo.transform.LookAt(new Vector3(0.2f, 1.1f, 5f));
        Camera cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;
        cam.fieldOfView = 60f;
        cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;
        camGo.AddComponent<AudioListener>();

        var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ContentDir + "/PostProcess.asset");
        if (profile != null)
        {
            Volume volume = new GameObject("PostProcess").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = profile;
        }

        new GameObject("Audio").AddComponent<SoundManager>();

        var eventSystem = new GameObject("EventSystem", typeof(EventSystem));
        eventSystem.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();

        BuildMenuUi();

        EditorSceneManager.SaveScene(scene, MenuScenePath);
    }

    private static void BuildMenuDecor()
    {
        Box("Sol", null, new Vector3(0f, -0.1f, 5f), new Vector3(20f, 0.2f, 20f), matFloor);
        Box("MurFond", null, new Vector3(0f, 1.5f, 11f), new Vector3(20f, 3f, 0.3f), matWall);

        GameObject altar = Box("Autel", null, new Vector3(1.3f, 0.45f, 4.2f), new Vector3(1.6f, 0.9f, 0.8f), matAltar);
        altar.transform.rotation = Quaternion.Euler(0f, -20f, 0f);
        Material cross = Mat("Item_Croix", new Color(0.75f, 0.55f, 0.15f), new Color(0.35f, 0.22f, 0.02f));
        Box("Croix", altar.transform, new Vector3(0f, 0.75f, 0f), new Vector3(0.04f, 0.6f, 0.08f), cross);
        Box("CroixBras", altar.transform, new Vector3(0f, 0.85f, 0f), new Vector3(0.2f, 0.08f, 0.08f), cross);

        var candle = new GameObject("LumiereAutel");
        candle.transform.position = new Vector3(1.1f, 1.7f, 3.7f);
        Light light = candle.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = new Color(1f, 0.25f, 0.12f);
        light.intensity = 3f;
        light.range = 5f;
        light.shadows = LightShadows.Soft;
        candle.AddComponent<LightFlicker>();

        // Une silhouette au fond, à peine visible : seulement ses yeux.
        var shadow = new GameObject("Silhouette").transform;
        shadow.position = new Vector3(3.4f, 0f, 7.5f);
        Material menuEyes = matEyes;

        // Lumière froide derrière elle : on devine juste sa forme.
        var rim = new GameObject("LumiereSilhouette");
        rim.transform.position = new Vector3(3.4f, 2.6f, 9.1f);
        Light rimLight = rim.AddComponent<Light>();
        rimLight.type = LightType.Point;
        rimLight.color = new Color(0.45f, 0.55f, 0.8f);
        rimLight.intensity = 2f;
        rimLight.range = 3.5f;
        rimLight.shadows = LightShadows.None;
        rim.AddComponent<LightFlicker>();
        shadow.rotation = Quaternion.Euler(0f, 205f, 0f);
        GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        body.transform.SetParent(shadow, false);
        body.transform.localPosition = new Vector3(0f, 1f, 0f);
        body.GetComponent<Renderer>().sharedMaterial = matMonster;
        GameObject head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        head.transform.SetParent(shadow, false);
        head.transform.localPosition = new Vector3(0f, 2.05f, 0f);
        head.transform.localScale = new Vector3(0.45f, 0.55f, 0.45f);
        head.GetComponent<Renderer>().sharedMaterial = matMonster;
        foreach (float side in new[] { -1f, 1f })
        {
            GameObject eye = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            eye.transform.SetParent(head.transform, false);
            eye.transform.localPosition = new Vector3(0.2f * side, 0.1f, 0.47f);
            eye.transform.localScale = Vector3.one * 0.2f;
            eye.GetComponent<Renderer>().sharedMaterial = menuEyes;
        }
    }

    private static readonly Color MenuText = new Color(0.86f, 0.82f, 0.78f);
    private static readonly Color MenuRed = new Color(0.72f, 0.05f, 0.04f);

    private static void BuildMenuUi()
    {
        var canvasGo = new GameObject("MenuUI");
        Canvas canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasGo.AddComponent<GraphicRaycaster>();
        Transform c = canvasGo.transform;

        // Assombrit la gauche pour que le texte se lise bien.
        Image shade = Img(c, "Ombre", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(1100f, 1080f),
            new Color(0f, 0f, 0f, 0.55f));
        RectTransform shadeRt = (RectTransform)shade.transform;
        shadeRt.anchorMin = new Vector2(0f, 0f);
        shadeRt.anchorMax = new Vector2(0f, 1f);
        shadeRt.sizeDelta = new Vector2(1100f, 0f);

        TextMeshProUGUI title = Txt(c, "Titre", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(140f, 250f),
            new Vector2(1200f, 170f), 140f, TextAlignmentOptions.Left, MenuRed, "LE RITUEL");
        title.fontStyle = FontStyles.Bold;
        title.characterSpacing = 14f;
        Txt(c, "SousTitre", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(146f, 140f), new Vector2(1200f, 50f), 30f,
            TextAlignmentOptions.Left, new Color(0.6f, 0.58f, 0.55f), "Trouve les reliques. Accomplis le rituel. Ne fais pas de bruit.");

        // Panneau principal
        var main = new GameObject("PanneauPrincipal", typeof(RectTransform));
        main.transform.SetParent(c, false);
        Place((RectTransform)main.transform, new Vector2(0f, 0.5f), new Vector2(0f, 1f), new Vector2(120f, 60f), new Vector2(500f, 300f));
        VerticalLayoutGroup layout = main.AddComponent<VerticalLayoutGroup>();
        layout.spacing = 16f;
        layout.childAlignment = TextAnchor.UpperLeft;
        layout.childControlWidth = layout.childControlHeight = false;
        layout.childForceExpandWidth = layout.childForceExpandHeight = false;
        Button play = MenuButton(main.transform, "Jouer");
        Button options = MenuButton(main.transform, "Options");
        Button quit = MenuButton(main.transform, "Quitter");

        // Panneau des options
        var opt = new GameObject("PanneauOptions", typeof(RectTransform));
        opt.transform.SetParent(c, false);
        Place((RectTransform)opt.transform, new Vector2(0f, 0.5f), new Vector2(0f, 1f), new Vector2(140f, 90f), new Vector2(950f, 560f));
        Transform o = opt.transform;
        Vector2 topLeft = new Vector2(0f, 1f);
        Txt(o, "TitreOptions", topLeft, topLeft, Vector2.zero, new Vector2(600f, 70f), 56f, TextAlignmentOptions.Left, MenuText, "Options");

        Txt(o, "LabelVolume", topLeft, topLeft, new Vector2(0f, -100f), new Vector2(260f, 40f), 32f, TextAlignmentOptions.Left, MenuText, "Volume");
        Slider volume = MenuSlider(o, "Volume", new Vector2(270f, -108f), 0f, 1f);
        TextMeshProUGUI volumeValue = Txt(o, "ValeurVolume", topLeft, topLeft, new Vector2(700f, -100f), new Vector2(150f, 40f), 30f,
            TextAlignmentOptions.Left, MenuText);

        Txt(o, "LabelSensi", topLeft, topLeft, new Vector2(0f, -170f), new Vector2(260f, 40f), 32f, TextAlignmentOptions.Left, MenuText, "Souris");
        Slider sensi = MenuSlider(o, "Sensibilite", new Vector2(270f, -178f), 0.2f, 3f);
        TextMeshProUGUI sensiValue = Txt(o, "ValeurSensi", topLeft, topLeft, new Vector2(700f, -170f), new Vector2(150f, 40f), 30f,
            TextAlignmentOptions.Left, MenuText);

        Txt(o, "Commandes", topLeft, topLeft, new Vector2(0f, -250f), new Vector2(900f, 230f), 24f, TextAlignmentOptions.TopLeft,
            new Color(0.6f, 0.58f, 0.55f),
            "ZQSD : bouger    Maj : courir    Espace : sauter    Ctrl / C : s'accroupir\n" +
            "F : lampe    E : interagir (maintenir pour les coffres)\n" +
            "1-4 / molette : choisir un objet    Clic gauche : utiliser    G : lâcher\n" +
            "Échap : libérer la souris");

        var backHolder = new GameObject("Retour", typeof(RectTransform));
        backHolder.transform.SetParent(o, false);
        Place((RectTransform)backHolder.transform, topLeft, topLeft, new Vector2(-20f, -470f), new Vector2(420f, 72f));
        Button back = MenuButton(backHolder.transform, "Retour");
        Place((RectTransform)back.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(420f, 72f));

        // Fondu noir (au-dessus de tout)
        Image fade = Img(c, "Fondu", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, Color.black);
        RectTransform fadeRt = (RectTransform)fade.transform;
        fadeRt.anchorMin = Vector2.zero;
        fadeRt.anchorMax = Vector2.one;
        fadeRt.sizeDelta = Vector2.zero;

        MainMenu menu = canvasGo.AddComponent<MainMenu>();
        var so = new SerializedObject(menu);
        so.FindProperty("mainPanel").objectReferenceValue = main;
        so.FindProperty("optionsPanel").objectReferenceValue = opt;
        so.FindProperty("playButton").objectReferenceValue = play;
        so.FindProperty("optionsButton").objectReferenceValue = options;
        so.FindProperty("quitButton").objectReferenceValue = quit;
        so.FindProperty("backButton").objectReferenceValue = back;
        so.FindProperty("volumeSlider").objectReferenceValue = volume;
        so.FindProperty("volumeValue").objectReferenceValue = volumeValue;
        so.FindProperty("sensitivitySlider").objectReferenceValue = sensi;
        so.FindProperty("sensitivityValue").objectReferenceValue = sensiValue;
        so.FindProperty("title").objectReferenceValue = title;
        so.FindProperty("fade").objectReferenceValue = fade;
        so.FindProperty("gameSceneName").stringValue = Path.GetFileNameWithoutExtension(ScenePath);
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static Button MenuButton(Transform parent, string label)
    {
        var go = new GameObject("Bouton" + label, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        ((RectTransform)go.transform).sizeDelta = new Vector2(420f, 72f);
        Image bg = go.AddComponent<Image>();
        bg.color = Color.white;

        Button button = go.AddComponent<Button>();
        button.targetGraphic = bg;
        ColorBlock colors = button.colors;
        colors.normalColor = new Color(1f, 1f, 1f, 0f);
        colors.highlightedColor = new Color(0.55f, 0.04f, 0.03f, 0.6f);
        colors.pressedColor = new Color(0.35f, 0f, 0f, 0.85f);
        colors.selectedColor = new Color(0.55f, 0.04f, 0.03f, 0.35f);
        colors.disabledColor = new Color(1f, 1f, 1f, 0f);
        colors.fadeDuration = 0.08f;
        button.colors = colors;
        go.AddComponent<UiSound>();

        TextMeshProUGUI text = Txt(go.transform, "Texte", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(26f, 0f),
            new Vector2(380f, 72f), 40f, TextAlignmentOptions.Left, MenuText, label);
        text.characterSpacing = 4f;
        return button;
    }

    private static Slider MenuSlider(Transform parent, string name, Vector2 pos, float min, float max)
    {
        GameObject go = DefaultControls.CreateSlider(new DefaultControls.Resources());
        go.name = name;
        go.transform.SetParent(parent, false);
        Place((RectTransform)go.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), pos, new Vector2(400f, 24f));

        Slider slider = go.GetComponent<Slider>();
        slider.minValue = min;
        slider.maxValue = max;

        go.transform.Find("Background").GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.15f);
        go.transform.Find("Fill Area/Fill").GetComponent<Image>().color = MenuRed;
        Image handle = go.transform.Find("Handle Slide Area/Handle").GetComponent<Image>();
        handle.color = MenuText;
        ((RectTransform)handle.transform).sizeDelta = new Vector2(18f, 0f);

        UiSound sound = go.AddComponent<UiSound>();
        var so = new SerializedObject(sound);
        so.FindProperty("playClick").boolValue = false;
        so.ApplyModifiedPropertiesWithoutUndo();
        return slider;
    }
}
