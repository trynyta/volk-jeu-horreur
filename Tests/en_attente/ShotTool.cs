using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

// Captures d'écran sans fenêtre : Unity.exe -batchmode -projectpath ... -executeMethod ShotTool.Run (SANS -nographics).
// Pour chaque point de vue de Tests/vues.txt (une ligne : nom x y z yaw pitch), une image dans Tests/vues/<nom>.png.
// Une lampe torche factice éclaire devant la caméra, comme le joueur.
public static class ShotTool
{
    public static void Run()
    {
        string root = Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));
        string list = Path.Combine(root, "Tests", "vues.txt");
        string outDir = Path.Combine(root, "Tests", "vues");
        Directory.CreateDirectory(outDir);
        EditorSceneManager.OpenScene("Assets/Scenes/Maison.unity");
        // Les lumières « interrupteur » restent éteintes comme au début d'une partie ; seule la lampe factice éclaire
        var camGo = new GameObject("ShotCam");
        var cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = 70f; cam.nearClipPlane = .05f; cam.farClipPlane = 80f;
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.02f, .02f, .04f);
        var lampGo = new GameObject("Lampe"); lampGo.transform.SetParent(camGo.transform, false);
        var l = lampGo.AddComponent<Light>();
        l.type = LightType.Spot; l.spotAngle = 75f; l.range = 14f; l.intensity = 40f; l.color = new Color(1f, .93f, .8f);
        l.shadows = LightShadows.Soft;
        var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
        cam.targetTexture = rt;
        int n = 0;
        if (!File.Exists(list))
        {
            // Mode auto : pour chaque zone, un point d'apparition vu dans les 4 directions, en planche 2 x 2
            var small = new RenderTexture(640, 360, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = small;
            foreach (var z in Object.FindObjectsByType<Zone>())
            {
                if (z.spawnPoints.Count == 0) continue;
                for (int k = 0; k < Mathf.Min(2, z.spawnPoints.Count); k++)
                {
                    Transform sp = z.spawnPoints[k];
                    var sheet = new Texture2D(1280, 720, TextureFormat.RGB24, false);
                    for (int q = 0; q < 4; q++)
                    {
                        camGo.transform.position = sp.position + Vector3.up * 1.6f;
                        camGo.transform.rotation = Quaternion.Euler(8f, q * 90f, 0f);
                        cam.Render();
                        RenderTexture.active = small;
                        var t4 = new Texture2D(640, 360, TextureFormat.RGB24, false);
                        t4.ReadPixels(new Rect(0, 0, 640, 360), 0, 0); t4.Apply();
                        sheet.SetPixels((q % 2) * 640, (1 - q / 2) * 360, 640, 360, t4.GetPixels());
                        Object.DestroyImmediate(t4);
                    }
                    sheet.Apply();
                    File.WriteAllBytes(Path.Combine(outDir, $"{z.zoneId}_{k + 1}.png"), sheet.EncodeToPNG());
                    Object.DestroyImmediate(sheet);
                    n++;
                }
            }
            RenderTexture.active = null;
            Debug.Log($"[SHOT] {n} planches dans {outDir}");
            EditorApplication.Exit(0);
            return;
        }
        foreach (var line in File.ReadAllLines(list))
        {
            var p = line.Trim().Split(' ');
            if (p.Length < 6) continue;
            camGo.transform.position = new Vector3(F(p[1]), F(p[2]), F(p[3]));
            camGo.transform.rotation = Quaternion.Euler(F(p[5]), F(p[4]), 0f);
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            File.WriteAllBytes(Path.Combine(outDir, p[0] + ".png"), tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            n++;
        }
        RenderTexture.active = null;
        Debug.Log($"[SHOT] {n} images dans {outDir}");
        EditorApplication.Exit(0);
    }

    static float F(string s) => float.Parse(s, System.Globalization.CultureInfo.InvariantCulture);
}
