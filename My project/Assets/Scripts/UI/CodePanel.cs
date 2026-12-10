using System;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Pavé à code (porte à code 4 chiffres). Chiffres du clavier ou du pavé numérique,
/// Retour arrière = effacer, Entrée = valider, Échap = quitter.
/// Le joueur ne bouge pas tant que le pavé est ouvert.
/// </summary>
public class CodePanel : MonoBehaviour
{
    public static CodePanel Instance { get; private set; }
    public static bool IsOpen => Instance != null && Instance.code != null;
    /// <summary>Image où le pavé s'est fermé : l'Échap de cette image ne doit pas ouvrir la pause.</summary>
    public static int ClosedFrame = -1;

    [SerializeField] private GameObject panelRoot;
    [SerializeField] private TMP_Text codeText;
    [SerializeField] private TMP_Text infoText;

    private static readonly Key[] Digits =
        { Key.Digit0, Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6, Key.Digit7, Key.Digit8, Key.Digit9 };
    private static readonly Key[] Numpad =
        { Key.Numpad0, Key.Numpad1, Key.Numpad2, Key.Numpad3, Key.Numpad4, Key.Numpad5, Key.Numpad6, Key.Numpad7, Key.Numpad8, Key.Numpad9 };

    private string title;
    private string code;
    private Action<bool> callback;
    private PlayerController player;
    private string entry = string.Empty;
    private int openedFrame;

    private void Awake()
    {
        Instance = this;
        if (panelRoot != null) panelRoot.SetActive(false);
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    /// <summary>Ouvre le pavé pour un verrou (porte ou coffre) : titre affiché + code attendu.</summary>
    public void Show(string lockTitle, string expectedCode, Action<bool> onDone, PlayerController p)
    {
        if (string.IsNullOrEmpty(expectedCode)) { Debug.LogWarning("CodePanel : code vide pour " + lockTitle); return; }
        if (Net.ApplyingRemote) return;   // coop : c'est l'autre joueur qui tape le code
        title = lockTitle;
        code = expectedCode;
        callback = onDone;
        player = p;
        entry = string.Empty;
        openedFrame = Time.frameCount;
        if (player != null) player.CanMove = false;
        PlayerController.LockCursor(false);
        if (panelRoot != null) panelRoot.SetActive(true);
        SetInfo(string.Empty);
        Refresh();
    }

    private void Update()
    {
        if (code == null || Time.frameCount == openedFrame) return;
        Keyboard kb = Keyboard.current;
        if (kb == null) return;

        int len = code.Length;
        for (int d = 0; d < 10; d++)
        {
            if ((kb[Digits[d]].wasPressedThisFrame || kb[Numpad[d]].wasPressedThisFrame) && entry.Length < len)
            {
                entry += d;
                SoundManager.Play2D(Sfx.UiClick, .4f, 1.1f);
                Refresh();
            }
        }

        if (kb.backspaceKey.wasPressedThisFrame && entry.Length > 0)
        {
            entry = entry.Substring(0, entry.Length - 1);
            Refresh();
        }

        if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)
        {
            if (entry == code) Close(true);
            else
            {
                SetInfo("Code faux");
                SoundManager.Play2D(Sfx.UiClick, .7f, .6f);
                entry = string.Empty;
                Refresh();
            }
        }

        if (kb.escapeKey.wasPressedThisFrame) Close(false);
    }

    private void Close(bool success)
    {
        ClosedFrame = Time.frameCount;
        var cb = callback;
        code = null;
        callback = null;
        if (panelRoot != null) panelRoot.SetActive(false);
        if (player != null) player.CanMove = true;
        PlayerController.LockCursor(true);
        cb?.Invoke(success);
    }

    private void Refresh()
    {
        if (codeText == null || code == null) return;
        int len = code.Length;
        var s = new System.Text.StringBuilder();
        for (int i = 0; i < len; i++) s.Append(i < entry.Length ? entry[i] : '_').Append(' ');
        codeText.text = s.ToString().TrimEnd();
    }

    private void SetInfo(string extra)
    {
        if (infoText == null || code == null) return;
        string debug = ZoneManager.Instance != null && ZoneManager.Instance.DebugShowCodes ? $"\n<size=70%>(test) code : {code}</size>" : string.Empty;
        infoText.text = $"{title}\n{extra}{debug}\n<size=60%>Entrée = valider · Échap = quitter</size>";
    }
}
