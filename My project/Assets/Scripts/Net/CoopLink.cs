using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Collections;
using UnityEngine;

/// <summary>
/// Base coop 2 joueurs : héberger / rejoindre (Échap), et voir l'autre bouger avec sa lampe.
/// S'installe seul dans la scène de jeu, rien à poser dans l'éditeur.
/// shortcut: IP directe (même PC ou réseau local) et messages bruts ; passer à Relay et aux
/// NetworkObject quand portes, objets et monstre seront synchronisés.
/// Joueur attrapé (consignes, coop) : à terre au lieu de mourir. Le coéquipier le relève en restant
/// près de lui avec E maintenu. Personne ne le relève avant le délai = mort ; les 2 à terre = partie perdue.
/// </summary>
public class CoopLink : MonoBehaviour
{
    const string Msg = "pose";
    const string MsgRevive = "relever";

    [Header("Joueur à terre (valeurs à régler en test)")]
    [SerializeField] float downDelay = 30f;      // secondes pour être relevé avant de mourir
    [SerializeField] float reviveTime = 3f;      // E maintenu près du coéquipier
    [SerializeField] float reviveRange = 1.8f;   // distance max pour relever

    static CoopLink instance;
    /// <summary>Le joueur local est à terre (le monstre l'ignore).</summary>
    public static bool LocalDown => instance != null && instance.down;

    bool down, otherDown;
    float downTimer, reviveProgress;
    Monster downedBy;
    bool OtherPresent => ghost != null && ghost.gameObject.activeSelf && net != null && (net.IsServer || net.IsConnectedClient);

    /// <summary>Appelé par GameManager quand le monstre attrape le joueur. Vrai si la coop prend le relais (à terre).</summary>
    public static bool TryKnockDown(Monster monster)
    {
        var c = instance;
        if (c == null || !c.OtherPresent) return false;
        if (c.down) return true;
        if (c.otherDown) { c.Die(monster); return true; }   // les 2 à terre = partie perdue
        c.down = true;
        c.downTimer = c.downDelay;
        c.downedBy = monster;
        c.player.CanMove = false;
        SoundManager.Play2D(Sfx.PlayerCaught, .7f);
        HUD.Message("Tu es à terre ! Ton coéquipier doit te relever.", 3f);
        return true;
    }
    const ushort Port = 7777;
    const float SendInterval = 0.05f;

    NetworkManager net;
    UnityTransport transport;
    PlayerController player;
    Flashlight lamp;
    Transform ghost, ghostBody;
    Light ghostLamp;
    Vector3 targetPos;
    Quaternion targetBody, targetEye;
    string address = "127.0.0.1";
    float timer;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += (s, m) => Attach();
        Attach();
    }

    static void Attach()
    {
        var p = FindAnyObjectByType<PlayerController>();
        if (p != null && FindAnyObjectByType<CoopLink>() == null)
            new GameObject("Coop").AddComponent<CoopLink>().player = p;
    }

    void Awake() => instance = this;

    void Start()
    {
        Application.runInBackground = true;
        lamp = player.GetComponentInChildren<Flashlight>();
        transport = gameObject.AddComponent<UnityTransport>();
        net = gameObject.AddComponent<NetworkManager>();
        net.NetworkConfig = new NetworkConfig
        {
            NetworkTransport = transport,
            EnableSceneManagement = false,
            ConnectionApproval = true
        };
        net.ConnectionApprovalCallback = (req, res) =>
            res.Approved = net.ConnectedClientsIds.Count < 2;
        net.OnClientDisconnectCallback += _ => OtherLeft();
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
        if (net != null) net.Shutdown();
    }

    void OtherLeft()
    {
        if (ghost != null) ghost.gameObject.SetActive(false);
        otherDown = false;
        if (down) Die(downedBy);   // plus personne pour le relever
    }

    void Die(Monster monster)
    {
        down = false;
        HUD.Objective(string.Empty);
        if (GameManager.Instance != null) GameManager.Instance.Die(monster);
    }

    void GetUp()
    {
        if (!down) return;
        down = false;
        player.CanMove = true;
        HUD.Objective(string.Empty);
        HUD.Message("Ton coéquipier t'a relevé.", 2f);
    }

    void LateUpdate()
    {
        if (!down || Camera.main == null) return;
        // Vue au ras du sol, penchée sur le côté (le contrôleur la remonte à chaque image)
        var cam = Camera.main.transform;
        var p = cam.localPosition; p.y = 0.3f; cam.localPosition = p;
        cam.localRotation = Quaternion.Euler(cam.localEulerAngles.x, 0f, 25f);
    }

    void UpdateDown()
    {
        if (down)
        {
            if (GameManager.Instance != null && GameManager.Instance.IsGameOver) { down = false; return; }
            downTimer -= Time.deltaTime;
            HUD.Objective("À terre : ton coéquipier a " + Mathf.CeilToInt(Mathf.Max(0f, downTimer)) + " s pour te relever");
            if (downTimer <= 0f) Die(downedBy);
            return;
        }

        // Relever le coéquipier à terre : rester près de lui avec E maintenu
        bool near = otherDown && OtherPresent && player.CanMove
            && (ghost.position - player.transform.position).sqrMagnitude <= reviveRange * reviveRange;
        if (!near) { if (reviveProgress > 0f) HUD.Prompt(string.Empty); reviveProgress = 0f; return; }
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb != null && kb.eKey.isPressed && GameInput.Allowed) reviveProgress += Time.deltaTime;
        else reviveProgress = 0f;
        HUD.Prompt(reviveProgress > 0f
            ? "Tu relèves ton coéquipier... " + Mathf.RoundToInt(100f * reviveProgress / reviveTime) + " %"
            : "Maintiens [E] pour relever ton coéquipier");
        if (reviveProgress < reviveTime) return;
        reviveProgress = 0f;
        otherDown = false;
        HUD.Prompt(string.Empty);
        using var w = new FastBufferWriter(4, Allocator.Temp);
        foreach (ulong id in net.IsServer ? net.ConnectedClientsIds : new[] { NetworkManager.ServerClientId })
            if (id != net.LocalClientId)
                net.CustomMessagingManager.SendNamedMessage(MsgRevive, id, w, NetworkDelivery.Reliable);
    }

    void OnGUI()
    {
        if (net == null || Cursor.lockState == CursorLockMode.Locked) return;
        GUILayout.BeginArea(new Rect(10, 10, 220, 160), GUI.skin.box);
        if (!net.IsListening)
        {
            if (GUILayout.Button("Héberger")) Begin(true);
            address = GUILayout.TextField(address);
            if (GUILayout.Button("Rejoindre")) Begin(false);
        }
        else
        {
            GUILayout.Label(net.IsServer ? "Hôte : " + net.ConnectedClientsIds.Count + "/2"
                : net.IsConnectedClient ? "Connecté" : "Connexion...");
            if (GUILayout.Button("Quitter la partie coop"))
            {
                net.Shutdown();
                OtherLeft();
            }
        }
        GUILayout.EndArea();
    }

    void Begin(bool host)
    {
        transport.SetConnectionData(address.Trim(), Port, "0.0.0.0");
        if (!(host ? net.StartHost() : net.StartClient()))
        {
            HUD.Message("Connexion impossible.");
            return;
        }
        net.CustomMessagingManager.RegisterNamedMessageHandler(Msg, Receive);
        net.CustomMessagingManager.RegisterNamedMessageHandler(MsgRevive, (s, r) => GetUp());
    }

    void Update()
    {
        if (ghost != null)
        {
            float k = 1f - Mathf.Exp(-15f * Time.deltaTime);
            ghost.position = Vector3.Lerp(ghost.position, targetPos, k);
            ghost.rotation = Quaternion.Slerp(ghost.rotation, targetBody, k);
            ghostLamp.transform.rotation = Quaternion.Slerp(ghostLamp.transform.rotation, targetEye, k);
        }

        if (net == null || !net.IsConnectedClient && !net.IsServer) return;
        UpdateDown();
        timer += Time.unscaledDeltaTime;
        if (timer < SendInterval) return;
        timer = 0f;

        Transform eye = Camera.main != null ? Camera.main.transform : player.transform;
        using var w = new FastBufferWriter(64, Allocator.Temp);
        w.WriteValueSafe(player.transform.position);
        w.WriteValueSafe(player.transform.rotation);
        w.WriteValueSafe(eye.rotation);
        w.WriteValueSafe(lamp != null && lamp.IsOn);
        w.WriteValueSafe(down);
        foreach (ulong id in net.IsServer ? net.ConnectedClientsIds : new[] { NetworkManager.ServerClientId })
            if (id != net.LocalClientId)
                net.CustomMessagingManager.SendNamedMessage(Msg, id, w, NetworkDelivery.UnreliableSequenced);
    }

    void Receive(ulong sender, FastBufferReader r)
    {
        r.ReadValueSafe(out targetPos);
        r.ReadValueSafe(out targetBody);
        r.ReadValueSafe(out targetEye);
        r.ReadValueSafe(out bool lit);
        r.ReadValueSafe(out bool remoteDown);
        if (ghost == null) CreateGhost();
        if (!ghost.gameObject.activeSelf || (ghost.position - targetPos).sqrMagnitude > 9f) ghost.position = targetPos;
        ghost.gameObject.SetActive(true);
        ghostLamp.enabled = lit;

        if (remoteDown != otherDown)
        {
            otherDown = remoteDown;
            ghostBody.localPosition = remoteDown ? Vector3.up * 0.22f : Vector3.up * 0.63f;
            ghostBody.localRotation = remoteDown ? Quaternion.Euler(90f, 0f, 0f) : Quaternion.identity;
            if (remoteDown) HUD.Message("Ton coéquipier est à terre ! Va le relever.", 3f);
            if (remoteDown && down) Die(downedBy);   // les 2 à terre = partie perdue
        }
    }

    void CreateGhost()
    {
        ghost = new GameObject("AutreJoueur").transform;
        var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        Destroy(body.GetComponent<Collider>());
        body.transform.SetParent(ghost, false);
        body.transform.localPosition = Vector3.up * 0.63f;
        body.transform.localScale = new Vector3(0.42f, 0.63f, 0.42f);
        ghostBody = body.transform;

        ghostLamp = new GameObject("Lampe").AddComponent<Light>();
        ghostLamp.transform.SetParent(ghost, false);
        ghostLamp.transform.localPosition = new Vector3(0f, 1.1f, 0.25f);
        var mine = lamp != null ? lamp.GetComponentInChildren<Light>() : null;
        ghostLamp.type = LightType.Spot;
        ghostLamp.range = mine != null ? mine.range : 15f;
        ghostLamp.spotAngle = mine != null ? mine.spotAngle : 50f;
        ghostLamp.intensity = mine != null ? mine.intensity : 20f;
        if (mine != null) ghostLamp.color = mine.color;
    }
}
