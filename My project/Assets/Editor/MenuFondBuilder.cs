using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Menu de Volk : construit
/// - MenuFond.unity : copie de Maison.unity sans le jeu (joueur, monstre, scripts, sons), seulement le décor,
///   les lumières et les collisions (pour poser les personnages du salon). Deux repères de caméra :
///   Pose_Menu (le porche, façon Devour) et Pose_Salon (devant la maison, les personnages au premier plan).
/// - Menu.unity : une caméra, l'EventSystem et VolkMenu (toute l'interface est créée au lancement).
/// Menu : Horreur/Menu/Construire. Batch : -executeMethod MenuFondBuilder.Batch
/// À relancer après une régénération de Maison (RefonteImport).
/// </summary>
public static class MenuFondBuilder
{
    const string MaisonPath = "Assets/Scenes/Maison.unity";
    const string FondPath = "Assets/Scenes/MenuFond.unity";
    const string MenuPath = "Assets/Scenes/Menu.unity";

    // Porte d'entrée de la maison (voir AmenagementPieces.SeuilEntree) ; la façade regarde vers -Z
    static readonly Vector3 Door = new Vector3(.09f, 0f, -7.25f);
    static readonly Vector3 Out = Vector3.back;

    // Scripts du jeu gardés dans le fond (purement visuels)
    static readonly HashSet<string> KeepScripts = new HashSet<string> { "LightFlicker" };

    [MenuItem("Horreur/Menu/Construire (fond 3D + menu)")]
    public static void Build()
    {
        EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo();
        BuildFond();
        BuildMenu();
        AddToBuild();
        AssetDatabase.SaveAssets();
        Debug.Log("[MenuFond] terminé");
    }

    public static void Batch()
    {
        try { Build(); Apercu(); EditorApplication.Exit(0); }
        catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
    }

    static void BuildFond()
    {
        var scene = EditorSceneManager.OpenScene(MaisonPath, OpenSceneMode.Single);
        int removedGo = 0, removedComp = 0;

        // 1) objets de jeu entiers : joueur, monstre, gestionnaires, interface
        var kill = new HashSet<GameObject>();
        foreach (var mb in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include))
        {
            if (mb == null) continue;
            string n = mb.GetType().Name;
            // seulement le joueur et le monstre en entier : les gestionnaires peuvent porter du décor, on leur retire juste le script (étape 2)
            if (n == "PlayerController" || n == "Monster" || n == "MonsterClone") kill.Add(mb.gameObject);
        }
        foreach (var c in Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include)) kill.Add(c.gameObject);
        foreach (var c in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include)) kill.Add(c.gameObject);
        foreach (var go in kill) if (go != null) { Object.DestroyImmediate(go); removedGo++; }

        // 2) tous les autres scripts du jeu et les sons (le décor reste)
        foreach (var mb in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include))
        {
            if (mb == null) continue;
            var t = mb.GetType();
            bool game = t.Assembly.GetName().Name == "Assembly-CSharp";
            if (game && !KeepScripts.Contains(t.Name)) { Object.DestroyImmediate(mb); removedComp++; }
        }
        foreach (var a in Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include)) { Object.DestroyImmediate(a); removedComp++; }
        foreach (var a in Object.FindObjectsByType<AudioListener>(FindObjectsInactive.Include)) Object.DestroyImmediate(a);
        foreach (var a in Object.FindObjectsByType<UnityEngine.AI.NavMeshAgent>(FindObjectsInactive.Include)) Object.DestroyImmediate(a);

        // 3) repères de caméra et lumières de l'entrée (le porche doit se lire de loin, comme dans Devour)
        var marks = new GameObject("Menu_Reperes").transform;
        Vector3 side = Vector3.Cross(Vector3.up, Out);
        Pose(marks, "Pose_Menu", Door + Out * 8.5f + side * -3.2f + Vector3.up * 1.45f, Door + Vector3.up * 1.6f + side * 2.4f); // porte à droite de l'écran, le menu à gauche
        Pose(marks, "Pose_Salon", Door + Out * 9.5f + side * .4f + Vector3.up * 1.55f, Door + Out * 4f + Vector3.up * 1.2f);
        Lamp(marks, "Applique_Porte", Door + Out * .5f + side * 1.1f + Vector3.up * 2.3f, new Color(1f, .72f, .45f), 2.2f, 7f, true);
        Lamp(marks, "Lune", Door + Out * 14f + Vector3.up * 9f + side * -6f, new Color(.55f, .65f, .9f), 1.2f, 30f, false);
        Lamp(marks, "Contre_Jour_Salon", Door + Out * 5.5f + Vector3.up * 3.2f, new Color(.7f, .75f, .9f), 1.4f, 8f, false);
        // lumière douce de face sur les personnages du salon (sinon silhouettes noires devant la maison)
        Lamp(marks, "Face_Salon", Door + Out * 8.2f + side * -.6f + Vector3.up * 2.2f, new Color(.85f, .82f, .78f), 1.6f, 6f, false);

        Directory.CreateDirectory(Path.GetDirectoryName(FondPath));
        EditorSceneManager.SaveScene(scene, FondPath, true);
        Debug.Log($"[MenuFond] {removedGo} objets de jeu et {removedComp} composants retirés → {FondPath}");
    }

    static void Pose(Transform parent, string name, Vector3 pos, Vector3 lookAt)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent, false);
        t.position = pos;
        t.rotation = Quaternion.LookRotation(lookAt - pos);
    }

    static void Lamp(Transform parent, string name, Vector3 pos, Color c, float intensity, float range, bool flicker)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        var l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = c;
        l.intensity = intensity;
        l.range = range;
        l.shadows = LightShadows.Soft;
        if (flicker) go.AddComponent<LightFlicker>();
    }

    static void BuildMenu()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var cam = new GameObject("CameraMenu", typeof(Camera), typeof(AudioListener));
        cam.tag = "MainCamera";
        cam.GetComponent<Camera>().nearClipPlane = .05f;
        cam.transform.position = Door + Out * 8.5f + Vector3.up * 1.5f;
        cam.transform.rotation = Quaternion.LookRotation(-Out);
        new GameObject("EventSystem", typeof(UnityEngine.EventSystems.EventSystem), typeof(UnityEngine.InputSystem.UI.InputSystemUIInputModule));
        new GameObject("Menu").AddComponent<VolkMenu>();
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(.02f, .025f, .035f);
        EditorSceneManager.SaveScene(scene, MenuPath);
    }

    static void AddToBuild()
    {
        var list = EditorBuildSettings.scenes.ToList();
        if (!list.Any(s => s.path == FondPath)) list.Add(new EditorBuildSettingsScene(FondPath, true));
        // le menu reste la première scène
        var menu = list.FirstOrDefault(s => s.path == MenuPath);
        if (menu != null) { list.Remove(menu); list.Insert(0, menu); }
        EditorBuildSettings.scenes = list.ToArray();
    }

    /// <summary>Captures des deux vues du fond (sans le menu) dans Tests/vues_menu, pour vérifier le cadrage.</summary>
    [MenuItem("Horreur/Menu/Aperçu du fond")]
    public static void Apercu()
    {
        EditorSceneManager.OpenScene(FondPath, OpenSceneMode.Single);
        string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../../Tests/vues_menu"));
        Directory.CreateDirectory(dir);
        var go = new GameObject("CamApercu", typeof(Camera));
        var cam = go.GetComponent<Camera>();
        cam.nearClipPlane = .05f;
        var rt = new RenderTexture(1600, 900, 24);
        cam.targetTexture = rt;
        cam.Render(); // premier rendu URP souvent faux (image rouge) : on le jette
        foreach (var name in new[] { "Pose_Menu", "Pose_Salon" })
        {
            var p = GameObject.Find(name);
            if (p == null) continue;
            go.transform.SetPositionAndRotation(p.transform.position, p.transform.rotation);
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(1600, 900, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
            tex.Apply();
            File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
            Debug.Log("[MenuFond] aperçu " + name);
        }
        RenderTexture.active = null;
        Object.DestroyImmediate(go);
    }
}
