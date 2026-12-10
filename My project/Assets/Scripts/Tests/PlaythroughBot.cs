using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

/// <summary>
/// Joueur-robot : fait une vraie partie (clavier / souris simulés, déplacement sur le NavMesh) du jardin jusqu'à
/// la victoire, et note combien de temps chaque objectif a pris (allumette, bougie, code, clé, rituels...).
/// Le robot connaît l'emplacement des objets (il ne les cherche pas à l'aveugle) : les durées mesurées sont donc
/// des durées de TRAJET minimales, pas de recherche. Rapport : Tests/partie_bot.txt.
/// Inactif en jeu normal. Lancé par Horreur > Tests > Partie complète (robot).
/// </summary>
public class PlaythroughBot : MonoBehaviour
{
    public static string ReportPath;
    public static float TimeScale = 3f;
    public static float TimeLimit = 2400f;   // secondes de jeu
    public static event Action<string> Finished;
    /// <summary>Diagnostic : { départ, arrivée } → le robot ne fait que ce trajet, toutes zones ouvertes, avec une trace.</summary>
    public static Vector3[] TestWalk;
    public static bool Invincible;   // le monstre attrape sans tuer (captures comptées) : vérifie la chaîne complète jusqu'à la victoire
    private bool trace;
    private float nextTrace;

    // Le NavMesh de la scène est cuit pour le monstre (marche 0,75 m) : le robot passerait sur les chaises et les caisses.
    // On cuit au lancement un NavMesh aux mesures du joueur (CharacterController : marche 0,35, rayon 0,35, hauteur 1,8),
    // avec les mêmes réglages et NavMeshModifier (portes, joueur ignorés) que la surface d'origine.
    private NavMeshQueryFilter qf = new NavMeshQueryFilter { agentTypeID = 0, areaMask = NavMesh.AllAreas };
    private void ConstruireNavJoueur()
    {
        var src = FindAnyObjectByType<Unity.AI.Navigation.NavMeshSurface>();
        if (src == null) { Log("!! Pas de NavMeshSurface : NavMesh du monstre utilisé"); return; }
        var st = NavMesh.CreateSettings();   // copie : les valeurs modifiées ne vont que dans BuildNavMeshData
        st.agentRadius = .35f; st.agentHeight = 1.8f; st.agentClimb = .34f; st.agentSlope = 45f; st.minRegionArea = src.minRegionArea;
        var markups = new List<NavMeshBuildMarkup>();
        foreach (var m in FindObjectsByType<Unity.AI.Navigation.NavMeshModifier>())
            markups.Add(new NavMeshBuildMarkup { root = m.transform, overrideArea = m.overrideArea, area = m.area, ignoreFromBuild = m.ignoreFromBuild });
        var sources = new List<NavMeshBuildSource>();
        NavMeshBuilder.CollectSources(null, src.layerMask, src.useGeometry, src.defaultArea, markups, sources);
        var data = NavMeshBuilder.BuildNavMeshData(st, sources, new Bounds(Vector3.zero, Vector3.one * 500f), Vector3.zero, Quaternion.identity);
        NavMesh.AddNavMeshData(data);
        qf = new NavMeshQueryFilter { agentTypeID = st.agentTypeID, areaMask = NavMesh.AllAreas };
    }

    public static PlaythroughBot Launch()
    {
        var go = new GameObject("PlaythroughBot");
        DontDestroyOnLoad(go);
        return go.AddComponent<PlaythroughBot>();
    }

    private GameObject player;
    private CharacterController cc;
    private PlayerController pc;
    private bool ripping;   // victoire : il reste à marcher jusqu'au monstre pour lui arracher la tête
    private Transform cam;
    private Inventory inv;
    private KeyRing ring;
    private PlayerInteractor interactor;
    private Flashlight lamp;
    private readonly StringBuilder log = new StringBuilder();
    private readonly List<string> consoleErrors = new List<string>();
    private readonly Dictionary<string, string> knownCodes = new Dictionary<string, string>();
    private float t0;
    private int anomalies;
    private float distWalked;
    private string outcome = "inachevée";
    private bool wantW, wantShift, wantE, wantCrouch, wantA, wantD;
    private readonly HashSet<string> milestones = new HashSet<string>();

    private float GameTime => Time.time - t0;

    private void Log(string s)
    {
        float t = GameTime;
        log.AppendLine($"[{(int)(t / 60):00}:{(int)(t % 60):00}] {s}");
        if (Net.Active) Debug.Log($"[BOT] {s}");   // coop : visible dans le journal du joueur
    }

    private void Anomaly(string s) { anomalies++; Log("!! " + s); }

    private void Milestone(string name)
    {
        if (milestones.Add(name)) Log($"** {name} (distance parcourue {distWalked:F0} m)");
    }

    private void OnLog(string msg, string stack, LogType type)
    {
        if ((type == LogType.Error || type == LogType.Exception || type == LogType.Assert) && !msg.StartsWith("RenderTexture.Create") && !msg.StartsWith("DrawDepthNormalPrepass") && !msg.StartsWith("EndRenderPass") && !msg.StartsWith("RuntimeNavMeshBuilder"))
            consoleErrors.Add($"{type}: {msg}");
    }

    // ------------------------------------------------------------------ Entrées simulées

    private void ApplyKeys()
    {
        var keys = new List<Key>();
        if (wantW) keys.Add(Key.W);
        if (wantShift) keys.Add(Key.LeftShift);
        if (wantE) keys.Add(Key.E);
        if (wantCrouch) keys.Add(Key.LeftCtrl);
        if (wantA) keys.Add(Key.A);
        if (wantD) keys.Add(Key.D);
        InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(keys.ToArray()));
    }

    private void ReleaseAll()
    {
        wantW = wantShift = wantE = wantCrouch = wantA = wantD = false;
        if (Keyboard.current != null) ApplyKeys();
        if (Mouse.current != null) InputSystem.QueueStateEvent(Mouse.current, new MouseState());
    }

    private IEnumerator TapKey(Key k)
    {
        InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(k)); yield return null; yield return null;
        InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState()); yield return null; yield return null;
    }

    private IEnumerator TapE()
    {
        wantE = true; ApplyKeys(); yield return null; yield return null;
        wantE = false; ApplyKeys(); yield return null; yield return null;
    }

    private IEnumerator LeftClick()
    {
        InputSystem.QueueStateEvent(Mouse.current, new MouseState().WithButton(MouseButton.Left, true)); yield return null; yield return null;
        InputSystem.QueueStateEvent(Mouse.current, new MouseState()); yield return null; yield return null;
    }

    private IEnumerator TypeCode(string digits)
    {
        foreach (char c in digits) yield return TapKey(c == '0' ? Key.Digit0 : Key.Digit1 + (c - '1'));
    }

    private void SetLook(float yaw, float pitch)
    {
        player.transform.rotation = Quaternion.Euler(0, yaw, 0);
        typeof(PlayerController).GetField("pitch", BindingFlags.NonPublic | BindingFlags.Instance)?.SetValue(pc, pitch);
        cam.localRotation = Quaternion.Euler(pitch, 0, 0);
    }

    private void TurnToward(Vector3 worldPoint, float maxDegPerSec, bool pitchToo)
    {
        Vector3 d = worldPoint - cam.position;
        float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
        float pitch = pitchToo ? Mathf.Atan2(-d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg : 0f;
        float step = maxDegPerSec * Time.deltaTime;
        float curYaw = player.transform.eulerAngles.y;
        float curPitch = cam.localEulerAngles.x; if (curPitch > 180f) curPitch -= 360f;
        SetLook(Mathf.MoveTowardsAngle(curYaw, yaw, step), Mathf.MoveTowards(curPitch, pitch, step));
    }

    // ------------------------------------------------------------------ Déplacement

    private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0, v.z);

    private bool Sample(Vector3 p, out Vector3 onMesh)
    {
        if (NavMesh.SamplePosition(p, out var h, 2.5f, qf)) { onMesh = h.position; return true; }
        onMesh = p; return false;
    }

    /// <summary>Un objet physique (hors joueur et déclencheurs) occupe-t-il la place d'un joueur debout ici ?</summary>
    private bool Occupe(Vector3 pied, GameObject cible = null)
    {
        foreach (var c in Physics.OverlapCapsule(pied + Vector3.up * .45f, pied + Vector3.up * 1.5f, .3f, ~0, QueryTriggerInteraction.Ignore))
            if (!c.transform.IsChildOf(player.transform) && (cible == null || !c.transform.IsChildOf(cible.transform))) return true;   // la cible elle-même ne gêne pas
        return false;
    }

    /// <summary>Longueur du trajet à pied (NavMesh) jusqu'à un point ; -1 si impossible.</summary>
    private float PathLength(Vector3 to)
    {
        if (!Sample(player.transform.position, out var a) || !Sample(to, out var b)) return -1f;
        var path = new NavMeshPath();
        if (!NavMesh.CalculatePath(a, b, qf, path) || path.status != NavMeshPathStatus.PathComplete) return -1f;
        float len = 0;
        for (int i = 1; i < path.corners.Length; i++) len += Vector3.Distance(path.corners[i - 1], path.corners[i]);
        return len;
    }

    private Door DoorAhead(float reach)
    {
        if (!Physics.Raycast(cam.position - Vector3.up * .5f, Flat(cam.forward).normalized, out var hit, reach, ~0, QueryTriggerInteraction.Collide)) return null;
        return hit.collider.GetComponentInParent<Door>();
    }

    private bool running;   // le robot court quand le monstre le poursuit
    private Door[] doorsCache = new Door[0];

    /// <summary>Marche jusqu'à ce point (porte fermée = ouverte avec E). Faux si impossible.</summary>
    private IEnumerator Walk(Vector3 target, float stopDist, Action<bool> done, bool allowPartial = false)
    {
        bool ok = false;
        float repath = 0, lastMoveCheck = Time.time, doorCool = 0, stuckSince = -1;
        Vector3 lastPos = player.transform.position;
        NavMeshPath path = new NavMeshPath();
        int idx = 1;
        float giveUp = Time.time + 150f;
        while (Time.time < giveUp)
        {
            if (GameManager.Instance != null && (GameManager.Instance.IsGameOver || (GameManager.Instance.IsVictory && !ripping))) break;
            if (CodePanel.IsOpen) { yield return null; continue; }
            Vector3 pos = player.transform.position;
            if (Flat(pos - target).magnitude < stopDist && Mathf.Abs(pos.y - target.y) < 2.2f) { ok = true; break; }

            repath -= Time.deltaTime;
            if (repath <= 0 || path.corners.Length == 0)
            {
                repath = 1f; idx = 1;
                if (Sample(pos, out var a) && Sample(target, out var b))
                    NavMesh.CalculatePath(a, b, qf, path);
                if (path.status == NavMeshPathStatus.PathInvalid || path.corners.Length < 2 || (!allowPartial && path.status != NavMeshPathStatus.PathComplete))
                {
                    Anomaly($"Aucun chemin complet vers {target:F1} depuis {pos:F1} ({path.status})");
                    break;
                }
            }
            // coin proche passé seulement si le suivant est en vue (sinon on coupe à travers le mur, ex. bas de l'escalier)
            while (idx < path.corners.Length - 1 && (Flat(path.corners[idx] - pos).magnitude < .25f || Flat(path.corners[idx] - pos).magnitude < .6f && !NavMesh.Raycast(pos, path.corners[idx + 1], out _, qf))) idx++;
            Vector3 c = path.corners[Mathf.Min(idx, path.corners.Length - 1)];
            // Porte proche sur le trajet : on la passe bien au centre (l'ouverture n'a que 20 cm de marge de chaque côté)
            foreach (var dd in doorsCache)
            {
                if (dd == null) continue;
                Vector3 dp = dd.transform.position, f = Flat(dd.transform.forward).normalized;
                Vector3 rel = Flat(pos - dp);
                float along = Vector3.Dot(rel, f), lateral = Vector3.Dot(rel, Flat(dd.transform.right).normalized);
                if (Mathf.Abs(along) > 2f || Mathf.Abs(lateral) > 1.2f || Mathf.Abs(pos.y - dp.y) > 1f) continue;
                // côté visé = côté du coin du chemin (fixe), pas le signe de « along » qui bascule dans l'embrasure -> va-et-vient
                Vector3 relC = Flat(c - dp);
                float aC = Vector3.Dot(relC, f), sc = Mathf.Sign(aC);
                Vector3 passe = dp + f * sc * .8f;
                if (Mathf.Abs(along) > .45f)
                {
                    if (Mathf.Sign(along) == sc) continue; // le chemin ne franchit pas cette porte
                    Vector3 x = Vector3.Lerp(rel, relC, along / (along - aC));
                    if (Mathf.Abs(Vector3.Dot(x, Flat(dd.transform.right).normalized)) > .8f) continue; // franchit le mur ailleurs
                    // pas encore aligné sur l'axe de la porte : on se place d'abord en face ; aligné : on traverse
                    // porte fermée qui s'ouvre vers nous : on attend hors du balayage du battant (sinon il nous pousse dans le recoin derrière lui)
                    float recul = .7f;
                    var bat = !dd.IsOpen && dd.Hinge != null ? dd.Hinge.GetComponentInChildren<Collider>() : null;
                    if (bat != null && Mathf.Sign(Vector3.Dot(Flat(Quaternion.AngleAxis(dd.OpenAngle, Vector3.up) * (bat.bounds.center - dd.Hinge.position)), f)) == -sc) recul = 1.3f;
                    Vector3 sidePt = dp - f * sc * recul;
                    bool aligne = Mathf.Abs(lateral) < .2f && Mathf.Abs(along) < recul + .35f;   // centré, entre le point d'attente et la porte
                    c = aligne ? passe : sidePt;
                }
                else if (Mathf.Abs(lateral) < .8f) c = passe; // dans l'embrasure : on sort au centre, côté du chemin
                else continue;
                break;
            }
            c.y = pos.y + 1.6f;
            if (trace && Time.time >= nextTrace)
            {
                nextTrace = Time.time + .5f;
                Log($"   pos {pos:F2} coin[{idx}/{path.corners.Length}] {path.corners[Mathf.Min(idx, path.corners.Length - 1)]:F2} vise {c:F2} W={wantW} {Blockers()}");
            }
            TurnToward(c, 420f, false);
            Vector3 toC = Flat(c - pos);
            float ang = Vector3.Angle(Flat(cam.forward), toC);
            wantW = ang < 40f;
            wantShift = running && wantW;
            ApplyKeys();

            // Porte fermée devant : on l'ouvre
            doorCool -= Time.deltaTime;
            if (wantW && doorCool <= 0)
            {
                Door d = DoorAhead(1.8f);
                // porte vue en tournant mais que le chemin ne traverse pas (ex. sas devant la cuisine) : on l'ignore
                if (d != null && !d.IsOpen)
                {
                    // sur le trajet = le segment vers le prochain coin du chemin traverse l'ouverture de la porte (± 0,8 m de son centre)
                    Vector3 df = Flat(d.transform.forward).normalized, dr = Flat(d.transform.right).normalized;
                    bool traverse = false;
                    float a0 = Vector3.Dot(Flat(pos - d.transform.position), df);
                    foreach (var cn in new[] { path.corners[Mathf.Min(idx, path.corners.Length - 1)], c })   // coin brut et point de passage de porte
                    {
                        float a1 = Vector3.Dot(Flat(cn - d.transform.position), df);
                        if (Mathf.Sign(a0) == Mathf.Sign(a1)) continue;
                        Vector3 x = Vector3.Lerp(Flat(pos), Flat(cn), a0 / (a0 - a1));
                        traverse |= Mathf.Abs(Vector3.Dot(x - Flat(d.transform.position), dr)) < .8f;
                    }
                    if (!traverse) d = null;
                }
                if (d != null && !d.IsOpen)
                {
                    if (d.IsLocked)
                    {
                        // la porte qu'on veut ouvrir : on est arrivé ; sinon c'est un vrai problème de chemin
                        if (Flat(target - d.transform.position).magnitude < 2.2f) { ok = true; break; }
                        Anomaly($"Porte verrouillée sur le chemin : {d.name}"); break;
                    }
                    ReleaseAll();
                    TurnToward(d.transform.position + Vector3.up * 1.1f, 1000000f, true);
                    yield return null;
                    yield return TapE();
                    // un battant qui s'ouvre vers soi peut coincer : on recule un instant
                    InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(Key.S));
                    yield return .5f;
                    InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState());
                    yield return .3f;
                    doorCool = 1.2f;
                    SetLook(player.transform.eulerAngles.y, 0f);
                    continue;
                }
            }

            // Pas de progrès : coincé ?
            if (Time.time - lastMoveCheck > 1f)
            {
                float moved = Flat(pos - lastPos).magnitude;
                distWalked += moved;
                if (wantW && moved < (running ? .6f : .3f))
                {
                    if (stuckSince < 0) stuckSince = Time.time;
                    float stuck = Time.time - stuckSince;
                    if (stuck > 1.2f && stuck < 2.5f) yield return TapKey(Key.Space);
                    if (stuck > 2.5f && stuck < 4f) { wantA = true; ApplyKeys(); yield return .5f; wantA = false; ApplyKeys(); }
                    if (stuck > 4f && stuck < 5.5f) { wantD = true; ApplyKeys(); yield return .8f; wantD = false; ApplyKeys(); }
                    if (stuck > 5.5f && stuck < 8f)
                    {
                        // Un battant ouvert barre le passage : on le referme (comme un joueur)
                        Door open = null;
                        foreach (var dd in FindObjectsByType<Door>())
                            if (dd.IsOpen && Vector3.Distance(dd.transform.position, pos) < 2.2f) { open = dd; break; }
                        if (open != null)
                        {
                            ReleaseAll();
                            Log($"   je referme {open.name} qui me bloque");
                            Bounds ob = BoundsOf(open.gameObject);
                            TurnToward(ob.center, 1000000f, true);
                            yield return null; yield return null;
                            yield return TapE();
                            yield return .8f;
                        }
                    }
                    if (stuck > 8f)
                    {
                        Anomaly($"Coincé à {pos:F1} vers {c:F1} ({Blockers()}) ; chemin : {string.Join(" ", Array.ConvertAll(path.corners, q => q.ToString("F1")))} → abandon");
                        ReleaseAll();
                        done(false);
                        yield break;
                    }
                }
                else stuckSince = -1;
                lastPos = pos; lastMoveCheck = Time.time;
            }
            yield return null;
        }
        ReleaseAll();
        if (!ok && Time.time >= giveUp) Anomaly($"Trop long pour atteindre {target} (abandon)");
        done(ok);
    }

    private string Blockers()
    {
        Vector3 feet = player.transform.position + Flat(cam.forward).normalized * .2f;
        var cols = Physics.OverlapCapsule(feet + Vector3.up * (cc.radius + .1f), feet + Vector3.up * (cc.height - cc.radius), cc.radius + .05f, ~0, QueryTriggerInteraction.Ignore);
        var names = new List<string>();
        foreach (var c in cols) if (!c.transform.IsChildOf(player.transform)) names.Add(c.name);
        return names.Count == 0 ? "rien" : string.Join(",", names);
    }

    // ------------------------------------------------------------------ Interaction

    private static Bounds BoundsOf(GameObject go)
    {
        var cols = go.GetComponentsInChildren<Collider>();
        if (cols.Length == 0) return new Bounds(go.transform.position, Vector3.one * .2f);
        Bounds b = cols[0].bounds;
        foreach (var c in cols) b.Encapsulate(c.bounds);
        return b;
    }

    /// <summary>Va près de l'objet, le vise et appuie sur E. Renvoie vrai si le robot a bien visé l'objet.</summary>
    // points d'où la visée a déjà échoué, par objet : on en essaie un autre au tour suivant (capot de voiture vu de côté)
    private readonly Dictionary<GameObject, List<Vector3>> echecsVisee = new Dictionary<GameObject, List<Vector3>>();

    private IEnumerator UseObject(GameObject go, Action<bool> done)
    {
        bool aimed = false;
        for (int attempt = 0; attempt < 3 && !aimed; attempt++)
        {
            Bounds b = BoundsOf(go);
            Vector3 spot = b.center;
            // Point d'approche sur le sol, un peu en retrait
            Vector3 dir = Flat(player.transform.position - b.center).normalized;
            if (dir.sqrMagnitude < .01f) dir = Vector3.forward;
            var doorObj = go.GetComponentInParent<Door>();
            if (doorObj != null)
            {
                // Porte : on se met du côté le plus court à pied (pas du côté « direction du joueur », qui peut être derrière la porte)
                Vector3 f = Flat(doorObj.transform.forward).normalized;
                Vector3 pa = doorObj.transform.position + f * 1.2f, pb = doorObj.transform.position - f * 1.2f;
                float la = PathLength(pa), lb = PathLength(pb);
                if (la < 0 && lb < 0) dir = f;
                else if (lb < 0 || (la >= 0 && la <= lb)) dir = f;
                else dir = -f;
                b = new Bounds(doorObj.transform.position + Vector3.up, b.size);
            }
            Vector3 foot = b.center;
            bool found = false;
            float baseY = Mathf.Max(b.min.y, go.transform.position.y - .3f);
            // On cherche un point au sol, au même niveau que l'objet (pas sur un meuble ni derrière un mur), atteignable à pied
            float[] angles = { 0, 40, -40, 80, -80, 120, -120, 160, 180 };
            float bestLen = float.MaxValue, bestLenCache = float.MaxValue;
            Vector3 footCache = foot; bool foundCache = false;
            var pourquoi = new StringBuilder();
            foreach (float a in angles)
            {
                Vector3 d2 = Quaternion.Euler(0, a, 0) * dir;
                // gros objet (capot de voiture, 1,8 m) : la distance part de son bord, sinon les essais retombent au même endroit
                float reach = Mathf.Max(.9f, Mathf.Max(b.extents.x, b.extents.z) + .45f) + attempt * .4f;
                Vector3 st = b.center + d2 * (doorObj != null ? 1.1f : reach);
                float refY = doorObj != null ? doorObj.transform.position.y : baseY;
                st.y = refY;
                if (!NavMesh.SamplePosition(st, out var hs, 1.5f, qf)) { pourquoi.Append($" {a}:horsNav"); continue; }
                float dy = refY - hs.position.y;   // objet posé sur un meuble : jusqu'à 1,3 m au-dessus du sol, mais pas un autre étage
                if (dy < -.5f || dy > 1.3f) { pourquoi.Append($" {a}:dy{dy:F2}"); continue; }
                if (Occupe(hs.position, go)) { pourquoi.Append($" {a}:occupé"); continue; }
                if (echecsVisee.TryGetValue(go, out var deja) && deja.Exists(e => (e - hs.position).sqrMagnitude < .36f)) { pourquoi.Append($" {a}:déjà raté"); continue; }   // battant ouvert, meuble... (le NavMesh ignore les portes)
                float len = PathLength(hs.position);
                if (len < 0) { pourquoi.Append($" {a}:chemin{hs.position:F1}"); continue; }
                if (doorObj == null || a == 0 || a == 180)
                {
                    // vue dégagée depuis les yeux (une haie entre le point et l'objet = on ne pourra pas viser)
                    Vector3 eye = hs.position + Vector3.up * 1.1f, cibleVue = b.center;
                    // gros objet (capot) : son centre est dans la carrosserie, on vise le point le plus proche de ses collisions
                    float bestC = float.MaxValue;
                    foreach (var gc in go.GetComponentsInChildren<Collider>())
                    {
                        // ClosestPoint exige une collision convexe : sinon, le coin le plus proche de sa boîte
                        var cp = gc is MeshCollider mc && !mc.convex ? gc.bounds.ClosestPoint(eye) : gc.ClosestPoint(eye);
                        float dc = (cp - eye).sqrMagnitude;
                        if (dc < bestC) { bestC = dc; cibleVue = cp; }
                    }
                    Vector3 toObj = cibleVue - eye;
                    RaycastHit vh = default;
                    bool cache = doorObj == null && Physics.Raycast(eye, toObj.normalized, out vh, toObj.magnitude - .05f, ~0, QueryTriggerInteraction.Ignore)
                        && !vh.collider.transform.IsChildOf(go.transform) && !go.transform.IsChildOf(vh.collider.transform);
                    if (!cache) { if (len < bestLen) { bestLen = len; foot = hs.position; found = true; } }
                    else { pourquoi.Append($" {a}:caché({(vh.collider != null ? vh.collider.name : "?")})"); if (len < bestLenCache) { bestLenCache = len; footCache = hs.position; foundCache = true; } }
                }
            }
            if (!found && foundCache) { foot = footCache; found = true; }   // objet rangé dans un meuble : le meuble lui-même masque, on garde l'ancien choix
            if (!found) { Anomaly($"Aucun point d'approche atteignable pour {go.name} en {b.center:F1} depuis {player.transform.position:F1} (dir {dir:F1} :{pourquoi})"); done(false); yield break; }
            bool ok = false;
            yield return Walk(foot, .3f, r => ok = r);
            if (!ok) { if (go == null) { done(false); yield break; } continue; }
            if (go == null) { done(true); yield break; }
            b = BoundsOf(go);
            // Regarde l'objet : on vérifie que le rayon du point de visée le touche
            for (int i = 0; i < 4 && !aimed; i++)
            {
                Vector3 aimPoint = b.center + new Vector3((i % 2 == 0 ? 1 : -1) * b.extents.x * .3f * (i / 2), b.extents.y * .3f * (i == 3 ? 1 : 0), 0);
                TurnToward(aimPoint, 1000000f, true);
                yield return null; yield return null;
                if (!interactor.HasTarget && attempt == 0 && i == 0)
                {
                    string fh2 = Physics.Raycast(cam.position, cam.forward, out var fhh, 4f, ~0, QueryTriggerInteraction.Collide) ? fhh.collider.name + " " + fhh.distance.ToString("F2") : "rien";
                    Log($"   (aim) vise {go.name} : angle {Vector3.Angle(cam.forward, aimPoint - cam.position):F1}°, distance {Vector3.Distance(cam.position, aimPoint):F2} m, le rayon touche {fh2}, pitch cam {cam.localEulerAngles.x:F0}, interacteur actif={interactor.enabled}");
                }
                if (interactor.HasTarget && ReferenceEquals(interactor.Current, go.GetComponentInChildren<IInteractable>())) aimed = true;   // objet rangé dans un meuble ouvert
                else if (interactor.HasTarget && Physics.Raycast(cam.position, cam.forward, out var hit, 2.6f, ~0, QueryTriggerInteraction.Collide)
                    && (hit.collider.transform.IsChildOf(go.transform) || go.transform.IsChildOf(hit.collider.transform) || hit.collider.GetComponentInParent<IInteractable>() == go.GetComponentInParent<IInteractable>()))
                    aimed = true;
            }
            if (!aimed && go != null)
            {
                if (!echecsVisee.TryGetValue(go, out var l)) echecsVisee[go] = l = new List<Vector3>();
                l.Add(player.transform.position);
            }
        }
        if (!aimed)
        {
            Bounds bb = BoundsOf(go);
            string hitName = "rien";
            Vector3 toC = bb.center - cam.position;
            if (Physics.Raycast(cam.position, toC.normalized, out var rh, 4f, ~0, QueryTriggerInteraction.Collide)) hitName = rh.collider.name + " à " + rh.distance.ToString("F2") + " m";
            string fwdHit = Physics.Raycast(cam.position, cam.forward, out var fh, 4f, ~0, QueryTriggerInteraction.Collide) ? fh.collider.name + " à " + fh.distance.ToString("F2") : "rien";
            var curField = typeof(PlayerInteractor).GetField("current", BindingFlags.NonPublic | BindingFlags.Instance);
            string cur = curField != null ? (curField.GetValue(interactor) as object)?.ToString() ?? "null" : "?";
            var camField = typeof(PlayerInteractor).GetField("cameraTransform", BindingFlags.NonPublic | BindingFlags.Instance);
            var icam = camField != null ? camField.GetValue(interactor) as Transform : null;
            Anomaly($"[diag viser] angle {Vector3.Angle(cam.forward, toC):F1}°, cam.forward touche {fwdHit}, interacteur voit {cur}, sa caméra = {(icam != null ? icam.name + (icam == cam ? " (même)" : " (DIFFÉRENTE) " + icam.position.ToString("F2")) : "?")}");
            Anomaly($"Impossible de viser {go.name} en {bb.center:F2} (taille {bb.size:F2}) depuis {player.transform.position:F2} : le rayon touche {hitName}, cible détectée={interactor.HasTarget}");
            done(false); yield break;
        }
        yield return TapE();
        yield return .3f;
        SetLook(player.transform.eulerAngles.y, 0f);
        done(true);
    }

    // ------------------------------------------------------------------ Planification

    private float Near(GameObject g) { float p = PathLength(g.transform.position); return p < 0 ? 9999f : p; }

    private bool Has(ItemType t) => inv.IndexOf(t) >= 0;

    private int FreeSlots() { int n = 0; for (int i = 0; i < inv.SlotCount; i++) if (inv.GetItem(i) == null) n++; return n; }

    private IEnumerator MakeRoom()
    {
        if (FreeSlots() > 0) yield break;
        for (int i = 0; i < inv.SlotCount; i++)
        {
            var it = inv.GetItem(i);
            if (it == null) continue;
            if (it.type == ItemType.Photo || it.type == ItemType.Candle || it.type == ItemType.Match || it.type == ItemType.LitCandle) continue;
            Log($"Inventaire plein : je lâche {it.displayName}");
            yield return TapKey(Key.Digit1 + i);
            yield return TapKey(Key.G);
            yield break;
        }
        Anomaly("Inventaire plein d'objets utiles : impossible de ramasser");
    }

    private IEnumerator PickUp(GameObject go, string what)
    {
        float t = GameTime, d = distWalked;
        yield return MakeRoom();
        bool ok = false;
        yield return UseObject(go, r => ok = r);
        Log($"{what} : {(ok ? "ramassé" : "ÉCHEC")} en {GameTime - t:F0} s ({distWalked - d:F0} m)");
    }

    private IEnumerator Step()
    {
        var rm = RitualManager.Instance;
        var sm = SpawnManager.Instance;

        if (rm.HasMirror) { yield return FinishMonster(); yield break; }
        if (rm.MirrorComplete || rm.ShardsCarried > 0)
        {
            Milestone(rm.MirrorComplete ? "Miroir complet" : "Morceau en main");
            if (sm.Pedestal != null)
            {
                yield return UseObject(sm.Pedestal.gameObject, r => { });
                yield break;
            }
        }

        var recs = FindObjectsByType<PhotoReceptacle>();
        foreach (var r in recs)
            if (r.ShardReady)
            {
                yield return UseObject(r.gameObject, ok => { });
                yield break;
            }

        PhotoReceptacle posed = null;
        foreach (var r in recs) if (r.HasPhoto) { posed = r; break; }

        if (posed != null)
        {
            if (Has(ItemType.LitCandle))
            {
                float t = GameTime;
                int before = rm.BooksBurned;
                yield return UseObject(posed.gameObject, ok => { });
                yield return rm.BurnDuration + 1f;
                if (rm.BooksBurned > before) { Milestone($"Rituel {rm.BooksBurned} accompli"); }
                yield break;
            }
            if (!Has(ItemType.Candle)) { yield return FetchCandle(); yield break; }
            yield return LightAtCampfire();
            yield break;
        }

        // Photo dans l'inventaire : on la pose sur son réceptacle
        for (int i = 0; i < inv.SlotCount; i++)
        {
            var it = inv.GetItem(i);
            if (it == null || it.type != ItemType.Photo) continue;
            foreach (var r in recs)
                if (r.Member == it.member && r.NeedsPhoto)
                {
                    yield return TapKey(Key.Digit1 + i);
                    yield return UseObject(r.gameObject, ok => { });
                    yield break;
                }
        }

        // Photo au sol, atteignable
        PickupItem photo = null; float bestD = 9999f;
        foreach (var p in FindObjectsByType<PickupItem>())
            if (p.Data != null && p.Data.type == ItemType.Photo)
            {
                float d = Near(p.gameObject);
                if (d < bestD) { bestD = d; photo = p; }
            }
        if (photo != null && bestD < 9000f)
        {
            Milestone("Première photo repérée");
            Log($"   photo {photo.Data.displayName} en {photo.transform.position:F1}, chemin {bestD:F0} m");
            yield return PickUp(photo.gameObject, $"Photo {photo.Data.displayName}");
            yield break;
        }

        // Rien de disponible : il faut ouvrir une nouvelle zone
        yield return OpenNextZone(null);
    }

    // Bougie allumée au feu de camp du jardin (plus d'allumettes)
    private IEnumerator LightAtCampfire()
    {
        var fire = Campfire.Instance;
        if (fire == null) { Anomaly("Pas de feu de camp dans le jardin !"); yield break; }
        yield return UseObject(fire.gameObject, ok => { });
        if (Has(ItemType.LitCandle)) Milestone("Bougie allumée au feu de camp");
        else Log("!! La bougie ne s'allume pas au feu de camp");
    }

    private IEnumerator FetchCandle()
    {
        PickupItem best = null; float bd = 9999f;
        foreach (var p in FindObjectsByType<PickupItem>())
            if (p.Data != null && p.Data.type == ItemType.Candle) { float d = Near(p.gameObject); if (d < bd) { bd = d; best = p; } }
        if (best != null && bd < 9000f) { Milestone("Première bougie"); yield return PickUp(best.gameObject, "Bougie"); yield break; }

        // Bougie restante dans une zone fermée ?
        Zone target = null;
        foreach (var r in SpawnManager.Instance.Records)
            if (r.what == "bougie" && r.obj != null && r.inZone != null && !r.inZone.IsOpen) { target = r.inZone; break; }
        if (target == null)
        {
            Anomaly("PLUS AUCUNE BOUGIE sur la map : impossible de finir les rituels");
            outcome = "bloquée : plus de bougie";
            yield break;
        }
        yield return OpenNextZone(target);
    }

    /// <summary>Ouvre la zone demandée (ou, sans cible, la prochaine zone dont la clé / le code est déjà apparu).</summary>
    private IEnumerator OpenNextZone(Zone want)
    {
        Zone z = want ?? PickLockedZone();
        if (z == null)
        {
            Anomaly("Plus aucune zone à ouvrir et rien à faire : partie bloquée ?");
            yield return 5f;
            if (++stallCount > 6) outcome = "bloquée : rien à faire";
            yield break;
        }
        yield return Unlock(z, 0);
    }

    private int stallCount;

    private Zone PickLockedZone()
    {
        Zone best = null; float bd = float.MaxValue;
        foreach (Zone z in ZoneManager.Instance.AllZones)
        {
            if (z.IsOpen) continue;
            // la clé / le code est-il apparu ?
            bool provided = false;
            foreach (var r in SpawnManager.Instance.Records)
                if (r.forZone == z && (r.what == "cle" || r.what == "code" || r.what == "coffre_code")) provided = true;
            if (!provided || !SpawnManager.Instance.Reachable(z)) continue;
            Door d = DoorOf(z);
            float p = d != null ? PathLength(d.transform.position) : 9999f;
            if (p < 0) p = 9999f;
            if (p < bd) { bd = p; best = z; }
        }
        return best;
    }

    private Door DoorOf(Zone z)
    {
        Door best = null; float bd = float.MaxValue;
        foreach (var d in FindObjectsByType<Door>())
            if (d.zone == z && (d.fromZone == null || d.fromZone.IsOpen))
            {
                float p = PathLength(d.transform.position); if (p < 0) p = 5000f;
                if (p < bd) { bd = p; best = d; }
            }
        return best;
    }

    private IEnumerator Unlock(Zone z, int depth)
    {
        if (z.IsOpen || depth > 6) yield break;
        float t = GameTime, d0 = distWalked;
        // Chaîne d'ouverture : zone de départ puis prérequis
        Door door = DoorOf(z);
        if (door == null)
        {
            // porte derrière une zone fermée : on ouvre d'abord celle-là
            foreach (var d in FindObjectsByType<Door>())
                if (d.zone == z && d.fromZone != null && !d.fromZone.IsOpen) { yield return Unlock(d.fromZone, depth + 1); yield break; }
            Anomaly($"Aucune porte pour {z.displayName}");
            yield return 3f;
            yield break;
        }
        if (z.prerequisite != null && !z.prerequisite.IsOpen) { yield return Unlock(z.prerequisite, depth + 1); yield break; }

        if (z.lockType == LockType.Cle)
        {
            if (!ring.Has(z.keyId))
            {
                // clé au sol ?
                KeyPickup key = null;
                foreach (var k in FindObjectsByType<KeyPickup>()) if (k.keyId == z.keyId) key = k;
                if (key != null)
                {
                    // rangée dans un meuble fermé (coffre de voiture) : sa clé d'abord, puis on l'ouvre
                    var box = Openable.All.Find(o => o != null && o.Holds(key.gameObject));
                    if (box != null && !box.IsOpen)
                    {
                        if (!string.IsNullOrEmpty(box.requiredKeyId) && !ring.Has(box.requiredKeyId))
                        {
                            KeyPickup boxKey = null;
                            foreach (var k in FindObjectsByType<KeyPickup>()) if (k.keyId == box.requiredKeyId) boxKey = k;
                            if (boxKey == null) { Anomaly($"Clé de « {box.name} » introuvable"); yield return 3f; yield break; }
                            bool got = false;
                            yield return UseObject(boxKey.gameObject, r => got = r);
                            Log($"Clé « {box.requiredKeyId} » : {(got ? "ramassée" : "ÉCHEC")} en {GameTime - t:F0} s ({distWalked - d0:F0} m)");
                            yield break;
                        }
                        bool opened0 = false;
                        yield return UseObject(box.gameObject, r => opened0 = r);
                        Log($"« {box.name} » : {(box.IsOpen ? "ouvert" : "ÉCHEC")} en {GameTime - t:F0} s ({distWalked - d0:F0} m)");
                        yield return .8f;
                        yield break;
                    }
                    bool ok = false;
                    yield return UseObject(key.gameObject, r => ok = r);
                    Log($"Clé « {z.keyName} » ({z.displayName}) : {(ok ? "ramassée" : "ÉCHEC")} en {GameTime - t:F0} s ({distWalked - d0:F0} m)");
                    Milestone("Première clé");
                    yield break;
                }
                // coffre à code ?
                CodeChest chest = null;
                foreach (var c in FindObjectsByType<CodeChest>()) if (c.keyId == z.keyId) chest = c;
                if (chest != null && !chest.IsOpened)
                {
                    string code = null;
                    foreach (var n in FindObjectsByType<CodeNote>()) if (n.code == chest.code) { yield return ReadNote(n); code = n.code; }
                    if (code == null) { Anomaly($"Code du coffre ({z.keyName}) introuvable"); yield return 3f; yield break; }
                    bool ok = false;
                    yield return UseObject(chest.gameObject, r => ok = r);
                    if (CodePanel.IsOpen) { yield return TypeCode(code); yield return TapKey(Key.Enter); yield return .8f; }
                    Log($"Coffre à code ({z.displayName}) : {(chest.IsOpened ? "ouvert" : "ÉCHEC")} en {GameTime - t:F0} s ({distWalked - d0:F0} m)");
                    yield break;
                }
                Anomaly($"Clé « {z.keyName} » introuvable (pas encore apparue ?)");
                yield return 3f;
                yield break;
            }
            bool opened = false;
            yield return UseObject(door.gameObject, r => opened = r);
            Log($"Porte « {z.displayName} » (clé) : {(z.IsOpen ? "ouverte" : "ÉCHEC")} en {GameTime - t:F0} s ({distWalked - d0:F0} m)");
            if (z.IsOpen) Milestone($"Zone ouverte : {z.displayName}");
            yield break;
        }

        // Code
        string known;
        if (!knownCodes.TryGetValue(z.zoneId, out known))
        {
            CodeNote note = null; float bd = 9999f;
            foreach (var n in FindObjectsByType<CodeNote>())
                if (n.code == z.code) { float d = Near(n.gameObject); if (d < bd) { bd = d; note = n; } }
            if (note == null) { Anomaly($"Papier du code « {z.displayName} » introuvable"); yield return 3f; yield break; }
            yield return ReadNote(note);
            knownCodes[z.zoneId] = note.code;
            Log($"Code « {z.displayName} » trouvé en {GameTime - t:F0} s ({distWalked - d0:F0} m)");
            Milestone("Premier code");
            known = note.code;
        }
        yield return UseObject(door.gameObject, r => { });
        if (CodePanel.IsOpen) { yield return TypeCode(known); yield return TapKey(Key.Enter); yield return 1f; }
        Log($"Porte « {z.displayName} » (code) : {(z.IsOpen ? "ouverte" : "ÉCHEC")} en {GameTime - t:F0} s");
        if (z.IsOpen) Milestone($"Zone ouverte : {z.displayName}");
    }

    private IEnumerator ReadNote(CodeNote n)
    {
        yield return UseObject(n.gameObject, r => { });
    }

    // ------------------------------------------------------------------ Fin : le monstre

    private IEnumerator FinishMonster()
    {
        var md = MonsterDirector.Instance;
        Milestone("Miroir en main");
        float giveUp = Time.time + 240f;
        running = true;
        while (Time.time < giveUp)
        {
            var gm = GameManager.Instance;
            if (gm.IsGameOver) yield break;
            Monster m = md.Current;
            if (gm.IsVictory) break;
            if (m == null || m.IsDead) { yield return .5f; continue; }
            Vector3 mp = m.transform.position;
            Vector3 head = m.HeadPosition;
            float dist = Vector3.Distance(cam.position, head);
            bool los = !Physics.Raycast(cam.position, (head - cam.position).normalized, out var hit, dist, ~0, QueryTriggerInteraction.Ignore)
                       || hit.transform.IsChildOf(m.transform);
            if (dist < 5.5f && los)
            {
                ReleaseAll();
                float t = Time.time;
                while (Time.time - t < 4f && !gm.IsVictory && !gm.IsGameOver)
                {
                    TurnToward(m.HeadPosition, 1000000f, true);
                    InputSystem.QueueStateEvent(Mouse.current, new MouseState().WithButton(MouseButton.Right, true));
                    yield return null;
                }
                InputSystem.QueueStateEvent(Mouse.current, new MouseState());
                if (gm.IsVictory) break;
                yield return .2f;
            }
            else
            {
                bool ok = false;
                yield return WalkShort(mp, 3f, r => ok = r);
            }
        }
        running = false;
        if (GameManager.Instance.IsVictory)
        {
            Milestone("Victoire : le miroir fait tomber le monstre");
            yield return 1.5f;
            Monster m = md.Current;
            if (m != null)
            {
                ripping = true;
                bool ripped = false;
                yield return UseObject(m.gameObject, r => ripped = r);
                ripping = false;
                if (ripped) Milestone("Tête arrachée");
            }
        }
    }

    // marche courte vers une cible mouvante (le monstre)
    private IEnumerator WalkShort(Vector3 target, float seconds, Action<bool> done)
    {
        float end = Time.time + seconds;
        bool ok = false;
        while (Time.time < end)
        {
            yield return Walk(target, 4f, r => ok = r, true);
            break;
        }
        done(ok);
    }

    // ------------------------------------------------------------------ Boucle principale

    private void Start()
    {
        Application.logMessageReceived += OnLog;
        GameInput.TestMode = true;
        GameManager.TestNoSceneLoad = true;
        Application.runInBackground = true;
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        if (Keyboard.current == null) InputSystem.AddDevice<Keyboard>();
        if (Mouse.current == null) InputSystem.AddDevice<Mouse>();
        stack.Push(Main());
    }

    // Moteur de coroutines maison : « yield return 1.5f » attend 1,5 s de jeu, un IEnumerator est exécuté en sous-routine
    private readonly Stack<IEnumerator> stack = new Stack<IEnumerator>();
    private float waitUntil;
    private bool finished;

    // Trace du monstre pendant ses 90 premières secondes (vérifie le début « beaucoup plus faible » des consignes)
    private Monster traceMonstre; private float traceDepuis, traceSuivante, derniereCapture = -99f; private int capturesVues;
    private void TracerMonstre()
    {
        var md = MonsterDirector.Instance;
        if (traceMonstre == null && md != null && md.Current != null) { traceMonstre = md.Current; traceDepuis = Time.time; traceSuivante = 0; }
        if (traceMonstre == null) return;
        // capture (mode invincible : la partie continue) : une ligne par capture distincte (3 s d'écart)
        if (GameManager.TestCaptures > capturesVues)
        {
            capturesVues = GameManager.TestCaptures;
            if (Time.time - derniereCapture > 3f)
                Log($"   [monstre +{Time.time - traceDepuis:F0}s] CAPTURE ({traceMonstre.State}, réveil {traceMonstre.CalmTimer:F0} s, rituels {RitualManager.Instance.BooksBurned})");
            derniereCapture = Time.time;
        }
        if (Time.time - traceDepuis > 180f || Time.time < traceSuivante) return;
        traceSuivante = Time.time + 2f;
        var ag = traceMonstre.GetComponent<NavMeshAgent>();
        float d = Vector3.Distance(traceMonstre.transform.position, player.transform.position);
        Log($"   [monstre +{Time.time - traceDepuis:F0}s] {traceMonstre.State} réveil {traceMonstre.CalmTimer:F0} s, distance {d:F1} m, me voit {traceMonstre.CanSeePlayer}, piloté {traceMonstre.Suspended}, vitesse {(ag != null && ag.enabled ? ag.velocity.magnitude : 0f):F1}, en {traceMonstre.transform.position:F1} vers {(ag != null && ag.enabled && ag.hasPath ? ag.destination.ToString("F1") : "-")}");
    }

    private void Update()
    {
        if (!finished) TracerMonstre();
        if (finished || Time.time < waitUntil) return;
        for (int guard = 0; guard < 1000; guard++)
        {
            if (stack.Count == 0) return;
            IEnumerator top = stack.Peek();
            bool more;
            try { more = top.MoveNext(); }
            catch (Exception e)
            {
                Anomaly("Exception dans le robot : " + e.Message + " | " + e.StackTrace);
                stack.Pop();
                continue;
            }
            if (!more) { stack.Pop(); continue; }
            object y = top.Current;
            if (y is IEnumerator sub) { stack.Push(sub); continue; }
            if (y is float f) waitUntil = Time.time + f;
            return;
        }
    }

    private void OnDestroy()
    {
        GameManager.TestInvincible = false;   // jamais actif hors partie du robot
        Application.logMessageReceived -= OnLog;
        GameInput.TestMode = false;
        GameManager.TestNoSceneLoad = false;
    }

    private IEnumerator Main()
    {
        yield return .5f;
        player = GameObject.Find("Joueur");
        if (player == null) { Debug.LogError("[BOT] Joueur introuvable"); yield break; }
        cc = player.GetComponent<CharacterController>();
        pc = player.GetComponent<PlayerController>();
        inv = player.GetComponent<Inventory>();
        ring = player.GetComponent<KeyRing>();
        interactor = player.GetComponent<PlayerInteractor>();
        lamp = player.GetComponentInChildren<Flashlight>();
        cam = Camera.main.transform;
        t0 = Time.time;
        doorsCache = FindObjectsByType<Door>();
        ConstruireNavJoueur();
        GameManager.TestInvincible = Invincible; GameManager.TestCaptures = 0;
        if (Invincible) Log("Mode invincible : les captures du monstre sont comptées, sans mort");
        yield return 1f;   // le temps que les NavMeshObstacle (portes) redécoupent le nouveau NavMesh
        Time.timeScale = TimeScale;
        Log($"Départ en {player.transform.position:F1}. Inventaire : {Describe()}");

        // Mode trajet isolé (diagnostic) : téléporte, marche de A à B en notant chaque demi-seconde, puis s'arrête
        if (TestWalk != null && TestWalk.Length == 2)
        {
            foreach (var z in FindObjectsByType<Zone>()) if (!z.IsOpen) { if (ZoneManager.Instance != null) ZoneManager.Instance.Open(z); else z.SetOpen(true); }
            cc.enabled = false; player.transform.position = TestWalk[0]; cc.enabled = true;
            yield return .3f;
            trace = true;
            bool ok = false;
            yield return Walk(TestWalk[1], .4f, r => ok = r);
            trace = false;
            Log($"TRAJET {(ok ? "OK" : "ÉCHEC")} : arrivé en {player.transform.position:F2}");
            outcome = "trajet isolé";
            TestWalk = null;
            Finish();
            yield break;
        }

        var gm = GameManager.Instance;
        var md = MonsterDirector.Instance;
        float lastStatus = 0;
        Monster seen = null;
        float chaseStart = -1;
        while (!gm.IsVictory && !gm.IsGameOver && GameTime < TimeLimit && !outcome.StartsWith("bloquée"))
        {
            if (anomalies > 60) { outcome = "bloquée : trop d'anomalies"; break; }
            // suivi du monstre
            if (md != null && md.Current != null && seen == null) { seen = md.Current; Log($"Le monstre apparaît en {seen.transform.position:F1} (distance {Vector3.Distance(seen.transform.position, player.transform.position):F0} m)"); }
            if (seen != null && !seen.IsDead)
            {
                bool chasing = seen.State == MonsterState.Chase;
                if (chasing && chaseStart < 0) { chaseStart = GameTime; Log($"Le monstre me poursuit (distance {Vector3.Distance(seen.transform.position, player.transform.position):F0} m)"); }
                if (!chasing && chaseStart >= 0) { Log($"Fin de poursuite après {GameTime - chaseStart:F0} s"); chaseStart = -1; }
            }
            if (GameTime - lastStatus > 60f)
            {
                lastStatus = GameTime;
                Log($"(état : rituels {RitualManager.Instance.BooksBurned}/6, miroir {RitualManager.Instance.ShardsPlaced}/6, inventaire {Describe()}, position {player.transform.position:F0})");
            }
            yield return Step();
            yield return null;
        }
        ReleaseAll();
        Time.timeScale = 1f;
        if (gm.IsVictory) outcome = "VICTOIRE";
        else if (gm.IsGameOver) outcome = $"MORT ({gm.DeathPhase})";
        else if (outcome == "inachevée") outcome = "temps écoulé";
        if (Invincible) Log($"Captures par le monstre (ignorées) : {GameManager.TestCaptures}");
        GameManager.TestInvincible = false;
        Log($"FIN : {outcome}");
        Finish();
    }

    private string Describe()
    {
        var s = new List<string>();
        for (int i = 0; i < inv.SlotCount; i++) s.Add(inv.GetItem(i) != null ? inv.GetItem(i).displayName : "vide");
        return string.Join(" / ", s);
    }

    private void Finish()
    {
        finished = true;
        var sb = new StringBuilder();
        sb.AppendLine($"PARTIE DU ROBOT — {DateTime.Now:yyyy-MM-dd HH:mm}");
        sb.AppendLine($"Résultat : {outcome}   Durée : {(int)(GameTime / 60)} min {(int)(GameTime % 60)} s   Distance : {distWalked:F0} m   Anomalies : {anomalies}   Erreurs console : {consoleErrors.Count}");
        sb.AppendLine();
        sb.Append(log);
        if (consoleErrors.Count > 0) { sb.AppendLine("\n--- Erreurs console ---"); foreach (var e in consoleErrors) sb.AppendLine(e); }
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(ReportPath));
            File.WriteAllText(ReportPath, sb.ToString());
        }
        catch (Exception e) { Debug.LogWarning("[BOT] Rapport non écrit : " + e.Message); }
        Debug.Log($"[BOT] Fini : {outcome} → {ReportPath}");
        Finished?.Invoke(ReportPath);
    }
}
