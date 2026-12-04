using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Code de triche : taper "boo" en jeu rend invisible (et le retaper annule).</summary>
public static class Cheats
{
    const string Code = "boo";
    static string typed = "";

    /// <summary>Le monstre ne voit, n'entend ni n'attrape le joueur ; les pièges l'ignorent.</summary>
    public static bool Invisible { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        Invisible = false;
        typed = "";
        if (Keyboard.current == null) return;
        Keyboard.current.onTextInput -= OnChar;
        Keyboard.current.onTextInput += OnChar;
    }

    static void OnChar(char c)
    {
        if (!GameInput.Allowed) return;
        typed += char.ToLowerInvariant(c);
        if (typed.Length > Code.Length) typed = typed.Substring(typed.Length - Code.Length);
        if (typed != Code) return;
        typed = "";
        Invisible = !Invisible;
        HUD.Message(Invisible ? "Invisible" : "Visible");
    }
}
