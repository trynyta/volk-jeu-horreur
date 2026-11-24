using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Répartit les objets (rituels, faux, piles...) au hasard dans la maison à chaque partie :
/// soit posés sur un point d'apparition, soit cachés dans un coffre.
/// Les coffres des salles de coffres (ChestRoom) ne sont pas utilisés.
/// </summary>
public class ItemSpawner : MonoBehaviour
{
    [Serializable]
    public class SpawnEntry
    {
        public ItemData item;
        [Min(0)] public int count = 1;
        [Tooltip("Chance d'être caché dans un coffre plutôt que posé à la vue")]
        [Range(0f, 1f)] public float chestChance = 0.5f;
    }

    [SerializeField] private SpawnEntry[] entries;
    [Tooltip("Endroits où un objet peut être posé (tables, étagères, sol...)")]
    [SerializeField] private Transform[] spawnPoints;
    [Tooltip("Coffres utilisables. Vide = tous les coffres de la scène hors salles de coffres.")]
    [SerializeField] private Chest[] chests;

    private static Chest[] FindAllChests()
    {
#if UNITY_6000_4_OR_NEWER
        return FindObjectsByType<Chest>();
#else
        return FindObjectsByType<Chest>(FindObjectsSortMode.None);
#endif
    }

    private void Start()
    {
        var points = new List<Transform>();
        if (spawnPoints != null) foreach (Transform p in spawnPoints) if (p != null) points.Add(p);
        RandomUtil.Shuffle(points);

        Chest[] source = chests != null && chests.Length > 0 ? chests : FindAllChests();
        var freeChests = new List<Chest>();
        foreach (Chest c in source) if (c != null && !c.IsInRoom) freeChests.Add(c);
        RandomUtil.Shuffle(freeChests);

        if (entries == null) return;

        foreach (SpawnEntry entry in entries)
        {
            if (entry.item == null) continue;

            for (int i = 0; i < entry.count; i++)
            {
                bool useChest = freeChests.Count > 0 && (points.Count == 0 || UnityEngine.Random.value < entry.chestChance);
                if (useChest)
                {
                    freeChests[freeChests.Count - 1].SetLoot(entry.item);
                    freeChests.RemoveAt(freeChests.Count - 1);
                }
                else if (points.Count > 0)
                {
                    Transform point = points[points.Count - 1];
                    points.RemoveAt(points.Count - 1);
                    RandomUtil.SpawnItem(entry.item, point.position, point.rotation);
                }
                else
                {
                    Debug.LogWarning($"ItemSpawner : plus de place pour {entry.item.name}. Ajoute des points ou des coffres.", this);
                }
            }
        }
    }
}
