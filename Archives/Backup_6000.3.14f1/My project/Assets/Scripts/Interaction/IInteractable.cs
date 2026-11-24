using UnityEngine;

/// <summary>
/// Tout ce avec quoi le joueur peut interagir avec E : objets, coffres, portes, interrupteurs...
/// Un Prompt vide = pas interactif pour l'instant.
/// </summary>
public interface IInteractable
{
    /// <summary>Texte affiché quand on regarde l'objet (ex. "[E] Ramasser : Pile").</summary>
    string Prompt { get; }

    void Interact(GameObject interactor);
}

/// <summary>
/// Interaction où il faut MAINTENIR E (ex. ouvrir un coffre).
/// Interact() est appelé quand la durée est atteinte.
/// </summary>
public interface IHoldInteractable : IInteractable
{
    /// <summary>Durée à maintenir en secondes. 0 = interaction normale.</summary>
    float HoldDuration { get; }

    void OnHoldStart(GameObject interactor);

    void OnHoldCancel(GameObject interactor);
}
