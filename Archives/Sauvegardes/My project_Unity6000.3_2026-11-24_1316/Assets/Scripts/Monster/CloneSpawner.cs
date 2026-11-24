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

    private float timer = 20f;

    public int SpawnedTotal { get; private set; }

    private void Update()
    {
        var md = MonsterDirector.Instance;
        Monster m = md != null ? md.Current : null;
        if (m == null || !m.isActiveAndEnabled || m.IsDead) return;
        if (GameManager.Instance != null && GameManager.Instance.IsGameOver) return;

        timer -= Time.deltaTime;
        if (timer > 0f) return;
        var prog = MonsterProgression.Active;
        timer = prog != null ? Random.Range(prog.cloneInterval.x, prog.cloneInterval.y) : Random.Range(15f, 35f);
        TrySpawn(m);
    }

    /// <summary>Fait apparaître un clone près du monstre (si le maximum n'est pas atteint).</summary>
    public MonsterClone TrySpawn(Monster m)
    {
        if (clonePrefab == null || m == null) return null;
        // Max et durée de vie = niveau (livres brûlés) + humeur du monstre
        if (MonsterClone.All.Count >= MonsterProgression.MaxClones) return null;

        var player = FindAnyObjectByType<PlayerController>();
        for (int i = 0; i < 10; i++)
        {
            Vector2 o = Random.insideUnitCircle.normalized * Random.Range(1.5f, 5f);
            Vector3 p = m.transform.position + new Vector3(o.x, 0, o.y);
            if (!NavMesh.SamplePosition(p, out NavMeshHit hit, 2f, NavMesh.AllAreas)) continue;
            if (player != null && Vector3.Distance(hit.position, player.transform.position) < minPlayerDistance) continue;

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
