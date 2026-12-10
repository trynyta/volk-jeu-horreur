using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Inventaire de la scène Maison (09/12/2026), lecture seule → Captures/inventaire_0912.txt.</summary>
public static class Inventaire0912
{
    static string P(Vector3 v) => $"({v.x:0.00},{v.y:0.00},{v.z:0.00})";

    public static string Run()
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (!scene.path.EndsWith("Maison.unity")) return "scène active : " + scene.path;
        var sb = new StringBuilder();
        sb.AppendLine("# Zones");
        foreach (var z in Object.FindObjectsByType<Zone>(FindObjectsInactive.Include))
        {
            var b = new Bounds(z.transform.position, Vector3.zero);
            foreach (var c in z.GetComponentsInChildren<Collider>(true)) b.Encapsulate(c.bounds);
            sb.AppendLine($"{z.zoneId} '{z.displayName}' lock={z.lockType} key={z.keyId} pts={z.spawnPoints.Count} pos={P(z.transform.position)} bounds={P(b.min)}-{P(b.max)}");
        }
        sb.AppendLine("# Interrupteurs");
        foreach (var s in Object.FindObjectsByType<LightSwitch>(FindObjectsInactive.Include))
            sb.AppendLine($"{Path(s.transform)} {P(s.transform.position)} lights={s.lights?.Length}");
        sb.AppendLine("# Cachettes");
        foreach (var h in Object.FindObjectsByType<HidingSpot>(FindObjectsInactive.Include))
            sb.AppendLine($"{Path(h.transform)} {P(h.transform.position)}");
        sb.AppendLine("# Coffres");
        foreach (var c in Object.FindObjectsByType<Chest>(FindObjectsInactive.Include))
            sb.AppendLine($"{Path(c.transform)} {P(c.transform.position)}");
        sb.AppendLine("# Mots-clés");
        string[] keys = { "chauff", "chaud", "fusib", "compteur", "voiture", "buisson", "haie", "feu", "camp", "placard", "armoire", "commode", "coffre", "tableau", "cadre", "caillou", "pierre", "rocher", "miroir", "sceau", "socle", "tiroir", "buffet", "chambre", "fille", "enfant" };
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
        {
            string n = t.name.ToLowerInvariant();
            if (!keys.Any(n.Contains)) continue;
            if (t.parent != null && keys.Any(k => t.parent.name.ToLowerInvariant().Contains(k)) && t.childCount == 0) continue;
            var r = t.GetComponentsInChildren<Renderer>(true);
            string size = "";
            if (r.Length > 0) { var b = r[0].bounds; foreach (var x in r) b.Encapsulate(x.bounds); size = $" size={P(b.size)} min={P(b.min)}"; }
            var comps = string.Join(",", t.GetComponents<Component>().Where(c => c != null && !(c is Transform)).Select(c => c.GetType().Name));
            sb.AppendLine($"{Path(t)} {P(t.position)} rot={P(t.eulerAngles)}{size} [{comps}]");
        }
        Directory.CreateDirectory("../Captures");
        File.WriteAllText("../Captures/inventaire_0912.txt", sb.ToString());
        return "ok " + sb.Length;
    }

    static string Path(Transform t) => t.parent == null ? t.name : Path(t.parent) + "/" + t.name;
}
