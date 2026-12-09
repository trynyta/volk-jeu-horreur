using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

// Planche des personnages jouables : chaque perso (Resources/Personnages) dans plusieurs clips Quaternius, pour vérifier
// le reciblage Humanoid. Batch (SANS -nographics) : -executeMethod AuditPersos.Run → Tests/vues_persos/planche.png
public static class AuditPersos
{
    static readonly string[] Clips = { null, "Idle_Loop", "Idle_FoldArms_Loop", "Walk_Loop", "Sprint_Loop", "Crouch_Idle_Loop", "Idle_Torch_Loop" };
    const int W = 320, H = 420;

    /// <summary>Pose de repos de chaque FBX humanoïde (directions des membres) : une T-pose donne bras ±X, jambes -Y.</summary>
    public static void Poses()
    {
        foreach (var path in new[] { "Assets/Personnages/Fille/Fille.fbx", "Assets/Personnages/Homme/Homme.fbx", "Assets/Personnages/Animations/UAL1_Standard.fbx", "Assets/Personnages/Animations/UAL2_Standard.fbx" })
        {
            var go = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path));
            var a = go.GetComponentInChildren<Animator>();
            string D(HumanBodyBones x, HumanBodyBones y)
            {
                var p = a.GetBoneTransform(x); var q = a.GetBoneTransform(y);
                return p && q ? ((q.position - p.position).normalized).ToString("F2") : "-";
            }
            Debug.Log($"[Pose] {Path.GetFileName(path)} brasG {D(HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm)} avant-brasG {D(HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand)} " +
                      $"brasD {D(HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm)} cuisseG {D(HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg)} " +
                      $"tibiaG {D(HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot)} dos {D(HumanBodyBones.Hips, HumanBodyBones.Head)} pied {D(HumanBodyBones.LeftFoot, HumanBodyBones.LeftToes)}");
            Object.DestroyImmediate(go);
        }
    }

    public static void Run()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var clips = AssetDatabase.FindAssets("t:Model", new[] { "Assets/Personnages/Animations" })
            .SelectMany(g => AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GUIDToAssetPath(g)).OfType<AnimationClip>())
            .Where(c => !c.name.StartsWith("__preview")).ToList();
        foreach (var n in new[] { "Idle_Loop", "Walk_Loop" })
        {
            var k = clips.FirstOrDefault(x => x.name == n);
            if (k == null) continue;
            var bind = AnimationUtility.GetCurveBindings(k);
            foreach (var bd in bind.Where(x => x.propertyName.Contains("Arm Down-Up") || x.propertyName.Contains("Upper Leg Front-Back") || x.propertyName.Contains("Spine Front-Back")))
            {
                var cv = AnimationUtility.GetEditorCurve(k, bd);
                float mn = float.MaxValue, mx = float.MinValue;
                for (float t = 0; t <= k.length; t += k.length / 20f) { float v = cv.Evaluate(t); mn = Mathf.Min(mn, v); mx = Mathf.Max(mx, v); }
                Debug.Log($"[AuditPersos]   {n} {bd.propertyName} : {mn:F2} .. {mx:F2}");
            }
            Debug.Log($"[AuditPersos] clip {n} : humain={k.humanMotion} longueur={k.length:F2} courbes={bind.Length} ex: {string.Join(" | ", bind.Take(6).Select(b => b.path + ":" + b.propertyName))}");
        }
        var lightGo = new GameObject("Lumiere"); var l = lightGo.AddComponent<Light>();
        l.type = LightType.Directional; l.intensity = 1.4f; lightGo.transform.rotation = Quaternion.Euler(30, 150, 0);
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat; RenderSettings.ambientLight = new Color(.45f, .45f, .5f);
        var cam = new GameObject("Cam").AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.25f, .27f, .3f);
        cam.fieldOfView = 30f;
        var rt = new RenderTexture(W, H, 24); cam.targetTexture = rt;
        cam.Render();   // premier rendu URP souvent faux : jeté

        var noms = CharacterAnim.Characters;
        var sheet = new Texture2D(W * Clips.Length, H * noms.Length, TextureFormat.RGB24, false);
        for (int r = 0; r < noms.Length; r++)
        {
            var prefab = Resources.Load<GameObject>("Personnages/" + noms[r]);
            if (prefab == null) { Debug.LogWarning("[AuditPersos] absent : " + noms[r]); continue; }
            var go = (GameObject)Object.Instantiate(prefab);
            var anim = go.GetComponentInChildren<Animator>();
            var av = anim.avatar;
            Debug.Log($"[AuditPersos] {noms[r]} : animator sur {anim.name}, avatar {(av ? av.name : "AUCUN")} humain={(av && av.isHuman)} valide={(av && av.isValid)} " +
                      $"bras G={(av && av.isHuman ? anim.GetBoneTransform(HumanBodyBones.LeftUpperArm)?.name : "-")} hanches={(av && av.isHuman ? anim.GetBoneTransform(HumanBodyBones.Hips)?.name : "-")}");
            for (int c = 0; c < Clips.Length; c++)
            {
                var graph = PlayableGraph.Create();
                if (Clips[c] != null)
                {
                    var clip = clips.FirstOrDefault(k => k.name == Clips[c]);
                    if (clip == null) { Debug.LogWarning("[AuditPersos] clip absent : " + Clips[c]); graph.Destroy(); continue; }
                    // même chemin que le jeu : l'Animator applique le clip Humanoid (muscles) sur l'avatar du perso
                    var output = AnimationPlayableOutput.Create(graph, "o", anim);
                    var play = AnimationClipPlayable.Create(graph, clip);
                    output.SetSourcePlayable(play);
                    play.SetTime(clip.length * .3f);
                    graph.Evaluate();
                }
                Bounds b = new Bounds(go.transform.position + Vector3.up, Vector3.one);
                foreach (var rr in go.GetComponentsInChildren<Renderer>()) b.Encapsulate(rr.bounds);
                cam.transform.position = b.center + new Vector3(1.2f, .3f, 3.2f).normalized * (b.size.y * 2.1f);
                cam.transform.LookAt(b.center);
                cam.Render();
                RenderTexture.active = rt;
                sheet.ReadPixels(new Rect(0, 0, W, H), c * W, (noms.Length - 1 - r) * H);
                graph.Destroy();
            }
            Object.DestroyImmediate(go);
        }
        sheet.Apply();
        RenderTexture.active = null;
        string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "Tests", "vues_persos"));
        Directory.CreateDirectory(dir);
        File.WriteAllBytes(Path.Combine(dir, "planche.png"), sheet.EncodeToPNG());
        Debug.Log("[AuditPersos] colonnes : repos, " + string.Join(", ", Clips.Skip(1)) + " ; " + clips.Count + " clips trouvés");
    }
}
