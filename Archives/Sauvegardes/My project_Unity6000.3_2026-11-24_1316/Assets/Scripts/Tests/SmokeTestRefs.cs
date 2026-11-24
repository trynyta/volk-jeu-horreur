using UnityEngine;

/// <summary>
/// Références utilisées par le test automatique (SmokeTestRunner) : fiches d'items et prefabs.
/// Posé dans la scène par le générateur (Systemes/SmokeTestRefs). Sans effet en jeu normal.
/// </summary>
public class SmokeTestRefs : MonoBehaviour
{
    public ItemData[] items;
    public GameObject chestPrefab;

    public ItemData Item(string assetName)
    {
        foreach (var i in items) if (i != null && i.name == assetName) return i;
        return null;
    }
}
