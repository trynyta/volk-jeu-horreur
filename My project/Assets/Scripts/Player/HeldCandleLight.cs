using UnityEngine;

/// <summary>
/// Petite lumière chaude quand le joueur tient une bougie allumée (case sélectionnée).
/// Consignes 10 bis : bougies = source de lumière en plus de la lampe torche.
/// </summary>
public class HeldCandleLight : MonoBehaviour
{
    [SerializeField] private Inventory inventory;
    [SerializeField] private Light candleLight;
    [SerializeField] private float baseIntensity = 1.2f;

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
        // Les 15 dernières secondes : la flamme faiblit et vacille fort (consigne 25/11/2026)
        float s = RitualManager.Instance != null ? RitualManager.Instance.CandleStrength01 : 1f;
        float flick = s < 1f ? Mathf.Lerp(.9f, .25f, Mathf.PerlinNoise(Time.time * 22f, 3f)) : .85f + Mathf.PerlinNoise(Time.time * 8f, 1f) * .3f;
        candleLight.intensity = baseIntensity * Mathf.Lerp(.25f, 1f, s) * flick;
    }
}
