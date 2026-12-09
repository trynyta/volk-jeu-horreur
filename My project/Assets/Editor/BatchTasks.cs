using System;
using UnityEditor;
using UnityEngine;

// Tâches lancées en ligne de commande (Unity sans fenêtre), par exemple :
// Unity.exe -batchmode -quit -projectPath "<projet>" -executeMethod BatchTasks.RebuildAndBuildTest -logFile batch.log
// Code de sortie 0 = OK, 1 = échec (voir le log).
public static class BatchTasks
{
    /// <summary>Régénère items, prefab joueur et scène Maison.unity.</summary>
    public static void Rebuild() => Run(() =>
    {
        RebuildContent();
        return true;
    });

    static void RebuildContent()
    {
        ItemAssetsBuilder.Build();
        PlayerPrefabBuilder.Build();
        MonsterPrefabBuilder.Build();
        WorldBlockoutBuilder.Build();
        SetupMenuScene();
    }

    const string MenuScene = "Assets/Scenes/Menu.unity";
    const string GameScene = "Assets/Scenes/Maison.unity";

    const string MenuFondScene = "Assets/Scenes/MenuFond.unity";   // décor 3D du menu (VolkMenu le charge)

    /// <summary>Liste des scènes du jeu : Menu, Maison, MenuFond (le menu VolkMenu lance Maison lui-même).</summary>
    [MenuItem("Horreur/Menu/Brancher le menu sur Maison")]
    public static void SetupMenuScene()
    {
        EditorBuildSettings.scenes = new[]
        {
            new EditorBuildSettingsScene(MenuScene, true),
            new EditorBuildSettingsScene(GameScene, true),
            new EditorBuildSettingsScene(MenuFondScene, true),
        };
    }

    /// <summary>Build jouable complète (Menu + Maison) : Build/Jeu/Maison.exe</summary>
    public static void BuildGame() => Run(() =>
    {
        SetupMenuScene();
        string exe = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "..", "..", "Build", "Jeu", "Maison.exe"));
        var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { MenuScene, GameScene, MenuFondScene },
            locationPathName = exe,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        });
        Debug.Log($"[BATCH] Build du jeu : {r.summary.result} → {exe}");
        return r.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded;
    });

    /// <summary>Construit la build Windows de test (Build/Test/Maison.exe).</summary>
    public static void BuildTest() => Run(GameSmokeTest.BuildTestPlayer);

    /// <summary>Régénère tout puis construit la build de test.</summary>
    public static void RebuildAndBuildTest() => Run(() =>
    {
        RebuildContent();
        return GameSmokeTest.BuildTestPlayer();
    });

    /// <summary>Tout : régénère, build de test, build du jeu.</summary>
    public static void RebuildAll() => Run(() =>
    {
        RebuildContent();
        if (!GameSmokeTest.BuildTestPlayer()) return false;
        string exe = System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "..", "..", "Build", "Jeu", "Maison.exe"));
        var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { MenuScene, GameScene, MenuFondScene }, locationPathName = exe,
            target = BuildTarget.StandaloneWindows64, options = BuildOptions.None
        });
        Debug.Log($"[BATCH] Build du jeu : {r.summary.result} → {exe}");
        return r.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded;
    });

    static void Run(Func<bool> task)
    {
        bool ok;
        try { ok = task(); }
        catch (Exception e) { Debug.LogError("[BATCH] Exception : " + e); ok = false; }
        Debug.Log(ok ? "[BATCH] OK" : "[BATCH] ÉCHEC");
        if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
    }
}
