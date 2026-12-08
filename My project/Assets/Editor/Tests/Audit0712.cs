using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Audit des retours du 07/12/2026 (rien n'est sauvegardé) : écarts meuble / mur, petits objets au sol qui bloquent,
// collisions sans rendu (murs invisibles), lumières. Ligne de commande (SANS -nographics pour les images) :
//   Unity.exe -batchmode -projectPath ... -executeMethod Audit0712.Run -quit
// Sortie : Captures/audit0712/*.txt et *.png
public static class Audit0712
{
    static string Dir => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "Captures", "audit0712"));

    /// <summary>Diagnostic : collisions autour de la porte de l'abri et des points d'apparition signalés bloqués.</summary>
    public static void Diag()
    {
        Directory.CreateDirectory(Dir);
        EditorSceneManager.OpenScene("Assets/Scenes/Maison.unity");
        Physics.SyncTransforms();
        var sb = new StringBuilder();
        string Chemin(Transform t) { string s = t.name; while (t.parent != null) { t = t.parent; s = t.name + "/" + s; } return s; }
        var porte = Object.FindObjectsByType<Door>().FirstOrDefault(d => d.name == "Porte_Jardin_vers_Abri");
        if (porte != null)
        {
            var p = porte.transform.position; var f = porte.transform.forward;
            sb.AppendLine($"PORTE {p} forward {f} rot {porte.transform.eulerAngles}");
            foreach (var c in Physics.OverlapSphere(p, 6f, ~0, QueryTriggerInteraction.Ignore))
            {
                var r = c.GetComponentInParent<Renderer>() ?? c.GetComponentInChildren<Renderer>();
                sb.AppendLine($"  {Chemin(c.transform)} {c.GetType().Name} centre {c.bounds.center} taille {c.bounds.size} rendu {(r != null && r.enabled ? r.name : "AUCUN")}");
            }
        }
        foreach (var n in new[] { "SP_Salon_03", "SP_Chambre1_04", "SP_Chambre2_03" })
        {
            var t = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include).FirstOrDefault(x => x.name == n);
            if (t == null) { sb.AppendLine(n + " introuvable"); continue; }
            sb.AppendLine($"{Chemin(t)} {t.position}");
            foreach (var c in Physics.OverlapSphere(t.position + Vector3.up * .5f, .3f, ~0, QueryTriggerInteraction.Ignore))
                sb.AppendLine($"  {Chemin(c.transform)} centre {c.bounds.center} taille {c.bounds.size}");
        }
        File.WriteAllText(Path.Combine(Dir, "diag.txt"), sb.ToString());
    }

    /// <summary>Diagnostic : chemins NavMesh de l'étage 1 vers l'armoire du test (chemins.txt).</summary>
    public static void Chemins()
    {
        Directory.CreateDirectory(Dir);
        EditorSceneManager.OpenScene("Assets/Scenes/Maison.unity");
        var sb = new StringBuilder();
        Vector3 cible = new Vector3(-9.56f, 0f, -.2f);
        UnityEngine.AI.NavMesh.SamplePosition(cible, out var ch, 3f, UnityEngine.AI.NavMesh.AllAreas);
        sb.AppendLine($"armoire navmesh {ch.position}");
        foreach (var d in new[] { new Vector3(.5f, 3.1f, -1.6f), new Vector3(.3f, 3.1f, -5f), new Vector3(.5f, 3.1f, 2.9f), new Vector3(1.7f, 6.1f, -2.2f) })
        {
            UnityEngine.AI.NavMesh.SamplePosition(d, out var h, 2f, UnityEngine.AI.NavMesh.AllAreas);
            var path = new UnityEngine.AI.NavMeshPath();
            UnityEngine.AI.NavMesh.CalculatePath(h.position, ch.position, UnityEngine.AI.NavMesh.AllAreas, path);
            float len = 0; for (int i = 1; i < path.corners.Length; i++) len += Vector3.Distance(path.corners[i - 1], path.corners[i]);
            sb.AppendLine($"depuis {h.position} : {path.status}, {len:F1} m, coins " + string.Join(" ", path.corners.Select(c => $"({c.x:F1};{c.y:F1};{c.z:F1})")));
        }
        foreach (var pt in new[] { new Vector3(-5.4f, 0f, .6f), new Vector3(-2.1f, 0f, -3f) })
        {
            sb.AppendLine($"AUTOUR {pt}");
            foreach (var o in Object.FindObjectsByType<UnityEngine.AI.NavMeshObstacle>())
                if (Vector3.Distance(o.transform.position, pt) < 4f) sb.AppendLine($"  obstacle {o.name} {o.transform.position} carving {o.carving} actif {o.enabled}");
            foreach (var dr in Object.FindObjectsByType<Door>())
                if (Vector3.Distance(dr.transform.position, pt) < 4f) sb.AppendLine($"  porte {dr.name} {dr.transform.position} verrou {dr.IsLocked}");
            foreach (var c in Physics.OverlapSphere(pt + Vector3.up, 1.2f, ~0, QueryTriggerInteraction.Collide))
                sb.AppendLine($"  collider {c.name} ({c.GetType().Name}, trigger {c.isTrigger}) parent {c.transform.parent?.name}");
        }
        foreach (var dr in Object.FindObjectsByType<Door>())
            if (dr.transform.position.y > 2f && dr.transform.position.y < 5f)
                sb.AppendLine($"porte {dr.name} {dr.transform.position} verrou {dr.IsLocked} ouverte {dr.IsOpen}");
        File.WriteAllText(Path.Combine(Dir, "chemins.txt"), sb.ToString());
    }

    /// <summary>Rendu du feu de camp : vu du point de départ, puis de près (Captures/audit0712/feu.png).</summary>
    public static void Feu()
    {
        Directory.CreateDirectory(Dir);
        EditorSceneManager.OpenScene("Assets/Scenes/Maison.unity");
        const int w = 800, h = 500;
        var vues = new[] { (new Vector3(0f, 1.65f, -19.8f), new Vector3(-4.5f, .4f, -15f)), (new Vector3(-2.6f, 1.5f, -16.6f), new Vector3(-4.5f, .3f, -15f)) };
        var go = new GameObject("AUDIT_CamFeu");
        var cam = go.AddComponent<Camera>();
        cam.fieldOfView = 70f; cam.nearClipPlane = .05f; cam.farClipPlane = 80f;
        go.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>().renderPostProcessing = true;
        var rt = new RenderTexture(w, h, 24); cam.targetTexture = rt;
        var feuille = new Texture2D(w * vues.Length, h, TextureFormat.RGB24, false);
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        cam.transform.SetPositionAndRotation(vues[0].Item1, Quaternion.LookRotation(vues[0].Item2 - vues[0].Item1));
        cam.Render();   // premier rendu jeté (souvent teinté en mode batch)
        for (int k = 0; k < vues.Length; k++)
        {
            cam.transform.SetPositionAndRotation(vues[k].Item1, Quaternion.LookRotation(vues[k].Item2 - vues[k].Item1));
            cam.Render(); cam.Render();
            RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
            feuille.SetPixels(k * w, 0, w, h, tex.GetPixels());
        }
        RenderTexture.active = null; feuille.Apply();
        File.WriteAllBytes(Path.Combine(Dir, "feu.png"), feuille.EncodeToPNG());
    }

    /// <summary>Diagnostic : départ du joueur, portes du jardin, objets du jardin de devant (pour placer le feu de camp).</summary>
    public static void DiagJardin()
    {
        Directory.CreateDirectory(Dir);
        EditorSceneManager.OpenScene("Assets/Scenes/Maison.unity");
        Physics.SyncTransforms();
        var sb = new StringBuilder();
        var joueur = GameObject.Find("Joueur");
        sb.AppendLine("JOUEUR " + (joueur != null ? joueur.transform.position.ToString() + " rot " + joueur.transform.eulerAngles : "absent"));
        foreach (var d in Object.FindObjectsByType<Door>().Where(d => d.name.Contains("Jardin")))
            sb.AppendLine($"PORTE {d.name} {d.transform.position} fwd {d.transform.forward}");
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude).Where(t => t.name.StartsWith("Feu") || t.name.Contains("Puits") || t.name.Contains("Limite") || t.name.Contains("Barriere")))
            sb.AppendLine($"OBJ {t.name} {t.position}");
        // grille libre devant la maison (z < -8)
        for (float x = -20f; x <= 20f; x += 2f)
        {
            var ligne = new StringBuilder();
            for (float z = -8f; z >= -22f; z -= 2f)
            {
                var p = new Vector3(x, 0f, z);
                bool sol = Physics.Raycast(p + Vector3.up * 3f, Vector3.down, out var h, 6f, ~0, QueryTriggerInteraction.Ignore);
                bool libre = !Physics.CheckCapsule(p + Vector3.up * 1.0f, p + Vector3.up * 2f, .9f, ~0, QueryTriggerInteraction.Ignore);
                ligne.Append(!sol ? "x" : libre ? "." : "#");
            }
            sb.AppendLine($"x={x,4} " + ligne);
        }
        File.WriteAllText(Path.Combine(Dir, "jardin.txt"), sb.ToString());
    }

    public static void Run()
    {
        Directory.CreateDirectory(Dir);
        EditorSceneManager.OpenScene("Assets/Scenes/Maison.unity");
        Physics.SyncTransforms();
        File.WriteAllText(Path.Combine(Dir, "pieces.txt"), string.Join("\n", AuditPieces.Pieces.Keys.Select(p => AuditPieces.Rapport(p))));
        File.WriteAllText(Path.Combine(Dir, "murs.txt"), Ecarts());
        File.WriteAllText(Path.Combine(Dir, "sol.txt"), PetitsBloquants());
        File.WriteAllText(Path.Combine(Dir, "invisibles.txt"), Invisibles());
        File.WriteAllText(Path.Combine(Dir, "lumieres.txt"), Lumieres());
        if (!Application.isBatchMode || SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
            foreach (var p in new[] { "Salon", "SalleAManger", "Cuisine", "Chambre1", "Chambre2", "Chambre3", "ChambreEnfant", "Entree", "Abri" })
            {
                AuditPieces.Eclairer(p, 6f);
                var src = AuditPieces.Panorama(p);
                File.Copy(src, Path.Combine(Dir, "pano_" + p + ".png"), true);
                AuditPieces.Eteindre();
            }
        Debug.Log("[Audit0712] OK " + Dir);
    }

    static bool EstMur(Collider c) => c.name.StartsWith("Mur") || c.name.StartsWith("Allege");

    static float MurDir(Transform soi, Vector3 p, Vector3 d)
    {
        float best = 99f;
        foreach (var h in Physics.RaycastAll(p, d, 3f, ~0, QueryTriggerInteraction.Ignore))
            if (EstMur(h.collider) && !h.collider.transform.IsChildOf(soi)) best = Mathf.Min(best, h.distance);
        return best;
    }

    static IEnumerable<Transform> Racines()
    {
        var faits = new HashSet<GameObject>();
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude))
        {
            if (!r.enabled) continue;
            var go = PrefabUtility.GetOutermostPrefabInstanceRoot(r.gameObject);
            if (go == null || !faits.Add(go)) continue;
            var t = go.transform;
            if (t.root.name == "Refonte_Visuels" || t.root.name == "Maison_Structure") continue;
            yield return t;
        }
    }

    static Bounds B(Transform t)
    {
        var rs = t.GetComponentsInChildren<Renderer>().Where(r => r.enabled && !(r is ParticleSystemRenderer)).ToArray();
        if (rs.Length == 0) return new Bounds(t.position, Vector3.zero);
        var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    static string Piece(Vector3 c)
    {
        foreach (var kv in AuditPieces.Pieces)
            if (kv.Value.r.Contains(new Vector2(c.x, c.z)) && c.y > kv.Value.sol - .3f && c.y < kv.Value.sol + 2.9f) return kv.Key;
        return "dehors";
    }

    // Meubles (hauteur > 50 cm, emprise > 30 cm) : écart au mur le plus proche
    static string Ecarts()
    {
        var sb = new StringBuilder("meuble | pièce | côté du mur | écart (m) | taille\n");
        foreach (var t in Racines())
        {
            var b = B(t);
            if (b.size.y < .5f || Mathf.Max(b.size.x, b.size.z) < .3f || b.size.y > 3f) continue;
            string best = ""; float e = 9f;
            foreach (var (d, n) in new[] { (Vector3.forward, "N"), (Vector3.back, "S"), (Vector3.left, "O"), (Vector3.right, "E") })
            {
                var p = new Vector3(b.center.x, b.min.y + Mathf.Min(.5f, b.size.y * .5f), b.center.z);
                float g = MurDir(t, p, d) - Mathf.Abs(Vector3.Dot(b.extents, new Vector3(Mathf.Abs(d.x), 0, Mathf.Abs(d.z))));
                if (g < e) { e = g; best = n; }
            }
            if (e < 1.2f) sb.AppendLine($"{t.name} | {Piece(b.center)} | {best} | {e:F2} | {b.size.x:F2}x{b.size.y:F2}x{b.size.z:F2} @ ({b.center.x:F2},{b.min.y:F2},{b.center.z:F2})");
        }
        return sb.ToString();
    }

    // Petits objets au sol avec une collision solide (le joueur peut s'y bloquer)
    static string PetitsBloquants()
    {
        var sb = new StringBuilder("objet | pièce | hauteur | collider\n");
        foreach (var c in Object.FindObjectsByType<Collider>(FindObjectsInactive.Exclude))
        {
            if (c.isTrigger || !c.enabled || c is TerrainCollider) continue;
            var b = c.bounds;
            if (b.size.y > .45f || Mathf.Max(b.size.x, b.size.z) > 1.2f) continue;
            if (EstMur(c) || c.name.StartsWith("Marche") || c.name.StartsWith("Sol") || c.name.Contains("Plancher")) continue;
            sb.AppendLine($"{c.transform.root.name}/{c.name} | {Piece(b.center)} | {b.size.y:F2} | {c.GetType().Name} {b.size.x:F2}x{b.size.z:F2} @ ({b.center.x:F2},{b.min.y:F2},{b.center.z:F2})");
        }
        return sb.ToString();
    }

    // Collisions solides sans aucun rendu visible à leur place (murs invisibles)
    static string Invisibles()
    {
        var rends = Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude).Where(r => r.enabled).Select(r => r.bounds).ToList();
        var sb = new StringBuilder("collider | pièce | taille | parent\n");
        foreach (var c in Object.FindObjectsByType<Collider>(FindObjectsInactive.Exclude))
        {
            if (c.isTrigger || !c.enabled || c is TerrainCollider) continue;
            var b = c.bounds;
            if (b.size.y < .5f) continue;
            var r = c.GetComponent<Renderer>();
            if (r != null && r.enabled) continue;
            // un rendu qui recouvre au moins 50 % de la collision ?
            bool vu = rends.Any(rb => AuditPieces.Recouvre(b, rb) > .5f && rb.size.magnitude < b.size.magnitude * 3f);
            if (vu) continue;
            sb.AppendLine($"{c.name} | {Piece(b.center)} | {b.size.x:F2}x{b.size.y:F2}x{b.size.z:F2} @ ({b.center.x:F2},{b.min.y:F2},{b.center.z:F2}) | {(c.transform.parent ? c.transform.parent.name : "-")} / {c.transform.root.name}");
        }
        return sb.ToString();
    }

    // Axe local du corps qui pointe vers les portes / tiroirs (meubles à façade), puis pour tous les meubles collés à un
    // mur : direction « avant » selon chaque axe, comparée à la direction de la pièce (opposée au mur).
    public static void Fronts()
    {
        Directory.CreateDirectory(Dir);
        EditorSceneManager.OpenScene("Assets/Scenes/Maison.unity");
        Physics.SyncTransforms();
        var sb = new StringBuilder();
        string[] axes = { "+X", "-X", "+Y", "-Y", "+Z", "-Z" };
        foreach (var t in Racines())
        {
            var b = B(t);
            if (b.size.y < .4f || Mathf.Max(b.size.x, b.size.z) < .3f || b.size.y > 3f) continue;
            var rs = t.GetComponentsInChildren<Renderer>().Where(r => r.enabled).ToList();
            var corps = rs.OrderByDescending(r => r.bounds.size.sqrMagnitude).First().transform;
            var dirs = new[] { corps.right, -corps.right, corps.up, -corps.up, corps.forward, -corps.forward }.Select(v => new Vector3(v.x, 0, v.z)).ToArray();
            // mur le plus proche
            Vector3 mur = Vector3.zero; float e = .35f;
            foreach (var d in new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right })
            {
                var p = new Vector3(b.center.x, b.min.y + Mathf.Min(.5f, b.size.y * .5f), b.center.z);
                float g = MurDir(t, p, d) - Mathf.Abs(Vector3.Dot(b.extents, new Vector3(Mathf.Abs(d.x), 0, Mathf.Abs(d.z))));
                if (g < e) { e = g; mur = d; }
            }
            var portes = rs.Where(r => r.name.StartsWith("porte") || r.name.StartsWith("tiroir")).ToList();
            string fa = "";
            if (portes.Count > 0)
            {
                var dp = portes.Aggregate(Vector3.zero, (s, r) => s + r.bounds.center) / portes.Count - corps.GetComponent<Renderer>().bounds.center;
                dp.y = 0;
                int k = Enumerable.Range(0, 6).OrderByDescending(i => Vector3.Dot(dirs[i].normalized, dp.normalized) * dirs[i].magnitude).First();
                fa = "portes=" + axes[k];
            }
            string vsMur = "";
            if (mur != Vector3.zero)
            {
                int k = Enumerable.Range(0, 6).OrderByDescending(i => Vector3.Dot(dirs[i], -mur)).First();
                vsMur = "piece=" + axes[k];
            }
            if (fa == "" && vsMur == "") continue;
            var fbx = PrefabUtility.GetCorrespondingObjectFromOriginalSource(t.gameObject);
            sb.AppendLine($"{t.name} | {Piece(b.center)} | corps {corps.name} | {fa} | {vsMur} | mur {mur} | ecart {e:F2} | {(fbx ? AssetDatabase.GetAssetPath(fbx) : "-")}");
        }
        File.WriteAllText(Path.Combine(Dir, "fronts.txt"), sb.ToString());
        Debug.Log("[Audit0712] fronts OK");
    }

    // Planche de vues rapprochées : chaque meuble listé dans Captures/audit0712/suspects.txt (un nom par ligne),
    // vu depuis la pièce (côté opposé au mur le plus proche), éclairé. 4 x N vignettes de 320 x 240.
    public static void Planche()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Maison.unity");
        Physics.SyncTransforms();
        var noms = File.ReadAllLines(Path.Combine(Dir, "suspects.txt")).Where(l => l.Trim() != "").Select(l => l.Trim()).ToList();
        var cibles = Racines().Where(t => noms.Contains(t.name)).ToList();
        const int w = 320, h = 240, col = 4;
        int lignes = Mathf.CeilToInt(cibles.Count / (float)col);
        var feuille = new Texture2D(w * col, h * Mathf.Max(1, lignes), TextureFormat.RGB24, false);
        var cam = new GameObject("AUDIT_Cam").AddComponent<Camera>();
        cam.fieldOfView = 60f; cam.nearClipPlane = .05f; cam.farClipPlane = 30f; cam.aspect = (float)w / h;
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black;
        var lum = new GameObject("AUDIT_L").AddComponent<Light>(); lum.type = LightType.Point; lum.range = 8f; lum.intensity = 6f;
        var rt = new RenderTexture(w, h, 24); cam.targetTexture = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        var legende = new StringBuilder();
        for (int i = 0; i < cibles.Count; i++)
        {
            var t = cibles[i]; var b = B(t);
            Vector3 mur = Vector3.forward; float e = 9f;
            foreach (var d in new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right })
            {
                float g = MurDir(t, b.center, d) - Mathf.Abs(Vector3.Dot(b.extents, new Vector3(Mathf.Abs(d.x), 0, Mathf.Abs(d.z))));
                if (g < e) { e = g; mur = d; }
            }
            float dist = Mathf.Max(1.6f, b.size.magnitude * 1.3f);
            var yeux = b.center - mur * dist + Vector3.up * .5f;
            cam.transform.SetPositionAndRotation(yeux, Quaternion.LookRotation(b.center - yeux));
            lum.transform.position = yeux + Vector3.up * .3f;
            cam.Render();
            RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
            feuille.SetPixels((i % col) * w, (lignes - 1 - i / col) * h, w, h, tex.GetPixels());
            legende.AppendLine($"{i + 1}. {t.name} ({Piece(b.center)}) @ {b.center.x:F2},{b.center.z:F2}");
        }
        RenderTexture.active = null; feuille.Apply();
        File.WriteAllBytes(Path.Combine(Dir, "planche.png"), feuille.EncodeToPNG());
        File.WriteAllText(Path.Combine(Dir, "planche.txt"), legende.ToString());
        Debug.Log("[Audit0712] planche OK");
    }

    // Vues libres : Captures/audit0712/vues.txt, une ligne « nom yx yy yz cx cy cz » (yeux, cible), éclairage d'inspection
    public static void Vues()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Maison.unity");
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        foreach (var l in File.ReadAllLines(Path.Combine(Dir, "vues.txt")).Where(x => x.Trim() != ""))
        {
            var p = l.Split(' ');
            var f = p.Skip(1).Select(s => float.Parse(s, inv)).ToArray();
            var yeux = new Vector3(f[0], f[1], f[2]); var cible = new Vector3(f[3], f[4], f[5]);
            var lum = new GameObject("AUDIT_L").AddComponent<Light>(); lum.type = LightType.Point; lum.range = 14f; lum.intensity = 8f;
            lum.transform.position = yeux + Vector3.up * .5f;
            var src = AuditJeu.Vue(p[0], yeux, cible);
            File.Copy(src, Path.Combine(Dir, "vue_" + p[0] + ".png"), true);
            Object.DestroyImmediate(lum.gameObject);
        }
        Debug.Log("[Audit0712] vues OK");
    }

    static string Lumieres()
    {
        var sb = new StringBuilder("lumière | type | intensité | portée | parent\n");
        foreach (var l in Object.FindObjectsByType<Light>(FindObjectsInactive.Include))
            sb.AppendLine($"{l.name} | {l.type} | {l.intensity:F2} | {l.range:F1} | {(l.transform.parent ? l.transform.parent.name : "-")} / {l.transform.root.name} | actif {l.gameObject.activeInHierarchy}");
        return sb.ToString();
    }
}
