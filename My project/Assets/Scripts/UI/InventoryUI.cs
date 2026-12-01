using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Affiche les cases de l'inventaire en bas de l'écran.
/// Chaque case = une Image "cadre" avec une Image "icône" en enfant.
/// </summary>
public class InventoryUI : MonoBehaviour
{
    [SerializeField] private Inventory inventory;
    [SerializeField] private Image[] slotFrames;
    [SerializeField] private Image[] slotIcons;
    [Tooltip("Nom de l'objet dans la case, affiché si l'objet n'a pas d'icône (optionnel)")]
    [SerializeField] private TMP_Text[] slotLabels;
    [SerializeField] private TMP_Text selectedNameText;

    // aplats translucides : la scène est très sombre, une case opaque blanche masquait le jeu et rendait le nom illisible
    // (projet en espace linéaire : un alpha de 8 % s'affiche déjà en gris moyen, d'où ces valeurs faibles)
    [SerializeField] private Color normalColor = new Color(1f, 1f, 1f, 0.025f);
    [SerializeField] private Color selectedColor = new Color(1f, 0.9f, 0.6f, 0.1f);

    private void Start()
    {
        if (inventory == null)
        {
            Debug.LogError("InventoryUI : aucun Inventory assigné.", this);
            enabled = false;
            return;
        }
        inventory.OnChanged += Refresh;
        Refresh();
    }

    private void OnDestroy()
    {
        if (inventory != null) inventory.OnChanged -= Refresh;
    }

    private void Refresh()
    {
        for (int i = 0; i < slotFrames.Length; i++)
        {
            bool exists = i < inventory.SlotCount;
            slotFrames[i].gameObject.SetActive(exists);
            if (!exists) continue;

            slotFrames[i].color = i == inventory.SelectedIndex ? selectedColor : normalColor;

            ItemData item = inventory.GetItem(i);
            bool hasIcon = item != null && item.icon != null;
            if (slotIcons != null && i < slotIcons.Length && slotIcons[i] != null)
            {
                slotIcons[i].sprite = hasIcon ? item.icon : null;
                slotIcons[i].enabled = hasIcon;
            }
            if (slotLabels != null && i < slotLabels.Length && slotLabels[i] != null)
                slotLabels[i].text = item != null && !hasIcon ? item.displayName : string.Empty;
        }

        if (selectedNameText != null)
        {
            ItemData selected = inventory.SelectedItem;
            selectedNameText.text = selected != null ? selected.displayName : string.Empty;
        }
    }
}
