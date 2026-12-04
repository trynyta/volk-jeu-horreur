using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Captures « comme en jeu » (mode Play) : caméra et lampe torche du joueur, aucun éclairage d'audit.
/// Images dans Captures/jeu/. Les défauts d'affichage se voient là, pas sous un éclairage artificiel.
/// </summary>
public static class AuditJeu
{
    public static string Dossier => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "Captures", "jeu"));

    /// <summary>yeux = position de la caméra ; cible = point regardé.</summary>
    public static string Vue(string nom, Vector3 yeux, Vector3 cible, int l = 960, int h = 600)
    {
        var cam = Camera.main;
        var joueur = cam.transform.root;
        var cc = joueur.GetComponent<CharacterController>();
        if (cc) cc.enabled = false;
        joueur.position = yeux - Vector3.up * 1.6f;
        joueur.rotation = Quaternion.identity;
        cam.transform.localPosition = new Vector3(0f, 1.6f, 0f);
        cam.transform.rotation = Quaternion.LookRotation(cible - yeux);

        var rt = RenderTexture.GetTemporary(l, h, 24, RenderTextureFormat.ARGB32);
        RenderPipeline.SubmitRenderRequest(cam, new UniversalRenderPipeline.SingleCameraRequest { destination = rt });
        var avant = RenderTexture.active;
        RenderTexture.active = rt;
        var tex = new Texture2D(l, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, l, h), 0, 0);
        tex.Apply();
        RenderTexture.active = avant;
        RenderTexture.ReleaseTemporary(rt);
        Directory.CreateDirectory(Dossier);
        string f = Path.Combine(Dossier, nom + ".png");
        File.WriteAllBytes(f, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        return f;
    }

    /// <summary>Planche de 8 directions depuis un point (4 colonnes x 2 lignes), légèrement vers le bas.</summary>
    public static string Tour(string nom, Vector3 yeux, float plongee = 18f, int l = 480, int h = 360)
    {
        var planche = new Texture2D(l * 4, h * 2, TextureFormat.RGB24, false);
        for (int i = 0; i < 8; i++)
        {
            var dir = Quaternion.Euler(plongee, i * 45f, 0f) * Vector3.forward;
            string f = Vue("_tmp", yeux, yeux + dir, l, h);
            var t = new Texture2D(2, 2);
            t.LoadImage(File.ReadAllBytes(f));
            planche.SetPixels((i % 4) * l, (1 - i / 4) * h, l, h, t.GetPixels());
            Object.DestroyImmediate(t);
        }
        planche.Apply();
        string sortie = Path.Combine(Dossier, nom + ".png");
        File.WriteAllBytes(sortie, planche.EncodeToPNG());
        File.Delete(Path.Combine(Dossier, "_tmp.png"));
        Object.DestroyImmediate(planche);
        return sortie;
    }
}
