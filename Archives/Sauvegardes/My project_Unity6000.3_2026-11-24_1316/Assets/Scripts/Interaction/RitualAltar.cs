using System;
using UnityEngine;

/// <summary>
/// L'autel du rituel : on y dépose les objets rituels (type KillItem) un par un.
/// Chaque dépôt fait un gros bruit et rend le monstre plus enragé.
/// Un faux objet est détruit et fait encore plus de bruit.
/// Quand le compte est atteint, le monstre meurt : victoire.
/// </summary>
public class RitualAltar : MonoBehaviour, IInteractable
{
    [SerializeField] private int requiredItems = 5;
    [Tooltip("Bruit à chaque dépôt : le monstre vient voir")]
    [SerializeField] private float depositNoiseRadius = 25f;
    [Tooltip("Emplacements où les objets déposés apparaissent sur l'autel (optionnel)")]
    [SerializeField] private Transform[] itemSlots;
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip depositClip;
    [SerializeField] private AudioClip fakeClip;

    private Inventory playerInventory;
    private int deposited;

    public int Deposited => deposited;
    public int Required => requiredItems;
    public bool IsComplete => deposited >= requiredItems;

    /// <summary>(déposés, requis)</summary>
    public event Action<int, int> OnProgress;

    private void Awake()
    {
        playerInventory = FindAnyObjectByType<Inventory>();
    }

    private void Start()
    {
        UpdateObjective();
    }

    public string Prompt
    {
        get
        {
            if (IsComplete) return string.Empty;
            ItemData selected = playerInventory != null ? playerInventory.SelectedItem : null;
            if (selected != null && selected.type == ItemType.KillItem)
                return $"[E] Déposer : {selected.displayName}  ({deposited}/{requiredItems})";
            return $"Autel  ({deposited}/{requiredItems}) : sélectionne un objet rituel";
        }
    }

    public void Interact(GameObject interactor)
    {
        if (IsComplete) return;
        if (!interactor.TryGetComponent(out Inventory inventory)) return;

        ItemData item = inventory.SelectedItem;
        if (item == null || item.type != ItemType.KillItem)
        {
            HUD.Message("Il faut un objet rituel.");
            return;
        }

        inventory.RemoveAt(inventory.SelectedIndex);

        if (item.isFake)
        {
            if (audioSource != null && fakeClip != null) audioSource.PlayOneShot(fakeClip);
            else SoundManager.Play(Sfx.AltarFake, transform.position, 1f, 30f, 0f);
            NoiseSystem.MakeNoise(transform.position, Mathf.Max(depositNoiseRadius, item.fakeNoiseRadius) * 1.5f, gameObject);
            HUD.Message("L'objet tombe en poussière... c'était un faux. Il arrive.", 3.5f);
            return;
        }

        PlaceVisual(item, deposited);
        deposited++;

        if (audioSource != null && depositClip != null) audioSource.PlayOneShot(depositClip);
        else SoundManager.Play(Sfx.AltarDeposit, transform.position, 1f, 60f, 0f);
        NoiseSystem.MakeNoise(transform.position, depositNoiseRadius, gameObject);

        foreach (Monster monster in Monster.All) monster.SetRage(deposited);

        UpdateObjective();
        OnProgress?.Invoke(deposited, requiredItems);

        if (IsComplete)
        {
            if (GameManager.Instance != null) GameManager.Instance.Win();
        }
        else
        {
            HUD.Message($"Objet déposé ({deposited}/{requiredItems}). Le monstre devient plus agressif...", 3f);
        }
    }

    private void PlaceVisual(ItemData item, int index)
    {
        if (itemSlots == null || index >= itemSlots.Length || itemSlots[index] == null || item.worldPrefab == null) return;

        GameObject visual = Instantiate(item.worldPrefab, itemSlots[index].position, itemSlots[index].rotation);
        if (visual.TryGetComponent(out PickupItem pickup)) Destroy(pickup);
        if (visual.TryGetComponent(out Rigidbody rb)) rb.isKinematic = true;
    }

    private void UpdateObjective()
    {
        HUD.Objective(IsComplete ? string.Empty : $"Rituel : {deposited}/{requiredItems}");
    }
}
