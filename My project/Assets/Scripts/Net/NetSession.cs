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
    bool lobbyOpen;   // menu : le salon à 2 joueurs est affiché (bouton « En ligne »)
    /// <summary>Menu pause : au prochain menu principal, le salon en ligne s'ouvre tout de suite.</summary>
    public static bool OpenLobbyOnMenu;
    string autoMode, codeFile;
    bool autoBot;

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
        // Pas de 3e joueur, et pas d'arrivée en cours de partie (les mondes ne seraient pas les mêmes)
        nm.ConnectionApprovalCallback = (req, res) =>
            res.Approved = nm.ConnectedClientsIds.Count < 2 && !Net.Active;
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
        if (s.name == MenuScene) { lobbyOpen = OpenLobbyOnMenu; OpenLobbyOnMenu = false; }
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

    void OnGUI()
    {
        if (nm == null) return;
        bool inMenu = SceneManager.GetActiveScene().name == MenuScene;
        if (!inMenu && (Cursor.lockState == CursorLockMode.Locked || !nm.IsListening)) return;

        GUI.skin.label.fontSize = GUI.skin.button.fontSize = GUI.skin.textField.fontSize = 16;
        // Menu principal : un bouton « En ligne » ouvre le salon (il reste ouvert tant qu'on est connecté)
        if (inMenu && !lobbyOpen && !nm.IsListening)
        {
            if (GUI.Button(new Rect(12, 12, 220, 40), "En ligne (2 joueurs)")) lobbyOpen = true;
            return;
        }
        GUILayout.BeginArea(new Rect(12, 12, 320, 360), GUI.skin.box);
        GUILayout.Label("<b>Coop à 2 joueurs</b>", new GUIStyle(GUI.skin.label) { richText = true });
        if (busy) GUILayout.Label("Connexion au serveur...");
        else if (!nm.IsListening)
        {
            if (GUILayout.Button("Héberger en ligne")) Online(true);
            GUILayout.Label("Code de l'hôte :");
            code = GUILayout.TextField(code, 12);
            if (GUILayout.Button("Rejoindre avec le code")) { retries = 0; Online(false); }
            GUILayout.Space(6);
            GUILayout.Label("Réseau local (même box) :");
            address = GUILayout.TextField(address);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Héberger")) Lan(true);
            if (GUILayout.Button("Rejoindre")) Lan(false);
            GUILayout.EndHorizontal();
            if (inMenu && GUILayout.Button("Fermer")) lobbyOpen = false;
        }
        else
        {
            if (nm.IsServer && joinCode != "")
            {
                GUILayout.Label("Code de partie : " + joinCode);
                if (GUILayout.Button("Copier le code")) GUIUtility.systemCopyBuffer = joinCode;
            }
            GUILayout.Label(Net.Active ? (partnerHere ? "En partie à deux." : "Seul (l'autre est parti).") : status);
            if (inMenu && nm.IsServer && partnerHere && GUILayout.Button("Lancer la partie à deux")) Launch();
            if (GUILayout.Button(inMenu ? "Annuler" : "Quitter la partie")) QuitCoop(inMenu);
        }
        if (!nm.IsListening && status != "") GUILayout.Label(status);
        GUILayout.EndArea();
    }

    void QuitCoop(bool inMenu)
    {
        Leave();
        if (!inMenu) { PlayerController.LockCursor(false); SceneManager.LoadScene(MenuScene); }
    }
}
