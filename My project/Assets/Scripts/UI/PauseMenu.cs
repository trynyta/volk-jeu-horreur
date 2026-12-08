using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Menu pause (07/12/2026) : Échap en jeu libère la souris et ouvre ce menu.
/// - Reprendre (ou Échap de nouveau) ;
/// - Menu en ligne : retour au menu, salon à 2 joueurs déjà ouvert ;
/// - Retour au menu principal.
/// En solo le jeu est figé pendant la pause ; en coop il continue (l'autre joueur ne s'arrête pas).
/// S'installe tout seul dans la scène de jeu (aucun objet à poser dans l'éditeur).
/// </summary>
public class PauseMenu : MonoBehaviour
{
    private static PauseMenu instance;
    private bool paused;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        SceneManager.sceneLoaded += (s, m) => Attach();
        Attach();
    }

    private static void Attach()
    {
        if (instance == null && PlayerController.Local != null)
            instance = new GameObject("MenuPause").AddComponent<PauseMenu>();
    }

    /// <summary>La souris est libre, aucun pavé à code ouvert, partie en cours : le menu s'affiche.</summary>
    private static bool Wanted
    {
        get
        {
            var pc = PlayerController.Local;
            var gm = GameManager.Instance;
            if (pc == null || GameInput.TestMode || CodePanel.IsOpen) return false;
            if (gm != null && (gm.IsGameOver || gm.IsVictory)) return false;
            return Cursor.lockState != CursorLockMode.Locked;
        }
    }

    private void Update()
    {
        bool want = Wanted;
        if (want == paused) return;
        paused = want;
        if (!Net.Active) Time.timeScale = paused ? 0f : 1f;
    }

    private void OnDisable()
    {
        if (paused && !Net.Active) Time.timeScale = 1f;
        paused = false;
    }

    private void OnGUI()
    {
        if (!paused) return;
        var label = new GUIStyle(GUI.skin.label) { fontSize = 26, alignment = TextAnchor.MiddleCenter, richText = true };
        var button = new GUIStyle(GUI.skin.button) { fontSize = 20 };

        float w = 360f, h = 260f;
        GUILayout.BeginArea(new Rect((Screen.width - w) / 2f, (Screen.height - h) / 2f, w, h), GUI.skin.box);
        GUILayout.Space(8);
        GUILayout.Label("<b>Pause</b>", label);
        GUILayout.Space(10);
        if (GUILayout.Button("Reprendre", button, GUILayout.Height(44))) PlayerController.LockCursor(true);
        GUILayout.Space(6);
        if (GUILayout.Button("Menu en ligne", button, GUILayout.Height(44)))
        {
            NetSession.OpenLobbyOnMenu = true;
            Leave();
        }
        GUILayout.Space(6);
        if (GUILayout.Button("Retour au menu principal", button, GUILayout.Height(44))) Leave();
        GUILayout.EndArea();
    }

    private void Leave()
    {
        paused = false;
        Time.timeScale = 1f;
        if (GameManager.Instance != null) GameManager.Instance.QuitToMenu();
        else SceneManager.LoadScene("Menu");
    }
}
