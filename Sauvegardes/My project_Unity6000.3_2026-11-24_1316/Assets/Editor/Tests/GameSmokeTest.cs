using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using Debug = UnityEngine.Debug;

// Lance le test complet (SmokeTestRunner).
// 1) Horreur > Tests > Test complet (éditeur) : Play sur Maison.unity — l'éditeur doit être au premier plan.
// 2) Horreur > Tests > Build + test standalone : build Windows dans <racine>/Build/Test puis lance l'exe en
//    -batchmode (tourne même écran éteint). Rapport : <racine>/Tests/rapport_test.txt
[InitializeOnLoad]
public static class GameSmokeTest
{
    const string RunFlag = "GameSmokeTest.Run";
    const string RestoreFlag = "GameSmokeTest.Restore";
    const string ScenePath = "Assets/Scenes/Maison.unity";

    static string Root => Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));
    public static string ReportPath => Path.Combine(Root, "Tests", "rapport_test.txt");
    public static string ExePath => Path.Combine(Root, "Build", "Test", "Maison.exe");

    static GameSmokeTest()
    {
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
    }

    [MenuItem("Horreur/Tests/Test complet (éditeur)")]
    public static void Run()
    {
        if (EditorApplication.isPlaying) { Debug.LogWarning("[TEST] Quitte d'abord le Play."); return; }
        if (EditorSceneManager.GetActiveScene().path != ScenePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(ScenePath);
        }
        SessionState.SetBool("GameSmokeTest.PrevBg", PlayerSettings.runInBackground);
        SessionState.SetInt("GameSmokeTest.PrevBgBehavior", (int)InputSystem.settings.backgroundBehavior);
        SessionState.SetInt("GameSmokeTest.PrevEditorInput", (int)InputSystem.settings.editorInputBehaviorInPlayMode);
        PlayerSettings.runInBackground = true;
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        SessionState.SetBool(RunFlag, true);
        SessionState.SetBool(RestoreFlag, true);
        EditorApplication.EnterPlaymode();
    }

    static void OnPlayModeChanged(PlayModeStateChange s)
    {
        if (s == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(RunFlag, false))
        {
            SessionState.SetBool(RunFlag, false);
            SmokeTestRunner.ReportPath = ReportPath;
            SmokeTestRunner.QuitWhenDone = false;
            SmokeTestRunner.Finished += OnFinished;
            SmokeTestRunner.Launch();
        }
        if (s == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(RestoreFlag, false))
        {
            SessionState.SetBool(RestoreFlag, false);
            PlayerSettings.runInBackground = SessionState.GetBool("GameSmokeTest.PrevBg", false);
            InputSystem.settings.backgroundBehavior = (InputSettings.BackgroundBehavior)SessionState.GetInt("GameSmokeTest.PrevBgBehavior", 0);
            InputSystem.settings.editorInputBehaviorInPlayMode = (InputSettings.EditorInputBehaviorInPlayMode)SessionState.GetInt("GameSmokeTest.PrevEditorInput", 0);
            Time.timeScale = 1f;
        }
    }

    static void OnFinished(string path)
    {
        SmokeTestRunner.Finished -= OnFinished;
        EditorApplication.ExitPlaymode();
    }

    [MenuItem("Horreur/Tests/Build + test standalone")]
    public static void BuildAndRun()
    {
        if (!BuildTestPlayer()) return;
        RunStandalone();
    }

    public static bool BuildTestPlayer()
    {
        if (EditorApplication.isPlaying) { Debug.LogWarning("[TEST] Quitte d'abord le Play."); return false; }
        EditorSceneManager.SaveOpenScenes();
        Directory.CreateDirectory(Path.GetDirectoryName(ExePath));
        var options = new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = ExePath,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        };
        var r = BuildPipeline.BuildPlayer(options);
        bool ok = r.summary.result == BuildResult.Succeeded;
        Debug.Log($"[TEST] Build {r.summary.result} en {r.summary.totalTime.TotalSeconds:F0} s ({r.summary.totalErrors} erreurs)");
        return ok;
    }

    public static void RunStandalone()
    {
        if (File.Exists(ReportPath)) File.Delete(ReportPath);
        var psi = new ProcessStartInfo(ExePath,
            $"-batchmode -nographics -smoketest -smoketestReport \"{ReportPath}\" -logFile \"{Path.Combine(Root, "Tests", "player.log")}\"")
        { UseShellExecute = false, CreateNoWindow = true };
        Process.Start(psi);
        Debug.Log("[TEST] Test standalone lancé → " + ReportPath);
    }
}
