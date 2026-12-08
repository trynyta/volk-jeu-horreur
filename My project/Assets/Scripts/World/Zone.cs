using System.Collections.Generic;
using UnityEngine;

public enum LockType { Aucun, Cle, Code }

/// <summary>
/// Zone de la maison (jardin, salon, étage 1...) ou pièce verrouillée à part (abri, chambre 3...).
/// Ouverte au départ, ou par une clé / un code à 4 chiffres (consignes section 3).
/// Une fois ouverte, ses points d'apparition s'ajoutent aux zones possibles (livres, codes...).
/// </summary>
public class Zone : MonoBehaviour
{
    [Header("Identité")]
    public string zoneId = "Zone";
    public string displayName = "Zone";

    [Header("Ouverture")]
    public bool openAtStart;
    public LockType lockType = LockType.Aucun;
    [Tooltip("Clé : identifiant de la clé qui ouvre cette zone")]
    public string keyId;
    [Tooltip("Clé : nom affiché au joueur")]
    public string keyName = "une clé";
    [Tooltip("Code : 4 chiffres. Vide = tiré au hasard au début de la partie")]
    public string code;

    [Header("Apparition (étape 4)")]
    [Tooltip("La clé / le code de cette zone n'apparaît qu'une fois cette zone-là ouverte (ordre de déverrouillage)")]
    public Zone prerequisite;
    [Tooltip("Clé rangée dans un coffre à code (consignes : certaines clés sont derrière un code)")]
    public bool keyInCodeChest;
    [Tooltip("PLUS UTILISÉ depuis le 07/12/2026 : 2 bougies au départ dans la maison, puis une nouvelle à chaque bougie utilisée")]
    public bool candleInside;

    [Header("Points d'apparition de cette zone")]
    public List<Transform> spawnPoints = new List<Transform>();

    public bool IsOpen { get; private set; }

    internal void SetOpen(bool open) => IsOpen = open;
}
