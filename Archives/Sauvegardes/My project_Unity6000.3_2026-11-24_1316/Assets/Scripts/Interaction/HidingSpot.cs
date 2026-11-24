using UnityEngine;

/// <summary>
/// Cachette : armoire (debout dedans) ou lit (allongé dessous). E pour entrer / sortir.
/// Le devant de la cachette = son axe Z local (vers la pièce).
/// </summary>
public class HidingSpot : MonoBehaviour, IInteractable
{
    public enum Kind { Armoire, Lit }

    public Kind kind = Kind.Armoire;
    [Tooltip("Distance devant la cachette où le joueur ressort")]
    [SerializeField] private float exitDistance = 1.1f;

    private static PlayerHiding hiding;

    public bool IsBed => kind == Kind.Lit;

    // Armoire : debout au centre, regarde vers la pièce. Lit : allongé dessous, regarde vers le pied du lit.
    public Vector3 HidePosition => transform.position + Vector3.up * .02f;
    public Vector3 ExitPosition
    {
        get
        {
            Vector3 dir = IsBed ? -transform.forward : transform.forward;
            if (IsBed) return transform.position + transform.right * 1.1f + Vector3.up * .05f;
            return transform.position + dir * exitDistance + Vector3.up * .05f;
        }
    }
    public float LookYaw => (IsBed ? Quaternion.LookRotation(-transform.forward) : transform.rotation).eulerAngles.y;
    public float EyeHeight => IsBed ? .22f : 1.6f;
    public float LookPitch => IsBed ? 5f : 0f;

    public string Prompt
    {
        get
        {
            if (hiding == null) hiding = FindAnyObjectByType<PlayerHiding>();
            if (hiding == null) return string.Empty;
            if (hiding.Current == this) return "[E] Sortir";
            if (hiding.Current != null) return string.Empty;
            return IsBed ? "[E] Se cacher sous le lit" : "[E] Se cacher dans l'armoire";
        }
    }

    public void Interact(GameObject interactor)
    {
        if (!interactor.TryGetComponent(out PlayerHiding h)) return;
        hiding = h;
        if (h.Current == this) h.Exit();
        else if (h.Current == null) h.Hide(this);
    }
}
