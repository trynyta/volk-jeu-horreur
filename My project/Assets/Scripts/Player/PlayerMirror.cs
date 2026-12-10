using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Fin du rituel du miroir (consignes sections 7 et 9) : le joueur tient le miroir complet.
/// Clic droit maintenu = miroir levé. Si le VRAI monstre est à portée, en ligne de vue et face au miroir
/// pendant 'showTime' secondes, il voit son reflet : il se fige, puis tombe → victoire.
/// Les clones n'ont pas de reflet : le miroir n'a aucun effet sur eux.
/// Ajouté au joueur par RitualManager quand il prend le miroir.
/// </summary>
public class PlayerMirror : MonoBehaviour
{
    [Tooltip("Distance max pour que le monstre voie son reflet (m)")]
    [SerializeField] private float range = 10f;
    [Tooltip("Angle max entre le regard du joueur et le monstre (degrés)")]
    [SerializeField] private float aimAngle = 25f;
    [Tooltip("Temps à tenir le miroir face au monstre (s)")]
    [SerializeField] private float showTime = 1.5f;

    private Transform cam;
    private Transform mirrorVisual;
    private float progress;
    private bool hintShown;
    private PlayerController owner;
    private PlayerHiding hiding;

    /// <summary>Miroir levé (clic droit du joueur de ce PC, ou reçu du réseau pour l'autre joueur).</summary>
    public bool Raised { get; private set; }
    /// <summary>Coop : l'autre joueur lève son miroir.</summary>
    public bool NetRaised { get; set; }

    private void Start()
    {
        owner = GetComponent<PlayerController>();
        hiding = GetComponent<PlayerHiding>();
        cam = owner != null && owner.CameraTransform != null ? owner.CameraTransform : transform;
        mirrorVisual = BuildVisual(cam);
        mirrorVisual.gameObject.SetActive(false);
    }

    private void Update()
    {
        var rm = RitualManager.Instance;
        var gm = GameManager.Instance;
        bool proxy = owner != null && owner.IsProxy;
        bool active = rm != null && rm.HasMirror && (gm == null || (!gm.IsGameOver && !gm.IsVictory))
                      && (hiding == null || hiding.Current == null) && (owner == null || !owner.Downed);
        Mouse mouse = Mouse.current;
        bool raised = active && (proxy ? NetRaised : GameInput.Allowed && mouse != null && mouse.rightButton.isPressed);
        Raised = raised;

        if (mirrorVisual != null && mirrorVisual.gameObject.activeSelf != raised) mirrorVisual.gameObject.SetActive(raised);

        if (active && !hintShown && !proxy)
        {
            hintShown = true;
            HUD.Message("Maintiens le clic droit pour lever le miroir face au vrai loup.", 5f);
        }

        if (!raised)
        {
            progress = Mathf.Max(0f, progress - Time.deltaTime * 2f);
            return;
        }

        Monster target = FindTarget();
        if (target == null)
        {
            progress = Mathf.Max(0f, progress - Time.deltaTime * 2f);
            return;
        }

        // Il se voit : il se fige pendant qu'on lui montre son reflet
        target.Stun(.3f);
        progress += Time.deltaTime;
        if (!proxy) HUD.Prompt($"Il voit son reflet... ({Mathf.RoundToInt(Mathf.Clamp01(progress / showTime) * 100f)} %)");

        // Coop : l'hôte décide (il voit le vrai monstre et le miroir des deux joueurs)
        if (progress >= showTime && !Net.IsClient)
        {
            progress = 0f;
            NetGame.World(new NetAction { type = NetAction.Victory, a = target.transform.position });
        }
    }

    /// <summary>Le vrai monstre visé : à portée, devant le miroir, sans mur entre les deux.</summary>
    private Monster FindTarget()
    {
        foreach (Monster m in Monster.All)
        {
            if (m == null || m.IsDead || !m.isActiveAndEnabled) continue;
            Vector3 to = m.HeadPosition - cam.position;
            if (to.magnitude > range) continue;
            if (Vector3.Angle(cam.forward, to) > aimAngle) continue;
            if (Physics.Raycast(cam.position, to.normalized, out RaycastHit hit, to.magnitude, ~0, QueryTriggerInteraction.Ignore)
                && !hit.transform.IsChildOf(m.transform)) continue;
            return m;
        }
        return null;
    }

    /// <summary>Miroir tenu devant la caméra (placeholder).</summary>
    private static Transform BuildVisual(Transform cam)
    {
        var root = new GameObject("MiroirTenu").transform;
        root.SetParent(cam, false);
        root.localPosition = new Vector3(.18f, -.22f, .45f);
        root.localRotation = Quaternion.Euler(0f, 180f, 0f);   // la face réfléchissante vers l'avant

        var model = SpawnManager.Instance != null ? SpawnManager.Instance.HeldMirrorModel : null;
        if (model != null)
        {   // miroir à main (modèle couché dans Blender) : debout, poignée en bas, glace tournée vers le monstre
            var m = Instantiate(model, root);
            m.transform.localRotation = Quaternion.Euler(0f, 180f, 0f) * Quaternion.Euler(-90f, 0f, 0f) * model.transform.rotation;
            foreach (var c in m.GetComponentsInChildren<Collider>()) Destroy(c);
            var rs = m.GetComponentsInChildren<Renderer>();
            if (rs.Length > 0)
            {   // même taille réelle que le miroir du socle (09/12/2026)
                var b0 = rs[0].bounds; foreach (var r in rs) b0.Encapsulate(r.bounds);
                float big = Mathf.Max(b0.size.x, b0.size.y, b0.size.z);
                if (big > .001f) m.transform.localScale *= MirrorPedestal.MirrorHeight / big;
            }
            // tenu juste devant la lampe : son ombre couvrait tout le mur d'un ovale noir
            foreach (var r in rs) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (rs.Length > 0)
            {
                var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                m.transform.position += root.position - b.center;
            }
            return root;
        }

        var frame = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(frame.GetComponent<Collider>());
        frame.transform.SetParent(root, false);
        frame.transform.localScale = new Vector3(.22f, .3f, .015f);
        frame.GetComponent<Renderer>().material = RandomUtil.Lit(new Color(.2f, .12f, .06f));
        frame.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        var glass = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(glass.GetComponent<Collider>());
        glass.transform.SetParent(root, false);
        glass.transform.localPosition = new Vector3(0f, 0f, -.009f);
        glass.transform.localScale = new Vector3(.19f, .27f, .004f);
        glass.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var mat = glass.GetComponent<Renderer>().material;
        mat.color = new Color(.75f, .82f, .9f);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 1f);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", .95f);
        return root;
    }
}
