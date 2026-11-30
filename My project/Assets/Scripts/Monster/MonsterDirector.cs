using System;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Le monstre n'est PAS dans la maison au début (consignes section 8) :
/// il apparaît quand le premier livre est brûlé, loin du joueur, dans une zone ouverte.
/// </summary>
public class MonsterDirector : MonoBehaviour
{
    public static MonsterDirector Instance { get; private set; }

    [SerializeField] private GameObject monsterPrefab;
    [Tooltip("Table de progression par livre brûlé (consignes section 8)")]
    [SerializeField] private MonsterProgression progression;
    [Tooltip("Distance minimale au joueur pour l'apparition")]
    [SerializeField] private float minSpawnDistance = 20f;
    [Tooltip("Réveil après l'apparition (s) : il erre, n'entend pas le rituel et ne poursuit pas (sauf tout près)")]
    [SerializeField] private float wakeUpCalmTime = 25f;

    [Header("Humeur du monstre")]
    [Tooltip("Tire l'humeur au hasard en début de partie. Décoché = humeur imposée ci-dessous")]
    [SerializeField] private bool randomMood = true;
    [SerializeField] private MonsterMood forcedMood = MonsterMood.Chasseur;
    [Tooltip("Rôdeur : distance max entre une cachette et un point de patrouille d'une zone ouverte")]
    [SerializeField] private float hidingPatrolRadius = 10f;

    public Monster Current { get; private set; }
    public MonsterMood Mood { get; private set; }
    private float howlTimer;
    public MonsterProgression Progression => progression;
    public event Action<Monster> OnMonsterSpawned;

    private void Awake()
    {
        Instance = this;
        if (progression != null) MonsterProgression.Active = progression;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (RitualManager.Instance != null) RitualManager.Instance.OnBookBurned -= OnBookBurned;
    }

    private void Start()
    {
        if (RitualManager.Instance != null) RitualManager.Instance.OnBookBurned += OnBookBurned;
        else Debug.LogWarning("MonsterDirector : pas de RitualManager, le monstre n'apparaîtra pas.", this);
        var moods = (MonsterMood[])Enum.GetValues(typeof(MonsterMood));
        SetMood(randomMood ? moods[UnityEngine.Random.Range(0, moods.Length)] : forcedMood);

        // Consigne 25/11/2026 : le monstre est là dès le début, inoffensif jusqu'à la première photo brûlée
        if (spawnAtStart && (RitualManager.Instance == null || RitualManager.Instance.BooksBurned == 0))
        {
            Spawn(silent: true);
            if (Current != null) Current.Harmless = true;
        }
    }

    [Header("Présence dès le début (consigne 25/11/2026)")]
    [SerializeField] private bool spawnAtStart = true;
    [Tooltip("Screamer si le joueur reste plus près que cette distance...")]
    [SerializeField] private float scareDistance = 2f;
    [Tooltip("... pendant plus de ce temps (s)")]
    [SerializeField] private float scareTime = 3f;
    private float closeTimer;

    /// <summary>Inoffensif : le joueur reste trop près trop longtemps → screamer violent, puis il disparaît plus loin.</summary>
    private void UpdateHarmlessScare()
    {
        if (Current == null || !Current.Harmless || GameManager.Instance == null || GameManager.Instance.IsJumpscaring) { closeTimer = 0f; return; }
        var player = Current.Player;
        if (player == null) return;
        if (Vector3.Distance(player.position, Current.transform.position) < scareDistance) closeTimer += Time.deltaTime;
        else closeTimer = 0f;
        if (closeTimer < scareTime) return;
        closeTimer = 0f;
        var m = Current;
        GameManager.Instance.Jumpscare(m, () =>
        {
            Vector3 p = PickSpawnPoint();
            var agent = m.GetComponent<NavMeshAgent>();
            if (agent != null && agent.isOnNavMesh) agent.Warp(p); else m.transform.position = p;
        });
    }

    /// <summary>Applique une humeur (vitesse, ouïe, clones, cachettes, patrouille, sons).</summary>
    public void SetMood(MonsterMood mood)
    {
        Mood = mood;
        var settings = progression != null ? progression.GetMood(mood) : null;
        if (settings == null) foreach (var m in MonsterProgression.DefaultMoods()) if (m.mood == mood) settings = m;
        MonsterProgression.ActiveMood = settings;

        var hiding = FindAnyObjectByType<PlayerHiding>();
        if (hiding != null) hiding.SetMaxHideTime(settings != null ? settings.maxHideTime : 0f);
        howlTimer = NextHowl();

        if (Current != null)
        {
            Current.ApplyLevel(MonsterProgression.Current);
            RefreshPatrol();
        }
        Debug.Log($"[Monstre] Humeur : {mood}");
    }

    private float NextHowl()
    {
        var m = MonsterProgression.ActiveMood;
        return m != null && m.howlInterval.y > 0f ? UnityEngine.Random.Range(m.howlInterval.x, m.howlInterval.y) : -1f;
    }

    /// <summary>Humeur « Chasseur » : hurlements fréquents (indice pour la deviner).</summary>
    private void Update()
    {
        UpdateHarmlessScare();
        if (howlTimer < 0f || Current == null || Current.IsDead || !Current.isActiveAndEnabled) return;
        if (GameManager.Instance != null && GameManager.Instance.IsGameOver) return;
        howlTimer -= Time.deltaTime;
        if (howlTimer > 0f) return;
        howlTimer = NextHowl();
        if (Current.State != MonsterState.Chase)
            SoundManager.Play(Sfx.MonsterGrowl, Current.HeadPosition, 1f, 60f, .2f);
    }

    private void OnBookBurned(int burned)
    {
        if (burned == 1 && Current == null) Spawn();
        if (burned >= 1 && Current != null && Current.Harmless)
        {
            // Première photo brûlée : il devient dangereux (règles de chasse, réveil compris)
            Current.Harmless = false;
            Current.Calm(wakeUpCalmTime);
            HUD.Message("Quelque chose a changé... il a faim.", 4f);
            SoundManager.Play(Sfx.MonsterGrowl, Current.HeadPosition, 1f, 60f, 0f);
        }
        ApplyLevel(burned);
    }

    /// <summary>Le monstre devient plus dangereux à chaque livre brûlé (niveau 1 à 5).</summary>
    private void ApplyLevel(int burned)
    {
        if (Current == null || burned < 1 || burned > 5) return;
        var level = MonsterProgression.Current;
        Current.ApplyLevel(level);
        Debug.Log($"[Monstre] Niveau {burned} : {level.behaviour} (vitesse x{level.speedMultiplier}, clones {level.maxClones})");
    }

    /// <summary>Fait apparaître le monstre (une seule fois) au point le plus adapté.</summary>
    public Monster Spawn() => Spawn(false);

    public Monster Spawn(bool silent)
    {
        if (Current != null) return Current;
        if (monsterPrefab == null) { Debug.LogError("MonsterDirector : prefab du monstre manquant.", this); return null; }

        Vector3 pos = PickSpawnPoint();
        var go = Instantiate(monsterPrefab, pos, Quaternion.Euler(0, UnityEngine.Random.Range(0, 360f), 0));
        go.name = "Monstre";
        Current = go.GetComponent<Monster>();
        Current.Calm(wakeUpCalmTime);
        RefreshPatrol();
        if (ZoneManager.Instance != null) ZoneManager.Instance.OnZoneOpened += _ => RefreshPatrol();
        Debug.Log($"[Monstre] Apparition à {pos}");
        if (!silent)
        {
            HUD.Message("Quelque chose s'est réveillé dans la maison...", 4f);
            SoundManager.Play(Sfx.MonsterGrowl, pos + Vector3.up * 1.5f, 1f, 60f, 0f);
        }
        OnMonsterSpawned?.Invoke(Current);
        return Current;
    }

    /// <summary>Victoire par le reflet : le monstre tombe là où il est (posé sur le sol le plus proche).</summary>
    public void DefeatMonsterAt(Monster m)
    {
        if (m == null) { DefeatMonster(); return; }
        Vector3 pos = m.transform.position;
        // Au mur ou au plafond : il retombe sur le sol le plus proche
        if (NavMesh.SamplePosition(pos, out NavMeshHit hit, 4f, NavMesh.AllAreas)) pos = hit.position;
        m.Defeat(pos);
        Debug.Log($"[Monstre] A vu son reflet : vaincu, au sol en {pos}");
    }

    /// <summary>Victoire (tests) : le monstre s'effondre, au sol et immobile, quelque part dans la maison (loin du joueur).</summary>
    public void DefeatMonster()
    {
        if (Current == null) Spawn();
        if (Current == null) return;
        if (!Current.gameObject.activeSelf) Current.gameObject.SetActive(true);

        var player = FindAnyObjectByType<PlayerController>();
        Vector3 p = player != null ? player.transform.position : Vector3.zero;
        Vector3 best = Current.transform.position;
        float bestD = -1f;
        var zm = ZoneManager.Instance;
        if (zm != null)
            foreach (Zone z in zm.OpenZones)
            {
                if (z.zoneId == "Jardin" || z.zoneId == "Abri") continue; // dans la maison
                foreach (Transform t in z.spawnPoints)
                {
                    if (t == null) continue;
                    float d = Vector3.Distance(t.position, p) + UnityEngine.Random.Range(0f, 6f);
                    if (d > bestD) { bestD = d; best = t.position; }
                }
            }
        Current.Defeat(best);
        Debug.Log($"[Monstre] Vaincu, au sol en {best}");
    }

    /// <summary>Le monstre patrouille entre les points d'apparition des zones ouvertes.</summary>
    private void RefreshPatrol()
    {
        if (Current == null || ZoneManager.Instance == null) return;
        var points = ZoneManager.Instance.GetOpenSpawnPoints();
        // Humeur « Rôdeur » : il passe aussi devant les armoires et les lits des zones ouvertes
        var mood = MonsterProgression.ActiveMood;
        if (mood != null && mood.patrolsHidingSpots)
        {
            var extra = new System.Collections.Generic.List<Transform>();
            foreach (var spot in FindObjectsByType<HidingSpot>(FindObjectsSortMode.None))
                foreach (Transform p in points)
                {
                    if (p == null) continue;
                    Vector3 d = spot.transform.position - p.position;
                    if (Mathf.Abs(d.y) < 2f && d.magnitude <= hidingPatrolRadius) { extra.Add(spot.transform); break; }
                }
            points.AddRange(extra);
        }
        Current.SetPatrolPoints(points.ToArray());
    }

    private Vector3 PickSpawnPoint()
    {
        var player = FindAnyObjectByType<PlayerController>();
        Vector3 p = player != null ? player.transform.position : Vector3.zero;
        Vector3 best = transform.position;
        float bestScore = -1f;
        var zm = ZoneManager.Instance;
        if (zm == null) return best;

        // Toujours DANS la maison (jamais au jardin ni dans l'abri), loin du joueur
        foreach (Zone z in zm.OpenZones)
        {
            if (z.zoneId == "Jardin" || z.zoneId == "Abri") continue;
            foreach (Transform t in z.spawnPoints)
            {
                if (t == null || !NavMesh.SamplePosition(t.position, out NavMeshHit hit, 1f, NavMesh.AllAreas)) continue;
                float d = Vector3.Distance(hit.position, p);
                // Loin du joueur, mais pas forcément le plus loin : un peu de hasard
                float score = (d >= minSpawnDistance ? 100f : 0f) + UnityEngine.Random.Range(0f, 30f) + d * 2f;
                if (score > bestScore) { bestScore = score; best = hit.position; }
            }
        }
        if (bestScore < 0f) Debug.LogWarning("MonsterDirector : aucun point dans la maison, apparition par défaut.", this);
        return best;
    }
}
