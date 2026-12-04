using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using Unity.Collections;
using UnityEngine;

/// <summary>
/// Base coop 2 joueurs : héberger / rejoindre (Échap), et voir l'autre bouger avec sa lampe.
/// S'installe seul dans la scène de jeu, rien à poser dans l'éditeur.
/// shortcut: IP directe (même PC ou réseau local) et messages bruts ; passer à Relay et aux
/// NetworkObject quand portes, objets et monstre seront synchronisés.
/// </summary>
public class CoopLink : MonoBehaviour
{
    const string Msg = "pose";
    const ushort Port = 7777;
    const float SendInterval = 0.05f;

    NetworkManager net;
    UnityTransport transport;
    PlayerController player;
    Flashlight lamp;
    Transform ghost;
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
        net.OnClientDisconnectCallback += _ => { if (ghost != null) ghost.gameObject.SetActive(false); };
    }

    void OnDestroy()
    {
        if (net != null) net.Shutdown();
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
                if (ghost != null) ghost.gameObject.SetActive(false);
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
        timer += Time.unscaledDeltaTime;
        if (timer < SendInterval) return;
        timer = 0f;

        Transform eye = Camera.main != null ? Camera.main.transform : player.transform;
        using var w = new FastBufferWriter(64, Allocator.Temp);
        w.WriteValueSafe(player.transform.position);
        w.WriteValueSafe(player.transform.rotation);
        w.WriteValueSafe(eye.rotation);
        w.WriteValueSafe(lamp != null && lamp.IsOn);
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
        if (ghost == null) CreateGhost();
        if (!ghost.gameObject.activeSelf || (ghost.position - targetPos).sqrMagnitude > 9f) ghost.position = targetPos;
        ghost.gameObject.SetActive(true);
        ghostLamp.enabled = lit;
    }

    void CreateGhost()
    {
        ghost = new GameObject("AutreJoueur").transform;
        var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        Destroy(body.GetComponent<Collider>());
        body.transform.SetParent(ghost, false);
        body.transform.localPosition = Vector3.up * 0.63f;
        body.transform.localScale = new Vector3(0.42f, 0.63f, 0.42f);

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
