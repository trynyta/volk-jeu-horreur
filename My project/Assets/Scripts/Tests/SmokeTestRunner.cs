using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

/// <summary>
/// Test complet automatique du jeu (non-régression), à relancer à la fin de chaque étape.
/// - Dans l'éditeur : menu Horreur > Tests.
/// - En build : lancer l'exe avec  -batchmode -nographics -smoketest -smoketestReport chemin.txt
/// Simule clavier/souris, vérifie chaque mécanique et écrit un rapport (OK / ÉCHEC + diagnostics).
/// Inactif en jeu normal.
/// </summary>
public class SmokeTestRunner : MonoBehaviour
{
    public static string ReportPath;
    public static bool QuitWhenDone;
    public static event Action<string> Finished;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoStart()
    {
        var args = Environment.GetCommandLineArgs();
        if (Array.IndexOf(args, "-smoketest") < 0) return;
        int i = Array.IndexOf(args, "-smoketestReport");
        ReportPath = i >= 0 && i + 1 < args.Length ? args[i + 1] : Path.Combine(Application.persistentDataPath, "rapport_test.txt");
        QuitWhenDone = true;
        Application.targetFrameRate = 60;
        Launch();
    }

    public static SmokeTestRunner Launch()
    {
        var go = new GameObject("SmokeTestRunner");
        DontDestroyOnLoad(go); // survit à un rechargement imprévu de la scène, pour le signaler
        return go.AddComponent<SmokeTestRunner>();
    }

    private void OnSceneLoaded(UnityEngine.SceneManagement.Scene s, UnityEngine.SceneManagement.LoadSceneMode m)
    {
        if (done) return;
        Fail("La scène a été rechargée pendant le test (capture ou fin imprévue) — test interrompu");
        stack.Clear();
        Finish();
    }

    // ------------------------------------------------------------------ Moteur

    private readonly Stack<IEnumerator> stack = new Stack<IEnumerator>();
    private float waitUntil;
    private int waitFrame;
    private readonly StringBuilder report = new StringBuilder();
    private int passed, failed;
    private readonly List<string> consoleErrors = new List<string>();
    private bool done;

    private GameObject player;
    private CharacterController cc;
    private PlayerController pc;
    private Transform cam;
    private Inventory inv;
    private KeyRing ring;
    private PlayerInteractor interactor;
    private Flashlight lamp;
    private SmokeTestRefs refs;

    private void Start()
    {
        Application.logMessageReceived += OnLog;
        // Sans fenêtre (build -batchmode) : pas de focus ni de souris capturée
        GameInput.TestMode = true;
        GameManager.TestNoSceneLoad = true;
        GameManager.ReturningToMenu += OnMenuReturn;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
        Application.runInBackground = true;
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        if (Keyboard.current == null) InputSystem.AddDevice<Keyboard>();
        if (Mouse.current == null) InputSystem.AddDevice<Mouse>();
        stack.Push(All());
    }

    private void OnDestroy()
    {
        Application.logMessageReceived -= OnLog;
        GameInput.TestMode = false;
        GameManager.TestNoSceneLoad = false;
        GameManager.ReturningToMenu -= OnMenuReturn;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnLog(string msg, string stackTrace, LogType type)
    {
        if ((type == LogType.Error || type == LogType.Exception || type == LogType.Assert) && !msg.StartsWith("[TEST]"))
            consoleErrors.Add($"{type}: {msg}\n{FirstLines(stackTrace, 3)}");
    }

    private static string FirstLines(string s, int n)
    {
        if (string.IsNullOrEmpty(s)) return "";
        var lines = s.Split('\n');
        return string.Join("\n", lines, 0, Math.Min(n, lines.Length));
    }

    private void Update()
    {
        if (done) return;
        if (Time.time < waitUntil || Time.frameCount < waitFrame) return;

        for (int guard = 0; guard < 1000; guard++)
        {
            if (stack.Count == 0) { Finish(); return; }
            IEnumerator top = stack.Peek();
            bool more;
            try { more = top.MoveNext(); }
            catch (Exception e)
            {
                Fail("Exception dans le test", e.Message + "\n" + FirstLines(e.StackTrace, 4));
                stack.Pop();
                continue;
            }
            if (!more) { stack.Pop(); continue; }
            object y = top.Current;
            if (y is IEnumerator sub) { stack.Push(sub); continue; }
            if (y is float f) waitUntil = Time.time + f;
            else waitFrame = Time.frameCount + 1;
            return;
        }
    }

    private void Finish()
    {
        done = true;
        Release();
        Time.timeScale = 1f;
        report.Insert(0, $"TEST COMPLET — {DateTime.Now:yyyy-MM-dd HH:mm}  ({(Application.isEditor ? "éditeur" : "build")})\n" +
                         $"Réussis : {passed}  Échecs : {failed}  Erreurs console : {consoleErrors.Count}\n\n");
        if (consoleErrors.Count > 0)
        {
            report.AppendLine("\n--- Erreurs console ---");
            foreach (var e in consoleErrors) report.AppendLine(e);
        }
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(ReportPath));
            File.WriteAllText(ReportPath, report.ToString());
        }
        catch (Exception e) { Debug.LogWarning("[TEST] Rapport non écrit : " + e.Message); }
        Debug.Log($"[TEST] Fini : {passed} OK, {failed} échecs, {consoleErrors.Count} erreurs console → {ReportPath}");
        Finished?.Invoke(ReportPath);
        if (QuitWhenDone) Application.Quit();
    }

    private void Section(string name) => report.AppendLine($"\n== {name} ==");
    private void Pass(string name, string detail = "") { passed++; report.AppendLine($"  OK     {name} {detail}"); }
    private void Fail(string name, string detail = "") { failed++; report.AppendLine($"  ÉCHEC  {name} {detail}"); }
    private void Check(string name, bool ok, string detail = "") { if (ok) Pass(name, detail); else Fail(name, detail); }

    // ------------------------------------------------------------------ Entrées simulées

    private static void Keys(params Key[] keys) => InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(keys));
    private static void Release() { if (Keyboard.current != null) Keys(); if (Mouse.current != null) InputSystem.QueueStateEvent(Mouse.current, new MouseState()); }

    private static IEnumerator Press(Key k)
    {
        Keys(k); yield return null; yield return null;
        Keys(); yield return null; yield return null;
    }

    private static IEnumerator Click()
    {
        InputSystem.QueueStateEvent(Mouse.current, new MouseState().WithButton(MouseButton.Left, true));
        yield return null; yield return null;
        InputSystem.QueueStateEvent(Mouse.current, new MouseState());
        yield return null; yield return null;
    }

    private static IEnumerator TypeCode(string digits)
    {
        foreach (char c in digits) yield return Press(c == '0' ? Key.Digit0 : Key.Digit1 + (c - '1'));
    }

    // Le jardin a été réduit (surface / 3, refonte Blender) : les positions du jardin de ce test, écrites pour l'ancien
    // jardin de 40 m, sont ramenées dans le nouveau par la même conversion que jardin.py. Rien ne change dans la maison.
    private const float AncienJardin = 40f, NouveauJardin = 23.094f;
    private static float Remap(float v, float h) => Mathf.Abs(v) <= h ? v : Mathf.Sign(v) * (h + (Mathf.Abs(v) - h) * (NouveauJardin - h) / (AncienJardin - h));
    private static Vector3 G(Vector3 v) => new Vector3(Remap(v.x, 11f), v.y, Remap(v.z, 8f));

    // Position dans la map actuelle. Les anciennes coordonnées du jardin passent par G() AVANT l'appel (une seule conversion).
    private void Teleport(Vector3 pos, float yaw, float pitchDeg = 0f)
    {
        cc.enabled = false;
        player.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
        cc.enabled = true;
        SetPitch(pitchDeg);
        Physics.SyncTransforms();
    }

    private void SetPitch(float p)
    {
        typeof(PlayerController).GetField("pitch", BindingFlags.NonPublic | BindingFlags.Instance)?.SetValue(pc, p);
        cam.localRotation = Quaternion.Euler(p, 0, 0);
    }

    private void AimAt(Vector3 target, Vector3 from)
    {
        Teleport(from, 0f);
        Vector3 d = target - cam.position;
        float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
        float pitch = Mathf.Atan2(-d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg;
        Teleport(from, yaw, pitch);
    }

    private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0, v.z);

    private float Field(string name) => (float)typeof(PlayerController).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(pc);

    private int Count() { int n = 0; for (int i = 0; i < inv.SlotCount; i++) if (inv.GetItem(i) != null) n++; return n; }

    private GameObject Spawn(string itemId, Vector3 pos)
    {
        var data = refs != null ? refs.Item(itemId) : null;
        if (data == null || data.worldPrefab == null) { Fail($"Item de test {itemId} introuvable"); return null; }
        var go = Instantiate(data.worldPrefab, G(pos), Quaternion.identity);
        go.name = "TEST_" + itemId;
        return go;
    }

    // Trouve une place libre à ~1,3 m d'un objet d'où on le voit, s'y place et le vise
    private int lastAimIndex;

    private bool AimAtObject(GameObject go, int start = 0)
    {
        var col = go.GetComponentInChildren<Collider>();
        Vector3 target = col != null ? col.bounds.center : go.transform.position;
        // Sol sous l'objet (en ignorant l'objet lui-même : interrupteur, meuble...)
        float floorY = target.y;
        float bestY = float.MinValue;
        foreach (var h in Physics.RaycastAll(target + Vector3.up * .3f, Vector3.down, 4f, ~0, QueryTriggerInteraction.Ignore))
            if (!h.collider.transform.IsChildOf(go.transform) && h.point.y < target.y && h.point.y > bestY) { bestY = h.point.y; }
        if (bestY > float.MinValue) floorY = bestY;
        for (int i = start; i < 16; i++)
        {
            lastAimIndex = i;
            float a = i * 22.5f * Mathf.Deg2Rad;
            Vector3 from = new Vector3(target.x + Mathf.Sin(a) * 1.3f, floorY + .05f, target.z + Mathf.Cos(a) * 1.3f);
            if (Physics.CheckCapsule(from + Vector3.up * .45f, from + Vector3.up * 1.5f, .3f, ~0, QueryTriggerInteraction.Ignore)) continue;
            Vector3 eye = from + Vector3.up * 1.6f;
            if (!Physics.Raycast(eye, (target - eye).normalized, out var hit, 2.5f, ~0, QueryTriggerInteraction.Collide)) continue;
            if (!hit.collider.transform.IsChildOf(go.transform)) continue;
            AimAt(target, from);
            return true;
        }
        return false;
    }

    // Ce qui touche la capsule du joueur un peu devant lui (diagnostic)
    private string Blockers(Vector3 dir)
    {
        Vector3 feet = player.transform.position + Flat(dir).normalized * .15f;
        var cols = Physics.OverlapCapsule(feet + Vector3.up * (cc.radius + .1f), feet + Vector3.up * (cc.height - cc.radius), cc.radius + .05f, ~0, QueryTriggerInteraction.Ignore);
        var names = new List<string>();
        foreach (var c in cols)
            if (!c.transform.IsChildOf(player.transform))
                names.Add((c.transform.parent != null ? c.transform.parent.name + "/" : "") + c.name);
        return names.Count == 0 ? "(rien)" : string.Join(", ", names);
    }

    // ------------------------------------------------------------------ Tests

    private IEnumerator All()
    {
        yield return .5f;
        player = GameObject.Find("Joueur");
        Section("Mise en place");
        Check("Joueur présent", player != null);
        if (player == null) yield break;
        cc = player.GetComponent<CharacterController>();
        pc = player.GetComponent<PlayerController>();
        inv = player.GetComponent<Inventory>();
        ring = player.GetComponent<KeyRing>();
        interactor = player.GetComponent<PlayerInteractor>();
        lamp = player.GetComponentInChildren<Flashlight>();
        cam = Camera.main != null ? Camera.main.transform : null;
        refs = FindAnyObjectByType<SmokeTestRefs>();
        Check("Caméra principale", cam != null);
        Check("Références de test", refs != null);
        Check("Composants joueur", pc && inv && ring && interactor && lamp);
        // Bougie + allumette de départ (option de test temporaire) : inventaire vidé pour les tests
        if (inv != null) { inv.RemoveAt(1); inv.RemoveAt(0); }
        Check("ZoneManager", ZoneManager.Instance != null);
        Check("Pavé à code dans le HUD", CodePanel.Instance != null);
        Check("Point de visée présent", FindAnyObjectByType<Crosshair>() != null);
        Check("Joueur au sol au départ", cc.isGrounded);
        Check("Monstre absent au départ", Monster.All.Count == 0 && FindAnyObjectByType<Monster>() == null);
        var director = MonsterDirector.Instance;
        Check("Humeur du monstre tirée en début de partie", director != null && MonsterProgression.ActiveMood != null, director != null ? $"({director.Mood})" : "");
        // Tests reproductibles : humeur « Trompeur » (vitesse et ouïe normales). Chaque humeur est testée à part.
        if (director != null) director.SetMood(MonsterMood.Trompeur);
        Check("Signaux de danger présents", DangerSignals.Instance != null);
        Check("Miroirs dans la maison (au moins 6)", MirrorSurface.All.Count >= 6, $"({MirrorSurface.All.Count})");
        int lockedDoors = 0, lockedWithObstacle = 0;
        foreach (var d in FindObjectsByType<Door>())
            if (d.IsLocked) { lockedDoors++; var o = d.GetComponent<UnityEngine.AI.NavMeshObstacle>(); if (o != null && o.enabled) lockedWithObstacle++; }
        Check("Portes verrouillées = obstacles pour le monstre", lockedDoors > 0 && lockedWithObstacle == lockedDoors, $"({lockedWithObstacle}/{lockedDoors})");
        if (cam == null || refs == null) yield break;

        yield return Movement();
        yield return FlashlightTests();
        yield return InventoryTests();
        yield return DoorsAndZones();
        yield return Chests();
        yield return SpawnRules();
        yield return Rituals();
        yield return Navigation();
        yield return SoundAndAmbience();
        yield return MonsterTests(); // en dernier : captures, puis victoire
    }

    // ------------------------------------------------------------------ Étape 10

    private IEnumerator SoundAndAmbience()
    {
        Section("Étape 10 — Bruits (section 10)");
        NoiseSystem.OnNoise += OnNoise;
        lamp.SetOn(true);

        Teleport(G(new Vector3(0, .05f, -33f)), 0f);
        yield return .3f;
        noiseMax = 0f; Keys(Key.W); yield return 1.5f; Keys();
        float walk = noiseMax;
        Teleport(G(new Vector3(0, .05f, -33f)), 0f);
        yield return 3f; // endurance
        noiseMax = 0f; Keys(Key.W, Key.LeftShift); yield return 1.2f; Keys();
        float run = noiseMax;
        Teleport(G(new Vector3(0, .05f, -33f)), 0f);
        yield return .3f;
        noiseMax = 0f; Keys(Key.W, Key.C); yield return 1.5f; Keys();
        float crouch = noiseMax;
        yield return .5f;
        Check("Marche : bruit faible (entendu de près)", walk > 0f && walk <= 4f, $"(rayon {walk:F0} m)");
        Check("Course : bruit fort (entendu de loin)", run >= 12f, $"(rayon {run:F0} m)");
        Check("Accroupi < marche < course", crouch < walk && walk < run, $"({crouch:F0} < {walk:F0} < {run:F0})");

        // Planche qui craque
        var boards = FindObjectsByType<CreakyBoard>();
        Check("Planches qui craquent dans la maison", boards.Length >= 10, $"({boards.Length})");
        if (boards.Length > 0)
        {
            var b = boards[0];
            // Départ à 1,2 m de la planche, du côté libre
            Vector3 start = b.transform.position + Vector3.up * .05f;
            Vector3 dir = Vector3.forward;
            foreach (var cand in new[] { b.transform.forward, -b.transform.forward, b.transform.right, -b.transform.right })
            {
                Vector3 s = b.transform.position - cand * 1.2f + Vector3.up * .05f;
                if (!Physics.CheckCapsule(s + Vector3.up * .45f, s + Vector3.up * 1.5f, .3f, ~0, QueryTriggerInteraction.Ignore)) { start = s; dir = cand; break; }
            }
            Teleport(start, Quaternion.LookRotation(dir).eulerAngles.y);
            yield return .3f;
            noiseMax = 0f; Keys(Key.W); yield return 1.2f; Keys();
            Check("Planche qui craque : bruit moyen", noiseMax >= 6f && noiseMax <= 10f, $"(rayon {noiseMax:F0} m)");
        }

        // Porte, coffre, armoire : bruit moyen
        var door = GameObject.Find("Porte_Entree_vers_Salon").GetComponent<Door>();
        noiseMax = 0f; door.Toggle(); yield return .2f;
        Check("Ouvrir / fermer une porte : bruit moyen", noiseMax >= 6f && noiseMax <= 10f, $"(rayon {noiseMax:F0} m)");
        var chest = Instantiate(refs.chestPrefab, G(new Vector3(-30f, 0f, -36f)), Quaternion.identity).GetComponent<Chest>();
        chest.Configure(refs.Item("BoissonEndurance"), ChestTrap.None, false);
        yield return null;
        noiseMax = 0f; chest.Interact(player); yield return .2f;
        Check("Ouvrir un coffre : bruit moyen", noiseMax >= 6f && noiseMax <= 12f, $"(rayon {noiseMax:F0} m)");
        var spot = FindAnyObjectByType<HidingSpot>();
        var hiding = player.GetComponent<PlayerHiding>();
        if (spot != null && hiding != null && hiding.CanHide)
        {
            noiseMax = 0f; hiding.Hide(spot); yield return .2f;
            Check("Ouvrir une armoire / se cacher : bruit moyen", noiseMax >= 3f && noiseMax <= 10f, $"(rayon {noiseMax:F0} m)");
            hiding.Exit();
            yield return 10.5f; // cooldown
        }
        Check("Rituel : bruit très fort (testé à l'étape 5)", true);

        Section("Étape 10 — Ambiance");
        var switches = FindObjectsByType<LightSwitch>();
        Check("Un interrupteur par pièce", switches.Length >= 17, $"({switches.Length})");
        int linked = 0; bool allOff = true;
        foreach (var s in switches) { if (s.lights != null && s.lights.Length > 0 && s.lights[0] != null) linked++; if (s.IsOn) allOff = false; }
        Check("Chaque interrupteur commande la lumière de sa pièce", linked == switches.Length, $"({linked}/{switches.Length})");
        Check("Lumières éteintes au départ", allOff);
        LightSwitch sw = null;
        foreach (var s in switches) if (s.name == "Interrupteur_Salon") sw = s;
        if (sw != null)
        {
            if (AimAtObject(sw.gameObject))
            {
                yield return null; yield return null;
                noiseMax = 0f;
                yield return Press(Key.E);
                Check("E sur l'interrupteur : la lumière s'allume", sw.IsOn && sw.lights[0].enabled);
                Check("Clic de l'interrupteur : petit bruit (entendu de près)", noiseMax > 0f && noiseMax <= 4f, $"(rayon {noiseMax:F0} m)");
                yield return Press(Key.E);
                Check("E à nouveau : elle s'éteint", !sw.IsOn && !sw.lights[0].enabled);
            }
            else Fail("Viser l'interrupteur du salon");
        }
        var tv = FindAnyObjectByType<TvStatic>();
        Check("Télé allumée qui grésille", tv != null && tv.Hiss != null && tv.Hiss.isPlaying);
        var amb = FindAnyObjectByType<AmbienceController>();
        Check("Ambiance sonore (fond, grincements, cœur)", amb != null && amb.isActiveAndEnabled);
        var vol = FindAnyObjectByType<UnityEngine.Rendering.Volume>();
        bool vig = vol != null && vol.sharedProfile != null && vol.sharedProfile.Has<UnityEngine.Rendering.Universal.Vignette>();
        bool grain = vol != null && vol.sharedProfile != null && vol.sharedProfile.Has<UnityEngine.Rendering.Universal.FilmGrain>();
        Check("Nuit : vignettage sombre et léger grain", vig && grain);
        Check("Monstre : sons (pas, souffle)", monster == null || monster.GetComponent<MonsterAudio>() != null);

        Section("Demandes de l'auteur — lumière, meubles, jardin");
        Color ambient = RenderSettings.ambientLight;
        Check("Maison sombre de base (lumière ambiante très faible)", Mathf.Max(ambient.r, ambient.g, ambient.b) < .05f, $"({ambient})");
        bool bright = true;
        foreach (var s in switches) if (s.lights != null && s.lights.Length > 0 && s.lights[0] != null && s.lights[0].intensity < 2f) bright = false;
        Check("Lampe de pièce allumée = on y voit nettement mieux", bright);
        int furniture = 0, roomsFurnished = 0;
        foreach (var t in FindObjectsByType<Transform>())
        {
            if (t.parent == null || t.parent.parent == null || t.parent.parent.name != "Mobilier") continue;
            if (t.parent.childCount > 0 && t.GetSiblingIndex() == 0) roomsFurnished++;
            furniture++;
        }
        Check("Pièces remplies (meubles, objets, jouets)", furniture >= 120 && roomsFurnished >= 14, $"({furniture} objets, {roomsFurnished} pièces)");
        int trees = 0, rocks = 0;   // la refonte range ses arbres (Arbre_Mort, Foret_Mort, Sapin...) hors d'« Environnement »
        foreach (var t in FindObjectsByType<Transform>(FindObjectsInactive.Exclude))
        {
            if (t.name.StartsWith("Arbre") || t.name.StartsWith("Foret_") || t.name.StartsWith("Sapin") || t.name.StartsWith("I_")) trees++;
            if (t.name.StartsWith("Pierre_") || t.name.StartsWith("Rochers")) rocks++;
        }
        Check("Jardin : forêt et pierres", trees >= 50 && rocks >= 20, $"({trees} arbres, {rocks} pierres)");
        string missing = "";
        foreach (var n in new[] { "Portail_Avant", "Portail_Est", "Portail_Arriere", "Grillage", "Well", "Swing", "Greenhouse", "Vegetables", "Graveyard", "Car" })
            if (GameObject.Find(n) == null) missing += n + " ";
        Check("Jardin : portails, grillage, puits, balançoire, serre, potager, cimetière, voiture", missing == "", missing == "" ? "" : "manquent : " + missing);
        NoiseSystem.OnNoise -= OnNoise;
    }

    // ------------------------------------------------------------------ Étape 6

    private Monster monster;
    private float appliedChaseSpeed;

    private IEnumerator MonsterTests()
    {
        Section("Étape 6 — Monstre");
        foreach (var p in new[] { new Vector3(0, 0, -3), new Vector3(0, 3, -2), new Vector3(-6, 6, 0), new Vector3(4, -3, 0), G(new Vector3(0, 0, -25)) })
            Check($"NavMesh présent en {p}", UnityEngine.AI.NavMesh.SamplePosition(p, out _, 1f, UnityEngine.AI.NavMesh.AllAreas));
        if (monster == null) { Fail("Pas de monstre à tester (n'est pas apparu)"); yield break; }

        lamp.SetOn(false);
        var agent = monster.GetComponent<UnityEngine.AI.NavMeshAgent>();
        // Niveau réellement appliqué par le jeu (vérifié à l'étape 8), puis niveau 1 (calme) pour tester sereinement
        appliedChaseSpeed = monster.ChaseSpeed;
        // Niveau 3 (entend et court normalement) pour tester l'ouïe ; fin du temps de réveil
        if (MonsterProgression.Active != null) monster.ApplyLevel(MonsterProgression.Active.Get(3));
        monster.gameObject.SetActive(true);
        monster.Calm(0f);
        yield return null;
        Teleport(G(new Vector3(12f, .05f, -33f)), 90f);
        agent.Warp(G(new Vector3(-12f, 0f, -14f)));
        monster.transform.rotation = Quaternion.Euler(0, 0, 0); // dos au joueur
        monster.ResumePatrol();
        yield return .5f;
        Check("Monstre posé sur le NavMesh", agent.isOnNavMesh);

        // Ouïe : un petit bruit loin de lui n'est pas entendu, un gros bruit oui
        Vector3 noiseAt = player.transform.position;
        NoiseSystem.MakeNoise(noiseAt, 3f, player);
        yield return .2f;
        Check("Petit bruit lointain : pas entendu", monster.State != MonsterState.Investigate, $"(état {monster.State})");
        // Gros bruit à 18 m : au niveau 3, un bruit de rituel (40 m × ouïe .59) porte à 23,6 m, quelle que soit l'humeur
        Vector3 near = noiseAt + Flat(monster.transform.position - noiseAt).normalized * 18f;
        if (UnityEngine.AI.NavMesh.SamplePosition(near, out var nh, 4f, UnityEngine.AI.NavMesh.AllAreas)) agent.Warp(nh.position);
        yield return .2f;
        float d0 = Vector3.Distance(monster.transform.position, noiseAt);
        NoiseSystem.MakeNoise(noiseAt, 40f, player);
        Teleport(G(new Vector3(25f, .05f, -33f)), 90f); // le joueur s'éloigne : il va au bruit sans le voir ni l'attraper
        yield return .2f;
        Check("Gros bruit (rituel) : il va voir", monster.State == MonsterState.Investigate, $"(état {monster.State})");
        yield return 4f;
        float d1 = Vector3.Distance(monster.transform.position, noiseAt);
        Check("Il se dirige vers le bruit", d1 < d0 - 5f, $"({d0:F1} → {d1:F1} m)");
        Check("Course vers le bruit (plus rapide que la marche)", (d0 - d1) / 4.2f > 2.2f, $"({(d0 - d1) / 4.2f:F1} m/s)");

        // Portes : il ouvre une porte fermée non verrouillée sur son chemin
        var front = GameObject.Find("Porte_Jardin_vers_Entree").GetComponent<Door>();
        if (front.IsOpen) front.Toggle();
        yield return 1f;
        Teleport(G(new Vector3(25f, .05f, -33f)), 90f);
        agent.Warp(front.transform.position - front.transform.forward * 4f);
        monster.ResumePatrol();
        monster.HoldPatrol = true;
        agent.SetDestination(new Vector3(0f, 0f, -3f));
        yield return 6f;
        Check("Il ouvre les portes sur son chemin", front.IsOpen);
        Check("Il entre dans la maison par la porte", monster.transform.position.z > front.transform.position.z, $"(z = {monster.transform.position.z:F1})");
        monster.HoldPatrol = false;

        // Murs et plafond
        var crawler = monster.GetComponent<MonsterSurfaceCrawler>();
        Check("Composant murs/plafond présent", crawler != null);
        if (crawler != null)
        {
            agent.Warp(G(new Vector3(-6f, 0f, -3f))); // salon
            monster.ResumePatrol();
            yield return .5f;
            crawler.ClimbNow();
            yield return .3f;
            Check("Il part vers un mur", crawler.IsBusy);
            float maxY = 0f;
            var model = monster.GetComponentInChildren<Animator>();
            for (float t = 0; t < 14f && crawler.IsBusy; t += .1f)
            {
                if (model != null) maxY = Mathf.Max(maxY, model.transform.position.y);
                maxY = Mathf.Max(maxY, monster.transform.position.y);
                yield return .1f;
            }
            Check("Il grimpe (mur / plafond)", maxY > 1.2f, $"(hauteur max {maxY:F2} m)");
            yield return 2f;
            Check("Il redescend au sol", !crawler.IsBusy && monster.transform.position.y < .6f, $"(y = {monster.transform.position.y:F2})");
        }

        yield return ProgressionTests();
        yield return MoodTests();
        yield return DangerTests(agent);
        yield return Step7Tests(agent);
        yield return MirrorTests(agent);

        // Vue + poursuite + capture (niveau 5 : poursuit toujours quand il voit)
        Teleport(G(new Vector3(0f, .05f, -40f)), 0f);
        if (MonsterProgression.Active != null) monster.ApplyLevel(MonsterProgression.Active.Get(5));
        monster.gameObject.SetActive(true);
        agent.Warp(G(new Vector3(0f, 0f, -26f)));
        monster.ResumePatrol();
        monster.transform.rotation = Quaternion.Euler(0, 180f, 0);
        Teleport(G(new Vector3(0f, .05f, -32f)), 0f);
        lamp.SetOn(true);
        yield return 1.5f;
        Check("Il voit le joueur (lampe allumée) et le poursuit", monster.State == MonsterState.Chase, $"(état {monster.State})");
        var gm = GameManager.Instance;
        bool caught = false;
        for (float t = 0; t < 8f; t += .1f)
        {
            if (gm != null && gm.IsGameOver) { caught = true; break; }
            yield return .1f;
        }
        Check("Il attrape le joueur (mort)", caught);
        Check("Joueur bloqué après la capture", !pc.CanMove);
        if (caught)
        {
            Section("Étape 9 — Mort");
            yield return .2f;
            Check("Mort instantanée : gros plan, le monstre mange le visage (screamer)",
                  gm.DeathPhase == "screamer" && Vector3.Distance(monster.HeadPosition, cam.position) < 1.6f,
                  $"(phase {gm.DeathPhase}, distance {Vector3.Distance(monster.HeadPosition, cam.position):F2} m)");
            yield return 2.2f;
            Check("Puis le monstre dévore le cadavre", gm.DeathPhase == "devour" && GameObject.Find("Cadavre") != null && GameObject.Find("CameraMort") != null,
                  $"(phase {gm.DeathPhase})");
        }
        agent.Warp(G(new Vector3(-15f, 0f, -25f)));
        monster.gameObject.SetActive(false);
        if (gm != null) gm.ResetForTest();
        lamp.SetOn(false);
        yield return .2f;

        yield return HideTimeoutTest(agent); // en tout dernier : finit par la capture
    }

    // ------------------------------------------------------------------ Étape 8 : table de progression

    private IEnumerator ProgressionTests()
    {
        Section("Étape 8 — Progression par rituel (ScriptableObject)");
        var prog = MonsterProgression.Active;
        Check("Table chargée depuis un ScriptableObject", prog != null);
        if (prog == null) yield break;
        float[] speed = { .6f, .8f, 1.15f, 1.35f, 1.6f };   // 08/12 : premiers rituels plus lents
        int[] clones = { 3, 6, 9, 12, 15 };
        float[] life = { 6, 8, 10, 12, 15 };
        float[] cross = { 30, 24, 18, 11, 5 };
        float[] mine = { 20, 15, 10, 6, 3 };
        bool ok = prog.levels.Length == 5;
        for (int i = 0; ok && i < 5; i++)
        {
            var l = prog.Get(i + 1);
            ok &= Mathf.Approximately(l.speedMultiplier, speed[i]) && l.maxClones == clones[i] && Mathf.Approximately(l.cloneLifetime, life[i])
                  && Mathf.Approximately(l.crossStun, cross[i]) && Mathf.Approximately(l.mineStunAndTrapSlow, mine[i]);
        }
        Check("Valeurs = table des consignes (vitesse, clones, durée de vie, croix, mine/piège)", ok);
        Check("Piège à loup : -50 %", Mathf.Approximately(prog.trapSlowFactor, .5f));
        Check("Niveau 1 : poursuit rarement quand il voit, niveau 5 toujours",
              prog.Get(1).chaseOnSightChance <= .3f && Mathf.Approximately(prog.Get(5).chaseOnSightChance, 1f));
        Check("Niveau appliqué au monstre après 5 rituels = niveau 5", RitualManager.Instance != null && RitualManager.Instance.BooksBurned == 5
              && Mathf.Approximately(appliedChaseSpeed, 4.4f * 1.6f * MonsterProgression.MoodSpeed), $"(vitesse poursuite {appliedChaseSpeed:F2})");
        Check("Croix : toujours un peu efficace au niveau 5", prog.Get(5).crossStun > 0f && prog.Get(5).mineStunAndTrapSlow > 0f);
    }

    // ------------------------------------------------------------------ Humeurs, signaux de danger, miroirs

    private IEnumerator MoodTests()
    {
        Section("Humeur du monstre");
        var director = MonsterDirector.Instance;
        var hiding = player.GetComponent<PlayerHiding>();
        if (director == null || hiding == null || MonsterProgression.Active == null) { Fail("Humeurs : directeur, cachette ou table manquants"); yield break; }
        var level = MonsterProgression.Active.Get(RitualManager.Instance != null ? RitualManager.Instance.BooksBurned : 1);

        director.SetMood(MonsterMood.Trompeur);
        float normalSpeed = monster.ChaseSpeed;
        Check("Trompeur : 2 clones de plus, durée de vie x1,5",
              MonsterProgression.MaxClones == level.maxClones + 2 && Mathf.Approximately(MonsterProgression.CloneLifetime, level.cloneLifetime * 1.5f),
              $"({MonsterProgression.MaxClones} clones, {MonsterProgression.CloneLifetime} s)");
        Check("Trompeur : cachette 1 min", Mathf.Approximately(hiding.MaxHideTime, hiding.DefaultMaxHideTime), $"({hiding.MaxHideTime} s)");

        director.SetMood(MonsterMood.Chasseur);
        Check("Chasseur : +15 % de vitesse", Mathf.Approximately(monster.ChaseSpeed, normalSpeed * 1.15f), $"({monster.ChaseSpeed:F2} vs {normalSpeed:F2})");
        Check("Chasseur : entend 30 % plus loin, 1 clone de moins",
              Mathf.Approximately(MonsterProgression.MoodHearing, 1.3f) && MonsterProgression.MaxClones == Mathf.Max(0, level.maxClones - 1));

        director.SetMood(MonsterMood.Rodeur);
        Check("Rôdeur : -10 % de vitesse", Mathf.Approximately(monster.ChaseSpeed, normalSpeed * .9f), $"({monster.ChaseSpeed:F2})");
        Check("Rôdeur : trouve une cachette en 40 s", Mathf.Approximately(hiding.MaxHideTime, 40f), $"({hiding.MaxHideTime} s)");

        director.SetMood(MonsterMood.Trompeur); // retour à l'humeur des tests
        Check("Retour à l'humeur des tests", Mathf.Approximately(monster.ChaseSpeed, normalSpeed) && Mathf.Approximately(hiding.MaxHideTime, hiding.DefaultMaxHideTime));
        yield return null;
    }

    private IEnumerator DangerTests(UnityEngine.AI.NavMeshAgent agent)
    {
        Section("Signaux de danger");
        var signals = DangerSignals.Instance;
        if (signals == null) { Fail("DangerSignals absent"); yield break; }

        // Monstre loin : aucun signal
        Teleport(G(new Vector3(-6f, .05f, -3f)), 90f); // salon
        monster.gameObject.SetActive(true);
        agent.Warp(G(new Vector3(20f, 0f, -36f)));
        monster.ResumePatrol();
        monster.Suspended = true; // immobile pendant ces tests
        yield return 1.5f;
        Check("Monstre loin : aucun signal", DangerSense.Proximity01(cam.position) == 0f && !signals.ChaseActive && signals.CloseBreathVolume < .01f,
              $"(proximité {DangerSense.Proximity01(cam.position):F2})");

        // Lumière de la pièce allumée
        LightSwitch sw = null;
        foreach (var s in FindObjectsByType<LightSwitch>())
            if (s.name == "Interrupteur_Salon") sw = s;
        if (sw != null && !sw.IsOn) sw.Interact(player);
        var reaction = sw != null && sw.lights.Length > 0 ? sw.lights[0].GetComponent<MonsterLightReaction>() : null;
        Check("Lumière du salon : réagit au monstre", reaction != null);

        // Monstre tout près
        lamp.SetOn(true);
        agent.Warp(G(new Vector3(-3.5f, 0f, -3f)));
        float minLight = 1f; bool lampFlicker = false;
        for (float t = 0; t < 2f; t += Time.deltaTime)
        {
            if (reaction != null) minLight = Mathf.Min(minLight, reaction.CurrentMultiplier);
            lampFlicker |= lamp.IsDangerFlickering;
            yield return null;
        }
        Check("Monstre proche : proximité forte", DangerSense.Proximity01(cam.position) > .7f, $"({DangerSense.Proximity01(cam.position):F2})");
        Check("Monstre proche : les lumières faiblissent", minLight < .6f, $"(x{minLight:F2})");
        Check("Monstre proche : la lampe vacille", lampFlicker);
        Check("Monstre proche : plus de respiration (07/12/2026)", signals.CloseBreathVolume < .01f);
        var tv = FindAnyObjectByType<TvStatic>();
        Check("Monstre proche : la télé grésille plus fort", tv != null && tv.Danger > 0f && tv.Hiss.volume > .1f, tv != null ? $"(danger {tv.Danger:F2}, volume {tv.Hiss.volume:F2})" : "");

        // Poursuite : musique, bords qui pulsent, rugissement
        var mAudio = monster.GetComponent<MonsterAudio>();
        int roars0 = mAudio != null ? mAudio.Rugissements : 0;
        monster.ForceChase();
        monster.Suspended = true;
        yield return 1.5f;
        Check("Poursuite : le monstre rugit (07/12/2026)", mAudio != null && mAudio.Rugissements > roars0, mAudio != null ? $"({mAudio.Rugissements - roars0})" : "(pas de MonsterAudio)");
        Check("Poursuite : signaux actifs", signals.ChaseActive);
        Check("Poursuite : musique de poursuite", signals.ChaseMusicVolume > .2f, $"(volume {signals.ChaseMusicVolume:F2})");

        // Clone tout près, vrai monstre loin : ni lumière ni lampe ne réagissent
        agent.Warp(G(new Vector3(20f, 0f, -36f)));
        monster.ResumePatrol();
        monster.Suspended = true;
        var spawner = FindAnyObjectByType<CloneSpawner>();
        var clone = spawner != null ? spawner.TrySpawn(monster) : null;
        if (clone != null)
        {
            clone.enabled = false; // immobile
            clone.GetComponent<UnityEngine.AI.NavMeshAgent>().Warp(G(new Vector3(-3.5f, 0f, -3f)));
            yield return .2f; // laisser passer l'image où le vrai monstre était encore proche
            float minLightClone = 1f; bool lampClone = false;
            for (float t = 0; t < 1.5f; t += Time.deltaTime)
            {
                if (reaction != null) minLightClone = Mathf.Min(minLightClone, reaction.CurrentMultiplier);
                lampClone |= lamp.IsDangerFlickering;
                yield return null;
            }
            Check("Clone proche : la lumière et la lampe ne réagissent pas (indice)", minLightClone > .99f && !lampClone, $"(x{minLightClone:F2})");
            clone.Vanish();
        }
        yield return 2.5f;
        Check("Monstre parti : les signaux s'arrêtent", !signals.ChaseActive && signals.ChaseMusicVolume < .25f);

        if (sw != null && sw.IsOn) sw.Interact(player);
        lamp.SetOn(false);
        monster.Suspended = false;
        monster.ResumePatrol();
    }

    private IEnumerator MirrorTests(UnityEngine.AI.NavMeshAgent agent)
    {
        Section("Miroirs (clones sans reflet)");
        MirrorSurface mirror = null;
        foreach (var m in MirrorSurface.All) if (m.name == "Glace" && m.transform.parent.name == "Miroir_Salon") mirror = m;
        if (mirror == null && MirrorSurface.All.Count > 0) mirror = MirrorSurface.All[0];
        if (mirror == null) { Fail("Aucun miroir"); yield break; }

        // Le joueur face au miroir, à 2,5 m
        Vector3 n = mirror.Normal;
        Vector3 stand = mirror.transform.position + n * 2.5f;
        stand.y = mirror.transform.position.y - 1.5f + .05f;
        float yaw = Mathf.Atan2(-n.x, -n.z) * Mathf.Rad2Deg;
        Teleport(stand, yaw);
        yield return .5f;
        Check("Miroir : reflet calculé quand on le regarde", mirror.IsActive);
        Check("Miroir : le monstre s'y reflète, pas les clones",
              MirrorSurface.VisibleInMirror(monster) && FindAnyObjectByType<CloneSpawner>() != null);
        var spawner = FindAnyObjectByType<CloneSpawner>();
        var clone = spawner != null ? spawner.TrySpawn(monster) : null;
        if (clone != null)
        {
            Check("Miroir : un clone est exclu du reflet", !MirrorSurface.VisibleInMirror(clone));
            clone.Vanish();
        }
        Teleport(stand + n * 12f, yaw);
        yield return .3f;
        Check("Miroir loin : reflet coupé (économie)", !mirror.IsActive);
        monster.gameObject.SetActive(false);
    }

    // ------------------------------------------------------------------ Étape 7

    private IEnumerator Step7Tests(UnityEngine.AI.NavMeshAgent agent)
    {
        Section("Étape 7 — Clones");
        lamp.SetOn(false);
        var spawner = FindAnyObjectByType<CloneSpawner>();
        Check("CloneSpawner présent", spawner != null);
        Teleport(G(new Vector3(20f, .05f, -36f)), 0f);
        agent.Warp(G(new Vector3(-15f, 0f, -20f)));
        monster.ResumePatrol();
        yield return .3f;
        // Le monstre (niveau 5 : chasse en permanence) est mis de côté pendant les tests qui ne le concernent pas
        monster.gameObject.SetActive(false);
        foreach (var c in MonsterClone.All.ToArray()) c.Vanish();
        yield return null;
        MonsterClone clone = spawner != null ? spawner.TrySpawn(monster) : null;
        Check("Le monstre crée un clone", clone != null);
        if (clone != null)
        {
            yield return null;
            bool noShadow = true;
            foreach (var r in clone.GetComponentsInChildren<Renderer>()) noShadow &= r.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.Off;
            bool monsterShadow = false;
            foreach (var r in monster.GetComponentsInChildren<Renderer>()) monsterShadow |= r.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.Off;
            Check("Le clone n'a pas d'ombre, le monstre si", noShadow && monsterShadow);
            var cAgent = clone.GetComponent<UnityEngine.AI.NavMeshAgent>();
            Check("Le clone court plus vite que le monstre", cAgent.speed > monster.ChaseSpeed, $"({cAgent.speed:F1} > {monster.ChaseSpeed:F1})");
            Vector3 c0 = clone.transform.position;
            yield return 2f;
            Check("Le clone se déplace (au hasard)", clone != null && Vector3.Distance(c0, clone.transform.position) > 1f);
            if (clone != null)
            {
                Teleport(clone.transform.position + Vector3.up * .05f, 0f);
                yield return .3f;
                Check("Le clone disparaît en traversant le joueur", clone == null);
                Check("Le clone ne fait aucun dégât", GameManager.Instance == null || !GameManager.Instance.IsGameOver);
            }
        }
        Teleport(G(new Vector3(20f, .05f, -36f)), 0f);
        var lifeClone = spawner != null ? spawner.TrySpawn(monster) : null;
        if (lifeClone != null)
        {
            float life = lifeClone.Lifetime;
            Check("Durée de vie du clone = table x humeur", Mathf.Approximately(life, MonsterProgression.CloneLifetime), $"({life} s)");
            yield return life + .5f;
            Check("Le clone disparaît au bout de sa durée de vie", lifeClone == null);
        }
        for (int i = 0; i < 12; i++) spawner?.TrySpawn(monster);
        Check("Pas plus de clones que le maximum (table + humeur)", MonsterClone.All.Count <= MonsterProgression.MaxClones, $"({MonsterClone.All.Count}/{MonsterProgression.MaxClones})");
        foreach (var c in MonsterClone.All.ToArray()) c.Vanish();
        yield return null;

        Section("Étape 7 — Piège à loup, mine, croix");
        // Piège à loup sur le monstre
        Teleport(G(new Vector3(20f, .05f, -36f)), 0f);
        yield return PlaceItem("PiegeALoup");
        var trap = LastTrap();
        Check("Piège à loup posé au sol", trap != null && trap.kind == PlacedTrap.Kind.PiegeALoup);
        if (trap != null)
        {
            Teleport(G(new Vector3(30f, .05f, -36f)), 90f);
            yield return 1.7f;
            monster.gameObject.SetActive(true);
            agent.Warp(trap.transform.position);
            yield return .3f;
            Check("Le monstre pris au piège est ralenti", monster.IsSlowed && (trap == null || trap.Triggered));
            monster.gameObject.SetActive(false);
        }
        // Piège à loup sur le joueur
        Teleport(G(new Vector3(20f, .05f, -30f)), 0f);
        yield return PlaceItem("PiegeALoup");
        trap = LastTrap();
        if (trap != null)
        {
            yield return 1.7f;
            Teleport(trap.transform.position + Vector3.up * .05f, 0f);
            yield return .3f;
            Check("Joueur sur un piège à loup : bloqué", !pc.CanMove);
            yield return 5.3f;
            Check("Libéré après 5 s", pc.CanMove);
        }
        // Mine sur le monstre
        Teleport(G(new Vector3(20f, .05f, -36f)), 0f);
        yield return PlaceItem("Mine");
        var mine = LastTrap();
        Check("Mine posée au sol", mine != null && mine.kind == PlacedTrap.Kind.Mine);
        if (mine != null)
        {
            Teleport(G(new Vector3(35f, .05f, -36f)), 90f);
            yield return 1.7f;
            monster.gameObject.SetActive(true);
            agent.Warp(mine.transform.position);
            yield return .3f;
            float stun = MonsterProgression.Current.mineStunAndTrapSlow;
            Check("Mine : le monstre est étourdi", monster.IsStunned);
            yield return stun - .5f;
            bool stillStunned = monster.IsStunned;
            yield return .8f;
            Check($"Mine : étourdi {stun} s puis repart", stillStunned && !monster.IsStunned);
            monster.gameObject.SetActive(false);
        }
        // Mine sur le joueur
        Teleport(G(new Vector3(20f, .05f, -30f)), 0f);
        yield return PlaceItem("Mine");
        mine = LastTrap();
        if (mine != null)
        {
            yield return 1.7f;
            Teleport(mine.transform.position + Vector3.up * .05f, 0f);
            yield return .3f;
            Check("Joueur sur une mine : plus de course", !pc.CanRun);
        }
        // Croix
        for (int i = 0; i < inv.SlotCount; i++) inv.RemoveAt(i);
        inv.SetAt(0, refs.Item("Croix"));
        yield return Press(Key.Digit1);
        Teleport(G(new Vector3(20f, .05f, -36f)), 0f);
        yield return Click();
        Check("Croix sans monstre en face : pas utilisée", inv.GetItem(0) != null);
        monster.gameObject.SetActive(true);
        agent.Warp(G(new Vector3(20f, 0f, -32.5f)));
        monster.transform.rotation = Quaternion.Euler(0, 0, 0); // dos au joueur
        yield return Click();
        Check("Croix face au monstre : il est étourdi", monster.IsStunned);
        Check("La croix brûle après 1 utilisation", inv.GetItem(0) == null);
        Teleport(G(new Vector3(35f, .05f, -20f)), 90f); // à l'écart pendant l'étourdissement
        float crossStun = MonsterProgression.Current.crossStun;
        yield return crossStun - .7f;
        bool crossStill = monster.IsStunned;
        yield return 1f;
        Check($"Croix : étourdi {crossStun} s (niveau 5) puis repart", crossStill && !monster.IsStunned);
        monster.gameObject.SetActive(false);

        Section("Étape 7 — Cachettes");
        HidingSpot armoire = null;
        foreach (var h in FindObjectsByType<HidingSpot>())
            if (!h.IsBed && h.transform.position.y < 1f && h.transform.position.y > -1f) { armoire = h; break; }
        var hiding = player.GetComponent<PlayerHiding>();
        Check("Cachettes (armoires et lits) présentes", armoire != null && hiding != null);
        if (armoire == null || hiding == null) yield break;
        if (!AimAtObject(armoire.gameObject)) { Fail("Viser l'armoire"); yield break; }
        yield return null; yield return null;
        yield return Press(Key.E);
        yield return .2f;
        Check("E : se cacher dans l'armoire", PlayerHiding.IsHidden && hiding.Current == armoire);
        // Le monstre passe devant, lampe allumée : il ne le voit pas
        lamp.SetOn(true);
        monster.gameObject.SetActive(true);
        agent.Warp(armoire.transform.position + armoire.transform.forward * 2.5f);
        monster.transform.rotation = Quaternion.LookRotation(-armoire.transform.forward);
        monster.ResumePatrol();
        yield return 1.5f;
        Check("Caché : le monstre ne le voit pas", !monster.CanSeePlayer && monster.State != MonsterState.Chase && !GameManager.Instance.IsGameOver, $"(état {monster.State})");
        agent.Warp(G(new Vector3(-15f, 0f, -25f)));
        monster.gameObject.SetActive(false);
        lamp.SetOn(false);
        yield return Press(Key.E);
        yield return .2f;
        Check("E : sortir de la cachette", !PlayerHiding.IsHidden && pc.CanMove);
        Check("En sortant, le chrono repart à zéro", hiding.HiddenTime == 0f);
        if (AimAtObject(armoire.gameObject)) { yield return null; yield return Press(Key.E); yield return .2f; }
        Check("Cooldown de 10 s avant de se recacher", !PlayerHiding.IsHidden && hiding.Cooldown > 0f, $"({hiding.Cooldown:F1} s)");
        yield return 10.5f;
        hidingSpotForTimeout = armoire;
    }

    private HidingSpot hidingSpotForTimeout;

    private PlacedTrap LastTrap()
    {
        var last = PlacedTrap.LastCreated;
        return last != null && !last.Triggered ? last : null;
    }

    private IEnumerator PlaceItem(string itemId)
    {
        for (int i = 0; i < inv.SlotCount; i++) inv.RemoveAt(i);
        inv.SetAt(0, refs.Item(itemId));
        yield return Press(Key.Digit1);
        yield return Click();
        yield return .1f;
    }

    // Caché plus de 1 min = le monstre le trouve et l'attrape (dernier test)
    private IEnumerator HideTimeoutTest(UnityEngine.AI.NavMeshAgent agent)
    {
        Section("Étape 7 — Caché trop longtemps");
        var armoire = hidingSpotForTimeout;
        var hiding = player.GetComponent<PlayerHiding>();
        if (armoire == null || hiding == null) { Fail("Pas de cachette pour le test"); yield break; }
        if (!AimAtObject(armoire.gameObject)) { Fail("Viser l'armoire"); yield break; }
        yield return null; yield return null;
        yield return Press(Key.E);
        yield return .2f;
        Check("Caché à nouveau après le cooldown", PlayerHiding.IsHidden);
        monster.gameObject.SetActive(true);
        agent.Warp(G(new Vector3(-15f, 0f, -25f)));
        monster.ResumePatrol();
        Time.timeScale = 10f;
        yield return 45f;
        Check("Pas trouvé avant 1 minute", !monster.IsHuntingHidden && (GameManager.Instance == null || !GameManager.Instance.IsGameOver), $"({hiding.HiddenTime:F0} s)");
        yield return 17f;
        Check("Après 1 minute, le monstre vient le chercher", monster.IsHuntingHidden || (GameManager.Instance != null && GameManager.Instance.IsGameOver));
        // Pire cas : il part du 2e étage et doit descendre les deux escaliers en épingle (avant : il ratait le virage et tournait en rond)
        if (monster.IsHuntingHidden && UnityEngine.AI.NavMesh.SamplePosition(new Vector3(1.7f, 6.1f, -2.2f), out var haut, 2f, UnityEngine.AI.NavMesh.AllAreas))
            agent.Warp(haut.position);
        bool caught = false;
        var trace = new StringBuilder();
        for (float t = 0; t < 40f; t += .5f)
        {
            if (GameManager.Instance != null && GameManager.Instance.IsGameOver) { caught = true; break; }
            if (Mathf.Approximately(t % 4f, 0f))
            {
                Vector3 p = monster.transform.position, d = agent.hasPath ? agent.steeringTarget : p;
                trace.Append($" t{t:F0}:({p.x:F1},{p.y:F1},{p.z:F1})→({d.x:F1},{d.z:F1})");
            }
            yield return .5f;
        }
        Time.timeScale = 1f;
        Check("Caché > 1 min = attrapé", caught, caught ? "" :
              $"(monstre à {Vector3.Distance(monster.transform.position, armoire.transform.position):F1} m de l'armoire, état {monster.State}, " +
              $"chemin {agent.pathStatus}, vitesse {agent.velocity.magnitude:F1}, position {monster.transform.position}, " +
              $"chasse cachette {monster.IsHuntingHidden}, étourdi {monster.IsStunned}, suspendu {monster.Suspended}, " +
              $"escalade {(monster.GetComponent<MonsterSurfaceCrawler>()?.IsBusy ?? false)}, caché {PlayerHiding.IsHidden}, " +
              $"armoire {armoire.transform.position}, trajet{trace})");
        if (caught)
        {
            int before = menuReturns;
            for (float t = 0; t < 12f && menuReturns == before; t += .25f) yield return .25f;
            Check("Mort : retour au menu principal à la fin", menuReturns > before);
        }
        agent.Warp(G(new Vector3(-15f, 0f, -25f)));
        monster.gameObject.SetActive(false);
        if (GameManager.Instance != null) GameManager.Instance.ResetForTest();
        if (PlayerHiding.IsHidden) hiding.Exit(); // il était encore dans l'armoire
        yield return .3f;

        yield return VictoryTests();
    }

    // ------------------------------------------------------------------ Étape 9 : victoire (tout dernier test)

    private int menuReturns;
    private void OnMenuReturn() => menuReturns++;

    private IEnumerator VictoryTests()
    {
        Section("Étape 9 — Victoire (rituel du miroir)");
        var rm = RitualManager.Instance;
        var gm = GameManager.Instance;
        var sm = SpawnManager.Instance;
        if (rm == null || gm == null || sm == null || monster == null) { Fail("Victoire : rituel, partie ou monstre absent"); yield break; }
        lamp.SetOn(true);
        for (int i = 0; i < inv.SlotCount; i++) inv.RemoveAt(i);
        inv.SetAt(0, refs.Item("BougieAllumee"));

        // 6e rituel : la dernière photo brûle, mais la victoire ne vient que du reflet
        yield return OneRitual(6, rm, sm, false);
        Check("6 photos brûlées : pas encore la victoire (il faut le reflet)", rm.AllBurned && !gm.IsVictory && !gm.IsGameOver);
        Check("Miroir complet sur le socle (6 / 6)", rm.MirrorComplete, $"({rm.ShardsPlaced} / {rm.ShardsToComplete})");
        yield return UseObj(sm.Pedestal != null ? sm.Pedestal.gameObject : null, "le socle du miroir");
        Check("E sur le socle : le joueur prend le miroir", rm.HasMirror && player.GetComponent<PlayerMirror>() != null);

        // Le vrai monstre devant le joueur, dans le salon, immobile
        Vector3 stand = G(new Vector3(-6f, .05f, -3f)), monsterSpot = G(new Vector3(-2.5f, 0f, -3f));
        var agent = monster.GetComponent<UnityEngine.AI.NavMeshAgent>();
        monster.gameObject.SetActive(true);
        agent.Warp(monsterSpot);
        monster.ResumePatrol();
        monster.Suspended = true;
        yield return .3f;
        // Clic droit maintenu : miroir levé face à lui. Le joueur garde le monstre en vue (il peut encore glisser un peu).
        InputSystem.QueueStateEvent(Mouse.current, new MouseState().WithButton(MouseButton.Right, true));
        for (float t = 0; t < 4f && !gm.IsVictory; t += .1f)
        {
            if (Vector3.Distance(Flat(monster.transform.position), Flat(monsterSpot)) > .5f && agent.enabled) agent.Warp(monsterSpot);
            AimAt(monster.HeadPosition, stand);
            yield return .1f;
        }
        InputSystem.QueueStateEvent(Mouse.current, new MouseState());
        yield return .5f;
        Check("Clic droit : il voit son reflet → victoire", gm.IsVictory && !gm.IsGameOver,
              $"(distance {Vector3.Distance(cam.position, monster.HeadPosition):F1} m)");
        monster.Suspended = false;
        if (!gm.IsVictory) yield break;
        yield return 1f;

        int playing = 0;
        foreach (var s in FindObjectsByType<AudioSource>()) if (s.enabled && s.isPlaying) playing++;
        Check("Silence total (plus aucun son d'ambiance ni du monstre)", playing == 0, $"({playing} sons)");
        Check("Le monstre est au sol, immobile", monster.gameObject.activeSelf && monster.IsDead && !agent.enabled);
        Vector3 mp = monster.transform.position;
        Check("Il tombe là où il a vu son reflet (dans la maison)", Mathf.Abs(mp.x) < 10.2f && Mathf.Abs(mp.z) < 7.2f, $"({mp})");
        Check("Plus aucun clone", MonsterClone.All.Count == 0);
        Check("Le joueur peut encore bouger", pc.CanMove);

        if (!AimAtObject(monster.gameObject)) { Fail("Viser le monstre au sol"); yield break; }
        yield return null; yield return null;
        Check("Vise le monstre : « Arracher la tête »", interactor.HasTarget);
        int before = menuReturns;
        yield return Press(Key.E);
        yield return .3f;
        Check("E : le joueur arrache la tête", gm.IsGameOver && GameObject.Find("TeteDuMonstre") != null);
        for (float t = 0; t < 10f && menuReturns == before; t += .25f) yield return .25f;
        Check("Fin de partie puis retour au menu", menuReturns > before);
    }

    // ------------------------------------------------------------------ Étape 5 : rituel du miroir

    private float noiseMax;
    private void OnNoise(NoiseEvent e) => noiseMax = Mathf.Max(noiseMax, e.Radius);

    /// <summary>Une photo pas encore ramassée, dans le monde.</summary>
    private static PickupItem NextPhoto()
    {
        foreach (var p in FindObjectsByType<PickupItem>())
            if (p.Data != null && p.Data.type == ItemType.Photo) return p;
        return null;
    }

    private static PhotoReceptacle ReceptacleOf(FamilyMember m)
    {
        foreach (var r in FindObjectsByType<PhotoReceptacle>()) if (r.Member == m) return r;
        return null;
    }

    private int FreeSlot()
    {
        for (int i = 0; i < inv.SlotCount; i++) if (inv.GetItem(i) == null) return i;
        return 0;
    }

    /// <summary>Se place devant l'objet, le vise et appuie sur E (sinon interaction directe, signalée en échec).</summary>
    private IEnumerator UseObj(GameObject go, string what)
    {
        if (go == null) { Fail($"{what} : introuvable"); yield break; }
        // Le point de visée doit tomber sur CET objet (pas sur un réceptacle voisin) : sinon on essaie un autre angle
        var wanted = go.GetComponentInParent<IInteractable>() ?? go.GetComponentInChildren<IInteractable>();
        bool aimed = false;
        for (int start = 0; start < 16 && AimAtObject(go, start); start = lastAimIndex + 1)
        {
            yield return null; yield return null;
            if (ReferenceEquals(interactor.Target, wanted)) { aimed = true; break; }
        }
        if (aimed) yield return Press(Key.E);
        else
        {
            Fail($"Viser {what} (bloqué ou caché)", go.transform.position.ToString());
            var it = go.GetComponentInParent<IInteractable>();
            if (it != null) it.Interact(player);
        }
        yield return .2f;
    }

    /// <summary>
    /// Un rituel complet : ramasser une photo, la poser sur SON réceptacle, la brûler avec la bougie allumée,
    /// prendre le morceau de miroir, le poser sur le socle. 'details' ajoute les vérifications du 1er et du 2e rituel.
    /// </summary>
    private IEnumerator OneRitual(int n, RitualManager rm, SpawnManager sm, bool details)
    {
        var photo = NextPhoto();
        if (photo == null) { Fail($"Rituel {n} : aucune photo disponible"); yield break; }
        FamilyMember member = photo.Data.member;
        var rec = ReceptacleOf(member);
        if (rec == null) { Fail($"Rituel {n} : pas de réceptacle pour la photo {FamilyPhoto.Of(member)}"); yield break; }

        int slotsBefore = Count();
        yield return PickUpObj(photo.gameObject, $"photo {FamilyPhoto.Of(member)}", true);
        Check($"Rituel {n} : la photo prend 1 emplacement", PhotoReceptacle.FindPhoto(inv, member) >= 0 && Count() == slotsBefore + 1);

        if (details && n == 1)
        {
            PhotoReceptacle other = null;
            foreach (var r in FindObjectsByType<PhotoReceptacle>()) if (r.Member != member && r.NeedsPhoto) { other = r; break; }
            if (other != null)
            {
                yield return UseObj(other.gameObject, "un autre réceptacle");
                Check("Mauvais réceptacle : la photo est refusée", other.NeedsPhoto && PhotoReceptacle.FindPhoto(inv, member) >= 0);
            }
            else Fail("Mauvais réceptacle : aucun autre réceptacle pour tester");
        }

        yield return UseObj(rec.gameObject, $"le réceptacle {FamilyPhoto.Of(member)}");
        Check($"Rituel {n} : photo posée sur son réceptacle", rec.HasPhoto && PhotoReceptacle.FindPhoto(inv, member) < 0);

        if (details && n == 2)
        {
            int lc = inv.IndexOf(ItemType.LitCandle);
            if (lc >= 0) inv.RemoveAt(lc);
            yield return UseObj(rec.gameObject, "la photo posée");
            Check("Sans bougie allumée : la photo ne brûle pas", rec.HasPhoto && rm.BooksBurned == 1);
        }
        if (inv.IndexOf(ItemType.LitCandle) < 0) inv.SetAt(FreeSlot(), refs.Item("BougieAllumee")); // rituels suivants : bougie fournie

        int before = rm.BooksBurned, spawned = sm.PhotosSpawned, candlesBefore = 0;
        foreach (var r in sm.Records) if (r.what == "bougie") candlesBefore++;
        noiseMax = 0;
        if (details && n == 1) Check("Monstre absent avant le 1er rituel", Monster.All.Count == 0);
        yield return UseObj(rec.gameObject, "la photo à brûler");
        yield return rm.BurnDuration + 1.2f;   // flammes puis couvercle qui s'ouvre
        Check($"Rituel {n} : la photo brûle", rm.BooksBurned == before + 1, $"({rm.BooksBurned} / {rm.BooksToWin})");
        Check($"Rituel {n} : le réceptacle s'ouvre sur un morceau de miroir", rec.ShardReady);

        if (details && n == 1)
        {
            Check("Brûler une photo fait un bruit très fort", noiseMax >= 35f, $"(rayon {noiseMax:F0} m)");
            Check("La bougie allumée est consommée", inv.IndexOf(ItemType.LitCandle) < 0);
            int candlesAfter = 0;
            foreach (var r in sm.Records) if (r.what == "bougie") candlesAfter++;
            Check("Bougie utilisée : une nouvelle apparaît ailleurs", candlesAfter == candlesBefore + 1, $"({candlesBefore} → {candlesAfter})");
            Check("Une nouvelle photo apparaît", sm.PhotosSpawned == spawned + 1, $"({spawned} → {sm.PhotosSpawned})");
            var md = MonsterDirector.Instance;
            Check("Le monstre apparaît au 1er rituel", md != null && md.Current != null && Monster.All.Count == 1);
            if (md != null && md.Current != null)
            {
                float d = Vector3.Distance(md.Current.transform.position, player.transform.position);
                Check("Il apparaît loin du joueur", d >= 10f, $"({d:F1} m)");
                Vector3 mp = md.Current.transform.position;
                Check("Il apparaît dans la maison (pas au jardin)", Mathf.Abs(mp.x) <= 10.5f && Mathf.Abs(mp.z) <= 7.5f, $"({mp})");
                Check("Réveil : il ne poursuit pas tout de suite", md.Current.CalmTimer > 0f && md.Current.State != MonsterState.Chase,
                      $"({md.Current.CalmTimer:F0} s, état {md.Current.State})");
                monster = md.Current;
                monster.gameObject.SetActive(false); // mis de côté jusqu'aux tests du monstre
            }
        }

        int carried = rm.ShardsCarried, slots = Count();
        yield return UseObj(rec.gameObject, "le morceau de miroir");
        Check($"Rituel {n} : morceau de miroir pris (hors inventaire)", rec.IsDone && rm.ShardsCarried == carried + 1 && Count() == slots);

        yield return UseObj(sm.Pedestal != null ? sm.Pedestal.gameObject : null, "le socle du miroir");
        Check($"Rituel {n} : morceau posé sur le socle", rm.ShardsPlaced == n && rm.ShardsCarried == 0, $"({rm.ShardsPlaced} / {rm.ShardsToComplete})");
    }

    private IEnumerator Rituals()
    {
        Section("Étape 5 — Rituels (photos, réceptacles, miroir)");
        var rm = RitualManager.Instance;
        var sm = SpawnManager.Instance;
        Check("RitualManager présent", rm != null);
        if (rm == null || sm == null) yield break;
        NoiseSystem.OnNoise += OnNoise;

        for (int i = 0; i < inv.SlotCount; i++) inv.RemoveAt(i);
        Check("Aucun rituel accompli au départ", rm.BooksBurned == 0 && rm.ShardsPlaced == 0 && !rm.HasMirror);

        // Toutes les zones ouvertes : les photos des chambres (étages 1 et 2) peuvent toutes apparaître
        var zm = ZoneManager.Instance;
        foreach (var z in zm.AllZones) zm.Open(z);
        yield return .5f;

        // Plus d'allumettes (25/11/2026) : aucune n'apparaît, ni au sol ni en réserve
        int allumettes = 0;
        foreach (var r in sm.Records) if (r.what == "allumette") allumettes++;
        foreach (var p in FindObjectsByType<PickupItem>()) if (p.Data != null && p.Data.type == ItemType.Match) allumettes++;
        Check("Plus aucune allumette dans la partie", allumettes == 0, $"({allumettes})");

        // Feu de camp du jardin, toujours allumé, près du départ
        var fire = Campfire.Instance;
        var fireLight = fire != null ? fire.GetComponentInChildren<Light>() : null;
        Check("Feu de camp au jardin, allumé", fireLight != null && fireLight.enabled && fireLight.intensity > 0f);
        if (fire == null) { NoiseSystem.OnNoise -= OnNoise; yield break; }
        float dStart = Vector3.Distance(Flat(fire.transform.position), new Vector3(0f, 0f, -19.8f));
        Check("Feu dans la partie du jardin la plus proche du départ", dStart < 10f, $"({dStart:F1} m du départ)");

        // E au feu avec une bougie : elle s'allume (bruit très fort)
        Spawn("Bougie", new Vector3(15f, .3f, -30f));
        yield return 1f;
        yield return PickUp("TEST_Bougie", true);
        noiseMax = 0;
        yield return UseObj(fire.gameObject, "le feu de camp");
        Check("E au feu de camp : la bougie s'allume", inv.IndexOf(ItemType.LitCandle) >= 0 && inv.IndexOf(ItemType.Candle) < 0);
        Check("Allumer la bougie fait un bruit très fort", noiseMax >= 25f, $"(rayon {noiseMax:F0} m)");
        var held = player.GetComponentInChildren<HeldCandleLight>(true);
        yield return null;
        Check("Bougie allumée en main = lumière", held != null && held.GetComponent<Light>().enabled);

        // 2 minutes, flamme qui faiblit les 15 dernières secondes, puis perdue ; une autre apparaît ailleurs
        var burn = player.GetComponent<CandleBurn>();
        int ls = inv.IndexOf(ItemType.LitCandle);
        Check("La bougie allumée tient 2 minutes", burn != null && Mathf.Abs(burn.Remaining(ls) - 120f) < 3f, burn != null ? $"({burn.Remaining(ls):F0} s)" : "(pas de CandleBurn)");
        if (burn != null && ls >= 0)
        {
            float lightFull = held.GetComponent<Light>().intensity;
            burn.SkipTime(ls, 112f);
            yield return .3f;
            Check("Dernières 15 s : la flamme faiblit", burn.Strength(ls) < .7f && held.GetComponent<Light>().intensity < lightFull, $"(force {burn.Strength(ls):F2})");
            int candles0 = 0;
            foreach (var r in sm.Records) if (r.what == "bougie") candles0++;
            burn.SkipTime(ls, 10f);
            yield return .3f;
            int candles1 = 0;
            foreach (var r in sm.Records) if (r.what == "bougie") candles1++;
            Check("Au bout de 2 min : la bougie s'éteint et elle est perdue", inv.IndexOf(ItemType.LitCandle) < 0 && inv.IndexOf(ItemType.Candle) < 0);
            Check("Bougie perdue : une nouvelle apparaît dans la maison", candles1 == candles0 + 1, $"({candles0} → {candles1})");
        }

        // 5 rituels ici ; le 6e (puis le reflet) à la toute fin des tests
        for (int n = 1; n <= rm.BooksToWin - 1; n++)
            yield return OneRitual(n, rm, sm, true);

        Check("6 photos apparues au total, pas plus", sm.PhotosSpawned == 6, $"({sm.PhotosSpawned})");
        Check("Après 5 rituels : il reste 1 photo", NextPhoto() != null && !rm.AllBurned && !rm.MirrorComplete);
        Check("Toujours aucune photo dehors", sm.BooksOutside() == 0, $"({sm.BooksOutside()})");
        NoiseSystem.OnNoise -= OnNoise;
    }

    private IEnumerator MeasureSpeed(string name, Key[] keys, float expected, float tol = .2f)
    {
        Teleport(G(new Vector3(0, .05f, -33f)), 0f);
        yield return .3f;
        Vector3 p0 = player.transform.position; float t0 = Time.time;
        Keys(keys);
        yield return 1.5f;
        float speed = Flat(player.transform.position - p0).magnitude / (Time.time - t0);
        string diag = $"état {pc.State}, ralenti x{Field("slowMultiplier"):F2}, boost x{Field("boostMultiplier"):F2}, hauteur {cc.height:F2}, sol {cc.isGrounded}";
        Keys();
        bool ok = Mathf.Abs(speed - expected) <= expected * tol;
        Check(name, ok, $"vitesse {speed:F2} m/s (attendu ≈ {expected})" + (ok ? "" : " — " + diag));
        yield return .3f;
    }

    private IEnumerator Movement()
    {
        Section("Étape 1 — Déplacements");
        float walk = Field("walkSpeed"), run = Field("runSpeed"), crouch = Field("crouchSpeed");
        yield return MeasureSpeed("Marche (Z)", new[] { Key.W }, walk);
        yield return MeasureSpeed("Course (Maj + Z)", new[] { Key.W, Key.LeftShift }, run);
        Teleport(G(new Vector3(-30, .05f, -38f)), 90f); // le long de la pelouse de devant (dégagée)
        Keys(Key.W, Key.LeftShift);
        yield return 6.5f;
        Vector3 p0 = player.transform.position; float t0 = Time.time;
        yield return 1f;
        float sp = Flat(player.transform.position - p0).magnitude / (Time.time - t0);
        Keys();
        Check("Course illimitée (toujours vite après 7 s)", sp > run * .8f, $"vitesse {sp:F2}");
        yield return .5f;
        Check("Pas de sprint pour le joueur", Enum.GetNames(typeof(MoveState)).Length == 4);

        yield return MeasureSpeed("Accroupi (C + Z)", new[] { Key.W, Key.C }, crouch, .3f);
        yield return .5f;
        Check("Se relève après accroupi", cc.height > 1.7f, $"hauteur {cc.height:F2}");

        Teleport(G(new Vector3(0, .05f, -33f)), 0f);
        yield return .4f;
        float y0 = player.transform.position.y, maxY = y0;
        yield return Press(Key.Space);
        for (int i = 0; i < 30; i++) { maxY = Mathf.Max(maxY, player.transform.position.y); yield return null; }
        Check("Saut (Espace)", maxY - y0 > .5f, $"hauteur {maxY - y0:F2} m");
        yield return 1f;
        Check("Retombe au sol", cc.isGrounded);
    }

    private IEnumerator FlashlightTests()
    {
        Section("Étape 1 — Lampe torche");
        Check("Allumée au départ", lamp.IsOn);
        yield return Press(Key.F);
        Check("F éteint", !lamp.IsOn);
        yield return Press(Key.F);
        Check("F rallume", lamp.IsOn);

        Time.timeScale = 30f;
        yield return 600f;
        Time.timeScale = 1f;
        Check("Toujours allumée après 10 min (batterie illimitée)", lamp.IsOn);
    }

    private IEnumerator PickUp(string objName, bool expectAccepted, bool keyMode = false)
    {
        yield return PickUpObj(GameObject.Find(objName), objName, expectAccepted, keyMode);
    }

    private IEnumerator PickUpObj(GameObject go, string objName, bool expectAccepted, bool keyMode = false)
    {
        if (go == null) { Fail($"Objet {objName} introuvable"); yield break; }
        if (!AimAtObject(go)) { Fail($"Impossible de viser {objName} (bloqué ou caché)", go.transform.position.ToString()); yield break; }
        yield return null; yield return null;
        Check($"Vise {objName}", interactor.HasTarget);
        int before = Count();
        yield return Press(Key.E);
        yield return .2f;
        bool gone = go == null;
        if (keyMode) Check($"Ramasse {objName} (hors inventaire)", gone && Count() == before, $"cases {Count()}/3");
        else if (expectAccepted) Check($"Ramasse {objName}", gone && Count() == before + 1, $"cases {Count()}/3");
        else Check($"Refuse {objName} (inventaire plein)", !gone && Count() == before, $"cases {Count()}/3");
    }

    private IEnumerator InventoryTests()
    {
        Section("Étape 2 — Inventaire et items");
        Check("2 cases (demande de l'auteur)", inv.SlotCount == 2);
        string[] ids = { "BoissonEndurance", "Bougie", "Croix" };
        for (int i = 0; i < ids.Length; i++) Spawn(ids[i], new Vector3(12f + i * 3f, .3f, -30f));
        yield return 1f;
        yield return PickUp("TEST_BoissonEndurance", true);
        yield return PickUp("TEST_Bougie", true);
        yield return PickUp("TEST_Croix", false);
        Check("Lampe hors inventaire", lamp != null && Count() == 2);

        yield return Press(Key.Digit1);
        Check("Touche 1 sélectionne la case 1", inv.SelectedIndex == 0, $"case {inv.SelectedIndex + 1}");
        yield return Click();
        Check("Boisson donne le boost", pc.IsBoosted);
        Check("Boisson consommée", inv.GetItem(0) == null);
        yield return MeasureSpeed("Marche boostée (+20 %)", new[] { Key.W }, Field("walkSpeed") * 1.2f, .2f);

        yield return PickUp("TEST_Croix", true); // de la place maintenant
        int slot = inv.IndexOf(ItemType.Cross);
        yield return Press(Key.Digit1 + Mathf.Max(0, slot));
        int pickups = FindObjectsByType<PickupItem>().Length;
        yield return Press(Key.G);
        yield return .5f;
        Check("G lâche l'objet", inv.IndexOf(ItemType.Cross) < 0 && FindObjectsByType<PickupItem>().Length == pickups + 1);
    }

    private IEnumerator DoorsAndZones()
    {
        Section("Étape 3 — Portes et zones");
        var zm = ZoneManager.Instance;
        int sp0 = zm.GetOpenSpawnPoints().Count;
        Check("Zones ouvertes au départ = Jardin, Entrée, Salon", zm.OpenZones.Count == 3, $"({zm.OpenZones.Count})");

        var front = GameObject.Find("Porte_Jardin_vers_Entree").GetComponent<Door>();
        Vector3 fwd = front.transform.forward, dp = front.transform.position;
        Check("Porte d'entrée fermée au départ", !front.IsOpen);
        Teleport(dp - fwd * 1.5f + Vector3.up * .05f, Quaternion.LookRotation(fwd).eulerAngles.y);
        Keys(Key.W); yield return 1.5f; Keys();
        Check("Porte fermée bloque le passage", Vector3.Dot(player.transform.position - dp, fwd) < 0f);
        AimAt(dp + Vector3.up * 1.1f, dp - fwd * 1.2f + Vector3.up * .05f);
        yield return null; yield return null;
        Check("Vise la porte", interactor.HasTarget);
        yield return Press(Key.E);
        yield return .8f;
        Check("E ouvre la porte", front.IsOpen);
        Teleport(dp - fwd * 1.2f + Vector3.up * .05f, Quaternion.LookRotation(fwd).eulerAngles.y);
        Keys(Key.W); yield return 1.5f; Keys();
        Check("Porte ouverte laisse passer", Vector3.Dot(player.transform.position - dp, fwd) > .5f);

        var sam = GameObject.Find("Porte_Entree_vers_SalleAManger").GetComponent<Door>();
        Vector3 sp = sam.transform.position, sf = sam.transform.forward;
        AimAt(sp + Vector3.up * 1.1f, sp - sf * 1.2f + Vector3.up * .05f);
        yield return null;
        yield return Press(Key.E);
        yield return .3f;
        Check("Sans clé : reste verrouillée", sam.IsLocked && !sam.IsOpen);
        GameObject samKey = null;
        foreach (var k in FindObjectsByType<KeyPickup>())
            if (k.keyId == "Cle_SalleAManger") samKey = k.gameObject;
        Check("Clé de la salle à manger apparue au départ", samKey != null);
        yield return PickUpObj(samKey, "clé salle à manger", false, true);
        Check("Clé dans le trousseau, pas dans l'inventaire", ring.Has("Cle_SalleAManger"));
        AimAt(sp + Vector3.up * 1.1f, sp - sf * 1.2f + Vector3.up * .05f);
        yield return null;
        yield return Press(Key.E);
        yield return .8f;
        Check("Avec clé : déverrouillée et ouverte", !sam.IsLocked && sam.IsOpen);
        Check("Zone ajoutée aux zones d'apparition", zm.GetOpenSpawnPoints().Count > sp0, $"{sp0} → {zm.GetOpenSpawnPoints().Count} points");
        Check("Autre porte de la même zone déverrouillée", !GameObject.Find("Porte_Salon_vers_SalleAManger").GetComponent<Door>().IsLocked);
        Vector3 hinge = sam.transform.Find("Charniere").position;
        AimAt(hinge + sf * .45f + Vector3.up * 1.1f, sp - sf * 1.0f + sam.transform.right * .35f + Vector3.up * .05f);
        yield return null; yield return null;
        Check("Vise le battant ouvert", interactor.HasTarget);
        yield return Press(Key.E);
        yield return .8f;
        Check("E referme la porte", !sam.IsOpen);

        var cui = GameObject.Find("Porte_Entree_vers_Cuisine").GetComponent<Door>();
        Vector3 cp = cui.transform.position, cf = cui.transform.forward;
        string code = cui.zone.code;
        Check("Code à 4 chiffres tiré au hasard", code != null && code.Length == 4, $"({code})");
        AimAt(cp + Vector3.up * 1.1f, cp - cf * 1.2f + Vector3.up * .05f);
        yield return null; yield return null;
        Check("Vise la porte de la cuisine", interactor.HasTarget, interactor.HasTarget ? "" : "rien sous le point de visée");
        yield return Press(Key.E);
        yield return .2f;
        Check("E ouvre le pavé à code", CodePanel.IsOpen);
        Check("Joueur bloqué pendant le pavé", !pc.CanMove);
        string wrong = ((int.Parse(code) + 1) % 10000).ToString("0000");
        yield return TypeCode(wrong);
        yield return Press(Key.Enter);
        Check("Mauvais code refusé", cui.IsLocked && CodePanel.IsOpen);
        yield return TypeCode(code);
        yield return Press(Key.Enter);
        yield return .8f;
        Check("Bon code : déverrouillée et ouverte", !cui.IsLocked && cui.IsOpen);
        Check("Pavé fermé, joueur libre", !CodePanel.IsOpen && pc.CanMove);

        var e1 = GameObject.Find("Porte_Entree_vers_Etage1").GetComponent<Door>();
        Vector3 ep = e1.transform.position, ef = e1.transform.forward;
        AimAt(ep + Vector3.up * 1.1f, ep - ef * 1.2f + Vector3.up * .05f);
        yield return null; yield return null;
        yield return Press(Key.E);
        yield return .2f;
        Check("Pavé étage 1 ouvert", CodePanel.IsOpen);
        yield return Press(Key.Escape);
        yield return .2f;
        Check("Échap ferme le pavé sans ouvrir", !CodePanel.IsOpen && e1.IsLocked && pc.CanMove);
    }

    private IEnumerator Chests()
    {
        Section("Étape 4 — Coffres et pièges");
        var prefab = refs.chestPrefab;
        var many = new List<Chest>();
        for (int i = 0; i < 300; i++)
            many.Add(Instantiate(prefab, new Vector3(0, -50f - i, 0), Quaternion.identity).GetComponent<Chest>());
        yield return null; yield return null;
        int traps = 0, empty = 0;
        foreach (var c in many) { if (c.Trap != ChestTrap.None) traps++; else if (c.Loot == null) empty++; }
        foreach (var c in many) Destroy(c.gameObject);
        Check("≈20 % de coffres piégés", traps > 30 && traps < 90, $"({traps}/300)");
        Check("Coffre non piégé jamais vide", empty == 0, $"({empty} vides)");

        var kinds = new (ChestTrap trap, string label)[] { (ChestTrap.None, "normal"), (ChestTrap.LampeCoupee, "lampe coupée"),
                                                           (ChestTrap.JambesLourdes, "jambes lourdes"), (ChestTrap.ChauvesSouris, "chauves-souris") };
        var pile = refs.Item("BoissonEndurance");
        for (int i = 0; i < kinds.Length; i++)
        {
            // anciennes coordonnées du jardin, converties dans le jardin réduit
            var c = Instantiate(prefab, G(new Vector3(-12f - i * 8f, 0f, -30f)), Quaternion.identity).GetComponent<Chest>();
            c.Configure(kinds[i].trap == ChestTrap.None ? pile : null, kinds[i].trap, false);
            yield return null;
            if (!lamp.IsOn) lamp.SetOn(true);
            int pickups = FindObjectsByType<PickupItem>().Length;
            if (!AimAtObject(c.gameObject)) { Fail($"Viser coffre {kinds[i].label}"); continue; }
            yield return null;
            Keys(Key.E); yield return 2f; Keys(); yield return .3f;
            Check($"Coffre {kinds[i].label} : ouvert en maintenant E", c.IsOpened);
            switch (kinds[i].trap)
            {
                case ChestTrap.None:
                    Check("Coffre normal : donne un objet", FindObjectsByType<PickupItem>().Length == pickups + 1);
                    break;
                case ChestTrap.LampeCoupee:
                    Check("Lampe coupée", !lamp.IsOn && lamp.IsCut);
                    yield return Press(Key.F);
                    Check("Lampe coupée : F ne la rallume pas", !lamp.IsOn);
                    yield return 10.5f;
                    Check("Lampe revient après 10 s", lamp.IsOn && !lamp.IsCut);
                    break;
                case ChestTrap.JambesLourdes:
                    Check("Jambes lourdes : course impossible", !pc.CanRun);
                    yield return MeasureSpeed("Jambes lourdes : Maj = vitesse de marche", new[] { Key.W, Key.LeftShift }, Field("walkSpeed"));
                    yield return 9f;
                    Check("Course revient après 10 s", pc.CanRun);
                    break;
                case ChestTrap.ChauvesSouris:
                    Check("Chauves-souris : screamer lancé", BatSwarm.Active != null);
                    yield return 2f;
                    Check("Chauves-souris : disparaissent", BatSwarm.Active == null);
                    break;
            }
        }
    }

    private IEnumerator SpawnRules()
    {
        Section("Étape 4 — Apparitions aléatoires");
        var sm = SpawnManager.Instance;
        var zm = ZoneManager.Instance;
        Check("SpawnManager présent", sm != null);
        if (sm == null) yield break;

        int photos = 0, receptacles = 0, candles = 0, chests = 0;
        bool pedestalInside = false;
        foreach (var r in sm.Records)
        {
            if (r.what == "socle") pedestalInside = r.inZone != null && !sm.IsOutside(r.inZone);
            if (r.what == "photo") { photos++; Check($"Photo dans une zone ouverte ({(r.inZone ? r.inZone.displayName : "?")})", r.inZoneWasOpen); }
            if (r.what == "receptacle") { receptacles++; Check($"Réceptacle dans la maison ({(r.inZone ? r.inZone.displayName : "?")})", !sm.IsOutside(r.inZone)); }
            if (r.what == "bougie") { candles++; Check($"Bougie dans la maison, zone ouverte ({(r.inZone ? r.inZone.displayName : "?")})", r.inZoneWasOpen && !sm.IsOutside(r.inZone)); }
            if (r.what == "coffre") chests++;
        }
        // Les photos sont dans les chambres (étages) : aucune tant que l'étage 1 est fermé, puis 2 dès qu'il s'ouvre
        Zone etage1 = null;
        foreach (var z in zm.AllZones) if (z.zoneId == "Etage1") etage1 = z;
        int attendues = etage1 != null && etage1.IsOpen ? 2 : 0;
        Check(attendues == 0 ? "Aucune photo tant que les chambres sont fermées" : "2 photos dès que les chambres sont ouvertes",
              photos == attendues && sm.PhotosSpawned == attendues, $"({photos})");
        Check("Un réceptacle par photo", receptacles == photos, $"({receptacles})");
        Check("Socle du miroir posé dès le début, dans la maison", sm.Pedestal != null && pedestalInside);
        Check("3 bougies au départ dans la maison", candles == 3, $"({candles})");   // 08/12 : +50 %
        Check("Coffres dans les zones ouvertes", chests >= 3, $"({chests})");

        int guard = 0;
        bool progress = true;
        while (progress && guard++ < 40)
        {
            progress = false;
            foreach (var r in sm.Records.ToArray())
            {
                if (r.forZone == null || r.forZone.IsOpen) continue;
                if (r.what == "coffre_code") { var cc2 = r.obj.GetComponent<CodeChest>(); if (!cc2.IsOpened) { cc2.Open(); progress = true; } }
                else if (r.what == "cle" || (r.what == "code" && r.forZone.lockType == LockType.Code)) { zm.Open(r.forZone); progress = true; }
            }
            yield return null;
        }
        int locked = 0; string lockedNames = "";
        foreach (var z in zm.AllZones) if (!z.IsOpen) { locked++; lockedNames += z.displayName + " "; }
        Check("Jamais bloqué : toutes les zones s'ouvrent en suivant clés et codes", locked == 0, locked > 0 ? $"bloquées : {lockedNames}" : $"({zm.AllZones.Count} zones)");

        int unlockItems = 0;
        foreach (var r in sm.Records)
        {
            if (r.forZone == null) continue;
            unlockItems++;
            Check($"{r.what} de {r.forZone.displayName} : apparu dans une zone déjà ouverte ({(r.inZone ? r.inZone.displayName : "?")})", r.inZoneWasOpen);
            Check($"{r.what} de {r.forZone.displayName} : jamais derrière sa propre porte", r.inZone != r.forZone);
        }
        Check("Chaque zone verrouillée a eu sa clé ou son code", unlockItems >= 11, $"({unlockItems} objets)");

        // Le test accéléré de la lampe (5 min de jeu) a déjà laissé le temps aux croix d'apparaître
        int crossesInWorld = 0;
        foreach (var r in sm.Records) if (r.what == "croix") crossesInWorld++;
        Check("Assez de croix : 2 dès le départ, d'autres au fil du temps (max 10)", sm.CrossesSpawned >= 4 && sm.CrossesSpawned <= 10, $"({sm.CrossesSpawned})");
        Check("Aucune photo dehors", sm.BooksOutside() == 0, $"({sm.BooksOutside()})");

        // Pièces meublées : les points d'apparition restent libres
        int blocked = 0; string blockedNames = "";
        foreach (var z in zm.AllZones)
            foreach (var t in z.spawnPoints)
            {
                if (t == null) continue;
                foreach (var c in Physics.OverlapSphere(t.position + Vector3.up * .5f, .3f, ~0, QueryTriggerInteraction.Ignore))
                {
                    if (c.GetComponentInParent<PickupItem>() || c.GetComponentInParent<Chest>() || c.GetComponentInParent<KeyPickup>()
                        || c.GetComponentInParent<CodeNote>() ||c.GetComponentInParent<CodeChest>()
                        || c.GetComponentInParent<PhotoReceptacle>() || c.GetComponentInParent<MirrorPedestal>()   // objets de jeu posés sur un point
                        || c.GetComponentInParent<Door>() || c.transform.IsChildOf(player.transform)) continue;
                    blocked++; blockedNames += t.name + "(" + c.name + ") "; break;
                }
            }
        Check("Meubles : aucun point d'apparition bloqué", blocked == 0, blocked > 0 ? blockedNames : "");
    }

    private IEnumerator Navigation()
    {
        Section("Navigation — toutes les portes et escaliers");
        var zm = ZoneManager.Instance;
        foreach (var z in zm.AllZones) zm.Open(z);
        var doors = FindObjectsByType<Door>();
        foreach (var d in doors) if (!d.IsOpen) d.Toggle();
        yield return 1f;
        Check("Toutes les zones ouvrables", zm.OpenZones.Count == zm.AllZones.Count);

        foreach (var d in doors)
        {
            Vector3 p = d.transform.position, f = d.transform.forward;
            Teleport(p - f * 1.2f + Vector3.up * .05f, Quaternion.LookRotation(f).eulerAngles.y);
            yield return .1f;
            Keys(Key.W); yield return 1.8f; Keys();
            float through = Vector3.Dot(player.transform.position - p, f);
            Check($"Traverse {d.name}", through > .4f, $"({through:F2} m)" + (through > .4f ? "" : " bloqué par : " + Blockers(f)));
        }

        yield return Climb("Escalier RDC → étage 1", new Vector3(1.7f, .05f, -6.1f), 0f, 2.8f, true);
        yield return Climb("Escalier étage 1 → étage 2", new Vector3(-1.7f, 3.05f, -6.1f), 0f, 5.8f, true);
        yield return Climb("Escalier cave (descente)", new Vector3(9.6f, .05f, 6.2f), -90f, -2.6f, false);
        yield return Climb("Escalier cave (montée)", new Vector3(4.1f, -2.95f, 6.2f), 90f, -.2f, true);

        Teleport(G(new Vector3(0, .05f, -33f)), 0f);
        yield return .5f;
        Check("Pas de chute à travers le sol (jardin)", player.transform.position.y > -1f);
    }

    private IEnumerator Climb(string name, Vector3 start, float yaw, float targetY, bool up)
    {
        Teleport(start, yaw);
        yield return .2f;
        Keys(Key.W); yield return 4.5f; Keys();
        float y = player.transform.position.y;
        bool ok = up ? y > targetY : y < targetY;
        Check(name, ok, $"(y = {y:F2})" + (ok ? "" : " bloqué par : " + Blockers(player.transform.forward)));
    }

    // ------------------------------------------------------------------ Accès pour les tests des étapes suivantes

    public GameObject Player => player;
    public PlayerController Controller => pc;
    public Inventory Inv => inv;
    public SmokeTestRefs Refs => refs;
    public void T(string name, bool ok, string detail = "") => Check(name, ok, detail);
    public void Title(string name) => Section(name);
    public void Tp(Vector3 pos, float yaw, float pitch = 0f) => Teleport(pos, yaw, pitch);
    public bool Aim(GameObject go) => AimAtObject(go);
    public static IEnumerator Tap(Key k) => Press(k);
    public static void Hold(params Key[] k) => Keys(k);
    public static IEnumerator LeftClick() => Click();
}
