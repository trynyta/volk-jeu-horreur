using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>Outil de test : copie les avertissements, erreurs et exceptions du jeu dans Temp/journal_jeu.txt (vidé à chaque Play).</summary>
[InitializeOnLoad]
public static class JournalJeu
{
    const string Fichier = "Temp/journal_jeu.txt";

    static JournalJeu()
    {
        EditorApplication.playModeStateChanged += s => { if (s == PlayModeStateChange.EnteredPlayMode) File.WriteAllText(Fichier, ""); };
        Application.logMessageReceivedThreaded += (msg, stack, type) =>
        {
            if (type == LogType.Log || !Application.isPlaying) return;
            string pile = type == LogType.Exception || type == LogType.Error ? "\n   " + stack.Replace("\n", "\n   ").TrimEnd() : "";
            lock (Fichier) File.AppendAllText(Fichier, $"[{System.DateTime.Now:HH:mm:ss}] [{type}] {msg}{pile}\n");
        };
    }
}
