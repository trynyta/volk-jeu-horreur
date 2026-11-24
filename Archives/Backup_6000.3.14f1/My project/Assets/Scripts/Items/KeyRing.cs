using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Trousseau de clés du joueur. Les clés sont HORS inventaire (consignes section 4) :
/// elles ne prennent aucune des 3 cases et ne se lâchent pas.
/// </summary>
public class KeyRing : MonoBehaviour
{
    private readonly HashSet<string> keys = new HashSet<string>();

    /// <summary>Appelé quand une clé est ajoutée (pour l'UI).</summary>
    public event Action<string> OnKeyAdded;

    public IReadOnlyCollection<string> Keys => keys;

    public bool Has(string keyId) => !string.IsNullOrEmpty(keyId) && keys.Contains(keyId);

    public void Add(string keyId)
    {
        if (string.IsNullOrEmpty(keyId) || !keys.Add(keyId)) return;
        OnKeyAdded?.Invoke(keyId);
    }
}
