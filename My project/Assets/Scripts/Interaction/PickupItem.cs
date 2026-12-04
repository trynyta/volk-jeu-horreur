using UnityEngine;

/// <summary>
/// Objet posé dans la maison, que le joueur ramasse avec E.
/// </summary>
public class PickupItem : MonoBehaviour, IInteractable
{
    [SerializeField] private ItemData data;

    public ItemData Data
    {
        get => data;
        set => data = value;
    }

    private void Start() => RandomUtil.Enlarge(transform);

    public string Prompt => data != null ? $"[E] Ramasser : {data.displayName}" : string.Empty;

    public void Interact(GameObject interactor)
    {
        if (data == null) return;
        if (!interactor.TryGetComponent(out Inventory inventory)) return;

        if (inventory.TryAdd(data))
        {
            HUD.Message($"{data.displayName} ramassé");
            SoundManager.Play(Sfx.Pickup, transform.position, 0.7f, 8f);
            Destroy(gameObject);
        }
        else
        {
            HUD.Message("Inventaire plein : lâche un objet avec G");
        }
    }
}
