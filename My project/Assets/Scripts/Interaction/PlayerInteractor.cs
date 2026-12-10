using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Regarde ce qui est au centre de l'écran et permet d'interagir avec E
/// (appui simple, ou maintenu pour les coffres).
/// </summary>
public class PlayerInteractor : MonoBehaviour
{
    [SerializeField] private Transform cameraTransform;
    [SerializeField] private float reach = 2.5f;
    [SerializeField] private LayerMask interactionMask = ~0;

    private PlayerController player;
    private IInteractable current;
    private IHoldInteractable holding;
    private float holdTimer;

    /// <summary>Vrai quand le joueur vise un objet interactif (pour le point de visée).</summary>
    public bool HasTarget => current != null;
    /// <summary>Objet visé (lu par le test automatique).</summary>
    public IInteractable Target => current;

    private void Awake()
    {
        if (cameraTransform == null && Camera.main != null) cameraTransform = Camera.main.transform;
        player = GetComponent<PlayerController>();
    }

    private void Update()
    {
        // Caché : c'est PlayerHiding qui gère E (sortir)
        if (PlayerHiding.IsHidden)
        {
            current = null;
            if (holding != null) CancelHold();
            return;
        }

        current = FindTargetOrRevive();

        Keyboard kb = Keyboard.current;
        bool canAct = kb != null
                      && GameInput.Allowed
                      && (player == null || player.CanMove);
        bool held = canAct && kb.eKey.isPressed;
        bool pressed = canAct && kb.eKey.wasPressedThisFrame;

        // On lâche E ou on regarde ailleurs : l'action maintenue est annulée.
        if (holding != null && (!held || !ReferenceEquals(holding, current))) CancelHold();

        if (current is IHoldInteractable hold && hold.HoldDuration > 0f)
        {
            if (!held)
            {
                HUD.Prompt(hold.Prompt);
                return;
            }

            if (holding == null)
            {
                holding = hold;
                holdTimer = 0f;
                NetGame.Hold(hold, gameObject, true);
            }

            holdTimer += Time.deltaTime;
            int percent = Mathf.RoundToInt(Mathf.Clamp01(holdTimer / hold.HoldDuration) * 100f);
            HUD.Prompt($"{hold.Prompt}  ({percent} %)");

            if (holdTimer >= hold.HoldDuration)
            {
                holding = null;
                holdTimer = 0f;
                NetGame.Interact(hold, gameObject);
            }
            return;
        }

        HUD.Prompt(current != null ? current.Prompt : string.Empty);
        if (pressed && current != null) NetGame.Interact(current, gameObject);
    }

    private IInteractable FindTarget()
    {
        if (cameraTransform == null) return null;
        IInteractable target = null;
        if (Physics.Raycast(cameraTransform.position, cameraTransform.forward, out RaycastHit hit,
                            reach, interactionMask, QueryTriggerInteraction.Collide))
        {
            target = hit.collider.GetComponentInParent<IInteractable>();
            if (target != null && string.IsNullOrEmpty(target.Prompt)) target = null;
        }
        // Objet rangé dans un meuble ouvert : le rebord (coffre de voiture, tiroir) le cache souvent à hauteur d'yeux
        if (target == null || target is Openable)
        {
            var inside = StoredItemInView();
            if (inside != null) return inside;
        }
        return target;
    }

    [Tooltip("Angle max (degrés) pour prendre un objet rangé dans un meuble ouvert sans le viser exactement")]
    [SerializeField] private float storedItemAngle = 10f;

    private IInteractable StoredItemInView()
    {
        foreach (var o in Openable.All)
        {
            if (o == null || !o.IsOpen) continue;
            foreach (var item in o.StoredItems)
            {
                if (item == null || !item.activeInHierarchy) continue;
                Vector3 to = item.transform.position - cameraTransform.position;
                if (to.magnitude > reach || Vector3.Angle(cameraTransform.forward, to) > storedItemAngle) continue;
                var it = item.GetComponentInChildren<IInteractable>();
                if (it != null && !string.IsNullOrEmpty(it.Prompt)) return it;
            }
        }
        return null;
    }

    /// <summary>Ce que le joueur vise (ou null).</summary>
    public IInteractable Current => current;

    /// <summary>Visée, sinon coéquipier à terre tout près (son corps est couché : on ne le vise pas toujours).</summary>
    private IInteractable FindTargetOrRevive()
    {
        var t = FindTarget();
        if (t != null) return t;
        var r = ReviveTarget.Current;
        return r != null && r.Prompt.Length > 0 && (r.transform.position - transform.position).sqrMagnitude < ReviveTarget.Reach * ReviveTarget.Reach ? r : null;
    }

    private void CancelHold()
    {
        if (holding is UnityEngine.Object obj && obj != null) NetGame.Hold(holding, gameObject, false);
        holding = null;
        holdTimer = 0f;
    }
}
