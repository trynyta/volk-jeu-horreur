using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Miroir (consignes section 8, les clones cœur du jeu) :
/// le VRAI loup s'y reflète, les clones NON (ils ne sont pas vraiment là).
/// Une caméra placée en reflet de la caméra du joueur rend l'image dans une texture,
/// seulement quand le joueur est proche et regarde le miroir (coût limité).
/// À mettre sur un Quad (face visible = -Z local), shader "Volk/Miroir".
/// </summary>
[RequireComponent(typeof(Renderer))]
public class MirrorSurface : MonoBehaviour
{
    public static readonly List<MirrorSurface> All = new List<MirrorSurface>();
    private static readonly HashSet<Camera> MirrorCameras = new HashSet<Camera>();
    private static readonly List<Renderer> HiddenRenderers = new List<Renderer>();
    /// <summary>Rendus visibles seulement dans les miroirs (le corps du joueur local, 09/12/2026).</summary>
    public static readonly List<Renderer> MirrorOnly = new List<Renderer>();
    private static bool hooked;

    [Tooltip("Hauteur de l'image du reflet (pixels). Plus bas = moins coûteux.")]
    [SerializeField] private int textureHeight = 384;
    [Tooltip("Le reflet n'est calculé que si le joueur est à moins de cette distance (m)")]
    [SerializeField] private float activeDistance = 9f;
    [Tooltip("Décale le plan de coupe pour éviter les artefacts au ras du miroir")]
    [SerializeField] private float clipOffset = .02f;

    private Renderer rend;
    private Material mat;
    private Camera mirrorCam;
    private RenderTexture rt;

    /// <summary>Le reflet est calculé en ce moment (lu par les tests).</summary>
    public bool IsActive => mirrorCam != null && mirrorCam.enabled;
    public Camera MirrorCamera => mirrorCam;
    /// <summary>Direction vers laquelle le miroir regarde (côté pièce).</summary>
    public Vector3 Normal => -transform.forward;

    /// <summary>Un objet apparaît-il dans les miroirs ? Non pour les clones.</summary>
    public static bool VisibleInMirror(Component c) => c.GetComponentInParent<MonsterClone>() == null;

    private void Awake()
    {
        rend = GetComponent<Renderer>();
        mat = rend.material;
        if (!hooked)
        {
            RenderPipelineManager.beginCameraRendering += OnBeginCamera;
            RenderPipelineManager.endCameraRendering += OnEndCamera;
            hooked = true;
        }
    }

    private void OnEnable() => All.Add(this);

    private void OnDisable()
    {
        All.Remove(this);
        if (mirrorCam != null) mirrorCam.enabled = false;
    }

    private void OnDestroy()
    {
        if (mirrorCam != null) { MirrorCameras.Remove(mirrorCam); Destroy(mirrorCam.gameObject); }
        if (rt != null) { rt.Release(); Destroy(rt); }
    }

    private void CreateCamera()
    {
        var go = new GameObject("CameraMiroir_" + name) { hideFlags = HideFlags.DontSave };
        mirrorCam = go.AddComponent<Camera>();
        mirrorCam.enabled = false;
        var data = mirrorCam.GetUniversalAdditionalCameraData();
        data.renderPostProcessing = false;
        data.requiresDepthTexture = false;
        data.requiresColorTexture = false;
        MirrorCameras.Add(mirrorCam);
    }

    private void LateUpdate()
    {
        Camera main = Camera.main;
        // Sans carte graphique (test sans fenêtre), rien n'est « visible » : on ne garde que distance et orientation
        bool noGraphics = SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null;
        // dans le champ de la caméra du joueur (isVisible dépend du dessin de la fenêtre, et compte la vue Scène)
        bool active = main != null && (noGraphics || GeometryUtility.TestPlanesAABB(GeometryUtility.CalculateFrustumPlanes(main), rend.bounds));
        Vector3 p = transform.position, n = Normal;
        if (active)
        {
            Vector3 toCam = main.transform.position - p;
            active = toCam.magnitude <= activeDistance && Vector3.Dot(toCam, n) > .05f;
        }
        if (!active)
        {
            if (mirrorCam != null) mirrorCam.enabled = false;
            return;
        }
        if (mirrorCam == null) CreateCamera();

        // Texture à la taille (réduite) de l'écran du joueur
        int h = Mathf.Max(64, textureHeight);
        int w = Mathf.Max(64, Mathf.RoundToInt(h * main.aspect));
        if (rt == null || rt.width != w || rt.height != h)
        {
            if (rt != null) { rt.Release(); Destroy(rt); }
            rt = new RenderTexture(w, h, 16, RenderTextureFormat.Default) { name = "Reflet_" + name };
            mirrorCam.targetTexture = rt;
            mat.SetTexture("_ReflectionTex", rt);
        }

        // Caméra en reflet de celle du joueur par rapport au plan du miroir
        Vector3 camPos = main.transform.position;
        float dist = Vector3.Dot(camPos - p, n);
        Vector3 rPos = camPos - 2f * dist * n;
        Vector3 f = Vector3.Reflect(main.transform.forward, n);
        Vector3 u = Vector3.Reflect(main.transform.up, n);
        mirrorCam.transform.SetPositionAndRotation(rPos, Quaternion.LookRotation(f, u));
        mirrorCam.fieldOfView = main.fieldOfView;
        mirrorCam.aspect = main.aspect;
        mirrorCam.nearClipPlane = main.nearClipPlane;
        mirrorCam.farClipPlane = main.farClipPlane;
        mirrorCam.clearFlags = CameraClearFlags.SolidColor;
        mirrorCam.backgroundColor = RenderSettings.fogColor;
        mirrorCam.cullingMask = main.cullingMask;
        mirrorCam.depth = main.depth - 1f; // rendu avant l'image du joueur
        mirrorCam.ResetProjectionMatrix();
        // Coupe tout ce qui est derrière le miroir (le mur, la pièce voisine)
        mirrorCam.projectionMatrix = mirrorCam.CalculateObliqueMatrix(CameraSpacePlane(mirrorCam, p + n * clipOffset, n));
        mirrorCam.enabled = true;
    }

    private static Vector4 CameraSpacePlane(Camera c, Vector3 pos, Vector3 normal)
    {
        Matrix4x4 m = c.worldToCameraMatrix;
        Vector3 cp = m.MultiplyPoint(pos);
        Vector3 cn = m.MultiplyVector(normal).normalized;
        return new Vector4(cn.x, cn.y, cn.z, -Vector3.Dot(cp, cn));
    }

    // Les clones sont cachés uniquement pendant le rendu des caméras de miroir
    private static void OnBeginCamera(ScriptableRenderContext ctx, Camera c)
    {
        if (!MirrorCameras.Contains(c)) return;
        foreach (var r in MirrorOnly) if (r != null) r.forceRenderingOff = false;
        HiddenRenderers.Clear();
        foreach (var clone in MonsterClone.All)
        {
            if (clone == null) continue;
            foreach (var r in clone.GetComponentsInChildren<Renderer>())
                if (r.enabled) { r.enabled = false; HiddenRenderers.Add(r); }
        }
    }

    private static void OnEndCamera(ScriptableRenderContext ctx, Camera c)
    {
        if (!MirrorCameras.Contains(c)) return;
        foreach (var r in MirrorOnly) if (r != null) r.forceRenderingOff = true;
        foreach (var r in HiddenRenderers) if (r != null) r.enabled = true;
        HiddenRenderers.Clear();
    }
}
