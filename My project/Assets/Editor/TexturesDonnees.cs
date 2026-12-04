using UnityEditor;
using UnityEngine;

/// <summary>
/// Textures de relief et de rugosité du décor (glTF) : ce sont des données, pas des couleurs.
/// Importées en sRGB, tout devient trop brillant (« sol mouillé ») et le relief est faussé.
/// </summary>
class TexturesDonnees : AssetPostprocessor
{
    public override uint GetVersion() => 1;

    void OnPreprocessTexture()
    {
        if (!assetPath.StartsWith("Assets/Refonte/textures/")) return;
        var n = System.IO.Path.GetFileNameWithoutExtension(assetPath).ToLowerInvariant();
        if (n.Contains("_nor") || n.Contains("_rough") || n.Contains("_arm"))
            ((TextureImporter)assetImporter).sRGBTexture = false;
    }
}
