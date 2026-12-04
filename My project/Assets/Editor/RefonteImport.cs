using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Applique la refonte graphique faite dans Blender (Blender/scene_unity/scripts) sur une COPIE de la scène Maison.
// La scène d'origine n'est jamais modifiée. Données : Assets/Refonte/Maison_Refonte.gltf + refonte_layout.json
public static class RefonteImport
{
    const string Dossier = "Assets/Refonte";
    const string SceneSource = "Assets/Scenes/Maison_Blockout.unity";   // blockout d'origine, jamais modifié
    const string SceneCopie = "Assets/Scenes/Maison.unity";            // scène du jeu, régénérée à chaque application

    [Serializable] class Original { public string path; public float[] pos0; public bool remplace; public string nom; public float[] pos; public float[] fwd; public float[] up; public float[] mult; }
    [Serializable] class Prop { public string fbx; public string nom; public float[] pos; public float[] fwd; public float[] up; public float echelle; public float hauteur; public string collision; }
    [Serializable] class Collision { public string nom; public string type; }
    [Serializable] class Attache { public string nom; public string path; public float[] pos0; }
    [Serializable] class Layout { public Original[] originaux; public string[] supprimes; public Prop[] props; public Collision[] collisions; public Attache[] attaches; }

    static Vector3 V(float[] a) => new Vector3(a[0], a[1], a[2]);

    [MenuItem("Horreur/Refonte/Appliquer (régénère Maison depuis Maison_Blockout)")]
    public static void Appliquer()
    {
        var json = Path.Combine(Dossier, "refonte_layout.json");
        if (!File.Exists(json)) { Debug.LogError("[Refonte] " + json + " introuvable : lancer export_unity.py dans Blender."); return; }
        var L = JsonUtility.FromJson<Layout>(File.ReadAllText(json));

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var src = EditorSceneManager.OpenScene(SceneSource, OpenSceneMode.Single);
        EditorSceneManager.SaveScene(src, SceneCopie, true);
        var scene = EditorSceneManager.OpenScene(SceneCopie, OpenSceneMode.Single);
        var racines = scene.GetRootGameObjects();

        // 1) éléments du blockout retirés (arbres en boules, anciennes clôtures, anciens sols du jardin...)
        int nSup = 0;
        foreach (var p in L.supprimes ?? new string[0])
            foreach (var g in TrouverTous(racines, p)) { g.SetActive(false); nSup++; }

        // 2) déplacements + 3) originaux remplacés par le glTF : rendu masqué, collisions gardées
        var garder = new HashSet<string>();   // noms Blender des copies à ne pas afficher (l'original a un script de jeu)
        int nDep = 0, nMasque = 0;
        // on retrouve d'abord tous les objets (positions d'origine), puis on applique : un parent déplacé ne trompe pas la recherche
        var cibles = (L.originaux ?? new Original[0]).OrderBy(e => e.path.Count(c => c == '/'))
            .Select(e => (e, g: Trouver(racines, e.path, V(e.pos0)))).Where(x => x.g != null).ToList();
        foreach (var (e, g) in cibles)
        {
            // facteur absurde (ex. x65 sur un pied de chaise cassée pris pour la chaise entière) : on laisse l'objet d'origine
            if (e.mult != null && e.mult.Length == 3 && Mathf.Max(e.mult[0], e.mult[1], e.mult[2]) > 4f) continue;
            if (e.pos != null && e.pos.Length == 3)
            {
                g.transform.SetPositionAndRotation(V(e.pos), Quaternion.LookRotation(V(e.fwd), V(e.up)));
                nDep++;
            }
            if (e.mult != null && e.mult.Length == 3)   // meuble écrasé par l'ancien habillage : taille réelle rétablie
                AppliquerMult(g.transform, V(e.mult));
            if (e.remplace)
            {
                bool script = g.GetComponents<MonoBehaviour>().Any(m => m != null && !(m.GetType().Namespace ?? "").StartsWith("UnityEngine"));
                if (script) { garder.Add(e.nom); continue; }
                foreach (var r in g.GetComponents<Renderer>()) { r.enabled = false; nMasque++; }
            }
        }

        // 4) nouveaux visuels
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Path.Combine(Dossier, "Maison_Refonte.gltf"));
        if (asset == null) { Debug.LogError("[Refonte] Maison_Refonte.gltf non importé (paquet UnityGLTF ?)."); return; }
        var visuels = (GameObject)PrefabUtility.InstantiatePrefab(asset);
        PrefabUtility.UnpackPrefabInstance(visuels, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        visuels.name = "Refonte_Visuels";
        var cols = (L.collisions ?? new Collision[0]).ToDictionary(c => c.nom, c => c.type);
        int nCol = 0;
        foreach (var t in visuels.GetComponentsInChildren<Transform>(true))
        {
            if (garder.Contains(t.name)) foreach (var r in t.GetComponents<Renderer>()) r.enabled = false;
            if (cols.TryGetValue(t.name, out var type) && t.GetComponent<MeshFilter>()) { AjouterCollision(t.gameObject, type); nCol++; }
            GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.NavigationStatic
                | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic | StaticEditorFlags.ContributeGI);
        }

        // poignées et gonds : rangés sous le battant de leur porte (ils suivent l'ouverture)
        var parNom = visuels.GetComponentsInChildren<Transform>(true).GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First());
        foreach (var a in L.attaches ?? new Attache[0])
        {
            var battant = Trouver(racines, a.path, V(a.pos0));
            if (battant != null && parNom.TryGetValue(a.nom, out var t))
            {
                t.SetParent(battant.transform, true);
                // un objet statique est fusionné au décor au lancement et ne suit plus la charnière : la porte resterait fermée à l'écran
                foreach (var x in t.GetComponentsInChildren<Transform>(true)) GameObjectUtility.SetStaticEditorFlags(x.gameObject, 0);
            }
        }

        // 5) props du projet (modèles déjà importés dans Assets/Props, matériaux URP compris)
        var racineProps = new GameObject("Refonte_Props").transform;
        int nProps = 0;
        var manquants = new HashSet<string>();
        foreach (var p in L.props ?? new Prop[0])
        {
            var modele = AssetDatabase.LoadAssetAtPath<GameObject>(p.fbx);
            if (modele == null) { manquants.Add(p.fbx); continue; }
            var go = InstancierProp(modele, racineProps, p.nom, V(p.pos), Quaternion.LookRotation(V(p.fwd), V(p.up)), p.echelle, p.hauteur);
            var b = Englobante(go);
            if (p.nom.StartsWith("Papier_Peint_Lambeaux")) PlaquerAuMur(go, 0.3f);
            // collisions : seulement les objets qui doivent arrêter le joueur. Les petits objets (< 35 cm : papiers, livres, rats,
            // bouteilles...) et la déco murale n'en ont aucune, sinon le joueur bute dessus ou flotte au-dessus.
            bool bloque = (p.collision == "boite" || p.collision == "tronc" || p.collision == "sol") && b.size.y >= 0.35f;
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) c.enabled = bloque;
            if (bloque) AjouterCollision(go, p.collision);
            nProps++;
        }
        foreach (var m in manquants) Debug.LogWarning("[Refonte] modèle introuvable : " + m);

        // 5 bis) points d'apparition (photos, clés, objets...) recouverts par un meuble : déplacés au plus près, sur le même sol
        Physics.SyncTransforms();
        int nSp = 0, nSpBloques = 0;
        foreach (var t in scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)))
        {
            if (!t.name.StartsWith("SP_") || t.parent == null || !EstSousPoints(t)) continue;
            if (Libre(t.position)) continue;
            Vector3 trouve = t.position; bool ok = false;
            for (float r = .4f; r <= 3f && !ok; r += .2f)
                for (int k = 0; k < 16 && !ok; k++)
                {
                    float a = k * Mathf.PI / 8f;
                    var q = t.position + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * r;
                    // même étage : du sol sous le point, sans traverser un mur
                    if (!Physics.Raycast(q + Vector3.up * .6f, Vector3.down, out var h, 1.2f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    // pas de l'autre côté d'un mur : ligne libre à 1,9 m (au-dessus des meubles, sous le plafond)
                    if (Physics.Linecast(t.position + Vector3.up * 1.9f, q + Vector3.up * 1.9f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    q.y = h.point.y;
                    if (Mathf.Abs(q.y - t.position.y) < .3f && Libre(q)) { trouve = q; ok = true; }
                }
            if (ok) { t.position = trouve; nSp++; } else nSpBloques++;
        }
        Debug.Log($"[Refonte] points d'apparition dégagés : {nSp}, encore bloqués : {nSpBloques}");

        Corriger();

        // 6) NavMesh (NavMeshSurface du paquet AI Navigation, s'il est utilisé)
        var typeSurface = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("Unity.AI.Navigation.NavMeshSurface")).FirstOrDefault(t => t != null);
        if (typeSurface != null)
            foreach (var s in UnityEngine.Object.FindObjectsByType(typeSurface))
                typeSurface.GetMethod("BuildNavMesh")?.Invoke(s, null);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log($"[Refonte] {SceneCopie} : {nSup} désactivés, {nDep} déplacés, {nMasque} rendus masqués, {nProps} props, {nCol} collisions ajoutées.");
    }

    // Défauts trouvés en visitant la maison (audit du 01/12/2026). Rejouable sur la scène ouverte.
    [MenuItem("Horreur/Refonte/Corriger les défauts (scène ouverte)")]
    public static void Corriger()
    {
        var racine = GameObject.Find("Refonte_Props");
        if (racine == null) { Debug.LogWarning("[Refonte] Refonte_Props introuvable."); return; }
        Physics.SyncTransforms();
        // L'auvent du porche est plus bas que le monstre (2 m) : sans cette exclusion, le NavMesh n'a plus de trou devant la porte d'entrée
        // et le monstre fait le tour de la maison. Le joueur, lui, passe dessous (collision exacte).
        foreach (var t in UnityEngine.Object.FindObjectsByType<Transform>().Where(t => t.name == "Auvent_Bois"))
        {
            var mod = t.GetComponent<Unity.AI.Navigation.NavMeshModifier>() ?? t.gameObject.AddComponent<Unity.AI.Navigation.NavMeshModifier>();
            mod.ignoreFromBuild = true;
        }
        // Fente de 10 cm entre la dernière marche et la dalle de l'étage : le NavMesh la prend pour un précipice et
        // coupe le haut de l'escalier (le monstre ne pouvait pas monter). On la comble avec un raccord invisible.
        int nRaccord = 0;
        foreach (var esc in UnityEngine.Object.FindObjectsByType<Transform>().Where(t => t.name.StartsWith("Escalier_")).ToList())
        {
            if (esc.Find("Raccord_Escalier") != null) continue;
            var marches = esc.GetComponentsInChildren<BoxCollider>().OrderBy(c => c.bounds.max.y).ToList();
            if (marches.Count < 3) continue;
            Bounds haut = marches[marches.Count - 1].bounds, bas = marches[0].bounds;
            Vector3 dir = new Vector3(haut.center.x - bas.center.x, 0f, haut.center.z - bas.center.z).normalized;
            if (Mathf.Abs(dir.z) < .7f) continue;   // escaliers le long de l'axe Z uniquement (tous ceux de la maison)
            float sens = Mathf.Sign(dir.z);
            foreach (var dalle in UnityEngine.Object.FindObjectsByType<BoxCollider>().Where(c => c.name.StartsWith("Dalle")))
            {
                Bounds d = dalle.bounds;
                if (Mathf.Abs(d.max.y - haut.max.y) > .03f || haut.center.x < d.min.x || haut.center.x > d.max.x) continue;
                float bordMarche = sens > 0 ? haut.max.z : haut.min.z;
                float bordDalle = sens > 0 ? d.min.z : d.max.z;
                float fente = (bordDalle - bordMarche) * sens;
                if (fente <= .005f || fente > .5f) continue;
                var r = new GameObject("Raccord_Escalier");
                r.transform.SetParent(esc, true);
                var bc = r.AddComponent<BoxCollider>();
                r.transform.position = new Vector3(haut.center.x, haut.max.y - .1f, (bordMarche + bordDalle) / 2f);
                r.transform.rotation = Quaternion.identity;
                bc.size = new Vector3(haut.size.x, .2f, fente + .1f);
                nRaccord++;
                break;
            }
        }
        if (nRaccord > 0) Physics.SyncTransforms();
        Debug.Log($"[Refonte] raccords d'escalier ajoutés : {nRaccord}");
        var props = racine.transform.Cast<Transform>().Where(t => t.gameObject.activeSelf).ToList();
        // meubles du blockout encore affichés (ils portent les collisions et parfois un script : on garde ceux-là)
        var modeles = UnityEngine.Object.FindObjectsByType<Transform>()
            .Where(t => t.name.StartsWith("Modele_") && t.gameObject.activeInHierarchy && t.root.name != "Zone_Jardin"
                        && t.GetComponentsInChildren<Renderer>().Any(r => r.enabled)).ToList();
        int nLustre = 0, nMasque = 0, nMonte = 0, nReleve = 0, nOrphelin = 0;

        // 0) props exportés 20 cm sous le plancher (malles, tonneaux, cartons...) : reposés sur la dalle
        foreach (var p in props)
        {
            var b = Englobante(p.gameObject);
            var propres = p.GetComponentsInChildren<Collider>(true);
            var sol = Physics.RaycastAll(new Vector3(b.center.x, b.min.y + 0.3f, b.center.z), Vector3.down, 0.6f, ~0, QueryTriggerInteraction.Ignore)
                .Where(h => !propres.Contains(h.collider)).OrderBy(h => h.distance).FirstOrDefault();
            if (sol.collider == null || !sol.collider.name.StartsWith("Dalle")) continue;
            float enfonce = sol.point.y - b.min.y;
            if (enfonce > 0.15f && enfonce < 0.25f) { p.position += Vector3.up * enfonce; nReleve++; }
        }
        Physics.SyncTransforms();

        foreach (var p in props)
        {
            var b = Englobante(p.gameObject);
            // 1) lustres exportés au niveau du sol : accrochés au plafond
            if (p.name.StartsWith("Lustre"))
            {
                if (Physics.Raycast(b.center, Vector3.up, out var h, 4f, ~0, QueryTriggerInteraction.Ignore) && h.point.y - b.max.y > 0.1f)
                { p.position += Vector3.up * (h.point.y - 0.02f - b.max.y); nLustre++; }
                continue;
            }
            // 2) même grand meuble que celui du blockout, juste à côté (ex. deux coiffeuses collées) : la copie est retirée
            var src = PrefabUtility.GetCorrespondingObjectFromOriginalSource(p.gameObject);
            if (src != null && b.size.y > 1f && modeles.Any(m => PrefabUtility.GetCorrespondingObjectFromOriginalSource(m.gameObject) == src
                    && Horiz(Englobante(m.gameObject).center - b.center) < 1.6f && Mathf.Abs(Englobante(m.gameObject).center.y - b.center.y) < 1f))
            { p.gameObject.SetActive(false); nMasque++; continue; }
            // 3) objet mural enfoncé dans un meuble (trophée dans la bibliothèque, tresses dans le vaisselier...) :
            //    remonté au-dessus du meuble s'il reste sous le plafond, sinon retiré
            if (b.size.y < 0.3f) continue;
            var dedans = modeles.Where(m => !m.name.StartsWith("Modele_PH_Tableau"))   // tableaux provisoires : étape 4
                .SelectMany(m => m.GetComponentsInChildren<MeshRenderer>()).Where(r => r.enabled && r.bounds.size.y > 0.3f)
                .Select(r => r.bounds).Where(m => Recouvre(b, m) > 0.25f).ToList();
            if (dedans.Count == 0) continue;
            float haut = dedans.Max(m => m.max.y) + 0.05f;
            float plafond = Physics.Raycast(new Vector3(b.center.x, b.min.y + 0.05f, b.center.z), Vector3.up, out var hp, 4f, ~0, QueryTriggerInteraction.Ignore) ? hp.point.y : b.max.y;
            bool mural = Physics.Raycast(b.center, -p.forward, 1f) || Physics.Raycast(b.center, p.forward, 1f) || Physics.Raycast(b.center, p.right, 1f) || Physics.Raycast(b.center, -p.right, 1f);
            if (mural && haut + b.size.y < plafond - 0.05f) { p.position += Vector3.up * (haut - b.min.y); nMonte++; }
            else { p.gameObject.SetActive(false); nMasque++; }
        }

        // 4) tableau provisoire du blockout accroché sur une fenêtre condamnée de la refonte : tableau masqué
        var fenetres = props.Where(t => t.gameObject.activeSelf && t.name.StartsWith("Fenetre_Condamnee")).Select(t => Englobante(t.gameObject)).ToList();
        foreach (var m in modeles.Where(t => t.name.StartsWith("Modele_PH_Tableau")))
            if (fenetres.Any(f => Recouvre(Englobante(m.gameObject), f) > 0.25f))
            { foreach (var r in m.GetComponentsInChildren<Renderer>()) r.enabled = false; nMasque++; }

        // 4 bis) petit objet plat (couverts, assiettes) dont le meuble porteur a été retiré ou masqué : il flotterait, on le retire
        var visibles = UnityEngine.Object.FindObjectsByType<Renderer>().Where(r => r.enabled && r.gameObject.activeInHierarchy).ToList();
        foreach (var p in props.Where(t => t.gameObject.activeSelf))
        {
            var b = Englobante(p.gameObject);
            if (b.size.y >= 0.15f) continue;
            bool porte = visibles.Any(r => !r.transform.IsChildOf(p) && Mathf.Abs(r.bounds.max.y - b.min.y) < 0.06f
                && b.center.x >= r.bounds.min.x && b.center.x <= r.bounds.max.x && b.center.z >= r.bounds.min.z && b.center.z <= r.bounds.max.z);
            if (!porte) { p.gameObject.SetActive(false); nOrphelin++; }
        }

        // 5) vitres : le verre glTF arrive en opaque (plaques grises) -> verre sale transparent du projet
        int nVitre = 0;
        var verre = AssetDatabase.LoadAssetAtPath<Material>(Path.Combine(Dossier, "Verre_Sale_Transparent.mat"));
        if (verre != null)
            foreach (var r in UnityEngine.Object.FindObjectsByType<MeshRenderer>())
                if (r.sharedMaterial != null && r.sharedMaterial.name == "Verre_Sale") { r.sharedMaterial = verre; nVitre++; }

        EditorSceneManager.MarkSceneDirty(racine.scene);
        Debug.Log($"[Refonte] corrections : {nVitre} vitres transparentes, {nLustre} lustres accrochés, {nMonte} objets muraux remontés, {nMasque} doublons/objets encastrés retirés, "
            + $"{nReleve} props enfoncés reposés au sol, {nOrphelin} petits objets sans support retirés.");
        AmenagementPieces.Appliquer();   // corrections pièce par pièce (audit du 02/12/2026)
    }

    // Pose un modèle du projet : milieu de sa base en « pos », orientation « rot » (repère Blender converti), hauteur recalée
    public static GameObject InstancierProp(GameObject modele, Transform parent, string nom, Vector3 pos, Quaternion rot, float echelle, float hauteur)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(modele, parent);
        go.name = nom;
        // le FBX venu de Blender porte une rotation de racine (Z-haut -> Y-haut) : on la garde, sinon l'objet est couché
        var r0 = modele.transform.localRotation;
        // pivot : dans Blender le modèle est posé par le milieu de sa base ; on mesure la base réelle du FBX
        go.transform.SetPositionAndRotation(Vector3.zero, r0);
        go.transform.localScale = Vector3.Scale(modele.transform.localScale, Vector3.one * (echelle > 0 ? echelle : 1f));
        var b = Englobante(go);
        // certains FBX du projet n'ont pas la même taille que le modèle Blender : on recale sur la hauteur réelle
        if (hauteur > 0.01f && b.size.y > 0.01f && Mathf.Abs(hauteur / b.size.y - 1f) > 0.08f)
        {
            go.transform.localScale *= hauteur / b.size.y;
            b = Englobante(go);
        }
        var pied = new Vector3(b.center.x, b.min.y, b.center.z);
        go.transform.SetPositionAndRotation(pos - rot * pied, rot * r0);
        return go;
    }

    static float Horiz(Vector3 v) => new Vector2(v.x, v.z).magnitude;

    // part du plus petit des deux volumes occupée par l'autre
    static float Recouvre(Bounds a, Bounds b)
    {
        if (!a.Intersects(b)) return 0f;
        var d = Vector3.Min(a.max, b.max) - Vector3.Max(a.min, b.min);
        float va = a.size.x * a.size.y * a.size.z, vb = b.size.x * b.size.y * b.size.z;
        return d.x * d.y * d.z / Mathf.Max(1e-6f, Mathf.Min(va, vb));
    }

    // Un maillage fusionné dans Blender garde le repère de sa première pièce (aiguille, antenne... inclinée).
    // Une échelle par axe dans ce repère penché étire l'objet en biais (horloge en diagonale, télé déformée) :
    // dans ce cas on applique la même échelle sur les 3 axes (volume conservé) et on garde le bas de l'objet au même niveau.
    static void AppliquerMult(Transform t, Vector3 mult)
    {
        // droit : t a un axe vertical et aucune pièce visible n'est penchée de plus de 15° (télé, horloge).
        // Un meuble simplement tourné dans la pièce, ou au corps à peine incliné dans le FBX, garde ses proportions par axe.
        bool Debout(Transform x, float cos) => new[] { x.right, x.up, x.forward }.Any(a => Mathf.Abs(a.y) > cos);
        bool droit = Debout(t, .9998f) && t.GetComponentsInChildren<Renderer>(true).All(r => Debout(r.transform, .966f));
        var s0 = t.localScale;
        t.localScale = Vector3.Scale(s0, mult);
        if (droit) return;
        float bas = BasReel(t);   // niveau voulu dans Blender
        t.localScale = s0 * Mathf.Pow(Mathf.Abs(mult.x * mult.y * mult.z), 1f / 3f);
        if (!float.IsNaN(bas)) t.position += Vector3.up * (bas - BasReel(t));
    }

    // Les lambeaux de papier peint du modèle se recourbent jusqu'à 1 m du mur (morceaux au sol compris) : on les écrase
    // contre le mur sur l'axe horizontal le plus court de l'objet, la face côté mur ne bouge pas.
    public static void PlaquerAuMur(GameObject go, float facteur)
    {
        var b = Englobante(go);
        var axe = b.size.x < b.size.z ? Vector3.right : Vector3.forward;
        // côté mur : celui où un rayon partant du centre touche un mur le plus vite
        Physics.SyncTransforms();
        float dP = Physics.Raycast(b.center, axe, out var hP, 3f, ~0, QueryTriggerInteraction.Ignore) ? hP.distance : 99f;
        float dN = Physics.Raycast(b.center, -axe, out var hN, 3f, ~0, QueryTriggerInteraction.Ignore) ? hN.distance : 99f;
        var versMur = dP < dN ? axe : -axe;
        float faceMur = Vector3.Dot(b.center + Vector3.Scale(b.extents, versMur), versMur);
        // axe local de l'objet aligné sur cet axe du monde
        var t = go.transform;
        Vector3[] loc = { t.right, t.up, t.forward };
        int i = Enumerable.Range(0, 3).OrderByDescending(k => Mathf.Abs(Vector3.Dot(loc[k], axe))).First();
        var s = t.localScale; s[i] *= facteur; t.localScale = s;
        var b2 = Englobante(go);
        t.position += versMur * (faceMur - Vector3.Dot(b2.center + Vector3.Scale(b2.extents, versMur), versMur));
    }

    // point le plus bas du maillage (les bornes du Renderer sont trop larges pour un repère penché)
    static float BasReel(Transform t)
    {
        var mf = t.GetComponent<MeshFilter>();
        if (mf == null || mf.sharedMesh == null) return float.NaN;
        float m = float.MaxValue;
        foreach (var v in mf.sharedMesh.vertices) m = Mathf.Min(m, t.TransformPoint(v).y);
        return m;
    }

    static bool EstSousPoints(Transform t)
    {
        for (var q = t.parent; q != null; q = q.parent) if (q.name == "PointsApparition") return true;
        return false;
    }

    // même critère que le test automatique (SmokeTestRunner) : rien de solide dans 30 cm autour de +50 cm, hors portes
    static bool Libre(Vector3 p)
    {
        foreach (var c in Physics.OverlapSphere(p + Vector3.up * .5f, .3f, ~0, QueryTriggerInteraction.Ignore))
            if (!c.GetComponentsInParent<MonoBehaviour>().Any(m => m != null && m.GetType().Name == "Door")) return false;
        return true;
    }

    static Bounds Englobante(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
        var b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    internal static void AjouterCollision(GameObject go, string type)
    {
        if (go.GetComponentInChildren<Collider>()) return;
        var b = Englobante(go);
        var inv = go.transform.worldToLocalMatrix;
        var centreLocal = inv.MultiplyPoint3x4(b.center);
        if (type == "sol")
        {   // collision exacte (terrain, porche, tas de débris) : le joueur marche dessus et passe dans les vides
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
                if (mf.sharedMesh) mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
            return;
        }
        if (type == "tronc")
        {   // tronc d'arbre : on passe autour, pas à travers les branches
            var c = go.AddComponent<CapsuleCollider>();
            c.direction = 1;
            c.radius = 0.3f / Mathf.Max(0.01f, go.transform.lossyScale.x);
            c.height = b.size.y / Mathf.Max(0.01f, go.transform.lossyScale.y);
            c.center = new Vector3(inv.MultiplyPoint3x4(new Vector3(go.transform.position.x, b.center.y, go.transform.position.z)).x, centreLocal.y,
                                   inv.MultiplyPoint3x4(new Vector3(go.transform.position.x, b.center.y, go.transform.position.z)).z);
        }
        else
        {
            var mf = go.GetComponent<MeshFilter>();
            if (mf && mf.sharedMesh) { go.AddComponent<BoxCollider>(); return; }   // s'ajuste au maillage
            var c = go.AddComponent<BoxCollider>();
            c.center = centreLocal;
            var s = go.transform.lossyScale;
            c.size = new Vector3(b.size.x / Mathf.Max(0.01f, Mathf.Abs(s.x)), b.size.y / Mathf.Max(0.01f, Mathf.Abs(s.y)), b.size.z / Mathf.Max(0.01f, Mathf.Abs(s.z)));
        }
    }

    // Chemin « A/B/C » : tous les objets correspondants (plusieurs frères peuvent porter le même nom)
    static List<GameObject> TrouverTous(GameObject[] racines, string chemin)
    {
        var parts = chemin.Split('/');
        var courants = racines.Where(r => r.name == parts[0]).Select(r => r.transform).ToList();
        for (int i = 1; i < parts.Length && courants.Count > 0; i++)
            courants = courants.SelectMany(t => t.Cast<Transform>().Where(c => c.name == parts[i])).ToList();
        return courants.Select(t => t.gameObject).ToList();
    }

    static GameObject Trouver(GameObject[] racines, string chemin, Vector3 pos0)
    {
        var tous = TrouverTous(racines, chemin);
        if (tous.Count == 0) return null;
        return tous.OrderBy(g => (g.transform.position - pos0).sqrMagnitude).First();   // le plus proche de la position d'origine
    }
}
