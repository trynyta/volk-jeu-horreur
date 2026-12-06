using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Clone du monstre (leurre, consignes section 8) :
/// court PLUS VITE que le monstre, se déplace au hasard, N'A PAS D'OMBRE (seul moyen de le reconnaître),
/// ne fait aucun dégât, disparaît quand il traverse le joueur ou au bout de sa durée de vie.
/// Mêmes sons que le monstre (pas, souffle).
/// </summary>
[RequireComponent(typeof(NavMeshAgent))]
public class MonsterClone : MonoBehaviour
{
    public static readonly List<MonsterClone> All = new List<MonsterClone>();

    [SerializeField] private float wanderRadius = 12f;
    [SerializeField] private float touchDistance = .8f;
    [Tooltip("Mêmes pas que le monstre (distance d'audition)")]
    [SerializeField] private float stepDistance = 35f;
    [SerializeField] private float strideLength = 1.6f;

    public float Lifetime { get; private set; } = 6f;
    public float Age { get; private set; }

    private NavMeshAgent agent;
    private Animator animator;
    /// <summary>Coop (invité) : copie d'un clone de l'hôte, déplacée par le réseau.</summary>
    public bool Puppet { get; set; }
    private AudioSource breath;
    private Vector3 lastPos;
    private float stepAcc;
    private float retarget;
    private float voiceTimer;
    private static readonly int SpeedId = Animator.StringToHash("Speed");
    private static readonly int ChasingId = Animator.StringToHash("Chasing");

    /// <summary>Configure vitesse et durée de vie (MonsterProgression).</summary>
    public void Setup(float speed, float lifetime)
    {
        if (agent == null) agent = GetComponent<NavMeshAgent>();
        agent.speed = speed;
        agent.acceleration = 30f;
        Lifetime = lifetime;
    }

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        animator = GetComponentInChildren<Animator>();
        // Pas d'ombre : c'est ainsi qu'on le reconnaît
        foreach (var r in GetComponentsInChildren<Renderer>(true))
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    private void OnEnable() => All.Add(this);
    private void OnDisable() => All.Remove(this);

    private void Start()
    {
        if (Puppet) agent.enabled = false;
        breath = SoundManager.CreateLoop(Sfx.MonsterBreath, gameObject, .7f, true, 14f);
        breath.pitch = 1.3f;
        breath.Play();
        lastPos = transform.position;
        // Même cri que le vrai à son apparition, puis les mêmes murmures
        SoundManager.Play(Sfx.MonsterGrowl, transform.position + Vector3.up * 1.5f, 1f, 30f);
        voiceTimer = Random.Range(2f, 5f);
        if (!Puppet) NewDestination();
    }

    private void Update()
    {
        Age += Time.deltaTime;
        if (!Puppet && Age >= Lifetime) { Vanish(); return; }

        // Traverse un joueur : disparaît, sans aucun dégât (en coop, l'hôte vérifie les deux joueurs)
        if (!Puppet)
            foreach (var h in PlayerHiding.All)
            {
                Vector3 d = h.transform.position - transform.position; d.y = 0f;
                if (d.magnitude <= touchDistance && Mathf.Abs(h.transform.position.y - transform.position.y) < 1.5f) { Vanish(); return; }
            }

        voiceTimer -= Time.deltaTime;
        if (voiceTimer <= 0f)
        {
            voiceTimer = Random.Range(5f, 9f);
            SoundManager.Play(Sfx.MonsterVoice, transform.position + Vector3.up * 1.5f, .6f, 20f, .08f);
        }

        retarget -= Time.deltaTime;
        if (!Puppet && agent.isOnNavMesh && (retarget <= 0f || (!agent.pathPending && agent.remainingDistance < .5f))) NewDestination();

        Vector3 delta = transform.position - lastPos; delta.y = 0f;
        if (animator != null)
        {
            animator.SetFloat(SpeedId, Puppet ? delta.magnitude / Mathf.Max(Time.deltaTime, 1e-4f) : agent.velocity.magnitude);
            animator.SetBool(ChasingId, true);
        }

        stepAcc += delta.magnitude; lastPos = transform.position;
        if (stepAcc >= strideLength) { stepAcc = 0f; SoundManager.Play(Sfx.MonsterStep, transform.position, .9f, stepDistance); }
    }

    /// <summary>Déplacement complètement aléatoire.</summary>
    private void NewDestination()
    {
        retarget = Random.Range(1.5f, 3.5f);
        for (int i = 0; i < 8; i++)
        {
            Vector2 o = Random.insideUnitCircle * wanderRadius;
            if (NavMesh.SamplePosition(transform.position + new Vector3(o.x, 0, o.y), out NavMeshHit hit, 2f, NavMesh.AllAreas))
            {
                agent.SetDestination(hit.position);
                return;
            }
        }
    }

    public void Vanish()
    {
        Destroy(gameObject);
    }
}
