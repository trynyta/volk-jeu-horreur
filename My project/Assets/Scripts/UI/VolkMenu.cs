using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Menu d'arrivée de Volk (façon Devour) et salon avant la partie. Toute l'interface est créée ici, au lancement.
/// - Fond : la maison en 3D, de nuit (scène MenuFond chargée par-dessus, caméra qui dérive doucement).
/// - Logo en haut à gauche : le « V » en cornes (Resources/Logo/Logo_V) + « olk » dans la police du logo
///   (Resources/Logo/olk.ttf si présente, sinon une police serif du système en attendant).
/// - Liste : Solo, Héberger une partie, Rejoindre une partie, Options, Quitter.
/// - Salon : les personnages debout devant la maison, nom et « Prêt / Pas prêt » au-dessus ;
///   à droite : choix du personnage, de la map (la maison, les autres verrouillées), inviter un ami, commencer.
/// Le réseau passe par NetSession (Relay : code de partie ; ou adresse IP locale).
/// </summary>
public class VolkMenu : MonoBehaviour
{
    public static VolkMenu Instance { get; private set; }

    [SerializeField] private string backdropScene = "MenuFond";
    [SerializeField, Range(0f, 1f)] private float musicVolume = .55f;

    // tons d'os et de sang séché : plus sombre, plus horreur
    static readonly Color TextColor = new Color(.7f, .66f, .6f);
    static readonly Color DimColor = new Color(.42f, .39f, .36f);
    static readonly Color Red = new Color(.72f, .04f, .04f);

    [Header("Ambiance du menu")]
    [SerializeField, Range(0f, 1f)] private float veilAlpha = .5f;
    [SerializeField] private Vector2 flickerInterval = new Vector2(4f, 11f);
    Image veil;
    float flickerAt, flickerEnd;
    static readonly Color Green = new Color(.45f, .75f, .4f);

    enum Mode { Solo, Host, Guest }

    Font serif, logoFont;
    Canvas canvas;
    RectTransform mainPanel, joinPanel, optionsPanel, lobbyPanel, logo;
    Image fade;
    Text status, version;
    AudioSource music;
    bool starting;

    // Fond 3D
    Camera cam;
    Transform poseMain, poseLobby;
    Transform currentPose;

    // Salon
    Mode mode;
    int mapIndex;
    Text charLabel, mapLabel, inviteLabel, startLabel, readyLabel, codeText;
    RectTransform codeBox;
    MenuLink startLink, readyLink, inviteLink;
    readonly CharacterAnim[] slots = new CharacterAnim[2];
    readonly int[] slotChar = { -1, -1 };
    readonly Text[] slotName = new Text[2], slotState = new Text[2];
    InputField codeField, ipField;

    // ------------------------------------------------------------------ Démarrage

    void Awake()
    {
        Instance = this;
        serif = OsFont(34, "Georgia", "Palatino Linotype", "Book Antiqua", "Times New Roman");
        logoFont = Resources.Load<Font>("Logo/olk") ?? OsFont(120, "Georgia Bold", "Georgia", "Times New Roman");
    }

    void OnDestroy() { if (Instance == this) Instance = null; }

    static Font OsFont(int size, params string[] names)
    {
        var installed = new HashSet<string>(Font.GetOSInstalledFontNames());
        foreach (string n in names) if (installed.Contains(n)) return Font.CreateDynamicFontFromOSFont(n, size);
        return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    }

    void Start()
    {
        PlayerController.LockCursor(false);
        Time.timeScale = 1f;
        GameSettings.Apply();
        Net.Active = false;
        Lobby.MyReady = Lobby.PartnerReady = false;

        EnsureCameraAndEvents();
        BuildUi();
        music = SoundManager.CreateLoop(Sfx.MenuDrone, gameObject, musicVolume, false);
        music.Play();
        StartCoroutine(LoadBackdrop());
        StartCoroutine(Fade(1f, 0f, 1.5f));

        if (NetSession.OpenLobbyOnMenu) { NetSession.OpenLobbyOnMenu = false; Show(joinPanel); }
        else Show(mainPanel);

        var args = System.Environment.GetCommandLineArgs();
        int i = System.Array.IndexOf(args, "-menushot");
        if (i >= 0 && i + 1 < args.Length) StartCoroutine(MenuShot(args[i + 1]));
    }

    /// <summary>Test (build) : -menushot dossier → menu.png puis salon.png (solo), puis quitte.</summary>
    IEnumerator MenuShot(string dir)
    {
        System.IO.Directory.CreateDirectory(dir);
        yield return new WaitForSeconds(6f);
        ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, "menu.png"));
        yield return new WaitForSeconds(1f);
        OpenLobby(Mode.Solo);
        yield return new WaitForSeconds(7f);
        ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, "salon.png"));
        yield return new WaitForSeconds(1f);
        ChangeCharacter(1);
        yield return new WaitForSeconds(7f);
        ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, "salon_homme.png"));
        yield return new WaitForSeconds(1f);
        ChangeCharacter(-1);   // rend le personnage enregistré du joueur
        Application.Quit();
    }

    void EnsureCameraAndEvents()
    {
        cam = Camera.main;
        if (cam == null)
        {
            var go = new GameObject("CameraMenu", typeof(Camera), typeof(AudioListener));
            go.tag = "MainCamera";
            cam = go.GetComponent<Camera>();
        }
        cam.nearClipPlane = .05f;
        cam.backgroundColor = Color.black;
        cam.clearFlags = CameraClearFlags.SolidColor;
        if (FindAnyObjectByType<EventSystem>() == null)
            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
    }

    IEnumerator LoadBackdrop()
    {
        if (!Application.CanStreamedLevelBeLoaded(backdropScene)) yield break;
        var op = SceneManager.LoadSceneAsync(backdropScene, LoadSceneMode.Additive);
        while (!op.isDone) yield return null;
        var scene = SceneManager.GetSceneByName(backdropScene);
        foreach (var root in scene.GetRootGameObjects())
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "Pose_Menu") poseMain = t;
                if (t.name == "Pose_Salon") poseLobby = t;
            }
            // une seule caméra : celle du menu
            foreach (var c in root.GetComponentsInChildren<Camera>(true)) if (c != cam) c.gameObject.SetActive(false);
            foreach (var l in root.GetComponentsInChildren<AudioListener>(true)) l.enabled = false;
        }
        if (poseMain != null)
        {
            cam.transform.SetPositionAndRotation(poseMain.position, poseMain.rotation);
            currentPose = lobbyPanel.gameObject.activeSelf && poseLobby != null ? poseLobby : poseMain;
        }
        // la scène de fond a son propre éclairage d'ambiance
        cam.clearFlags = CameraClearFlags.Skybox;
    }

    void Update()
    {
        var kb = Keyboard.current;
        if (kb != null && kb.escapeKey.wasPressedThisFrame && !mainPanel.gameObject.activeSelf && !starting) Back();
        MoveCamera();
        Flicker();
        if (lobbyPanel.gameObject.activeSelf) UpdateLobby();
        else if (joinPanel.gameObject.activeSelf) status.text = NetSession.Status;
        // l'invité a rejoint : il passe au salon
        if (joinPanel.gameObject.activeSelf && NetSession.PartnerHere && !NetSession.IsServer) OpenLobby(Mode.Guest);
    }

    /// <summary>De temps en temps, la nuit « avale » la lumière une fraction de seconde (ampoule qui faiblit).</summary>
    void Flicker()
    {
        if (veil == null) return;
        float t = Time.time;
        if (t >= flickerAt)
        {
            flickerEnd = t + UnityEngine.Random.Range(.15f, .5f);
            flickerAt = t + UnityEngine.Random.Range(flickerInterval.x, flickerInterval.y);
        }
        float dip = t < flickerEnd ? Mathf.PerlinNoise(t * 30f, 0f) * .4f : 0f;
        var c = veil.color;
        c.a = Mathf.Clamp01(veilAlpha + dip);
        veil.color = c;
    }

    void MoveCamera()
    {
        if (currentPose == null || cam == null) return;
        float t = Time.time;
        // dérive lente, comme une caméra tenue à la main qui retient son souffle
        Vector3 sway = currentPose.right * (Mathf.PerlinNoise(t * .07f, 0f) - .5f) * .5f
                     + currentPose.up * (Mathf.PerlinNoise(0f, t * .06f) - .5f) * .2f;
        Quaternion look = currentPose.rotation * Quaternion.Euler((Mathf.PerlinNoise(t * .05f, 3f) - .5f) * 1.6f,
                                                                 (Mathf.PerlinNoise(5f, t * .05f) - .5f) * 2.4f, 0f);
        float k = 1f - Mathf.Exp(-1.6f * Time.deltaTime);
        cam.transform.position = Vector3.Lerp(cam.transform.position, currentPose.position + sway, k);
        cam.transform.rotation = Quaternion.Slerp(cam.transform.rotation, look, k);
    }

    // ------------------------------------------------------------------ Interface

    void BuildUi()
    {
        var cgo = new GameObject("MenuVolk", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvas = cgo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10;
        var scaler = cgo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = .5f;
        var root = (RectTransform)cgo.transform;

        // assombrit la gauche (lisibilité) et les bords (vignette)
        veil = Img(root, "Voile", null, new Color(.03f, 0f, 0f, veilAlpha));   // nuit plus noire, teinte sang
        Stretch(veil.rectTransform, Vector2.zero, Vector2.one);
        var vignette = Img(root, "Vignette", Radial(true), new Color(0, 0, 0, .95f));
        Stretch(vignette.rectTransform, new Vector2(-.15f, -.15f), new Vector2(1.15f, 1.15f));
        var shade = Img(root, "Ombre", Gradient(true), new Color(0, 0, 0, .9f));
        Stretch(shade.rectTransform, new Vector2(0, 0), new Vector2(.5f, 1));
        flickerAt = Time.time + UnityEngine.Random.Range(flickerInterval.x, flickerInterval.y);

        logo = BuildLogo(root);

        mainPanel = Panel(root, "Principal");
        var list = new[]
        {
            ("Solo", (Action)(() => OpenLobby(Mode.Solo))),
            ("Héberger une partie", () => { NetSession.Instance?.HostOnline(); OpenLobby(Mode.Host); }),
            ("Rejoindre une partie", () => Show(joinPanel)),
            ("Options", () => Show(optionsPanel)),
            ("Quitter", Quit),
        };
        for (int i = 0; i < list.Length; i++)
            Link(mainPanel, list[i].Item1, new Vector2(110, 420 - i * 56), 32, list[i].Item2, TextAnchor.MiddleLeft);

        BuildJoin(root);
        BuildOptions(root);
        BuildLobby(root);

        status = Label(root, "Statut", "", new Vector2(110, 60), 22, DimColor, TextAnchor.LowerLeft, new Vector2(1200, 40));
        version = Label(root, "Version", "v" + Application.version, new Vector2(-40, 30), 20, DimColor, TextAnchor.LowerRight, new Vector2(300, 30));
        Anchor(version.rectTransform, new Vector2(1, 0));

        fade = Img(root, "Fondu", null, Color.black);
        Stretch(fade.rectTransform, Vector2.zero, Vector2.one);
    }

    RectTransform BuildLogo(RectTransform root)
    {
        var holder = new GameObject("Logo", typeof(RectTransform)).GetComponent<RectTransform>();
        holder.SetParent(root, false);
        Anchor(holder, new Vector2(0, 1));
        holder.anchoredPosition = new Vector2(95, -70);
        holder.sizeDelta = new Vector2(600, 220);

        // halo pâle : le noir du logo se lit sur la nuit
        var glow = Img(holder, "Halo", Radial(), new Color(.55f, .08f, .06f, .2f));   // lueur rouge sombre
        glow.rectTransform.anchorMin = glow.rectTransform.anchorMax = new Vector2(0, 1);
        glow.rectTransform.pivot = new Vector2(.5f, .5f);
        glow.rectTransform.anchoredPosition = new Vector2(190, -105);
        glow.rectTransform.sizeDelta = new Vector2(620, 360);

        var tex = Resources.Load<Texture2D>("Logo/Logo_V");
        float vHeight = 190f;
        if (tex != null)
        {
            var v = Img(holder, "V", Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(.5f, .5f), 100f), Color.white);
            v.preserveAspect = true;
            var rt = v.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0, 1);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(vHeight * tex.width / tex.height, vHeight);
        }
        // « olk » : même jeu de couches que le V (rouge, gris, puis noir devant)
        float x = (tex != null ? vHeight * tex.width / tex.height : 0f) - 18f;
        // « olk » rendu dans Blender avec les mêmes bords déchirés et couches que le V (VOLK/LOGO/olk_logo.py)
        var olk = Resources.Load<Texture2D>("Logo/Logo_olk");
        if (olk != null)
        {
            var o = Img(holder, "olk", Sprite.Create(olk, new Rect(0, 0, olk.width, olk.height), new Vector2(.5f, .5f), 100f), Color.white);
            var rt = o.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
            rt.pivot = Vector2.zero;
            float h = 128f;
            rt.sizeDelta = new Vector2(h * olk.width / olk.height, h);
            rt.anchoredPosition = new Vector2(x - 6f, -vHeight + 2f);
            return holder;
        }
        var layers = new[] { (new Vector2(9, -3), new Color(.8f, .08f, .09f)), (new Vector2(5, -2), new Color(.7f, .7f, .7f)), (Vector2.zero, new Color(.11f, .11f, .1f)) };
        foreach (var (off, col) in layers)
        {
            var t = Label(holder, "olk", "olk", Vector2.zero, 120, col, TextAnchor.LowerLeft, new Vector2(420, 170));
            t.font = logoFont;
            t.fontStyle = logoFont.name.Contains("Bold") || Resources.Load<Font>("Logo/olk") != null ? FontStyle.Normal : FontStyle.Bold;
            var rt = t.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0, 1);
            rt.anchoredPosition = new Vector2(x, -vHeight + 150) + off;
        }
        return holder;
    }

    void BuildJoin(RectTransform root)
    {
        joinPanel = Panel(root, "Rejoindre");
        Label(joinPanel, "Titre", "Rejoindre une partie", new Vector2(110, 560), 40, TextColor, TextAnchor.MiddleLeft, new Vector2(800, 60));
        Label(joinPanel, "LabelCode", "Code de la partie (donné par ton ami) :", new Vector2(110, 480), 24, DimColor, TextAnchor.MiddleLeft, new Vector2(800, 40));
        codeField = Field(joinPanel, new Vector2(110, 430), "ex. ABC123", 12);
        Link(joinPanel, "Rejoindre", new Vector2(110, 365), 30, () => NetSession.Instance?.JoinOnline(codeField.text), TextAnchor.MiddleLeft);
        Label(joinPanel, "LabelIp", "Ou sur le même réseau (adresse IP de l'hôte) :", new Vector2(110, 290), 22, DimColor, TextAnchor.MiddleLeft, new Vector2(800, 40));
        ipField = Field(joinPanel, new Vector2(110, 245), "192.168.1.10", 40);
        Link(joinPanel, "Rejoindre en local", new Vector2(110, 182), 26, () => NetSession.Instance?.JoinLan(ipField.text), TextAnchor.MiddleLeft);
        Link(joinPanel, "Retour", new Vector2(110, 120), 26, Back, TextAnchor.MiddleLeft);
    }

    void BuildOptions(RectTransform root)
    {
        optionsPanel = Panel(root, "Options");
        Label(optionsPanel, "Titre", "Options", new Vector2(110, 560), 40, TextColor, TextAnchor.MiddleLeft, new Vector2(800, 60));
        Label(optionsPanel, "LVol", "Volume", new Vector2(110, 480), 28, TextColor, TextAnchor.MiddleLeft, new Vector2(240, 40));
        var vol = SliderAt(optionsPanel, new Vector2(330, 480), 0f, 1f, GameSettings.Volume);
        var volValue = Label(optionsPanel, "VVol", "", new Vector2(760, 480), 24, DimColor, TextAnchor.MiddleLeft, new Vector2(160, 40));
        Label(optionsPanel, "LSouris", "Souris", new Vector2(110, 420), 28, TextColor, TextAnchor.MiddleLeft, new Vector2(240, 40));
        var sens = SliderAt(optionsPanel, new Vector2(330, 420), .2f, 3f, GameSettings.Sensitivity);
        var sensValue = Label(optionsPanel, "VSouris", "", new Vector2(760, 420), 24, DimColor, TextAnchor.MiddleLeft, new Vector2(160, 40));
        void Refresh() { volValue.text = Mathf.RoundToInt(vol.value * 100) + " %"; sensValue.text = sens.value.ToString("0.0") + " x"; }
        vol.onValueChanged.AddListener(v => { GameSettings.Volume = v; Refresh(); });
        sens.onValueChanged.AddListener(v => { GameSettings.Sensitivity = v; Refresh(); });
        Refresh();
        Label(optionsPanel, "Commandes",
            "ZQSD : bouger    Maj : courir    Espace : sauter    Ctrl / C : s'accroupir\n" +
            "F : lampe    E : interagir (maintenir pour les coffres)\n" +
            "1-4 / molette : choisir un objet    Clic gauche : utiliser    G : lâcher\n" +
            "Échap : menu pause",
            new Vector2(110, 300), 22, DimColor, TextAnchor.UpperLeft, new Vector2(1000, 160));
        Link(optionsPanel, "Retour", new Vector2(110, 120), 28, () => { PlayerPrefs.Save(); Back(); }, TextAnchor.MiddleLeft);
    }

    void BuildLobby(RectTransform root)
    {
        lobbyPanel = Panel(root, "Salon");
        var quit = Link(lobbyPanel, "Quitter", Vector2.zero, 26, Back, TextAnchor.MiddleLeft);
        Anchor((RectTransform)quit.transform, new Vector2(0, 1));
        ((RectTransform)quit.transform).anchoredPosition = new Vector2(60, -50);

        // têtes des personnages : nom + prêt
        for (int i = 0; i < 2; i++)
        {
            slotName[i] = Label(lobbyPanel, "Nom" + i, "", Vector2.zero, 34, TextColor, TextAnchor.MiddleCenter, new Vector2(420, 46));
            slotState[i] = Label(lobbyPanel, "Etat" + i, "", Vector2.zero, 28, Red, TextAnchor.MiddleCenter, new Vector2(420, 40));
            foreach (var t in new[] { slotName[i], slotState[i] }) { t.rectTransform.anchorMin = t.rectTransform.anchorMax = Vector2.zero; }
        }

        // colonne de droite
        var col = new GameObject("Choix", typeof(RectTransform)).GetComponent<RectTransform>();
        col.SetParent(lobbyPanel, false);
        Anchor(col, new Vector2(1, .5f));
        col.anchoredPosition = new Vector2(-330, 40);
        col.sizeDelta = new Vector2(520, 600);
        charLabel = Selector(col, "Personnage", 200, d => ChangeCharacter(d));
        mapLabel = Selector(col, "Map", 110, d => ChangeMap(d));

        inviteLink = Link(col, "Inviter un ami", new Vector2(0, 20), 28, ToggleInvite, TextAnchor.MiddleCenter);
        inviteLabel = inviteLink.label;
        readyLink = Link(col, "Prêt", new Vector2(0, 20), 30, ToggleReady, TextAnchor.MiddleCenter);
        readyLabel = readyLink.label;
        foreach (var l in new[] { inviteLink, readyLink }) Center((RectTransform)l.transform, new Vector2(0, 20), new Vector2(420, 54), true);

        codeBox = new GameObject("Code", typeof(RectTransform)).GetComponent<RectTransform>();
        codeBox.SetParent(col, false);
        Center(codeBox, new Vector2(0, -50), new Vector2(460, 80), false);
        codeText = Label(codeBox, "Texte", "", Vector2.zero, 24, TextColor, TextAnchor.MiddleCenter, new Vector2(460, 40));
        Center(codeText.rectTransform, new Vector2(0, 18), new Vector2(460, 40), false);
        var copy = Link(codeBox, "Copier le code", Vector2.zero, 22, () => GUIUtility.systemCopyBuffer = NetSession.JoinCode, TextAnchor.MiddleCenter);
        Center((RectTransform)copy.transform, new Vector2(-110, -22), new Vector2(220, 36), false);
        var lan = Link(codeBox, "Réseau local", Vector2.zero, 22, () => { NetSession.Instance?.Cancel(); NetSession.Instance?.HostLan(); }, TextAnchor.MiddleCenter);
        Center((RectTransform)lan.transform, new Vector2(110, -22), new Vector2(220, 36), false);
        codeBox.gameObject.SetActive(false);

        startLink = Link(col, "Commencer une partie", Vector2.zero, 34, StartGame, TextAnchor.MiddleCenter);
        startLabel = startLink.label;
        Center((RectTransform)startLink.transform, new Vector2(0, -210), new Vector2(440, 100), false);
        // fond du bouton : objet à part, derrière le texte (un seul Graphic par objet)
        var sbg = Img(col, "Fond_Commencer", null, new Color(.55f, .55f, .55f, .35f));
        sbg.raycastTarget = false;
        Center(sbg.rectTransform, new Vector2(0, -210), new Vector2(440, 100), false);
        sbg.transform.SetSiblingIndex(startLink.transform.GetSiblingIndex());
    }

    Text Selector(RectTransform parent, string name, float y, Action<int> change)
    {
        var l = Link(parent, "◀", Vector2.zero, 34, () => change(-1), TextAnchor.MiddleCenter);
        Center((RectTransform)l.transform, new Vector2(-210, y), new Vector2(60, 60), false);
        var r = Link(parent, "▶", Vector2.zero, 34, () => change(1), TextAnchor.MiddleCenter);
        Center((RectTransform)r.transform, new Vector2(210, y), new Vector2(60, 60), false);
        var t = Label(parent, name, "", Vector2.zero, 30, TextColor, TextAnchor.MiddleCenter, new Vector2(340, 50));
        Center(t.rectTransform, new Vector2(0, y), new Vector2(340, 50), false);
        return t;
    }

    // ------------------------------------------------------------------ Navigation

    void Show(RectTransform panel)
    {
        foreach (var p in new[] { mainPanel, joinPanel, optionsPanel, lobbyPanel }) p.gameObject.SetActive(p == panel);
        logo.gameObject.SetActive(panel != lobbyPanel);
        status.text = "";
        currentPose = panel == lobbyPanel && poseLobby != null ? poseLobby : poseMain;
        if (panel != lobbyPanel) ClearSlots();
    }

    void Back()
    {
        if (lobbyPanel.gameObject.activeSelf || joinPanel.gameObject.activeSelf) NetSession.Instance?.Cancel();
        Lobby.MyReady = false;
        Show(mainPanel);
    }

    void OpenLobby(Mode m)
    {
        mode = m;
        mapIndex = 0;
        Lobby.MyReady = false;
        codeBox.gameObject.SetActive(false);
        Show(lobbyPanel);
        RefreshLobbyLabels();
    }

    void ChangeCharacter(int d)
    {
        int n = CharacterAnim.Characters.Length;
        Lobby.MyCharacter = (Lobby.MyCharacter + d + n) % n;
        RefreshLobbyLabels();
        if (mode != Mode.Solo) NetSession.SendLobby();
    }

    void ChangeMap(int d)
    {
        if (mode == Mode.Guest) return;   // l'hôte choisit
        int n = Lobby.Maps.Length;
        mapIndex = (mapIndex + d + n) % n;
        RefreshLobbyLabels();
    }

    void ToggleInvite() => codeBox.gameObject.SetActive(!codeBox.gameObject.activeSelf);

    void ToggleReady()
    {
        Lobby.MyReady = !Lobby.MyReady;
        NetSession.SendLobby();
        RefreshLobbyLabels();
    }

    void RefreshLobbyLabels()
    {
        charLabel.text = CharacterAnim.Characters[Lobby.MyCharacter];
        var map = Lobby.Maps[mapIndex];
        bool locked = map.scene == null;
        mapLabel.text = locked ? map.name + "  (bientôt)" : map.name;
        mapLabel.color = locked ? DimColor : TextColor;
        inviteLink.gameObject.SetActive(mode == Mode.Host);
        readyLink.gameObject.SetActive(mode == Mode.Guest);
        readyLabel.text = Lobby.MyReady ? "Pas prêt" : "Prêt";
        startLink.gameObject.SetActive(mode != Mode.Guest);
    }

    void UpdateLobby()
    {
        bool partner = mode != Mode.Solo && NetSession.PartnerHere;
        if (mode == Mode.Guest && !NetSession.Listening) { status.text = "Connexion perdue."; Show(joinPanel); return; }

        // personnages : moi à gauche, l'ami à droite
        SetSlot(0, Lobby.MyCharacter);
        SetSlot(1, partner ? Lobby.PartnerCharacter : -1);
        for (int i = 0; i < 2; i++) PlaceHeadLabels(i, i == 0 ? (mode == Mode.Guest ? Lobby.MyReady : true) : (mode == Mode.Guest || Lobby.PartnerReady), i == 0 ? "Toi" : "Ton ami");   // l'hôte n'a pas de bouton Prêt

        bool locked = Lobby.Maps[mapIndex].scene == null;
        string code = NetSession.JoinCode;
        codeText.text = code != "" ? "Code de partie : " + code : (NetSession.Busy ? "Création de la partie..." : "Réseau local : donne ton adresse IP à ton ami");
        bool canStart = !locked && (mode == Mode.Solo || !partner || Lobby.PartnerReady);
        startLink.interactable = canStart;
        startLabel.color = canStart ? TextColor : DimColor;
        if (mode == Mode.Host) status.text = partner ? (Lobby.PartnerReady ? "Ton ami est prêt." : "Ton ami choisit son personnage...") : "En attente d'un ami... (tu peux aussi commencer seul)";
        else if (mode == Mode.Guest) status.text = "L'hôte lancera la partie quand tu seras prêt.";
        else status.text = locked ? "Cette map n'est pas encore disponible." : "";
    }

    void PlaceHeadLabels(int i, bool ready, string who)
    {
        var c = slots[i];
        bool on = c != null && cam != null;
        slotName[i].gameObject.SetActive(on); slotState[i].gameObject.SetActive(on);
        if (!on) return;
        Vector3 sp = cam.WorldToScreenPoint(c.transform.position + Vector3.up * 2.05f);
        float s = canvas.scaleFactor;
        if (sp.z < 0f) return;
        slotName[i].rectTransform.anchoredPosition = new Vector2(sp.x / s, sp.y / s + 36);
        slotState[i].rectTransform.anchoredPosition = new Vector2(sp.x / s, sp.y / s);
        slotName[i].text = who + " · " + CharacterAnim.Characters[slotChar[i]];
        slotState[i].text = ready ? "Prêt" : "Pas prêt";
        slotState[i].color = ready ? Green : Red;
    }

    void SetSlot(int i, int character)
    {
        if (slotChar[i] == character && (slots[i] != null || character < 0)) return;
        if (slots[i] != null) Destroy(slots[i].gameObject);
        slots[i] = null;
        slotChar[i] = character;
        if (character < 0 || poseLobby == null) return;
        var c = CharacterAnim.Spawn(character, null);
        if (c == null) return;
        // devant la caméra du salon, posés au sol
        Vector3 fwd = poseLobby.forward; fwd.y = 0; fwd.Normalize();
        Vector3 right = Vector3.Cross(Vector3.up, fwd);
        Vector3 p = poseLobby.position + fwd * 3.6f + right * (i == 0 ? -.75f : .75f);
        if (Physics.Raycast(p + Vector3.up * 2f, Vector3.down, out RaycastHit hit, 6f, ~0, QueryTriggerInteraction.Ignore)) p = hit.point;
        c.transform.SetPositionAndRotation(p, Quaternion.LookRotation(-fwd) * Quaternion.Euler(0, i == 0 ? 12 : -12, 0));
        c.AutoSpeed = false;
        c.SetLobby(true);
        c.Play(CharacterAnim.TYes);
        slots[i] = c;
    }

    void ClearSlots()
    {
        for (int i = 0; i < 2; i++) { if (slots[i] != null) Destroy(slots[i].gameObject); slots[i] = null; slotChar[i] = -1; }
    }

    // ------------------------------------------------------------------ Lancement

    void StartGame()
    {
        if (starting) return;
        var map = Lobby.Maps[mapIndex];
        if (map.scene == null) return;
        if (mode == Mode.Host && NetSession.PartnerHere)
        {
            if (!Lobby.PartnerReady) return;
            StartCoroutine(FadeOutThen(() =>
            {
                if (NetSession.PartnerHere && Lobby.PartnerReady) { NetSession.Instance.StartGame(); return; }
                // l'ami est parti ou n'est plus prêt pendant le fondu : retour au salon (sinon écran noir bloqué)
                starting = false;
                if (music != null) music.volume = musicVolume;
                StartCoroutine(Fade(1f, 0f, .5f));
            }));
            return;
        }
        if (mode == Mode.Host) NetSession.Instance?.Cancel();   // personne n'est venu : partie seule
        StartCoroutine(FadeOutThen(() => SceneManager.LoadScene(map.scene)));
    }

    IEnumerator FadeOutThen(Action then)
    {
        starting = true;
        SoundManager.Play2D(Sfx.ChaseSting, .7f);
        float v0 = music != null ? music.volume : 0f;
        for (float t = 0; t < 1.4f; t += Time.unscaledDeltaTime)
        {
            SetFade(t / 1.4f);
            if (music != null) music.volume = Mathf.Lerp(v0, 0f, t / 1.4f);
            yield return null;
        }
        SetFade(1f);
        PlayerPrefs.Save();
        then();
    }

    void Quit()
    {
        PlayerPrefs.Save();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    IEnumerator Fade(float from, float to, float d)
    {
        for (float t = 0; t < d; t += Time.unscaledDeltaTime) { SetFade(Mathf.Lerp(from, to, t / d)); yield return null; }
        SetFade(to);
    }

    void SetFade(float a)
    {
        var c = fade.color; c.a = a; fade.color = c;
        fade.raycastTarget = a > .01f;
    }

    // ------------------------------------------------------------------ Petits outils d'interface

    RectTransform Panel(RectTransform root, string name)
    {
        var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(root, false);
        Stretch(rt, Vector2.zero, Vector2.one);
        return rt;
    }

    Text Label(RectTransform parent, string name, string text, Vector2 pos, int size, Color color, TextAnchor align, Vector2 box)
    {
        var t = new GameObject(name, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
        t.rectTransform.SetParent(parent, false);
        t.rectTransform.anchorMin = t.rectTransform.anchorMax = Vector2.zero;
        t.rectTransform.pivot = new Vector2(align == TextAnchor.MiddleCenter || align == TextAnchor.UpperCenter ? .5f : (align == TextAnchor.LowerRight ? 1f : 0f), .5f);
        t.rectTransform.anchoredPosition = pos;
        t.rectTransform.sizeDelta = box;
        t.font = serif;
        t.fontSize = size;
        t.color = color;
        t.alignment = align;
        t.text = text;
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        var sh = t.gameObject.AddComponent<Shadow>();
        sh.effectColor = new Color(0, 0, 0, .8f);
        sh.effectDistance = new Vector2(2, -2);
        return t;
    }

    MenuLink Link(RectTransform parent, string text, Vector2 pos, int size, Action onClick, TextAnchor align)
    {
        var t = Label(parent, "Lien_" + text, text, pos, size, TextColor, align, new Vector2(Mathf.Max(80, text.Length * size * .6f + 30), size * 1.6f));
        t.raycastTarget = true;
        var link = t.gameObject.AddComponent<MenuLink>();
        link.label = t; link.normal = TextColor; link.hover = Red; link.onClick = onClick;
        t.gameObject.AddComponent<UiSound>();
        return link;
    }

    InputField Field(RectTransform parent, Vector2 pos, string placeholder, int max)
    {
        var go = DefaultControls.CreateInputField(new DefaultControls.Resources());
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = Vector2.zero;
        rt.pivot = new Vector2(0, .5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = new Vector2(420, 48);
        go.GetComponent<Image>().color = new Color(0, 0, 0, .55f);
        var f = go.GetComponent<InputField>();
        f.characterLimit = max;
        foreach (var t in go.GetComponentsInChildren<Text>(true))
        {
            t.font = serif; t.fontSize = 26;
            t.color = t.name == "Placeholder" ? DimColor : TextColor;
            if (t.name == "Placeholder") t.text = placeholder;
        }
        var ol = go.AddComponent<Outline>(); ol.effectColor = new Color(.7f, .7f, .7f, .5f);
        return f;
    }

    Slider SliderAt(RectTransform parent, Vector2 pos, float min, float max, float value)
    {
        var go = DefaultControls.CreateSlider(new DefaultControls.Resources());
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = Vector2.zero;
        rt.pivot = new Vector2(0, .5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = new Vector2(400, 20);
        foreach (var img in go.GetComponentsInChildren<Image>(true))
            img.color = img.name == "Fill" ? Red : img.name == "Handle" ? TextColor : new Color(1, 1, 1, .18f);
        var s = go.GetComponent<Slider>();
        s.minValue = min; s.maxValue = max; s.SetValueWithoutNotify(value);
        return s;
    }

    static Image Img(RectTransform parent, string name, Sprite sprite, Color color)
    {
        var i = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        i.rectTransform.SetParent(parent, false);
        i.sprite = sprite;
        i.color = color;
        i.raycastTarget = false;
        return i;
    }

    static void Stretch(RectTransform rt, Vector2 min, Vector2 max) { rt.anchorMin = min; rt.anchorMax = max; rt.offsetMin = rt.offsetMax = Vector2.zero; }
    static void Anchor(RectTransform rt, Vector2 a) { rt.anchorMin = rt.anchorMax = rt.pivot = a; }

    static void Center(RectTransform rt, Vector2 pos, Vector2 size, bool _)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(.5f, .5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    /// <summary>Dégradé horizontal (opaque à gauche → transparent) ou radial, créé en mémoire.</summary>
    static Sprite Gradient(bool horizontal)
    {
        var t = new Texture2D(256, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int x = 0; x < 256; x++) t.SetPixel(x, 0, new Color(0, 0, 0, Mathf.SmoothStep(1f, 0f, x / 255f)));
        t.Apply();
        return Sprite.Create(t, new Rect(0, 0, 256, 1), new Vector2(.5f, .5f));
    }

    static Sprite Radial(bool inverted = false)
    {
        const int n = 128;
        var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(n / 2f, n / 2f)) / (n / 2f);
                float a = Mathf.Clamp01(1f - d) * Mathf.Clamp01(1f - d);
                t.SetPixel(x, y, new Color(1, 1, 1, inverted ? Mathf.SmoothStep(0f, 1f, (d - .45f) / .55f) : a));
            }
        t.Apply();
        return Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(.5f, .5f));
    }
}

/// <summary>Lien texte du menu : s'éclaire en rouge au survol, comme dans Devour.</summary>
public class MenuLink : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
{
    public Text label;
    public Color normal, hover;
    public Action onClick;
    public bool interactable = true;

    public void OnPointerEnter(PointerEventData e) { if (interactable) label.color = hover; }
    public void OnPointerExit(PointerEventData e) { if (interactable) label.color = normal; }
    public void OnPointerClick(PointerEventData e)
    {
        if (!interactable) return;
        label.color = normal;
        onClick?.Invoke();
    }
}
