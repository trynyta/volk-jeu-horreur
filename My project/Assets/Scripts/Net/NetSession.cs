using System;
using System.IO;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Connexion coop à 2 joueurs, gardée d'une scène à l'autre. Salon dans le menu :
/// - « Héberger en ligne » : code de partie Unity Relay (marche entre deux réseaux / box différents) ;
/// - « Rejoindre » avec le code ; ou adresse IP pour un réseau local ;
/// - l'hôte lance : même graine envoyée aux deux PC, puis les deux chargent la maison.
/// Netcode for GameObjects sert seulement de tuyau (messages nommés) : la logique est dans NetGame.
/// Test sans fenêtre : -netauto host|join [-netip 127.0.0.1] [-netcodefile chemin] [-netbot].
/// </summary>
public class NetSession : MonoBehaviour
{
    public static NetSession Instance { get; private set; }

    const ushort Port = 7777;
    const string GameScene = "Maison";
    const string MenuScene = "Menu";

    NetworkManager nm;
    UnityTransport transport;
    string code = "", joinCode = "", status = "", address = "127.0.0.1";
    bool busy, partnerHere;
    /// <summary>Menu pause : au prochain menu principal, le salon en ligne s'ouvre tout de suite.</summary>
    public static bool OpenLobbyOnMenu;
    string autoMode, codeFile;
    bool autoBot;

    // ---- Pilotage par le menu (VolkMenu) ----
    public static bool Busy => Instance != null && Instance.busy;
    public static bool Listening => Instance != null && Instance.nm != null && Instance.nm.IsListening;
    public static bool IsServer => Listening && Instance.nm.IsServer;
    public static bool PartnerHere => Instance != null && Instance.partnerHere;
    public static string Status => Instance != null ? Instance.status : "";
    public static string JoinCode => Instance != null ? Instance.joinCode : "";
    public void HostOnline() { retries = 0; Online(true); }
    public void JoinOnline(string c) { code = c ?? ""; retries = 0; Online(false); }
    public void HostLan() => Lan(true);
    public void JoinLan(string ip) { address = string.IsNullOrWhiteSpace(ip) ? "127.0.0.1" : ip.Trim(); Lan(false); }
    public void Cancel() => Leave();
    /// <summary>Hôte : lance la partie à deux (l'invité doit être prêt).</summary>
    public void StartGame() => Launch();

    /// <summary>Salon : envoie mon personnage et si je suis prêt à l'autre joueur.</summary>
    public static void SendLobby()
    {
        using var w = new FastBufferWriter(16, Allocator.Temp);
        w.WriteValueSafe(Lobby.MyCharacter);
        w.WriteValueSafe(Lobby.MyReady);
        Send("lobby", w, NetworkDelivery.ReliableSequenced);
    }

    /// <summary>Connecté à l'autre joueur (salon ou partie).</summary>
    public static bool Connected => Instance != null && Instance.nm != null && Instance.nm.IsListening && Instance.partnerHere;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (Instance != null) return;
        var go = new GameObject("NetSession");
        DontDestroyOnLoad(go);
        go.AddComponent<NetSession>();
    }

    void Awake()
    {
        Instance = this;
        Net.SendSound = RelaySound;
        GameManager.ReturningToMenu += Leave;
        var args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length; i++)
        {
            string next = i + 1 < args.Length ? args[i + 1] : "";
            if (args[i] == "-netauto") autoMode = next;
            if (args[i] == "-netip") address = next;
            if (args[i] == "-netcodefile") codeFile = next;
            if (args[i] == "-netbot") autoBot = true;
            if (args[i] == "-netdowntest") downTest = true;
            if (args[i] == "-netshot") shotPath = next;
        }
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDestroy()
    {
        GameManager.ReturningToMenu -= Leave;
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    void Start()
    {
        Application.runInBackground = true;   // l'autre PC continue même si cette fenêtre n'a pas le focus
        transport = gameObject.AddComponent<UnityTransport>();
        nm = gameObject.AddComponent<NetworkManager>();
        nm.NetworkConfig = new NetworkConfig
        {
            NetworkTransport = transport,
            EnableSceneManagement = false,
            ConnectionApproval = true
        };
        // Pas de 3e joueur, pas d'arrivée en cours de partie (ni après le départ de l'autre : Net.Active repasse à faux),
        // et même version des deux côtés (les objets sont numérotés d'après la scène)
        nm.NetworkConfig.ConnectionData = System.Text.Encoding.UTF8.GetBytes(Application.version);
        nm.ConnectionApprovalCallback = (req, res) =>
            res.Approved = nm.ConnectedClientsIds.Count < 2 && !Net.Active && SceneManager.GetActiveScene().name == MenuScene
                           && System.Text.Encoding.UTF8.GetString(req.Payload ?? new byte[0]) == Application.version;
        nm.OnClientConnectedCallback += OnConnected;
        nm.OnClientDisconnectCallback += OnDisconnected;
        nm.OnTransportFailure += TransportFailed;
        transport.MaxConnectAttempts = 10;   // ~10 s par essai, puis nouvel essai automatique (invité)

        if (autoMode == "host") { if (codeFile != null) Online(true); else Lan(true); }
        if (autoMode == "join") StartCoroutine(AutoJoin());
    }

    System.Collections.IEnumerator AutoJoin()
    {
        yield return new WaitForSecondsRealtime(2f);
        if (codeFile == null) { Lan(false); yield break; }
        while (!File.Exists(codeFile)) yield return new WaitForSecondsRealtime(.5f);
        yield return new WaitForSecondsRealtime(.5f);
        code = File.ReadAllText(codeFile).Trim();
        Online(false);
    }

    // ------------------------------------------------------------------ Connexion

    void Lan(bool host)
    {
        joinCode = status = "";
        transport.UseWebSockets = false;
        transport.SetConnectionData(address.Trim(), Port, "0.0.0.0");
        StartNet(host);
    }

    /// <summary>Par les serveurs Relay d'Unity : aucun port à ouvrir, marche entre deux box différentes.</summary>
    async void Online(bool host)
    {
        if (!host && code.Trim() == "") { status = "Entre le code de l'hôte."; return; }
        busy = true;
        joinCode = status = "";
        try
        {
            // test sur un seul PC : un profil par instance, sinon les deux ont la même identité Unity
            var opts = new InitializationOptions();
            if (autoMode != null) opts.SetProfile(autoMode);
            if (UnityServices.State != ServicesInitializationState.Initialized) await UnityServices.InitializeAsync(opts);
            if (!AuthenticationService.Instance.IsSignedIn) await AuthenticationService.Instance.SignInAnonymouslyAsync();
            transport.UseWebSockets = true;   // Relay par WebSocket (TCP) : passe mieux les pare-feu et box que l'UDP
            if (host)
            {
                Allocation a = await RelayService.Instance.CreateAllocationAsync(1);
                string c = await RelayService.Instance.GetJoinCodeAsync(a.AllocationId);
                if (this == null) return;
                transport.SetRelayServerData(a.ToRelayServerData("wss"));
                if (!StartNet(true)) return;
                joinCode = c;   // code donné seulement quand l'hôte écoute vraiment
                if (codeFile != null) File.WriteAllText(codeFile, joinCode);
                Debug.Log($"[Net] Relay prêt (hôte, code {joinCode})");
                return;
            }
            else
            {
                JoinAllocation a = await RelayService.Instance.JoinAllocationAsync(code.Trim().ToUpperInvariant());
                if (this == null) return;
                transport.SetRelayServerData(a.ToRelayServerData("wss"));
            }
            Debug.Log("[Net] Relay prêt (invité)");
            StartNet(false);
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            status = "Échec : " + e.Message;
        }
        finally { busy = false; }
    }

    bool StartNet(bool host)
    {
        if (!(host ? nm.StartHost() : nm.StartClient()))
        {
            status = "Connexion impossible.";
            return false;
        }
        var cmm = nm.CustomMessagingManager;
        cmm.RegisterNamedMessageHandler("start", (s, r) => { r.ReadValueSafe(out int seed); Begin(seed); });
        cmm.RegisterNamedMessageHandler("act", (s, r) => { if (nm.IsServer) NetGame.Enqueue(NetAction.Read(r)); });
        cmm.RegisterNamedMessageHandler("do", (s, r) => { if (!nm.IsServer) NetGame.Enqueue(NetAction.Read(r)); });
        cmm.RegisterNamedMessageHandler("pose", (s, r) => NetGame.OnPose(r));
        cmm.RegisterNamedMessageHandler("lobby", (s, r) =>
        {
            r.ReadValueSafe(out int ch); r.ReadValueSafe(out bool ready);
            Lobby.PartnerCharacter = Mathf.Clamp(ch, 0, CharacterAnim.Characters.Length - 1); Lobby.PartnerReady = ready;
        });
        cmm.RegisterNamedMessageHandler("snap", (s, r) => NetGame.OnSnapshot(r));
        cmm.RegisterNamedMessageHandler("noise", (s, r) => NetGame.OnNoise(r));
        cmm.RegisterNamedMessageHandler("snd", (s, r) =>
        {
            r.ReadValueSafe(out int id); r.ReadValueSafe(out Vector3 p); r.ReadValueSafe(out float v); r.ReadValueSafe(out float d);
            SoundManager.Play((Sfx)id, p, v, d);
        });
        status = host ? "En attente de l'autre joueur..." : "Connexion...";
        return true;
    }

    int retries;

    /// <summary>Réseau perdu (Relay injoignable...) : on coupe proprement au lieu de rester bloqué.</summary>
    void TransportFailed()
    {
        Debug.Log("[Net] Échec du transport");
        bool inGame = Net.Active;
        partnerHere = false;
        Net.Active = false;
        if (inGame && NetGame.Instance != null) NetGame.Instance.PartnerLeft();
        joinCode = "";
        if (nm.IsListening) nm.Shutdown();
        status = "Connexion perdue. Réessaie (Héberger ou Rejoindre).";
    }

    System.Collections.IEnumerator Retry()
    {
        yield return new WaitForSecondsRealtime(1f);   // laisse le temps à l'arrêt du réseau
        Online(false);
    }

    void OnConnected(ulong id)
    {
        if (nm.IsServer && id == NetworkManager.ServerClientId) return;   // l'hôte lui-même
        partnerHere = true;
        Lobby.PartnerReady = false;
        SendLobby();   // l'autre voit tout de suite mon personnage
        Debug.Log("[Net] Autre joueur connecté");
        status = nm.IsServer ? "L'autre joueur est là !" : "Connecté. L'hôte va lancer la partie.";
        if (autoMode == "host" && nm.IsServer) Launch();
    }

    void OnDisconnected(ulong id)
    {
        if (nm.IsServer && id == NetworkManager.ServerClientId) return;
        bool inGame = Net.Active, wasConnected = partnerHere;
        Debug.Log($"[Net] Déconnexion ({nm.DisconnectReason})");
        partnerHere = false;
        if (!nm.IsServer) nm.Shutdown();
        status = "L'autre joueur s'est déconnecté.";
        // invité jamais arrivé chez l'hôte (paquet perdu, hôte pas encore prêt) : on réessaie tout seul
        if (!nm.IsServer && !inGame && !wasConnected && code.Trim() != "" && retries < 3)
        {
            retries++;
            status = $"Pas de réponse de l'hôte, nouvel essai ({retries}/3)...";
            StartCoroutine(Retry());
        }
        if (inGame && NetGame.Instance != null) NetGame.Instance.PartnerLeft();
        Net.Active = false;
    }

    /// <summary>Hôte : lance la partie pour les deux.</summary>
    void Launch()
    {
        if (!nm.IsServer || !partnerHere) return;
        if (!Lobby.PartnerReady && autoMode == null) { status = "L'autre joueur n'est pas prêt."; return; }
        int seed = Environment.TickCount;
        using (var w = new FastBufferWriter(8, Allocator.Temp))
        {
            w.WriteValueSafe(seed);
            Send("start", w, NetworkDelivery.ReliableSequenced);
        }
        Begin(seed);
    }

    void Begin(int seed)
    {
        GameRandom.InitState(seed);
        Net.IsHost = nm.IsServer;
        Net.Active = true;
        NetGame.ClearQueue();
        Debug.Log($"[Net] Lancement de la partie coop ({(Net.IsHost ? "hôte" : "invité")}), graine {seed}");
        SceneManager.LoadScene(GameScene);
    }

    /// <summary>Fin de partie ou départ : on coupe la liaison (il faudra réhéberger pour rejouer).</summary>
    void Leave()
    {
        Net.Active = false;
        partnerHere = false;
        NetGame.ClearQueue();
        if (nm != null && nm.IsListening) nm.Shutdown();
        joinCode = "";
        status = "";
    }

    void OnSceneLoaded(Scene s, LoadSceneMode m)
    {
        if (s.name == MenuScene && Net.Active) Leave();
        if (s.name == GameScene && autoBot)
        {
            PlaythroughBot.Invincible = true;
            PlaythroughBot.TimeScale = 1f;   // les deux PC au même rythme
            PlaythroughBot.ReportPath = Path.Combine(Application.persistentDataPath, $"partie_bot_{(Net.IsHost ? "hote" : "invite")}.txt");
            PlaythroughBot.Launch();
        }
        if (s.name == GameScene && downTest && Net.IsHost) StartCoroutine(DownTest());
        if (s.name == GameScene && shotPath != null) StartCoroutine(Shot());
    }

    bool downTest;
    string shotPath;

    /// <summary>Test (-netshot fichier.png) : se tourne vers l'autre joueur et prend une capture.</summary>
    System.Collections.IEnumerator Shot()
    {
        yield return new WaitForSeconds(8f);
        foreach (var pc in FindObjectsByType<PlayerController>(FindObjectsSortMode.None))
            if (pc.IsProxy && PlayerController.Local != null)
            {
                var me = PlayerController.Local.transform;
                Vector3 d = pc.transform.position - me.position; d.y = 0;
                me.rotation = Quaternion.LookRotation(d);
            }
        yield return new WaitForSeconds(.5f);
        ScreenCapture.CaptureScreenshot(shotPath);
        Debug.Log("[Net] Capture " + shotPath);
    }

    /// <summary>Test sans fenêtre (-netdowntest) : à terre, relevé, mort au bout du délai, puis les deux à terre = partie perdue.</summary>
    System.Collections.IEnumerator DownTest()
    {
        yield return new WaitForSeconds(15f);
        Debug.Log("[DOWNTEST] invité à terre"); NetGame.World(new NetAction { type = NetAction.Caught, n = 1 });
        yield return new WaitForSeconds(3f);
        Debug.Log("[DOWNTEST] relevé"); NetGame.Act(new NetAction { type = NetAction.Revive, n = 1 });
        yield return new WaitForSeconds(3f);
        Debug.Log("[DOWNTEST] invité à terre, on attend le délai"); NetGame.World(new NetAction { type = NetAction.Caught, n = 1 });
        yield return new WaitForSeconds(NetGame.ReviveDelay + 3f);
        Debug.Log("[DOWNTEST] hôte à terre → partie perdue"); NetGame.World(new NetAction { type = NetAction.Caught, n = 0 });
    }

    // ------------------------------------------------------------------ Envoi

    /// <summary>Envoie un message à l'autre PC.</summary>
    public static void Send(string msg, FastBufferWriter w, NetworkDelivery delivery)
    {
        var nm = Instance != null ? Instance.nm : null;
        if (nm == null || !nm.IsListening || !Instance.partnerHere) return;
        if (nm.IsServer)
        {
            foreach (ulong id in nm.ConnectedClientsIds)
                if (id != NetworkManager.ServerClientId) nm.CustomMessagingManager.SendNamedMessage(msg, id, w, delivery);
        }
        else nm.CustomMessagingManager.SendNamedMessage(msg, NetworkManager.ServerClientId, w, delivery);
    }

    public static void SendAction(string msg, NetAction a, bool toHost)
    {
        using var w = new FastBufferWriter(64, Allocator.Temp);
        a.Write(w);
        Send(msg, w, NetworkDelivery.ReliableSequenced);
    }

    static void RelaySound(Sfx id, Vector3 p, float volume, float maxDistance)
    {
        using var w = new FastBufferWriter(32, Allocator.Temp);
        w.WriteValueSafe((int)id); w.WriteValueSafe(p); w.WriteValueSafe(volume); w.WriteValueSafe(maxDistance);
        Send("snd", w, NetworkDelivery.Unreliable);
    }

    // ------------------------------------------------------------------ Salon (menu) et état (jeu, Échap)

    /// <summary>En partie, menu pause ouvert : petit panneau coop (code, état, quitter). Le menu a son propre salon (VolkMenu).</summary>
    void OnGUI()
    {
        if (nm == null || !nm.IsListening || Cursor.lockState == CursorLockMode.Locked) return;
        if (SceneManager.GetActiveScene().name == MenuScene) return;

        GUI.skin.label.fontSize = GUI.skin.button.fontSize = 16;
        GUILayout.BeginArea(new Rect(12, 12, 320, 360), GUI.skin.box);
        GUILayout.Label("<b>Coop à 2 joueurs</b>", new GUIStyle(GUI.skin.label) { richText = true });
        if (nm.IsServer && joinCode != "")
        {
            GUILayout.Label("Code de partie : " + joinCode);
            if (GUILayout.Button("Copier le code")) GUIUtility.systemCopyBuffer = joinCode;
        }
        GUILayout.Label(Net.Active ? (partnerHere ? "En partie à deux." : "Seul (l'autre est parti).") : status);
        if (GUILayout.Button("Quitter la partie")) QuitCoop();
        GUILayout.EndArea();
    }

    void QuitCoop()
    {
        Leave();
        PlayerController.LockCursor(false);
        SceneManager.LoadScene(MenuScene);
    }
}
