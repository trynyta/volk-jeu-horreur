using UnityEngine;

/// <summary>
/// Signaux de danger (consignes section 10) :
/// - Approche (vrai loup à moins de 15 m) : respiration proche de plus en plus forte.
///   (Les lumières, la télé et la lampe réagissent aussi : MonsterLightReaction, TvStatic, Flashlight.)
/// - Poursuite (le loup chasse le joueur) : musique de poursuite, léger tremblement de caméra.
///   S'arrête quand il perd la trace. (Le battement de cœur et le coup de musique : AmbienceController.)
/// Créé tout seul au lancement s'il n'est pas dans la scène.
/// </summary>
public class DangerSignals : MonoBehaviour
{
    public static DangerSignals Instance { get; private set; }

    [Header("Distances (m)")]
    [Tooltip("Les signaux d'approche commencent en dessous de cette distance")]
    [SerializeField] private float approachRange = 15f;
    [Tooltip("Signaux au maximum à cette distance ou moins")]
    [SerializeField] private float fullRange = 2f;

    [Header("Caméra")]
    [Tooltip("Tremblement pendant la poursuite (degrés)")]
    [SerializeField] private float shakeAngle = .35f;
    [SerializeField] private float shakeFrequency = 9f;

    [Header("Sons")]
    [SerializeField, Range(0f, 1f)] private float chaseMusicVolume = .45f;
    [Tooltip("Respiration tout près de l'oreille quand le loup approche")]
    [SerializeField, Range(0f, 1f)] private float closeBreathVolume = .35f;
    [Tooltip("Vitesse de fondu des sons (par seconde)")]
    [SerializeField] private float fadeSpeed = 1.2f;

    private AudioSource chaseMusic;
    private AudioSource closeBreath;
    private Transform cam;
    private Quaternion lastShake = Quaternion.identity;
    private Quaternion lastResult;
    private bool shakeApplied;

    /// <summary>Signaux de poursuite actifs (lu par les tests).</summary>
    public bool ChaseActive { get; private set; }
    public float ChaseMusicVolume => chaseMusic != null ? chaseMusic.volume : 0f;
    public float CloseBreathVolume => closeBreath != null ? closeBreath.volume : 0f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (FindAnyObjectByType<DangerSignals>() != null) return;
        if (FindAnyObjectByType<PlayerController>() == null) return; // menu : pas de signaux
        new GameObject("SignauxDanger").AddComponent<DangerSignals>();
    }

    private void Awake()
    {
        Instance = this;
        DangerSense.ApproachRange = approachRange;
        DangerSense.FullRange = fullRange;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Start()
    {
        cam = Camera.main != null ? Camera.main.transform : null;
        chaseMusic = SoundManager.CreateLoop(Sfx.ChaseMusic, gameObject, 0f, false);
        // Plus de respiration du monstre (retour joueur du 07/12/2026) : seulement ses pas et ses rugissements
        if (chaseMusic != null) { chaseMusic.volume = 0f; chaseMusic.Play(); }
        if (closeBreath != null) { closeBreath.volume = 0f; closeBreath.pitch = .9f; closeBreath.Play(); }
    }

    private void Update()
    {
        Vector3 me = cam != null ? cam.position : transform.position;
        float p = DangerSense.Proximity01(me);
        ChaseActive = DangerSense.IsChased;
        float step = fadeSpeed * Time.deltaTime;

        // Sons (si un son a été coupé par le silence de victoire, on ne le relance pas)
        if (chaseMusic != null) chaseMusic.volume = Mathf.MoveTowards(chaseMusic.volume, ChaseActive ? chaseMusicVolume : 0f, step);
        if (closeBreath != null) closeBreath.volume = Mathf.MoveTowards(closeBreath.volume, closeBreathVolume * p * p, step);
    }

    // Tremblement de caméra, appliqué après le contrôleur joueur (qui règle la rotation dans Update)
    private void LateUpdate()
    {
        if (cam == null) return;
        Quaternion current = cam.localRotation;
        // Si personne n'a touché la caméra depuis notre dernier tremblement, on l'enlève d'abord (pas d'accumulation)
        Quaternion baseRot = shakeApplied && Quaternion.Angle(current, lastResult) < .001f ? current * Quaternion.Inverse(lastShake) : current;

        bool shake = ChaseActive && !PlayerHiding.IsHidden;
        float t = Time.time * shakeFrequency;
        lastShake = shake
            ? Quaternion.Euler((Mathf.PerlinNoise(t, 0f) - .5f) * 2f * shakeAngle, (Mathf.PerlinNoise(0f, t) - .5f) * 2f * shakeAngle, 0f)
            : Quaternion.identity;
        lastResult = baseRot * lastShake;
        cam.localRotation = lastResult;
        shakeApplied = true;
    }
}
