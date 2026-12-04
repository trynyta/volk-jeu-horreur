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
        drone = SoundManager.CreateLoop(Sfx.AmbientDrone, gameObject, droneVolume, false);
        drone.Play();
        creakTimer = Random.Range(creakInterval.x, creakInterval.y);
    }

    private void Update()
    {
        bool over = GameManager.Instance != null && GameManager.Instance.IsGameOver;
        drone.volume = Mathf.MoveTowards(drone.volume, over ? 0f : droneVolume, Time.deltaTime * 0.5f);
        if (over) return;

        UpdateCreaks();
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
        if (chased) SoundManager.Play2D(Sfx.Heartbeat, heartbeatVolume);   // doublé : c'est le signal « il t'a vu »
    }
}
