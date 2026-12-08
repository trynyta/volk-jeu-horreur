using UnityEngine;

/// <summary>
/// Bougie allumée (consignes section 5, 25/11/2026) : elle s'éteint après 2 minutes, et sa flamme faiblit et vacille
/// pendant les 15 dernières secondes. Une bougie éteinte est perdue ; une nouvelle apparaît ailleurs (SpawnManager).
/// Un chrono par case d'inventaire, lancé dès qu'une bougie allumée y entre. S'installe tout seul sur le joueur.
/// </summary>
[RequireComponent(typeof(Inventory))]
public class CandleBurn : MonoBehaviour
{
    [Tooltip("Durée d'une bougie allumée (s)")]
    [SerializeField] private float duration = 120f;
    [Tooltip("Dernières secondes où la flamme faiblit et vacille")]
    [SerializeField] private float warning = 15f;

    private Inventory inventory;
    private float[] endTimes;

    public float Duration => duration;
    public float Warning => warning;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += (s, m) => Attach();
        Attach();
    }

    private static void Attach()
    {
        var inv = FindAnyObjectByType<PlayerController>() is PlayerController p ? p.GetComponent<Inventory>() : null;
        if (inv != null && inv.GetComponent<CandleBurn>() == null) inv.gameObject.AddComponent<CandleBurn>();
    }

    private void Awake() => inventory = GetComponent<Inventory>();

    private void Update()
    {
        int n = inventory.SlotCount;
        if (endTimes == null || endTimes.Length != n) endTimes = new float[n];
        for (int i = 0; i < n; i++)
        {
            ItemData it = inventory.GetItem(i);
            if (it == null || it.type != ItemType.LitCandle) { endTimes[i] = 0f; continue; }
            if (endTimes[i] <= 0f) { endTimes[i] = Time.time + duration; continue; }   // vient d'être allumée
            if (Time.time < endTimes[i]) continue;

            endTimes[i] = 0f;
            inventory.RemoveAt(i);
            HUD.Message("La bougie s'est éteinte. Elle est perdue... il faut en trouver une autre.", 4f);
            if (SpawnManager.Instance != null) SpawnManager.Instance.OnCandleUsed();
        }
    }

    /// <summary>Secondes restantes de la bougie allumée de cette case (-1 si aucune).</summary>
    public float Remaining(int slot)
    {
        if (endTimes == null || slot < 0 || slot >= endTimes.Length || endTimes[slot] <= 0f) return -1f;
        return Mathf.Max(0f, endTimes[slot] - Time.time);
    }

    /// <summary>Force du feu de la bougie de cette case : 1 normalement, baisse vers .25 dans les dernières secondes.</summary>
    public float Strength(int slot)
    {
        float r = Remaining(slot);
        if (r < 0f || r >= warning) return 1f;
        return Mathf.Lerp(.25f, 1f, r / warning);
    }

    /// <summary>TEST : avance le chrono de la bougie de cette case.</summary>
    public void SkipTime(int slot, float seconds)
    {
        if (endTimes != null && slot >= 0 && slot < endTimes.Length && endTimes[slot] > 0f) endTimes[slot] -= seconds;
    }
}
