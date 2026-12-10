using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

// Crée le prefab du monstre (étape 6) : Assets/World/Prefabs/Monstre.prefab
// Modèle et animations faits sous Blender (Assets/Monster/Monster.fbx + MonsterAnimator.controller).
// IA : Monster (patrouille = marche, enquête au bruit = course, poursuite = sprint),
// MonsterSurfaceCrawler (murs et plafond), MonsterDoorOpener (portes), MonsterAudio.
public static class MonsterPrefabBuilder
{
    public const string PrefabPath = "Assets/World/Prefabs/Monstre.prefab";

    [MenuItem("Horreur/Monstre/Créer le prefab Monstre")]
    public static GameObject Build()
    {
        var fbx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Monster/Monster.fbx");
        var controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/Monster/MonsterAnimator.controller");

        var root = new GameObject("Monstre");
        Transform head = root.transform;
        Animator anim = null;
        if (fbx != null)
        {
            var model = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
            model.name = "Model";
            model.transform.SetParent(root.transform, false);
            anim = model.GetComponent<Animator>();
            if (anim == null) anim = model.AddComponent<Animator>();
            anim.runtimeAnimatorController = controller;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            foreach (Transform t in model.GetComponentsInChildren<Transform>(true))
                if (t.name == "Head") { head = t; break; }
            // Couteaux du fichier Blender posés à 10-18 m du loup : ils le suivaient en glissant au sol (10/12/2026)
            foreach (Transform t in model.transform)
                if (t.name.ToLowerInvariant().Contains("knife")) t.gameObject.SetActive(false);
        }
        else
        {
            Debug.LogWarning("[Monstre] Monster.fbx introuvable : capsule de remplacement.");
            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            Object.DestroyImmediate(body.GetComponent<Collider>());
            body.transform.SetParent(root.transform, false);
            body.transform.localPosition = new Vector3(0, 1f, 0);
        }

        var agent = root.AddComponent<NavMeshAgent>();
        agent.baseOffset = 0f;
        agent.radius = .3f;
        agent.height = 1.8f;
        agent.angularSpeed = 720f; // virages nets : il suit les escaliers en épingle sans les rater
        agent.acceleration = 40f;
        agent.stoppingDistance = .3f;
        agent.autoTraverseOffMeshLink = true;

        var ai = root.AddComponent<Monster>();
        var so = new SerializedObject(ai);
        so.FindProperty("eyes").objectReferenceValue = head;
        so.FindProperty("animator").objectReferenceValue = anim;
        // Consignes : marche (patrouille), course (enquête au bruit), sprint (poursuite).
        // Calme au début ; la progression par livre (étape 8) accélère tout ça.
        so.FindProperty("patrolSpeed").floatValue = 1.6f;
        so.FindProperty("patrolRunSpeed").floatValue = 3.2f;
        so.FindProperty("patrolRunChance").floatValue = .2f;
        so.FindProperty("investigateSpeed").floatValue = 3.2f;
        so.FindProperty("searchSpeed").floatValue = 2.2f;
        so.FindProperty("chaseSpeed").floatValue = 4.4f;
        so.FindProperty("randomPatrolRadius").floatValue = 20f;
        so.ApplyModifiedPropertiesWithoutUndo();

        root.AddComponent<MonsterAudio>();
        root.AddComponent<MonsterSurfaceCrawler>();
        root.AddComponent<MonsterDoorOpener>();

        if (!AssetDatabase.IsValidFolder("Assets/World/Prefabs")) AssetDatabase.CreateFolder("Assets/World", "Prefabs");
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        Debug.Log("[Monstre] Prefab créé : " + PrefabPath);
        BuildClone(fbx, controller);
        return prefab;
    }

    public const string ClonePath = "Assets/World/Prefabs/Clone.prefab";

    // Clone (étape 7) : même modèle et mêmes sons, sans ombre, plus rapide, inoffensif.
    static void BuildClone(GameObject fbx, RuntimeAnimatorController controller)
    {
        var root = new GameObject("Clone");
        if (fbx != null)
        {
            var model = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
            model.name = "Model";
            model.transform.SetParent(root.transform, false);
            var anim = model.GetComponent<Animator>();
            if (anim == null) anim = model.AddComponent<Animator>();
            anim.runtimeAnimatorController = controller;
            anim.applyRootMotion = false;
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        else
        {
            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            Object.DestroyImmediate(body.GetComponent<Collider>());
            body.transform.SetParent(root.transform, false);
            body.transform.localPosition = new Vector3(0, 1f, 0);
            body.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        var agent = root.AddComponent<NavMeshAgent>();
        agent.radius = .3f; agent.height = 1.8f; agent.angularSpeed = 720f; agent.acceleration = 30f; agent.stoppingDistance = .2f;
        root.AddComponent<MonsterClone>();
        PrefabUtility.SaveAsPrefabAsset(root, ClonePath);
        Object.DestroyImmediate(root);
    }
}
