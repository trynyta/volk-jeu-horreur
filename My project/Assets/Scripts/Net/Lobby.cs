using UnityEngine;

/// <summary>
/// Choix du salon (menu) gardés jusqu'à la partie : personnage de chaque joueur, prêt, map.
/// Le personnage choisi est retenu sur l'ordinateur d'une partie à l'autre.
/// </summary>
public static class Lobby
{
    const string CharKey = "volk.personnage";

    /// <summary>Mon personnage (index dans CharacterAnim.Characters).</summary>
    public static int MyCharacter
    {
        get => Mathf.Clamp(PlayerPrefs.GetInt(CharKey, 0), 0, CharacterAnim.Characters.Length - 1);
        set { PlayerPrefs.SetInt(CharKey, value); PlayerPrefs.Save(); }
    }

    /// <summary>Personnage de l'autre joueur (reçu par le réseau).</summary>
    public static int PartnerCharacter = 1;
    public static bool MyReady, PartnerReady;

    /// <summary>Maps du sélecteur : seule la maison existe, les autres sont annoncées (verrouillées).</summary>
    public static readonly (string name, string scene)[] Maps =
    {
        ("La maison", "Maison"), ("La forêt", null), ("L'église", null), ("Le moulin", null),
    };
}
