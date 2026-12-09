using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// De temps en temps, pendant la patrouille, le monstre apparaît hors de la vue du joueur
/// et passe devant lui à toute vitesse, SANS le voir, puis disparaît plus loin.
/// </summary>
[RequireComponent(typeof(Monster))]
[RequireComponent(typeof(NavMeshAgent))]
public class MonsterDash : MonoBehaviour
{
    [Header("Fréquence")]
    [SerializeField] private float firstDelay = 20f;
    [SerializeField] private Vector2 delayRange = new Vector2(40f, 80f);

    [Header("Passage")]
    [SerializeField] private float dashSpeed = 13f;
    [Tooltip("Vitesse de lecture de l'animation de course pendant le passage")]
    [SerializeField] private float animationSpeed = 2.2f;
    [Tooltip("Distance de départ et d'arrivée par rapport au joueur")]
    [SerializeField] private Vector2 distanceRange = new Vector2(9f, 18f);
    [Tooltip("Le trajet doit passer au moins aussi près du joueur")]
    [SerializeField] private float maxPassDistance = 4f;
    [Tooltip("Mais jamais plus près que ça")]
    [SerializeField] private float minPassDistance = 1.6f;
    [SerializeField] private float maxDuration = 6f;

    [Header("Son")]
    [SerializeField] private float growlVolume = 0.9f;

    private Monster monster;
    private NavMeshAgent agent;
    private Animator animator;
    private MonsterSurfaceCrawler crawler;
    private float timer;
    private float dashTime;
    private bool dashing;
    private bool growled;
    private float savedAcceleration;
    private float savedAngularSpeed;
    private NavMeshPath path;


    private void Awake()
    {
        monster = GetComponent<Monster>();
        agent = GetComponent<NavMeshAgent>();
        animator = GetComponentInChildren<Animator>();
        crawler = GetComponent<MonsterSurfaceCrawler>();
        path = new NavMeshPath();
        timer = firstDelay;
    }

    private void Update()
    {
        if (Net.IsClient) return;   // coop : l'IA du monstre ne tourne que chez l'hôte
        using var relay = Net.RelaySounds();
        if (monster.IsDead || (GameManager.Instance != null && GameManager.Instance.IsGameOver))
        {
            if (dashing) EndDash(false);
            return;
        }

        if (dashing)
        {
            UpdateDash();
            return;
        }

        if (monster.Suspended || monster.IsHuntingHidden || monster.State != MonsterState.Patrol) return;
        if (crawler != null && crawler.IsBusy) return;

        timer -= Time.deltaTime;
        if (timer > 0f) return;

        if (!TryStartDash()) timer = 5f; // réessaie un peu plus tard
    }

    /// <summary>Lance un passage tout de suite (pour tester).</summary>
    [ContextMenu("Passage éclair maintenant")]
    public void DashNow()
    {
        if (!dashing && !monster.Suspended) TryStartDash();
    }

    private bool TryStartDash()
    {
        Transform player = monster.Player;
        if (player == null || !agent.enabled || !agent.isOnNavMesh) return false;
        if (!monster.TargetsLocal) return false;   // coop : hors de vue n'est vérifié que pour la caméra de ce PC
        Camera cam = Camera.main;

        for (int i = 0; i < 25; i++)
        {
            Vector2 d = Random.insideUnitCircle.normalized;
            Vector3 dir = new Vector3(d.x, 0f, d.y);
            // Décalage latéral : il passe "devant" le joueur, pas à travers lui.
            Vector3 side = Vector3.Cross(Vector3.up, dir) * Random.Range(-2.5f, 2.5f);

            Vector3 startGuess = player.position + dir * Random.Range(distanceRange.x, distanceRange.y) + side;
            Vector3 endGuess = player.position - dir * Random.Range(distanceRange.x, distanceRange.y) + side;
            if (!NavMesh.SamplePosition(startGuess, out NavMeshHit start, 2f, NavMesh.AllAreas)) continue;
            if (!NavMesh.SamplePosition(endGuess, out NavMeshHit end, 2f, NavMesh.AllAreas)) continue;

            // Il apparaît là où le joueur ne regarde pas (ou derrière un mur).
            if (cam != null && IsVisibleFrom(cam, start.position + Vector3.up * 1f)) continue;
            if (cam != null && IsVisibleFrom(cam, end.position + Vector3.up * 1f)) continue;

            if (!NavMesh.CalculatePath(start.position, end.position, NavMesh.AllAreas, path)) continue;
            if (path.status != NavMeshPathStatus.PathComplete) continue;

            float closest = ClosestDistance(path.corners, player.position);
            if (closest > maxPassDistance || closest < minPassDistance) continue;

            BeginDash(start.position, end.position);
            return true;
        }
        return false;
    }

    private void BeginDash(Vector3 start, Vector3 end)
    {
        dashing = true;
        growled = false;
        dashTime = 0f;
        monster.Suspended = true;

        savedAcceleration = agent.acceleration;
        savedAngularSpeed = agent.angularSpeed;
        agent.Warp(start);
        agent.isStopped = false;
        agent.acceleration = 60f;
        agent.angularSpeed = 1080f;
        agent.speed = dashSpeed;
        agent.SetDestination(end);
        transform.rotation = Quaternion.LookRotation(Flat(end - start));
        if (animator != null) animator.speed = animationSpeed;
    }

    private void UpdateDash()
    {
        dashTime += Time.deltaTime;
        agent.speed = dashSpeed;

        Transform player = monster.Player;
        if (!growled && player != null && Vector3.Distance(transform.position, player.position) < 6f)
        {
            growled = true;
            SoundManager.Play(Sfx.MonsterGrowl, monster.HeadPosition, growlVolume, 30f);
        }

        bool arrived = !agent.pathPending && agent.remainingDistance <= 0.6f;
        if (arrived || dashTime > maxDuration) EndDash(true);
    }

    private void EndDash(bool resume)
    {
        dashing = false;
        if (animator != null) animator.speed = 1f;
        if (agent.enabled)
        {
            agent.acceleration = savedAcceleration;
            agent.angularSpeed = savedAngularSpeed;
        }
        monster.Suspended = false;
        timer = Random.Range(delayRange.x, delayRange.y);
        if (resume && agent.enabled && agent.isOnNavMesh) monster.ResumePatrol();
    }

    private static bool IsVisibleFrom(Camera cam, Vector3 point)
    {
        Vector3 v = cam.WorldToViewportPoint(point);
        if (v.z <= 0f || v.x < -0.1f || v.x > 1.1f || v.y < -0.1f || v.y > 1.1f) return false;
        // Dans le champ : visible sauf si un mur est entre les deux.
        return !Physics.Linecast(cam.transform.position, point, ~0, QueryTriggerInteraction.Ignore);
    }

    private static float ClosestDistance(Vector3[] corners, Vector3 p)
    {
        float best = float.MaxValue;
        for (int i = 0; i < corners.Length - 1; i++)
        {
            Vector3 a = corners[i], b = corners[i + 1], q = p;
            a.y = b.y = q.y = 0f;
            Vector3 ab = b - a;
            float t = ab.sqrMagnitude > 1e-4f ? Mathf.Clamp01(Vector3.Dot(q - a, ab) / ab.sqrMagnitude) : 0f;
            best = Mathf.Min(best, Vector3.Distance(q, a + ab * t));
        }
        return best;
    }

    private static Vector3 Flat(Vector3 v)
    {
        v.y = 0f;
        return v.sqrMagnitude < 1e-6f ? Vector3.forward : v;
    }
}
