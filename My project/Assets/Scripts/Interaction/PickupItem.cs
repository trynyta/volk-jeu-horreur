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

    [Tooltip("Sous cette hauteur, l'objet est passé à travers le sol : il revient à son point de départ")]
    [SerializeField] private float fallLimit = -30f;
    private Vector3 startPos;
    private Rigidbody body;

    private void Start()
    {
        RandomUtil.Enlarge(transform);
        startPos = transform.position;
        // objets fins (piège, mine) lâchés : collision continue pour ne pas traverser un sol mince
        if (TryGetComponent(out body) && !body.isKinematic) body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
    }

    private void FixedUpdate()
    {
        if (body == null || body.isKinematic || transform.position.y > fallLimit) return;
        body.linearVelocity = Vector3.zero; body.angularVelocity = Vector3.zero;
        body.position = startPos + Vector3.up * .3f;
    }

    public string Prompt => data != null ? $"[E] Ramasser : {data.displayName}" : string.Empty;

    public void Interact(GameObject interactor)
    {
        if (data == null) return;
        if (!interactor.TryGetComponent(out Inventory inventory)) return;

        if (inventory.TryAdd(data))
        {
            HUD.Message($"{data.displayName} ramassé");
            var sfx = Inventory.DropSound(data.type);
            SoundManager.Play(sfx == Sfx.Drop ? Sfx.Pickup : sfx, transform.position, sfx == Sfx.Drop ? 0.7f : 0.45f, 8f);
            Destroy(gameObject);
        }
        else
        {
            HUD.Message("Inventaire plein : lâche un objet avec G");
        }
    }
}
