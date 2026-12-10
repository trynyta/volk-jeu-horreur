using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Inventaire limité (2 cases, consignes section 4). La lampe torche et les clés n'y sont pas
/// (lampe = Flashlight, clés = KeyRing). Touches 1-2 ou molette : choisir la case. G : lâcher.
/// </summary>
public class Inventory : MonoBehaviour
{
    [SerializeField, Range(1, 9)] private int slotCount = 2;
    [Tooltip("Point devant la caméra où apparaît l'objet lâché")]
    [SerializeField] private Transform dropPoint;
    [SerializeField] private float dropForce = 2f;

    private ItemData[] slots;

    public int SlotCount => slotCount;
    public int SelectedIndex { get; private set; }
    public ItemData SelectedItem => GetItem(SelectedIndex);

    /// <summary>Appelé quand le contenu ou la case sélectionnée change (pour l'UI).</summary>
    public event Action OnChanged;

    private void Awake()
    {
        EnsureSlots();
    }

    private void EnsureSlots()
    {
        if (slots == null || slots.Length != slotCount) slots = new ItemData[slotCount];
    }

    private void Update()
    {
        if (!GameInput.Allowed) return;

        Keyboard kb = Keyboard.current;
        if (kb != null)
        {
            for (int i = 0; i < slotCount; i++)
            {
                if (kb[Key.Digit1 + i].wasPressedThisFrame) Select(i);
            }
            if (kb.gKey.wasPressedThisFrame && SelectedItem != null)
            {
                Transform point = dropPoint != null ? dropPoint : transform;
                NetGame.Act(new NetAction { type = NetAction.Drop, a = point.position, q = point.rotation });
            }
        }

        Mouse mouse = Mouse.current;
        if (mouse != null)
        {
            float scroll = mouse.scroll.ReadValue().y;
            if (scroll > 0f) Select(SelectedIndex - 1);
            else if (scroll < 0f) Select(SelectedIndex + 1);
        }
    }

    public ItemData GetItem(int index)
    {
        EnsureSlots();
        return index >= 0 && index < slots.Length ? slots[index] : null;
    }

    public bool IsFull
    {
        get
        {
            EnsureSlots();
            foreach (ItemData item in slots)
                if (item == null) return false;
            return true;
        }
    }

    /// <summary>Ajoute l'objet (d'abord dans la case sélectionnée si elle est vide). Renvoie false si plein.</summary>
    public bool TryAdd(ItemData item)
    {
        EnsureSlots();
        if (item == null) return false;

        int target = slots[SelectedIndex] == null ? SelectedIndex : Array.IndexOf(slots, null);
        if (target < 0) return false;

        slots[target] = item;
        OnChanged?.Invoke();
        return true;
    }

    /// <summary>Index de la première case qui contient un objet de ce type (-1 si aucune).</summary>
    public int IndexOf(ItemType type)
    {
        EnsureSlots();
        for (int i = 0; i < slots.Length; i++)
            if (slots[i] != null && !slots[i].isFake && slots[i].type == type) return i;
        return -1;
    }

    /// <summary>Remplace le contenu d'une case (ex. bougie → bougie allumée).</summary>
    public void SetAt(int index, ItemData item)
    {
        EnsureSlots();
        if (index < 0 || index >= slots.Length) return;
        slots[index] = item;
        OnChanged?.Invoke();
    }

    public void RemoveAt(int index)
    {
        EnsureSlots();
        if (index < 0 || index >= slots.Length || slots[index] == null) return;
        slots[index] = null;
        OnChanged?.Invoke();
    }

    /// <summary>Coop : case choisie par l'autre joueur au moment de son action (sans son ni UI).</summary>
    public void SetSelectedSilent(int index) => SelectedIndex = Mathf.Clamp(index, 0, slotCount - 1);

    public void Select(int index)
    {
        int newIndex = ((index % slotCount) + slotCount) % slotCount;
        if (newIndex != SelectedIndex) SoundManager.Play2D(Sfx.UiHover, 0.25f);
        SelectedIndex = newIndex;
        OnChanged?.Invoke();
    }

    /// <summary>Bruit de l'objet lâché ou ramassé selon sa matière (avant : cuir pour tout, même une mine en métal).</summary>
    public static Sfx DropSound(ItemType t)
    {
        switch (t)
        {
            case ItemType.WolfTrap: case ItemType.Mine: case ItemType.Cross: return Sfx.MetalClank;
            case ItemType.SpeedBoost: return Sfx.GlassPlace;
            case ItemType.Photo: return Sfx.PaperPlace;
            default: return Sfx.Drop;
        }
    }

    public void Drop(int index)
    {
        Transform point = dropPoint != null ? dropPoint : transform;
        Drop(index, point.position, point.rotation);
    }

    /// <summary>Lâche l'objet depuis ce point (en coop : le point vu par celui qui lâche, identique sur les deux PC).</summary>
    public void Drop(int index, Vector3 position, Quaternion rotation)
    {
        ItemData item = GetItem(index);
        if (item == null) return;

        if (item.type == ItemType.LitCandle)
        {
            // Bougie allumée lâchée : elle s'éteint en tombant et elle est perdue (une autre apparaît ailleurs)
            HUD.Message("La bougie tombe et s'éteint.", 3f);
            if (SpawnManager.Instance != null) SpawnManager.Instance.OnCandleUsed();
        }
        else if (item.type == ItemType.Photo && item.worldPrefab == null)
        {
            // Photo de famille : on la repose au sol, elle ne doit jamais disparaître (sinon rituel impossible)
            Vector3 pos = position;
            if (Physics.Raycast(position, Vector3.down, out RaycastHit hit, 3f, ~0, QueryTriggerInteraction.Ignore))
                pos = hit.point + Vector3.up * .01f;
            FamilyPhoto.CreatePickup(item.member, pos, Quaternion.Euler(0f, rotation.eulerAngles.y, 0f));
            SoundManager.Play(Sfx.PaperPlace, pos, 0.4f, 6f);
        }
        else if (item.worldPrefab != null)
        {
            GameObject dropped = Instantiate(item.worldPrefab, position, rotation);

            if (dropped.TryGetComponent(out PickupItem pickup)) pickup.Data = item;
            if (dropped.TryGetComponent(out Rigidbody rb)) rb.AddForce(rotation * Vector3.forward * dropForce, ForceMode.VelocityChange);
            SoundManager.Play(DropSound(item.type), position, 0.6f, 10f);
        }
        else
        {
            Debug.LogWarning($"L'item {item.name} n'a pas de World Prefab : il disparaît quand on le lâche.", item);
        }

        RemoveAt(index);
    }
}
