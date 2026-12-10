using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Trousseau de clés du joueur. Les clés sont HORS inventaire (consignes section 4) :
/// elles ne prennent aucune case et ne se lâchent pas.
/// Touche K : affiche / masque la liste des clés possédées.
/// </summary>
public class KeyRing : MonoBehaviour
{
    private readonly HashSet<string> keys = new HashSet<string>();
    private readonly Dictionary<string, string> names = new Dictionary<string, string>();
    private bool showList;

    /// <summary>Appelé quand une clé est ajoutée (pour l'UI).</summary>
    public event Action<string> OnKeyAdded;

    public IReadOnlyCollection<string> Keys => keys;

    public bool Has(string keyId) => !string.IsNullOrEmpty(keyId) && keys.Contains(keyId);

    public void Add(string keyId, string displayName = null)
    {
        if (string.IsNullOrEmpty(keyId) || !keys.Add(keyId)) return;
        names[keyId] = string.IsNullOrEmpty(displayName) ? keyId : displayName;
        OnKeyAdded?.Invoke(keyId);
    }

    private void Update()
    {
        Keyboard kb = Keyboard.current;
        if (kb != null && kb.kKey.wasPressedThisFrame && GameInput.Allowed) showList = !showList;
    }

    private void OnGUI()
    {
        if (!showList || !GameInput.Allowed) return;

        // Taille proportionnelle à l'écran (référence : 1080 px de haut)
        float s = Screen.height / 1080f;
        var style = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(28 * s), alignment = TextAnchor.MiddleCenter };
        style.normal.textColor = Color.white;

        float line = 42 * s, w = 520 * s, h = line * (Mathf.Max(1, keys.Count) + 2);
        var r = new Rect((Screen.width - w) / 2f, (Screen.height - h) / 2f, w, h);
        GUI.Box(r, GUIContent.none);
        GUI.Box(r, GUIContent.none); // deux fois : fond plus opaque

        float y = r.y + line * .5f;
        GUI.Label(new Rect(r.x, y, w, line), "Mes clés  [K] fermer", style);
        if (keys.Count == 0) GUI.Label(new Rect(r.x, y + line, w, line), "Aucune clé pour l'instant", style);
        var used = new GUIStyle(style);
        used.normal.textColor = new Color(.45f, .45f, .45f, .8f);
        foreach (string id in keys)
        {
            y += line;
            bool done = IsUsed(id);
            GUI.Label(new Rect(r.x, y, w, line), done ? names[id] + "  (utilisée)" : names[id], done ? used : style);
        }
    }

    /// <summary>Clé utilisée = la porte qu'elle ouvre est déjà déverrouillée (affichée en gris).</summary>
    public static bool IsUsed(string keyId)
    {
        var zm = ZoneManager.Instance;
        if (zm == null) return false;
        foreach (Zone z in zm.AllZones)
            if (z != null && z.lockType == LockType.Cle && z.keyId == keyId) return z.IsOpen;
        return false;
    }
}
