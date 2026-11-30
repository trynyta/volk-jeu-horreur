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

    private void Start()
    {
        // Écrit sur le papier avec la police « sang qui coule » (consigne 25/11/2026)
        var w = WorldWriting.Create(code, transform.position + Vector3.up * .02f,
                                    transform.rotation * Quaternion.Euler(90f, 0f, 0f), .09f, transform);
        w.color = new Color(.5f, .02f, .02f);
        w.Refresh();
    }

    public void Interact(GameObject interactor)
    {
        HUD.Message($"Griffonné à la hâte : « {target} : {code} »", displayDuration);
        SoundManager.Play(Sfx.Pickup, transform.position, .3f, 4f, .2f);
    }
}
