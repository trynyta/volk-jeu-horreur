using UnityEngine;

/// <summary>
/// Petite lumière chaude quand le joueur tient une bougie allumée (case sélectionnée).
/// Consignes 10 bis : bougies = source de lumière en plus de la lampe torche.
/// </summary>
public class HeldCandleLight : MonoBehaviour
{
    [SerializeField] private Inventory inventory;
    [SerializeField] private Light candleLight;
    [SerializeField] private float baseIntensity = 1.38f;   // +15 % le 07/12/2026

    private CandleBurn burn;

    private void Awake()
    {
        if (inventory == null) inventory = GetComponentInParent<Inventory>();
        if (candleLight == null) candleLight = GetComponent<Light>();
    }

    private void Update()
    {
        if (inventory == null || candleLight == null) return;
        ItemData held = inventory.SelectedItem;
        bool on = held != null && held.type == ItemType.LitCandle;
        candleLight.enabled = on;
        if (!on) return;
        if (burn == null) burn = inventory.GetComponent<CandleBurn>();
        // Les 15 dernières secondes : la flamme faiblit et vacille de plus en plus
        float strength = burn != null ? burn.Strength(inventory.SelectedIndex) : 1f;
        float jitter = Mathf.Lerp(.9f, .3f, strength);
        float flick = 1f - jitter * .5f + Mathf.PerlinNoise(Time.time * Mathf.Lerp(22f, 8f, strength), 1f) * jitter;
        candleLight.intensity = baseIntensity * strength * flick;
    }
}
