using System;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Pont outil (éditeur ouvert) : un fichier Temp/bridge_cmd.txt contenant « Classe.Methode » (méthode statique sans argument)
/// ou « refresh » est exécuté à la prochaine image de l'éditeur ; le résultat et les erreurs de la console vont dans Temp/bridge_out.txt.
/// Sert aux tests et aux réglages automatiques quand l'éditeur reste ouvert sur le projet.
/// </summary>
[InitializeOnLoad]
public static class ClaudeBridge
{
    const string Cmd = "Temp/bridge_cmd.txt", Out = "Temp/bridge_out.txt";
    static readonly StringBuilder log = new StringBuilder();
    static double next;

    static ClaudeBridge()
    {
        EditorApplication.update += Poll;
        Application.logMessageReceived += (msg, stack, type) =>
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Warning || msg.StartsWith("[bridge]"))
                lock (log) log.AppendLine($"[{type}] {msg}" + (type == LogType.Exception ? "\n" + stack : ""));
        };
        File.WriteAllText(Out, "ready " + DateTime.Now.ToString("HH:mm:ss") + "\n" + CompileErrors());
    }

    static string CompileErrors()
    {
        // erreurs de compilation éventuelles, lues dans le journal de l'éditeur
        try
        {
            var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Unity/Editor/Editor.log");
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            fs.Seek(Math.Max(0, fs.Length - 400000), SeekOrigin.Begin);
            var txt = new StreamReader(fs).ReadToEnd();
            var sb = new StringBuilder();
            foreach (var line in txt.Split('\n'))
                if (line.Contains("error CS")) sb.AppendLine(line.Trim());
            // journal du compilateur (Editor.log n'est plus toujours écrit)
            var bee = "Library/Bee/tundra.log.json";
            if (File.Exists(bee))
                foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(bee), @"[^\\""]*error CS[^\\""]*"))
                    sb.AppendLine(m.Value.Trim());
            return sb.ToString();
        }
        catch { return ""; }
    }

    static void Poll()
    {
        if (EditorApplication.timeSinceStartup < next) return;
        next = EditorApplication.timeSinceStartup + .5;
        if (!File.Exists(Cmd)) return;
        string cmd = File.ReadAllText(Cmd).Trim();
        File.Delete(Cmd);
        lock (log) log.Clear();
        string result;
        try
        {
            if (cmd == "refresh")
            {
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                result = EditorApplication.isCompiling ? "compiling" : "refreshed";
            }
            else if (cmd == "errors") result = CompileErrors();
            else
            {
                int dot = cmd.LastIndexOf('.');
                Type t = null;
                foreach (var a in AppDomain.CurrentDomain.GetAssemblies())
                    if ((t = a.GetType(cmd.Substring(0, dot))) != null) break;
                if (t == null) throw new Exception("type introuvable : " + cmd);
                var m = t.GetMethod(cmd.Substring(dot + 1), BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                if (m == null) throw new Exception("méthode introuvable : " + cmd);
                result = Convert.ToString(m.Invoke(null, null));
            }
        }
        catch (Exception e) { result = "EXCEPTION " + (e.InnerException ?? e); }
        lock (log) File.WriteAllText(Out, "done " + cmd + "\n" + result + "\n" + log);
    }
}
