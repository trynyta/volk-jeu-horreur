using UnityEngine;

/// <summary>
/// Télé allumée qui grésille (consignes section 10) : écran qui scintille, lueur bleutée, souffle en boucle.
/// </summary>
public class TvStatic : MonoBehaviour
{
    [SerializeField] private Renderer screen;
    [SerializeField] private Light glow;
    [Tooltip("Volume du grésillement (07/12/2026 : fortement baissé)")]
    [SerializeField, Range(0f, 1f)] private float volumeGresil = .1f;
    [Tooltip("On ne l'entend que de près (m)")]
    [SerializeField] private float porteeGresil = 5f;
    [Tooltip("Écart de hauteur max avec l'auditeur : au-delà (sous-sol, étage), la télé est muette")]
    [SerializeField] private float ecartEtageMax = 1.5f;
    [SerializeField] private float baseIntensity = 1.61f;   // +15 % le 07/12/2026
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
        hiss = SoundManager.CreateLoop(Sfx.TvStatic, gameObject, volumeGresil, true, porteeGresil);
        hiss.Play();
        if (screen != null) screenMat = screen.material;
    }

    /// <summary>Danger actuel près de la télé (0 à 1). Lu par les tests.</summary>
    public float Danger { get; private set; }

    private void Update()
    {
        // Signal de danger : la télé grésille plus fort quand le vrai monstre approche
        Danger = DangerSense.Proximity01(transform.position);
        if (hiss != null && hiss.isPlaying)
        {
            // Muette dès que l'auditeur n'est pas au même niveau (les planchers ne bloquent pas le son dans Unity)
            var ecoute = Camera.main != null ? Camera.main.transform.position : transform.position;
            bool memeEtage = Mathf.Abs(ecoute.y - (transform.position.y + 1f)) < ecartEtageMax + .6f;
            hiss.volume = memeEtage ? volumeGresil * (1f + dangerVolumeBoost * Danger) : 0f;
        }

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
