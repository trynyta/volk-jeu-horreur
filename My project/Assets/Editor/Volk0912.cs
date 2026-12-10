using System.Collections.Generic;
using UnityEditor.Animations;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Aménagements de la demande du 09/12/2026 (lancés par le pont ClaudeBridge ou le menu Volk).</summary>
public static class Volk0912
{
    static string P(Vector3 v) => $"({v.x:0.00},{v.y:0.00},{v.z:0.00})";
    static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;

    /// <summary>Requête libre : objets dont le nom contient le texte de Temp/bridge_arg.txt.</summary>
    public static string Find()
    {
        string q = File.ReadAllText("Temp/bridge_arg.txt").Trim().ToLowerInvariant();
        var sb = new StringBuilder();
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
        {
            if (!t.name.ToLowerInvariant().Contains(q)) continue;
            var r = t.GetComponentsInChildren<Renderer>(true);
            string size = "";
            if (r.Length > 0) { var b = r[0].bounds; foreach (var x in r) b.Encapsulate(x.bounds); size = $" size={P(b.size)} min={P(b.min)} max={P(b.max)}"; }
            var comps = string.Join(",", t.GetComponents<Component>().Where(c => c != null && !(c is Transform)).Select(c => c.GetType().Name));
            sb.AppendLine($"{PathOf(t)} pos={P(t.position)} rot={P(t.eulerAngles)} sc={P(t.lossyScale)}{size} [{comps}]");
            if (sb.Length > 20000) break;
        }
        return sb.ToString();
    }

    static Transform Need(string path)
    {
        var go = GameObject.Find(path);
        if (go == null) throw new System.Exception("introuvable : " + path);
        return go.transform;
    }

    static void Save() => EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());

    /// <summary>Compteur électrique : branche FuseBox sur la boîte à fusibles du sous-sol.</summary>
    public static string Compteur()
    {
        var box = Need("Refonte_Props/Boite_Fusibles_0");
        var fb = box.GetComponent<FuseBox>() ?? box.gameObject.AddComponent<FuseBox>();
        var so = new SerializedObject(fb);
        so.FindProperty("lever").objectReferenceValue = box.Find("Levier");
        so.ApplyModifiedPropertiesWithoutUndo();
        Save();
        return "ok compteur " + P(box.position);
    }

    static readonly string[] Movable = { "porte", "couvercle", "tiroir", "abattant", "volet", "trappe", "coffre_arriere", "hayon" };
    static bool IsMovableName(string n)
    {
        n = n.ToLowerInvariant().TrimEnd('0','1','2','3','4','5','6','7','8','9','-','_','.');
        return Movable.Any(m => n.StartsWith(m)) && !n.Contains("mesh");
    }

    /// <summary>Liste des pièces mobiles des meubles (hors portes de la maison).</summary>
    public static string Mobiles()
    {
        var sb = new StringBuilder();
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
        {
            if (!IsMovableName(t.name) || t.GetComponentInParent<Door>() != null) continue;
            var r = t.GetComponentsInChildren<Renderer>(true);
            string size = "";
            if (r.Length > 0) { var b = r[0].bounds; foreach (var x in r) b.Encapsulate(x.bounds); size = $" size={P(b.size)}"; }
            sb.AppendLine($"{PathOf(t)} pos={P(t.position)}{size}");
        }
        File.WriteAllText("../Captures/mobiles_0912.txt", sb.ToString());
        return "ok";
    }

    static Bounds RB(Transform t, Transform exclude = null)
    {
        var rs = t.GetComponentsInChildren<Renderer>(true).Where(r => exclude == null || !r.transform.IsChildOf(exclude)).ToArray();
        if (rs.Length == 0) return new Bounds(t.position, Vector3.zero);
        var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    static Vector3 Flat(Vector3 v) { v.y = 0; return v; }

    /// <summary>Calcule les réglages d'un ouvrant d'après sa forme (origine = charnière, exportée de Blender).</summary>
    public static void Configure(Openable o, Transform model, Openable.Kind kind, float angle)
    {
        Transform part = o.transform;
        Bounds mb = RB(model), pb = RB(part);
        Vector3 F = Flat(pb.center - mb.center);
        if (F.sqrMagnitude < 1e-4f) F = Flat(model.forward);
        F = Mathf.Abs(F.x) > Mathf.Abs(F.z) ? new Vector3(Mathf.Sign(F.x), 0, 0) : new Vector3(0, 0, Mathf.Sign(F.z));
        o.kind = kind;
        o.openAngle = angle;
        Transform par = part.parent;
        if (kind == Openable.Kind.Tiroir)
        {
            float depth = Mathf.Abs(Vector3.Dot(pb.size, F));
            o.slide = par.InverseTransformVector(F * Mathf.Clamp(depth * .7f, .12f, .45f));
            o.duration = .45f;
        }
        else
        {
            Vector3 best = Vector3.up; float bestScore = float.MinValue; float sign = 1;
            // axes du meuble lui-même (il peut être tourné) : le plus vertical pour une porte, les deux horizontaux pour un couvercle
            var own = new[] { par.right, par.up, par.forward }.OrderByDescending(a => Mathf.Abs(Vector3.Dot(a, Vector3.up))).ToArray();
            var axes = kind == Openable.Kind.Porte ? new[] { own[0] } : new[] { own[1], own[2] };
            foreach (var ax in axes)
                foreach (float sg in new[] { 1f, -1f })
                {
                    Vector3 d = Quaternion.AngleAxis(sg * Mathf.Min(angle, 80f), ax) * (pb.center - part.position) + part.position;
                    float score = kind == Openable.Kind.Porte ? Vector3.Dot(d - pb.center, F) : d.y - pb.center.y;
                    if (score > bestScore) { bestScore = score; best = ax; sign = sg; }
                }
            o.axis = par.InverseTransformDirection(best * sign).normalized;
            o.duration = kind == Openable.Kind.Porte ? .6f : .7f;
        }
        // où ranger un objet : fond du tiroir, ou étagère derrière la porte (rayon vers le bas, à l'intérieur du meuble)
        o.storeIn = kind == Openable.Kind.Tiroir ? part : model;
        Vector3 from = kind == Openable.Kind.Tiroir ? pb.center + Vector3.up * pb.extents.y * .8f
                                                  : pb.center - F * Mathf.Max(.08f, Mathf.Abs(Vector3.Dot(mb.size, F)) * .35f);
        o.canStore = false;
        Physics.SyncTransforms();
        foreach (var h in Physics.RaycastAll(from, Vector3.down, 2.5f).OrderBy(h => h.distance))
        {
            if (!h.collider.transform.IsChildOf(model) && !h.collider.transform.IsChildOf(part)) continue;
            if (kind != Openable.Kind.Tiroir && h.collider.transform.IsChildOf(part)) continue;
            if (h.point.y < mb.min.y - .01f) break;
            o.storeLocalPoint = o.storeIn.InverseTransformPoint(h.point);
            o.canStore = (from.y - h.point.y) > .06f;   // assez de place au-dessus
            break;
        }
        // il faut un collider sur la pièce mobile pour la viser
        if (part.GetComponentInChildren<Collider>() == null)
        {
            var bc = part.gameObject.AddComponent<BoxCollider>();
            bc.center = part.InverseTransformPoint(pb.center);
            bc.size = Abs(part.InverseTransformVector(pb.size));
        }
    }

    static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

    /// <summary>Équipe tous les meubles ouvrants actifs (hors portes de la maison et armoires-cachettes).</summary>
    public static string Ouvrants()
    {
        int n = 0, store = 0; var sb = new StringBuilder();
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude))
        {
            if (!IsMovableName(t.name) || t.name.EndsWith("_Verre")) continue;
            if (t.GetComponentInParent<Door>() != null || t.GetComponentInParent<HidingSpot>() != null) continue;
            if (t.parent == null) continue;
            string k = t.name.ToLowerInvariant();
            Openable.Kind kind = k.StartsWith("tiroir") ? Openable.Kind.Tiroir
                               : k.StartsWith("couvercle") || k.StartsWith("abattant") || k.StartsWith("trappe") && RB(t).size.y < .05f ? Openable.Kind.Couvercle
                               : Openable.Kind.Porte;
            if (RB(t).size.magnitude < .1f) continue;   // minuscule (porte de cage, trappe de coucou) : décor
            var o = t.GetComponent<Openable>() ?? t.gameObject.AddComponent<Openable>();
            Transform model = t.parent;
            while (model.parent != null && IsMovableName(model.name)) model = model.parent;
            float angle = kind == Openable.Kind.Couvercle ? (k.StartsWith("abattant") ? 95f : 80f) : k.StartsWith("volet") ? 110f : 100f;
            Configure(o, model, kind, angle);
            EditorUtility.SetDirty(o);
            n++; if (o.canStore) store++;
            sb.AppendLine($"{PathOf(t)} {kind} axis={P(o.axis)} slide={P(o.slide)} store={o.canStore}");
        }
        File.WriteAllText("../Captures/ouvrants_0912.txt", sb.ToString());
        Save();
        return $"ok {n} ouvrants, {store} avec rangement";
    }

    /// <summary>Détail d'un objet (chemin dans Temp/bridge_arg.txt) : enfants, colliders, rendus.</summary>
    public static string Detail()
    {
        var root = Need(File.ReadAllText("Temp/bridge_arg.txt").Trim());
        var sb = new StringBuilder();
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
        {
            var comps = string.Join(",", t.GetComponents<Component>().Where(c => c != null && !(c is Transform)).Select(c =>
                c is BoxCollider bc ? $"Box(c={P(bc.center)},s={P(bc.size)})" : c is MeshCollider mc ? $"Mesh(convex={mc.convex})" : c.GetType().Name));
            var b = RB(t);
            sb.AppendLine($"{PathOf(t)} lpos={P(t.localPosition)} lrot={P(t.localEulerAngles)} bsize={P(b.size)} bmin={P(b.min)} [{comps}]");
        }
        return sb.ToString();
    }

    /// <summary>Matériaux URP d'un modèle importé avec ses textures « Nom_Albedo/Normal/AO » à côté (BlenderKit).</summary>
    static void UrpMaterials(string fbxPath)
    {
        string dir = Path.GetDirectoryName(fbxPath).Replace('\\', '/');
        foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { dir }))
        {
            var tp = AssetDatabase.GUIDToAssetPath(guid);
            var ti = (TextureImporter)AssetImporter.GetAtPath(tp);
            bool normal = tp.Contains("Normal"), data = tp.Contains("Metallic") || tp.Contains("Roughness") || tp.Contains("_AO");
            if (ti.maxTextureSize != 2048 || (normal && ti.textureType != TextureImporterType.NormalMap) || (data && ti.sRGBTexture))
            {
                ti.maxTextureSize = 2048;
                if (normal) ti.textureType = TextureImporterType.NormalMap;
                if (data) ti.sRGBTexture = false;
                ti.SaveAndReimport();
            }
        }
        var imp = (ModelImporter)AssetImporter.GetAtPath(fbxPath);
        imp.isReadable = true;   // collisions dans la build
        var lit = Shader.Find("Universal Render Pipeline/Lit");
        foreach (var src in AssetDatabase.LoadAllAssetsAtPath(fbxPath).OfType<Material>())
        {
            string mp = $"{dir}/Mat_{src.name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(mp);
            if (m == null) { m = new Material(lit); AssetDatabase.CreateAsset(m, mp); }
            Texture2D T(string suffix) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{dir}/{src.name}_{suffix}.png");
            m.SetTexture("_BaseMap", T("Albedo"));
            m.SetColor("_BaseColor", Color.white);
            var n = T("NormalOpenGL");
            if (n != null) { m.SetTexture("_BumpMap", n); m.EnableKeyword("_NORMALMAP"); }
            var ao = T("AO");
            if (ao != null) { m.SetTexture("_OcclusionMap", ao); m.EnableKeyword("_OCCLUSIONMAP"); }
            m.SetFloat("_Metallic", src.name.Contains("metal") ? .55f : src.name.Contains("body") ? .25f : 0f);
            m.SetFloat("_Smoothness", src.name.Contains("glass") ? .55f : .22f);
            EditorUtility.SetDirty(m);
            imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), src.name), m);
        }
        imp.SaveAndReimport();
    }

    /// <summary>Remplace la voiture de blocs par l'épave réaliste ; capot = coffre fermé par la clé de voiture.</summary>
    public static string Voiture()
    {
        const string fbx = "Assets/Props/Jardin/Voiture_Epave/Voiture_Epave.fbx";
        UrpMaterials(fbx);
        var old = GameObject.Find("Zone_Jardin/Environnement/Decor/Car");
        var oldModel = old.transform.Find("Modele_Car");
        Bounds ob = RB(oldModel);
        var prev = old.transform.Find("Voiture_Epave");
        if (prev != null) Object.DestroyImmediate(prev.gameObject);
        var car = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(fbx), old.transform);
        car.name = "Voiture_Epave";
        car.transform.position = new Vector3(ob.center.x, 0, ob.center.z);
        Bounds nb = RB(car.transform);
        bool oldAlongZ = ob.size.z > ob.size.x, newAlongZ = nb.size.z > nb.size.x;
        car.transform.rotation = Quaternion.AngleAxis(oldAlongZ == newAlongZ ? 20f : 110f, Vector3.up) * car.transform.rotation;
        nb = RB(car.transform);
        car.transform.position += new Vector3(ob.center.x - nb.center.x, 0, ob.center.z - nb.center.z);
        oldModel.gameObject.SetActive(false);
        // sol sous la voiture
        Physics.SyncTransforms();
        nb = RB(car.transform);
        float ground = 0f;
        foreach (var h in Physics.RaycastAll(nb.center + Vector3.up * 5f, Vector3.down, 20f).OrderBy(h => h.distance))
            if (!h.collider.transform.IsChildOf(old.transform) && !h.collider.isTrigger) { ground = h.point.y; break; }
        Debug.Log("[bridge] sol voiture " + ground);
        car.transform.position += Vector3.up * (ground - nb.min.y - .02f);
        foreach (var mf in car.GetComponentsInChildren<MeshFilter>())
            if (mf.GetComponent<Collider>() == null) mf.gameObject.AddComponent<MeshCollider>();
        var capot = car.transform.Find("Carrosserie/Capot") ?? car.GetComponentsInChildren<Transform>().First(t => t.name == "Capot");
        var o = capot.gameObject.AddComponent<Openable>();
        Configure(o, car.transform, Openable.Kind.Couvercle, 62f);
        o.requiredKeyId = "Cle_Voiture";
        o.lockedMessage = "Le coffre de la voiture est fermé à clé.";
        o.noiseRadius = 9f;
        o.duration = 1.1f;
        // fond du bac du coffre (l'empty Point_Cle est mal placé par l'import FBX)
        var bac = RB(car.GetComponentsInChildren<Transform>().First(t => t.name == "Bac_Coffre"));
        o.storeIn = car.transform;
        o.storeLocalPoint = car.transform.InverseTransformPoint(new Vector3(bac.center.x, bac.min.y + .01f, bac.center.z));
        o.canStore = true;
        EditorUtility.SetDirty(o);
        Save();
        return $"ok voiture pos={P(car.transform.position)} taille={P(RB(car.transform).size)} ancienne={P(ob.size)} axe capot={P(o.axis)}";
    }

    /// <summary>Prefab de la clé de voiture : celui de la clé, avec le modèle Blender Cle_Voiture.</summary>
    public static string CleVoiture()
    {
        const string src = "Assets/World/Prefabs/Cle.prefab", dst = "Assets/World/Prefabs/Cle_Voiture.prefab";
        var fbx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Props/Items/Cle_Voiture/Cle_Voiture.fbx");
        if (fbx == null) return "fbx absent";
        var root = PrefabUtility.LoadPrefabContents(src);
        var modele = root.transform.Find("Modele");
        var sb = new StringBuilder();
        foreach (Transform c in root.transform) sb.Append(c.name + (c.gameObject.activeSelf ? "" : "(off)") + " ");
        Vector3 lp = Vector3.zero; Quaternion lr = Quaternion.identity; Vector3 ls = Vector3.one;
        if (modele != null && modele.childCount > 0) { var g = modele.GetChild(0); lp = g.localPosition; lr = g.localRotation; ls = g.localScale; }
        if (modele != null) for (int i = modele.childCount - 1; i >= 0; i--) Object.DestroyImmediate(modele.GetChild(i).gameObject);
        var m = (GameObject)PrefabUtility.InstantiatePrefab(fbx, modele != null ? modele : root.transform);
        m.transform.localPosition = lp; m.transform.localRotation = lr; m.transform.localScale = ls;
        foreach (var c in m.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
        root.name = "Cle_Voiture";
        var kp = root.GetComponent<KeyPickup>(); kp.keyId = "Cle_Voiture"; kp.displayName = "Clé de la voiture";
        // collider ajusté au nouveau modèle (un peu plus large pour la viser)
        var b = RB(root.transform);
        var bc = root.GetComponent<BoxCollider>();
        if (bc != null) { bc.center = root.transform.InverseTransformPoint(b.center); bc.size = Abs(root.transform.InverseTransformVector(b.size)) + Vector3.one * .03f; }
        PrefabUtility.SaveAsPrefabAsset(root, dst);
        PrefabUtility.UnloadPrefabContents(root);
        return "ok cle voiture ; enfants d'origine : " + sb + " taille=" + P(b.size);
    }

    /// <summary>Capture de contrôle (hors Play) : Temp/bridge_arg.txt = « x,y,z;cible x,y,z;fichier.png[;lumiere] ».</summary>
    public static string Shot()
    {
        var a = File.ReadAllText("Temp/bridge_arg.txt").Trim().Split(';');
        Vector3 V(string s) { var f = s.Split(',').Select(x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray(); return new Vector3(f[0], f[1], f[2]); }
        var go = new GameObject("CamCapture"); var cam = go.AddComponent<Camera>();
        go.transform.position = V(a[0]); go.transform.LookAt(V(a[1]));
        cam.fieldOfView = 60; cam.nearClipPlane = .03f;
        GameObject l = null;
        if (a.Length > 3 && a[3] == "lumiere")
        {
            l = new GameObject("LumCapture"); var li = l.AddComponent<Light>(); li.type = LightType.Point; li.range = 25; li.intensity = 6;
            l.transform.position = go.transform.position + Vector3.up * .5f;
        }
        var rt = new RenderTexture(1280, 720, 24);
        try {
        cam.targetTexture = rt; cam.Render();
        RenderTexture.active = rt; var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); tex.Apply();
        RenderTexture.active = null; cam.targetTexture = null;
        File.WriteAllBytes(a[2], tex.EncodeToPNG());
        return "ok " + a[2];
        }
        finally { Object.DestroyImmediate(go); if (l != null) Object.DestroyImmediate(l); Object.DestroyImmediate(rt); }   // jamais d'objet de capture oublié dans la scène
    }

    /// <summary>Branche le prefab de la clé de voiture sur le SpawnManager de la scène ; liste les zones.</summary>
    public static string BrancheCleVoiture()
    {
        var sm = Object.FindFirstObjectByType<SpawnManager>();
        var so = new SerializedObject(sm);
        so.FindProperty("carKeyPrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/World/Prefabs/Cle_Voiture.prefab");
        so.ApplyModifiedProperties();
        Save();
        return "ok zones : " + string.Join(" ", Object.FindObjectsByType<Zone>(FindObjectsInactive.Include).Select(z => $"{z.zoneId}({z.lockType},{z.keyId})"));
    }

    public static string Jouer() { EditorApplication.isPlaying = true; return "play"; }
    public static string Stop() { EditorApplication.isPlaying = false; return "stop"; }

    /// <summary>En Play : où sont les clés, et état des ouvrants qui en contiennent.</summary>
    public static string Cles()
    {
        var sb = new StringBuilder();
        foreach (var k in Object.FindObjectsByType<KeyPickup>())
            sb.AppendLine($"{k.keyId} '{k.displayName}' {PathOf(k.transform)} pos={P(k.transform.position)} taille={P(RB(k.transform).size)}");
        foreach (var o in Openable.All.Where(o => o.HasItem || !string.IsNullOrEmpty(o.requiredKeyId)))
            sb.AppendLine($"ouvrant {PathOf(o.transform)} cle={o.requiredKeyId} contient={o.HasItem}");
        return sb.ToString();
    }

    /// <summary>En Play : donne la clé de voiture au joueur et ouvre le coffre (test).</summary>
    public static string OuvreCoffre()
    {
        var ring = Object.FindFirstObjectByType<KeyRing>();
        ring.Add(SpawnManager.CarKeyId, "Clé de la voiture");
        var o = Openable.All.First(x => x.name == "Capot");
        o.Interact(ring.gameObject);
        return "ouvert=" + o.IsOpen;
    }

    /// <summary>Personnages : moins brillants (peau, cheveux), sans reflet du ciel (bleuté et luisant à l'intérieur).</summary>
    public static string MatsPersos()
    {
        var sb = new StringBuilder();
        foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets/Personnages" }))
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
            if (m.name.Contains("Oeil") || m.name.ToLower().Contains("eye") && !m.name.Contains("Brow")) continue;   // les yeux gardent leur éclat
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", Mathf.Min(m.GetFloat("_Smoothness"), m.name.Contains("Cheveux") || m.name.Contains("Meches") ? .32f : .26f));
            if (m.HasProperty("_EnvironmentReflections")) { m.SetFloat("_EnvironmentReflections", 0f); m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF"); }
            EditorUtility.SetDirty(m); sb.Append(m.name + " ");
        }
        AssetDatabase.SaveAssets();
        return "ok " + sb;
    }

    /// <summary>Animator des personnages : état « Ramper » (à terre et en mouvement), clip Swim_Fwd_Loop couché au sol.</summary>
    public static string Ramper()
    {
        var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>("Assets/Personnages/Personnage.controller");
        var sm = ctrl.layers[0].stateMachine;
        AnimatorState downed = null;
        foreach (var t in sm.anyStateTransitions.Concat(sm.states.SelectMany(s => s.state.transitions)))
            if (t.conditions.Any(c => c.parameter == "Downed" && c.mode == AnimatorConditionMode.If)) downed = t.destinationState;
        if (downed == null) return "état à terre introuvable";
        var old = sm.states.FirstOrDefault(s => s.state.name == "Ramper").state;
        if (old != null) sm.RemoveState(old);
        AnimationClip clip = null;
        foreach (var f in new[] { "UAL1_Standard", "UAL2_Standard" })
            clip = clip ?? AssetDatabase.LoadAllAssetsAtPath($"Assets/Personnages/Animations/{f}.fbx").OfType<AnimationClip>().FirstOrDefault(c => c.name == "Swim_Fwd_Loop");
        if (clip == null) return "clip absent";
        var st = sm.AddState("Ramper", downed.name == "Ramper" ? Vector3.zero : new Vector3(500, 300, 0));
        st.motion = clip; st.speed = .55f;   // lent : on se traîne
        var go = downed.AddTransition(st); go.hasExitTime = false; go.duration = .25f; go.AddCondition(AnimatorConditionMode.Greater, .12f, "Speed");
        var back = st.AddTransition(downed); back.hasExitTime = false; back.duration = .25f; back.AddCondition(AnimatorConditionMode.Less, .08f, "Speed");
        // relevé : même sortie que l'état à terre
        foreach (var t in downed.transitions.Where(t => t.destinationState != st && t.conditions.Any(c => c.parameter == "Downed" && c.mode == AnimatorConditionMode.IfNot)))
        {
            var up = st.AddTransition(t.destinationState); up.hasExitTime = false; up.duration = .3f; up.AddCondition(AnimatorConditionMode.IfNot, 0, "Downed");
        }
        EditorUtility.SetDirty(ctrl); AssetDatabase.SaveAssets();
        return $"ok ramper depuis {downed.name} ({downed.motion?.name}), sorties={st.transitions.Length}";
    }

    /// <summary>Pose un personnage dans la scène (Temp/bridge_arg.txt = « perso;x,y,z;Downed;Speed »), anime 1,5 s. Retirer avec PoseOff.</summary>
    public static string Pose()
    {
        PoseOff();
        var a = File.ReadAllText("Temp/bridge_arg.txt").Trim().Split(';');
        var prefab = Resources.Load<GameObject>("Personnages/" + a[0]);
        var root = new GameObject("PosePerso");
        var f = a[1].Split(',').Select(x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
        root.transform.position = new Vector3(f[0], f[1], f[2]);
        var go = (GameObject)Object.Instantiate(prefab, root.transform, false);
        var an = go.GetComponentInChildren<Animator>();
        an.Rebind();
        an.SetBool("Downed", a[2] == "1");
        an.SetFloat("Speed", float.Parse(a[3], System.Globalization.CultureInfo.InvariantCulture));
        for (int i = 0; i < 45; i++) an.Update(1f / 30f);
        if (Application.isPlaying && a.Length > 4)
        {   // test : on le fait avancer pour que CharacterAnim mesure une vitesse
            float v = float.Parse(a[3], System.Globalization.CultureInfo.InvariantCulture);
            EditorApplication.update += () => { if (root != null) root.transform.position += Vector3.right * v * Mathf.Sign(Mathf.Sin(Time.time * .8f)) * Time.deltaTime; };   // va-et-vient sur place
        }
        var b = RB(root.transform);
        return $"ok etat={an.GetCurrentAnimatorStateInfo(0).shortNameHash} bmin={P(b.min)} bmax={P(b.max)}";
    }
    public static string PoseOff() { var g = GameObject.Find("PosePerso"); if (g != null) Object.DestroyImmediate(g); return "off"; }

    public static string Os()
    {
        var g = GameObject.Find("PosePerso"); var sb = new StringBuilder();
        foreach (var n in new[] { "pelvis", "head", "hand_l", "foot_l", "spine_03" })
        { var t = g.GetComponentsInChildren<Transform>().FirstOrDefault(x => x.name == n); if (t != null) sb.Append($"{n}={P(t.position)} "); }
        var an = g.GetComponentInChildren<Animator>();
        return sb + " ramper=" + an.GetCurrentAnimatorStateInfo(0).IsName("Ramper") + " speed=" + an.GetFloat("Speed");
    }

    /// <summary>Ajoute HeldItemView au prefab du joueur (modèle de lampe pour le coéquipier).</summary>
    public static string ObjetEnMain()
    {
        const string path = "Assets/World/Prefabs/Joueur.prefab";
        var root = PrefabUtility.LoadPrefabContents(path);
        var h = root.GetComponent<HeldItemView>() ?? root.AddComponent<HeldItemView>();
        h.lampModel = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Props/Items/Lampe_Torche/Lampe_Torche.fbx");
        PrefabUtility.SaveAsPrefabAsset(root, path);
        PrefabUtility.UnloadPrefabContents(root);
        return "ok lampe=" + (h.lampModel != null);
    }

    /// <summary>En Play : met l'item du type donné (Temp/bridge_arg.txt) dans la main du joueur.</summary>
    public static string Donne()
    {
        var type = (ItemType)System.Enum.Parse(typeof(ItemType), File.ReadAllText("Temp/bridge_arg.txt").Trim());
        var item = AssetDatabase.FindAssets("t:ItemData", new[] { "Assets/World" }).Select(g => AssetDatabase.LoadAssetAtPath<ItemData>(AssetDatabase.GUIDToAssetPath(g))).First(i => i.type == type);
        var inv = PlayerController.Local.GetComponent<Inventory>();
        inv.SetAt(0, item); inv.Select(0);
        return "ok " + item.name;
    }

    /// <summary>En Play : capture de la caméra du joueur (Temp/bridge_arg.txt = fichier).</summary>
    public static string ShotMain()
    {
        var cam = PlayerController.Local.CameraTransform.GetComponent<Camera>();
        var rt = new RenderTexture(1280, 720, 24); var old = cam.targetTexture; cam.targetTexture = rt; cam.Render();
        // fenêtre Game non dessinée (Unity en arrière-plan) : on force le calcul des reflets avant l'image finale
        var lu = typeof(MirrorSurface).GetMethod("LateUpdate", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        foreach (var m in MirrorSurface.All.ToArray()) { lu.Invoke(m, null); if (m.IsActive) m.MirrorCamera.Render(); }
        cam.Render();
        RenderTexture.active = rt; var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); tex.Apply();
        RenderTexture.active = null; cam.targetTexture = old;
        var f = File.ReadAllText("Temp/bridge_arg.txt").Trim();
        File.WriteAllBytes(f, tex.EncodeToPNG()); Object.DestroyImmediate(rt);
        return "ok " + f;
    }

    public static string Brule()
    {
        PlayerController.Local.GetComponent<HeldItemView>().crossBurnDuration = 9f;   // test : assez lent pour la capture
        HeldItemView.CrossBurned(PlayerController.Local.gameObject);
        PlayerController.Local.GetComponent<Inventory>().RemoveAt(0);
        return "brule";
    }

    public static string MatInfo()
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(File.ReadAllText("Temp/bridge_arg.txt").Trim());
        return m.shader.name + " kw=" + string.Join(",", m.shaderKeywords) + " base=" + (m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor").ToString() : "-");
    }

    public static string Brulant()
    {
        var g = GameObject.Find("CroixQuiBrule"); if (g == null) return "absent";
        var sb = new StringBuilder();
        foreach (var r in g.GetComponentsInChildren<Renderer>(true))
            sb.Append($"{r.name} {r.GetType().Name} on={r.enabled} mats={string.Join("|", r.sharedMaterials.Select(m => m == null ? "null" : m.name + ":" + (m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor").ToString() : "")))} ; ");
        var all = Object.FindObjectsByType<Renderer>().Where(r => r.name.Contains("roix")).Select(r => PathOf(r.transform));
        return sb + " || " + string.Join(" , ", all);
    }

    public static string EnMain()
    {
        var g = GameObject.Find("ObjetEnMain"); if (g == null) return "absent";
        var sb = new StringBuilder();
        foreach (var t in g.GetComponentsInChildren<Transform>(true))
        {
            var comps = string.Join(",", t.GetComponents<Component>().Where(c => !(c is Transform)).Select(c => c.GetType().Name));
            sb.Append($"{t.name}[L{t.gameObject.layer} {(t.gameObject.activeInHierarchy ? "on" : "off")} {comps}] ");
            var r = t.GetComponent<Renderer>();
            if (r != null) foreach (var m in r.sharedMaterials) sb.Append($"<{m.name} {m.shader.name} base={(m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor").ToString() : "")} kw={string.Join("+", m.shaderKeywords)}> ");
        }
        var lights = Object.FindObjectsByType<Light>().Where(l => l.enabled && (l.transform.position - g.transform.position).magnitude < 1.5f).Select(l => $"{PathOf(l.transform)} {l.type} i={l.intensity:0.0} r={l.range:0.0}");
        return sb + " || lumières proches : " + string.Join(" ; ", lights);
    }

    /// <summary>En Play : téléporte le joueur (Temp/bridge_arg.txt = « x,y,z,yaw[,pitch] »).</summary>
    public static string Tp()
    {
        var f = File.ReadAllText("Temp/bridge_arg.txt").Trim().Split(',').Select(x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
        var pc = PlayerController.Local; var cc = pc.GetComponent<CharacterController>();
        cc.enabled = false; pc.transform.SetPositionAndRotation(new Vector3(f[0], f[1], f[2]), Quaternion.Euler(0, f[3], 0)); cc.enabled = true;
        if (f.Length > 4) pc.CameraTransform.localRotation = Quaternion.Euler(f[4], 0, 0);
        return "ok " + P(pc.transform.position);
    }

    public static string Miroirs() => string.Join("\n", Object.FindObjectsByType<MirrorSurface>(FindObjectsInactive.Include).Select(m => $"{PathOf(m.transform)} pos={P(m.transform.position)} n={P(m.Normal)} actif={m.isActiveAndEnabled} calc={m.IsActive}"));

    /// <summary>Rendus autour d'un point (Temp/bridge_arg.txt = « x,y,z,rayon »).</summary>
    public static string Autour()
    {
        var f = File.ReadAllText("Temp/bridge_arg.txt").Trim().Split(',').Select(x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
        var c = new Vector3(f[0], f[1], f[2]);
        return string.Join("\n", Object.FindObjectsByType<Renderer>().Where(r => r.bounds.SqrDistance(c) < f[3] * f[3])
            .Select(r => $"{PathOf(r.transform)} min={P(r.bounds.min)} max={P(r.bounds.max)} mat={r.sharedMaterial?.name} sh={r.sharedMaterial?.shader.name}"));
    }

    /// <summary>Les vitres décoratives (refonte) posées pile sur un miroir vivant le masquaient : rendu désactivé.</summary>
    public static string VitresMiroirs()
    {
        var sb = new StringBuilder();
        foreach (var m in Object.FindObjectsByType<MirrorSurface>(FindObjectsInactive.Include))
        {
            var mb = m.GetComponent<Renderer>().bounds;
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include))
            {
                if (r.transform == m.transform || r.GetComponent<MirrorSurface>() != null) continue;
                bool glass = r.sharedMaterials.Any(x => x != null && (x.name.ToLower().Contains("miroir") || x.name.ToLower().Contains("verre") || x.name.ToLower().Contains("glass")));
                if (!glass || (r.bounds.center - mb.center).magnitude > .12f || r.bounds.size.magnitude > mb.size.magnitude * 1.6f) continue;
                r.enabled = false; EditorUtility.SetDirty(r);
                sb.AppendLine($"{PathOf(r.transform)} masqué (miroir {PathOf(m.transform)})");
            }
        }
        Save();
        return sb.Length == 0 ? "rien" : sb.ToString();
    }

    public static string MiroirOvale()
    {
        var g = Need("Refonte_Props/Miroir_Mural_0/g/g_Mesh").GetComponent<Renderer>(); g.enabled = true; EditorUtility.SetDirty(g);
        var m = Need("Refonte_Props/Miroir_Mural_0/Glace_Ovale").GetComponent<MirrorSurface>();
        m.transform.position += m.Normal * .008f; EditorUtility.SetDirty(m.transform);
        Save();
        return "ok " + P(m.transform.position);
    }

    public static string MiroirRT()
    {
        var m = MirrorSurface.All.First(x => x.name == "Glace" && x.transform.parent.name == "Miroir_Salon");
        if (!m.IsActive) return "inactif";
        m.MirrorCamera.Render();
        var rt = m.MirrorCamera.targetTexture;
        RenderTexture.active = rt; var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); tex.Apply(); RenderTexture.active = null;
        File.WriteAllBytes(File.ReadAllText("Temp/bridge_arg.txt").Trim(), tex.EncodeToPNG());
        var body = PlayerController.Local.GetComponentInChildren<CharacterAnim>();
        return $"ok {rt.width}x{rt.height} cam={P(m.MirrorCamera.transform.position)} fwd={P(m.MirrorCamera.transform.forward)} corps={(body != null ? P(body.transform.position) : "-")} mirrorOnly={MirrorSurface.MirrorOnly.Count}";
    }

    public static string MonstreInfo()
    {
        var m = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/World/Prefabs/Monstre.prefab").GetComponent<Monster>();
        var eyes = new SerializedObject(m).FindProperty("eyes").objectReferenceValue as Transform;
        var sb = new StringBuilder($"{PathOf(m.transform)} eyes={(eyes ? PathOf(eyes) : "-")}\n");
        foreach (var r in m.GetComponentsInChildren<SkinnedMeshRenderer>(true)) sb.AppendLine($"SMR {r.name} bones={r.bones.Length} root={r.rootBone?.name} verts={r.sharedMesh?.vertexCount}");
        var smr = m.GetComponentInChildren<SkinnedMeshRenderer>(true); if (smr) sb.AppendLine(string.Join(",", smr.bones.Select(b => b ? b.name : "null")));
        return sb.ToString();
    }

    /// <summary>Test Play : victoire, joueur placé face au monstre tombé.</summary>
    public static string TeteA()
    {
        GameManager.TestNoSceneLoad = true;
        GameManager.Instance.StartVictory(Object.FindFirstObjectByType<Monster>());
        var m = Object.FindFirstObjectByType<Monster>();
        var pc = PlayerController.Local; var cc = pc.GetComponent<CharacterController>();
        Vector3 at = m.transform.position + m.transform.forward * 1.6f; at.y = m.transform.position.y + .05f;
        cc.enabled = false; pc.transform.position = at;
        var look = m.HeadPosition - pc.CameraTransform.position;
        pc.transform.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(look, Vector3.up)); cc.enabled = true;
        pc.CameraTransform.localRotation = Quaternion.Euler(20, 0, 0);
        return "ok monstre " + P(m.transform.position) + " joueur " + P(at);
    }
    public static string TeteB() { GameManager.Instance.RipHead(Object.FindFirstObjectByType<Monster>()); return "rip"; }

    /// <summary>Fin alternative : chien, collier ramassable (chambre des filles), fiche d'objet, branchement GameManager.</summary>
    public static string Collier()
    {
        var sb = new StringBuilder();
        // 1) Petit chien
        const string dogFbx = "Assets/Props/Chien/Chien.fbx";
        UrpMaterials(dogFbx);
        var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(dogFbx);
        var dogRoot = new GameObject("PetitChien");
        var dm = (GameObject)PrefabUtility.InstantiatePrefab(fbx, dogRoot.transform);
        foreach (var r in dm.GetComponentsInChildren<Renderer>())
            foreach (var m in r.sharedMaterials) if (m != null)
            {
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Props/Chien/Textures/DOG_Bake1_pbr_diffuse.png");
                var nrm = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Props/Chien/Textures/DOG_Bake1_pbr_normal.png");
                m.shader = Shader.Find("Universal Render Pipeline/Lit");
                m.SetTexture("_BaseMap", tex); m.SetColor("_BaseColor", Color.white);
                if (nrm != null) { m.SetTexture("_BumpMap", nrm); m.EnableKeyword("_NORMALMAP"); }
                m.SetFloat("_Smoothness", .18f); m.SetFloat("_Metallic", 0f); EditorUtility.SetDirty(m);
                sb.AppendLine($"mat {m.name} {AssetDatabase.GetAssetPath(m)} tex={(tex != null)}");
            }
        var dogPrefab = PrefabUtility.SaveAsPrefabAsset(dogRoot, "Assets/World/Prefabs/PetitChien.prefab");
        Object.DestroyImmediate(dogRoot);
        sb.AppendLine("chien taille=" + P(RB(dogPrefab.transform).size));

        // 2) Collier ramassable (copie du prefab de la croix, modèle remplacé, sans lueur)
        var root = PrefabUtility.LoadPrefabContents("Assets/World/Prefabs/Items/Croix.prefab");
        foreach (var l in root.GetComponentsInChildren<Light>(true)) Object.DestroyImmediate(l.gameObject == root ? (Object)l : l.gameObject);
        foreach (var r in root.GetComponentsInChildren<Renderer>(true)) Object.DestroyImmediate(r.gameObject == root ? (Object)r : r.gameObject);
        var col = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Props/Items/Collier_Rouge/Collier_Rouge.fbx"), root.transform);
        col.transform.localPosition = Vector3.zero; col.transform.localRotation = Quaternion.identity; col.transform.localScale = Vector3.one;
        foreach (var c in col.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
        root.name = "Collier_Rouge";
        var b = RB(col.transform);
        var bc = root.GetComponent<BoxCollider>() ?? root.AddComponent<BoxCollider>();
        bc.center = root.transform.InverseTransformPoint(b.center); bc.size = Abs(root.transform.InverseTransformVector(b.size)) + Vector3.one * .04f;
        var pickPrefab = PrefabUtility.SaveAsPrefabAsset(root, "Assets/World/Prefabs/Items/Collier_Rouge.prefab");
        PrefabUtility.UnloadPrefabContents(root);

        // 3) Fiche d'objet
        const string dataPath = "Assets/World/Items/Collier_Rouge.asset";
        var data = AssetDatabase.LoadAssetAtPath<ItemData>(dataPath);
        if (data == null) { data = ScriptableObject.CreateInstance<ItemData>(); AssetDatabase.CreateAsset(data, dataPath); }
        data.displayName = "Collier rouge"; data.type = ItemType.Collar; data.worldPrefab = pickPrefab;
        data.description = "Le collier du chien des petites. Il porte encore une médaille.";
        EditorUtility.SetDirty(data);
        var pick = pickPrefab.GetComponent<PickupItem>();
        var so = new SerializedObject(pick); so.FindProperty("data").objectReferenceValue = data; so.ApplyModifiedPropertiesWithoutUndo();
        PrefabUtility.SavePrefabAsset(pickPrefab);

        // 4) Posé sur le lit de la chambre des filles
        var old = GameObject.Find("Zone_Etage2/Mobilier/Collier_Rouge"); if (old) Object.DestroyImmediate(old);
        var inst = (GameObject)PrefabUtility.InstantiatePrefab(pickPrefab, GameObject.Find("Zone_Etage2/Mobilier").transform);
        inst.name = "Collier_Rouge";
        Vector3 from = new Vector3(6.15f, 8.4f, -5.4f);
        var hits = Physics.RaycastAll(from, Vector3.down, 4f, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance).ToArray();
        Vector3 at = hits.Length > 0 ? hits[0].point : new Vector3(6.15f, 6.0f, -5.4f);
        inst.transform.position = at + Vector3.up * (inst.transform.position.y - RB(inst.transform).min.y);
        inst.transform.rotation = Quaternion.Euler(0, 35, 0);
        sb.AppendLine("collier sur " + (hits.Length > 0 ? PathOf(hits[0].collider.transform) : "sol") + " " + P(inst.transform.position));

        // 5) GameManager
        var gm = Object.FindFirstObjectByType<GameManager>();
        var gso = new SerializedObject(gm); gso.FindProperty("dogPrefab").objectReferenceValue = dogPrefab; gso.ApplyModifiedPropertiesWithoutUndo();
        Save();
        return sb.ToString();
    }

    /// <summary>Test Play : loup étourdi, joueur à 1,5 m face à lui, clic avec l'objet sélectionné (le collier).</summary>
    public static string ChienTest()
    {
        GameManager.TestNoSceneLoad = true;
        var md = MonsterDirector.Instance;
        if (md.Current == null) typeof(MonsterDirector).GetMethod("Spawn", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic, null, System.Type.EmptyTypes, null).Invoke(md, null);
        var m = md.Current; if (!m.gameObject.activeSelf) m.gameObject.SetActive(true);
        m.Stun(30f);
        var pc = PlayerController.Local; var cc = pc.GetComponent<CharacterController>();
        Vector3 at = m.transform.position + m.transform.forward * 1.5f; at.y = m.transform.position.y + .05f;
        cc.enabled = false; pc.transform.position = at;
        pc.transform.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(m.transform.position - at, Vector3.up)); cc.enabled = true;
        pc.CameraTransform.localRotation = Quaternion.Euler(25, 0, 0);
        var use = pc.GetComponent<PlayerItemUser>();
        typeof(PlayerItemUser).GetMethod("Prepare", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(use, null);
        return $"ok stun={m.IsStunned} fin={GameManager.Instance.IsVictory} chien={(GameObject.Find("PetitChien") != null)}";
    }

    public static string ChienVue()
    {
        var d = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/World/Prefabs/PetitChien.prefab"));
        d.transform.position = new Vector3(0, -50, 0);
        File.WriteAllText("Temp/bridge_arg.txt", "0,-49.75,0.9;0,-49.82,0;" + File.ReadAllText("Temp/chien_out.txt").Trim() + ";lumiere");
        var r = Shot();
        Object.DestroyImmediate(d);
        return r;
    }

    static Material MatAsset(string path, System.Action<Material> setup)
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
        setup(m); EditorUtility.SetDirty(m); return m;
    }
    static Texture2D Tex(string p, bool normal = false)
    {
        var ti = (TextureImporter)AssetImporter.GetAtPath(p);
        if (ti != null && (normal && ti.textureType != TextureImporterType.NormalMap || ti.maxTextureSize > 2048 || (!normal && p.Contains("alpha") && !ti.alphaIsTransparency)))
        { if (normal) ti.textureType = TextureImporterType.NormalMap; ti.maxTextureSize = Mathf.Min(ti.maxTextureSize, 2048); if (p.Contains("alpha")) ti.alphaIsTransparency = true; ti.SaveAndReimport(); }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
    }
    static void Lit(Material m, Texture2D baseMap, Texture2D nrm, float smooth)
    {
        m.shader = Shader.Find("Universal Render Pipeline/Lit");
        m.SetTexture("_BaseMap", baseMap); m.SetColor("_BaseColor", Color.white);
        if (nrm != null) { m.SetTexture("_BumpMap", nrm); m.EnableKeyword("_NORMALMAP"); }
        m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", 0f);
    }
    static GameObject PrefabFrom(string fbxPath, string prefabPath, System.Func<string, Material> pick)
    {
        var root = new GameObject(Path.GetFileNameWithoutExtension(prefabPath));
        var inst = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath), root.transform);
        foreach (var r in inst.GetComponentsInChildren<Renderer>())
        {
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++) { var nm = pick(mats[i] != null ? mats[i].name : ""); if (nm != null) mats[i] = nm; }
            r.sharedMaterials = mats;
        }
        var pf = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        Object.DestroyImmediate(root);
        return pf;
    }

    /// <summary>Buissons réalistes (2 arbustes CC0 BlenderKit) à la place des visuels de buissons du jardin.</summary>
    public static string Buissons()
    {
        const string d = "Assets/Props/Arbustes/";
        var leaves = MatAsset(d + "M_Feuilles.mat", m =>
        {
            Lit(m, Tex(d + "Textures/Feuilles_col_alpha.png"), Tex(d + "Textures/Feuilles_nrm.png", true), .12f);
            m.SetColor("_BaseColor", new Color(.62f, .62f, .5f));   // feuillage terni, fin d'automne
            m.SetFloat("_AlphaClip", 1f); m.SetFloat("_Cutoff", .45f); m.EnableKeyword("_ALPHATEST_ON");
            m.SetFloat("_Cull", 0f); m.doubleSidedGI = true;
        });
        var bark = MatAsset(d + "M_Ecorce.mat", m => { Lit(m, null, null, .1f); m.SetColor("_BaseColor", new Color(.2f, .15f, .11f)); });
        System.Func<string, Material> pick = n => n.StartsWith("pine") ? bark : leaves;
        var pa = PrefabFrom(d + "Arbuste_a.fbx", d + "Arbuste_a.prefab", pick);
        var pb = PrefabFrom(d + "Arbuste_b.fbx", d + "Arbuste_b.prefab", pick);
        var targets = new List<Transform>();
        var a = GameObject.Find("Zone_Jardin/Environnement/Buissons");
        if (a) foreach (Transform t in a.transform) if (t.name.StartsWith("Modele_Buisson")) targets.Add(t);
        var b = GameObject.Find("Refonte_Visuels/Zone_Jardin/Environnement/Vegetation_Refonte/Sous_Bois");
        if (b) foreach (Transform t in b.transform) if (t.name.StartsWith("Buisson")) targets.Add(t);
        var rnd = new System.Random(912); int n = 0;
        foreach (var t in targets)
        {
            var old = t.Find("Arbuste_Reel"); if (old) Object.DestroyImmediate(old.gameObject);
            var rs = t.GetComponentsInChildren<Renderer>(); if (rs.Length == 0) continue;
            var bb = rs[0].bounds; foreach (var r in rs) bb.Encapsulate(r.bounds);
            foreach (var r in rs) { r.enabled = false; EditorUtility.SetDirty(r); }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(rnd.Next(2) == 0 ? pa : pb);
            go.name = "Arbuste_Reel";
            Vector3 at = new Vector3(bb.center.x, bb.min.y + 3f, bb.center.z);
            var hit = Physics.RaycastAll(at, Vector3.down, 6f, ~0, QueryTriggerInteraction.Ignore).Where(h => !h.collider.transform.IsChildOf(t)).OrderBy(h => h.distance).FirstOrDefault();
            go.transform.position = hit.collider != null ? hit.point - Vector3.up * .03f : new Vector3(bb.center.x, bb.min.y, bb.center.z);
            go.transform.rotation = Quaternion.Euler(0, (float)rnd.NextDouble() * 360f, 0);
            float k = Mathf.Clamp(Mathf.Max(bb.size.x, bb.size.z) / 1.3f, .8f, 1.6f) * (.9f + (float)rnd.NextDouble() * .25f);
            go.transform.localScale = Vector3.one * k;
            go.transform.SetParent(t, true);
            n++;
        }
        Save();
        return $"ok {n} buissons remplacés sur {targets.Count}";
    }

    /// <summary>Feu de camp réaliste : cercle de pierres scanné + bûches en tipi + vraies flammes (particules).</summary>
    public static string FeuScan()
    {
        const string d = "Assets/Props/FeuDeCamp/";
        UrpMaterials(d + "FeuDeCamp_Scan.fbx");
        var mats = new Dictionary<string, Material>();
        foreach (var nm in new[] { "fireplace", "fireplace1", "fireplace2" })
            mats[nm] = MatAsset(d + "M_" + nm + ".mat", m => Lit(m, Tex(d + "Textures/" + nm + ".png"), null, .08f));
        mats["Material"] = MatAsset(d + "M_Buche.mat", m => Lit(m, Tex(d + "Textures/Buche_diffuse.png"), Tex(d + "Textures/Buche_normal.png", true), .1f));
        var pf = PrefabFrom(d + "FeuDeCamp_Scan.fbx", d + "FeuDeCamp_Scan.prefab", n => mats.TryGetValue(n.StartsWith("Mat_") ? n.Substring(4) : n, out var m) ? m : null);

        var fire = GameObject.Find("Zone_Jardin/FeuDeCamp");
        foreach (Transform c in fire.transform)
            if (c.name.StartsWith("Pierre_") || c.name.StartsWith("Buche_") || c.name == "Cendres" || c.name == "Braises")
                foreach (var r in c.GetComponentsInChildren<Renderer>()) { r.enabled = false; EditorUtility.SetDirty(r); }
        var flames = fire.transform.Find("Flammes");
        foreach (var r in flames.GetComponentsInChildren<MeshRenderer>()) { r.enabled = false; EditorUtility.SetDirty(r); }
        var old = fire.transform.Find("Feu_Scan"); if (old) Object.DestroyImmediate(old.gameObject);
        var inst = (GameObject)PrefabUtility.InstantiatePrefab(pf, fire.transform);
        inst.name = "Feu_Scan"; inst.transform.localPosition = new Vector3(0, -.02f, 0); inst.transform.localRotation = Quaternion.identity;

        // texture ronde douce (asset) pour les particules
        const string dotPath = d + "Textures/Particule_Douce.png";
        if (!File.Exists(dotPath))
        {
            var t = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++)
            { float k = Mathf.Clamp01(1f - Vector2.Distance(new Vector2(x, y), new Vector2(31.5f, 31.5f)) / 31.5f); t.SetPixel(x, y, new Color(1, 1, 1, k * k)); }
            File.WriteAllBytes(dotPath, t.EncodeToPNG()); AssetDatabase.ImportAsset(dotPath);
            var ti = (TextureImporter)AssetImporter.GetAtPath(dotPath); ti.alphaIsTransparency = true; ti.SaveAndReimport();
        }
        var dot = AssetDatabase.LoadAssetAtPath<Texture2D>(dotPath);
        Material PMat(string name, bool additive) => MatAsset(d + name + ".mat", m =>
        {
            m.shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            m.SetTexture("_BaseMap", dot); m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", additive ? 2f : 0f);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)(additive ? UnityEngine.Rendering.BlendMode.One : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
            m.SetFloat("_ZWrite", 0f); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.renderQueue = 3000;
        });
        var addMat = PMat("M_Flamme", true); var smokeMat = PMat("M_Fumee", false);
        foreach (var n in new[] { "Particules_Flammes", "Particules_Braises", "Particules_Fumee" }) { var o = flames.Find(n); if (o) Object.DestroyImmediate(o.gameObject); }
        ParticleSystem PS(string name, Material mat)
        {
            var go = new GameObject(name); go.transform.SetParent(flames, false);
            go.transform.localPosition = new Vector3(0, .05f, 0); go.transform.localRotation = Quaternion.Euler(-90, 0, 0);
            var ps = go.AddComponent<ParticleSystem>(); var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var main = ps.main; main.loop = true; main.simulationSpace = ParticleSystemSimulationSpace.World; main.playOnAwake = true;
            return ps;
        }
        Gradient G(Color a, Color b, Color c, float a0, float a1)
        { var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(a, 0), new GradientColorKey(b, .4f), new GradientColorKey(c, 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(a0, .12f), new GradientAlphaKey(a1, .6f), new GradientAlphaKey(0, 1) }); return g; }
        {   // flammes
            var ps = PS("Particules_Flammes", addMat); var m = ps.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(.45f, .85f); m.startSpeed = new ParticleSystem.MinMaxCurve(.4f, .9f);
            m.startSize = new ParticleSystem.MinMaxCurve(.14f, .3f); m.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
            var e = ps.emission; e.rateOverTime = 55;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 8; sh.radius = .16f;
            var c = ps.colorOverLifetime; c.enabled = true; c.color = G(new Color(1, .85f, .45f), new Color(1, .45f, .08f), new Color(.6f, .08f, 0), .9f, .5f);
            var s = ps.sizeOverLifetime; s.enabled = true; s.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.EaseInOut(0, 1, 1, .2f));
            var nz = ps.noise; nz.enabled = true; nz.strength = .25f; nz.frequency = 2.2f; nz.scrollSpeed = 1.2f;
        }
        {   // braises
            var ps = PS("Particules_Braises", addMat); var m = ps.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.4f); m.startSpeed = new ParticleSystem.MinMaxCurve(.6f, 1.6f);
            m.startSize = new ParticleSystem.MinMaxCurve(.012f, .03f); m.startColor = new ParticleSystem.MinMaxGradient(new Color(1, .55f, .15f), new Color(1, .3f, .05f));
            var e = ps.emission; e.rateOverTime = 7;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 18; sh.radius = .18f;
            var nz = ps.noise; nz.enabled = true; nz.strength = .6f; nz.frequency = 1.5f;
            var c = ps.colorOverLifetime; c.enabled = true; c.color = G(Color.white, new Color(1, .6f, .2f), new Color(.5f, .05f, 0), 1, .8f);
        }
        {   // fumée
            var ps = PS("Particules_Fumee", smokeMat); var m = ps.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(3f, 4.5f); m.startSpeed = new ParticleSystem.MinMaxCurve(.35f, .6f);
            m.startSize = new ParticleSystem.MinMaxCurve(.4f, .8f); m.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
            m.startColor = new Color(.16f, .15f, .14f);
            var e = ps.emission; e.rateOverTime = 5;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 10; sh.radius = .12f;
            ps.transform.localPosition = new Vector3(0, .55f, 0);
            var c = ps.colorOverLifetime; c.enabled = true; c.color = G(Color.white, Color.white, Color.white, .35f, .2f);
            var s = ps.sizeOverLifetime; s.enabled = true; s.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, .6f, 1, 2.2f));
            var nz = ps.noise; nz.enabled = true; nz.strength = .3f; nz.frequency = .5f;
        }
        Save();
        return "ok feu " + P(RB(inst.transform).size);
    }

    public static string MatsDe()
    {
        var arg = File.ReadAllText("Temp/bridge_arg.txt").Trim();
        var go = arg.StartsWith("Assets/") ? AssetDatabase.LoadAssetAtPath<GameObject>(arg) : GameObject.Find(arg);
        var sb = new StringBuilder();
        foreach (var r in go.GetComponentsInChildren<Renderer>())
        {
            var mesh = r is SkinnedMeshRenderer sk ? sk.sharedMesh : (r.GetComponent<MeshFilter>() is MeshFilter mf && mf != null ? mf.sharedMesh : null);
            sb.AppendLine($"{r.name} en={r.enabled} sub={(mesh != null ? mesh.subMeshCount : 0)} b={P(r.bounds.size)}");
            foreach (var m in r.sharedMaterials) if (m != null) sb.AppendLine($"  {m.name} {m.shader.name} tex={(m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") != null ? m.GetTexture("_BaseMap").name : "-")} col={(m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor").ToString() : "-")} surf={(m.HasProperty("_Surface") ? m.GetFloat("_Surface") : -1)}");
        }
        return sb.ToString();
    }

    static readonly System.Text.RegularExpressions.Regex ReTableau = new System.Text.RegularExpressions.Regex("Tableau|Cadre|Portrait|Affiche|Peinture", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
    static readonly System.Text.RegularExpressions.Regex RePierre = new System.Text.RegularExpressions.Regex("Pierre|Rocher|Caillou|Rock|Stone|Boulder", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
    static readonly System.Text.RegularExpressions.Regex ReMural = new System.Text.RegularExpressions.Regex("Tableau|Cadre|Portrait|Affiche|Peinture|Miroir|Applique|Horloge|Etagere_Murale|Interrupteur|Lustre|Suspension|Plafonnier|Ampoule|Rideau|Volet|Fenetre|Tag|Papier|Trophee|Tete_|Crucifix|Croix_Murale|Calendrier|Lampe_Plafond|Toile|_Mur|Mural|Pharmacie|Icones|Fusibles|Outils_Abri", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
    static readonly System.Text.RegularExpressions.Regex ReContreMur = new System.Text.RegularExpressions.Regex("Armoire|Commode|Buffet|Biblioth|Etagere|Vaisselier|Bahut|Placard|Meuble|Coffre|Frigo|Cuisini|Chiffonnier|Bureau|Coiffeuse|Dresser|Vitrine|Horloge_Comtoise|Secretaire", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    /// <summary>Objets « posés » : enfants directs des groupes de mobilier / props / déco.</summary>
    static List<Transform> Poses()
    {
        var l = new List<Transform>();
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude))
        {
            var p = t.parent; if (p == null) continue;
            string n = p.name;
            if (!(n.StartsWith("Mobilier") || n == "Refonte_Props" || n.StartsWith("Deco") || n.StartsWith("Objets") || n.StartsWith("Props") || n.StartsWith("Rochers") || n.StartsWith("Pierres"))) continue;
            if (t.GetComponentsInChildren<Renderer>().Any(r => r.enabled)) l.Add(t);
        }
        return l;
    }
    static Bounds VB(Transform t)
    {
        var rs = t.GetComponentsInChildren<Renderer>().Where(r => r.enabled && !(r is ParticleSystemRenderer)).ToArray();
        var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds); return b;
    }
    static bool Mur(Collider c) => c.name.StartsWith("Mur") || c.name.StartsWith("Allege") || c.name.StartsWith("Cloison");
    static float MurDist(Transform self, Vector3 p, Vector3 d, float max = 2f)
    {
        float best = 99f;
        foreach (var h in Physics.RaycastAll(p, d, max, ~0, QueryTriggerInteraction.Ignore))
            if (Mur(h.collider) && !h.collider.transform.IsChildOf(self)) best = Mathf.Min(best, h.distance);
        return best;
    }
    /// <summary>Distance au support sous l'objet (min sur 5 points), en ignorant l'objet lui-même et ses jumeaux.</summary>
    static float Vide(Transform self, Bounds b)
    {
        float best = 99f;
        var pts = new[] { Vector3.zero, new Vector3(.35f, 0, .35f), new Vector3(-.35f, 0, .35f), new Vector3(.35f, 0, -.35f), new Vector3(-.35f, 0, -.35f) };
        foreach (var k in pts)
        {
            var o = new Vector3(b.center.x + k.x * b.size.x, b.min.y + .01f, b.center.z + k.z * b.size.z);
            foreach (var h in Physics.RaycastAll(o, Vector3.down, 3f, ~0, QueryTriggerInteraction.Ignore))
                if (!h.collider.transform.IsChildOf(self) && h.collider.name != self.name) best = Mathf.Min(best, h.distance - .01f);
            // support visible sans collision (tonneau, caisse...) : haut de son volume juste dessous
            foreach (var r in AllRends)
                if (!r.transform.IsChildOf(self) && r.bounds.min.x <= o.x && r.bounds.max.x >= o.x && r.bounds.min.z <= o.z && r.bounds.max.z >= o.z && r.bounds.max.y <= o.y + .03f && r.bounds.size.y > .03f)
                    best = Mathf.Min(best, Mathf.Max(0f, o.y - .01f - r.bounds.max.y));
        }
        return best;
    }

    static Renderer[] AllRends;
    public static string Placement()
    {
        AllRends = Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude).Where(r => r.enabled && !(r is ParticleSystemRenderer)).ToArray();
        bool apply = File.ReadAllText("Temp/bridge_arg.txt").Trim() == "appliquer";
        var sb = new StringBuilder(); int flo = 0, tab = 0, pie = 0, gap = 0;
        var poses = Poses();
        foreach (var t in poses)
        {
            var b = VB(t); string n = t.name;
            // 1) flottants (hors objets muraux / plafond)
            if (!ReMural.IsMatch(n) && b.size.y < 2.5f)
            {
                float v = Vide(t, b);
                if (v > .04f && v < 2.5f) { flo++; sb.AppendLine($"FLOTTE {PathOf(t)} vide={v:F2}"); if (apply) Bouge(t, Vector3.down * v); }
            }
            // 2) tableaux perpendiculaires au mur
            if (ReTableau.IsMatch(n) && b.size.y > .15f)
            {
                var p = b.center; float dx = Mathf.Min(MurDist(t, p, Vector3.right), MurDist(t, p, Vector3.left)), dz = Mathf.Min(MurDist(t, p, Vector3.forward), MurDist(t, p, Vector3.back));
                bool murEnX = dx < dz; // le mur est à l'est/ouest : le tableau doit être fin en X
                float fin = murEnX ? b.size.x : b.size.z, large = murEnX ? b.size.z : b.size.x;
                if (Mathf.Min(dx, dz) < .6f && fin > large && large < .15f) { tab++; sb.AppendLine($"TABLEAU_PERP {PathOf(t)} {P(b.size)}"); if (apply) TourneEtColle(t, murEnX); }
            }
            // 3) pierres sans collision
            if (RePierre.IsMatch(n) && !n.Contains("Feu") && t.parent.name != "FeuDeCamp" && b.size.y > .2f && !t.GetComponentsInChildren<Collider>().Any(c => !c.isTrigger && c.enabled))
            {
                pie++; sb.AppendLine($"PIERRE_SANS_COLLISION {PathOf(t)} {P(b.size)}");
                if (apply) foreach (var mf in t.GetComponentsInChildren<MeshFilter>()) if (mf.GetComponent<Renderer>().enabled) { var mc = mf.gameObject.AddComponent<MeshCollider>(); mc.sharedMesh = mf.sharedMesh; EditorUtility.SetDirty(mf.gameObject); }
            }
            // 4) meubles décollés du mur
            if (ReContreMur.IsMatch(n) && b.size.y > .45f && b.size.y < 3f)
            {
                var p = new Vector3(b.center.x, b.min.y + Mathf.Min(.5f, b.size.y * .5f), b.center.z);
                float e = 9f; Vector3 dir = Vector3.zero;
                foreach (var d in new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right })
                {
                    float g = MurDist(t, p, d) - Mathf.Abs(Vector3.Dot(b.extents, new Vector3(Mathf.Abs(d.x), 0, Mathf.Abs(d.z))));
                    if (g < e) { e = g; dir = d; }
                }
                if (e > .03f && e < .45f) { gap++; sb.AppendLine($"DECOLLE {PathOf(t)} ecart={e:F2} vers {P(dir)}"); if (apply) Bouge(t, dir * (e - .01f)); }
            }
        }
        if (apply) Save();
        return $"{(apply ? "CORRIGÉ" : "RAPPORT")} : {poses.Count} objets ; flottants {flo}, tableaux {tab}, pierres {pie}, décollés {gap}\n" + sb;
    }

    /// <summary>Déplace l'objet et son jumeau (même nom : visuel de la refonte ↔ objet de jeu du blockout).</summary>
    static void Bouge(Transform t, Vector3 delta)
    {
        foreach (var o in Jumeaux(t)) { Undo.RecordObject(o, "placement"); o.position += delta; EditorUtility.SetDirty(o); }
    }
    static IEnumerable<Transform> Jumeaux(Transform t)
    {
        yield return t;
        var c = VB(t).center;
        foreach (var o in Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude))
            if (o != t && o.name == t.name && o.parent != null && o.parent.name.StartsWith("Mobilier") && (o.position - t.position).sqrMagnitude < .25f) yield return o;
    }
    static void TourneEtColle(Transform t, bool murEnX)
    {
        var c = VB(t).center;
        foreach (var o in Jumeaux(t)) { o.RotateAround(c, Vector3.up, 90f); EditorUtility.SetDirty(o); }
        var b = VB(t);
        Vector3 d = murEnX ? (MurDist(t, b.center, Vector3.right) < MurDist(t, b.center, Vector3.left) ? Vector3.right : Vector3.left)
                           : (MurDist(t, b.center, Vector3.forward) < MurDist(t, b.center, Vector3.back) ? Vector3.forward : Vector3.back);
        float g = MurDist(t, b.center, d) - (murEnX ? b.extents.x : b.extents.z);
        if (g > .005f && g < .6f) Bouge(t, d * (g - .005f));
    }

    public static string Coffres()
    {
        AllRends = Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude).Where(r => r.enabled && !(r is ParticleSystemRenderer)).ToArray();
        var sb = new StringBuilder();
        var list = Object.FindObjectsByType<Chest>(FindObjectsInactive.Include).Cast<MonoBehaviour>().Concat(Object.FindObjectsByType<CodeChest>(FindObjectsInactive.Include));
        foreach (var c in list)
        {
            var lid = new SerializedObject(c).FindProperty("lid").objectReferenceValue as Transform;
            if (lid == null && c is CodeChest) lid = c.transform.Find("Couvercle");
            var own = c.GetComponentsInChildren<Renderer>().Where(r => r.enabled).ToArray();
            bool lidVis = lid != null && lid.GetComponentsInChildren<Renderer>().Any(r => r.enabled);
            var col = c.GetComponentsInChildren<Collider>().Where(x => x.enabled).ToArray();
            Bounds b = own.Length > 0 ? VB(c.transform) : new Bounds(c.transform.position, Vector3.one * .5f);
            var twins = AllRends.Where(r => !r.transform.IsChildOf(c.transform) && r.bounds.Intersects(b) && r.bounds.size.magnitude < 2.5f && r.bounds.size.magnitude > .3f).Select(r => PathOf(r.transform)).Take(3);
            float v = own.Length > 0 ? Vide(c.transform, b) : -1;
            sb.AppendLine($"{PathOf(c.transform)} actif={c.gameObject.activeInHierarchy} {c.GetType().Name} lid={(lid ? lid.name : "AUCUN")} lidVisible={lidVis} rendus={own.Length} colliders={col.Length} vide={v:F2} pos={P(c.transform.position)} chevauche=[{string.Join(", ", twins)}]");
        }
        return sb.ToString();
    }

    public static string CoffresPlay()
    {
        var sb = new StringBuilder();
        foreach (var c in Object.FindObjectsByType<Chest>())
        {
            var b = VB(c.transform);
            var over = Physics.OverlapBox(b.center + Vector3.up * .05f, b.extents * .85f, c.transform.rotation, ~0, QueryTriggerInteraction.Ignore)
                .Where(x => !x.transform.IsChildOf(c.transform) && !x.name.StartsWith("Sol") && !(x is TerrainCollider)).Select(x => x.name).Take(3);
            float e = 9f; foreach (var d in new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right }) e = Mathf.Min(e, MurDist(c.transform, b.center, d) - Mathf.Abs(Vector3.Dot(b.extents, new Vector3(Mathf.Abs(d.x), 0, Mathf.Abs(d.z)))));
            var lid = new SerializedObject(c).FindProperty("lid").objectReferenceValue as Transform;
            sb.AppendLine($"{c.name} {P(c.transform.position)} mur={e:F2} sol={b.min.y - c.transform.position.y:F2} chevauche=[{string.Join(",", over)}] lid={lid?.localEulerAngles}");
        }
        var first = Object.FindObjectsByType<Chest>().FirstOrDefault();
        if (first != null) { first.Interact(PlayerController.Local.gameObject); sb.AppendLine("interact sur " + first.name); }
        return sb.ToString();
    }
    public static string CoffreLid()
    {
        return string.Join("\n", Object.FindObjectsByType<Chest>().Select(c => c.name + " lid=" + (new SerializedObject(c).FindProperty("lid").objectReferenceValue as Transform)?.localEulerAngles));
    }

    public static string FaceCoffre()
    {
        var c = Object.FindObjectsByType<Chest>().OrderBy(x => x.transform.position.x).First(x => x.transform.position.y < 1f && Mathf.Abs(x.transform.position.x) < 8f);
        var pc = PlayerController.Local; var cc = pc.GetComponent<CharacterController>();
        Vector3 at = c.transform.position + c.transform.forward * 1.5f;
        cc.enabled = false; pc.transform.SetPositionAndRotation(at, Quaternion.LookRotation(-c.transform.forward)); cc.enabled = true;
        pc.CameraTransform.localRotation = Quaternion.Euler(30, 0, 0);
        return "ok " + c.name + P(c.transform.position);
    }

    /// <summary>Test Play : les 2 personnages face caméra (Temp/bridge_arg.txt = « hold » : Rien/Lampe/Objet ; « lobby » ; « marche »).</summary>
    public static string PersoVue()
    {
        var arg = File.ReadAllText("Temp/bridge_arg.txt").Trim();
        foreach (var o in GameObject.FindObjectsByType<CharacterAnim>().Where(x => x.name.StartsWith("TestPerso"))) Object.DestroyImmediate(o.gameObject);
        var cam = PlayerController.Local.CameraTransform;
        for (int i = 0; i < 2; i++)
        {
            var ca = CharacterAnim.Spawn(i, null); ca.name = "TestPerso" + i;
            Vector3 f = Vector3.ProjectOnPlane(cam.forward, Vector3.up).normalized, r = Vector3.Cross(Vector3.up, f);
            ca.transform.position = PlayerController.Local.transform.position + f * 2.4f + r * (i == 0 ? -.55f : .55f);
            ca.transform.rotation = Quaternion.LookRotation(-f);
            var an = ca.GetComponentInChildren<Animator>();
            if (arg == "lobby") an.SetBool(CharacterAnim.PLobby, true);
            else if (System.Enum.TryParse<CharacterAnim.Hold>(arg, out var h)) ca.SetHold(h);
        }
        PlayerController.Local.CameraTransform.localRotation = Quaternion.Euler(8, 0, 0);
        return "ok";
    }

    /// <summary>Gros plan visage (édition) : Temp/bridge_arg.txt = « Fille|Homme;fichier.png ».</summary>
    public static string Visage()
    {
        var a = File.ReadAllText("Temp/bridge_arg.txt").Trim().Split(';');
        var d = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Personnages/" + a[0] + ".prefab"));
        d.transform.position = new Vector3(0, -50, 0); d.transform.rotation = Quaternion.identity;
        var eye = d.GetComponentsInChildren<Renderer>().First(r => r.name.ToLower().Contains("oeil") || r.name.ToLower().Contains("eye_"));
        var c = eye.bounds.center; var fwd = d.transform.forward;
        File.WriteAllText("Temp/bridge_arg.txt", System.FormattableString.Invariant($"{c.x + fwd.x * .45f},{c.y + .03f},{c.z + fwd.z * .45f};{c.x},{c.y},{c.z};{a[1]};lumiere"));
        var r2 = Shot();
        Object.DestroyImmediate(d);
        return r2 + " oeil=" + P(c) + " fwd=" + P(fwd);
    }

    /// <summary>Yeux de la Fille : iris + pupille peints d'après la géométrie (angle au regard), nouvelle texture par œil.</summary>
    public static string YeuxFille()
    {
        var d = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Personnages/Fille.prefab"));
        d.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        var sb = new StringBuilder();
        foreach (var sk in d.GetComponentsInChildren<SkinnedMeshRenderer>().Where(r => r.name.StartsWith("Oeil")))
        {
            var mesh = new Mesh(); sk.BakeMesh(mesh, true);
            var v = mesh.vertices.Select(x => sk.transform.TransformPoint(x)).ToArray();
            var uv = mesh.uv; var tri = mesh.triangles;
            Vector3 c = Vector3.zero; foreach (var x in v) c += x; c /= v.Length;
            // regard : vers l'avant du personnage (+Z), légèrement vers le bas
            Vector3 gaze = new Vector3(0, -.08f, 1).normalized;
            const int N = 1024; var col = new Color32[N * N];
            var sclera = new Color(.86f, .84f, .8f); var iris = new Color(.46f, .56f, .42f); var irisRim = new Color(.2f, .26f, .18f);
            for (int i = 0; i < N * N; i++) col[i] = sclera;
            for (int t = 0; t < tri.Length; t += 3)
            {
                Vector2 a = uv[tri[t]] * N, b = uv[tri[t + 1]] * N, e = uv[tri[t + 2]] * N;
                Vector3 pa = v[tri[t]] - c, pb = v[tri[t + 1]] - c, pe = v[tri[t + 2]] - c;
                int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, b.x, e.x)) - 1), x1 = Mathf.Min(N - 1, Mathf.CeilToInt(Mathf.Max(a.x, b.x, e.x)) + 1);
                int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, b.y, e.y)) - 1), y1 = Mathf.Min(N - 1, Mathf.CeilToInt(Mathf.Max(a.y, b.y, e.y)) + 1);
                float den = (b.y - e.y) * (a.x - e.x) + (e.x - b.x) * (a.y - e.y); if (Mathf.Abs(den) < 1e-6f) continue;
                for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++)
                {
                    float px = x + .5f, py = y + .5f;
                    float w1 = ((b.y - e.y) * (px - e.x) + (e.x - b.x) * (py - e.y)) / den, w2 = ((e.y - a.y) * (px - e.x) + (a.x - e.x) * (py - e.y)) / den, w3 = 1 - w1 - w2;
                    if (w1 < -.02f || w2 < -.02f || w3 < -.02f) continue;
                    var p = (pa * w1 + pb * w2 + pe * w3).normalized;
                    float ang = Mathf.Acos(Mathf.Clamp(Vector3.Dot(p, gaze), -1, 1));
                    Color k;
                    if (ang < .21f) k = new Color(.02f, .02f, .02f);                               // pupille
                    else if (ang < .52f) k = Color.Lerp(iris, irisRim, Mathf.InverseLerp(.3f, .52f, ang)); // iris, bord plus sombre
                    else if (ang < .57f) k = Color.Lerp(irisRim, sclera, Mathf.InverseLerp(.52f, .57f, ang));
                    else k = Color.Lerp(sclera, sclera * .8f, Mathf.InverseLerp(.9f, 1.6f, ang));   // blanc qui s'ombre vers le fond
                    col[y * N + x] = k;
                }
            }
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false); tex.SetPixels32(col); tex.Apply();
            string side = sk.name.EndsWith("l") ? "g" : "d";
            string path = $"Assets/Personnages/Fille/Fille_Oeil_{side}_iris.png";
            File.WriteAllBytes(path, tex.EncodeToPNG()); AssetDatabase.ImportAsset(path);
            var m = sk.sharedMaterial; m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(path)); m.SetFloat("_Smoothness", .75f); EditorUtility.SetDirty(m);
            sb.AppendLine($"{sk.name} -> {path} ({v.Length} sommets)");
        }
        Object.DestroyImmediate(d);
        AssetDatabase.SaveAssets();
        return sb.ToString();
    }

    public static string Etats()
    {
        var sb = new StringBuilder();
        foreach (var n in CharacterAnim.Characters)
        {
            var an = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Personnages/" + n + ".prefab").GetComponentInChildren<Animator>();
            var ac = an.runtimeAnimatorController as AnimatorController;
            sb.AppendLine($"{n} ctrl={AssetDatabase.GetAssetPath(an.runtimeAnimatorController)} avatar={an.avatar?.name}");
            if (ac == null) { var ov = an.runtimeAnimatorController as AnimatorOverrideController; if (ov != null) { ac = ov.runtimeAnimatorController as AnimatorController; var l = new List<KeyValuePair<AnimationClip, AnimationClip>>(); ov.GetOverrides(l); foreach (var kv in l) if (kv.Value) sb.AppendLine($"  override {kv.Key.name} -> {kv.Value.name}"); } }
            if (ac == null) continue;
            foreach (var layer in ac.layers)
                foreach (var st in layer.stateMachine.states)
                    sb.AppendLine($"  [{layer.name}] {st.state.name} = {(st.state.motion ? st.state.motion.name : "-")}");
        }
        return sb.ToString();
    }

    public static string ClipsIdle()
    {
        var ac = AssetDatabase.LoadAssetAtPath<AnimatorController>("Assets/Personnages/Personnage.controller");
        var src = ac.animationClips.First(c => c.name == "Idle_FoldArms_Loop");
        var path = AssetDatabase.GetAssetPath(src);
        return path + "\n" + string.Join(", ", AssetDatabase.LoadAllAssetsAtPath(path).Concat(AssetDatabase.LoadAllAssetsAtPath("Assets/Personnages/Animations/UAL1_Standard.fbx")).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__")).Select(c => c.name).Where(n => n.Contains("Idle")));
    }

    /// <summary>Salon : bras le long du corps (les bras croisés traversaient le buste) ; Homme : bras écartés du ventre.</summary>
    public static string Membres()
    {
        var sb = new StringBuilder();
        var ac = AssetDatabase.LoadAssetAtPath<AnimatorController>("Assets/Personnages/Personnage.controller");
        var idle = AssetDatabase.LoadAllAssetsAtPath("Assets/Personnages/Animations/UAL1_Standard.fbx").OfType<AnimationClip>().First(c => c.name == "Idle_Loop");
        foreach (var st in ac.layers[0].stateMachine.states) if (st.state.name == "Salon") { st.state.motion = idle; sb.AppendLine("Salon -> Idle_Loop"); }
        EditorUtility.SetDirty(ac);
        var homme = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Personnages/Homme.prefab").GetComponentInChildren<Animator>().avatar;
        var mi = (ModelImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(homme));
        var hd = mi.humanDescription; var bones = hd.human;
        for (int i = 0; i < bones.Length; i++)
            if (bones[i].humanName == "LeftUpperArm" || bones[i].humanName == "RightUpperArm")
            {
                var l = bones[i].limit; l.useDefaultValues = false;
                l.min = new Vector3(-90f, -90f, -40f); l.max = new Vector3(90f, 90f, 100f); l.center = Vector3.zero;
                bones[i].limit = l; sb.AppendLine($"{bones[i].humanName} {bones[i].boneName} bas limité à -40°");
            }
        hd.human = bones; mi.humanDescription = hd; mi.SaveAndReimport();
        AssetDatabase.SaveAssets();
        return sb.ToString() + " importeur " + mi.assetPath;
    }

    public static string YeuxOmbre()
    {
        var sb = new StringBuilder();
        foreach (var n in CharacterAnim.Characters)
        {
            var path = "Assets/Resources/Personnages/" + n + ".prefab";
            var root = PrefabUtility.LoadPrefabContents(path);
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                if (r.name.StartsWith("Oeil") || r.name.StartsWith("eye")) { r.receiveShadows = false; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; sb.Append(n + "/" + r.name + " "); }
            PrefabUtility.SaveAsPrefabAsset(root, path); PrefabUtility.UnloadPrefabContents(root);
        }
        return sb.ToString();
    }

    public static string OeilTete()
    {
        var go = GameObject.Find("TestPerso0"); var an = go.GetComponentInChildren<Animator>();
        var head = an.GetBoneTransform(HumanBodyBones.Head);
        var sb = new StringBuilder($"tete {P(head.position)} fwd={P(head.forward)} up={P(head.up)}\n");
        foreach (var sk in go.GetComponentsInChildren<SkinnedMeshRenderer>().Where(r => r.name.StartsWith("Oeil") || r.name == "Fille_corps"))
        {
            var m = new Mesh(); sk.BakeMesh(m, true); var v = m.vertices.Select(x => sk.transform.TransformPoint(x)).ToArray();
            Vector3 c = Vector3.zero; foreach (var x in v) c += x; c /= v.Length;
            var bw = sk.sharedMesh.boneWeights; var bones = sk.bones;
            var top = bw.GroupBy(w => w.boneIndex0).OrderByDescending(g => g.Count()).Take(2).Select(g => bones[g.Key] ? bones[g.Key].name : "?");
            sb.AppendLine($"{sk.name} centre={P(c)} localTete={P(head.InverseTransformPoint(c))} os={string.Join(",", top)}");
        }
        return sb.ToString();
    }

    /// <summary>Chaufferie utile : la vieille chaudière brûle encore, on peut y allumer sa bougie (2e feu, au fond du sous-sol).</summary>
    public static string Chaudiere()
    {
        var root = GameObject.Find("Zone_SousSol/Mobilier/Chaufferie/Modele_Cuve");
        if (root == null) return "Modele_Cuve introuvable";
        var mesh = root.GetComponentsInChildren<Renderer>().First(r => r.name == "Chaudiere_Mesh");
        var b = mesh.bounds;
        // trappe du foyer : face diagonale -x/-z (le modèle est tourné à 45°), ~0,5 m du centre
        var n = new Vector3(-.707f, 0, -.707f);
        var fire = root.GetComponent<Campfire>(); if (fire == null) fire = root.AddComponent<Campfire>();
        var lt = root.transform.Find("Lueur_Foyer");
        if (lt == null) { lt = new GameObject("Lueur_Foyer").transform; lt.SetParent(root.transform, false); }
        float arg = File.Exists("Temp/bridge_arg.txt") && float.TryParse(File.ReadAllText("Temp/bridge_arg.txt").Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var f) ? f : .75f;
        // face de la trappe : rayons parallèles à -n sur le maillage, on garde la surface la plus en avant
        var mc = mesh.gameObject.AddComponent<MeshCollider>();
        var tg = new Vector3(.707f, 0, -.707f); float y = b.min.y + .45f; var hits = new List<Vector3>();
        for (float o = -1.6f; o <= 1.6f; o += .04f)
            if (mc.Raycast(new Ray(new Vector3(b.center.x, y, b.center.z) + tg * o + n * 3f, -n), out var h, 6f)) hits.Add(h.point);
        Object.DestroyImmediate(mc);
        float front = hits.Max(h => Vector3.Dot(h, n));
        var face = hits.Where(h => Vector3.Dot(h, n) > front - .03f).ToList();
        var fc = face.Aggregate(Vector3.zero, (acc, h) => acc + h) / face.Count;
        lt.position = fc + n * arg;
        var l = lt.GetComponent<Light>(); if (l == null) l = lt.gameObject.AddComponent<Light>();
        l.type = LightType.Point; l.color = new Color(1f, .45f, .15f); l.range = 4.5f; l.shadows = LightShadows.Soft;
        // la Cuve (blockout invisible) bloque déjà le passage : une zone de visée en trigger devant la trappe suffit
        foreach (var old in root.GetComponents<BoxCollider>()) Object.DestroyImmediate(old);
        var zt = root.transform.Find("Trappe_Visee");
        if (zt == null) { zt = new GameObject("Trappe_Visee").transform; zt.SetParent(root.transform, false); }
        zt.SetPositionAndRotation(new Vector3(fc.x, b.min.y + .78f, fc.z) + n * .1f, Quaternion.LookRotation(n));   // toute la face, du sol au-dessus de la chaudière
        var tb = zt.GetComponent<BoxCollider>(); if (tb == null) tb = zt.gameObject.AddComponent<BoxCollider>();
        tb.isTrigger = true; tb.size = new Vector3(.9f, 1.56f, .6f);
        var so = new SerializedObject(fire);
        so.FindProperty("fireLight").objectReferenceValue = l;
        so.FindProperty("lightIntensity").floatValue = 2.4f;
        so.FindProperty("crackleVolume").floatValue = .22f;
        so.FindProperty("crackleDistance").floatValue = 7f;
        so.FindProperty("mainFire").boolValue = false;
        so.FindProperty("fireLabel").stringValue = "Vieille chaudière";
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorSceneManager.MarkSceneDirty(root.scene); Save();
        return $"face {face.Count} pts largeur {(face.Max(h => Vector3.Dot(h, tg)) - face.Min(h => Vector3.Dot(h, tg))):F2} ; chaudière {P(b.center)} taille {P(b.size)} lueur {P(lt.position)} colliders={root.GetComponentsInChildren<Collider>().Length}";
    }

    /// <summary>Play : donne une bougie au joueur local puis rapporte la cible visée et son invite.</summary>
    public static string CibleE()
    {
        var pc = PlayerController.Local; var inv = pc.GetComponent<Inventory>();
        var bougie = AssetDatabase.FindAssets("t:ItemData").Select(g => AssetDatabase.LoadAssetAtPath<ItemData>(AssetDatabase.GUIDToAssetPath(g))).First(d => d.type == ItemType.Candle);
        if (inv.IndexOf(ItemType.Candle) < 0 && inv.IndexOf(ItemType.LitCandle) < 0) inv.SetAt(0, bougie);
        var pi = pc.GetComponent<PlayerInteractor>();
        var t = typeof(PlayerInteractor).GetMethod("FindTarget", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(pi, null) as IInteractable;
        string avant = t != null ? (t as Component).name + " : " + t.Prompt : "aucune cible";
        var cam = Camera.main.transform;
        if (Physics.Raycast(cam.position, cam.forward, out var hh, 3f, ~0, QueryTriggerInteraction.Collide)) avant += $" [rayon touche {hh.collider.name} à {hh.distance:F2} m, cam {P(cam.position)} fwd {P(cam.forward)}]";
        if (t is Campfire) t.Interact(pc.gameObject);
        return avant + $" | après : slot0={inv.GetItem(0)?.type} | Campfire.Instance={Campfire.Instance?.name}";
    }

    /// <summary>Play : état des renderers « miroir seulement » (corps du joueur local) et objet en main.</summary>
    public static string CorpsMiroir()
    {
        var sb = new StringBuilder($"MirrorOnly={MirrorSurface.MirrorOnly.Count} ");
        foreach (var r in MirrorSurface.MirrorOnly.Take(4)) if (r != null) sb.Append($"{r.name}[off={r.forceRenderingOff} en={r.enabled} {P(r.bounds.center)}] ");
        var cam = Camera.main.transform; sb.Append($" cam={P(cam.position)}");
        foreach (var l in cam.GetComponentsInChildren<Light>()) sb.Append($" | {l.name} i={l.intensity:F1} en={l.enabled} urp={(l.TryGetComponent(out UnityEngine.Rendering.Universal.UniversalAdditionalLightData d) ? d.renderingLayers.value.ToString() : "aucun")} rlm={l.renderingLayerMask}");
        var g = GameObject.Find("ObjetEnMain");
        if (g != null) foreach (var r in g.GetComponentsInChildren<Renderer>()) sb.Append($" | main {r.name} {P(r.bounds.center)} taille {P(r.bounds.size)} local {P(cam.InverseTransformPoint(r.bounds.center))}");
        return sb.ToString();
    }

    /// <summary>Play : coupe un réglage du matériau de l'objet en main pour trouver ce qui le blanchit (arg : emission|fill|tout).</summary>
    public static string TestMain()
    {
        var arg = File.ReadAllText("Temp/bridge_arg.txt").Trim();
        var g = GameObject.Find("ObjetEnMain"); var sb = new StringBuilder();
        foreach (var r in g.GetComponentsInChildren<Renderer>())
            foreach (var m in r.materials)
            {
                sb.Append($"{m.name} emMap={(m.GetTexture("_EmissionMap") ? m.GetTexture("_EmissionMap").name : "null")} emCol={m.GetColor("_EmissionColor")} base={(m.GetTexture("_BaseMap") ? m.GetTexture("_BaseMap").name : "null")} ");
                if (arg == "emission") m.DisableKeyword("_EMISSION");
            }
        if (arg == "sonde") foreach (var r in g.GetComponentsInChildren<Renderer>()) { sb.Append($" probe={r.lightProbeUsage} refl={r.reflectionProbeUsage} lm={r.lightmapIndex} amb={RenderSettings.ambientMode}/{RenderSettings.ambientLight}/{RenderSettings.ambientIntensity} "); r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off; r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off; }
        if (arg == "lumieres") foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l.enabled && (l.transform.position - g.transform.position).magnitude < 6f) sb.Append($" [{PathOf(l.transform)} {l.type} i={l.intensity:F1} r={l.range:F1} d={(l.transform.position - g.transform.position).magnitude:F1}]");
        if (arg == "renvoi") { var lr = GameObject.Find("Joueur/LumiereRenvoyee") ?? GameObject.Find("LumiereRenvoyee"); if (lr != null) { var l = lr.GetComponent<Light>(); sb.Append($" renvoi col={l.color} urp={(l.TryGetComponent(out UnityEngine.Rendering.Universal.UniversalAdditionalLightData d) ? d.renderingLayers.value : 0)}"); lr.SetActive(false); } }
        if (arg == "cache") foreach (var r in g.GetComponentsInChildren<Renderer>()) r.forceRenderingOff = true;
        if (arg == "shader") foreach (var r in g.GetComponentsInChildren<Renderer>()) foreach (var m in r.materials) sb.Append($" kw={string.Join("+", m.shaderKeywords)} surf={m.GetFloat("_Surface")} wf={(m.HasProperty("_WorkflowMode") ? m.GetFloat("_WorkflowMode") : -1)} spec={(m.HasProperty("_SpecColor") ? m.GetColor("_SpecColor").ToString() : "-")} met={m.GetFloat("_Metallic")} sm={m.GetFloat("_Smoothness")} rq={m.renderQueue} rlm={r.renderingLayerMask} layer={r.gameObject.layer}");
        if (arg == "lisse0") foreach (var r in g.GetComponentsInChildren<Renderer>()) foreach (var m in r.materials) { m.SetFloat("_Smoothness", 0f); sb.Append($" glossyEnv={Shader.GetGlobalVector("_GlossyEnvironmentColor")} sky={RenderSettings.skybox?.name} refl={RenderSettings.defaultReflectionMode}"); }
        if (arg == "rouge") foreach (var r in g.GetComponentsInChildren<Renderer>()) { var mm = new Material(Shader.Find("Universal Render Pipeline/Lit")); mm.SetColor("_BaseColor", new Color(.5f, .05f, .05f)); r.sharedMaterials = new[] { mm }; sb.Append($" mats={r.sharedMaterials.Length} sub={r.GetComponent<MeshFilter>().sharedMesh.subMeshCount}"); }
        if (arg == "foyer") { var f = GameObject.Find("Lueur_Foyer"); if (f != null) f.SetActive(false); }
        if (arg == "fill") foreach (var l in Camera.main.GetComponentsInChildren<Light>()) l.enabled = false;
        return sb.ToString();
    }

    /// <summary>Play : capture du joueur avec certaines lumières coupées pendant ce seul rendu (arg « Nom1,Nom2;fichier »).</summary>
    public static string ShotSans()
    {
        var a = File.ReadAllText("Temp/bridge_arg.txt").Trim().Split(';');
        var names = a[0].Split(',');
        var off = Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l.enabled && (names.Contains(l.name) || a[0] == "*")).ToList();
        foreach (var l in off) l.enabled = false;
        File.WriteAllText("Temp/bridge_arg.txt", a[1]);
        var r = ShotMain();
        foreach (var l in off) l.enabled = true;
        return r + " coupées : " + string.Join(",", off.Select(l => l.name));
    }

    /// <summary>Sons réels (Resources/Sons) : import mono, longue boucle en streaming ; compare le niveau (RMS) avec le son synthétisé remplacé.</summary>
    public static string SonsImport()
    {
        var sb = new StringBuilder();
        foreach (var g in AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets/Resources/Sons" }))
        {
            var path = AssetDatabase.GUIDToAssetPath(g);
            var imp = (AudioImporter)AssetImporter.GetAtPath(path);
            var st = imp.defaultSampleSettings;
            bool longLoop = path.Contains("/FireCrackle/");
            st.loadType = longLoop ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
            st.compressionFormat = AudioCompressionFormat.Vorbis; st.quality = .7f;
            imp.defaultSampleSettings = st; imp.forceToMono = true; imp.loadInBackground = longLoop;
            imp.SaveAndReimport();
        }
        foreach (Sfx id in System.Enum.GetValues(typeof(Sfx)))
        {
            var files = Resources.LoadAll<AudioClip>("Sons/" + id);
            if (files.Length == 0) continue;
            float synth = Rms(SoundSynth.Get(id, 0));
            sb.AppendLine($"{id}: fichiers={files.Length} rms fichier={files.Average(f => Rms(f)):F3} synthèse={synth:F3} durée={files[0].length:F1}s (synthèse {SoundSynth.Get(id, 0).length:F1}s)");
        }
        return sb.ToString();
    }

    static float Rms(AudioClip c)
    {
        if (c == null || c.loadType == AudioClipLoadType.Streaming) return -1;
        var d = new float[c.samples * c.channels]; if (!c.GetData(d, 0)) return -1;
        double s = 0; foreach (var v in d) s += v * v; return (float)System.Math.Sqrt(s / d.Length);
    }

    /// <summary>Lance les tests EditMode (arg = nom de classe, vide = tous) ; résultat écrit dans Temp/tests_out.txt.</summary>
    public static string Tests()
    {
        var cls = File.Exists("Temp/bridge_arg.txt") ? File.ReadAllText("Temp/bridge_arg.txt").Trim() : "";
        File.WriteAllText("Temp/tests_out.txt", "en cours");
        // scène modifiée : le lanceur de tests ouvrirait une fenêtre « Save ? » qui bloque le pont
        if (Application.isPlaying) return "quitter le Play d'abord";
        UnityEditor.SceneManagement.EditorSceneManager.SaveOpenScenes();
        var api = ScriptableObject.CreateInstance<UnityEditor.TestTools.TestRunner.Api.TestRunnerApi>();
        api.RegisterCallbacks(new TestsRetour());
        var filter = new UnityEditor.TestTools.TestRunner.Api.Filter { testMode = UnityEditor.TestTools.TestRunner.Api.TestMode.EditMode };
        if (cls.Length > 0) filter.groupNames = new[] { "^" + cls + "$|^" + cls + "[.]" };
        api.Execute(new UnityEditor.TestTools.TestRunner.Api.ExecutionSettings(filter));
        return "lancé " + cls;
    }

    class TestsRetour : UnityEditor.TestTools.TestRunner.Api.ICallbacks
    {
        readonly StringBuilder sb = new StringBuilder();
        public void RunStarted(UnityEditor.TestTools.TestRunner.Api.ITestAdaptor t) { }
        public void TestStarted(UnityEditor.TestTools.TestRunner.Api.ITestAdaptor t) { }
        public void TestFinished(UnityEditor.TestTools.TestRunner.Api.ITestResultAdaptor r)
        {
            if (!r.HasChildren) sb.AppendLine($"{r.TestStatus} {r.Test.FullName} {r.Message}");
        }
        public void RunFinished(UnityEditor.TestTools.TestRunner.Api.ITestResultAdaptor r)
        {
            File.WriteAllText("Temp/tests_out.txt", $"FINI réussis={r.PassCount} échecs={r.FailCount} ignorés={r.SkipCount}\n" + sb);
        }
    }

    /// <summary>Play : particules du feu de camp (vivantes, taille, couleur, matériau).</summary>
    public static string FeuParticules()
    {
        var sb = new StringBuilder();
        foreach (var ps in GameObject.Find("Zone_Jardin/FeuDeCamp").GetComponentsInChildren<ParticleSystem>(true))
        {
            var m = ps.main; var r = ps.GetComponent<ParticleSystemRenderer>(); var mat = r.sharedMaterial;
            sb.AppendLine($"{ps.name} vivantes={ps.particleCount} joue={ps.isPlaying} taille={m.startSize.constant:F2}/{m.startSize.constantMax:F2} vie={m.startLifetime.constant:F2}/{m.startLifetime.constantMax:F2} vit={m.startSpeed.constant:F2} col={m.startColor.color} taux={ps.emission.rateOverTime.constant:F0} mat={mat?.name} sh={mat?.shader.name} tex={(mat != null && mat.HasProperty("_BaseMap") && mat.GetTexture("_BaseMap") ? mat.GetTexture("_BaseMap").name : "-")} base={(mat != null && mat.HasProperty("_BaseColor") ? mat.GetColor("_BaseColor").ToString() : "-")} blend={(mat != null && mat.HasProperty("_Blend") ? mat.GetFloat("_Blend") : -1)} surf={(mat != null && mat.HasProperty("_Surface") ? mat.GetFloat("_Surface") : -1)}");
        }
        return sb.ToString();
    }

    /// <summary>Flammes du feu de camp : plus grandes et orangées (cachées par le tipi de bûches, seule une pointe blanche dépassait).</summary>
    public static string FeuFlammes()
    {
        var ps = GameObject.Find("Zone_Jardin/FeuDeCamp").GetComponentsInChildren<ParticleSystem>(true).First(p => p.name == "Particules_Flammes");
        var m = ps.main;
        m.startSize = new ParticleSystem.MinMaxCurve(.34f, .52f);
        m.startLifetime = new ParticleSystem.MinMaxCurve(.6f, 1f);
        m.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, .62f, .22f), new Color(1f, .4f, .1f));
        var e = ps.emission; e.rateOverTime = 70f;
        var col = ps.colorOverLifetime; col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(new Color(1f, .68f, .34f), 0f), new GradientColorKey(new Color(1f, .4f, .1f), .4f), new GradientColorKey(new Color(.8f, .16f, .03f), 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, .1f), new GradientAlphaKey(.75f, .55f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var sh = ps.shape; sh.radius = Mathf.Max(sh.radius, .18f);
        // additif : la flamme doit dépasser 1 (HDR) pour lire « feu » et pas « lueur rouge »
        var mat = ps.GetComponent<ParticleSystemRenderer>().sharedMaterial; mat.SetColor("_BaseColor", new Color(2.4f, 2.1f, 2f)); EditorUtility.SetDirty(mat);
        EditorSceneManager.MarkSceneDirty(ps.gameObject.scene); Save();
        return $"ok forme={sh.shapeType} r={sh.radius:F2} pos={P(ps.transform.position)}";
    }

    /// <summary>Restes de l'ancienne voiture (maquette) : leurs collisions enfermaient le coffre de la nouvelle. Rapporte puis coupe collisions (et rendu s'il reste visible).</summary>
    public static string VieilleVoiture()
    {
        var car = GameObject.Find("Zone_Jardin/Environnement/Decor/Car").transform;
        var sb = new StringBuilder();
        foreach (Transform c in car)
        {
            if (c.name == "Voiture_Epave") continue;
            foreach (var col in c.GetComponentsInChildren<Collider>(true)) { sb.AppendLine($"collider coupé {col.name} {col.GetType().Name}"); Undo.DestroyObjectImmediate(col); }
            foreach (var r in c.GetComponentsInChildren<Renderer>(true)) sb.AppendLine($"rendu {r.name} actif={r.enabled && r.gameObject.activeInHierarchy}");
        }
        EditorSceneManager.MarkSceneDirty(car.gameObject.scene); Save();
        return sb.ToString();
    }

    /// <summary>Play : ouvre un ouvrant par son nom (serrure ignorée), pour le photographier ouvert. arg = nom (ou * = tous).</summary>
    public static string Ouvre()
    {
        var n = File.ReadAllText("Temp/bridge_arg.txt").Trim(); int c = 0;
        foreach (var o in Openable.All.ToArray())
            if ((n == "*" || o.name == n) && !o.IsOpen) { o.requiredKeyId = null; o.Interact(null); c++; }
        return "ouverts " + c;
    }

    /// <summary>Coffre de la voiture après réexport Blender (capot épais, bac agrandi) : tôle rouillée tuilable sur le bac, point de dépôt recalculé.</summary>
    public static string CoffreVoiture()
    {
        const string fbx = "Assets/Props/Jardin/Voiture_Epave/Voiture_Epave.fbx", matPath = "Assets/Props/Jardin/Voiture_Epave/Coffre_Tole.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(mat, matPath);
        }
        mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Monster/Textures/Monster_Iron01_GWC_Cast_Iron_Minor_Rust_BaseColor.jpg"));
        mat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Monster/Textures/Monster_Iron01_GWC_Cast_Iron_Minor_Rust_Normal.jpg"));
        mat.EnableKeyword("_NORMALMAP");
        mat.SetColor("_BaseColor", new Color(.78f, .6f, .5f));   // tôle peinte rongée
        mat.SetFloat("_Smoothness", .15f); mat.SetFloat("_Metallic", 0f);   // métallique = reflet du ciel de nuit = noir
        mat.mainTextureScale = new Vector2(1.5f, 1.5f);
        EditorUtility.SetDirty(mat);
        var imp = (ModelImporter)AssetImporter.GetAtPath(fbx);
        imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Coffre_Tole"), mat);
        // roue de secours (10/12) : pneu craquelé, jante rouillée
        var pneu = MatURP("Roue_Pneu_Use", new Color(.07f, .065f, .06f), .12f);
        var jante = MatURP("Roue_Jante_Rouille", new Color(.42f, .27f, .17f), .2f);
        jante.SetTexture("_BaseMap", mat.GetTexture("_BaseMap")); jante.SetTexture("_BumpMap", mat.GetTexture("_BumpMap")); jante.EnableKeyword("_NORMALMAP"); EditorUtility.SetDirty(jante);
        imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Roue_Pneu"), pneu);
        imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Roue_Jante"), jante);
        AssetDatabase.SaveAssets();
        imp.SaveAndReimport();
        var car = GameObject.Find("Zone_Jardin/Environnement/Decor/Car/Voiture_Epave");
        var bacT = car.GetComponentsInChildren<Transform>(true).First(t => t.name == "Bac_Coffre");
        var bac = bacT.GetComponent<Renderer>().bounds;
        var o = car.GetComponentsInChildren<Openable>(true).First(x => x.name == "Capot");
        var pc = car.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Point_Cle");
        o.storeLocalPoint = pc != null ? car.transform.InverseTransformPoint(pc.position) : car.transform.InverseTransformPoint(new Vector3(bac.center.x, bac.min.y + .01f, bac.center.z));
        o.metal = true; EditorUtility.SetDirty(o);
        EditorSceneManager.MarkSceneDirty(car.scene); Save();
        var hood = car.GetComponentsInChildren<MeshFilter>(true).First(m => m.name == "Capot_Mesh");
        return $"ok bac={P(bac.min)}..{P(bac.max)} mat={bacT.GetComponent<Renderer>().sharedMaterial.name} capot tris={hood.sharedMesh.triangles.Length / 3}";
    }

    /// <summary>Son de pas choisi en plusieurs points (arg = x,y,z;x,y,z...) et ce que touche le rayon.</summary>
    public static string Sols()
    {
        Physics.SyncTransforms();
        var sb = new StringBuilder();
        foreach (var part in File.ReadAllText("Temp/bridge_arg.txt").Trim().Split(';'))
        {
            var f = part.Split(',').Select(x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
            var p = new Vector3(f[0], f[1], f[2]);
            string what = Physics.Raycast(p + Vector3.up * .4f, Vector3.down, out RaycastHit h, 2f, ~0, QueryTriggerInteraction.Ignore) ? PathOf(h.collider.transform) : "rien";
            sb.AppendLine($"{P(p)} -> {SoundManager.StepFor(p)} ({what})");
        }
        return sb.ToString();
    }

    /// <summary>Arbre de la scène sur 3 niveaux, avec le nombre de renderers sous chaque nœud.</summary>
    public static string Arbre()
    {
        var sb = new StringBuilder();
        void Walk(Transform t, int d)
        {
            int n = t.GetComponentsInChildren<Renderer>(true).Length;
            if (n == 0) return;
            sb.AppendLine(new string(' ', d * 2) + t.name + " (" + n + ")");
            if (d < 2) foreach (Transform c in t) Walk(c, d + 1);
        }
        foreach (var r in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects()) Walk(r.transform, 0);
        return sb.ToString();
    }

    // ------------------------------------------------------------ audit des objets (10/12/2026)
    static readonly string[] AuditIgnore = { "Maison_Structure", "Habillage", "Salissures", "Terrain", "Arbres", "Grillage", "Cloture", "Degats_Refonte", "Details_Architecture", "Facade_Refonte", "Herbe", "Chemin", "Portails", "Lumieres", "PointsApparition" };

    static bool Ignored(Transform t)
    {
        for (; t != null; t = t.parent) foreach (var n in AuditIgnore) if (t.name.StartsWith(n)) return true;
        return false;
    }

    static Bounds RB2(Transform t)
    {
        var rs = t.GetComponentsInChildren<Renderer>().Where(r => r.enabled && !(r is ParticleSystemRenderer)).ToArray();
        var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds); return b;
    }

    /// <summary>Objets « racines » à auditer : plus haut ancêtre dont l'ensemble reste plus petit que maxTaille.</summary>
    static List<Transform> RacinesObjets(float maxTaille = 3.2f)
    {
        var set = new HashSet<Transform>();
        foreach (var r in Object.FindObjectsByType<MeshRenderer>())
        {
            if (!r.enabled || !r.gameObject.activeInHierarchy || Ignored(r.transform)) continue;
            var t = r.transform;
            while (t.parent != null && t.parent.GetComponentsInChildren<Renderer>().Length > 0)
            {
                var pb = RB2(t.parent);
                if (Mathf.Max(pb.size.x, pb.size.y, pb.size.z) > maxTaille || t.parent.name.StartsWith("Zone_") || t.parent.name.StartsWith("Refonte") || t.parent.name == "Mobilier" || t.parent.name == "Decor" || t.parent.name == "Pierres" || t.parent.name == "Buissons") break;
                t = t.parent;
            }
            set.Add(t);
        }
        return set.ToList();
    }

    /// <summary>Objets qui flottent (vide sous la base) ou qui rentrent dans les murs. Rapport dans Temp/audit_objets.txt.</summary>
    public static string AuditObjets()
    {
        Physics.SyncTransforms();
        var roots = RacinesObjets();
        var bounds = roots.ToDictionary(t => t, t => RB2(t));
        var flot = new List<(float gap, string line)>();
        var murs = new List<string>();
        foreach (var t in roots)
        {
            var b = bounds[t];
            if (b.size.y < .015f) continue;   // décalcomanies, tapis très plats
            // sous la base : 5 points ; appui = collider (hors soi) ou haut d'un autre objet
            float best = 99f;
            var pts = new[] { Vector2.zero, new Vector2(-.35f, -.35f), new Vector2(.35f, -.35f), new Vector2(-.35f, .35f), new Vector2(.35f, .35f) };
            foreach (var o in pts)
            {
                var p = new Vector3(b.center.x + o.x * b.size.x, b.min.y + Mathf.Min(.25f, b.size.y * .5f), b.center.z + o.y * b.size.z);
                float sup = -99f;
                foreach (var h in Physics.RaycastAll(p, Vector3.down, 3f, ~0, QueryTriggerInteraction.Ignore))
                    if (!h.collider.transform.IsChildOf(t)) sup = Mathf.Max(sup, h.point.y);
                foreach (var kv in bounds)
                {
                    if (kv.Key == t || kv.Key.IsChildOf(t) || t.IsChildOf(kv.Key)) continue;
                    if (p.x < kv.Value.min.x || p.x > kv.Value.max.x || p.z < kv.Value.min.z || p.z > kv.Value.max.z) continue;
                    if (kv.Value.min.y <= b.min.y + .02f && kv.Value.max.y >= b.min.y - .02f) { sup = Mathf.Max(sup, b.min.y); continue; }   // accroché à un autre objet
                    if (kv.Value.max.y <= b.min.y + .05f) sup = Mathf.Max(sup, kv.Value.max.y);
                }
                best = Mathf.Min(best, b.min.y - sup);
            }
            if (best > .06f)
            {
                // accroché au mur ou au plafond ? (tableau, applique, lustre)
                bool mur = Physics.OverlapBox(b.center, b.extents + new Vector3(.08f, -.01f, .08f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore).Any(c => !c.transform.IsChildOf(t) && PathOf(c.transform).Contains("Maison_Structure"));
                bool plafond = Physics.Raycast(new Vector3(b.center.x, b.max.y - .02f, b.center.z), Vector3.up, out RaycastHit up, .25f, ~0, QueryTriggerInteraction.Ignore) && !up.collider.transform.IsChildOf(t);
                if (!mur && !plafond) flot.Add((best, $"FLOTTE {best:F2} m  {PathOf(t)}  base={P(b.min)} taille={P(b.size)}"));
            }
            // dans un mur : la boîte réduite de 6 cm touche encore un mur porteur
            var inner = b.extents - new Vector3(.06f, .06f, .06f);
            if (inner.x > .02f && inner.y > .02f && inner.z > .02f)
            {
                var hits = Physics.OverlapBox(b.center, inner, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore)
                    .Where(c => !c.transform.IsChildOf(t) && (c.name.StartsWith("Mur") || c.name.StartsWith("Cloison") || PathOf(c.transform).Contains("/Mur") || PathOf(c.transform).Contains("/Cloison"))).Select(c => c.name).Distinct().ToArray();
                if (hits.Length > 0) murs.Add($"DANS MUR {PathOf(t)} -> {string.Join(",", hits)} taille={P(b.size)}");
            }
        }
        var sb = new StringBuilder();
        sb.AppendLine($"{roots.Count} objets, {flot.Count} flottants, {murs.Count} dans un mur");
        foreach (var f in flot.OrderByDescending(x => x.gap)) sb.AppendLine(f.line);
        foreach (var m in murs) sb.AppendLine(m);
        File.WriteAllText("Temp/audit_objets.txt", sb.ToString());
        return $"{roots.Count} objets, {flot.Count} flottants, {murs.Count} dans un mur";
    }

    /// <summary>Panoramas éclairés (4 vues) des pièces : arg = nom de pièce ou * ; images dans Captures/audit/.</summary>
    public static string Panos()
    {
        var a = File.ReadAllText("Temp/bridge_arg.txt").Trim();
        var sb = new StringBuilder();
        foreach (var piece in a == "*" ? AuditPieces.Pieces.Keys.ToArray() : a.Split(','))
        {
            AuditPieces.Eclairer(piece);
            sb.AppendLine(AuditPieces.Panorama(piece, 800, 500));
            AuditPieces.Eteindre();
        }
        return sb.ToString();
    }

    /// <summary>Objet sous un pixel d'un panorama : arg = pièce;vue(0-3);x;y (pixels dans l'image 1600x1000 entière). Rayon contre les boîtes des renderers.</summary>
    public static string Pick()
    {
        var a = File.ReadAllText("Temp/bridge_arg.txt").Trim().Split(';');
        var (r, sol) = AuditPieces.Pieces[a[0]];
        float px = float.Parse(a[1], System.Globalization.CultureInfo.InvariantCulture), py = float.Parse(a[2], System.Globalization.CultureInfo.InvariantCulture);
        int vue = (px >= 800 ? 1 : 0) + (py >= 500 ? 2 : 0);
        px %= 800; py %= 500;
        var vues = new[]
        {
            (new Vector3(r.center.x, 0, r.yMin + .35f), Vector3.forward), (new Vector3(r.xMin + .35f, 0, r.center.y), Vector3.right),
            (new Vector3(r.center.x, 0, r.yMax - .35f), Vector3.back), (new Vector3(r.xMax - .35f, 0, r.center.y), Vector3.left),
        };
        var go = new GameObject("Pick") { hideFlags = HideFlags.DontSave }; var cam = go.AddComponent<Camera>();
        cam.fieldOfView = 70f; cam.aspect = 800f / 500f; cam.pixelRect = new Rect(0, 0, 800, 500);
        var rt = new RenderTexture(800, 500, 24); cam.targetTexture = rt;
        var (pos, d) = vues[vue];
        cam.transform.SetPositionAndRotation(pos + Vector3.up * (sol + 1.6f), Quaternion.LookRotation(d) * Quaternion.Euler(14f, 0f, 0f));
        var ray = cam.ScreenPointToRay(new Vector3(px, 500 - py, 0));
        Object.DestroyImmediate(go); Object.DestroyImmediate(rt);
        var hits = new List<(float, string)>();
        var irm = typeof(HandleUtility).GetMethod("IntersectRayMesh", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
        foreach (var rd in Object.FindObjectsByType<Renderer>())
        {
            if (!rd.enabled) continue;
            if (rd is ParticleSystemRenderer || rd.GetComponent<MeshFilter>() == null && !(rd is SkinnedMeshRenderer)) { if (rd.bounds.IntersectRay(ray, out float bd)) hits.Add((bd, $"{bd:F2} m  [boîte {rd.GetType().Name}] {PathOf(rd.transform)} mat={rd.sharedMaterial?.name}")); continue; }
            if (!rd.bounds.IntersectRay(ray)) continue;
            Mesh m = rd is SkinnedMeshRenderer sk ? sk.sharedMesh : rd.GetComponent<MeshFilter>()?.sharedMesh;
            if (m == null) continue;
            var args = new object[] { ray, m, rd.transform.localToWorldMatrix, null };
            if (!(bool)irm.Invoke(null, args)) continue;
            var h = (RaycastHit)args[3];
            int sub = 0; if (m.subMeshCount > 1) for (int i = 0; i < m.subMeshCount; i++) { var sd = m.GetSubMesh(i); if (h.triangleIndex * 3 >= sd.indexStart && h.triangleIndex * 3 < sd.indexStart + sd.indexCount) sub = i; }
            var mats = rd.sharedMaterials;
            hits.Add((h.distance, $"{h.distance:F2} m  {PathOf(rd.transform)}  point={P(h.point)} mat={(sub < mats.Length ? mats[sub]?.name : "?")}"));
        }
        return $"vue {vue} rayon {P(ray.origin)} -> {P(ray.direction)}\n" + string.Join("\n", hits.OrderBy(h => h.Item1).Take(6).Select(h => h.Item2));
    }

    /// <summary>10/12 : planches provisoires (doublons des fenêtres condamnées Blender, ou sur une fenêtre rebouchée) masquées ; télé du salon sortie du mur.</summary>
    public static string CorrigeFenetresTele()
    {
        var sb = new StringBuilder();
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include).Where(t => t.name.StartsWith("PH_FenetreCondamnee")).ToArray())
        {
            foreach (var r in t.GetComponentsInChildren<Renderer>(true)) { Undo.RecordObject(r, "planches"); r.enabled = false; }
            foreach (var c in t.GetComponentsInChildren<Collider>(true)) { Undo.RecordObject(c, "planches"); c.enabled = false; }
            sb.AppendLine("planches masquées " + PathOf(t));
        }
        var salon = GameObject.Find("Zone_Salon/Mobilier").transform;
        var modele = salon.Find("Modele_PH_Tele");
        float dz = (-6.85f + .03f) - RB2(modele).min.z;
        if (dz > 0)
            foreach (var n in new[] { "PH_Tele", "PH_Tele_Ecran", "Modele_PH_Tele", "PH_Tele_Lueur" })
            {
                var t = salon.Find(n); if (t == null) continue;
                Undo.RecordObject(t, "tele"); t.position += new Vector3(0, 0, dz);
            }
        sb.AppendLine($"télé avancée de {dz:F2} m");
        EditorSceneManager.MarkSceneDirty(salon.gameObject.scene); Save();
        return sb.ToString();
    }

    /// <summary>Play : objets interactifs (clés, items, notes, coffres, photos...) qui flottent ou s'enfoncent. Temp/audit_spawn.txt</summary>
    public static string AuditSpawns()
    {
        Physics.SyncTransforms();
        var sb = new StringBuilder(); int n = 0, bad = 0;
        foreach (var mb in Object.FindObjectsByType<MonoBehaviour>())
        {
            if (!(mb is IInteractable) || mb is Door || mb is Openable || mb is LightSwitch || mb is HidingSpot) continue;
            var t = mb.transform;
            if (t.GetComponentInParent<Openable>() != null || Openable.All.Any(o => o.Holds(t.gameObject))) continue;   // rangé dans un meuble
            var rs = t.GetComponentsInChildren<Renderer>().Where(r => r.enabled && !(r is ParticleSystemRenderer)).ToArray();
            if (rs.Length == 0) continue;
            var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            n++;
            float sup = -99f; string on = "rien";
            foreach (var h in Physics.RaycastAll(new Vector3(b.center.x, b.max.y + .02f, b.center.z), Vector3.down, 4f, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance))
                if (!h.collider.transform.IsChildOf(t) && h.point.y <= b.min.y + b.size.y * .6f) { sup = h.point.y; on = PathOf(h.collider.transform); break; }
            float gap = b.min.y - sup;
            if (gap > .03f || gap < -.03f) { bad++; sb.AppendLine($"{(gap > 0 ? "FLOTTE" : "ENFONCÉ")} {gap:F2} m {mb.GetType().Name} {PathOf(t)} base={P(b.min)} sur {on}"); }
        }
        File.WriteAllText("Temp/audit_spawn.txt", $"{n} objets, {bad} mal posés\n" + sb);
        return $"{n} objets, {bad} mal posés";
    }

    /// <summary>Pose un objet sur ce qui est dessous (arg = chemins séparés par ;) : descend jusqu'au premier appui, hors lui-même.</summary>
    public static string Poser()
    {
        Physics.SyncTransforms();
        var sb = new StringBuilder();
        foreach (var path in File.ReadAllText("Temp/bridge_arg.txt").Trim().Split(';'))
        {
            var t = Need(path); var b = RB2(t);
            float sup = -99f;
            foreach (var o in new[] { Vector2.zero, new Vector2(-.3f, -.3f), new Vector2(.3f, .3f), new Vector2(-.3f, .3f), new Vector2(.3f, -.3f) })
                foreach (var h in Physics.RaycastAll(new Vector3(b.center.x + o.x * b.size.x, b.min.y + .3f, b.center.z + o.y * b.size.z), Vector3.down, 3f, ~0, QueryTriggerInteraction.Ignore))
                    if (!h.collider.transform.IsChildOf(t)) sup = Mathf.Max(sup, h.point.y);
            float dy = sup - b.min.y;
            if (Mathf.Abs(dy) < 1f) { Undo.RecordObject(t, "poser"); t.position += Vector3.up * dy; }
            sb.AppendLine($"{path} déplacé de {dy:F3} m");
        }
        EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene()); Save();
        return sb.ToString();
    }

    /// <summary>Décale un objet de la scène : arg = chemin;dx,dy,dz (lignes multiples possibles).</summary>
    public static string Decale()
    {
        var sb = new StringBuilder();
        foreach (var l in File.ReadAllLines("Temp/bridge_arg.txt").Where(l => l.Contains(';')))
        {
            var a = l.Trim().Split(';'); var f = a[1].Split(',').Select(x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
            var t = Need(a[0]); Undo.RecordObject(t, "decale"); t.position += new Vector3(f[0], f[1], f[2]);
            sb.AppendLine($"{a[0]} -> {P(t.position)}");
        }
        EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene()); Save();
        return sb.ToString();
    }

    /// <summary>Formes provisoires encore visibles (primitives Unity ou matériau BO_) : Temp/audit_primitives.txt, groupé par parent.</summary>
    public static string AuditPrimitives()
    {
        var prim = new HashSet<string> { "Cube", "Sphere", "Cylinder", "Capsule", "Plane", "Quad" };
        var lignes = new List<string>();
        foreach (var r in Object.FindObjectsByType<MeshRenderer>())
        {
            if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
            var mf = r.GetComponent<MeshFilter>(); var m = mf ? mf.sharedMesh : null; var mat = r.sharedMaterial;
            bool p = m != null && prim.Contains(m.name), bo = mat != null && mat.name.StartsWith("BO_");
            if (!p && !bo) continue;
            lignes.Add($"{(p ? m.name : "-")}\t{mat?.name}\t{PathOf(r.transform)}\ttaille={P(r.bounds.size)}");
        }
        File.WriteAllLines("Temp/audit_primitives.txt", lignes.OrderBy(l => l.Split('\t')[2]));
        return lignes.Count + " formes provisoires visibles";
    }

    static Material MatURP(string nom, Color c, float lisse, Color? emission = null)
    {
        string path = "Assets/World/Materials/" + nom + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
        m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", lisse);
        if (emission.HasValue) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", emission.Value); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; }
        EditorUtility.SetDirty(m); return m;
    }

    /// <summary>10/12 : interrupteurs (cube jaune) remplacés par une plaque en bakélite ivoire + bouton rond + petit voyant ; ampoules (sphère blanche de 15 cm) réduites à une vraie ampoule en verre.</summary>
    public static string InterrupteursAmpoules()
    {
        var sb = new StringBuilder();
        var plaque = MatURP("Interrupteur_Bakelite", new Color(.72f, .66f, .55f), .5f);
        var bouton = MatURP("Interrupteur_Bouton", new Color(.16f, .1f, .06f), .7f);
        var voyant = MatURP("Interrupteur_Voyant", new Color(.9f, .5f, .15f), .8f, new Color(3.2f, 1.5f, .4f));
        foreach (var ls in Object.FindObjectsByType<LightSwitch>(FindObjectsInactive.Include))
        {
            var t = ls.transform;
            var old = t.parent.Find(t.name + "_Visuel"); if (old != null) Object.DestroyImmediate(old.gameObject);
            // axe le plus fin du cube = normale du mur ; le côté qui touche un mur est l'arrière
            var axes = new[] { t.right * t.lossyScale.x, t.up * t.lossyScale.y, t.forward * t.lossyScale.z };
            var n = axes.OrderBy(a => a.magnitude).First().normalized;
            Physics.SyncTransforms();
            bool murDevant = Physics.Raycast(t.position, n, .2f, ~0, QueryTriggerInteraction.Ignore) && !Physics.Raycast(t.position, -n, .2f, ~0, QueryTriggerInteraction.Ignore);
            if (murDevant) n = -n;
            float epais = axes.Min(a => a.magnitude);
            var root = new GameObject(t.name + "_Visuel").transform;
            Undo.RegisterCreatedObjectUndo(root.gameObject, "inter");
            root.SetParent(t.parent, false);
            root.SetPositionAndRotation(t.position - n * (epais / 2f), Quaternion.LookRotation(n, Vector3.up));   // dos collé au mur
            GameObject Piece(PrimitiveType pt, string nom, Vector3 lp, Vector3 sc, Quaternion r, Material m)
            {
                var g = GameObject.CreatePrimitive(pt); g.name = nom; Object.DestroyImmediate(g.GetComponent<Collider>());
                g.transform.SetParent(root, false); g.transform.localPosition = lp; g.transform.localScale = sc; g.transform.localRotation = r;
                var rd = g.GetComponent<MeshRenderer>(); rd.sharedMaterial = m; rd.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                return g;
            }
            Piece(PrimitiveType.Cube, "Plaque", new Vector3(0, 0, .006f), new Vector3(.08f, .08f, .012f), Quaternion.identity, plaque);
            Piece(PrimitiveType.Cylinder, "Bouton", new Vector3(0, -.004f, .018f), new Vector3(.024f, .006f, .024f), Quaternion.Euler(90, 0, 0), bouton);
            Piece(PrimitiveType.Cube, "Manette", new Vector3(0, .006f, .024f), new Vector3(.007f, .016f, .008f), Quaternion.Euler(-20, 0, 0), bouton);
            Piece(PrimitiveType.Sphere, "Voyant", new Vector3(0, .029f, .013f), Vector3.one * .01f, Quaternion.identity, voyant);
            var r0 = t.GetComponent<MeshRenderer>(); if (r0 != null) { Undo.RecordObject(r0, "inter"); r0.enabled = false; }
            sb.AppendLine($"{PathOf(t)} normale={P(n)}");
            // ampoules : la sphère sous chaque lumière
            if (ls.lights != null)
                foreach (var l in ls.lights)
                {
                    if (l == null) continue;
                    var amp = l.transform.Find("Ampoule"); if (amp == null) continue;
                    var mf = amp.GetComponent<MeshFilter>(); if (mf == null || mf.sharedMesh == null || mf.sharedMesh.name != "Sphere") continue;
                    if (amp.lossyScale.x < .1f) continue;   // déjà fait
                    Undo.RecordObject(amp, "amp");
                    float haut = amp.GetComponent<Renderer>().bounds.max.y;
                    amp.localScale = new Vector3(.065f, .085f, .065f);
                    amp.position += Vector3.up * (haut - amp.GetComponent<Renderer>().bounds.max.y);
                }
        }
        var ba = AssetDatabase.LoadAssetAtPath<Material>("Assets/World/Materials/BO_Ampoule.mat");
        if (ba != null) { ba.SetColor("_BaseColor", new Color(.62f, .58f, .5f)); ba.SetFloat("_Smoothness", .9f); EditorUtility.SetDirty(ba); }
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene()); Save();
        return sb.ToString();
    }

    /// <summary>10/12 : interrupteurs enfoncés dans les murs de la refonte (cuisine : 15 cm dans le mur). Chaque interrupteur est plaqué
    /// sur la face du mur côté pièce (côté de la lumière qu'il commande). arg "voir" = rapport seul.</summary>
    public static string RecaleInterrupteurs()
    {
        bool voir = File.Exists("Temp/bridge_arg.txt") && File.ReadAllText("Temp/bridge_arg.txt").Trim() == "voir";
        Physics.SyncTransforms();
        var sb = new StringBuilder();
        foreach (var ls in Object.FindObjectsByType<LightSwitch>(FindObjectsInactive.Include))
        {
            var t = ls.transform; var own = t.GetComponent<Collider>();
            var l0 = ls.lights?.FirstOrDefault(l => l != null);
            Vector3 versPiece = l0 != null ? l0.transform.position - t.position : -t.forward; versPiece.y = 0;
            Vector3 best = Vector3.zero; float bestD = 99f; Vector3 bestHit = Vector3.zero;
            // on garde l'orientation d'origine (axe le plus fin du cube) : sinon un chambranle voisin passe pour le mur
            var fin = new[] { t.right * t.lossyScale.x, t.up * t.lossyScale.y, t.forward * t.lossyScale.z }.OrderBy(v => v.magnitude).First().normalized;
            fin = Mathf.Abs(fin.x) > Mathf.Abs(fin.z) ? new Vector3(Mathf.Sign(fin.x), 0, 0) : new Vector3(0, 0, Mathf.Sign(fin.z));
            foreach (var ax in new[] { fin, -fin })
            {
                if (Vector3.Dot(ax, versPiece) < -.05f) continue;    // jamais vers l'extérieur de la pièce
                // depuis 1,2 m dans la pièce, on revient vers l'interrupteur : la face du mur la plus proche
                var o = t.position + ax * 1.2f;
                // contre les murs VISIBLES (les collisions du blockout ne suivent pas toujours la refonte)
                float d = RayonVisible(new Ray(o, -ax), 1.6f, r => r.transform.IsChildOf(t) || r.transform.name.StartsWith(t.name));
                if (d < 0) continue;
                float ecart = 1.2f - d;   // >0 : la face est devant l'interrupteur (il est enfoncé)
                if (Mathf.Abs(ecart) < Mathf.Abs(bestD)) { bestD = ecart; best = ax; }
            }
            if (best == Vector3.zero) { sb.AppendLine($"?? {t.name} pas de mur trouvé"); continue; }
            float ep = .03f;
            var cible = new Vector3(t.position.x, t.position.y, t.position.z) + best * (bestD + ep / 2f);
            // coin : l'interrupteur ne doit pas rentrer dans le mur perpendiculaire (côté pièce), 12 cm de marge
            System.Func<Renderer, bool> ex = r => r.transform.IsChildOf(t) || r.transform.name.StartsWith(t.name);
            foreach (var pp in new[] { Vector3.Cross(best, Vector3.up), -Vector3.Cross(best, Vector3.up) })
            {
                if (Vector3.Dot(pp, versPiece) <= .3f) continue;
                var q = cible + best * .05f;
                float dd = RayonVisible(new Ray(q + pp * .8f, -pp), .8f, ex);
                if (dd < 0) continue;
                float recul = (.8f - dd) + .12f;      // distance entre la face du mur et le centre, + marge
                if (recul > 0f && recul < .35f) { cible += pp * recul; sb.Append($"   [coin : décalé de {recul:F2} m]"); }
            }
            sb.AppendLine($"{t.name} face={P(best)} écart={bestD:F3} m -> {P(cible)}");
            if (voir || Mathf.Abs(bestD + ep / 2f) < .004f) continue;
            Undo.RecordObject(t, "recale");
            t.SetPositionAndRotation(cible, Quaternion.LookRotation(best, Vector3.up));
            t.localScale = new Vector3(.08f, .12f, .03f);
        }
        if (!voir) { EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene()); Save(); }
        return sb.ToString();
    }

    /// <summary>Distance au premier triangle visible touché (renderers maillés actifs), -1 sinon.</summary>
    static float RayonVisible(Ray ray, float max, System.Func<Renderer, bool> exclu)
    {
        var irm = typeof(HandleUtility).GetMethod("IntersectRayMesh", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
        float best = -1f;
        foreach (var rd in Object.FindObjectsByType<MeshRenderer>())
        {
            if (!rd.enabled || exclu(rd) || rd.sharedMaterial == null || rd.sharedMaterial.name.StartsWith("Verre")) continue;
            if (!rd.bounds.IntersectRay(ray, out float bd) || bd > max) continue;
            var m = rd.GetComponent<MeshFilter>()?.sharedMesh; if (m == null) continue;
            var args = new object[] { ray, m, rd.transform.localToWorldMatrix, null };
            if (!(bool)irm.Invoke(null, args)) continue;
            float d = ((RaycastHit)args[3]).distance;
            if (d <= max && (best < 0 || d < best)) best = d;
        }
        return best;
    }

    /// <summary>Play : planche de gros plans des objets interactifs ramassables (4x4, 400x250 chacun) -> Captures/audit/planche_objets.png + légende.</summary>
    public static string PlancheObjets()
    {
        var items = Object.FindObjectsByType<MonoBehaviour>().Where(mb => mb is IInteractable && !(mb is Door) && !(mb is Openable) && !(mb is LightSwitch) && !(mb is HidingSpot))
            .GroupBy(mb => mb.GetType().Name).SelectMany(g => g.Take(2)).Take(16).ToList();
        int w = 400, h = 250;
        var feuille = new Texture2D(w * 4, h * 4, TextureFormat.RGB24, false);
        var go = new GameObject("CamPlanche") { hideFlags = HideFlags.DontSave }; var cam = go.AddComponent<Camera>(); cam.fieldOfView = 40; cam.nearClipPlane = .02f;
        var lg = new GameObject("LumPlanche") { hideFlags = HideFlags.DontSave }; var li = lg.AddComponent<Light>(); li.type = LightType.Point; li.range = 4; li.intensity = 3;
        var rt = new RenderTexture(w, h, 24); cam.targetTexture = rt; var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        var leg = new StringBuilder();
        for (int i = 0; i < items.Count; i++)
        {
            var rs = items[i].GetComponentsInChildren<Renderer>().Where(r => r.enabled && !(r is ParticleSystemRenderer)).ToArray();
            Bounds b = rs.Length > 0 ? rs[0].bounds : new Bounds(items[i].transform.position, Vector3.one * .3f);
            foreach (var r in rs) b.Encapsulate(r.bounds);
            float dist = Mathf.Max(.35f, b.extents.magnitude * 3.2f);
            var dir = (new Vector3(.6f, .55f, -.6f)).normalized;
            // cherche un angle libre (sans mur entre la caméra et l'objet)
            foreach (var d in new[] { new Vector3(.6f, .55f, -.6f), new Vector3(-.6f, .55f, -.6f), new Vector3(.6f, .55f, .6f), new Vector3(-.6f, .55f, .6f), new Vector3(0, 1, -.2f) })
                if (!Physics.Raycast(b.center, d.normalized, dist, ~0, QueryTriggerInteraction.Ignore)) { dir = d.normalized; break; }
            cam.transform.position = b.center + dir * dist; cam.transform.LookAt(b.center);
            lg.transform.position = cam.transform.position + Vector3.up * .2f;
            cam.Render(); RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
            feuille.SetPixels((i % 4) * w, (3 - i / 4) * h, w, h, tex.GetPixels());
            leg.AppendLine($"{i}: {items[i].GetType().Name} {PathOf(items[i].transform)} taille={P(b.size)}");
        }
        RenderTexture.active = null; feuille.Apply();
        File.WriteAllBytes("Captures/audit/planche_objets.png", feuille.EncodeToPNG());
        Object.DestroyImmediate(go); Object.DestroyImmediate(lg); Object.DestroyImmediate(rt);
        return leg.ToString();
    }

    /// <summary>10/12 : le collier héritait de l'échelle du prefab de la croix (0,06 x 0,30 x 0,04) : écrasé à 1 x 4 cm. Échelle 1, collier de 13 cm.</summary>
    public static string CollierTaille()
    {
        const string path = "Assets/World/Prefabs/Items/Collier_Rouge.prefab";
        var root = PrefabUtility.LoadPrefabContents(path);
        var sb = new StringBuilder($"avant racine sc={P(root.transform.localScale)} ");
        root.transform.localScale = Vector3.one;
        var model = root.GetComponentInChildren<MeshRenderer>(true).transform;
        while (model.parent != root.transform) model = model.parent;   // enfant direct qui porte le collier
        var b = RB(model); float k = .13f / Mathf.Max(b.size.x, b.size.y, b.size.z);
        if (Mathf.Abs(k - 1f) > .1f) { model.localScale *= k; b = RB(model); }
        var bc = root.GetComponent<BoxCollider>();
        bc.center = root.transform.InverseTransformPoint(b.center); bc.size = b.size + Vector3.one * .03f;
        sb.Append($"modèle x{k:F3} taille={P(b.size)}");
        PrefabUtility.SaveAsPrefabAsset(root, path); PrefabUtility.UnloadPrefabContents(root);
        // l'instance du lit : repose sur le lit
        var inst = GameObject.Find("Zone_Etage2/Mobilier/Collier_Rouge");
        if (inst != null)
        {
            inst.transform.localScale = Vector3.one;
            PrefabUtility.RevertObjectOverride(inst.transform, InteractionMode.AutomatedAction);
            Physics.SyncTransforms();
            var hits = Physics.RaycastAll(new Vector3(inst.transform.position.x, inst.transform.position.y + 1f, inst.transform.position.z), Vector3.down, 3f, ~0, QueryTriggerInteraction.Ignore)
                .Where(h => !h.collider.transform.IsChildOf(inst.transform)).OrderBy(h => h.distance).ToArray();
            if (hits.Length > 0) inst.transform.position += Vector3.up * (hits[0].point.y - RB(inst.transform).min.y);
            sb.Append($" instance {P(RB(inst.transform).size)} sur {(hits.Length > 0 ? hits[0].collider.name : "?")}");
            EditorSceneManager.MarkSceneDirty(inst.scene); Save();
        }
        return sb.ToString();
    }

    /// <summary>Le collier posé à plat sur le lit (il tenait debout sur la tranche).</summary>
    public static string CollierAPlat()
    {
        var inst = GameObject.Find("Zone_Etage2/Mobilier/Collier_Rouge").transform;
        Undo.RecordObject(inst, "collier");
        var b = RB(inst); var thin = b.size.x < b.size.z ? Vector3.forward : Vector3.right;
        inst.rotation = Quaternion.Euler(90f, 35f, 0f);
        Physics.SyncTransforms();
        var hits = Physics.RaycastAll(inst.position + Vector3.up, Vector3.down, 3f, ~0, QueryTriggerInteraction.Ignore).Where(h => !h.collider.transform.IsChildOf(inst)).OrderBy(h => h.distance).ToArray();
        if (hits.Length > 0) inst.position += Vector3.up * (hits[0].point.y - RB(inst).min.y);
        EditorSceneManager.MarkSceneDirty(inst.gameObject.scene); Save();
        return $"taille={P(RB(inst).size)} pos={P(inst.position)}";
    }

    /// <summary>Collier : rouge plastique brillant -> cuir rouge sombre usé, médaille en laiton terni.</summary>
    public static string CollierCuir()
    {
        var cuir = MatURP("Collier_Cuir_Use", new Color(.36f, .055f, .045f), .28f);
        var laiton = MatURP("Collier_Laiton_Terni", new Color(.52f, .42f, .24f), .45f);
        laiton.SetFloat("_Metallic", .6f); EditorUtility.SetDirty(laiton); AssetDatabase.SaveAssets();
        const string path = "Assets/World/Prefabs/Items/Collier_Rouge.prefab";
        var root = PrefabUtility.LoadPrefabContents(path);
        int n = 0;
        foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
        {
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
                if (mats[i] != null) { mats[i] = mats[i].name.Contains("Laiton") ? laiton : cuir; n++; }
            r.sharedMaterials = mats;
        }
        PrefabUtility.SaveAsPrefabAsset(root, path); PrefabUtility.UnloadPrefabContents(root);
        return n + " matériaux remplacés";
    }

    /// <summary>Tous les colliders traversés par un rayon : arg = origine;cible</summary>
    public static string RayonTout()
    {
        var a = File.ReadAllText("Temp/bridge_arg.txt").Trim().Split(';');
        Vector3 V(string s) { var f = s.Split(',').Select(x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray(); return new Vector3(f[0], f[1], f[2]); }
        Physics.SyncTransforms();
        var o = V(a[0]); var d = V(a[1]) - o;
        return string.Join("\n", Physics.RaycastAll(o, d.normalized, d.magnitude + .3f, ~0, QueryTriggerInteraction.Collide).OrderBy(h => h.distance)
            .Select(h => $"{h.distance:F2} m {PathOf(h.collider.transform)} [{h.collider.GetType().Name}{(h.collider.isTrigger ? " trigger" : "")}] point={P(h.point)} couche={LayerMask.LayerToName(h.collider.gameObject.layer)}"));
    }

    /// <summary>Play : hauteur réelle des yeux du joueur (échelle, caméra).</summary>
    public static string Yeux()
    {
        var pc = Object.FindFirstObjectByType<PlayerController>();
        var cam = pc.GetComponentInChildren<Camera>().transform;
        var cc = pc.GetComponent<CharacterController>();
        return $"échelle={P(pc.transform.lossyScale)} pieds={pc.transform.position.y - cc.height * pc.transform.lossyScale.y / 2f + cc.center.y * pc.transform.lossyScale.y:F2} cam y={cam.position.y:F2} cam local={P(cam.localPosition)} hauteur cc={cc.height:F2}";
    }

    /// <summary>Play : d'où voit-on un objet (arg = chemin) à hauteur d'yeux du joueur ? Cercle de points autour, rayon 0,8 à 2 m.</summary>
    public static string VuDOu()
    {
        var t = Need(File.ReadAllText("Temp/bridge_arg.txt").Trim()); Physics.SyncTransforms();
        var c = RB(t).center; var sb = new StringBuilder(); int ok = 0, tot = 0;
        for (float r = .8f; r <= 2.01f; r += .4f)
            for (int a = 0; a < 360; a += 20)
            {
                var foot = c + Quaternion.Euler(0, a, 0) * Vector3.forward * r; foot.y = .04f;
                if (Physics.CheckCapsule(foot + Vector3.up * .3f, foot + Vector3.up * 1.1f, .25f, ~0, QueryTriggerInteraction.Ignore)) continue;   // on ne tient pas là
                tot++;
                var eye = foot + Vector3.up * 1.12f;
                bool vu = Physics.Raycast(eye, (c - eye).normalized, out var h, 3f, ~0, QueryTriggerInteraction.Collide) && h.collider.transform.IsChildOf(t);
                if (vu) { ok++; sb.Append($"{a}°/{r:F1} "); }
            }
        return $"{ok}/{tot} points libres voient l'objet : {sb}";
    }

    /// <summary>Play : vue du joueur (lampe torche, lumières de la pièce allumées par ses interrupteurs) dans chaque pièce, 4 directions.
    /// arg = pièces séparées par , ou * -> Captures/audit/jeu_<pièce>.png</summary>
    public static string TourJeu()
    {
        var arg = File.ReadAllText("Temp/bridge_arg.txt").Trim();
        var noms = arg == "*" ? AuditPieces.Pieces.Keys.ToArray() : arg.Split(',');
        var pc = PlayerController.Local; var cc = pc.GetComponent<CharacterController>();
        var camT = pc.CameraTransform; var cam = camT.GetComponent<Camera>();
        var pitchF = typeof(PlayerController).GetField("pitch", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        // lumières allumées comme un joueur qui a trouvé les interrupteurs
        foreach (var ls in Object.FindObjectsByType<LightSwitch>()) if (!ls.IsOn) ls.Interact(null);
        var fl = pc.GetComponentInChildren<Flashlight>();
        int w = 640, h = 360; var rt = new RenderTexture(w, h, 24); var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        var sb = new StringBuilder();
        foreach (var n in noms)
        {
            var (r, sol) = AuditPieces.Pieces[n];
            var feuille = new Texture2D(w * 2, h * 2, TextureFormat.RGB24, false);
            var vues = new[] { (new Vector3(r.center.x, 0, r.yMin + .5f), 0f), (new Vector3(r.xMin + .5f, 0, r.center.y), 90f), (new Vector3(r.center.x, 0, r.yMax - .5f), 180f), (new Vector3(r.xMax - .5f, 0, r.center.y), 270f) };
            for (int i = 0; i < 4; i++)
            {
                var (p, yaw) = vues[i];
                cc.enabled = false; pc.transform.SetPositionAndRotation(new Vector3(p.x, sol + .7f, p.z), Quaternion.Euler(0, yaw, 0)); cc.enabled = true;
                pitchF.SetValue(pc, 12f); camT.localRotation = Quaternion.Euler(12f, 0, 0);
                var old = cam.targetTexture; cam.targetTexture = rt; cam.Render(); cam.targetTexture = old;
                RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply(); RenderTexture.active = null;
                feuille.SetPixels((i % 2) * w, (1 - i / 2) * h, w, h, tex.GetPixels());
            }
            feuille.Apply();
            File.WriteAllBytes($"Captures/audit/jeu_{n}.png", feuille.EncodeToPNG());
            sb.Append(n + " ");
        }
        Object.DestroyImmediate(rt);
        return $"lampe={(fl != null && fl.IsOn)} {sb}";
    }

    /// <summary>Matériaux très métalliques sans carte de métal (noirs la nuit : ils ne reflètent qu'un ciel sombre). Temp/audit_metal.txt</summary>
    public static string AuditMetal()
    {
        var vus = new Dictionary<Material, List<string>>();
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include))
            foreach (var m in r.sharedMaterials)
            {
                if (m == null) continue;
                string pm = m.HasProperty("_Metallic") ? "_Metallic" : m.HasProperty("metallicFactor") ? "metallicFactor" : null;
                if (pm == null) continue;
                bool carte = (m.HasProperty("_MetallicGlossMap") && m.GetTexture("_MetallicGlossMap") != null) || (m.HasProperty("metallicRoughnessTexture") && m.GetTexture("metallicRoughnessTexture") != null);
                float met = m.GetFloat(pm);
                if (met < .5f || carte) continue;
                if (!vus.TryGetValue(m, out var l)) vus[m] = l = new List<string>();
                if (l.Count < 3) l.Add(PathOf(r.transform));
            }
        var lignes = vus.Select(kv => $"{kv.Key.name}\tmet={kv.Key.GetFloat("_Metallic"):F2} lisse={(kv.Key.HasProperty("_Smoothness") ? kv.Key.GetFloat("_Smoothness") : -1):F2} sh={kv.Key.shader.name} {AssetDatabase.GetAssetPath(kv.Key)}\t{string.Join(" | ", kv.Value)}");
        File.WriteAllLines("Temp/audit_metal.txt", lignes);
        return vus.Count + " matériaux";
    }

    /// <summary>Play : 4 vues joueur (lampe) depuis des points (arg = x,z;x,z... ; vide = position actuelle) -> Captures/audit/vues_<i>.png</summary>
    public static string Vues()
    {
        var pc = PlayerController.Local; var cc = pc.GetComponent<CharacterController>();
        var camT = pc.CameraTransform; var cam = camT.GetComponent<Camera>();
        var pitchF = typeof(PlayerController).GetField("pitch", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var arg = File.ReadAllText("Temp/bridge_arg.txt").Trim();
        var pts = arg.Length == 0 ? new List<Vector2> { new Vector2(pc.transform.position.x, pc.transform.position.z) }
            : arg.Split(';').Select(q => { var f = q.Split(',').Select(x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray(); return new Vector2(f[0], f[1]); }).ToList();
        int w = 640, h = 360; var rt = new RenderTexture(w, h, 24); var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        var sb = new StringBuilder();
        for (int k = 0; k < pts.Count; k++)
        {
            float y = Physics.Raycast(new Vector3(pts[k].x, 20f, pts[k].y), Vector3.down, out var g, 40f, ~0, QueryTriggerInteraction.Ignore) ? g.point.y : 0f;
            var feuille = new Texture2D(w * 2, h * 2, TextureFormat.RGB24, false);
            for (int i = 0; i < 4; i++)
            {
                cc.enabled = false; pc.transform.SetPositionAndRotation(new Vector3(pts[k].x, y + .7f, pts[k].y), Quaternion.Euler(0, i * 90f, 0)); cc.enabled = true;
                pitchF.SetValue(pc, 8f); camT.localRotation = Quaternion.Euler(8f, 0, 0);
                var old = cam.targetTexture; cam.targetTexture = rt; cam.Render(); cam.targetTexture = old;
                RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply(); RenderTexture.active = null;
                feuille.SetPixels((i % 2) * w, (1 - i / 2) * h, w, h, tex.GetPixels());
            }
            feuille.Apply(); File.WriteAllBytes($"Captures/audit/vues_{k}.png", feuille.EncodeToPNG());
            sb.Append($"{k}:({pts[k].x:F1},{y:F2},{pts[k].y:F1}) ");
        }
        Object.DestroyImmediate(rt);
        return sb.ToString();
    }

    /// <summary>Planche des prefabs d'objets (édition) : chacun posé à y=60 sur une dalle, gros plan éclairé -> Captures/audit/planche_prefabs.png</summary>
    public static string PlanchePrefabs()
    {
        var chemins = new[] { "Items/BoissonEndurance", "Items/Bougie", "Items/BougieAllumee", "Items/Croix", "Items/Mine", "Items/PiegeALoup", "Items/Collier_Rouge", "Cle", "Cle_Voiture", "CoffreACode", "Coffre", "NoteCode" };
        int w = 400, h = 300; var feuille = new Texture2D(w * 4, h * 3, TextureFormat.RGB24, false);
        var go = new GameObject("CamPP") { hideFlags = HideFlags.DontSave }; var cam = go.AddComponent<Camera>(); cam.fieldOfView = 35; cam.nearClipPlane = .01f;
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.05f, .05f, .06f);
        var lg = new GameObject("LumPP") { hideFlags = HideFlags.DontSave }; var li = lg.AddComponent<Light>(); li.type = LightType.Spot; li.spotAngle = 60; li.range = 6; li.intensity = 4;
        var sol = GameObject.CreatePrimitive(PrimitiveType.Cube); sol.hideFlags = HideFlags.DontSave; sol.transform.position = new Vector3(0, 59.95f, 0); sol.transform.localScale = new Vector3(3, .1f, 3);
        sol.GetComponent<Renderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/World/Materials/BO_Sol.mat");
        var rt = new RenderTexture(w, h, 24); cam.targetTexture = rt; var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        var sb = new StringBuilder();
        for (int i = 0; i < chemins.Length; i++)
        {
            var pf = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/World/Prefabs/" + chemins[i] + ".prefab"); if (pf == null) { sb.Append(chemins[i] + "=? "); continue; }
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(pf); inst.hideFlags = HideFlags.DontSave;
            inst.transform.position = new Vector3(0, 60, 0);
            var b = RB(inst.transform); inst.transform.position += Vector3.up * (60f - b.min.y); b = RB(inst.transform);
            float d = Mathf.Max(.25f, b.extents.magnitude * 3.4f);
            cam.transform.position = b.center + new Vector3(.55f, .5f, -.65f).normalized * d; cam.transform.LookAt(b.center);
            lg.transform.position = cam.transform.position + Vector3.up * .3f; lg.transform.LookAt(b.center);
            cam.Render(); RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply(); RenderTexture.active = null;
            feuille.SetPixels((i % 4) * w, (2 - i / 4) * h, w, h, tex.GetPixels());
            sb.Append($"{i}:{chemins[i]} {P(b.size)}  ");
            Object.DestroyImmediate(inst);
        }
        feuille.Apply(); File.WriteAllBytes("Captures/audit/planche_prefabs.png", feuille.EncodeToPNG());
        Object.DestroyImmediate(go); Object.DestroyImmediate(lg); Object.DestroyImmediate(sol); Object.DestroyImmediate(rt);
        return sb.ToString();
    }

    /// <summary>Murs visibles (Refonte Maison_Structure) vs murs de collision (blockout Maison_Structure), pièce par pièce, rayons horizontaux à 1 m.
    /// TRAVERSE = mur visible sans collision derrière (on entre dans le mur) ; INVISIBLE = collision avant le mur visible. Temp/audit_murs.txt</summary>
    public static string AuditMurs()
    {
        Physics.SyncTransforms();
        var irm = typeof(HandleUtility).GetMethod("IntersectRayMesh", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
        var vis = Object.FindObjectsByType<MeshRenderer>().Where(r => r.enabled && PathOf(r.transform).StartsWith("Refonte_Visuels/Maison_Structure") && r.GetComponent<MeshFilter>()?.sharedMesh != null).ToList();
        float Vis(Ray ray, float max)
        {
            float best = -1f;
            foreach (var rd in vis)
            {
                if (!rd.bounds.IntersectRay(ray, out float bd) || bd > max) continue;
                var args = new object[] { ray, rd.GetComponent<MeshFilter>().sharedMesh, rd.transform.localToWorldMatrix, null };
                if (!(bool)irm.Invoke(null, args)) continue;
                float d = ((RaycastHit)args[3]).distance; if (d <= max && (best < 0 || d < best)) best = d;
            }
            return best;
        }
        float Phy(Ray ray, float max)
        {
            var hs = Physics.RaycastAll(ray, max, ~0, QueryTriggerInteraction.Ignore).Where(h => PathOf(h.collider.transform).StartsWith("Maison_Structure")).OrderBy(h => h.distance);
            return hs.Any() ? hs.First().distance : -1f;
        }
        var sb = new StringBuilder(); int tr = 0, inv = 0;
        foreach (var kv in AuditPieces.Pieces)
        {
            var (r, sol) = kv.Value;
            for (float x = r.xMin + .4f; x < r.xMax - .2f; x += .8f)
                for (float z = r.yMin + .4f; z < r.yMax - .2f; z += .8f)
                {
                    var o = new Vector3(x, sol + 1f, z);
                    if (Physics.CheckSphere(o, .05f, ~0, QueryTriggerInteraction.Ignore)) continue;   // point dans un mur / meuble
                    for (int a = 0; a < 360; a += 45)
                    {
                        var ray = new Ray(o, Quaternion.Euler(0, a, 0) * Vector3.forward);
                        float v = Vis(ray, 4f), ph = Phy(ray, 4f);
                        if (v < 0) continue;
                        if (ph < 0 || ph > v + .3f) { tr++; sb.AppendLine($"TRAVERSE {kv.Key} o=({x:F1},{z:F1}) dir={a} visible={v:F2} collision={(ph < 0 ? "aucune" : ph.ToString("F2"))} point={P(ray.GetPoint(v))}"); }
                        else if (ph < v - .3f) { inv++; sb.AppendLine($"INVISIBLE {kv.Key} o=({x:F1},{z:F1}) dir={a} visible={v:F2} collision={ph:F2} point={P(ray.GetPoint(ph))}"); }
                    }
                }
        }
        File.WriteAllText("Temp/audit_murs.txt", sb.ToString());
        return $"{tr} traversables, {inv} murs invisibles";
    }

    /// <summary>Play : textes d'interaction (Prompt) de tous les objets interactifs, regroupés. Temp/audit_prompts.txt</summary>
    public static string AuditPrompts()
    {
        var l = Object.FindObjectsByType<MonoBehaviour>().OfType<IInteractable>()
            .Select(i => { var mb = (MonoBehaviour)i; string pr; try { pr = i.Prompt; } catch (System.Exception e) { pr = "EXCEPTION " + e.GetType().Name; } return (mb.GetType().Name, pr ?? "(null)", PathOf(mb.transform)); })
            .GroupBy(t => t.Item1 + " | " + t.Item2).Select(g => $"{g.Count(),3} {g.Key}   ex: {g.First().Item3}").OrderBy(x => x.Substring(4));
        File.WriteAllLines("Temp/audit_prompts.txt", l);
        return l.Count() + " textes";
    }

    /// <summary>Play : vue du joueur caché dans chaque cachette (armoires, lits), lampe allumée -> Captures/audit/cachettes.png (+ légende dans le retour)</summary>
    public static string VuesCachettes()
    {
        var pc = PlayerController.Local; var hid = pc.GetComponent<PlayerHiding>();
        var cam = pc.CameraTransform.GetComponent<Camera>();
        var spots = Object.FindObjectsByType<HidingSpot>().OrderBy(h => PathOf(h.transform)).ToList();
        int w = 400, h = 225, cols = 4, rows = (spots.Count + cols - 1) / cols;
        var feuille = new Texture2D(w * cols, h * rows, TextureFormat.RGB24, false);
        var rt = new RenderTexture(w, h, 24); var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        var sb = new StringBuilder();
        for (int i = 0; i < spots.Count; i++)
        {
            hid.Hide(spots[i]); Physics.SyncTransforms();
            var old = cam.targetTexture; cam.targetTexture = rt; cam.Render(); cam.targetTexture = old;
            RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply(); RenderTexture.active = null;
            feuille.SetPixels((i % cols) * w, (rows - 1 - i / cols) * h, w, h, tex.GetPixels());
            // œil dans un collider ? (mur, meuble)
            var eye = cam.transform.position;
            var dans = Physics.OverlapSphere(eye, .05f, ~0, QueryTriggerInteraction.Ignore).Select(c => c.name).ToArray();
            var coque = (List<Renderer>)typeof(PlayerHiding).GetField("hiddenShell", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(hid);
            sb.AppendLine($"{i}: {PathOf(spots[i].transform)} oeil={P(eye)} masqués=[{string.Join(",", coque.Select(r => r.name))}]");
            hid.Exit();
        }
        feuille.Apply(); File.WriteAllBytes("Captures/audit/cachettes.png", feuille.EncodeToPNG()); Object.DestroyImmediate(rt);
        return sb.ToString();
    }

    /// <summary>Mesure d'un son synthétisé (arg = noms Sfx séparés par ,) : durée, crête, RMS.</summary>
    public static string MesureSynth()
    {
        var sb = new StringBuilder();
        foreach (var n in File.ReadAllText("Temp/bridge_arg.txt").Trim().Split(','))
        {
            var c = SoundSynth.Get((Sfx)System.Enum.Parse(typeof(Sfx), n), 0);
            var d = new float[c.samples * c.channels]; c.GetData(d, 0);
            float pk = d.Max(Mathf.Abs), rms = Mathf.Sqrt(d.Average(x => x * x));
            sb.Append($"{n}: {c.length:F2}s crête={pk:F2} rms={rms:F3}  ");
        }
        return sb.ToString();
    }

    /// <summary>Clairière autour du feu de camp : copie des maillages d'herbe voisins sans les brins à moins de r (arg = rayon, défaut 1,1 m).
    /// L'herbe traversait les flammes. Copies dans Assets/World/Meshes/*_clairiere.asset, originaux intacts.</summary>
    public static string ClairiereFeu()
    {
        var arg = File.Exists("Temp/bridge_arg.txt") ? File.ReadAllText("Temp/bridge_arg.txt").Trim() : "";
        float rad = float.TryParse(arg, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : 1.1f;
        var feu = Need("Zone_Jardin/FeuDeCamp").position; var c2 = new Vector2(feu.x, feu.z);
        Directory.CreateDirectory("Assets/World/Meshes");
        var sb = new StringBuilder();
        foreach (var mf in Object.FindObjectsByType<MeshFilter>().Where(m => PathOf(m.transform).Contains("/Herbe_Refonte/")))
        {
            var rd = mf.GetComponent<Renderer>(); if (rd == null || rd.bounds.SqrDistance(feu) > (rad + .5f) * (rad + .5f)) continue;
            var src = mf.sharedMesh; if (src == null) continue;
            if (src.name.EndsWith("_clairiere")) { sb.Append(mf.name + " déjà fait  "); continue; }
            var m = Object.Instantiate(src); m.name = src.name + "_clairiere";
            var vs = m.vertices; var w = mf.transform.localToWorldMatrix; int retires = 0;
            for (int sm = 0; sm < m.subMeshCount; sm++)
            {
                var tri = m.GetTriangles(sm); var garde = new List<int>(tri.Length);
                for (int i = 0; i < tri.Length; i += 3)
                {
                    var g = w.MultiplyPoint3x4((vs[tri[i]] + vs[tri[i + 1]] + vs[tri[i + 2]]) / 3f);
                    if (Vector2.Distance(new Vector2(g.x, g.z), c2) < rad) { retires++; continue; }
                    garde.Add(tri[i]); garde.Add(tri[i + 1]); garde.Add(tri[i + 2]);
                }
                m.SetTriangles(garde, sm);
            }
            AssetDatabase.CreateAsset(m, $"Assets/World/Meshes/{mf.name}_clairiere.asset");
            Undo.RecordObject(mf, "clairière"); mf.sharedMesh = m;
            sb.Append($"{mf.name}: {retires} triangles retirés  ");
        }
        AssetDatabase.SaveAssets(); Save();
        return sb.ToString();
    }

    /// <summary>Play : objet visible sous un pixel d'une vue de TourJeu (arg = pièce;vue 0-3;u;v, u et v de 0 à 1 depuis le haut-gauche de la vue).</summary>
    public static string PickJeu()
    {
        var a = File.ReadAllText("Temp/bridge_arg.txt").Trim().Split(';');
        float F(string x) => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture);
        var (r, sol) = AuditPieces.Pieces[a[0]]; int i = int.Parse(a[1]);
        var vues = new[] { (new Vector3(r.center.x, 0, r.yMin + .5f), 0f), (new Vector3(r.xMin + .5f, 0, r.center.y), 90f), (new Vector3(r.center.x, 0, r.yMax - .5f), 180f), (new Vector3(r.xMax - .5f, 0, r.center.y), 270f) };
        var pc = PlayerController.Local; var cc = pc.GetComponent<CharacterController>(); var camT = pc.CameraTransform; var cam = camT.GetComponent<Camera>();
        var (p, yaw) = vues[i];
        cc.enabled = false; pc.transform.SetPositionAndRotation(new Vector3(p.x, sol + .7f, p.z), Quaternion.Euler(0, yaw, 0)); cc.enabled = true;
        camT.localRotation = Quaternion.Euler(12f, 0, 0);
        float asp = cam.aspect; cam.aspect = 16f / 9f;
        var ray = cam.ViewportPointToRay(new Vector3(F(a[2]), 1f - F(a[3]), 0)); cam.aspect = asp;
        var irm = typeof(HandleUtility).GetMethod("IntersectRayMesh", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
        var hits = new List<(float, string)>();
        foreach (var rd in Object.FindObjectsByType<MeshRenderer>())
        {
            if (!rd.enabled || !rd.bounds.IntersectRay(ray, out float bd) || bd > 15f) continue;
            var m = rd.GetComponent<MeshFilter>()?.sharedMesh; if (m == null) continue;
            var args = new object[] { ray, m, rd.transform.localToWorldMatrix, null };
            if ((bool)irm.Invoke(null, args)) hits.Add((((RaycastHit)args[3]).distance, $"{PathOf(rd.transform)} mat={rd.sharedMaterial?.name} point={P(((RaycastHit)args[3]).point)}"));
        }
        return string.Join("\n", hits.OrderBy(h => h.Item1).Take(4).Select(h => $"{h.Item1:F2} m {h.Item2}"));
    }

    /// <summary>Interrupteurs : lumières reliées, dans quelle pièce elles sont et à quelle distance de l'interrupteur. Temp/audit_interrupteurs.txt</summary>
    public static string AuditInterrupteurs()
    {
        string Piece(Vector3 p) { foreach (var kv in AuditPieces.Pieces) { var (r, sol) = kv.Value; if (r.Contains(new Vector2(p.x, p.z)) && p.y > sol - .2f && p.y < sol + 3.2f) return kv.Key; } return "?"; }
        var sb = new StringBuilder(); int pb = 0;
        foreach (var ls in Object.FindObjectsByType<LightSwitch>().OrderBy(l => l.name))
        {
            var lum = (ls.lights ?? new Light[0]).Where(l => l != null).ToArray();
            string pi = Piece(ls.transform.position);
            var autres = lum.Where(l => Piece(l.transform.position) != pi).ToArray();
            bool ko = lum.Length == 0 || autres.Length == lum.Length;
            if (ko) pb++;
            sb.AppendLine($"{(ko ? "!! " : "   ")}{ls.name} [{pi}] {lum.Length} lumières ; hors pièce : {string.Join(",", autres.Select(l => l.name + "[" + Piece(l.transform.position) + "]"))} ; intensités={string.Join("/", lum.Select(l => l.intensity.ToString("F1")))} portée={string.Join("/", lum.Select(l => l.range.ToString("F1")))}");
        }
        File.WriteAllText("Temp/audit_interrupteurs.txt", sb.ToString());
        return pb + " interrupteurs suspects";
    }

    /// <summary>Grain de cuir (normal map BlenderKit « Black Leather Fabric ») sur le collier : la couleur unie faisait plastique.</summary>
    public static string CollierGrain()
    {
        const string tp = "Assets/World/Textures/Cuir_Grain_Normal.png";
        AssetDatabase.ImportAsset(tp);
        var ti = (TextureImporter)AssetImporter.GetAtPath(tp);
        if (ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; ti.SaveAndReimport(); }
        var nm = AssetDatabase.LoadAssetAtPath<Texture2D>(tp);
        var m = AssetDatabase.LoadAssetAtPath<Material>("Assets/World/Materials/Collier_Cuir_Use.mat");
        m.SetTexture("_BumpMap", nm); m.SetFloat("_BumpScale", 1.2f); m.EnableKeyword("_NORMALMAP");
        m.SetTextureScale("_BumpMap", new Vector2(6f, 1f)); m.SetTextureScale("_BaseMap", new Vector2(6f, 1f));
        EditorUtility.SetDirty(m); AssetDatabase.SaveAssets();
        var mf = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Props/Items/Collier_Rouge/Collier_Rouge.fbx").GetComponentInChildren<MeshFilter>().sharedMesh;
        return $"ok uv={mf.uv.Length} sommets={mf.vertexCount}";
    }

    /// <summary>Play : capture de la vue Game avec l'interface (arg = message HUD à afficher ; vide = aucun) -> Captures/audit/hud.png (écrite à la fin de l'image).</summary>
    public static string ShotHud()
    {
        var msg = File.Exists("Temp/bridge_arg.txt") ? File.ReadAllText("Temp/bridge_arg.txt").Trim() : "";
        if (msg.Length > 0) HUD.Message(msg, 10f);
        EditorApplication.ExecuteMenuItem("Window/General/Game");
        ScreenCapture.CaptureScreenshot("Captures/audit/hud.png");
        return "demandé";
    }

    /// <summary>Prefab Joueur : message HUD ancré par le bas à 205 px (il recouvrait les cases d'inventaire sur 2 lignes).</summary>
    public static string MessageHud()
    {
        const string path = "Assets/World/Prefabs/Joueur.prefab";
        var root = PrefabUtility.LoadPrefabContents(path);
        var t = root.GetComponentsInChildren<TMPro.TMP_Text>(true).FirstOrDefault(x => x.name == "Message");
        if (t == null) { PrefabUtility.UnloadPrefabContents(root); return "Message introuvable"; }
        var rt = (RectTransform)t.transform; var avant = $"pivot={rt.pivot} pos={rt.anchoredPosition} taille={rt.sizeDelta}";
        rt.pivot = new Vector2(.5f, 0); rt.anchoredPosition = new Vector2(0, 205); t.alignment = TMPro.TextAlignmentOptions.Bottom;
        PrefabUtility.SaveAsPrefabAsset(root, path); PrefabUtility.UnloadPrefabContents(root);
        return "avant " + avant;
    }

    /// <summary>Play : arg « montre » = HUD.Objective de test ; sinon lit le texte et l'opacité de l'objectif.</summary>
    public static string Objectif()
    {
        var t = (TMPro.TMP_Text)typeof(HUD).GetField("objectiveText", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(HUD.Instance);
        if (File.ReadAllText("Temp/bridge_arg.txt").Trim() == "montre") HUD.Objective("Photos brûlées : 1 / 6   Miroir : 0 / 6");
        return $"texte='{t.text}' alpha={t.alpha:F2} t={Time.time:F1}";
    }

    /// <summary>Play : ouvre le pavé à code (arg « code ») ou le referme (« ferme »), puis capture la vue Game -> Captures/audit/hud.png</summary>
    public static string ShotPave()
    {
        var a = File.ReadAllText("Temp/bridge_arg.txt").Trim();
        if (a == "code") CodePanel.Instance.Show("Porte de la cuisine", "4385", ok => { }, PlayerController.Local);
        ScreenCapture.CaptureScreenshot("Captures/audit/hud.png");
        return "ok ouvert=" + CodePanel.IsOpen;
    }

    /// <summary>Play : fait apparaître le monstre (test), le fige, et renvoie « tête;pieds;avant » pour cadrer une capture.</summary>
    public static string MonstreTest()
    {
        var m = MonsterDirector.Instance.Current ?? MonsterDirector.Instance.Spawn();
        foreach (var mb in m.GetComponents<MonoBehaviour>()) if (!(mb is Animator)) mb.enabled = false;   // figé pour la photo
        var ag = m.GetComponent<UnityEngine.AI.NavMeshAgent>(); if (ag != null) ag.enabled = false;
        var b = RB(m.transform);
        var loin = m.GetComponentsInChildren<Renderer>().Where(r => r.bounds.SqrDistance(m.transform.position) > 9f).Select(r => PathOf(r.transform) + " " + P(r.bounds.center)).ToArray();
        if (loin.Length > 0) return "RENDUS LOIN DU MONSTRE : " + string.Join(" | ", loin);
        return $"{P(m.transform.position)} tete={P(m.HeadPosition)} avant={P(m.transform.forward)} taille={P(b.size)} etat={m.State}";
    }

    /// <summary>Prefab Monstre : les couteaux du fichier Blender (posés au sol à plusieurs mètres du loup) suivaient le monstre partout en glissant au sol. Désactivés.</summary>
    public static string MonstreCouteaux()
    {
        var path = File.ReadAllText("Temp/bridge_arg.txt").Trim(); if (!path.EndsWith(".prefab")) path = "Assets/World/Prefabs/Monstre.prefab";
        var root = PrefabUtility.LoadPrefabContents(path);
        var sb = new StringBuilder();
        foreach (var c in root.GetComponentsInChildren<Transform>(true).Where(t => t.parent != null && t.parent.name == "Model").ToArray())
        {
            var n = c.name.ToLowerInvariant();
            if (!n.Contains("knife") || !c.gameObject.activeSelf) continue;
            sb.Append($"{c.name} local={P(c.localPosition)}  ");
            c.gameObject.SetActive(false);
        }
        PrefabUtility.SaveAsPrefabAsset(root, path); PrefabUtility.UnloadPrefabContents(root);
        return sb.Length > 0 ? "désactivés : " + sb : "rien";
    }

    /// <summary>Tous les prefabs du projet : rendus actifs à plus de 3 m de la racine (morceaux oubliés qui suivent l'objet). Temp/audit_prefabs_loin.txt</summary>
    public static string AuditPrefabsLoin()
    {
        var sb = new StringBuilder(); int n = 0;
        foreach (var g in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" }))
        {
            var path = AssetDatabase.GUIDToAssetPath(g); var pf = AssetDatabase.LoadAssetAtPath<GameObject>(path); if (pf == null) continue;
            var root = pf.transform;
            var loin = pf.GetComponentsInChildren<Renderer>(false).Where(r => r.gameObject.activeInHierarchy && root.InverseTransformPoint(r.bounds.center).magnitude > 3f)
                .Select(r => $"{r.name}@{root.InverseTransformPoint(r.bounds.center).magnitude:F1}m").ToArray();
            if (loin.Length == 0) continue; n++;
            sb.AppendLine($"{path} : {string.Join(", ", loin.Take(8))}");
        }
        File.WriteAllText("Temp/audit_prefabs_loin.txt", sb.ToString());
        return n + " prefabs suspects";
    }

    /// <summary>Édition : chaque porte posée ouverte (angle d'ouverture) — le battant visible traverse-t-il un meuble, un mur ou un objet ? Temp/audit_portes.txt</summary>
    public static string AuditPortes()
    {
        var sb = new StringBuilder(); int pb = 0, nb = 0;
        var tous = Object.FindObjectsByType<MeshRenderer>().Where(r => r.enabled).ToList();
        foreach (var d in Object.FindObjectsByType<Door>().OrderBy(x => x.name))
        {
            var h = d.Hinge != null ? d.Hinge : d.transform.Find("Charniere"); if (h == null) continue;
            var r0 = h.localRotation; h.localRotation = Quaternion.Euler(0, d.OpenAngle, 0);
            var battant = h.GetComponentsInChildren<MeshRenderer>().Where(r => r.enabled).ToArray();
            if (battant.Length == 0) { h.localRotation = r0; continue; }
            nb++;
            var bb = battant[0].bounds; foreach (var r in battant) bb.Encapsulate(r.bounds);
            bb.Expand(-.04f);   // tolérance : effleurer un chambranle n'est pas traverser
            var gene = tous.Where(r => !r.transform.IsChildOf(d.transform) && r.bounds.Intersects(bb))
                .Where(r => { var p = PathOf(r.transform); return !p.StartsWith("Refonte_Visuels/Maison_Structure") && !p.Contains("Salissure") && !p.Contains("Degats") && !p.Contains("Habillage") && !p.Contains("Details_Architecture") && !p.Contains("Toile_Araignee") && !p.Contains("/Sol") && r.bounds.size.magnitude < 6f; })
                .Select(r => PathOf(r.transform)).ToArray();
            h.localRotation = r0;
            if (gene.Length == 0) continue;
            pb++; sb.AppendLine($"{PathOf(d.transform)} ouverte ({d.OpenAngle}°) touche : {string.Join(" | ", gene.Take(6))}");
        }
        File.WriteAllText("Temp/audit_portes.txt", sb.ToString());
        return $"{pb}/{nb} portes testées touchent quelque chose";
    }

    /// <summary>Édition : ouvre une porte (arg 1re ligne = chemin), lance Shot avec la 2e ligne, puis la referme.</summary>
    public static string PortePhoto()
    {
        var l = File.ReadAllLines("Temp/bridge_arg.txt");
        var d = Need(l[0].Trim()).GetComponent<Door>(); var h = d.transform.Find("Charniere"); var r0 = h.localRotation;
        h.localRotation = Quaternion.Euler(0, d.OpenAngle, 0);
        File.WriteAllText("Temp/bridge_arg.txt", l[1].Trim());
        try { return Shot(); } finally { h.localRotation = r0; }
    }

    static readonly List<(GameObject go, string piece, float sol)> lachers = new List<(GameObject, string, float)>();
    /// <summary>Play : arg « go » lâche un exemplaire de chaque objet (worldPrefab des ItemData) au centre de chaque pièce, comme le joueur (1,2 m, poussée avant) ;
    /// « lire » dit où ils ont fini (TOMBÉ = sous le sol de la pièce, PERCHÉ = resté en l'air).</summary>
    public static string LacherTest()
    {
        var a = File.ReadAllText("Temp/bridge_arg.txt").Trim();
        if (a == "go")
        {
            foreach (var x in lachers) if (x.go != null) Object.Destroy(x.go);
            lachers.Clear();
            var items = AssetDatabase.FindAssets("t:ItemData").Select(g => AssetDatabase.LoadAssetAtPath<ItemData>(AssetDatabase.GUIDToAssetPath(g))).Where(i => i != null && i.worldPrefab != null).ToList();
            foreach (var kv in AuditPieces.Pieces)
            {
                var (r, sol) = kv.Value; int k = 0;
                foreach (var it in items)
                {
                    var pos = new Vector3(r.center.x + (k % 3 - 1) * .5f, sol + 1.2f, r.center.y + (k / 3 - 1) * .5f); k++;
                    var rot = Quaternion.Euler(0, k * 40f, 0);
                    var go = Object.Instantiate(it.worldPrefab, pos, rot);
                    if (go.TryGetComponent(out Rigidbody rb)) rb.AddForce(rot * Vector3.forward * 2f, ForceMode.VelocityChange);
                    lachers.Add((go, kv.Key + ":" + it.name, sol));
                }
            }
            return lachers.Count + " objets lâchés";
        }
        if (a == "chute") { foreach (var x in lachers) if (x.go != null) x.go.transform.position += Vector3.down * 45f; return "poussés sous la carte"; }
        var sb = new StringBuilder(); int pb = 0;
        foreach (var (go, nom, sol) in lachers)
        {
            if (go == null) { sb.AppendLine("DISPARU " + nom); pb++; continue; }
            var b = RB(go.transform); float bas = b.min.y - sol;
            bool rb = go.TryGetComponent(out Rigidbody r2);
            if (bas < -.3f) { pb++; sb.AppendLine($"TOMBÉ {nom} bas={bas:F2} m pos={P(go.transform.position)}"); }
            else if (bas > .9f && (!rb || r2.IsSleeping())) { pb++; sb.AppendLine($"PERCHÉ {nom} bas={bas:F2} m"); }
        }
        return $"{pb} problèmes / {lachers.Count}\n" + sb;
    }

    /// <summary>Édition : scène sale ? herbe du feu de camp appliquée ? objets de capture oubliés ?</summary>
    public static string EtatScene()
    {
        var sc = UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene();
        int clair = Object.FindObjectsByType<MeshFilter>().Count(m => m.sharedMesh != null && m.sharedMesh.name.Contains("clairiere"));
        var oublis = Object.FindObjectsByType<Transform>().Where(t => t.parent == null && (t.name == "CamCapture" || t.name == "LumCapture")).ToArray();
        if (File.ReadAllText("Temp/bridge_arg.txt").Trim() == "nettoyer" && oublis.Length > 0)
        { foreach (var t in oublis) Object.DestroyImmediate(t.gameObject); UnityEditor.SceneManagement.EditorSceneManager.SaveScene(sc); }
        return $"{sc.path} sale={sc.isDirty} herbe_clairiere={clair} captures_oubliees={oublis.Length}";
    }

    /// <summary>NavMesh : chemin entre deux points « x,y,z;x,y,z » (statut, longueur, point d'arrivée réel).</summary>
    public static string Chemin()
    {
        var a = File.ReadAllText("Temp/bridge_arg.txt").Trim().Split(';');
        Vector3 V(string t) { var f = t.Split(',').Select(x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray(); return new Vector3(f[0], f[1], f[2]); }
        UnityEngine.AI.NavMeshHit h1, h2;
        if (!UnityEngine.AI.NavMesh.SamplePosition(V(a[0]), out h1, 2f, ~0)) return "départ hors NavMesh";
        if (!UnityEngine.AI.NavMesh.SamplePosition(V(a[1]), out h2, 2f, ~0)) return "arrivée hors NavMesh";
        var path = new UnityEngine.AI.NavMeshPath(); UnityEngine.AI.NavMesh.CalculatePath(h1.position, h2.position, ~0, path);
        float len = 0; for (int i = 1; i < path.corners.Length; i++) len += Vector3.Distance(path.corners[i - 1], path.corners[i]);
        var fin = path.corners.Length > 0 ? path.corners[path.corners.Length - 1] : Vector3.zero;
        return $"{path.status} longueur={len:F1} m arrivée={P(fin)} (cible navmesh {P(h2.position)})";
    }

    /// <summary>Édition : quels composants de la scène référencent l'asset donné (arg = chemin) ?</summary>
    public static string QuiReference()
    {
        var cible = AssetDatabase.LoadMainAssetAtPath(File.ReadAllText("Temp/bridge_arg.txt").Trim());
        var sb = new StringBuilder();
        foreach (var c in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include))
        {
            if (c == null) continue;
            var it = new SerializedObject(c).GetIterator();
            while (it.Next(true))
                if (it.propertyType == SerializedPropertyType.ObjectReference && it.objectReferenceValue == cible) { sb.AppendLine($"{PathOf(c.transform)} {c.GetType().Name}.{it.propertyPath}"); break; }
        }
        return sb.Length > 0 ? sb.ToString() : "aucune référence dans la scène";
    }

    /// <summary>Son de pas aux points « x,y,z|x,y,z… » : son choisi + collider touché (pour repérer un plancher qui sonne comme l'herbe).</summary>
    public static string SolPas()
    {
        var sb = new StringBuilder();
        foreach (var t in File.ReadAllText("Temp/bridge_arg.txt").Trim().Split('|'))
        {
            var f = t.Split(',').Select(x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray(); var pos = new Vector3(f[0], f[1], f[2]);
            string col = Physics.Raycast(pos + Vector3.up * .4f, Vector3.down, out var h, 2f, ~0, QueryTriggerInteraction.Ignore) ? PathOf(h.collider.transform) + $" y={h.point.y:F2}" : "rien";
            sb.AppendLine($"{t} → {SoundManager.StepFor(pos)}  ({col})");
        }
        return sb.ToString();
    }

    /// <summary>Édition : paires de points d'apparition à moins de 40 cm l'un de l'autre (deux objets empilés). Temp/points_proches.txt</summary>
    public static string PointsProches()
    {
        var pts = Object.FindObjectsByType<Zone>(FindObjectsInactive.Include).SelectMany(z => z.spawnPoints.Where(t => t != null).Select(t => (z, t))).ToList();
        var sb = new StringBuilder(); int n = 0;
        for (int i = 0; i < pts.Count; i++)
            for (int j = i + 1; j < pts.Count; j++)
            {
                float d = Vector3.Distance(pts[i].t.position, pts[j].t.position);
                if (d < .4f) { n++; sb.AppendLine($"{d:F2} m : {PathOf(pts[i].t)}  <->  {PathOf(pts[j].t)}"); }
            }
        sb.AppendLine("--- points au ras du sol (y local du sol < 10 cm) ---");
        foreach (var (z, t) in pts)
            if (Physics.Raycast(t.position + Vector3.up * .3f, Vector3.down, out var h, 1f, ~0, QueryTriggerInteraction.Ignore) && h.collider.name.Contains("Sol") || h.collider != null && h.collider.name.StartsWith("Dalle"))
                sb.AppendLine($"SOL {PathOf(t)} {P(t.position)} sur {h.collider.name}");
        File.WriteAllText("Temp/points_proches.txt", sb.ToString());
        return $"{pts.Count} points, {n} paires à moins de 40 cm";
    }

    /// <summary>Play : où sont posées les clés (objet sous la clé, hauteur au-dessus du sol).</summary>
    public static string OuSontCles()
    {
        var sb = new StringBuilder();
        foreach (var k in Object.FindObjectsByType<KeyPickup>())
        {
            var p = k.transform.position;
            var sousH = Physics.RaycastAll(p + Vector3.up * .05f, Vector3.down, 1f, ~0, QueryTriggerInteraction.Ignore).Where(x => !x.collider.transform.IsChildOf(k.transform)).OrderBy(x => x.distance).ToArray(); string sous = sousH.Length > 0 ? PathOf(sousH[0].collider.transform) + $" (bords {P(sousH[0].collider.bounds.size)})" : "rien";
            float sol = Physics.Raycast(p + Vector3.up * .05f, Vector3.down, out var hs, 3f, ~0, QueryTriggerInteraction.Ignore) ? hs.point.y : p.y;
            sb.AppendLine($"{k.name} {P(p)} sur {sous} (rangée={k.transform.parent != null})");
        }
        return sb.ToString();
    }

    /// <summary>Play : le joueur se place à chaque point « x,z » (séparés par |), vise la cible « x,y,z » (1re ligne) et dit ce que l'interacteur voit.</summary>
    public static System.Collections.IEnumerator VoitDepuisCo(string[] l, StringBuilder sb)
    {
        yield break;
    }
    public static string VoitDepuis()
    {
        var l = File.ReadAllLines("Temp/bridge_arg.txt");
        float[] F(string t) => t.Split(',').Select(x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
        var c = F(l[0]); var cible = new Vector3(c[0], c[1], c[2]);
        var pc = PlayerController.Local; var cam = pc.CameraTransform; var inter = pc.GetComponent<PlayerInteractor>();
        var sb = new StringBuilder();
        foreach (var t in l[1].Split('|'))
        {
            var f = F(t);
            var cc = pc.GetComponent<CharacterController>(); if (cc != null) cc.enabled = false;
            pc.transform.position = new Vector3(f[0], .05f, f[1]);
            if (cc != null) cc.enabled = true;
            var d = cible - cam.position;
            pc.transform.rotation = Quaternion.Euler(0, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, 0);
            cam.localRotation = Quaternion.Euler(-Mathf.Asin(d.normalized.y) * Mathf.Rad2Deg, 0, 0);
            Physics.SyncTransforms();
            string vu = Physics.Raycast(cam.position, cam.forward, out var h, 3f, ~0, QueryTriggerInteraction.Collide) ? PathOf(h.collider.transform) + $" à {h.distance:F2}" : "rien";
            sb.AppendLine($"depuis {t} (dist {d.magnitude:F2}) : rayon → {vu}");
        }
        return sb.ToString();
    }

    /// <summary>Formes Unity (cube, cylindre, sphère…) encore visibles dans la scène : placeholders oubliés.</summary>
    public static string Primitives()
    {
        var noms = new HashSet<string> { "Cube", "Cylinder", "Sphere", "Capsule", "Plane", "Quad" };
        var sb = new StringBuilder();
        foreach (var r in Object.FindObjectsByType<MeshRenderer>())
        {
            if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
            var mf = r.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null || !noms.Contains(mf.sharedMesh.name)) continue;
            sb.AppendLine($"{mf.sharedMesh.name} {PathOf(r.transform)} taille={P(r.bounds.size)} mat={r.sharedMaterial?.name}");
        }
        return sb.ToString();
    }

    /// <summary>Play : pour chaque point d'apparition, la clé trouverait-elle un dessus de meuble (KeySpot) ?</summary>
    public static string ClesMeubles()
    {
        var sm = Object.FindAnyObjectByType<SpawnManager>();
        var ks = typeof(SpawnManager).GetMethod("KeySpot", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var sb = new StringBuilder(); int ok = 0, n = 0;
        foreach (var t in Object.FindObjectsByType<Transform>().Where(t => t.name.StartsWith("SP_")).OrderBy(t => t.name))
        {
            var p = (Vector3)ks.Invoke(sm, new object[] { t.position });
            bool meuble = p.y - t.position.y > .2f; n++; if (meuble) ok++;
            if (!meuble) sb.AppendLine($"au sol : {t.name} {P(t.position)}");
        }
        return $"{ok}/{n} points trouvent un meuble\n" + sb;
    }

    /// <summary>Play : objets du SpawnManager posés à moins de 20 cm l'un de l'autre (empilés).</summary>
    public static string Empiles()
    {
        var objs = Object.FindAnyObjectByType<SpawnManager>().Records.Where(r => r.obj != null && r.obj.transform.parent == null).ToList();
        var sb = new StringBuilder($"{objs.Count} objets posés\n");
        for (int i = 0; i < objs.Count; i++)
            for (int j = i + 1; j < objs.Count; j++)
                if ((objs[i].obj.transform.position - objs[j].obj.transform.position).sqrMagnitude < .04f)
                    sb.AppendLine($"EMPILÉS : {objs[i].what} {objs[i].obj.name} et {objs[j].what} {objs[j].obj.name} en {P(objs[i].obj.transform.position)}");
        return sb.ToString();
    }

    /// <summary>Hors Play : enregistre les scènes ouvertes et les assets modifiés (avant /MAJ).</summary>
    public static string ToutSauver()
    {
        if (Application.isPlaying) return "refusé : en Play";
        bool ok = UnityEditor.SceneManagement.EditorSceneManager.SaveOpenScenes();
        AssetDatabase.SaveAssets();
        return $"scènes enregistrées={ok}, assets enregistrés";
    }
}
