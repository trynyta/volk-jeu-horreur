using UnityEngine;

/// <summary>Fait vaciller une lumière (ampoule fatiguée, bougie).</summary>
[RequireComponent(typeof(Light))]
public class LightFlicker : MonoBehaviour
{
    [SerializeField, Range(0f, 1f)] private float minMultiplier = 0.55f;
    [SerializeField] private float maxMultiplier = 1.1f;
    [SerializeField] private float speed = 6f;
    [Tooltip("Chance par seconde d'une coupure brève")]
    [SerializeField, Range(0f, 1f)] private float blackoutChance = 0.08f;

    private Light target;
    private float baseIntensity;
    private float seed;
    private float blackoutTimer;

    private void Awake()
    {
        target = GetComponent<Light>();
        baseIntensity = target.intensity;
        // Faiblit aussi quand le vrai monstre approche (signal de danger)
        if (GetComponent<MonsterLightReaction>() == null) gameObject.AddComponent<MonsterLightReaction>();
        seed = Random.value * 100f;
    }

    private void Update()
    {
        if (blackoutTimer > 0f)
        {
            blackoutTimer -= Time.deltaTime;
            target.intensity = baseIntensity * 0.05f;
            return;
        }
        if (Random.value < blackoutChance * Time.deltaTime) blackoutTimer = Random.Range(0.05f, 0.25f);

        float n = Mathf.PerlinNoise(seed, Time.time * speed);
        target.intensity = baseIntensity * Mathf.Lerp(minMultiplier, maxMultiplier, n);
    }
}
