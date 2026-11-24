using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Salle de coffres : beaucoup de coffres, peu de bons.
/// Les objets garantis sont mis dans des coffres au hasard (jamais piégés),
/// les autres coffres sont vides et souvent piégés. À chaque partie, tout change de place.
/// Mettre ce composant sur un objet parent des coffres de la salle.
/// </summary>
public class ChestRoom : MonoBehaviour
{
    [Tooltip("Objets garantis dans la salle (un par coffre)")]
    [SerializeField] private ItemData[] guaranteedLoot;
    [Tooltip("Chance qu'un coffre SANS objet soit piégé")]
    [SerializeField, Range(0f, 1f)] private float trapChance = 0.6f;
    [SerializeField] private ChestTrap[] possibleTraps = { ChestTrap.Alarm, ChestTrap.BatteryDrain, ChestTrap.Stun };

    // Awake : avant le Start des coffres et de l'ItemSpawner.
    private void Awake()
    {
        var chests = new List<Chest>(GetComponentsInChildren<Chest>());
        RandomUtil.Shuffle(chests);

        int lootCount = guaranteedLoot != null ? guaranteedLoot.Length : 0;
        if (lootCount > chests.Count)
            Debug.LogWarning($"{name} : {lootCount} objets garantis mais seulement {chests.Count} coffres.", this);

        for (int i = 0; i < chests.Count; i++)
        {
            ItemData loot = i < lootCount ? guaranteedLoot[i] : null;
            ChestTrap trap = loot == null && Random.value < trapChance
                ? RandomUtil.Pick(possibleTraps)
                : ChestTrap.None;
            chests[i].Configure(loot, trap, inRoom: true);
        }
    }
}
