using System.Collections.Generic;
using UnityEngine;

public static class RandomUtil
{
    /// <summary>Mélange une liste au hasard (Fisher-Yates).</summary>
    public static void Shuffle<T>(IList<T> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }

    public static T Pick<T>(IList<T> list)
    {
        return list == null || list.Count == 0 ? default : list[Random.Range(0, list.Count)];
    }

    /// <summary>Fait apparaître le prefab d'un item dans le monde, prêt à être ramassé.</summary>
    public static GameObject SpawnItem(ItemData item, Vector3 position, Quaternion rotation)
    {
        if (item == null) return null;
        if (item.worldPrefab == null)
        {
            Debug.LogWarning($"L'item {item.name} n'a pas de World Prefab : impossible de le placer.", item);
            return null;
        }

        GameObject spawned = Object.Instantiate(item.worldPrefab, position, rotation);
        if (spawned.TryGetComponent(out PickupItem pickup)) pickup.Data = item;
        return spawned;
    }
}
