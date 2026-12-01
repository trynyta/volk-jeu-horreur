using TMPro;
using UnityEngine;

/// <summary>
/// Interface à l'écran : texte d'interaction, messages, barres de batterie et d'endurance.
/// Les barres sont des Images dont le Pivot X est à 0 : on change leur largeur (scale X).
/// </summary>
public class HUD : MonoBehaviour
{
    public static HUD Instance { get; private set; }

    [Header("Textes")]
    [SerializeField] private TMP_Text promptText;
    [SerializeField] private TMP_Text messageText;
    [Tooltip("Objectif en cours (ex. Rituel : 2/5)")]
    [SerializeField] private TMP_Text objectiveText;

    [Header("Barres (Pivot X = 0)")]
    [SerializeField] private RectTransform batteryBar;
    [SerializeField] private RectTransform staminaBar;
    [Tooltip("Cache la barre d'endurance quand elle est pleine")]
    [SerializeField] private bool hideFullStamina = true;

    [Header("Joueur")]
    [SerializeField] private Flashlight flashlight;
    [SerializeField] private PlayerController player;

    private float messageTimer;

    private void Awake()
    {
        Instance = this;
        if (promptText != null) promptText.text = string.Empty;
        if (messageText != null) messageText.text = string.Empty;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void Update()
    {
        if (batteryBar != null && flashlight != null) SetBar(batteryBar, flashlight.Battery01);

        if (staminaBar != null && player != null)
        {
            SetBar(staminaBar, player.Stamina01);
            // on cache tout le groupe (rail + libellé), pas seulement le remplissage
            if (hideFullStamina)
            {
                var groupe = staminaBar.parent != null && staminaBar.parent != transform ? staminaBar.parent.gameObject : staminaBar.gameObject;
                bool visible = player.Stamina01 < 0.999f;
                if (groupe.activeSelf != visible) groupe.SetActive(visible);
                if (!staminaBar.gameObject.activeSelf) staminaBar.gameObject.SetActive(true);
            }
        }

        if (messageTimer > 0f)
        {
            messageTimer -= Time.deltaTime;
            if (messageTimer <= 0f && messageText != null) messageText.text = string.Empty;
        }
    }

    private static void SetBar(RectTransform bar, float value01)
    {
        Vector3 scale = bar.localScale;
        scale.x = Mathf.Clamp01(value01);
        bar.localScale = scale;
    }

    public static void Prompt(string text)
    {
        if (Instance == null || Instance.promptText == null) return;
        if (Instance.promptText.text != text) Instance.promptText.text = text;
    }

    public static void Objective(string text)
    {
        if (Instance == null || Instance.objectiveText == null) return;
        Instance.objectiveText.text = text;
    }

    public static void Message(string text, float duration = 2f)
    {
        if (Instance == null || Instance.messageText == null)
        {
            Debug.Log(text);
            return;
        }
        Instance.messageText.text = text;
        Instance.messageTimer = duration;
    }
}
