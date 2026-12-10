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
    /// <summary>Le monstre ignore le joueur : triche « boo », ou joueur à terre en coop (il le laisse).</summary>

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
    [Tooltip("Multiplie les portées de vue (niveau de progression)")]
    [SerializeField] private float sightMultiplier = 1f;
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

    [Header("Instinct de chasseur (patrouille orientée vers le joueur)")]
    [Tooltip("Chance, par niveau de rituel au-delà du premier, que le prochain point de patrouille soit près du joueur. 0 = patrouille purement au hasard.")]
    [SerializeField, Range(0f, .3f)] private float huntBiasPerLevel = .12f;
    [Tooltip("Rayon autour du joueur où il vient rôder (jamais pile sur lui)")]
    [SerializeField] private float huntRoamRadius = 9f;
    [Tooltip("Bloqué sans avancer pendant ce temps (s) : il change de destination")]
    [SerializeField] private float stuckTimeout = 3f;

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
    private float chaseGiveUpTime;          // 0 = ne lâche jamais (niveaux avancés)
    private float runHearingFactor = 1f;
    private float sightDecisionTimer;
    private float calmTimer;
    private float hideCatchTimer = -1f;
    // Filet de sécurité de la chasse à la cachette : s'il ne se rapproche plus (coincé à une porte, un virage), il réapparaît près d'elle
    [SerializeField] private float hideHuntStuckTime = 4f;
    private float hideHuntBest, hideHuntStuck;
    private float feintTimer;
    private float feintRetarget;
    private float huntBias;
    private float stuckTime;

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

        if (playerController == null) playerController = PlayerController.Local != null ? PlayerController.Local : FindAnyObjectByType<PlayerController>();
        if (player == null && playerController != null) player = playerController.transform;
        if (playerFlashlight == null && player != null) playerFlashlight = player.GetComponentInChildren<Flashlight>();
        if (playerEyes == null && Camera.main != null) playerEyes = Camera.main.transform;
        if (playerController != null) targetHiding = playerController.GetComponent<PlayerHiding>();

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
        if (!Net.IsClient) SetState(MonsterState.Patrol);
    }

    /// <summary>Coop (invité) : état reçu de l'hôte, pour les sons et les signaux de danger.</summary>
    public void NetSetState(MonsterState s, bool targetsMe) { state = s; netTargetsMe = targetsMe; }
    private bool netTargetsMe = true;
    /// <summary>Vise le joueur de ce PC (coop : seul le joueur poursuivi reçoit les signaux de poursuite).</summary>
    public bool TargetsLocal => Net.IsClient ? netTargetsMe
        : player == null || PlayerController.Local == null || player == PlayerController.Local.transform;
    public Animator Anim => animator;

    // ---------- Coop : deux joueurs possibles (IA seulement chez l'hôte) ----------

    private PlayerHiding targetHiding;
    private float retargetTimer;
    /// <summary>Le joueur visé est caché (armoire, lit).</summary>
    private bool TargetHidden => targetHiding != null && targetHiding.Current != null;
    /// <summary>Le joueur visé ne peut être ni vu ni attrapé (à terre, invisible).</summary>
    private bool TargetGone => playerController != null && playerController.Untargetable;

    /// <summary>Change le joueur visé (coop).</summary>
    public void SetTarget(PlayerController pc)
    {
        if (pc == null || pc == playerController) return;
        playerController = pc;
        player = pc.transform;
        playerFlashlight = pc.GetComponentInChildren<Flashlight>(true);
        playerEyes = pc.CameraTransform != null ? pc.CameraTransform : pc.transform;
        targetHiding = pc.GetComponent<PlayerHiding>();
    }

    /// <summary>Coop : garde sa proie s'il la poursuit, sinon vise le joueur le plus proche qu'il peut atteindre.</summary>
    private void PickTarget()
    {
        // l'autre joueur a quitté la partie : sa cible est détruite, il revient sur celui qui reste
        if (playerController == null && PlayerController.Local != null) { huntingHidden = false; SetTarget(PlayerController.Local); }
        if (PlayerHiding.All.Count < 2 || huntingHidden) return;
        retargetTimer -= Time.deltaTime;
        if (retargetTimer > 0f && !TargetGone) return;
        retargetTimer = .5f;
        if (state == MonsterState.Chase && !TargetGone && !TargetHidden) return;
        PlayerController best = null;
        float bestD = float.MaxValue;
        foreach (var h in PlayerHiding.All)
        {
            var pc = h.GetComponent<PlayerController>();
            if (pc == null || pc.Untargetable) continue;
            float d = Vector3.Distance(pc.transform.position, transform.position) + (h.Current != null ? 1000f : 0f);
            if (d < bestD) { bestD = d; best = pc; }
        }
        SetTarget(best);
    }

    private void Update()
    {
        if (dead || Net.IsClient) return;   // invité : pantin piloté par l'hôte (NetGame)
        using var relay = Net.RelaySounds();
        PickTarget();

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
            if (calmTimer > 0f) calmTimer -= Time.deltaTime;   // le réveil (25 s) court aussi pendant un passage au mur / plafond
            if (agentReady) UpdateAnimator();
            return;
        }

        UpdateSlow();

        // Étourdi : ne bouge plus
        if (stunTimer > 0f)
        {
            stunTimer -= Time.deltaTime;
            if (agentReady) agent.isStopped = true;
            if (stunTimer <= 0f && agentReady)
            {
                agent.isStopped = false;
                searchCenter = transform.position;   // fouille là où il a été sonné (pas un vieux bruit ni l'origine)
                SetState(MonsterState.Search);
            }
            if (agentReady) UpdateAnimator();
            return;
        }

        // Il sait où tu te caches (caché trop longtemps, ou il t'a vu entrer) : il va droit à la cachette et t'attrape
        if (TargetGone) huntingHidden = false;
        if (huntingHidden)
        {
            if (agentReady)
            {
                // Tu es ressorti avant son arrivée : il te voit, il reprend la poursuite
                if (!TargetHidden && player != null)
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
                    float dist = toSpot.magnitude + Mathf.Abs(hiddenSpot.y - transform.position.y);
                    if (dist < hideHuntBest - .5f) { hideHuntBest = dist; hideHuntStuck = 0f; }
                    else if ((hideHuntStuck += Time.deltaTime) >= hideHuntStuckTime)
                    {
                        hideHuntStuck = 0f;
                        hideHuntBest = float.MaxValue;
                        if (RandomNavPoint(hiddenSpot, 2.5f, out Vector3 near)) agent.Warp(near);
                    }
                }
                UpdateAnimator();
            }
            return;
        }

        if (calmTimer > 0f) calmTimer -= Time.deltaTime;
        if (sightDecisionTimer > 0f) sightDecisionTimer -= Time.deltaTime;

        CanSeePlayer = CheckSight();
        // Pendant la feinte il fait semblant de ne rien voir, sauf si tu es tout près
        // tirage seulement quand il te voit (avant : tiré à chaque image hors de vue -> tirages gâchés, attente de 6 s relancée)
        bool wantsChase = state == MonsterState.Chase
                          || (CanSeePlayer && (state == MonsterState.Feint ? IsPlayerClose() : DecidesToChase()));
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

        // feinte : exactement la vitesse d'un clone (CloneSpawner), sans rage ni ralenti qui le trahiraient
        agent.speed = BaseSpeed(state) * speedMultiplier * moodSpeed
                      * (state == MonsterState.Feint ? 1f : slowMultiplier * (1f + rage * rageSpeedBonus));
        CheckStuck(agentReady);
        UpdateAnimator();
    }

    /// <summary>Coincé contre un meuble ou une porte sans avancer : il abandonne cette destination et en choisit une autre.</summary>
    private void CheckStuck(bool agentReady)
    {
        agentReady = agentReady && agent.enabled && agent.isOnNavMesh;   // l'agent peut être coupé pendant l'image (passage au mur / plafond)
        bool moving = agentReady && !agent.isStopped && !agent.pathPending && agent.hasPath && !waiting
                      && agent.remainingDistance > agent.stoppingDistance + .5f;
        // En poursuite, un chemin incomplet le laisse planté dans un coin : on compte aussi ce cas
        if (agentReady && state == MonsterState.Chase && !agent.isStopped && !agent.pathPending) moving = true;
        if (!moving || agent.velocity.sqrMagnitude > .04f) { stuckTime = 0f; return; }
        stuckTime += Time.deltaTime;
        if (stuckTime < stuckTimeout) return;
        stuckTime = 0f;
        if (state == MonsterState.Chase)
        {
            if (agent.pathStatus != NavMeshPathStatus.PathComplete) return;   // joueur hors d'atteinte : il attend, pas de petits sauts
            // décalage court, en ligne droite sur le NavMesh : jamais à travers un mur vers une autre pièce
            for (int i = 0; i < 6; i++)
                if (RandomNavPoint(transform.position, 2f, out Vector3 free) && !NavMesh.Raycast(transform.position, free, out _, NavMesh.AllAreas))
                { agent.Warp(free); break; }
        }
        else if (state == MonsterState.Patrol) GoToNextPatrolPoint();
        else if (RandomNavPoint(transform.position, 6f, out Vector3 p)) agent.SetDestination(p);
    }

    // ---------- États ----------

    private void SetState(MonsterState newState)
    {
        state = newState;
        waiting = false;
        if (agent.enabled && agent.isOnNavMesh) agent.isStopped = false;   // hors NavMesh (mur, plafond, apparition) : erreur Unity sinon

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
        if (TargetHidden || TargetGone)
        {
            searchCenter = lastKnownPlayerPosition;
            SetState(MonsterState.Search);
            return;
        }

        // Premiers rituels : il abandonne s'il ne te voit plus depuis un moment (08/12/2026)
        if (chaseGiveUpTime > 0f && timeSinceSeen > chaseGiveUpTime)
        {
            searchCenter = lastKnownPlayerPosition;
            SetState(MonsterState.Search);
            return;
        }
        if (chaseGiveUpTime <= 0f) timeSinceSeen = 0f;
        lastKnownPlayerPosition = player.position;
        agent.SetDestination(player.position);

        Vector3 flat = player.position - transform.position;
        flat.y = 0f;
        if (!TargetHidden && !TargetGone && flat.magnitude <= catchDistance && HasLineOfSight(HeadPosition, PlayerTargetPoint()))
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
        if (feintRetarget <= 0f || (!agent.pathPending && agent.remainingDistance < .5f))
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
        if (agent.pathPending || agent.remainingDistance > agent.stoppingDistance + 0.2f) return false;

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

        // Instinct : plus il est avancé, plus souvent il rôde dans le coin du joueur (jamais pendant son réveil)
        if (!alwaysHunt && huntBias > 0f && calmTimer <= 0f && player != null && !TargetHidden && !TargetGone && Random.value < huntBias
            && RandomNavPoint(player.position, huntRoamRadius, out Vector3 roam) && Vector3.Distance(roam, player.position) > 4f)
        {
            agent.SetDestination(roam);
        }

        // Niveau 5 : chasse en permanence (se rapproche du joueur sans l'avoir entendu)
        if (alwaysHunt && player != null && !TargetHidden && !TargetGone && RandomNavPoint(player.position, 5f, out Vector3 near))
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


    /// <summary>Il te voit ET décide de te poursuivre (chance selon le niveau, toujours si tout près).</summary>
    public bool WantsToChaseNow() => !dead && stunTimer <= 0f && CheckSight() && DecidesToChase();   // sonné au mur : il ne bondit pas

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
        var source = noise.Source != null ? noise.Source.GetComponent<PlayerController>() : null;
        if (source != null && source.Untargetable) return;
        if (calmTimer > 0f) return; // encore en train de se réveiller

        float hearing = hearingMultiplier * moodHearing * (1f + rage * rageHearingBonus);
        bool playerRunning = source != null && source.State == MoveState.Run;

        // Ouïe large pour la course, mais plafonnée : il n'entend pas toute la maison
        float reach = noise.Radius * hearing;
        if (playerRunning) reach = Mathf.Max(reach, minRunHearing * runHearingFactor * moodHearing);
        reach = Mathf.Min(reach, maxHearingDistance);
        if (Vector3.Distance(transform.position, noise.Position) > reach) return;

        // Il t'entend COURIR : il se lance à ta poursuite et ne lâche plus
        if (playerRunning && (source.GetComponent<PlayerHiding>()?.Current == null))
        {
            SetTarget(source);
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
        if (player == null || TargetHidden || TargetGone) return false;

        Vector3 from = HeadPosition;
        Vector3 to = PlayerTargetPoint();
        Vector3 toPlayer = to - from;
        float distance = toPlayer.magnitude;

        if (distance <= closeSenseRange) return HasLineOfSight(from, to);

        float range = sightRange;
        if (playerFlashlight != null && playerFlashlight.IsOn) range = sightRangeLampOn;
        else if (playerController != null && playerController.IsCrouching) range = sightRangeCrouchDark;

        range *= sightMultiplier;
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
        if (Net.IsClient) return;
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
        // Vraie tête du modèle (maillage HorrorHead figé tel quel), arrachée vers la main du joueur (09/12/2026)
        SkinnedMeshRenderer src = null;
        foreach (var s in GetComponentsInChildren<SkinnedMeshRenderer>()) if (s.name.Contains("Head")) src = s;
        Vector3 neck = eyes != null ? eyes.position : transform.position + Vector3.up * 1.6f;
        GameObject head;
        if (src != null)
        {
            var mesh = new Mesh(); src.BakeMesh(mesh, true);
            head = new GameObject("TeteDuMonstre");
            head.AddComponent<MeshFilter>().sharedMesh = mesh;
            head.AddComponent<MeshRenderer>().sharedMaterials = src.sharedMaterials;
            head.transform.SetPositionAndRotation(src.transform.position, src.transform.rotation);
            src.enabled = false;
        }
        else
        {
            head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(head.GetComponent<Collider>());
            head.name = "TeteDuMonstre";
            head.transform.position = neck;
            head.transform.localScale = new Vector3(.28f, .32f, .3f);
            head.GetComponent<Renderer>().material = RandomUtil.Lit(new Color(.08f, .07f, .07f));
        }
        if (eyes != null && eyes != transform) eyes.localScale = Vector3.zero;   // moignon du cou
        Blood(neck, 220, .55f, transform);     // giclée au cou
        StartCoroutine(TearHead(head.transform, playerCamera, neck));
    }

    /// <summary>La tête quitte le corps d'un coup sec, puis vient pendre devant le joueur en gouttant.</summary>
    private System.Collections.IEnumerator TearHead(Transform head, Transform cam, Vector3 neck)
    {
        var b = head.GetComponent<Renderer>().bounds;
        var pivot = new GameObject("PriseTete").transform;   // pivot au centre de la tête
        pivot.position = b.center; head.SetParent(pivot, true);
        Vector3 p0 = pivot.position; Quaternion r0 = pivot.rotation;
        float size = Mathf.Max(b.size.x, b.size.y, b.size.z);
        if (size > .3f) pivot.localScale = Vector3.one * (.3f / size);   // tenue à bout de bras, pas plein écran
        var hold = new Vector3(.14f, -.2f, .75f);
        for (float t = 0; t < .55f; t += Time.deltaTime)
        {
            float k = 1f - Mathf.Pow(1f - t / .55f, 3f);
            Vector3 target = cam.TransformPoint(hold);
            pivot.position = Vector3.Lerp(p0, target, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * .25f;
            pivot.rotation = Quaternion.Slerp(r0, Quaternion.LookRotation(-cam.forward, Vector3.up) * Quaternion.Euler(-15f, 0, 25f), k);
            yield return null;
        }
        pivot.SetParent(cam, true);
        Blood(pivot.position + Vector3.down * .12f, 40, .12f, pivot, true);   // gouttes sous la tête
    }

    /// <summary>Sang en particules (rouge sombre, retombe avec la gravité).</summary>
    private static void Blood(Vector3 at, int count, float speed, Transform parent, bool drip = false)
    {
        var go = new GameObject(drip ? "GouttesSang" : "GiclerSang");
        go.transform.SetParent(parent, true); go.transform.position = at;
        go.transform.rotation = Quaternion.LookRotation(Vector3.up);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(.32f, .01f, .01f), new Color(.12f, 0f, 0f));
        main.startSize = new ParticleSystem.MinMaxCurve(.012f, drip ? .02f : .035f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed * .4f, speed * 2.5f);
        main.startLifetime = new ParticleSystem.MinMaxCurve(.6f, 1.4f);
        main.gravityModifier = 1.4f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.duration = drip ? 6f : .35f; main.loop = false;
        var em = ps.emission; em.rateOverTime = drip ? count / 6f : 0f;
        if (!drip) em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
        var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = drip ? 5f : 40f; sh.radius = .05f;
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.material = RandomUtil.Lit(new Color(.3f, .01f, .01f));
        ps.Play();
    }

    /// <summary>Étourdit le monstre (mine, croix) pendant 'seconds' secondes.</summary>
    public void Stun(float seconds)
    {
        if (dead || Net.IsClient) return;
        stunTimer = Mathf.Max(stunTimer, seconds);
        huntingHidden = false;
        if (agent.enabled && agent.isOnNavMesh) { agent.isStopped = true; agent.velocity = Vector3.zero; }
    }

    /// <summary>Le joueur est caché depuis trop longtemps : le monstre va le chercher à sa cachette.</summary>
    public void HuntHidden(Vector3 spot, PlayerController who = null)
    {
        if (dead || Net.IsClient) return;
        SetTarget(who);
        hiddenSpot = spot;
        huntingHidden = true;
        hideCatchTimer = -1f;
        hideHuntBest = float.MaxValue;
        hideHuntStuck = 0f;
        stunTimer = 0f;
        Suspended = false;
    }

    /// <summary>
    /// Le joueur vient de se cacher en 'spot'. S'il le poursuivait de près, il l'a entendu courir
    /// vers la cachette : il sait laquelle et va l'ouvrir. Sinon (trop loin, ou pas en poursuite),
    /// le joueur lui a échappé.
    /// </summary>
    public void NotifyPlayerHid(Vector3 spot, PlayerController who = null)
    {
        if (dead || Net.IsClient || Suspended || huntingHidden || stunTimer > 0f || state != MonsterState.Chase) return;
        if (who != null && who != playerController) return;   // il poursuivait l'autre joueur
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
        sightMultiplier = level.sightMultiplier;
        patrolRunChance = level.patrolRunChance;
        searchDuration = level.searchDuration;
        alwaysHunt = level.alwaysHunt;
        int niveau = Mathf.Clamp((RitualManager.Instance != null ? RitualManager.Instance.BooksBurned : 1) - 1, 0, 4);
        huntBias = niveau * huntBiasPerLevel;
        chaseOnSightChance = level.chaseOnSightChance;
        chaseGiveUpTime = level.chaseGiveUpTime;
        runHearingFactor = level.runHearingFactor > 0f ? level.runHearingFactor : 1f;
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
