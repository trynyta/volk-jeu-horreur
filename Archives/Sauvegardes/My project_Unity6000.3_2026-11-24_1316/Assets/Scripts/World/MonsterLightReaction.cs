using UnityEngine;

/// <summary>
/// Signal de danger (consignes section 10) : quand le VRAI monstre approche, la lumière faiblit et clignote.
/// Plus il est près, plus c'est fort. Les clones n'ont aucun effet.
/// Ajouté automatiquement aux lumières des interrupteurs et aux lumières qui vacillent.
/// </summary>
[RequireComponent(typeof(Light))]
public class MonsterLightReaction : MonoBehaviour
{
    [Tooltip("Intensité la plus basse quand le monstre est tout près (x intensité normale)")]
    [SerializeField, Range(0f, 1f)] private float minMultiplier = .15f;
    [Tooltip("Vitesse du clignotement")]
    [SerializeField] private float flickerSpeed = 14f;
    [Tooltip("Chance par seconde d'une coupure brève, monstre tout près")]
    [SerializeField, Range(0f, 5f)] private float blackoutChance = 1.5f;

    private Light target;
    private LightFlicker flicker;
    private float baseIntensity;
    private float seed;
    private float blackout;

    /// <summary>Dernier multiplicateur appliqué (1 = normal). Lu par les tests.</summary>
    public float CurrentMultiplier { get; private set; } = 1f;

    private void Awake()
    {
        target = GetComponent<Light>();
        flicker = GetComponent<LightFlicker>();
        baseIntensity = target.intensity;
        seed = Random.value * 100f;
    }

    // Après LightFlicker (Update) : on multiplie sa valeur au lieu de l'écraser
    private void LateUpdate()
    {
        if (!target.enabled) return;
        float p = DangerSense.Proximity01(transform.position);
        float k = 1f;
        if (p > 0f)
        {
            if (blackout > 0f) blackout -= Time.deltaTime;
            else if (Random.value < blackoutChance * p * Time.deltaTime) blackout = Random.Range(.05f, .2f);
            float n = Mathf.PerlinNoise(seed, Time.time * flickerSpeed);
            k = blackout > 0f ? .03f : Mathf.Lerp(1f, Mathf.Lerp(minMultiplier, 1f, n), p);
        }
        CurrentMultiplier = k;
        if (flicker != null) target.intensity *= k;
        else target.intensity = baseIntensity * k;
    }
}
