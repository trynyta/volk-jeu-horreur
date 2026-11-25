using System.IO;
using UnityEditor;
using UnityEngine;

// Mise en place automatique des props à l'ouverture de Unity.
// Si le fichier "props_a_importer.flag" existe à la racine du projet (créé par l'export Blender),
// on importe les props (matériaux URP, colliders) puis on branche les modèles sur les prefabs d'items,
// et on supprime le fichier pour ne pas recommencer.
[InitializeOnLoad]
public static class PropsAutoSetup
{
    const string Flag = "props_a_importer.flag";

    static PropsAutoSetup()
    {
        if (Application.isBatchMode || !File.Exists(Flag)) return;
        EditorApplication.delayCall += Run;
    }

    static void Run()
    {
        // attendre la fin de la compilation / de l'import initial
        if (EditorApplication.isCompiling || EditorApplication.isUpdating) { EditorApplication.delayCall += Run; return; }
        if (!File.Exists(Flag)) return;
        File.Delete(Flag);
        try
        {
            Debug.Log("[Props] Import automatique des props Blender...");
            PropsImporter.ImportAll();
            PropsImporter.HookItemModels();
            Debug.Log("[Props] Terminé : props importés et modèles branchés sur les items.");
        }
        catch (System.Exception e)
        {
            Debug.LogException(e);
            Debug.LogError("[Props] Échec : relancer à la main Horreur > Props > Importer les props (URP), puis Brancher les modèles sur les items.");
        }
    }
}
