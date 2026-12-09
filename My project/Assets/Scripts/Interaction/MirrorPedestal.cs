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

    public static MirrorPedestal Create(Vector3 groundPos, float yaw, int shardCount)
    {
        var root = new GameObject("SocleDuMiroir");
        root.transform.SetPositionAndRotation(groundPos, Quaternion.Euler(0f, yaw, 0f));
        var wood = new Color(.2f, .12f, .06f);

        var sm = SpawnManager.Instance;
        var woodMat = sm != null ? sm.WoodMaterial : null;
        var foot = Part(root.transform, "Pied", new Vector3(0f, .45f, 0f), new Vector3(.2f, .9f, .2f), wood, true);
        var plinth = Part(root.transform, "Base", new Vector3(0f, .03f, 0f), new Vector3(.6f, .06f, .45f), wood * .8f, true);
        if (woodMat != null) { foot.GetComponent<Renderer>().sharedMaterial = woodMat; plinth.GetComponent<Renderer>().sharedMaterial = woodMat; }

        var mirror = new GameObject("Miroir").transform;
        mirror.SetParent(root.transform, false);
        mirror.localPosition = new Vector3(0f, 1.35f, 0f);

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
        c.center = new Vector3(0f, .9f, 0f);
        c.size = new Vector3(.7f, 1.8f, .4f);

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
