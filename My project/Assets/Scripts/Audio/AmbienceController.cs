using UnityEngine;

/// <summary>
/// Ambiance de la maison :
/// - un fond sonore grave en boucle (vent, bourdonnement)
/// - des grincements au hasard autour du joueur
/// - un battement de cœur qui accélère quand le monstre est proche
/// - un coup de musique quand le monstre te repère
/// </summary>
public class AmbienceController : MonoBehaviour
{
    [Header("Fond sonore")]
    [SerializeField, Range(0f, 1f)] private float droneVolume = 0.35f;

    [Header("Grincements")]
    [SerializeField] private Vector2 creakInterval = new Vector2(6f, 16f);
    [SerializeField] private Vector2 creakDistance = new Vector2(4f, 12f);
    [SerializeField, Range(0f, 1f)] private float creakVolume = 0.6f;

    [Header("Corbeaux (dehors)")]
    [SerializeField] private Vector2 crowInterval = new Vector2(20f, 60f);
    [SerializeField, Range(0f, 1f)] private float crowVolume = 0.18f;
    private float crowTimer;

    [Header("Battement de cœur")]
    [Tooltip("En dessous de cette distance au monstre, le cœur commence à battre")]
    [SerializeField] private float heartbeatRange = 12f;
    [SerializeField] private Vector2 heartbeatInterval = new Vector2(1.1f, 0.42f);
    [SerializeField, Range(0f, 1f)] private float heartbeatVolume = 0.9f;

    [Header("Poursuite")]
    [SerializeField, Range(0f, 1f)] private float chaseStingVolume = 0.8f;
    [Tooltip("Temps minimum entre deux coups de musique")]
    [SerializeField] private float chaseStingCooldown = 10f;

    private Transform listener;
    private AudioSource drone;
    private float creakTimer;
    private float heartTimer;
    private float stingTimer;
    private bool wasChased;

    private void Start()
    {
        listener = Camera.main != null ? Camera.main.transform : transform;
        // Consigne 25/11/2026 : plus de fond sonore en boucle (« vague »)
        creakTimer = Random.Range(creakInterval.x, creakInterval.y);
        crowTimer = Random.Range(crowInterval.x * .3f, crowInterval.y * .5f);
    }

    private void Update()
    {
        bool over = GameManager.Instance != null && GameManager.Instance.IsGameOver;
        if (over) return;

        UpdateCreaks();
        UpdateCrows();
        UpdateHeartAndChase();
    }

    private void UpdateCreaks()
    {
        creakTimer -= Time.deltaTime;
        if (creakTimer > 0f) return;
        creakTimer = Random.Range(creakInterval.x, creakInterval.y);

        Vector2 dir = Random.insideUnitCircle.normalized * Random.Range(creakDistance.x, creakDistance.y);
        Vector3 pos = listener.position + new Vector3(dir.x, Random.Range(0.5f, 1.5f), dir.y);
        SoundManager.Play(Sfx.AmbientCreak, pos, creakVolume, 18f, 0.15f);
    }

    /// <summary>
    /// Corbeaux (consigne 25/11/2026) : seulement dehors, faible volume, de temps en temps (20 à 60 s),
    /// de directions différentes.
    /// </summary>
    private void UpdateCrows()
    {
        crowTimer -= Time.deltaTime;
        if (crowTimer > 0f) return;
        crowTimer = Random.Range(crowInterval.x, crowInterval.y);
        if (!IsOutside()) return;
        Vector2 dir = Random.insideUnitCircle.normalized * Random.Range(15f, 30f);
        Vector3 pos = listener.position + new Vector3(dir.x, Random.Range(6f, 12f), dir.y);
        SoundManager.Play(Sfx.Crow, pos, crowVolume, 60f, .1f);
    }

    /// <summary>Dehors = rien au-dessus de la tête (pas de plafond ni de toit).</summary>
    private bool IsOutside() =>
        !Physics.Raycast(listener.position, Vector3.up, 30f, ~0, QueryTriggerInteraction.Ignore);

    private void UpdateHeartAndChase()
    {
        float nearest = float.MaxValue;
        bool chased = false;
        foreach (Monster monster in Monster.All)
        {
            if (monster.IsDead) continue;
            nearest = Mathf.Min(nearest, Vector3.Distance(monster.transform.position, listener.position));
            if (monster.State == MonsterState.Chase) chased = true;
        }

        // Coup de musique au moment où il te repère.
        stingTimer -= Time.deltaTime;
        if (chased && !wasChased && stingTimer <= 0f)
        {
            SoundManager.Play2D(Sfx.ChaseSting, chaseStingVolume);
            stingTimer = chaseStingCooldown;
        }
        wasChased = chased;

        float fear = chased ? 1f : Mathf.Clamp01((heartbeatRange - nearest) / (heartbeatRange - 2f));
        if (fear <= 0.05f)
        {
            heartTimer = 0f;
            return;
        }

        heartTimer -= Time.deltaTime;
        if (heartTimer > 0f) return;
        heartTimer = Mathf.Lerp(heartbeatInterval.x, heartbeatInterval.y, fear);
        SoundManager.Play2D(Sfx.Heartbeat, heartbeatVolume * Mathf.Lerp(0.25f, 1f, fear));
    }
}
