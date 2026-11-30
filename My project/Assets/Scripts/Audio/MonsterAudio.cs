using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Sons du monstre : souffle en boucle, pas lourds, grognement quand il te repère.
/// À mettre sur le même objet que Monster.
/// </summary>
[RequireComponent(typeof(Monster))]
public class MonsterAudio : MonoBehaviour
{
    [SerializeField, Range(0f, 1f)] private float breathVolume = 0.8f;
    [SerializeField] private float breathDistance = 14f;
    [Tooltip("Pas lourds : on doit l'entendre pour savoir où il est")]
    [SerializeField, Range(0f, 1f)] private float stepVolume = 1f;
    [Tooltip("Distance max d'audition des pas (m)")]
    [SerializeField] private float stepDistance = 35f;
    [Tooltip("Volume minimum d'un pas, même quand il marche lentement")]
    [SerializeField, Range(0f, 1f)] private float minStepVolume = .8f;
    [Tooltip("Mètres parcourus entre deux pas")]
    [SerializeField] private float strideLength = 1.3f;
    [SerializeField, Range(0f, 1f)] private float growlVolume = 1f;
    [SerializeField] private float growlDistance = 30f;
    [SerializeField] private float growlCooldown = 6f;
    [Header("Voix (murmure terrifiant)")]
    [Tooltip("Désactivé le 25/11/2026 (grincements trop forts)")]
    [SerializeField] private bool enableVoice = false;
    [SerializeField, Range(0f, 1f)] private float voiceVolume = 0.6f;
    [SerializeField] private float voiceDistance = 20f;
    [Tooltip("Temps entre deux murmures quand il rôde (secondes)")]
    [SerializeField] private Vector2 voiceIntervalIdle = new Vector2(10f, 22f);
    [Tooltip("Temps entre deux murmures quand il te poursuit (secondes)")]
    [SerializeField] private Vector2 voiceIntervalChase = new Vector2(5f, 9f);

    private Monster monster;
    private NavMeshAgent agent;
    private AudioSource breath;
    private Vector3 lastPosition;
    private float distanceSinceStep;
    private float growlTimer;
    private float voiceTimer;
    private MonsterState lastState;

    private void Awake()
    {
        monster = GetComponent<Monster>();
        agent = GetComponent<NavMeshAgent>();
    }

    private void Start()
    {
        breath = SoundManager.CreateLoop(Sfx.MonsterBreath, gameObject, breathVolume, true, breathDistance);
        breath.time = Random.Range(0f, breath.clip.length);
        breath.Play();
        lastPosition = transform.position;
        lastState = monster.State;
        voiceTimer = Random.Range(voiceIntervalIdle.x, voiceIntervalIdle.y) * 0.5f;
    }

    private void Update()
    {
        if (monster.IsDead)
        {
            breath.volume = Mathf.MoveTowards(breath.volume, 0f, Time.deltaTime);
            return;
        }

        // Il respire plus fort et plus vite quand il te poursuit.
        bool chasing = monster.State == MonsterState.Chase;
        breath.pitch = Mathf.MoveTowards(breath.pitch, chasing ? 1.35f : 1f, Time.deltaTime);
        breath.volume = Mathf.MoveTowards(breath.volume, chasing ? breathVolume : breathVolume * 0.7f, Time.deltaTime);

        // Distance en 3D : il fait aussi du bruit en marchant au mur et au plafond
        Vector3 delta = transform.position - lastPosition;
        distanceSinceStep += delta.magnitude;
        lastPosition = transform.position;

        float stride = chasing ? strideLength * 1.3f : strideLength;
        if (distanceSinceStep >= stride)
        {
            distanceSinceStep = 0f;
            float speed = agent != null ? agent.velocity.magnitude : 2f;
            SoundManager.Play(Sfx.MonsterStep, transform.position, stepVolume * Mathf.Lerp(minStepVolume, 1f, speed / 4.5f), stepDistance);
        }

        // Murmure rauque de temps en temps (plus souvent pendant la poursuite)
        // Consigne 25/11/2026 : plus de bruits de grincement forts (murmure rauque coupé)
        voiceTimer -= Time.deltaTime;
        if (voiceTimer <= 0f && enableVoice)
        {
            Vector2 interval = chasing ? voiceIntervalChase : voiceIntervalIdle;
            voiceTimer = Random.Range(interval.x, interval.y);
            SoundManager.Play(Sfx.MonsterVoice, monster.HeadPosition, voiceVolume, voiceDistance, 0.08f);
        }

        growlTimer -= Time.deltaTime;
        if (monster.State != lastState)
        {
            if (monster.State == MonsterState.Chase && growlTimer <= 0f)
            {
                SoundManager.Play(Sfx.MonsterGrowl, monster.HeadPosition, growlVolume, growlDistance);
                growlTimer = growlCooldown;
            }
            lastState = monster.State;
        }
    }
}
