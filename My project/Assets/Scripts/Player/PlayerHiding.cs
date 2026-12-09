using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Le joueur se cache dans une armoire ou sous un lit (consignes section 8) :
/// - caché = le monstre ne le voit plus ;
/// - caché plus de 1 minute d'affilée → le monstre le trouve et l'attrape ;
/// - en sortant, le chrono repart à zéro, avec 10 s avant de pouvoir se recacher.
/// </summary>
public class PlayerHiding : MonoBehaviour
{
    /// <summary>Le joueur de ce PC est caché.</summary>
    public static bool IsHidden => Local != null && Local.current != null;
    /// <summary>Cachette du joueur de ce PC.</summary>
    public static PlayerHiding Local { get; private set; }
    /// <summary>Tous les joueurs (en coop : le mien et le double de l'autre).</summary>
    public static readonly System.Collections.Generic.List<PlayerHiding> All = new System.Collections.Generic.List<PlayerHiding>();

    [SerializeField] private float maxHideTime = 60f;
    [SerializeField] private float rehideCooldown = 10f;
    [Tooltip("Avertissement (battements de cœur) avant d'être trouvé")]
    [SerializeField] private float warningBefore = 15f;
    [Tooltip("Bruit d'une armoire qu'on ouvre (moyen)")]
    [SerializeField] private float openNoiseRadius = 8f;

    [Header("Vue depuis la cachette (caches noirs du HUD)")]
    [SerializeField] private GameObject wardrobeOverlay;
    [SerializeField] private GameObject bedOverlay;

    private PlayerController controller;
    private CharacterController cc;
    private Transform cam;
    private HidingSpot current;
    private float hiddenTime;
    private float cooldown;
    private bool warned;
    private bool hunterSent;
    private Vector3 savedCamLocal;
    private int hideFrame;

    public HidingSpot Current => current;
    public float HiddenTime => hiddenTime;
    public float Cooldown => cooldown;
    public float MaxHideTime => maxHideTime;
    /// <summary>Valeur réglée dans l'Inspector (1 min), avant l'humeur du monstre.</summary>
    public float DefaultMaxHideTime { get; private set; }

    /// <summary>Humeur « Rôdeur » : le monstre trouve plus vite les cachettes. 0 = valeur par défaut.</summary>
    public void SetMaxHideTime(float seconds) => maxHideTime = seconds > 0f ? seconds : DefaultMaxHideTime;

    private void Awake()
    {
        DefaultMaxHideTime = maxHideTime;
        controller = GetComponent<PlayerController>();
        cc = GetComponent<CharacterController>();
        var c = GetComponentInChildren<Camera>(true);   // sa propre caméra (le double de l'autre joueur a la sienne)
        cam = c != null ? c.transform : null;
        if (!PlayerController.SpawningProxy) Local = this;   // Awake du PlayerController pas forcément passé
        All.Add(this);
        SetOverlays(null);
    }

    private void OnDestroy()
    {
        All.Remove(this);
        if (Local == this) Local = null;
    }

    public bool CanHide => current == null && cooldown <= 0f;

    /// <summary>Vérifié par le joueur qui agit, avant l'envoi en coop : cooldown et cachette déjà prise.</summary>
    public bool CheckCanEnter(HidingSpot spot)
    {
        if (current != null) return true;   // sortir
        if (cooldown > 0f) { HUD.Message($"Trop tôt pour te recacher ({Mathf.CeilToInt(cooldown)} s)."); return false; }
        if (OccupiedByOther(spot)) { HUD.Message("Quelqu'un est déjà caché ici."); return false; }
        return true;
    }

    public bool OccupiedByOther(HidingSpot spot)
    {
        foreach (var h in All) if (h != this && h.current == spot) return true;
        return false;
    }

    public void Hide(HidingSpot spot)
    {
        if (current != null || OccupiedByOther(spot)) return;
        current = spot;
        hiddenTime = 0f;
        hideFrame = Time.frameCount;
        warned = hunterSent = false;

        cc.enabled = false;
        controller.CanMove = false;
        controller.SetNetState(MoveState.Idle, false);   // sinon il reste « en course » et le bruit de sortie lance une poursuite
        transform.SetPositionAndRotation(spot.HidePosition, Quaternion.Euler(0, spot.LookYaw, 0));
        if (cam != null)
        {
            savedCamLocal = cam.localPosition;
            cam.localPosition = new Vector3(0, spot.EyeHeight, 0);
            cam.localRotation = Quaternion.Euler(spot.LookPitch, 0, 0);
        }
        SetOverlays(spot);
        SoundManager.Play(Sfx.ChestCreak, spot.transform.position + Vector3.up, .6f, 10f);
        NoiseSystem.MakeNoise(spot.transform.position, spot.IsBed ? openNoiseRadius * .5f : openNoiseRadius, gameObject);

        // S'il te poursuivait de près, il t'a entendu courir vers cette cachette : il saura où te trouver
        var chaser = MonsterDirector.Instance != null ? MonsterDirector.Instance.Current : null;
        if (chaser != null && chaser.isActiveAndEnabled) chaser.NotifyPlayerHid(spot.transform.position, controller);
    }

    public void Exit()
    {
        if (current == null) return;
        var spot = current;
        current = null;
        cooldown = rehideCooldown;
        hiddenTime = 0f;

        transform.SetPositionAndRotation(spot.ExitPosition, Quaternion.Euler(0, spot.LookYaw, 0));
        if (cam != null) { cam.localPosition = savedCamLocal; cam.localRotation = Quaternion.identity; }
        cc.enabled = true;
        controller.CanMove = true;
        SetOverlays(null);
        SoundManager.Play(Sfx.ChestCreak, spot.transform.position + Vector3.up, .6f, 10f);
        NoiseSystem.MakeNoise(spot.transform.position, spot.IsBed ? openNoiseRadius * .5f : openNoiseRadius, gameObject);
    }

    private void Update()
    {
        if (cooldown > 0f && current == null) cooldown -= Time.deltaTime;
        if (current == null) return;

        // E = sortir (on ne vise plus rien depuis l'intérieur de la cachette)
        Keyboard kb = Keyboard.current;
        bool canAct = (GameManager.Instance == null || !GameManager.Instance.IsGameOver)
                      && (Cursor.lockState == CursorLockMode.Locked || GameInput.TestMode);
        if (!controller.IsProxy)
        {
            if (canAct && kb != null && kb.eKey.wasPressedThisFrame && Time.frameCount > hideFrame)
            {
                NetGame.Act(new NetAction { type = NetAction.Exit });
                return;
            }
            HUD.Prompt("[E] Sortir de la cachette");
        }

        hiddenTime += Time.deltaTime;
        var monster = MonsterDirector.Instance != null ? MonsterDirector.Instance.Current : null;
        bool monsterHere = monster != null && monster.isActiveAndEnabled && !monster.IsDead;

        if (monsterHere && !warned && !controller.IsProxy && hiddenTime >= maxHideTime - warningBefore)
        {
            warned = true;
            HUD.Message("Tu entends quelque chose approcher...", 3f);
            SoundManager.Play2D(Sfx.Heartbeat, .8f);
        }
        // Étourdi en route (mine, piège) : il a perdu la cachette, il y retourne dès qu'il se relève
        if (hunterSent && monsterHere && !monster.IsHuntingHidden && !monster.IsStunned) hunterSent = false;
        if (monsterHere && !hunterSent && hiddenTime >= maxHideTime)
        {
            hunterSent = true;
            monster.HuntHidden(current.transform.position, controller);
        }
    }

    private void SetOverlays(HidingSpot spot)
    {
        if (wardrobeOverlay != null) wardrobeOverlay.SetActive(spot != null && !spot.IsBed);
        if (bedOverlay != null) bedOverlay.SetActive(spot != null && spot.IsBed);
    }
}
