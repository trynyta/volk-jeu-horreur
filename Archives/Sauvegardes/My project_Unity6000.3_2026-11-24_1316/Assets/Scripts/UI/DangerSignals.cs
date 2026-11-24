using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Signaux de danger (consignes section 10) :
/// - Approche (vrai loup à moins de 15 m) : respiration proche de plus en plus forte, bords d'écran qui s'assombrissent un peu.
///   (Les lumières, la télé et la lampe réagissent aussi : MonsterLightReaction, TvStatic, Flashlight.)
/// - Poursuite (le loup chasse le joueur) : musique de poursuite, bords d'écran sombres qui pulsent, léger tremblement de caméra.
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

    [Header("Bords d'écran")]
    [SerializeField] private Color vignetteColor = new Color(.12f, 0f, .01f);
    [Tooltip("Opacité max des bords pendant une poursuite")]
    [SerializeField, Range(0f, 1f)] private float chaseVignette = .6f;
    [Tooltip("Opacité max des bords quand le loup approche (sans poursuite)")]
    [SerializeField, Range(0f, 1f)] private float approachVignette = .25f;
    [Tooltip("Pulsations par seconde pendant la poursuite")]
    [SerializeField] private float pulseSpeed = 2.2f;

    [Header("Caméra")]
    [Tooltip("Tremblement pendant la poursuite (degrés)")]
    [SerializeField] private float shakeAngle = .35f;
    [SerializeField] private float shakeFrequency = 9f;

    [Header("Sons")]
    [SerializeField, Range(0f, 1f)] private float chaseMusicVolume = .45f;
    [Tooltip("Respiration tout près de l'oreille quand le loup approche")]
    [SerializeField, Range(0f, 1f)] private float closeBreathVolume = .35f;
    [Tooltip("Vitesse de fondu des sons et des bords (par seconde)")]
    [SerializeField] private float fadeSpeed = 1.2f;

    private Image vignette;
    private AudioSource chaseMusic;
    private AudioSource closeBreath;
    private Transform cam;
    private Quaternion lastShake = Quaternion.identity;
    private Quaternion lastResult;
    private bool shakeApplied;
    private float vignetteAlpha;

    /// <summary>Signaux de poursuite actifs (lu par les tests).</summary>
    public bool ChaseActive { get; private set; }
    public float VignetteAlpha => vignetteAlpha;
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
        BuildVignette();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Start()
    {
        cam = Camera.main != null ? Camera.main.transform : null;
        chaseMusic = SoundManager.CreateLoop(Sfx.ChaseMusic, gameObject, 0f, false);
        closeBreath = SoundManager.CreateLoop(Sfx.MonsterBreath, gameObject, 0f, false);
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

        // Bords d'écran
        float target = ChaseActive
            ? chaseVignette * (.65f + .35f * Mathf.Sin(Time.time * pulseSpeed * Mathf.PI * 2f))
            : approachVignette * p;
        vignetteAlpha = Mathf.MoveTowards(vignetteAlpha, target, step * 2f);
        if (vignette != null)
        {
            var c = vignetteColor; c.a = vignetteAlpha;
            vignette.color = c;
            vignette.enabled = vignetteAlpha > .003f;
        }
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

    /// <summary>Calque plein écran : bords sombres, centre transparent.</summary>
    private void BuildVignette()
    {
        var canvasGo = new GameObject("BordsDanger");
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = -5; // sous le HUD
        var imgGo = new GameObject("Vignette");
        imgGo.transform.SetParent(canvasGo.transform, false);
        vignette = imgGo.AddComponent<Image>();
        vignette.raycastTarget = false;
        var rt = vignette.rectTransform;
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;

        const int size = 128;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + .5f) / size * 2f - 1f, dy = (y + .5f) / size * 2f - 1f;
                float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.45f, 1.25f, Mathf.Sqrt(dx * dx + dy * dy)));
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
        tex.SetPixels32(px);
        tex.Apply();
        vignette.sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(.5f, .5f));
        vignette.color = new Color(vignetteColor.r, vignetteColor.g, vignetteColor.b, 0f);
        vignette.enabled = false;
    }
}
