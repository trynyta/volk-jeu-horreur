using UnityEngine;

/// <summary>
/// Télé allumée qui grésille (consignes section 10) : écran qui scintille, lueur bleutée, souffle en boucle.
/// </summary>
public class TvStatic : MonoBehaviour
{
    [SerializeField] private Renderer screen;
    [SerializeField] private Light glow;
    [SerializeField, Range(0f, 1f)] private float volume = .35f;
    [SerializeField] private float hearDistance = 12f;
    [SerializeField] private float baseIntensity = 1.4f;
    [Tooltip("Signal de danger : volume en plus quand le vrai monstre est tout près (1,5 = +150 %)")]
    [SerializeField] private float dangerVolumeBoost = 1.5f;
    [Tooltip("Signal de danger : chance de coupure d'image en plus, monstre tout près")]
    [SerializeField, Range(0f, 1f)] private float dangerCutChance = .35f;

    private AudioSource hiss;
    private Material screenMat;
    private float nextFlicker;

    public AudioSource Hiss => hiss;

    private void Start()
    {
        hiss = SoundManager.CreateLoop(Sfx.TvStatic, gameObject, volume, true, hearDistance);
        hiss.Play();
        if (screen != null) screenMat = screen.material;
    }

    /// <summary>Danger actuel près de la télé (0 à 1). Lu par les tests.</summary>
    public float Danger { get; private set; }

    private void Update()
    {
        // Signal de danger : la télé grésille plus fort quand le vrai monstre approche
        Danger = DangerSense.Proximity01(transform.position);
        if (hiss != null && hiss.isPlaying) hiss.volume = volume * (1f + dangerVolumeBoost * Danger);

        if (Time.time < nextFlicker) return;
        nextFlicker = Time.time + Random.Range(.03f, .12f);
        float k = Random.Range(.4f, 1f);
        if (Random.value < .04f + dangerCutChance * Danger) k = .1f; // coupure brève
        if (glow != null) glow.intensity = baseIntensity * k;
        if (screenMat != null && screenMat.HasProperty("_EmissionColor"))
        {
            screenMat.EnableKeyword("_EMISSION");
            screenMat.SetColor("_EmissionColor", new Color(.6f, .7f, 1f) * (1.5f * k));
        }
    }
}
