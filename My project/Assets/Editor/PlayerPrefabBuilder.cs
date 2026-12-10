using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

// Crée le prefab du joueur (étape 1) : Assets/World/Prefabs/Joueur.prefab
// = CharacterController + PlayerController, caméra, lampe torche (Flashlight, 5 min),
// HUD provisoire (barres batterie et endurance, message). Le style dessiné à la main viendra plus tard.
public static class PlayerPrefabBuilder
{
    public const string PrefabPath = "Assets/World/Prefabs/Joueur.prefab";
    /// <summary>Cases d'inventaire (demande de l'auteur : 2).</summary>
    public const int SlotCount = 2;

    [MenuItem("Horreur/Joueur/Créer le prefab Joueur")]
    public static GameObject Build()
    {
        if (!AssetDatabase.IsValidFolder("Assets/World")) AssetDatabase.CreateFolder("Assets", "World");
        if (!AssetDatabase.IsValidFolder("Assets/World/Prefabs")) AssetDatabase.CreateFolder("Assets/World", "Prefabs");

        var root = new GameObject("Joueur");
        var cc = root.AddComponent<CharacterController>();
        cc.height = 1.8f; cc.radius = .35f; cc.center = new Vector3(0, .9f, 0);
        cc.stepOffset = .35f; cc.slopeLimit = 50f; cc.skinWidth = .04f;

        // Caméra
        var cam = new GameObject("Camera");
        cam.tag = "MainCamera";
        cam.transform.SetParent(root.transform, false);
        cam.transform.localPosition = new Vector3(0, 1.6f, 0);
        var c = cam.AddComponent<Camera>();
        c.nearClipPlane = .05f;
        c.fieldOfView = 70f;
        // Post-traitement de nuit (vignettage, grain, teinte bleutée) — étape 10
        UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(c).renderPostProcessing = true;
        cam.AddComponent<AudioListener>();

        // Lampe torche
        var lampe = new GameObject("LampeTorche");
        lampe.transform.SetParent(cam.transform, false);
        lampe.transform.localPosition = new Vector3(.2f, -.15f, .1f);
        var l = lampe.AddComponent<Light>();
        l.type = LightType.Spot; l.range = 18f; l.spotAngle = 93.4f; l.innerSpotAngle = 68.4f; l.intensity = 14.6f;
        l.color = new Color(1f, .95f, .85f); l.shadows = LightShadows.Soft;
        var fl = lampe.AddComponent<Flashlight>();
        Set(fl, "spotLight", l);

        var pc = root.AddComponent<PlayerController>();
        Set(pc, "cameraTransform", cam.transform);

        // Bougie allumée tenue en main : petite lumière chaude (étape 5)
        var candle = new GameObject("LumiereBougie");
        candle.transform.SetParent(cam.transform, false);
        candle.transform.localPosition = new Vector3(-.25f, -.25f, .4f);
        var cl = candle.AddComponent<Light>();
        cl.type = LightType.Point; cl.range = 5f; cl.intensity = 1.2f; cl.color = new Color(1f, .7f, .4f);
        cl.shadows = LightShadows.Soft; cl.enabled = false;
        candle.AddComponent<HeldCandleLight>();

        // Étape 2 : inventaire 3 cases (+ point de lâcher), utilisation, interaction (E), trousseau de clés
        var drop = new GameObject("PointLacher").transform;
        drop.SetParent(cam.transform, false);
        drop.localPosition = new Vector3(0, -.3f, .7f);
        var inv = root.AddComponent<Inventory>();
        SetInt(inv, "slotCount", SlotCount);
        Set(inv, "dropPoint", drop);
        root.AddComponent<KeyRing>();
        var user = root.AddComponent<PlayerItemUser>();
        Set(user, "player", pc);
        Set(user, "throwPoint", drop);
        var interactor = root.AddComponent<PlayerInteractor>();
        Set(interactor, "cameraTransform", cam.transform);

        // HUD provisoire
        var canvasGo = new GameObject("HUD", typeof(RectTransform));
        canvasGo.transform.SetParent(root.transform, false);
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        canvasGo.AddComponent<GraphicRaycaster>();

        var message = Text(canvasGo.transform, "Message", new Vector2(.5f, 0), new Vector2(0, 160), 32, TextAlignmentOptions.Center);
        // ancré par le bas, au-dessus du nom de l'objet choisi : un message sur 2 lignes monte au lieu de recouvrir les cases
        { var mrt = (RectTransform)message.transform; mrt.pivot = new Vector2(.5f, 0); mrt.anchoredPosition = new Vector2(0, 205); message.alignment = TextAlignmentOptions.Bottom; }
        var prompt = Text(canvasGo.transform, "Prompt", new Vector2(.5f, .5f), new Vector2(0, -60), 26, TextAlignmentOptions.Center);

        var objective = Text(canvasGo.transform, "Objectif", new Vector2(1, 1), new Vector2(-260, -40), 26, TextAlignmentOptions.Right);
        objective.rectTransform.sizeDelta = new Vector2(480, 40);
        var hud = canvasGo.AddComponent<HUD>();
        Set(hud, "objectiveText", objective);
        Set(hud, "messageText", message);
        Set(hud, "promptText", prompt);
        Set(hud, "flashlight", fl);
        Set(hud, "player", pc);
        Set(user, "flashlight", fl);

        // Inventaire : 3 cases en bas au centre
        var invUi = canvasGo.AddComponent<InventoryUI>();
        var frames = new Image[SlotCount]; var labels = new TMP_Text[SlotCount];
        for (int i = 0; i < SlotCount; i++)
        {
            var f = new GameObject("Case_" + (i + 1), typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)f.transform;
            rt.SetParent(canvasGo.transform, false);
            rt.anchorMin = rt.anchorMax = new Vector2(.5f, 0);
            rt.pivot = new Vector2(.5f, 0);
            rt.sizeDelta = new Vector2(120, 120);
            rt.anchoredPosition = new Vector2((i - (SlotCount - 1) / 2f) * 135, 30);
            frames[i] = f.GetComponent<Image>();
            var num = Text(rt, "Numero", new Vector2(0, 1), new Vector2(18, -16), 20, TextAlignmentOptions.Left);
            num.rectTransform.sizeDelta = new Vector2(30, 30);
            num.text = (i + 1).ToString();
            labels[i] = Text(rt, "Nom", new Vector2(.5f, .5f), Vector2.zero, 20, TextAlignmentOptions.Center);
            labels[i].rectTransform.sizeDelta = new Vector2(110, 100);
            labels[i].textWrappingMode = TextWrappingModes.Normal;
            labels[i].color = new Color(.95f, .93f, .88f);   // cases sombres (InventoryUI) : texte clair
        }
        var selName = Text(canvasGo.transform, "ObjetSelectionne", new Vector2(.5f, 0), new Vector2(0, 175), 24, TextAlignmentOptions.Center);
        Set(invUi, "inventory", inv);
        SetArray(invUi, "slotFrames", frames);
        SetArray(invUi, "slotLabels", labels);
        Set(invUi, "selectedNameText", selName);

        // Point de visée (crosshair) au centre
        var dot = new GameObject("PointDeVisee", typeof(RectTransform), typeof(Image));
        var dotRt = (RectTransform)dot.transform;
        dotRt.SetParent(canvasGo.transform, false);
        dotRt.anchorMin = dotRt.anchorMax = new Vector2(.5f, .5f);
        dotRt.sizeDelta = new Vector2(6, 6);
        var dotImg = dot.GetComponent<Image>();
        dotImg.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
        dotImg.raycastTarget = false;
        var cross = dot.AddComponent<Crosshair>();
        Set(cross, "interactor", interactor);

        // Cachettes (étape 7) : vue par la fente de l'armoire / sous le lit
        var hidingComp = root.AddComponent<PlayerHiding>();
        var wardrobe = Panel(canvasGo.transform, "VueArmoire", Vector2.zero, Vector2.one, new Color(0, 0, 0, 0));
        Panel(wardrobe.transform, "PorteGauche", new Vector2(0, 0), new Vector2(.47f, 1), new Color(.02f, .015f, .01f, .97f));
        Panel(wardrobe.transform, "PorteDroite", new Vector2(.53f, 0), new Vector2(1, 1), new Color(.02f, .015f, .01f, .97f));
        var bed = Panel(canvasGo.transform, "VueLit", Vector2.zero, Vector2.one, new Color(0, 0, 0, 0));
        Panel(bed.transform, "Sommier", new Vector2(0, .62f), new Vector2(1, 1), new Color(.03f, .02f, .02f, .98f));
        Panel(bed.transform, "Sol", new Vector2(0, 0), new Vector2(1, .12f), new Color(.02f, .02f, .02f, .9f));
        wardrobe.SetActive(false);
        bed.SetActive(false);
        Set(hidingComp, "wardrobeOverlay", wardrobe);
        Set(hidingComp, "bedOverlay", bed);

        // Pavé à code (étape 3)
        var pad = new GameObject("PaveCode", typeof(RectTransform), typeof(Image));
        var padRt = (RectTransform)pad.transform;
        padRt.SetParent(canvasGo.transform, false);
        padRt.anchorMin = padRt.anchorMax = new Vector2(.5f, .5f);
        padRt.sizeDelta = new Vector2(520, 300);
        pad.GetComponent<Image>().color = new Color(.05f, .05f, .07f, .92f);
        var codeTxt = Text(padRt, "Code", new Vector2(.5f, .5f), new Vector2(0, 50), 64, TextAlignmentOptions.Center);
        var infoTxt = Text(padRt, "Info", new Vector2(.5f, .5f), new Vector2(0, -60), 28, TextAlignmentOptions.Center);
        infoTxt.rectTransform.sizeDelta = new Vector2(500, 150);
        var codePanel = canvasGo.AddComponent<CodePanel>();
        Set(codePanel, "panelRoot", pad);
        Set(codePanel, "codeText", codeTxt);
        Set(codePanel, "infoText", infoTxt);

        var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        Debug.Log("[Joueur] Prefab créé : " + PrefabPath);
        return prefab;
    }

    static void Set(Object target, string prop, Object value)
    {
        var so = new SerializedObject(target);
        var p = so.FindProperty(prop);
        if (p == null) { Debug.LogWarning($"[Joueur] Champ introuvable : {target.GetType().Name}.{prop}"); return; }
        p.objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // Panneau UI plein écran entre deux ancres (min, max)
    static GameObject Panel(Transform parent, string name, Vector2 min, Vector2 max, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = min; rt.anchorMax = max;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        var img = go.GetComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return go;
    }

    static void SetInt(Object target, string prop, int value)
    {
        var so = new SerializedObject(target);
        so.FindProperty(prop).intValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static void SetArray(Object target, string prop, Object[] values)
    {
        var so = new SerializedObject(target);
        var p = so.FindProperty(prop);
        p.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // Barre en bas à gauche : fond sombre + remplissage (pivot X = 0, largeur via scale X)
    static RectTransform Bar(Transform parent, string name, Vector2 pos, Color color)
    {
        var bg = new GameObject(name + "_Fond", typeof(RectTransform), typeof(Image));
        var bgRt = (RectTransform)bg.transform;
        bgRt.SetParent(parent, false);
        bgRt.anchorMin = bgRt.anchorMax = Vector2.zero;
        bgRt.pivot = Vector2.zero;
        bgRt.anchoredPosition = pos;
        bgRt.sizeDelta = new Vector2(260, 14);
        bg.GetComponent<Image>().color = new Color(1, 1, 1, .15f);   // rail clair : visible sur une scène très sombre

        var fill = new GameObject(name, typeof(RectTransform), typeof(Image));
        var rt = (RectTransform)fill.transform;
        rt.SetParent(bgRt, false);
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0, .5f);
        rt.offsetMin = new Vector2(2, 2); rt.offsetMax = new Vector2(-2, -2);
        fill.GetComponent<Image>().color = color;

        // libellé juste au-dessus de la barre, aligné à gauche
        var label = Text(bgRt, name + "_Label", new Vector2(0, 0), new Vector2(0, 16), 16, TextAlignmentOptions.BottomLeft);
        label.rectTransform.anchorMin = label.rectTransform.anchorMax = new Vector2(0, 0);
        label.rectTransform.pivot = new Vector2(0, 0);
        label.rectTransform.sizeDelta = new Vector2(260, 22);
        label.text = name;
        return rt;
    }

    static TMP_Text Text(Transform parent, string name, Vector2 anchor, Vector2 pos, float size, TextAlignmentOptions align)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = new Vector2(.5f, .5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = new Vector2(900, 50);
        var t = go.AddComponent<TextMeshProUGUI>();
        t.fontSize = size;
        t.alignment = align;
        t.color = new Color(.95f, .93f, .88f);
        t.text = string.Empty;
        return t;
    }
}
