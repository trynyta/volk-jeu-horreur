using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Le monstre grimpe au mur, traverse la pièce au plafond, puis redescend par un autre mur.
/// S'il voit le joueur pendant ce temps, il se jette sur lui et passe en poursuite.
///
/// Utilise les clips Walk/Run/Chase _Floor/_Wall/_Ceiling faits dans Blender.
/// L'orientation sur la surface est déjà dans ces clips : au démarrage, ce script mesure
/// dans chaque clip où se trouve la surface (mains et pieds) par rapport au bassin,
/// puis tourne et place le modèle pour que les mains et les pieds touchent le vrai mur / plafond.
/// </summary>
[RequireComponent(typeof(Monster))]
[RequireComponent(typeof(NavMeshAgent))]
public class MonsterSurfaceCrawler : MonoBehaviour
{
    private enum Surface { Floor = 0, Wall = 1, Ceiling = 2 }
    private enum Phase { Waiting, Approach, Crawl, Land }

    [Header("Fréquence (pendant la patrouille)")]
    [SerializeField] private float firstDelay = 12f;
    [SerializeField] private Vector2 delayRange = new Vector2(25f, 55f);

    [Header("Vitesses")]
    [SerializeField] private float walkCrawlSpeed = 1.2f;
    [SerializeField] private float runCrawlSpeed = 3.5f;
    [Tooltip("Chance qu'il traverse en courant plutôt qu'en marchant")]
    [SerializeField, Range(0f, 1f)] private float runChance = 0.4f;
    [Tooltip("Douceur des changements de surface (plus grand = plus sec)")]
    [SerializeField] private float poseSharpness = 7f;

    [Header("Recherche des murs et du plafond")]
    [SerializeField] private float wallSearchDistance = 7f;
    [SerializeField] private Vector2 ceilingHeightRange = new Vector2(2.4f, 6f);
    [SerializeField] private Vector2 ceilingRunRange = new Vector2(4f, 16f);
    [SerializeField] private LayerMask geometryMask = ~0;

    [Header("Bond sur le joueur")]
    [SerializeField] private float leapDuration = 0.45f;
    [SerializeField] private float leapArc = 0.5f;
    [SerializeField] private float dismountDuration = 0.6f;

    [Header("Noms des os et des clips")]
    [SerializeField] private string hipsBone = "Hips";
    [SerializeField] private string headBone = "Head";
    [SerializeField] private string[] contactBones = { "Foot.L", "Foot.R", "Hand.L", "Hand.R" };
    [SerializeField] private string[] referenceClips = { "Walk_Floor", "Walk_Wall", "Walk_Ceiling" };
    [SerializeField] private string[] runClips = { "Run_Floor", "Run_Wall", "Run_Ceiling" };

    [Header("Debug")]
    [SerializeField] private bool debugLog;

    private struct Frame
    {
        public bool valid;
        public Vector3 hipsLocal;       // bassin, dans le repère du modèle
        public float distance;          // distance bassin -> surface
        public Quaternion inverseLocal; // repère (avant, vers la surface) du clip, inversé
    }

    private struct Segment
    {
        public Surface surface;
        public Vector3 normal; // normale de la surface, vers la pièce
        public Vector3 from, to; // points de contact sur la surface
    }

    private Monster monster;
    private NavMeshAgent agent;
    private Animator animator;
    private Transform model;
    private Transform hips;
    private readonly Frame[] frames = new Frame[6]; // 0-2 marche, 3-5 course
    private bool ready;

    private Phase phase = Phase.Waiting;
    private float timer;
    private readonly List<Segment> route = new List<Segment>();
    private int segmentIndex;
    private float segmentProgress;
    private bool running;
    private float floorY;
    private Vector3 mountPoint;
    private Vector3 exitPoint;
    private Vector3 exitDirection;
    private float approachTime;

    private Vector3 poseHips;
    private Quaternion poseRotation;
    private Vector3 landFromHips, landToHips, landPoint, landFacing;
    private Quaternion landFromRotation, landToRotation;
    private float landTime, landDuration, landArc;
    private bool landChase;

    private static readonly int SpeedId = Animator.StringToHash("Speed");
    private static readonly int SurfaceId = Animator.StringToHash("Surface");
    private static readonly int SurfaceSpeedId = Animator.StringToHash("SurfaceSpeed");
    private static readonly int ChasingId = Animator.StringToHash("Chasing");

    /// <summary>Vrai dès qu'il va vers un mur, grimpe, rampe ou saute.</summary>
    public bool IsBusy => phase != Phase.Waiting;

    private void Awake()
    {
        monster = GetComponent<Monster>();
        agent = GetComponent<NavMeshAgent>();
        animator = GetComponentInChildren<Animator>();
        timer = firstDelay;
        if (animator == null) { enabled = false; return; }

        model = animator.transform;
        hips = FindBone(hipsBone);
        ready = hips != null && MeasureClips();
        if (!ready) Debug.LogWarning("MonsterSurfaceCrawler : clips ou os introuvables, le monstre ne grimpera pas.", this);
    }

    private void Update()
    {
        if (!ready) return;
        if (Net.IsClient) return;   // coop : l'IA du monstre ne tourne que chez l'hôte
        using var relay = Net.RelaySounds();

        if (monster.IsDead || (GameManager.Instance != null && GameManager.Instance.IsGameOver))
        {
            phase = Phase.Waiting;
            return;
        }

        switch (phase)
        {
            case Phase.Waiting: UpdateWaiting(); break;
            case Phase.Approach: UpdateApproach(); break;
            case Phase.Crawl: UpdateCrawl(); break;
            case Phase.Land: UpdateLand(); break;
        }
    }

    /// <summary>Lance une escalade tout de suite (pour tester).</summary>
    [ContextMenu("Grimper maintenant")]
    public void ClimbNow()
    {
        if (!ready || phase != Phase.Waiting || monster.Suspended) return;
        if (PlanRoute()) StartApproach();
        else Log("aucun mur utilisable autour de " + transform.position);
    }

    // ---------- Mesure des clips ----------

    private bool MeasureClips()
    {
        RuntimeAnimatorController controller = animator.runtimeAnimatorController;
        if (controller == null) return false;
        Transform head = FindBone(headBone);
        var contacts = new List<Transform>();
        foreach (string n in contactBones)
        {
            Transform b = FindBone(n);
            if (b != null) contacts.Add(b);
        }
        if (head == null || contacts.Count == 0) return false;

        Vector3 savedPos = model.localPosition;
        Quaternion savedRot = model.localRotation;
        model.localPosition = Vector3.zero;
        model.localRotation = Quaternion.identity;

        for (int s = 0; s < 6; s++)
        {
            AnimationClip clip = FindClip(controller, s < 3 ? referenceClips[s] : runClips[s - 3]);
            if (clip == null)
            {
                if (s < 3) return false;
                frames[s] = frames[s - 3]; // pas de clip de course : on garde la mesure de la marche
                continue;
            }

            Vector3 h = Vector3.zero, hd = Vector3.zero, c = Vector3.zero;
            const int samples = 8;
            for (int i = 0; i < samples; i++)
            {
                clip.SampleAnimation(model.gameObject, clip.length * i / samples);
                h += model.InverseTransformPoint(hips.position);
                hd += model.InverseTransformPoint(head.position);
                Vector3 avg = Vector3.zero;
                foreach (Transform b in contacts) avg += model.InverseTransformPoint(b.position);
                c += avg / contacts.Count;
            }
            h /= samples; hd /= samples; c /= samples;

            // La surface est sur l'axe principal entre le bassin et les mains / pieds.
            Vector3 toSurface = DominantAxis(c - h);
            Vector3 forward = Vector3.ProjectOnPlane(hd - h, toSurface);
            if (forward.sqrMagnitude < 1e-4f) forward = Vector3.ProjectOnPlane(Vector3.forward, toSurface);

            frames[s] = new Frame
            {
                valid = true,
                hipsLocal = h,
                distance = Mathf.Abs(Vector3.Dot(c - h, toSurface)),
                inverseLocal = Quaternion.Inverse(Quaternion.LookRotation(forward.normalized, toSurface)),
            };
        }

        model.localPosition = savedPos;
        model.localRotation = savedRot;
        animator.Rebind();
        if (debugLog)
            for (int s = 0; s < 6; s++)
                Debug.Log($"[Crawler] clip {(s < 3 ? referenceClips[s] : runClips[s - 3])} : bassin {frames[s].hipsLocal}, distance surface {frames[s].distance:F2}, rot {Quaternion.Inverse(frames[s].inverseLocal).eulerAngles}");
        return true;
    }

    private static Vector3 DominantAxis(Vector3 v)
    {
        Vector3 a = new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));
        if (a.x >= a.y && a.x >= a.z) return new Vector3(Mathf.Sign(v.x), 0f, 0f);
        if (a.y >= a.z) return new Vector3(0f, Mathf.Sign(v.y), 0f);
        return new Vector3(0f, 0f, Mathf.Sign(v.z));
    }

    private static AnimationClip FindClip(RuntimeAnimatorController controller, string clipName)
    {
        foreach (AnimationClip c in controller.animationClips)
            if (c != null && c.name == clipName) return c;
        return null;
    }

    private Transform FindBone(string boneName)
    {
        foreach (Transform t in model.GetComponentsInChildren<Transform>(true))
            if (t.name == boneName) return t;
        return null;
    }

    // ---------- Attente ----------

    private void UpdateWaiting()
    {
        if (monster.Suspended || monster.IsHuntingHidden || monster.State != MonsterState.Patrol) return;
        timer -= Time.deltaTime;
        if (timer > 0f) return;

        if (PlanRoute()) StartApproach();
        else timer = 4f; // pas de mur utilisable ici : réessaie plus tard
    }

    // ---------- Préparation du trajet ----------

    private bool PlanRoute()
    {
        if (!agent.enabled || !agent.isOnNavMesh) return false;
        route.Clear();

        Vector3 pos = transform.position;
        floorY = pos.y;

        // 1. Le mur le plus proche, qui monte jusqu'au plafond.
        RaycastHit wall1 = default;
        float ceilingY = 0f;
        bool found = false;
        float bestDistance = wallSearchDistance;
        float angle0 = Random.Range(0f, 360f);
        for (int i = 0; i < 12; i++)
        {
            Vector3 dir = Quaternion.Euler(0f, angle0 + i * 30f, 0f) * Vector3.forward;
            if (!Physics.Raycast(pos + Vector3.up * 1.2f, dir, out RaycastHit hit, bestDistance, geometryMask, QueryTriggerInteraction.Ignore)) continue;
            if (!IsWall(hit)) continue;
            Vector3 n = FlatNormal(hit.normal);
            if (!WallSpansFloorToCeiling(hit.point, n, out float cy)) continue;
            if (!NavMesh.SamplePosition(FloorAt(hit.point + n * 1f), out NavMeshHit _, 1.2f, NavMesh.AllAreas)) continue;
            wall1 = hit; ceilingY = cy; bestDistance = hit.distance; found = true;
        }
        if (!found) return false;

        Vector3 n1 = FlatNormal(wall1.normal);
        NavMesh.SamplePosition(FloorAt(wall1.point + n1 * 1f), out NavMeshHit mountHit, 1.2f, NavMesh.AllAreas);
        mountPoint = mountHit.position;

        // 2. Une direction au plafond qui mène à un autre mur.
        Frame ceiling = frames[(int)Surface.Ceiling];
        Vector3 ceilingStart = new Vector3(wall1.point.x, ceilingY, wall1.point.z) + n1 * 0.9f;
        float rayHeight = ceilingY - Mathf.Clamp(ceiling.distance, 0.3f, 1.2f);
        float bestScore = -1f;
        RaycastHit wall2 = default;
        Vector3 runDir = Vector3.zero;
        for (int i = 0; i < 16; i++)
        {
            Vector3 dir = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward;
            if (Vector3.Dot(dir, n1) < 0.3f) continue; // vers l'intérieur de la pièce
            Vector3 origin = new Vector3(ceilingStart.x, rayHeight, ceilingStart.z);
            if (!Physics.Raycast(origin, dir, out RaycastHit hit, ceilingRunRange.y + 1.5f, geometryMask, QueryTriggerInteraction.Ignore)) continue;
            if (!IsWall(hit) || hit.distance < ceilingRunRange.x + 1f) continue;
            Vector3 n2 = FlatNormal(hit.normal);
            if (!WallSpansFloorToCeiling(hit.point, n2, out float cy2) || Mathf.Abs(cy2 - ceilingY) > 0.3f) continue;
            if (!CeilingContinuous(origin, dir, hit.distance - 1f, ceilingY)) continue;
            if (!NavMesh.SamplePosition(FloorAt(hit.point + n2 * 1f), out NavMeshHit _, 1.2f, NavMesh.AllAreas)) continue;

            float score = hit.distance + Random.Range(0f, 4f);
            if (score > bestScore) { bestScore = score; wall2 = hit; runDir = dir; }
        }
        if (bestScore < 0f) return false;

        Vector3 nw2 = FlatNormal(wall2.normal);
        NavMesh.SamplePosition(FloorAt(wall2.point + nw2 * 1f), out NavMeshHit exitHit, 1.2f, NavMesh.AllAreas);
        exitPoint = exitHit.position;
        exitDirection = nw2;

        float wallTop = ceilingY - 0.6f;
        float wallBottom = floorY + 0.6f;
        Vector3 w1 = wall1.point, w2 = wall2.point;

        route.Add(new Segment { surface = Surface.Wall, normal = n1,
            from = new Vector3(w1.x, wallBottom, w1.z), to = new Vector3(w1.x, wallTop, w1.z) });
        route.Add(new Segment { surface = Surface.Ceiling, normal = Vector3.down,
            from = ceilingStart, to = new Vector3(w2.x, ceilingY, w2.z) + nw2 * 0.9f });
        route.Add(new Segment { surface = Surface.Wall, normal = nw2,
            from = new Vector3(w2.x, wallTop, w2.z), to = new Vector3(w2.x, wallBottom, w2.z) });

        running = Random.value < runChance;
        Log($"trajet : mur {w1} -> plafond {ceilingY:F2} -> mur {w2}, sortie {exitPoint}, course={running}");
        return true;
    }

    private bool IsWall(RaycastHit hit)
    {
        if (Mathf.Abs(hit.normal.y) > 0.2f) return false;
        if (hit.transform.IsChildOf(transform)) return false;
        Transform player = monster.Player;
        return player == null || !hit.transform.IsChildOf(player);
    }

    /// <summary>Le mur est plat du sol au plafond (pas un meuble, pas une porte).</summary>
    private bool WallSpansFloorToCeiling(Vector3 point, Vector3 normal, out float ceilingY)
    {
        ceilingY = 0f;
        Vector3 inside = FloorAt(point + normal * 0.6f);
        if (!Physics.Raycast(inside + Vector3.up * 1f, Vector3.up, out RaycastHit top, ceilingHeightRange.y, geometryMask, QueryTriggerInteraction.Ignore))
            return false;
        if (top.normal.y > -0.5f) return false;
        ceilingY = top.point.y;
        float height = ceilingY - floorY;
        if (height < ceilingHeightRange.x || height > ceilingHeightRange.y) return false;

        for (int i = 0; i < 4; i++)
        {
            float y = Mathf.Lerp(floorY + 0.3f, ceilingY - 0.3f, i / 3f);
            Vector3 origin = new Vector3(inside.x, y, inside.z);
            if (!Physics.Raycast(origin, -normal, out RaycastHit h, 1.2f, geometryMask, QueryTriggerInteraction.Ignore)) return false;
            if (Mathf.Abs(h.distance - 0.6f) > 0.25f || !IsWall(h)) return false;
        }
        return true;
    }

    private bool CeilingContinuous(Vector3 origin, Vector3 dir, float length, float ceilingY)
    {
        for (float d = 0f; d <= length; d += 1f)
        {
            Vector3 p = origin + dir * d;
            if (!Physics.Raycast(p, Vector3.up, out RaycastHit hit, ceilingY - p.y + 0.4f, geometryMask, QueryTriggerInteraction.Ignore)) return false;
            if (Mathf.Abs(hit.point.y - ceilingY) > 0.25f) return false;
        }
        return true;
    }

    private Vector3 FloorAt(Vector3 p) => new Vector3(p.x, floorY, p.z);

    private static Vector3 FlatNormal(Vector3 n)
    {
        n.y = 0f;
        return n.normalized;
    }

    // ---------- Approche du mur ----------

    private void StartApproach()
    {
        phase = Phase.Approach;
        approachTime = 0f;
        agent.isStopped = false;
        monster.HoldPatrol = true;
        agent.SetDestination(mountPoint);
    }

    private void UpdateApproach()
    {
        approachTime += Time.deltaTime;

        // Il s'est fait distraire (bruit, joueur vu) : on abandonne.
        bool badPath = !agent.pathPending && agent.pathStatus != NavMeshPathStatus.PathComplete;
        if (monster.State != MonsterState.Patrol || monster.Suspended || monster.IsHuntingHidden || approachTime > 15f || badPath)
        {
            Log($"approche annulée (état {monster.State}, {approachTime:F1} s, chemin {agent.pathStatus})");
            monster.HoldPatrol = false;
            phase = Phase.Waiting;
            timer = Random.Range(delayRange.x, delayRange.y) * 0.5f;
            if (monster.State == MonsterState.Patrol && !monster.Suspended && !monster.IsHuntingHidden) monster.ResumePatrol();
            return;
        }

        if (agent.pathPending || agent.remainingDistance > 0.4f) return;
        Mount();
    }

    private void Mount()
    {
        monster.HoldPatrol = false;
        monster.Suspended = true;
        agent.enabled = false;
        poseHips = hips.position;
        poseRotation = model.rotation;
        segmentIndex = 0;
        segmentProgress = 0f;
        phase = Phase.Crawl;
        SoundManager.Play(Sfx.MonsterGrowl, monster.HeadPosition, 0.5f, 20f);
        Log("accroché au mur");
    }

    private void Log(string message)
    {
        if (debugLog) Debug.Log("[Crawler] " + message, this);
    }

    // ---------- Sur le mur / au plafond ----------

    private void UpdateCrawl()
    {
        float dt = Time.deltaTime;
        Segment seg = route[segmentIndex];
        float length = Mathf.Max(0.01f, Vector3.Distance(seg.from, seg.to));
        float speed = running ? runCrawlSpeed : walkCrawlSpeed;
        segmentProgress += speed * dt / length;
        float t = Mathf.Clamp01(segmentProgress);

        Vector3 contact = Vector3.Lerp(seg.from, seg.to, t);
        TargetPose(seg.surface, seg.normal, seg.to - seg.from, contact, out Vector3 targetHips, out Quaternion targetRot);

        float k = 1f - Mathf.Exp(-poseSharpness * dt);
        poseHips = Vector3.Lerp(poseHips, targetHips, k);
        poseRotation = Quaternion.Slerp(poseRotation, targetRot, k);
        ApplyPose(poseHips, poseRotation);

        Vector3 flatDir = seg.to - seg.from;
        flatDir.y = 0f;
        if (flatDir.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(flatDir);

        SetAnimator(seg.surface, false);

        // Il te voit et décide de te poursuivre : il se jette sur toi.
        if (monster.WantsToChaseNow())
        {
            StartLeapAtPlayer();
            return;
        }

        if (t >= 1f)
        {
            Log($"fin segment {segmentIndex} ({seg.surface}) bassin {poseHips} pied {FootDistance(seg):F2} m de la surface");
            segmentIndex++;
            segmentProgress = 0f;
            if (segmentIndex >= route.Count)
                StartLand(exitPoint, exitDirection, dismountDuration, 0.1f, false);
        }
    }

    // ---------- Retour au sol ----------

    private void StartLeapAtPlayer()
    {
        Transform player = monster.Player;
        Vector3 away = transform.position - player.position;
        away.y = 0f;
        if (away.sqrMagnitude < 0.01f) away = -player.forward;
        Vector3 guess = player.position + away.normalized * 2.2f;
        Vector3 point = NavMesh.SamplePosition(guess, out NavMeshHit hit, 2.5f, NavMesh.AllAreas) ? hit.position
                      : NavMesh.SamplePosition(player.position, out hit, 3f, NavMesh.AllAreas) ? hit.position
                      : exitPoint;
        SoundManager.Play(Sfx.MonsterGrowl, monster.HeadPosition, 1f, 35f);
        Log("il te voit : bond sur le joueur");
        StartLand(point, player.position - point, leapDuration, leapArc, true);
    }

    private void StartLand(Vector3 point, Vector3 facing, float duration, float arc, bool chase)
    {
        facing.y = 0f;
        if (facing.sqrMagnitude < 0.01f) facing = transform.forward;
        landPoint = point;
        landFacing = facing.normalized;
        landFromHips = poseHips;
        landFromRotation = poseRotation;
        TargetPose(Surface.Floor, Vector3.up, landFacing, point, out landToHips, out landToRotation);
        landTime = 0f;
        landDuration = duration;
        landArc = arc;
        landChase = chase;
        phase = Phase.Land;
        SetAnimator(Surface.Floor, chase);
    }

    private void UpdateLand()
    {
        landTime += Time.deltaTime;
        float t = Mathf.Clamp01(landTime / landDuration);
        float e = t * t * (3f - 2f * t);
        poseHips = Vector3.Lerp(landFromHips, landToHips, e) + Vector3.up * landArc * Mathf.Sin(t * Mathf.PI);
        poseRotation = Quaternion.Slerp(landFromRotation, landToRotation, e);
        ApplyPose(poseHips, poseRotation);
        SetAnimator(Surface.Floor, landChase);

        if (t < 1f) return;

        // De nouveau au sol : le NavMeshAgent reprend la main.
        model.localPosition = Vector3.zero;
        model.localRotation = Quaternion.identity;
        transform.SetPositionAndRotation(landPoint, Quaternion.LookRotation(landFacing));
        agent.enabled = true;
        agent.Warp(landPoint);
        monster.Suspended = false;
        phase = Phase.Waiting;
        timer = Random.Range(delayRange.x, delayRange.y);
        Log("de retour au sol en " + landPoint);

        if (landChase) monster.ForceChase();
        else monster.ResumePatrol();
    }

    // ---------- Outils ----------

    /// <summary>Pose cible : mains et pieds sur la surface, tête dans le sens du déplacement.</summary>
    private void TargetPose(Surface surface, Vector3 normal, Vector3 travel, Vector3 contact,
                            out Vector3 targetHips, out Quaternion targetRotation)
    {
        Frame f = FrameFor(surface);
        Vector3 forward = Vector3.ProjectOnPlane(travel, normal);
        if (forward.sqrMagnitude < 1e-4f) forward = Vector3.ProjectOnPlane(transform.forward, normal);
        if (forward.sqrMagnitude < 1e-4f) forward = Vector3.ProjectOnPlane(Vector3.forward, normal);

        targetRotation = Quaternion.LookRotation(forward.normalized, -normal) * f.inverseLocal;
        targetHips = contact + normal * f.distance;
    }

    private Frame FrameFor(Surface surface) => frames[(int)surface + (running ? 3 : 0)];

    private void ApplyPose(Vector3 hipsWorld, Quaternion rotation)
    {
        // Le bassin bouge un peu d'un clip à l'autre : on prend celui de la surface en cours.
        Frame f = FrameFor(phase == Phase.Crawl ? route[segmentIndex].surface : Surface.Floor);

        // La racine (son, distance au joueur) suit le monstre au sol.
        transform.position = new Vector3(hipsWorld.x, floorY, hipsWorld.z);
        model.SetPositionAndRotation(hipsWorld - rotation * f.hipsLocal, rotation);
    }

    /// <summary>Distance moyenne mains / pieds -> surface (debug : doit être proche de 0).</summary>
    private float FootDistance(Segment seg)
    {
        float sum = 0f;
        int n = 0;
        foreach (string b in contactBones)
        {
            Transform t = FindBone(b);
            if (t == null) continue;
            sum += Mathf.Abs(Vector3.Dot(t.position - seg.to, seg.normal));
            n++;
        }
        return n > 0 ? sum / n : -1f;
    }

    private void SetAnimator(Surface surface, bool chasing)
    {
        float dt = Time.deltaTime;
        animator.SetInteger(SurfaceId, (int)surface);
        animator.SetBool(ChasingId, chasing);
        animator.SetFloat(SpeedId, running ? runCrawlSpeed : (surface == Surface.Floor ? walkCrawlSpeed : 0f), 0.15f, dt);
        animator.SetFloat(SurfaceSpeedId, 1f);
    }
}
