using UnityEngine;

/// <summary>
/// Socle du miroir (rituel du miroir, consignes section 7). Posé dès le début (salon par défaut).
/// E : pose les morceaux de miroir que l'on porte. Avec les 6 morceaux, le miroir est complet : E pour le prendre.
/// Placeholder : un cadre ovale sur pied, les morceaux apparaissent au fur et à mesure.
/// </summary>
public class MirrorPedestal : MonoBehaviour, IInteractable
{
    private Transform[] shardVisuals;
    private Transform mirrorRoot;

    public string Prompt
    {
        get
        {
            var rm = RitualManager.Instance;
            if (rm == null || rm.HasMirror) return string.Empty;
            if (rm.ShardsCarried > 0) return $"[E] Poser {(rm.ShardsCarried > 1 ? $"les {rm.ShardsCarried} morceaux" : "le morceau")} de miroir";
            if (rm.MirrorComplete) return "[E] Prendre le miroir";
            return $"Socle du miroir : {rm.ShardsPlaced} / {rm.ShardsToComplete} morceaux";
        }
    }

    public void Interact(GameObject interactor)
    {
        var rm = RitualManager.Instance;
        if (rm == null) return;
        if (rm.ShardsCarried > 0) rm.DepositShards();
        else if (rm.MirrorComplete && !rm.HasMirror && rm.TakeMirror(interactor) && mirrorRoot != null)
            mirrorRoot.gameObject.SetActive(false);
        Refresh();
    }

    private void Update() => Refresh();

    /// <summary>Affiche autant de morceaux que de morceaux posés.</summary>
    private void Refresh()
    {
        var rm = RitualManager.Instance;
        if (rm == null || shardVisuals == null) return;
        for (int i = 0; i < shardVisuals.Length; i++)
            if (shardVisuals[i] != null) shardVisuals[i].gameObject.SetActive(i < rm.ShardsPlaced && !rm.HasMirror);
        if (mirrorRoot != null && !rm.HasMirror && !mirrorRoot.gameObject.activeSelf) mirrorRoot.gameObject.SetActive(true);   // rendu par un mort (coop)
    }

    // ------------------------------------------------------------------ Création (placeholder)

    /// <summary>Échelle du miroir du socle : 0,9 m de haut x 0,36 = 32 cm, comme le miroir tenu en main.</summary>
    public const float MirrorScale = .36f;
    public const float MirrorHeight = .9f * MirrorScale;

    public static MirrorPedestal Create(Vector3 groundPos, float yaw, int shardCount)
    {
        // le point d'apparition peut être un peu au-dessus du plancher : posé sur le sol réel (il flottait de 5 cm)
        if (Physics.Raycast(groundPos + Vector3.up * .5f, Vector3.down, out RaycastHit sol, 1.5f, ~0, QueryTriggerInteraction.Ignore)) groundPos.y = sol.point.y;
        var root = new GameObject("SocleDuMiroir");
        root.transform.SetPositionAndRotation(groundPos, Quaternion.Euler(0f, yaw, 0f));
        var wood = new Color(.2f, .12f, .06f);

        var sm = SpawnManager.Instance;
        var woodMat = sm != null ? sm.WoodMaterial : null;
        // 09/12/2026 : petit pupitre, le miroir a la taille d'un miroir à main (le même que celui qu'on tient, 32 cm)
        var foot = Part(root.transform, "Pied", new Vector3(0f, .4f, 0f), new Vector3(.07f, .8f, .07f), wood, true);
        var plinth = Part(root.transform, "Base", new Vector3(0f, .02f, 0f), new Vector3(.32f, .04f, .26f), wood * .8f, true);
        var shelf = Part(root.transform, "Tablette", new Vector3(0f, .81f, 0f), new Vector3(.3f, .025f, .16f), wood * .8f, true);
        if (woodMat != null) foreach (var pc in new[] { foot, plinth, shelf }) pc.GetComponent<Renderer>().sharedMaterial = woodMat;

        var mirror = new GameObject("Miroir").transform;
        mirror.SetParent(root.transform, false);
        mirror.localPosition = new Vector3(0f, .99f, .02f);
        mirror.localRotation = Quaternion.Euler(-12f, 0f, 0f);   // appuyé, un peu incliné
        mirror.localScale = Vector3.one * MirrorScale;

        // Cadre (4 montants)
        Part(mirror, "CadreHaut", new Vector3(0f, .42f, 0f), new Vector3(.62f, .06f, .06f), wood * .7f, false);
        Part(mirror, "CadreBas", new Vector3(0f, -.42f, 0f), new Vector3(.62f, .06f, .06f), wood * .7f, false);
        Part(mirror, "CadreG", new Vector3(-.3f, 0f, 0f), new Vector3(.06f, .9f, .06f), wood * .7f, false);
        Part(mirror, "CadreD", new Vector3(.3f, 0f, 0f), new Vector3(.06f, .9f, .06f), wood * .7f, false);
        if (woodMat != null) foreach (var r in mirror.GetComponentsInChildren<Renderer>()) r.sharedMaterial = woodMat;
        // Fond sombre (place des morceaux manquants)
        Part(mirror, "Fond", new Vector3(0f, 0f, .02f), new Vector3(.54f, .78f, .01f), new Color(.04f, .04f, .05f), false);

        // Morceaux : grille 2 x 3
        var shards = new Transform[shardCount];
        for (int i = 0; i < shardCount; i++)
        {
            int col = i % 2, row = i / 2;
            float x = col == 0 ? -.135f : .135f;
            float y = .26f - row * .26f;
            var s = Part(mirror, "Morceau" + (i + 1), new Vector3(x, y, 0f), new Vector3(.25f, .24f, .012f), new Color(.75f, .82f, .9f), false);
            var mat = s.GetComponent<Renderer>().material;
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 1f);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", .95f);
            s.gameObject.SetActive(false);
            shards[i] = s;
        }

        var c = root.AddComponent<BoxCollider>();
        c.center = new Vector3(0f, .6f, 0f);
        c.size = new Vector3(.36f, 1.2f, .3f);

        var p = root.AddComponent<MirrorPedestal>();
        p.shardVisuals = shards;
        p.mirrorRoot = mirror;
        return p;
    }

    private static Transform Part(Transform parent, string name, Vector3 localPos, Vector3 scale, Color color, bool solid)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        if (!solid) Destroy(go.GetComponent<Collider>());
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().material = RandomUtil.Lit(new Color(color.r, color.g, color.b, 1f));
        return go.transform;
    }
}
