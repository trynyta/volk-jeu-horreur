using UnityEngine;

/// <summary>
/// Monstre vaincu (victoire) : le joueur s'approche et appuie sur E pour lui arracher la tête.
/// Ajouté par Monster.Defeat.
/// </summary>
public class HeadRipTarget : MonoBehaviour, IInteractable
{
    public string Prompt =>
        GameManager.Instance != null && GameManager.Instance.IsVictory && !GameManager.Instance.IsGameOver
            ? "[E] Arracher la tête"
            : string.Empty;

    public void Interact(GameObject interactor)
    {
        if (GameManager.Instance != null) GameManager.Instance.RipHead(GetComponent<Monster>());
    }
}
