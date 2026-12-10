using UnityEngine;

public enum ItemType
{
    KillItem,     // sert à tuer le vrai monstre (étape 3)
    Battery,      // recharge la lampe
    SpeedBoost,   // boost de vitesse
    SlowMonster,  // ralentit le monstre (étape 2)
    Distraction,  // à lancer : fait du bruit là où il tombe
    Revealer,     // révèle le vrai monstre parmi les clones (étape 4)
    // Items des consignes (section 5). Ajoutés à la fin pour ne pas casser les assets existants.
    Match,        // allumette : allume une bougie (rituels, étape 5)
    Candle,       // bougie : brûle un livre une fois allumée (étape 5)
    WolfTrap,     // piège à loup : posé au sol, ralentit le monstre (étape 7)
    Mine,         // mine explosive : étourdit le monstre (étape 7)
    Cross,        // croix : étourdit le monstre, brûle après 1 utilisation (étape 7)
    LitCandle,    // bougie allumée : brûle une photo posée sur son réceptacle (rituel, étape 5)
    Photo,        // photo de famille : se pose sur SON réceptacle puis se brûle (rituel du miroir)
    Collar        // collier rouge (chambre des filles) : passé au loup étourdi, il redevient un petit chien (fin alternative)
}

/// <summary>
/// Fiche d'un objet. Se crée dans Unity : clic droit dans le dossier Project >
/// Create > Horreur > Item.
/// Pour un FAUX objet : crée une 2e fiche avec le même nom et la même icône,
/// et coche "Is Fake".
/// </summary>
[CreateAssetMenu(fileName = "NouvelItem", menuName = "Horreur/Item")]
public class ItemData : ScriptableObject
{
    [Header("Affichage")]
    public string displayName = "Objet";
    [TextArea] public string description;
    public Sprite icon;

    [Header("Comportement")]
    public ItemType type;
    [Tooltip("Prefab posé dans le monde (avec un PickupItem). Sert pour lâcher ou lancer l'objet.")]
    public GameObject worldPrefab;
    [Tooltip("Batterie : secondes ajoutées. Boost : multiplicateur de vitesse (ex. 1.6). " +
             "Ralentir : vitesse restante du monstre (ex. 0.4). Distraction : rayon du bruit.")]
    public float value = 1f;
    [Tooltip("Durée de l'effet en secondes (boost, ralentissement...)")]
    public float duration = 5f;
    [Tooltip("Ralentir : portée en mètres autour du joueur")]
    public float range = 10f;
    [Tooltip("Photo : membre de la famille représenté (doit aller sur le réceptacle du même membre)")]
    public FamilyMember member;

    [Header("Faux objet (piège)")]
    [Tooltip("Identique au vrai, mais quand on l'utilise c'est un piège.")]
    public bool isFake;
    [Tooltip("Le piège fait un gros bruit qui attire le monstre")]
    public float fakeNoiseRadius = 20f;
    [TextArea] public string fakeMessage = "...ce n'était pas ce que tu croyais.";
}
