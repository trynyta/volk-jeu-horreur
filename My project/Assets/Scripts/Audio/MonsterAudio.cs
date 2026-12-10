using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Sons du monstre (retour joueur du 07/12/2026) : uniquement des pas, faibles (on les entend un peu, pas fort),
/// et des rugissements quand il est énervé (alerte = il enquête sur un bruit, poursuite).
/// Plus de souffle en boucle ni de murmure. À mettre sur le même objet que Monster.
/// </summary>
[RequireComponent(typeof(Monster))]
public class MonsterAudio : MonoBehaviour
{
    [Header("Pas (faibles)")]
    [SerializeField, Range(0f, 1f)] private float pasVolume = 0.3f;
    [Tooltip("Distance max d'audition des pas (m)")]
    [SerializeField] private float pasDistance = 15f;
    [Tooltip("Volume minimum d'un pas (part du volume), même quand il marche lentement")]
    [SerializeField, Range(0f, 1f)] private float pasVolumeMin = .55f;
    [Tooltip("Mètres parcourus entre deux pas")]
    [SerializeField] private float foulee = 1.3f;

    [Header("Rugissements (énervé)")]
    [SerializeField, Range(0f, 1f)] private float rugissementVolume = 1f;
    [SerializeField] private float rugissementDistance = 30f;
    [Tooltip("Délai minimum entre deux rugissements (s)")]
    [SerializeField] private float rugissementPause = 4f;
    [Tooltip("Pendant la poursuite : un rugissement toutes les X à Y secondes")]
    [SerializeField] private Vector2 rugissementPoursuite = new Vector2(5f, 9f);

    private Monster monster;
    private NavMeshAgent agent;
    private Vector3 lastPosition;
    private float distanceSinceStep;
    private float roarCooldown, nextChaseRoar;
    private MonsterState lastState;

    /// <summary>Nombre de rugissements joués (tests).</summary>
    public int Rugissements { get; private set; }

    private void Awake()
    {
        monster = GetComponent<Monster>();
        agent = GetComponent<NavMeshAgent>();
    }

    private void Start()
    {
        lastPosition = transform.position;
        lastState = monster.State;
    }

    private void Update()
    {
        if (monster.IsDead) return;

        bool chasing = monster.State == MonsterState.Chase;

        // Pas : distance en 3D, il marche aussi au mur et au plafond
        distanceSinceStep += (transform.position - lastPosition).magnitude;
        lastPosition = transform.position;
        float stride = chasing ? foulee * 1.3f : foulee;
        if (distanceSinceStep >= stride)
        {
            distanceSinceStep = 0f;
            float speed = agent != null ? agent.velocity.magnitude : 2f;
            float v = pasVolume * Mathf.Lerp(pasVolumeMin, 1f, speed / 4.5f);
            // dehors, des coups sourds de plancher sonnaient faux : pas lourds dans l'herbe
            Sfx sol = SoundManager.StepFor(transform.position);
            SoundManager.Play(sol == Sfx.FootstepGrass ? Sfx.FootstepGrass : Sfx.MonsterStep, transform.position, sol == Sfx.FootstepGrass ? v * 1.4f : v, pasDistance);
        }

        // Rugissements : en passant en alerte ou en poursuite, puis régulièrement pendant la poursuite
        roarCooldown -= Time.deltaTime;
        bool enerve = chasing || monster.State == MonsterState.Investigate;
        if (monster.State != lastState)
        {
            if (enerve) Rugir();
            if (chasing) nextChaseRoar = Time.time + Random.Range(rugissementPoursuite.x, rugissementPoursuite.y);
            lastState = monster.State;
        }
        else if (chasing && Time.time >= nextChaseRoar)
        {
            Rugir();
            nextChaseRoar = Time.time + Random.Range(rugissementPoursuite.x, rugissementPoursuite.y);
        }
    }

    private void Rugir()
    {
        if (roarCooldown > 0f) return;
        roarCooldown = rugissementPause;
        Rugissements++;
        SoundManager.Play(Sfx.MonsterGrowl, monster.HeadPosition, rugissementVolume, rugissementDistance, .12f);
    }
}
