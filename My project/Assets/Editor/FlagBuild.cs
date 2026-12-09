using System.Linq;
using System.IO;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEngine;

/// <summary>
/// Outil de travail (Claude) : pilote l'éditeur ouvert par des fichiers posés à côté du projet.
/// - refresh.flag : recharge les scripts ;
/// - build.flag (contient le dossier de sortie) : build Windows Menu + Maison → build_result.txt ;
/// - les erreurs de compilation vont dans compile_result.txt.
/// </summary>
[InitializeOnLoad]
static class FlagBuild
{
    static double next;
    static string Root => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));

    static FlagBuild()
    {
        EditorApplication.update += Tick;
        CompilationPipeline.assemblyCompilationFinished += (asm, msgs) =>
        {
            var lines = new System.Text.StringBuilder();
            foreach (var m in msgs) if (m.type == CompilerMessageType.Error) lines.AppendLine(m.message);
            File.AppendAllText(Path.Combine(Root, "compile_result.txt"), $"{Path.GetFileName(asm)} : {(lines.Length == 0 ? "OK" : "ERREURS")}\n{lines}");
        };
    }

    /// <summary>Ligne de commande : -executeMethod FlagBuild.BuildCli -buildOut dossier</summary>
    public static void BuildCli()
    {
        var args = System.Environment.GetCommandLineArgs();
        string dir = Path.Combine(Root, "..", "build tests", "coop");
        for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-buildOut") dir = args[i + 1];
        var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = EditorBuildSettings.scenes.Where(x => x.enabled).Select(x => x.path).ToArray(),   // Menu, Maison, MenuFond
            locationPathName = Path.Combine(dir, "Volk.exe"),
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        });
        Debug.Log($"[FLAGBUILD] {r.summary.result} erreurs:{r.summary.totalErrors} {r.summary.outputPath}");
        EditorApplication.Exit(r.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded ? 0 : 1);
    }

    static void Tick()
    {
        if (EditorApplication.timeSinceStartup < next || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        next = EditorApplication.timeSinceStartup + 1.5;
        string refresh = Path.Combine(Root, "refresh.flag");
        if (File.Exists(refresh))
        {
            File.Delete(refresh);
            File.WriteAllText(Path.Combine(Root, "compile_result.txt"), "");
            AssetDatabase.Refresh();
            CompilationPipeline.RequestScriptCompilation();
            return;
        }
        string build = Path.Combine(Root, "build.flag");
        if (!File.Exists(build) || EditorApplication.isPlaying) return;
        string dir = File.ReadAllText(build).Trim();
        File.Delete(build);
        var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = EditorBuildSettings.scenes.Where(x => x.enabled).Select(x => x.path).ToArray(),   // Menu, Maison, MenuFond
            locationPathName = Path.Combine(dir, "Volk.exe"),
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        });
        File.WriteAllText(Path.Combine(Root, "build_result.txt"), $"{r.summary.result} erreurs:{r.summary.totalErrors} {r.summary.outputPath}");
    }
}
