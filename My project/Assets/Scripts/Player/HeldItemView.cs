using System.Collections;
using UnityEngine;

/// <summary>
/// Objet tenu en main (09/12/2026).
/// - Joueur local : le modèle de l'item sélectionné en bas à droite de la vue (croix, photo, bougie, piège...).
/// - Coéquipier (double réseau) : l'item dans sa main droite, la lampe torche dans sa main gauche ; le faisceau part
///   de la main et suit son regard (plus de lumière qui sort de la tête et éclaire son visage) ; sa tête suit son regard.
/// - Croix utilisée : elle s'embrase dans la main, rougeoie puis se consume.
/// </summary>
public class HeldItemView : MonoBehaviour
{
    [Tooltip("Modèle de lampe torche tenu par le coéquipier")]
    public GameObject lampModel;
    [Tooltip("Position de l'objet dans la vue (repère caméra)")]
    public Vector3 viewOffset = new Vector3(.22f, -.24f, .45f);
    [Tooltip("Taille max d'un objet dans la vue (m) : un piège entier masquerait l'écran")]
    public float viewMaxSize = .2f;
    [Tooltip("Part du regard vertical portée par la tête du coéquipier (le reste par le buste)")]
    public float headPitchShare = .6f;
    public float crossBurnDuration = 2.2f;
    [Tooltip("Objet de la vue : à 45 cm de la lampe il serait surexposé (blanc) ; on assombrit sa couleur")]
    [Range(.1f, 1f)] public float viewBrightness = 1f;
    [Tooltip("Lumière douce de l'objet en main quand la lampe est allumée (la lampe, à 45 cm, le brûlait en blanc)")]
    public float viewFillIntensity = .35f;   // à 35 cm un point light suit 1/d² : 1,6 donnait ~10x la lumière normale
    [Tooltip("Clarté (gamma) d'objet pour laquelle viewFillIntensity est réglée (la croix en bois sombre) ; un objet plus clair reçoit moins de lumière")]
    [Range(.1f, 1f)] public float fillReferenceAlbedo = .4f;
    private float fillScale = 1f;
    /// <summary>Couche de rendu de l'objet en main : la lampe torche ne l'éclaire pas.</summary>
    public const uint ViewLayer = 1u << 7;
    private Light viewFill;
    private Flashlight ownLamp;

    private PlayerController player;
    private Inventory inventory;
    private PlayerMirror mirror;
    private ItemData shown;
    private Transform model, viewRoot;
    private Transform rightHand, leftHand, head, chest;
    private Transform lamp;
    private Light proxyBeam;
    private float sway;
    private CharacterAnim mirrorBody;
    private Light bodyFill;
    /// <summary>Couche du corps du joueur local (vu seulement dans les miroirs) : éclairé par la lumière renvoyée.</summary>
    public const uint BodyLayer = 1u << 8;
    [Tooltip("Lumière de la lampe renvoyée par le miroir sur son propre corps")]
    public float bodyFillReflet = 3f;

    /// <summary>Tous les joueurs (local et double) : la croix qui brûle se joue sur le bon.</summary>
    private static readonly System.Collections.Generic.List<HeldItemView> all = new System.Collections.Generic.List<HeldItemView>();

    private void Awake()
    {
        player = GetComponent<PlayerController>();
        inventory = GetComponent<Inventory>();
        mirror = GetComponent<PlayerMirror>();
        all.Add(this);
    }

    private void OnDestroy() => all.Remove(this);

    /// <summary>Coéquipier : branche les os du personnage animé et sa lumière de lampe.</summary>
    public void BindBody(Animator body, Light beam)
    {
        if (body == null || !body.isHuman) return;
        rightHand = body.GetBoneTransform(HumanBodyBones.RightHand);
        leftHand = body.GetBoneTransform(HumanBodyBones.LeftHand);
        head = body.GetBoneTransform(HumanBodyBones.Head);
        chest = body.GetBoneTransform(HumanBodyBones.UpperChest) ?? body.GetBoneTransform(HumanBodyBones.Chest);
        proxyBeam = beam;
        if (lampModel != null && leftHand != null)
        {
            lamp = Strip(Instantiate(lampModel)).transform;
            Fit(lamp, .24f);
            lamp.SetParent(leftHand, true);
            lamp.localPosition = Vector3.zero;
            lamp.gameObject.SetActive(false);
        }
    }

    private void LateUpdate()
    {
        if (player == null || inventory == null) return;
        bool proxy = player.IsProxy;
        if (!proxy && viewRoot == null && player.CameraTransform != null)
        {
            viewRoot = new GameObject("ObjetEnMain").transform;
            viewRoot.SetParent(player.CameraTransform, false);
            ownLamp = GetComponentInChildren<Flashlight>(true);
            foreach (var l in player.CameraTransform.GetComponentsInChildren<Light>(true))
            {   // URP lit les couches dans UniversalAdditionalLightData : sans ça, lampe et bougie brûlaient l'objet tenu à 20 cm
                l.renderingLayerMask &= ~(int)ViewLayer;
                if (l.TryGetComponent(out UnityEngine.Rendering.Universal.UniversalAdditionalLightData d)) d.renderingLayers &= ~ViewLayer;
            }
            viewFill = new GameObject("LumiereObjet").AddComponent<Light>();
            viewFill.transform.SetParent(player.CameraTransform, false);
            viewFill.transform.localPosition = new Vector3(.05f, .05f, .1f);
            viewFill.type = LightType.Point; viewFill.range = 1.5f; viewFill.color = new Color(1f, .95f, .85f);
            viewFill.shadows = LightShadows.None; viewFill.renderingLayerMask = (int)ViewLayer;
            var urp = viewFill.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalLightData>() ?? viewFill.gameObject.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalLightData>();
            urp.renderingLayers = ViewLayer;   // URP lit ses couches ici
        }

        if (!proxy) DriveMirrorBody();
        ItemData item = inventory.SelectedItem;
        bool hide = player.Downed || (mirror != null && (proxy ? mirror.NetRaised : mirror.Raised)) || GetComponent<PlayerHiding>() is PlayerHiding ph && ph.Current != null;
        if (item != shown) Rebuild(item, proxy);
        if (model != null)
        {
            model.gameObject.SetActive(!hide);
            if (viewFill != null) { viewFill.enabled = !hide && ownLamp != null && ownLamp.IsOn; viewFill.intensity = viewFillIntensity * fillScale; }
            if (!proxy && !hide)
            {   // léger balancement de marche
                sway += Time.deltaTime * (player.State == MoveState.Run ? 11f : player.State == MoveState.Idle ? 1.5f : 7f);
                float amp = player.State == MoveState.Idle ? .003f : .012f;
                viewRoot.localPosition = viewOffset + new Vector3(Mathf.Cos(sway) * amp, Mathf.Abs(Mathf.Sin(sway)) * amp, 0f);
            }
        }
        if (proxy) DriveProxy(hide);
    }

    /// <summary>Joueur local : son personnage, invisible pour lui, mais visible dans les miroirs (son propre reflet).</summary>
    private void DriveMirrorBody()
    {
        if (mirrorBody == null)
        {
            mirrorBody = CharacterAnim.Spawn(Lobby.MyCharacter, transform);
            if (mirrorBody == null) { enabled = player.IsProxy; return; }
            mirrorBody.transform.localPosition = Vector3.zero;
            mirrorBody.transform.localRotation = Quaternion.identity;
            foreach (var c in mirrorBody.GetComponentsInChildren<Collider>(true)) Destroy(c);
            foreach (var r in mirrorBody.GetComponentsInChildren<Renderer>(true))
            {
                r.forceRenderingOff = true;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.renderingLayerMask = 1u | BodyLayer;
                MirrorSurface.MirrorOnly.Add(r);
            }
            bodyFill = new GameObject("LumiereRenvoyee").AddComponent<Light>();
            bodyFill.type = LightType.Point; bodyFill.range = 3f; bodyFill.shadows = LightShadows.None;
            bodyFill.color = new Color(1f, .96f, .88f);
            var urp = bodyFill.gameObject.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalLightData>();
            urp.renderingLayers = BodyLayer;
            bodyFill.renderingLayerMask = (int)BodyLayer;
            bodyFill.transform.SetParent(transform, false);
        }
        if (bodyFill != null && player.CameraTransform != null)
        {   // devant le joueur, là où le faisceau frappe en général
            bodyFill.enabled = ownLamp != null && ownLamp.IsOn;
            bodyFill.intensity = bodyFillReflet;
            bodyFill.transform.position = player.CameraTransform.position + player.CameraTransform.forward * .6f + Vector3.down * .3f;
        }
        var spot = GetComponent<PlayerHiding>() is PlayerHiding ph ? ph.Current : null;
        mirrorBody.gameObject.SetActive(spot == null || spot.IsBed);
        mirrorBody.SetCrouch(player.IsCrouching);
        mirrorBody.SetDowned(player.Downed);
        mirrorBody.SetLying(spot != null && spot.IsBed);
        var lampOn = ownLamp != null && ownLamp.IsOn;
        mirrorBody.SetHold(inventory.SelectedItem != null ? CharacterAnim.Hold.Objet : lampOn ? CharacterAnim.Hold.Lampe : CharacterAnim.Hold.Rien);
    }

    private void DriveProxy(bool hide)
    {
        Transform cam = player.CameraTransform;
        float pitch = cam != null ? Mathf.DeltaAngle(0f, cam.localEulerAngles.x) : 0f;
        // tête (et buste) qui suivent le regard : après l'animation (LateUpdate)
        if (head != null && !player.Downed)
        {
            Vector3 axis = player.transform.right;
            if (chest != null) chest.rotation = Quaternion.AngleAxis(pitch * (1f - headPitchShare), axis) * chest.rotation;
            head.rotation = Quaternion.AngleAxis(pitch * headPitchShare, axis) * head.rotation;
        }
        bool lampOn = proxyBeam != null && proxyBeam.enabled;
        if (lamp != null) lamp.gameObject.SetActive(lampOn && !hide && !player.Downed);
        if (proxyBeam != null && cam != null)
        {   // le faisceau part de la main gauche (devant le corps), dans la direction du regard
            Vector3 from = leftHand != null && !player.Downed ? leftHand.position : cam.position + Vector3.down * .45f;
            proxyBeam.transform.SetPositionAndRotation(from + cam.forward * .15f, cam.rotation);
        }
    }

    private void Rebuild(ItemData item, bool proxy)
    {
        shown = item;
        if (model != null) Destroy(model.gameObject);
        model = null;
        if (item == null || item.worldPrefab == null) return;
        var src = item.worldPrefab.transform.Find("Modele");
        // « Modele » vide (collier : reste d'un modèle de croix sans rendu, le vrai collier est à côté) → tout le prefab
        if (src != null && src.GetComponentInChildren<Renderer>(true) == null) src = null;
        var go = Strip(Instantiate(src != null ? src.gameObject : item.worldPrefab));
        // la lueur qui fait repérer l'objet au sol, collée au modèle, le rendait tout blanc ; seule la flamme d'une bougie reste,
        // et seulement chez le coéquipier : en vue FPS, LumiereBougie (caméra) éclaire déjà et la flamme à 2 cm brûlait le bougeoir
        if (item.type != ItemType.LitCandle || !proxy) foreach (var l in go.GetComponentsInChildren<Light>(true)) Destroy(l);
        go.name = "EnMain_" + item.name;
        model = go.transform;
        if (proxy)
        {
            if (rightHand == null) { Destroy(go); model = null; return; }
            Fit(model, .3f);
            model.SetParent(rightHand, true);
            model.localPosition = Vector3.zero;
            model.localRotation = Quaternion.identity;
            Center(model, rightHand.position);
        }
        else
        {
            Fit(model, viewMaxSize);
            // debout : son plus grand côté vers le haut (les modèles sont exportés couchés), un peu incliné
            var b = Bounds(model);
            Vector3 longest = b.size.x >= b.size.y && b.size.x >= b.size.z ? Vector3.right : b.size.z >= b.size.y ? Vector3.forward : Vector3.up;
            // sauf le bougeoir, déjà debout : son plaque est plus large que haute, la règle le couchait flamme sur le côté
            bool alreadyUp = item.type == ItemType.Candle || item.type == ItemType.LitCandle;
            Quaternion upright = alreadyUp ? model.rotation : Quaternion.FromToRotation(longest, Vector3.up) * model.rotation;
            model.SetParent(viewRoot, true);   // garde la taille réelle (le corps du joueur est mis à l'échelle)
            model.rotation = viewRoot.rotation * Quaternion.Euler(-8f, -20f, 8f) * upright;
            Center(model, viewRoot.position);
            float albedo = 0f; int count = 0;
            foreach (var r in model.GetComponentsInChildren<Renderer>())
            {
                foreach (var m in r.sharedMaterials) if (m != null) { albedo += Albedo(m); count++; }
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.renderingLayerMask = ViewLayer;
                foreach (var m in r.materials)
                {
                    if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", m.GetColor("_BaseColor") * viewBrightness);
                    // vu de tout près, un métal poli reflète le ciel en blanc : on le rend mat
                    m.DisableKeyword("_METALLICSPECGLOSSMAP");
                    if (m.HasProperty("_MetallicGlossMap")) m.SetTexture("_MetallicGlossMap", null);
                    if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", Mathf.Min(m.GetFloat("_Smoothness"), .35f));
                    if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", Mathf.Min(m.GetFloat("_Metallic"), .4f));
                    m.SetFloat("_EnvironmentReflections", 0f); m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
                }
            }
            fillScale = count > 0 ? Mathf.Clamp(fillReferenceAlbedo / Mathf.Max(albedo / count, .01f), .25f, 1f) : 1f;
            // bougie allumée : la sphère « Flamme » du prefab est hors de « Modele » et éteinte → petite flamme sur la mèche
            if (item.type == ItemType.LitCandle)
            {
                Renderer haut = null;
                foreach (var r in model.GetComponentsInChildren<Renderer>()) if (haut == null || r.bounds.max.y > haut.bounds.max.y) haut = r;
                if (haut != null)
                {
                    // sommet réel de la mèche : boîte du maillage (locale), pas la boîte monde gonflée par l'inclinaison
                    Vector3 top = haut.bounds.center + Vector3.up * haut.bounds.extents.y;
                    if (haut.TryGetComponent(out MeshFilter mf) && mf.sharedMesh != null)
                    {
                        var mb = mf.sharedMesh.bounds; float best = -2f;
                        foreach (var ax in new[] { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back })
                        {
                            float d = Vector3.Dot(haut.transform.TransformDirection(ax), Vector3.up);
                            if (d > best) { best = d; top = haut.transform.TransformPoint(mb.center + Vector3.Scale(ax, mb.extents)); }
                        }
                    }
                    // mieux : le point le plus haut du maillage (pointe de la flamme du modèle ; l'anse décale le centre de la boîte)
                    if (mf != null && mf.sharedMesh != null && mf.sharedMesh.isReadable)
                    {
                        float hy = float.MinValue;
                        foreach (var v in mf.sharedMesh.vertices) { var w = haut.transform.TransformPoint(v); if (w.y > hy) { hy = w.y; top = w; } }
                        top += Vector3.down * .012f;   // cœur de la flamme, pas sa pointe
                    }
                    var fire = Flames(model, new Bounds(top + Vector3.up * .004f, new Vector3(.004f, .006f, .004f)));
                    // flamme de mèche : pas de gravité inverse (la croix qui brûle en a une, elle montait de 30 cm)
                    fire.transform.rotation = Quaternion.LookRotation(Vector3.up, viewRoot.forward);   // la boîte émet selon son Z : vers le haut
                    var fe = fire.emission; fe.rateOverTime = 120f;
                    var fm = fire.main; fm.simulationSpace = ParticleSystemSimulationSpace.Local;   // suit la main quand on se tourne
                    fm.startSpeed = new ParticleSystem.MinMaxCurve(.01f, .03f); fm.gravityModifier = 0f;
                    fm.startLifetime = new ParticleSystem.MinMaxCurve(.15f, .35f);
                    fm.startSize = new ParticleSystem.MinMaxCurve(.018f, .032f);
                    fm.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, .5f, .08f), new Color(1f, .75f, .2f));
                    var fsh = fire.shape; fsh.scale = new Vector3(.003f, .003f, .012f);   // flamme allongée vers le haut (Z = haut)
                }
            }
        }
    }

    /// <summary>Clarté moyenne (gamma) d'un matériau : texture réduite sur le GPU puis moyennée, × couleur de base.</summary>
    private static float Albedo(Material m)
    {
        float tint = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor").grayscale : 1f;
        var tex = m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : null;
        if (tex == null) return tint;
        var rt = RenderTexture.GetTemporary(32, 32, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        Graphics.Blit(tex, rt);
        var prev = RenderTexture.active; RenderTexture.active = rt;
        var read = new Texture2D(32, 32, TextureFormat.RGBA32, false);
        read.ReadPixels(new Rect(0, 0, 32, 32), 0, 0);
        RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);
        float sum = 0f; foreach (var c in read.GetPixels32()) sum += (c.r * .3f + c.g * .59f + c.b * .11f) / 255f;
        Destroy(read);
        return sum / 1024f * tint;
    }

    /// <summary>Garde seulement le visuel : plus de collision, de physique ni de script (ramassage, etc.).</summary>
    private static GameObject Strip(GameObject go)
    {
        foreach (var c in go.GetComponentsInChildren<Collider>(true)) Destroy(c);
        foreach (var rb in go.GetComponentsInChildren<Rigidbody>(true)) Destroy(rb);
        foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>(true)) Destroy(mb);
        return go;
    }

    /// <summary>Taille réelle, réduite seulement si l'objet dépasse maxSize.</summary>
    private static void Fit(Transform t, float maxSize)
    {
        var b = Bounds(t);
        float big = Mathf.Max(b.size.x, b.size.y, b.size.z);
        if (big > maxSize) t.localScale *= maxSize / big;
    }

    private static void Center(Transform t, Vector3 at)
    {
        var b = Bounds(t);
        if (b.size != Vector3.zero) t.position += at - b.center;
    }

    private static Bounds Bounds(Transform t)
    {
        var rs = t.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return new Bounds(t.position, Vector3.zero);
        var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    // ------------------------------------------------------------------ Croix qui brûle

    /// <summary>Appelé quand la croix de ce joueur repousse le monstre (avant qu'elle quitte l'inventaire).</summary>
    public static void CrossBurned(GameObject who)
    {
        foreach (var v in all)
            if (v != null && v.gameObject == who && v.model != null) v.BurnCurrent();
    }

    private void BurnCurrent()
    {
        var burning = model;
        burning.SetParent(burning.parent, true);
        model = null;            // l'inventaire va se vider : on ne détruit pas tout de suite
        shown = null;
        StartCoroutine(Burn(burning));
    }

    private IEnumerator Burn(Transform t)
    {
        t.name = "CroixQuiBrule";
        var rs = t.GetComponentsInChildren<Renderer>();
        var mats = new System.Collections.Generic.List<Material>();
        foreach (var r in rs) mats.AddRange(r.materials);
        foreach (var m in mats) m.EnableKeyword("_EMISSION");
        var b = Bounds(t);
        var glow = new GameObject("Braise").AddComponent<Light>();
        glow.transform.SetParent(t, false);
        glow.transform.position = b.center + (player.CameraTransform != null ? player.CameraTransform.forward * .25f : Vector3.zero);   // éclaire autour, sans brûler l'image de la croix
        glow.renderingLayerMask = -1;   // éclaire aussi l'objet en main
        glow.type = LightType.Point; glow.color = new Color(1f, .45f, .12f); glow.range = 3.5f;
        var fire = Flames(t, b);
        SoundManager.Play(Sfx.CrossBurn, b.center, 1f, 15f, .05f);
        Vector3 scale0 = t.localScale;
        float d = Mathf.Max(.3f, crossBurnDuration);
        for (float e = 0f; e < d; e += Time.deltaTime)
        {
            float k = e / d;
            // rougeoie (bois qui s'embrase) puis noircit et se consume
            // le bois passe à l'orange braise, puis au noir charbon
            Color body = k < .45f ? Color.Lerp(Color.white, new Color(1f, .42f, .12f), k / .45f) : Color.Lerp(new Color(1f, .42f, .12f), new Color(.06f, .04f, .03f), (k - .45f) / .55f);
            Color hot = Color.Lerp(new Color(1f, .35f, .05f), new Color(.2f, .05f, 0f), Mathf.Clamp01((k - .6f) / .4f)) * Mathf.Lerp(2.5f, .3f, k);
            foreach (var m in mats)
            {
                if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", hot);
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", body * (player.IsProxy ? 1f : viewBrightness));
                if (m.HasProperty("_Color")) m.SetColor("_Color", body);
                // métal poli → terne et calciné (sinon on ne voit que le reflet blanc de la lampe)
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", Mathf.Lerp(.6f, .05f, Mathf.Clamp01(k * 3f)));
                if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", Mathf.Lerp(.5f, 0f, Mathf.Clamp01(k * 3f)));
                m.DisableKeyword("_METALLICSPECGLOSSMAP");
            }
            glow.intensity = Mathf.Lerp(1.6f, .3f, k) * (.75f + Mathf.PerlinNoise(Time.time * 18f, 0f) * .5f);
            if (k > .55f) t.localScale = scale0 * Mathf.Lerp(1f, .05f, (k - .55f) / .45f);
            yield return null;
        }
        if (fire != null) { fire.transform.SetParent(null, true); fire.Stop(); Destroy(fire.gameObject, 1.5f); }
        Destroy(t.gameObject);
    }

    private static Texture2D dot;
    /// <summary>Point doux (sinon les particules sont des carrés).</summary>
    private static Texture2D Dot()
    {
        if (dot != null) return dot;
        dot = new Texture2D(32, 32, TextureFormat.RGBA32, false);
        for (int y = 0; y < 32; y++)
            for (int x = 0; x < 32; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(15.5f, 15.5f)) / 15.5f;
                dot.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(1f - d) * Mathf.Clamp01(1f - d)));
            }
        dot.Apply();
        return dot;
    }

    /// <summary>Petites flammes et étincelles (particules simples, sans asset).</summary>
    private static ParticleSystem Flames(Transform t, Bounds b)
    {
        var go = new GameObject("Flammes");
        go.transform.SetParent(t, false);
        go.transform.position = b.center;
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.duration = 2f; main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(.25f, .55f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(.05f, .25f);
        main.startSize = new ParticleSystem.MinMaxCurve(.006f, .018f);
        main.scalingMode = ParticleSystemScalingMode.Shape;
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, .55f, .1f), new Color(1f, .85f, .3f));
        main.gravityModifier = -.25f;   // ça monte
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var em = ps.emission; em.rateOverTime = 70f;
        var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = b.size;
        var col = ps.colorOverLifetime; col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(new Color(1f, .8f, .3f), 0f), new GradientColorKey(new Color(.8f, .15f, 0f), 1f) },
                  new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.material = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
        r.material.SetColor("_BaseColor", Color.white);
        r.material.SetTexture("_BaseMap", Dot());
        // transparent additif : des braises qui brillent, pas des carrés opaques
        r.material.SetFloat("_Surface", 1f); r.material.SetFloat("_Blend", 2f);
        r.material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        r.material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
        r.material.SetFloat("_ZWrite", 0f);
        r.material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        r.material.renderQueue = 3000;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        ps.Play();
        return ps;
    }
}
