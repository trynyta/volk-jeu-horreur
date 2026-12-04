using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

// Configure automatiquement l'import de Assets/Monster/Monster.fbx
// et fournit le menu Tools > Monster > Creer l'Animator.
public class MonsterImportSetup : AssetPostprocessor
{
    const string FbxPath = "Assets/Monster/Monster.fbx";
    const string ControllerPath = "Assets/Monster/MonsterAnimator.controller";

    void OnPreprocessModel()
    {
        if (assetPath != FbxPath) return;
        var imp = (ModelImporter)assetImporter;
        imp.animationType = ModelImporterAnimationType.Generic;
        imp.importAnimation = true;
    }

    void OnPreprocessAnimation()
    {
        if (assetPath != FbxPath) return;
        var imp = (ModelImporter)assetImporter;
        var clips = imp.defaultClipAnimations;
        foreach (var c in clips)
        {
            int bar = c.name.LastIndexOf('|');
            if (bar >= 0) c.name = c.name.Substring(bar + 1); // "Monster|Walk" -> "Walk"
            c.loopTime = true;
        }
        imp.clipAnimations = clips;
    }

    // Le FBX embarque le décor de rendu Blender (sol, murs, tache) : il suivait le monstre partout. Retiré à l'import.
    void OnPostprocessModel(GameObject root)
    {
        if (assetPath != FbxPath) return;
        foreach (var r in root.GetComponentsInChildren<Renderer>(true))
        {
            var names = r.sharedMaterials.Select(x => x != null ? x.name : "").ToArray();
            bool decor = r.name.StartsWith("Room_");
            Debug.Log($"[Monstre] {(decor ? "RETIRE" : "garde")} {r.name} : {string.Join(",", names)}");
            if (decor) Object.DestroyImmediate(r.gameObject);
        }
    }

    void OnPreprocessTexture()
    {
        if (!assetPath.StartsWith("Assets/Monster/Textures/")) return;
        var ti = (TextureImporter)assetImporter;
        ti.maxTextureSize = 4096;
        // Textures exportées par Blender/export_monster_unity.py : Monster_<Matériau>_<fichier>
        string file = System.IO.Path.GetFileNameWithoutExtension(assetPath).ToLowerInvariant();
        if (file.Contains("normal") || file.EndsWith("_n") || file.EndsWith(" nor"))
            ti.textureType = TextureImporterType.NormalMap;
        else if (file.Contains("roughness") || file.Contains("metallic") || file.Contains("ambientocclusion")
                 || file.EndsWith("_ao") || file.EndsWith("_r") || file.Contains("smooth"))
            ti.sRGBTexture = false;
    }

    const string MaterialPath = "Assets/Monster/Monster_URP.mat";

    [MenuItem("Tools/Monster/Creer le materiau URP")]
    static void CreateMaterial()
    {
        var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        var mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (mat == null) { mat = new Material(shader); AssetDatabase.CreateAsset(mat, MaterialPath); }
        mat.shader = shader;
        Texture2D T(string n) => AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Monster/Textures/Monster_" + n + ".png");
        var albedo = T("Albedo"); var normal = T("Normal"); var ms = T("MetallicSmoothness");
        if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", albedo);
        if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", albedo);
        mat.SetTexture("_BumpMap", normal); mat.EnableKeyword("_NORMALMAP");
        mat.SetFloat("_BumpScale", 1.6f);
        mat.SetTexture("_MetallicGlossMap", ms); mat.EnableKeyword("_METALLICSPECGLOSSMAP");
        mat.SetFloat("_Metallic", 0f);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 1f);
        if (mat.HasProperty("_GlossMapScale")) mat.SetFloat("_GlossMapScale", 1f);
        // yeux rouges lumineux : carte d'emission cuite dans Blender
        var emission = T("Emission");
        if (emission != null && mat.HasProperty("_EmissionMap"))
        {
            mat.SetTexture("_EmissionMap", emission); mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", Color.white * 2f);
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
        }
        EditorUtility.SetDirty(mat);

        var imp = (ModelImporter)AssetImporter.GetAtPath(FbxPath);
        foreach (var o in AssetDatabase.LoadAllAssetRepresentationsAtPath(FbxPath))
            if (o is Material m) imp.AddRemap(new AssetImporter.SourceAssetIdentifier(m), mat);
        imp.SaveAndReimport();
        AssetDatabase.SaveAssets();
        Debug.Log("Materiau URP du monstre cree et assigne : " + MaterialPath);
    }

    // Le FBX réexporté a un matériau par partie du corps : sans remap ils sont gris.
    // Au chargement, tant qu'il reste des matériaux intégrés au FBX, on crée leur version URP.
    [InitializeOnLoadMethod]
    static void AutoRemap() => EditorApplication.delayCall += () =>
    {
        if (!EditorApplication.isPlayingOrWillChangePlaymode) RemapMaterials();
    };

    [MenuItem("Tools/Monster/Reassigner les materiaux du FBX")]
    public static void RemapMaterials()
    {
        var imp = AssetImporter.GetAtPath(FbxPath) as ModelImporter;
        var embedded = AssetDatabase.LoadAllAssetRepresentationsAtPath(FbxPath).OfType<Material>().ToArray();
        if (imp == null || embedded.Length == 0) return;
        if (!AssetDatabase.IsValidFolder("Assets/Monster/Materials")) AssetDatabase.CreateFolder("Assets/Monster", "Materials");
        var textures = AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Monster/Textures" })
            .Select(AssetDatabase.GUIDToAssetPath).ToArray();
        foreach (var source in embedded)
        {
            string safe = System.Text.RegularExpressions.Regex.Replace(source.name, "[^A-Za-z0-9_\\-]+", "_").Trim('_');
            var own = textures.Where(p => System.IO.Path.GetFileName(p).StartsWith("Monster_" + safe + "_")).ToArray();
            Texture2D Find(params string[] keys) => own.Where(p => keys.Any(k => p.ToLowerInvariant().Contains(k)))
                .Select(AssetDatabase.LoadAssetAtPath<Texture2D>).FirstOrDefault();
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            var albedo = Find("albedo", "basecolor", "diffuse", "_color");
            var normal = Find("normal", "_nor");
            mat.SetTexture("_BaseMap", albedo);
            if (normal != null) { mat.SetTexture("_BumpMap", normal); mat.EnableKeyword("_NORMALMAP"); }
            Color color = Color.white;
            if (albedo == null)
            {
                string n = source.name.ToLowerInvariant();
                color = n.Contains("blood") || n.Contains("throat") ? new Color(.22f, .01f, .01f)
                      : n.Contains("teeth") ? new Color(.7f, .63f, .45f)
                      : n.Contains("gum") ? new Color(.3f, .08f, .08f)
                      : n.Contains("pupil") || n.Contains("socket") || n.Contains("fabric") ? new Color(.02f, .02f, .02f)
                      : new Color(.25f, .23f, .21f);
            }
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", .25f);
            string path = "Assets/Monster/Materials/" + safe + ".mat";
            AssetDatabase.CreateAsset(mat, path);
            imp.AddRemap(new AssetImporter.SourceAssetIdentifier(source), mat);
        }
        imp.SaveAndReimport();
        Debug.Log($"[Monstre] {embedded.Length} materiaux URP crees et assignes.");
    }

    [MenuItem("Tools/Monster/Reimporter le FBX")]
    static void Reimport() => AssetDatabase.ImportAsset(FbxPath, ImportAssetOptions.ForceUpdate);

    [MenuItem("Tools/Monster/Creer l'Animator")]
    static void CreateController()
    {
        AssetDatabase.ImportAsset(FbxPath, ImportAssetOptions.ForceUpdate);
        var anims = AssetDatabase.LoadAllAssetsAtPath(FbxPath).OfType<AnimationClip>()
            .Where(a => !a.name.StartsWith("__preview")).ToDictionary(a => a.name);
        string[] surfaces = { "Floor", "Wall", "Ceiling" };
        var needed = new System.Collections.Generic.List<string> { "Idle" };
        foreach (var m in new[] { "Walk", "Run", "Chase" })
            foreach (var s in surfaces) needed.Add(m + "_" + s);
        var missing = needed.Where(n => !anims.ContainsKey(n)).ToArray();
        if (missing.Length > 0)
        {
            Debug.LogError("Clips manquants dans Monster.fbx : " + string.Join(", ", missing));
            return;
        }

        AssetDatabase.DeleteAsset(ControllerPath);
        var ctrl = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);   // m/s
        ctrl.AddParameter("Surface", AnimatorControllerParameterType.Int);   // 0 sol, 1 mur, 2 plafond
        ctrl.AddParameter("SurfaceSpeed", AnimatorControllerParameterType.Float);
        ctrl.AddParameter("Chasing", AnimatorControllerParameterType.Bool);   // poursuite
        var sm = ctrl.layers[0].stateMachine;

        // Pour chaque surface : un etat de deplacement (arret / marche / course) et un etat de poursuite.
        // Floor : blend tree Idle -> Walk -> Run selon Speed. Wall / Ceiling : Walk -> Run, vitesse d'animation = SurfaceSpeed.
        AnimatorState defaultState = null;
        for (int i = 0; i < surfaces.Length; i++)
        {
            string s = surfaces[i];
            var tree = new BlendTree { name = "Move_" + s, blendParameter = "Speed", useAutomaticThresholds = false };
            AssetDatabase.AddObjectToAsset(tree, ctrl);
            if (i == 0) tree.AddChild(anims["Idle"], 0f);
            tree.AddChild(anims["Walk_" + s], i == 0 ? 1.2f : 0f);
            tree.AddChild(anims["Run_" + s], 3.5f);
            var move = sm.AddState("Move_" + s); move.motion = tree;
            var chase = sm.AddState("Chase_" + s); chase.motion = anims["Chase_" + s];
            if (i > 0) { move.speedParameter = "SurfaceSpeed"; move.speedParameterActive = true; }
            if (i == 0) defaultState = move;

            // Chasing : Move <-> Chase (sur la meme surface)
            var a = move.AddTransition(chase); a.hasExitTime = false; a.duration = 0.15f;
            a.AddCondition(AnimatorConditionMode.If, 0, "Chasing"); a.AddCondition(AnimatorConditionMode.Equals, i, "Surface");
            var b = chase.AddTransition(move); b.hasExitTime = false; b.duration = 0.25f;
            b.AddCondition(AnimatorConditionMode.IfNot, 0, "Chasing"); b.AddCondition(AnimatorConditionMode.Equals, i, "Surface");

            // Changement de surface depuis n'importe quel etat
            var tm = sm.AddAnyStateTransition(move); tm.hasExitTime = false; tm.duration = 0.2f; tm.canTransitionToSelf = false;
            tm.AddCondition(AnimatorConditionMode.Equals, i, "Surface"); tm.AddCondition(AnimatorConditionMode.IfNot, 0, "Chasing");
            var tc = sm.AddAnyStateTransition(chase); tc.hasExitTime = false; tc.duration = 0.2f; tc.canTransitionToSelf = false;
            tc.AddCondition(AnimatorConditionMode.Equals, i, "Surface"); tc.AddCondition(AnimatorConditionMode.If, 0, "Chasing");
        }
        sm.defaultState = defaultState;

        EditorUtility.SetDirty(ctrl);
        AssetDatabase.SaveAssets();
        Selection.activeObject = ctrl;
        Debug.Log("MonsterAnimator cree : " + ControllerPath);
    }
}
