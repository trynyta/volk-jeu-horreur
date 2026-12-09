using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Apparitions aléatoires (consignes section 3, 6, 7) :
/// - clés et codes : UNIQUEMENT dans les zones déjà ouvertes, donc jamais derrière leur propre porte ;
///   la clé / le code d'une zone n'apparaît que quand sa porte est atteignable et son prérequis ouvert
///   → le joueur n'est jamais bloqué ;
/// - rituel du miroir : chaque photo de famille apparaît dans la pièce de la personne, avec son réceptacle,
///   seulement quand cette pièce est ouverte ; 2 au départ, puis 1 par rituel accompli, 6 au total ;
///   le socle du miroir est posé dès le début (salon) ;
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
    [SerializeField] private GameObject chestPrefab;
    [SerializeField] private GameObject codeChestPrefab;
    [Header("Socle et réceptacles (bois et modèle Blender, branchés par AmenagementPieces)")]
    [SerializeField] private Material woodMaterial;
    [SerializeField] private GameObject receptacleModel;
    public Material WoodMaterial => woodMaterial;
    public GameObject ReceptacleModel => receptacleModel;
    [Tooltip("Modèles des 6 photos, dans l'ordre de FamilyMember")]
    [SerializeField] private GameObject[] photoModels;
    [SerializeField] private GameObject shardModel;
    public GameObject PhotoModel(FamilyMember m) => photoModels != null && (int)m < photoModels.Length ? photoModels[(int)m] : null;
    public GameObject ShardModel => shardModel;
    [SerializeField] private GameObject heldMirrorModel;
    public GameObject HeldMirrorModel => heldMirrorModel;

    /// <summary>Modèle FBX posé tel quel (sans ses collisions) sous un objet créé en jeu.</summary>
    public static Transform PlaceModel(GameObject model, Transform parent, Vector3 localPos)
    {
        var go = Instantiate(model, parent);
        go.transform.localPosition = localPos;
        go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f) * model.transform.rotation;
        foreach (var c in go.GetComponentsInChildren<Collider>()) Destroy(c);
        return go.transform;
    }
    [SerializeField] private ItemData candleItem;
    [Header("TEMPORAIRE — test (à remettre à 0 / vide après les tests)")]
    [Tooltip("TEST : commence comme si ce nombre de livres était déjà brûlé (0 = partie normale)")]
    [SerializeField, Range(0, 5)] private int testStartBooksBurned;
    [Tooltip("TEST : items dans l'inventaire dès le départ (2 au maximum). Vide = partie normale")]
    [SerializeField] private ItemData[] testStartInventory;
    [SerializeField] private ItemData crossItem;

    [System.Serializable]
    public class PhotoRoom
    {
        public FamilyMember member;
        [Tooltip("Identifiant de la zone qui contient sa chambre (la photo n'apparaît que quand cette zone est ouverte)")]
        public string zoneId;
        [Tooltip("Chambre de la personne (nom du groupe de points d'apparition, ex. Chambre1). Vide = n'importe où dans la zone")]
        public string room;
    }

    [Header("Rituel du miroir (essai, à revoir avec la map définitive)")]
    [Tooltip("Chambre de chaque membre de la famille : sa photo et son réceptacle y apparaissent.")]
    [SerializeField] private PhotoRoom[] photoRooms =
    {
        // Grands-parents : chambre 1 (ils dormaient ensemble)
        new PhotoRoom { member = FamilyMember.GrandMere, zoneId = "Etage1", room = "Chambre1" },
        new PhotoRoom { member = FamilyMember.GrandPere, zoneId = "Etage1", room = "Chambre1" },
        // Parents : chambre 2
        new PhotoRoom { member = FamilyMember.Mere, zoneId = "Etage1", room = "Chambre2" },
        new PhotoRoom { member = FamilyMember.Pere, zoneId = "Etage1", room = "Chambre2" },
        // Les 2 petites filles : chambre d'enfant (étage 2)
        new PhotoRoom { member = FamilyMember.Fille1, zoneId = "Etage2", room = "ChambreEnfant" },
        new PhotoRoom { member = FamilyMember.Fille2, zoneId = "Etage2", room = "ChambreEnfant" },
    };
    [Tooltip("Photos disponibles au départ")]
    [SerializeField] private int startPhotos = 2;
    [Tooltip("Zone du socle du miroir (posé dès le début)")]
    [SerializeField] private string pedestalZoneId = "Salon";

    [Tooltip("Zones considérées comme « dehors »")]
    [SerializeField] private string[] outsideZoneIds = { "Jardin", "Abri" };

    [Header("Coffres")]
    [Tooltip("Coffres ajoutés dans chaque zone quand elle s'ouvre (et au départ pour les zones ouvertes)")]
    [SerializeField] private int chestsPerZone = 1;


    [Header("Bougies")]
    [Tooltip("Bougies posées dans la maison au départ (zones ouvertes, jamais dehors)")]
    // 3 = +50 % (demande du 08/12) ; nom changé pour ignorer l'ancienne valeur 2 enregistrée dans la scène
    [SerializeField] private int candlesInHouse = 3;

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
    /// <summary>Photos de famille apparues (nom gardé de l'ancien système des livres).</summary>
    public int BooksSpawned { get; private set; }
    public int PhotosSpawned => BooksSpawned;
    public int CrossesSpawned { get; private set; }
    public MirrorPedestal Pedestal { get; private set; }

    private readonly HashSet<FamilyMember> photosDone = new HashSet<FamilyMember>();
    private int pendingPhotos;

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
        if (seed != 0 && !Net.Active) GameRandom.InitState(seed);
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
        doors = FindObjectsByType<Door>();
        foreach (Zone z in zm.AllZones)
        {
            foreach (Transform t in z.spawnPoints) if (t != null) pointZone[t] = z;
            if (z.lockType == LockType.Code && !string.IsNullOrEmpty(z.code)) codes.Add(z.code);
        }
        zm.OnZoneOpened += OnZoneOpened;

        // Bougies : 3 au départ dans la maison (2 le 07/12, +50 % le 08/12), puis une nouvelle à chaque bougie utilisée ou perdue
        for (int i = 0; i < candlesInHouse; i++) OnCandleUsed();

        foreach (Zone z in zm.OpenZones) SpawnChests(z);
        for (int i = 0; i < crossesAtStart; i++) SpawnCross();
        // Rituel du miroir : socle dès le début, puis les premières photos.
        // TEST : les rituels déjà accomplis comptent comme des photos déjà utilisées (6 au total quand même)
        int skipBooks = IsAutoTest() ? 0 : testStartBooksBurned;
        SpawnPedestal();
        for (int i = 0; i < skipBooks; i++) MarkPhotoUsedForTest();
        pendingPhotos = startPhotos;
        TrySpawnPendingPhotos();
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
        if (!Net.IsClient && Time.time >= nextCross)   // coop : l'hôte décide, l'invité reçoit l'action
        {
            ScheduleCross();
            NetGame.World(new NetAction { type = NetAction.Cross });
        }
    }

    /// <summary>Croix qui apparaît avec le temps (action rejouée sur les deux PC en coop).</summary>
    public void SpawnCrossNow() => SpawnCross();

    private void SpawnCross()
    {
        if (CrossesSpawned >= maxCrosses) return;
        if (SpawnItemOpen(crossItem, "croix") != null) CrossesSpawned++;
    }

    private void ScheduleCross() => nextCross = Time.time + Random.Range(crossIntervalMin, crossIntervalMax);

    private void OnZoneOpened(Zone z)
    {
        SpawnChests(z);
        if (GameRandom.value < crossChancePerZone) SpawnCross();
        ProvideUnlocks();
        TrySpawnPendingPhotos();   // une photo en attente peut apparaître dans la pièce qui vient de s'ouvrir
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
            var chest = Instantiate(codeChestPrefab, point.position, Quaternion.Euler(0, GameRandom.Range(0, 360f), 0)).GetComponent<CodeChest>();
            RandomUtil.Ground(chest.transform);
            chest.code = c; chest.keyId = z.keyId; chest.keyName = Capitalize(z.keyName);
            Add("coffre_code", z, inZone, chest.gameObject);
            SpawnNote("Coffre à code", c, z);
        }
        else
        {
            // Une seule clé dehors, bien en vue sur le capot de la voiture ; les autres sont dans la maison
            var car = z.zoneId == "Abri" ? GameObject.Find("Voiture_Abandonnee_Mesh") : null;
            if (car != null && car.transform.parent != null)
            {
                SpawnKeyAt(z.keyId, Capitalize(z.keyName), HoodPoint(car.transform.parent), null, z);
                return;
            }
            var (point, inZone) = FreeOpenPoint(o => !IsOutside(o));
            if (point == null) return;
            SpawnKeyAt(z.keyId, Capitalize(z.keyName), point.position + Vector3.up * .06f, inZone, z);
        }
    }

    /// <summary>Dessus du capot ou du coffre : un point de la carrosserie (le plus gros rendu du modèle, pas l'intérieur)
    /// où la collision du joueur et le maillage coïncident, sinon au sol à côté de la portière.</summary>
    public static Vector3 HoodPoint(Transform model)
    {
        Renderer body = null;
        foreach (var r in model.GetComponentsInChildren<Renderer>())
            if (!r.name.Contains("Verre") && (body == null || r.bounds.size.sqrMagnitude > body.bounds.size.sqrMagnitude)) body = r;
        if (body == null) return model.position;
        Bounds b = body.bounds;
        var col = body.GetComponent<MeshCollider>();
        if (col == null) col = body.gameObject.AddComponent<MeshCollider>();
        Vector3 along = b.size.x > b.size.z ? Vector3.right * b.extents.x : Vector3.forward * b.extents.z;
        foreach (float k in new[] { .55f, -.55f, .45f, -.45f, .65f, -.65f })
        {
            Vector3 top = b.center + along * k; top.y = b.max.y + 1f;
            if (!col.Raycast(new Ray(top, Vector3.down), out RaycastHit mesh, b.size.y + 2f)) continue;
            if (mesh.point.y < b.min.y + .5f || mesh.point.y > b.min.y + 1.3f) continue;   // ni le toit ni le sol
            if (Physics.Raycast(top, Vector3.down, out RaycastHit any, b.size.y + 2f, ~0, QueryTriggerInteraction.Ignore)
                && any.point.y > mesh.point.y + .03f) continue;                            // caché dans une collision (habitacle)
            return mesh.point + Vector3.up * .01f;
        }
        Vector3 side = b.size.x > b.size.z ? Vector3.forward * (b.extents.z + .7f) : Vector3.right * (b.extents.x + .7f);
        Vector3 g = b.center - side; g.y = b.max.y + 1f;
        return Physics.Raycast(g, Vector3.down, out RaycastHit h, b.size.y + 5f, ~0, QueryTriggerInteraction.Ignore) ? h.point : new Vector3(g.x, b.min.y, g.z);
    }

    public KeyPickup SpawnKeyAt(string keyId, string name, Vector3 pos, Zone inZone, Zone forZone = null)
    {
        var k = Instantiate(keyPrefab, pos, Quaternion.Euler(0, GameRandom.Range(0, 360f), 0)).GetComponent<KeyPickup>();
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
        var n = Instantiate(codeNotePrefab, point.position + Vector3.up * .02f, Quaternion.Euler(0, GameRandom.Range(0, 360f), 0)).GetComponent<CodeNote>();
        RandomUtil.Ground(n.transform);
        n.target = target; n.code = code;
        Add("code", forZone, inZone, n.gameObject);
    }

    private string NewCode()
    {
        string c;
        do c = GameRandom.Range(0, 10000).ToString("0000"); while (!codes.Add(c));
        return c;
    }

    // ------------------------------------------------------------------ Livres, coffres, items

    // ------------------------------------------------------------------ Rituel du miroir

    /// <summary>
    /// Une bougie vient d'être utilisée (photo brûlée) ou perdue (éteinte au bout de 2 min, lâchée allumée) :
    /// une nouvelle apparaît ailleurs dans la maison, dans une zone ouverte (consignes section 5).
    /// </summary>
    public void OnCandleUsed()
    {
        var (point, inZone) = FreeOpenPoint(z => !IsOutside(z));
        if (point != null) SpawnItem(candleItem, point, inZone, "bougie");
    }

    /// <summary>Un rituel vient d'être accompli : une nouvelle photo devient disponible.</summary>
    public void OnRitualDone()
    {
        pendingPhotos++;
        TrySpawnPendingPhotos();
    }

    /// <summary>
    /// Fait apparaître les photos en attente, chacune dans la pièce de la personne, avec son réceptacle.
    /// Une photo dont la pièce est encore fermée attend que la pièce s'ouvre (le joueur n'est jamais bloqué).
    /// La personne est tirée au hasard parmi celles dont la pièce est ouverte.
    /// </summary>
    private void TrySpawnPendingPhotos()
    {
        while (pendingPhotos > 0 && BooksSpawned < totalPhotos)
        {
            var candidates = new List<PhotoRoom>();
            foreach (PhotoRoom pr in photoRooms)
            {
                if (pr == null || photosDone.Contains(pr.member)) continue;
                Zone z = FindZone(pr.zoneId);
                if (z != null && z.IsOpen) candidates.Add(pr);
            }
            if (candidates.Count == 0) return;   // attend qu'une pièce s'ouvre

            PhotoRoom pick = candidates[GameRandom.Range(0, candidates.Count)];
            if (!SpawnPhoto(pick)) return;
            pendingPhotos--;
        }
    }

    private int totalPhotos => photoRooms != null ? Mathf.Min(photoRooms.Length, 6) : 0;

    private bool SpawnPhoto(PhotoRoom pr)
    {
        Zone z = FindZone(pr.zoneId);
        // D'abord dans la chambre de la personne, sinon ailleurs dans la même zone
        Transform photoPoint = FreePointInRoom(z, pr.room) ?? FreePointIn(z);
        Transform recPoint = FreePointInRoom(z, pr.room) ?? FreePointIn(z);
        // Zone pleine : on se rabat sur une autre zone ouverte de la maison (jamais dehors)
        if (photoPoint == null) photoPoint = FreeOpenPoint(oz => !IsOutside(oz)).Item1;
        if (recPoint == null) recPoint = FreeOpenPoint(oz => !IsOutside(oz)).Item1;
        if (photoPoint == null || recPoint == null) return false;

        var photo = FamilyPhoto.CreatePickup(pr.member, photoPoint.position + Vector3.up * .05f,
                                             Quaternion.Euler(0f, GameRandom.Range(0f, 360f), 0f));
        var rec = PhotoReceptacle.Create(pr.member, recPoint.position, GameRandom.Range(0, 4) * 90f);
        photosDone.Add(pr.member);
        BooksSpawned++;
        Add("photo", null, ZoneAt(photoPoint.position), photo.gameObject);
        Add("receptacle", null, ZoneAt(recPoint.position), rec.gameObject);
        return true;
    }

    /// <summary>TEST : une personne dont le rituel est déjà « fait » (pas de photo pour elle).</summary>
    private void MarkPhotoUsedForTest()
    {
        foreach (PhotoRoom pr in photoRooms)
        {
            if (pr == null || photosDone.Contains(pr.member)) continue;
            photosDone.Add(pr.member);
            BooksSpawned++;
            return;
        }
    }

    private void SpawnPedestal()
    {
        Zone z = FindZone(pedestalZoneId);
        Transform p = z != null ? FreePointIn(z) : null;
        if (p == null) p = FreeOpenPoint(oz => !IsOutside(oz)).Item1;
        if (p == null) { Debug.LogError("[Spawn] Aucun point pour le socle du miroir.", this); return; }
        Pedestal = MirrorPedestal.Create(p.position, GameRandom.Range(0, 4) * 90f, RitualManager.Instance != null ? RitualManager.Instance.ShardsToComplete : 6);
        Add("socle", null, ZoneAt(p.position), Pedestal.gameObject);
    }

    /// <summary>Point libre dans une pièce précise de la zone (points rangés par pièce : PointsApparition/NomDeLaPiece).</summary>
    private Transform FreePointInRoom(Zone z, string room)
    {
        if (z == null || string.IsNullOrEmpty(room)) return null;
        var free = new List<Transform>();
        foreach (Transform t in z.spawnPoints)
            if (t != null && !used.Contains(t) && t.parent != null && t.parent.name == room) free.Add(t);
        if (free.Count == 0) return null;
        Transform pick = free[GameRandom.Range(0, free.Count)];
        used.Add(pick);
        return pick;
    }

    private Zone FindZone(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        foreach (Zone z in zm.AllZones) if (z.zoneId == id) return z;
        return null;
    }

    private void SpawnChests(Zone z)
    {
        for (int i = 0; i < chestsPerZone; i++)
        {
            Transform p = FreePointIn(z);
            if (p == null) return;
            var c = Instantiate(chestPrefab, p.position, Quaternion.Euler(0, GameRandom.Range(0, 4) * 90f, 0));
            RandomUtil.Ground(c.transform);
            Add("coffre", null, z, c);
        }
    }

    private GameObject SpawnItemOpen(ItemData item, string what)
    {
        var (point, inZone) = FreeOpenPoint();
        return point == null ? null : SpawnItem(item, point, inZone, what);
    }

    private GameObject SpawnItem(ItemData item, Transform point, Zone inZone, string what)
    {
        if (item == null || item.worldPrefab == null) return null;
        var go = Instantiate(item.worldPrefab, point.position + Vector3.up * .15f, Quaternion.Euler(0, GameRandom.Range(0, 360f), 0));
        if (go.TryGetComponent(out PickupItem p)) p.Data = item;
        Add(what, null, inZone, go);
        return go;
    }

    // ------------------------------------------------------------------ Points d'apparition

    public bool IsOutside(Zone z) => z != null && System.Array.IndexOf(outsideZoneIds, z.zoneId) >= 0;

    /// <summary>Photos posées dehors (jamais : elles sont toutes dans la maison).</summary>
    public int BooksOutside()
    {
        int n = 0;
        foreach (var r in Records)
            if (r.what == "photo" && r.obj != null && IsOutside(r.inZone)) n++;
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
            // réutilise un point déjà pris, mais garde le filtre (bougies et clés jamais dehors)
            free = zm.GetOpenSpawnPoints().FindAll(t => allow == null || allow(pointZone.TryGetValue(t, out Zone tz) ? tz : null));
            if (free.Count == 0) free = zm.GetOpenSpawnPoints();
            if (free.Count == 0) return (null, null);
        }
        Transform pick = free[GameRandom.Range(0, free.Count)];
        used.Add(pick);
        return (pick, pointZone.TryGetValue(pick, out Zone z) ? z : null);
    }

    private Transform FreePointIn(Zone z)
    {
        var free = new List<Transform>();
        foreach (Transform t in z.spawnPoints) if (t != null && !used.Contains(t)) free.Add(t);
        if (free.Count == 0) return null;
        Transform pick = free[GameRandom.Range(0, free.Count)];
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
