using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Import des props modélisés dans Blender (Blender/props/scripts/export_unity.py).
// Chaque dossier Assets/Props/<Catégorie>/<Nom>/ contient <Nom>.fbx et ses textures cuites :
//   <Nom>_BaseMap.png, <Nom>_MetallicSmooth.png (R = métal, A = lissé), <Nom>_Normal.png, <Nom>_Emission.png (optionnel).
// Ce script règle les textures, crée un matériau URP Lit par prop, le branche sur le FBX
// (remap du matériau "MA_<Nom>"), branche le verre sur un matériau transparent commun et génère les colliders.
public static class PropsImporter
{
    const string Root = "Assets/Props";
    const string SharedFolder = "Assets/Props/_Commun";

    [MenuItem("Horreur/Props/Importer les props (URP)")]
    public static void ImportAll()
    {
        if (!AssetDatabase.IsValidFolder(Root)) { Debug.LogWarning("Aucun dossier Assets/Props."); return; }
        if (!AssetDatabase.IsValidFolder(SharedFolder)) AssetDatabase.CreateFolder(Root, "_Commun");
        var glass = GlassMaterial();
        int n = 0;
        foreach (var fbxGuid in AssetDatabase.FindAssets("t:Model", new[] { Root }))
        {
            string fbx = AssetDatabase.GUIDToAssetPath(fbxGuid);
            if (!fbx.EndsWith(".fbx")) continue;
            string dir = Path.GetDirectoryName(fbx).Replace('\\', '/');
            string name = Path.GetFileNameWithoutExtension(fbx);
            var mat = PropMaterial(dir, name);
            var imp = (ModelImporter)AssetImporter.GetAtPath(fbx);
            imp.globalScale = 1f; imp.useFileScale = true;
            imp.bakeAxisConversion = true;           // axes Blender (Z haut) convertis dans les meshes : rotations à 0 dans Unity
            imp.addCollider = true;                 // MeshCollider sur chaque mesh (cachettes, portes...)
            imp.importAnimation = false; imp.importCameras = false; imp.importLights = false;
            imp.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            imp.SearchAndRemapMaterials(ModelImporterMaterialName.BasedOnMaterialName, ModelImporterMaterialSearch.Local);
            if (mat != null) imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "MA_" + name), mat);
            imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "MA_Verre"), glass);
            imp.SaveAndReimport();
            n++;
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"Props importés : {n}");
    }

    /// <summary>Ligne de commande : Unity.exe -batchmode -projectPath "..." -executeMethod PropsImporter.BatchImport</summary>
    public static void BatchImport()
    {
        int code = 0;
        try
        {
            AssetDatabase.Refresh();
            ImportAll();
            Showroom();
        }
        catch (System.Exception e) { Debug.LogException(e); code = 1; }
        EditorApplication.Exit(code);
    }

    static Material PropMaterial(string dir, string name)
    {
        string basePath = $"{dir}/{name}_BaseMap.png";
        if (!File.Exists(basePath)) return null;
        SetTexture($"{dir}/{name}_BaseMap.png", true, false);
        SetTexture($"{dir}/{name}_MetallicSmooth.png", false, false);
        SetTexture($"{dir}/{name}_Normal.png", false, true);
        bool hasEmit = File.Exists($"{dir}/{name}_Emission.png");
        if (hasEmit) SetTexture($"{dir}/{name}_Emission.png", true, false);

        string matPath = $"{dir}/{name}_URP.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(mat, matPath); }
        mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(basePath));
        mat.SetColor("_BaseColor", Color.white);
        mat.SetTexture("_MetallicGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{dir}/{name}_MetallicSmooth.png"));
        mat.SetFloat("_Smoothness", 1f);
        mat.SetFloat("_SmoothnessTextureChannel", 0f); // lissé dans l'alpha de la carte métal
        mat.EnableKeyword("_METALLICSPECGLOSSMAP");
        mat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{dir}/{name}_Normal.png"));
        mat.SetFloat("_BumpScale", 1f);
        mat.EnableKeyword("_NORMALMAP");
        if (hasEmit)
        {
            mat.SetTexture("_EmissionMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{dir}/{name}_Emission.png"));
            mat.SetColor("_EmissionColor", Color.white * 2f);
            mat.EnableKeyword("_EMISSION");
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static void SetTexture(string path, bool srgb, bool normal)
    {
        var ti = AssetImporter.GetAtPath(path) as TextureImporter;
        if (ti == null) return;
        ti.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
        ti.sRGBTexture = srgb;
        ti.alphaSource = TextureImporterAlphaSource.FromInput;
        ti.alphaIsTransparency = false;
        ti.mipmapEnabled = true;
        ti.textureCompression = TextureImporterCompression.CompressedHQ;
        ti.SaveAndReimport();
    }

    static Material GlassMaterial()
    {
        string p = $"{SharedFolder}/Verre_Sale.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(p);
        if (m != null) return m;
        m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.SetFloat("_Surface", 1f);           // transparent
        m.SetFloat("_Blend", 0f);
        m.SetOverrideTag("RenderType", "Transparent");
        m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.SetColor("_BaseColor", new Color(0.62f, 0.66f, 0.6f, 0.28f));
        m.SetFloat("_Smoothness", 0.75f);
        AssetDatabase.CreateAsset(m, p);
        return m;
    }

    // Prefab d'item (Assets/World/Prefabs/Items) -> modèle Blender (Assets/Props/...)
    static readonly (string prefab, string model)[] ItemModels =
    {
        ("Pile", "Items/Pile/Pile.fbx"),
        ("BoissonEndurance", "Items/Boisson_Endurance/Boisson_Endurance.fbx"),
        ("Allumette", "Items/Boite_Allumettes/Boite_Allumettes.fbx"),
        ("Bougie", "Items/Bougie/Bougie.fbx"),
        ("BougieAllumee", "Items/Bougie_Allumee/Bougie_Allumee.fbx"),
        ("PiegeALoup", "Items/Piege_Loup/Piege_Loup.fbx"),
        ("Mine", "Items/Mine/Mine.fbx"),
        ("Croix", "Items/Croix/Croix.fbx"),
    };

    /// <summary>
    /// Remplace l'apparence des prefabs d'items (placeholders) par les modèles Blender.
    /// Le collider, le Rigidbody et PickupItem du prefab sont gardés ; seul le rendu du placeholder est masqué.
    /// À relancer après "Horreur/Items/Créer les items" (qui régénère les placeholders).
    /// </summary>
    [MenuItem("Horreur/Props/Brancher les modèles sur les items")]
    public static void HookItemModels()
    {
        if (!AssetDatabase.IsValidFolder(Root)) return; // pas encore de modèles : on garde les placeholders
        foreach (var (prefabName, model) in ItemModels)
        {
            string prefabPath = $"Assets/World/Prefabs/Items/{prefabName}.prefab";
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>($"{Root}/{model}");
            if (fbx == null || AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) == null) { Debug.LogWarning($"[Props] {prefabName} : prefab ou modèle absent"); continue; }
            var root = PrefabUtility.LoadPrefabContents(prefabPath);
            var old = root.transform.Find("Modele");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var rootRenderer = root.GetComponent<MeshRenderer>();
            // volume du placeholder mesuré avant de masquer son rendu
            Bounds pb;
            if (rootRenderer != null) { rootRenderer.enabled = true; pb = rootRenderer.bounds; rootRenderer.enabled = false; }
            else pb = new Bounds(root.transform.position, Vector3.zero);
            // échelle réelle malgré l'échelle non uniforme du placeholder : un pivot vide l'annule, et le modèle
            // garde sa propre rotation dessous (posée directement sur la racine tournée du FBX, l'échelle
            // inverse s'appliquait sur les mauvais axes : mine et piège aplatis et étirés sur 2 à 4 m).
            var pivot = new GameObject("Modele").transform;
            pivot.SetParent(root.transform, false);
            var s = root.transform.lossyScale;
            pivot.localScale = new Vector3(1f / s.x, 1f / s.y, 1f / s.z);
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(fbx, pivot);
            foreach (var c in inst.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
            // poser le bas du modèle sur le bas du placeholder
            var rb = GetBounds(inst);
            inst.transform.position += new Vector3(pb.center.x - rb.center.x, pb.min.y - rb.min.y, pb.center.z - rb.center.z);
            // bougie allumée : la sphère-flamme du placeholder est masquée, sa lumière va au sommet du modèle
            var flame = root.transform.Find("Flamme");
            if (flame != null)
            {
                var fr = flame.GetComponent<Renderer>();
                if (fr != null) fr.enabled = false;
                var mb = GetBounds(inst);
                flame.position = new Vector3(mb.center.x, mb.max.y, mb.center.z);
            }
            if (prefabName == "Croix")
            {   // la croix doit briller un peu pour être repérée (consignes)
                foreach (var r in inst.GetComponentsInChildren<Renderer>())
                    foreach (var m in r.sharedMaterials)
                        if (m != null && m.HasProperty("_EmissionColor"))
                        {
                            m.SetTexture("_EmissionMap", m.GetTexture("_BaseMap"));
                            m.SetColor("_EmissionColor", new Color(.6f, .5f, .3f));
                            m.EnableKeyword("_EMISSION");
                            EditorUtility.SetDirty(m);
                        }
            }
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            PrefabUtility.UnloadPrefabContents(root);
        }
        AssetDatabase.SaveAssets();
        Debug.Log("[Props] Modèles branchés sur les prefabs d'items.");
    }

    /// <summary>Scène de contrôle : tous les props alignés par catégorie (Assets/Props/_Commun/Vitrine.unity).</summary>
    [MenuItem("Horreur/Props/Créer la scène vitrine")]
    public static void Showroom()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        var cats = AssetDatabase.GetSubFolders(Root).Where(f => !f.EndsWith("_Commun")).ToArray();
        float z = 0;
        foreach (var cat in cats)
        {
            float x = 0, rowDepth = 1f;
            var parent = new GameObject(Path.GetFileName(cat)).transform;
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { cat }))
            {
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
                if (go == null) continue;
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(go, parent);
                var b = GetBounds(inst);
                inst.transform.position = new Vector3(x + b.extents.x, 0, z);
                x += b.size.x + 0.6f; rowDepth = Mathf.Max(rowDepth, b.size.z);
            }
            z += rowDepth + 1.5f;
        }
        EditorSceneManager.SaveScene(scene, $"{SharedFolder}/Vitrine.unity");
    }

    static Bounds GetBounds(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.one * 0.3f);
        var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds); return b;
    }
}
