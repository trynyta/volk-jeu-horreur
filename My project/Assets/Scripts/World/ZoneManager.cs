using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Liste des zones ouvertes. Tire les codes au hasard au début de la partie.
/// Les systèmes d'apparition (étape 4) lisent GetOpenSpawnPoints() et écoutent OnZoneOpened.
/// </summary>
[DefaultExecutionOrder(-100)]
public class ZoneManager : MonoBehaviour
{
    public static ZoneManager Instance { get; private set; }

    [SerializeField, Range(3, 8)] private int codeLength = 4;
    [Tooltip("TEST : affiche les codes dans la console et sur le pavé à code. " +
             "À couper quand les codes apparaîtront dans la maison (étape 4).")]
    [SerializeField] private bool debugShowCodes = true;

    private Zone[] zones = new Zone[0];
    private readonly List<Zone> openZones = new List<Zone>();

    /// <summary>Appelé quand une zone s'ouvre (pas pour les zones ouvertes au départ).</summary>
    public event Action<Zone> OnZoneOpened;

    public IReadOnlyList<Zone> OpenZones => openZones;
    public IReadOnlyList<Zone> AllZones => zones;
    // aide de test : jamais dans le jeu exporté (sinon le joueur voit les codes à côté des portes)
    public bool DebugShowCodes => debugShowCodes && Application.isEditor;
    public int CodeLength => codeLength;

    private void Awake()
    {
        Instance = this;
        zones = FindObjectsByType<Zone>(FindObjectsInactive.Include);
        System.Array.Sort(zones, (a, b) => string.CompareOrdinal(a.zoneId + a.name, b.zoneId + b.name)); // même ordre sur les deux PC (coop)
        GenerateCodes();

        foreach (Zone z in zones)
        {
            if (!z.openAtStart) continue;
            z.SetOpen(true);
            openZones.Add(z);
        }
        Debug.Log($"[Zones] Départ : {openZones.Count} zones ouvertes, {GetOpenSpawnPoints().Count} points d'apparition.");
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void GenerateCodes()
    {
        var used = new HashSet<string>();
        foreach (Zone z in zones)
        {
            if (z.lockType != LockType.Code) continue;
            if (string.IsNullOrEmpty(z.code) || z.code.Length != codeLength)
            {
                string c;
                do c = GameRandom.Range(0, (int)Mathf.Pow(10, codeLength)).ToString(new string('0', codeLength));
                while (!used.Add(c));
                z.code = c;
            }
            if (debugShowCodes) Debug.Log($"[Zones][TEST] Code {z.displayName} = {z.code}");
        }
    }

    public bool IsOpen(Zone z) => z == null || z.IsOpen;

    /// <summary>Ouvre une zone : elle rejoint les zones d'apparition possibles.</summary>
    public void Open(Zone z)
    {
        if (z == null || z.IsOpen) return;
        z.SetOpen(true);
        openZones.Add(z);
        Debug.Log($"[Zones] Zone ouverte : {z.displayName} (+{z.spawnPoints.Count} points, total {GetOpenSpawnPoints().Count}).");
        HUD.Message($"Zone ouverte : {z.displayName}", 2.5f);
        OnZoneOpened?.Invoke(z);
    }

    /// <summary>Tous les points d'apparition des zones ouvertes.</summary>
    public List<Transform> GetOpenSpawnPoints()
    {
        var list = new List<Transform>();
        foreach (Zone z in openZones)
            foreach (Transform t in z.spawnPoints)
                if (t != null) list.Add(t);
        return list;
    }
}
