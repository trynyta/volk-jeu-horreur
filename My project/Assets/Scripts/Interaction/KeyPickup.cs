using UnityEngine;

/// <summary>
/// Clé posée dans la maison. Ramassée avec E, elle va dans le trousseau (hors inventaire).
/// </summary>
public class KeyPickup : MonoBehaviour, IInteractable
{
    [Tooltip("Identifiant de la clé, identique au champ 'Key Id' de la zone qu'elle ouvre")]
    public string keyId = "Cle_";
    [Tooltip("Nom affiché au joueur")]
    public string displayName = "Clé";

    private void Start() => RandomUtil.Enlarge(transform);

    public string Prompt => $"[E] Ramasser : {displayName}";

    public void Interact(GameObject interactor)
    {
        if (!interactor.TryGetComponent(out KeyRing _)) return;
        foreach (var ring in FindObjectsByType<KeyRing>()) ring.Add(keyId, displayName);   // coop : les clés sont partagées
        HUD.Message($"{displayName} ramassée");
        SoundManager.Play(Sfx.KeyJingle, transform.position, 0.7f, 8f);
        Destroy(gameObject);
    }
}
