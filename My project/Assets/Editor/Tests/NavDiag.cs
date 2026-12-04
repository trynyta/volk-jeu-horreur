using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

// Diagnostic sans Play : les chemins du NavMesh traversent-ils des murs / vitres que le joueur ne peut pas franchir ?
// Lancer : Unity.exe -batchmode -nographics -projectpath ... -executeMethod NavDiag.Run
public static class NavDiag
{
    // Réapplique les corrections sur Maison.unity et reconstruit le NavMesh (sans Play)
    public static void Reparer()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Maison.unity");
        RefonteImport.Corriger();
        foreach (var s in Object.FindObjectsByType<Unity.AI.Navigation.NavMeshSurface>()) s.BuildNavMesh();
        var sc = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(sc);
        EditorSceneManager.SaveScene(sc);
        Debug.Log("[DIAG] scène réparée et NavMesh reconstruit");
        EditorApplication.Exit(0);
    }


    // Porche : colliders rencontrés par la capsule du joueur entre l'allée et le hall (x = 0, z -10 -> -5), porte d'entrée ouverte
    public static void Porche()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Maison.unity");
        var sb = new StringBuilder();
        var cc = Object.FindFirstObjectByType<CharacterController>();
        sb.AppendLine(cc ? $"joueur {cc.name} pos {cc.transform.position:F2} hauteur {cc.height} rayon {cc.radius} centre {cc.center} marche {cc.stepOffset}" : "pas de CharacterController");
        foreach (var d in Object.FindObjectsByType<Door>())
            if (d.name == "Porte_Jardin_vers_Entree") { var h = d.transform.Find("Charniere"); if (h) h.localRotation = Quaternion.Euler(0, -90f, 0); sb.AppendLine($"porte {d.name} verrouillée={d.IsLocked}"); }
        Physics.SyncTransforms();
        float hgt = cc ? cc.height : 1.8f, r = cc ? cc.radius : .3f;
        for (float z = -10f; z <= -5f; z += .1f)
        {
            float sol = Physics.Raycast(new Vector3(0, 3f, z), Vector3.down, out var hs, 5f, ~0, QueryTriggerInteraction.Ignore) ? hs.point.y : 0f;
            var a = new Vector3(0, sol + r + .05f, z); var b = new Vector3(0, sol + hgt - r, z);
            var noms = new List<string>();
            foreach (var c in Physics.OverlapCapsule(a, b, r, ~0, QueryTriggerInteraction.Ignore))
                if (!(cc && c.transform.IsChildOf(cc.transform))) noms.Add($"{c.name}[{c.transform.parent?.name}] bas={c.bounds.min.y:F2}");
            sb.AppendLine($"z={z:F1} sol={sol:F2} ({(hs.collider ? hs.collider.name : "-")}) : {string.Join(", ", noms)}");
        }
        // rayon d'interaction depuis l'endroit où le robot reste coincé, porte d'entrée FERMÉE, visée au centre du battant
        foreach (var d in Object.FindObjectsByType<Door>())
            if (d.name == "Porte_Jardin_vers_Entree") { var h = d.transform.Find("Charniere"); if (h) h.localRotation = Quaternion.identity; }
        Physics.SyncTransforms();
        var camT = cc ? cc.GetComponentInChildren<Camera>()?.transform : null;
        float oeil = camT ? camT.position.y - cc.transform.position.y : 1.6f;
        sb.AppendLine($"hauteur des yeux {oeil:F2}");
        foreach (var dep in new[] { new Vector3(0, .22f, -7.71f), new Vector3(0, .22f, -7.9f), new Vector3(0, .22f, -8.2f) })
        {
            var o = dep + Vector3.up * oeil;
            var dir = (new Vector3(0, 1.1f, -7f) - o).normalized;
            var hits = Physics.RaycastAll(o, dir, 3f, ~0, QueryTriggerInteraction.Collide);
            System.Array.Sort(hits, (x, y) => x.distance.CompareTo(y.distance));
            var l = new List<string>();
            foreach (var h in hits) l.Add($"{h.collider.name}[{h.collider.transform.parent?.name}] {h.distance:F2} m trig={h.collider.isTrigger} porte={(h.collider.GetComponentInParent<Door>() ? "oui" : "non")}");
            sb.AppendLine($"vise porte depuis {o:F2} : {string.Join(" | ", l)}");
        }
        foreach (var c in Object.FindObjectsByType<Collider>())
            if (c.name.Contains("Auvent") || (c.transform.parent && c.transform.parent.name.Contains("Auvent")))
                sb.AppendLine($"AUVENT {c.name} {c.GetType().Name} trigger={c.isTrigger} enabled={c.enabled} bounds {c.bounds.center:F2} {c.bounds.size:F2} bas={c.bounds.min.y:F2}");
        string root = Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));
        File.WriteAllText(Path.Combine(root, "Tests", "diag_porche.txt"), sb.ToString());
        EditorApplication.Exit(0);
    }

    // Carte ASCII du hall d'entrée (colliders à 1 m de haut), porte de la cuisine fermée puis ouverte
    public static void Hall()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Maison.unity");
        var sb = new StringBuilder();
        foreach (var d in Object.FindObjectsByType<Door>())
            if (d.name.Contains("Entree")) sb.AppendLine($"{d.name} pos {d.transform.position:F2} avant {d.transform.forward:F1} largeur-battant {(d.transform.Find("Charniere") != null ? "ok" : "?")}");
        for (int etat = 0; etat < 2; etat++)
        {
            foreach (var d in Object.FindObjectsByType<Door>())
            {
                var h = d.transform.Find("Charniere");
                if (h == null) continue;
                if (d.name == "Porte_Entree_vers_Cuisine") h.localRotation = Quaternion.Euler(0, etat == 1 ? -90f : 0f, 0);
            }
            Physics.SyncTransforms();
            sb.AppendLine(etat == 0 ? "\n--- Hall, porte cuisine FERMÉE (# collider, D = battant) x -1..6, z -8..-3 ---" : "\n--- Hall, porte cuisine OUVERTE ---");
            for (float zz = -3f; zz >= -8f; zz -= .1f)
            {
                var line = new StringBuilder($"z={zz,5:F1} ");
                for (float xx = -1f; xx <= 6f; xx += .1f)
                {
                    char c = ' ';
                    foreach (var col in Physics.OverlapBox(new Vector3(xx, 1f, zz), new Vector3(.04f, .3f, .04f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
                    { c = col.name == "Battant" ? 'D' : (c == 'D' ? 'D' : '#'); }
                    line.Append(c);
                }
                sb.AppendLine(line.ToString());
            }
        }
        string root = Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));
        File.WriteAllText(Path.Combine(root, "Tests", "diag_hall.txt"), sb.ToString());
        EditorApplication.Exit(0);
    }

    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Maison.unity");
        var sb = new StringBuilder();
        var doors = Object.FindObjectsByType<Door>();
        var zones = Object.FindObjectsByType<Zone>();
        var player = GameObject.Find("Joueur");
        Vector3 start = player != null ? player.transform.position : Vector3.zero;
        sb.AppendLine($"Départ du joueur : {start}");
        sb.AppendLine($"Portes : {doors.Length}, zones : {zones.Length}");

        // Cibles : chaque porte, chaque point d'apparition
        var targets = new List<(string, Vector3)>();
        foreach (var d in doors) targets.Add(("porte " + d.name, d.transform.position));
        foreach (var z in zones)
            foreach (var t in z.spawnPoints) if (t != null) targets.Add(($"apparition {z.zoneId}/{t.parent?.name}/{t.name}", t.position));

        var crossings = new Dictionary<string, int>();
        int noPath = 0, ok = 0;
        var noPathList = new List<string>();
        foreach (var (name, pos) in targets)
        {
            if (!NavMesh.SamplePosition(start, out var a, 3f, NavMesh.AllAreas) || !NavMesh.SamplePosition(pos, out var b, 3f, NavMesh.AllAreas))
            { noPath++; noPathList.Add(name + " (hors NavMesh)"); continue; }
            var path = new NavMeshPath();
            if (!NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete)
            { noPath++; noPathList.Add(name + " (pas de chemin complet)"); continue; }
            ok++;
            var c = path.corners;
            for (int i = 1; i < c.Length; i++)
            {
                Vector3 p0 = c[i - 1] + Vector3.up * .9f, p1 = c[i] + Vector3.up * .9f;
                Vector3 dir = p1 - p0; float len = dir.magnitude;
                if (len < .01f) continue;
                foreach (var h in Physics.RaycastAll(p0, dir / len, len, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (h.collider.GetComponentInParent<Door>() != null) continue;
                    string key = h.collider.transform.parent != null ? h.collider.transform.parent.name + "/" + h.collider.name : h.collider.name;
                    string where = $"{key} @ ({h.point.x:F1},{h.point.y:F1},{h.point.z:F1})";
                    crossings.TryGetValue(where, out int n); crossings[where] = n + 1;
                }
            }
        }
        sb.AppendLine($"Chemins : {ok} complets, {noPath} impossibles");
        foreach (var s in noPathList) sb.AppendLine("  sans chemin : " + s);
        sb.AppendLine("\nObstacles solides traversés par le NavMesh (nom @ point, nombre de chemins) :");
        var list = new List<KeyValuePair<string, int>>(crossings);
        list.Sort((x, y) => y.Value.CompareTo(x.Value));
        foreach (var kv in list) sb.AppendLine($"  {kv.Value,3}  {kv.Key}");

        // NavMesh : réglages du bake et répartition par étage
        sb.AppendLine("\n--- Réglages NavMesh ---");
        foreach (var comp in Object.FindObjectsByType<MonoBehaviour>())
            if (comp.GetType().Name == "NavMeshSurface")
            {
                var id = (int)comp.GetType().GetProperty("agentTypeID").GetValue(comp);
                var set = NavMesh.GetSettingsByID(id);
                sb.AppendLine($"Surface {comp.name} : rayon {set.agentRadius}, hauteur {set.agentHeight}, marche {set.agentClimb}, pente {set.agentSlope}");
            }
        var tri = NavMesh.CalculateTriangulation();
        var bands = new SortedDictionary<int, int>();
        foreach (var v in tri.vertices) { int k = Mathf.RoundToInt(v.y / 3f); bands.TryGetValue(k, out int n); bands[k] = n + 1; }
        sb.AppendLine($"Triangles : {tri.indices.Length / 3}");
        foreach (var kv in bands) sb.AppendLine($"  étage y≈{kv.Key * 3} m : {kv.Value} sommets");

        sb.AppendLine("\n--- Escaliers (colliders) ---");
        var seen = new HashSet<string>();
        foreach (var col in Object.FindObjectsByType<Collider>())
        {
            string n = col.name.ToLower();
            if (!(n.Contains("escalier") || n.Contains("marche") || n.Contains("stair"))) continue;
            string pn = col.transform.parent != null ? col.transform.parent.name : "";
            string k = $"{pn}/{col.name} {col.GetType().Name}";
            if (seen.Count < 25 && seen.Add(k)) sb.AppendLine($"  {k} bounds centre {col.bounds.center:F1} taille {col.bounds.size:F1}");
        }

        sb.AppendLine("\n--- Escalier RDC -> étage 1 : points du NavMesh le long des marches ---");
        for (int i = 1; i <= 16; i++)
        {
            Transform m = null;
            foreach (var t in Object.FindObjectsByType<Transform>())
                if (t.name == $"Marche_{i:00}" && t.parent != null && t.parent.name == "Escalier_RDC_Etage1") m = t;
            if (m == null) continue;
            var col = m.GetComponent<Collider>();
            Vector3 top = col != null ? new Vector3(col.bounds.center.x, col.bounds.max.y, col.bounds.center.z) : m.position;
            bool on = NavMesh.SamplePosition(top, out var h, .6f, NavMesh.AllAreas);
            sb.AppendLine($"  marche {i:00} haut y={top.y:F2} z={top.z:F2} : {(on ? $"NavMesh à y={h.position.y:F2} (écart {Vector3.Distance(h.position, top):F2})" : "PAS de NavMesh")}");
        }
        {
            Vector3 a0 = new Vector3(1.7f, 0f, -5.0f), a1 = new Vector3(1.7f, 3f, 0f);
            bool sa = NavMesh.SamplePosition(a0, out var ha, 1.5f, NavMesh.AllAreas), sb2 = NavMesh.SamplePosition(a1, out var hb, 1.5f, NavMesh.AllAreas);
            sb.AppendLine($"bas {sa} {(sa ? ha.position.ToString("F2") : "")} haut {sb2} {(sb2 ? hb.position.ToString("F2") : "")}");
            if (sa && sb2)
            {
                var p = new NavMeshPath();
                NavMesh.CalculatePath(ha.position, hb.position, NavMesh.AllAreas, p);
                sb.AppendLine($"chemin bas->haut : {p.status}, coins : {string.Join(" ", System.Array.ConvertAll(p.corners, c => c.ToString("F1")))}");
            }
        }

        sb.AppendLine("\n--- Chemin départ -> bas de l'escalier RDC/E1 ---");
        foreach (var dest in new[] { new Vector3(1.7f, 0f, -5.0f), new Vector3(1.7f, 0f, -6.5f), new Vector3(1.7f, 0f, -9f), new Vector3(0f, 0f, -12f) })
        {
            if (!NavMesh.SamplePosition(start, out var s0, 3f, NavMesh.AllAreas) || !NavMesh.SamplePosition(dest, out var d0, 1.5f, NavMesh.AllAreas)) { sb.AppendLine($"vers {dest} : hors NavMesh"); continue; }
            var p = new NavMeshPath();
            NavMesh.CalculatePath(s0.position, d0.position, NavMesh.AllAreas, p);
            sb.AppendLine($"vers {d0.position:F1} : {p.status}, {p.corners.Length} coins : {string.Join(" ", System.Array.ConvertAll(p.corners, c => c.ToString("F1")))}");
        }
        foreach (var d in doors)
            if (d.name.Contains("Entree_vers_Etage1") || d.name.Contains("Jardin_vers_Entree"))
                sb.AppendLine($"porte {d.name} pos {d.transform.position:F2} avant {d.transform.forward:F1} verrouillée={d.IsLocked} zone={(d.zone != null ? d.zone.zoneId : "-")}");


        sb.AppendLine("\n--- Colliders dans l'embrasure de la porte d'entrée et près de (10.3,-3.1) ---");
        foreach (var (label, c0, half) in new[] { ("porte entrée", new Vector3(0f, 1.1f, -7f), new Vector3(.45f, 1.0f, .6f)), ("est (10.3,-3.1)", new Vector3(10.3f, 1.1f, -3.1f), new Vector3(.5f, 1.0f, .5f)) })
            foreach (var col in Physics.OverlapBox(c0, half, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
                sb.AppendLine($"  {label} : {(col.transform.parent != null ? col.transform.parent.name + "/" : "")}{col.name} {col.GetType().Name} bounds {col.bounds.center:F2} taille {col.bounds.size:F2}");


        sb.AppendLine("\n--- Du haut de l'escalier vers l'étage 1 ---");
        {
            Transform sp = null;
            foreach (var z in zones) foreach (var t in z.spawnPoints) if (t != null && t.name == "SP_Palier1_01") sp = t;
            NavMesh.SamplePosition(new Vector3(1.7f, 3f, 0f), out var top, 1.5f, NavMesh.AllAreas);
            sb.AppendLine($"haut de l'escalier {top.position:F2}, SP_Palier1_01 en {(sp != null ? sp.position.ToString("F2") : "?")}");
            if (sp != null && NavMesh.SamplePosition(sp.position, out var spm, 2f, NavMesh.AllAreas))
            {
                var p = new NavMeshPath();
                NavMesh.CalculatePath(top.position, spm.position, NavMesh.AllAreas, p);
                sb.AppendLine($"échantillon palier {spm.position:F2} : {p.status}, coins : {string.Join(" ", System.Array.ConvertAll(p.corners, c => c.ToString("F1")))}");
            }
            for (float z = -1f; z <= 3f; z += .5f)
            {
                bool on = NavMesh.SamplePosition(new Vector3(1.7f, 3f, z), out var h, .4f, NavMesh.AllAreas);
                sb.AppendLine($"  (1.7, 3, {z:F1}) : {(on ? "NavMesh y=" + h.position.y.ToString("F2") : "vide")}");
            }
        }


        sb.AppendLine("\n--- Carte de l'étage 1 autour de l'escalier (. = NavMesh, # = collider à 1 m, espace = vide) x -3..4, z -6..2 ---");
        for (float zz = 2f; zz >= -6f; zz -= .25f)
        {
            var line = new System.Text.StringBuilder($"z={zz,5:F2} ");
            for (float xx = -3f; xx <= 4f; xx += .25f)
            {
                bool wall = Physics.CheckBox(new Vector3(xx, 3.9f, zz), new Vector3(.1f, .3f, .1f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
                bool nav = NavMesh.SamplePosition(new Vector3(xx, 3.05f, zz), out var hh, .25f, NavMesh.AllAreas) && Mathf.Abs(hh.position.y - 3.05f) < .3f;
                line.Append(wall ? '#' : nav ? '.' : ' ');
            }
            sb.AppendLine(line.ToString());
        }


        sb.AppendLine("\n--- Sondes de connexion à l'étage 1 ---");
        var probes = new (string, Vector3, Vector3)[] {
            ("couloir -> palier", new Vector3(0f,3.05f,.5f), new Vector3(0f,3.05f,-3f)),
            ("palier est -> couloir", new Vector3(1.7f,3.05f,.5f), new Vector3(0f,3.05f,.5f)),
            ("palier est -> palier est bande", new Vector3(1.7f,3.05f,.5f), new Vector3(1.7f,3.05f,0f)),
            ("marche 15 -> landing", new Vector3(1.7f,2.95f,-.3f), new Vector3(1.7f,3.05f,.5f)),
            ("marche 12 -> landing", new Vector3(1.7f,2.5f,-1.2f), new Vector3(1.7f,3.05f,.5f)),
            ("RDC bas escalier -> landing", new Vector3(1.7f,0f,-5f), new Vector3(1.7f,3.05f,.5f)),
        };
        foreach (var (n, a, b) in probes)
        {
            bool sa = NavMesh.SamplePosition(a, out var ha, .6f, NavMesh.AllAreas), sb3 = NavMesh.SamplePosition(b, out var hb, .6f, NavMesh.AllAreas);
            if (!sa || !sb3) { sb.AppendLine($"  {n} : point hors NavMesh ({sa},{sb3})"); continue; }
            var pp = new NavMeshPath();
            NavMesh.CalculatePath(ha.position, hb.position, NavMesh.AllAreas, pp);
            sb.AppendLine($"  {n} : {pp.status} {ha.position:F2} -> {hb.position:F2}, {pp.corners.Length} coins, dernier {(pp.corners.Length>0?pp.corners[pp.corners.Length-1].ToString("F2"):"-")}");
        }


        sb.AppendLine("\n--- Colliders près du haut de l'escalier ---");
        foreach (var col in Physics.OverlapBox(new Vector3(1.7f, 3.4f, .1f), new Vector3(.7f, .6f, .5f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
            sb.AppendLine($"  {(col.transform.parent != null ? col.transform.parent.name + "/" : "")}{col.name} {col.GetType().Name} centre {col.bounds.center:F2} min {col.bounds.min:F2} max {col.bounds.max:F2}");


        sb.AppendLine("\n--- Connexion bas -> haut de chaque escalier ---");
        foreach (var st in Object.FindObjectsByType<Transform>())
        {
            if (!st.name.StartsWith("Escalier_")) continue;
            var cols = st.GetComponentsInChildren<BoxCollider>();
            if (cols.Length < 3) continue;
            System.Array.Sort(cols, (x, y) => x.bounds.max.y.CompareTo(y.bounds.max.y));
            Bounds lo = cols[0].bounds, hi = cols[cols.Length - 1].bounds;
            Vector3 dir = new Vector3(hi.center.x - lo.center.x, 0, hi.center.z - lo.center.z).normalized;
            Vector3 below = new Vector3(lo.center.x, lo.max.y, lo.center.z) - dir * .9f;
            Vector3 above = new Vector3(hi.center.x, hi.max.y, hi.center.z) + dir * .9f;
            below.y = lo.max.y - .2f; above.y = hi.max.y + .05f;
            bool a = NavMesh.SamplePosition(below, out var ha, 1f, NavMesh.AllAreas), b = NavMesh.SamplePosition(above, out var hb, 1f, NavMesh.AllAreas);
            if (!a || !b) { sb.AppendLine($"  {st.name} : extrémité hors NavMesh (bas {a} {below:F1}, haut {b} {above:F1})"); continue; }
            var pp = new NavMeshPath();
            NavMesh.CalculatePath(ha.position, hb.position, NavMesh.AllAreas, pp);
            sb.AppendLine($"  {st.name} : {pp.status}  bas {ha.position:F2} haut {hb.position:F2}  dernier coin {(pp.corners.Length>0?pp.corners[pp.corners.Length-1].ToString("F2"):"-")}");
        }


        sb.AppendLine("\n--- NavMesh.Raycast le long du palier ---");
        foreach (var (a0, b0) in new[] { (new Vector3(1.7f,3.05f,-.3f), new Vector3(1.7f,3.05f,.6f)), (new Vector3(1.7f,3.05f,.6f), new Vector3(1.7f,3.05f,-.3f)), (new Vector3(1.7f,3.05f,.6f), new Vector3(0f,3.05f,.6f)), (new Vector3(1.4f,3.05f,.1f), new Vector3(1.4f,3.05f,.5f)), (new Vector3(2.0f,3.05f,.1f), new Vector3(2.0f,3.05f,.5f)) })
        {
            NavMesh.SamplePosition(a0, out var sa0, .5f, NavMesh.AllAreas); NavMesh.SamplePosition(b0, out var sb0, .5f, NavMesh.AllAreas);
            bool blocked = NavMesh.Raycast(sa0.position, sb0.position, out var rh, NavMesh.AllAreas);
            sb.AppendLine($"  {sa0.position:F2} -> {sb0.position:F2} : {(blocked ? "bord en " + rh.position.ToString("F2") : "libre")}");
        }


        sb.AppendLine("\n--- Colliders au-dessus du palier (y 3.1..5.2, z -0.1..0.4) ---");
        foreach (var col in Physics.OverlapBox(new Vector3(1.7f, 4.15f, .15f), new Vector3(.6f, 1.05f, .25f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
            sb.AppendLine($"  {(col.transform.parent != null ? col.transform.parent.name + "/" : "")}{col.name} {col.GetType().Name} min {col.bounds.min:F2} max {col.bounds.max:F2}");
        sb.AppendLine("--- et à y 2.9..3.1 ---");
        foreach (var col in Physics.OverlapBox(new Vector3(1.7f, 3.0f, .15f), new Vector3(.6f, .1f, .25f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
            sb.AppendLine($"  {(col.transform.parent != null ? col.transform.parent.name + "/" : "")}{col.name} {col.GetType().Name} min {col.bounds.min:F2} max {col.bounds.max:F2}");


        sb.AppendLine("\n--- Fuite du NavMesh à travers le mur de la cage (x=1.0) à z=-3.9 ---");
        for (float xx = .4f; xx <= 1.7f; xx += .1f)
        {
            bool on = NavMesh.SamplePosition(new Vector3(xx, .3f, -3.9f), out var hh, .35f, NavMesh.AllAreas);
            sb.AppendLine($"  x={xx:F1} : {(on ? "NavMesh y=" + hh.position.y.ToString("F2") : "vide")}");
        }
        {
            NavMesh.SamplePosition(new Vector3(.5f, 0f, -3.9f), out var l0, .5f, NavMesh.AllAreas);
            NavMesh.SamplePosition(new Vector3(1.47f, .6f, -3.9f), out var l1, .5f, NavMesh.AllAreas);
            var lp = new NavMeshPath(); NavMesh.CalculatePath(l0.position, l1.position, NavMesh.AllAreas, lp);
            sb.AppendLine($"chemin ouest->escalier : {lp.status} {string.Join(" ", System.Array.ConvertAll(lp.corners, c => c.ToString("F1")))}");
        }

        string root = Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));
        Directory.CreateDirectory(Path.Combine(root, "Tests"));
        File.WriteAllText(Path.Combine(root, "Tests", "diag_navmesh.txt"), sb.ToString());
        Debug.Log("[DIAG] écrit");
        EditorApplication.Exit(0);
    }
}
