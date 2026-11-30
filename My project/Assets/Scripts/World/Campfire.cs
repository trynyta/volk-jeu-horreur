using UnityEngine;

/// <summary>
/// Feu de camp toujours allumé dans le jardin (consigne 25/11/2026).
/// E devant le feu avec une bougie dans l'inventaire → la bougie s'allume (RitualManager).
/// Remplace les allumettes.
/// </summary>
public class Campfire : MonoBehaviour, IInteractable
{
    [SerializeField] private Light fireLight;
    [SerializeField] private float baseIntensity = 3f;

    private Inventory inv;

    public string Prompt
    {
        get
        {
            if (inv == null) inv = FindAnyObjectByType<Inventory>();
            return inv != null && inv.IndexOf(ItemType.Candle) >= 0
                ? "[E] Allumer une bougie au feu"
                : "Feu de camp (il faut une bougie)";
        }
    }

    public void Interact(GameObject interactor)
    {
        var i = interactor.GetComponentInParent<Inventory>() ?? interactor.GetComponentInChildren<Inventory>();
        if (RitualManager.Instance != null) RitualManager.Instance.TryLightCandleAtFire(i, interactor);
    }

    private void Awake()
    {
        if (fireLight == null) fireLight = GetComponentInChildren<Light>();
        if (fireLight != null) baseIntensity = fireLight.intensity;
    }

    private void Update()
    {
        if (fireLight == null) return;
        // Flamme qui danse
        float n = Mathf.PerlinNoise(Time.time * 6f, 0f) * .5f + Mathf.PerlinNoise(Time.time * 15f, 7f) * .25f;
        fireLight.intensity = baseIntensity * (.7f + n);
    }
}
