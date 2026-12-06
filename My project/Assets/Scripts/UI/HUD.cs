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
        if (messageTimer > 0f)
        {
            messageTimer -= Time.deltaTime;
            if (messageTimer <= 0f && messageText != null) messageText.text = string.Empty;
        }
    }


    public static void Prompt(string text)
    {
        if (Net.ApplyingRemote) return;   // coop : action de l'autre joueur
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
        if (Net.ApplyingRemote) return;   // coop : message destiné à l'autre joueur
        if (Instance == null || Instance.messageText == null)
        {
            Debug.Log(text);
            return;
        }
        Instance.messageText.text = text;
        Instance.messageTimer = duration;
    }
}
