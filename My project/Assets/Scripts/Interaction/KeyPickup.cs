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

    public string Prompt => $"[E] Ramasser : {displayName}";

    private void Awake()
    {
        // Plusieurs modèles Blender possibles : on en garde un au hasard
        var variants = new System.Collections.Generic.List<Transform>();
        foreach (Transform c in transform) if (c.name.StartsWith("Modele_")) variants.Add(c);
        if (variants.Count <= 1) return;
        int keep = Random.Range(0, variants.Count);
        for (int i = 0; i < variants.Count; i++) variants[i].gameObject.SetActive(i == keep);
    }

    public void Interact(GameObject interactor)
    {
        if (!interactor.TryGetComponent(out KeyRing ring)) return;
        ring.Add(keyId);
        HUD.Message($"{displayName} ramassée");
        SoundManager.Play(Sfx.Pickup, transform.position, 0.7f, 8f);
        Destroy(gameObject);
    }
}
