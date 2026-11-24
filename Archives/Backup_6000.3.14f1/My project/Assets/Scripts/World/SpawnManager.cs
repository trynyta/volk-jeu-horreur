using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Apparitions aléatoires (consignes section 3, 6, 7) :
/// - clés et codes : UNIQUEMENT dans les zones déjà ouvertes, donc jamais derrière leur propre porte ;
///   la clé / le code d'une zone n'apparaît que quand sa porte est atteignable et son prérequis ouvert
///   → le joueur n'est jamais bloqué ;
/// - livres : 2 au départ, puis 1 par livre brûlé (étape 5 appelle SpawnBook), 6 au total ;
/// - coffres (normaux ou piégés) : quand une zone s'ouvre ;
/// - bougies : dans les pièces fermées (endroits stratégiques) ; allumettes : départ + zones ouvertes ;
/// - croix : de temps en temps, au hasard, en petit nombre.
/// </summary>
[DefaultExecutionOrder(-50)]
public class SpawnManager : MonoBehaviour
{
    public static SpawnManager Instance { get; private set; }

    [Header("Prefabs")]
    [SerializeField] private GameObject keyPrefab;
    [SerializeField] private GameObject codeNotePrefab;
    [SerializeField] private GameObject bookPrefab;
    [SerializeField] private GameObject chestPrefab;
    [SerializeField] private GameObject codeChestPrefab;
    [SerializeField] private ItemData matchItem;
    [SerializeField] private ItemData candleItem;
    [Header("TEMPORAIRE — test (à remettre à 0 / vide après les tests)")]
    [Tooltip("TEST : commence comme si ce nombre de livres était déjà brûlé (0 = partie normale)")]
    [SerializeField, Range(0, 5)] private int testStartBooksBurned;
    [Tooltip("TEST : items dans l'inventaire dès le départ (2 au maximum). Vide = partie normale")]
    [SerializeField] private ItemData[] testStartInventory;
    [SerializeField] private ItemData crossItem;

    [Header("Livres")]
    [SerializeField] private int startBooks = 2;
    [SerializeField] private int totalBooks = 6;
    [Tooltip("Livres dehors (jardin, abri) en même temps, au maximum")]
    [SerializeField] private int maxBooksOutside = 1;
    [Tooltip("Zones considérées comme « dehors »")]
    [SerializeField] private string[] outsideZoneIds = { "Jardin", "Abri" };

    [Header("Coffres")]
    [Tooltip("Coffres ajoutés dans chaque zone quand elle s'ouvre (et au départ pour les zones ouvertes)")]
    [SerializeField] private int chestsPerZone = 1;

    [Header("Allumettes")]
    [SerializeField] private int matchesAtStart = 2;
    [SerializeField] private int matchesPerOpenedZone = 1;

    [Header("Croix")]
    [Tooltip("Croix posées dès le début de la partie")]
    [SerializeField] private int crossesAtStart = 2;
    [Tooltip("Chance qu'une croix apparaisse quand une zone s'ouvre")]
    [SerializeField, Range(0f, 1f)] private float crossChancePerZone = .5f;
    [SerializeField] private float crossIntervalMin = 40f;
    [SerializeField] private float crossIntervalMax = 80f;
    [Tooltip("Nombre total de croix sur la partie")]
    [SerializeField] private int maxCrosses = 10;

    [Header("Divers")]
    [Tooltip("0 = partie différente à chaque fois")]
    [SerializeField] private int seed;

    public struct Record
    {
        public string what;       // "cle", "code", "coffre_code", "livre", "coffre", "bougie", "allumette", "croix"
        public Zone forZone;      // zone que l'objet permet d'ouvrir (clé / code), sinon null
        public Zone inZone;       // zone où il est apparu
        public bool inZoneWasOpen;
        public GameObject obj;
    }

    public readonly List<Record> Records = new List<Record>();
    public int BooksSpawned { get; private set; }
    public int CrossesSpawned { get; private set; }

    private ZoneManager zm;
    private Door[] doors;
    private readonly HashSet<Transform> used = new HashSet<Transform>();
    private readonly HashSet<Zone> provided = new HashSet<Zone>();
    private readonly Dictionary<Transform, Zone> pointZone = new Dictionary<Transform, Zone>();
    private readonly HashSet<string> codes = new HashSet<string>();
    private float nextCross;

    private void Awake()
    {
        Instance = this;
        if (seed != 0) Random.InitState(seed);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (zm != null) zm.OnZoneOpened -= OnZoneOpened;
    }

    private void Start()
    {
        zm = ZoneManager.Instance;
        if (zm == null) { Debug.LogError("SpawnManager : aucun ZoneManager.", this); enabled = false; return; }
        doors = FindObjectsByType<Door>(FindObjectsSortMode.None);
        foreach (Zone z in zm.AllZones)
        {
            foreach (Transform t in z.spawnPoints) if (t != null) pointZone[t] = z;
            if (z.lockType == LockType.Code && !string.IsNullOrEmpty(z.code)) codes.Add(z.code);
        }
        zm.OnZoneOpened += OnZoneOpened;

        // Bougies : dans les pièces fermées
        foreach (Zone z in zm.AllZones)
            if (z.candleInside) SpawnItemInZone(candleItem, z, "bougie");

        foreach (Zone z in zm.OpenZones) SpawnChests(z);
        for (int i = 0; i < matchesAtStart; i++) SpawnItemOpen(matchItem, "allumette");
        for (int i = 0; i < crossesAtStart; i++) SpawnCross();
        // TEST : les livres déjà brûlés comptent comme déjà apparus (6 au total quand même)
        int skipBooks = IsAutoTest() ? 0 : testStartBooksBurned;
        BooksSpawned += skipBooks;
        for (int i = 0; i < startBooks; i++) SpawnBook();
        ProvideUnlocks();
        ScheduleCross();
        Debug.Log($"[Spawn] Départ : {Records.Count} objets placés.");

        if (!IsAutoTest() && (skipBooks > 0 || (testStartInventory != null && testStartInventory.Length > 0)))
            StartCoroutine(ApplyTestStart(skipBooks));
    }

    /// <summary>Le test automatique tourne : les options de test manuel sont ignorées.</summary>
    private static bool IsAutoTest()
    {
        if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-smoketest") >= 0) return true;
#if UNITY_EDITOR
        return UnityEditor.SessionState.GetBool("GameSmokeTest.Restore", false);
#else
        return false;
#endif
    }

    /// <summary>TEMPORAIRE (test) : livres déjà brûlés + inventaire de départ, une image après le début (tout le monde écoute).</summary>
    private System.Collections.IEnumerator ApplyTestStart(int skipBooks)
    {
        yield return null;
        if (skipBooks > 0 && RitualManager.Instance != null) RitualManager.Instance.TestSkipBooks(skipBooks);
        var inv = FindAnyObjectByType<Inventory>();
        if (inv != null && testStartInventory != null)
            for (int i = 0; i < testStartInventory.Length && i < 2; i++)
                if (testStartInventory[i] != null) inv.SetAt(i, testStartInventory[i]);
        Debug.Log($"[Spawn] TEST : départ à {skipBooks} livres brûlés, inventaire de test donné.");
    }

    private void Update()
    {
        if (Time.time >= nextCross)
        {
            SpawnCross();
            ScheduleCross();
        }
    }

    private void SpawnCross()
    {
        if (CrossesSpawned >= maxCrosses) return;
        if (SpawnItemOpen(crossItem, "croix") != null) CrossesSpawned++;
    }

    private void ScheduleCross() => nextCross = Time.time + Random.Range(crossIntervalMin, crossIntervalMax);

    private void OnZoneOpened(Zone z)
    {
        SpawnChests(z);
        for (int i = 0; i < matchesPerOpenedZone; i++) SpawnItemOpen(matchItem, "allumette");
        if (Random.value < crossChancePerZone) SpawnCross();
        ProvideUnlocks();
    }

    // ------------------------------------------------------------------ Clés et codes

    /// <summary>Fait apparaître la clé / le code de chaque zone verrouillée devenue atteignable.</summary>
    private void ProvideUnlocks()
    {
        foreach (Zone z in zm.AllZones)
        {
            if (z.IsOpen || provided.Contains(z) || z.lockType == LockType.Aucun) continue;
            if (z.prerequisite != null && !z.prerequisite.IsOpen) continue;
            if (!Reachable(z)) continue;
            Provide(z);
        }
    }

    /// <summary>Une zone est atteignable si une de ses portes donne sur une zone ouverte.</summary>
    public bool Reachable(Zone z)
    {
        foreach (Door d in doors)
            if (d.zone == z && (d.fromZone == null || d.fromZone.IsOpen)) return true;
        return false;
    }

    private void Provide(Zone z)
    {
        provided.Add(z);
        if (z.lockType == LockType.Code)
        {
            SpawnNote(z.displayName, z.code, z);
        }
        else if (z.keyInCodeChest)
        {
            string c = NewCode();
            var (point, inZone) = FreeOpenPoint();
            if (point == null) return;
            var chest = Instantiate(codeChestPrefab, point.position, Quaternion.Euler(0, Random.Range(0, 360f), 0)).GetComponent<CodeChest>();
            chest.code = c; chest.keyId = z.keyId; chest.keyName = Capitalize(z.keyName);
            Add("coffre_code", z, inZone, chest.gameObject);
            SpawnNote("Coffre à code", c, z);
        }
        else
        {
            var (point, inZone) = FreeOpenPoint();
            if (point == null) return;
            SpawnKeyAt(z.keyId, Capitalize(z.keyName), point.position + Vector3.up * .06f, inZone, z);
        }
    }

    public KeyPickup SpawnKeyAt(string keyId, string name, Vector3 pos, Zone inZone, Zone forZone = null)
    {
        var k = Instantiate(keyPrefab, pos, Quaternion.Euler(0, Random.Range(0, 360f), 0)).GetComponent<KeyPickup>();
        k.keyId = keyId; k.displayName = name; k.name = "Cle_" + keyId;
        if (forZone == null) foreach (Zone z in zm.AllZones) if (z.keyId == keyId) forZone = z;
        if (inZone == null) inZone = ZoneAt(pos);
        Add("cle", forZone, inZone, k.gameObject);
        return k;
    }

    private void SpawnNote(string target, string code, Zone forZone)
    {
        var (point, inZone) = FreeOpenPoint();
        if (point == null) return;
        var n = Instantiate(codeNotePrefab, point.position + Vector3.up * .02f, Quaternion.Euler(0, Random.Range(0, 360f), 0)).GetComponent<CodeNote>();
        n.target = target; n.code = code;
        Add("code", forZone, inZone, n.gameObject);
    }

    private string NewCode()
    {
        string c;
        do c = Random.Range(0, 10000).ToString("0000"); while (!codes.Add(c));
        return c;
    }

    // ------------------------------------------------------------------ Livres, coffres, items

    /// <summary>Fait apparaître un livre dans une zone ouverte (null si les 6 sont déjà apparus).</summary>
    public Book SpawnBook()
    {
        if (BooksSpawned >= totalBooks) return null;
        // Pas plus de maxBooksOutside livres dehors en même temps
        bool outsideFull = BooksOutside() >= maxBooksOutside;
        var (point, inZone) = FreeOpenPoint(z => !outsideFull || !IsOutside(z));
        if (point == null) return null;
        var b = Instantiate(bookPrefab, point.position + Vector3.up * .05f, Quaternion.Euler(0, Random.Range(0, 360f), 0));
        BooksSpawned++;
        b.name = "Livre_" + BooksSpawned;
        Add("livre", null, inZone, b);
        return b.GetComponent<Book>();
    }

    private void SpawnChests(Zone z)
    {
        for (int i = 0; i < chestsPerZone; i++)
        {
            Transform p = FreePointIn(z);
            if (p == null) return;
            var c = Instantiate(chestPrefab, p.position, Quaternion.Euler(0, Random.Range(0, 4) * 90f, 0));
            Add("coffre", null, z, c);
        }
    }

    private GameObject SpawnItemOpen(ItemData item, string what)
    {
        var (point, inZone) = FreeOpenPoint();
        return point == null ? null : SpawnItem(item, point, inZone, what);
    }

    private GameObject SpawnItemInZone(ItemData item, Zone z, string what)
    {
        Transform p = FreePointIn(z);
        return p == null ? null : SpawnItem(item, p, z, what);
    }

    private GameObject SpawnItem(ItemData item, Transform point, Zone inZone, string what)
    {
        if (item == null || item.worldPrefab == null) return null;
        var go = Instantiate(item.worldPrefab, point.position + Vector3.up * .15f, Quaternion.Euler(0, Random.Range(0, 360f), 0));
        if (go.TryGetComponent(out PickupItem p)) p.Data = item;
        Add(what, null, inZone, go);
        return go;
    }

    // ------------------------------------------------------------------ Points d'apparition

    public bool IsOutside(Zone z) => z != null && System.Array.IndexOf(outsideZoneIds, z.zoneId) >= 0;

    /// <summary>Livres pas encore brûlés posés dehors.</summary>
    public int BooksOutside()
    {
        int n = 0;
        foreach (var r in Records)
            if (r.what == "livre" && r.obj != null && IsOutside(r.inZone) && !r.obj.GetComponent<Book>().IsBurning) n++;
        return n;
    }

    private (Transform, Zone) FreeOpenPoint(System.Func<Zone, bool> allow = null)
    {
        var free = new List<Transform>();
        foreach (Transform t in zm.GetOpenSpawnPoints())
            if (!used.Contains(t) && (allow == null || allow(pointZone.TryGetValue(t, out Zone tz) ? tz : null))) free.Add(t);
        if (free.Count == 0)
        {
            Debug.LogWarning("[Spawn] Plus de point libre dans les zones ouvertes : réutilisation.");
            free = zm.GetOpenSpawnPoints();
            if (free.Count == 0) return (null, null);
        }
        Transform pick = free[Random.Range(0, free.Count)];
        used.Add(pick);
        return (pick, pointZone.TryGetValue(pick, out Zone z) ? z : null);
    }

    private Transform FreePointIn(Zone z)
    {
        var free = new List<Transform>();
        foreach (Transform t in z.spawnPoints) if (t != null && !used.Contains(t)) free.Add(t);
        if (free.Count == 0) return null;
        Transform pick = free[Random.Range(0, free.Count)];
        used.Add(pick);
        return pick;
    }

    private Zone ZoneAt(Vector3 pos)
    {
        Zone best = null; float bestD = float.MaxValue;
        foreach (var kv in pointZone)
        {
            float d = (kv.Key.position - pos).sqrMagnitude;
            if (d < bestD) { bestD = d; best = kv.Value; }
        }
        return best;
    }

    private void Add(string what, Zone forZone, Zone inZone, GameObject obj)
    {
        Records.Add(new Record { what = what, forZone = forZone, inZone = inZone, inZoneWasOpen = inZone != null && inZone.IsOpen, obj = obj });
        Debug.Log($"[Spawn] {what}{(forZone != null ? " (" + forZone.displayName + ")" : "")} → {(inZone != null ? inZone.displayName : "?")}");
    }

    private static string Capitalize(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpper(s[0]) + s.Substring(1);
}
