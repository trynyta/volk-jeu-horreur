using UnityEngine;

/// <summary>
/// Corps animé d'un personnage jouable (Fille, Homme) : coéquipier en coop, salon du menu.
/// Le contrôleur (Assets/Personnages/Personnage.controller, créé par PersonnagesImport) est commun aux deux
/// personnages grâce au Humanoid. Ce composant traduit l'état du joueur en paramètres d'animation.
/// </summary>
public class CharacterAnim : MonoBehaviour
{
    public const string PSpeed = "Speed", PCrouch = "Crouch", PDowned = "Downed", PLying = "Lying", PKneel = "Kneel", PLobby = "Lobby", PHold = "Hold";
    public const string TInteract = "Interact", TPickUp = "PickUp", TOpenChest = "OpenChest", TDrink = "Drink", TThrow = "Throw", THit = "Hit", TYes = "Yes", TJump = "Jump";
    public static readonly string[] OneShots = { TInteract, TPickUp, TOpenChest, TDrink, TThrow, THit, TYes, TJump };

    /// <summary>Ce que tiennent les mains (couche « Bras »).</summary>
    public enum Hold { Rien = 0, Lampe = 1, Objet = 2, Bougie = 3 }

    public Animator animator;

    [Tooltip("Lissage de la vitesse mesurée (les positions réseau arrivent par à-coups)")]
    [SerializeField] private float speedSmoothing = 8f;

    Vector3 lastPos;
    float speed;
    bool hasLast;

    /// <summary>Calcule la vitesse depuis le déplacement du personnage (coéquipier piloté par le réseau).</summary>
    public bool AutoSpeed = true;
    [Tooltip("À terre en rampant : le clip (nage couchée) enfonce le corps, on le remonte au ras du sol")]
    public float crawlLift = .3f;
    private float lift;

    void Awake()
    {
        if (animator == null) animator = GetComponentInChildren<Animator>();
    }

    void LateUpdate()
    {
        if (animator == null) return;
        // couche des bras : pleine seulement quand les mains tiennent quelque chose (son état « Libres » n'a pas
        // d'animation : à poids plein, les bras partiraient en croix)
        if (animator.layerCount > 1)
        {
            bool hold = animator.GetInteger(PHold) != 0 && !animator.GetBool(PDowned) && !animator.GetBool(PLying);
            animator.SetLayerWeight(1, Mathf.MoveTowards(animator.GetLayerWeight(1), hold ? 1f : 0f, 4f * Time.deltaTime));
        }
        float want = animator.GetCurrentAnimatorStateInfo(0).IsName("Ramper") ? crawlLift : 0f;
        if (!Mathf.Approximately(lift, want))
        {
            float next = Mathf.MoveTowards(lift, want, 1.5f * Time.deltaTime);
            transform.localPosition += Vector3.up * (next - lift);
            lift = next;
        }
        if (!AutoSpeed) return;
        Vector3 p = transform.position;
        if (hasLast && Time.deltaTime > 0f)
        {
            Vector3 d = p - lastPos; d.y = 0f;
            float s = d.magnitude / Time.deltaTime;
            if (s > 12f) s = 0f;   // téléportation (cachette, réapparition) : pas une course
            speed = Mathf.Lerp(speed, s, 1f - Mathf.Exp(-speedSmoothing * Time.deltaTime));
            animator.SetFloat(PSpeed, speed < .15f ? 0f : speed);
        }
        lastPos = p; hasLast = true;
    }

    public void SetCrouch(bool on) => SetBool(PCrouch, on);
    public void SetKneel(bool on) => SetBool(PKneel, on);
    public void SetLobby(bool on) => SetBool(PLobby, on);

    /// <summary>À terre (coop) ou mort : tombe et reste au sol ; false = se relève.</summary>
    public void SetDowned(bool on) { SetBool(PDowned, on); UpdateArmsWeight(); }

    /// <summary>Allongé sous un lit (cachette).</summary>
    public void SetLying(bool on) { SetBool(PLying, on); UpdateArmsWeight(); }

    public void SetHold(Hold h) { if (animator != null) animator.SetInteger(PHold, (int)h); }

    public void Play(string trigger) { if (animator != null) animator.SetTrigger(trigger); }

    void SetBool(string p, bool v) { if (animator != null && animator.GetBool(p) != v) animator.SetBool(p, v); }

    /// <summary>Au sol ou à genoux, les bras suivent le corps (pas de lampe tendue à l'horizontale).</summary>
    void UpdateArmsWeight()
    {
        // au sol ou allongé : bras coupés tout de suite (LateUpdate gère le reste en fondu)
        if (animator != null && animator.layerCount > 1 && (animator.GetBool(PDowned) || animator.GetBool(PLying))) animator.SetLayerWeight(1, 0f);
    }

    // ------------------------------------------------------------------ Catalogue

    /// <summary>Personnages jouables, dans l'ordre du sélecteur du salon.</summary>
    public static readonly string[] Characters = { "Fille", "Homme" };

    /// <summary>Crée le personnage n° index (Resources/Personnages/Nom), ou null s'il n'est pas importé.</summary>
    public static CharacterAnim Spawn(int index, Transform parent)
    {
        var prefab = Resources.Load<GameObject>("Personnages/" + Characters[Mathf.Clamp(index, 0, Characters.Length - 1)]);
        if (prefab == null) return null;
        var go = Instantiate(prefab, parent, false);
        // lumière et reflets lus à hauteur de poitrine : couché, le centre du corps passait sous le sol (personnage tout noir)
        var anchor = new GameObject("SondeLumiere").transform;
        anchor.SetParent(parent, false);
        anchor.localPosition = Vector3.up * 1.1f;
        foreach (var r in go.GetComponentsInChildren<Renderer>(true)) r.probeAnchor = anchor;
        return go.GetComponent<CharacterAnim>();
    }
}
