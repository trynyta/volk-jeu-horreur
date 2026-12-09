using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;

// Horreur > Tests > Partie complète (robot) : Play sur Maison.unity, le robot joue jusqu'à la victoire ou la mort.
// Rapport : <racine>/Tests/partie_bot.txt. Même réglages que le test complet (tourne sans que la fenêtre ait le focus).
[InitializeOnLoad]
public static class PlaythroughLauncher
{
    const string RunFlag = "PlaythroughLauncher.Run";
    const string ScenePath = "Assets/Scenes/Maison.unity";

    static string Root => Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));

    static PlaythroughLauncher()
    {
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
    }

    // Robot invincible : vérifie toute la chaîne (6 rituels, miroir, victoire) sans IA de survie
    [MenuItem("Horreur/Tests/Partie complète (robot invincible)")]
    public static void RunInvincible() { SessionState.SetBool("PlaythroughLauncher.Invincible", true); Run(); }

    [MenuItem("Horreur/Tests/Partie complète (robot)")]
    public static void Run()
    {
        if (EditorApplication.isPlaying) { Debug.LogWarning("[BOT] Quitte d'abord le Play."); return; }
        if (EditorSceneManager.GetActiveScene().path != ScenePath)
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(ScenePath);
        }
        // Mêmes drapeaux que GameSmokeTest : réglages rendus à la sortie du Play, options de test manuel ignorées
        SessionState.SetBool("GameSmokeTest.PrevBg", PlayerSettings.runInBackground);
        SessionState.SetInt("GameSmokeTest.PrevBgBehavior", (int)InputSystem.settings.backgroundBehavior);
        SessionState.SetInt("GameSmokeTest.PrevEditorInput", (int)InputSystem.settings.editorInputBehaviorInPlayMode);
        PlayerSettings.runInBackground = true;
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        SessionState.SetBool(RunFlag, true);
        SessionState.SetBool("GameSmokeTest.Restore", true);
        EditorApplication.EnterPlaymode();
    }

    static void OnPlayModeChanged(PlayModeStateChange s)
    {
        if (s == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(RunFlag, false))
        {
            SessionState.SetBool(RunFlag, false);
            PlaythroughBot.ReportPath = Path.Combine(Root, "Tests", "partie_bot.txt");
            PlaythroughBot.Invincible = SessionState.GetBool("PlaythroughLauncher.Invincible", false);
            SessionState.SetBool("PlaythroughLauncher.Invincible", false);
            PlaythroughBot.Finished += OnFinished;
            PlaythroughBot.Launch();
        }
    }

    // Sans fenêtre : Unity.exe -batchmode -nographics -projectpath ... -executeMethod PlaythroughLauncher.RunBatch
    public static void RunBatchInvincible() { SessionState.SetBool("PlaythroughLauncher.Invincible", true); RunBatch(); }

    public static void RunBatch()
    {
        SessionState.SetBool("PlaythroughLauncher.Batch", true);
        Run();
    }

    static void OnFinished(string path)
    {
        PlaythroughBot.Finished -= OnFinished;
        EditorApplication.ExitPlaymode();
        if (SessionState.GetBool("PlaythroughLauncher.Batch", false)) EditorApplication.delayCall += () => EditorApplication.Exit(0);
    }
}
