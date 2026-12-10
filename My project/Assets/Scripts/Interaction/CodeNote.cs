using UnityEngine;

/// <summary>
/// Papier avec un code à 4 chiffres (porte ou coffre). On le lit avec E ; il reste sur place.
/// </summary>
public class CodeNote : MonoBehaviour, IInteractable
{
    [Tooltip("Ce que le code ouvre (affiché au joueur)")]
    public string target = "?";
    public string code = "0000";
    [SerializeField] private float displayDuration = 6f;

    public string Prompt => "[E] Lire le papier";

    public void Interact(GameObject interactor)
    {
        HUD.Message($"Griffonné à la hâte : « {target} : {code} »", displayDuration);
        SoundManager.Play(Sfx.PaperPlace, transform.position, .3f, 4f, .1f);
    }
}
