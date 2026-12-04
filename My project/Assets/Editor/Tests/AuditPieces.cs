using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

// Audit des pièces de la maison (outil d'éditeur, rien n'est sauvegardé) : inventaire des objets visibles de chaque pièce
// et défauts détectés automatiquement (taille anormale, objets encastrés l'un dans l'autre, objet qui flotte ou
// traverse le sol, objet qui dépasse dans le mur). Lancé depuis l'éditeur ou par le pont MCP :
//   AuditPieces.Rapport("Salon")   /   AuditPieces.Eclairer("Salon")  (lumière d'inspection, jamais sauvegardée)
public static class AuditPieces
{
    // Pièces de la maison : rectangle au sol (x, z, largeur, profondeur) et niveau du plancher
    public static readonly Dictionary<string, (Rect r, float sol)> Pieces = new Dictionary<string, (Rect, float)>
    {
        { "Entree",        (new Rect(-2.43f, -6.98f, 3.35f, 7.91f), 0f) },
        { "Salon",         (new Rect(-9.98f, -6.98f, 7.45f, 7.91f), 0f) },
        { "Cuisine",       (new Rect( 2.58f, -6.98f, 7.41f, 7.91f), 0f) },
        { "SalleAManger",  (new Rect(-9.98f,  1.08f, 13.9f, 5.90f), 0f) },
        { "Cellier",       (new Rect( 4.08f,  1.08f, 5.90f, 5.90f), 0f) },
        { "Palier1",       (new Rect(-2.43f, -6.98f, 4.85f, 7.91f), 3f) },
        { "Chambre1",      (new Rect(-9.98f, -6.98f, 7.41f, 7.91f), 3f) },
        { "Chambre2",      (new Rect( 2.58f, -6.98f, 7.41f, 7.91f), 3f) },
        { "Chambre3",      (new Rect(-9.98f,  1.08f, 7.41f, 5.90f), 3f) },
        { "SalleDeBain",   (new Rect(-2.43f,  1.08f, 4.85f, 5.90f), 3f) },
        { "Debarras",      (new Rect( 2.58f,  1.08f, 7.41f, 5.90f), 3f) },
        { "Palier2",       (new Rect(-2.43f, -6.98f, 4.85f, 7.91f), 6f) },
        { "Grenier",       (new Rect(-9.98f, -6.98f, 7.41f, 13.96f), 6f) },
        { "ChambreEnfant", (new Rect( 2.58f, -6.98f, 7.41f, 13.96f), 6f) },
        { "Placard",       (new Rect(-2.43f,  1.08f, 4.85f, 5.90f), 6f) },
        { "Cave",          (new Rect(-1.93f, -6.98f, 11.9f, 13.96f), -3f) },
        { "Chaufferie",    (new Rect(-9.98f, -6.98f, 7.91f, 13.96f), -3f) },
        { "Abri",          (new Rect(-21.7f, 17.8f, 4.4f, 3.4f), 0f) },
    };

    // Tailles plausibles par type d'objet (mot du nom) : largeur max au sol, hauteur min / max (m)
    static readonly (string mot, float largeurMax, float hMin, float hMax)[] Normes =
    {
        ("horlogecomtoise", 0.75f, 1.7f, 2.4f), ("horloge_comtoise", 0.75f, 1.7f, 2.4f),
        ("chaise", 0.75f, 0.7f, 1.2f), ("fauteuil_bascule", 1.3f, 0.8f, 1.3f), ("fauteuil", 1.15f, 0.7f, 1.3f),
        ("canape", 2.5f, 0.65f, 1.1f), ("carton", 0.9f, 0.15f, 0.9f), ("valise", 0.9f, 0.1f, 0.8f),
        ("armoire", 1.8f, 1.6f, 2.4f), ("lit", 2.3f, 0.35f, 1.6f), ("table_chevet", 0.7f, 0.4f, 0.9f), ("tabledenuit", 0.7f, 0.4f, 0.9f),
        ("tableau", 9f, 0f, 9f), ("verre", 9f, 0f, 9f), ("cartons_", 1.9f, 0.3f, 1.2f),
        ("tablebasse", 1.4f, 0.3f, 0.6f), ("table", 2.6f, 0.6f, 0.95f), ("commode", 1.6f, 0.6f, 1.3f),
        ("bibliotheque", 1.8f, 1.2f, 2.3f), ("lampesurpied", 0.7f, 1.3f, 2f), ("lampadaire", 0.7f, 1.3f, 2f),
        ("television", 1.2f, 0.4f, 1.2f), ("frigo", 1.0f, 1.3f, 2.0f), ("baignoire", 1.9f, 0.4f, 0.8f),
        ("toilettes", 0.8f, 0.6f, 1.1f), ("lavabo", 0.9f, 0.7f, 1.1f), ("landau", 1.2f, 0.8f, 1.3f),
        ("berceau", 1.3f, 0.6f, 1.3f), ("poele", 1.0f, 0.6f, 1.6f), ("chaudiere", 1.5f, 1.2f, 2.4f),
        ("cage_oiseau", 0.6f, 0.3f, 0.8f), ("plante", 0.8f, 0.2f, 1.6f), ("tonneau", 1.0f, 0.5f, 1.2f),
    };

    class Unite { public Transform t; public Bounds b; public string nom; }

    // Lumière d'inspection : une ou deux lampes au plafond de la pièce (jamais sauvegardées)
    public static string Eclairer(string piece, float intensite = 4f)
    {
        Eteindre();
        var (r, sol) = Pieces[piece];
        int n = Mathf.Max(1, Mathf.RoundToInt(Mathf.Max(r.width, r.height) / 6f));
        for (int i = 0; i < n; i++)
        {
            var go = new GameObject("AUDIT_Lumiere_" + i) { hideFlags = HideFlags.DontSave };
            var l = go.AddComponent<Light>();
            l.type = LightType.Point; l.range = 10f; l.intensity = intensite; l.shadows = LightShadows.Soft; l.color = new Color(1f, .95f, .85f);
            float k = (i + .5f) / n;
            go.transform.position = r.width > r.height
                ? new Vector3(r.xMin + r.width * k, sol + 2.4f, r.center.y)
                : new Vector3(r.center.x, sol + 2.4f, r.yMin + r.height * k);
        }
        return n + " lumière(s)";
    }

    public static void Eteindre()
    {
        foreach (var r in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects().Where(g => g.name.StartsWith("AUDIT_")).ToList())
            Object.DestroyImmediate(r);
    }

    // Objets visibles dont le centre est dans la pièce, regroupés par « unité » (un prop, un meuble du blockout)
    static List<Unite> Unites(Rect r, float sol)
    {
        var d = new Dictionary<Transform, Bounds>();
        foreach (var rd in Object.FindObjectsByType<Renderer>())
        {
            if (!rd.enabled || !rd.gameObject.activeInHierarchy || rd is ParticleSystemRenderer) continue;
            var c = rd.bounds.center;
            if (c.y < sol - .3f || c.y > sol + 2.95f || !r.Contains(new Vector2(c.x, c.z))) continue;
            var t = rd.transform;
            while (t.parent != null && t.parent.name != "Refonte_Props" && t.parent.name != "Mobilier"
                   && !(t.parent.parent != null && t.parent.parent.name == "Mobilier") && t.parent.parent != null) t = t.parent;
            if (t.root.name == "Refonte_Visuels" || t.root.name == "Maison_Structure" || t.name == "PlanchesQuiCraquent") continue;
            if (d.TryGetValue(t, out var b)) { b.Encapsulate(rd.bounds); d[t] = b; } else d[t] = rd.bounds;
        }
        return d.Select(kv => new Unite { t = kv.Key, b = kv.Value, nom = kv.Key.name.ToLower() }).ToList();
    }

    static bool Mural(Unite u) => u.nom.StartsWith("tableau") || u.nom.Contains("mural") || u.nom.Contains("papier_peint") || u.nom.Contains("toile_araignee")
        || u.nom.StartsWith("fenetre") || u.nom.Contains("horloge_coucou") || u.nom.Contains("icones") || u.nom.Contains("lustre") || u.nom.Contains("trophee")
        || u.nom.Contains("peau") || u.nom.Contains("tresse") || u.nom.Contains("croix_murale") || u.nom.Contains("applique") || u.nom.Contains("etagere_murale")
        || u.nom.StartsWith("miroir") || u.nom == "glace" || u.nom.Contains("interrupteur") || u.nom.Contains("lumieres") || u.nom.Contains("calendrier") || u.nom.Contains("cadre");

    static bool Plat(Unite u) => u.b.size.y < .06f || u.nom.Contains("tapis") || u.nom.Contains("journaux") || u.nom.Contains("papiers") || u.nom.Contains("tache") || u.nom.Contains("planche");

    public static string Rapport(string piece, bool inventaire = true)
    {
        var (r, sol) = Pieces[piece];
        var us = Unites(r, sol);
        var sb = new StringBuilder();
        sb.AppendLine($"== {piece} : {us.Count} objets visibles, surface {r.width * r.height:F0} m² ==");
        var defauts = new List<string>();
        foreach (var u in us)
        {
            var s = u.b.size;
            float larg = Mathf.Max(s.x, s.z);
            foreach (var n in Normes)
                if (u.nom.Contains(n.mot))
                {
                    if (larg > n.largeurMax || s.y < n.hMin || s.y > n.hMax)
                        defauts.Add($"TAILLE {u.t.name} : {s.x:F2} x {s.y:F2} x {s.z:F2} (attendu larg<{n.largeurMax}, h {n.hMin}-{n.hMax})");
                    break;
                }
            if (!Mural(u) && !Plat(u))
            {
                if (u.b.min.y < sol - .06f && u.b.min.y > sol - 1f) defauts.Add($"ENFONCE {u.t.name} : bas à {u.b.min.y - sol:F2} m sous le sol");
                // flotte : rien sous le bas de l'objet (ni sol, ni autre objet)
                if (u.b.min.y > sol + .08f)
                {
                    bool porte = us.Any(o => o != u && Mathf.Abs(o.b.max.y - u.b.min.y) < .12f && o.b.min.y < u.b.min.y
                        && u.b.center.x > o.b.min.x - .05f && u.b.center.x < o.b.max.x + .05f && u.b.center.z > o.b.min.z - .05f && u.b.center.z < o.b.max.z + .05f)
                        || Physics.Raycast(u.b.center + Vector3.up * .01f - Vector3.up * u.b.extents.y, Vector3.down, out var h, .12f, ~0, QueryTriggerInteraction.Ignore);
                    if (!porte) defauts.Add($"FLOTTE {u.t.name} : bas à {u.b.min.y - sol:F2} m du sol, sans support");
                }
                float dehors = Mathf.Max(r.xMin - u.b.min.x, u.b.max.x - r.xMax, r.yMin - u.b.min.z, u.b.max.z - r.yMax);
                if (dehors > .12f) defauts.Add($"MUR {u.t.name} : dépasse de {dehors:F2} m hors de la pièce");
            }
        }
        // objets encastrés l'un dans l'autre (meubles et gros objets uniquement)
        var gros = us.Where(u => !Mural(u) && !Plat(u) && u.b.size.y > .3f && u.t.name != "Glace" && u.t.name != "Cachettes").ToList();
        for (int i = 0; i < gros.Count; i++)
            for (int j = i + 1; j < gros.Count; j++)
            {
                float k = Recouvre(gros[i].b, gros[j].b);
                if (k > .18f) defauts.Add($"ENCASTRE {gros[i].t.name} <> {gros[j].t.name} : {k * 100:F0} %");
            }
        sb.AppendLine(defauts.Count == 0 ? "aucun défaut détecté" : string.Join("\n", defauts));
        if (inventaire)
            foreach (var u in us.OrderBy(u => u.t.name))
                sb.AppendLine($"  {u.t.name} [{(u.t.parent ? u.t.parent.name : "-")}] centre ({u.b.center.x:F2}, {u.b.min.y - sol:F2}, {u.b.center.z:F2}) taille {u.b.size.x:F2} x {u.b.size.y:F2} x {u.b.size.z:F2}");
        return sb.ToString();
    }

    // part du plus petit des deux volumes occupée par l'autre
    public static float Recouvre(Bounds a, Bounds b)
    {
        if (!a.Intersects(b)) return 0f;
        var d = Vector3.Min(a.max, b.max) - Vector3.Max(a.min, b.min);
        float va = a.size.x * a.size.y * a.size.z, vb = b.size.x * b.size.y * b.size.z;
        return d.x * d.y * d.z / Mathf.Max(1e-6f, Mathf.Min(va, vb));
    }

    // Vue de dessus de la pièce (plafond et étages supérieurs masqués le temps du rendu), PNG dans Captures/audit
    public static string VueDessus(string piece, int px = 900)
    {
        var (r, sol) = Pieces[piece];
        var caches = new List<Renderer>();
        foreach (var rd in Object.FindObjectsByType<Renderer>())
            if (rd.enabled && rd.bounds.max.y > sol + 2.55f && rd.bounds.min.y > sol + 1.2f) { rd.enabled = false; caches.Add(rd); }
        // dalle du plafond (objets plats très larges au-dessus de 2,5 m)
        foreach (var rd in Object.FindObjectsByType<Renderer>())
            if (rd.enabled && rd.bounds.min.y > sol + 2.5f) { rd.enabled = false; caches.Add(rd); }
        var go = new GameObject("AUDIT_Cam") { hideFlags = HideFlags.DontSave };
        var cam = go.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = Mathf.Max(r.height, r.width * px * .75f / px) / 2f + .3f;
        cam.aspect = r.width / r.height;
        int w = Mathf.RoundToInt(px * Mathf.Clamp(r.width / r.height, .4f, 2.5f)), h = px;
        cam.aspect = (float)w / h;
        cam.orthographicSize = Mathf.Max(r.height / 2f, r.width / 2f / cam.aspect) + .3f;
        cam.transform.SetPositionAndRotation(new Vector3(r.center.x, sol + 2.45f, r.center.y), Quaternion.Euler(90f, 0f, 0f));
        cam.nearClipPlane = .01f; cam.farClipPlane = 3f;
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black;
        var rt = new RenderTexture(w, h, 24);
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        var dir = System.IO.Path.Combine(System.IO.Directory.GetCurrentDirectory(), "Captures", "audit");
        System.IO.Directory.CreateDirectory(dir);
        var chemin = System.IO.Path.Combine(dir, "dessus_" + piece + ".png");
        System.IO.File.WriteAllBytes(chemin, tex.EncodeToPNG());
        Object.DestroyImmediate(tex); cam.targetTexture = null; rt.Release(); Object.DestroyImmediate(rt); Object.DestroyImmediate(go);
        foreach (var rd in caches) rd.enabled = true;
        return chemin;
    }

    [MenuItem("Horreur/Tests/Audit des pièces (console)")]
    static void Tout()
    {
        foreach (var p in Pieces.Keys) Debug.Log(Rapport(p, false));
    }

    // 4 vues à hauteur d'yeux, chacune depuis le côté opposé de la pièce vers un mur (nord, est, sud, ouest),
    // assemblées en 2 x 2 dans Captures/audit/pano_<pièce>.png. À appeler pièce éclairée (Eclairer).
    public static string Panorama(string piece, int w = 640, int h = 400)
    {
        var (r, sol) = Pieces[piece];
        var go = new GameObject("AUDIT_CamPano") { hideFlags = HideFlags.DontSave };
        var cam = go.AddComponent<Camera>();
        cam.fieldOfView = 70f; cam.nearClipPlane = .05f; cam.farClipPlane = 60f; cam.aspect = (float)w / h;
        var rt = new RenderTexture(w, h, 24);
        cam.targetTexture = rt;
        var feuille = new Texture2D(w * 2, h * 2, TextureFormat.RGB24, false);
        // (position de la caméra, direction regardée) : à 35 cm du mur opposé, au milieu
        var vues = new[]
        {
            (new Vector3(r.center.x, 0, r.yMin + .35f), Vector3.forward),
            (new Vector3(r.xMin + .35f, 0, r.center.y), Vector3.right),
            (new Vector3(r.center.x, 0, r.yMax - .35f), Vector3.back),
            (new Vector3(r.xMax - .35f, 0, r.center.y), Vector3.left),
        };
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        for (int i = 0; i < 4; i++)
        {
            var (p, d) = vues[i];
            cam.transform.SetPositionAndRotation(p + Vector3.up * (sol + 1.6f), Quaternion.LookRotation(d) * Quaternion.Euler(14f, 0f, 0f));
            cam.Render();
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            feuille.SetPixels((i % 2) * w, (1 - i / 2) * h, w, h, tex.GetPixels());
        }
        RenderTexture.active = null;
        feuille.Apply();
        var dir = System.IO.Path.Combine(System.IO.Directory.GetCurrentDirectory(), "Captures", "audit");
        System.IO.Directory.CreateDirectory(dir);
        var chemin = System.IO.Path.Combine(dir, "pano_" + piece + ".png");
        System.IO.File.WriteAllBytes(chemin, feuille.EncodeToPNG());
        Object.DestroyImmediate(tex); Object.DestroyImmediate(feuille);
        cam.targetTexture = null; rt.Release(); Object.DestroyImmediate(rt); Object.DestroyImmediate(go);
        return chemin;
    }
}
