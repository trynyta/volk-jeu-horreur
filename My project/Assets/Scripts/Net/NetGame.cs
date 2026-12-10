using System;
using System.Collections;
using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>Une action de jeu qui change le monde (porte, objet, rituel...). Rejouée dans le même ordre sur les deux PC.</summary>
public struct NetAction
{
    public const byte Interact = 1, Hold = 2, Drop = 3, Use = 4, Exit = 5, Unlock = 6, BurnDone = 7, Cross = 8, MonsterDoor = 9,
        TrapMonster = 10, TrapStep = 11, Caught = 12, Revive = 13, Die = 14, GameOver = 15, Victory = 16, CandleOut = 17;
    /// <summary>Acteur « monde » : action décidée par l'hôte (temps, monstre).</summary>
    public const byte WorldActor = 255;

    public byte type, actor, slot;
    public bool ok;
    public int id, n;
    public float f;
    public Vector3 a;
    public Quaternion q;

    public void Write(FastBufferWriter w)
    {
        w.WriteValueSafe(type); w.WriteValueSafe(actor); w.WriteValueSafe(slot); w.WriteValueSafe(ok);
        w.WriteValueSafe(id); w.WriteValueSafe(n); w.WriteValueSafe(f); w.WriteValueSafe(a); w.WriteValueSafe(q);
    }

    public static NetAction Read(FastBufferReader r)
    {
        var x = new NetAction();
        r.ReadValueSafe(out x.type); r.ReadValueSafe(out x.actor); r.ReadValueSafe(out x.slot); r.ReadValueSafe(out x.ok);
        r.ReadValueSafe(out x.id); r.ReadValueSafe(out x.n); r.ReadValueSafe(out x.f); r.ReadValueSafe(out x.a); r.ReadValueSafe(out x.q);
        return x;
    }
}

/// <summary>
/// Le coop dans la maison (créé tout seul dans la scène de jeu, aussi en solo où il applique les actions directement) :
/// - actions ordonnées par l'hôte et rejouées partout (identifiants d'objets identiques sur les deux PC) ;
/// - le double de l'autre joueur (position, lampe, pas, cachette, à terre) ;
/// - le monstre et les clones de l'hôte recopiés chez l'invité ;
/// - règles coop : attrapé = à terre, relevé par l'autre (maintenir E), les deux à terre = partie perdue.
/// </summary>
public class NetGame : MonoBehaviour
{
    public static NetGame Instance { get; private set; }

    // shortcut: réglages coop en constantes, à sortir dans un ScriptableObject s'ils doivent être réglés souvent
    public const float ReviveDelay = 90f;      // 1 min 30 (demande du 08/12) : temps pour relever l'autre avant sa mort
    public const float ReviveHold = 3f; // maintenir E pour relever
    const float PoseInterval = .05f;
    const float SnapInterval = .05f;

    // hôte : demandes de l'invité ; invité : actions ordonnées de l'hôte (reçues parfois avant le chargement de la scène)
    static readonly Queue<NetAction> incoming = new Queue<NetAction>();
    public static void Enqueue(NetAction a) => incoming.Enqueue(a);
    public static void ClearQueue() => incoming.Clear();

    readonly Dictionary<int, Object> byId = new Dictionary<int, Object>();
    readonly Dictionary<Object, int> ids = new Dictionary<Object, int>();
    int nextId = 1, seq;
    bool ready;
    // hôte (et solo) : file d'ordre unique. Une seule action appliquée par image, des deux côtés :
    // Unity ne détruit un objet ramassé qu'en fin d'image, donc le recensement d'après-action est le même sur les deux PC.
    readonly Queue<NetAction> order = new Queue<NetAction>();

    PlayerController local, proxy;
    Inventory localInv;
    Flashlight localLamp, proxyLamp;
    Transform proxyBody;
    CharacterAnim proxyAnim;   // personnage choisi au salon par l'autre joueur (capsule si non importé)
    readonly float[] downTimer = new float[2];

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        SceneManager.sceneLoaded += (s, m) => Attach();
        Attach();
    }

    static void Attach()
    {
        if (Instance == null && FindAnyObjectByType<PlayerController>() != null) new GameObject("NetGame").AddComponent<NetGame>();
    }

    void Awake() => Instance = this;

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    IEnumerator Start()
    {
        local = PlayerController.Local;
        if (local == null) { enabled = false; yield break; }
        localInv = local.GetComponent<Inventory>();
        localLamp = local.GetComponentInChildren<Flashlight>(true);
        // Attend que tous les Start soient passés (objets placés et grossis) : même état de départ sur les deux PC
        for (int i = 0; i < 3; i++) yield return null;
        Scan();
        if (Net.Active) BuildProxy();
        ready = true;
        Debug.Log($"[Net] Partie prête ({(Net.Active ? (Net.IsHost ? "hôte" : "invité") : "solo")}), {nextId - 1} objets numérotés, graine {GameRandom.Seed}");
    }

    // ------------------------------------------------------------------ API pour le jeu

    /// <summary>Action du joueur de ce PC (rejouée sur les deux PC, dans l'ordre de l'hôte).</summary>
    public static void Act(NetAction a)
    {
        var g = Instance;
        if (g == null || !g.ready || g.local == null) return;
        a.actor = Net.MyIndex;
        a.slot = (byte)g.localInv.SelectedIndex;
        if (Net.IsClient) NetSession.SendAction("act", a, true);
        else g.order.Enqueue(a);
    }

    /// <summary>Événement du monde décidé par l'hôte (temps, monstre). Ignoré chez l'invité.</summary>
    public static void World(NetAction a)
    {
        var g = Instance;
        if (Net.IsClient || g == null || !g.ready) return;
        a.actor = NetAction.WorldActor;
        g.order.Enqueue(a);
    }

    public static int IdOf(Object o)
    {
        var g = Instance;
        return g != null && o != null && g.ids.TryGetValue(o, out int id) ? id : -1;
    }

    /// <summary>Le joueur de ce PC appuie sur E (PlayerInteractor).</summary>
    public static void Interact(IInteractable target, GameObject who)
    {
        if (target is HidingSpot hs && who.TryGetComponent(out PlayerHiding ph) && !ph.CheckCanEnter(hs)) return;
        int id = IdOf(target as Object);
        if (id < 0) { target.Interact(who); return; }   // relever l'autre joueur, ou partie pas encore prête
        Act(new NetAction { type = NetAction.Interact, id = id });
    }

    public static void Hold(IHoldInteractable target, GameObject who, bool start)
    {
        int id = IdOf(target as Object);
        if (id < 0) { if (start) target.OnHoldStart(who); else target.OnHoldCancel(who); return; }
        Act(new NetAction { type = NetAction.Hold, id = id, ok = start });
    }

    // ------------------------------------------------------------------ Actions

    void Commit(NetAction a)
    {
        Apply(a);
        if (Net.Active) NetSession.SendAction("do", a, false);
    }

    PlayerController PlayerOf(int index) => index == Net.MyIndex ? local : proxy;
    int IndexOf(PlayerController pc) => pc == local ? Net.MyIndex : 1 - Net.MyIndex;

    Object Get(int id) => byId.TryGetValue(id, out var o) && o != null ? o : null;

    void Apply(NetAction a)
    {
        PlayerController who = a.actor == NetAction.WorldActor ? null : PlayerOf(a.actor);
        if (a.actor != NetAction.WorldActor && who == null) return;   // l'autre joueur est parti
        Inventory inv = who != null ? who.GetComponent<Inventory>() : null;
        int keep = inv != null ? inv.SelectedIndex : 0;
        if (inv != null) inv.SetSelectedSilent(a.slot);

        bool wasRemote = Net.ApplyingRemote, wasApplying = Net.Applying;
        Net.Applying = true;
        Net.ApplyingRemote = who != null && who != local;
        try { Do(a, who, inv); }
        catch (Exception e) { Debug.LogException(e); }
        finally
        {
            Net.Applying = wasApplying;
            Net.ApplyingRemote = wasRemote;
            if (inv != null && who == local) inv.SetSelectedSilent(keep);
            Scan();
            seq++;
            if (Net.Active) Debug.Log($"[NetHash] {seq} t{a.type} a{a.actor} id{a.id} {WorldHash()}");
        }
    }

    void Do(NetAction a, PlayerController who, Inventory inv)
    {
        GameObject go = who != null ? who.gameObject : null;
        if (who != null && who == proxy && proxyAnim != null) Gesture(a);
        switch (a.type)
        {
            case NetAction.Interact:
                if (Get(a.id) is IInteractable t) t.Interact(go);
                break;
            case NetAction.Hold:
                if (Get(a.id) is IHoldInteractable h) { if (a.ok) h.OnHoldStart(go); else h.OnHoldCancel(go); }
                break;
            case NetAction.Drop:
                if (inv != null) inv.Drop(a.slot, a.a, a.q);
                break;
            case NetAction.Use:
                if (go != null && go.TryGetComponent(out PlayerItemUser user)) user.Use(a);
                break;
            case NetAction.Exit:
                if (go != null && go.TryGetComponent(out PlayerHiding hiding)) hiding.Exit();
                break;
            case NetAction.Unlock:
                var target = Get(a.id);
                if (target is Door d) d.Unlock();
                else if (target is CodeChest c) c.Open();
                break;
            case NetAction.BurnDone:
                if (Get(a.id) is PhotoReceptacle r) r.CompleteBurn();
                break;
            case NetAction.Cross:
                if (SpawnManager.Instance != null) SpawnManager.Instance.SpawnCrossNow();
                break;
            case NetAction.MonsterDoor:
                var m = MonsterDirector.Instance != null ? MonsterDirector.Instance.Current : null;
                if (Get(a.id) is Door door) door.OpenBy(m != null ? m.gameObject : null);
                break;
            case NetAction.TrapMonster:
                if (Get(a.id) is PlacedTrap trap) trap.NetTriggerMonster();
                break;
            case NetAction.TrapStep:
                if (Get(a.id) is PlacedTrap step) step.NetTriggerPlayer(who);
                break;
            case NetAction.Caught: Down(a.n); break;
            case NetAction.Revive: Revive(a.n); break;
            case NetAction.Die: Die(a.n); break;
            case NetAction.CandleOut:   // une bougie allumée arrive au bout de ses 2 minutes (décidé par l'hôte)
                {
                    var owner = PlayerOf(a.n);
                    if (owner != null && owner.TryGetComponent(out CandleBurn cb)) cb.Extinguish(a.slot);
                }
                break;
            case NetAction.GameOver:
                if (GameManager.Instance != null) GameManager.Instance.CoopGameOver();
                break;
            case NetAction.Victory:
                var mon = MonsterDirector.Instance != null ? MonsterDirector.Instance.Current : null;
                if (mon != null)
                {
                    if (Net.IsClient) mon.transform.position = a.a;   // là où l'hôte l'a vu tomber
                    SoundManager.Play(Sfx.GlassBreak, mon.HeadPosition, 1f, 30f, 0f);   // le reflet se brise dans son regard
                    SoundManager.Play(Sfx.MonsterDeath, mon.HeadPosition, 1f, 60f, 0f);
                }
                if (GameManager.Instance != null) GameManager.Instance.StartVictory(mon);
                break;
        }
    }

    /// <summary>Numérote les objets interactifs et les pièges qui n'ont pas encore de numéro, dans un ordre identique sur les deux PC.</summary>
    void Scan()
    {
        var found = new List<MonoBehaviour>();
        foreach (var mb in FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include))
            if ((mb is IInteractable || mb is PlacedTrap) && !(mb is ReviveTarget) && !ids.ContainsKey(mb)) found.Add(mb);
        if (found.Count == 0) return;
        found.Sort((x, y) => string.CompareOrdinal(Key(x), Key(y)));
        foreach (var mb in found) { ids[mb] = nextId; byId[nextId] = mb; nextId++; }
    }

    static string Key(MonoBehaviour m)
    {
        Vector3 p = m.transform.position;
        return $"{m.GetType().Name}|{Mathf.RoundToInt(p.x * 100f)}|{Mathf.RoundToInt(p.y * 100f)}|{Mathf.RoundToInt(p.z * 100f)}|{m.name}";
    }

    /// <summary>Empreinte de l'état du monde : doit être la même sur les deux PC après la même action (journal [NetHash]).</summary>
    string WorldHash()
    {
        int h = nextId;
        void Mix(int v) { unchecked { h = h * 31 + v; } }
        var zm = ZoneManager.Instance;
        if (zm != null) foreach (var z in zm.AllZones) Mix(z.IsOpen ? 1 : 0);
        var rm = RitualManager.Instance;
        if (rm != null) { Mix(rm.BooksBurned); Mix(rm.ShardsCarried); Mix(rm.ShardsPlaced); Mix(rm.HasMirror ? 1 : 0); }
        string inv = "";
        foreach (int i in new[] { 0, 1 })
        {
            var pc = PlayerOf(i);
            if (pc == null) continue;
            var v = pc.GetComponent<Inventory>();
            for (int s = 0; s < v.SlotCount; s++) inv += v.GetItem(s) != null ? v.GetItem(s).name : "-";
            inv += pc.GetComponent<PlayerHiding>().Current != null ? "H" : "";
            inv += pc.Downed ? "D" : "";
            inv += "|";
        }
        int alive = 0;
        foreach (var kv in byId) if (kv.Value != null) { alive++; Mix(kv.Key); }
        return $"objets{alive} {inv} h{h:X8}";
    }

    // ------------------------------------------------------------------ Réception (NetSession)

    void Update()
    {
        if (!ready) return;
        if (Net.IsClient) { if (incoming.Count > 0) Apply(incoming.Dequeue()); }
        else
        {
            while (incoming.Count > 0) { var r = incoming.Dequeue(); r.actor = 1; order.Enqueue(r); }   // demandes de l'invité
            if (order.Count > 0) Commit(order.Dequeue());
        }
        if (!Net.Active) return;
        SendPose();
        DriveProxy();
        if (Net.IsHost) { SendSnapshot(); DownTimers(); }
        else ApplySnapshot();
    }

    // ------------------------------------------------------------------ Double de l'autre joueur

    void BuildProxy()
    {
        var holder = new GameObject("DoubleEnAttente");
        holder.SetActive(false);
        var go = Instantiate(local.gameObject, holder.transform);
        go.name = "AutreJoueur";
        // Pas de caméra, d'oreille ni d'interface pour le double (sinon deux HUD, deux pavés à code...)
        foreach (var c in go.GetComponentsInChildren<Camera>(true)) { c.enabled = false; c.gameObject.tag = "Untagged"; }
        foreach (var l in go.GetComponentsInChildren<AudioListener>(true)) l.enabled = false;
        foreach (var t in new[] { typeof(HUD), typeof(CodePanel), typeof(Crosshair), typeof(InventoryUI) })
            foreach (var c in go.GetComponentsInChildren(t, true)) DestroyImmediate(c);
        foreach (var cv in go.GetComponentsInChildren<Canvas>(true)) if (cv != null && cv.gameObject != go) DestroyImmediate(cv.gameObject);
        foreach (var mb in go.GetComponentsInChildren<PlayerMirror>(true)) DestroyImmediate(mb);
        foreach (var t in go.GetComponentsInChildren<Transform>(true)) if (t != null && t.name == "ObjetEnMain") DestroyImmediate(t.gameObject);   // vue 1re personne copiée
        foreach (var ca in go.GetComponentsInChildren<CharacterAnim>(true)) if (ca != null) DestroyImmediate(ca.gameObject);   // reflet du joueur local copié

        PlayerController.SpawningProxy = true;
        try { go.transform.SetParent(null, true); }   // devient actif : Awake avec IsProxy
        finally { PlayerController.SpawningProxy = false; }
        Destroy(holder);

        proxy = go.GetComponent<PlayerController>();
        foreach (var b in new Behaviour[] { go.GetComponent<PlayerInteractor>(), go.GetComponent<PlayerItemUser>(), go.GetComponent<Inventory>() })
            if (b != null) b.enabled = false;   // leurs méthodes servent aux actions rejouées, pas leur clavier
        proxyLamp = go.GetComponentInChildren<Flashlight>(true);
        if (proxyLamp != null) proxyLamp.enabled = false;
        var cc = go.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;   // réactivé à la première position reçue
        go.transform.position = local.transform.position + Vector3.down * 200f;

        // Corps visible (placeholder : capsule sombre)
        var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        Destroy(body.GetComponent<Collider>());
        body.name = "Corps";
        proxyBody = body.transform;
        proxyBody.SetParent(go.transform, false);
        proxyBody.localPosition = Vector3.up * .9f;
        proxyBody.localScale = new Vector3(.6f, .9f, .6f);
        body.GetComponent<Renderer>().material = RandomUtil.Lit(new Color(.16f, .14f, .13f));
        proxyAnim = CharacterAnim.Spawn(Lobby.PartnerCharacter, go.transform);
        if (proxyAnim != null)
        {   // le vrai personnage remplace la capsule
            Destroy(body);
            proxyBody = null;
            proxyAnim.transform.localPosition = Vector3.zero;
            proxyAnim.transform.localRotation = Quaternion.identity;
        }
        go.AddComponent<ReviveTarget>().Owner = proxy;
        // objet en main, lampe dans la main gauche, tête qui suit le regard
        var held = go.GetComponent<HeldItemView>();
        if (held != null && proxyAnim != null) held.BindBody(proxyAnim.GetComponentInChildren<Animator>(), proxyLamp != null ? proxyLamp.GetComponentInChildren<Light>(true) : null);

        // Les deux joueurs apparaissent au même endroit : l'invité se décale d'un pas
        if (Net.IsClient)
        {
            var lcc = local.GetComponent<CharacterController>();
            lcc.enabled = false;
            local.transform.position += local.transform.right * 1.2f;
            lcc.enabled = true;
        }
    }

    // Pose envoyée ~20 fois par seconde (sans garantie : la plus récente suffit)
    float poseTimer;
    bool havePose;
    Vector3 posePos;
    float poseYaw, posePitch, poseCamY;
    int footSteps;
    float stepTimer;

    void SendPose()
    {
        if (local.Dead) return;   // vue spectateur : la caméra quitte le corps, l'autre verrait la lampe flotter
        poseTimer += Time.unscaledDeltaTime;
        if (poseTimer < PoseInterval) return;
        poseTimer = 0f;
        Transform cam = local.CameraTransform;
        var mirror = local.GetComponent<PlayerMirror>();
        using var w = new FastBufferWriter(64, Allocator.Temp);
        w.WriteValueSafe(local.transform.position);
        w.WriteValueSafe(local.transform.eulerAngles.y);
        w.WriteValueSafe(cam.localEulerAngles.x);
        w.WriteValueSafe(cam.localPosition.y);
        w.WriteValueSafe((byte)local.State);
        w.WriteValueSafe((byte)localInv.SelectedIndex);
        byte flags = 0;
        if (localLamp != null && localLamp.IsOn) flags |= 1;
        if (local.IsCrouching) flags |= 2;
        if (Cheats.Invisible) flags |= 4;
        if (mirror != null && mirror.Raised) flags |= 8;
        w.WriteValueSafe(flags);
        NetSession.Send("pose", w, NetworkDelivery.UnreliableSequenced);
    }

    public static void OnPose(FastBufferReader r)
    {
        var g = Instance;
        if (g == null || g.proxy == null) return;
        r.ReadValueSafe(out g.posePos);
        r.ReadValueSafe(out g.poseYaw);
        r.ReadValueSafe(out g.posePitch);
        r.ReadValueSafe(out g.poseCamY);
        r.ReadValueSafe(out byte state);
        r.ReadValueSafe(out byte slot);
        r.ReadValueSafe(out byte flags);
        var p = g.proxy;
        p.SetNetState((MoveState)state, (flags & 2) != 0);
        p.NetInvisible = (flags & 4) != 0;
        p.GetComponent<Inventory>().SetSelectedSilent(slot);   // bougie allumée tenue en main visible
        if (g.proxyLamp != null && g.proxyLamp.IsOn != ((flags & 1) != 0)) g.proxyLamp.SetOn((flags & 1) != 0);
        var mirror = p.GetComponent<PlayerMirror>();
        if (mirror != null) mirror.NetRaised = (flags & 8) != 0;
        if (!g.havePose)
        {
            g.havePose = true;
            p.transform.position = g.posePos;
            var cc = p.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = p.GetComponent<PlayerHiding>().Current == null;
        }
    }

    void DriveProxy()
    {
        if (proxy == null || !havePose) return;
        float k = 1f - Mathf.Exp(-15f * Time.deltaTime);
        Transform t = proxy.transform;
        t.position = (t.position - posePos).sqrMagnitude > 9f ? posePos : Vector3.Lerp(t.position, posePos, k);
        t.rotation = Quaternion.Slerp(t.rotation, Quaternion.Euler(0f, poseYaw, 0f), k);
        Transform cam = proxy.CameraTransform;
        if (cam != null)
        {
            cam.localRotation = Quaternion.Slerp(cam.localRotation, Quaternion.Euler(posePitch, 0f, 0f), k);
            Vector3 c = cam.localPosition; c.y = poseCamY; cam.localPosition = c;
        }

        var spot = proxy.GetComponent<PlayerHiding>().Current;
        bool hidden = spot != null;
        if (proxyAnim != null) AnimateProxy(spot);
        if (proxyBody != null)
        {
            proxyBody.gameObject.SetActive(!hidden);
            bool lying = proxy.Downed;
            float h = proxy.IsCrouching ? .55f : .9f;
            proxyBody.localPosition = lying ? new Vector3(0f, .3f, 0f) : Vector3.up * h;
            proxyBody.localScale = lying ? new Vector3(.6f, .9f, .6f) : new Vector3(.6f, h, .6f);
            proxyBody.localRotation = lying ? Quaternion.Euler(90f, 0f, 0f) : Quaternion.identity;
        }

        // Pas de l'autre joueur (même son que les siens)
        if (hidden || proxy.Downed || proxy.State == MoveState.Idle) { stepTimer = 0f; return; }
        float interval = proxy.State == MoveState.Run ? .32f : proxy.State == MoveState.Crouch ? .77f : .55f;
        stepTimer += Time.deltaTime;
        if (stepTimer < interval) return;
        stepTimer = 0f;
        float volume = proxy.State == MoveState.Run ? 1f : proxy.State == MoveState.Crouch ? .18f : .5f;
        SoundManager.Play(SoundManager.StepFor(t.position), t.position, volume, 12f, .1f);
    }

    /// <summary>Geste du coéquipier qui agit : ramasser, ouvrir un coffre, boire, poser un piège...</summary>
    void Gesture(NetAction a)
    {
        var target = Get(a.id);
        switch (a.type)
        {
            case NetAction.Interact:
                if (target is PickupItem || target is KeyPickup) proxyAnim.Play(CharacterAnim.TPickUp);
                else proxyAnim.Play(CharacterAnim.TInteract);
                break;
            case NetAction.Hold:
                if (a.ok) proxyAnim.Play(target is Chest ? CharacterAnim.TOpenChest : CharacterAnim.TInteract);
                break;
            case NetAction.Use:
                var item = proxy.GetComponent<Inventory>().SelectedItem;
                if (item == null) break;
                if (item.type == ItemType.SpeedBoost) proxyAnim.Play(CharacterAnim.TDrink);
                else if (item.type == ItemType.WolfTrap || item.type == ItemType.Mine || item.type == ItemType.Distraction) proxyAnim.Play(CharacterAnim.TThrow);
                else proxyAnim.Play(CharacterAnim.TInteract);
                break;
            case NetAction.Caught:
                proxyAnim.Play(CharacterAnim.THit);
                break;
        }
    }

    /// <summary>
    /// Anime le coéquipier : marche / course (vitesse mesurée), accroupi, à terre, sous un lit (allongé),
    /// dans une armoire (caché : invisible), à genoux quand il relève l'autre, et ce qu'il tient en main.
    /// </summary>
    void AnimateProxy(HidingSpot spot)
    {
        bool inWardrobe = spot != null && !spot.IsBed;
        proxyAnim.gameObject.SetActive(!inWardrobe);
        if (inWardrobe) return;
        proxyAnim.SetCrouch(proxy.IsCrouching);
        proxyAnim.SetDowned(proxy.Downed);
        proxyAnim.SetLying(spot != null && spot.IsBed);
        // à genoux : il est tout près de moi alors que je suis à terre (il me relève)
        bool reviving = local != null && local.Downed && !local.Dead && !proxy.Downed
                        && (local.transform.position - proxy.transform.position).sqrMagnitude < 2.5f * 2.5f
                        && proxy.State == MoveState.Idle;
        proxyAnim.SetKneel(reviving);
        var item = proxy.GetComponent<Inventory>().SelectedItem;
        var hold = CharacterAnim.Hold.Rien;
        if (item != null && (item.type == ItemType.Photo)) hold = CharacterAnim.Hold.Objet;
        else if (item != null && (item.type == ItemType.LitCandle || item.type == ItemType.Candle)) hold = CharacterAnim.Hold.Bougie;
        else if (proxyLamp != null && proxyLamp.IsOn) hold = CharacterAnim.Hold.Lampe;
        var mirror = proxy.GetComponent<PlayerMirror>();
        if (mirror != null && mirror.NetRaised) hold = CharacterAnim.Hold.Objet;
        proxyAnim.SetHold(hold);
    }

    /// <summary>Invité : bruit de son joueur (pas, saut, lampe...) envoyé à l'hôte, où le monstre l'entend.</summary>
    public static void ForwardNoise(Vector3 position, float radius, GameObject source)
    {
        var g = Instance;
        if (g == null || !g.ready || !Net.IsClient || Net.Applying || source == null || g.local == null) return;
        if (!source.transform.IsChildOf(g.local.transform)) return;
        using var w = new FastBufferWriter(32, Allocator.Temp);
        w.WriteValueSafe(position);
        w.WriteValueSafe(radius);
        NetSession.Send("noise", w, NetworkDelivery.Reliable);
    }

    public static void OnNoise(FastBufferReader r)
    {
        var g = Instance;
        r.ReadValueSafe(out Vector3 p);
        r.ReadValueSafe(out float radius);
        if (g != null && g.proxy != null) NoiseSystem.MakeNoise(p, radius, g.proxy.gameObject);
    }

    // ------------------------------------------------------------------ Monstre et clones (hôte → invité)

    float snapTimer;
    readonly Dictionary<MonsterClone, int> cloneIds = new Dictionary<MonsterClone, int>();
    readonly Dictionary<int, MonsterClone> puppets = new Dictionary<int, MonsterClone>();
    int nextClone = 1;

    void SendSnapshot()
    {
        snapTimer += Time.unscaledDeltaTime;
        if (snapTimer < SnapInterval) return;
        snapTimer = 0f;
        var gm = GameManager.Instance;
        if (gm != null && gm.IsGameOver) return;
        var m = MonsterDirector.Instance != null ? MonsterDirector.Instance.Current : null;
        using var w = new FastBufferWriter(256, Allocator.Temp, 1200);
        bool has = m != null && !m.IsDead && m.gameObject.activeInHierarchy;
        w.WriteValueSafe(has);
        if (has)
        {
            w.WriteValueSafe(m.transform.position);
            w.WriteValueSafe(m.transform.rotation);
            w.WriteValueSafe((byte)m.State);
            w.WriteValueSafe(m.Player != null && local != null && m.Player != local.transform);   // vise l'invité
            Animator an = m.Anim != null ? m.Anim : m.GetComponentInChildren<Animator>();
            bool hasAnim = an != null;
            w.WriteValueSafe(hasAnim);
            if (hasAnim)
            {
                w.WriteValueSafe(an.transform.localPosition);
                w.WriteValueSafe(an.transform.localRotation);
                w.WriteValueSafe(an.speed);
                var ps = an.parameters;
                w.WriteValueSafe((byte)ps.Length);
                foreach (var p in ps)
                {
                    float v = p.type == AnimatorControllerParameterType.Float ? an.GetFloat(p.nameHash)
                            : p.type == AnimatorControllerParameterType.Int ? an.GetInteger(p.nameHash)
                            : p.type == AnimatorControllerParameterType.Bool ? (an.GetBool(p.nameHash) ? 1f : 0f) : 0f;
                    w.WriteValueSafe(v);
                }
            }
        }
        var list = MonsterClone.All;
        int count = Mathf.Min(list.Count, 20);
        w.WriteValueSafe((byte)count);
        for (int i = 0; i < count; i++)
        {
            var c = list[i];
            if (!cloneIds.TryGetValue(c, out int id)) cloneIds[c] = id = nextClone++;
            w.WriteValueSafe(id);
            w.WriteValueSafe(c.transform.position);
            w.WriteValueSafe(c.transform.rotation.eulerAngles.y);
        }
        NetSession.Send("snap", w, NetworkDelivery.UnreliableSequenced);
    }

    // Dernier état reçu (appliqué en douceur à chaque image)
    bool snapMonster, snapAnim;
    Vector3 snapPos, snapModelPos;
    Quaternion snapRot, snapModelRot;
    readonly Dictionary<int, (Vector3 pos, float yaw)> snapClones = new Dictionary<int, (Vector3, float)>();
    Monster puppetMonster;
    CloneSpawner spawner;

    public static void OnSnapshot(FastBufferReader r)
    {
        var g = Instance;
        if (g == null || !g.ready) return;
        r.ReadValueSafe(out g.snapMonster);
        var m = MonsterDirector.Instance != null ? MonsterDirector.Instance.Current : null;
        if (g.snapMonster)
        {
            r.ReadValueSafe(out g.snapPos);
            r.ReadValueSafe(out g.snapRot);
            r.ReadValueSafe(out byte state);
            r.ReadValueSafe(out g.snapAnim);
            Animator an = m != null ? (m.Anim != null ? m.Anim : m.GetComponentInChildren<Animator>()) : null;
            r.ReadValueSafe(out bool targetsGuest);
            if (m != null && !m.IsDead) m.NetSetState((MonsterState)state, targetsGuest);
            if (g.snapAnim)
            {
                r.ReadValueSafe(out g.snapModelPos);
                r.ReadValueSafe(out g.snapModelRot);
                r.ReadValueSafe(out float speed);
                r.ReadValueSafe(out byte n);
                var ps = an != null ? an.parameters : null;
                for (int i = 0; i < n; i++)
                {
                    r.ReadValueSafe(out float v);
                    if (ps == null || i >= ps.Length || m.IsDead) continue;
                    var p = ps[i];
                    if (p.type == AnimatorControllerParameterType.Float) an.SetFloat(p.nameHash, v);
                    else if (p.type == AnimatorControllerParameterType.Int) an.SetInteger(p.nameHash, Mathf.RoundToInt(v));
                    else if (p.type == AnimatorControllerParameterType.Bool) an.SetBool(p.nameHash, v > .5f);
                }
                if (an != null && !m.IsDead) an.speed = speed;
            }
        }
        r.ReadValueSafe(out byte count);
        g.snapClones.Clear();
        for (int i = 0; i < count; i++)
        {
            r.ReadValueSafe(out int id);
            r.ReadValueSafe(out Vector3 pos);
            r.ReadValueSafe(out float yaw);
            g.snapClones[id] = (pos, yaw);
        }
    }

    void ApplySnapshot()
    {
        var gm = GameManager.Instance;
        if (gm != null && gm.IsGameOver) return;   // la mise en scène de la mort déplace le monstre elle-même
        float k = 1f - Mathf.Exp(-15f * Time.deltaTime);
        var m = MonsterDirector.Instance != null ? MonsterDirector.Instance.Current : null;
        if (m != null && m != puppetMonster)
        {
            // Monstre de l'invité : un pantin (pas de navigation, d'IA ni d'animation calculée ici)
            puppetMonster = m;
            var agent = m.GetComponent<NavMeshAgent>();
            if (agent != null) agent.enabled = false;
            foreach (var d in m.GetComponentsInChildren<MonsterAnimatorDriver>(true)) d.enabled = false;
            m.transform.SetPositionAndRotation(snapMonster ? snapPos : m.transform.position, snapMonster ? snapRot : m.transform.rotation);
        }
        if (m != null && !m.IsDead && snapMonster)
        {
            Transform t = m.transform;
            t.position = (t.position - snapPos).sqrMagnitude > 16f ? snapPos : Vector3.Lerp(t.position, snapPos, k);
            t.rotation = Quaternion.Slerp(t.rotation, snapRot, k);
            Animator an = m.Anim != null ? m.Anim : m.GetComponentInChildren<Animator>();
            if (an != null && snapAnim && an.transform != t)
            {
                an.transform.localPosition = Vector3.Lerp(an.transform.localPosition, snapModelPos, k);
                an.transform.localRotation = Quaternion.Slerp(an.transform.localRotation, snapModelRot, k);
            }
        }

        // Clones : créés, déplacés et retirés comme chez l'hôte
        if (spawner == null && snapClones.Count > 0) spawner = FindAnyObjectByType<CloneSpawner>();
        foreach (var kv in snapClones)
        {
            if (!puppets.TryGetValue(kv.Key, out var c) || c == null)
            {
                if (spawner == null || spawner.ClonePrefab == null) continue;
                var go = Instantiate(spawner.ClonePrefab, kv.Value.pos, Quaternion.Euler(0f, kv.Value.yaw, 0f));
                go.name = "Clone";
                var agent = go.GetComponent<NavMeshAgent>();
                if (agent != null) agent.enabled = false;
                c = go.GetComponent<MonsterClone>();
                c.Puppet = true;
                puppets[kv.Key] = c;
            }
            Transform t = c.transform;
            t.position = Vector3.Lerp(t.position, kv.Value.pos, k);
            t.rotation = Quaternion.Slerp(t.rotation, Quaternion.Euler(0f, kv.Value.yaw, 0f), k);
        }
        var gone = new List<int>();
        foreach (var kv in puppets) if (!snapClones.ContainsKey(kv.Key)) gone.Add(kv.Key);
        foreach (int id in gone)
        {
            if (puppets[id] != null) puppets[id].Vanish();
            puppets.Remove(id);
        }
    }

    // ------------------------------------------------------------------ Coop : à terre, relevé, mort

    /// <summary>Hôte : le monstre attrape un joueur (GameManager.PlayerCaught).</summary>
    public static void OnCaught(Monster monster)
    {
        var g = Instance;
        if (g == null || monster == null || monster.Player == null) return;
        var pc = monster.Player.GetComponent<PlayerController>();
        if (pc == null || pc.Downed) return;
        World(new NetAction { type = NetAction.Caught, n = g.IndexOf(pc) });
        if (!monster.IsDead) { monster.ResumePatrol(); monster.Calm(8f); }   // il lâche sa proie un moment
    }

    void Down(int n)
    {
        var pc = PlayerOf(n);
        if (pc == null || pc.Downed) return;
        var hiding = pc.GetComponent<PlayerHiding>();
        if (hiding.Current != null) hiding.Exit();
        pc.Downed = true;
        downTimer[n] = ReviveDelay;
        if (pc == local)
        {
            pc.CanMove = false;
            SoundManager.Play2D(Sfx.PlayerCaught, 1f);
            SoundManager.Play2D(Sfx.MonsterGrowl, 1f, .85f);
            HUD.Message($"Il t'a eu... Tu es à terre. Ton coéquipier a {ReviveDelay:0} s pour te relever.", 5f);
        }
        else HUD.Message("Ton coéquipier est à terre ! Va le relever (maintenir E sur lui).", 5f);
        CheckAllDown();
    }

    void Revive(int n)
    {
        var pc = PlayerOf(n);
        if (pc == null || !pc.Downed || pc.Dead) return;
        pc.Downed = false;
        if (pc == local)
        {
            pc.CanMove = true;
            HUD.Message("Ton coéquipier t'a relevé !", 3f);
        }
        else HUD.Message("Tu as relevé ton coéquipier.", 3f);
    }

    void Die(int n)
    {
        var pc = PlayerOf(n);
        if (pc == null || pc.Dead) return;
        pc.Downed = true;
        pc.Dead = true;
        // ce qu'il portait reste en jeu (sinon photo ou miroir perdus = partie impossible à gagner) ; rejoué à l'identique sur les deux PC
        var inv = pc.GetComponent<Inventory>();
        if (inv != null)
            for (int i = 0; i < inv.SlotCount; i++)
                inv.Drop(i, pc.transform.position + Vector3.up * .3f + pc.transform.right * (i - .5f) * .4f, Quaternion.identity);
        if (RitualManager.Instance != null) RitualManager.Instance.DropMirror(pc.gameObject);
        HUD.Message(pc == local ? "Tu es mort. Ton coéquipier continue seul..." : "Ton coéquipier est mort. Tu es seul.", 5f);
        CheckAllDown();
    }

    /// <summary>Hôte : plus personne debout → partie perdue pour les deux.</summary>
    void CheckAllDown()
    {
        if (Net.IsClient) return;
        foreach (int i in new[] { 0, 1 })
        {
            var pc = PlayerOf(i);
            if (pc != null && !pc.Downed) return;
        }
        World(new NetAction { type = NetAction.GameOver });
    }

    void DownTimers()
    {
        foreach (int i in new[] { 0, 1 })
        {
            var pc = PlayerOf(i);
            if (pc == null || !pc.Downed || pc.Dead) continue;
            downTimer[i] -= Time.deltaTime;
            if (downTimer[i] <= 0f) World(new NetAction { type = NetAction.Die, n = i });
        }
    }

    void LateUpdate()
    {
        if (local != null && local.Dead) { Spectate(); return; }
        // Compte à rebours affiché au joueur à terre
        if (!Net.Active || local == null || !local.Downed || local.Dead) return;
        int n = Net.MyIndex;
        if (Net.IsClient) downTimer[n] -= Time.deltaTime;
        HUD.Prompt($"À terre : {Mathf.Max(0, Mathf.CeilToInt(downTimer[n]))} s");
    }

    float spectateYaw, spectatePitch = 20f;

    /// <summary>
    /// Coop, joueur mort : la caméra tourne autour du coéquipier encore debout (souris),
    /// au lieu de rester figée au sol jusqu'à la fin de la partie (bug du 08/12/2026).
    /// </summary>
    void Spectate()
    {
        Transform cam = local.CameraTransform;
        if (cam == null) return;
        HUD.Prompt("Tu es mort : tu suis ton coéquipier. [Échap] menu");
        if (proxy == null || proxy.Dead) return;
        var mouse = UnityEngine.InputSystem.Mouse.current;
        if (mouse != null && GameInput.Allowed)
        {
            Vector2 d = mouse.delta.ReadValue() * .15f;
            spectateYaw += d.x;
            spectatePitch = Mathf.Clamp(spectatePitch - d.y, -10f, 70f);
        }
        Vector3 pivot = proxy.transform.position + Vector3.up * 1.5f;
        Quaternion rot = Quaternion.Euler(spectatePitch, proxy.transform.eulerAngles.y + spectateYaw, 0f);
        Vector3 want = pivot - rot * Vector3.forward * 3f;
        // la caméra ne traverse pas les murs
        if (Physics.SphereCast(pivot, .2f, want - pivot, out RaycastHit hit, 3f, ~0, QueryTriggerInteraction.Ignore)
            && !hit.transform.IsChildOf(proxy.transform))
            want = pivot + (want - pivot).normalized * Mathf.Max(.3f, hit.distance - .1f);
        cam.position = Vector3.Lerp(cam.position, want, 8f * Time.deltaTime);
        cam.rotation = Quaternion.LookRotation(pivot - cam.position);
    }

    /// <summary>L'autre joueur a quitté la partie (NetSession).</summary>
    public void PartnerLeft()
    {
        bool wasClient = Net.IsClient;
        Net.Active = false;
        if (proxy != null) Destroy(proxy.gameObject);
        foreach (var kv in puppets) if (kv.Value != null) kv.Value.Vanish();
        puppets.Clear();
        if (wasClient)
        {
            HUD.Message("L'hôte a quitté la partie. Retour au menu...", 4f);
            StartCoroutine(BackToMenu());
            return;
        }
        HUD.Message("L'autre joueur a quitté la partie. Tu continues seul.", 4f);
        if (local != null && local.Downed && GameManager.Instance != null) GameManager.Instance.CoopGameOver();
    }

    IEnumerator BackToMenu()
    {
        yield return new WaitForSecondsRealtime(4f);
        PlayerController.LockCursor(false);
        SceneManager.LoadScene("Menu");
    }
}

/// <summary>Coop : posé sur le double de l'autre joueur ; maintenir E dessus quand il est à terre pour le relever.</summary>
public class ReviveTarget : MonoBehaviour, IHoldInteractable
{
    public PlayerController Owner;
    /// <summary>Le coéquipier (un seul en coop) ; relevable de partout à moins de Reach mètres.</summary>
    public static ReviveTarget Current;
    public const float Reach = 2.2f;
    private void Awake() => Current = this;

    public string Prompt => Owner != null && Owner.Downed && !Owner.Dead ? "[Maintenir E] Relever ton coéquipier" : string.Empty;
    public float HoldDuration => Prompt.Length > 0 ? NetGame.ReviveHold : 0f;
    public void OnHoldStart(GameObject interactor) { }
    public void OnHoldCancel(GameObject interactor) { }

    public void Interact(GameObject interactor)
    {
        if (Prompt.Length == 0) return;
        NetGame.Act(new NetAction { type = NetAction.Revive, n = 1 - Net.MyIndex });
    }
}
