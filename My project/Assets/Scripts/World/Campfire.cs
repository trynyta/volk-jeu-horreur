using UnityEngine;

/// <summary>
/// Feu de camp du jardin (consignes 2 et 3, 25/11/2026) : toujours allumé, dans la partie du jardin la plus proche du départ.
/// E avec une bougie dans l'inventaire : elle s'allume (bruit très fort, RitualManager). Remplace les allumettes.
/// Placeholder : cercle de pierres, bûches, flammes émissives, lumière qui vacille, crépitement.
/// Posé dans la scène par l'éditeur (Corrections0712), forme créée par Create().
/// </summary>
public class Campfire : MonoBehaviour, IInteractable
{
    [SerializeField] private Light fireLight;
    [SerializeField] private Transform flames;
    [SerializeField] private float lightIntensity = 4.6f;
    [SerializeField] private float crackleVolume = .35f;
    [SerializeField] private float crackleDistance = 12f;
    [Tooltip("Faux pour un feu secondaire (chaudière) : Instance reste le feu de camp du jardin.")]
    [SerializeField] private bool mainFire = true;
    [SerializeField] private string fireLabel = "Feu de camp";

    private static Inventory playerInventory;
    private AudioSource crackle;
    private Vector3 flamesScale = Vector3.one;

    public static Campfire Instance { get; private set; }

    public string Prompt
    {
        get
        {
            var inv = PlayerInv();
            if (inv != null && inv.IndexOf(ItemType.Candle) >= 0) return "[E] Allumer la bougie au feu";
            return fireLabel + " (il faut une bougie à allumer)";
        }
    }

    public bool IsMainFire => mainFire;

    private void Awake()
    {
        if (mainFire) Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Start()
    {
        if (flames != null) flamesScale = flames.localScale;
        crackle = SoundManager.CreateLoop(Sfx.FireCrackle, gameObject, crackleVolume, true, crackleDistance);
        crackle.Play();
    }

    private void Update()
    {
        // Flammes vivantes : la lumière et les flammes vacillent
        float flick = .75f + Mathf.PerlinNoise(Time.time * 7f, .3f) * .5f;
        if (fireLight != null) fireLight.intensity = lightIntensity * flick;
        if (flames != null) flames.localScale = new Vector3(flamesScale.x, flamesScale.y * (.8f + .4f * Mathf.PerlinNoise(Time.time * 9f, 2f)), flamesScale.z);
    }

    public void Interact(GameObject interactor)
    {
        var inv = interactor.GetComponent<Inventory>();
        if (inv == null || RitualManager.Instance == null) return;
        RitualManager.Instance.LightCandleAtFire(inv, interactor);
    }

    private static Inventory PlayerInv()
    {
        if (playerInventory == null)
            playerInventory = PlayerController.Local != null ? PlayerController.Local.GetComponent<Inventory>() : FindAnyObjectByType<Inventory>();   // en coop : pas celui du double
        return playerInventory;
    }

    // ------------------------------------------------------------------ Création (éditeur)

    /// <summary>Crée le feu de camp posé au sol en 'groundPos'.</summary>
    public static Campfire Create(Vector3 groundPos, Transform parent)
    {
        var root = new GameObject("FeuDeCamp");
        root.transform.SetParent(parent, true);
        root.transform.position = groundPos;

        var stone = new Color(.32f, .31f, .3f);
        for (int i = 0; i < 9; i++)
        {
            float a = i * 40f * Mathf.Deg2Rad;
            var s = Part(root.transform, PrimitiveType.Sphere, "Pierre_" + i, new Vector3(Mathf.Sin(a) * .62f, .08f, Mathf.Cos(a) * .62f),
                         new Vector3(.3f, .2f, .26f) * (.85f + (i % 3) * .1f), stone, Quaternion.Euler(0f, i * 37f, 0f));
            s.GetComponent<Renderer>().sharedMaterial.SetFloat("_Smoothness", .1f);
        }
        // Bûches en tipi : posées autour, penchées vers le centre (les flammes sortent au milieu)
        var wood = new Color(.24f, .15f, .08f);
        for (int i = 0; i < 5; i++)
        {
            float a = i * 72f;
            var dir = Quaternion.Euler(0f, a, 0f) * Vector3.forward;
            Part(root.transform, PrimitiveType.Cylinder, "Buche_" + i, dir * .2f + Vector3.up * .2f, new Vector3(.09f, .25f, .09f), wood,
                 Quaternion.Euler(0f, a, 0f) * Quaternion.Euler(-35f, 0f, 0f));
        }
        Part(root.transform, PrimitiveType.Cylinder, "Cendres", new Vector3(0f, .03f, 0f), new Vector3(1.05f, .03f, 1.05f), new Color(.08f, .07f, .06f), Quaternion.identity);
        Part(root.transform, PrimitiveType.Cylinder, "Braises", new Vector3(0f, .06f, 0f), new Vector3(.5f, .02f, .5f), new Color(.9f, .25f, .03f), Quaternion.identity, true);

        // Flammes : formes émissives sans ombre, plus claires au cœur
        var flames = new GameObject("Flammes").transform;
        flames.SetParent(root.transform, false);
        flames.localPosition = new Vector3(0f, .08f, 0f);
        var fireCols = new[] { new Color(1f, .3f, .04f), new Color(1f, .45f, .08f), new Color(1f, .6f, .15f), new Color(1f, .8f, .35f) };
        var places = new[] { new Vector3(-.09f, .3f, .04f), new Vector3(.08f, .28f, -.05f), new Vector3(0f, .36f, .06f), new Vector3(0f, .32f, 0f) };
        var sizes = new[] { new Vector3(.26f, .6f, .26f), new Vector3(.24f, .55f, .24f), new Vector3(.2f, .7f, .2f), new Vector3(.16f, .45f, .16f) };
        for (int i = 0; i < fireCols.Length; i++)
        {
            var f = Part(flames, PrimitiveType.Sphere, "Flamme_" + i, places[i], sizes[i], fireCols[i], Quaternion.identity, true);
            var r = f.GetComponent<Renderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        var lightGo = new GameObject("Lumiere_Feu");
        lightGo.transform.SetParent(root.transform, false);
        lightGo.transform.localPosition = new Vector3(0f, .7f, 0f);
        var l = lightGo.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = new Color(1f, .55f, .22f);
        l.range = 9f;
        l.intensity = 4.6f;
        l.shadows = LightShadows.Soft;

        // Zone solide (on ne marche pas dans le feu) et visée
        var col = root.AddComponent<CapsuleCollider>();
        col.center = new Vector3(0f, .5f, 0f);
        col.radius = .7f;
        col.height = 1f;

        var c = root.AddComponent<Campfire>();
        c.fireLight = l;
        c.flames = flames;
        return c;
    }

    // lumineux = matériau non éclairé (flammes, braises) : toujours vif, même dans le noir
    private static Transform Part(Transform parent, PrimitiveType type, string name, Vector3 localPos, Vector3 scale, Color color, Quaternion rot, bool lumineux = false)
    {
        var go = GameObject.CreatePrimitive(type);
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = rot;
        go.transform.localScale = scale;
        var shader = Shader.Find(lumineux ? "Universal Render Pipeline/Unlit" : "Universal Render Pipeline/Lit");
        var mat = new Material(shader) { color = color };
        go.GetComponent<Renderer>().sharedMaterial = mat;
        return go.transform;
    }
}
