using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

public enum MonsterState { Patrol, Investigate, Chase, Search, Feint }

/// <summary>
/// IA du monstre :
/// - Patrouille (points définis ou au hasard)
/// - Entend les bruits (NoiseSystem) et va voir ; si le joueur COURT, il se met directement à sa poursuite
/// - Voit le joueur (plus loin si la lampe est allumée, moins loin s'il est accroupi dans le noir)
/// - Une fois lancé, il ne lâche plus : seuls l'étourdissement ou une cachette où il ne t'a pas vu entrer te sauvent
/// - S'il te poursuivait de près quand tu te caches, il sait où tu es et te retrouve dans la même cachette
/// - Feinte : il se mêle à ses clones et se comporte comme l'un d'eux
/// - L'attrape s'il est assez près
/// </summary>
[RequireComponent(typeof(NavMeshAgent))]
public class Monster : MonoBehaviour
{
    /// <summary>Tous les monstres actifs (utilisé par les objets, et plus tard par les clones).</summary>
    public static readonly List<Monster> All = new List<Monster>();

    [Header("Joueur (trouvé automatiquement si vide)")]
    [SerializeField] private Transform player;
    [SerializeField] private Transform playerEyes;
    [SerializeField] private Flashlight playerFlashlight;
    [SerializeField] private PlayerController playerController;

    [Header("Vue")]
    [Tooltip("La tête du monstre (d'où il regarde)")]
    [SerializeField] private Transform eyes;
    [SerializeField] private float fieldOfView = 110f;
    [SerializeField] private float sightRange = 12f;
    [Tooltip("Distance de vue quand la lampe du joueur est allumée")]
    [SerializeField] private float sightRangeLampOn = 22f;
    [Tooltip("Distance de vue quand le joueur est accroupi lampe éteinte")]
    [SerializeField] private float sightRangeCrouchDark = 5f;
    [Tooltip("En dessous de cette distance, il te sent même de dos")]
    [SerializeField] private float closeSenseRange = 2f;
    [SerializeField] private LayerMask sightBlockers = ~0;

    [Header("Ouïe")]
    [Tooltip("1 = entend un bruit jusqu'à son rayon. 1.5 = oreille plus fine.")]
    [SerializeField] private float hearingMultiplier = 1f;
    [Tooltip("Il n'entend jamais un bruit plus loin que ça, même avec une ouïe très fine (m)")]
    [SerializeField] private float maxHearingDistance = 30f;
    [Tooltip("Quand le joueur COURT, il l'entend au moins jusqu'à cette distance (m) et se met à le poursuivre")]
    [SerializeField] private float minRunHearing = 16f;

    [Header("Vitesses")]
    [SerializeField] private float patrolSpeed = 1.8f;
    [SerializeField] private float investigateSpeed = 3f;
    [Tooltip("Un peu moins que la course du joueur (5.5) : on peut le semer tant qu'on a de l'endurance")]
    [SerializeField] private float chaseSpeed = 4.6f;
    [SerializeField] private float searchSpeed = 2.5f;

    [Header("Patrouille")]
    [Tooltip("Points de passage. Vide = il se promène au hasard.")]
    [SerializeField] private Transform[] patrolPoints;
    [SerializeField] private float randomPatrolRadius = 15f;
    [SerializeField] private Vector2 waitTimeRange = new Vector2(1f, 3f);
    [Tooltip("Chance qu'il coure (au lieu de marcher) jusqu'au prochain point")]
    [SerializeField, Range(0f, 1f)] private float patrolRunChance = 0.35f;
    [SerializeField] private float patrolRunSpeed = 4f;

    [Header("Poursuite")]
    [SerializeField] private float catchDistance = 1.4f;
    [Tooltip("Si tu te caches alors qu'il te poursuit à moins de cette distance, il sait dans quelle cachette (m)")]
    [SerializeField] private float hideWitnessRange = 14f;
    [Tooltip("Temps qu'il fouille la cachette avant d'attraper le joueur (s)")]
    [SerializeField] private float hideSearchDelay = 1.2f;
    [Tooltip("Chance qu'il te poursuive quand il te voit (réglée par la table de progression)")]
    [SerializeField, Range(0f, 1f)] private float chaseOnSightChance = 1f;
    [Tooltip("S'il décide de ne pas te poursuivre, il ne retente pas avant ce délai (s)")]
    [SerializeField] private float sightDecisionCooldown = 6f;

    [Header("Feinte (il se fait passer pour un de ses clones)")]
    [Tooltip("Durée pendant laquelle il joue au clone (s)")]
    [SerializeField] private Vector2 feintDuration = new Vector2(6f, 10f);
    [SerializeField] private float feintWanderRadius = 12f;

    [Header("Recherche")]
    [SerializeField] private float searchDuration = 10f;
    [SerializeField] private float searchRadius = 5f;

    [Header("Rage (augmente à chaque objet déposé sur l'autel)")]
    [Tooltip("+5 % de vitesse par niveau. Au niveau 4, il court presque aussi vite que toi.")]
    [SerializeField] private float rageSpeedBonus = 0.05f;
    [SerializeField] private float rageHearingBonus = 0.1f;

    [Header("Mort")]
    [SerializeField] private AudioClip deathClip;
    [SerializeField] private float deathDuration = 2f;

    [Header("Son (optionnel)")]
    [SerializeField] private AudioSource voice;
    [Tooltip("Cri quand il te repère")]
    [SerializeField] private AudioClip detectClip;

    [Header("Animation (optionnel)")]
    [SerializeField] private Animator animator;
    [SerializeField] private string speedParameter = "Speed";

    [Header("Debug (lecture seule)")]
    [SerializeField] private MonsterState state;

    private NavMeshAgent agent;
    private Vector3 homePosition;
    private Vector3 lastKnownPlayerPosition;
    private Vector3 noisePosition;
    private Vector3 searchCenter;
    private float timeSinceSeen = Mathf.Infinity;
    private float searchTimer;
    private float waitTimer;
    private bool waiting;
    private int patrolIndex;
    private float slowMultiplier = 1f;
    private float slowTimer;
    private bool hasSpeedParameter;
    private bool hasChasingParameter;
    private bool hasSurfaceParameter;
    private bool patrolRunning;
    private int rage;
    private bool dead;
    private float stunTimer;
    private bool huntingHidden;
    private Vector3 hiddenSpot;
    private float speedMultiplier = 1f;
    private float moodSpeed = 1f;
    private float moodHearing = 1f;
    private bool alwaysHunt;
    private float sightDecisionTimer;
    private float calmTimer;
    private float hideCatchTimer = -1f;
    private float feintTimer;
    private float feintRetarget;

    /// <summary>Temps de réveil restant : il erre, n'entend rien et ne poursuit pas (sauf tout près).</summary>
    public float CalmTimer => calmTimer;

    /// <summary>Étourdi (mine, croix) : immobile, ne peut pas attraper.</summary>
    public bool IsStunned => stunTimer > 0f;
    public bool IsHuntingHidden => huntingHidden;
    public float ChaseSpeed => chaseSpeed * speedMultiplier * moodSpeed;

    /// <summary>Vrai quand un autre composant pilote le monstre (passage éclair, mur, plafond).</summary>
    public bool Suspended { get; set; }
    /// <summary>Vrai quand un autre composant choisit la destination (la patrouille ne la change plus).</summary>
    public bool HoldPatrol { get; set; }
    public Transform Player => player;
    public MonsterState State => state;
    public bool CanSeePlayer { get; private set; }
    public bool IsSlowed => slowTimer > 0f;
    public bool IsDead => dead;
    public Vector3 HeadPosition => eyes != null ? eyes.position : transform.position + Vector3.up * 1.6f;

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        homePosition = transform.position;

        if (playerController == null) playerController = FindAnyObjectByType<PlayerController>();
        if (player == null && playerController != null) player = playerController.transform;
        if (playerFlashlight == null && player != null) playerFlashlight = player.GetComponentInChildren<Flashlight>();
        if (playerEyes == null && Camera.main != null) playerEyes = Camera.main.transform;

        if (animator != null)
        {
            foreach (AnimatorControllerParameter p in animator.parameters)
            {
                if (p.name == speedParameter && p.type == AnimatorControllerParameterType.Float) hasSpeedParameter = true;
                if (p.name == "Chasing" && p.type == AnimatorControllerParameterType.Bool) hasChasingParameter = true;
                if (p.name == "Surface" && p.type == AnimatorControllerParameterType.Int) hasSurfaceParameter = true;
            }
        }
    }

    private void OnEnable()
    {
        All.Add(this);
        NoiseSystem.OnNoise += OnHeardNoise;
    }

    private void OnDisable()
    {
        All.Remove(this);
        NoiseSystem.OnNoise -= OnHeardNoise;
    }

    private void Start()
    {
        SetState(MonsterState.Patrol);
    }

    private void Update()
    {
        if (dead) return;

        bool agentReady = agent.enabled && agent.isOnNavMesh;

        if (GameManager.Instance != null && GameManager.Instance.IsGameOver)
        {
            if (agentReady)
            {
                agent.isStopped = true;
                UpdateAnimator();
            }
            return;
        }

        if (Suspended)
        {
            if (agentReady) UpdateAnimator();
            return;
        }

        UpdateSlow();

        // Consigne 25/11/2026 : inoffensif (avant le 1er rituel) — il rôde près du joueur, ne poursuit ni n'attrape
        if (Harmless)
        {
            if (agentReady) UpdateHarmless();
            if (agentReady) UpdateAnimator();
            return;
        }

        // Étourdi : ne bouge plus
        if (stunTimer > 0f)
        {
            stunTimer -= Time.deltaTime;
            if (agentReady) agent.isStopped = true;
            if (stunTimer <= 0f && agentReady)
            {
                agent.isStopped = false;
                SetState(MonsterState.Search);
            }
            if (agentReady) UpdateAnimator();
            return;
        }

        // Il sait où tu te caches (caché trop longtemps, ou il t'a vu entrer) : il va droit à la cachette et t'attrape
        if (huntingHidden)
        {
            if (agentReady)
            {
                // Tu es ressorti avant son arrivée : il te voit, il reprend la poursuite
                if (!PlayerHiding.IsHidden && player != null)
                {
                    huntingHidden = false;
                    hideCatchTimer = -1f;
                    agent.isStopped = false;
                    lastKnownPlayerPosition = player.position;
                    SetState(MonsterState.Chase);
                    UpdateAnimator();
                    return;
                }

                agent.speed = chaseSpeed * speedMultiplier * moodSpeed;
                Vector3 toSpot = hiddenSpot - transform.position;
                toSpot.y = 0f;
                if (toSpot.magnitude <= catchDistance + .4f)
                {
                    // Arrivé : il s'arrête, fouille la cachette un instant, puis ouvre
                    agent.isStopped = true;
                    if (hideCatchTimer < 0f) hideCatchTimer = hideSearchDelay;
                    hideCatchTimer -= Time.deltaTime;
                    if (hideCatchTimer <= 0f)
                    {
                        huntingHidden = false;
                        hideCatchTimer = -1f;
                        if (GameManager.Instance != null) GameManager.Instance.PlayerCaught(this);
                    }
                }
                else
                {
                    agent.isStopped = false;
                    agent.SetDestination(hiddenSpot);
                }
                UpdateAnimator();
            }
            return;
        }

        if (calmTimer > 0f) calmTimer -= Time.deltaTime;
        if (sightDecisionTimer > 0f) sightDecisionTimer -= Time.deltaTime;

        CanSeePlayer = CheckSight();
        // Pendant la feinte il fait semblant de ne rien voir, sauf si tu es tout près
        bool wantsChase = state == MonsterState.Chase
                          || (state == MonsterState.Feint ? IsPlayerClose() : DecidesToChase());
        if (CanSeePlayer && wantsChase)
        {
            lastKnownPlayerPosition = player.position;
            timeSinceSeen = 0f;
            if (state != MonsterState.Chase) SetState(MonsterState.Chase);
        }
        else
        {
            timeSinceSeen += Time.deltaTime;
        }

        switch (state)
        {
            case MonsterState.Patrol: UpdatePatrol(); break;
            case MonsterState.Investigate: UpdateInvestigate(); break;
            case MonsterState.Chase: UpdateChase(); break;
            case MonsterState.Search: UpdateSearch(); break;
            case MonsterState.Feint: UpdateFeint(); break;
        }

        agent.speed = BaseSpeed(state) * slowMultiplier * speedMultiplier * moodSpeed * (1f + rage * rageSpeedBonus);
        UpdateAnimator();
    }

    // ---------- États ----------

    private void SetState(MonsterState newState)
    {
        state = newState;
        waiting = false;
        agent.isStopped = false;

        switch (newState)
        {
            case MonsterState.Patrol:
                GoToNextPatrolPoint();
                break;
            case MonsterState.Investigate:
                agent.SetDestination(noisePosition);
                break;
            case MonsterState.Chase:
                if (voice != null && detectClip != null) voice.PlayOneShot(detectClip);
                break;
            case MonsterState.Search:
                searchTimer = searchDuration;
                agent.SetDestination(searchCenter);
                break;
            case MonsterState.Feint:
                feintTimer = Random.Range(feintDuration.x, feintDuration.y);
                feintRetarget = 0f;
                break;
        }
    }

    // ---------------------------------------------------------------------------------------------
    // Phase inoffensive (avant la 1re photo brûlée) — consigne 25/11/2026, revue :
    // il ne colle plus le joueur. Au début il passe en courant devant lui, puis « fait sa vie » loin.
    // Pour inquiéter sans être agressif : il court plus souvent qu'il ne marche, repasse de temps
    // en temps en travers du champ de vision, s'arrête parfois au loin pour fixer le joueur, puis
    // repart en courant. Si le joueur s'approche, il s'enfuit (jamais proche de lui).
    // ---------------------------------------------------------------------------------------------
    private enum StalkPhase { Intro, Roam, Pass, Watch, Flee }

    /// <summary>Inoffensif : présent en permanence mais ne poursuit ni n'attrape.</summary>
    public bool Harmless
    {
        get => harmless;
        set { if (value && !harmless) { stalkPhase = StalkPhase.Intro; stalkTimer = introDelay; } harmless = value; }
    }
    private bool harmless;
    private StalkPhase stalkPhase = StalkPhase.Intro;
    private float stalkTimer, nextPassTimer, stalkStuck;
    private Vector3 passEnd;

    /// <summary>Phase actuelle du rôdeur inoffensif (tests).</summary>
    public string StalkPhaseName => stalkPhase.ToString();

    [Header("Phase inoffensive : rôdeur inquiétant")]
    [Tooltip("Délai avant le passage d'introduction devant le joueur (s)")]
    [SerializeField] private float introDelay = 4f;
    [Tooltip("Distance minimale qu'il garde avec le joueur quand il rôde (m)")]
    [SerializeField] private float stalkMinDistance = 12f;
    [Tooltip("Distance de ses points de rôde autour du joueur (min, max)")]
    [SerializeField] private Vector2 stalkRoamDistance = new Vector2(14f, 28f);
    [Tooltip("Il s'enfuit si le joueur s'approche à moins de (m)")]
    [SerializeField] private float stalkFleeDistance = 6f;
    [Tooltip("Chance de courir (au lieu de marcher) à chaque nouveau point")]
    [SerializeField, Range(0f, 1f)] private float stalkRunChance = .95f;
    [SerializeField] private float stalkWalkSpeed = 1.7f;
    [SerializeField] private float stalkRunSpeed = 5.2f;
    [Tooltip("Vitesse d'un passage devant le joueur (sprint)")]
    [SerializeField] private float stalkPassSpeed = 6.5f;
    [Tooltip("Intervalle entre deux passages devant le joueur (s)")]
    [SerializeField] private Vector2 stalkPassInterval = new Vector2(30f, 70f);
    [Tooltip("Distance devant le joueur où il traverse (min, max)")]
    [SerializeField] private Vector2 stalkPassDistance = new Vector2(6f, 11f);
    [Tooltip("Chance, en arrivant à un point de rôde, de s'arrêter pour fixer le joueur")]
    [SerializeField, Range(0f, 1f)] private float stalkWatchChance = .3f;
    [SerializeField] private Vector2 stalkWatchTime = new Vector2(2f, 4.5f);

    private void UpdateHarmless()
    {
        state = MonsterState.Patrol;
        CanSeePlayer = false;
        agent.isStopped = false;
        if (player == null) return;
        float dist = Vector3.Distance(player.position, transform.position);
        stalkTimer -= Time.deltaTime;
        nextPassTimer -= Time.deltaTime;

        // Le joueur s'approche : il détale (sauf pendant un passage, qui l'emmène déjà ailleurs)
        if (dist < stalkFleeDistance && stalkPhase != StalkPhase.Pass && stalkPhase != StalkPhase.Flee)
        {
            StalkGoFar(true);
            stalkPhase = StalkPhase.Flee;
            return;
        }

        switch (stalkPhase)
        {
            case StalkPhase.Intro:
                agent.isStopped = true;
                if (stalkTimer > 0f) return;
                if (!TryStartPass())
                {
                    stalkTimer = .5f;   // on réessaie bientôt (le joueur bouge / regarde ailleurs)
                    introTries++;
                    if (introTries > 30) StalkGoFar(true);
                }
                nextPassTimer = Random.Range(stalkPassInterval.x, stalkPassInterval.y);
                break;

            case StalkPhase.Pass:
                agent.speed = stalkPassSpeed * slowMultiplier;
                if (Arrived(.8f) || stalkTimer <= 0f) StalkGoFar(true);   // il continue sa course, loin
                break;

            case StalkPhase.Watch:
                agent.isStopped = true;
                FacePlayer();
                if (stalkTimer <= 0f) StalkGoFar(true);  // repart toujours en courant
                break;

            case StalkPhase.Flee:
            case StalkPhase.Roam:
                agent.speed = (patrolRunning ? stalkRunSpeed : stalkWalkSpeed) * slowMultiplier;
                stalkStuck = agent.velocity.sqrMagnitude < .05f ? stalkStuck + Time.deltaTime : 0f;
                if (nextPassTimer <= 0f && dist > stalkMinDistance && TryStartPass())
                {
                    nextPassTimer = Random.Range(stalkPassInterval.x, stalkPassInterval.y);
                    break;
                }
                if (Arrived(1f) || stalkStuck > 2f || stalkTimer <= 0f)
                {
                    stalkStuck = 0f;
                    if (dist > stalkMinDistance && Random.value < stalkWatchChance && HasLineOfSight(HeadPosition, PlayerTargetPoint()))
                    {
                        stalkPhase = StalkPhase.Watch;
                        stalkTimer = Random.Range(stalkWatchTime.x, stalkWatchTime.y);
                        if (Random.value < .5f) SoundManager.Play(Sfx.MonsterBreath, HeadPosition, .8f, 25f, .1f);
                    }
                    else StalkGoFar(Random.value < stalkRunChance);
                }
                break;
        }
    }
    private int introTries;
    private NavMeshPath stalkPath;
    /// <summary>Nombre de passages devant le joueur depuis le début (tests).</summary>
    public int StalkPasses { get; private set; }

    /// <summary>Distance la plus courte (à plat) entre un chemin et un point.</summary>
    private static float PathMinDistance(NavMeshPath path, Vector3 p)
    {
        var c = path.corners;
        float best = float.MaxValue;
        Vector2 q = new Vector2(p.x, p.z);
        for (int i = 0; i + 1 < c.Length; i++)
        {
            Vector2 a = new Vector2(c[i].x, c[i].z), b = new Vector2(c[i + 1].x, c[i + 1].z), ab = b - a;
            float t = ab.sqrMagnitude > 1e-4f ? Mathf.Clamp01(Vector2.Dot(q - a, ab) / ab.sqrMagnitude) : 0f;
            best = Mathf.Min(best, Vector2.Distance(q, a + ab * t));
        }
        return c.Length == 1 ? Vector2.Distance(q, new Vector2(c[0].x, c[0].z)) : best;
    }

    private bool Arrived(float tol) => agent.isOnNavMesh && !agent.pathPending && agent.remainingDistance <= Mathf.Max(tol, agent.stoppingDistance);

    private void FacePlayer()
    {
        Vector3 d = player.position - transform.position; d.y = 0f;
        if (d.sqrMagnitude > .01f)
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(d), 1f - Mathf.Exp(-5f * Time.deltaTime));
    }

    /// <summary>Choisit un point de rôde loin du joueur et y va (en courant le plus souvent).</summary>
    private void StalkGoFar(bool run)
    {
        if (stalkPath == null) stalkPath = new NavMeshPath();
        patrolRunning = run;
        stalkPhase = StalkPhase.Roam;
        stalkTimer = 25f;
        agent.isStopped = false;
        Vector3 best = transform.position; float bestScore = float.MinValue;
        for (int i = 0; i < 14; i++)
        {
            float r = Random.Range(stalkRoamDistance.x, stalkRoamDistance.y);
            Vector2 c = Random.insideUnitCircle.normalized * r;
            if (!NavMesh.SamplePosition(player.position + new Vector3(c.x, 0f, c.y), out NavMeshHit hit, 3f, NavMesh.AllAreas)) continue;
            float dp = Vector3.Distance(hit.position, player.position);
            if (dp < stalkMinDistance) continue;
            // point vraiment atteignable (sinon il tourne en rond devant une porte fermée)
            if (!NavMesh.CalculatePath(transform.position, hit.position, NavMesh.AllAreas, stalkPath) || stalkPath.status != NavMeshPathStatus.PathComplete) continue;
            // jamais un chemin qui le ferait frôler le joueur
            if (PathMinDistance(stalkPath, player.position) < Mathf.Min(stalkFleeDistance, Vector3.Distance(transform.position, player.position) - .5f)) continue;
            // on évite les points qui le feraient passer par le joueur
            Vector3 toTarget = hit.position - transform.position, toPlayer = player.position - transform.position;
            bool throughPlayer = Vector3.Dot(toTarget.normalized, toPlayer.normalized) > .5f && toPlayer.magnitude < toTarget.magnitude;
            float score = dp - (throughPlayer ? 15f : 0f) + Random.value * 4f;
            if (score > bestScore) { bestScore = score; best = hit.position; }
        }
        agent.speed = (run ? stalkRunSpeed : stalkWalkSpeed) * slowMultiplier;
        agent.SetDestination(best);
    }

    /// <summary>
    /// Passage devant le joueur : il traverse son champ de vision en sprintant, à quelques mètres
    /// devant lui, sans jamais venir vers lui. Si le point de départ est hors de vue, il y est
    /// déplacé directement (le joueur le voit surgir d'un côté et disparaître de l'autre).
    /// </summary>
    private bool TryStartPass()
    {
        Transform cam = playerEyes != null ? playerEyes : player;
        Vector3 fwd = cam.forward; fwd.y = 0f;
        if (fwd.sqrMagnitude < .01f) return false;
        fwd.Normalize();
        Vector3 right = Vector3.Cross(Vector3.up, fwd);
        Vector3 eye = cam.position;
        for (int i = 0; i < 20; i++)
        {
            float d = Random.Range(stalkPassDistance.x, stalkPassDistance.y);
            float half = Random.Range(3.5f, 7f);
            float side = Random.value < .5f ? 1f : -1f;
            Vector3 mid = player.position + fwd * d;
            if (!NavMesh.SamplePosition(mid - right * half * side, out NavMeshHit a, 1.5f, NavMesh.AllAreas)) continue;
            if (!NavMesh.SamplePosition(mid + right * half * side, out NavMeshHit b, 1.5f, NavMesh.AllAreas)) continue;
            if (Mathf.Abs(a.position.y - player.position.y) > 1f || Mathf.Abs(b.position.y - player.position.y) > 1f) continue;
            if (Vector3.Distance(a.position, b.position) < 4f) continue;
            if (NavMesh.Raycast(a.position, b.position, out _, NavMesh.AllAreas)) continue;      // ligne droite praticable
            // le milieu du passage doit être visible du joueur
            if (Physics.Linecast(eye, (a.position + b.position) / 2f + Vector3.up * 1.2f, sightBlockers, QueryTriggerInteraction.Ignore)) continue;
            bool startHidden = Physics.Linecast(eye, a.position + Vector3.up * 1.2f, sightBlockers, QueryTriggerInteraction.Ignore)
                               || Vector3.Dot((a.position - eye).normalized, cam.forward) < .45f;
            if (startHidden) agent.Warp(a.position);
            else if (Vector3.Distance(transform.position, a.position) > 3f) continue;
            passEnd = b.position + (b.position - a.position).normalized * 4f;
            passEnd = NavMesh.SamplePosition(passEnd, out NavMeshHit e, 2f, NavMesh.AllAreas) ? e.position : b.position;
            transform.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(b.position - a.position, Vector3.up));
            patrolRunning = true;
            stalkPhase = StalkPhase.Pass;
            stalkTimer = 6f;
            agent.isStopped = false;
            agent.speed = stalkPassSpeed * slowMultiplier;
            agent.SetDestination(passEnd);
            SoundManager.Play(Sfx.MonsterStep, transform.position, 1f, 35f, .1f);
            StalkPasses++;
            Debug.Log($"[Monstre] Passage devant le joueur n°{StalkPasses} ({Vector3.Distance(player.position, (a.position + b.position) / 2f):F1} m devant lui)");
            return true;
        }
        return false;
    }

    private void UpdatePatrol()
    {
        if (HoldPatrol) return;
        if (WaitAtDestination()) GoToNextPatrolPoint();
    }

    private void UpdateInvestigate()
    {
        // Arrivé sur le bruit : il regarde un peu, puis fouille autour.
        if (WaitAtDestination())
        {
            searchCenter = noisePosition;
            SetState(MonsterState.Search);
        }
    }

    private void UpdateChase()
    {
        // Il ne lâche plus : même hors de vue, il suit ta piste. Seuls l'étourdissement
        // ou une cachette où il ne t'a pas vu entrer (voir NotifyPlayerHid) te font perdre la trace.
        if (PlayerHiding.IsHidden)
        {
            searchCenter = lastKnownPlayerPosition;
            SetState(MonsterState.Search);
            return;
        }

        lastKnownPlayerPosition = player.position;
        timeSinceSeen = 0f;
        agent.SetDestination(player.position);

        Vector3 flat = player.position - transform.position;
        flat.y = 0f;
        if (!PlayerHiding.IsHidden && flat.magnitude <= catchDistance && HasLineOfSight(HeadPosition, PlayerTargetPoint()))
        {
            if (GameManager.Instance != null) GameManager.Instance.PlayerCaught(this);
            else Debug.Log("Le monstre t'a attrapé (ajoute un GameManager dans la scène).");
        }
    }

    private void UpdateSearch()
    {
        searchTimer -= Time.deltaTime;
        if (searchTimer <= 0f)
        {
            SetState(MonsterState.Patrol);
            return;
        }

        if (WaitAtDestination() && RandomNavPoint(searchCenter, searchRadius, out Vector3 point))
            agent.SetDestination(point);
    }

    /// <summary>Feinte : il erre au hasard à la vitesse d'un clone, pour qu'on le prenne pour un leurre.</summary>
    private void UpdateFeint()
    {
        feintTimer -= Time.deltaTime;
        if (feintTimer <= 0f)
        {
            // Fin du jeu : il redevient lui-même et fouille les environs
            searchCenter = transform.position;
            SetState(MonsterState.Search);
            return;
        }

        feintRetarget -= Time.deltaTime;
        if (feintRetarget <= 0f || (agent.isOnNavMesh && !agent.pathPending && agent.remainingDistance < .5f))
        {
            feintRetarget = Random.Range(1.5f, 3.5f);
            if (RandomNavPoint(transform.position, feintWanderRadius, out Vector3 point))
                agent.SetDestination(point);
        }
    }

    private bool IsPlayerClose()
    {
        if (player == null) return false;
        Vector3 flat = player.position - transform.position;
        flat.y = 0f;
        return flat.magnitude <= closeSenseRange;
    }

    /// <summary>Renvoie true quand il est arrivé ET a fini d'attendre.</summary>
    private bool WaitAtDestination()
    {
        if (!agent.isOnNavMesh || agent.pathPending || agent.remainingDistance > agent.stoppingDistance + 0.2f) return false;

        if (!waiting)
        {
            waiting = true;
            waitTimer = Random.Range(waitTimeRange.x, waitTimeRange.y);
            return false;
        }

        waitTimer -= Time.deltaTime;
        if (waitTimer > 0f) return false;

        waiting = false;
        return true;
    }

    private void GoToNextPatrolPoint()
    {
        // Marche ou course, tiré au hasard à chaque nouveau point.
        patrolRunning = Random.value < patrolRunChance;

        if (patrolPoints != null && patrolPoints.Length > 0)
        {
            // Point au hasard (jamais deux fois le même d'affilée).
            int next = Random.Range(0, patrolPoints.Length);
            if (patrolPoints.Length > 1 && next == patrolIndex) next = (next + 1) % patrolPoints.Length;
            patrolIndex = next;
            Transform point = patrolPoints[patrolIndex];
            if (point != null) agent.SetDestination(point.position);
        }
        else if (RandomNavPoint(homePosition, randomPatrolRadius, out Vector3 random))
        {
            agent.SetDestination(random);
        }

        // Niveau 5 : chasse en permanence (se rapproche du joueur sans l'avoir entendu)
        if (alwaysHunt && player != null && !PlayerHiding.IsHidden && RandomNavPoint(player.position, 5f, out Vector3 near))
        {
            patrolRunning = true;
            agent.SetDestination(near);
        }
    }

    private float BaseSpeed(MonsterState s)
    {
        switch (s)
        {
            case MonsterState.Investigate: return investigateSpeed;
            case MonsterState.Chase: return chaseSpeed;
            case MonsterState.Search: return searchSpeed;
            // Feinte : il court aussi vite qu'un clone, sinon il se trahirait
            case MonsterState.Feint:
                return chaseSpeed * (MonsterProgression.Active != null ? MonsterProgression.Active.cloneSpeedFactor : 1.4f);
            default: return patrolRunning ? patrolRunSpeed : patrolSpeed;
        }
    }

    // ---------- Pilotage externe (passage éclair, mur, plafond) ----------

    /// <summary>Test de vue, utilisable quand le monstre est piloté par un autre composant.</summary>
    public bool CanSeePlayerNow() => !dead && CheckSight();

    /// <summary>Il te voit ET décide de te poursuivre (chance selon le niveau, toujours si tout près).</summary>
    public bool WantsToChaseNow() => !dead && CheckSight() && DecidesToChase();

    /// <summary>Reprend la patrouille (l'agent doit être actif et sur le NavMesh).</summary>
    public void ResumePatrol()
    {
        if (dead) return;
        HoldPatrol = false;
        timeSinceSeen = Mathf.Infinity;
        SetState(MonsterState.Patrol);
    }

    /// <summary>Passe directement en poursuite (l'agent doit être actif et sur le NavMesh).</summary>
    public void ForceChase()
    {
        if (dead || player == null) return;
        lastKnownPlayerPosition = player.position;
        timeSinceSeen = 0f;
        SetState(MonsterState.Chase);
    }

    /// <summary>
    /// Il te voit : te poursuit-il ? Tout près = toujours (« attrape si proche »).
    /// Sinon une chance selon le niveau, retentée seulement après un délai.
    /// </summary>
    private bool DecidesToChase()
    {
        Vector3 flat = player.position - transform.position;
        flat.y = 0f;
        if (flat.magnitude <= closeSenseRange) return true;
        if (calmTimer > 0f || sightDecisionTimer > 0f) return false;
        sightDecisionTimer = sightDecisionCooldown;
        return Random.value < chaseOnSightChance;
    }

    /// <summary>Réveil : pendant 'seconds' s il erre, n'entend rien et ne poursuit pas (sauf tout près).</summary>
    public void Calm(float seconds)
    {
        calmTimer = Mathf.Max(0f, seconds);
        sightDecisionTimer = 0f;
    }

    // ---------- Sens ----------

    private void OnHeardNoise(NoiseEvent noise)
    {
        if (dead || Suspended || huntingHidden || stunTimer > 0f || noise.Source == gameObject || state == MonsterState.Chase) return;
        if (calmTimer > 0f || Harmless) return; // encore en train de se réveiller / inoffensif

        float hearing = hearingMultiplier * moodHearing * (1f + rage * rageHearingBonus);
        bool playerRunning = playerController != null && noise.Source == playerController.gameObject
                             && playerController.State == MoveState.Run;

        // Ouïe large pour la course, mais plafonnée : il n'entend pas toute la maison
        float reach = noise.Radius * hearing;
        if (playerRunning) reach = Mathf.Max(reach, minRunHearing * moodHearing);
        reach = Mathf.Min(reach, maxHearingDistance);
        if (Vector3.Distance(transform.position, noise.Position) > reach) return;

        // Il t'entend COURIR : il se lance à ta poursuite et ne lâche plus
        if (playerRunning && player != null && !PlayerHiding.IsHidden)
        {
            lastKnownPlayerPosition = player.position;
            timeSinceSeen = 0f;
            SetState(MonsterState.Chase);
            return;
        }

        // Pendant la feinte, un simple bruit ne le fait pas sortir de son rôle
        if (state == MonsterState.Feint) return;

        noisePosition = noise.Position;
        SetState(MonsterState.Investigate);
    }

    private bool CheckSight()
    {
        if (player == null || PlayerHiding.IsHidden) return false;

        Vector3 from = HeadPosition;
        Vector3 to = PlayerTargetPoint();
        Vector3 toPlayer = to - from;
        float distance = toPlayer.magnitude;

        if (distance <= closeSenseRange) return HasLineOfSight(from, to);

        float range = sightRange;
        if (playerFlashlight != null && playerFlashlight.IsOn) range = sightRangeLampOn;
        else if (playerController != null && playerController.IsCrouching) range = sightRangeCrouchDark;

        if (distance > range) return false;
        if (Vector3.Angle(transform.forward, toPlayer) > fieldOfView * 0.5f) return false;

        return HasLineOfSight(from, to);
    }

    private Vector3 PlayerTargetPoint()
    {
        return playerEyes != null ? playerEyes.position : player.position + Vector3.up * 1.5f;
    }

    private bool HasLineOfSight(Vector3 from, Vector3 to)
    {
        Vector3 direction = to - from;
        if (Physics.Raycast(from, direction.normalized, out RaycastHit hit, direction.magnitude + 0.5f,
                            sightBlockers, QueryTriggerInteraction.Ignore))
        {
            return hit.transform == player || hit.transform.IsChildOf(player);
        }
        return true;
    }

    private static bool RandomNavPoint(Vector3 center, float radius, out Vector3 result)
    {
        for (int i = 0; i < 10; i++)
        {
            Vector2 offset = Random.insideUnitCircle * radius; // à plat : évite de viser le plafond
            Vector3 candidate = center + new Vector3(offset.x, 0f, offset.y);
            if (NavMesh.SamplePosition(candidate, out NavMeshHit hit, 2f, NavMesh.AllAreas))
            {
                result = hit.position;
                return true;
            }
        }
        result = center;
        return false;
    }

    // ---------- Effets ----------

    /// <summary>Ralentit le monstre (multiplier 0.4 = 40 % de sa vitesse) pendant "duration" secondes.</summary>
    public void ApplySlow(float multiplier, float duration)
    {
        slowMultiplier = Mathf.Clamp(multiplier, 0.05f, 1f);
        slowTimer = duration;
    }

    /// <summary>Fin de partie (mort du joueur) : le monstre ne bouge plus tout seul, la mise en scène le déplace.</summary>
    public void Freeze()
    {
        Suspended = true;
        huntingHidden = false;
        if (agent.enabled && agent.isOnNavMesh) { agent.isStopped = true; agent.velocity = Vector3.zero; }
        agent.enabled = false;
    }

    /// <summary>Test automatique : rend le monstre de nouveau actif après Freeze.</summary>
    public void Unfreeze()
    {
        Suspended = false;
        agent.enabled = true;
    }

    /// <summary>Victoire : le monstre s'effondre, au sol et immobile. On peut lui arracher la tête (E).</summary>
    public void Defeat(Vector3 groundPosition)
    {
        dead = true;
        huntingHidden = false;
        stunTimer = 0f;
        if (agent.enabled && agent.isOnNavMesh) agent.isStopped = true;
        agent.enabled = false;
        transform.position = groundPosition;
        if (animator != null)
        {
            animator.speed = 0f;
            animator.transform.localRotation = Quaternion.Euler(0f, 0f, 90f); // couché sur le flanc
            animator.transform.localPosition = new Vector3(.4f, .35f, 0f);
        }
        var box = gameObject.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, .4f, 0f);
        box.size = new Vector3(1.8f, .8f, 1.2f);
        gameObject.AddComponent<HeadRipTarget>();
    }

    /// <summary>Tête arrachée : la tête du modèle disparaît et le joueur la tient devant lui.</summary>
    public void DetachHead(Transform playerCamera)
    {
        if (eyes != null && eyes != transform) eyes.localScale = Vector3.zero;
        var head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Destroy(head.GetComponent<Collider>());
        head.name = "TeteDuMonstre";
        head.transform.SetParent(playerCamera, false);
        head.transform.localPosition = new Vector3(.15f, -.25f, .55f);
        head.transform.localScale = new Vector3(.28f, .32f, .3f);
        head.GetComponent<Renderer>().material.color = new Color(.08f, .07f, .07f);
    }

    /// <summary>Étourdit le monstre (mine, croix) pendant 'seconds' secondes.</summary>
    public void Stun(float seconds)
    {
        if (dead) return;
        stunTimer = Mathf.Max(stunTimer, seconds);
        huntingHidden = false;
        if (agent.enabled && agent.isOnNavMesh) { agent.isStopped = true; agent.velocity = Vector3.zero; }
    }

    /// <summary>Le joueur est caché depuis trop longtemps : le monstre va le chercher à sa cachette.</summary>
    public void HuntHidden(Vector3 spot)
    {
        if (dead) return;
        hiddenSpot = spot;
        huntingHidden = true;
        hideCatchTimer = -1f;
        stunTimer = 0f;
        Suspended = false;
    }

    /// <summary>
    /// Le joueur vient de se cacher en 'spot'. S'il le poursuivait de près, il l'a entendu courir
    /// vers la cachette : il sait laquelle et va l'ouvrir. Sinon (trop loin, ou pas en poursuite),
    /// le joueur lui a échappé.
    /// </summary>
    public void NotifyPlayerHid(Vector3 spot)
    {
        if (dead || Suspended || huntingHidden || stunTimer > 0f || state != MonsterState.Chase) return;
        Vector3 flat = spot - transform.position;
        flat.y = 0f;
        if (flat.magnitude <= hideWitnessRange) HuntHidden(spot);
    }

    /// <summary>Feinte : il joue au clone quelques secondes. Renvoie false s'il ne peut pas (poursuite, étourdi...).</summary>
    public bool StartFeint()
    {
        if (dead || Suspended || huntingHidden || stunTimer > 0f) return false;
        if (!agent.enabled || !agent.isOnNavMesh) return false;
        if (state == MonsterState.Chase || state == MonsterState.Feint) return false;
        HoldPatrol = false;
        SetState(MonsterState.Feint);
        return true;
    }

    /// <summary>Applique un niveau de la table de progression (étape 8).</summary>
    public void ApplyLevel(MonsterProgression.Level level)
    {
        if (level == null) return;
        speedMultiplier = level.speedMultiplier;
        hearingMultiplier = level.hearingMultiplier;
        patrolRunChance = level.patrolRunChance;
        searchDuration = level.searchDuration;
        alwaysHunt = level.alwaysHunt;
        chaseOnSightChance = level.chaseOnSightChance;
        moodSpeed = MonsterProgression.MoodSpeed;
        moodHearing = MonsterProgression.MoodHearing;
    }

    /// <summary>Points de patrouille (mis à jour quand des zones s'ouvrent).</summary>
    public void SetPatrolPoints(Transform[] points)
    {
        patrolPoints = points;
    }

    /// <summary>Niveau de rage = nombre d'objets déposés sur l'autel.</summary>
    public void SetRage(int level)
    {
        rage = Mathf.Max(0, level);
    }

    /// <summary>Le rituel est accompli : le monstre s'effondre et disparaît.</summary>
    public void Die()
    {
        if (dead) return;
        dead = true;
        if (agent.enabled && agent.isOnNavMesh) agent.isStopped = true;
        agent.enabled = false;
        if (voice != null && deathClip != null) voice.PlayOneShot(deathClip);
        else SoundManager.Play(Sfx.MonsterDeath, HeadPosition, 1f, 60f, 0f);
        StartCoroutine(DeathRoutine());
    }

    private System.Collections.IEnumerator DeathRoutine()
    {
        Vector3 startScale = transform.localScale;
        Vector3 startPos = transform.position;
        for (float t = 0f; t < deathDuration; t += Time.deltaTime)
        {
            float k = t / deathDuration;
            // Tremble puis s'enfonce dans le sol.
            transform.position = startPos + Random.insideUnitSphere * 0.05f * (1f - k) + Vector3.down * k * 1.5f;
            transform.localScale = Vector3.Lerp(startScale, startScale * 0.2f, k * k);
            yield return null;
        }
        gameObject.SetActive(false);
    }

    private void UpdateSlow()
    {
        if (slowTimer <= 0f) return;
        slowTimer -= Time.deltaTime;
        if (slowTimer <= 0f) slowMultiplier = 1f;
    }

    private void UpdateAnimator()
    {
        if (hasSpeedParameter) animator.SetFloat(speedParameter, agent.velocity.magnitude);
        // Feinte : même animation que les clones (ils courent toujours)
        if (hasChasingParameter) animator.SetBool("Chasing", (state == MonsterState.Chase || state == MonsterState.Feint) && !Suspended);
        if (hasSurfaceParameter) animator.SetInteger("Surface", 0);
    }

    private void OnDrawGizmosSelected()
    {
        Vector3 head = HeadPosition;
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, sightRange);
        Gizmos.color = new Color(1f, 0.5f, 0f);
        Gizmos.DrawWireSphere(transform.position, sightRangeLampOn);
        Gizmos.color = Color.yellow;
        Vector3 left = Quaternion.Euler(0f, -fieldOfView * 0.5f, 0f) * transform.forward;
        Vector3 right = Quaternion.Euler(0f, fieldOfView * 0.5f, 0f) * transform.forward;
        Gizmos.DrawLine(head, head + left * sightRange);
        Gizmos.DrawLine(head, head + right * sightRange);
    }
}
