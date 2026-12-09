using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// Personnages jouables (Fille, Homme) : import Humanoid, matériaux URP, contrôleur d'animation, prefabs.
/// Sources : Assets/Personnages/&lt;Nom&gt;/ (FBX + textures cuites par Blender/export_personnages_unity.py)
/// et Assets/Personnages/Animations/UAL1_Standard.fbx, UAL2_Standard.fbx (Quaternius, CC0).
/// Les animations sont transférées par Mecanim (Humanoid) : un seul contrôleur pour les deux personnages.
/// Sortie : Assets/Personnages/Personnage.controller, Assets/Resources/Personnages/&lt;Nom&gt;.prefab.
/// Menu : Horreur/Personnages/Importer. Batch : -executeMethod PersonnagesImport.Batch
/// </summary>
public static class PersonnagesImport
{
    const string Root = "Assets/Personnages";
    const string ControllerPath = Root + "/Personnage.controller";
    const string PrefabDir = "Assets/Resources/Personnages";
    public static readonly string[] Names = { "Fille", "Homme" };

    // Os du modèle → os Humanoid d'Unity (noms de HumanTrait.BoneName)
    static readonly Dictionary<string, string> FilleBones = new Dictionary<string, string>
    {
        { "Hips", "hips" }, { "Spine", "spine" }, { "Chest", "chest" }, { "Neck", "neck" }, { "Head", "head" },
        { "LeftShoulder", "shoulder.l" }, { "LeftUpperArm", "arm.l" }, { "LeftLowerArm", "forearm.l" }, { "LeftHand", "hand.l" },
        { "RightShoulder", "shoulder.r" }, { "RightUpperArm", "arm.r" }, { "RightLowerArm", "forearm.r" }, { "RightHand", "hand.r" },
        { "LeftUpperLeg", "thigh.l" }, { "LeftLowerLeg", "shin.l" }, { "LeftFoot", "foot.l" },
        { "RightUpperLeg", "thigh.r" }, { "RightLowerLeg", "shin.r" }, { "RightFoot", "foot.r" },
    };

    static Dictionary<string, string> HommeBones()
    {
        var d = new Dictionary<string, string>
        {
            { "Hips", "root.x" }, { "Spine", "spine_01.x" }, { "Chest", "spine_02.x" }, { "UpperChest", "spine_03.x" },
            { "Neck", "neck.x" }, { "Head", "head.x" },
        };
        foreach (var (side, s) in new[] { ("Left", "l"), ("Right", "r") })
        {
            d[side + "Shoulder"] = "shoulder." + s;
            d[side + "UpperArm"] = "arm_stretch." + s;
            d[side + "LowerArm"] = "forearm_stretch." + s;
            d[side + "Hand"] = "hand." + s;
            d[side + "UpperLeg"] = "thigh_stretch." + s;
            d[side + "LowerLeg"] = "leg_stretch." + s;
            d[side + "Foot"] = "foot." + s;
            d[side + "Toes"] = "toes_01." + s;
            Finger(d, side, "Thumb", "thumb1", "c_thumb2", "c_thumb3", s);
            Finger(d, side, "Index", "index1", "c_index2", "c_index3", s);
            Finger(d, side, "Middle", "middle1", "c_middle2", "c_middle3", s);
            Finger(d, side, "Ring", "ring1", "c_ring2", "c_ring3", s);
            Finger(d, side, "Little", "pinky1", "c_pinky2", "c_pinky3", s);
        }
        return d;
    }

    static Dictionary<string, string> QuaterniusBones()
    {
        var d = new Dictionary<string, string>
        {
            { "Hips", "pelvis" }, { "Spine", "spine_01" }, { "Chest", "spine_02" }, { "UpperChest", "spine_03" },
            { "Neck", "neck_01" }, { "Head", "Head" },
        };
        foreach (var (side, s) in new[] { ("Left", "l"), ("Right", "r") })
        {
            d[side + "Shoulder"] = "clavicle_" + s;
            d[side + "UpperArm"] = "upperarm_" + s;
            d[side + "LowerArm"] = "lowerarm_" + s;
            d[side + "Hand"] = "hand_" + s;
            d[side + "UpperLeg"] = "thigh_" + s;
            d[side + "LowerLeg"] = "calf_" + s;
            d[side + "Foot"] = "foot_" + s;
            d[side + "Toes"] = "ball_" + s;
            foreach (var (h, q) in new[] { ("Thumb", "thumb"), ("Index", "index"), ("Middle", "middle"), ("Ring", "ring"), ("Little", "pinky") })
                Finger(d, side, h, $"{q}_01_", $"{q}_02_", $"{q}_03_", s, true);
        }
        return d;
    }

    static void Finger(Dictionary<string, string> d, string side, string finger, string a, string b, string c, string s, bool underscore = false)
    {
        string suf = underscore ? s : "." + s;
        d[$"{side} {finger} Proximal"] = a + suf;
        d[$"{side} {finger} Intermediate"] = b + suf;
        d[$"{side} {finger} Distal"] = c + suf;
    }

    [MenuItem("Horreur/Personnages/Importer")]
    public static void Run()
    {
        AssetDatabase.Refresh();
        SetupHumanoid($"{Root}/Fille/Fille.fbx", FilleBones, false);
        SetupHumanoid($"{Root}/Homme/Homme.fbx", HommeBones(), false);
        SetupHumanoid($"{Root}/Animations/UAL1_Standard.fbx", QuaterniusBones(), true);
        SetupHumanoid($"{Root}/Animations/UAL2_Standard.fbx", QuaterniusBones(), true);
        foreach (string n in Names) SetupMaterials(n);
        var ctrl = BuildController();
        Directory.CreateDirectory(PrefabDir);
        foreach (string n in Names) BuildPrefab(n, ctrl);
        AssetDatabase.SaveAssets();
        Debug.Log("[Personnages] import terminé");
    }

    public static void Batch()
    {
        try { Run(); EditorApplication.Exit(0); }
        catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
    }

    // ------------------------------------------------------------------ Humanoid

    static void SetupHumanoid(string path, Dictionary<string, string> map, bool animations)
    {
        var mi = (ModelImporter)AssetImporter.GetAtPath(path);
        if (mi == null) { Debug.LogError("[Personnages] introuvable : " + path); return; }

        // 1er passage en Generic pour lire la hiérarchie (le squelette de l'avatar doit la contenir en entier)
        if (mi.animationType != ModelImporterAnimationType.Generic && mi.animationType != ModelImporterAnimationType.Human)
        {
            mi.animationType = ModelImporterAnimationType.Generic;
            mi.SaveAndReimport();
        }
        var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        var all = go.GetComponentsInChildren<Transform>(true);
        var names = new HashSet<string>(all.Select(t => t.name));

        var human = new List<HumanBone>();
        foreach (var kv in map)
        {
            if (!names.Contains(kv.Value)) { Debug.LogWarning($"[Personnages] {Path.GetFileName(path)} : os absent {kv.Value} ({kv.Key})"); continue; }
            var hb = new HumanBone { humanName = kv.Key, boneName = kv.Value };
            hb.limit.useDefaultValues = true;
            human.Add(hb);
        }
        var skeleton = all.Select(t => new SkeletonBone
        {
            name = t.name, position = t.localPosition, rotation = t.localRotation, scale = t.localScale
        }).ToArray();
        // La pose de référence Humanoid doit regarder +Z. Squelette tourné vers -Z (bras gauche côté +X, cas des
        // animations Quaternius) : sans ce demi-tour, les muscles s'inversent (bras levés au repos, jambes tordues).
        var lArm = all.FirstOrDefault(t => map.TryGetValue("LeftUpperArm", out var b) && t.name == b);
        var rArm = all.FirstOrDefault(t => map.TryGetValue("RightUpperArm", out var b) && t.name == b);
        bool turned = lArm != null && rArm != null && lArm.position.x > rArm.position.x;
        if (turned)
        {
            skeleton[0].rotation = Quaternion.Euler(0f, 180f, 0f) * skeleton[0].rotation;
            Debug.Log($"[Personnages] {Path.GetFileName(path)} : squelette tourné vers -Z, référence remise face à +Z");
        }

        var hd = mi.humanDescription;
        hd.human = human.ToArray();
        hd.skeleton = skeleton;
        hd.upperArmTwist = hd.lowerArmTwist = .5f;
        hd.upperLegTwist = hd.lowerLegTwist = .5f;
        hd.armStretch = hd.legStretch = .05f;
        hd.feetSpacing = 0f;
        hd.hasTranslationDoF = false;
        mi.animationType = ModelImporterAnimationType.Human;
        mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        mi.humanDescription = hd;

        if (animations)
        {
            mi.importAnimation = true;
            var clips = mi.defaultClipAnimations;
            foreach (var c in clips)
            {
                string n = ClipName(c.name);
                c.name = n;
                c.loopTime = n.EndsWith("_Loop") || n == "Fixing_Kneeling";
                // pas de déplacement par l'animation : c'est le contrôleur du joueur qui déplace
                c.lockRootRotation = c.lockRootHeightY = c.lockRootPositionXZ = true;
                c.keepOriginalOrientation = c.keepOriginalPositionY = c.keepOriginalPositionXZ = true;
                c.rotationOffset = turned ? 180f : 0f;   // racine des clips encore tournée vers -Z
                c.heightFromFeet = false;
            }
            mi.clipAnimations = clips;
        }
        else
        {
            mi.importAnimation = false;
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
        }
        mi.SaveAndReimport();

        var avatar = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Avatar>().FirstOrDefault();
        Debug.Log($"[Personnages] {Path.GetFileName(path)} : avatar {(avatar != null && avatar.isValid && avatar.isHuman ? "Humanoid valide" : "INVALIDE")}, {human.Count} os");
    }

    static string ClipName(string raw) => raw.Contains("|") ? raw.Substring(raw.LastIndexOf('|') + 1) : raw;

    // ------------------------------------------------------------------ Matériaux

    static void SetupMaterials(string name)
    {
        string dir = $"{Root}/{name}";
        string list = Path.Combine(dir, name + "_materiaux.txt");
        if (!File.Exists(list)) return;
        var mi = (ModelImporter)AssetImporter.GetAtPath($"{dir}/{name}.fbx");
        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
        Directory.CreateDirectory(dir + "/Materiaux");
        foreach (string line in File.ReadAllLines(list))
        {
            var p = line.Split(';');
            if (p.Length < 3) continue;
            string matName = p[0], tex = p[1];
            float rough = float.Parse(p[2], System.Globalization.CultureInfo.InvariantCulture);
            string safe = new string(matName.Trim().Select(ch => char.IsLetterOrDigit(ch) ? ch : '_').ToArray());
            string matPath = $"{dir}/Materiaux/{name}_{safe}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null) { mat = new Material(lit); AssetDatabase.CreateAsset(mat, matPath); }
            mat.shader = lit;
            if (tex != "")
            {
                var t = AssetDatabase.LoadAssetAtPath<Texture2D>($"{dir}/{tex}");
                mat.SetTexture("_BaseMap", t);
                mat.SetColor("_BaseColor", Color.white);
            }
            else if (p.Length > 3 && p[3] != "")
            {
                var c = p[3].Split(',').Select(v => float.Parse(v, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
                mat.SetColor("_BaseColor", new Color(c[0], c[1], c[2]));
            }
            mat.SetFloat("_Smoothness", Mathf.Clamp01(1f - rough) * .8f);
            mat.SetFloat("_Metallic", 0f);
            // vêtements fins (Solidify) et mèches : visibles des deux côtés
            mat.SetFloat("_Cull", 0f);
            mat.doubleSidedGI = true;
            EditorUtility.SetDirty(mat);
            mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), matName), mat);
        }
        mi.SaveAndReimport();
    }

    // ------------------------------------------------------------------ Contrôleur

    static AnimationClip Clip(string name)
    {
        foreach (string f in new[] { "UAL1_Standard", "UAL2_Standard" })
        {
            var c = AssetDatabase.LoadAllAssetsAtPath($"{Root}/Animations/{f}.fbx").OfType<AnimationClip>()
                .FirstOrDefault(a => a.name == name && !a.name.StartsWith("__preview"));
            if (c != null) return c;
        }
        Debug.LogWarning("[Personnages] clip absent : " + name);
        return null;
    }

    static AnimatorState State(AnimatorStateMachine sm, string name, Motion m, Vector2 pos)
    {
        var s = sm.AddState(name, pos);
        s.motion = m;
        s.writeDefaultValues = true;
        return s;
    }

    static void Cond(AnimatorStateTransition t, AnimatorConditionMode mode, float v, string p) => t.AddCondition(mode, v, p);

    static AnimatorController BuildController()
    {
        AssetDatabase.DeleteAsset(ControllerPath);
        var ctrl = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        ctrl.AddParameter(CharacterAnim.PSpeed, AnimatorControllerParameterType.Float);
        foreach (string b in new[] { CharacterAnim.PCrouch, CharacterAnim.PDowned, CharacterAnim.PLying, CharacterAnim.PKneel, CharacterAnim.PLobby })
            ctrl.AddParameter(b, AnimatorControllerParameterType.Bool);
        ctrl.AddParameter(CharacterAnim.PHold, AnimatorControllerParameterType.Int);
        foreach (string t in CharacterAnim.OneShots)
            ctrl.AddParameter(t, AnimatorControllerParameterType.Trigger);

        var sm = ctrl.layers[0].stateMachine;

        // Marche / course (vitesses du joueur : accroupi 1,5, marche 2,5, course 5 m/s)
        var loco = new BlendTree { name = "Deplacement", blendParameter = CharacterAnim.PSpeed, useAutomaticThresholds = false };
        AssetDatabase.AddObjectToAsset(loco, ctrl);
        loco.AddChild(Clip("Idle_Loop"), 0f);
        loco.AddChild(Clip("Walk_Loop"), 2.5f);
        loco.AddChild(Clip("Jog_Fwd_Loop"), 5f);
        loco.AddChild(Clip("Sprint_Loop"), 7f);
        var sLoco = State(sm, "Deplacement", loco, new Vector2(300, 0));
        sm.defaultState = sLoco;

        var crouch = new BlendTree { name = "Accroupi", blendParameter = CharacterAnim.PSpeed, useAutomaticThresholds = false };
        AssetDatabase.AddObjectToAsset(crouch, ctrl);
        crouch.AddChild(Clip("Crouch_Idle_Loop"), 0f);
        crouch.AddChild(Clip("Crouch_Fwd_Loop"), 1.5f);
        var sCrouch = State(sm, "Accroupi", crouch, new Vector2(300, 120));

        var sDown = State(sm, "A_terre", Clip("Death01"), new Vector2(650, 0));          // tombe et reste au sol
        var sGetUp = State(sm, "Se_relever", Clip("LayToIdle"), new Vector2(650, 120));
        var sLying = State(sm, "Allonge", Clip("Death01"), new Vector2(650, 240));        // sous un lit
        sLying.cycleOffset = 0f; sLying.speed = 50f;                                         // directement la pose finale
        var sKneel = State(sm, "A_genoux", Clip("Fixing_Kneeling"), new Vector2(650, 360)); // relève le coéquipier
        var sLobby = State(sm, "Salon", Clip("Idle_FoldArms_Loop"), new Vector2(0, 240));

        T(sLoco, sCrouch, .2f).AddCondition(AnimatorConditionMode.If, 0, CharacterAnim.PCrouch);
        T(sCrouch, sLoco, .2f).AddCondition(AnimatorConditionMode.IfNot, 0, CharacterAnim.PCrouch);
        foreach (var from in new[] { sLoco, sCrouch, sKneel, sLobby })
        {
            T(from, sDown, .15f).AddCondition(AnimatorConditionMode.If, 0, CharacterAnim.PDowned);
            T(from, sLying, .3f).AddCondition(AnimatorConditionMode.If, 0, CharacterAnim.PLying);
        }
        foreach (var from in new[] { sLoco, sCrouch })
        {
            T(from, sKneel, .3f).AddCondition(AnimatorConditionMode.If, 0, CharacterAnim.PKneel);
            T(from, sLobby, .4f).AddCondition(AnimatorConditionMode.If, 0, CharacterAnim.PLobby);
        }
        T(sKneel, sLoco, .3f).AddCondition(AnimatorConditionMode.IfNot, 0, CharacterAnim.PKneel);
        T(sLobby, sLoco, .4f).AddCondition(AnimatorConditionMode.IfNot, 0, CharacterAnim.PLobby);
        T(sDown, sGetUp, .2f).AddCondition(AnimatorConditionMode.IfNot, 0, CharacterAnim.PDowned);
        T(sLying, sLoco, .4f).AddCondition(AnimatorConditionMode.IfNot, 0, CharacterAnim.PLying);
        var up = T(sGetUp, sLoco, .25f); up.hasExitTime = true; up.exitTime = .9f;

        // Gestes ponctuels : joués par-dessus le déplacement, puis retour
        var gestures = new Dictionary<string, string>
        {
            { CharacterAnim.TInteract, "Interact" }, { CharacterAnim.TPickUp, "PickUp_Table" }, { CharacterAnim.TOpenChest, "Chest_Open" },
            { CharacterAnim.TDrink, "Consume" }, { CharacterAnim.TThrow, "OverhandThrow" }, { CharacterAnim.THit, "Hit_Knockback" },
            { CharacterAnim.TYes, "Yes" }, { CharacterAnim.TJump, "Jump_Start" },
        };
        int i = 0;
        foreach (var kv in gestures)
        {
            var s = State(sm, kv.Key, Clip(kv.Value), new Vector2(0, -120 - 60 * i++));
            foreach (var from in new[] { sLoco, sCrouch, sLobby })
                T(from, s, .15f).AddCondition(AnimatorConditionMode.If, 0, kv.Key);
            var back = T(s, sLoco, .25f); back.hasExitTime = true; back.exitTime = .85f;
            T(s, sDown, .15f).AddCondition(AnimatorConditionMode.If, 0, CharacterAnim.PDowned);
        }

        // Couche des bras : lampe torche, bougie, objet porté (photo, miroir)
        var mask = BuildArmsMask();
        ctrl.AddLayer(new AnimatorControllerLayer
        {
            name = "Bras", defaultWeight = 1f, avatarMask = mask, blendingMode = AnimatorLayerBlendingMode.Override,
            stateMachine = new AnimatorStateMachine { name = "Bras" }
        });
        var layers = ctrl.layers;
        var arms = layers[1].stateMachine;
        AssetDatabase.AddObjectToAsset(arms, ctrl);
        var aNone = State(arms, "Libres", null, new Vector2(300, 0));
        arms.defaultState = aNone;
        var holds = new[] { (1, "Lampe", "Idle_Torch_Loop"), (2, "Porte", "Walk_Carry_Loop"), (3, "Bougie", "Idle_Lantern_Loop") };
        foreach (var (v, n, c) in holds)
        {
            var s = State(arms, n, Clip(c), new Vector2(600, 100 * v));
            var t = arms.AddAnyStateTransition(s);
            t.AddCondition(AnimatorConditionMode.Equals, v, CharacterAnim.PHold);
            t.canTransitionToSelf = false; t.duration = .25f; t.hasExitTime = false;
            var o = s.AddTransition(aNone); o.duration = .25f; o.hasExitTime = false;
            o.AddCondition(AnimatorConditionMode.NotEqual, v, CharacterAnim.PHold);
        }
        ctrl.layers = layers;
        EditorUtility.SetDirty(ctrl);
        return ctrl;
    }

    static AnimatorStateTransition T(AnimatorState a, AnimatorState b, float d)
    {
        var t = a.AddTransition(b);
        t.duration = d;
        t.hasExitTime = false;
        return t;
    }

    static AvatarMask BuildArmsMask()
    {
        string path = Root + "/Bras.mask";
        AssetDatabase.DeleteAsset(path);
        var m = new AvatarMask();
        for (int i = 0; i < (int)AvatarMaskBodyPart.LastBodyPart; i++)
        {
            var part = (AvatarMaskBodyPart)i;
            bool on = part == AvatarMaskBodyPart.LeftArm || part == AvatarMaskBodyPart.RightArm
                   || part == AvatarMaskBodyPart.LeftFingers || part == AvatarMaskBodyPart.RightFingers;
            m.SetHumanoidBodyPartActive(part, on);
        }
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    // ------------------------------------------------------------------ Prefabs

    static void BuildPrefab(string name, AnimatorController ctrl)
    {
        string fbx = $"{Root}/{name}/{name}.fbx";
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
        var avatar = AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<Avatar>().FirstOrDefault();
        var root = new GameObject(name);
        var inst = (GameObject)PrefabUtility.InstantiatePrefab(model);
        inst.transform.SetParent(root.transform, false);
        // pieds au sol : le modèle est posé à l'origine par Blender
        var anim = inst.GetComponent<Animator>() ?? inst.AddComponent<Animator>();
        anim.runtimeAnimatorController = ctrl;
        anim.avatar = avatar;
        anim.applyRootMotion = false;
        anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
        foreach (var r in inst.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            r.updateWhenOffscreen = false;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            // dents et langue : jamais visibles, inutile de les dessiner
            if (r.name.StartsWith("teeth") || r.name.StartsWith("toungo")) r.enabled = false;
        }
        var ca = root.AddComponent<CharacterAnim>();
        ca.animator = anim;
        PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabDir}/{name}.prefab");
        Object.DestroyImmediate(root);
    }
}
