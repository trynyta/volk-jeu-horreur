using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Le monstre crée des clones pour tromper le joueur (consignes section 8).
/// Nombre max et durée de vie selon les livres brûlés (MonsterProgression).
/// Un clone apparaît près du monstre (il "se dédouble"), à l'écart du joueur.
/// </summary>
public class CloneSpawner : MonoBehaviour
{
    [SerializeField] private GameObject clonePrefab;
    [Tooltip("Distance min au joueur pour faire apparaître un clone")]
    [SerializeField] private float minPlayerDistance = 6f;

    [Header("Appâts en groupe")]
    [Tooltip("Nombre max de clones créés d'un seul coup (il en lance 2 à 3 à la fois)")]
    [SerializeField, Range(1, 5)] private int maxBurst = 3;
    [Tooltip("Chance qu'il se mêle à ses clones et joue au clone lui-même (feinte)")]
    [SerializeField, Range(0f, 1f)] private float feintChance = .35f;

    private float timer = 20f;

    public GameObject ClonePrefab => clonePrefab;

    public int SpawnedTotal { get; private set; }

    private void Update()
    {
        if (Net.IsClient) return;   // coop : l'IA du monstre ne tourne que chez l'hôte
        using var relay = Net.RelaySounds();
        var md = MonsterDirector.Instance;
        Monster m = md != null ? md.Current : null;
        if (m == null || !m.isActiveAndEnabled || m.IsDead) return;
        if (GameManager.Instance != null && GameManager.Instance.IsGameOver) return;

        timer -= Time.deltaTime;
        if (timer > 0f) return;
        var prog = MonsterProgression.Active;
        timer = prog != null ? Random.Range(prog.cloneInterval.x, prog.cloneInterval.y) : Random.Range(15f, 35f);
        SpawnBurst(m);
    }

    /// <summary>
    /// Lance plusieurs clones d'un coup (2 à 3, dans la limite de la place restante).
    /// Parfois le vrai monstre se mêle à eux et joue au clone : même cri, même vitesse, même comportement.
    /// Seule son ombre (et son reflet) le trahit.
    /// </summary>
    public int SpawnBurst(Monster m)
    {
        if (m == null) return 0;
        int free = MonsterProgression.MaxClones - MonsterClone.All.Count;
        if (free <= 0) return 0;

        int wanted = Mathf.Min(free, Random.Range(Mathf.Min(2, maxBurst), maxBurst + 1));
        int made = 0;
        for (int i = 0; i < wanted; i++)
            if (TrySpawn(m) != null) made++;

        if (made > 0 && Random.value < feintChance && m.StartFeint())
        {
            // Même signal sonore que le lancer d'un clone : le joueur croit qu'il vient d'en créer un de plus
            var mood = MonsterProgression.ActiveMood;
            if (mood != null && mood.doubledSounds)
                SoundManager.Play(Sfx.MonsterGrowl, m.HeadPosition, .45f, 22f, .35f);
        }
        return made;
    }

    /// <summary>Fait apparaître un clone près du monstre (si le maximum n'est pas atteint).</summary>
    public MonsterClone TrySpawn(Monster m)
    {
        if (clonePrefab == null || m == null) return null;
        // Max et durée de vie = niveau (livres brûlés) + humeur du monstre
        if (MonsterClone.All.Count >= MonsterProgression.MaxClones) return null;

        for (int i = 0; i < 10; i++)
        {
            Vector2 o = Random.insideUnitCircle.normalized * Random.Range(1.5f, 5f);
            Vector3 p = m.transform.position + new Vector3(o.x, 0, o.y);
            if (!NavMesh.SamplePosition(p, out NavMeshHit hit, 2f, NavMesh.AllAreas)) continue;
            bool tooClose = false;   // coop : loin des deux joueurs
            foreach (var h in PlayerHiding.All) if (Vector3.Distance(hit.position, h.transform.position) < minPlayerDistance) tooClose = true;
            if (tooClose) continue;

            var go = Instantiate(clonePrefab, hit.position, Quaternion.Euler(0, Random.Range(0, 360f), 0));
            go.name = "Clone";
            var clone = go.GetComponent<MonsterClone>();
            float factor = MonsterProgression.Active != null ? MonsterProgression.Active.cloneSpeedFactor : 1.4f;
            clone.Setup(m.ChaseSpeed * factor, MonsterProgression.CloneLifetime);
            SpawnedTotal++;
            // Humeur « Trompeur » : sons doublés, ricanement à l'apparition du clone
            var mood = MonsterProgression.ActiveMood;
            if (mood != null && mood.doubledSounds)
                SoundManager.Play(Sfx.MonsterGrowl, hit.position + Vector3.up * 1.5f, .45f, 22f, .35f);
            return clone;
        }
        return null;
    }
}
