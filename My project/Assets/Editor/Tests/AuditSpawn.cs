using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Audit des objets à ramasser (retour du 08/12 : objets invisibles, qui flottent, clé dans la voiture). Rien n'est sauvegardé.
// Pour chaque point d'apparition : vide sous le point, collision dans laquelle il est enfoncé, objet juste au-dessus.
// Pour chaque prefab d'objet : écart entre son pivot et le bas de son rendu (l'objet est posé par son pivot).
// Batch : Unity.exe -batchmode -nographics -projectPath ... -executeMethod AuditSpawn.Run -quit → Captures/audit_spawn.txt
public static class AuditSpawn
{
    static string Out(string file)
    {
        string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "Captures"));
        Directory.CreateDirectory(dir);
        return Path.Combine(dir, file);
    }

    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Maison.unity");
        Physics.SyncTransforms();
        var sb = new StringBuilder("point | zone | défaut\n");
        int n = 0, bad = 0;
        foreach (var z in Object.FindObjectsByType<Zone>(FindObjectsInactive.Include))
            foreach (var t in z.spawnPoints)
            {
                if (t == null) continue;
                n++;
                string d = Defauts(t.position);
                if (d.Length > 0) { bad++; sb.AppendLine($"{t.name} | {z.zoneId} | {d} @ {t.position}"); }
            }
        sb.Insert(0, $"{n} points, {bad} avec défaut\n");

        var sm = Object.FindAnyObjectByType<SpawnManager>();
        var car = GameObject.Find("Voiture_Abandonnee_Mesh");
        if (car != null)
        {
            var hood = SpawnManager.HoodPoint(car.transform.parent);
            Physics.SyncTransforms();
            sb.AppendLine($"\nCLÉ VOITURE {hood} : {Defauts(hood)}");
        }

        sb.AppendLine("\nprefab | pivot - bas du rendu (m) | taille");
        var prefabs = AssetDatabase.FindAssets("t:ItemData").Select(g => AssetDatabase.LoadAssetAtPath<ItemData>(AssetDatabase.GUIDToAssetPath(g)))
            .Where(i => i != null && i.worldPrefab != null).Select(i => i.worldPrefab).ToList();
        if (sm != null)
        {
            var so = new SerializedObject(sm);
            foreach (var f in new[] { "keyPrefab", "codeNotePrefab", "chestPrefab", "codeChestPrefab" })
                if (so.FindProperty(f)?.objectReferenceValue is GameObject g) prefabs.Add(g);
        }
        foreach (var p in prefabs.Distinct())
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(p);
            go.transform.position = new Vector3(0, 100, 0);
            var rs = go.GetComponentsInChildren<Renderer>().Where(r => r.enabled).ToArray();
            if (rs.Length == 0) sb.AppendLine($"{p.name} | AUCUN RENDU");
            else
            {
                Bounds b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                RandomUtil.Enlarge(go.transform); Physics.SyncTransforms();
                b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                var cs = go.GetComponentsInChildren<Collider>().Where(c => !c.isTrigger).ToArray();
                string col = "aucune collision";
                if (cs.Length > 0)
                {
                    Bounds cb = cs[0].bounds; foreach (var c in cs) cb.Encapsulate(c.bounds);
                    col = $"collision bas {b.min.y - cb.min.y:F3} m sous le rendu, taille {cb.size.x:F2}x{cb.size.y:F2}x{cb.size.z:F2} vs rendu {b.size.x:F2}x{b.size.y:F2}x{b.size.z:F2}";
                }
                sb.AppendLine($"{p.name} | {100f - b.min.y:F3} | {col}");
            }
            Object.DestroyImmediate(go);
        }
        // Pose réelle : chaque prefab à chaque point comme SpawnItem (+15 cm), puis Enlarge (qui pose au sol) → écart restant
        var pts = Object.FindObjectsByType<Zone>(FindObjectsInactive.Include).SelectMany(z => z.spawnPoints).Where(t => t != null).ToList();
        float pire = 0f; string pireNom = "";
        var parPrefab = new System.Collections.Generic.Dictionary<string, float>();
        foreach (var p in prefabs.Distinct())
            foreach (var t in pts)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(p);
                go.transform.position = t.position + Vector3.up * .15f;
                RandomUtil.Enlarge(go.transform); Physics.SyncTransforms();
                Physics.SyncTransforms();
                var rs = go.GetComponentsInChildren<Renderer>();
                if (rs.Length > 0)
                {
                    Bounds b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                    foreach (var c in go.GetComponentsInChildren<Collider>()) c.enabled = false;
                    if (Physics.Raycast(new Vector3(b.center.x, b.min.y + .3f, b.center.z), Vector3.down, out var h, 2f, ~0, QueryTriggerInteraction.Ignore))
                    {
                        float gap = Mathf.Abs(b.min.y - h.point.y);
                        if (gap > pire) { pire = gap; pireNom = $"{p.name} à {t.name} ({b.min.y - h.point.y:F3} m, {h.collider.name})"; }
                        string cle = p.name + (go.GetComponentInChildren<Rigidbody>() != null ? " (physique : tombe en jeu)" : "");
                        parPrefab[cle] = Mathf.Max(parPrefab.TryGetValue(cle, out float v) ? v : 0f, gap);
                    }
                }
                Object.DestroyImmediate(go);
            }
        sb.AppendLine($"\nAPRÈS POSE : pire écart {pire:F3} m — {pireNom}");
        foreach (var kv in parPrefab.OrderByDescending(k => k.Value)) sb.AppendLine($"  {kv.Key} : {kv.Value:F3} m");

        File.WriteAllText(Out("audit_spawn.txt"), sb.ToString());
        Debug.Log("[AuditSpawn] " + sb.ToString().Split('\n')[0]);
    }

    /// <summary>NavMesh posé sur du vide (le monstre « marche dans le vide ») : centre de chaque triangle sans sol visible ni
    /// collision dans les 25 cm dessous, regroupés par cases de 1 m → Captures/audit_vide.txt.</summary>
    public static void Vide()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Maison.unity");
        Physics.SyncTransforms();
        var sb = new StringBuilder();
        sb.Append(VideRapport("NavMesh actuel", true));
        foreach (var s in Object.FindObjectsByType<Unity.AI.Navigation.NavMeshSurface>(FindObjectsInactive.Exclude)) { s.buildHeightMesh = true; s.BuildNavMesh(); }
        sb.AppendLine().Append(VideRapport("Avec buildHeightMesh (non sauvegardé)", false));
        File.WriteAllText(Out("audit_vide.txt"), sb.ToString());
        Debug.Log("[AuditSpawn] " + sb.ToString().Split('\n')[0]);
    }

    /// <summary>Ce qui se trouve autour de la trémie de l'escalier de cave (9, 0, 6) : rendus, collisions, NavMesh, réglages de la surface → Captures/audit_tremie.txt.</summary>
    public static void Tremie()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Maison.unity");
        Physics.SyncTransforms();
        var zone = new Bounds(new Vector3(9f, 0f, 6f), new Vector3(2.5f, 1.2f, 2.5f));
        var sb = new StringBuilder("Autour de (9, 0, 6), boîte 2,5 x 1,2 x 2,5 m").AppendLine();
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude))
            if (r.bounds.Intersects(zone)) sb.AppendLine($"rendu {Chemin(r.transform)} bornes {r.bounds.min:F2}..{r.bounds.max:F2} collision={(r.GetComponent<Collider>() != null)} statique={r.gameObject.isStatic}");
        foreach (var c in Object.FindObjectsByType<Collider>(FindObjectsInactive.Exclude))
            if (c.bounds.Intersects(zone)) sb.AppendLine($"collision {Chemin(c.transform)} {c.GetType().Name} trigger={c.isTrigger} bornes {c.bounds.min:F2}..{c.bounds.max:F2}");
        foreach (var m in Object.FindObjectsByType<Unity.AI.Navigation.NavMeshModifier>(FindObjectsInactive.Exclude))
            if (Vector3.Distance(m.transform.position, zone.center) < 4f) sb.AppendLine($"modificateur {Chemin(m.transform)} ignore={m.ignoreFromBuild} area={m.area}");
        foreach (var s in Object.FindObjectsByType<Unity.AI.Navigation.NavMeshSurface>(FindObjectsInactive.Exclude))
            sb.AppendLine($"surface {Chemin(s.transform)} geometry={s.useGeometry} collect={s.collectObjects} layers={s.layerMask.value}");
        for (float x = 8f; x <= 10.01f; x += .5f)
            for (float z = 5f; z <= 7.01f; z += .5f)
            {
                bool nav = UnityEngine.AI.NavMesh.SamplePosition(new Vector3(x, 0f, z), out var h, .3f, UnityEngine.AI.NavMesh.AllAreas);
                string sol = Physics.Raycast(new Vector3(x, .5f, z), Vector3.down, out var g, 5f, ~0, QueryTriggerInteraction.Ignore) ? $"{g.collider.name} y={g.point.y:F2}" : "rien";
                sb.AppendLine($"({x:F1},{z:F1}) navmesh={(nav ? h.position.y.ToString("F2") : "non")} sol={sol}");
            }
        File.WriteAllText(Out("audit_tremie.txt"), sb.ToString());
    }

    static string Chemin(Transform t) => t.parent == null ? t.name : Chemin(t.parent) + "/" + t.name;

    static string VideRapport(string titre, bool detail)
    {
        var tri = UnityEngine.AI.NavMesh.CalculateTriangulation();
        var cases = new System.Collections.Generic.Dictionary<Vector3Int, (int n, string sous)>();
        int sondes = 0, sur = 0;
        for (int i = 0; i < tri.indices.Length; i += 3)
        {
            Vector3 a = tri.vertices[tri.indices[i]], b = tri.vertices[tri.indices[i + 1]], c = tri.vertices[tri.indices[i + 2]];
            foreach (var q in new[] { (a + b + c) / 3f, (a + b) / 2f, (b + c) / 2f, (a + c) / 2f })
            {
                sondes++;
                // hauteur réelle que suit l'agent (avec buildHeightMesh, SamplePosition renvoie la hauteur fine)
                Vector3 p = UnityEngine.AI.NavMesh.SamplePosition(q, out var nh, .5f, UnityEngine.AI.NavMesh.AllAreas) ? nh.position : q;
                if (Physics.Raycast(p + Vector3.up * .3f, Vector3.down, out _, .55f, ~0, QueryTriggerInteraction.Ignore)) { sur++; continue; }
                string sous = Physics.Raycast(p + Vector3.up * .3f, Vector3.down, out var g, 20f, ~0, QueryTriggerInteraction.Ignore) ? $"{g.collider.name} {p.y - g.point.y:F1} m plus bas" : "rien";
                if (Physics.Raycast(p + Vector3.up * .3f, Vector3.down, out var tr, .55f, ~0, QueryTriggerInteraction.Collide)) sous += $" (déclencheur {tr.collider.name})";
                var k = Vector3Int.RoundToInt(p);
                cases[k] = (cases.TryGetValue(k, out var v) ? v.n + 1 : 1, sous);
            }
        }
        var sb = new StringBuilder($"{titre} : {cases.Count} cases de 1 m avec du NavMesh sans sol dessous ({sondes - sur}/{sondes} sondes)").AppendLine();
        if (detail) foreach (var kv in cases.OrderBy(k => k.Key.y).ThenBy(k => k.Key.x).ThenBy(k => k.Key.z)) sb.AppendLine($"{kv.Key} x{kv.Value.n} : dessous {kv.Value.sous}");
        return sb.ToString();
    }

    /// <summary>Rendus qui touchent les tombes du cimetière (collision sans rendu propre) → Captures/audit_tombes.txt.</summary>
    public static void Tombes()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Maison.unity");
        Physics.SyncTransforms();
        var sb = new StringBuilder();
        foreach (var c in Object.FindObjectsByType<Collider>(FindObjectsInactive.Include).Where(c => c.name.StartsWith("Tombe") || c.name.StartsWith("Croix_Pierre")))
        {
            var r = c.GetComponent<Renderer>();
            sb.AppendLine($"{c.name} actif={c.enabled && c.gameObject.activeInHierarchy} rendu={(r ? r.enabled.ToString() : "-")} {c.bounds.center} {c.bounds.size}");
            foreach (var o in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude).Where(o => o.enabled && o.bounds.Intersects(c.bounds) && o.gameObject != c.gameObject))
                sb.AppendLine($"    touche {o.name} [{o.transform.parent?.name}] {o.bounds.center} {o.bounds.size}");
        }
        File.WriteAllText(Out("audit_tombes.txt"), sb.ToString());
    }

    /// <summary>Pièces de la voiture abandonnée (rendus et collisions) → Captures/audit_voiture.txt.</summary>
    public static void Voiture()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Maison.unity");
        var car = GameObject.Find("Voiture_Abandonnee_Mesh");
        var sb = new StringBuilder();
        if (car == null) sb.AppendLine("voiture introuvable");
        else
        {
            var root = car.transform.parent != null ? car.transform.parent : car.transform;
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                var r = t.GetComponent<Renderer>(); var c = t.GetComponent<Collider>();
                sb.AppendLine($"{t.name} parent={t.parent?.name} rendu={(r ? r.bounds.ToString() : "-")} collision={(c ? c.GetType().Name + " " + c.bounds + (c.isTrigger ? " trigger" : "") : "-")}");
            }
        }
        File.WriteAllText(Out("audit_voiture.txt"), sb.ToString());
    }

    /// <summary>Défauts d'un point de pose : rien dessous, enfoncé dans une collision, objet collé au-dessus.</summary>
    static string Defauts(Vector3 p)
    {
        var s = new StringBuilder();
        if (!Physics.Raycast(p + Vector3.up * .3f, Vector3.down, out var h, 3f, ~0, QueryTriggerInteraction.Ignore)) s.Append("RIEN DESSOUS ");
        else if (p.y - h.point.y > .04f) s.Append($"FLOTTE {p.y - h.point.y:F2} m au-dessus de {h.collider.name} ");
        else if (h.point.y - p.y > .04f) s.Append($"ENFONCÉ {h.point.y - p.y:F2} m sous le dessus de {h.collider.name} ");
        var dedans = Physics.OverlapSphere(p + Vector3.up * .1f, .04f, ~0, QueryTriggerInteraction.Ignore);
        if (dedans.Length > 0) s.Append("DANS " + string.Join(",", dedans.Select(c => c.name)) + " ");
        if (Physics.Raycast(p + Vector3.up * .02f, Vector3.up, out var u, .25f, ~0, QueryTriggerInteraction.Ignore)) s.Append($"COUVERT par {u.collider.name} à {u.distance:F2} m ");
        return s.ToString();
    }
}
